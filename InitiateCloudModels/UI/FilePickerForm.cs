using TextBox = System.Windows.Forms.TextBox;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace InitiateCloudModels.UI
{
    public class FilePickerForm : Form
    {
        // Dark theme colors
        private static readonly Color BgDark = Color.FromArgb(30, 30, 30);
        private static readonly Color BgContent = Color.FromArgb(42, 42, 42);
        private static readonly Color BgCard = Color.FromArgb(52, 52, 52);
        private static readonly Color BgHeader = Color.FromArgb(28, 28, 28);
        private static readonly Color BgInput = Color.FromArgb(35, 35, 35);
        private static readonly Color TextWhite = Color.FromArgb(240, 240, 240);
        private static readonly Color TextGray = Color.FromArgb(160, 160, 160);
        private static readonly Color TextDimGray = Color.FromArgb(120, 120, 120);
        private static readonly Color VertivGreen = Color.FromArgb(0, 180, 80);
        private static readonly Color VertivGreenHover = Color.FromArgb(0, 200, 90);
        private static readonly Color VertivWarning = Color.FromArgb(220, 160, 50);
        private static readonly Color VertivSuccess = Color.FromArgb(0, 180, 80);
        private static readonly Color BorderColor = Color.FromArgb(65, 65, 65);

        private ListBox _fileListBox;
        private TextBox _txtAccountId;
        private Label _lblDetected;
        private Label _lblStatus;
        private Button _btnOk;
        private Button _btnCancel;
        private CheckBox _chkShowManual;
        private Panel _pnlManual;
        private TextBox _txtProjectId;
        private TextBox _txtFolderId;
        private Panel _headerPanel;
        private CheckBox _chkReloadLinks;
        private Services.ApsService _apsService;

        private Guid _detectedAccountId;
        private string _detectedFolderId;
        private string _detectedHubId;
        private string _detectedDmProjectId;

        public List<string> SelectedFiles { get; private set; } = new List<string>();
        public Guid AccountId { get; private set; }
        public Guid ProjectId { get; private set; }
        public string FolderId { get; private set; }
        public bool ReloadLinks { get; private set; }
        public string HubId { get; private set; }
        public string DmProjectId { get; private set; }
        public Services.ApsService ApsServiceInstance => _apsService;

        public FilePickerForm(string detectedInfo, Guid detectedAccountId, string detectedFolderId,
            string hubId = null, string dmProjectId = null, Services.ApsService apsService = null)
        {
            _detectedAccountId = detectedAccountId;
            _detectedFolderId = detectedFolderId;
            _detectedHubId = hubId;
            _detectedDmProjectId = dmProjectId;
            _apsService = apsService;
            InitializeComponent(detectedInfo);
        }

        private void InitializeComponent(string detectedInfo)
        {
            this.Text = "Initiate Cloud Models";
            this.Size = new Size(740, 720);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = BgContent;
            this.ForeColor = TextWhite;
            this.Font = new Font("Segoe UI", 9.5f);

            int formWidth = 740;
            int contentWidth = formWidth - 48;
            int margin = 24;
            int currentY = 0;

            // ======== HEADER ========
            _headerPanel = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(formWidth, 70),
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
                    int logoHeight = 28;
                    int logoWidth = (int)(logoHeight * logoAspect);
                    g.DrawImage(vertivLogo, 20, 12, logoWidth, logoHeight);
                }

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, formWidth / 2 - 20, 10, formWidth / 2 - 20, 60);

                using (var font = new Font("Segoe UI Semibold", 14f))
                using (var brush = new SolidBrush(TextWhite))
                    g.DrawString("INITIATE CLOUD MODELS", font, brush, formWidth / 2 - 8, 12);

                using (var font = new Font("Segoe UI", 8.5f))
                using (var brush = new SolidBrush(TextDimGray))
                    g.DrawString("Developed by: BIM Program Department", font, brush, formWidth / 2 - 8, 38);

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 0, 69, formWidth, 69);
            };

            currentY = _headerPanel.Bottom + 16;

            // ======== DESTINATION SECTION ========
            var lblDestTitle = CreateSectionLabel("CLOUD DESTINATION", margin, currentY);
            currentY += 28;

            var pnlDest = new Panel
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 80),
                BackColor = BgCard
            };
            pnlDest.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderColor, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, pnlDest.Width - 1, pnlDest.Height - 1);
            };

            if (!string.IsNullOrEmpty(detectedInfo))
            {
                _lblDetected = new Label
                {
                    Text = "  " + detectedInfo.Replace("\n", "  |  "),
                    Location = new Point(14, 10),
                    Size = new Size(contentWidth - 28, 32),
                    ForeColor = VertivSuccess,
                    Font = new Font("Segoe UI", 8.5f),
                    AutoEllipsis = true
                };
                pnlDest.Controls.Add(_lblDetected);

                if (_detectedAccountId == Guid.Empty)
                {
                    var lblAcct = new Label
                    {
                        Text = "Account (Hub) ID:  (enter manually)",
                        Location = new Point(14, 42),
                        Size = new Size(250, 18),
                        ForeColor = VertivWarning,
                        Font = new Font("Segoe UI", 8.5f)
                    };
                    _txtAccountId = CreateDarkTextBox(270, 38, contentWidth - 290);
                    pnlDest.Controls.AddRange(new Control[] { lblAcct, _txtAccountId });
                    pnlDest.Size = new Size(contentWidth, 72);
                }
                else
                {
                    var lblAcctOk = new Label
                    {
                        Text = $"  Account ID: {_detectedAccountId}",
                        Location = new Point(14, 40),
                        Size = new Size(contentWidth - 28, 18),
                        ForeColor = VertivSuccess,
                        Font = new Font("Segoe UI", 8.5f)
                    };
                    pnlDest.Controls.Add(lblAcctOk);
                    pnlDest.Size = new Size(contentWidth, 65);
                }
            }
            else
            {
                _lblDetected = new Label
                {
                    Text = "  No cloud model is currently open.",
                    Location = new Point(14, 10),
                    Size = new Size(contentWidth - 180, 20),
                    ForeColor = VertivWarning,
                    Font = new Font("Segoe UI", 8.5f)
                };

                var btnBrowseCloud = CreateButton("Browse Cloud...", contentWidth - 160, 6, 140, 28, true);
                btnBrowseCloud.Click += BtnBrowseCloud_Click;

                _chkShowManual = new CheckBox
                {
                    Text = "Enter IDs manually",
                    Location = new Point(14, 36),
                    AutoSize = true,
                    ForeColor = TextGray,
                    Font = new Font("Segoe UI", 9f)
                };

                pnlDest.Controls.AddRange(new Control[] { _lblDetected, btnBrowseCloud, _chkShowManual });
                pnlDest.Size = new Size(contentWidth, 62);
            }

            currentY += pnlDest.Height + 4;

            // Change destination button for detected case
            if (!string.IsNullOrEmpty(detectedInfo))
            {
                var btnChangeDest = CreateButton("Change Destination...", margin, currentY, 170, 26, false);
                btnChangeDest.Font = new Font("Segoe UI", 8.5f);
                btnChangeDest.Click += BtnBrowseCloud_Click;
                this.Controls.Add(btnChangeDest);
                currentY += 32;
            }
            else
            {
                currentY += 4;
            }

            // ======== MANUAL ENTRY PANEL ========
            _pnlManual = new Panel
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 110),
                Visible = false,
                BackColor = BgCard
            };
            _pnlManual.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderColor, 1))
                    e.Graphics.DrawRectangle(pen, 0, 0, _pnlManual.Width - 1, _pnlManual.Height - 1);
            };

            if (string.IsNullOrEmpty(detectedInfo))
            {
                int fieldY = 10;
                int fieldX = 145;
                int fieldW = contentWidth - fieldX - 14;

                var lblA = new Label { Text = "Account (Hub) ID", Location = new Point(14, fieldY + 3), AutoSize = true, ForeColor = TextGray };
                _txtAccountId = CreateDarkTextBox(fieldX, fieldY, fieldW);
                var lblP = new Label { Text = "Project ID", Location = new Point(14, fieldY + 35), AutoSize = true, ForeColor = TextGray };
                _txtProjectId = CreateDarkTextBox(fieldX, fieldY + 32, fieldW);
                var lblF = new Label { Text = "Folder ID", Location = new Point(14, fieldY + 67), AutoSize = true, ForeColor = TextGray };
                _txtFolderId = CreateDarkTextBox(fieldX, fieldY + 64, fieldW);

                _pnlManual.Controls.AddRange(new Control[]
                    { lblA, _txtAccountId, lblP, _txtProjectId, lblF, _txtFolderId });
            }

            currentY += 8;

            // ======== FILE SELECTION ========
            var lblFilesTitle = CreateSectionLabel("REVIT FILES", margin, currentY);
            currentY += 28;

            _fileListBox = new ListBox
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth - 160, 300),
                SelectionMode = SelectionMode.MultiExtended,
                HorizontalScrollbar = true,
                AllowDrop = true,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9f),
                BackColor = BgInput,
                ForeColor = TextWhite
            };
            _fileListBox.DragEnter += (s, e) =>
            {
                if (e.Data.GetDataPresent(DataFormats.FileDrop))
                    e.Effect = DragDropEffects.Copy;
            };
            _fileListBox.DragDrop += FileListBox_DragDrop;

            int btnX = margin + contentWidth - 145;
            int btnW = 145;
            int btnH = 34;

            var btnAddFiles = CreateButton("Add Files...", btnX, currentY, btnW, btnH, false);
            btnAddFiles.Click += BtnAddFiles_Click;

            var btnAddFolder = CreateButton("Add Folder...", btnX, currentY + 42, btnW, btnH, false);
            btnAddFolder.Click += BtnAddFolder_Click;

            var btnRemove = CreateButton("Remove Selected", btnX, currentY + 96, btnW, btnH, false);
            btnRemove.Click += (s, e) =>
            {
                foreach (var item in _fileListBox.SelectedItems.Cast<string>().ToList())
                    _fileListBox.Items.Remove(item);
                UpdateStatus();
            };

            var btnClear = CreateButton("Clear All", btnX, currentY + 138, btnW, btnH, false);
            btnClear.Click += (s, e) => { _fileListBox.Items.Clear(); UpdateStatus(); };

            var lblDragHint = new Label
            {
                Text = "Drag & drop .rvt files here",
                Location = new Point(btnX, currentY + 200),
                Size = new Size(btnW, 32),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 8f, FontStyle.Italic),
                TextAlign = ContentAlignment.MiddleCenter
            };

            currentY += 312;

            // ======== OPTIONS ========
            _chkReloadLinks = new CheckBox
            {
                Text = "Reload links after initiation (search entire ACC project)",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 20),
                Checked = true,
                ForeColor = TextGray,
                Font = new Font("Segoe UI", 9f)
            };
            currentY += 30;

            // ======== FOOTER ========
            var separator = new Panel
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 1),
                BackColor = BorderColor
            };
            currentY += 14;

            _lblStatus = new Label
            {
                Text = "Ready. Add .rvt files to begin.",
                Location = new Point(margin, currentY + 4),
                Size = new Size(350, 20),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 9f)
            };

            _btnCancel = CreateButton("Cancel", margin + contentWidth - 115, currentY, 130, 38, false);
            _btnCancel.DialogResult = DialogResult.Cancel;

            _btnOk = CreateButton("Initiate", margin + contentWidth - 260, currentY, 135, 38, true);
            _btnOk.Click += BtnOk_Click;

            this.AcceptButton = _btnOk;
            this.CancelButton = _btnCancel;

            this.Controls.AddRange(new Control[]
            {
                _headerPanel, lblDestTitle, pnlDest, _pnlManual,
                lblFilesTitle, _fileListBox,
                btnAddFiles, btnAddFolder, btnRemove, btnClear, lblDragHint,
                _chkReloadLinks, separator, _lblStatus, _btnOk, _btnCancel
            });

            if (_chkShowManual != null)
            {
                _chkShowManual.CheckedChanged += (s, e) =>
                {
                    _pnlManual.Visible = _chkShowManual.Checked;
                };
            }
        }

        // ======== UI HELPERS ========

        private Label CreateSectionLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = TextGray,
                Font = new Font("Segoe UI Semibold", 9f, FontStyle.Bold)
            };
        }

        private TextBox CreateDarkTextBox(int x, int y, int width)
        {
            return new TextBox
            {
                Location = new Point(x, y),
                Size = new Size(width, 26),
                Font = new Font("Segoe UI", 9f),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = BgInput,
                ForeColor = TextWhite
            };
        }

        private Button CreateButton(string text, int x, int y, int w, int h, bool isPrimary)
        {
            var btn = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI Semibold", 9f)
            };

            if (isPrimary)
            {
                btn.BackColor = VertivGreen;
                btn.ForeColor = Color.White;
                btn.FlatAppearance.BorderColor = VertivGreen;
                btn.FlatAppearance.MouseOverBackColor = VertivGreenHover;
            }
            else
            {
                btn.BackColor = BgCard;
                btn.ForeColor = TextWhite;
                btn.FlatAppearance.BorderColor = BorderColor;
                btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(70, 70, 70);
            }

            return btn;
        }

        // ======== EVENT HANDLERS ========

        private void BtnBrowseCloud_Click(object sender, EventArgs e)
        {
            try
            {
                if (_apsService == null || !_apsService.IsAuthenticated)
                {
                    string clientId = Services.ConfigManager.GetClientId();

                    if (string.IsNullOrEmpty(clientId))
                    {
                        clientId = Microsoft.VisualBasic.Interaction.InputBox(
                            "Enter your APS Client ID to browse ACC folders.\n\n"
                            + "This is saved locally and only needed once.",
                            "APS Configuration", "");

                        if (string.IsNullOrEmpty(clientId))
                            return;

                        Services.ConfigManager.SaveClientId(clientId.Trim());
                        clientId = clientId.Trim();
                    }

                    _apsService = new Services.ApsService(clientId);

                    if (!_apsService.Authenticate())
                    {
                        MessageBox.Show("Authentication failed or was cancelled.",
                            "APS Authentication", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        _apsService = null;
                        return;
                    }
                }

                using (var browser = new FolderBrowserForm(_apsService))
                {
                    if (browser.ShowDialog() == DialogResult.OK)
                    {
                        _detectedAccountId = browser.AccountGuid;
                        _detectedFolderId = browser.SelectedFolderId;
                        _detectedHubId = browser.SelectedHubId;
                        _detectedDmProjectId = browser.SelectedProjectId;

                        AccountId = browser.AccountGuid;
                        ProjectId = browser.ProjectGuid;
                        FolderId = browser.SelectedFolderId;
                        HubId = browser.SelectedHubId;
                        DmProjectId = browser.SelectedProjectId;

                        if (_lblDetected != null)
                        {
                            _lblDetected.Text = $"  Destination: {browser.SelectedFolderName}";
                            _lblDetected.ForeColor = VertivSuccess;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}",
                    "Browse Cloud", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnAddFiles_Click(object sender, EventArgs e)
        {
            using (var ofd = new OpenFileDialog())
            {
                ofd.Title = "Select Revit Files";
                ofd.Filter = "Revit Files (*.rvt)|*.rvt";
                ofd.Multiselect = true;
                if (ofd.ShowDialog() == DialogResult.OK)
                    AddFiles(ofd.FileNames);
            }
        }

        private void BtnAddFolder_Click(object sender, EventArgs e)
        {
            using (var fbd = new FolderBrowserDialog())
            {
                fbd.Description = "Select a folder containing .rvt files";
                if (fbd.ShowDialog() == DialogResult.OK)
                {
                    AddFiles(Directory.GetFiles(fbd.SelectedPath, "*.rvt",
                        SearchOption.TopDirectoryOnly));
                }
            }
        }

        private void FileListBox_DragDrop(object sender, DragEventArgs e)
        {
            var files = (string[])e.Data.GetData(DataFormats.FileDrop);
            var rvtFiles = files.Where(f =>
                f.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase)).ToList();

            foreach (var f in files)
            {
                if (Directory.Exists(f))
                    rvtFiles.AddRange(Directory.GetFiles(f, "*.rvt", SearchOption.TopDirectoryOnly));
            }

            AddFiles(rvtFiles);
        }

        private void BtnOk_Click(object sender, EventArgs e)
        {
            if (_fileListBox.Items.Count == 0)
            {
                MessageBox.Show("Please add at least one .rvt file.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (_detectedAccountId != Guid.Empty)
            {
                AccountId = _detectedAccountId;
            }
            else if (_txtAccountId != null && !string.IsNullOrWhiteSpace(_txtAccountId.Text))
            {
                string input = _txtAccountId.Text.Trim();
                if (input.Contains("."))
                    input = input.Substring(input.LastIndexOf('.') + 1);

                if (!Guid.TryParse(input, out Guid parsed))
                {
                    MessageBox.Show("Please enter a valid Account (Hub) ID.",
                        "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    _txtAccountId.Focus();
                    return;
                }
                AccountId = parsed;
            }

            if (_txtProjectId != null && !string.IsNullOrWhiteSpace(_txtProjectId.Text))
            {
                string input = _txtProjectId.Text.Trim();
                if (input.Contains("."))
                    input = input.Substring(input.LastIndexOf('.') + 1);
                if (Guid.TryParse(input, out Guid parsed))
                    ProjectId = parsed;
            }

            if (_txtFolderId != null && !string.IsNullOrWhiteSpace(_txtFolderId.Text))
            {
                FolderId = _txtFolderId.Text.Trim();
            }
            else if (!string.IsNullOrEmpty(_detectedFolderId))
            {
                FolderId = _detectedFolderId;
            }

            var confirmResult = MessageBox.Show(
                $"You are about to initiate {_fileListBox.Items.Count} model(s) as cloud models.\n\n"
                + "This operation cannot be easily undone.\n\nContinue?",
                "Confirm Initiation",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (confirmResult != DialogResult.Yes)
                return;

            SelectedFiles = _fileListBox.Items.Cast<string>().ToList();
            ReloadLinks = _chkReloadLinks.Checked;

            if (string.IsNullOrEmpty(HubId))
                HubId = _detectedHubId;
            if (string.IsNullOrEmpty(DmProjectId))
                DmProjectId = _detectedDmProjectId;

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private void AddFiles(IEnumerable<string> files)
        {
            foreach (var file in files)
            {
                if (!_fileListBox.Items.Contains(file))
                    _fileListBox.Items.Add(file);
            }
            UpdateStatus();
        }

        private void UpdateStatus()
        {
            _lblStatus.Text = $"{_fileListBox.Items.Count} file(s) selected.";
        }
    }
}
