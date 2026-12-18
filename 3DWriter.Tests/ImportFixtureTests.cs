using System;
using System.IO;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;
using _3DWriter.Core;
using Xunit;

namespace _3DWriter.Tests
{
    public class ImportFixtureTests
    {
        [Fact]
        public void DocumentImporter_ExtractsTextFromRealPdfWithTextLayer()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_pdf_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string pdfPath = Path.Combine(tempDir, "sample.pdf");
                var builder = new PdfDocumentBuilder();
                var page = builder.AddPage(PageSize.A4);
                var font = builder.AddStandard14Font(Standard14Font.Helvetica);
                page.AddText("Hello from real PDF text layer!", 12, new UglyToad.PdfPig.Core.PdfPoint(50, 750), font);
                File.WriteAllBytes(pdfPath, builder.Build());

                DocumentImportResult result = DocumentImporter.ImportFile(pdfPath);

                Assert.True(result.Success, result.Message);
                Assert.True(result.HasTextLayer);
                Assert.Contains("Hello from real PDF text layer!", result.ExtractedText);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void DocumentImporter_RejectsEmptyOrNoTextLayerPdfClearly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_nopdf_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string pdfPath = Path.Combine(tempDir, "blank.pdf");
                var builder = new PdfDocumentBuilder();
                builder.AddPage(PageSize.A4);
                File.WriteAllBytes(pdfPath, builder.Build());

                DocumentImportResult result = DocumentImporter.ImportFile(pdfPath);

                Assert.False(result.Success);
                Assert.False(result.HasTextLayer);
                Assert.Contains("no extractable text layer", result.Message, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }

        [Fact]
        public void DocumentImporter_HandlesMalformedFileAndSizeCapSafely()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "3dwriter_bad_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string badDocx = Path.Combine(tempDir, "corrupt.docx");
                File.WriteAllText(badDocx, "this is not a zip/docx file");
                DocumentImportResult badRes = DocumentImporter.ImportFile(badDocx);
                Assert.False(badRes.Success);
                Assert.Contains("Failed to import", badRes.Message);

                string bigTxt = Path.Combine(tempDir, "big.txt");
                File.WriteAllText(bigTxt, new string('A', 2048));
                DocumentImportResult capRes = DocumentImporter.ImportFile(bigTxt, maxFileSizeBytes: 512);
                Assert.False(capRes.Success);
                Assert.Contains("too large", capRes.Message, StringComparison.OrdinalIgnoreCase);
            }
            finally
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
