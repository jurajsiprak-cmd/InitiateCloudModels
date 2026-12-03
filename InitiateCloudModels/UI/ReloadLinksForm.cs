using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using InitiateCloudModels.Services;

namespace InitiateCloudModels.UI
{
    public class ReloadLinksForm : Form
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
        private static readonly Color VertivRed = Color.FromArgb(200, 80, 80);
        private static readonly Color BorderColor = Color.FromArgb(65, 65, 65);
        private static readonly Color RowAlt = Color.FromArgb(48, 48, 48);

        private DataGridView _grid;
        private Button _btnReload;
        private Button _btnCancel;
        private Button _btnSelectAll;
        private Button _btnDeselectAll;
        private Label _lblStatus;
        private Label _lblModelName;
        private Panel _headerPanel;

        private ApsService _apsService;
        private Dictionary<string, Autodesk.Revit.DB.ModelPath> _projectModelMap;

        // Input: list of link info from the active document
        public List<LinkInfo> Links { get; set; }

        // Output: links the user chose to reload
        public List<LinkReloadAction> ReloadActions { get; private set; } = new List<LinkReloadAction>();

        public ApsService ApsServiceInstance => _apsService;

        public ReloadLinksForm(List<LinkInfo> links, string modelName,
            ApsService apsService, Dictionary<string, Autodesk.Revit.DB.ModelPath> projectModelMap)
        {
            Links = links;
            _apsService = apsService;
            _projectModelMap = projectModelMap;
            InitializeComponent(modelName);
            PopulateGrid();
        }

        private void InitializeComponent(string modelName)
        {
            this.Text = "Reload Links";
            this.Size = new Size(950, 650);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = BgContent;
            this.ForeColor = TextWhite;
            this.Font = new Font("Segoe UI", 9.5f);

            int formWidth = 950;
            int contentWidth = formWidth - 48;
            int margin = 24;
            int currentY = 0;

            // ======== HEADER ========
            _headerPanel = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(formWidth, 64),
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
                    int logoHeight = 24;
                    int logoWidth = (int)(logoHeight * logoAspect);
                    g.DrawImage(vertivLogo, 20, 12, logoWidth, logoHeight);
                }

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 200, 8, 200, 56);

                using (var font = new Font("Segoe UI Semibold", 13f))
                using (var brush = new SolidBrush(TextWhite))
                    g.DrawString("RELOAD LINKS", font, brush, 214, 10);

                using (var font = new Font("Segoe UI", 8.5f))
                using (var brush = new SolidBrush(TextDimGray))
                    g.DrawString("Infrastructure Solutions BIM Program Department", font, brush, 216, 34);

                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 0, 63, formWidth, 63);
            };

            currentY = _headerPanel.Bottom + 16;

            // Model name
            _lblModelName = new Label
            {
                Text = $"Active Model:  {modelName}",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 22),
                ForeColor = VertivGreen,
                Font = new Font("Segoe UI Semibold", 10f)
            };
            currentY += 28;

            var lblInstr = new Label
            {
                Text = "Review the links below. Check the ones you want to reload from the cloud project.",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 20),
                ForeColor = TextGray,
                Font = new Font("Segoe UI", 9f)
            };
            currentY += 28;

            // Select all / Deselect all buttons
            _btnSelectAll = CreateButton("Select All", margin, currentY, 100, 28, false);
            _btnSelectAll.Font = new Font("Segoe UI", 8.5f);
            _btnSelectAll.Click += (s, e) => SetAllChecked(true);

            _btnDeselectAll = CreateButton("Deselect All", margin + 108, currentY, 100, 28, false);
            _btnDeselectAll.Font = new Font("Segoe UI", 8.5f);
            _btnDeselectAll.Click += (s, e) => SetAllChecked(false);

            currentY += 36;

            // ======== DATA GRID ========
            _grid = new DataGridView
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 360),
                BackgroundColor = BgInput,
                GridColor = BorderColor,
                BorderStyle = BorderStyle.None,
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single,
                RowHeadersVisible = false,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = false,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None,
                Font = new Font("Segoe UI", 9f),
                DefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = BgCard,
                    ForeColor = TextWhite,
                    SelectionBackColor = Color.FromArgb(60, 60, 60),
                    SelectionForeColor = TextWhite,
                    Padding = new Padding(4, 2, 4, 2)
                },
                ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = BgDark,
                    ForeColor = TextGray,
                    SelectionBackColor = BgDark,
                    SelectionForeColor = TextGray,
                    Font = new Font("Segoe UI Semibold", 8.5f),
                    Padding = new Padding(4, 4, 4, 4)
                },
                AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle
                {
                    BackColor = RowAlt,
                    ForeColor = TextWhite,
                    SelectionBackColor = Color.FromArgb(60, 60, 60),
                    SelectionForeColor = TextWhite
                },
                EnableHeadersVisualStyles = false,
                RowTemplate = { Height = 32 },
                ColumnHeadersHeight = 36
            };

            // Columns
            var colCheck = new DataGridViewCheckBoxColumn
            {
                Name = "Reload",
                HeaderText = "Reload",
                Width = 55,
                FlatStyle = FlatStyle.Flat
            };

            var colName = new DataGridViewTextBoxColumn
            {
                Name = "LinkName",
                HeaderText = "Link Name",
                Width = 220,
                ReadOnly = true
            };

            var colStatus = new DataGridViewTextBoxColumn
            {
                Name = "Status",
                HeaderText = "Status",
                Width = 80,
                ReadOnly = true
            };

            var colCurrentPath = new DataGridViewTextBoxColumn
            {
                Name = "CurrentPath",
                HeaderText = "Current Path",
                Width = 250,
                ReadOnly = true
            };

            var colMatch = new DataGridViewTextBoxColumn
            {
                Name = "CloudMatch",
                HeaderText = "Cloud Match",
                Width = 200,
                ReadOnly = true
            };

            var colBrowse = new DataGridViewButtonColumn
            {
                Name = "Browse",
                HeaderText = "",
                Width = 70,
                Text = "Browse",
                UseColumnTextForButtonValue = true,
                FlatStyle = FlatStyle.Flat
            };

            _grid.Columns.AddRange(new DataGridViewColumn[]
            {
                colCheck, colName, colStatus, colCurrentPath, colMatch, colBrowse
            });

            _grid.CellContentClick += Grid_CellContentClick;
            _grid.CellFormatting += Grid_CellFormatting;

            currentY += _grid.Height + 12;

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
                Text = "",
                Location = new Point(margin, currentY + 6),
                Size = new Size(500, 20),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 9f)
            };

            _btnCancel = CreateButton("Cancel", margin + contentWidth - 115, currentY, 130, 38, false);
            _btnCancel.DialogResult = DialogResult.Cancel;

            _btnReload = CreateButton("Reload Selected", margin + contentWidth - 275, currentY, 150, 38, true);
            _btnReload.Click += BtnReload_Click;

            this.AcceptButton = _btnReload;
            this.CancelButton = _btnCancel;

            this.Controls.AddRange(new Control[]
            {
                _headerPanel, _lblModelName, lblInstr,
                _btnSelectAll, _btnDeselectAll,
                _grid, separator, _lblStatus, _btnReload, _btnCancel
            });
        }

        private void PopulateGrid()
        {
            int matched = 0;

            foreach (var link in Links)
            {
                string matchText;
                bool hasMatch = false;
                Color matchColor;

                // Check if we have a cloud match
                string linkNameNoExt = link.Name;
                if (linkNameNoExt.EndsWith(".rvt", StringComparison.OrdinalIgnoreCase))
                    linkNameNoExt = linkNameNoExt.Substring(0, linkNameNoExt.Length - 4);

                // Remove " : location" suffix
                int colonIdx = linkNameNoExt.IndexOf(" : ");
                if (colonIdx > 0)
                    linkNameNoExt = linkNameNoExt.Substring(0, colonIdx);

                if (_projectModelMap.ContainsKey(linkNameNoExt))
                {
                    matchText = "Found in project";
                    matchColor = VertivGreen;
                    hasMatch = true;
                    matched++;
                }
                else
                {
                    matchText = "No match found";
                    matchColor = VertivRed;
                }

                int rowIdx = _grid.Rows.Add(
                    hasMatch,               // Reload checkbox
                    link.Name,              // Link Name
                    link.IsLoaded ? "Loaded" : "Not Loaded",  // Status
                    link.CurrentPath,       // Current Path
                    matchText,              // Cloud Match
                    "Browse"                // Browse button
                );

                // Store link info and match status in the row tag
                _grid.Rows[rowIdx].Tag = new RowData
                {
                    Link = link,
                    CleanName = linkNameNoExt,
                    HasAutoMatch = hasMatch,
                    ManualCloudPath = null
                };
            }

            _lblStatus.Text = $"{Links.Count} links found. {matched} matched in project.";
        }

        private void Grid_CellContentClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0) return;

            // Handle Browse button click
            if (e.ColumnIndex == _grid.Columns["Browse"].Index)
            {
                var rowData = _grid.Rows[e.RowIndex].Tag as RowData;
                if (rowData == null) return;

                // Show folder browser to find the model
                if (_apsService != null && _apsService.IsAuthenticated)
                {
                    using (var browser = new ModelSearchForm(_apsService, _projectModelMap,
                        rowData.CleanName))
                    {
                        if (browser.ShowDialog() == DialogResult.OK && browser.SelectedModelPath != null)
                        {
                            // Update the row
                            rowData.ManualCloudPath = browser.SelectedModelPath;
                            rowData.HasAutoMatch = false;

                            _grid.Rows[e.RowIndex].Cells["CloudMatch"].Value = $"Manual: {browser.SelectedModelName}";
                            _grid.Rows[e.RowIndex].Cells["Reload"].Value = true;

                            // Add to project map so it's available for LoadFrom
                            if (!_projectModelMap.ContainsKey(rowData.CleanName))
                                _projectModelMap[browser.SelectedModelName] = browser.SelectedModelPath;
                        }
                    }
                }
            }
        }

        private void Grid_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0) return;

            // Color the CloudMatch column
            if (e.ColumnIndex == _grid.Columns["CloudMatch"].Index)
            {
                string val = e.Value as string;
                if (val != null)
                {
                    if (val.StartsWith("Found") || val.StartsWith("Manual"))
                        e.CellStyle.ForeColor = VertivGreen;
                    else
                        e.CellStyle.ForeColor = VertivRed;
                }
            }

            // Color the Status column
            if (e.ColumnIndex == _grid.Columns["Status"].Index)
            {
                string val = e.Value as string;
                if (val == "Not Loaded")
                    e.CellStyle.ForeColor = VertivWarning;
                else
                    e.CellStyle.ForeColor = VertivGreen;
            }
        }

        private void SetAllChecked(bool check)
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                var rowData = row.Tag as RowData;
                if (rowData != null && (rowData.HasAutoMatch || rowData.ManualCloudPath != null))
                {
                    row.Cells["Reload"].Value = check;
                }
            }
        }

        private void BtnReload_Click(object sender, EventArgs e)
        {
            ReloadActions.Clear();

            foreach (DataGridViewRow row in _grid.Rows)
            {
                bool doReload = (bool)(row.Cells["Reload"].Value ?? false);
                if (!doReload) continue;

                var rowData = row.Tag as RowData;
                if (rowData == null) continue;

                Autodesk.Revit.DB.ModelPath targetPath = null;

                if (rowData.ManualCloudPath != null)
                {
                    targetPath = rowData.ManualCloudPath;
                }
                else if (_projectModelMap.ContainsKey(rowData.CleanName))
                {
                    targetPath = _projectModelMap[rowData.CleanName];
                }

                if (targetPath != null)
                {
                    ReloadActions.Add(new LinkReloadAction
                    {
                        LinkElementId = rowData.Link.ElementId,
                        LinkName = rowData.Link.Name,
                        TargetCloudPath = targetPath
                    });
                }
            }

            if (ReloadActions.Count == 0)
            {
                MessageBox.Show("No links selected for reloading.",
                    "Reload Links", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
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

        private class RowData
        {
            public LinkInfo Link { get; set; }
            public string CleanName { get; set; }
            public bool HasAutoMatch { get; set; }
            public Autodesk.Revit.DB.ModelPath ManualCloudPath { get; set; }
        }
    }

    // ======== Data classes ========

    public class LinkInfo
    {
        public string Name { get; set; }
        public bool IsLoaded { get; set; }
        public string CurrentPath { get; set; }
        public int ElementId { get; set; }
    }

    public class LinkReloadAction
    {
        public int LinkElementId { get; set; }
        public string LinkName { get; set; }
        public Autodesk.Revit.DB.ModelPath TargetCloudPath { get; set; }
    }
}
