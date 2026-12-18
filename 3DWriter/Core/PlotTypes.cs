using System;
using System.Collections.Generic;

namespace _3DWriter.Core
{
    public readonly struct PlotPoint
    {
        public PlotPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }
        public double Y { get; }

        public double DistanceTo(PlotPoint other)
        {
            double dx = other.X - X;
            double dy = other.Y - Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }
    }

    public sealed class PlotPolyline
    {
        public PlotPolyline(
            IReadOnlyList<PlotPoint> points,
            int sourceLineNumber,
            int sourceColumnNumber,
            char sourceChar,
            string sourceLabel)
        {
            Points = points;
            SourceLineNumber = sourceLineNumber;
            SourceColumnNumber = sourceColumnNumber;
            SourceChar = sourceChar;
            SourceLabel = sourceLabel;
        }

        public IReadOnlyList<PlotPoint> Points { get; }
        public int SourceLineNumber { get; }
        public int SourceColumnNumber { get; }
        public char SourceChar { get; }
        public string SourceLabel { get; }
    }

    public sealed class BoundsCheckError
    {
        public BoundsCheckError(
            int lineNumber,
            int columnNumber,
            char character,
            string elementDescription,
            double pageX,
            double pageY,
            string reason)
        {
            LineNumber = lineNumber;
            ColumnNumber = columnNumber;
            Character = character;
            ElementDescription = elementDescription;
            PageX = pageX;
            PageY = pageY;
            Reason = reason;
        }

        public int LineNumber { get; }
        public int ColumnNumber { get; }
        public char Character { get; }
        public string ElementDescription { get; }
        public double PageX { get; }
        public double PageY { get; }
        public string Reason { get; }

        public override string ToString() => $"{ElementDescription}: {Reason}";
    }

    public sealed class GCodeGenerationResult
    {
        public bool Success { get; init; }
        public string GCode { get; init; } = string.Empty;
        public BoundsCheckError? BoundsError { get; init; }
        public IReadOnlyList<PlotPolyline> Polylines { get; init; } = Array.Empty<PlotPolyline>();
        public int OriginalPointCount { get; init; }
        public int SimplifiedPointCount { get; init; }
    }
}
