using System;
using System.Collections.Generic;

namespace _3DWriter.Core
{
    public static class StrokeSimplifier
    {
        /// <summary>
        /// Simplifies a polyline by removing nearly collinear interior points within toleranceMm
        /// using the Ramer-Douglas-Peucker algorithm.
        /// </summary>
        public static List<PlotPoint> SimplifyPolyline(IReadOnlyList<PlotPoint> points, double toleranceMm)
        {
            if (points == null || points.Count == 0)
                return new List<PlotPoint>();

            if (points.Count <= 2 || toleranceMm <= 0)
                return new List<PlotPoint>(points);

            bool[] keep = new bool[points.Count];
            keep[0] = true;
            keep[points.Count - 1] = true;

            SimplifyRange(points, 0, points.Count - 1, toleranceMm, keep);

            List<PlotPoint> result = new List<PlotPoint>(points.Count);
            for (int i = 0; i < points.Count; i++)
            {
                if (keep[i])
                {
                    // Avoid duplicate consecutive identical points
                    if (result.Count == 0 || result[result.Count - 1].DistanceTo(points[i]) > 1e-6)
                    {
                        result.Add(points[i]);
                    }
                }
            }

            // Ensure a valid 2-point segment is preserved if endpoints differed
            if (result.Count == 1 && points[0].DistanceTo(points[points.Count - 1]) > 1e-6)
            {
                result.Add(points[points.Count - 1]);
            }

            return result;
        }

        private static void SimplifyRange(
            IReadOnlyList<PlotPoint> points,
            int startIndex,
            int endIndex,
            double toleranceMm,
            bool[] keep)
        {
            if (endIndex - startIndex < 2)
                return;

            double maxDist = -1.0;
            int maxIndex = -1;

            PlotPoint start = points[startIndex];
            PlotPoint end = points[endIndex];

            for (int i = startIndex + 1; i < endIndex; i++)
            {
                double dist = PerpendicularDistance(points[i], start, end);
                if (dist > maxDist)
                {
                    maxDist = dist;
                    maxIndex = i;
                }
            }

            if (maxDist > toleranceMm && maxIndex != -1)
            {
                keep[maxIndex] = true;
                SimplifyRange(points, startIndex, maxIndex, toleranceMm, keep);
                SimplifyRange(points, maxIndex, endIndex, toleranceMm, keep);
            }
        }

        public static double PerpendicularDistance(PlotPoint point, PlotPoint lineStart, PlotPoint lineEnd)
        {
            double dx = lineEnd.X - lineStart.X;
            double dy = lineEnd.Y - lineStart.Y;
            double lenSq = dx * dx + dy * dy;

            if (lenSq < 1e-12)
                return point.DistanceTo(lineStart);

            double area2 = Math.Abs(dy * point.X - dx * point.Y + lineEnd.X * lineStart.Y - lineEnd.Y * lineStart.X);
            return area2 / Math.Sqrt(lenSq);
        }
    }
}
