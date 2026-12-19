using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using _3DWriter.Core;

namespace _3DWriter.Web;

public static class Program
{
    public static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.InvariantCulture;

        var builder = WebApplication.CreateBuilder(args);
        builder.Services.ConfigureHttpJsonOptions(o =>
        {
            o.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
            o.SerializerOptions.PropertyNameCaseInsensitive = true;
        });

        var app = builder.Build();

        app.UseDefaultFiles();
        app.UseStaticFiles();

        string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
        PagePresetStore.EnsureDefaultPresets();

        // Cache font preview SVG paths on startup/first request
        var fontSampleCache = new Dictionary<string, FontInfoDto>(StringComparer.OrdinalIgnoreCase);

        FontInfoDto? LoadFontInfo(string fontName)
        {
            lock (fontSampleCache)
            {
                if (fontSampleCache.TryGetValue(fontName, out FontInfoDto? cached))
                    return cached;
            }

            try
            {
                HersheyFont font = HersheyFont.LoadByName(fontsDir, fontName);
                string sample = font.GetPreviewSentence();
                double scale = Math.Max(0.2, 24.0 / Math.Max(1.0, font.Height));
                double cursorX = 4.0;
                double topY = 4.0;
                var pathSb = new StringBuilder();

                foreach (char ch in sample)
                {
                    if (cursorX > 520.0)
                        break;
                    if (!font.TryGetGlyph(ch, out HersheyGlyph glyph))
                        continue;

                    if (ch != ' ' && glyph.Segments.Count > 0)
                    {
                        foreach (List<PlotPoint> stroke in glyph.ToPolylines(scale))
                        {
                            if (stroke.Count < 2) continue;
                            pathSb.Append(FormattableString.Invariant($"M{cursorX + stroke[0].X:0.#},{topY + stroke[0].Y:0.#}"));
                            for (int i = 1; i < stroke.Count; i++)
                                pathSb.Append(FormattableString.Invariant($"L{cursorX + stroke[i].X:0.#},{topY + stroke[i].Y:0.#}"));
                        }
                    }
                    cursorX += glyph.RealWidth * scale;
                }

                var dto = new FontInfoDto
                {
                    Name = fontName,
                    IsSimple = HersheyFont.SimpleFontNames.Contains(fontName, StringComparer.OrdinalIgnoreCase),
                    HeightUnits = font.Height,
                    PreviewSvgPath = pathSb.ToString(),
                    PreviewWidth = Math.Ceiling(cursorX + 8.0)
                };

                lock (fontSampleCache)
                {
                    fontSampleCache[fontName] = dto;
                }
                return dto;
            }
            catch
            {
                return null;
            }
        }

        app.MapGet("/api/health", () => Results.Ok(new { status = "ok", app = "3DWriter.Web", hardwareVerified = false }));

        app.MapGet("/api/fonts", () =>
        {
            if (!Directory.Exists(fontsDir))
                return Results.Ok(Array.Empty<FontInfoDto>());

            List<string> allNames = Directory.GetFiles(fontsDir, "*.cmf")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>()
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var simpleOrdered = HersheyFont.SimpleFontNames
                .Where(s => allNames.Contains(s, StringComparer.OrdinalIgnoreCase))
                .Select(s => allNames.First(a => string.Equals(a, s, StringComparison.OrdinalIgnoreCase)));
            var complexOrdered = allNames
                .Where(n => !HersheyFont.SimpleFontNames.Contains(n, StringComparer.OrdinalIgnoreCase));

            var result = new List<FontInfoDto>();
            foreach (string name in simpleOrdered.Concat(complexOrdered))
            {
                FontInfoDto? info = LoadFontInfo(name);
                if (info != null)
                    result.Add(info);
            }
            return Results.Ok(result);
        });

        app.MapGet("/api/presets", () =>
        {
            PagePresetStore.EnsureDefaultPresets();
            var presets = PagePresetStore.ListPresetNames()
                .Select(n => PagePresetStore.LoadPreset(n))
                .Where(p => p != null)
                .ToList();
            var profile = MachineProfile.LoadOrCreateDefault();
            return Results.Ok(new { presets, profile });
        });

        app.MapPost("/api/import", async (HttpRequest request) =>
        {
            if (!request.HasFormContentType)
                return Results.BadRequest(new { success = false, message = "Expected multipart/form-data file upload." });

            var form = await request.ReadFormAsync();
            IFormFile? file = form.Files.FirstOrDefault();
            if (file == null || file.Length == 0)
                return Results.BadRequest(new { success = false, message = "No file uploaded." });

            if (file.Length > DocumentImporter.DefaultMaxFileSizeBytes)
                return Results.BadRequest(new { success = false, message = "File exceeds 20 MB limit." });

            string ext = Path.GetExtension(file.FileName);
            string tempPath = Path.Combine(Path.GetTempPath(), $"3dw_upload_{Guid.NewGuid():N}{ext}");
            try
            {
                await using (var fs = File.Create(tempPath))
                    await file.CopyToAsync(fs);

                DocumentImportResult imported = DocumentImporter.ImportFile(tempPath);
                return Results.Ok(new
                {
                    success = imported.Success,
                    message = imported.Message,
                    extractedText = imported.ExtractedText,
                    tables = imported.Tables
                });
            }
            finally
            {
                if (File.Exists(tempPath))
                    File.Delete(tempPath);
            }
        });

        app.MapPost("/api/generate", (WebGenerateRequest req) =>
        {
            try
            {
                var (preset, profile, options) = BuildModels(req);
                HersheyFont font = HersheyFont.LoadByName(fontsDir, preset.FontName);

                IReadOnlyList<DocumentTable> tables = (IReadOnlyList<DocumentTable>?)req.Tables ?? Array.Empty<DocumentTable>();
                PlotSessionResult session = PlotSessionService.Execute(
                    req.Text ?? string.Empty,
                    font,
                    preset,
                    options,
                    tables);

                if (!session.GCodeResult.Success)
                {
                    return Results.Ok(new
                    {
                        success = false,
                        error = session.GCodeResult.BoundsError?.ToString() ?? "Generation failed.",
                        skippedReport = session.FilterResult.ReportMessage
                    });
                }

                string gcodeToSim = preset.SingleFileWithM0 || session.GCodeResult.PageOutputs.Count == 1
                    ? session.GCodeResult.CombinedGCodeWithM0
                    : session.GCodeResult.PageOutputs[0].GCode;

                GCodeSimulationResult sim = GCodeSimulator.Simulate(
                    gcodeToSim,
                    profile.PenUpCommand,
                    profile.PenDownCommand,
                    profile.DefaultTravelSpeedMmPerSec * 60.0,
                    profile.DefaultDrawSpeedMmPerSec * 60.0);

                return Results.Ok(BuildSuccessPayload(session.LayoutResult, session.GCodeResult, sim, font, preset, session.FilterResult.ReportMessage));
            }
            catch (Exception ex)
            {
                return Results.Ok(new { success = false, error = ex.Message });
            }
        });

        app.MapPost("/api/calibration", (WebCalibrationRequest req) =>
        {
            try
            {
                var (preset, profile, options) = BuildModels(req);
                HersheyFont font = HersheyFont.LoadByName(fontsDir, preset.FontName);

                GCodeGenerationResult cal = string.Equals(req.Mode, "pause-break", StringComparison.OrdinalIgnoreCase)
                    ? GCodeGenerator.GeneratePauseBreakCalibration(font, options)
                    : GCodeGenerator.GenerateCalibrationPage(font, options);

                if (!cal.Success)
                {
                    return Results.Ok(new
                    {
                        success = false,
                        error = cal.BoundsError?.ToString() ?? "Calibration failed."
                    });
                }

                IReadOnlyList<PageLayout> pages = cal.Pages.Count > 0
                    ? cal.Pages
                    : new[] { new PageLayout { PageNumber = 1, Polylines = cal.Polylines, LineCount = 1 } };

                var layout = new PagedLayoutResult
                {
                    Pages = pages,
                    OriginalPointCount = cal.OriginalPointCount,
                    SimplifiedPointCount = cal.SimplifiedPointCount,
                    EffectiveLinePitchMm = TextLayoutEngine.ComputeEffectiveLinePitchMm(font, preset)
                };

                var multi = new MultiPageGCodeResult
                {
                    Success = true,
                    PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = cal.GCode } },
                    CombinedGCodeWithM0 = cal.GCode,
                    OriginalPointCount = cal.OriginalPointCount,
                    SimplifiedPointCount = cal.SimplifiedPointCount
                };

                GCodeSimulationResult sim = GCodeSimulator.Simulate(
                    cal.GCode,
                    profile.PenUpCommand,
                    profile.PenDownCommand,
                    profile.DefaultTravelSpeedMmPerSec * 60.0,
                    profile.DefaultDrawSpeedMmPerSec * 60.0);

                return Results.Ok(BuildSuccessPayload(layout, multi, sim, font, preset, string.Empty));
            }
            catch (Exception ex)
            {
                return Results.Ok(new { success = false, error = ex.Message });
            }
        });

        app.MapPost("/api/home", (WebCalibrationRequest req) =>
        {
            var (_, profile, _) = BuildModels(req);
            bool isReset = string.Equals(req.Mode, "reset", StringComparison.OrdinalIgnoreCase);
            string gcode = isReset
                ? GCodeGenerator.GenerateResetHomeGCode(profile)
                : GCodeGenerator.GenerateSetHomeGCode(profile);
            return Results.Ok(new
            {
                success = true,
                mode = isReset ? "reset" : "set",
                filename = isReset ? "reset_home.gcode" : "set_home.gcode",
                gcode
            });
        });

        app.MapPost("/api/download-gcode", (WebGenerateRequest req) =>
        {
            var (preset, _, options) = BuildModels(req);
            HersheyFont font = HersheyFont.LoadByName(fontsDir, preset.FontName);
            PlotSessionResult session = PlotSessionService.Execute(
                req.Text ?? string.Empty,
                font,
                preset,
                options,
                (IReadOnlyList<DocumentTable>?)req.Tables ?? Array.Empty<DocumentTable>());

            if (!session.GCodeResult.Success)
                return Results.BadRequest(new { error = session.GCodeResult.BoundsError?.ToString() ?? "Generation failed." });

            if (preset.SingleFileWithM0 || session.GCodeResult.PageOutputs.Count <= 1)
            {
                byte[] bytes = Encoding.ASCII.GetBytes(session.GCodeResult.CombinedGCodeWithM0);
                return Results.File(bytes, "text/plain; charset=us-ascii", "3dwriter_output.gcode");
            }

            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (PageGCodeOutput page in session.GCodeResult.PageOutputs)
                {
                    var entry = zip.CreateEntry($"page_{page.PageNumber}.gcode");
                    using var es = entry.Open();
                    byte[] bytes = Encoding.ASCII.GetBytes(page.GCode);
                    es.Write(bytes, 0, bytes.Length);
                }
            }
            return Results.File(ms.ToArray(), "application/zip", "3dwriter_pages.zip");
        });

        string url = Environment.GetEnvironmentVariable("ASPNETCORE_URLS") ?? "http://localhost:5080";
        Console.WriteLine($"3DWriter Web running at {url} (NOT hardware-verified — run Dry run first)");
        app.Run(url);
    }

    private static (PagePreset Preset, MachineProfile Profile, GCodeGenerationOptions Options) BuildModels(WebGenerateRequest req)
    {
        var profile = new MachineProfile
        {
            MaxMachineWidthMm = req.MaxMachineWidthMm ?? 240.0,
            MaxMachineDepthMm = req.MaxMachineDepthMm ?? 300.0,
            PenUpCommand = string.IsNullOrWhiteSpace(req.PenUpCommand) ? "M3 S300" : req.PenUpCommand.Trim(),
            PenDownCommand = string.IsNullOrWhiteSpace(req.PenDownCommand) ? "M3 S650" : req.PenDownCommand.Trim(),
            PenMoveWaitSeconds = req.PenMoveWaitSeconds ?? 0.3,
            PauseCommand = string.IsNullOrWhiteSpace(req.PauseCommand) ? "M0" : req.PauseCommand.Trim(),
            PageBreakCommand = string.IsNullOrWhiteSpace(req.PageBreakCommand) ? "M0" : req.PageBreakCommand.Trim(),
            DefaultTravelSpeedMmPerSec = req.TravelSpeedMmPerSec ?? 120.0,
            DefaultDrawSpeedMmPerSec = req.DrawSpeedMmPerSec ?? 50.0,
            InvertX = req.InvertX,
            InvertY = req.InvertY,
            SwapXY = req.SwapXY,
            AllowNegativeTravel = req.AllowNegativeTravel
        };
        profile.Normalize();

        var preset = new PagePreset
        {
            FontName = string.IsNullOrWhiteSpace(req.FontName) ? "cursive" : req.FontName.Trim(),
            PageWidthMm = req.PageWidthMm ?? 210.0,
            PageHeightMm = req.PageHeightMm ?? 297.0,
            MarginLeftMm = req.MarginLeftMm ?? 20.0,
            MarginRightMm = req.MarginRightMm ?? 20.0,
            MarginTopMm = req.MarginTopMm ?? 20.0,
            MarginBottomMm = req.MarginBottomMm ?? 20.0,
            FontScale = req.FontScale ?? 0.2,
            LineSpacingMm = req.LineSpacingMm ?? 2.0,
            RuledLinePitchMm = req.RuledLinePitchMm ?? 0.0,
            LetterSpacingUnits = req.LetterSpacingUnits ?? 0.0,
            HandwritingVariationPercent = req.HandwritingVariationPercent ?? 0,
            VariationSeed = req.VariationSeed ?? 42,
            SingleFileWithM0 = req.SingleFileWithM0 ?? true,
            DrawTables = req.DrawTables,
            DrawEquations = req.DrawEquations
        };
        preset.Normalize();

        var options = new GCodeGenerationOptions
        {
            Profile = profile,
            PageWidthMm = preset.PageWidthMm,
            PageHeightMm = preset.PageHeightMm,
            OffsetXMm = preset.MarginLeftMm,
            OffsetYMm = preset.MarginTopMm,
            MarginRightMm = preset.MarginRightMm,
            MarginBottomMm = preset.MarginBottomMm,
            FontScale = preset.FontScale,
            LineSpacingUnits = preset.LineSpacingMm,
            LetterSpacingUnits = preset.LetterSpacingUnits,
            TravelSpeedMmPerSec = profile.DefaultTravelSpeedMmPerSec,
            DrawSpeedMmPerSec = profile.DefaultDrawSpeedMmPerSec,
            DryRun = req.DryRun ?? true,
            FontName = preset.FontName,
            AppVersion = "2.0.0-web"
        };

        return (preset, profile, options);
    }

    private static object BuildSuccessPayload(
        PagedLayoutResult layout,
        MultiPageGCodeResult gcode,
        GCodeSimulationResult sim,
        HersheyFont font,
        PagePreset preset,
        string skippedReport)
    {
        var pagesDto = layout.Pages.Select(p =>
        {
            var sb = new StringBuilder();
            foreach (PlotPolyline poly in p.Polylines)
            {
                if (poly.Points.Count < 2) continue;
                sb.Append(FormattableString.Invariant($"M{poly.Points[0].X:0.##},{poly.Points[0].Y:0.##}"));
                for (int i = 1; i < poly.Points.Count; i++)
                    sb.Append(FormattableString.Invariant($"L{poly.Points[i].X:0.##},{poly.Points[i].Y:0.##}"));
            }
            return new
            {
                pageNumber = p.PageNumber,
                svgPath = sb.ToString(),
                strokeCount = p.Polylines.Count
            };
        }).ToList();

        return new
        {
            success = true,
            skippedReport,
            fontHeightMm = Math.Round(font.Height * preset.FontScale, 2),
            effectiveStepMm = Math.Round(layout.EffectiveLinePitchMm, 2),
            originalPoints = layout.OriginalPointCount,
            simplifiedPoints = layout.SimplifiedPointCount,
            pages = pagesDto,
            combinedGCode = gcode.CombinedGCodeWithM0,
            pageGCodes = gcode.PageOutputs.Select(o => new { pageNumber = o.PageNumber, gcode = o.GCode }).ToList(),
            simulation = new
            {
                totalPathLengthMm = Math.Round(sim.TotalPathLengthMm, 1),
                penDownLengthMm = Math.Round(sim.PenDownLengthMm, 1),
                penUpLengthMm = Math.Round(sim.PenUpLengthMm, 1),
                penLiftCount = sim.PenLiftCount,
                penDownCount = sim.PenDownCount,
                pagePauseCount = sim.PagePauseCount,
                estimatedTimeSeconds = Math.Round(sim.EstimatedTimeSeconds, 1),
                minX = Math.Round(sim.MinX, 2),
                maxX = Math.Round(sim.MaxX, 2),
                minY = Math.Round(sim.MinY, 2),
                maxY = Math.Round(sim.MaxY, 2),
                endedWithProgramEnd = sim.EndedWithProgramEnd,
                warnings = sim.Warnings,
                segments = sim.Segments.Select(s => new
                {
                    x1 = Math.Round(s.X1, 2),
                    y1 = Math.Round(s.Y1, 2),
                    x2 = Math.Round(s.X2, 2),
                    y2 = Math.Round(s.Y2, 2),
                    d = s.IsPenDown
                }).ToList()
            }
        };
    }

    private sealed class FontInfoDto
    {
        public string Name { get; set; } = string.Empty;
        public bool IsSimple { get; set; }
        public double HeightUnits { get; set; }
        public string PreviewSvgPath { get; set; } = string.Empty;
        public double PreviewWidth { get; set; }
    }

    private class WebGenerateRequest
    {
        public string? Text { get; set; }
        public string? FontName { get; set; }
        public double? PageWidthMm { get; set; }
        public double? PageHeightMm { get; set; }
        public double? MarginLeftMm { get; set; }
        public double? MarginRightMm { get; set; }
        public double? MarginTopMm { get; set; }
        public double? MarginBottomMm { get; set; }
        public double? FontScale { get; set; }
        public double? LineSpacingMm { get; set; }
        public double? RuledLinePitchMm { get; set; }
        public double? LetterSpacingUnits { get; set; }
        public int? HandwritingVariationPercent { get; set; }
        public int? VariationSeed { get; set; }
        public bool? SingleFileWithM0 { get; set; }
        public bool DrawTables { get; set; }
        public bool DrawEquations { get; set; }
        public bool? DryRun { get; set; }
        public double? MaxMachineWidthMm { get; set; }
        public double? MaxMachineDepthMm { get; set; }
        public string? PenUpCommand { get; set; }
        public string? PenDownCommand { get; set; }
        public double? PenMoveWaitSeconds { get; set; }
        public string? PauseCommand { get; set; }
        public string? PageBreakCommand { get; set; }
        public double? TravelSpeedMmPerSec { get; set; }
        public double? DrawSpeedMmPerSec { get; set; }
        public bool InvertX { get; set; }
        public bool InvertY { get; set; }
        public bool SwapXY { get; set; }
        public bool AllowNegativeTravel { get; set; }
        public List<DocumentTable>? Tables { get; set; }
    }

    private sealed class WebCalibrationRequest : WebGenerateRequest
    {
        public string? Mode { get; set; }
    }
}
