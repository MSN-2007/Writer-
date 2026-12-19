using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace _3DWriter.Core
{
    public readonly struct HersheySegment
    {
        public HersheySegment(double x1, double y1, double x2, double y2)
        {
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
        }

        public double X1 { get; }
        public double Y1 { get; }
        public double X2 { get; }
        public double Y2 { get; }
    }

    public sealed class HersheyGlyph
    {
        public HersheyGlyph(char character, double width, double realWidth, IReadOnlyList<HersheySegment> segments)
        {
            Character = character;
            Width = width;
            RealWidth = realWidth;
            Segments = segments;
        }

        public char Character { get; }
        public double Width { get; }
        public double RealWidth { get; }
        public IReadOnlyList<HersheySegment> Segments { get; }

        /// <summary>
        /// Chains connected segments into continuous polylines in scaled mm coordinates.
        /// </summary>
        public List<List<PlotPoint>> ToPolylines(double scale)
        {
            List<List<PlotPoint>> polylines = new List<List<PlotPoint>>();
            if (Segments.Count == 0)
                return polylines;

            const double eps = 1e-5;
            List<PlotPoint>? current = null;

            foreach (HersheySegment seg in Segments)
            {
                double x1 = seg.X1 * scale;
                double y1 = seg.Y1 * scale;
                double x2 = seg.X2 * scale;
                double y2 = seg.Y2 * scale;

                if (current != null)
                {
                    PlotPoint last = current[current.Count - 1];
                    if (Math.Abs(last.X - x1) <= eps && Math.Abs(last.Y - y1) <= eps)
                    {
                        current.Add(new PlotPoint(x2, y2));
                        continue;
                    }
                }

                current = new List<PlotPoint>
                {
                    new PlotPoint(x1, y1),
                    new PlotPoint(x2, y2)
                };
                polylines.Add(current);
            }

            return polylines;
        }
    }

    public sealed class HersheyFont
    {
        public const string DefaultPreviewSentence = "The quick brown fox jumps over the lazy dog";
        public static readonly IReadOnlyList<string> SimpleFontNames = new[] { "cursive", "futural", "scripts", "timesi", "timesr" };

        private readonly Dictionary<char, HersheyGlyph> _glyphs = new Dictionary<char, HersheyGlyph>();

        public string Name { get; }
        public int CharCount { get; }
        public double Height { get; }
        public string FontMap { get; }

        public string GetPreviewSentence(string? preferred = null)
        {
            string candidate = string.IsNullOrWhiteSpace(preferred) ? DefaultPreviewSentence : preferred!;
            int drawable = 0;
            foreach (char c in candidate)
            {
                if (c != ' ' && _glyphs.TryGetValue(c, out HersheyGlyph? g) && g.Segments.Count > 0)
                    drawable++;
            }

            if (drawable >= 5)
                return candidate;

            // Fallback for symbol-only fonts whose FontMap doesn't cover standard Latin letters
            var sb = new System.Text.StringBuilder();
            foreach (char c in FontMap)
            {
                if (c != ' ' && _glyphs.TryGetValue(c, out HersheyGlyph? g) && g.Segments.Count > 0)
                {
                    if (sb.Length > 0) sb.Append(' ');
                    sb.Append(c);
                    if (sb.Length >= 48) break;
                }
            }

            return sb.Length > 0 ? sb.ToString() : candidate;
        }

        public HersheyFont(string name, int charCount, double height, string fontMap, IEnumerable<HersheyGlyph> glyphs)
        {
            Name = name;
            CharCount = charCount;
            Height = height;
            FontMap = fontMap;
            foreach (HersheyGlyph glyph in glyphs)
            {
                _glyphs[glyph.Character] = glyph;
            }
        }

        public bool TryGetGlyph(char c, out HersheyGlyph glyph) => _glyphs.TryGetValue(c, out glyph!);

        public bool CanDraw(char c) => _glyphs.ContainsKey(c);

        public static HersheyFont LoadByName(string fontsDirectory, string fontName)
        {
            string path = Path.Combine(fontsDirectory, fontName + ".cmf");
            return LoadFromFile(path, fontName);
        }

        public static HersheyFont LoadFromFile(string cmfPath, string? fontName = null)
        {
            if (!File.Exists(cmfPath))
                throw new FileNotFoundException($"Font file not found: {cmfPath}", cmfPath);

            string name = fontName ?? Path.GetFileNameWithoutExtension(cmfPath);
            string[] lines = File.ReadAllLines(cmfPath);
            if (lines.Length < 3)
                throw new InvalidDataException($"Invalid .cmf font file (too few lines): {cmfPath}");

            int.TryParse(lines[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int charCount);
            double.TryParse(lines[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double height);
            string fontMap = lines[2];

            List<HersheyGlyph> glyphs = new List<HersheyGlyph>();
            int glyphLineIndex = 0;

            for (int i = 3; i < lines.Length && glyphLineIndex < fontMap.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                string[] parts = line.Split(',');
                double[] values = new double[parts.Length];
                for (int idx = 0; idx < parts.Length; idx++)
                {
                    double.TryParse(parts[idx].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out values[idx]);
                }

                double width = values.Length > 0 ? values[0] : 0;
                double realWidth = values.Length > 1 ? values[1] : 0;
                int segCount = values.Length > 3 ? (values.Length - 3) / 4 : 0;

                List<HersheySegment> segments = new List<HersheySegment>(segCount);
                char ch = fontMap[glyphLineIndex];

                // Index 0 (' ') is space — no pen strokes
                if (ch != ' ')
                {
                    for (int s = 0; s < segCount; s++)
                    {
                        int baseIdx = 3 + (s * 4);
                        segments.Add(new HersheySegment(
                            values[baseIdx],
                            values[baseIdx + 1],
                            values[baseIdx + 2],
                            values[baseIdx + 3]));
                    }
                }

                glyphs.Add(new HersheyGlyph(ch, width, realWidth, segments));
                glyphLineIndex++;
            }

            return new HersheyFont(name, charCount, height, fontMap, glyphs);
        }
    }
}
