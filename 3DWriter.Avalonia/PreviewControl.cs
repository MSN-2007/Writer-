using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

public sealed class PreviewControl : Control
{
    private IReadOnlyList<PlotPolyline>? _polylines;
    private double _pageWidthMm = 210.0;
    private double _pageHeightMm = 297.0;

    public IReadOnlyList<PlotPolyline>? Polylines
    {
        get => _polylines;
        set
        {
            _polylines = value;
            InvalidateVisual();
        }
    }

    public double PageWidthMm
    {
        get => _pageWidthMm;
        set
        {
            _pageWidthMm = value;
            InvalidateVisual();
        }
    }

    public double PageHeightMm
    {
        get => _pageHeightMm;
        set
        {
            _pageHeightMm = value;
            InvalidateVisual();
        }
    }

    public PreviewControl()
    {
    }

    public override void Render(DrawingContext context)
    {
        context.DrawRectangle(Brushes.White, null, Bounds);

        if (_polylines is null || _pageWidthMm <= 0 || _pageHeightMm <= 0)
            return;

        const double margin = 14.0;
        double availableWidth = Math.Max(1.0, Bounds.Width - margin * 2);
        double availableHeight = Math.Max(1.0, Bounds.Height - margin * 2);
        double scale = Math.Min(availableWidth / _pageWidthMm, availableHeight / _pageHeightMm);
        double offsetX = (Bounds.Width - _pageWidthMm * scale) / 2;
        double offsetY = (Bounds.Height - _pageHeightMm * scale) / 2;

        var pageRect = new Rect(offsetX, offsetY, _pageWidthMm * scale, _pageHeightMm * scale);
        context.DrawRectangle(Brushes.Transparent, new Pen(Brushes.Gray, 1), pageRect);

        var pen = new Pen(Brushes.DarkBlue, 0.8);
        foreach (var polyline in _polylines)
        {
            if (polyline.Points.Count < 2)
                continue;

            var geometry = new StreamGeometry();
            using (var builder = geometry.Open())
            {
                builder.BeginFigure(ToPoint(polyline.Points[0], offsetX, offsetY, scale), false);
                for (int i = 1; i < polyline.Points.Count; i++)
                    builder.LineTo(ToPoint(polyline.Points[i], offsetX, offsetY, scale), true);
            }

            context.DrawGeometry(null, pen, geometry);
        }
    }

    private static Point ToPoint(PlotPoint point, double offsetX, double offsetY, double scale)
        => new(offsetX + point.X * scale, offsetY + point.Y * scale);
}