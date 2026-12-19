using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using _3DWriter.Core;

namespace _3DWriter
{
    public class MachineProfileForm : Form
    {
        private readonly MachineProfile _workingCopy;

        private TextBox _tbProfileName = null!;
        private TextBox _tbMaxWidth = null!;
        private TextBox _tbMaxDepth = null!;
        private TextBox _tbPageWidth = null!;
        private TextBox _tbPageHeight = null!;
        private TextBox _tbPenUp = null!;
        private TextBox _tbPenDown = null!;
        private TextBox _tbPenWait = null!;
        private TextBox _tbPauseCmd = null!;
        private TextBox _tbPageBreakCmd = null!;
        private TextBox _tbUgsPath = null!;
        private CheckBox _chkInvertX = null!;
        private CheckBox _chkInvertY = null!;
        private CheckBox _chkSwapXY = null!;
        private CheckBox _chkAllowNegTravel = null!;
        private TextBox _tbTravelSpeed = null!;
        private TextBox _tbDrawSpeed = null!;
        private TextBox _tbCollinearTol = null!;

        public MachineProfile ResultProfile => _workingCopy;

        public MachineProfileForm(MachineProfile currentProfile)
        {
            _workingCopy = currentProfile.Clone();
            InitializeUi();
            LoadFromProfile(_workingCopy);
        }

        private void InitializeUi()
        {
            Text = "Machine Profile (GRBL Pen Plotter)";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(490, 620);

            var banner = new Label
            {
                Location = new Point(14, 12),
                Size = new Size(462, 36),
                BackColor = Color.FromArgb(255, 244, 214),
                BorderStyle = BorderStyle.FixedSingle,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(6, 0, 6, 0),
                Text = "Defaults are unverified placeholders. Test Pen Up/Down and axis directions with a Dry run before putting pen to paper."
            };
            Controls.Add(banner);

            int y = 60;
            int rowH = 28;

            _tbProfileName = AddRow("Profile Name", ref y, rowH, 260, "");
            _tbMaxWidth = AddRow("Max Machine Width (X)", ref y, rowH, 80, "mm (default 240)");
            _tbMaxDepth = AddRow("Max Machine Depth (Y)", ref y, rowH, 80, "mm (default 300)");
            _tbPageWidth = AddRow("Default Page Width", ref y, rowH, 80, "mm (A4 = 210)");
            _tbPageHeight = AddRow("Default Page Height", ref y, rowH, 80, "mm (A4 = 297)");
            _tbPenUp = AddRow("Pen Up Command", ref y, rowH, 130, "placeholder (e.g. M3 S300 or M5)");
            _tbPenDown = AddRow("Pen Down Command", ref y, rowH, 130, "placeholder (e.g. M3 S650)");
            _tbPenWait = AddRow("Pen Move Wait (G4 P)", ref y, rowH, 80, "seconds (default 0.3)");
            _tbPauseCmd = AddRow("UGS Pause Command", ref y, rowH, 130, "default M0 (or G4 P5)");
            _tbPageBreakCmd = AddRow("UGS Page Break Cmd", ref y, rowH, 130, "default M0 (paper swap)");
            _tbUgsPath = AddRow("UGS Executable Path", ref y, rowH, 260, "optional");
            _tbTravelSpeed = AddRow("Default Travel Speed", ref y, rowH, 80, "mm/sec");
            _tbDrawSpeed = AddRow("Default Draw Speed", ref y, rowH, 80, "mm/sec");
            _tbCollinearTol = AddRow("Collinear Merge Tol", ref y, rowH, 80, "mm (default 0.05)");

            var lblAxis = new Label
            {
                Location = new Point(16, y + 4),
                Size = new Size(145, 20),
                Text = "Axis Mapping"
            };
            Controls.Add(lblAxis);

            _chkInvertX = new CheckBox { Location = new Point(170, y + 2), AutoSize = true, Text = "Invert X" };
            _chkInvertY = new CheckBox { Location = new Point(250, y + 2), AutoSize = true, Text = "Invert Y" };
            _chkSwapXY = new CheckBox { Location = new Point(330, y + 2), AutoSize = true, Text = "Swap X/Y" };
            Controls.Add(_chkInvertX);
            Controls.Add(_chkInvertY);
            Controls.Add(_chkSwapXY);

            y += 26;
            _chkAllowNegTravel = new CheckBox
            {
                Location = new Point(170, y),
                AutoSize = true,
                Text = "Allow negative travel (required for Invert X/Y)"
            };
            Controls.Add(_chkAllowNegTravel);

            y += 32;
            var lblHint = new Label
            {
                Location = new Point(16, y),
                Size = new Size(458, 34),
                ForeColor = Color.DimGray,
                Text = "Origin G92 X0 Y0 is set at the paper's top-left corner. Writing flows top-left to bottom-right. Saved to machine_profile.json next to the executable."
            };
            Controls.Add(lblHint);

            y += 42;
            var btnDefaults = new Button
            {
                Location = new Point(16, y),
                Size = new Size(155, 30),
                Text = "Reset Placeholder Defaults"
            };
            btnDefaults.Click += (_, _) => LoadFromProfile(new MachineProfile());

            var btnSave = new Button
            {
                Location = new Point(304, y),
                Size = new Size(82, 30),
                Text = "Save"
            };
            btnSave.Click += BtnSave_Click;

            var btnCancel = new Button
            {
                Location = new Point(394, y),
                Size = new Size(82, 30),
                Text = "Cancel",
                DialogResult = DialogResult.Cancel
            };

            Controls.Add(btnDefaults);
            Controls.Add(btnSave);
            Controls.Add(btnCancel);
            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        private TextBox AddRow(string labelText, ref int y, int rowH, int boxWidth, string unitHint)
        {
            var lbl = new Label
            {
                Location = new Point(16, y + 3),
                Size = new Size(150, 20),
                Text = labelText
            };
            var tb = new TextBox
            {
                Location = new Point(170, y),
                Size = new Size(boxWidth, 22)
            };
            Controls.Add(lbl);
            Controls.Add(tb);

            if (!string.IsNullOrEmpty(unitHint))
            {
                var hint = new Label
                {
                    Location = new Point(170 + boxWidth + 8, y + 3),
                    AutoSize = true,
                    ForeColor = Color.DimGray,
                    Text = unitHint
                };
                Controls.Add(hint);
            }

            y += rowH;
            return tb;
        }

        private void LoadFromProfile(MachineProfile p)
        {
            _tbProfileName.Text = p.ProfileName;
            _tbMaxWidth.Text = p.MaxMachineWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
            _tbMaxDepth.Text = p.MaxMachineDepthMm.ToString("0.###", CultureInfo.InvariantCulture);
            _tbPageWidth.Text = p.DefaultPageWidthMm.ToString("0.###", CultureInfo.InvariantCulture);
            _tbPageHeight.Text = p.DefaultPageHeightMm.ToString("0.###", CultureInfo.InvariantCulture);
            _tbPenUp.Text = p.PenUpCommand;
            _tbPenDown.Text = p.PenDownCommand;
            _tbPenWait.Text = p.PenMoveWaitSeconds.ToString("0.###", CultureInfo.InvariantCulture);
            _tbPauseCmd.Text = p.PauseCommand;
            _tbPageBreakCmd.Text = p.PageBreakCommand;
            _tbUgsPath.Text = p.UgsExecutablePath;
            _tbTravelSpeed.Text = p.DefaultTravelSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
            _tbDrawSpeed.Text = p.DefaultDrawSpeedMmPerSec.ToString("0.###", CultureInfo.InvariantCulture);
            _tbCollinearTol.Text = p.CollinearToleranceMm.ToString("0.###", CultureInfo.InvariantCulture);
            _chkInvertX.Checked = p.InvertX;
            _chkInvertY.Checked = p.InvertY;
            _chkSwapXY.Checked = p.SwapXY;
            _chkAllowNegTravel.Checked = p.AllowNegativeTravel;
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            if (!TryParsePositive(_tbMaxWidth.Text, "Max Machine Width", out double maxW) ||
                !TryParsePositive(_tbMaxDepth.Text, "Max Machine Depth", out double maxD) ||
                !TryParsePositive(_tbPageWidth.Text, "Default Page Width", out double pageW) ||
                !TryParsePositive(_tbPageHeight.Text, "Default Page Height", out double pageH) ||
                !TryParseNonNegative(_tbPenWait.Text, "Pen Move Wait", out double penWait) ||
                !TryParsePositive(_tbTravelSpeed.Text, "Default Travel Speed", out double travelSpeed) ||
                !TryParsePositive(_tbDrawSpeed.Text, "Default Draw Speed", out double drawSpeed) ||
                !TryParseNonNegative(_tbCollinearTol.Text, "Collinear Merge Tolerance", out double tol))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(_tbPenUp.Text) || string.IsNullOrWhiteSpace(_tbPenDown.Text))
            {
                MessageBox.Show("Pen Up and Pen Down commands cannot be empty.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            _workingCopy.ProfileName = _tbProfileName.Text.Trim();
            _workingCopy.MaxMachineWidthMm = maxW;
            _workingCopy.MaxMachineDepthMm = maxD;
            _workingCopy.DefaultPageWidthMm = pageW;
            _workingCopy.DefaultPageHeightMm = pageH;
            _workingCopy.PenUpCommand = _tbPenUp.Text.Trim();
            _workingCopy.PenDownCommand = _tbPenDown.Text.Trim();
            _workingCopy.PenMoveWaitSeconds = penWait;
            _workingCopy.PauseCommand = string.IsNullOrWhiteSpace(_tbPauseCmd.Text) ? "M0" : _tbPauseCmd.Text.Trim();
            _workingCopy.PageBreakCommand = string.IsNullOrWhiteSpace(_tbPageBreakCmd.Text) ? "M0" : _tbPageBreakCmd.Text.Trim();
            _workingCopy.UgsExecutablePath = (_tbUgsPath.Text ?? string.Empty).Trim();
            _workingCopy.DefaultTravelSpeedMmPerSec = travelSpeed;
            _workingCopy.DefaultDrawSpeedMmPerSec = drawSpeed;
            _workingCopy.CollinearToleranceMm = tol;
            _workingCopy.InvertX = _chkInvertX.Checked;
            _workingCopy.InvertY = _chkInvertY.Checked;
            _workingCopy.SwapXY = _chkSwapXY.Checked;
            _workingCopy.AllowNegativeTravel = _chkAllowNegTravel.Checked;
            _workingCopy.Normalize();

            DialogResult = DialogResult.OK;
            Close();
        }

        private static bool TryParsePositive(string text, string field, out double value)
        {
            if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value <= 0)
            {
                MessageBox.Show($"{field} must be a positive number.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }

        private static bool TryParseNonNegative(string text, string field, out double value)
        {
            if (!double.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out value) || value < 0)
            {
                MessageBox.Show($"{field} must be 0 or greater.", "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
            return true;
        }
    }
}
