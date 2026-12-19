using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using _3DWriter.Core;

namespace _3DWriter.Avalonia;

public sealed class MainWindow : Window
{
    private static readonly string[] SimpleFontNames = { "cursive", "futural", "scripts", "timesi", "timesr" };

    private readonly string _fontsDir = Path.Combine(AppContext.BaseDirectory, "fonts");

    private HersheyFont? _font;
    private MachineProfile _profile = new();
    private AppSettings _settings = new();
    private PagePreset _preset = new();
    private PagedLayoutResult? _layout;
    private MultiPageGCodeResult? _gcode;
    private bool _isCalibration;
    private IReadOnlyList<DocumentTable> _importedTables = Array.Empty<DocumentTable>();
    private int _pageIndex;
    private bool _suppressEvents;
    private string? _firstSimpleFontName;
    private string? _firstComplexFontName;
    private readonly Dictionary<string, HersheyFont?> _dropdownFontCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<int> _findMatches = new();
    private int _findCurrent = -1;
    private int _findCaret = -1;
    private string _findQuery = string.Empty;
    private StringComparison _findComparison = StringComparison.Ordinal;

    // Top bar
    private readonly ComboBox _fontBox = new() { Width = 140 };
    private readonly Button _topPreview = new() { Content = "Preview" };
    private readonly CheckBox _simpleFonts = new() { Content = "Simple Fonts", VerticalAlignment = VerticalAlignment.Center };
    private readonly Button _fontGalleryBtn = new() { Content = "Font Gallery..." };
    private readonly ToggleButton _themeToggle = new() { Content = "Dark Theme" };

    // Left column: Text Input, Find, Font Size, Variation, Scale guide
    private readonly TextBox _input = new();
    private readonly TextBox _findBox = new() { Watermark = "Find text..." };
    private readonly CheckBox _findMatchCase = new() { Content = "Case", VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _findStatus = new() { VerticalAlignment = VerticalAlignment.Center, FontSize = 11 };
    private readonly Border _findBar = new() { IsVisible = false, Padding = new Thickness(4), BorderThickness = new Thickness(1), BorderBrush = Brushes.LightGray };
    private readonly Button _insertPageBreak = new() { Content = "Page Break", Padding = new Thickness(6, 2), FontSize = 11 };
    private readonly Button _insertPause = new() { Content = "Pause", Padding = new Thickness(6, 2), FontSize = 11 };
    private readonly Button _toggleFind = new() { Content = "Find (Ctrl+F)", Padding = new Thickness(6, 2), FontSize = 11 };

    private readonly Slider _fontScale = new() { Minimum = 0.05, Maximum = 1.0, TickFrequency = 0.01, IsSnapToTickEnabled = true };
    private readonly TextBlock _fontMmLabel = new() { Width = 54, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _variation = new() { Minimum = 0, Maximum = 100, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly TextBlock _variationLabel = new() { Width = 38, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _seed = new() { Width = 56 };
    private readonly Button _leftPreview = new() { Content = "Preview", Width = 96 };

    // Center column: Preview + Zoom + Page navigation
    private readonly PreviewControl _preview = new() { Margin = new Thickness(4) };
    private readonly RadioButton _zoom1x = new() { Content = "1x", GroupName = "Zoom", IsChecked = true };
    private readonly RadioButton _zoom2x = new() { Content = "2x", GroupName = "Zoom" };
    private readonly RadioButton _zoom4x = new() { Content = "4x", GroupName = "Zoom" };
    private readonly Button _prev = new() { Content = "< Prev", Padding = new Thickness(8, 2) };
    private readonly Button _next = new() { Content = "Next >", Padding = new Thickness(8, 2) };
    private readonly TextBlock _pageInfo = new() { VerticalAlignment = VerticalAlignment.Center };

    // Right column: GRBL Plotter settings & actions
    private readonly Button _machineProfileBtn = new() { Content = "Machine Profile..." };
    private readonly ComboBox _presetBox = new();
    private readonly Button _savePreset = new() { Content = "Save", Padding = new Thickness(8, 2) };
    private readonly Button _deletePreset = new() { Content = "Del", Padding = new Thickness(8, 2) };
    private readonly ComboBox _pageSizeBox = new();
    private readonly TextBox _pageWidth = new();
    private readonly TextBox _pageHeight = new();
    private readonly TextBox _marginLeft = new();
    private readonly TextBox _marginRight = new();
    private readonly TextBox _marginTop = new();
    private readonly TextBox _marginBottom = new();
    private readonly TextBox _penUp = new();
    private readonly TextBox _penDown = new();
    private readonly TextBox _penWait = new();
    private readonly TextBox _travelSpeed = new();
    private readonly TextBox _drawSpeed = new();
    private readonly TextBox _lineSpacing = new();
    private readonly TextBox _ruledPitch = new();
    private readonly TextBox _letterSpacing = new();
    private readonly CheckBox _invertX = new() { Content = "Inv X" };
    private readonly CheckBox _invertY = new() { Content = "Inv Y" };
    private readonly CheckBox _swapXY = new() { Content = "Swap" };
    private readonly CheckBox _dryRun = new() { Content = "(pen is always up)", IsChecked = true };
    private readonly CheckBox _singleFile = new() { Content = "Single .gcode file with M0 page pauses" };
    private readonly CheckBox _drawTables = new() { Content = "Draw tables" };
    private readonly CheckBox _drawEquations = new() { Content = "Draw equations" };
    private readonly Button _generateGCodeBtn = new() { Content = "Generate GCode", Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _sendToUgsBtn = new() { Content = "Send to UGS (Auto)", Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _streamBtn = new() { Content = "Stream to Machine (Serial)", Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _simulateBtn = new() { Content = "Simulate GCode", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _calibrationBtn = new() { Content = "Calibration Page", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _calPauseBtn = new() { Content = "Calibrate Pause/Break", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _setHomeBtn = new() { Content = "Set Home", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly Button _resetHomeBtn = new() { Content = "Reset Home", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };

    // Bottom status bar
    private readonly TextBlock _statusFont = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _statusStats = new() { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _statusHardware = new()
    {
        Text = "GRBL Pen Plotter (machine defaults unverified - run Dry run first)",
        VerticalAlignment = VerticalAlignment.Center,
        HorizontalAlignment = HorizontalAlignment.Right,
        Foreground = Brushes.DimGray
    };

    public MainWindow()
    {
        Title = "3DWriter (GRBL Pen Plotter)";
        Width = 1280;
        Height = 820;
        MinWidth = 1020;
        MinHeight = 680;

        _profile = MachineProfile.LoadOrCreateDefault();
        _settings = AppSettings.LoadOrCreateDefault(_profile);
        PagePresetStore.EnsureDefaultPresets();

        BuildUi();
        LoadFonts();
        LoadPresets();
        ApplyProfileToUi();
        ApplyAvaloniaTheme(_settings.DarkTheme);

        var initialPreset = PagePresetStore.LoadPreset(_settings.LastPresetName)
            ?? PagePresetStore.LoadPreset("Default A4")
            ?? new PagePreset();
        ApplyPresetToUi(initialPreset);
        GeneratePreview();
    }

    private void BuildUi()
    {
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

        var root = new Grid();
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Menu
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Top bar
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: 3-column body
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: Status bar

        // Row 0: Menu
        var menu = BuildMenuBar();
        Grid.SetRow(menu, 0);
        root.Children.Add(menu);

        // Row 1: Top font bar
        var topBar = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(8, 5)
        };
        var topBarPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        topBarPanel.Children.Add(new TextBlock { Text = "Font", VerticalAlignment = VerticalAlignment.Center });
        _fontBox.MaxDropDownHeight = 460;
        _fontBox.ItemTemplate = new FuncDataTemplate<string>((fontName, _) => BuildFontDropdownItem(fontName));
        _fontBox.SelectionChanged += (_, _) =>
        {
            if (!_suppressEvents) GeneratePreview();
        };
        _topPreview.Click += (_, _) => GeneratePreview();
        _simpleFonts.IsCheckedChanged += (_, _) =>
        {
            if (!_suppressEvents)
            {
                string? current = _fontBox.SelectedItem?.ToString();
                LoadFonts(current);
            }
        };
        _fontGalleryBtn.Click += async (_, _) => await ShowFontGalleryAsync();
        _themeToggle.IsCheckedChanged += (_, _) =>
        {
            if (_suppressEvents) return;
            bool dark = _themeToggle.IsChecked == true;
            ApplyAvaloniaTheme(dark);
            _settings.DarkTheme = dark;
            _settings.Save();
        };
        topBarPanel.Children.Add(_fontBox);
        topBarPanel.Children.Add(_topPreview);
        topBarPanel.Children.Add(_simpleFonts);
        topBarPanel.Children.Add(_fontGalleryBtn);
        topBarPanel.Children.Add(_themeToggle);
        topBar.Child = topBarPanel;
        Grid.SetRow(topBar, 1);
        root.Children.Add(topBar);

        // Row 2: 3-Column body
        var body = new Grid { Margin = new Thickness(10) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(340) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(330) });

        var leftCol = BuildLeftColumn();
        Grid.SetColumn(leftCol, 0);
        body.Children.Add(leftCol);

        var centerCol = BuildCenterColumn();
        Grid.SetColumn(centerCol, 1);
        body.Children.Add(centerCol);

        var rightCol = BuildRightColumn();
        Grid.SetColumn(rightCol, 2);
        body.Children.Add(rightCol);

        Grid.SetRow(body, 2);
        root.Children.Add(body);

        // Row 3: Status bar
        var statusBorder = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(220, 220, 220)),
            BorderThickness = new Thickness(0, 1, 0, 0),
            Padding = new Thickness(10, 4)
        };
        var statusGrid = new Grid();
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(160) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        statusGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_statusFont, 0);
        Grid.SetColumn(_statusStats, 1);
        Grid.SetColumn(_statusHardware, 2);
        statusGrid.Children.Add(_statusFont);
        statusGrid.Children.Add(_statusStats);
        statusGrid.Children.Add(_statusHardware);
        statusBorder.Child = statusGrid;
        Grid.SetRow(statusBorder, 3);
        root.Children.Add(statusBorder);

        Content = root;
    }

    private Menu BuildMenuBar()
    {
        var openItem = new MenuItem { Header = "Open (.txt/.docx/.pdf)..." };
        openItem.Click += async (_, _) => await OpenTextAsync();

        var exportItem = new MenuItem { Header = "Export G-code..." };
        exportItem.Click += async (_, _) => await ExportGCodeAsync();

        var exitItem = new MenuItem { Header = "Exit" };
        exitItem.Click += (_, _) => Close();

        var fileMenu = new MenuItem
        {
            Header = "File",
            ItemsSource = new[] { openItem, exportItem, exitItem }
        };

        var machineItem = new MenuItem { Header = "Machine Profile..." };
        machineItem.Click += async (_, _) => await ShowMachineProfileDialogAsync();

        var settingsMenu = new MenuItem
        {
            Header = "Settings",
            ItemsSource = new[] { machineItem }
        };

        var simItem = new MenuItem { Header = "Simulate G-code" };
        simItem.Click += async (_, _) => await ShowSimulationAsync();

        var calItem = new MenuItem { Header = "Calibration Page" };
        calItem.Click += (_, _) => GenerateCalibrationPreview();

        var galleryItem = new MenuItem { Header = "Font Gallery..." };
        galleryItem.Click += async (_, _) => await ShowFontGalleryAsync();

        var toolsMenu = new MenuItem
        {
            Header = "Tools",
            ItemsSource = new[] { galleryItem, simItem, calItem }
        };

        var aboutItem = new MenuItem { Header = "About 3DWriter" };
        aboutItem.Click += async (_, _) => await ShowAboutDialogAsync();

        var helpMenu = new MenuItem
        {
            Header = "Help",
            ItemsSource = new[] { aboutItem }
        };

        return new Menu { ItemsSource = new[] { fileMenu, settingsMenu, toolsMenu, helpMenu } };
    }

    private Control BuildLeftColumn()
    {
        var leftGrid = new Grid { Margin = new Thickness(0, 0, 12, 0) };
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 0: Header
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 1: Find bar
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // 2: TextBox
        leftGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // 3: Controls below

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Margin = new Thickness(0, 0, 0, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(new TextBlock { Text = "Text Input", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold });
        _insertPageBreak.Click += (_, _) => InsertPageBreakAtCaret();
        _insertPause.Click += async (_, _) => await InsertPauseDialogAsync();
        _toggleFind.Click += (_, _) => ToggleFindBar(!_findBar.IsVisible);
        header.Children.Add(_insertPageBreak);
        header.Children.Add(_insertPause);
        header.Children.Add(_toggleFind);
        Grid.SetRow(header, 0);
        leftGrid.Children.Add(header);

        BuildFindBar();
        _findBar.Margin = new Thickness(0, 0, 0, 4);
        Grid.SetRow(_findBar, 1);
        leftGrid.Children.Add(_findBar);

        _input.AcceptsReturn = true;
        _input.TextWrapping = TextWrapping.Wrap;
        _input.Text = "Welcome to 3DWriter\nDraw your handwriting on a GRBL pen plotter.";
        _input.TextChanged += (_, _) =>
        {
            if (!_suppressEvents && PlotSessionService.ShouldClearImportedTablesOnEdit(true, _importedTables.Count))
                _importedTables = Array.Empty<DocumentTable>();
        };
        Grid.SetRow(_input, 2);
        leftGrid.Children.Add(_input);

        var bottom = new StackPanel { Spacing = 8, Margin = new Thickness(0, 10, 0, 0) };

        // Font Size slider + mm readout
        var fontRow = new Grid();
        fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        fontRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        fontRow.Children.Add(new TextBlock { Text = "Font Size", VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_fontScale, 1);
        fontRow.Children.Add(_fontScale);
        Grid.SetColumn(_fontMmLabel, 2);
        fontRow.Children.Add(_fontMmLabel);
        _fontScale.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty)
                UpdateFontMmLabel();
        };
        bottom.Children.Add(fontRow);

        // Variation slider + % + Seed
        var varRow = new Grid();
        varRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });
        varRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        varRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        varRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        varRow.Children.Add(new TextBlock { Text = "Variation", VerticalAlignment = VerticalAlignment.Center });
        Grid.SetColumn(_variation, 1);
        varRow.Children.Add(_variation);
        Grid.SetColumn(_variationLabel, 2);
        varRow.Children.Add(_variationLabel);
        var seedPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
        seedPanel.Children.Add(new TextBlock { Text = "Seed:", VerticalAlignment = VerticalAlignment.Center });
        seedPanel.Children.Add(_seed);
        Grid.SetColumn(seedPanel, 3);
        varRow.Children.Add(seedPanel);
        _variation.PropertyChanged += (_, e) =>
        {
            if (e.Property == RangeBase.ValueProperty)
                _variationLabel.Text = $"{(int)Math.Round(_variation.Value)}%";
        };
        bottom.Children.Add(varRow);

        // Scale guide + Preview button
        var guideRow = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        guideRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        guideRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var guideStack = new StackPanel { Spacing = 2 };
        guideStack.Children.Add(new TextBlock { Text = "Scale guide", FontWeight = FontWeight.Bold });
        guideStack.Children.Add(new TextBlock { Text = "Letter Writing: 7.5mm", FontSize = 12 });
        guideStack.Children.Add(new TextBlock { Text = "Letter Heading: 13mm", FontSize = 12 });
        guideStack.Children.Add(new TextBlock { Text = "Title: 18.5mm", FontSize = 12 });
        guideRow.Children.Add(guideStack);

        _leftPreview.VerticalAlignment = VerticalAlignment.Center;
        _leftPreview.Click += (_, _) => GeneratePreview();
        Grid.SetColumn(_leftPreview, 1);
        guideRow.Children.Add(_leftPreview);
        bottom.Children.Add(guideRow);

        Grid.SetRow(bottom, 3);
        leftGrid.Children.Add(bottom);
        return leftGrid;
    }

    private Control BuildCenterColumn()
    {
        var center = new Grid { Margin = new Thickness(0, 0, 12, 0) };
        center.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        center.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            Margin = new Thickness(0, 0, 0, 4),
            VerticalAlignment = VerticalAlignment.Center
        };
        header.Children.Add(new TextBlock { Text = "Preview", VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeight.SemiBold });

        _zoom1x.IsCheckedChanged += (_, _) => { if (_zoom1x.IsChecked == true) _preview.ZoomFactor = 1.0; };
        _zoom2x.IsCheckedChanged += (_, _) => { if (_zoom2x.IsChecked == true) _preview.ZoomFactor = 2.0; };
        _zoom4x.IsCheckedChanged += (_, _) => { if (_zoom4x.IsChecked == true) _preview.ZoomFactor = 4.0; };
        header.Children.Add(_zoom1x);
        header.Children.Add(_zoom2x);
        header.Children.Add(_zoom4x);

        _prev.Click += (_, _) => ChangePage(-1);
        _next.Click += (_, _) => ChangePage(1);
        header.Children.Add(_prev);
        header.Children.Add(_pageInfo);
        header.Children.Add(_next);
        Grid.SetRow(header, 0);
        center.Children.Add(header);

        var scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Content = _preview
        };
        var frame = new Border
        {
            BorderBrush = new SolidColorBrush(Color.FromRgb(180, 180, 180)),
            BorderThickness = new Thickness(1),
            Background = Brushes.White,
            Child = scroll
        };
        Grid.SetRow(frame, 1);
        center.Children.Add(frame);

        return center;
    }

    private Control BuildRightColumn()
    {
        var rightScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var right = new StackPanel { Spacing = 6 };
        rightScroll.Content = right;

        // GRBL Plotter header + Machine Profile...
        var headerGrid = new Grid();
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        headerGrid.Children.Add(new TextBlock { Text = "GRBL Plotter", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        _machineProfileBtn.Click += async (_, _) => await ShowMachineProfileDialogAsync();
        Grid.SetColumn(_machineProfileBtn, 1);
        headerGrid.Children.Add(_machineProfileBtn);
        right.Children.Add(headerGrid);

        // Preset + Save + Del
        _presetBox.SelectionChanged += (_, _) => OnPresetSelectionChanged();
        _savePreset.Click += async (_, _) => await SavePresetDialogAsync();
        _deletePreset.Click += (_, _) => DeleteSelectedPreset();
        var presetGrid = new Grid();
        presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        presetGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_presetBox, 0);
        Grid.SetColumn(_savePreset, 1);
        Grid.SetColumn(_deletePreset, 2);
        presetGrid.Children.Add(_presetBox);
        presetGrid.Children.Add(_savePreset);
        presetGrid.Children.Add(_deletePreset);
        right.Children.Add(MakeRow("Preset", presetGrid));

        // Page Size dropdown
        _pageSizeBox.Items.Add("A4 (210 x 297 mm)");
        _pageSizeBox.Items.Add("Letter (215.9 x 279.4 mm)");
        _pageSizeBox.Items.Add("A5 (148 x 210 mm)");
        _pageSizeBox.Items.Add("Custom");
        _pageSizeBox.SelectionChanged += (_, _) => OnPageSizeChanged();
        right.Children.Add(MakeRow("Page Size", _pageSizeBox));

        right.Children.Add(MakePairRow("Page W / H", _pageWidth, _pageHeight, "mm"));
        right.Children.Add(MakePairRow("Margin L / R", _marginLeft, _marginRight, "mm"));
        right.Children.Add(MakePairRow("Margin T / B", _marginTop, _marginBottom, "mm"));
        right.Children.Add(MakeSingleRow("Pen up", _penUp, "cmd"));
        right.Children.Add(MakeSingleRow("Pen down", _penDown, "cmd"));
        right.Children.Add(MakeSingleRow("Pen wait", _penWait, "sec"));
        right.Children.Add(MakeSingleRow("Travel Speed", _travelSpeed, "mm/sec"));
        right.Children.Add(MakeSingleRow("Draw Speed", _drawSpeed, "mm/sec"));

        var lineGrid = new Grid();
        lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        Grid.SetColumn(_lineSpacing, 0);
        var slash = new TextBlock { Text = "/", VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(slash, 1);
        Grid.SetColumn(_ruledPitch, 2);
        var mmLbl = new TextBlock { Text = "mm", VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(mmLbl, 3);
        lineGrid.Children.Add(_lineSpacing);
        lineGrid.Children.Add(slash);
        lineGrid.Children.Add(_ruledPitch);
        lineGrid.Children.Add(mmLbl);
        right.Children.Add(MakeRow("Line Gap/Pitch", lineGrid));

        right.Children.Add(MakeSingleRow("Letter Spacing", _letterSpacing, "units"));

        var axesPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        axesPanel.Children.Add(_invertX);
        axesPanel.Children.Add(_invertY);
        axesPanel.Children.Add(_swapXY);
        right.Children.Add(MakeRow("Axes", axesPanel));

        right.Children.Add(MakeRow("Dry run", _dryRun));
        right.Children.Add(_singleFile);

        var extraChecks = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        extraChecks.Children.Add(_drawTables);
        extraChecks.Children.Add(_drawEquations);
        right.Children.Add(extraChecks);

        _sendToUgsBtn.Click += (_, _) => SendCurrentToUgs();
        right.Children.Add(_sendToUgsBtn);

        _streamBtn.Click += async (_, _) => await StreamCurrentToMachineAsync();
        right.Children.Add(_streamBtn);

        _generateGCodeBtn.Click += async (_, _) => await GenerateAndExportGCodeAsync();
        right.Children.Add(_generateGCodeBtn);

        var bottomBtns = new Grid();
        bottomBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        bottomBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _simulateBtn.Click += async (_, _) => await ShowSimulationAsync();
        _calibrationBtn.Click += (_, _) => GenerateCalibrationPreview();
        Grid.SetColumn(_simulateBtn, 0);
        Grid.SetColumn(_calibrationBtn, 1);
        bottomBtns.Children.Add(_simulateBtn);
        bottomBtns.Children.Add(_calibrationBtn);
        right.Children.Add(bottomBtns);

        _calPauseBtn.Click += (_, _) => GeneratePauseBreakCalibrationPreview();
        right.Children.Add(_calPauseBtn);

        var homeBtns = new Grid();
        homeBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        homeBtns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _setHomeBtn.Click += async (_, _) => await RunHomeCommandAsync(resetHome: false);
        _resetHomeBtn.Click += async (_, _) => await RunHomeCommandAsync(resetHome: true);
        Grid.SetColumn(_setHomeBtn, 0);
        Grid.SetColumn(_resetHomeBtn, 1);
        homeBtns.Children.Add(_setHomeBtn);
        homeBtns.Children.Add(_resetHomeBtn);
        right.Children.Add(homeBtns);

        return rightScroll;
    }

    private static Control MakeRow(string label, Control control)
    {
        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 });
        Grid.SetColumn(control, 1);
        row.Children.Add(control);
        return row;
    }

    private static Control MakeSingleRow(string label, TextBox box, string unit)
    {
        var panel = new Grid();
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        Grid.SetColumn(box, 0);
        var unitLbl = new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        Grid.SetColumn(unitLbl, 1);
        panel.Children.Add(box);
        panel.Children.Add(unitLbl);
        return MakeRow(label, panel);
    }

    private static Control MakePairRow(string label, TextBox first, TextBox second, string unit)
    {
        var panel = new Grid();
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(46) });
        Grid.SetColumn(first, 0);
        Grid.SetColumn(second, 1);
        var unitLbl = new TextBlock { Text = unit, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        Grid.SetColumn(unitLbl, 2);
        panel.Children.Add(first);
        panel.Children.Add(second);
        panel.Children.Add(unitLbl);
        return MakeRow(label, panel);
    }

    private void LoadFonts(string? preferredFont = null)
    {
        bool prevSuppress = _suppressEvents;
        _suppressEvents = true;
        try
        {
            _fontBox.Items.Clear();
            if (!Directory.Exists(_fontsDir))
                return;

            List<string> allNames = Directory.GetFiles(_fontsDir, "*.cmf")
                .Select(Path.GetFileNameWithoutExtension)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Cast<string>()
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
                .ToList();

            var simple = SimpleFontNames
                .Where(s => allNames.Contains(s, StringComparer.OrdinalIgnoreCase))
                .Select(s => allNames.First(a => string.Equals(a, s, StringComparison.OrdinalIgnoreCase)))
                .ToList();
            var complex = allNames
                .Where(n => !SimpleFontNames.Contains(n, StringComparer.OrdinalIgnoreCase))
                .ToList();

            _firstSimpleFontName = simple.FirstOrDefault();
            _firstComplexFontName = _simpleFonts.IsChecked == true ? null : complex.FirstOrDefault();

            IEnumerable<string> ordered = _simpleFonts.IsChecked == true
                ? (simple.Count > 0 ? simple : allNames)
                : simple.Concat(complex);

            foreach (string name in ordered)
                _fontBox.Items.Add(name);

            if (!string.IsNullOrWhiteSpace(preferredFont) && _fontBox.Items.Contains(preferredFont))
                _fontBox.SelectedItem = preferredFont;
            else if (_fontBox.Items.Count > 0)
                _fontBox.SelectedIndex = 0;
        }
        finally
        {
            _suppressEvents = prevSuppress;
        }
    }

    private void LoadPresets()
    {
        _presetBox.Items.Clear();
        foreach (string name in PagePresetStore.ListPresetNames())
            _presetBox.Items.Add(name);
    }

    private void ApplyProfileToUi()
    {
        _suppressEvents = true;
        try
        {
            _penUp.Text = _profile.PenUpCommand;
            _penDown.Text = _profile.PenDownCommand;
            _penWait.Text = _profile.PenMoveWaitSeconds.ToString("0.###", CultureInfo.InvariantCulture);
            _travelSpeed.Text = _profile.DefaultTravelSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
            _drawSpeed.Text = _profile.DefaultDrawSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
            _invertX.IsChecked = _profile.InvertX;
            _invertY.IsChecked = _profile.InvertY;
            _swapXY.IsChecked = _profile.SwapXY;
        }
        finally
        {
            _suppressEvents = false;
        }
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
            _variationLabel.Text = $"{(int)Math.Round(_variation.Value)}%";
            _singleFile.IsChecked = preset.SingleFileWithM0;
            _drawTables.IsChecked = preset.DrawTables;
            _drawEquations.IsChecked = preset.DrawEquations;

            UpdatePageSizeSelector(preset.PageWidthMm, preset.PageHeightMm);

            if (!_fontBox.Items.Contains(preset.FontName))
                LoadFonts(preset.FontName);
            _fontBox.SelectedItem = preset.FontName;
            _presetBox.SelectedItem = preset.PresetName;

            _font = HersheyFont.LoadByName(_fontsDir, preset.FontName);
            UpdateFontMmLabel();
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

    private void UpdatePageSizeSelector(double w, double h)
    {
        if (Math.Abs(w - 210.0) < 0.2 && Math.Abs(h - 297.0) < 0.2)
            _pageSizeBox.SelectedIndex = 0;
        else if (Math.Abs(w - 215.9) < 0.2 && Math.Abs(h - 279.4) < 0.2)
            _pageSizeBox.SelectedIndex = 1;
        else if (Math.Abs(w - 148.0) < 0.2 && Math.Abs(h - 210.0) < 0.2)
            _pageSizeBox.SelectedIndex = 2;
        else
            _pageSizeBox.SelectedIndex = 3;
    }

    private void OnPageSizeChanged()
    {
        if (_suppressEvents)
            return;

        switch (_pageSizeBox.SelectedIndex)
        {
            case 0:
                _pageWidth.Text = "210";
                _pageHeight.Text = "297";
                break;
            case 1:
                _pageWidth.Text = "215.9";
                _pageHeight.Text = "279.4";
                break;
            case 2:
                _pageWidth.Text = "148";
                _pageHeight.Text = "210";
                break;
            default:
                return;
        }
        GeneratePreview();
    }

    private void UpdateFontMmLabel()
    {
        double h = (_font?.Height ?? 32.0) * Math.Max(0.05, _fontScale.Value);
        _fontMmLabel.Text = $"{h:0.0} mm";
    }

    private void SyncUiToCurrentState()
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

        _profile.PenUpCommand = string.IsNullOrWhiteSpace(_penUp.Text) ? _profile.PenUpCommand : _penUp.Text.Trim();
        _profile.PenDownCommand = string.IsNullOrWhiteSpace(_penDown.Text) ? _profile.PenDownCommand : _penDown.Text.Trim();
        _profile.PenMoveWaitSeconds = Math.Max(0, Parse(_penWait.Text, _profile.PenMoveWaitSeconds));
        _profile.DefaultTravelSpeedMmPerSec = Math.Max(1, Parse(_travelSpeed.Text, _profile.DefaultTravelSpeedMmPerSec));
        _profile.DefaultDrawSpeedMmPerSec = Math.Max(1, Parse(_drawSpeed.Text, _profile.DefaultDrawSpeedMmPerSec));
        _profile.InvertX = _invertX.IsChecked == true;
        _profile.InvertY = _invertY.IsChecked == true;
        _profile.SwapXY = _swapXY.IsChecked == true;
        _profile.Normalize();
    }

    private void GeneratePreview()
    {
        if (_suppressEvents || _font == null)
            return;

        _isCalibration = false;

        try
        {
            if (_fontBox.SelectedItem is string fontName)
                _font = HersheyFont.LoadByName(_fontsDir, fontName);

            SyncUiToCurrentState();
            UpdateFontMmLabel();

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
                _pageInfo.Text = "Page 0 of 0";
                _statusFont.Text = $"Font: {_preset.FontName}";
                SetStatus($"Generation error: {result.GCodeResult.BoundsError}");
                return;
            }

            _layout = result.LayoutResult;
            _gcode = result.GCodeResult;
            _pageIndex = 0;
            ShowPage();

            double charHeight = _font.Height * _preset.FontScale;
            double stepMm = _layout.EffectiveLinePitchMm;
            _statusFont.Text = $"Font: {_preset.FontName}";
            string skipSuffix = result.FilterResult.SkippedCount > 0
                ? $" | Skipped: {result.FilterResult.SkippedCount}"
                : string.Empty;
            SetStatus($"Pages: {_gcode.PageOutputs.Count} | Points: {_layout.OriginalPointCount} -> {_layout.SimplifiedPointCount} | Height: {charHeight:0.0}mm | Step: {stepMm:0.0}mm{skipSuffix}");
        }
        catch (Exception ex)
        {
            _layout = null;
            _gcode = null;
            _preview.Polylines = Array.Empty<PlotPolyline>();
            _pageInfo.Text = "Page 0 of 0";
            SetStatus($"Error: {ex.Message}");
        }
    }

    private void ShowPage()
    {
        var layout = _layout;
        if (layout is null || layout.Pages.Count == 0)
        {
            _pageInfo.Text = "Page 0 of 0";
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
        _pageInfo.Text = $"Page {_pageIndex + 1} of {layout.Pages.Count}";
        _prev.IsEnabled = _pageIndex > 0;
        _next.IsEnabled = _pageIndex < layout.Pages.Count - 1;
    }

    private void ChangePage(int delta)
    {
        _pageIndex += delta;
        ShowPage();
    }

    private void SetStatus(string message) => _statusStats.Text = message;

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

        SyncUiToCurrentState();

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
            SetStatus($"Calibration error: {cal.BoundsError}");
            return;
        }

        _layout = new PagedLayoutResult
        {
            Pages = new[]
            {
                new PageLayout
                {
                    PageNumber = 1,
                    Polylines = cal.Polylines,
                    LineCount = 1
                }
            },
            OriginalPointCount = cal.OriginalPointCount,
            SimplifiedPointCount = cal.SimplifiedPointCount,
            EffectiveLinePitchMm = _preset.RuledLinePitchMm
        };

        _gcode = new MultiPageGCodeResult
        {
            Success = true,
            PageOutputs = new[]
            {
                new PageGCodeOutput
                {
                    PageNumber = 1,
                    GCode = cal.GCode
                }
            },
            CombinedGCodeWithM0 = cal.GCode,
            OriginalPointCount = cal.OriginalPointCount,
            SimplifiedPointCount = cal.SimplifiedPointCount
        };

        _pageIndex = 0;
        ShowPage();
        SetStatus($"Calibration page ready: {cal.SimplifiedPointCount} points. Dry run: {options.DryRun}");
    }

    private async Task GenerateAndExportGCodeAsync()
    {
        GeneratePreview();
        if (_gcode is null)
            return;
        await ExportGCodeAsync();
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

        var dlg = new GCodeSimulatorWindow(gcodeText, _profile, _preset.PageWidthMm, _preset.PageHeightMm);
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

    private async Task ShowMachineProfileDialogAsync()
    {
        SyncUiToCurrentState();

        var nameBox = new TextBox { Text = _profile.ProfileName };
        var maxWBox = new TextBox { Text = _profile.MaxMachineWidthMm.ToString("0.###", CultureInfo.InvariantCulture) };
        var maxDBox = new TextBox { Text = _profile.MaxMachineDepthMm.ToString("0.###", CultureInfo.InvariantCulture) };
        var tolBox = new TextBox { Text = _profile.CollinearToleranceMm.ToString("0.###", CultureInfo.InvariantCulture) };
        var pauseBox = new TextBox { Text = _profile.PauseCommand };
        var breakBox = new TextBox { Text = _profile.PageBreakCommand };
        var ugsBox = new TextBox { Text = _profile.UgsExecutablePath, Watermark = "Optional path to ugsplatform64.exe" };
        var negCheck = new CheckBox { Content = "Allow negative travel (only if GRBL machine allows < 0)", IsChecked = _profile.AllowNegativeTravel };
        var saveBtn = new Button { Content = "Save Profile", IsDefault = true };
        var cancelBtn = new Button { Content = "Cancel", IsCancel = true };

        var stack = new StackPanel
        {
            Margin = new Thickness(14),
            Spacing = 8,
            Children =
            {
                MakeRow("Profile Name", nameBox),
                MakeRow("Max Width (mm)", maxWBox),
                MakeRow("Max Depth (mm)", maxDBox),
                MakeRow("Collinear Tol (mm)", tolBox),
                MakeRow("Pause Cmd", pauseBox),
                MakeRow("Page Break Cmd", breakBox),
                MakeRow("UGS Path", ugsBox),
                negCheck,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Right,
                    Spacing = 8,
                    Margin = new Thickness(0, 8, 0, 0),
                    Children = { cancelBtn, saveBtn }
                }
            }
        };

        var dlg = new Window
        {
            Title = "Machine Profile",
            Width = 480,
            Height = 390,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = stack
        };

        bool saved = false;
        saveBtn.Click += (_, _) =>
        {
            _profile.ProfileName = string.IsNullOrWhiteSpace(nameBox.Text) ? _profile.ProfileName : nameBox.Text.Trim();
            _profile.MaxMachineWidthMm = Math.Max(10, Parse(maxWBox.Text, _profile.MaxMachineWidthMm));
            _profile.MaxMachineDepthMm = Math.Max(10, Parse(maxDBox.Text, _profile.MaxMachineDepthMm));
            _profile.CollinearToleranceMm = Math.Max(0, Parse(tolBox.Text, _profile.CollinearToleranceMm));
            _profile.PauseCommand = string.IsNullOrWhiteSpace(pauseBox.Text) ? "M0" : pauseBox.Text.Trim();
            _profile.PageBreakCommand = string.IsNullOrWhiteSpace(breakBox.Text) ? "M0" : breakBox.Text.Trim();
            _profile.UgsExecutablePath = (ugsBox.Text ?? string.Empty).Trim();
            _profile.AllowNegativeTravel = negCheck.IsChecked == true;
            _profile.Normalize();
            _profile.Save();
            saved = true;
            dlg.Close();
        };
        cancelBtn.Click += (_, _) => dlg.Close();

        await dlg.ShowDialog(this);
        if (saved)
        {
            GeneratePreview();
            SetStatus($"Saved machine profile '{_profile.ProfileName}'.");
        }
    }

    private void SendCurrentToUgs()
    {
        if (!_isCalibration)
            GeneratePreview();
        if (_gcode is null || !_gcode.Success)
        {
            SetStatus("Fix layout or bounds errors before sending to UGS.");
            return;
        }

        UgsLaunchResult launch = UgsLauncher.SendToUgs(
            _gcode,
            _preset.SingleFileWithM0,
            _profile.UgsExecutablePath);
        SetStatus(launch.Message);
    }

    private async Task RunHomeCommandAsync(bool resetHome)
    {
        SyncUiToCurrentState();
        string title = resetHome ? "Reset Home" : "Set Home";
        string gcode = resetHome
            ? GCodeGenerator.GenerateResetHomeGCode(_profile)
            : GCodeGenerator.GenerateSetHomeGCode(_profile);

        string[] ports = SerialGrblTransport.ListPorts();
        if (!string.IsNullOrWhiteSpace(_profile.SerialPortName) &&
            ports.Contains(_profile.SerialPortName, StringComparer.OrdinalIgnoreCase))
        {
            SetStatus($"{title}: streaming to {_profile.SerialPortName}...");
            GrblStreamResult res = await Task.Run(() =>
            {
                using var transport = new SerialGrblTransport(_profile.SerialPortName, _profile.BaudRate);
                return GrblStreamer.Stream(transport, gcode, safePenUpLine: _profile.PenUpCommand);
            });
            SetStatus($"{title}: {GrblStreamer.DescribeResult(res)}");
            return;
        }

        var job = new MultiPageGCodeResult
        {
            Success = true,
            PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = gcode } },
            CombinedGCodeWithM0 = gcode
        };
        UgsLaunchResult launch = UgsLauncher.SendToUgs(
            job,
            singleFileWithM0: true,
            _profile.UgsExecutablePath,
            jobPrefix: resetHome ? "reset_home" : "set_home");
        SetStatus($"{title}: {launch.Message}");
    }

    private async Task StreamCurrentToMachineAsync()
    {
        GeneratePreview();
        if (_gcode is null || !_gcode.Success)
        {
            SetStatus("Fix layout or bounds errors before streaming.");
            return;
        }

        string[] ports = SerialGrblTransport.ListPorts();
        if (ports.Length == 0)
        {
            SetStatus("No serial ports detected. Connect Arduino/GRBL or use 'Send to UGS (Auto)'.");
            return;
        }

        var portBox = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch };
        foreach (string p in ports)
            portBox.Items.Add(p);
        portBox.SelectedItem = !string.IsNullOrWhiteSpace(_profile.SerialPortName) && ports.Contains(_profile.SerialPortName)
            ? _profile.SerialPortName
            : ports[0];

        var baudBox = new TextBox { Text = _profile.BaudRate.ToString(CultureInfo.InvariantCulture) };
        var progressLbl = new TextBlock { Text = "Ready. (Direct serial streaming is NOT hardware-verified; test Dry run first.)", TextWrapping = TextWrapping.Wrap };
        var startBtn = new Button { Content = "Start Stream" };
        var stopBtn = new Button { Content = "Stop / Close" };

        var dlg = new Window
        {
            Title = "Stream Directly to GRBL (No UGS)",
            Width = 460,
            Height = 250,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(14),
                Spacing = 8,
                Children =
                {
                    MakeRow("Serial Port", portBox),
                    MakeRow("Baud Rate", baudBox),
                    progressLbl,
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Spacing = 8,
                        Children = { startBtn, stopBtn }
                    }
                }
            }
        };

        using var cts = new CancellationTokenSource();
        bool running = false;

        stopBtn.Click += (_, _) =>
        {
            if (running)
            {
                cts.Cancel();
                progressLbl.Text = "Stopping (sending feed hold & soft reset)...";
            }
            else
            {
                dlg.Close();
            }
        };

        startBtn.Click += async (_, _) =>
        {
            if (portBox.SelectedItem is not string portName)
                return;
            if (!int.TryParse(baudBox.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int baud) || baud <= 0)
                baud = 115200;

            _profile.SerialPortName = portName;
            _profile.BaudRate = baud;
            _profile.Save();

            running = true;
            startBtn.IsEnabled = false;
            string gcode = _gcode.CombinedGCodeWithM0;

            GrblStreamResult res = await Task.Run(() =>
            {
                using var transport = new SerialGrblTransport(portName, baud);
                return GrblStreamer.Stream(
                    transport,
                    gcode,
                    progress: p => Dispatcher.UIThread.Post(() =>
                        progressLbl.Text = $"{p.LinesSent}/{p.TotalLines} ({p.State}): {p.CurrentLine}"),
                    onPause: _ => Dispatcher.UIThread.InvokeAsync(async () =>
                    {
                        var pauseDlg = new Window
                        {
                            Title = "GRBL Paused (M0)",
                            Width = 360,
                            Height = 140,
                            WindowStartupLocation = WindowStartupLocation.CenterOwner
                        };
                        bool resume = false;
                        var okB = new Button { Content = "Resume (~)" };
                        var abortB = new Button { Content = "Abort" };
                        okB.Click += (_, _) => { resume = true; pauseDlg.Close(); };
                        abortB.Click += (_, _) => { resume = false; pauseDlg.Close(); };
                        pauseDlg.Content = new StackPanel
                        {
                            Margin = new Thickness(12),
                            Spacing = 10,
                            Children =
                            {
                                new TextBlock { Text = "Machine paused (M0). Swap paper/pen then click Resume (~).", TextWrapping = TextWrapping.Wrap },
                                new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 8, Children = { abortB, okB } }
                            }
                        };
                        await pauseDlg.ShowDialog(dlg);
                        return resume;
                    }).GetAwaiter().GetResult(),
                    cancellation: cts.Token,
                    safePenUpLine: _profile.PenUpCommand);
            });

            running = false;
            startBtn.IsEnabled = true;
            progressLbl.Text = GrblStreamer.DescribeResult(res);
            SetStatus(progressLbl.Text);
        };

        await dlg.ShowDialog(this);
    }

    private void GeneratePauseBreakCalibrationPreview()
    {
        if (_font is null)
            return;

        SyncUiToCurrentState();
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

        GCodeGenerationResult cal = GCodeGenerator.GeneratePauseBreakCalibration(_font, options);
        if (!cal.Success)
        {
            SetStatus($"Pause/Break calibration error: {cal.BoundsError}");
            return;
        }

        IReadOnlyList<PageLayout> pages = cal.Pages.Count > 0
            ? cal.Pages
            : new[]
            {
                new PageLayout
                {
                    PageNumber = 1,
                    Polylines = cal.Polylines,
                    LineCount = 3
                }
            };

        _layout = new PagedLayoutResult
        {
            Pages = pages,
            OriginalPointCount = cal.OriginalPointCount,
            SimplifiedPointCount = cal.SimplifiedPointCount,
            EffectiveLinePitchMm = _preset.RuledLinePitchMm
        };

        _gcode = new MultiPageGCodeResult
        {
            Success = true,
            PageOutputs = new[]
            {
                new PageGCodeOutput
                {
                    PageNumber = 1,
                    GCode = cal.GCode
                }
            },
            CombinedGCodeWithM0 = cal.GCode,
            OriginalPointCount = cal.OriginalPointCount,
            SimplifiedPointCount = cal.SimplifiedPointCount
        };

        _isCalibration = true;
        _pageIndex = 0;
        ShowPage();
        SetStatus($"Pause & Break calibration ready (Pause='{_profile.PauseCommand}', Break='{_profile.PageBreakCommand}'). Click 'Send to UGS' or 'Simulate GCode'.");
    }

    private void ApplyAvaloniaTheme(bool dark)
    {
        bool prev = _suppressEvents;
        _suppressEvents = true;
        try
        {
            _themeToggle.IsChecked = dark;
            _themeToggle.Content = dark ? "Light Theme" : "Dark Theme";
        }
        finally
        {
            _suppressEvents = prev;
        }

        if (Application.Current != null)
            Application.Current.RequestedThemeVariant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }

    private Control BuildFontDropdownItem(string? fontName)
    {
        string safeName = fontName ?? string.Empty;
        var compactLabel = new TextBlock
        {
            Text = safeName,
            VerticalAlignment = VerticalAlignment.Center
        };

        var richContainer = new StackPanel
        {
            IsVisible = false,
            Width = 640,
            Spacing = 2
        };

        if (!string.IsNullOrEmpty(safeName))
        {
            string? sectionTitle = null;
            if (string.Equals(safeName, _firstSimpleFontName, StringComparison.OrdinalIgnoreCase))
                sectionTitle = "Simple fonts";
            else if (string.Equals(safeName, _firstComplexFontName, StringComparison.OrdinalIgnoreCase))
                sectionTitle = "Complex fonts";

            if (sectionTitle != null)
            {
                richContainer.Children.Add(new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(28, 28, 30)),
                    Padding = new Thickness(8, 4),
                    Child = new TextBlock
                    {
                        Text = sectionTitle,
                        Foreground = Brushes.White,
                        FontWeight = FontWeight.Bold,
                        FontSize = 13
                    }
                });
            }

            var rowGrid = new Grid();
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(96) });
            rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var nameText = new TextBlock
            {
                Text = safeName,
                Foreground = Brushes.White,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 0, 6, 0)
            };
            Grid.SetColumn(nameText, 0);
            rowGrid.Children.Add(nameText);

            var stripBorder = new Border
            {
                Background = Brushes.White,
                Padding = new Thickness(4, 2),
                Height = 34,
                Child = new DropdownFontSampleStrip(GetCachedDropdownFont(safeName))
            };
            Grid.SetColumn(stripBorder, 1);
            rowGrid.Children.Add(stripBorder);

            richContainer.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(43, 43, 46)),
                Padding = new Thickness(3),
                Child = rowGrid
            });
        }

        var host = new Panel();
        host.Children.Add(compactLabel);
        host.Children.Add(richContainer);
        host.AttachedToVisualTree += (_, _) =>
        {
            bool inDropdownList = host.FindAncestorOfType<ComboBoxItem>() != null;
            compactLabel.IsVisible = !inDropdownList;
            richContainer.IsVisible = inDropdownList;
        };
        return host;
    }

    private HersheyFont? GetCachedDropdownFont(string fontName)
    {
        if (_dropdownFontCache.TryGetValue(fontName, out HersheyFont? cached))
            return cached;

        HersheyFont? loaded = null;
        try
        {
            loaded = HersheyFont.LoadByName(_fontsDir, fontName);
        }
        catch
        {
            // Ignore malformed font
        }
        _dropdownFontCache[fontName] = loaded;
        return loaded;
    }

    private sealed class DropdownFontSampleStrip : Control
    {
        private readonly HersheyFont? _font;
        private readonly string _sample;

        public DropdownFontSampleStrip(HersheyFont? font)
        {
            _font = font;
            _sample = font?.GetPreviewSentence() ?? HersheyFont.DefaultPreviewSentence;
            ClipToBounds = true;
        }

        public override void Render(DrawingContext context)
        {
            if (_font == null || string.IsNullOrEmpty(_sample))
                return;

            double scale = Math.Max(0.2, (Bounds.Height - 6.0) / Math.Max(1.0, _font.Height));
            double cursorX = 4.0;
            double topY = 3.0;
            var pen = new Pen(new SolidColorBrush(Color.FromRgb(65, 65, 65)), 1.0);

            foreach (char ch in _sample)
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

    private async Task ShowFontGalleryAsync()
    {
        var dlg = new FontGalleryWindow(_fontsDir, _fontBox.SelectedItem?.ToString() ?? _preset.FontName);
        await dlg.ShowDialog(this);
        if (string.IsNullOrWhiteSpace(dlg.SelectedFontName))
            return;

        if (_simpleFonts.IsChecked == true && !SimpleFontNames.Contains(dlg.SelectedFontName, StringComparer.OrdinalIgnoreCase))
        {
            _suppressEvents = true;
            _simpleFonts.IsChecked = false;
            _suppressEvents = false;
            LoadFonts(dlg.SelectedFontName);
        }

        _fontBox.SelectedItem = dlg.SelectedFontName;
        GeneratePreview();
    }

    private async Task ShowAboutDialogAsync()
    {
        var dlg = new Window
        {
            Title = "About 3DWriter",
            Width = 440,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(16),
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "3DWriter (GRBL Pen Plotter) v2.0", FontSize = 16, FontWeight = FontWeight.Bold },
                    new TextBlock { Text = "Cross-platform Avalonia UI for Windows, Linux, and macOS.", TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = "Machine defaults are unverified placeholders. Always run a Dry run and verify pen commands and axis directions before plotting on paper.", TextWrapping = TextWrapping.Wrap }
                }
            }
        };
        await dlg.ShowDialog(this);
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

    private async Task SavePresetDialogAsync()
    {
        SyncUiToCurrentState();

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
        InsertMarkerAtCaret("[PAGE BREAK]", "Inserted [PAGE BREAK] marker. Content after it starts on the next page.");
    }

    private void InsertMarkerAtCaret(string marker, string statusMessage)
    {
        string text = _input.Text ?? string.Empty;
        int caret = Math.Clamp(_input.CaretIndex, 0, text.Length);
        string insertion = $"\n{marker}\n";
        _input.Text = text.Insert(caret, insertion);
        _input.CaretIndex = caret + insertion.Length;
        _input.Focus();
        GeneratePreview();
        SetStatus(statusMessage);
    }

    private async Task InsertPauseDialogAsync()
    {
        var secBox = new TextBox { Watermark = "Leave blank for M0 stop, or seconds (e.g. 5)" };
        var okBtn = new Button { Content = "Insert", IsDefault = true };
        var cancelBtn = new Button { Content = "Cancel", IsCancel = true };
        var dlg = new Window
        {
            Title = "Insert Machine Pause / Stop",
            Width = 380,
            Height = 165,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            Content = new StackPanel
            {
                Margin = new Thickness(12),
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = "Blank = M0 (stops machine until Resume in UGS), or enter seconds for G4 P:", TextWrapping = TextWrapping.Wrap },
                    secBox,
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

        string? result = null;
        okBtn.Click += (_, _) => { result = secBox.Text ?? string.Empty; dlg.Close(); };
        cancelBtn.Click += (_, _) => dlg.Close();
        await dlg.ShowDialog(this);
        if (result == null)
            return;

        string raw = result.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            InsertMarkerAtCaret("[PAUSE]", "Inserted [PAUSE] (M0 stop until Resume in UGS).");
            return;
        }

        if (double.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double sec) && sec > 0)
        {
            string marker = $"[PAUSE {sec.ToString("0.###", CultureInfo.InvariantCulture)}]";
            InsertMarkerAtCaret(marker, $"Inserted {marker} (G4 P{sec:0.###} timed pause).");
        }
        else
        {
            SetStatus("Invalid pause duration; enter positive seconds or leave blank for M0.");
        }
    }

    private void BuildFindBar()
    {
        var prevBtn = new Button { Content = "Prev", Padding = new Thickness(6, 2) };
        var nextBtn = new Button { Content = "Next", Padding = new Thickness(6, 2) };
        var closeBtn = new Button { Content = "×", Padding = new Thickness(6, 2) };

        _findBox.Width = 130;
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

    private void UpdateFindStatus(bool resetCurrent = true)
    {
        RefreshFindMatches(resetCurrent);

        if (_findMatches.Count == 0)
        {
            _findStatus.Text = _findQuery.Length == 0 ? string.Empty : "0 matches";
            return;
        }

        _findStatus.Text = _findCurrent >= 0
            ? $"Match {_findCurrent + 1} of {_findMatches.Count}"
            : $"{_findMatches.Count} match(es)";
    }

    private void RefreshFindMatches(bool resetCurrent)
    {
        string query = _findBox.Text ?? string.Empty;
        string haystack = _input.Text ?? string.Empty;
        StringComparison comparison = _findMatchCase.IsChecked == true
            ? StringComparison.Ordinal
            : StringComparison.OrdinalIgnoreCase;

        if (resetCurrent || query != _findQuery || comparison != _findComparison)
            _findCurrent = -1;

        _findQuery = query;
        _findComparison = comparison;
        _findMatches.Clear();

        if (query.Length == 0 || haystack.Length == 0)
            return;

        int pos = 0;
        while ((pos = haystack.IndexOf(query, pos, comparison)) >= 0)
        {
            _findMatches.Add(pos);
            pos += query.Length;
        }
    }

    private void FindText(bool forward)
    {
        if (string.IsNullOrEmpty(_findBox.Text) || string.IsNullOrEmpty(_input.Text))
        {
            RefreshFindMatches(true);
            _findStatus.Text = "0 matches";
            return;
        }

        RefreshFindMatches(false);

        if (_findMatches.Count == 0)
        {
            _findCurrent = -1;
            _findStatus.Text = "Not found";
            return;
        }

        if (_findCurrent < 0)
        {
            int caret = Math.Clamp(_input.CaretIndex, 0, _input.Text.Length);
            if (forward)
            {
                int next = _findMatches.FindIndex(match => match >= caret);
                _findCurrent = next < 0 ? 0 : next;
            }
            else
            {
                int previous = _findMatches.FindLastIndex(match => match < caret);
                _findCurrent = previous < 0 ? _findMatches.Count - 1 : previous;
            }
        }
        else if (_input.CaretIndex != _findCaret)
        {
            // The user moved the caret since the last result; start again from there.
            _findCurrent = -1;
            int caret = Math.Clamp(_input.CaretIndex, 0, _input.Text.Length);
            if (forward)
            {
                int next = _findMatches.FindIndex(match => match >= caret);
                _findCurrent = next < 0 ? 0 : next;
            }
            else
            {
                int previous = _findMatches.FindLastIndex(match => match < caret);
                _findCurrent = previous < 0 ? _findMatches.Count - 1 : previous;
            }
        }
        else
        {
            _findCurrent = forward
                ? (_findCurrent + 1) % _findMatches.Count
                : (_findCurrent - 1 + _findMatches.Count) % _findMatches.Count;
        }

        int matchIndex = _findMatches[_findCurrent];
        _input.CaretIndex = matchIndex;
        _input.SelectionStart = matchIndex;
        _input.SelectionEnd = matchIndex + _findQuery.Length;
        _findCaret = matchIndex;
        _input.Focus();
        ScrollInputToMatch(matchIndex);
        UpdateFindStatus(false);
    }

    private void ScrollInputToMatch(int matchIndex)
    {
        string text = _input.Text ?? string.Empty;
        matchIndex = Math.Clamp(matchIndex, 0, text.Length);
        int line = 0;
        for (int i = 0; i < matchIndex; i++)
        {
            if (text[i] == '\n')
                line++;
        }

        int lineCount = text.Split('\n').Length;
        if (lineCount > 0)
            _input.ScrollToLine(Math.Clamp(line, 0, lineCount - 1));
    }
}
