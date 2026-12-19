using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using _3DWriter.Core;

namespace _3DWriter
{
    public sealed class FontGalleryForm : Form
    {
        private static readonly string[] SimpleFontNames = { "cursive", "futural", "scripts", "timesi", "timesr" };

        private readonly string _fontsDir;
        private readonly bool _darkTheme;
        private readonly TextBox _sampleBox;
        private readonly List<FontSampleCanvas> _canvases = new List<FontSampleCanvas>();

        public string? SelectedFontName { get; private set; }

        public FontGalleryForm(string fontsDir, string? currentFont, bool darkTheme)
        {
            _fontsDir = fontsDir;
            _darkTheme = darkTheme;
            SelectedFontName = currentFont;

            Text = "Font Gallery — Handwriting Styles";
            Width = 920;
            Height = 680;
            MinimumSize = new Size(680, 460);
            StartPosition = FormStartPosition.CenterParent;

            Color bg = darkTheme ? Color.FromArgb(30, 30, 30) : SystemColors.Control;
            Color cardBg = darkTheme ? Color.FromArgb(40, 40, 42) : Color.FromArgb(242, 242, 242);
            Color currentBg = darkTheme ? Color.FromArgb(52, 72, 98) : Color.FromArgb(224, 236, 250);
            Color fg = darkTheme ? Color.FromArgb(234, 234, 234) : SystemColors.ControlText;
            Color inputBg = darkTheme ? Color.FromArgb(45, 45, 48) : SystemColors.Window;

            BackColor = bg;
            ForeColor = fg;

            var topPanel = new Panel
            {
                Dock = DockStyle.Top,
                Height = 42,
                Padding = new Padding(10, 8, 10, 6),
                BackColor = bg
            };

            var sampleLbl = new Label
            {
                Text = "Sample text:",
                AutoSize = true,
                Location = new Point(10, 12),
                ForeColor = fg
            };
            _sampleBox = new TextBox
            {
                Text = "The quick brown fox jumps over the lazy dog",
                Location = new Point(92, 9),
                Width = 420,
                BackColor = inputBg,
                ForeColor = fg
            };
            var hintLbl = new Label
            {
                Text = "(Click any style to apply it)",
                AutoSize = true,
                Location = new Point(522, 12),
                ForeColor = darkTheme ? Color.Silver : Color.DimGray
            };

            _sampleBox.TextChanged += (_, _) =>
            {
                string txt = _sampleBox.Text ?? string.Empty;
                foreach (FontSampleCanvas canvas in _canvases)
                    canvas.SampleText = txt;
            };

            topPanel.Controls.Add(sampleLbl);
            topPanel.Controls.Add(_sampleBox);
            topPanel.Controls.Add(hintLbl);

            var scrollPanel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(10, 4, 10, 10),
                BackColor = bg
            };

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
                    scrollPanel.Controls.Add(MakeHeader("Simple fonts", fg));
                    foreach (string name in simple)
                        scrollPanel.Controls.Add(MakeRow(name, string.Equals(name, currentFont, StringComparison.OrdinalIgnoreCase), cardBg, currentBg, fg));
                }

                if (complex.Count > 0)
                {
                    scrollPanel.Controls.Add(MakeHeader("Complex fonts", fg));
                    foreach (string name in complex)
                        scrollPanel.Controls.Add(MakeRow(name, string.Equals(name, currentFont, StringComparison.OrdinalIgnoreCase), cardBg, currentBg, fg));
                }
            }

            scrollPanel.SizeChanged += (_, _) =>
            {
                int targetWidth = Math.Max(400, scrollPanel.ClientSize.Width - 26);
                foreach (Control c in scrollPanel.Controls)
                {
                    c.Width = targetWidth;
                }
            };

            var bottomPanel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                Padding = new Padding(10, 6, 12, 8),
                BackColor = bg
            };
            var closeBtn = new Button
            {
                Text = "Close",
                Width = 90,
                Height = 28,
                Dock = DockStyle.Right,
                FlatStyle = darkTheme ? FlatStyle.Flat : FlatStyle.Standard,
                BackColor = darkTheme ? Color.FromArgb(55, 55, 58) : SystemColors.Control,
                ForeColor = fg
            };
            closeBtn.Click += (_, _) =>
            {
                SelectedFontName = null;
                DialogResult = DialogResult.Cancel;
                Close();
            };
            bottomPanel.Controls.Add(closeBtn);
            CancelButton = closeBtn;

            Controls.Add(scrollPanel);
            Controls.Add(topPanel);
            Controls.Add(bottomPanel);
        }

        private static Label MakeHeader(string text, Color fg)
        {
            return new Label
            {
                Text = text,
                Font = new Font(SystemFonts.DefaultFont.FontFamily, 11f, FontStyle.Bold),
                ForeColor = fg,
                Height = 28,
                Width = 840,
                TextAlign = ContentAlignment.BottomLeft,
                Margin = new Padding(0, 8, 0, 4)
            };
        }

        private Panel MakeRow(string fontName, bool isCurrent, Color cardBg, Color currentBg, Color fg)
        {
            HersheyFont? font = null;
            try
            {
                font = HersheyFont.LoadByName(_fontsDir, fontName);
            }
            catch
            {
                // Ignore malformed font files
            }

            var row = new Panel
            {
                Height = 44,
                Width = 840,
                BackColor = isCurrent ? currentBg : cardBg,
                Padding = new Padding(4),
                Margin = new Padding(0, 2, 0, 2),
                Cursor = Cursors.Hand
            };

            var nameLbl = new Label
            {
                Text = fontName,
                Dock = DockStyle.Left,
                Width = 105,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = fg,
                Font = isCurrent
                    ? new Font(SystemFonts.DefaultFont, FontStyle.Bold)
                    : SystemFonts.DefaultFont,
                Cursor = Cursors.Hand
            };

            var canvas = new FontSampleCanvas(font, _sampleBox.Text ?? string.Empty)
            {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };
            _canvases.Add(canvas);

            void SelectFont(object? sender, EventArgs e)
            {
                SelectedFontName = fontName;
                DialogResult = DialogResult.OK;
                Close();
            }

            row.Click += SelectFont;
            nameLbl.Click += SelectFont;
            canvas.Click += SelectFont;

            row.Controls.Add(canvas);
            row.Controls.Add(nameLbl);
            return row;
        }

        private sealed class FontSampleCanvas : Control
        {
            private readonly HersheyFont? _font;
            private string _sampleText;

            public string SampleText
            {
                get => _sampleText;
                set
                {
                    _sampleText = value;
                    Invalidate();
                }
            }

            public FontSampleCanvas(HersheyFont? font, string sampleText)
            {
                _font = font;
                _sampleText = sampleText;
                DoubleBuffered = true;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.Clear(Color.White);
                using (var borderPen = new Pen(Color.FromArgb(205, 205, 205), 1f))
                {
                    e.Graphics.DrawRectangle(borderPen, 0, 0, Math.Max(0, Width - 1), Math.Max(0, Height - 1));
                }

                if (_font == null || string.IsNullOrEmpty(_sampleText))
                    return;

                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                double scale = Math.Max(0.2, (Height - 10.0) / Math.Max(1.0, _font.Height));
                double cursorX = 6.0;
                double topY = 5.0;

                using var strokePen = new Pen(Color.FromArgb(45, 45, 45), 1.1f);
                string effectiveSample = _sampleText == HersheyFont.DefaultPreviewSentence
                    ? _font.GetPreviewSentence(_sampleText)
                    : _sampleText;
                foreach (char ch in effectiveSample)
                {
                    if (cursorX > Width)
                        break;

                    if (!_font.TryGetGlyph(ch, out HersheyGlyph glyph))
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
                            e.Graphics.DrawLines(strokePen, pts);
                        }
                    }

                    cursorX += glyph.RealWidth * scale;
                }
            }
        }
    }
}
