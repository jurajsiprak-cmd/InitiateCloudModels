using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using InitiateCloudModels.Services;

namespace InitiateCloudModels.UI
{
    public class FolderBrowserForm : Form
    {
        // Dark theme colors matching Vertiv Cloud Connector
        private static readonly Color BgDark = Color.FromArgb(30, 30, 30);
        private static readonly Color BgSidebar = Color.FromArgb(38, 38, 38);
        private static readonly Color BgContent = Color.FromArgb(42, 42, 42);
        private static readonly Color BgCard = Color.FromArgb(52, 52, 52);
        private static readonly Color BgHeader = Color.FromArgb(28, 28, 28);
        private static readonly Color TextWhite = Color.FromArgb(240, 240, 240);
        private static readonly Color TextGray = Color.FromArgb(160, 160, 160);
        private static readonly Color TextDimGray = Color.FromArgb(120, 120, 120);
        private static readonly Color VertivGreen = Color.FromArgb(0, 180, 80);
        private static readonly Color VertivGreenHover = Color.FromArgb(0, 200, 90);
        private static readonly Color BorderColor = Color.FromArgb(65, 65, 65);
        private static readonly Color SelectedBg = Color.FromArgb(0, 133, 66, 40);
        private static readonly Color TreeBg = Color.FromArgb(35, 35, 35);

        private TreeView _treeView;
        private Label _lblSelected;
        private Button _btnOk;
        private Button _btnCancel;
        private Button _btnRefresh;
        private Panel _headerPanel;
        private Panel _contentPanel;

        private ApsService _apsService;

        public string SelectedHubId { get; private set; }
        public string SelectedProjectId { get; private set; }
        public string SelectedFolderId { get; private set; }
        public string SelectedFolderName { get; private set; }
        public Guid AccountGuid { get; private set; }
        public Guid ProjectGuid { get; private set; }

        public FolderBrowserForm(ApsService apsService)
        {
            _apsService = apsService;
            InitializeComponent();
            LoadHubs();
        }

        private void InitializeComponent()
        {
            this.Text = "Select Cloud Destination";
            this.Size = new Size(720, 640);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = BgDark;
            this.ForeColor = TextWhite;
            this.Font = new Font("Segoe UI", 9.5f);

            int formWidth = 720;
            int formHeight = 640;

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
                    g.DrawImage(vertivLogo, 20, 10, logoWidth, logoHeight);
                }

                // Divider
                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 195, 8, 195, 56);

                // Title
                using (var font = new Font("Segoe UI Semibold", 13f))
                using (var brush = new SolidBrush(TextWhite))
                    g.DrawString("SELECT DESTINATION", font, brush, 210, 10);

                // Subtitle
                using (var font = new Font("Segoe UI", 8.5f))
                using (var brush = new SolidBrush(TextDimGray))
                    g.DrawString("Infrastructure Solutions BIM Program Department", font, brush, 212, 36);

                // Bottom border
                using (var pen = new Pen(BorderColor, 1))
                    g.DrawLine(pen, 0, 63, formWidth, 63);
            };

            // ======== CONTENT AREA ========
            _contentPanel = new Panel
            {
                Location = new Point(0, 64),
                Size = new Size(formWidth, formHeight - 64),
                BackColor = BgContent
            };

            int margin = 24;
            int contentWidth = formWidth - margin * 2;
            int currentY = 16;

            // Section title
            var lblTitle = new Label
            {
                Text = "Browse ACC Folders",
                Location = new Point(margin, currentY),
                AutoSize = true,
                ForeColor = TextWhite,
                Font = new Font("Segoe UI Semibold", 12f),
                BackColor = Color.Transparent
            };
            currentY += 32;

            // Subtitle
            var lblSubtitle = new Label
            {
                Text = "Select the destination folder for your cloud models.",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 20),
                ForeColor = TextGray,
                Font = new Font("Segoe UI", 9f),
                BackColor = Color.Transparent
            };
            currentY += 30;

            // Action buttons
            _btnRefresh = CreateDarkButton("Refresh", margin, currentY, 100, 30, false);
            _btnRefresh.Click += (s, e) => { _treeView.Nodes.Clear(); LoadHubs(); };
            currentY += 40;

            // Tree view
            _treeView = new TreeView
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 320),
                Font = new Font("Segoe UI", 10f),
                BorderStyle = BorderStyle.None,
                BackColor = TreeBg,
                ForeColor = TextWhite,
                ShowLines = true,
                ShowPlusMinus = true,
                ShowRootLines = true,
                HideSelection = false,
                FullRowSelect = true,
                ItemHeight = 28,
                Indent = 24
            };
            _treeView.BeforeExpand += TreeView_BeforeExpand;
            _treeView.AfterSelect += TreeView_AfterSelect;

            currentY += _treeView.Height + 12;

            // Selected folder label
            _lblSelected = new Label
            {
                Text = "No folder selected",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 20),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 9f),
                BackColor = Color.Transparent
            };
            currentY += 28;

            // Footer buttons
            _btnCancel = CreateDarkButton("Cancel", contentWidth - 85, currentY, 100, 36, false);
            _btnCancel.DialogResult = DialogResult.Cancel;

            _btnOk = CreateDarkButton("Select Folder", contentWidth - 220, currentY, 125, 36, true);
            _btnOk.Enabled = false;
            _btnOk.Click += BtnOk_Click;

            this.AcceptButton = _btnOk;
            this.CancelButton = _btnCancel;

            _contentPanel.Controls.AddRange(new Control[]
            {
                lblTitle, lblSubtitle, _btnRefresh,
                _treeView, _lblSelected,
                _btnOk, _btnCancel
            });

            this.Controls.AddRange(new Control[] { _headerPanel, _contentPanel });
        }

        private Button CreateDarkButton(string text, int x, int y, int w, int h, bool isPrimary)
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

        private void LoadHubs()
        {
            _treeView.Nodes.Clear();
            var loadingNode = new TreeNode("  Loading accounts...");
            loadingNode.ForeColor = TextGray;
            _treeView.Nodes.Add(loadingNode);
            _treeView.Refresh();
            Application.DoEvents();

            try
            {
                var hubs = _apsService.GetHubs();
                _treeView.Nodes.Clear();

                foreach (var hub in hubs)
                {
                    var hubNode = new TreeNode($"  {hub.Name}")
                    {
                        Tag = new NodeData { Type = "hub", Item = hub },
                        ForeColor = VertivGreen
                    };
                    hubNode.Nodes.Add(new TreeNode("  Loading...") { ForeColor = TextDimGray });
                    _treeView.Nodes.Add(hubNode);
                }

                if (_treeView.Nodes.Count == 0)
                {
                    _treeView.Nodes.Add(new TreeNode("  No accounts found. Check APS app provisioning.")
                        { ForeColor = Color.FromArgb(200, 100, 100) });
                }
            }
            catch (Exception ex)
            {
                _treeView.Nodes.Clear();
                _treeView.Nodes.Add(new TreeNode($"  Error: {ex.Message}")
                    { ForeColor = Color.FromArgb(200, 100, 100) });
            }
        }

        private void TreeView_BeforeExpand(object sender, TreeViewCancelEventArgs e)
        {
            var node = e.Node;
            var data = node.Tag as NodeData;
            if (data == null) return;

            if (node.Nodes.Count == 1 && node.Nodes[0].Text.TrimStart().StartsWith("Loading"))
            {
                node.Nodes.Clear();

                try
                {
                    if (data.Type == "hub")
                    {
                        var projects = _apsService.GetProjects(data.Item.Id);
                        foreach (var project in projects.OrderBy(p => p.Name))
                        {
                            var projNode = new TreeNode($"  {project.Name}")
                            {
                                Tag = new NodeData
                                {
                                    Type = "project",
                                    Item = project,
                                    HubId = data.Item.Id
                                },
                                ForeColor = TextWhite
                            };
                            projNode.Nodes.Add(new TreeNode("  Loading...") { ForeColor = TextDimGray });
                            node.Nodes.Add(projNode);
                        }
                    }
                    else if (data.Type == "project")
                    {
                        var folders = _apsService.GetTopFolders(data.HubId, data.Item.Id);
                        foreach (var folder in folders.OrderBy(f => f.Name))
                        {
                            var folderNode = new TreeNode($"  {folder.Name}")
                            {
                                Tag = new NodeData
                                {
                                    Type = "folder",
                                    Item = folder,
                                    HubId = data.HubId,
                                    ProjectId = data.Item.Id
                                },
                                ForeColor = TextWhite
                            };
                            folderNode.Nodes.Add(new TreeNode("  Loading...") { ForeColor = TextDimGray });
                            node.Nodes.Add(folderNode);
                        }
                    }
                    else if (data.Type == "folder")
                    {
                        var contents = _apsService.GetFolderContents(data.ProjectId, data.Item.Id);
                        var subFolders = contents.Where(c => c.Type == "folders").OrderBy(f => f.Name);
                        foreach (var folder in subFolders)
                        {
                            var folderNode = new TreeNode($"  {folder.Name}")
                            {
                                Tag = new NodeData
                                {
                                    Type = "folder",
                                    Item = folder,
                                    HubId = data.HubId,
                                    ProjectId = data.ProjectId
                                },
                                ForeColor = TextWhite
                            };
                            folderNode.Nodes.Add(new TreeNode("  Loading...") { ForeColor = TextDimGray });
                            node.Nodes.Add(folderNode);
                        }

                        if (node.Nodes.Count == 0)
                        {
                            node.Nodes.Add(new TreeNode("  (empty folder)") { ForeColor = TextDimGray });
                        }
                    }
                }
                catch (Exception ex)
                {
                    node.Nodes.Add(new TreeNode($"  Error: {ex.Message}")
                        { ForeColor = Color.FromArgb(200, 100, 100) });
                }
            }
        }

        private void TreeView_AfterSelect(object sender, TreeViewEventArgs e)
        {
            var data = e.Node.Tag as NodeData;
            if (data != null && data.Type == "folder")
            {
                SelectedFolderName = data.Item.Name;
                _lblSelected.Text = $"Selected: {GetFullPath(e.Node)}";
                _lblSelected.ForeColor = VertivGreen;
                _btnOk.Enabled = true;

                SelectedHubId = data.HubId;
                SelectedProjectId = data.ProjectId;
                SelectedFolderId = data.Item.Id;

                string accStr = data.HubId;
                if (accStr != null && accStr.StartsWith("b."))
                    accStr = accStr.Substring(2);
                Guid.TryParse(accStr ?? "", out Guid accGuid);
                AccountGuid = accGuid;

                string projStr = data.ProjectId;
                if (projStr != null && projStr.StartsWith("b."))
                    projStr = projStr.Substring(2);
                Guid.TryParse(projStr ?? "", out Guid projGuid);
                ProjectGuid = projGuid;
            }
            else
            {
                _lblSelected.Text = "Select a folder to continue";
                _lblSelected.ForeColor = TextDimGray;
                _btnOk.Enabled = false;
            }
        }

        private string GetFullPath(TreeNode node)
        {
            var parts = new List<string>();
            var current = node;
            while (current != null)
            {
                parts.Insert(0, current.Text.Trim());
                current = current.Parent;
            }
            return string.Join(" > ", parts);
        }

        private void BtnOk_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(SelectedFolderId))
            {
                MessageBox.Show("Please select a folder.",
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            this.DialogResult = DialogResult.OK;
            this.Close();
        }

        private class NodeData
        {
            public string Type { get; set; }
            public ApsItem Item { get; set; }
            public string HubId { get; set; }
            public string ProjectId { get; set; }
        }
    }
}
