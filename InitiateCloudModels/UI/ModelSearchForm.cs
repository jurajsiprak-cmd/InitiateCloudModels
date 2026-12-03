using Color = System.Drawing.Color;
using Form = System.Windows.Forms.Form;
using Point = System.Drawing.Point;
using Control = System.Windows.Forms.Control;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.DB;
using InitiateCloudModels.Services;

namespace InitiateCloudModels.UI
{
    /// <summary>
    /// Allows the user to search for a specific model in the project
    /// when automatic name matching doesn't find it.
    /// Shows a filtered list of all .rvt models in the project.
    /// </summary>
    public class ModelSearchForm : Form
    {
        private static readonly Color BgContent = Color.FromArgb(42, 42, 42);
        private static readonly Color BgCard = Color.FromArgb(52, 52, 52);
        private static readonly Color BgHeader = Color.FromArgb(28, 28, 28);
        private static readonly Color BgInput = Color.FromArgb(35, 35, 35);
        private static readonly Color TextWhite = Color.FromArgb(240, 240, 240);
        private static readonly Color TextGray = Color.FromArgb(160, 160, 160);
        private static readonly Color TextDimGray = Color.FromArgb(120, 120, 120);
        private static readonly Color VertivGreen = Color.FromArgb(0, 180, 80);
        private static readonly Color VertivGreenHover = Color.FromArgb(0, 200, 90);
        private static readonly Color BorderColor = Color.FromArgb(65, 65, 65);

        private TextBox _txtSearch;
        private ListBox _lstModels;
        private Button _btnOk;
        private Button _btnCancel;
        private Label _lblCount;

        private Dictionary<string, ModelPath> _projectModelMap;
        private List<KeyValuePair<string, ModelPath>> _filteredList;

        public ModelPath SelectedModelPath { get; private set; }
        public string SelectedModelName { get; private set; }

        public ModelSearchForm(ApsService apsService,
            Dictionary<string, ModelPath> projectModelMap, string suggestedSearch)
        {
            _projectModelMap = projectModelMap;
            InitializeComponent(suggestedSearch);
            FilterModels(suggestedSearch);
        }

        private void InitializeComponent(string suggestedSearch)
        {
            this.Text = "Find Model in Project";
            this.Size = new Size(500, 520);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.BackColor = BgContent;
            this.ForeColor = TextWhite;
            this.Font = new Font("Segoe UI", 9.5f);

            int margin = 20;
            int contentWidth = 500 - margin * 2;
            int currentY = 16;

            // Title
            var lblTitle = new Label
            {
                Text = "Search for a model in the project",
                Location = new Point(margin, currentY),
                AutoSize = true,
                ForeColor = TextWhite,
                Font = new Font("Segoe UI Semibold", 11f)
            };
            currentY += 30;

            // Search box
            var lblSearch = new Label
            {
                Text = "Filter:",
                Location = new Point(margin, currentY + 3),
                AutoSize = true,
                ForeColor = TextGray
            };

            _txtSearch = new TextBox
            {
                Location = new Point(margin + 50, currentY),
                Size = new Size(contentWidth - 50, 26),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.FixedSingle,
                BackColor = BgInput,
                ForeColor = TextWhite,
                Text = suggestedSearch ?? ""
            };
            _txtSearch.TextChanged += (s, e) => FilterModels(_txtSearch.Text);
            currentY += 34;

            // Count label
            _lblCount = new Label
            {
                Text = "",
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 18),
                ForeColor = TextDimGray,
                Font = new Font("Segoe UI", 8.5f)
            };
            currentY += 22;

            // Model list
            _lstModels = new ListBox
            {
                Location = new Point(margin, currentY),
                Size = new Size(contentWidth, 300),
                Font = new Font("Segoe UI", 9.5f),
                BorderStyle = BorderStyle.None,
                BackColor = BgInput,
                ForeColor = TextWhite
            };
            _lstModels.DoubleClick += (s, e) =>
            {
                if (_lstModels.SelectedIndex >= 0)
                    SelectModel();
            };
            currentY += 310;

            // Buttons
            _btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(contentWidth - 75, currentY),
                Size = new Size(100, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgCard,
                ForeColor = TextWhite,
                Font = new Font("Segoe UI Semibold", 9f),
                DialogResult = DialogResult.Cancel
            };
            _btnCancel.FlatAppearance.BorderColor = BorderColor;

            _btnOk = new Button
            {
                Text = "Select",
                Location = new Point(contentWidth - 195, currentY),
                Size = new Size(110, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = VertivGreen,
                ForeColor = Color.White,
                Font = new Font("Segoe UI Semibold", 9f)
            };
            _btnOk.FlatAppearance.BorderColor = VertivGreen;
            _btnOk.Click += (s, e) => SelectModel();

            this.AcceptButton = _btnOk;
            this.CancelButton = _btnCancel;

            this.Controls.AddRange(new Control[]
            {
                lblTitle, lblSearch, _txtSearch, _lblCount,
                _lstModels, _btnOk, _btnCancel
            });
        }

        private void FilterModels(string filter)
        {
            _lstModels.Items.Clear();

            if (_projectModelMap == null) return;

            if (string.IsNullOrWhiteSpace(filter))
            {
                _filteredList = _projectModelMap.OrderBy(k => k.Key).ToList();
            }
            else
            {
                _filteredList = _projectModelMap
                    .Where(k => k.Key.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(k => k.Key)
                    .ToList();
            }

            foreach (var kvp in _filteredList)
            {
                _lstModels.Items.Add(kvp.Key);
            }

            _lblCount.Text = $"{_filteredList.Count} of {_projectModelMap.Count} models";
        }

        private void SelectModel()
        {
            if (_lstModels.SelectedIndex < 0 || _filteredList == null)
            {
                MessageBox.Show("Please select a model from the list.",
                    "Select Model", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var selected = _filteredList[_lstModels.SelectedIndex];
            SelectedModelName = selected.Key;
            SelectedModelPath = selected.Value;
            this.DialogResult = DialogResult.OK;
            this.Close();
        }
    }
}
