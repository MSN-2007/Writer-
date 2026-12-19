using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

public sealed class MainWindow : Window
{
    private readonly string _fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");

    private HersheyFont? _font;
    private MachineProfile _profile = new();
    private AppSettings _settings = new();
    private PagePreset _preset = new();
    private PagedLayoutResult? _layout;
    private MultiPageGCodeResult? _gcode;
    private IReadOnlyList<DocumentTable> _importedTables = Array.Empty<DocumentTable>();
    private int _pageIndex;
    private bool _suppressEvents;

    private readonly TextBox _input = new();
    private readonly ComboBox _fontBox = new();
    private readonly ComboBox _presetBox = new();
    private readonly TextBox _pageWidth = new();
    private readonly TextBox _pageHeight = new();
    private readonly TextBox _marginLeft = new();
    private readonly TextBox _marginRight = new();
    private readonly TextBox _marginTop = new();
    private readonly TextBox _marginBottom = new();
    private readonly TextBox _lineSpacing = new();
    private readonly TextBox _ruledPitch = new();
    private readonly TextBox _letterSpacing = new();
    private readonly TextBox _seed = new();
    private readonly TextBox _findBox = new() { Watermark = "Find text..." };
    private readonly CheckBox _findMatchCase = new() { Content = "Case", VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _findStatus = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
    private readonly Border _findBar = new() { IsVisible = false, Padding = new Thickness(4), BorderThickness = new Thickness(1), BorderBrush = Brushes.LightGray };
    private readonly Slider _fontScale = new() { Minimum = 0.05, Maximum = 1.0, TickFrequency = 0.01, IsSnapToTickEnabled = true };
    private readonly Slider _variation = new() { Minimum = 0, Maximum = 100, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly CheckBox _dryRun = new() { Content = "Dry run (safe: do not plot)" };
    private readonly CheckBox _singleFile = new() { Content = "Single file with M0" };
    private readonly CheckBox _drawTables = new() { Content = "Draw imported tables" };
    private readonly CheckBox _drawEquations = new() { Content = "Draw equations" };
    private readonly PreviewControl _preview = new() { Margin = new Thickness(4) };
    private readonly TextBlock _status = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0) };
    private readonly TextBlock _pageInfo = new();
    private readonly Button _prev = new() { Content = "Previous" };
    private readonly Button _next = new() { Content = "Next" };
    private readonly Button _generate = new() { Content = "Generate / Preview" };
    private readonly Button _open = new() { Content = "Open (.txt/.docx/.pdf)..." };
    private readonly Button _export = new() { Content = "Export G-code..." };
    private readonly Button _simulate = new() { Content = "Simulate G-code" };
    private readonly Button _calibration = new() { Content = "Calibration Page" };
    private readonly Button _savePreset = new() { Content = "Save Preset..." };
    private readonly Button _deletePreset = new() { Content = "Delete" };
    private readonly Button _insertPageBreak = new() { Content = "Insert Page Break" };
    private readonly Button _toggleFind = new() { Content = "Find (Ctrl+F)" };

    public MainWindow()
    {
        Title = "3DWriter";
        Width = 1200;
        Height = 850;
        MinWidth = 950;
        MinHeight = 650;

        _profile = MachineProfile.LoadOrCreateDefault();
        _settings = AppSettings.LoadOrCreateDefault(_profile);
        PagePresetStore.EnsureDefaultPresets();

        BuildUi();
        LoadFonts();
        LoadPresets();
        var initialPreset = PagePresetStore.LoadPreset(_settings.LastPresetName)
            ?? PagePresetStore.LoadPreset("Default A4")
            ?? new PagePreset();
        ApplyPresetToUi(initialPreset);
        GeneratePreview();
    }

    private void BuildUi()
    {
        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.Margin = new Thickness(8);

        var toolbar = new WrapPanel { Margin = new Thickness(0, 0, 0, 8) };
        _open.Click += async (_, _) => await OpenTextAsync();
        _generate.Click += (_, _) => GeneratePreview();
        _export.Click += async (_, _) => await ExportGCodeAsync();
        _simulate.Click += async (_, _) => await ShowSimulationAsync();
        _calibration.Click += (_, _) => GenerateCalibrationPreview();
        toolbar.Children.Add(_open);
        toolbar.Children.Add(_generate);
        toolbar.Children.Add(_export);
        toolbar.Children.Add(_simulate);
        toolbar.Children.Add(_calibration);
        Grid.SetRow(toolbar, 0);
        root.Children.Add(toolbar);

        var main = new Grid();
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(380) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        Grid.SetRow(main, 1);
        root.Children.Add(main);

        var leftScroll = new ScrollViewer { Margin = new Thickness(0, 0, 8, 0) };
        var left = new StackPanel { Spacing = 6 };
        leftScroll.Content = left;
        main.Children.Add(leftScroll);

        KeyDown += (_, e) =>
        {
            if (e.Key == Key.F && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
            {
                ToggleFindBar(true);
                e.Handled = true;
            }
            else if (e.Key == Key.F3 && _findBar.IsVisible)
            {
                FindText(!e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                e.Handled = true;
            }
            else if (e.Key == Key.Escape && _findBar.IsVisible)
            {
                ToggleFindBar(false);
                e.Handled = true;
            }
        };

        var inputHeader = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center
        };
        inputHeader.Children.Add(new TextBlock
        {
            Text = "Input",
            FontSize = 16,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center
        });
        _insertPageBreak.Click += (_, _) => InsertPageBreakAtCaret();
        _toggleFind.Click += (_, _) => ToggleFindBar(!_findBar.IsVisible);
        inputHeader.Children.Add(_insertPageBreak);
        inputHeader.Children.Add(_toggleFind);
        left.Children.Add(inputHeader);

        BuildFindBar();
        left.Children.Add(_findBar);

        _input.AcceptsReturn = true;
        _input.TextWrapping = TextWrapping.Wrap;
        _input.Height = 220;
        _input.Text = "Welcome to 3DWriter\nDraw your handwriting on a GRBL pen plotter.";
        _input.TextChanged += (_, _) =>
        {
            if (!_suppressEvents && PlotSessionService.ShouldClearImportedTablesOnEdit(true, _importedTables.Count))
                _importedTables = Array.Empty<DocumentTable>();
        };
        left.Children.Add(_input);

        left.Children.Add(Separator());
        left.Children.Add(new TextBlock { Text = "Font & page", FontSize = 15, FontWeight = FontWeight.Bold });

        AddComboBox(left, "Font", _fontBox);
        AddComboBox(left, "Preset", _presetBox);
        _presetBox.SelectionChanged += (_, _) => OnPresetSelectionChanged();

        var presetActions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        _savePreset.Click += async (_, _) => await SavePresetDialogAsync();
        _deletePreset.Click += (_, _) => DeleteSelectedPreset();
        presetActions.Children.Add(_savePreset);
        presetActions.Children.Add(_deletePreset);
        left.Children.Add(presetActions);

        AddTextBox(left, "Page width (mm)", _pageWidth);
        AddTextBox(left, "Page height (mm)", _pageHeight);
        AddTextBox(left, "Margin left (mm)", _marginLeft);
        AddTextBox(left, "Margin right (mm)", _marginRight);
        AddTextBox(left, "Margin top (mm)", _marginTop);
        AddTextBox(left, "Margin bottom (mm)", _marginBottom);
        AddTextBox(left, "Line spacing (mm)", _lineSpacing);
        AddTextBox(left, "Ruled line pitch (mm)", _ruledPitch);
        AddTextBox(left, "Letter spacing", _letterSpacing);
        AddTextBox(left, "Variation seed", _seed);

        AddSlider(left, "Font scale", _fontScale);
        AddSlider(left, "Handwriting variation", _variation);

        var options = new StackPanel { Spacing = 4 };
        options.Children.Add(_dryRun);
        options.Children.Add(_singleFile);
        options.Children.Add(_drawTables);
        options.Children.Add(_drawEquations);
        left.Children.Add(options);

        var right = new Grid();
        right.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Star });
        right.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _preview.PageWidthMm = 210;
        _preview.PageHeightMm = 297;
        Grid.SetColumn(_preview, 0);
        Grid.SetRow(_preview, 0);
        right.Children.Add(_preview);

        var nav = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 8,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 4, 0, 0)
        };
        _prev.Click += (_, _) => ChangePage(-1);
        _next.Click += (_, _) => ChangePage(1);
        nav.Children.Add(_prev);
        nav.Children.Add(_next);
        nav.Children.Add(_pageInfo);
        Grid.SetColumn(nav, 0);
        Grid.SetRow(nav, 1);
        right.Children.Add(nav);
        Grid.SetColumn(right, 1);
        main.Children.Add(right);

        Grid.SetRow(_status, 2);
        root.Children.Add(_status);
        Content = root;
    }

    private static Control Separator() => new Border
    {
        Height = 1,
        Background = Brushes.Gray,
        Margin = new Thickness(0, 6, 0, 6)
    };

    private static void AddComboBox(StackPanel panel, string label, ComboBox box)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        panel.Children.Add(grid);
    }

    private static void AddTextBox(StackPanel panel, string label, TextBox box)
    {
        var grid = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        box.Watermark = label;
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(box, 1);
        grid.Children.Add(box);
        panel.Children.Add(grid);
    }

    private void AddSlider(StackPanel panel, string label, Slider slider)
    {
        var grid = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Star });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(slider, 1);
        grid.Children.Add(slider);
        panel.Children.Add(grid);
    }

    private void LoadFonts()
    {
        _fontBox.Items.Clear();
        if (!Directory.Exists(_fontsDir))
            return;

        foreach (string file in Directory.GetFiles(_fontsDir, "*.cmf").OrderBy(x => Path.GetFileName(x), StringComparer.OrdinalIgnoreCase))
            _fontBox.Items.Add(Path.GetFileNameWithoutExtension(file));
    }

    private void LoadPresets()
    {
        _presetBox.Items.Clear();
        foreach (string name in PagePresetStore.ListPresetNames())
            _presetBox.Items.Add(name);
    }

    private void ApplyPresetToUi(PagePreset preset)
    {
        _suppressEvents = true;
        try
        {
            _preset = preset;
            _pageWidth.Text = preset.PageWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
            _pageHeight.Text = preset.PageHeightMm.ToString("0.###", CultureInfo.InvariantCulture);
            _marginLeft.Text = preset.MarginLeftMm.ToString("0.###", CultureInfo.InvariantCulture);
            _marginRight.Text = preset.MarginRightMm.ToString("0.###", CultureInfo.InvariantCulture);
            _marginTop.Text = preset.MarginTopMm.ToString("0.###", CultureInfo.InvariantCulture);
            _marginBottom.Text = preset.MarginBottomMm.ToString("0.###", CultureInfo.InvariantCulture);
            _lineSpacing.Text = preset.LineSpacingMm.ToString("0.###", CultureInfo.InvariantCulture);
            _ruledPitch.Text = preset.RuledLinePitchMm.ToString("0.###", CultureInfo.InvariantCulture);
            _letterSpacing.Text = preset.LetterSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);
            _seed.Text = preset.VariationSeed.ToString(CultureInfo.InvariantCulture);
            _fontScale.Value = Math.Clamp(preset.FontScale, _fontScale.Minimum, _fontScale.Maximum);
            _variation.Value = Math.Clamp(preset.HandwritingVariationPercent, _variation.Minimum, _variation.Maximum);
            _dryRun.IsChecked = true;
            _singleFile.IsChecked = preset.SingleFileWithM0;
            _drawTables.IsChecked = preset.DrawTables;
            _drawEquations.IsChecked = preset.DrawEquations;

            if (!_fontBox.Items.Contains(preset.FontName))
                LoadFonts();
            _fontBox.SelectedItem = preset.FontName;
            _presetBox.SelectedItem = preset.PresetName;

            _font = HersheyFont.LoadByName(_fontsDir, preset.FontName);
            _preview.SetPageLayout(
                preset.PageWidthMm,
                preset.PageHeightMm,
                preset.MarginLeftMm,
                preset.MarginRightMm,
                preset.MarginTopMm,
                preset.MarginBottomMm,
                preset.RuledLinePitchMm);
        }
        finally
        {
            _suppressEvents = false;
        }
    }

    private void GeneratePreview()
    {
        if (_suppressEvents || _font == null)
            return;

        try
        {
            if (_fontBox.SelectedItem is string fontName)
                _font = HersheyFont.LoadByName(_fontsDir, fontName);

            SyncUiToCurrentPreset();

            var options = new GCodeGenerationOptions
            {
                Profile = _profile,
                PageWidthMm = _preset.PageWidthMm,
                PageHeightMm = _preset.PageHeightMm,
                OffsetXMm = _preset.MarginLeftMm,
                OffsetYMm = _preset.MarginTopMm,
                MarginRightMm = _preset.MarginRightMm,
                MarginBottomMm = _preset.MarginBottomMm,
                FontScale = _preset.FontScale,
                LineSpacingUnits = _preset.LineSpacingMm,
                LetterSpacingUnits = _preset.LetterSpacingUnits,
                TravelSpeedMmPerSec = _profile.DefaultTravelSpeedMmPerSec,
                DrawSpeedMmPerSec = _profile.DefaultDrawSpeedMmPerSec,
                DryRun = _dryRun.IsChecked == true,
                FontName = _preset.FontName,
                AppVersion = "2.0.0.0"
            };

            var result = PlotSessionService.Execute(_input.Text ?? string.Empty, _font, _preset, options, _importedTables);
            if (!result.GCodeResult.Success)
            {
                _layout = null;
                _gcode = null;
                _preview.Polylines = Array.Empty<PlotPolyline>();
                _pageInfo.Text = "No page";
                SetStatus($"Generation error: {result.GCodeResult.BoundsError}");
                return;
            }

            _layout = result.LayoutResult;
            _gcode = result.GCodeResult;
            _pageIndex = 0;
            ShowPage();
            SetStatus($"Generated {result.GCodeResult.PageOutputs.Count} page(s), {result.GCodeResult.SimplifiedPointCount} points. Dry run: {_dryRun.IsChecked == true}");
            Console.WriteLine($"UI generated pages={result.GCodeResult.PageOutputs.Count} points={result.GCodeResult.SimplifiedPointCount}");
        }
        catch (Exception ex)
        {
            _layout = null;
            _gcode = null;
            _preview.Polylines = Array.Empty<PlotPolyline>();
            _pageInfo.Text = "No page";
            SetStatus($"Error: {ex.Message}");
            Console.WriteLine("UI generate exception: " + ex);
        }
    }

    private void ShowPage()
    {
        var layout = _layout;
        if (layout is null || layout.Pages.Count == 0)
        {
            _pageInfo.Text = "No page";
            return;
        }

        _pageIndex = Math.Clamp(_pageIndex, 0, layout.Pages.Count - 1);
        PageLayout page = layout.Pages[_pageIndex];
        _preview.SetPageLayout(
            _preset.PageWidthMm,
            _preset.PageHeightMm,
            _preset.MarginLeftMm,
            _preset.MarginRightMm,
            _preset.MarginTopMm,
            _preset.MarginBottomMm,
            _preset.RuledLinePitchMm);
        _preview.Polylines = page.Polylines;
        _preview.InvalidateVisual();
        _pageInfo.Text = $"Page {_pageIndex + 1}/{layout.Pages.Count} · {page.Polylines.Count} strokes";
        _prev.IsEnabled = _pageIndex > 0;
        _next.IsEnabled = _pageIndex < layout.Pages.Count - 1;
    }

    private void ChangePage(int delta)
    {
        _pageIndex += delta;
        ShowPage();
    }

    private void SetStatus(string message) => _status.Text = message;

    private static double Parse(string? text, double fallback)
        => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
            ? value
            : fallback;

    private async Task OpenTextAsync()
    {
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null)
            return;

        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = false,
            FileTypeFilter = new List<FilePickerFileType>
            {
                new("Documents") { Patterns = new[] { "*.txt", "*.docx", "*.pdf" } },
                new("All files") { Patterns = new[] { "*" } }
            }
        });

        if (files.Count == 0)
            return;

        try
        {
            string? localPath = files[0].TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(localPath) && File.Exists(localPath))
            {
                DocumentImportResult imported = DocumentImporter.ImportFile(localPath);
                if (!imported.Success)
                {
                    SetStatus(imported.Message);
                    return;
                }

                _suppressEvents = true;
                try
                {
                    _input.Text = imported.ExtractedText;
                    _importedTables = imported.Tables;
                }
                finally
                {
                    _suppressEvents = false;
                }
                GeneratePreview();
                return;
            }

            await using var stream = await files[0].OpenReadAsync();
            using var reader = new StreamReader(stream);
            _importedTables = Array.Empty<DocumentTable>();
            _input.Text = await reader.ReadToEndAsync();
            GeneratePreview();
        }
        catch (Exception ex)
        {
            SetStatus($"Could not open file: {ex.Message}");
        }
    }

    private void GenerateCalibrationPreview()
    {
        if (_font is null)
            return;

        var options = new GCodeGenerationOptions
        {
            Profile = _profile,
            PageWidthMm = _preset.PageWidthMm,
            PageHeightMm = _preset.PageHeightMm,
            OffsetXMm = _preset.MarginLeftMm,
            OffsetYMm = _preset.MarginTopMm,
            MarginRightMm = _preset.MarginRightMm,
            MarginBottomMm = _preset.MarginBottomMm,
            FontScale = Math.Max(0.05, _fontScale.Value),
            TravelSpeedMmPerSec = _profile.DefaultTravelSpeedMmPerSec,
            DrawSpeedMmPerSec = _profile.DefaultDrawSpeedMmPerSec,
            DryRun = _dryRun.IsChecked == true,
            FontName = _preset.FontName,
            AppVersion = "2.0.0.0"
        };

        GCodeGenerationResult cal = GCodeGenerator.GenerateCalibrationPage(_font, options);
        if (!cal.Success)
        {
            SetStatus($"Calibration bounds error: {cal.BoundsError}");
            return;
        }

        _layout = new PagedLayoutResult
        {
            Pages = new[] { new PageLayout { PageNumber = 1, Polylines = cal.Polylines, LineCount = 1 } },
            OriginalPointCount = cal.OriginalPointCount,
            SimplifiedPointCount = cal.SimplifiedPointCount
        };
        _gcode = new MultiPageGCodeResult
        {
            Success = true,
            PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = cal.GCode, Polylines = cal.Polylines } },
            CombinedGCodeWithM0 = cal.GCode
        };
        _pageIndex = 0;
        ShowPage();
        SetStatus($"Calibration page ready ({cal.SimplifiedPointCount} points). Dry run: {_dryRun.IsChecked == true}");
    }

    private async Task ShowSimulationAsync()
    {
        if (_gcode is null || _gcode.PageOutputs.Count == 0)
        {
            SetStatus("Generate G-code before simulating.");
            return;
        }

        string gcodeText = _preset.SingleFileWithM0 && _gcode.PageOutputs.Count > 1
            ? _gcode.CombinedGCodeWithM0
            : _gcode.PageOutputs[Math.Clamp(_pageIndex, 0, _gcode.PageOutputs.Count - 1)].GCode;

        GCodeSimulationResult sim = GCodeSimulator.Simulate(
            gcodeText,
            _profile.PenUpCommand,
            _profile.PenDownCommand,
            _profile.DefaultTravelSpeedMmPerSec * 60.0,
            _profile.DefaultDrawSpeedMmPerSec * 60.0);

        string summary =
            $"Simulated from .gcode text (hardware behavior NOT verified)\n" +
            (sim.Segments.Count > 0 && sim.PenDownCount == 0 ? "MODE: DRY RUN (pen never lowers)\n" : "") +
            $"Total path length : {sim.TotalPathLengthMm:0.0} mm\n" +
            $"Pen-down length   : {sim.PenDownLengthMm:0.0} mm\n" +
            $"Pen-up travel     : {sim.PenUpLengthMm:0.0} mm\n" +
            $"Pen lifts / downs : {sim.PenLiftCount} / {sim.PenDownCount}\n" +
            $"Page pauses (M0)  : {sim.PagePauseCount}\n" +
            $"Estimated time    : {sim.EstimatedTimeSeconds:0.0} s\n" +
            $"X range           : {sim.MinX:0.##} .. {sim.MaxX:0.##} mm\n" +
            $"Y range           : {sim.MinY:0.##} .. {sim.MaxY:0.##} mm\n" +
            $"Ended with M2     : {sim.EndedWithProgramEnd}" +
            (sim.Warnings.Count > 0 ? "\nWarnings:\n- " + string.Join("\n- ", sim.Warnings) : "");

        var dlg = new Window
        {
            Title = "G-Code Simulation Summary",
            Width = 520,
            Height = 360,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new TextBox
            {
                Text = summary,
                IsReadOnly = true,
                AcceptsReturn = true,
                FontFamily = new FontFamily("Consolas, Menlo, monospace"),
                Margin = new Thickness(12)
            }
        };
        await dlg.ShowDialog(this);
    }

    private async Task ExportGCodeAsync()
    {
        if (_gcode is null)
        {
            SetStatus("Generate G-code before exporting.");
            return;
        }

        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null)
            return;

        var file = await provider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = "output.gcode",
            DefaultExtension = ".gcode",
            FileTypeChoices = new List<FilePickerFileType>
            {
                new("G-code") { Patterns = new[] { "*.gcode" } },
                new("All files") { Patterns = new[] { "*" } }
            }
        });

        if (file is null)
            return;

        try
        {
            string? localPath = file.TryGetLocalPath();
            if (!string.IsNullOrWhiteSpace(localPath))
            {
                var planned = PlotSessionService.PlanExportFiles(localPath, _gcode, _preset.SingleFileWithM0);
                foreach (var (filePath, content) in planned)
                {
                    await File.WriteAllTextAsync(filePath, content, Encoding.ASCII);
                }
                SetStatus($"Exported {planned.Count} file(s) starting at {Path.GetFileName(planned[0].FilePath)}.");
                return;
            }

            string fallbackContent = _preset.SingleFileWithM0
                ? _gcode.CombinedGCodeWithM0
                : _gcode.PageOutputs[Math.Clamp(_pageIndex, 0, _gcode.PageOutputs.Count - 1)].GCode;

            await using var stream = await file.OpenWriteAsync();
            byte[] bytes = Encoding.ASCII.GetBytes(fallbackContent);
            await stream.WriteAsync(bytes);
            SetStatus($"Exported {fallbackContent.Length} chars to {file.Name}.");
        }
        catch (Exception ex)
        {
            SetStatus($"Could not export: {ex.Message}");
        }
    }

    private void OnPresetSelectionChanged()
    {
        if (_suppressEvents || _presetBox.SelectedItem is not string name)
            return;

        PagePreset? loaded = PagePresetStore.LoadPreset(name);
        if (loaded is null)
            return;

        ApplyPresetToUi(loaded);
        _settings.LastPresetName = loaded.PresetName;
        _settings.Save();
        GeneratePreview();
    }

    private void SyncUiToCurrentPreset()
    {
        _preset.FontName = _fontBox.SelectedItem?.ToString() ?? _preset.FontName;
        _preset.PageWidthMm = Parse(_pageWidth.Text, _preset.PageWidthMm);
        _preset.PageHeightMm = Parse(_pageHeight.Text, _preset.PageHeightMm);
        _preset.MarginLeftMm = Parse(_marginLeft.Text, _preset.MarginLeftMm);
        _preset.MarginRightMm = Parse(_marginRight.Text, _preset.MarginRightMm);
        _preset.MarginTopMm = Parse(_marginTop.Text, _preset.MarginTopMm);
        _preset.MarginBottomMm = Parse(_marginBottom.Text, _preset.MarginBottomMm);
        _preset.LineSpacingMm = Parse(_lineSpacing.Text, _preset.LineSpacingMm);
        _preset.RuledLinePitchMm = Parse(_ruledPitch.Text, _preset.RuledLinePitchMm);
        _preset.LetterSpacingUnits = Parse(_letterSpacing.Text, _preset.LetterSpacingUnits);
        _preset.FontScale = Math.Max(0.05, _fontScale.Value);
        _preset.HandwritingVariationPercent = (int)Math.Round(_variation.Value);
        _preset.VariationSeed = (int)Parse(_seed.Text, _preset.VariationSeed);
        _preset.SingleFileWithM0 = _singleFile.IsChecked == true;
        _preset.DrawTables = _drawTables.IsChecked == true;
        _preset.DrawEquations = _drawEquations.IsChecked == true;
        _preset.Normalize();
    }

    private async Task SavePresetDialogAsync()
    {
        SyncUiToCurrentPreset();

        var nameBox = new TextBox
        {
            Text = string.IsNullOrWhiteSpace(_preset.PresetName) ? "My Book Layout" : _preset.PresetName,
            Watermark = "Preset name (e.g. A5 Journal)"
        };

        var okBtn = new Button { Content = "Save", IsDefault = true };
        var cancelBtn = new Button { Content = "Cancel", IsCancel = true };

        var dlg = new Window
        {
            Title = "Save Page / Book Preset",
            Width = 380,
            Height = 160,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 10,
                Children =
                {
                    new TextBlock { Text = "Preset name (saves page size, margins, font, scale, spacing):" },
                    nameBox,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Children = { cancelBtn, okBtn }
                    }
                }
            }
        };

        string? chosenName = null;
        okBtn.Click += (_, _) =>
        {
            chosenName = nameBox.Text?.Trim();
            dlg.Close();
        };
        cancelBtn.Click += (_, _) => dlg.Close();

        await dlg.ShowDialog(this);
        if (string.IsNullOrWhiteSpace(chosenName))
            return;

        _preset.PresetName = chosenName;
        PagePresetStore.SavePreset(_preset);
        _settings.LastPresetName = _preset.PresetName;
        _settings.Save();

        _suppressEvents = true;
        try
        {
            LoadPresets();
            _presetBox.SelectedItem = _preset.PresetName;
        }
        finally
        {
            _suppressEvents = false;
        }

        GeneratePreview();
        SetStatus($"Saved preset '{_preset.PresetName}'.");
    }

    private void DeleteSelectedPreset()
    {
        if (_presetBox.SelectedItem is not string name)
            return;

        List<string> all = PagePresetStore.ListPresetNames();
        if (all.Count <= 1)
        {
            SetStatus("Cannot delete the last remaining preset.");
            return;
        }

        if (!PagePresetStore.DeletePreset(name))
        {
            SetStatus($"Could not delete preset '{name}'.");
            return;
        }

        LoadPresets();
        string? next = PagePresetStore.ListPresetNames().FirstOrDefault();
        if (next != null)
        {
            PagePreset? loaded = PagePresetStore.LoadPreset(next);
            if (loaded != null)
            {
                ApplyPresetToUi(loaded);
                _settings.LastPresetName = loaded.PresetName;
                _settings.Save();
                GeneratePreview();
            }
        }
        SetStatus($"Deleted preset '{name}'.");
    }

    private void InsertPageBreakAtCaret()
    {
        string text = _input.Text ?? string.Empty;
        int caret = Math.Clamp(_input.CaretIndex, 0, text.Length);
        const string marker = "\n[PAGE BREAK]\n";
        _input.Text = text.Insert(caret, marker);
        _input.CaretIndex = caret + marker.Length;
        _input.Focus();
        GeneratePreview();
        SetStatus("Inserted [PAGE BREAK] marker. Content after it starts on the next page.");
    }

    private void BuildFindBar()
    {
        var prevBtn = new Button { Content = "Prev", Padding = new Thickness(6, 2) };
        var nextBtn = new Button { Content = "Next", Padding = new Thickness(6, 2) };
        var closeBtn = new Button { Content = "×", Padding = new Thickness(6, 2) };

        _findBox.Width = 140;
        _findBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                FindText(!e.KeyModifiers.HasFlag(KeyModifiers.Shift));
                e.Handled = true;
            }
        };
        _findBox.TextChanged += (_, _) => UpdateFindStatus();
        _findMatchCase.IsCheckedChanged += (_, _) => UpdateFindStatus();
        prevBtn.Click += (_, _) => FindText(forward: false);
        nextBtn.Click += (_, _) => FindText(forward: true);
        closeBtn.Click += (_, _) => ToggleFindBar(false);

        _findBar.Child = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Children =
            {
                _findBox,
                prevBtn,
                nextBtn,
                _findMatchCase,
                _findStatus,
                closeBtn
            }
        };
    }

    private void ToggleFindBar(bool show)
    {
        _findBar.IsVisible = show;
        if (show)
        {
            _findBox.Focus();
            _findBox.SelectAll();
            UpdateFindStatus();
        }
        else
        {
            _input.Focus();
        }
    }

    private void UpdateFindStatus()
    {
        string query = _findBox.Text ?? string.Empty;
        string haystack = _input.Text ?? string.Empty;
        if (string.IsNullOrEmpty(query))
        {
            _findStatus.Text = string.Empty;
            return;
        }

        StringComparison cmp = _findMatchCase.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        int count = 0;
        int pos = 0;
        while ((pos = haystack.IndexOf(query, pos, cmp)) >= 0)
        {
            count++;
            pos += query.Length;
        }

        _findStatus.Text = count == 0 ? "0 matches" : $"{count} match(es)";
    }

    private void FindText(bool forward)
    {
        string query = _findBox.Text ?? string.Empty;
        string haystack = _input.Text ?? string.Empty;
        if (string.IsNullOrEmpty(query) || string.IsNullOrEmpty(haystack))
        {
            _findStatus.Text = "0 matches";
            return;
        }

        StringComparison cmp = _findMatchCase.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        int matchIndex;
        if (forward)
        {
            int start = Math.Clamp(Math.Max(_input.SelectionStart, _input.SelectionEnd), 0, haystack.Length);
            matchIndex = haystack.IndexOf(query, start, cmp);
            if (matchIndex < 0 && start > 0)
                matchIndex = haystack.IndexOf(query, 0, cmp);
        }
        else
        {
            int start = Math.Clamp(Math.Min(_input.SelectionStart, _input.SelectionEnd) - 1, 0, haystack.Length - 1);
            matchIndex = haystack.LastIndexOf(query, start, cmp);
            if (matchIndex < 0)
                matchIndex = haystack.LastIndexOf(query, haystack.Length - 1, cmp);
        }

        if (matchIndex < 0)
        {
            _findStatus.Text = "Not found";
            return;
        }

        _input.SelectionStart = matchIndex;
        _input.SelectionEnd = matchIndex + query.Length;
        _input.CaretIndex = matchIndex + query.Length;
        _input.Focus();
        UpdateFindStatus();
    }
}