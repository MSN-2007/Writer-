using System;
using System.Collections.Generic;

namespace _3DWriter.Core
{
    public static class HandwritingVariation
    {
        /// <summary>
        /// Applies deterministic per-letter position, size, slant, and baseline jitter.
        /// Coordinates are local to the glyph's bounding box [0..charWidth, 0..charHeight].
        /// </summary>
        public static List<List<PlotPoint>> ApplyLetterVariation(
            IReadOnlyList<List<PlotPoint>> rawPolylines,
            double charWidth,
            double charHeight,
            int variationPercent,
            Random rng)
        {
            if (variationPercent <= 0 || rawPolylines.Count == 0)
            {
                var copy = new List<List<PlotPoint>>(rawPolylines.Count);
                foreach (var p in rawPolylines)
                    copy.Add(new List<PlotPoint>(p));
                return copy;
            }

            double amount = Math.Clamp(variationPercent, 0, 100) / 100.0;

            double dx = (rng.NextDouble() * 2.0 - 1.0) * 0.35 * amount;
            double dy = (rng.NextDouble() * 2.0 - 1.0) * 0.45 * amount;
            double scaleJitter = 1.0 + (rng.NextDouble() * 2.0 - 1.0) * 0.08 * amount;
            double slant = (rng.NextDouble() * 2.0 - 1.0) * 0.12 * amount;

            double cx = charWidth * 0.5;
            double baselineY = charHeight * 0.72; // typical Hershey baseline

            List<List<PlotPoint>> result = new List<List<PlotPoint>>(rawPolylines.Count);
            foreach (List<PlotPoint> poly in rawPolylines)
            {
                List<PlotPoint> transformed = new List<PlotPoint>(poly.Count);
                foreach (PlotPoint pt in poly)
                {
                    double sx = (pt.X - cx) * scaleJitter + cx;
                    double sy = (pt.Y - baselineY) * scaleJitter + baselineY;

                    // Slant tilts upper strokes horizontally relative to baseline
                    sx += slant * (baselineY - sy);

                    transformed.Add(new PlotPoint(sx + dx, sy + dy));
                }
                result.Add(transformed);
            }

            return result;
        }
    }
}
