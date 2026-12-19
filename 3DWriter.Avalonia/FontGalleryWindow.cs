using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

public sealed class FontGalleryWindow : Window
{
    private static readonly string[] SimpleFontNames = { "cursive", "futural", "scripts", "timesi", "timesr" };

    private readonly string _fontsDir;
    private readonly TextBox _sampleBox = new() { Text = "The quick brown fox jumps over the lazy dog", Width = 420 };
    private readonly List<FontSampleControl> _sampleControls = new();

    public string? SelectedFontName { get; private set; }

    public FontGalleryWindow(string fontsDir, string? currentFont)
    {
        _fontsDir = fontsDir;
        SelectedFontName = currentFont;

        Title = "Font Gallery — Handwriting Styles";
        Width = 920;
        Height = 680;
        MinWidth = 680;
        MinHeight = 460;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new Grid { Margin = new Thickness(12) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var topBar = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            Margin = new Thickness(0, 0, 0, 10),
            VerticalAlignment = VerticalAlignment.Center
        };
        topBar.Children.Add(new TextBlock { Text = "Sample text:", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold });
        _sampleBox.TextChanged += (_, _) =>
        {
            string text = _sampleBox.Text ?? string.Empty;
            foreach (var ctrl in _sampleControls)
                ctrl.SampleText = text;
        };
        topBar.Children.Add(_sampleBox);
        topBar.Children.Add(new TextBlock
        {
            Text = "(Click any style to apply it)",
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Brushes.DimGray,
            FontSize = 12
        });
        Grid.SetRow(topBar, 0);
        root.Children.Add(topBar);

        var listStack = new StackPanel { Spacing = 4 };
        if (Directory.Exists(_fontsDir))
        {
            List<string> allFonts = Directory.GetFiles(_fontsDir, "*.cmf")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>()
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var simple = allFonts.Where(n => SimpleFontNames.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
            var complex = allFonts.Where(n => !SimpleFontNames.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();

            if (simple.Count > 0)
            {
                listStack.Children.Add(MakeSectionHeader("Simple fonts"));
                foreach (string name in simple)
                    listStack.Children.Add(MakeFontRow(name, string.Equals(name, currentFont, StringComparison.OrdinalIgnoreCase)));
            }

            if (complex.Count > 0)
            {
                listStack.Children.Add(MakeSectionHeader("Complex fonts"));
                foreach (string name in complex)
                    listStack.Children.Add(MakeFontRow(name, string.Equals(name, currentFont, StringComparison.OrdinalIgnoreCase)));
            }
        }

        var scroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = listStack
        };
        Grid.SetRow(scroll, 1);
        root.Children.Add(scroll);

        var closeBtn = new Button { Content = "Close", IsCancel = true, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
        closeBtn.Click += (_, _) =>
        {
            SelectedFontName = null;
            Close();
        };
        Grid.SetRow(closeBtn, 2);
        root.Children.Add(closeBtn);

        Content = root;
    }

    private static Control MakeSectionHeader(string title) => new TextBlock
    {
        Text = title,
        FontSize = 15,
        FontWeight = FontWeight.Bold,
        Margin = new Thickness(0, 8, 0, 4)
    };

    private Control MakeFontRow(string fontName, bool isCurrent)
    {
        HersheyFont? font = null;
        try
        {
            font = HersheyFont.LoadByName(_fontsDir, fontName);
        }
        catch
        {
            // Leave null so row renders gracefully
        }

        var sample = new FontSampleControl(font, _sampleBox.Text ?? string.Empty)
        {
            Height = 40
        };
        _sampleControls.Add(sample);

        var rowGrid = new Grid();
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var label = new TextBlock
        {
            Text = fontName,
            VerticalAlignment = VerticalAlignment.Center,
            FontWeight = isCurrent ? FontWeight.Bold : FontWeight.Normal,
            Margin = new Thickness(6, 0, 6, 0)
        };
        Grid.SetColumn(label, 0);
        rowGrid.Children.Add(label);

        var sampleBorder = new Border
        {
            Background = Brushes.White,
            BorderBrush = new SolidColorBrush(Color.FromRgb(210, 210, 210)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(6, 2),
            Child = sample
        };
        Grid.SetColumn(sampleBorder, 1);
        rowGrid.Children.Add(sampleBorder);

        var rowBorder = new Border
        {
            Background = isCurrent ? new SolidColorBrush(Color.FromRgb(230, 240, 255)) : new SolidColorBrush(Color.FromRgb(245, 245, 245)),
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(3),
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = rowGrid
        };
        rowBorder.PointerPressed += (_, _) =>
        {
            SelectedFontName = fontName;
            Close();
        };

        return rowBorder;
    }

    private sealed class FontSampleControl : Control
    {
        private readonly HersheyFont? _font;
        private string _sampleText;

        public string SampleText
        {
            get => _sampleText;
            set
            {
                _sampleText = value;
                InvalidateVisual();
            }
        }

        public FontSampleControl(HersheyFont? font, string sampleText)
        {
            _font = font;
            _sampleText = sampleText;
            ClipToBounds = true;
        }

        public override void Render(DrawingContext context)
        {
            if (_font == null || string.IsNullOrEmpty(_sampleText))
                return;

            double scale = Math.Max(0.2, (Bounds.Height - 10.0) / Math.Max(1.0, _font.Height));
            double cursorX = 4.0;
            double topY = 5.0;
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(50, 50, 50)), 1.0);
            string effectiveSample = _sampleText == HersheyFont.DefaultPreviewSentence
                ? _font.GetPreviewSentence(_sampleText)
                : _sampleText;

            foreach (char ch in effectiveSample)
            {
                if (cursorX > Bounds.Width)
                    break;

                if (!_font.TryGetGlyph(ch, out HersheyGlyph glyph))
                    continue;

                if (ch != ' ' && glyph.Segments.Count > 0)
                {
                    foreach (List<PlotPoint> stroke in glyph.ToPolylines(scale))
                    {
                        if (stroke.Count < 2)
                            continue;

                        var geom = new StreamGeometry();
                        using (var ctx = geom.Open())
                        {
                            ctx.BeginFigure(new Point(cursorX + stroke[0].X, topY + stroke[0].Y), false);
                            for (int i = 1; i < stroke.Count; i++)
                                ctx.LineTo(new Point(cursorX + stroke[i].X, topY + stroke[i].Y), true);
                        }
                        context.DrawGeometry(null, pen, geom);
                    }
                }

                cursorX += glyph.RealWidth * scale;
            }
        }
    }
}
