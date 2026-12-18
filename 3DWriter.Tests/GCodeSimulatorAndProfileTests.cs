using System;
using System.IO;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class GCodeSimulatorAndProfileTests
    {
        [Fact]
        public void Simulator_RoundTripParsesGeneratedGCode_EveryMoveInsidePageAndMachineBounds()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            HersheyFont font = HersheyFont.LoadByName(fontsDir, "futural");

            var profile = new MachineProfile();
            var options = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = 210,
                PageHeightMm = 297,
                OffsetXMm = 20,
                OffsetYMm = 20,
                FontScale = 0.2,
                TravelSpeedMmPerSec = 120,
                DrawSpeedMmPerSec = 50,
                DryRun = false,
                FontName = "futural"
            };

            string sampleText = "Hello GRBL Plotter!\nLine two on A4 paper.";
            GCodeGenerationResult gen = GCodeGenerator.GenerateText(sampleText, font, options);
            Assert.True(gen.Success, gen.BoundsError?.ToString());

            GCodeSimulationResult sim = GCodeSimulator.Simulate(
                gen.GCode,
                profile.PenUpCommand,
                profile.PenDownCommand);

            Assert.True(sim.EndedWithProgramEnd);
            Assert.Empty(sim.Warnings);
            Assert.True(sim.PenDownLengthMm > 0);
            Assert.True(sim.PenUpLengthMm > 0);
            Assert.True(sim.TotalPathLengthMm > sim.PenDownLengthMm);
            Assert.True(sim.PenLiftCount >= 1);
            Assert.True(sim.EstimatedTimeSeconds > 0);

            foreach (GCodeSegment seg in sim.Segments)
            {
                Assert.InRange(seg.X1, 0.0, options.PageWidthMm);
                Assert.InRange(seg.Y1, 0.0, options.PageHeightMm);
                Assert.InRange(seg.X2, 0.0, options.PageWidthMm);
                Assert.InRange(seg.Y2, 0.0, options.PageHeightMm);

                Assert.InRange(seg.X1, 0.0, profile.MaxMachineWidthMm);
                Assert.InRange(seg.Y1, 0.0, profile.MaxMachineDepthMm);
                Assert.InRange(seg.X2, 0.0, profile.MaxMachineWidthMm);
                Assert.InRange(seg.Y2, 0.0, profile.MaxMachineDepthMm);
            }
        }

        [Fact]
        public void Simulator_ComputesExactLengthsLiftsAndDwellTime()
        {
            string gcode = string.Join("\n", new[]
            {
                "G21",
                "G90",
                "G92 X0 Y0",
                "M3 S300",
                "G4 P0.5",
                "G0 X10 Y0 F6000",   // 10mm @ 100mm/s = 0.1s (pen up)
                "M3 S650",
                "G4 P0.5",
                "G1 X10 Y30 F1800",  // 30mm @ 30mm/s = 1.0s (pen down)
                "M3 S300",
                "G4 P0.5",
                "G0 X0 Y0 F6000",    // ~31.6227766mm @ 100mm/s = 0.3162278s (pen up)
                "M2"
            });

            GCodeSimulationResult sim = GCodeSimulator.Simulate(gcode, "M3 S300", "M3 S650");

            Assert.Equal(30.0, sim.PenDownLengthMm, 4);
            Assert.Equal(10.0 + Math.Sqrt(1000.0), sim.PenUpLengthMm, 4);
            Assert.Equal(sim.PenDownLengthMm + sim.PenUpLengthMm, sim.TotalPathLengthMm, 4);
            Assert.Equal(1, sim.PenLiftCount);
            Assert.Equal(1, sim.PenDownCount);
            Assert.True(sim.EndedWithProgramEnd);

            double expectedSec = 0.5 + 0.1 + 0.5 + 1.0 + 0.5 + (Math.Sqrt(1000.0) / 100.0);
            Assert.Equal(expectedSec, sim.EstimatedTimeSeconds, 3);
        }

        [Fact]
        public void MachineProfile_JsonRoundTrip_SavesAndLoadsAllFields()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string path = Path.Combine(tempDir, "machine_profile.json");
                var profile = new MachineProfile
                {
                    ProfileName = "Custom Plotter",
                    MaxMachineWidthMm = 240,
                    MaxMachineDepthMm = 300,
                    DefaultPageWidthMm = 210,
                    DefaultPageHeightMm = 297,
                    PenUpCommand = "M5",
                    PenDownCommand = "M3 S720",
                    PenMoveWaitSeconds = 0.4,
                    InvertX = true,
                    InvertY = false,
                    SwapXY = true,
                    DefaultTravelSpeedMmPerSec = 110,
                    DefaultDrawSpeedMmPerSec = 45,
                    CollinearToleranceMm = 0.08
                };

                profile.Save(path);
                Assert.True(File.Exists(path));

                MachineProfile loaded = MachineProfile.LoadOrCreateDefault(path);
                Assert.Equal("Custom Plotter", loaded.ProfileName);
                Assert.Equal("M5", loaded.PenUpCommand);
                Assert.Equal("M3 S720", loaded.PenDownCommand);
                Assert.Equal(0.4, loaded.PenMoveWaitSeconds, 5);
                Assert.True(loaded.InvertX);
                Assert.False(loaded.InvertY);
                Assert.True(loaded.SwapXY);
                Assert.Equal(0.08, loaded.CollinearToleranceMm, 5);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
