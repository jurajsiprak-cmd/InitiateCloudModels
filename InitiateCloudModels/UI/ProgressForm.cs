using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace InitiateCloudModels.UI
{
    public class ProgressForm : Form
    {
        private static readonly Color BgDark = Color.FromArgb(30, 30, 30);
        private static readonly Color BgContent = Color.FromArgb(42, 42, 42);
        private static readonly Color BgHeader = Color.FromArgb(28, 28, 28);
        private static readonly Color TextWhite = Color.FromArgb(240, 240, 240);
        private static readonly Color TextGray = Color.FromArgb(160, 160, 160);
        private static readonly Color TextDimGray = Color.FromArgb(120, 120, 120);
        private static readonly Color VertivGreen = Color.FromArgb(0, 180, 80);
        private static readonly Color BorderColor = Color.FromArgb(65, 65, 65);

        private Label _lblCurrentFile;
        private Label _lblProgress;
        private ProgressBar _progressBar;
        private Panel _headerPanel;

        public ProgressForm(int totalFiles)
        {
            this.Text = "Processing Models";
            this.Size = new Size(520, 220);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.MinimizeBox = true;
            this.ControlBox = true;
            this.BackColor = BgContent;
            this.ForeColor = TextWhite;
            this.Font = new Font("Segoe UI", 9.5f);
            this.TopMost = false;

            // Header
            _headerPanel = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(520, 54),
                BackColor = BgHeader
            };

            Image vertivLogo = null;
            try
            {
                var assembly = System.Reflection.Assembly.GetExecutingAssembly();
                var stream = assembly.GetManifestResourceStream(
                    "InitiateCloudModels.Resources.vertiv_logo.png");
                if (stream != null)
                    vertivLogo = Image.FromStream(stream);
            }
            catch { }

            _headerPanel.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                if (vertivLogo != null)
                {
                    float logoAspect = (float)vertivLogo.Width / vertivLogo.Height;
                    int logoHeight = 22;
                    int logoWidth = (int)(logoHeight * logoAspect);
                    g.DrawImage(vertivLogo, 16, 16, logoWidth, logoHeight);
                }

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 200, 10, 200, 44);

                using (var font = new Font("Segoe UI Semibold", 11f))
                using (var brush = new SolidBrush(TextWhite))
                    g.DrawString("PROCESSING MODELS", font, brush, 214, 15);

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 0, 53, 520, 53);
            };

            _lblProgress = new Label
            {
                Text = $"Preparing... (0 of {totalFiles})",
                Location = new Point(20, 66),
                Size = new Size(470, 22),
                ForeColor = TextWhite,
                Font = new Font("Segoe UI Semibold", 9.5f)
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(20, 94),
                Size = new Size(470, 22),
                Minimum = 0,
                Maximum = totalFiles,
                Value = 0,
                Style = ProgressBarStyle.Continuous
            };

            _lblCurrentFile = new Label
            {
                Text = "",
                Location = new Point(20, 124),
                Size = new Size(470, 40),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 8.5f),
                AutoEllipsis = true
            };

            this.Controls.AddRange(new Control[]
            {
                _headerPanel, _lblProgress, _progressBar, _lblCurrentFile
            });
        }

        public void UpdateProgress(int current, int total, string fileName)
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(() => UpdateProgress(current, total, fileName)));
                return;
            }

            _lblProgress.Text = $"Processing {current} of {total} files...";
            _lblCurrentFile.Text = fileName;
            _progressBar.Value = Math.Min(current, _progressBar.Maximum);
            this.Refresh();
            Application.DoEvents();
        }
    }
}
