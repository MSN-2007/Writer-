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
using System.Windows.Forms;
using _3DWriter.Core;

namespace _3DWriter
{
    public partial class Form1 : Form
    {
        private HersheyFont _currentFont;
        private MachineProfile _machineProfile = new MachineProfile();
        private AppSettings _appSettings = new AppSettings();
        private string _lastFilename = string.Empty;
        private string _lastGeneratedGCode = string.Empty;
        private bool _appFault = false;
        private bool _suppressProfileSync = false;
        private int _previewMag = 2;

        private string FontsDir => Path.Combine(AppContext.BaseDirectory, "fonts");

        public Form1()
        {
            InitializeComponent();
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

            LoadSettingsToUi();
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
            toolStripStatusLabel1.Text = "Font: " + FontComboBox.Text;
            toolStripStatusLabel2.Text = "Font Height: " + _currentFont.Height.ToString("0.##", CultureInfo.InvariantCulture) + " Units";
            lbl_font_height.Text = (_currentFont.Height * scale).ToString("0.##", CultureInfo.InvariantCulture);
        }

        private void LoadFonts(bool simpleFonts)
        {
            FontComboBox.Items.Clear();
            if (simpleFonts)
            {
                FontComboBox.Items.Add("cursive");
                FontComboBox.Items.Add("futural");
                FontComboBox.Items.Add("scriptc");
                FontComboBox.Items.Add("scripts");
            }
            else
            {
                string[] fileEntries = Directory.GetFiles(FontsDir, "*.cmf");
                Array.Sort(fileEntries, StringComparer.OrdinalIgnoreCase);
                foreach (string fileName in fileEntries)
                {
                    string fontName = Path.GetFileNameWithoutExtension(fileName).Trim();
                    if (!string.IsNullOrEmpty(fontName) && !FontComboBox.Items.Contains(fontName))
                    {
                        FontComboBox.Items.Add(fontName);
                    }
                }
            }

            if (FontComboBox.Items.Contains(_appSettings.DefaultFont))
                FontComboBox.Text = _appSettings.DefaultFont;
            else if (FontComboBox.Items.Count > 0)
                FontComboBox.SelectedIndex = 0;
        }

        private void LoadSettingsToUi()
        {
            _suppressProfileSync = true;
            try
            {
                bedwidth.Text = _appSettings.PageWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
                beddepth.Text = _appSettings.PageHeightMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsetx.Text = _appSettings.OffsetXMm.ToString("0.###", CultureInfo.InvariantCulture);
                offsety.Text = _appSettings.OffsetYMm.ToString("0.###", CultureInfo.InvariantCulture);

                penup.Text = _machineProfile.PenUpCommand;
                pendown.Text = _machineProfile.PenDownCommand;
                penwait.Text = _machineProfile.PenMoveWaitSeconds.ToString("0.###", CultureInfo.InvariantCulture);
                chkInvertX.Checked = _machineProfile.InvertX;
                chkInvertY.Checked = _machineProfile.InvertY;
                chkSwapXY.Checked = _machineProfile.SwapXY;

                tspeed.Text = _appSettings.TravelSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
                dspeed.Text = _appSettings.DrawSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);

                fontscale_value.Text = _appSettings.FontScale.ToString("0.###", CultureInfo.InvariantCulture);
                int sliderVal = Math.Clamp((int)Math.Round(_appSettings.FontScale * 100.0), trackBar1.Minimum, trackBar1.Maximum);
                trackBar1.Value = sliderVal;

                tb_input.Text = _appSettings.InputText;
                lspacing.Text = _appSettings.LineSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);
                letspacing.Text = _appSettings.LetterSpacingUnits.ToString("0.###", CultureInfo.InvariantCulture);
                dryrun.Checked = _appSettings.DryRun;

                toolStripButton2.Checked = _appSettings.SimpleFontsOnly;
                toolStripButton2.Text = toolStripButton2.Checked ? "Simple Fonts" : "All fonts";

                preview_mag1.Checked = _appSettings.PreviewMultiplier == 1;
                preview_mag2.Checked = _appSettings.PreviewMultiplier == 2;
                preview_mag4.Checked = _appSettings.PreviewMultiplier == 4;

                update_bed_size();
            }
            finally
            {
                _suppressProfileSync = false;
            }
        }

        private void SyncUiToModels()
        {
            if (_suppressProfileSync)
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
            _appSettings.OffsetYMm = Math.Max(0.0, ParseDouble(offsety.Text, 20.0));
            _appSettings.TravelSpeedMmPerSec = Math.Max(1.0, ParseDouble(tspeed.Text, _machineProfile.DefaultTravelSpeedMmPerSec));
            _appSettings.DrawSpeedMmPerSec = Math.Max(1.0, ParseDouble(dspeed.Text, _machineProfile.DefaultDrawSpeedMmPerSec));
            _appSettings.FontScale = Math.Max(0.01, ParseDouble(fontscale_value.Text, 0.2));
            _appSettings.InputText = tb_input.Text;
            _appSettings.LineSpacingUnits = ParseDouble(lspacing.Text, 0.0);
            _appSettings.LetterSpacingUnits = ParseDouble(letspacing.Text, 0.0);
            _appSettings.DefaultFont = FontComboBox.Text;
            _appSettings.SimpleFontsOnly = toolStripButton2.Checked;
            _appSettings.DryRun = dryrun.Checked;

            if (preview_mag1.Checked) _appSettings.PreviewMultiplier = 1;
            else if (preview_mag2.Checked) _appSettings.PreviewMultiplier = 2;
            else if (preview_mag4.Checked) _appSettings.PreviewMultiplier = 4;
        }

        private void SaveSettings()
        {
            if (_appFault)
                return;

            SyncUiToModels();
            _machineProfile.Save();
            _appSettings.Save();
        }

        private bool TryBuildOptions(out GCodeGenerationOptions options)
        {
            SyncUiToModels();

            if (!TryParsePositive(bedwidth.Text, "Page Width", out double pageW) ||
                !TryParsePositive(beddepth.Text, "Page Height", out double pageH) ||
                !TryParseNonNegative(offsetx.Text, "Offset X", out double offX) ||
                !TryParseNonNegative(offsety.Text, "Offset Y", out double offY) ||
                !TryParseNonNegative(penwait.Text, "Pen Wait", out double waitSec) ||
                !TryParsePositive(tspeed.Text, "Travel Speed", out double travelSec) ||
                !TryParsePositive(dspeed.Text, "Draw Speed", out double drawSec) ||
                !TryParseAny(lspacing.Text, "Line Spacing", out double lineSpacing) ||
                !TryParseAny(letspacing.Text, "Letter Spacing", out double letterSpacing))
            {
                options = null;
                return false;
            }

            if (string.IsNullOrWhiteSpace(penup.Text) || string.IsNullOrWhiteSpace(pendown.Text))
            {
                MessageBox.Show("Pen Up and Pen Down commands cannot be empty.", "Invalid Settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                options = null;
                return false;
            }

            _machineProfile.PenUpCommand = penup.Text.Trim();
            _machineProfile.PenDownCommand = pendown.Text.Trim();
            _machineProfile.PenMoveWaitSeconds = waitSec;

            options = new GCodeGenerationOptions
            {
                Profile = _machineProfile.Clone(),
                PageWidthMm = pageW,
                PageHeightMm = pageH,
                OffsetXMm = offX,
                OffsetYMm = offY,
                FontScale = ParseDouble(fontscale_value.Text, 0.2),
                LineSpacingUnits = lineSpacing,
                LetterSpacingUnits = letterSpacing,
                TravelSpeedMmPerSec = travelSec,
                DrawSpeedMmPerSec = drawSec,
                DryRun = dryrun.Checked,
                FontName = FontComboBox.Text,
                AppVersion = Application.ProductVersion
            };
            return true;
        }

        private void render_stuff(bool saving, bool calibrationMode = false)
        {
            if (_currentFont == null)
                return;

            if (!TryBuildOptions(out GCodeGenerationOptions options))
                return;

            button1.Enabled = false;
            button2.Enabled = false;
            btnSimulate.Enabled = false;
            btnCalibration.Enabled = false;
            toolStripStatusLabel3.Text = "Rendering... Please wait";
            Application.DoEvents();

            try
            {
                GCodeGenerationResult result = calibrationMode
                    ? GCodeGenerator.GenerateCalibrationPage(_currentFont, options)
                    : GCodeGenerator.GenerateText(tb_input.Text, _currentFont, options);

                DrawPreviewBitmap(result.Polylines, options);

                if (!result.Success)
                {
                    _lastGeneratedGCode = string.Empty;
                    string msg = result.BoundsError != null
                        ? $"Out of bounds — G-code was NOT generated.\n\n{result.BoundsError}"
                        : "Bounds check failed — G-code was NOT generated.";
                    toolStripStatusLabel3.Text = "Out of bounds!";
                    MessageBox.Show(msg, "Bounds Check Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return;
                }

                _lastGeneratedGCode = result.GCode;
                toolStripStatusLabel3.Text = $"Points: {result.OriginalPointCount} -> {result.SimplifiedPointCount} (collinear merged)";

                if (saving)
                {
                    using SaveFileDialog save = new SaveFileDialog
                    {
                        FileName = !string.IsNullOrEmpty(_lastFilename)
                            ? _lastFilename
                            : (calibrationMode ? "calibration.gcode" : "3DWriter.gcode"),
                        Filter = "Gcode File (*.gcode)|*.gcode"
                    };

                    if (save.ShowDialog(this) == DialogResult.OK)
                    {
                        _lastFilename = save.FileName;
                        File.WriteAllText(save.FileName, result.GCode);
                    }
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

        private void DrawPreviewBitmap(IReadOnlyList<PlotPolyline> polylines, GCodeGenerationOptions options)
        {
            int bmpW = Math.Max(10, pb_preview.Width);
            int bmpH = Math.Max(10, pb_preview.Height);

            Bitmap preview = new Bitmap(bmpW, bmpH);
            using (Graphics g = Graphics.FromImage(preview))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.White);

                float offXpx = (float)(options.OffsetXMm * _previewMag);
                float offYpx = (float)(options.OffsetYMm * _previewMag);

                using (Pen marginPen = new Pen(Color.FromArgb(60, 220, 40, 40), 1.5f))
                {
                    g.DrawLine(marginPen, 0, offYpx, bmpW, offYpx);
                    g.DrawLine(marginPen, offXpx, 0, offXpx, bmpH);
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
                                (float)(a.X * _previewMag),
                                (float)(a.Y * _previewMag),
                                (float)(b.X * _previewMag),
                                (float)(b.Y * _previewMag));
                        }
                    }
                }
            }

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
            render_stuff(false);
            if (string.IsNullOrEmpty(_lastGeneratedGCode))
                return;

            double pageW = ParseDouble(bedwidth.Text, _machineProfile.DefaultPageWidthMm);
            double pageH = ParseDouble(beddepth.Text, _machineProfile.DefaultPageHeightMm);

            using GCodeSimulatorForm simForm = new GCodeSimulatorForm(_lastGeneratedGCode, _machineProfile, pageW, pageH);
            simForm.ShowDialog(this);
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

                _suppressProfileSync = true;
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
                    _suppressProfileSync = false;
                }

                render_stuff(false);
            }
        }

        private void AxisMapping_CheckedChanged(object sender, EventArgs e)
        {
            if (!_suppressProfileSync)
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
        }

        private void fontscale_value_DoubleClick(object sender, EventArgs e)
        {
            fontscale_value.Text = "0.2";
            trackBar1.Value = 20;
            update_font_size();
        }

        private void Form1_FormClosing(object sender, FormClosingEventArgs e)
        {
            SaveSettings();
        }

        private void bedwidth_TextChanged(object sender, EventArgs e)
        {
            update_bed_size();
        }

        private void beddepth_TextChanged(object sender, EventArgs e)
        {
            update_bed_size();
        }

        private void FontComboBox_SelectedIndexChanged(object sender, EventArgs e)
        {
            load_font(FontComboBox.Text);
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

            LoadSettingsToUi();
            LoadFonts(toolStripButton2.Checked);
            load_font(_appSettings.DefaultFont);
            update_font_size();
            render_stuff(false);
        }

        private void preview_mag1_Click(object sender, EventArgs e) => update_bed_size();
        private void preview_mag2_Click(object sender, EventArgs e) => update_bed_size();
        private void preview_mag4_Click(object sender, EventArgs e) => update_bed_size();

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
