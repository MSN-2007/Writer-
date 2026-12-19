using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace _3DWriter.Core
{
    public sealed class GCodeGenerationOptions
    {
        public MachineProfile Profile { get; init; } = new MachineProfile();
        public double PageWidthMm { get; init; } = 210.0;
        public double PageHeightMm { get; init; } = 297.0;
        public double OffsetXMm { get; init; } = 20.0;
        public double OffsetYMm { get; init; } = 20.0;
        public double MarginRightMm { get; init; } = double.NaN;
        public double MarginBottomMm { get; init; } = double.NaN;
        public double FontScale { get; init; } = 0.2;
        public double LineSpacingUnits { get; init; } = 0.0;
        public double LetterSpacingUnits { get; init; } = 0.0;
        public double TravelSpeedMmPerSec { get; init; } = 120.0;
        public double DrawSpeedMmPerSec { get; init; } = 50.0;
        public bool DryRun { get; init; } = false;
        public string FontName { get; init; } = "cursive";
        public string AppVersion { get; init; } = "2.0.0.0";
    }

    public sealed class PageGCodeOutput
    {
        public int PageNumber { get; init; }
        public string GCode { get; init; } = string.Empty;
        public IReadOnlyList<PlotPolyline> Polylines { get; init; } = Array.Empty<PlotPolyline>();
    }

    public sealed class MultiPageGCodeResult
    {
        public bool Success { get; init; }
        public BoundsCheckError? BoundsError { get; init; }
        public IReadOnlyList<PageGCodeOutput> PageOutputs { get; init; } = Array.Empty<PageGCodeOutput>();
        public string CombinedGCodeWithM0 { get; init; } = string.Empty;
        public int OriginalPointCount { get; init; }
        public int SimplifiedPointCount { get; init; }
    }

    public static class GCodeGenerator
    {
        private const double BoundsEpsilon = 1e-6;

        public static GCodeGenerationResult GenerateText(
            string text,
            HersheyFont font,
            GCodeGenerationOptions options)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (options == null) throw new ArgumentNullException(nameof(options));

            (List<PlotPolyline> polylines, int origPoints, int simpPoints) = BuildTextPolylines(text ?? string.Empty, font, options);
            return GenerateFromPolylines(polylines, options, origPoints, simpPoints, text ?? string.Empty);
        }

        public static GCodeGenerationResult GenerateCalibrationPage(
            HersheyFont font,
            GCodeGenerationOptions options)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (options == null) throw new ArgumentNullException(nameof(options));

            (List<PlotPolyline> polylines, int origPoints, int simpPoints) = BuildCalibrationPolylines(font, options);
            return GenerateFromPolylines(polylines, options, origPoints, simpPoints, "Calibration page");
        }

        public static (List<PlotPolyline> Polylines, int OriginalPointCount, int SimplifiedPointCount) BuildTextPolylines(
            string text,
            HersheyFont font,
            GCodeGenerationOptions options,
            double startXOverride = double.NaN,
            double startYOverride = double.NaN)
        {
            List<PlotPolyline> result = new List<PlotPolyline>();
            int origPoints = 0;
            int simpPoints = 0;

            double scale = options.FontScale;
            double charHeight = font.Height * scale;
            double lineSpacing = options.LineSpacingUnits * scale;
            double letterSpacing = options.LetterSpacingUnits * scale;
            double startX = double.IsNaN(startXOverride) ? options.OffsetXMm : startXOverride;
            double startY = double.IsNaN(startYOverride) ? options.OffsetYMm : startYOverride;
            double tolerance = options.Profile.CollinearToleranceMm;

            double accumX = 0;
            double accumY = 0;

            string normalizedText = text.Replace("\r\n", "\n");
            string[] lines = normalizedText.Split('\n');

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                int lineNumber = lineIdx + 1;

                for (int colIdx = 0; colIdx < line.Length; colIdx++)
                {
                    char ch = line[colIdx];
                    int colNumber = colIdx + 1;

                    if (!font.TryGetGlyph(ch, out HersheyGlyph glyph))
                    {
                        continue;
                    }

                    if (ch != ' ' && glyph.Segments.Count > 0)
                    {
                        List<List<PlotPoint>> rawPolylines = glyph.ToPolylines(scale);
                        foreach (List<PlotPoint> raw in rawPolylines)
                        {
                            List<PlotPoint> translated = new List<PlotPoint>(raw.Count);
                            foreach (PlotPoint pt in raw)
                            {
                                translated.Add(new PlotPoint(
                                    startX + accumX + pt.X,
                                    startY + accumY + pt.Y));
                            }

                            origPoints += translated.Count;
                            List<PlotPoint> simplified = StrokeSimplifier.SimplifyPolyline(translated, tolerance);
                            simpPoints += simplified.Count;

                            if (simplified.Count >= 2)
                            {
                                result.Add(new PlotPolyline(
                                    simplified,
                                    lineNumber,
                                    colNumber,
                                    ch,
                                    $"Line {lineNumber}, Char {colNumber} ('{ch}')"));
                            }
                        }
                    }

                    accumX += (glyph.RealWidth * scale) + letterSpacing;
                }

                accumX = 0;
                accumY += charHeight + lineSpacing;
            }

            return (result, origPoints, simpPoints);
        }

        public static (List<PlotPolyline> Polylines, int OriginalPointCount, int SimplifiedPointCount) BuildCalibrationPolylines(
            HersheyFont font,
            GCodeGenerationOptions options)
        {
            List<PlotPolyline> polylines = new List<PlotPolyline>();
            int origPoints = 0;
            int simpPoints = 0;

            double pageW = options.PageWidthMm;
            double pageH = options.PageHeightMm;
            double left = options.OffsetXMm;
            double top = options.OffsetYMm;
            double marginR = double.IsNaN(options.MarginRightMm) ? options.OffsetXMm : options.MarginRightMm;
            double marginB = double.IsNaN(options.MarginBottomMm) ? options.OffsetYMm : options.MarginBottomMm;
            double right = pageW - marginR;
            double bottom = pageH - marginB;

            // 1. Cross/corner mark at origin (0,0) staying inside [0..pageW, 0..pageH]
            double crossLen = Math.Min(10.0, Math.Min(pageW, pageH) / 4.0);
            var originCrossX = new PlotPolyline(
                new[] { new PlotPoint(0, 0), new PlotPoint(crossLen, 0) },
                0, 0, '\0', "Origin cross (X arm)");
            var originCrossY = new PlotPolyline(
                new[] { new PlotPoint(0, 0), new PlotPoint(0, crossLen) },
                0, 0, '\0', "Origin cross (Y arm)");
            polylines.Add(originCrossX);
            polylines.Add(originCrossY);
            origPoints += 4;
            simpPoints += 4;

            // 2. Rectangle at the margins
            var marginRect = new PlotPolyline(
                new[]
                {
                    new PlotPoint(left, top),
                    new PlotPoint(right, top),
                    new PlotPoint(right, bottom),
                    new PlotPoint(left, bottom),
                    new PlotPoint(left, top)
                },
                0, 0, '\0', "Margin rectangle");
            polylines.Add(marginRect);
            origPoints += 5;
            simpPoints += 5;

            // 3. One test line of text inside the margin box
            string calText = $"Calibration {FormatNum(pageW)}x{FormatNum(pageH)}mm ABCabc123";
            double textX = left + 5.0;
            double textY = top + 5.0;
            (List<PlotPolyline> textPolys, int tOrig, int tSimp) = BuildTextPolylines(calText, font, options, textX, textY);
            polylines.AddRange(textPolys);
            origPoints += tOrig;
            simpPoints += tSimp;

            return (polylines, origPoints, simpPoints);
        }

        public static MultiPageGCodeResult GeneratePages(
            PagedLayoutResult layout,
            GCodeGenerationOptions options,
            bool buildCombinedWithM0,
            string? inputSummary = null)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            if (options == null) throw new ArgumentNullException(nameof(options));

            if (layout.LayoutError != null)
            {
                return new MultiPageGCodeResult
                {
                    Success = false,
                    BoundsError = layout.LayoutError,
                    OriginalPointCount = layout.OriginalPointCount,
                    SimplifiedPointCount = layout.SimplifiedPointCount
                };
            }

            List<PageGCodeOutput> pageOutputs = new List<PageGCodeOutput>(layout.Pages.Count);

            foreach (PageLayout page in layout.Pages)
            {
                GCodeGenerationResult pageRes = GenerateFromPolylines(
                    page.Polylines,
                    options,
                    layout.OriginalPointCount,
                    layout.SimplifiedPointCount,
                    $"Page {page.PageNumber} of {layout.Pages.Count}" + (string.IsNullOrEmpty(inputSummary) ? "" : $" | {inputSummary}"));

                if (!pageRes.Success)
                {
                    return new MultiPageGCodeResult
                    {
                        Success = false,
                        BoundsError = pageRes.BoundsError,
                        OriginalPointCount = layout.OriginalPointCount,
                        SimplifiedPointCount = layout.SimplifiedPointCount
                    };
                }

                pageOutputs.Add(new PageGCodeOutput
                {
                    PageNumber = page.PageNumber,
                    GCode = pageRes.GCode,
                    Polylines = page.Polylines
                });
            }

            string combined = string.Empty;
            if (buildCombinedWithM0)
            {
                combined = BuildCombinedM0GCode(layout.Pages, options, inputSummary);
            }

            return new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = pageOutputs,
                CombinedGCodeWithM0 = combined,
                OriginalPointCount = layout.OriginalPointCount,
                SimplifiedPointCount = layout.SimplifiedPointCount
            };
        }

        private static string BuildCombinedM0GCode(
            IReadOnlyList<PageLayout> pages,
            GCodeGenerationOptions options,
            string? inputSummary)
        {
            MachineProfile profile = options.Profile;
            double travelFeed = Math.Max(1.0, Math.Round(options.TravelSpeedMmPerSec * 60.0));
            double drawFeed = Math.Max(1.0, Math.Round(options.DrawSpeedMmPerSec * 60.0));
            string penUp = profile.PenUpCommand.Trim();
            string penDown = profile.PenDownCommand.Trim();
            string dwell = profile.PenMoveWaitSeconds > 0
                ? $"G4 P{FormatNum(profile.PenMoveWaitSeconds)}"
                : string.Empty;
            string pageBreakCmd = string.IsNullOrWhiteSpace(options.Profile.PageBreakCommand) ? "M0" : options.Profile.PageBreakCommand.Trim();

            StringBuilder sb = new StringBuilder();
            AppendHeader(sb, options, travelFeed, drawFeed, penUp, penDown, dwell,
                $"Multi-page ({pages.Count} pages, {pageBreakCmd} pause between pages)" + (string.IsNullOrEmpty(inputSummary) ? "" : $" | {inputSummary}"));

            for (int pIdx = 0; pIdx < pages.Count; pIdx++)
            {
                PageLayout page = pages[pIdx];
                sb.AppendLine($"; === Page {page.PageNumber} of {pages.Count} ===");

                AppendPolylinesBody(sb, page.Polylines, options, travelFeed, drawFeed, penUp, penDown, dwell, out bool isPenDown);

                if (isPenDown)
                {
                    AppendPenCommand(sb, penUp, dwell);
                }

                if (pIdx < pages.Count - 1)
                {
                    sb.AppendLine($"G0 X0 Y0 F{FormatFeed(travelFeed)}");
                    sb.AppendLine("; Swap paper for Page " + (pIdx + 2) + " of " + pages.Count + ", then resume");
                    sb.AppendLine(pageBreakCmd);
                    sb.AppendLine("G92 X0 Y0");
                    AppendPenCommand(sb, penUp, dwell);
                }
            }

            AppendPenCommand(sb, penUp, dwell);
            sb.AppendLine($"G0 X0 Y0 F{FormatFeed(travelFeed)}");
            sb.AppendLine("M2");
            return sb.ToString();
        }

        public static GCodeGenerationResult GenerateFromPolylines(
            IReadOnlyList<PlotPolyline> polylines,
            GCodeGenerationOptions options,
            int originalPointCount = 0,
            int simplifiedPointCount = 0,
            string? inputSummary = null)
        {
            MachineProfile profile = options.Profile;

            // Validate page dimensions
            if (options.PageWidthMm <= 0 || options.PageHeightMm <= 0)
            {
                return new GCodeGenerationResult
                {
                    Success = false,
                    Polylines = polylines,
                    BoundsError = new BoundsCheckError(
                        0, 0, '\0', "Page settings",
                        options.PageWidthMm, options.PageHeightMm,
                        "Page width and height must be positive.")
                };
            }

            if ((profile.InvertX || profile.InvertY) && !profile.AllowNegativeTravel)
            {
                return new GCodeGenerationResult
                {
                    Success = false,
                    Polylines = polylines,
                    BoundsError = new BoundsCheckError(
                        0, 0, '\0', "Axis inversion",
                        0, 0,
                        "Invert X/Y produces negative machine coordinates from G92 X0 Y0. Enable 'Allow Negative Travel' in Machine Profile (only if your GRBL soft limits/rails allow negative travel), or fix motor direction in GRBL ($3).")
                };
            }

            double effectiveMaxW = profile.SwapXY ? profile.MaxMachineDepthMm : profile.MaxMachineWidthMm;
            double effectiveMaxH = profile.SwapXY ? profile.MaxMachineWidthMm : profile.MaxMachineDepthMm;

            if (options.PageWidthMm > effectiveMaxW + BoundsEpsilon ||
                options.PageHeightMm > effectiveMaxH + BoundsEpsilon)
            {
                return new GCodeGenerationResult
                {
                    Success = false,
                    Polylines = polylines,
                    BoundsError = new BoundsCheckError(
                        0, 0, '\0', "Page size",
                        options.PageWidthMm, options.PageHeightMm,
                        $"Page size ({FormatNum(options.PageWidthMm)} x {FormatNum(options.PageHeightMm)} mm) exceeds machine area ({FormatNum(profile.MaxMachineWidthMm)} x {FormatNum(profile.MaxMachineDepthMm)} mm{(profile.SwapXY ? " with Swap X/Y" : "")}).")
                };
            }

            // Bounds check every point in every polyline before emitting any G-code
            BoundsCheckError? error = CheckBounds(polylines, options);
            if (error != null)
            {
                return new GCodeGenerationResult
                {
                    Success = false,
                    Polylines = polylines,
                    BoundsError = error,
                    OriginalPointCount = originalPointCount,
                    SimplifiedPointCount = simplifiedPointCount
                };
            }

            double travelFeed = Math.Max(1.0, Math.Round(options.TravelSpeedMmPerSec * 60.0));
            double drawFeed = Math.Max(1.0, Math.Round(options.DrawSpeedMmPerSec * 60.0));
            string penUp = profile.PenUpCommand.Trim();
            string penDown = profile.PenDownCommand.Trim();
            string dwell = profile.PenMoveWaitSeconds > 0
                ? $"G4 P{FormatNum(profile.PenMoveWaitSeconds)}"
                : string.Empty;

            StringBuilder sb = new StringBuilder();
            AppendHeader(sb, options, travelFeed, drawFeed, penUp, penDown, dwell, inputSummary);

            AppendPolylinesBody(sb, polylines, options, travelFeed, drawFeed, penUp, penDown, dwell, out _);

            // GRBL Footer
            AppendPenCommand(sb, penUp, dwell);
            sb.AppendLine($"G0 X0 Y0 F{FormatFeed(travelFeed)}");
            sb.AppendLine("M2");

            return new GCodeGenerationResult
            {
                Success = true,
                GCode = sb.ToString(),
                Polylines = polylines,
                OriginalPointCount = originalPointCount,
                SimplifiedPointCount = simplifiedPointCount
            };
        }

        public static GCodeGenerationResult GeneratePauseBreakCalibration(HersheyFont font, GCodeGenerationOptions options)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (options == null) throw new ArgumentNullException(nameof(options));

            var preset = new PagePreset
            {
                PageWidthMm = options.PageWidthMm,
                PageHeightMm = options.PageHeightMm,
                MarginLeftMm = options.OffsetXMm,
                MarginRightMm = options.MarginRightMm,
                MarginTopMm = options.OffsetYMm,
                MarginBottomMm = options.MarginBottomMm,
                FontName = options.FontName,
                FontScale = Math.Max(0.05, options.FontScale),
                LineSpacingMm = Math.Max(2.0, options.LineSpacingUnits),
                LetterSpacingUnits = options.LetterSpacingUnits,
                HandwritingVariationPercent = 0,
                VariationSeed = 1
            };

            string pauseCmd = string.IsNullOrWhiteSpace(options.Profile.PauseCommand) ? "M0" : options.Profile.PauseCommand.Trim();
            string breakCmd = string.IsNullOrWhiteSpace(options.Profile.PageBreakCommand) ? "M0" : options.Profile.PageBreakCommand.Trim();
            double marginRight = double.IsNaN(options.MarginRightMm) ? options.OffsetXMm : options.MarginRightMm;
            double marginBottom = double.IsNaN(options.MarginBottomMm) ? options.OffsetYMm : options.MarginBottomMm;
            preset.MarginRightMm = marginRight;
            preset.MarginBottomMm = marginBottom;
            string calText =
                $"1. BEFORE PAUSE ({pauseCmd})\n" +
                "[PAUSE]\n" +
                "2. AFTER PAUSE\n" +
                "[PAGE BREAK]\n" +
                $"3. AFTER PAGE BREAK ({breakCmd})";

            PagedLayoutResult layout = TextLayoutEngine.LayoutText(calText, font, preset, options.Profile.CollinearToleranceMm);
            if (layout.HasError)
                return new GCodeGenerationResult { Success = false, BoundsError = layout.LayoutError };

            MultiPageGCodeResult multi = GeneratePages(layout, options, buildCombinedWithM0: true, inputSummary: "Pause & Break Calibration");
            if (!multi.Success)
            {
                return new GCodeGenerationResult { Success = false, BoundsError = multi.BoundsError };
            }

            var allPolylines = new List<PlotPolyline>();
            foreach (PageLayout p in layout.Pages)
                allPolylines.AddRange(p.Polylines);

            return new GCodeGenerationResult
            {
                Success = true,
                GCode = multi.CombinedGCodeWithM0,
                Polylines = allPolylines,
                Pages = layout.Pages,
                OriginalPointCount = multi.OriginalPointCount,
                SimplifiedPointCount = multi.SimplifiedPointCount
            };
        }

        public static string GenerateSetHomeGCode(MachineProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            string penUp = string.IsNullOrWhiteSpace(profile.PenUpCommand) ? "M3 S300" : profile.PenUpCommand.Trim();
            string dwell = profile.PenMoveWaitSeconds > 0
                ? $"G4 P{FormatNum(profile.PenMoveWaitSeconds)}"
                : string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("; 3DWriter Set Home (sets current pen position as 0,0)");
            sb.AppendLine("G21");
            sb.AppendLine("G90");
            AppendPenCommand(sb, penUp, dwell);
            sb.AppendLine("G92 X0 Y0");
            sb.AppendLine("M2");
            return sb.ToString();
        }

        public static string GenerateResetHomeGCode(MachineProfile profile)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            string penUp = string.IsNullOrWhiteSpace(profile.PenUpCommand) ? "M3 S300" : profile.PenUpCommand.Trim();
            string dwell = profile.PenMoveWaitSeconds > 0
                ? $"G4 P{FormatNum(profile.PenMoveWaitSeconds)}"
                : string.Empty;
            double travelFeed = Math.Max(1.0, profile.DefaultTravelSpeedMmPerSec) * 60.0;

            var sb = new StringBuilder();
            sb.AppendLine("; 3DWriter Reset Home (lifts pen, returns to 0,0, clears G92 offset)");
            sb.AppendLine("G21");
            sb.AppendLine("G90");
            AppendPenCommand(sb, penUp, dwell);
            sb.AppendLine($"G0 X0 Y0 F{FormatFeed(travelFeed)}");
            sb.AppendLine("G92.1");
            sb.AppendLine("M2");
            return sb.ToString();
        }

        private static void AppendHeader(
            StringBuilder sb,
            GCodeGenerationOptions options,
            double travelFeed,
            double drawFeed,
            string penUp,
            string penDown,
            string dwell,
            string? inputSummary)
        {
            MachineProfile profile = options.Profile;
            sb.AppendLine($"; Generated with 3DWriter {options.AppVersion} (GRBL Pen Plotter Fork)");
            sb.AppendLine("; WARNING: Machine defaults are unverified. Run a Dry Run before plotting on paper.");
            sb.AppendLine($"; Profile: {profile.ProfileName}");
            sb.AppendLine($"; Font: {options.FontName} | Scale: {FormatNum(options.FontScale)}");
            sb.AppendLine($"; Page: {FormatNum(options.PageWidthMm)} x {FormatNum(options.PageHeightMm)} mm | Machine Max: {FormatNum(profile.MaxMachineWidthMm)} x {FormatNum(profile.MaxMachineDepthMm)} mm");
            sb.AppendLine($"; Offset: {FormatNum(options.OffsetXMm)}, {FormatNum(options.OffsetYMm)} mm");
            sb.AppendLine($"; Pen Up: {penUp} | Pen Down: {(options.DryRun ? "(suppressed in Dry Run)" : penDown)} | Wait: {FormatNum(profile.PenMoveWaitSeconds)} s");
            sb.AppendLine($"; Axis: InvertX={profile.InvertX}, InvertY={profile.InvertY}, SwapXY={profile.SwapXY}");
            sb.AppendLine($"; Travel: {FormatNum(options.TravelSpeedMmPerSec)} mm/s (F{FormatFeed(travelFeed)}) | Draw: {FormatNum(options.DrawSpeedMmPerSec)} mm/s (F{FormatFeed(drawFeed)})");
            sb.AppendLine($"; Dry run: {(options.DryRun ? "ON" : "OFF")}");
            if (!string.IsNullOrEmpty(inputSummary))
            {
                string safeSummary = inputSummary.Replace("\r\n", "\n").Replace("\n", " | ");
                if (safeSummary.Length > 120) safeSummary = safeSummary.Substring(0, 120) + "...";
                sb.AppendLine($"; Text: {safeSummary}");
            }

            // GRBL Header
            sb.AppendLine("G21");
            sb.AppendLine("G90");
            sb.AppendLine("G92 X0 Y0");
            AppendPenCommand(sb, penUp, dwell);
        }

        private static void AppendPolylinesBody(
            StringBuilder sb,
            IReadOnlyList<PlotPolyline> polylines,
            GCodeGenerationOptions options,
            double travelFeed,
            double drawFeed,
            string penUp,
            string penDown,
            string dwell,
            out bool isPenDown)
        {
            MachineProfile profile = options.Profile;
            isPenDown = false;
            PlotPoint? lastMachinePoint = null;

            foreach (PlotPolyline poly in polylines)
            {
                if (poly.IsPauseMarker)
                {
                    if (isPenDown)
                    {
                        AppendPenCommand(sb, penUp, dwell);
                        isPenDown = false;
                    }

                    if (poly.PauseSeconds.HasValue && poly.PauseSeconds.Value > 0)
                    {
                        sb.AppendLine($"G4 P{FormatNum(poly.PauseSeconds.Value)} ; User pause");
                    }
                    else
                    {
                        string pauseCmd = string.IsNullOrWhiteSpace(profile.PauseCommand) ? "M0" : profile.PauseCommand.Trim();
                        sb.AppendLine($"{pauseCmd} ; User stop/pause");
                    }
                    continue;
                }

                if (poly.Points.Count < 2)
                    continue;

                PlotPoint startMachine = MapToMachine(poly.Points[0], profile);

                bool alreadyAtStart = lastMachinePoint.HasValue &&
                                      lastMachinePoint.Value.DistanceTo(startMachine) <= 1e-4;

                if (!alreadyAtStart)
                {
                    if (isPenDown)
                    {
                        AppendPenCommand(sb, penUp, dwell);
                        isPenDown = false;
                    }

                    sb.AppendLine($"G0 X{FormatNum(startMachine.X)} Y{FormatNum(startMachine.Y)} F{FormatFeed(travelFeed)}");
                }

                if (!options.DryRun && !isPenDown)
                {
                    AppendPenCommand(sb, penDown, dwell);
                    isPenDown = true;
                }

                for (int i = 1; i < poly.Points.Count; i++)
                {
                    PlotPoint ptMachine = MapToMachine(poly.Points[i], profile);
                    sb.AppendLine($"G1 X{FormatNum(ptMachine.X)} Y{FormatNum(ptMachine.Y)} F{FormatFeed(drawFeed)}");
                    lastMachinePoint = ptMachine;
                }
            }
        }

        public static BoundsCheckError? CheckBounds(
            IEnumerable<PlotPolyline> polylines,
            GCodeGenerationOptions options)
        {
            MachineProfile profile = options.Profile;
            double pageW = options.PageWidthMm;
            double pageH = options.PageHeightMm;

            foreach (PlotPolyline poly in polylines)
            {
                if (poly.IsPauseMarker)
                    continue;

                foreach (PlotPoint pt in poly.Points)
                {
                    if (pt.X < -BoundsEpsilon || pt.X > pageW + BoundsEpsilon ||
                        pt.Y < -BoundsEpsilon || pt.Y > pageH + BoundsEpsilon)
                    {
                        return new BoundsCheckError(
                            poly.SourceLineNumber,
                            poly.SourceColumnNumber,
                            poly.SourceChar,
                            poly.SourceLabel,
                            pt.X,
                            pt.Y,
                            $"Coordinate ({FormatNum(pt.X)}, {FormatNum(pt.Y)}) mm is outside page area (0..{FormatNum(pageW)} x 0..{FormatNum(pageH)} mm).");
                    }

                    PlotPoint machinePt = MapToMachine(pt, profile);
                    bool machineXInverted = profile.SwapXY ? profile.InvertY : profile.InvertX;
                    bool machineYInverted = profile.SwapXY ? profile.InvertX : profile.InvertY;

                    double minMX = machineXInverted ? -profile.MaxMachineWidthMm : 0.0;
                    double maxMX = machineXInverted ? 0.0 : profile.MaxMachineWidthMm;
                    double minMY = machineYInverted ? -profile.MaxMachineDepthMm : 0.0;
                    double maxMY = machineYInverted ? 0.0 : profile.MaxMachineDepthMm;

                    if (machinePt.X < minMX - BoundsEpsilon || machinePt.X > maxMX + BoundsEpsilon ||
                        machinePt.Y < minMY - BoundsEpsilon || machinePt.Y > maxMY + BoundsEpsilon)
                    {
                        return new BoundsCheckError(
                            poly.SourceLineNumber,
                            poly.SourceColumnNumber,
                            poly.SourceChar,
                            poly.SourceLabel,
                            pt.X,
                            pt.Y,
                            $"Machine coordinate ({FormatNum(machinePt.X)}, {FormatNum(machinePt.Y)}) mm exceeds machine area ({FormatNum(minMX)}..{FormatNum(maxMX)} x {FormatNum(minMY)}..{FormatNum(maxMY)} mm).");
                    }
                }
            }

            return null;
        }

        public static PlotPoint MapToMachine(PlotPoint pagePoint, MachineProfile profile)
        {
            double x = ClampZero(pagePoint.X);
            double y = ClampZero(pagePoint.Y);

            double tx = profile.InvertX ? -x : x;
            double ty = profile.InvertY ? -y : y;

            return profile.SwapXY
                ? new PlotPoint(ty, tx)
                : new PlotPoint(tx, ty);
        }

        private static double ClampZero(double val) => Math.Abs(val) < 1e-9 ? 0.0 : val;

        private static void AppendPenCommand(StringBuilder sb, string command, string dwell)
        {
            sb.AppendLine(command);
            if (!string.IsNullOrEmpty(dwell))
            {
                sb.AppendLine(dwell);
            }
        }

        public static string FormatNum(double value)
        {
            if (Math.Abs(value) < 0.0005) value = 0.0;
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        public static string FormatFeed(double feedMmPerMin)
        {
            return Math.Round(feedMmPerMin).ToString("0", CultureInfo.InvariantCulture);
        }
    }
}
