using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

public sealed class GCodeSimulatorWindow : Window
{
    private readonly MachineProfile _profile;
    private readonly double _pageWidthMm;
    private readonly double _pageHeightMm;

    private GCodeSimulationResult _sim = new();
    private readonly SimCanvas _canvas;
    private readonly Slider _scrubber = new() { Minimum = 0, Maximum = 1, Value = 1 };
    private readonly TextBlock _moveLabel = new() { VerticalAlignment = VerticalAlignment.Center, Width = 120 };
    private readonly Button _playBtn = new() { Content = "Play", Width = 72 };
    private readonly Button _resetBtn = new() { Content = "Reset", Width = 64 };
    private readonly Button _loadBtn = new() { Content = "Load .gcode...", Width = 110 };
    private readonly CheckBox _showTravel = new() { Content = "Show pen-up travel", IsChecked = true, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _bannerText = new() { TextWrapping = TextWrapping.Wrap, FontWeight = FontWeight.SemiBold };
    private readonly TextBlock _metricsText = new() { FontFamily = new FontFamily("Consolas, Menlo, monospace"), FontSize = 12, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _warningsBox = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, IsVisible = false, Height = 110 };
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private bool _isPlaying;

    public GCodeSimulatorWindow(string gcodeText, MachineProfile profile, double pageWidthMm, double pageHeightMm)
    {
        _profile = profile;
        _pageWidthMm = pageWidthMm > 0 ? pageWidthMm : 210.0;
        _pageHeightMm = pageHeightMm > 0 ? pageHeightMm : 297.0;

        Title = "G-Code Simulator (Visual Preview)";
        Width = 980;
        Height = 720;
        MinWidth = 760;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        _canvas = new SimCanvas(_pageWidthMm, _pageHeightMm);

        var root = new Grid { Margin = new Thickness(10) };
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var main = new Grid();
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(290) });

        var canvasBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Margin = new Thickness(0, 0, 10, 0),
            Child = _canvas
        };
        Grid.SetColumn(canvasBorder, 0);
        main.Children.Add(canvasBorder);

        var sidePanel = new StackPanel { Spacing = 8 };
        var bannerBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(255, 244, 214)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 190, 120)),
            BorderThickness = new Thickness(1),
            Padding = new Thickness(8),
            Child = _bannerText
        };
        _bannerText.Foreground = Brushes.Black;
        sidePanel.Children.Add(bannerBorder);
        sidePanel.Children.Add(new TextBlock { Text = "Simulation Metrics", FontWeight = FontWeight.Bold, FontSize = 14 });
        sidePanel.Children.Add(_metricsText);
        sidePanel.Children.Add(_warningsBox);
        sidePanel.Children.Add(new TextBlock
        {
            Text = "Legend:\n• Dark blue = Pen down (ink)\n• Light red = Pen up (travel)\n• Green/Red dot = Pen head",
            FontSize = 12,
            Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 8, 0, 0)
        });
        Grid.SetColumn(sidePanel, 1);
        main.Children.Add(sidePanel);

        Grid.SetRow(main, 0);
        root.Children.Add(main);

        // Bottom controls
        var controls = new StackPanel { Spacing = 6, Margin = new Thickness(0, 8, 0, 0) };
        var scrubRow = new Grid();
        scrubRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        scrubRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_scrubber, 0);
        Grid.SetColumn(_moveLabel, 1);
        scrubRow.Children.Add(_scrubber);
        scrubRow.Children.Add(_moveLabel);
        controls.Children.Add(scrubRow);

        var btnRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        btnRow.Children.Add(_playBtn);
        btnRow.Children.Add(_resetBtn);
        btnRow.Children.Add(_showTravel);
        btnRow.Children.Add(_loadBtn);
        controls.Children.Add(btnRow);

        Grid.SetRow(controls, 1);
        root.Children.Add(controls);

        Content = root;

        _scrubber.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty)
                UpdateCanvasStep();
        };
        _showTravel.IsCheckedChanged += (_, _) =>
        {
            _canvas.ShowTravel = _showTravel.IsChecked == true;
        };
        _playBtn.Click += (_, _) => TogglePlay();
        _resetBtn.Click += (_, _) =>
        {
            StopPlay();
            _scrubber.Value = 0;
            UpdateCanvasStep();
        };
        _loadBtn.Click += async (_, _) => await LoadExternalGCodeAsync();
        _timer.Tick += (_, _) => StepPlayback();
        Closed += (_, _) => _timer.Stop();

        LoadGCodeText(gcodeText);
    }

    private void LoadGCodeText(string gcodeText)
    {
        StopPlay();
        _sim = GCodeSimulator.Simulate(
            gcodeText,
            _profile.PenUpCommand,
            _profile.PenDownCommand,
            _profile.DefaultTravelSpeedMmPerSec * 60.0,
            _profile.DefaultDrawSpeedMmPerSec * 60.0);

        _canvas.SetSimulation(_sim);
        _canvas.ShowTravel = _showTravel.IsChecked == true;

        int total = _sim.Segments.Count;
        _scrubber.Minimum = 0;
        _scrubber.Maximum = Math.Max(1, total);
        _scrubber.Value = total;

        bool isDryRun = total > 0 && _sim.PenDownCount == 0;
        _bannerText.Text = isDryRun
            ? "DRY RUN (pen never lowers).\nSimulated from .gcode text. Hardware behavior is NOT verified."
            : "Simulated directly from .gcode text.\nHardware behavior is NOT verified.";

        _metricsText.Text =
            $"Total path   : {_sim.TotalPathLengthMm:0.0} mm\n" +
            $"Pen-down     : {_sim.PenDownLengthMm:0.0} mm\n" +
            $"Pen-up travel: {_sim.PenUpLengthMm:0.0} mm\n" +
            $"Pen lifts    : {_sim.PenLiftCount}\n" +
            $"Pen downs    : {_sim.PenDownCount}\n" +
            $"Pauses M0/M1 : {_sim.PagePauseCount}\n" +
            $"Est. time    : {_sim.EstimatedTimeSeconds:0.0} s\n" +
            $"X range      : {_sim.MinX:0.##} .. {_sim.MaxX:0.##} mm\n" +
            $"Y range      : {_sim.MinY:0.##} .. {_sim.MaxY:0.##} mm\n" +
            $"Ended w/ M2  : {_sim.EndedWithProgramEnd}";

        if (_sim.Warnings.Count > 0)
        {
            _warningsBox.IsVisible = true;
            _warningsBox.Text = "Warnings:\n- " + string.Join("\n- ", _sim.Warnings);
        }
        else
        {
            _warningsBox.IsVisible = false;
            _warningsBox.Text = string.Empty;
        }

        UpdateCanvasStep();
    }

    private void UpdateCanvasStep()
    {
        int total = _sim.Segments.Count;
        int current = Math.Clamp((int)Math.Round(_scrubber.Value), 0, total);
        _canvas.VisibleSegmentCount = current;
        _moveLabel.Text = $"Move {current} / {total}";
    }

    private void TogglePlay()
    {
        if (_isPlaying)
        {
            StopPlay();
            return;
        }

        if (_scrubber.Value >= _sim.Segments.Count)
            _scrubber.Value = 0;

        _isPlaying = true;
        _playBtn.Content = "Pause";
        _timer.Start();
    }

    private void StopPlay()
    {
        _isPlaying = false;
        _playBtn.Content = "Play";
        _timer.Stop();
    }

    private void StepPlayback()
    {
        int total = _sim.Segments.Count;
        if (total == 0)
        {
            StopPlay();
            return;
        }

        int step = Math.Max(1, total / 180);
        double next = _scrubber.Value + step;
        if (next >= total)
        {
            _scrubber.Value = total;
            StopPlay();
        }
        else
        {
            _scrubber.Value = next;
        }
    }

    private async Task LoadExternalGCodeAsync()
    {
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null)
            return;

        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("G-code") { Patterns = new[] { "*.gcode", "*.nc", "*.gc" } },
                new("All files") { Patterns = new[] { "*" } }
            }
        });

        if (files.Count == 0)
            return;

        await using var stream = await files[0].OpenReadAsync();
        using var reader = new StreamReader(stream);
        string text = await reader.ReadToEndAsync();
        LoadGCodeText(text);
    }

    private sealed class SimCanvas : Control
    {
        private readonly double _pageWidthMm;
        private readonly double _pageHeightMm;
        private GCodeSimulationResult? _sim;
        private int _visibleCount;
        private bool _showTravel = true;

        public int VisibleSegmentCount
        {
            get => _visibleCount;
            set
            {
                _visibleCount = value;
                InvalidateVisual();
            }
        }

        public bool ShowTravel
        {
            get => _showTravel;
            set
            {
                _showTravel = value;
                InvalidateVisual();
            }
        }

        public SimCanvas(double pageWidthMm, double pageHeightMm)
        {
            _pageWidthMm = pageWidthMm;
            _pageHeightMm = pageHeightMm;
            ClipToBounds = true;
        }

        public void SetSimulation(GCodeSimulationResult sim)
        {
            _sim = sim;
            _visibleCount = sim.Segments.Count;
            InvalidateVisual();
        }

        public override void Render(DrawingContext context)
        {
            context.DrawRectangle(Brushes.White, null, Bounds);

            double minX = 0.0;
            double maxX = _pageWidthMm;
            double minY = 0.0;
            double maxY = _pageHeightMm;

            if (_sim != null && _sim.Segments.Count > 0)
            {
                minX = Math.Min(minX, _sim.MinX);
                maxX = Math.Max(maxX, _sim.MaxX);
                minY = Math.Min(minY, _sim.MinY);
                maxY = Math.Max(maxY, _sim.MaxY);
            }

            double spanX = Math.Max(1.0, maxX - minX);
            double spanY = Math.Max(1.0, maxY - minY);
            const double pad = 16.0;
            double availW = Math.Max(1.0, Bounds.Width - pad * 2);
            double availH = Math.Max(1.0, Bounds.Height - pad * 2);
            double scale = Math.Min(availW / spanX, availH / spanY);
            double offX = (Bounds.Width - spanX * scale) / 2.0 - minX * scale;
            double offY = (Bounds.Height - spanY * scale) / 2.0 - minY * scale;

            Point ToPx(double x, double y) => new(offX + x * scale, offY + y * scale);

            // Page outline
            Point p0 = ToPx(0, 0);
            var pageRect = new Rect(p0.X, p0.Y, _pageWidthMm * scale, _pageHeightMm * scale);
            context.DrawRectangle(Brushes.Transparent, new Pen(Brushes.Gray, 1.0), pageRect);

            // Origin cross (0,0)
            var originPen = new Pen(Brushes.Red, 1.0);
            context.DrawLine(originPen, new Point(p0.X - 5, p0.Y), new Point(p0.X + 5, p0.Y));
            context.DrawLine(originPen, new Point(p0.X, p0.Y - 5), new Point(p0.X, p0.Y + 5));

            if (_sim == null || _sim.Segments.Count == 0)
                return;

            var inkPen = new Pen(Brushes.DarkBlue, 1.2);
            var travelPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 220, 110, 110)), 0.8);

            int count = Math.Clamp(_visibleCount, 0, _sim.Segments.Count);
            for (int i = 0; i < count; i++)
            {
                GCodeSegment seg = _sim.Segments[i];
                if (!seg.IsPenDown && !_showTravel)
                    continue;

                context.DrawLine(seg.IsPenDown ? inkPen : travelPen, ToPx(seg.X1, seg.Y1), ToPx(seg.X2, seg.Y2));
            }

            if (count > 0)
            {
                GCodeSegment last = _sim.Segments[count - 1];
                Point head = ToPx(last.X2, last.Y2);
                IBrush headBrush = last.IsPenDown ? Brushes.Green : Brushes.OrangeRed;
                context.DrawEllipse(headBrush, new Pen(Brushes.Black, 0.8), head, 4, 4);
            }
        }
    }
}
