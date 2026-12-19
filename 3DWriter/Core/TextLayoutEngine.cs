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
        public BoundsCheckError? LayoutError { get; init; }
        public bool HasError => LayoutError != null;
    }

    public static class TextLayoutEngine
    {
        private readonly struct SourceChar
        {
            public SourceChar(char ch, ScriptMode mode, int lineNumber, int columnNumber)
            {
                Char = ch;
                Mode = mode;
                LineNumber = lineNumber;
                ColumnNumber = columnNumber;
            }

            public char Char { get; }
            public ScriptMode Mode { get; }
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
            double collinearToleranceMm,
            IReadOnlyList<DocumentTable>? tables = null)
        {
            if (font == null) throw new ArgumentNullException(nameof(font));
            if (preset == null) throw new ArgumentNullException(nameof(preset));

            if (preset.FontScale <= 0)
            {
                return new PagedLayoutResult
                {
                    LayoutError = new BoundsCheckError(0, 0, '\0', "Font Scale", 0, 0, "Font scale must be greater than 0.")
                };
            }

            if (preset.RuledLinePitchMm == 0 && preset.LineSpacingMm < 0)
            {
                return new PagedLayoutResult
                {
                    LayoutError = new BoundsCheckError(0, 0, '\0', "Line Gap", 0, 0, "Line gap cannot be negative.")
                };
            }

            if (preset.LetterSpacingUnits < -5.0 || preset.LetterSpacingUnits > 50.0)
            {
                return new PagedLayoutResult
                {
                    LayoutError = new BoundsCheckError(0, 0, '\0', "Letter Spacing", 0, 0, "Letter spacing must be between -5 and 50 units.")
                };
            }

            double scale = preset.FontScale;
            double charHeight = font.Height * scale;
            double letterSpacingMm = preset.LetterSpacingUnits * scale;
            double linePitchMm = ComputeEffectiveLinePitchMm(font, preset);

            double printableWidth = preset.PageWidthMm - preset.MarginLeftMm - preset.MarginRightMm;
            double printableHeight = preset.PageHeightMm - preset.MarginTopMm - preset.MarginBottomMm;
            if (printableWidth < 1.0 || printableHeight < 1.0)
            {
                return new PagedLayoutResult
                {
                    LayoutError = new BoundsCheckError(0, 0, '\0', "Page Margins", 0, 0,
                        "Margins leave less than 1 mm of printable width or height.")
                };
            }

            double maxBaselineTopY = preset.PageHeightMm - preset.MarginBottomMm - charHeight;

            string normalized = (text ?? string.Empty).Replace("\r\n", "\n");
            string[] paragraphs = normalized.Split('\n');

            // Build lookup of table anchor lines when DrawTables is enabled
            Dictionary<int, DocumentTable> tableByStartLine = new Dictionary<int, DocumentTable>();
            HashSet<int> tableCoveredLines = new HashSet<int>();
            if (preset.DrawTables && tables != null && tables.Count > 0)
            {
                foreach (DocumentTable tbl in tables)
                {
                    if (tbl.Rows.Count > 0 && tbl.ColumnCount > 0)
                    {
                        tableByStartLine[tbl.AnchorLineIndex] = tbl;
                        for (int r = 0; r < tbl.Rows.Count; r++)
                        {
                            tableCoveredLines.Add(tbl.AnchorLineIndex + r);
                        }
                    }
                }
            }

            List<PageLayout> pages = new List<PageLayout>();
            List<PlotPolyline> currentPagePolylines = new List<PlotPolyline>();
            double cursorY = preset.MarginTopMm;
            int currentPageLines = 0;
            int origPoints = 0;
            int simpPoints = 0;
            Random rng = new Random(preset.VariationSeed);

            void FlushPage()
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

            void EmitGlyphRun(
                SourceChar sc,
                double cursorX,
                double baselineTopY,
                ref int oPts,
                ref int sPts)
            {
                if (!font.TryGetGlyph(sc.Char, out HersheyGlyph glyph))
                    return;

                if (sc.Char == ' ' || glyph.Segments.Count == 0)
                    return;

                double gScale = sc.Mode == ScriptMode.Normal
                    ? scale
                    : scale * EquationParser.ScriptScaleFactor;
                double yShift = sc.Mode switch
                {
                    ScriptMode.Superscript => charHeight * EquationParser.SuperscriptYOffsetFactor,
                    ScriptMode.Subscript => charHeight * EquationParser.SubscriptYOffsetFactor,
                    _ => 0.0
                };

                double glyphWidthMm = glyph.RealWidth * gScale;
                double glyphHeightMm = font.Height * gScale;

                List<List<PlotPoint>> rawPolylines = glyph.ToPolylines(gScale);
                if (preset.HandwritingVariationPercent > 0)
                {
                    rawPolylines = HandwritingVariation.ApplyLetterVariation(
                        rawPolylines,
                        glyphWidthMm,
                        glyphHeightMm,
                        preset.HandwritingVariationPercent,
                        rng);
                }

                foreach (List<PlotPoint> raw in rawPolylines)
                {
                    List<PlotPoint> translated = new List<PlotPoint>(raw.Count);
                    foreach (PlotPoint pt in raw)
                    {
                        translated.Add(new PlotPoint(cursorX + pt.X, baselineTopY + yShift + pt.Y));
                    }

                    oPts += translated.Count;
                    List<PlotPoint> simplified = StrokeSimplifier.SimplifyPolyline(translated, collinearToleranceMm);
                    sPts += simplified.Count;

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

            for (int pIdx = 0; pIdx < paragraphs.Length; pIdx++)
            {
                if (tableByStartLine.TryGetValue(pIdx, out DocumentTable? table))
                {
                    int colCount = table.ColumnCount;
                    double colWidth = printableWidth / colCount;
                    double cellPadX = Math.Min(2.0, colWidth * 0.08);
                    double cellPadY = 1.5;
                    double cellInnerWidth = Math.Max(1.0, colWidth - 2 * cellPadX);

                    for (int rIdx = 0; rIdx < table.Rows.Count; rIdx++)
                    {
                        IReadOnlyList<string> row = table.Rows[rIdx];
                        List<List<List<SourceChar>>> wrappedCells = new List<List<List<SourceChar>>>(colCount);
                        int maxCellLines = 1;

                        for (int cIdx = 0; cIdx < colCount; cIdx++)
                        {
                            string rawCell = cIdx < row.Count ? row[cIdx] : string.Empty;
                            // Filter Greek letters and unsupported characters inside table cells
                            string filteredCell = CharacterFilter.Filter(rawCell, font).FilteredText;
                            if (!preset.DrawEquations && EquationParser.ContainsEquationSyntax(filteredCell))
                            {
                                filteredCell = EquationParser.ReplaceWithMarker(filteredCell);
                            }

                            var cellLines = new List<List<SourceChar>>();
                            string[] cellParas = filteredCell.Replace("\r\n", "\n").Split('\n');
                            foreach (string cp in cellParas)
                            {
                                cellLines.AddRange(WrapParagraphToWidth(
                                    cp,
                                    pIdx + rIdx + 1,
                                    font,
                                    scale,
                                    letterSpacingMm,
                                    cellInnerWidth,
                                    preset.DrawEquations));
                            }

                            wrappedCells.Add(cellLines);
                            if (cellLines.Count > maxCellLines)
                                maxCellLines = cellLines.Count;
                        }

                        double rowHeight = Math.Max(linePitchMm + cellPadY, (maxCellLines * linePitchMm) + cellPadY);
                        if (rowHeight > printableHeight + 1e-6)
                        {
                            return new PagedLayoutResult
                            {
                                EffectiveLinePitchMm = linePitchMm,
                                LayoutError = new BoundsCheckError(
                                    pIdx + rIdx + 1,
                                    0,
                                    '\0',
                                    $"Table row {rIdx + 1}",
                                    0,
                                    rowHeight,
                                    $"Table row {rIdx + 1} requires {GCodeGenerator.FormatNum(rowHeight)} mm height, which exceeds printable page height ({GCodeGenerator.FormatNum(printableHeight)} mm). Reduce font size, line pitch, or cell text.")
                            };
                        }

                        if (currentPageLines > 0 && cursorY + rowHeight > preset.PageHeightMm - preset.MarginBottomMm + 1e-6)
                        {
                            FlushPage();
                        }

                        double tableLeft = preset.MarginLeftMm;
                        double rowTop = cursorY;
                        double rowBottom = Math.Min(rowTop + rowHeight, preset.PageHeightMm - preset.MarginBottomMm);

                        // Top border of row (and bottom border)
                        AddLinePolyline(currentPagePolylines, tableLeft, rowTop, tableLeft + printableWidth, rowTop, pIdx + rIdx + 1, "Table border", ref origPoints, ref simpPoints);
                        AddLinePolyline(currentPagePolylines, tableLeft, rowBottom, tableLeft + printableWidth, rowBottom, pIdx + rIdx + 1, "Table border", ref origPoints, ref simpPoints);

                        // Vertical column borders + cell text
                        for (int cIdx = 0; cIdx <= colCount; cIdx++)
                        {
                            double x = tableLeft + cIdx * colWidth;
                            AddLinePolyline(currentPagePolylines, x, rowTop, x, rowBottom, pIdx + rIdx + 1, "Table border", ref origPoints, ref simpPoints);

                            if (cIdx < colCount)
                            {
                                double textY = rowTop + cellPadY * 0.5;
                                foreach (var lineChars in wrappedCells[cIdx])
                                {
                                    double textX = x + cellPadX;
                                    foreach (SourceChar sc in lineChars)
                                    {
                                        EmitGlyphRun(sc, textX, textY, ref origPoints, ref simpPoints);
                                        textX += MeasureCharAdvance(sc, font, scale, letterSpacingMm);
                                    }
                                    textY += linePitchMm;
                                }
                            }
                        }

                        cursorY = rowBottom;
                        currentPageLines += maxCellLines;
                    }

                    cursorY += linePitchMm * 0.35;
                    continue;
                }

                if (tableCoveredLines.Contains(pIdx))
                {
                    continue;
                }

                string para = paragraphs[pIdx];
                int lineNumber = pIdx + 1;
                string trimmedPara = para.Trim();

                if (trimmedPara.Equals("[PAGE BREAK]", StringComparison.OrdinalIgnoreCase))
                {
                    FlushPage();
                    continue;
                }

                if (TryParsePauseMarker(trimmedPara, out double? pauseSeconds))
                {
                    currentPagePolylines.Add(PlotPolyline.CreatePause(lineNumber, pauseSeconds));
                    continue;
                }

                string[] pageSegments = para.Split('\f');
                for (int segIdx = 0; segIdx < pageSegments.Length; segIdx++)
                {
                    if (segIdx > 0)
                    {
                        FlushPage();
                    }

                    string segment = pageSegments[segIdx];
                    if (segment.Length == 0)
                    {
                        if (segIdx == 0 && pageSegments.Length == 1)
                        {
                            if (currentPageLines > 0 && cursorY > maxBaselineTopY + 1e-6)
                                FlushPage();
                            cursorY += linePitchMm;
                            currentPageLines++;
                        }
                        continue;
                    }

                    string effectivePara = segment;
                    if (!preset.DrawEquations && EquationParser.ContainsEquationSyntax(segment))
                    {
                        effectivePara = EquationParser.ReplaceWithMarker(segment);
                    }

                    List<List<SourceChar>> wrappedLines = WrapParagraphToWidth(
                        effectivePara,
                        lineNumber,
                        font,
                        scale,
                        letterSpacingMm,
                        printableWidth,
                        preset.DrawEquations);

                    foreach (List<SourceChar> lineChars in wrappedLines)
                    {
                        if (currentPageLines > 0 && cursorY > maxBaselineTopY + 1e-6)
                        {
                            FlushPage();
                        }

                        double cursorX = preset.MarginLeftMm;
                        foreach (SourceChar sc in lineChars)
                        {
                            EmitGlyphRun(sc, cursorX, cursorY, ref origPoints, ref simpPoints);
                            cursorX += MeasureCharAdvance(sc, font, scale, letterSpacingMm);
                        }

                        cursorY += linePitchMm;
                        currentPageLines++;
                    }
                }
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

        private static void AddLinePolyline(
            List<PlotPolyline> target,
            double x1,
            double y1,
            double x2,
            double y2,
            int lineNumber,
            string label,
            ref int origPoints,
            ref int simpPoints)
        {
            target.Add(new PlotPolyline(
                new[] { new PlotPoint(x1, y1), new PlotPoint(x2, y2) },
                lineNumber,
                0,
                '\0',
                label));
            origPoints += 2;
            simpPoints += 2;
        }

        private static List<List<SourceChar>> WrapParagraphToWidth(
            string paragraph,
            int lineNumber,
            HersheyFont font,
            double scale,
            double letterSpacingMm,
            double maxWidthMm,
            bool parseEquations)
        {
            List<List<SourceChar>> result = new List<List<SourceChar>>();
            if (string.IsNullOrEmpty(paragraph))
            {
                result.Add(new List<SourceChar>());
                return result;
            }

            List<SourceChar> stream = new List<SourceChar>(paragraph.Length);
            if (parseEquations && EquationParser.ContainsEquationSyntax(paragraph))
            {
                foreach (var run in EquationParser.ParseLine(paragraph, lineNumber))
                {
                    if (!EquationParser.IsGreek(run.Char))
                        stream.Add(new SourceChar(run.Char, run.Mode, run.SourceLine, run.SourceColumn));
                }
            }
            else
            {
                for (int i = 0; i < paragraph.Length; i++)
                {
                    char ch = paragraph[i] == '\t' ? ' ' : paragraph[i];
                    if (!EquationParser.IsGreek(ch))
                        stream.Add(new SourceChar(ch, ScriptMode.Normal, lineNumber, i + 1));
                }
            }

            List<List<SourceChar>> tokens = TokenizeStream(stream);
            List<SourceChar> currentLine = new List<SourceChar>();
            double currentWidth = 0.0;

            foreach (List<SourceChar> token in tokens)
            {
                bool isSpaceToken = token.Count > 0 && token[0].Char == ' ' && token[0].Mode == ScriptMode.Normal;
                double tokenWidth = MeasureWidth(token, font, scale, letterSpacingMm);

                if (isSpaceToken)
                {
                    if (currentLine.Count == 0)
                        continue;

                    if (currentWidth + tokenWidth <= maxWidthMm + 1e-6)
                    {
                        currentLine.AddRange(token);
                        currentWidth += tokenWidth;
                    }
                    else
                    {
                        result.Add(currentLine);
                        currentLine = new List<SourceChar>();
                        currentWidth = 0.0;
                    }
                    continue;
                }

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
                    foreach (SourceChar sc in token)
                    {
                        double charAdvance = MeasureCharAdvance(sc, font, scale, letterSpacingMm);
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

            return result;
        }

        private static List<List<SourceChar>> TokenizeStream(List<SourceChar> stream)
        {
            List<List<SourceChar>> tokens = new List<List<SourceChar>>();
            List<SourceChar>? current = null;
            bool? currentIsSpace = null;

            foreach (SourceChar sc in stream)
            {
                bool isSpace = sc.Char == ' ' && sc.Mode == ScriptMode.Normal;
                if (current == null || currentIsSpace != isSpace)
                {
                    current = new List<SourceChar>();
                    tokens.Add(current);
                    currentIsSpace = isSpace;
                }
                current.Add(sc);
            }

            return tokens;
        }

        private static double MeasureWidth(List<SourceChar> chars, HersheyFont font, double scale, double letterSpacingMm)
        {
            double width = 0.0;
            foreach (SourceChar sc in chars)
            {
                width += MeasureCharAdvance(sc, font, scale, letterSpacingMm);
            }
            return width;
        }

        private static double MeasureCharAdvance(SourceChar sc, HersheyFont font, double scale, double letterSpacingMm)
        {
            if (!font.TryGetGlyph(sc.Char, out HersheyGlyph glyph))
                return 0.0;

            double gScale = sc.Mode == ScriptMode.Normal
                ? scale
                : scale * EquationParser.ScriptScaleFactor;
            return (glyph.RealWidth * gScale) + (sc.Mode == ScriptMode.Normal ? letterSpacingMm : letterSpacingMm * 0.5);
        }

        private static void TrimTrailingSpaces(List<SourceChar> line)
        {
            while (line.Count > 0 && line[line.Count - 1].Char == ' ' && line[line.Count - 1].Mode == ScriptMode.Normal)
            {
                line.RemoveAt(line.Count - 1);
            }
        }

        private static bool TryParsePauseMarker(string trimmedLine, out double? pauseSeconds)
        {
            pauseSeconds = null;
            if (string.IsNullOrEmpty(trimmedLine))
                return false;

            if (trimmedLine.Equals("[PAUSE]", StringComparison.OrdinalIgnoreCase) ||
                trimmedLine.Equals("[STOP]", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (trimmedLine.StartsWith("[PAUSE ", StringComparison.OrdinalIgnoreCase) &&
                trimmedLine.EndsWith("]", StringComparison.Ordinal))
            {
                string inner = trimmedLine.Substring(7, trimmedLine.Length - 8).Trim();
                if (inner.EndsWith("s", StringComparison.OrdinalIgnoreCase))
                    inner = inner.Substring(0, inner.Length - 1).Trim();

                if (double.TryParse(inner, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double sec) && sec > 0)
                {
                    pauseSeconds = sec;
                    return true;
                }
            }

            return false;
        }
    }
}
