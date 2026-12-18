using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class FuzzAndBenchmarkTests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        [Fact]
        public void Fuzz_MixedUnicodeEmojiGreekTabsCrlfAndLongTokens_NeverThrowsAndRespectsBounds()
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
                HandwritingVariationPercent = 25,
                VariationSeed = 123,
                DrawEquations = true
            };

            var opts = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                FontScale = preset.FontScale,
                TravelSpeedMmPerSec = 100,
                DrawSpeedMmPerSec = 50
            };

            string fuzzInput =
                "Tab\there\r\n" +
                "Emoji 🚀🔥🧪 and Greek αβγδεζηθικλμνξοπρστυφχψω!\n" +
                "Equation: x^2 + y_1 = z^(n+1) and H₂O\r\n" +
                new string('W', 160); // long unbroken token requiring mid-word wrap

            PlotSessionResult session = PlotSessionService.Execute(fuzzInput, font, preset, opts);

            Assert.False(session.LayoutResult.HasError, session.LayoutResult.LayoutError?.Reason);
            Assert.True(session.GCodeResult.Success, session.GCodeResult.BoundsError?.ToString());

            foreach (PageGCodeOutput page in session.GCodeResult.PageOutputs)
            {
                GCodeSimulationResult sim = GCodeSimulator.Simulate(page.GCode, profile.PenUpCommand, profile.PenDownCommand);
                Assert.True(sim.EndedWithProgramEnd);
                Assert.All(sim.Segments, s =>
                {
                    Assert.InRange(s.X1, 0, preset.PageWidthMm);
                    Assert.InRange(s.Y1, 0, preset.PageHeightMm);
                    Assert.InRange(s.X2, 0, preset.PageWidthMm);
                    Assert.InRange(s.Y2, 0, preset.PageHeightMm);
                });
            }
        }

        [Fact]
        public void ConfigMigration_OldSchema0Configs_MigrateToSchema1WithSafeDefaults()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_mig_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string profPath = Path.Combine(tempDir, "machine_profile.json");
                File.WriteAllText(profPath, "{\"ProfileName\":\"Legacy 1.6\",\"InvertX\":true}");

                MachineProfile prof = MachineProfile.LoadOrCreateDefault(profPath);
                Assert.Equal(MachineProfile.CurrentSchemaVersion, prof.SchemaVersion);
                Assert.False(prof.AllowNegativeTravel); // safe default on upgrade

                string appPath = Path.Combine(tempDir, "app_settings.json");
                File.WriteAllText(appPath, "{\"DefaultFont\":\"futural\",\"InputText\":\"Private legacy note\"}");

                AppSettings settings = AppSettings.LoadOrCreateDefault(prof, appPath);
                Assert.Equal(AppSettings.CurrentSchemaVersion, settings.SchemaVersion);
                Assert.False(settings.RememberInputText);
                Assert.Equal("Welcome to 3DWriter!", settings.InputText);
                Assert.DoesNotContain("Private legacy note", File.ReadAllText(appPath));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void Benchmark_LargeMultiPageDocument_LayoutsAndGeneratesWithinBudget()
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
                FontScale = 0.18
            };
            var opts = new GCodeGenerationOptions
            {
                Profile = profile,
                PageWidthMm = preset.PageWidthMm,
                PageHeightMm = preset.PageHeightMm,
                OffsetXMm = preset.MarginLeftMm,
                OffsetYMm = preset.MarginTopMm,
                FontScale = preset.FontScale
            };

            string largeText = string.Join("\n", Enumerable.Range(1, 250)
                .Select(i => $"Line {i}: The quick brown fox jumps over the lazy dog 1234567890."));

            var sw = Stopwatch.StartNew();
            PlotSessionResult session = PlotSessionService.Execute(largeText, font, preset, opts);
            sw.Stop();

            Assert.True(session.GCodeResult.Success, session.GCodeResult.BoundsError?.ToString());
            Assert.True(session.LayoutResult.Pages.Count >= 5);
            Assert.True(sw.ElapsedMilliseconds < 5000, $"Expected < 5000 ms, took {sw.ElapsedMilliseconds} ms.");
        }
    }
}
