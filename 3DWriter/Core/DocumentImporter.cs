using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace _3DWriter.Core
{
    public sealed class DocumentTable
    {
        public int AnchorLineIndex { get; init; } // 0-based line index in ExtractedText where the table starts
        public IReadOnlyList<IReadOnlyList<string>> Rows { get; init; } = Array.Empty<IReadOnlyList<string>>();
        public int ColumnCount => Rows.Count == 0 ? 0 : Rows.Max(r => r.Count);
    }

    public sealed class DocumentImportResult
    {
        public bool Success { get; init; }
        public string ExtractedText { get; init; } = string.Empty;
        public IReadOnlyList<DocumentTable> Tables { get; init; } = Array.Empty<DocumentTable>();
        public bool HasTextLayer { get; init; } = true;
        public string Message { get; init; } = string.Empty;
    }

    public static class DocumentImporter
    {
        public const long DefaultMaxFileSizeBytes = 20L * 1024 * 1024; // 20 MB cap

        public static DocumentImportResult ImportFile(string filePath, long maxFileSizeBytes = DefaultMaxFileSizeBytes)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return new DocumentImportResult
                {
                    Success = false,
                    HasTextLayer = false,
                    Message = $"File not found: {filePath}"
                };
            }

            long fileLength = new FileInfo(filePath).Length;
            if (maxFileSizeBytes > 0 && fileLength > maxFileSizeBytes)
            {
                return new DocumentImportResult
                {
                    Success = false,
                    HasTextLayer = false,
                    Message = $"File '{Path.GetFileName(filePath)}' is too large ({fileLength / (1024.0 * 1024.0):0.1} MB). Maximum allowed size is {maxFileSizeBytes / (1024.0 * 1024.0):0.1} MB."
                };
            }

            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            try
            {
                return ext switch
                {
                    ".txt" => ImportTxt(filePath),
                    ".docx" => ImportDocx(filePath),
                    ".pdf" => ImportPdf(filePath),
                    _ => new DocumentImportResult
                    {
                        Success = false,
                        HasTextLayer = false,
                        Message = $"Unsupported file type '{ext}'. Supported formats: .txt, .docx, .pdf"
                    }
                };
            }
            catch (Exception ex)
            {
                return new DocumentImportResult
                {
                    Success = false,
                    HasTextLayer = false,
                    Message = $"Failed to import '{Path.GetFileName(filePath)}': {ex.Message}"
                };
            }
        }

        private static DocumentImportResult ImportTxt(string filePath)
        {
            string content = File.ReadAllText(filePath);
            return new DocumentImportResult
            {
                Success = true,
                ExtractedText = content.Replace("\r\n", "\n").Replace("\n", Environment.NewLine),
                HasTextLayer = true
            };
        }

        private static DocumentImportResult ImportDocx(string filePath)
        {
            using FileStream fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using WordprocessingDocument doc = WordprocessingDocument.Open(fs, false);
            Body? body = doc.MainDocumentPart?.Document?.Body;
            if (body == null)
            {
                return new DocumentImportResult
                {
                    Success = true,
                    ExtractedText = string.Empty,
                    HasTextLayer = false,
                    Message = "The DOCX document has no body text."
                };
            }

            StringBuilder sb = new StringBuilder();
            List<DocumentTable> tables = new List<DocumentTable>();
            int lineIndex = 0;

            foreach (var element in body.ChildElements)
            {
                if (element is Paragraph p)
                {
                    string pText = ExtractParagraphText(p).Replace("\r\n", "\n");
                    string[] pLines = pText.Split('\n');
                    foreach (string pl in pLines)
                    {
                        sb.AppendLine(pl);
                        lineIndex++;
                    }
                }
                else if (element is Table tbl)
                {
                    int startLine = lineIndex;
                    List<IReadOnlyList<string>> rows = new List<IReadOnlyList<string>>();

                    foreach (TableRow row in tbl.Elements<TableRow>())
                    {
                        var cellTexts = row.Elements<TableCell>()
                            .Select(c => string.Join("\n", c.Elements<Paragraph>().Select(ExtractParagraphText))
                                .Replace("\r\n", "\n")
                                .Trim())
                            .ToList();
                        rows.Add(cellTexts);

                        // Flatten newlines in the plain-text representation so each row occupies exactly 1 line,
                        // keeping AnchorLineIndex aligned with multi-line cells and subsequent tables.
                        var singleLineCells = cellTexts.Select(t => t.Replace('\n', ' '));
                        sb.AppendLine(string.Join(" | ", singleLineCells));
                        lineIndex++;
                    }

                    if (rows.Count > 0)
                    {
                        tables.Add(new DocumentTable
                        {
                            AnchorLineIndex = startLine,
                            Rows = rows
                        });
                    }
                }
            }

            string text = sb.ToString().TrimEnd('\r', '\n');
            return new DocumentImportResult
            {
                Success = true,
                ExtractedText = text,
                Tables = tables,
                HasTextLayer = !string.IsNullOrWhiteSpace(text)
            };
        }

        private static string ExtractParagraphText(Paragraph paragraph)
        {
            StringBuilder sb = new StringBuilder();
            foreach (var run in paragraph.Elements<Run>())
            {
                foreach (var child in run.ChildElements)
                {
                    if (child is Text t)
                        sb.Append(t.Text);
                    else if (child is TabChar)
                        sb.Append(' ');
                    else if (child is Break)
                        sb.AppendLine();
                }
            }
            return sb.ToString();
        }

        private static DocumentImportResult ImportPdf(string filePath)
        {
            using PdfDocument pdf = PdfDocument.Open(filePath);
            StringBuilder sb = new StringBuilder();
            bool anyText = false;

            foreach (Page page in pdf.GetPages())
            {
                string pageText = ContentOrderTextExtractor.GetText(page);
                if (string.IsNullOrWhiteSpace(pageText))
                {
                    pageText = page.Text ?? string.Empty;
                }

                if (!string.IsNullOrWhiteSpace(pageText))
                {
                    anyText = true;
                    if (sb.Length > 0)
                        sb.AppendLine();
                    sb.AppendLine(pageText.Trim());
                }
            }

            if (!anyText)
            {
                return new DocumentImportResult
                {
                    Success = false,
                    ExtractedText = string.Empty,
                    HasTextLayer = false,
                    Message = "This PDF has no extractable text layer (it appears to be scanned or image-only). OCR is not supported yet."
                };
            }

            string normalized = sb.ToString().TrimEnd('\r', '\n')
                .Replace("\r\n", "\n")
                .Replace("\n", Environment.NewLine);

            return new DocumentImportResult
            {
                Success = true,
                ExtractedText = normalized,
                Tables = Array.Empty<DocumentTable>(), // PDF tables are always treated as plain text
                HasTextLayer = true
            };
        }
    }
}
