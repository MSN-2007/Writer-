using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using _3DWriter.Core;

namespace _3DWriter
{
    public class GCodeSimulatorForm : Form
    {
        private string _gcodeText;
        private readonly MachineProfile _profile;
        private readonly double _pageWidthMm;
        private readonly double _pageHeightMm;

        private GCodeSimulationResult _simResult = null!;
        private Panel _canvas = null!;
        private TextBox _tbStats = null!;
        private TextBox _tbGcodePreview = null!;
        private TrackBar _scrubber = null!;
        private Label _lblStep = null!;
        private CheckBox _chkShowTravel = null!;
        private Button _btnPlayPause = null!;
        private Button _btnReset = null!;
        private Label _lblBanner = null!;
        private readonly System.Windows.Forms.Timer _playTimer = new System.Windows.Forms.Timer { Interval = 25 };

        public GCodeSimulatorForm(string gcodeText, MachineProfile profile, double pageWidthMm, double pageHeightMm)
        {
            _gcodeText = gcodeText ?? string.Empty;
            _profile = profile;
            _pageWidthMm = pageWidthMm;
            _pageHeightMm = pageHeightMm;

            _playTimer.Tick += PlayTimer_Tick;
            InitializeUi();
            RunSimulation();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _playTimer.Stop();
                _playTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void InitializeUi()
        {
            Text = "G-Code Simulator (Parsed from .gcode text)";
            StartPosition = FormStartPosition.CenterParent;
            MinimumSize = new Size(960, 620);
            ClientSize = new Size(1080, 680);

            var topBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 42,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(8, 6, 8, 4)
            };

            var btnOpen = new Button
            {
                Size = new Size(125, 28),
                Margin = new Padding(0, 0, 10, 0),
                Text = "Load .gcode File..."
            };
            btnOpen.Click += BtnOpen_Click;

            _btnPlayPause = new Button
            {
                Size = new Size(76, 28),
                Margin = new Padding(0, 0, 6, 0),
                Text = "Play"
            };
            _btnPlayPause.Click += BtnPlayPause_Click;

            _btnReset = new Button
            {
                Size = new Size(64, 28),
                Margin = new Padding(0, 0, 12, 0),
                Text = "Reset"
            };
            _btnReset.Click += BtnReset_Click;

            _chkShowTravel = new CheckBox
            {
                AutoSize = true,
                Checked = true,
                Margin = new Padding(0, 6, 14, 0),
                Text = "Show pen-up travel"
            };
            _chkShowTravel.CheckedChanged += (_, _) => _canvas.Invalidate();

            _lblBanner = new Label
            {
                AutoSize = true,
                Margin = new Padding(0, 6, 0, 0),
                ForeColor = Color.DarkRed,
                Text = "Simulated from .gcode text. Hardware behavior is NOT verified."
            };

            topBar.Controls.Add(btnOpen);
            topBar.Controls.Add(_btnPlayPause);
            topBar.Controls.Add(_btnReset);
            topBar.Controls.Add(_chkShowTravel);
            topBar.Controls.Add(_lblBanner);

            var rightPanel = new Panel
            {
                Dock = DockStyle.Right,
                Width = 330,
                Padding = new Padding(8)
            };

            var lblStats = new Label
            {
                Dock = DockStyle.Top,
                Height = 20,
                Font = new Font(Font, FontStyle.Bold),
                Text = "Simulation Metrics"
            };

            _tbStats = new TextBox
            {
                Dock = DockStyle.Top,
                Height = 220,
                Multiline = true,
                ReadOnly = true,
                BackColor = Color.White,
                Font = new Font("Consolas", 9f),
                ScrollBars = ScrollBars.Vertical
            };

            var lblGcode = new Label
            {
                Dock = DockStyle.Top,
                Height = 22,
                Padding = new Padding(0, 4, 0, 0),
                Font = new Font(Font, FontStyle.Bold),
                Text = "Generated G-Code"
            };

            _tbGcodePreview = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                BackColor = Color.White,
                Font = new Font("Consolas", 8.5f),
                ScrollBars = ScrollBars.Both,
                WordWrap = false
            };

            rightPanel.Controls.Add(_tbGcodePreview);
            rightPanel.Controls.Add(lblGcode);
            rightPanel.Controls.Add(_tbStats);
            rightPanel.Controls.Add(lblStats);

            var bottomBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 46,
                Padding = new Padding(8, 4, 8, 4)
            };

            _lblStep = new Label
            {
                Location = new Point(10, 14),
                Size = new Size(165, 20),
                Text = "Moves: 0 / 0"
            };

            _scrubber = new TrackBar
            {
                Location = new Point(180, 4),
                Width = 520,
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                TickStyle = TickStyle.None,
                Minimum = 0,
                Maximum = 0
            };
            _scrubber.Scroll += (_, _) =>
            {
                StopPlayback();
                UpdateStepLabel();
                _canvas.Invalidate();
            };

            bottomBar.Controls.Add(_lblStep);
            bottomBar.Controls.Add(_scrubber);

            _canvas = new DoubleBufferedPanel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _canvas.Paint += Canvas_Paint;
            _canvas.Resize += (_, _) => _canvas.Invalidate();

            Controls.Add(_canvas);
            Controls.Add(bottomBar);
            Controls.Add(rightPanel);
            Controls.Add(topBar);
        }

        private void BtnOpen_Click(object? sender, EventArgs e)
        {
            StopPlayback();
            using var ofd = new OpenFileDialog
            {
                Filter = "G-code files (*.gcode;*.nc;*.gc)|*.gcode;*.nc;*.gc|All files (*.*)|*.*"
            };
            if (ofd.ShowDialog(this) == DialogResult.OK)
            {
                _gcodeText = File.ReadAllText(ofd.FileName);
                RunSimulation();
            }
        }

        private void BtnPlayPause_Click(object? sender, EventArgs e)
        {
            if (_simResult.Segments.Count == 0)
                return;

            if (_playTimer.Enabled)
            {
                StopPlayback();
                return;
            }

            if (_scrubber.Value >= _scrubber.Maximum)
            {
                _scrubber.Value = 0;
            }

            _btnPlayPause.Text = "Pause";
            _playTimer.Start();
        }

        private void BtnReset_Click(object? sender, EventArgs e)
        {
            StopPlayback();
            _scrubber.Value = 0;
            UpdateStepLabel();
            _canvas.Invalidate();
        }

        private void PlayTimer_Tick(object? sender, EventArgs e)
        {
            int step = Math.Max(1, _simResult.Segments.Count / 180);
            int next = Math.Min(_scrubber.Maximum, _scrubber.Value + step);
            _scrubber.Value = next;
            UpdateStepLabel();
            _canvas.Invalidate();

            if (next >= _scrubber.Maximum)
            {
                StopPlayback();
            }
        }

        private void StopPlayback()
        {
            _playTimer.Stop();
            _btnPlayPause.Text = "Play";
        }

        private void RunSimulation()
        {
            StopPlayback();
            _simResult = GCodeSimulator.Simulate(
                _gcodeText,
                _profile.PenUpCommand,
                _profile.PenDownCommand,
                _profile.DefaultTravelSpeedMmPerSec * 60.0,
                _profile.DefaultDrawSpeedMmPerSec * 60.0);

            _scrubber.Minimum = 0;
            _scrubber.Maximum = _simResult.Segments.Count;
            _scrubber.Value = _simResult.Segments.Count;
            UpdateStepLabel();

            bool isDryRunGCode = _simResult.Segments.Count > 0 && _simResult.PenDownCount == 0;
            _lblBanner.Text = isDryRunGCode
                ? "DRY RUN G-code (pen never lowers). Uncheck 'Dry run' on main window for ink strokes."
                : "Simulated from .gcode text. Hardware behavior is NOT verified.";

            TimeSpan est = TimeSpan.FromSeconds(_simResult.EstimatedTimeSeconds);
            string warningsText = _simResult.Warnings.Count > 0
                ? "\r\nWarnings:\r\n- " + string.Join("\r\n- ", _simResult.Warnings)
                : "\r\nWarnings: None";

            _tbStats.Text =
                (isDryRunGCode ? "MODE: DRY RUN (pen always up)\r\n" : string.Empty) +
                $"Total path length : {_simResult.TotalPathLengthMm.ToString("0.0", CultureInfo.InvariantCulture)} mm\r\n" +
                $"Pen-down length   : {_simResult.PenDownLengthMm.ToString("0.0", CultureInfo.InvariantCulture)} mm\r\n" +
                $"Pen-up travel     : {_simResult.PenUpLengthMm.ToString("0.0", CultureInfo.InvariantCulture)} mm\r\n" +
                $"Pen lift count    : {_simResult.PenLiftCount}\r\n" +
                $"Pen down count    : {_simResult.PenDownCount}\r\n" +
                $"Page pauses (M0/M1)  : {_simResult.PagePauseCount}\r\n" +
                $"Estimated time    : {(int)est.TotalMinutes:D2}:{est.Seconds:D2} ({_simResult.EstimatedTimeSeconds.ToString("0.0", CultureInfo.InvariantCulture)} s)\r\n" +
                $"Move segments     : {_simResult.Segments.Count}\r\n" +
                $"X range (G-code)  : {_simResult.MinX.ToString("0.##", CultureInfo.InvariantCulture)} .. {_simResult.MaxX.ToString("0.##", CultureInfo.InvariantCulture)} mm\r\n" +
                $"Y range (G-code)  : {_simResult.MinY.ToString("0.##", CultureInfo.InvariantCulture)} .. {_simResult.MaxY.ToString("0.##", CultureInfo.InvariantCulture)} mm\r\n" +
                $"Program end (M2)  : {(_simResult.EndedWithProgramEnd ? "Yes" : "No")}" +
                warningsText;

            _tbGcodePreview.Text = _gcodeText;
            _canvas.Invalidate();
        }

        private void UpdateStepLabel()
        {
            _lblStep.Text = $"Moves: {_scrubber.Value} / {_simResult.Segments.Count}";
        }

        private void Canvas_Paint(object? sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Color.White);

            // Determine bounding box in G-code coordinates, including mapped page corners
            PlotPoint p00 = GCodeGenerator.MapToMachine(new PlotPoint(0, 0), _profile);
            PlotPoint p11 = GCodeGenerator.MapToMachine(new PlotPoint(_pageWidthMm, _pageHeightMm), _profile);

            double minX = Math.Min(_simResult.MinX, Math.Min(p00.X, p11.X));
            double maxX = Math.Max(_simResult.MaxX, Math.Max(p00.X, p11.X));
            double minY = Math.Min(_simResult.MinY, Math.Min(p00.Y, p11.Y));
            double maxY = Math.Max(_simResult.MaxY, Math.Max(p00.Y, p11.Y));

            double spanX = Math.Max(10.0, maxX - minX);
            double spanY = Math.Max(10.0, maxY - minY);

            const float pad = 24f;
            float availW = Math.Max(10f, _canvas.ClientSize.Width - 2 * pad);
            float availH = Math.Max(10f, _canvas.ClientSize.Height - 2 * pad);
            float scale = (float)Math.Min(availW / spanX, availH / spanY);

            float offsetLeft = pad + (availW - (float)spanX * scale) / 2f;
            float offsetTop = pad + (availH - (float)spanY * scale) / 2f;

            PointF ToScreen(double gx, double gy)
            {
                return new PointF(
                    offsetLeft + (float)(gx - minX) * scale,
                    offsetTop + (float)(gy - minY) * scale);
            }

            // Draw page outline mapped into G-code space
            PointF pgTopLeft = ToScreen(Math.Min(p00.X, p11.X), Math.Min(p00.Y, p11.Y));
            SizeF pgSize = new SizeF((float)Math.Abs(p11.X - p00.X) * scale, (float)Math.Abs(p11.Y - p00.Y) * scale);
            using (var pagePen = new Pen(Color.LightSteelBlue, 1.5f))
            {
                g.DrawRectangle(pagePen, pgTopLeft.X, pgTopLeft.Y, pgSize.Width, pgSize.Height);
            }

            // Draw origin (0,0) crosshair
            PointF origin = ToScreen(0, 0);
            using (var originPen = new Pen(Color.Crimson, 1.2f))
            {
                g.DrawLine(originPen, origin.X - 6, origin.Y, origin.X + 6, origin.Y);
                g.DrawLine(originPen, origin.X, origin.Y - 6, origin.X, origin.Y + 6);
            }

            int limit = Math.Min(_scrubber.Value, _simResult.Segments.Count);
            using var travelPen = new Pen(Color.FromArgb(145, 130, 140, 160), 1f) { DashStyle = DashStyle.Dot };
            using var inkPen = new Pen(Color.FromArgb(18, 45, 130), 1.6f);

            PointF? currentTip = null;
            for (int i = 0; i < limit; i++)
            {
                GCodeSegment seg = _simResult.Segments[i];
                PointF a = ToScreen(seg.X1, seg.Y1);
                PointF b = ToScreen(seg.X2, seg.Y2);
                currentTip = b;

                if (seg.IsPenDown)
                {
                    g.DrawLine(inkPen, a, b);
                }
                else if (_chkShowTravel.Checked)
                {
                    g.DrawLine(travelPen, a, b);
                }
            }

            if (currentTip.HasValue)
            {
                g.FillEllipse(Brushes.Crimson, currentTip.Value.X - 3.5f, currentTip.Value.Y - 3.5f, 7f, 7f);
            }
        }

        private sealed class DoubleBufferedPanel : Panel
        {
            public DoubleBufferedPanel()
            {
                DoubleBuffered = true;
            }
        }
    }
}
