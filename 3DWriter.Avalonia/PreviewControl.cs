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
    private double _marginLeftMm = 20.0;
    private double _marginRightMm = 20.0;
    private double _marginTopMm = 20.0;
    private double _marginBottomMm = 20.0;
    private double _ruledLinePitchMm;
    private double _zoomFactor = 1.0;

    public double ZoomFactor
    {
        get => _zoomFactor;
        set
        {
            _zoomFactor = Math.Clamp(value, 1.0, 4.0);
            InvalidateMeasure();
            InvalidateVisual();
        }
    }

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

    public void SetPageLayout(double widthMm, double heightMm, double marginLeftMm, double marginRightMm, double marginTopMm, double marginBottomMm, double ruledLinePitchMm)
    {
        _pageWidthMm = widthMm;
        _pageHeightMm = heightMm;
        _marginLeftMm = marginLeftMm;
        _marginRightMm = marginRightMm;
        _marginTopMm = marginTopMm;
        _marginBottomMm = marginBottomMm;
        _ruledLinePitchMm = ruledLinePitchMm;
        InvalidateVisual();
    }

    public PreviewControl()
    {
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_zoomFactor <= 1.01)
            return base.MeasureOverride(availableSize);

        double w = double.IsInfinity(availableSize.Width) ? 600 : availableSize.Width;
        double h = double.IsInfinity(availableSize.Height) ? 700 : availableSize.Height;
        return new Size(w * _zoomFactor, h * _zoomFactor);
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

        double innerWidthMm = _pageWidthMm - _marginLeftMm - _marginRightMm;
        double innerHeightMm = _pageHeightMm - _marginTopMm - _marginBottomMm;
        if (innerWidthMm > 0 && innerHeightMm > 0)
        {
            var marginRect = new Rect(
                offsetX + _marginLeftMm * scale,
                offsetY + _marginTopMm * scale,
                innerWidthMm * scale,
                innerHeightMm * scale);
            var marginPen = new Pen(new SolidColorBrush(Color.FromRgb(220, 140, 140)), 0.9, new DashStyle(new[] { 4.0, 4.0 }, 0));
            context.DrawRectangle(Brushes.Transparent, marginPen, marginRect);

            if (_ruledLinePitchMm > 0.5)
            {
                var rulePen = new Pen(new SolidColorBrush(Color.FromRgb(220, 232, 246)), 0.8);
                double maxY = _pageHeightMm - _marginBottomMm;
                for (double y = _marginTopMm; y <= maxY + 1e-6; y += _ruledLinePitchMm)
                {
                    double py = offsetY + y * scale;
                    context.DrawLine(
                        rulePen,
                        new Point(offsetX + _marginLeftMm * scale, py),
                        new Point(offsetX + (_pageWidthMm - _marginRightMm) * scale, py));
                }
            }
        }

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