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
    public class Phase4And5Tests
    {
        private static HersheyFont LoadCursiveFont()
        {
            string fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");
            return HersheyFont.LoadByName(fontsDir, "cursive");
        }

        [Fact]
        public void EquationParser_ParsesSuperscriptsSubscriptsAndFiltersGreek()
        {
            var runs = EquationParser.ParseLine("x^2 + α + y_1 = z^(n+1)", 1);

            Assert.DoesNotContain(runs, r => CharacterFilter.IsGreekCodePoint(r.Char));
            Assert.Contains(runs, r => r.Char == '2' && r.Mode == ScriptMode.Superscript);
            Assert.Contains(runs, r => r.Char == '1' && r.Mode == ScriptMode.Subscript);
            Assert.Contains(runs, r => r.Char == 'n' && r.Mode == ScriptMode.Superscript);
            Assert.Contains(runs, r => r.Char == '+' && r.Mode == ScriptMode.Superscript);
        }

        [Fact]
        public void EquationParser_HandlesUnicodeScriptsAndMarkerWhenDisabled()
        {
            var runs = EquationParser.ParseLine("H₂O + x²", 1);
            Assert.Contains(runs, r => r.Char == '2' && r.Mode == ScriptMode.Subscript);
            Assert.Contains(runs, r => r.Char == '2' && r.Mode == ScriptMode.Superscript);

            string replaced = EquationParser.ReplaceWithMarker("Value x^2 is ready");
            Assert.Equal("Value [EQ] is ready", replaced);
        }

        [Fact]
        public void TextLayoutEngine_DrawEquations_OffUsesMarker_OnDrawsRaisedSuperscript()
        {
            HersheyFont font = LoadCursiveFont();
            var presetOff = new PagePreset
            {
                PageWidthMm = 210,
                PageHeightMm = 297,
                MarginLeftMm = 20,
                MarginRightMm = 20,
                MarginTopMm = 20,
                MarginBottomMm = 20,
                FontScale = 0.2,
                DrawEquations = false
            };

            var presetOn = presetOff.Clone();
            presetOn.DrawEquations = true;

            PagedLayoutResult offLayout = TextLayoutEngine.LayoutText("x^2", font, presetOff, 0.05);
            PagedLayoutResult onLayout = TextLayoutEngine.LayoutText("x^2", font, presetOn, 0.05);

            var offChars = offLayout.Pages[0].Polylines.Select(p => p.SourceChar).Distinct().ToList();
            Assert.Contains('[', offChars);
            Assert.Contains('E', offChars);
            Assert.Contains('Q', offChars);
            Assert.Contains(']', offChars);

            // When DrawEquations is ON, '2' should be rendered above the baseline top of 'x'
            double minYOfX = onLayout.Pages[0].Polylines.Where(p => p.SourceChar == 'x').SelectMany(p => p.Points).Min(p => p.Y);
            double minYOf2 = onLayout.Pages[0].Polylines.Where(p => p.SourceChar == '2').SelectMany(p => p.Points).Min(p => p.Y);
            Assert.True(minYOf2 < minYOfX, $"Expected superscript '2' (minY={minYOf2}) to sit higher than 'x' (minY={minYOfX}).");
        }

        [Fact]
        public void DocumentImporter_And_TextLayoutEngine_DrawDocxTableGridAndCells_FilterGreek()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_tbl_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string docxPath = Path.Combine(tempDir, "table.docx");
                using (WordprocessingDocument doc = WordprocessingDocument.Create(docxPath, WordprocessingDocumentType.Document))
                {
                    MainDocumentPart main = doc.AddMainDocumentPart();
                    var table = new Table(
                        new TableRow(
                            new TableCell(new Paragraph(new Run(new Text("Col A")))),
                            new TableCell(new Paragraph(new Run(new Text("Col α"))))),
                        new TableRow(
                            new TableCell(new Paragraph(new Run(new Text("10")))),
                            new TableCell(new Paragraph(new Run(new Text("20"))))));

                    main.Document = new Document(new Body(
                        new Paragraph(new Run(new Text("Intro line"))),
                        table));
                }

                DocumentImportResult imported = DocumentImporter.ImportFile(docxPath);
                Assert.True(imported.Success);
                Assert.Single(imported.Tables);
                Assert.Equal(2, imported.Tables[0].Rows.Count);
                Assert.Equal(2, imported.Tables[0].ColumnCount);

                HersheyFont font = LoadCursiveFont();
                var presetTableOn = new PagePreset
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

                PagedLayoutResult layout = TextLayoutEngine.LayoutText(
                    imported.ExtractedText,
                    font,
                    presetTableOn,
                    0.05,
                    imported.Tables);

                Assert.Contains(layout.Pages[0].Polylines, p => p.SourceLabel == "Table border");
                Assert.DoesNotContain(layout.Pages[0].Polylines, p => CharacterFilter.IsGreekCodePoint(p.SourceChar));

                var presetTableOff = presetTableOn.Clone();
                presetTableOff.DrawTables = false;
                PagedLayoutResult plainLayout = TextLayoutEngine.LayoutText(
                    imported.ExtractedText,
                    font,
                    presetTableOff,
                    0.05,
                    imported.Tables);

                Assert.DoesNotContain(plainLayout.Pages[0].Polylines, p => p.SourceLabel == "Table border");
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
