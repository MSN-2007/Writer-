using System;
using System.IO;
using System.Linq;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class GoldenGCodeTests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        [Fact]
        public void PlotSessionService_EndToEnd_DifferentialSimulatorMatchesExpectedContract()
        {
            HersheyFont font = LoadCursiveFont();
            var profile = new MachineProfile();
            var preset = new PagePreset
            {
                PageWidthMm = 210,
                PageHeightMm = 297,
                MarginLeftMm = 20,
                MarginRightMm = 20,
                MarginTopMm = 20,
                MarginBottomMm = 20,
                FontScale = 0.2,
                DrawEquations = true,
                SingleFileWithM0 = true
            };

            var opts = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                MarginRightMm = preset.MarginRightMm,
                MarginBottomMm = preset.MarginBottomMm,
                FontScale = preset.FontScale,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 50,
                DryRun = false,
                FontName = "cursive"
            };

            PlotSessionResult session = PlotSessionService.Execute(
                "Hello 😀 αβ x^2 + y_1!",
                font,
                preset,
                opts);

            Assert.True(session.FilterResult.SkippedCount >= 3);
            Assert.False(session.LayoutResult.HasError);
            Assert.True(session.GCodeResult.Success, session.GCodeResult.BoundsError?.ToString());

            string gcode = session.GCodeResult.PageOutputs[0].GCode;
            GCodeSimulationResult sim = GCodeSimulator.Simulate(gcode, profile.PenUpCommand, profile.PenDownCommand);

            Assert.True(sim.EndedWithProgramEnd);
            Assert.Empty(sim.Warnings);
            Assert.True(sim.PenDownLengthMm > 0);
            Assert.True(sim.PenLiftCount > 0);
            Assert.True(sim.EstimatedTimeSeconds > 0);

            foreach (GCodeSegment seg in sim.Segments)
            {
                Assert.InRange(seg.X1, 0, preset.PageWidthMm);
                Assert.InRange(seg.Y1, 0, preset.PageHeightMm);
                Assert.InRange(seg.X2, 0, preset.PageWidthMm);
                Assert.InRange(seg.Y2, 0, preset.PageHeightMm);
            }
        }

        [Fact]
        public void PlotSessionService_PlanExportFiles_HandlesSingleMultiAndM0Modes()
        {
            var multi = new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = new[]
                {
                    new PageGCodeOutput { PageNumber = 1, GCode = "P1" },
                    new PageGCodeOutput { PageNumber = 2, GCode = "P2" }
                },
                CombinedGCodeWithM0 = "P1+M0+P2"
            };

            var perPage = PlotSessionService.PlanExportFiles(@"C:\out\letter.gcode", multi, singleFileWithM0: false);
            Assert.Equal(2, perPage.Count);
            Assert.Equal(@"C:\out\letter1.gcode", perPage[0].FilePath);
            Assert.Equal(@"C:\out\letter2.gcode", perPage[1].FilePath);

            var singleM0 = PlotSessionService.PlanExportFiles(@"C:\out\letter.gcode", multi, singleFileWithM0: true);
            Assert.Single(singleM0);
            Assert.Equal(@"C:\out\letter.gcode", singleM0[0].FilePath);
            Assert.Equal("P1+M0+P2", singleM0[0].Content);
        }

        [Fact]
        public void GoldenSnapshot_CalibrationAndDryRun_ContainExactExpectedStructure()
        {
            HersheyFont font = LoadCursiveFont();
            var opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile(),
                PageWidthMm = 210,
                PageHeightMm = 297,
                OffsetXMm = 20,
                OffsetYMm = 20,
                MarginRightMm = 20,
                MarginBottomMm = 20,
                FontScale = 0.2,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 50,
                DryRun = true,
                FontName = "cursive"
            };

            GCodeGenerationResult calDry = GCodeGenerator.GenerateCalibrationPage(font, opts);
            Assert.True(calDry.Success);

            string[] cmds = calDry.GCode
                .Replace("\r\n", "\n")
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim())
                .Where(l => !l.StartsWith(';'))
                .ToArray();

            Assert.Equal("G21", cmds[0]);
            Assert.Equal("G90", cmds[1]);
            Assert.Equal("G92 X0 Y0", cmds[2]);
            Assert.Equal("M3 S300", cmds[3]);
            Assert.Equal("G4 P0.3", cmds[4]);
            Assert.DoesNotContain("M3 S650", cmds);
            Assert.Equal("M2", cmds[^1]);
        }
    }
}
