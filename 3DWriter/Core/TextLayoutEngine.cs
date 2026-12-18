using System;
using System.Collections.Generic;

namespace _3DWriter.Core
{
    public sealed class PageLayout
    {
        public int PageNumber { get; init; }
        public IReadOnlyList<PlotPolyline> Polylines { get; init; } = Array.Empty<PlotPolyline>();
        public int LineCount { get; init; }
    }

    public sealed class PagedLayoutResult
    {
        public IReadOnlyList<PageLayout> Pages { get; init; } = Array.Empty<PageLayout>();
        public int OriginalPointCount { get; init; }
        public int SimplifiedPointCount { get; init; }
        public double EffectiveLinePitchMm { get; init; }
    }

    public static class TextLayoutEngine
    {
        private readonly struct SourceChar
        {
            public SourceChar(char ch, int lineNumber, int columnNumber)
            {
                Char = ch;
                LineNumber = lineNumber;
                ColumnNumber = columnNumber;
            }

            public char Char { get; }
            public int LineNumber { get; }
            public int ColumnNumber { get; }
        }

        public static double ComputeEffectiveLinePitchMm(HersheyFont font, PagePreset preset)
        {
            if (preset.RuledLinePitchMm > 0)
                return preset.RuledLinePitchMm;

            double charHeight = font.Height * preset.FontScale;
            return Math.Max(0.5, charHeight + preset.LineSpacingMm);
        }

        public static PagedLayoutResult LayoutText(
            string text,
            HersheyFont font,
            PagePreset preset,
            double collinearToleranceMm)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (preset == null) throw new ArgumentNullException(nameof(preset));

            double scale = preset.FontScale;
            double charHeight = font.Height * scale;
            double letterSpacingMm = preset.LetterSpacingUnits * scale;
            double linePitchMm = ComputeEffectiveLinePitchMm(font, preset);

            double printableWidth = Math.Max(1.0, preset.PageWidthMm - preset.MarginLeftMm - preset.MarginRightMm);
            double maxBaselineTopY = preset.PageHeightMm - preset.MarginBottomMm - charHeight;

            // Step 1: Word-wrap text into physical lines preserving 1-based source line/col metadata
            List<List<SourceChar>> wrappedLines = WrapTextToWidth(
                text ?? string.Empty,
                font,
                scale,
                letterSpacingMm,
                printableWidth);

            // Step 2: Paginate wrapped lines and generate polylines per page
            List<PageLayout> pages = new List<PageLayout>();
            List<PlotPolyline> currentPagePolylines = new List<PlotPolyline>();
            double cursorY = preset.MarginTopMm;
            int currentPageLines = 0;
            int origPoints = 0;
            int simpPoints = 0;

            Random rng = new Random(preset.VariationSeed);

            foreach (List<SourceChar> lineChars in wrappedLines)
            {
                if (currentPageLines > 0 && cursorY > maxBaselineTopY + 1e-6)
                {
                    pages.Add(new PageLayout
                    {
                        PageNumber = pages.Count + 1,
                        Polylines = currentPagePolylines,
                        LineCount = currentPageLines
                    });
                    currentPagePolylines = new List<PlotPolyline>();
                    cursorY = preset.MarginTopMm;
                    currentPageLines = 0;
                }

                double cursorX = preset.MarginLeftMm;
                foreach (SourceChar sc in lineChars)
                {
                    if (!font.TryGetGlyph(sc.Char, out HersheyGlyph glyph))
                        continue;

                    double glyphWidthMm = glyph.RealWidth * scale;

                    if (sc.Char != ' ' && glyph.Segments.Count > 0)
                    {
                        List<List<PlotPoint>> rawPolylines = glyph.ToPolylines(scale);
                        if (preset.HandwritingVariationPercent > 0)
                        {
                            rawPolylines = HandwritingVariation.ApplyLetterVariation(
                                rawPolylines,
                                glyphWidthMm,
                                charHeight,
                                preset.HandwritingVariationPercent,
                                rng);
                        }

                        foreach (List<PlotPoint> raw in rawPolylines)
                        {
                            List<PlotPoint> translated = new List<PlotPoint>(raw.Count);
                            foreach (PlotPoint pt in raw)
                            {
                                translated.Add(new PlotPoint(cursorX + pt.X, cursorY + pt.Y));
                            }

                            origPoints += translated.Count;
                            List<PlotPoint> simplified = StrokeSimplifier.SimplifyPolyline(translated, collinearToleranceMm);
                            simpPoints += simplified.Count;

                            if (simplified.Count >= 2)
                            {
                                currentPagePolylines.Add(new PlotPolyline(
                                    simplified,
                                    sc.LineNumber,
                                    sc.ColumnNumber,
                                    sc.Char,
                                    $"Line {sc.LineNumber}, Char {sc.ColumnNumber} ('{sc.Char}')"));
                            }
                        }
                    }

                    cursorX += glyphWidthMm + letterSpacingMm;
                }

                cursorY += linePitchMm;
                currentPageLines++;
            }

            if (currentPagePolylines.Count > 0 || pages.Count == 0)
            {
                pages.Add(new PageLayout
                {
                    PageNumber = pages.Count + 1,
                    Polylines = currentPagePolylines,
                    LineCount = currentPageLines
                });
            }

            return new PagedLayoutResult
            {
                Pages = pages,
                OriginalPointCount = origPoints,
                SimplifiedPointCount = simpPoints,
                EffectiveLinePitchMm = linePitchMm
            };
        }

        private static List<List<SourceChar>> WrapTextToWidth(
            string text,
            HersheyFont font,
            double scale,
            double letterSpacingMm,
            double maxWidthMm)
        {
            List<List<SourceChar>> result = new List<List<SourceChar>>();
            string normalized = text.Replace("\r\n", "\n");
            string[] paragraphs = normalized.Split('\n');

            for (int pIdx = 0; pIdx < paragraphs.Length; pIdx++)
            {
                string para = paragraphs[pIdx];
                int lineNumber = pIdx + 1;

                if (para.Length == 0)
                {
                    result.Add(new List<SourceChar>());
                    continue;
                }

                // Tokenize paragraph into words and spaces while tracking exact column numbers
                List<List<SourceChar>> tokens = TokenizeParagraph(para, lineNumber);
                List<SourceChar> currentLine = new List<SourceChar>();
                double currentWidth = 0.0;

                foreach (List<SourceChar> token in tokens)
                {
                    bool isSpaceToken = token.Count > 0 && token[0].Char == ' ';
                    double tokenWidth = MeasureWidth(token, font, scale, letterSpacingMm);

                    if (isSpaceToken)
                    {
                        // Skip leading spaces on a wrapped line
                        if (currentLine.Count == 0)
                            continue;

                        if (currentWidth + tokenWidth <= maxWidthMm + 1e-6)
                        {
                            currentLine.AddRange(token);
                            currentWidth += tokenWidth;
                        }
                        else
                        {
                            // Wrap after spaces rather than carrying space to next line
                            result.Add(currentLine);
                            currentLine = new List<SourceChar>();
                            currentWidth = 0.0;
                        }
                        continue;
                    }

                    // Non-space word token
                    if (currentLine.Count > 0 && currentWidth + tokenWidth > maxWidthMm + 1e-6)
                    {
                        TrimTrailingSpaces(currentLine);
                        result.Add(currentLine);
                        currentLine = new List<SourceChar>();
                        currentWidth = 0.0;
                    }

                    if (tokenWidth <= maxWidthMm + 1e-6)
                    {
                        currentLine.AddRange(token);
                        currentWidth += tokenWidth;
                    }
                    else
                    {
                        // Word itself exceeds maxWidthMm: split mid-word character by character
                        foreach (SourceChar sc in token)
                        {
                            double charAdvance = MeasureCharAdvance(sc.Char, font, scale, letterSpacingMm);
                            if (currentLine.Count > 0 && currentWidth + charAdvance > maxWidthMm + 1e-6)
                            {
                                result.Add(currentLine);
                                currentLine = new List<SourceChar>();
                                currentWidth = 0.0;
                            }
                            currentLine.Add(sc);
                            currentWidth += charAdvance;
                        }
                    }
                }

                TrimTrailingSpaces(currentLine);
                if (currentLine.Count > 0 || result.Count == 0)
                {
                    result.Add(currentLine);
                }
            }

            return result;
        }

        private static List<List<SourceChar>> TokenizeParagraph(string paragraph, int lineNumber)
        {
            List<List<SourceChar>> tokens = new List<List<SourceChar>>();
            List<SourceChar>? current = null;
            bool? currentIsSpace = null;

            for (int i = 0; i < paragraph.Length; i++)
            {
                char ch = paragraph[i] == '\t' ? ' ' : paragraph[i];
                bool isSpace = ch == ' ';

                if (current == null || currentIsSpace != isSpace)
                {
                    current = new List<SourceChar>();
                    tokens.Add(current);
                    currentIsSpace = isSpace;
                }

                current.Add(new SourceChar(ch, lineNumber, i + 1));
            }

            return tokens;
        }

        private static double MeasureWidth(List<SourceChar> chars, HersheyFont font, double scale, double letterSpacingMm)
        {
            double width = 0.0;
            foreach (SourceChar sc in chars)
            {
                width += MeasureCharAdvance(sc.Char, font, scale, letterSpacingMm);
            }
            return width;
        }

        private static double MeasureCharAdvance(char ch, HersheyFont font, double scale, double letterSpacingMm)
        {
            if (!font.TryGetGlyph(ch, out HersheyGlyph glyph))
                return 0.0;

            return (glyph.RealWidth * scale) + letterSpacingMm;
        }

        private static void TrimTrailingSpaces(List<SourceChar> line)
        {
            while (line.Count > 0 && line[line.Count - 1].Char == ' ')
            {
                line.RemoveAt(line.Count - 1);
            }
        }
    }
}
