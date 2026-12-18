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
    }
}
