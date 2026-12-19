/*
 * 3DWriter - Chris Mitchell 2017 - Apache 2.0 License
 * Modified for GRBL Pen Plotter handwriting machines
 */
#nullable disable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using _3DWriter.Core;

namespace _3DWriter
{
    public partial class Form1 : Form
    {
        private HersheyFont _currentFont;
        private MachineProfile _machineProfile = new MachineProfile();
        private AppSettings _appSettings = new AppSettings();
        private PagedLayoutResult _currentLayout;
        private MultiPageGCodeResult _lastMultiPageResult;
        private bool _calibrationLoaded;
        private IReadOnlyList<DocumentTable> _importedTables = Array.Empty<DocumentTable>();
        private int _currentPageIndex = 0;

        private string _lastFilename = string.Empty;
        private string _lastGeneratedGCode = string.Empty;
        private bool _appFault = false;
        private bool _suppressUiSync = false;
        private bool _applyingHighlight = false;
        private bool _hadSkipHighlights = false;
        private int _previewMag = 2;

        private readonly System.Windows.Forms.Timer _livePreviewTimer = new System.Windows.Forms.Timer { Interval = 300 };
        private int _previewVersion = 0;
        private int _simpleFontCount = 0;
        private readonly Dictionary<string, Bitmap> _fontPreviewBitmaps = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        private readonly ToolStripButton _btnFontGallery = new ToolStripButton("Font Gallery...") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnThemeToggle = new ToolStripButton("Dark Theme") { DisplayStyle = ToolStripItemDisplayStyle.Text, CheckOnClick = true };
        private readonly ToolStripButton _btnInsertPageBreak = new ToolStripButton("Page Break") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnInsertPause = new ToolStripButton("Insert Pause") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnCalibratePause = new ToolStripButton("Calibrate Pause/Break") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnSendToUgs = new ToolStripButton("Send to UGS") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnStreamMachine = new ToolStripButton("Stream to Machine") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnSetHome = new ToolStripButton("Set Home") { DisplayStyle = ToolStripItemDisplayStyle.Text };
        private readonly ToolStripButton _btnResetHome = new ToolStripButton("Reset Home") { DisplayStyle = ToolStripItemDisplayStyle.Text };

        private string FontsDir => Path.Combine(AppContext.BaseDirectory, "fonts");

        public Form1()
        {
            InitializeComponent();
            _livePreviewTimer.Tick += LivePreviewTimer_Tick;

            tb_input.TextChanged += LivePreviewOption_Changed;
            offsetx.TextChanged += LivePreviewOption_Changed;
            marginRight.TextChanged += LivePreviewOption_Changed;
            offsety.TextChanged += LivePreviewOption_Changed;
            marginBottom.TextChanged += LivePreviewOption_Changed;
            lspacing.TextChanged += LivePreviewOption_Changed;
            ruledPitch.TextChanged += LivePreviewOption_Changed;
            letspacing.TextChanged += LivePreviewOption_Changed;
            tbVariationSeed.TextChanged += LivePreviewOption_Changed;

            _btnFontGallery.Click += (_, _) => ShowFontGallery();
            _btnThemeToggle.Click += (_, _) => ToggleTheme();
            _btnInsertPageBreak.Click += (_, _) => InsertMarkerAtCaret("[PAGE BREAK]");
            _btnInsertPause.Click += (_, _) => InsertPauseDialog();
            _btnCalibratePause.Click += (_, _) => CalibratePauseBreak();
            _btnSendToUgs.Click += (_, _) => SendCurrentToUgs();
            _btnStreamMachine.Click += (_, _) => StreamCurrentToMachine();
            _btnSetHome.Click += (_, _) => RunHomeCommand(resetHome: false);
            _btnResetHome.Click += (_, _) => RunHomeCommand(resetHome: true);
            toolStrip1.Items.Add(new ToolStripSeparator());
            toolStrip1.Items.Add(_btnFontGallery);
            toolStrip1.Items.Add(_btnThemeToggle);
            toolStrip1.Items.Add(new ToolStripSeparator());
            toolStrip1.Items.Add(_btnInsertPageBreak);
            toolStrip1.Items.Add(_btnInsertPause);
            toolStrip1.Items.Add(_btnCalibratePause);
            toolStrip1.Items.Add(_btnSendToUgs);
            toolStrip1.Items.Add(_btnStreamMachine);
            toolStrip1.Items.Add(new ToolStripSeparator());
            toolStrip1.Items.Add(_btnSetHome);
            toolStrip1.Items.Add(_btnResetHome);

            ConfigureFontDropdownPreview();
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            if (!Directory.Exists(FontsDir) || !File.Exists(Path.Combine(FontsDir, "scriptc.cmf")))
            {
                MessageBox.Show("Unable to find the fonts folder in the application directory.", "Startup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                _appFault = true;
                Application.Exit();
                return;
            }

            _machineProfile = MachineProfile.LoadOrCreateDefault();
            _appSettings = AppSettings.LoadOrCreateDefault(_machineProfile);
            PagePresetStore.EnsureDefaultPresets();

            _importedTables = Array.Empty<DocumentTable>();
            LoadSettingsToUi();
            RefreshPresetList(_appSettings.LastPresetName);
            LoadFonts(toolStripButton2.Checked);
            load_font(_appSettings.DefaultFont);
            render_stuff(false);
        }

        private void Form1_Shown(object sender, EventArgs e)
        {
            if (!_appFault && !_appSettings.UnverifiedWarningShown)
            {
                MessageBox.Show(
                    "Machine defaults are unverified. Check pen commands and axis directions with a Dry run before writing on paper.",
                    "Unverified Machine Defaults",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Warning);

                _appSettings.UnverifiedWarningShown = true;
                _appSettings.Save();
            }
        }

        public void load_font(string fname)
        {
            if (string.IsNullOrWhiteSpace(fname))
                return;

            string cmfPath = Path.Combine(FontsDir, fname + ".cmf");
            if (!File.Exists(cmfPath))
                return;

            _currentFont = HersheyFont.LoadFromFile(cmfPath, fname);
            update_font_size();
        }

        private void update_font_size()
        {
            if (_currentFont == null)
                return;

            double scale = ParseDouble(fontscale_value.Text, 0.2);
            double pitch = ParseDouble(ruledPitch.Text, 0.0);
            double lineGap = ParseDouble(lspacing.Text, 2.0);
            double effectivePitch = pitch > 0 ? pitch : (_currentFont.Height * scale + lineGap);

            toolStripStatusLabel1.Text = "Font: " + FontComboBox.Text;
            toolStripStatusLabel2.Text = $"Height: {(_currentFont.Height * scale):0.#}mm | Step: {effectivePitch:0.#}mm";
            lbl_font_height.Text = (_currentFont.Height * scale).ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void LoadFonts(bool simpleFonts)
        {
            _suppressUiSync = true;
            try
            {
                FontComboBox.Items.Clear();
                string[] fileEntries = Directory.Exists(FontsDir)
                    ? Directory.GetFiles(FontsDir, "*.cmf")
                    : Array.Empty<string>();
                Array.Sort(fileEntries, StringComparer.OrdinalIgnoreCase);

                var available = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var allSorted = new List<string>();
                foreach (string fileName in fileEntries)
                {
                    string fontName = Path.GetFileNameWithoutExtension(fileName).Trim();
                    if (!string.IsNullOrEmpty(fontName) && available.Add(fontName))
                        allSorted.Add(fontName);
                }

                _simpleFontCount = 0;
                foreach (string simpleName in HersheyFont.SimpleFontNames)
                {
                    if (available.Contains(simpleName))
                    {
                        FontComboBox.Items.Add(simpleName);
                        _simpleFontCount++;
                    }
                }

                if (!simpleFonts)
                {
                    var simpleSet = new HashSet<string>(HersheyFont.SimpleFontNames, StringComparer.OrdinalIgnoreCase);
                    foreach (string fontName in allSorted)
                    {
                        if (!simpleSet.Contains(fontName))
                            FontComboBox.Items.Add(fontName);
                    }
                }

                if (FontComboBox.Items.Contains(_appSettings.DefaultFont))
                    FontComboBox.Text = _appSettings.DefaultFont;
                else if (FontComboBox.Items.Count > 0)
                    FontComboBox.SelectedIndex = 0;
            }
            finally
            {
                _suppressUiSync = false;
            }
        }

        private void RefreshPresetList(string selectName)
        {
            _suppressUiSync = true;
            try
            {
                cboPreset.Items.Clear();
                foreach (string name in PagePresetStore.ListPresetNames())
                {
                    cboPreset.Items.Add(name);
                }

                if (!string.IsNullOrWhiteSpace(selectName) && cboPreset.Items.Contains(selectName))
                {
                    cboPreset.SelectedItem = selectName;
                }
                else if (cboPreset.Items.Count > 0)
                {
                    cboPreset.SelectedIndex = 0;
                }
            }
            finally
            {
                _suppressUiSync = false;
            }
        }

        private void ApplyPresetToUi(PagePreset preset)
        {
            _suppressUiSync = true;
            try
            {
                bedwidth.Text = preset.PageWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
                beddepth.Text = preset.PageHeightMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsetx.Text = preset.MarginLeftMm.ToString("0.###", CultureInfo.InvariantCulture);
                marginRight.Text = preset.MarginRightMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsety.Text = preset.MarginTopMm.ToString("0.###", CultureInfo.InvariantCulture);
                marginBottom.Text = preset.MarginBottomMm.ToString("0.###", CultureInfo.InvariantCulture);

                lspacing.Text = preset.LineSpacingMm.ToString("0.###", CultureInfo.InvariantCulture);
                ruledPitch.Text = preset.RuledLinePitchMm.ToString("0.###", CultureInfo.InvariantCulture);
                letspacing.Text = preset.LetterSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);

                fontscale_value.Text = preset.FontScale.ToString("0.###", CultureInfo.InvariantCulture);
                trackBar1.Value = Math.Clamp((int)Math.Round(preset.FontScale * 100.0), trackBar1.Minimum, trackBar1.Maximum);

                trackBarVariation.Value = Math.Clamp(preset.HandwritingVariationPercent, 0, 100);
                lblVariationVal.Text = $"{trackBarVariation.Value}%";
                tbVariationSeed.Text = preset.VariationSeed.ToString(CultureInfo.InvariantCulture);
                chkSingleFileM0.Checked = preset.SingleFileWithM0;
                chkDrawTables.Checked = preset.DrawTables;
                chkDrawEquations.Checked = preset.DrawEquations;

                if (!string.IsNullOrWhiteSpace(preset.FontName))
                {
                    if (!FontComboBox.Items.Contains(preset.FontName) && toolStripButton2.Checked)
                    {
                        toolStripButton2.Checked = false;
                        toolStripButton2.Text = "All fonts";
                        LoadFonts(false);
                    }
                    if (FontComboBox.Items.Contains(preset.FontName))
                    {
                        FontComboBox.Text = preset.FontName;
                        load_font(preset.FontName);
                    }
                }

                _appSettings.LastPresetName = preset.PresetName;
                SyncPageSizeDropdownFromDimensions();
                update_bed_size();
                update_font_size();
            }
            finally
            {
                _suppressUiSync = false;
            }
        }

        private void LoadSettingsToUi()
        {
            _suppressUiSync = true;
            try
            {
                bedwidth.Text = _appSettings.PageWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
                beddepth.Text = _appSettings.PageHeightMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsetx.Text = _appSettings.OffsetXMm.ToString("0.###", CultureInfo.InvariantCulture);
                marginRight.Text = _appSettings.MarginRightMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsety.Text = _appSettings.OffsetYMm.ToString("0.###", CultureInfo.InvariantCulture);
                marginBottom.Text = _appSettings.MarginBottomMm.ToString("0.###", CultureInfo.InvariantCulture);

                penup.Text = _machineProfile.PenUpCommand;
                pendown.Text = _machineProfile.PenDownCommand;
                penwait.Text = _machineProfile.PenMoveWaitSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                chkInvertX.Checked = _machineProfile.InvertX;
                chkInvertY.Checked = _machineProfile.InvertY;
                chkSwapXY.Checked = _machineProfile.SwapXY;

                tspeed.Text = _appSettings.TravelSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
                dspeed.Text = _appSettings.DrawSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);

                fontscale_value.Text = _appSettings.FontScale.ToString("0.###", CultureInfo.InvariantCulture);
                trackBar1.Value = Math.Clamp((int)Math.Round(_appSettings.FontScale * 100.0), trackBar1.Minimum, trackBar1.Maximum);

                tb_input.Text = _appSettings.InputText;
                lspacing.Text = _appSettings.LineSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);
                ruledPitch.Text = _appSettings.RuledLinePitchMm.ToString("0.###", CultureInfo.InvariantCulture);
                letspacing.Text = _appSettings.LetterSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);

                trackBarVariation.Value = Math.Clamp(_appSettings.HandwritingVariationPercent, 0, 100);
                lblVariationVal.Text = $"{trackBarVariation.Value}%";
                tbVariationSeed.Text = _appSettings.VariationSeed.ToString(CultureInfo.InvariantCulture);
                chkSingleFileM0.Checked = _appSettings.SingleFileWithM0;
                chkDrawTables.Checked = _appSettings.DrawTables;
                chkDrawEquations.Checked = _appSettings.DrawEquations;
                dryrun.Checked = _appSettings.DryRun;
                rememberTextToolStripMenuItem.Checked = _appSettings.RememberInputText;

                toolStripButton2.Checked = _appSettings.SimpleFontsOnly;
                toolStripButton2.Text = toolStripButton2.Checked ? "Simple Fonts" : "All fonts";
                _btnThemeToggle.Checked = _appSettings.DarkTheme;
                ApplyTheme(_appSettings.DarkTheme);

                preview_mag1.Checked = _appSettings.PreviewMultiplier == 1;
                preview_mag2.Checked = _appSettings.PreviewMultiplier == 2;
                preview_mag4.Checked = _appSettings.PreviewMultiplier == 4;

                SyncPageSizeDropdownFromDimensions();
                update_bed_size();
            }
            finally
            {
                _suppressUiSync = false;
            }
        }

        private void SyncPageSizeDropdownFromDimensions()
        {
            double w = ParseDouble(bedwidth.Text, 210);
            double h = ParseDouble(beddepth.Text, 297);

            if (Math.Abs(w - 210) < 0.1 && Math.Abs(h - 297) < 0.1)
                cboPageSize.SelectedIndex = 0;
            else if (Math.Abs(w - 148) < 0.1 && Math.Abs(h - 210) < 0.1)
                cboPageSize.SelectedIndex = 1;
            else if (Math.Abs(w - 215.9) < 0.2 && Math.Abs(h - 279.4) < 0.2)
                cboPageSize.SelectedIndex = 2;
            else
                cboPageSize.SelectedIndex = 3;
        }

        private void SyncUiToModels()
        {
            if (_suppressUiSync)
                return;

            _machineProfile.PenUpCommand = string.IsNullOrWhiteSpace(penup.Text) ? "M3 S300" : penup.Text.Trim();
            _machineProfile.PenDownCommand = string.IsNullOrWhiteSpace(pendown.Text) ? "M3 S650" : pendown.Text.Trim();
            _machineProfile.PenMoveWaitSeconds = Math.Max(0.0, ParseDouble(penwait.Text, 0.3));
            _machineProfile.InvertX = chkInvertX.Checked;
            _machineProfile.InvertY = chkInvertY.Checked;
            _machineProfile.SwapXY = chkSwapXY.Checked;
            _machineProfile.Normalize();

            _appSettings.PageWidthMm = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
            _appSettings.PageHeightMm = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);
            _appSettings.OffsetXMm = Math.Max(0.0, ParseDouble(offsetx.Text, 20.0));
            _appSettings.MarginRightMm = Math.Max(0.0, ParseDouble(marginRight.Text, 20.0));
            _appSettings.OffsetYMm = Math.Max(0.0, ParseDouble(offsety.Text, 20.0));
            _appSettings.MarginBottomMm = Math.Max(0.0, ParseDouble(marginBottom.Text, 20.0));
            _appSettings.TravelSpeedMmPerSec = Math.Max(1.0, ParseDouble(tspeed.Text, _machineProfile.DefaultTravelSpeedMmPerSec));
            _appSettings.DrawSpeedMmPerSec = Math.Max(1.0, ParseDouble(dspeed.Text, _machineProfile.DefaultDrawSpeedMmPerSec));
            _appSettings.FontScale = Math.Max(0.01, ParseDouble(fontscale_value.Text, 0.2));
            _appSettings.InputText = tb_input.Text;
            _appSettings.LineSpacingUnits = ParseDouble(lspacing.Text, 2.0);
            _appSettings.RuledLinePitchMm = Math.Max(0.0, ParseDouble(ruledPitch.Text, 0.0));
            _appSettings.LetterSpacingUnits = ParseDouble(letspacing.Text, 0.0);
            _appSettings.HandwritingVariationPercent = trackBarVariation.Value;
            _appSettings.VariationSeed = int.TryParse(tbVariationSeed.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int seed) ? seed : 42;
            _appSettings.SingleFileWithM0 = chkSingleFileM0.Checked;
            _appSettings.DrawTables = chkDrawTables.Checked;
            _appSettings.DrawEquations = chkDrawEquations.Checked;
            _appSettings.DefaultFont = FontComboBox.Text;
            _appSettings.SimpleFontsOnly = toolStripButton2.Checked;
            _appSettings.DarkTheme = _btnThemeToggle.Checked;
            _appSettings.DryRun = dryrun.Checked;
            _appSettings.RememberInputText = rememberTextToolStripMenuItem.Checked;
            if (cboPreset.SelectedItem is string presetName)
                _appSettings.LastPresetName = presetName;

            if (preview_mag1.Checked) _appSettings.PreviewMultiplier = 1;
            else if (preview_mag2.Checked) _appSettings.PreviewMultiplier = 2;
            else if (preview_mag4.Checked) _appSettings.PreviewMultiplier = 4;
        }

        private void SaveSettings()
        {
            if (_appFault)
                return;

            try
            {
                SyncUiToModels();
                _machineProfile.Save();
                _appSettings.Save();
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to save settings on close: {ex.Message}");
                DiagnosticLog.LogError("SaveSettings", "Failed to save settings on close.", ex);
            }
        }

        private bool TryBuildPresetAndOptions(out PagePreset pagePreset, out GCodeGenerationOptions options)
        {
            SyncUiToModels();

            if (!TryParsePositive(bedwidth.Text, "Page Width", out double pageW) ||
                !TryParsePositive(beddepth.Text, "Page Height", out double pageH) ||
                !TryParseNonNegative(offsetx.Text, "Margin Left", out double marginL) ||
                !TryParseNonNegative(marginRight.Text, "Margin Right", out double marginR) ||
                !TryParseNonNegative(offsety.Text, "Margin Top", out double marginT) ||
                !TryParseNonNegative(marginBottom.Text, "Margin Bottom", out double marginB) ||
                !TryParseNonNegative(penwait.Text, "Pen Wait", out double waitSec) ||
                !TryParsePositive(tspeed.Text, "Travel Speed", out double travelSec) ||
                !TryParsePositive(dspeed.Text, "Draw Speed", out double drawSec) ||
                !TryParsePositive(fontscale_value.Text, "Font Scale", out double fontScale) ||
                !TryParseNonNegative(lspacing.Text, "Line Gap", out double lineGap) ||
                !TryParseNonNegative(ruledPitch.Text, "Ruled Pitch", out double pitchMm) ||
                !TryParseAny(letspacing.Text, "Letter Spacing", out double letterSpacing))
            {
                pagePreset = null;
                options = null;
                return false;
            }

            if (letterSpacing < -5.0 || letterSpacing > 50.0)
            {
                MessageBox.Show("Letter spacing must be between -5 and 50 units.", "Invalid Spacing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pagePreset = null;
                options = null;
                return false;
            }

            if (pitchMm == 0 && _currentFont != null && (_currentFont.Height * fontScale + lineGap) <= 0.5)
            {
                MessageBox.Show("Effective line spacing (Font Height + Line Gap) must be greater than 0.5 mm.", "Invalid Spacing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pagePreset = null;
                options = null;
                return false;
            }

            if (marginL + marginR >= pageW - 2.0 || marginT + marginB >= pageH - 2.0)
            {
                MessageBox.Show("Margins leave no printable area inside the page.", "Invalid Margins", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pagePreset = null;
                options = null;
                return false;
            }

            if (string.IsNullOrWhiteSpace(penup.Text) || string.IsNullOrWhiteSpace(pendown.Text))
            {
                MessageBox.Show("Pen Up and Pen Down commands cannot be empty.", "Invalid Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                pagePreset = null;
                options = null;
                return false;
            }

            _machineProfile.PenUpCommand = penup.Text.Trim();
            _machineProfile.PenDownCommand = pendown.Text.Trim();
            _machineProfile.PenMoveWaitSeconds = waitSec;

            int seed = int.TryParse(tbVariationSeed.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : 42;

            pagePreset = new PagePreset
            {
                PresetName = cboPreset.SelectedItem as string ?? "Custom",
                PageSizeName = cboPageSize.Text,
                PageWidthMm = pageW,
                PageHeightMm = pageH,
                MarginLeftMm = marginL,
                MarginRightMm = marginR,
                MarginTopMm = marginT,
                MarginBottomMm = marginB,
                FontName = FontComboBox.Text,
                FontScale = fontScale,
                LineSpacingMm = lineGap,
                RuledLinePitchMm = pitchMm,
                LetterSpacingUnits = letterSpacing,
                HandwritingVariationPercent = trackBarVariation.Value,
                VariationSeed = seed,
                SingleFileWithM0 = chkSingleFileM0.Checked,
                DrawTables = chkDrawTables.Checked,
                DrawEquations = chkDrawEquations.Checked
            };

            options = new GCodeGenerationOptions
            {
                Profile = _machineProfile.Clone(),
                PageWidthMm = pageW,
                PageHeightMm = pageH,
                OffsetXMm = marginL,
                OffsetYMm = marginT,
                MarginRightMm = marginR,
                MarginBottomMm = marginB,
                FontScale = pagePreset.FontScale,
                LineSpacingUnits = lineGap,
                LetterSpacingUnits = letterSpacing,
                TravelSpeedMmPerSec = travelSec,
                DrawSpeedMmPerSec = drawSec,
                DryRun = dryrun.Checked,
                FontName = FontComboBox.Text,
                AppVersion = Application.ProductVersion
            };
            return true;
        }

        private CharacterFilterResult ApplyCharacterFilterAndHighlight()
        {
            if (_currentFont == null)
                return new CharacterFilterResult { FilteredText = tb_input.Text };

            CharacterFilterResult filterResult = CharacterFilter.Filter(tb_input.Text, _currentFont);
            lblSkippedReport.Text = filterResult.ReportMessage;
            btnRemoveSkipped.Visible = filterResult.SkippedCount > 0;

            if (filterResult.SkippedCount > 0 || _hadSkipHighlights)
            {
                int selStart = tb_input.SelectionStart;
                int selLen = tb_input.SelectionLength;

                tb_input.SuspendLayout();
                _applyingHighlight = true;
                try
                {
                    tb_input.SelectAll();
                    tb_input.SelectionBackColor = tb_input.BackColor;
                    tb_input.SelectionColor = tb_input.ForeColor;

                    foreach (SkippedCharacterSpan span in filterResult.SkippedSpans)
                    {
                        if (span.StartIndex >= 0 && span.StartIndex + span.Length <= tb_input.TextLength)
                        {
                            tb_input.Select(span.StartIndex, span.Length);
                            tb_input.SelectionBackColor = Color.FromArgb(255, 212, 212);
                            tb_input.SelectionColor = Color.DarkRed;
                        }
                    }

                    tb_input.Select(Math.Clamp(selStart, 0, tb_input.TextLength), Math.Max(0, selLen));
                }
                finally
                {
                    _applyingHighlight = false;
                    tb_input.ResumeLayout();
                }

                _hadSkipHighlights = filterResult.SkippedCount > 0;
            }

            return filterResult;
        }

        private void render_stuff(bool saving, bool calibrationMode = false)
        {
            if (_currentFont == null)
                return;

            _calibrationLoaded = false;

            if (!TryBuildPresetAndOptions(out PagePreset preset, out GCodeGenerationOptions options))
                return;

            button1.Enabled = false;
            button2.Enabled = false;
            btnSimulate.Enabled = false;
            btnCalibration.Enabled = false;
            toolStripStatusLabel3.Text = "Rendering... Please wait";
            statusStrip1.Refresh();

            try
            {
                if (calibrationMode)
                {
                    GCodeGenerationResult calRes = GCodeGenerator.GenerateCalibrationPage(_currentFont, options);
                    _currentLayout = new PagedLayoutResult
                    {
                        Pages = new[] { new PageLayout { PageNumber = 1, Polylines = calRes.Polylines, LineCount = 1 } },
                        OriginalPointCount = calRes.OriginalPointCount,
                        SimplifiedPointCount = calRes.SimplifiedPointCount,
                        EffectiveLinePitchMm = TextLayoutEngine.ComputeEffectiveLinePitchMm(_currentFont, preset)
                    };
                    _currentPageIndex = 0;
                    UpdatePageNavUi();
                    DrawPreviewBitmap(calRes.Polylines, preset);

                    if (!calRes.Success)
                    {
                        _lastGeneratedGCode = string.Empty;
                        _lastMultiPageResult = null;
                        MessageBox.Show($"Out of bounds:\n\n{calRes.BoundsError}", "Bounds Check Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        return;
                    }

                    _lastGeneratedGCode = calRes.GCode;
                    _lastMultiPageResult = new MultiPageGCodeResult
                    {
                        Success = true,
                        PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = calRes.GCode, Polylines = calRes.Polylines } },
                        CombinedGCodeWithM0 = calRes.GCode
                    };
                    toolStripStatusLabel3.Text = "Calibration page ready";
                    return;
                }

                CharacterFilterResult filtered = ApplyCharacterFilterAndHighlight();

                _currentLayout = TextLayoutEngine.LayoutText(
                    filtered.FilteredText,
                    _currentFont,
                    preset,
                    _machineProfile.CollinearToleranceMm,
                    _importedTables);

                if (_currentLayout.HasError)
                {
                    _lastGeneratedGCode = string.Empty;
                    _lastMultiPageResult = null;
                    toolStripStatusLabel3.Text = "Layout error!";
                    MessageBox.Show(_currentLayout.LayoutError!.Reason, "Layout Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                if (_currentPageIndex >= _currentLayout.Pages.Count)
                    _currentPageIndex = Math.Max(0, _currentLayout.Pages.Count - 1);

                UpdatePageNavUi();
                DrawPreviewBitmap(_currentLayout.Pages[_currentPageIndex].Polylines, preset);

                _lastMultiPageResult = GCodeGenerator.GeneratePages(
                    _currentLayout,
                    options,
                    preset.SingleFileWithM0 || _currentLayout.Pages.Count > 1,
                    filtered.FilteredText);

                if (!_lastMultiPageResult.Success)
                {
                    _lastGeneratedGCode = string.Empty;
                    string msg = _lastMultiPageResult.BoundsError != null
                        ? $"Out of bounds — G-code was NOT generated.\n\n{_lastMultiPageResult.BoundsError}"
                        : "Bounds check failed — G-code was NOT generated.";
                    toolStripStatusLabel3.Text = "Out of bounds!";
                    MessageBox.Show(msg, "Bounds Check Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _lastGeneratedGCode = preset.SingleFileWithM0 && _lastMultiPageResult.PageOutputs.Count > 1
                    ? _lastMultiPageResult.CombinedGCodeWithM0
                    : _lastMultiPageResult.PageOutputs[_currentPageIndex].GCode;

                toolStripStatusLabel3.Text =
                    $"Pages: {_currentLayout.Pages.Count} | Points: {_currentLayout.OriginalPointCount} -> {_currentLayout.SimplifiedPointCount}";

                if (saving)
                {
                    SaveGeneratedPages(_lastMultiPageResult, preset.SingleFileWithM0);
                }
            }
            finally
            {
                button1.Enabled = true;
                button2.Enabled = true;
                btnSimulate.Enabled = true;
                btnCalibration.Enabled = true;
            }
        }

        private void SaveGeneratedPages(MultiPageGCodeResult multiResult, bool singleFileWithM0)
        {
            int count = multiResult.PageOutputs.Count;
            if (count == 0)
                return;

            using SaveFileDialog save = new SaveFileDialog
            {
                FileName = !string.IsNullOrEmpty(_lastFilename)
                    ? _lastFilename
                    : (count > 1 && !singleFileWithM0 ? "page.gcode" : "3DWriter.gcode"),
                Filter = "Gcode File (*.gcode)|*.gcode"
            };

            if (save.ShowDialog(this) != DialogResult.OK)
                return;

            _lastFilename = save.FileName;
            IReadOnlyList<(string FilePath, string Content)> planned = PlotSessionService.PlanExportFiles(save.FileName, multiResult, singleFileWithM0);
            if (planned.Count == 0)
                return;

            if (planned.Count == 1)
            {
                File.WriteAllText(planned[0].FilePath, planned[0].Content);
                if (count > 1 && singleFileWithM0)
                {
                    MessageBox.Show($"Saved {count} pages into single file with M0 pauses:\n{planned[0].FilePath}", "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return;
            }

            string dir = Path.GetDirectoryName(save.FileName) ?? AppContext.BaseDirectory;
            IReadOnlyList<string> existingConflicts = PlotSessionService.FindExportConflicts(planned);

            if (existingConflicts.Count > 0)
            {
                DialogResult overwriteChoice = MessageBox.Show(
                    $"The following page file(s) already exist in {dir}:\n{string.Join(", ", existingConflicts)}\n\nOverwrite them?",
                    "Confirm Overwrite",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning);

                if (overwriteChoice != DialogResult.Yes)
                    return;
            }

            List<string> savedFiles = new List<string>(planned.Count);
            foreach (var item in planned)
            {
                File.WriteAllText(item.FilePath, item.Content);
                savedFiles.Add(Path.GetFileName(item.FilePath));
            }

            MessageBox.Show(
                $"Saved {count} page files in {dir}:\n" + string.Join(", ", savedFiles),
                "Export Complete",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
        }

        private void UpdatePageNavUi()
        {
            int total = _currentLayout?.Pages.Count ?? 1;
            int current = Math.Clamp(_currentPageIndex + 1, 1, total);
            lblPageInfo.Text = $"Page {current} of {total}";
            btnPrevPage.Enabled = _currentPageIndex > 0;
            btnNextPage.Enabled = _currentPageIndex < total - 1;
        }

        private void LivePreviewOption_Changed(object sender, EventArgs e)
        {
            if (_suppressUiSync || _applyingHighlight || _currentFont == null)
                return;

            if (PlotSessionService.ShouldClearImportedTablesOnEdit(ReferenceEquals(sender, tb_input), _importedTables.Count))
            {
                // Manual edits invalidate line-indexed DOCX table anchors
                _importedTables = Array.Empty<DocumentTable>();
            }

            ScheduleLivePreview();
        }

        private void ScheduleLivePreview()
        {
            if (_suppressUiSync || _applyingHighlight || _currentFont == null)
                return;

            _livePreviewTimer.Stop();
            _livePreviewTimer.Start();
        }

        private async void LivePreviewTimer_Tick(object sender, EventArgs e)
        {
            _livePreviewTimer.Stop();
            if (_currentFont == null || IsDisposed)
                return;

            int version = Interlocked.Increment(ref _previewVersion);

            SyncUiToModels();
            double pageW = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
            double pageH = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);
            double marginL = Math.Max(0.0, ParseDouble(offsetx.Text, 20.0));
            double marginR = Math.Max(0.0, ParseDouble(marginRight.Text, 20.0));
            double marginT = Math.Max(0.0, ParseDouble(offsety.Text, 20.0));
            double marginB = Math.Max(0.0, ParseDouble(marginBottom.Text, 20.0));
            if (pageW <= 10 || pageH <= 10 || marginL + marginR >= pageW - 2.0 || marginT + marginB >= pageH - 2.0)
                return;

            CharacterFilterResult filtered = ApplyCharacterFilterAndHighlight();
            string textSnapshot = filtered.FilteredText;
            HersheyFont fontSnapshot = _currentFont;
            IReadOnlyList<DocumentTable> tablesSnapshot = _importedTables;
            int magSnapshot = _previewMag;
            int bmpW = Math.Max(10, pb_preview.Width);
            int bmpH = Math.Max(10, pb_preview.Height);
            int pageIdxSnapshot = _currentPageIndex;
            double tolSnapshot = _machineProfile.CollinearToleranceMm;

            PagePreset presetSnapshot = new PagePreset
            {
                PresetName = cboPreset.SelectedItem as string ?? "Custom",
                PageSizeName = cboPageSize.Text,
                PageWidthMm = pageW,
                PageHeightMm = pageH,
                MarginLeftMm = marginL,
                MarginRightMm = marginR,
                MarginTopMm = marginT,
                MarginBottomMm = marginB,
                FontName = FontComboBox.Text,
                FontScale = Math.Max(0.01, ParseDouble(fontscale_value.Text, 0.2)),
                LineSpacingMm = ParseDouble(lspacing.Text, 2.0),
                RuledLinePitchMm = Math.Max(0.0, ParseDouble(ruledPitch.Text, 0.0)),
                LetterSpacingUnits = ParseDouble(letspacing.Text, 0.0),
                HandwritingVariationPercent = trackBarVariation.Value,
                VariationSeed = int.TryParse(tbVariationSeed.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int s) ? s : 42,
                SingleFileWithM0 = chkSingleFileM0.Checked,
                DrawTables = chkDrawTables.Checked,
                DrawEquations = chkDrawEquations.Checked
            };

            toolStripStatusLabel3.Text = "Updating preview...";

            var bgResult = await Task.Run(() =>
            {
                PagedLayoutResult layout = TextLayoutEngine.LayoutText(
                    textSnapshot,
                    fontSnapshot,
                    presetSnapshot,
                    tolSnapshot,
                    tablesSnapshot);

                int targetIdx = 0;
                Bitmap bmp;
                if (layout.HasError)
                {
                    bmp = new Bitmap(bmpW, bmpH);
                    using Graphics g = Graphics.FromImage(bmp);
                    g.Clear(Color.White);
                }
                else
                {
                    targetIdx = Math.Clamp(pageIdxSnapshot, 0, Math.Max(0, layout.Pages.Count - 1));
                    bmp = RenderPreviewBitmapOffscreen(
                        layout.Pages[targetIdx].Polylines,
                        presetSnapshot,
                        fontSnapshot,
                        magSnapshot,
                        bmpW,
                        bmpH);
                }

                return (layout, targetIdx, bmp);
            });

            // Discard stale render if user kept typing or changed settings
            if (IsDisposed || version != Volatile.Read(ref _previewVersion))
            {
                bgResult.bmp.Dispose();
                return;
            }

            _currentLayout = bgResult.layout;
            _currentPageIndex = bgResult.targetIdx;
            UpdatePageNavUi();

            Image oldImage = pb_preview.Image;
            pb_preview.Image = bgResult.bmp;
            oldImage?.Dispose();

            if (_currentLayout.HasError)
            {
                toolStripStatusLabel3.Text = _currentLayout.LayoutError!.Reason;
                return;
            }

            toolStripStatusLabel3.Text =
                $"Pages: {_currentLayout.Pages.Count} | Points: {_currentLayout.OriginalPointCount} -> {_currentLayout.SimplifiedPointCount}";
        }

        private static Bitmap RenderPreviewBitmapOffscreen(
            IReadOnlyList<PlotPolyline> polylines,
            PagePreset preset,
            HersheyFont font,
            int previewMag,
            int bmpW,
            int bmpH)
        {
            Bitmap preview = new Bitmap(bmpW, bmpH);
            using (Graphics g = Graphics.FromImage(preview))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);

                float pageWpx = (float)(preset.PageWidthMm * previewMag);
                float pageHpx = (float)(preset.PageHeightMm * previewMag);
                float marginLpx = (float)(preset.MarginLeftMm * previewMag);
                float marginTpx = (float)(preset.MarginTopMm * previewMag);
                float marginRpx = (float)((preset.PageWidthMm - preset.MarginRightMm) * previewMag);
                float marginBpx = (float)((preset.PageHeightMm - preset.MarginBottomMm) * previewMag);

                using (Pen pagePen = new Pen(Color.DimGray, 1.5f))
                {
                    g.DrawRectangle(pagePen, 0, 0, Math.Min(bmpW - 1, pageWpx), Math.Min(bmpH - 1, pageHpx));
                }

                using (Pen marginPen = new Pen(Color.FromArgb(90, 220, 40, 40), 1.2f) { DashStyle = DashStyle.Dash })
                {
                    if (marginRpx > marginLpx && marginBpx > marginTpx)
                    {
                        g.DrawRectangle(marginPen, marginLpx, marginTpx, marginRpx - marginLpx, marginBpx - marginTpx);
                    }
                }

                if (preset.RuledLinePitchMm > 0 && font != null)
                {
                    double baselineOffsetMm = font.Height * preset.FontScale * 0.75;
                    using Pen rulePen = new Pen(Color.FromArgb(55, 70, 150, 220), 1f);
                    for (double yMm = preset.MarginTopMm + baselineOffsetMm;
                         yMm <= preset.PageHeightMm - preset.MarginBottomMm + 0.01;
                         yMm += preset.RuledLinePitchMm)
                    {
                        float yPx = (float)(yMm * previewMag);
                        g.DrawLine(rulePen, marginLpx, yPx, marginRpx, yPx);
                    }
                }

                using (Pen strokePen = new Pen(Color.Blue, 1.2f))
                {
                    foreach (PlotPolyline poly in polylines)
                    {
                        for (int i = 1; i < poly.Points.Count; i++)
                        {
                            PlotPoint a = poly.Points[i - 1];
                            PlotPoint b = poly.Points[i];
                            g.DrawLine(
                                strokePen,
                                (float)(a.X * previewMag),
                                (float)(a.Y * previewMag),
                                (float)(b.X * previewMag),
                                (float)(b.Y * previewMag));
                        }
                    }
                }
            }
            return preview;
        }

        private void DrawPreviewBitmap(IReadOnlyList<PlotPolyline> polylines, PagePreset preset)
        {
            int bmpW = Math.Max(10, pb_preview.Width);
            int bmpH = Math.Max(10, pb_preview.Height);
            Bitmap preview = RenderPreviewBitmapOffscreen(polylines, preset, _currentFont, _previewMag, bmpW, bmpH);

            Image oldImage = pb_preview.Image;
            pb_preview.Image = preview;
            oldImage?.Dispose();
        }

        private void update_bed_size()
        {
            if (preview_mag1.Checked) _previewMag = 1;
            else if (preview_mag2.Checked) _previewMag = 2;
            else if (preview_mag4.Checked) _previewMag = 4;

            if (double.TryParse(bedwidth.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double w) && w > 10)
            {
                bedwidth.BackColor = SystemColors.Window;
                pb_preview.Width = (int)Math.Round(w * _previewMag);
            }
            else
            {
                bedwidth.BackColor = Color.Red;
            }

            if (double.TryParse(beddepth.Text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double h) && h > 10)
            {
                beddepth.BackColor = SystemColors.Window;
                pb_preview.Height = (int)Math.Round(h * _previewMag);
            }
            else
            {
                beddepth.BackColor = Color.Red;
            }
        }

        private void openFileToolStripMenuItem_Click(object sender, EventArgs e)
        {
            using OpenFileDialog ofd = new OpenFileDialog
            {
                Title = "Open Document",
                Filter = "Supported Documents (*.txt;*.docx;*.pdf)|*.txt;*.docx;*.pdf|Text Files (*.txt)|*.txt|Word Documents (*.docx)|*.docx|PDF Files (*.pdf)|*.pdf|All Files (*.*)|*.*"
            };

            if (ofd.ShowDialog(this) != DialogResult.OK)
                return;

            DocumentImportResult importResult = DocumentImporter.ImportFile(ofd.FileName);
            if (!importResult.Success)
            {
                MessageBox.Show(importResult.Message, "Import Notice", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            tb_input.Text = importResult.ExtractedText;
            _importedTables = importResult.Tables;
            _currentPageIndex = 0;

            CharacterFilterResult filterResult = ApplyCharacterFilterAndHighlight();
            if (filterResult.SkippedCount > 0)
            {
                MessageBox.Show(
                    $"Imported '{Path.GetFileName(ofd.FileName)}'.\n\n{filterResult.ReportMessage}.\nSkipped characters are highlighted in red in the text box.",
                    "Character Filter Report",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }

            render_stuff(false);
        }

        private void btnRemoveSkipped_Click(object sender, EventArgs e)
        {
            if (_currentFont == null)
                return;

            CharacterFilterResult filterResult = CharacterFilter.Filter(tb_input.Text, _currentFont);
            tb_input.Text = filterResult.FilteredText;
            _importedTables = Array.Empty<DocumentTable>();
            _hadSkipHighlights = false;
            lblSkippedReport.Text = string.Empty;
            btnRemoveSkipped.Visible = false;
            render_stuff(false);
        }

        private void btnPrevPage_Click(object sender, EventArgs e)
        {
            if (_currentLayout == null || _currentPageIndex <= 0)
                return;

            _currentPageIndex--;
            render_stuff(false);
        }

        private void btnNextPage_Click(object sender, EventArgs e)
        {
            if (_currentLayout == null || _currentPageIndex >= _currentLayout.Pages.Count - 1)
                return;

            _currentPageIndex++;
            render_stuff(false);
        }

        private void cboPreset_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUiSync || cboPreset.SelectedItem is not string name)
                return;

            PagePreset loaded = PagePresetStore.LoadPreset(name);
            if (loaded != null)
            {
                ApplyPresetToUi(loaded);
                _currentPageIndex = 0;
                render_stuff(false);
            }
        }

        private void btnSavePreset_Click(object sender, EventArgs e)
        {
            if (!TryBuildPresetAndOptions(out PagePreset preset, out _))
                return;

            string currentName = cboPreset.SelectedItem as string ?? "My Preset";
            string newName = PromptForText("Save Page Preset", "Preset name (saved as JSON in presets/):", currentName);
            if (string.IsNullOrWhiteSpace(newName))
                return;

            string trimmedName = newName.Trim();
            if (PlotSessionService.WouldOverwritePreset(trimmedName))
            {
                DialogResult overwrite = MessageBox.Show(
                    $"Preset '{trimmedName}' already exists. Overwrite it?",
                    "Confirm Overwrite",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);

                if (overwrite != DialogResult.Yes)
                    return;
            }

            preset.PresetName = trimmedName;
            PagePresetStore.SavePreset(preset);
            _appSettings.LastPresetName = preset.PresetName;
            RefreshPresetList(preset.PresetName);
            toolStripStatusLabel3.Text = $"Saved preset '{preset.PresetName}'";
        }

        private void btnDeletePreset_Click(object sender, EventArgs e)
        {
            if (cboPreset.SelectedItem is not string name)
                return;

            if (cboPreset.Items.Count <= 1)
            {
                MessageBox.Show("Keep at least one preset.", "Delete Preset", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (MessageBox.Show($"Delete preset '{name}'?", "Confirm Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                PagePresetStore.DeletePreset(name);
                RefreshPresetList(string.Empty);
                if (cboPreset.SelectedItem is string nextName)
                {
                    PagePreset loaded = PagePresetStore.LoadPreset(nextName);
                    if (loaded != null)
                    {
                        ApplyPresetToUi(loaded);
                        render_stuff(false);
                    }
                }
            }
        }

        private void cboPageSize_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (_suppressUiSync)
                return;

            _suppressUiSync = true;
            try
            {
                switch (cboPageSize.SelectedIndex)
                {
                    case 0: // A4
                        bedwidth.Text = "210";
                        beddepth.Text = "297";
                        break;
                    case 1: // A5
                        bedwidth.Text = "148";
                        beddepth.Text = "210";
                        break;
                    case 2: // Letter
                        bedwidth.Text = "215.9";
                        beddepth.Text = "279.4";
                        break;
                }
                update_bed_size();
            }
            finally
            {
                _suppressUiSync = false;
            }
        }

        private void trackBarVariation_Scroll(object sender, EventArgs e)
        {
            lblVariationVal.Text = $"{trackBarVariation.Value}%";
            ScheduleLivePreview();
        }

        private static string PromptForText(string title, string prompt, string defaultValue)
        {
            using Form form = new Form
            {
                Text = title,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                ClientSize = new Size(360, 125)
            };

            var lbl = new Label { Location = new Point(12, 12), Size = new Size(336, 20), Text = prompt };
            var tb = new TextBox { Location = new Point(12, 36), Size = new Size(336, 22), Text = defaultValue };
            var ok = new Button { Location = new Point(192, 76), Size = new Size(75, 28), Text = "OK", DialogResult = DialogResult.OK };
            var cancel = new Button { Location = new Point(273, 76), Size = new Size(75, 28), Text = "Cancel", DialogResult = DialogResult.Cancel };

            form.Controls.AddRange(new Control[] { lbl, tb, ok, cancel });
            form.AcceptButton = ok;
            form.CancelButton = cancel;

            return form.ShowDialog() == DialogResult.OK ? tb.Text : string.Empty;
        }

        private void button1_Click(object sender, EventArgs e)
        {
            render_stuff(false);
        }

        private void button2_Click(object sender, EventArgs e)
        {
            render_stuff(true);
        }

        private void btnSimulate_Click(object sender, EventArgs e)
        {
            if (_calibrationLoaded && !string.IsNullOrEmpty(_lastGeneratedGCode))
            {
                double pageW = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
                double pageH = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);
                using GCodeSimulatorForm simForm = new GCodeSimulatorForm(_lastGeneratedGCode, _machineProfile, pageW, pageH);
                simForm.ShowDialog(this);
                return;
            }

            render_stuff(false);
            if (string.IsNullOrEmpty(_lastGeneratedGCode))
                return;

            double pageW2 = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
            double pageH2 = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);

            using GCodeSimulatorForm simForm2 = new GCodeSimulatorForm(_lastGeneratedGCode, _machineProfile, pageW2, pageH2);
            simForm2.ShowDialog(this);
        }

        private void btnCalibration_Click(object sender, EventArgs e)
        {
            render_stuff(false, calibrationMode: true);
            if (string.IsNullOrEmpty(_lastGeneratedGCode))
                return;

            DialogResult choice = MessageBox.Show(
                "Calibration page G-code generated.\n\nClick Yes to open it in the G-Code Simulator, No to save it as a .gcode file, or Cancel to view the preview only.",
                "Calibration Page",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Information);

            if (choice == DialogResult.Yes)
            {
                double pageW = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
                double pageH = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);
                using GCodeSimulatorForm simForm = new GCodeSimulatorForm(_lastGeneratedGCode, _machineProfile, pageW, pageH);
                simForm.ShowDialog(this);
            }
            else if (choice == DialogResult.No)
            {
                using SaveFileDialog save = new SaveFileDialog
                {
                    FileName = "calibration.gcode",
                    Filter = "Gcode File (*.gcode)|*.gcode"
                };
                if (save.ShowDialog(this) == DialogResult.OK)
                {
                    File.WriteAllText(save.FileName, _lastGeneratedGCode);
                }
            }
        }

        private void machineProfileToolStripMenuItem_Click(object sender, EventArgs e)
        {
            SyncUiToModels();
            using MachineProfileForm dialog = new MachineProfileForm(_machineProfile);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _machineProfile = dialog.ResultProfile;
                _machineProfile.Save();

                _suppressUiSync = true;
                try
                {
                    penup.Text = _machineProfile.PenUpCommand;
                    pendown.Text = _machineProfile.PenDownCommand;
                    penwait.Text = _machineProfile.PenMoveWaitSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                    chkInvertX.Checked = _machineProfile.InvertX;
                    chkInvertY.Checked = _machineProfile.InvertY;
                    chkSwapXY.Checked = _machineProfile.SwapXY;
                }
                finally
                {
                    _suppressUiSync = false;
                }

                render_stuff(false);
            }
        }

        private void AxisMapping_CheckedChanged(object sender, EventArgs e)
        {
            if (!_suppressUiSync)
            {
                SyncUiToModels();
            }
        }

        private void exitToolStripMenuItem_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void toolStripButton1_Click(object sender, EventArgs e)
        {
            string picFile = Path.Combine(FontsDir, FontComboBox.Text + ".png");
            if (File.Exists(picFile))
            {
                Process.Start(new ProcessStartInfo(picFile) { UseShellExecute = true });
            }
        }

        private void trackBar1_Scroll(object sender, EventArgs e)
        {
            fontscale_value.Text = (trackBar1.Value / 100.0).ToString("0.##", CultureInfo.InvariantCulture);
            update_font_size();
            ScheduleLivePreview();
        }

        private void fontscale_value_DoubleClick(object sender, EventArgs e)
        {
            fontscale_value.Text = "0.2";
            trackBar1.Value = 20;
            update_font_size();
            ScheduleLivePreview();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            _livePreviewTimer.Stop();
            _livePreviewTimer.Dispose();
            foreach (Bitmap bmp in _fontPreviewBitmaps.Values)
                bmp.Dispose();
            _fontPreviewBitmaps.Clear();
            SaveSettings();
        }

        private void bedwidth_TextChanged(object sender, EventArgs e)
        {
            update_bed_size();
            if (!_suppressUiSync)
            {
                SyncPageSizeDropdownFromDimensions();
                ScheduleLivePreview();
            }
        }

        private void beddepth_TextChanged(object sender, EventArgs e)
        {
            update_bed_size();
            if (!_suppressUiSync)
            {
                SyncPageSizeDropdownFromDimensions();
                ScheduleLivePreview();
            }
        }

        private void FontComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            load_font(FontComboBox.Text);
            ScheduleLivePreview();
        }

        private void aboutToolStripMenuItem1_Click(object sender, EventArgs e)
        {
            using AboutBox box = new AboutBox();
            box.ShowDialog(this);
        }

        private void toolStripButton2_Click(object sender, EventArgs e)
        {
            toolStripButton2.Text = toolStripButton2.Checked ? "Simple Fonts" : "All fonts";
            LoadFonts(toolStripButton2.Checked);
        }

        private void label28_DoubleClick(object sender, EventArgs e)
        {
            fontscale_value.Text = "0.2";
            trackBar1.Value = 20;
            update_font_size();
        }

        private void label29_DoubleClick(object sender, EventArgs e)
        {
            fontscale_value.Text = "0.35";
            trackBar1.Value = 35;
            update_font_size();
        }

        private void label30_DoubleClick(object sender, EventArgs e)
        {
            fontscale_value.Text = "0.5";
            trackBar1.Value = 50;
            update_font_size();
        }

        private void resetDefaultsToolStripMenuItem_Click(object sender, EventArgs e)
        {
            _machineProfile = new MachineProfile();
            _appSettings = new AppSettings
            {
                PageWidthMm = _machineProfile.DefaultPageWidthMm,
                PageHeightMm = _machineProfile.DefaultPageHeightMm,
                TravelSpeedMmPerSec = _machineProfile.DefaultTravelSpeedMmPerSec,
                DrawSpeedMmPerSec = _machineProfile.DefaultDrawSpeedMmPerSec,
                UnverifiedWarningShown = _appSettings.UnverifiedWarningShown
            };

            _importedTables = Array.Empty<DocumentTable>();
            LoadSettingsToUi();
            LoadFonts(toolStripButton2.Checked);
            load_font(_appSettings.DefaultFont);
            update_font_size();
            _currentPageIndex = 0;
            render_stuff(false);
        }

        private void preview_mag1_Click(object sender, EventArgs e) { update_bed_size(); ScheduleLivePreview(); }
        private void preview_mag2_Click(object sender, EventArgs e) { update_bed_size(); ScheduleLivePreview(); }
        private void preview_mag4_Click(object sender, EventArgs e) { update_bed_size(); ScheduleLivePreview(); }

        private void rememberTextToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        {
            if (!_suppressUiSync)
            {
                _appSettings.RememberInputText = rememberTextToolStripMenuItem.Checked;
            }
        }

        private void editorToolStripMenuItem_Click(object sender, EventArgs e)
        {
            FontEditor editorbox = new FontEditor();
            editorbox.Show();
        }

        private static double ParseDouble(string text, double fallback)
        {
            return double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double val)
                ? val
                : fallback;
        }

        private static bool TryParsePositive(string text, string name, out double value)
        {
            if (!double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value <= 0)
            {
                MessageBox.Show($"{name} must be a positive number.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private static bool TryParseNonNegative(string text, string name, out double value)
        {
            if (!double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value < 0)
            {
                MessageBox.Show($"{name} must be 0 or greater.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private void InsertMarkerAtCaret(string marker)
        {
            string text = tb_input.Text ?? string.Empty;
            int caret = Math.Clamp(tb_input.SelectionStart, 0, text.Length);
            string insertion = $"\r\n{marker}\r\n";
            tb_input.Text = text.Insert(caret, insertion);
            tb_input.SelectionStart = caret + insertion.Length;
            tb_input.SelectionLength = 0;
            tb_input.Focus();
            render_stuff(false);
        }

        private void InsertPauseDialog()
        {
            bool dark = _btnThemeToggle.Checked;
            using var dlg = new Form
            {
                Text = "Insert Machine Pause / Stop",
                Width = 360,
                Height = 165,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false,
                BackColor = dark ? Color.FromArgb(30, 30, 30) : SystemColors.Control,
                ForeColor = dark ? Color.FromArgb(234, 234, 234) : SystemColors.ControlText
            };

            var info = new Label
            {
                Text = "Leave blank for M0 (machine stops until Resume in UGS),\nor enter seconds (e.g. 5) for a timed pause (G4 P5):",
                Location = new Point(12, 12),
                Width = 320,
                Height = 36
            };
            var secBox = new TextBox
            {
                Location = new Point(12, 54),
                Width = 320,
                BackColor = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Window,
                ForeColor = dark ? Color.FromArgb(234, 234, 234) : SystemColors.ControlText
            };
            var okBtn = new Button { Text = "Insert", DialogResult = DialogResult.OK, Location = new Point(170, 88), Width = 76 };
            var cancelBtn = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(256, 88), Width = 76 };
            dlg.AcceptButton = okBtn;
            dlg.CancelButton = cancelBtn;
            dlg.Controls.AddRange(new Control[] { info, secBox, okBtn, cancelBtn });

            if (dlg.ShowDialog(this) != DialogResult.OK)
                return;

            string raw = (secBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(raw))
            {
                InsertMarkerAtCaret("[PAUSE]");
                return;
            }

            if (!double.TryParse(raw.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double sec) || sec <= 0)
            {
                MessageBox.Show("Enter a positive number of seconds, or leave blank for M0 stop.", "Invalid Pause", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            InsertMarkerAtCaret($"[PAUSE {sec.ToString("0.###", CultureInfo.InvariantCulture)}]");
        }

        private void RunHomeCommand(bool resetHome)
        {
            SyncUiToModels();
            string title = resetHome ? "Reset Home" : "Set Home";
            string gcode = resetHome
                ? GCodeGenerator.GenerateResetHomeGCode(_machineProfile)
                : GCodeGenerator.GenerateSetHomeGCode(_machineProfile);

            string[] ports = SerialGrblTransport.ListPorts();
            if (!string.IsNullOrWhiteSpace(_machineProfile.SerialPortName) &&
                Array.Exists(ports, p => string.Equals(p, _machineProfile.SerialPortName, StringComparison.OrdinalIgnoreCase)))
            {
                DialogResult mode = MessageBox.Show(
                    $"{title} G-code ready ({(resetHome ? "lift pen, G0 X0 Y0, G92.1" : "lift pen, G92 X0 Y0")}).\n\n" +
                    $"Yes = Send directly to {_machineProfile.SerialPortName} @ {_machineProfile.BaudRate}\n" +
                    "No = Send to UGS\nCancel = Abort",
                    title,
                    MessageBoxButtons.YesNoCancel,
                    MessageBoxIcon.Question);

                if (mode == DialogResult.Cancel)
                    return;

                if (mode == DialogResult.Yes)
                {
                    try
                    {
                        using var transport = new SerialGrblTransport(_machineProfile.SerialPortName, _machineProfile.BaudRate);
                        GrblStreamResult res = GrblStreamer.Stream(transport, gcode, safePenUpLine: _machineProfile.PenUpCommand);
                        string msg = $"{title}: {GrblStreamer.DescribeResult(res)}";
                        toolStripStatusLabel3.Text = msg;
                        MessageBox.Show(msg, title, MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"{title} serial error: {ex.Message}", title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return;
                }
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
                _machineProfile.UgsExecutablePath,
                jobPrefix: resetHome ? "reset_home" : "set_home");
            toolStripStatusLabel3.Text = launch.Message;
            MessageBox.Show(launch.Message, title, MessageBoxButtons.OK, launch.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void StreamCurrentToMachine()
        {
            if (_currentFont == null)
                return;

            render_stuff(false);
            if (_lastMultiPageResult == null || !_lastMultiPageResult.Success)
            {
                MessageBox.Show("Fix any layout or bounds errors before streaming.", "Stream to Machine", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string[] ports = SerialGrblTransport.ListPorts();
            if (ports.Length == 0)
            {
                MessageBox.Show("No serial (COM) ports detected. Plug in the Arduino/GRBL controller or use 'Send to UGS'.", "Stream to Machine", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var dlg = new Form
            {
                Text = "Stream Directly to GRBL (No UGS)",
                Width = 440,
                Height = 230,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                StartPosition = FormStartPosition.CenterParent,
                MaximizeBox = false,
                MinimizeBox = false
            };

            var cboPort = new ComboBox { Left = 110, Top = 16, Width = 160, DropDownStyle = ComboBoxStyle.DropDownList };
            cboPort.Items.AddRange(ports);
            if (!string.IsNullOrWhiteSpace(_machineProfile.SerialPortName) && cboPort.Items.Contains(_machineProfile.SerialPortName))
                cboPort.SelectedItem = _machineProfile.SerialPortName;
            else
                cboPort.SelectedIndex = 0;

            var tbBaud = new TextBox { Left = 110, Top = 48, Width = 100, Text = _machineProfile.BaudRate.ToString(CultureInfo.InvariantCulture) };
            var lblWarn = new Label { Left = 14, Top = 82, Width = 400, Height = 36, Text = "Direct serial streaming is NOT hardware-verified. Ensure pen is at paper top-left (G92 X0 Y0) and test Dry run first." };
            var lblProgress = new Label { Left = 14, Top = 122, Width = 400, Text = "Ready." };
            var btnStart = new Button { Text = "Start Stream", Left = 220, Top = 154, Width = 96 };
            var btnCancel = new Button { Text = "Stop / Close", Left = 324, Top = 154, Width = 92 };

            dlg.Controls.AddRange(new Control[]
            {
                new Label { Left = 14, Top = 20, Width = 90, Text = "Serial Port" }, cboPort,
                new Label { Left = 14, Top = 51, Width = 90, Text = "Baud Rate" }, tbBaud,
                lblWarn, lblProgress, btnStart, btnCancel
            });

            using var cts = new CancellationTokenSource();
            bool running = false;

            btnCancel.Click += (_, _) =>
            {
                if (running)
                {
                    cts.Cancel();
                    lblProgress.Text = "Stopping (sending feed hold & soft reset)...";
                }
                else
                {
                    dlg.Close();
                }
            };

            btnStart.Click += async (_, _) =>
            {
                if (cboPort.SelectedItem is not string portName)
                    return;
                if (!int.TryParse(tbBaud.Text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int baud) || baud <= 0)
                    baud = 115200;

                _machineProfile.SerialPortName = portName;
                _machineProfile.BaudRate = baud;
                _machineProfile.Save();

                running = true;
                btnStart.Enabled = false;
                string gcode = _lastMultiPageResult.CombinedGCodeWithM0;

                GrblStreamResult res = await Task.Run(() =>
                {
                    using var transport = new SerialGrblTransport(portName, baud);
                    return GrblStreamer.Stream(
                        transport,
                        gcode,
                        progress: p => dlg.BeginInvoke(new Action(() =>
                            lblProgress.Text = $"{p.LinesSent}/{p.TotalLines} ({p.State}): {p.CurrentLine}")),
                        onPause: _ =>
                        {
                            bool resume = false;
                            dlg.Invoke(new Action(() =>
                            {
                                resume = MessageBox.Show(dlg, "Machine paused (M0). Swap paper / pen and click OK to resume, or Cancel to abort.", "GRBL Paused", MessageBoxButtons.OKCancel, MessageBoxIcon.Information) == DialogResult.OK;
                            }));
                            return resume;
                        },
                        cancellation: cts.Token,
                        safePenUpLine: _machineProfile.PenUpCommand);
                });

                running = false;
                btnStart.Enabled = true;
                lblProgress.Text = GrblStreamer.DescribeResult(res);
                toolStripStatusLabel3.Text = lblProgress.Text;
            };

            dlg.FormClosing += (_, e) =>
            {
                if (running)
                {
                    cts.Cancel();
                    e.Cancel = true;
                }
            };

            dlg.ShowDialog(this);
        }

        private void SendCurrentToUgs()
        {
            if (_currentFont == null)
                return;

            MultiPageGCodeResult target;
            if (_calibrationLoaded && _lastMultiPageResult != null && _lastMultiPageResult.Success)
            {
                target = _lastMultiPageResult;
            }
            else
            {
                render_stuff(false);
                if (_lastMultiPageResult == null || !_lastMultiPageResult.Success)
                {
                    MessageBox.Show("Fix any layout or bounds errors before sending to UGS.", "Send to UGS", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                target = _lastMultiPageResult;
            }

            SyncUiToModels();
            UgsLaunchResult launch = UgsLauncher.SendToUgs(
                target,
                chkSingleFileM0.Checked,
                _machineProfile.UgsExecutablePath);

            toolStripStatusLabel3.Text = launch.Message;
            MessageBox.Show(
                launch.Message,
                launch.Success ? "Sent to UGS" : "UGS Job Prepared",
                MessageBoxButtons.OK,
                launch.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }

        private void CalibratePauseBreak()
        {
            if (_currentFont == null)
                return;

            SyncUiToModels();
            if (!TryBuildPresetAndOptions(out PagePreset preset, out GCodeGenerationOptions options))
                return;
            GCodeGenerationResult cal = GCodeGenerator.GeneratePauseBreakCalibration(_currentFont, options);
            if (!cal.Success)
            {
                MessageBox.Show($"Pause/Break calibration error:\n\n{cal.BoundsError}", "Calibration Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            _lastGeneratedGCode = cal.GCode;
            _lastMultiPageResult = new MultiPageGCodeResult
            {
                Success = true,
                PageOutputs = new[] { new PageGCodeOutput { PageNumber = 1, GCode = cal.GCode } },
                CombinedGCodeWithM0 = cal.GCode,
                OriginalPointCount = cal.OriginalPointCount,
                SimplifiedPointCount = cal.SimplifiedPointCount
            };
            _calibrationLoaded = true;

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
            _currentLayout = new PagedLayoutResult
            {
                Pages = pages,
                OriginalPointCount = cal.OriginalPointCount,
                SimplifiedPointCount = cal.SimplifiedPointCount,
                EffectiveLinePitchMm = TextLayoutEngine.ComputeEffectiveLinePitchMm(_currentFont, preset)
            };
            _currentPageIndex = 0;
            UpdatePageNavUi();
            DrawPreviewBitmap(_currentLayout.Pages[0].Polylines, preset);
            toolStripStatusLabel3.Text = $"Pause & Break calibration ready ({pages.Count} page(s)).";

            DialogResult choice = MessageBox.Show(
                $"Pause & Break Calibration ready (Pause='{_machineProfile.PauseCommand}', Break='{_machineProfile.PageBreakCommand}', DryRun={options.DryRun}).\n\n" +
                "Yes = Send directly to UGS\nNo = Open G-Code Simulator\nCancel = Close",
                "Calibrate Pause / Break",
                MessageBoxButtons.YesNoCancel,
                MessageBoxIcon.Information);

            if (choice == DialogResult.Yes)
            {
                UgsLaunchResult launch = UgsLauncher.SendToUgs(
                    _lastMultiPageResult,
                    singleFileWithM0: true,
                    _machineProfile.UgsExecutablePath,
                    jobPrefix: $"calibration_pause_break_{DateTime.Now:yyyyMMdd_HHmmss}");
                toolStripStatusLabel3.Text = launch.Message;
                MessageBox.Show(
                    launch.Message,
                    launch.Success ? "Sent to UGS" : "UGS Calibration Failed",
                    MessageBoxButtons.OK,
                    launch.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
            }
            else if (choice == DialogResult.No)
            {
                double pageW = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
                double pageH = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);
                using GCodeSimulatorForm simForm = new GCodeSimulatorForm(cal.GCode, _machineProfile, pageW, pageH);
                simForm.ShowDialog(this);
            }
        }

        private void ConfigureFontDropdownPreview()
        {
            ComboBox cb = FontComboBox.ComboBox;
            cb.DrawMode = DrawMode.OwnerDrawVariable;
            cb.DropDownWidth = 680;
            cb.IntegralHeight = false;
            cb.DropDownHeight = 440;
            cb.MeasureItem += FontComboBox_MeasureItem;
            cb.DrawItem += FontComboBox_DrawItem;
        }

        private bool IsSectionHeaderIndex(int index, out string headerTitle)
        {
            if (index == 0 && _simpleFontCount > 0)
            {
                headerTitle = "Simple fonts";
                return true;
            }
            if (_simpleFontCount > 0 && index == _simpleFontCount)
            {
                headerTitle = "Complex fonts";
                return true;
            }
            if (_simpleFontCount == 0 && index == 0)
            {
                headerTitle = "Fonts";
                return true;
            }
            headerTitle = string.Empty;
            return false;
        }

        private void FontComboBox_MeasureItem(object sender, MeasureItemEventArgs e)
        {
            if (e.Index < 0)
            {
                e.ItemHeight = 20;
                return;
            }

            e.ItemWidth = 660;
            e.ItemHeight = IsSectionHeaderIndex(e.Index, out _) ? 62 : 38;
        }

        private void FontComboBox_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= FontComboBox.Items.Count)
                return;

            string fontName = FontComboBox.Items[e.Index]?.ToString() ?? string.Empty;
            ComboBox cb = FontComboBox.ComboBox;

            if ((e.State & DrawItemState.ComboBoxEdit) != 0)
            {
                using var editBg = new SolidBrush(cb.BackColor);
                e.Graphics.FillRectangle(editBg, e.Bounds);
                TextRenderer.DrawText(
                    e.Graphics,
                    fontName,
                    cb.Font,
                    e.Bounds,
                    cb.ForeColor,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                return;
            }

            Rectangle rowBounds = e.Bounds;
            if (IsSectionHeaderIndex(e.Index, out string headerTitle))
            {
                var headerRect = new Rectangle(rowBounds.X, rowBounds.Y, rowBounds.Width, 24);
                using (var hdrBrush = new SolidBrush(Color.FromArgb(30, 30, 32)))
                {
                    e.Graphics.FillRectangle(hdrBrush, headerRect);
                }
                using (var hdrFont = new Font(cb.Font.FontFamily, 9.5f, FontStyle.Bold))
                {
                    TextRenderer.DrawText(
                        e.Graphics,
                        headerTitle,
                        hdrFont,
                        new Rectangle(headerRect.X + 6, headerRect.Y, headerRect.Width - 12, headerRect.Height),
                        Color.White,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
                }
                rowBounds = new Rectangle(rowBounds.X, rowBounds.Y + 24, rowBounds.Width, rowBounds.Height - 24);
            }

            bool selected = (e.State & DrawItemState.Selected) != 0;
            Color rowBg = selected ? Color.FromArgb(36, 92, 166) : Color.FromArgb(43, 43, 46);
            using (var rowBrush = new SolidBrush(rowBg))
            {
                e.Graphics.FillRectangle(rowBrush, rowBounds);
            }

            const int nameColWidth = 96;
            var nameRect = new Rectangle(rowBounds.X + 6, rowBounds.Y, nameColWidth - 8, rowBounds.Height);
            TextRenderer.DrawText(
                e.Graphics,
                fontName,
                cb.Font,
                nameRect,
                Color.White,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);

            var stripRect = new Rectangle(
                rowBounds.X + nameColWidth,
                rowBounds.Y + 3,
                Math.Max(40, rowBounds.Width - nameColWidth - 6),
                Math.Max(16, rowBounds.Height - 6));

            e.Graphics.FillRectangle(Brushes.White, stripRect);
            Bitmap previewBmp = GetOrCreateFontPreviewBitmap(fontName, 560, 32);
            if (previewBmp != null)
            {
                int drawW = Math.Min(previewBmp.Width, stripRect.Width - 4);
                int drawH = Math.Min(previewBmp.Height, stripRect.Height);
                e.Graphics.DrawImage(
                    previewBmp,
                    new Rectangle(stripRect.X + 2, stripRect.Y + (stripRect.Height - drawH) / 2, drawW, drawH),
                    new Rectangle(0, 0, drawW, drawH),
                    GraphicsUnit.Pixel);
            }

            if (selected)
            {
                using var borderPen = new Pen(Color.FromArgb(120, 185, 255), 1.5f);
                e.Graphics.DrawRectangle(borderPen, stripRect.X, stripRect.Y, stripRect.Width - 1, stripRect.Height - 1);
            }
        }

        private Bitmap GetOrCreateFontPreviewBitmap(string fontName, int width, int height)
        {
            if (_fontPreviewBitmaps.TryGetValue(fontName, out Bitmap cached))
                return cached;

            var bmp = new Bitmap(width, height);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.White);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                try
                {
                    HersheyFont font = HersheyFont.LoadByName(FontsDir, fontName);
                    string sample = font.GetPreviewSentence();
                    double scale = Math.Max(0.2, (height - 8.0) / Math.Max(1.0, font.Height));
                    double cursorX = 5.0;
                    double topY = 4.0;

                    using var pen = new Pen(Color.FromArgb(65, 65, 65), 1.1f);
                    foreach (char ch in sample)
                    {
                        if (cursorX > width - 4)
                            break;

                        if (!font.TryGetGlyph(ch, out HersheyGlyph glyph))
                            continue;

                        if (ch != ' ' && glyph.Segments.Count > 0)
                        {
                            foreach (List<PlotPoint> stroke in glyph.ToPolylines(scale))
                            {
                                if (stroke.Count < 2)
                                    continue;

                                var pts = new PointF[stroke.Count];
                                for (int i = 0; i < stroke.Count; i++)
                                    pts[i] = new PointF((float)(cursorX + stroke[i].X), (float)(topY + stroke[i].Y));
                                g.DrawLines(pen, pts);
                            }
                        }

                        cursorX += glyph.RealWidth * scale;
                    }
                }
                catch
                {
                    // Leave blank white strip if font fails to load
                }
            }

            _fontPreviewBitmaps[fontName] = bmp;
            return bmp;
        }

        private void ShowFontGallery()
        {
            using var dlg = new FontGalleryForm(FontsDir, FontComboBox.Text, _btnThemeToggle.Checked);
            if (dlg.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(dlg.SelectedFontName))
                return;

            string selected = dlg.SelectedFontName;
            if (toolStripButton2.Checked && !FontComboBox.Items.Contains(selected))
            {
                toolStripButton2.Checked = false;
                toolStripButton2.Text = "All fonts";
                LoadFonts(false);
            }

            FontComboBox.Text = selected;
            load_font(selected);
            render_stuff(false);
        }

        private void ToggleTheme()
        {
            bool dark = _btnThemeToggle.Checked;
            ApplyTheme(dark);
            _appSettings.DarkTheme = dark;
            SaveSettings();
        }

        private void ApplyTheme(bool dark)
        {
            _btnThemeToggle.Text = dark ? "Light Theme" : "Dark Theme";

            Color bg = dark ? Color.FromArgb(30, 30, 30) : SystemColors.Control;
            Color panelBg = dark ? Color.FromArgb(37, 37, 38) : SystemColors.Control;
            Color inputBg = dark ? Color.FromArgb(45, 45, 48) : SystemColors.Window;
            Color fg = dark ? Color.FromArgb(234, 234, 234) : SystemColors.ControlText;
            Color btnBg = dark ? Color.FromArgb(55, 55, 58) : SystemColors.Control;

            BackColor = bg;
            ForeColor = fg;

            ApplyThemeRecursive(this, dark, bg, panelBg, inputBg, fg, btnBg);
        }

        private void ApplyThemeRecursive(Control parent, bool dark, Color bg, Color panelBg, Color inputBg, Color fg, Color btnBg)
        {
            foreach (Control c in parent.Controls)
            {
                if (c == pb_preview)
                {
                    c.BackColor = Color.White;
                    continue;
                }

                if (c is MenuStrip || c is ToolStrip || c is StatusStrip)
                {
                    c.BackColor = panelBg;
                    c.ForeColor = fg;
                    if (c is ToolStrip ts)
                    {
                        foreach (ToolStripItem item in ts.Items)
                        {
                            item.ForeColor = fg;
                            if (item is ToolStripComboBox tsc)
                            {
                                tsc.BackColor = inputBg;
                                tsc.ForeColor = fg;
                            }
                        }
                    }
                }
                else if (c is TextBox || c is RichTextBox || c is ComboBox)
                {
                    c.BackColor = inputBg;
                    c.ForeColor = fg;
                }
                else if (c is Button btn)
                {
                    btn.BackColor = btnBg;
                    btn.ForeColor = fg;
                    btn.FlatStyle = dark ? FlatStyle.Flat : FlatStyle.Standard;
                }
                else if (c is Panel || c is GroupBox || c is SplitContainer)
                {
                    c.BackColor = bg;
                    c.ForeColor = fg;
                }
                else
                {
                    c.BackColor = bg;
                    c.ForeColor = fg;
                }

                if (c.HasChildren)
                    ApplyThemeRecursive(c, dark, bg, panelBg, inputBg, fg, btnBg);
            }
        }

        private static bool TryParseAny(string text, string name, out double value)
        {
            if (!double.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value))
            {
                MessageBox.Show($"{name} must be a valid number.", "Invalid Input", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }
    }
}
