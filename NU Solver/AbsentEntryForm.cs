using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace NU_Solver
{
    public class AbsentEntryForm : Form
    {
        private Panel pnlTopConfig;
        private ComboBox cmbDatabase;
        private ComboBox cmbTable;
        private CheckBox chkShowAllTables;
        private ComboBox cmbFilter;
        private TextBox txtSearch;
        private Button btnLoad;

        private Panel pnlStatsBar;
        private Label lblTotalVal;
        private Label lblMissingFormSlVal;
        private Label lblAbsMarkedVal;
        private Label lblWantingVal;

        private TabControl tabMain;
        private TabPage tabEntry;
        private TabPage tabPrintSheet;

        // Tab 1: Form SL & Absent Entry
        private Panel pnlQuickEntry;
        private TextBox txtQuickReg;
        private TextBox txtQuickPap;
        private TextBox txtQuickFormSl;
        private Button btnQuickSave;
        private Button btnMarkAbsent;
        private Button btnClearAbsent;
        private Button btnExportGrid;
        private DataGridView dgvAbsent;

        // Tab 2: Print Sheet (usp_AbsentWantingHTML)
        private Panel pnlPrintTop;
        private TextBox txtHeading;
        private CheckBox chkPrintEmsPresentOnly;
        private Button btnGenerateHtml;
        private Button btnPrintSheet;
        private Button btnPrintPreviewSheet;
        private Button btnOpenBrowserSheet;
        private Button btnSaveHtmlSheet;
        private WebBrowser wbSheet;

        private Panel pnlBottom;
        private Label lblStatus;
        private Button btnClose;

        private DataTable dtRecords = new DataTable();
        private bool isLoadingData = false;
        private bool hasCcode = true;
        private bool hasMarks1 = true;
        private bool hasStatus = true;
        private bool hasFormSl = true;
        private string currentCellPrevVal = "";
        private string currentHtmlPath = null;
        private string baseConnectionString;

        public AbsentEntryForm(string connStr = null)
        {
            baseConnectionString = connStr ?? Database.GetConnectionString();
            InitializeUi();
            UITheme.ApplyTheme(this, "Absent Entry & Form SL Manager (mtemp)");

            UITheme.StyleButton(btnLoad, UITheme.StyleEmerald);
            UITheme.StyleButton(btnQuickSave, UITheme.StyleEmerald);
            UITheme.StyleButton(btnMarkAbsent, UITheme.StyleRose);
            UITheme.StyleButton(btnClearAbsent, UITheme.StyleSlate);
            UITheme.StyleButton(btnExportGrid, UITheme.StyleTeal);
            UITheme.StyleButton(btnGenerateHtml, UITheme.StyleIndigo);
            UITheme.StyleButton(btnPrintSheet, UITheme.StyleEmerald);
            UITheme.StyleButton(btnPrintPreviewSheet, UITheme.StyleSky);
            UITheme.StyleButton(btnOpenBrowserSheet, UITheme.StyleTeal);
            UITheme.StyleButton(btnSaveHtmlSheet, UITheme.StyleAmber);
            UITheme.StyleButton(btnClose, UITheme.StyleRose);

            LoadDatabases();
        }

        private void InitializeUi()
        {
            this.Text = "Absent Entry & Form SL Manager";
            this.Size = new Size(1280, 780);
            this.MinimumSize = new Size(1020, 640);
            this.StartPosition = FormStartPosition.CenterParent;
            this.WindowState = FormWindowState.Maximized;

            // 1. Top Database & Table Selection Bar
            pnlTopConfig = new Panel
            {
                Dock = DockStyle.Top,
                Height = 84,
                BackColor = Color.White,
                Padding = new Padding(12, 8, 12, 6)
            };
            pnlTopConfig.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            Label lblDb = new Label { Text = "Database:", Location = new Point(14, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            cmbDatabase = new ComboBox
            {
                Location = new Point(82, 9),
                Width = 175,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9.5f)
            };
            cmbDatabase.SelectedIndexChanged += (s, e) => LoadTablesForSelectedDatabase();

            Label lblTbl = new Label { Text = "MTEMP Table:", Location = new Point(268, 12), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            cmbTable = new ComboBox
            {
                Location = new Point(362, 9),
                Width = 285,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Consolas", 9.5f)
            };
            cmbTable.SelectedIndexChanged += (s, e) =>
            {
                AutoSuggestHeading();
                LoadTableData();
            };

            chkShowAllTables = new CheckBox
            {
                Text = "All Tables",
                Location = new Point(655, 11),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            chkShowAllTables.CheckedChanged += (s, e) => LoadTablesForSelectedDatabase();

            Label lblFilter = new Label { Text = "Filter:", Location = new Point(14, 48), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            cmbFilter = new ComboBox
            {
                Location = new Point(82, 45),
                Width = 305,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f)
            };
            cmbFilter.Items.AddRange(new object[]
            {
                "Absent / Wanting Only",
                "Absent / Wanting (Grouped: Col, Center, Reg, Paper)",
                "Absent / Wanting + EMS Present ('P')",
                "Missing Form SL Only",
                "With Form SL Only",
                "Marked Absent (status='abs')",
                "All Records (Top 1000)"
            });
            cmbFilter.SelectedIndex = 0;
            cmbFilter.SelectedIndexChanged += (s, e) => LoadTableData();

            Label lblSearch = new Label { Text = "Search:", Location = new Point(398, 48), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtSearch = new TextBox
            {
                Location = new Point(455, 45),
                Width = 225,
                Font = new Font("Segoe UI", 9.5f)
            };
            txtSearch.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    ApplyLocalSearchFilter();
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };
            txtSearch.TextChanged += (s, e) => ApplyLocalSearchFilter();

            btnLoad = new Button
            {
                Text = "🔄 Load / Refresh",
                Location = new Point(692, 42),
                Size = new Size(135, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnLoad.Click += (s, e) => LoadTableData();

            pnlTopConfig.Controls.AddRange(new Control[]
            {
                lblDb, cmbDatabase, lblTbl, cmbTable, chkShowAllTables,
                lblFilter, cmbFilter, lblSearch, txtSearch, btnLoad
            });

            // 2. Stats Bar
            pnlStatsBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 34,
                BackColor = Color.FromArgb(240, 253, 244)
            };
            pnlStatsBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            Label lblT1 = new Label { Text = "📊 Rows Loaded:", Location = new Point(14, 8), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            lblTotalVal = new Label { Text = "0", Location = new Point(122, 8), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.PrimaryDark };

            Label lblT2 = new Label { Text = "⚠️ Wanting/Absent:", Location = new Point(200, 8), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            lblWantingVal = new Label { Text = "0", Location = new Point(332, 8), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.SecondaryDark };

            Label lblT3 = new Label { Text = "📝 Missing Form SL:", Location = new Point(415, 8), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            lblMissingFormSlVal = new Label { Text = "0", Location = new Point(542, 8), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.ErrorRed };

            Label lblT4 = new Label { Text = "🚫 Marked 'abs':", Location = new Point(625, 8), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            lblAbsMarkedVal = new Label { Text = "0", Location = new Point(732, 8), AutoSize = true, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.PrimaryDark };

            pnlStatsBar.Controls.AddRange(new Control[]
            {
                lblT1, lblTotalVal, lblT2, lblWantingVal,
                lblT3, lblMissingFormSlVal, lblT4, lblAbsMarkedVal
            });

            // 3. Tab Control
            tabMain = new TabControl
            {
                Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            tabEntry = new TabPage("📝 Form SL & Absent Entry");
            tabPrintSheet = new TabPage("🖨️ Absent / Wanting Print Sheet (usp_AbsentWantingHTML)");
            tabMain.TabPages.Add(tabEntry);
            tabMain.TabPages.Add(tabPrintSheet);

            // --- TAB 1: Form SL & Absent Entry ---
            pnlQuickEntry = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.FromArgb(248, 250, 252),
                Padding = new Padding(10, 8, 10, 8)
            };
            pnlQuickEntry.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            Label lblQReg = new Label { Text = "Reg No:", Location = new Point(12, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            txtQuickReg = new TextBox { Location = new Point(66, 11), Width = 125, Font = new Font("Consolas", 9.5f) };

            Label lblQPap = new Label { Text = "Paper Code:", Location = new Point(200, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            txtQuickPap = new TextBox { Location = new Point(280, 11), Width = 78, Font = new Font("Consolas", 9.5f) };

            Label lblQFsl = new Label { Text = "Form SL:", Location = new Point(368, 14), AutoSize = true, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold), ForeColor = UITheme.PrimaryDark };
            txtQuickFormSl = new TextBox { Location = new Point(428, 11), Width = 125, MaxLength = 11, Font = new Font("Consolas", 9.5f, FontStyle.Bold) };
            txtQuickFormSl.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    BtnQuickSave_Click(null, null);
                    e.Handled = true;
                    e.SuppressKeyPress = true;
                }
            };

            btnQuickSave = new Button
            {
                Text = "💾 Update Form SL",
                Location = new Point(562, 9),
                Size = new Size(138, 30),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnQuickSave.Click += BtnQuickSave_Click;

            btnMarkAbsent = new Button
            {
                Text = "🚫 Mark 'abs'",
                Location = new Point(710, 9),
                Size = new Size(110, 30),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnMarkAbsent.Click += (s, e) => SetSelectedStatus("abs", true);

            btnClearAbsent = new Button
            {
                Text = "↩ Clear 'abs'",
                Location = new Point(828, 9),
                Size = new Size(110, 30),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnClearAbsent.Click += (s, e) => SetSelectedStatus("", false);

            btnExportGrid = new Button
            {
                Text = "📥 Export CSV",
                Location = new Point(946, 9),
                Size = new Size(112, 30),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            btnExportGrid.Click += BtnExportGrid_Click;

            pnlQuickEntry.Controls.AddRange(new Control[]
            {
                lblQReg, txtQuickReg, lblQPap, txtQuickPap, lblQFsl, txtQuickFormSl,
                btnQuickSave, btnMarkAbsent, btnClearAbsent, btnExportGrid
            });

            dgvAbsent = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                MultiSelect = true,
                EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
                ScrollBars = ScrollBars.Both
            };
            dgvAbsent.SelectionChanged += DgvAbsent_SelectionChanged;
            dgvAbsent.CellBeginEdit += DgvAbsent_CellBeginEdit;
            dgvAbsent.CellValueChanged += DgvAbsent_CellValueChanged;
            dgvAbsent.CellFormatting += DgvAbsent_CellFormatting;

            tabEntry.Controls.Add(dgvAbsent);
            tabEntry.Controls.Add(pnlQuickEntry);

            // --- TAB 2: Print Sheet ---
            pnlPrintTop = new Panel
            {
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 8)
            };
            pnlPrintTop.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            Label lblHeading = new Label { Text = "Heading:", Location = new Point(12, 14), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtHeading = new TextBox
            {
                Location = new Point(76, 11),
                Width = 270,
                Font = new Font("Segoe UI", 9.5f)
            };

            chkPrintEmsPresentOnly = new CheckBox
            {
                Text = "EMS Present ('P')",
                Location = new Point(354, 13),
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };

            btnGenerateHtml = new Button
            {
                Text = "⚡ Generate Absent Sheet",
                Location = new Point(485, 9),
                Size = new Size(175, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnGenerateHtml.Click += BtnGenerateHtml_Click;

            btnPrintSheet = new Button
            {
                Text = "🖨️ Print",
                Location = new Point(668, 9),
                Size = new Size(82, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Enabled = false
            };
            btnPrintSheet.Click += (s, e) =>
            {
                try
                {
                    TranscriptGenerator.ClearBrowserPrintHeadersAndFooters();
                    wbSheet.ShowPrintDialog();
                }
                catch (Exception ex) { MessageBox.Show("Print error: " + ex.Message); }
            };

            btnPrintPreviewSheet = new Button
            {
                Text = "👁️ Preview",
                Location = new Point(756, 9),
                Size = new Size(92, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Enabled = false
            };
            btnPrintPreviewSheet.Click += (s, e) =>
            {
                try
                {
                    TranscriptGenerator.ClearBrowserPrintHeadersAndFooters();
                    wbSheet.ShowPrintPreviewDialog();
                }
                catch (Exception ex) { MessageBox.Show("Preview error: " + ex.Message); }
            };

            btnOpenBrowserSheet = new Button
            {
                Text = "🌐 Browser",
                Location = new Point(854, 9),
                Size = new Size(92, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Enabled = false
            };
            btnOpenBrowserSheet.Click += (s, e) =>
            {
                if (!string.IsNullOrEmpty(currentHtmlPath) && File.Exists(currentHtmlPath))
                {
                    Process.Start(new ProcessStartInfo(currentHtmlPath) { UseShellExecute = true });
                }
            };

            btnSaveHtmlSheet = new Button
            {
                Text = "💾 Save HTML",
                Location = new Point(952, 9),
                Size = new Size(102, 30),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Enabled = false
            };
            btnSaveHtmlSheet.Click += BtnSaveHtmlSheet_Click;

            pnlPrintTop.Controls.AddRange(new Control[]
            {
                lblHeading, txtHeading, chkPrintEmsPresentOnly, btnGenerateHtml, btnPrintSheet,
                btnPrintPreviewSheet, btnOpenBrowserSheet, btnSaveHtmlSheet
            });

            wbSheet = new WebBrowser
            {
                Dock = DockStyle.Fill,
                AllowWebBrowserDrop = false,
                ScriptErrorsSuppressed = true
            };

            tabPrintSheet.Controls.Add(wbSheet);
            tabPrintSheet.Controls.Add(pnlPrintTop);

            // 4. Bottom Status & Close Bar
            pnlBottom = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 44,
                BackColor = Color.FromArgb(241, 245, 249),
                Padding = new Padding(12, 6, 12, 6)
            };
            pnlBottom.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.BorderColor });

            lblStatus = new Label
            {
                Text = "Select a database and mtemp table to begin.",
                Location = new Point(14, 13),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = UITheme.TextSecondary
            };

            btnClose = new Button
            {
                Text = "Close",
                Size = new Size(100, 30),
                Location = new Point(1140, 7),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            btnClose.Click += (s, e) => this.BeginInvoke(new Action(this.Close));

            pnlBottom.Controls.Add(lblStatus);
            pnlBottom.Controls.Add(btnClose);

            this.Controls.Add(tabMain);
            this.Controls.Add(pnlStatsBar);
            this.Controls.Add(pnlTopConfig);
            this.Controls.Add(pnlBottom);
        }

        private string BuildConnStrForSelectedDb()
        {
            SqlConnectionStringBuilder b = new SqlConnectionStringBuilder(baseConnectionString);
            if (cmbDatabase.SelectedItem != null)
            {
                b.InitialCatalog = cmbDatabase.SelectedItem.ToString();
            }
            return b.ConnectionString;
        }

        private static string QuoteIdentifier(string name)
        {
            return "[" + (name ?? "").Replace("]", "]]") + "]";
        }

        private static string QuoteSchemaTable(string schemaAndTable)
        {
            string s = (schemaAndTable ?? "").Trim();
            int dot = s.IndexOf('.');
            if (dot > 0)
            {
                string sch = s.Substring(0, dot).Trim('[', ']');
                string tbl = s.Substring(dot + 1).Trim('[', ']');
                return QuoteIdentifier(sch) + "." + QuoteIdentifier(tbl);
            }
            return QuoteIdentifier("dbo") + "." + QuoteIdentifier(s.Trim('[', ']'));
        }

        private void LoadDatabases()
        {
            try
            {
                cmbDatabase.Items.Clear();
                SqlConnectionStringBuilder b = new SqlConnectionStringBuilder(baseConnectionString);
                string defaultDb = b.InitialCatalog;
                b.InitialCatalog = "master";

                using (SqlConnection con = new SqlConnection(b.ConnectionString))
                {
                    con.Open();
                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT name FROM sys.databases WHERE database_id > 4 AND state_desc = 'ONLINE' ORDER BY name", con))
                    using (SqlDataReader rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            cmbDatabase.Items.Add(rdr.GetString(0));
                        }
                    }
                }

                // Prefer process_a if present (as requested), else defaultDb
                int idx = cmbDatabase.FindStringExact("process_a");
                if (idx < 0 && !string.IsNullOrEmpty(defaultDb))
                    idx = cmbDatabase.FindStringExact(defaultDb);
                if (idx < 0 && cmbDatabase.Items.Count > 0)
                    idx = 0;

                if (idx >= 0)
                    cmbDatabase.SelectedIndex = idx;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading databases:\n" + ex.Message, "Database Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LoadTablesForSelectedDatabase()
        {
            if (cmbDatabase.SelectedItem == null) return;
            try
            {
                cmbTable.Items.Clear();
                string filter = (chkShowAllTables != null && chkShowAllTables.Checked)
                    ? ""
                    : " AND TABLE_NAME LIKE '%mtemp%'";

                using (SqlConnection con = new SqlConnection(BuildConnStrForSelectedDb()))
                {
                    con.Open();
                    string sql = "SELECT TABLE_SCHEMA + '.' + TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'" + filter + " ORDER BY TABLE_NAME";
                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    using (SqlDataReader rdr = cmd.ExecuteReader())
                    {
                        while (rdr.Read())
                        {
                            cmbTable.Items.Add(rdr.GetString(0));
                        }
                    }
                }

                if (cmbTable.Items.Count > 0)
                {
                    int prefIdx = cmbTable.FindStringExact("dbo.mtemp_bedhons_1y2s_24");
                    if (prefIdx < 0) prefIdx = cmbTable.FindStringExact("dbo.mtemp_bedhons_2y4s_24");
                    if (prefIdx < 0) prefIdx = cmbTable.FindStringExact("dbo.mtemp");
                    cmbTable.SelectedIndex = prefIdx >= 0 ? prefIdx : 0;
                }
                else
                {
                    dtRecords = new DataTable();
                    dgvAbsent.DataSource = null;
                    lblStatus.Text = "No matching mtemp tables found in '" + cmbDatabase.SelectedItem + "'.";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading tables from '" + cmbDatabase.SelectedItem + "':\n" + ex.Message, "Table Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void AutoSuggestHeading()
        {
            if (cmbTable.SelectedItem == null) return;
            string tbl = cmbTable.SelectedItem.ToString();
            int dot = tbl.IndexOf('.');
            if (dot >= 0) tbl = tbl.Substring(dot + 1);
            txtHeading.Text = tbl.Replace("mtemp_", "").Replace("_", " ") + " Absent / Wanting List";
        }

        private void LoadTableData()
        {
            if (cmbDatabase.SelectedItem == null || cmbTable.SelectedItem == null) return;
            isLoadingData = true;
            try
            {
                dgvAbsent.CellValueChanged -= DgvAbsent_CellValueChanged;

                string rawTable = cmbTable.SelectedItem.ToString();
                string quotedTable = QuoteSchemaTable(rawTable);

                using (SqlConnection con = new SqlConnection(BuildConnStrForSelectedDb()))
                {
                    con.Open();

                    // Inspect available columns in selected mtemp table
                    HashSet<string> cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    string tblOnly = rawTable.Contains(".") ? rawTable.Substring(rawTable.IndexOf('.') + 1) : rawTable;
                    using (SqlCommand cmdCols = new SqlCommand(
                        "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = @tn", con))
                    {
                        cmdCols.Parameters.AddWithValue("@tn", tblOnly);
                        using (SqlDataReader rdr = cmdCols.ExecuteReader())
                        {
                            while (rdr.Read()) cols.Add(rdr.GetString(0));
                        }
                    }

                    hasCcode = cols.Contains("c_code");
                    hasMarks1 = cols.Contains("marks1");
                    hasStatus = cols.Contains("status");
                    hasFormSl = cols.Contains("form_sl");

                    List<string> selectCols = new List<string>();
                    string[] preferred = new string[]
                    {
                        "reg_no", "exm_roll", "pap_code", "col_code", "c_code",
                        "form_sl", "marks1", "status", "eb_no", "sl_no", "semester", "year", "exm_code"
                    };
                    foreach (string c in preferred)
                    {
                        if (cols.Contains(c)) selectCols.Add(QuoteIdentifier(c));
                    }
                    if (selectCols.Count == 0) selectCols.Add("*");

                    int filterIdx = cmbFilter != null ? cmbFilter.SelectedIndex : 0;
                    string sql = "";

                    if (filterIdx == 1 || filterIdx == 2)
                    {
                        // Grouped wanting queries (all absent/wanting or ems_present = 'P')
                        bool emsOnly = (filterIdx == 2);
                        if (emsOnly && !cols.Contains("ems_present"))
                        {
                            MessageBox.Show("Column 'ems_present' does not exist in table " + rawTable + ".", "Column Missing", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            dtRecords = new DataTable();
                            dgvAbsent.DataSource = dtRecords;
                            UpdateStats();
                            return;
                        }

                        string colSel = cols.Contains("col_code") ? "col_code" : "''";
                        string cSel = cols.Contains("c_code") ? "c_code" : "''";
                        string fslExpr = cols.Contains("form_sl") ? "MAX(ISNULL(form_sl, '')) AS [form_sl]" : "'' AS [form_sl]";

                        List<string> grpCols = new List<string>();
                        if (cols.Contains("col_code")) grpCols.Add("col_code");
                        if (cols.Contains("c_code")) grpCols.Add("c_code");
                        if (cols.Contains("reg_no")) grpCols.Add("reg_no");
                        if (cols.Contains("pap_code")) grpCols.Add("pap_code");
                        string grpBy = grpCols.Count > 0 ? " GROUP BY " + string.Join(", ", grpCols.ToArray()) : "";
                        string orderExpr = grpCols.Count > 0 ? string.Join(", ", grpCols.ToArray()) : "reg_no";

                        string whereGrouped = (hasMarks1 && hasStatus)
                            ? " WHERE (marks1 = -999 OR marks1 IS NULL) AND (status <> 'abs' OR status IS NULL)" + (emsOnly ? " AND ems_present = 'P'" : "")
                            : (emsOnly ? " WHERE ems_present = 'P'" : "");

                        sql = string.Format(
                            "SELECT ROW_NUMBER() OVER (ORDER BY {0}) AS [no], {1} AS [col_code], {2} AS [c_code], reg_no, pap_code, {3} FROM {4}{5}{6} ORDER BY {7}",
                            orderExpr,
                            colSel,
                            cSel,
                            fslExpr,
                            quotedTable,
                            whereGrouped,
                            grpBy,
                            cols.Contains("col_code") ? "col_code, reg_no, pap_code" : orderExpr);
                    }
                    else
                    {
                        string where = "";
                        string topClause = "";

                        if (filterIdx == 0 && hasMarks1 && hasStatus)
                        {
                            where = " WHERE (marks1 = -999 OR marks1 IS NULL) AND (status <> 'abs' OR status IS NULL)";
                        }
                        else if (filterIdx == 3 && hasFormSl)
                        {
                            where = " WHERE form_sl IS NULL OR LTRIM(RTRIM(form_sl)) = ''";
                        }
                        else if (filterIdx == 4 && hasFormSl)
                        {
                            where = " WHERE form_sl IS NOT NULL AND LTRIM(RTRIM(form_sl)) <> ''";
                        }
                        else if (filterIdx == 5 && hasStatus)
                        {
                            where = " WHERE status = 'abs'";
                        }
                        else if (filterIdx == 6)
                        {
                            topClause = "TOP 1000 ";
                        }

                        string orderBy = "";
                        if (cols.Contains("col_code") && cols.Contains("reg_no") && cols.Contains("pap_code"))
                            orderBy = " ORDER BY col_code, reg_no, pap_code";
                        else if (cols.Contains("reg_no"))
                            orderBy = " ORDER BY reg_no";

                        sql = "SELECT " + topClause + string.Join(", ", selectCols.ToArray()) + " FROM " + quotedTable + where + orderBy;
                    }

                    dtRecords = new DataTable();
                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.CommandTimeout = 120;
                        using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dtRecords);
                        }
                    }
                }

                dgvAbsent.DataSource = dtRecords;
                ConfigureGrid();
                UITheme.StyleDataGridView(dgvAbsent);
                ApplyLocalSearchFilter();
                UpdateStats();

                lblStatus.Text = string.Format("Loaded {0:N0} row(s) from [{1}].{2}", dtRecords.Rows.Count, cmbDatabase.SelectedItem, rawTable);
                dgvAbsent.CellValueChanged += DgvAbsent_CellValueChanged;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading table data:\n" + ex.Message, "Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                isLoadingData = false;
            }
        }

        private void ConfigureGrid()
        {
            if (dgvAbsent.Columns.Count == 0) return;

            foreach (DataGridViewColumn col in dgvAbsent.Columns)
            {
                bool editable = string.Equals(col.Name, "form_sl", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(col.Name, "status", StringComparison.OrdinalIgnoreCase);
                col.ReadOnly = !editable;
            }

            if (dgvAbsent.Columns["no"] != null) { dgvAbsent.Columns["no"].HeaderText = "No"; dgvAbsent.Columns["no"].Width = 55; }
            if (dgvAbsent.Columns["reg_no"] != null) { dgvAbsent.Columns["reg_no"].HeaderText = "Reg No"; dgvAbsent.Columns["reg_no"].Width = 115; }
            if (dgvAbsent.Columns["exm_roll"] != null) { dgvAbsent.Columns["exm_roll"].HeaderText = "Exam Roll"; dgvAbsent.Columns["exm_roll"].Width = 115; }
            if (dgvAbsent.Columns["pap_code"] != null) { dgvAbsent.Columns["pap_code"].HeaderText = "Paper Code"; dgvAbsent.Columns["pap_code"].Width = 85; }
            if (dgvAbsent.Columns["col_code"] != null) { dgvAbsent.Columns["col_code"].HeaderText = "College"; dgvAbsent.Columns["col_code"].Width = 72; }
            if (dgvAbsent.Columns["c_code"] != null) { dgvAbsent.Columns["c_code"].HeaderText = "Center"; dgvAbsent.Columns["c_code"].Width = 72; }
            if (dgvAbsent.Columns["form_sl"] != null)
            {
                dgvAbsent.Columns["form_sl"].HeaderText = "Form SL (Edit)";
                dgvAbsent.Columns["form_sl"].Width = 125;
                ((DataGridViewTextBoxColumn)dgvAbsent.Columns["form_sl"]).MaxInputLength = 11;
            }
            if (dgvAbsent.Columns["marks1"] != null) { dgvAbsent.Columns["marks1"].HeaderText = "Marks1"; dgvAbsent.Columns["marks1"].Width = 72; }
            if (dgvAbsent.Columns["status"] != null) { dgvAbsent.Columns["status"].HeaderText = "Status"; dgvAbsent.Columns["status"].Width = 75; }
            if (dgvAbsent.Columns["eb_no"] != null) { dgvAbsent.Columns["eb_no"].HeaderText = "EB No"; dgvAbsent.Columns["eb_no"].Width = 75; }
            if (dgvAbsent.Columns["sl_no"] != null) { dgvAbsent.Columns["sl_no"].HeaderText = "SL No"; dgvAbsent.Columns["sl_no"].Width = 65; }
            if (dgvAbsent.Columns["semester"] != null) { dgvAbsent.Columns["semester"].HeaderText = "Sem"; dgvAbsent.Columns["semester"].Width = 50; }
            if (dgvAbsent.Columns["year"] != null) { dgvAbsent.Columns["year"].HeaderText = "Year"; dgvAbsent.Columns["year"].Width = 60; }
            if (dgvAbsent.Columns["exm_code"] != null) { dgvAbsent.Columns["exm_code"].HeaderText = "Exam"; dgvAbsent.Columns["exm_code"].Width = 65; }
        }

        private void ApplyLocalSearchFilter()
        {
            if (dtRecords == null || dtRecords.Columns.Count == 0) return;
            string q = txtSearch != null ? txtSearch.Text.Trim().Replace("'", "''") : "";
            if (string.IsNullOrEmpty(q))
            {
                dtRecords.DefaultView.RowFilter = string.Empty;
                return;
            }

            List<string> parts = new List<string>();
            string[] searchCols = new string[] { "reg_no", "exm_roll", "pap_code", "col_code", "c_code", "form_sl", "status" };
            foreach (string c in searchCols)
            {
                if (dtRecords.Columns.Contains(c))
                    parts.Add(string.Format("CONVERT({0}, 'System.String') LIKE '%{1}%'", c, q));
            }
            dtRecords.DefaultView.RowFilter = parts.Count > 0 ? string.Join(" OR ", parts.ToArray()) : string.Empty;
        }

        private void UpdateStats()
        {
            if (dtRecords == null) return;
            int total = dtRecords.Rows.Count;
            int wanting = 0;
            int missingFsl = 0;
            int absMarked = 0;

            bool colHasStatus = dtRecords.Columns.Contains("status");
            bool colHasFormSl = dtRecords.Columns.Contains("form_sl");
            bool colHasMarks1 = dtRecords.Columns.Contains("marks1");
            bool isGroupedWanting = (cmbFilter != null && (cmbFilter.SelectedIndex == 1 || cmbFilter.SelectedIndex == 2));

            foreach (DataRow r in dtRecords.Rows)
            {
                if (r.RowState == DataRowState.Deleted) continue;
                string st = colHasStatus && r["status"] != DBNull.Value ? r["status"].ToString().Trim() : "";
                string fsl = colHasFormSl && r["form_sl"] != DBNull.Value ? r["form_sl"].ToString().Trim() : "";
                bool isMissingMk = colHasMarks1 && (r["marks1"] == DBNull.Value || Convert.ToDouble(r["marks1"]) == -999);

                if (string.Equals(st, "abs", StringComparison.OrdinalIgnoreCase))
                    absMarked++;
                else if (isMissingMk || isGroupedWanting)
                    wanting++;

                if (string.IsNullOrEmpty(fsl))
                    missingFsl++;
            }

            lblTotalVal.Text = total.ToString("N0");
            lblWantingVal.Text = wanting.ToString("N0");
            lblMissingFormSlVal.Text = missingFsl.ToString("N0");
            lblAbsMarkedVal.Text = absMarked.ToString("N0");
        }

        private void DgvAbsent_SelectionChanged(object sender, EventArgs e)
        {
            if (dgvAbsent.CurrentRow == null) return;
            DataRowView drv = dgvAbsent.CurrentRow.DataBoundItem as DataRowView;
            if (drv == null) return;
            DataRow dr = drv.Row;

            if (dr.Table.Columns.Contains("reg_no"))
                txtQuickReg.Text = dr["reg_no"] != DBNull.Value ? dr["reg_no"].ToString().Trim() : "";
            if (dr.Table.Columns.Contains("pap_code"))
                txtQuickPap.Text = dr["pap_code"] != DBNull.Value ? dr["pap_code"].ToString().Trim() : "";
            if (dr.Table.Columns.Contains("form_sl"))
                txtQuickFormSl.Text = dr["form_sl"] != DBNull.Value ? dr["form_sl"].ToString().Trim() : "";
        }

        private void DgvAbsent_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                object v = dgvAbsent.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                currentCellPrevVal = (v != null && v != DBNull.Value) ? v.ToString() : "";
            }
        }

        private void DgvAbsent_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (isLoadingData || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            string colName = dgvAbsent.Columns[e.ColumnIndex].Name;
            if (!string.Equals(colName, "form_sl", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(colName, "status", StringComparison.OrdinalIgnoreCase))
                return;

            DataGridViewRow gridRow = dgvAbsent.Rows[e.RowIndex];
            DataRowView drv = gridRow.DataBoundItem as DataRowView;
            if (drv == null) return;

            string newVal = gridRow.Cells[colName].Value != null ? gridRow.Cells[colName].Value.ToString().Trim() : "";
            if (!UpdateRowColumnInDb(drv.Row, colName, newVal))
            {
                isLoadingData = true;
                gridRow.Cells[colName].Value = currentCellPrevVal;
                isLoadingData = false;
            }
            else
            {
                UpdateStats();
                dgvAbsent.InvalidateRow(e.RowIndex);
            }
        }

        private bool UpdateRowColumnInDb(DataRow dr, string colName, string newValue)
        {
            if (cmbTable.SelectedItem == null || dr == null) return false;
            try
            {
                string quotedTable = QuoteSchemaTable(cmbTable.SelectedItem.ToString());
                string reg = dr.Table.Columns.Contains("reg_no") && dr["reg_no"] != DBNull.Value ? dr["reg_no"].ToString().Trim() : "";
                string pap = dr.Table.Columns.Contains("pap_code") && dr["pap_code"] != DBNull.Value ? dr["pap_code"].ToString().Trim() : "";

                if (string.IsNullOrEmpty(reg))
                {
                    MessageBox.Show("Cannot update row: reg_no is empty.", "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                using (SqlConnection con = new SqlConnection(BuildConnStrForSelectedDb()))
                {
                    con.Open();
                    string sql = "UPDATE " + quotedTable + " SET " + QuoteIdentifier(colName) + " = @val WHERE reg_no = @reg";
                    if (!string.IsNullOrEmpty(pap) && dr.Table.Columns.Contains("pap_code"))
                    {
                        sql += " AND pap_code = @pap";
                    }

                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@val", string.IsNullOrEmpty(newValue) ? (object)DBNull.Value : newValue);
                        cmd.Parameters.AddWithValue("@reg", reg);
                        if (!string.IsNullOrEmpty(pap) && dr.Table.Columns.Contains("pap_code"))
                            cmd.Parameters.AddWithValue("@pap", pap);
                        int affected = cmd.ExecuteNonQuery();
                        lblStatus.Text = string.Format("Updated {0}='{1}' for Reg {2} ({3} row(s) affected).", colName, newValue, reg, affected);
                        return affected > 0;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database update failed:\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void BtnQuickSave_Click(object sender, EventArgs e)
        {
            if (cmbTable.SelectedItem == null) return;
            string reg = txtQuickReg.Text.Trim();
            string pap = txtQuickPap.Text.Trim();
            string fsl = txtQuickFormSl.Text.Trim();

            if (string.IsNullOrEmpty(reg))
            {
                MessageBox.Show("Please enter or select a Registration Number.", "Reg No Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtQuickReg.Focus();
                return;
            }

            try
            {
                string quotedTable = QuoteSchemaTable(cmbTable.SelectedItem.ToString());
                using (SqlConnection con = new SqlConnection(BuildConnStrForSelectedDb()))
                {
                    con.Open();
                    string sql = "UPDATE " + quotedTable + " SET [form_sl] = @fsl WHERE reg_no = @reg";
                    if (!string.IsNullOrEmpty(pap)) sql += " AND pap_code = @pap";

                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@fsl", string.IsNullOrEmpty(fsl) ? (object)DBNull.Value : fsl);
                        cmd.Parameters.AddWithValue("@reg", reg);
                        if (!string.IsNullOrEmpty(pap)) cmd.Parameters.AddWithValue("@pap", pap);
                        int affected = cmd.ExecuteNonQuery();

                        if (affected == 0)
                        {
                            MessageBox.Show(string.Format("No matching row found for Reg '{0}'{1}.", reg, string.IsNullOrEmpty(pap) ? "" : " and Paper '" + pap + "'"),
                                "Not Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                    }
                }

                // Update matching row(s) in DataTable and advance selection to next row
                isLoadingData = true;
                foreach (DataRow r in dtRecords.Rows)
                {
                    if (r.RowState == DataRowState.Deleted) continue;
                    string rReg = r.Table.Columns.Contains("reg_no") && r["reg_no"] != DBNull.Value ? r["reg_no"].ToString().Trim() : "";
                    string rPap = r.Table.Columns.Contains("pap_code") && r["pap_code"] != DBNull.Value ? r["pap_code"].ToString().Trim() : "";
                    if (rReg == reg && (string.IsNullOrEmpty(pap) || rPap == pap))
                    {
                        if (r.Table.Columns.Contains("form_sl")) r["form_sl"] = fsl;
                    }
                }
                isLoadingData = false;

                UpdateStats();
                lblStatus.Text = string.Format("Saved Form SL '{0}' for Reg {1} (Paper {2}).", fsl, reg, pap);

                if (dgvAbsent.CurrentRow != null && dgvAbsent.CurrentRow.Index + 1 < dgvAbsent.RowCount)
                {
                    int nextIdx = dgvAbsent.CurrentRow.Index + 1;
                    dgvAbsent.ClearSelection();
                    dgvAbsent.Rows[nextIdx].Selected = true;
                    dgvAbsent.CurrentCell = dgvAbsent.Rows[nextIdx].Cells[0];
                    txtQuickFormSl.Focus();
                    txtQuickFormSl.SelectAll();
                }
            }
            catch (Exception ex)
            {
                isLoadingData = false;
                MessageBox.Show("Error saving Form SL:\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void SetSelectedStatus(string newStatus, bool markAbsentMarks)
        {
            if (dgvAbsent.SelectedRows.Count == 0 || cmbTable.SelectedItem == null)
            {
                MessageBox.Show("Please select one or more rows first.", "No Selection", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try
            {
                string quotedTable = QuoteSchemaTable(cmbTable.SelectedItem.ToString());
                int updatedCount = 0;

                using (SqlConnection con = new SqlConnection(BuildConnStrForSelectedDb()))
                {
                    con.Open();
                    isLoadingData = true;
                    foreach (DataGridViewRow gridRow in dgvAbsent.SelectedRows)
                    {
                        DataRowView drv = gridRow.DataBoundItem as DataRowView;
                        if (drv == null) continue;
                        DataRow dr = drv.Row;
                        string reg = dr.Table.Columns.Contains("reg_no") && dr["reg_no"] != DBNull.Value ? dr["reg_no"].ToString().Trim() : "";
                        string pap = dr.Table.Columns.Contains("pap_code") && dr["pap_code"] != DBNull.Value ? dr["pap_code"].ToString().Trim() : "";
                        if (string.IsNullOrEmpty(reg)) continue;

                        string sql = "UPDATE " + quotedTable + " SET [status] = @st" +
                                     (markAbsentMarks && hasMarks1 ? ", [marks1] = -999" : "") +
                                     " WHERE reg_no = @reg" +
                                     (!string.IsNullOrEmpty(pap) ? " AND pap_code = @pap" : "");

                        using (SqlCommand cmd = new SqlCommand(sql, con))
                        {
                            cmd.Parameters.AddWithValue("@st", string.IsNullOrEmpty(newStatus) ? (object)DBNull.Value : newStatus);
                            cmd.Parameters.AddWithValue("@reg", reg);
                            if (!string.IsNullOrEmpty(pap)) cmd.Parameters.AddWithValue("@pap", pap);
                            updatedCount += cmd.ExecuteNonQuery();
                        }

                        if (hasStatus) dr["status"] = string.IsNullOrEmpty(newStatus) ? (object)DBNull.Value : newStatus;
                        if (markAbsentMarks && hasMarks1) dr["marks1"] = -999;
                    }
                    isLoadingData = false;
                }

                UpdateStats();
                dgvAbsent.Invalidate();
                lblStatus.Text = string.Format("Updated status to '{0}' for {1} row(s).", string.IsNullOrEmpty(newStatus) ? "(cleared)" : newStatus, updatedCount);
            }
            catch (Exception ex)
            {
                isLoadingData = false;
                MessageBox.Show("Error updating absent status:\n" + ex.Message, "Update Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void DgvAbsent_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= dgvAbsent.Rows.Count) return;
            DataRowView drv = dgvAbsent.Rows[e.RowIndex].DataBoundItem as DataRowView;
            if (drv == null) return;
            DataRow dr = drv.Row;

            string colName = dgvAbsent.Columns[e.ColumnIndex].Name;
            if (string.Equals(colName, "form_sl", StringComparison.OrdinalIgnoreCase))
            {
                string val = e.Value != null && e.Value != DBNull.Value ? e.Value.ToString().Trim() : "";
                if (string.IsNullOrEmpty(val))
                {
                    e.CellStyle.BackColor = Color.FromArgb(255, 247, 237);
                }
                else
                {
                    e.CellStyle.BackColor = Color.FromArgb(220, 252, 231);
                    e.CellStyle.ForeColor = Color.FromArgb(6, 95, 70);
                }
            }
            else if (dr.Table != null && dr.Table.Columns.Contains("status") && dr["status"] != DBNull.Value && string.Equals(dr["status"].ToString().Trim(), "abs", StringComparison.OrdinalIgnoreCase))
            {
                e.CellStyle.BackColor = Color.FromArgb(254, 242, 242);
                e.CellStyle.ForeColor = UITheme.ErrorRed;
            }
        }

        private void BtnGenerateHtml_Click(object sender, EventArgs e)
        {
            if (cmbDatabase.SelectedItem == null || cmbTable.SelectedItem == null)
            {
                MessageBox.Show("Please select a database and mtemp table first.", "Selection Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            string rawTable = cmbTable.SelectedItem.ToString();
            string heading = string.IsNullOrEmpty(txtHeading.Text.Trim()) ? rawTable + " Absent List" : txtHeading.Text.Trim();
            bool emsPresentOnly = (chkPrintEmsPresentOnly != null && chkPrintEmsPresentOnly.Checked);

            try
            {
                string html = GenerateAbsentWantingHtml(BuildConnStrForSelectedDb(), rawTable, heading, emsPresentOnly);
                if (string.IsNullOrEmpty(html))
                {
                    MessageBox.Show("No absent/wanting records found in " + rawTable + ".", "Empty Report", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                string dir = TranscriptGenerator.GetSafeReportsDirectory();
                string safeName = rawTable.Replace(".", "_").Replace("[", "").Replace("]", "");
                currentHtmlPath = Path.Combine(dir, string.Format("Absent_Wanting_{0}_{1}.html", safeName, DateTime.Now.ToString("yyyyMMdd_HHmmss")));
                File.WriteAllText(currentHtmlPath, html, Encoding.UTF8);

                wbSheet.Navigate(currentHtmlPath);
                btnPrintSheet.Enabled = true;
                btnPrintPreviewSheet.Enabled = true;
                btnOpenBrowserSheet.Enabled = true;
                btnSaveHtmlSheet.Enabled = true;

                lblStatus.Text = "Generated Absent/Wanting HTML sheet: " + Path.GetFileName(currentHtmlPath);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error generating Absent/Wanting HTML sheet:\n" + ex.Message, "Report Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static string GenerateAbsentWantingHtml(string connStr, string tableName, string heading, bool emsPresentOnly = false)
        {
            using (SqlConnection con = new SqlConnection(connStr))
            {
                con.Open();

                // 1. Prefer dbo.usp_AbsentWantingHTML if it exists in the target database (when not filtering by ems_present='P')
                bool hasProc = false;
                if (!emsPresentOnly)
                {
                    using (SqlCommand cmdChk = new SqlCommand("SELECT OBJECT_ID('dbo.usp_AbsentWantingHTML', 'P')", con))
                    {
                        object obj = cmdChk.ExecuteScalar();
                        hasProc = (obj != null && obj != DBNull.Value);
                    }
                }

                if (hasProc)
                {
                    using (SqlCommand cmdProc = new SqlCommand("dbo.usp_AbsentWantingHTML", con))
                    {
                        cmdProc.CommandType = CommandType.StoredProcedure;
                        cmdProc.CommandTimeout = 120;
                        cmdProc.Parameters.AddWithValue("@table_name", tableName);
                        cmdProc.Parameters.AddWithValue("@heading", heading);
                        object res = cmdProc.ExecuteScalar();
                        if (res != null && res != DBNull.Value)
                        {
                            return res.ToString();
                        }
                    }
                }

                // 2. Fallback (or emsPresentOnly): build the exact same compact print-ready HTML directly in C#
                string quotedTable = QuoteSchemaTable(tableName);
                string tblOnly = tableName.Contains(".") ? tableName.Substring(tableName.IndexOf('.') + 1).Trim('[', ']') : tableName.Trim('[', ']');

                HashSet<string> cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                using (SqlCommand cmdCols = new SqlCommand("SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = @tn", con))
                {
                    cmdCols.Parameters.AddWithValue("@tn", tblOnly);
                    using (SqlDataReader rdr = cmdCols.ExecuteReader())
                    {
                        while (rdr.Read()) cols.Add(rdr.GetString(0));
                    }
                }

                string cCodeExpr = cols.Contains("c_code") ? "ISNULL(CAST(c_code AS NVARCHAR(50)), '')" : "''";
                string colCodeExpr = cols.Contains("col_code") ? "ISNULL(CAST(col_code AS NVARCHAR(50)), '')" : "''";
                string fslExpr = cols.Contains("form_sl") ? "MAX(ISNULL(CAST(form_sl AS NVARCHAR(30)), ''))" : "''";
                string where = (cols.Contains("marks1") && cols.Contains("status"))
                    ? "WHERE (marks1 = -999 OR marks1 IS NULL) AND (status <> 'abs' OR status IS NULL)"
                    : "WHERE 1=1";
                if (emsPresentOnly && cols.Contains("ems_present"))
                {
                    where += " AND ems_present = 'P'";
                }

                string sql = string.Format(
                    "SELECT {0} AS col_code, {1} AS c_code, CAST(reg_no AS NVARCHAR(30)) AS reg_no, CAST(pap_code AS NVARCHAR(30)) AS pap_code, {2} AS form_sl FROM {3} {4} GROUP BY {0}, {1}, reg_no, pap_code ORDER BY {0}, {1}, reg_no, pap_code",
                    colCodeExpr, cCodeExpr, fslExpr, quotedTable, where);

                DataTable dt = new DataTable();
                using (SqlCommand cmd = new SqlCommand(sql, con))
                using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                {
                    cmd.CommandTimeout = 120;
                    da.Fill(dt);
                }

                if (dt.Rows.Count == 0) return "";

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("<html><head><meta charset=\"UTF-8\"><title></title>");
                sb.AppendLine("<style>");
                sb.AppendLine("body { font-family: Arial, sans-serif; font-size: 11px; margin: 12px; }");
                sb.AppendLine(".container { max-width: 700px; margin: 0 auto; }");
                sb.AppendLine("h2 { text-align: center; margin: 0 0 2px 0; font-size: 16px; }");
                sb.AppendLine(".sub { text-align: center; margin: 0 0 14px 0; font-size: 11px; color:#555; }");
                sb.AppendLine("table { border-collapse: collapse; width: 100%; }");
                sb.AppendLine("th, td { border: 1px solid #999; padding: 2px 8px; text-align: center; }");
                sb.AppendLine("th { background-color: #f0f0f0; }");
                sb.AppendLine("th.sl, td.sl { width: 30px; }");
                sb.AppendLine("th.reg, td.reg { width: 100px; }");
                sb.AppendLine("th.pap, td.pap { width: 80px; }");
                sb.AppendLine("th.formsl, td.formsl { width: 70px; }");
                sb.AppendLine("tr { page-break-inside: avoid; }");
                sb.AppendLine("td.grouphead { text-align: left; font-weight: bold; background: #fafafa; padding-top: 10px; }");
                sb.AppendLine("thead { display: table-header-group; }");
                sb.AppendLine("tfoot { display: table-footer-group; }");
                sb.AppendLine("tfoot td { text-align: left; border: none; padding-top: 24px; font-size: 11px; }");
                sb.AppendLine("</style></head><body><div class=\"container\">");
                sb.AppendFormat("<h2>{0}</h2>\r\n", System.Net.WebUtility.HtmlEncode(heading));
                sb.AppendFormat("<div class=\"sub\">Total Absent/Wanting: {0} &nbsp;|&nbsp; Generated: {1}</div>\r\n",
                    dt.Rows.Count, DateTime.Now.ToString("dd MMM yyyy HH:mm:ss"));
                sb.AppendLine("<table><thead><tr><th class=\"sl\">SL</th><th class=\"reg\">Reg No</th><th class=\"pap\">Paper Code</th><th class=\"formsl\">Form SL</th></tr></thead>");
                sb.AppendLine("<tfoot><tr><td colspan=\"4\">Signature of Invigilator: ________________________ &nbsp;&nbsp;&nbsp;&nbsp; Signature of Center-in-Charge: ________________________</td></tr></tfoot>");
                sb.AppendLine("<tbody>");

                string lastGroup = null;
                int sl = 0;
                foreach (DataRow r in dt.Rows)
                {
                    string grp = (r["col_code"].ToString()) + "|" + (r["c_code"].ToString());
                    if (grp != lastGroup)
                    {
                        lastGroup = grp;
                        sl = 0;
                        sb.AppendFormat("<tr><td colspan=\"4\" class=\"grouphead\">College: {0} &nbsp;|&nbsp; Center: {1}</td></tr>\r\n",
                            System.Net.WebUtility.HtmlEncode(r["col_code"].ToString()),
                            System.Net.WebUtility.HtmlEncode(r["c_code"].ToString()));
                    }
                    sl++;
                    string fsl = r["form_sl"].ToString().Trim();
                    sb.AppendFormat("<tr><td class=\"sl\">{0}</td><td class=\"reg\">{1}</td><td class=\"pap\">{2}</td><td class=\"formsl\">{3}</td></tr>\r\n",
                        sl,
                        System.Net.WebUtility.HtmlEncode(r["reg_no"].ToString()),
                        System.Net.WebUtility.HtmlEncode(r["pap_code"].ToString()),
                        string.IsNullOrEmpty(fsl) ? "&nbsp;" : System.Net.WebUtility.HtmlEncode(fsl));
                }
                sb.AppendLine("</tbody></table></div></body></html>");
                return sb.ToString();
            }
        }

        private void BtnExportGrid_Click(object sender, EventArgs e)
        {
            if (dtRecords == null || dtRecords.DefaultView.Count == 0)
            {
                MessageBox.Show("No rows to export.", "Empty", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Export Filtered Absent / Wanting List";
                sfd.Filter = "CSV (Comma delimited) (*.csv)|*.csv";
                string tbl = cmbTable.SelectedItem != null ? cmbTable.SelectedItem.ToString().Replace(".", "_") : "mtemp";
                sfd.FileName = tbl + "_absent_wanting.csv";
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    DataTable dtExport = dtRecords.DefaultView.ToTable();
                    Database.ExportDataTableToCsv(dtExport, sfd.FileName);
                    MessageBox.Show(string.Format("Exported {0:N0} rows to:\n{1}", dtExport.Rows.Count, sfd.FileName),
                        "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }

        private void BtnSaveHtmlSheet_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrEmpty(currentHtmlPath) || !File.Exists(currentHtmlPath)) return;
            using (SaveFileDialog sfd = new SaveFileDialog())
            {
                sfd.Title = "Save Absent/Wanting HTML Sheet";
                sfd.Filter = "HTML File (*.html)|*.html";
                sfd.FileName = Path.GetFileName(currentHtmlPath);
                if (sfd.ShowDialog(this) == DialogResult.OK)
                {
                    File.Copy(currentHtmlPath, sfd.FileName, true);
                    MessageBox.Show("Saved HTML file to:\n" + sfd.FileName, "Saved", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        }
    }
}
