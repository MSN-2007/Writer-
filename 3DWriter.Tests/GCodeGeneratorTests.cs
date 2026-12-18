using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class GCodeGeneratorTests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        private static GCodeGenerationOptions CreateDefaultOptions(Action<MachineProfile>? configureProfile = null)
        {
            var profile = new MachineProfile();
            configureProfile?.Invoke(profile);
            return new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = 210,
                PageHeightMm = 297,
                OffsetXMm = 20,
                OffsetYMm = 20,
                FontScale = 0.2,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 45,
                DryRun = false,
                FontName = "cursive"
            };
        }

        [Fact]
        public void GenerateText_EmitsGrblHeaderAndFooter_AndNoPrinterCodes()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = CreateDefaultOptions();

            GCodeGenerationResult result = GCodeGenerator.GenerateText("Hi", font, opts);

            Assert.True(result.Success, result.BoundsError?.ToString());

            string[] lines = result.GCode
                .Replace("\r\n", "\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => !l.StartsWith(";"))
                .ToArray();

            Assert.Equal("G21", lines[0]);
            Assert.Equal("G90", lines[1]);
            Assert.Equal("G92 X0 Y0", lines[2]);
            Assert.Equal("M3 S300", lines[3]);
            Assert.Equal("G4 P0.3", lines[4]);

            Assert.Equal("M2", lines[^1]);
            Assert.Equal("G0 X0 Y0 F6000", lines[^2]);
            Assert.Equal("G4 P0.3", lines[^3]);
            Assert.Equal("M3 S300", lines[^4]);

            string nonComments = string.Join("\n", lines);
            Assert.DoesNotContain("G28", nonComments);
            Assert.DoesNotContain("Z", nonComments);
            Assert.DoesNotContain("M452", nonComments);
            Assert.DoesNotContain("M106", nonComments);
            Assert.DoesNotContain("M107", nonComments);
            Assert.DoesNotContain("M18", nonComments);
        }

        [Fact]
        public void GenerateText_UsesCustomPenCommandsAndDwell_AndOmitsDwellWhenZero()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = CreateDefaultOptions(p =>
            {
                p.PenUpCommand = "M5";
                p.PenDownCommand = "M3 S500";
                p.PenMoveWaitSeconds = 0.25;
            });

            GCodeGenerationResult res = GCodeGenerator.GenerateText("A", font, opts);
            Assert.True(res.Success);
            Assert.Contains("M5\r\nG4 P0.25", res.GCode.Replace("\r\n", "\n").Replace("\n", "\r\n"));
            Assert.Contains("M3 S500\r\nG4 P0.25", res.GCode.Replace("\r\n", "\n").Replace("\n", "\r\n"));

            GCodeGenerationOptions zeroDwellOpts = CreateDefaultOptions(p =>
            {
                p.PenUpCommand = "M5";
                p.PenDownCommand = "M3 S500";
                p.PenMoveWaitSeconds = 0.0;
            });

            GCodeGenerationResult resNoDwell = GCodeGenerator.GenerateText("A", font, zeroDwellOpts);
            Assert.True(resNoDwell.Success);
            Assert.DoesNotContain("G4", resNoDwell.GCode);
        }

        [Fact]
        public void GenerateText_DryRun_NeverLowersPen()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile(),
                PageWidthMm = 210,
                PageHeightMm = 297,
                OffsetXMm = 20,
                OffsetYMm = 20,
                FontScale = 0.2,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 40,
                DryRun = true
            };

            GCodeGenerationResult result = GCodeGenerator.GenerateText("Dry run test", font, opts);
            Assert.True(result.Success);
            Assert.DoesNotContain("M3 S650", result.GCode);

            string[] nonComments = result.GCode
                .Replace("\r\n", "\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Where(l => !l.TrimStart().StartsWith(";"))
                .ToArray();
            Assert.DoesNotContain(nonComments, l => l.Contains("M3 S650"));

            GCodeSimulationResult sim = GCodeSimulator.Simulate(result.GCode, "M3 S300", "M3 S650");
            Assert.Equal(0, sim.PenDownCount);
            Assert.Equal(0.0, sim.PenDownLengthMm, 6);
            Assert.True(sim.PenUpLengthMm > 0);
        }

        [Fact]
        public void GenerateText_ConvertsMmPerSecToMmPerMin()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile(),
                TravelSpeedMmPerSec = 125,
                DrawSpeedMmPerSec = 35,
                DryRun = false
            };

            GCodeGenerationResult result = GCodeGenerator.GenerateText("A", font, opts);
            Assert.True(result.Success);
            Assert.Contains("F7500", result.GCode);
            Assert.Contains("F2100", result.GCode);
        }

        [Fact]
        public void GenerateText_UsesDotDecimalsEvenUnderCommaLocale()
        {
            CultureInfo original = Thread.CurrentThread.CurrentCulture;
            try
            {
                Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

                HersheyFont font = LoadCursiveFont();
                GCodeGenerationOptions opts = CreateDefaultOptions();
                GCodeGenerationResult result = GCodeGenerator.GenerateText("Hello", font, opts);

                Assert.True(result.Success);
                string[] gcodeLines = result.GCode
                    .Replace("\r\n", "\n")
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Where(l => !l.TrimStart().StartsWith(";"))
                    .ToArray();

                Assert.All(gcodeLines, line => Assert.DoesNotContain(",", line));
                Assert.Contains("G4 P0.3", gcodeLines);
            }
            finally
            {
                Thread.CurrentThread.CurrentCulture = original;
            }
        }

        [Fact]
        public void GenerateText_BoundsCheckRefusesOutOfPageAndIdentifiesLineAndChar()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile(),
                PageWidthMm = 210,
                PageHeightMm = 297,
                OffsetXMm = 20,
                OffsetYMm = 20,
                FontScale = 0.5 // large scale so long line exceeds 210mm
            };

            string text = "Short\nThis second line is definitely way too long for A4 width";
            GCodeGenerationResult result = GCodeGenerator.GenerateText(text, font, opts);

            Assert.False(result.Success);
            Assert.Equal(string.Empty, result.GCode);
            Assert.NotNull(result.BoundsError);
            Assert.Equal(2, result.BoundsError!.LineNumber);
            Assert.True(result.BoundsError.ColumnNumber > 1);
            Assert.NotEqual('\0', result.BoundsError.Character);
        }

        [Fact]
        public void GenerateText_BoundsCheckRefusesExceedingMachineArea()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile { MaxMachineWidthMm = 240, MaxMachineDepthMm = 300 },
                PageWidthMm = 250, // exceeds 240mm machine width
                PageHeightMm = 297
            };

            GCodeGenerationResult result = GCodeGenerator.GenerateText("Hi", font, opts);
            Assert.False(result.Success);
            Assert.NotNull(result.BoundsError);
            Assert.Contains("exceeds machine area", result.BoundsError!.Reason);
        }

        [Fact]
        public void GenerateFromPolylines_AxisInvertAndSwap_TransformCoordinatesCorrectly()
        {
            var poly = new PlotPolyline(
                new[] { new PlotPoint(10, 25), new PlotPoint(30, 45) },
                1, 1, 'X', "Test stroke");

            GCodeGenerationOptions opts = CreateDefaultOptions(p =>
            {
                p.InvertX = true;
                p.InvertY = true;
                p.SwapXY = true;
            });

            GCodeGenerationResult result = GCodeGenerator.GenerateFromPolylines(new[] { poly }, opts);
            Assert.True(result.Success, result.BoundsError?.ToString());

            // (10, 25) -> invert (-10, -25) -> swap (-25, -10)
            // (30, 45) -> invert (-30, -45) -> swap (-45, -30)
            Assert.Contains("G0 X-25 Y-10", result.GCode);
            Assert.Contains("G1 X-45 Y-30", result.GCode);
        }

        [Fact]
        public void StrokeSimplifier_MergesCollinearPointsAndPreservesCorners()
        {
            var lineWithJitter = new List<PlotPoint>
            {
                new PlotPoint(0, 0),
                new PlotPoint(5, 0.01),
                new PlotPoint(10, -0.02),
                new PlotPoint(15, 0),
                new PlotPoint(15, 10)
            };

            List<PlotPoint> simplified = StrokeSimplifier.SimplifyPolyline(lineWithJitter, 0.05);

            Assert.Equal(3, simplified.Count);
            Assert.Equal(0, simplified[0].X, 5);
            Assert.Equal(15, simplified[1].X, 5);
            Assert.Equal(0, simplified[1].Y, 5);
            Assert.Equal(15, simplified[2].X, 5);
            Assert.Equal(10, simplified[2].Y, 5);
        }

        [Fact]
        public void GenerateText_HersheyFont_ReducesTinyMovesViaCollinearMerge()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = CreateDefaultOptions();

            GCodeGenerationResult result = GCodeGenerator.GenerateText("The quick brown fox", font, opts);
            Assert.True(result.Success);
            Assert.True(result.SimplifiedPointCount < result.OriginalPointCount,
                $"Expected simplified points ({result.SimplifiedPointCount}) < original ({result.OriginalPointCount}).");
        }

        [Fact]
        public void GenerateCalibrationPage_DrawsOriginMarginsAndText_WithinPageBounds()
        {
            HersheyFont font = LoadCursiveFont();
            GCodeGenerationOptions opts = CreateDefaultOptions();

            GCodeGenerationResult result = GCodeGenerator.GenerateCalibrationPage(font, opts);
            Assert.True(result.Success, result.BoundsError?.ToString());

            GCodeSimulationResult sim = GCodeSimulator.Simulate(
                result.GCode,
                opts.Profile.PenUpCommand,
                opts.Profile.PenDownCommand);

            Assert.True(sim.EndedWithProgramEnd);
            Assert.True(sim.PenDownLengthMm > 500); // includes margin rectangle + origin + text
            Assert.All(sim.Segments, seg =>
            {
                Assert.InRange(seg.X1, 0, opts.PageWidthMm);
                Assert.InRange(seg.Y1, 0, opts.PageHeightMm);
                Assert.InRange(seg.X2, 0, opts.PageWidthMm);
                Assert.InRange(seg.Y2, 0, opts.PageHeightMm);
            });
        }
    }
}
