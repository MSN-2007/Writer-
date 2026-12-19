using System;
using System.IO;
using System.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class HardeningTests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        [Fact]
        public void EquationParser_PlainTextUnderscores_AreNotTreatedAsSubscripts()
        {
            string[] plainSamples =
            {
                "Open my_file_name now",
                "Set MAX_VALUE to 10",
                "Check test_1 and part_2",
                "Path a_b_c stays intact"
            };

            foreach (string sample in plainSamples)
            {
                Assert.False(EquationParser.ContainsEquationSyntax(sample), $"False positive on: {sample}");
                Assert.Equal(sample, EquationParser.ReplaceWithMarker(sample));

                var runs = EquationParser.ParseLine(sample, 1);
                Assert.All(runs, r => Assert.Equal(ScriptMode.Normal, r.Mode));
                Assert.Equal(sample, new string(runs.Select(r => r.Char).ToArray()));
            }
        }

        [Fact]
        public void EquationParser_ValidMathSubscripts_StillDetected()
        {
            Assert.True(EquationParser.ContainsEquationSyntax("x_1 + y_2 = z_i"));
            Assert.True(EquationParser.ContainsEquationSyntax("a_(n+1)"));

            var runs = EquationParser.ParseLine("x_1 + y_i", 1);
            Assert.Contains(runs, r => r.Char == '1' && r.Mode == ScriptMode.Subscript);
            Assert.Contains(runs, r => r.Char == 'i' && r.Mode == ScriptMode.Subscript);
        }

        [Fact]
        public void DocumentImporter_MultiLineDocxCells_KeepSubsequentTableAnchorsAccurate()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_mltbl_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string docxPath = Path.Combine(tempDir, "multi_tables.docx");
                using (WordprocessingDocument doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
                {
                    MainDocumentPart main = doc.AddMainDocumentPart();
                    var table1 = new Table(
                        new TableRow(
                            new TableCell(
                                new Paragraph(new Run(new Text("Row1 LineA"))),
                                new Paragraph(new Run(new Text("Row1 LineB")))),
                            new TableCell(new Paragraph(new Run(new Text("Cell2"))))));

                    var table2 = new Table(
                        new TableRow(
                            new TableCell(new Paragraph(new Run(new Text("T2A")))),
                            new TableCell(new Paragraph(new Run(new Text("T2B"))))));

                    main.Document = new Document(new Body(
                        new Paragraph(new Run(new Text("Header"))),
                        table1,
                        new Paragraph(new Run(new Text("Between tables"))),
                        table2));
                }

                DocumentImportResult imported = DocumentImporter.ImportFile(docxPath);
                Assert.True(imported.Success);
                Assert.Equal(2, imported.Tables.Count);
                Assert.Equal(1, imported.Tables[0].AnchorLineIndex);
                Assert.Equal(3, imported.Tables[1].AnchorLineIndex);

                HersheyFont font = LoadCursiveFont();
                var preset = new PagePreset
                {
                    PageWidthMm = 210,
                    PageHeightMm = 297,
                    MarginLeftMm = 20,
                    MarginRightMm = 20,
                    MarginTopMm = 20,
                    MarginBottomMm = 20,
                    FontScale = 0.2,
                    DrawTables = true
                };

                PagedLayoutResult layout = TextLayoutEngine.LayoutText(imported.ExtractedText, font, preset, 0.05, imported.Tables);
                Assert.False(layout.HasError, layout.LayoutError?.Reason);
                // Both tables must render grid borders (4 borders per 1-row table = 8+ border polylines)
                int borderCount = layout.Pages[0].Polylines.Count(p => p.SourceLabel == "Table border");
                Assert.True(borderCount >= 8, $"Expected borders for both tables, got {borderCount}.");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void TextLayoutEngine_TallTableRow_ReturnsClearLayoutError()
        {
            HersheyFont font = LoadCursiveFont();
            var table = new DocumentTable
            {
                AnchorLineIndex = 0,
                Rows = new[]
                {
                    new[] { string.Join(" ", Enumerable.Repeat("tall", 40)) }
                }
            };

            var preset = new PagePreset
            {
                PageWidthMm = 80,
                PageHeightMm = 50,
                MarginLeftMm = 10,
                MarginRightMm = 10,
                MarginTopMm = 10,
                MarginBottomMm = 10,
                FontScale = 0.25,
                RuledLinePitchMm = 10.0,
                DrawTables = true
            };

            PagedLayoutResult layout = TextLayoutEngine.LayoutText("tall row", font, preset, 0.05, new[] { table });
            Assert.True(layout.HasError);
            Assert.NotNull(layout.LayoutError);
            Assert.Contains("exceeds printable page height", layout.LayoutError!.Reason);
        }

        [Fact]
        public void Simulator_WarnsOnUnsupportedGCodeFeaturesAndMissingM2()
        {
            string gcode = string.Join("\n", new[]
            {
                "G20",
                "G91",
                "G28 X Y",
                "G0 Z15 F3000",
                "G2 X10 Y10 I5 J0 F1200",
                "M106",
                "G1 X20 Y20 F1200"
            });

            GCodeSimulationResult sim = GCodeSimulator.Simulate(gcode, "M3 S300", "M3 S650");

            Assert.False(sim.EndedWithProgramEnd);
            Assert.Contains(sim.Warnings, w => w.Contains("G20"));
            Assert.Contains(sim.Warnings, w => w.Contains("G91"));
            Assert.Contains(sim.Warnings, w => w.Contains("G28"));
            Assert.Contains(sim.Warnings, w => w.Contains("Z-axis"));
            Assert.Contains(sim.Warnings, w => w.Contains("Arc command G2"));
            Assert.Contains(sim.Warnings, w => w.Contains("Unrecognized M106"));
            Assert.Contains(sim.Warnings, w => w.Contains("Missing M2/M30"));
        }

        [Fact]
        public void MachineProfile_RecoversFromBackupWhenPrimaryCorrupted()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_cfg_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string path = Path.Combine(tempDir, "machine_profile.json");
                var p1 = new MachineProfile { PenUpCommand = "M5", PenDownCommand = "M3 S700" };
                p1.Save(path);

                // Second save creates .bak of p1
                p1.PenDownCommand = "M3 S750";
                p1.Save(path);
                Assert.True(File.Exists(path + ".bak"));

                // Corrupt primary file
                File.WriteAllText(path, "{ invalid json !!!");

                MachineProfile recovered = MachineProfile.LoadOrCreateDefault(path);
                Assert.Equal("M3 S700", recovered.PenDownCommand);
                Assert.True(File.Exists(path + ".corrupt"));
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AppSettings_DarkTheme_RoundTrips()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_theme_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string path = Path.Combine(tempDir, "app_settings.json");
                var profile = new MachineProfile();

                var settings = new AppSettings { DarkTheme = true };
                settings.Save(path);

                AppSettings loaded = AppSettings.LoadOrCreateDefault(profile, path);
                Assert.True(loaded.DarkTheme);

                settings.DarkTheme = false;
                settings.Save(path);
                loaded = AppSettings.LoadOrCreateDefault(profile, path);
                Assert.False(loaded.DarkTheme);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void AppSettings_PrivacyDefault_DoesNotPersistInputTextUnlessEnabled()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_priv_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string path = Path.Combine(tempDir, "app_settings.json");
                var profile = new MachineProfile();

                var settings = new AppSettings
                {
                    RememberInputText = false,
                    InputText = "Secret private document contents"
                };
                settings.Save(path);

                string rawJson = File.ReadAllText(path);
                Assert.DoesNotContain("Secret private document contents", rawJson);

                AppSettings loaded = AppSettings.LoadOrCreateDefault(profile, path);
                Assert.False(loaded.RememberInputText);
                Assert.Equal("Welcome to 3DWriter!", loaded.InputText);

                // Opt-in persists text
                loaded.RememberInputText = true;
                loaded.InputText = "Saved opt-in text";
                loaded.Save(path);

                AppSettings loadedOptIn = AppSettings.LoadOrCreateDefault(profile, path);
                Assert.True(loadedOptIn.RememberInputText);
                Assert.Equal("Saved opt-in text", loadedOptIn.InputText);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void GCodeGenerator_InvertWithoutAllowNegativeTravel_IsRefused()
        {
            var poly = new PlotPolyline(
                new[] { new PlotPoint(10, 10), new PlotPoint(20, 20) },
                1, 1, 'A', "Test");

            var opts = new GCodeGenerationOptions
            {
                Profile = new MachineProfile { InvertX = true, AllowNegativeTravel = false },
                PageWidthMm = 210,
                PageHeightMm = 297
            };

            GCodeGenerationResult res = GCodeGenerator.GenerateFromPolylines(new[] { poly }, opts);
            Assert.False(res.Success);
            Assert.NotNull(res.BoundsError);
            Assert.Contains("Allow Negative Travel", res.BoundsError!.Reason);
        }

        [Fact]
        public void Simulator_SupportsG4S_AndStopsAtM2OrM30()
        {
            string gcode = string.Join("\n", new[]
            {
                "G21",
                "G90",
                "G92 X0 Y0",
                "M3 S650",
                "G4 S1.5",
                "G1 X10 Y0 F600", // 10mm @ 10mm/s = 1.0s
                "M2",
                "G1 X50 Y0 F600"  // must be ignored after M2
            });

            GCodeSimulationResult sim = GCodeSimulator.Simulate(gcode, "M3 S300", "M3 S650");

            Assert.True(sim.EndedWithProgramEnd);
            Assert.Equal(10.0, sim.PenDownLengthMm, 4);
            Assert.Equal(2.5, sim.EstimatedTimeSeconds, 3);
            Assert.Contains(sim.Warnings, w => w.Contains("ignored"));
        }

        [Fact]
        public void AppSettings_LoadOrCreateDefault_ScrubsLeakedInputTextOnDiskWhenRememberIsFalse()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_scrub_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string path = Path.Combine(tempDir, "app_settings.json");
                File.WriteAllText(path, "{\"RememberInputText\":false,\"InputText\":\"Old leaked text\"}");

                AppSettings loaded = AppSettings.LoadOrCreateDefault(new MachineProfile(), path);
                Assert.Equal("Welcome to 3DWriter!", loaded.InputText);

                string diskAfterLoad = File.ReadAllText(path);
                Assert.DoesNotContain("Old leaked text", diskAfterLoad);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void TextLayoutEngine_And_Normalize_RejectAndClampInvalidSpacing()
        {
            HersheyFont font = LoadCursiveFont();

            var negGapPreset = new PagePreset { LineSpacingMm = -2.0, RuledLinePitchMm = 0 };
            PagedLayoutResult negGapRes = TextLayoutEngine.LayoutText("Hello", font, negGapPreset, 0.05);
            Assert.True(negGapRes.HasError);
            Assert.Contains("Line gap", negGapRes.LayoutError!.Reason);

            var badLetPreset = new PagePreset { LetterSpacingUnits = -20.0 };
            PagedLayoutResult badLetRes = TextLayoutEngine.LayoutText("Hello", font, badLetPreset, 0.05);
            Assert.True(badLetRes.HasError);
            Assert.Contains("Letter spacing", badLetRes.LayoutError!.Reason);

            negGapPreset.Normalize();
            badLetPreset.Normalize();
            Assert.Equal(0.0, negGapPreset.LineSpacingMm);
            Assert.Equal(-5.0, badLetPreset.LetterSpacingUnits);
        }
    }
}
