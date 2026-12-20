using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace NU_Solver
{
    public class McqSolveForm : Form
    {
        public string filename = "";
        public string username = "";
        private Form caller;
        private bool isReturningToCaller = false;
        private bool isLoadingGrid = false;
        private string currentCellBeforeEdit = "";

        private DataTable dt = new DataTable();
        private Dictionary<string, McqAnswerKey> answerKeys = new Dictionary<string, McqAnswerKey>(StringComparer.OrdinalIgnoreCase);

        private Panel pnlTopStatsBar;
        private Panel pnlToolbar;
        private Panel pnlShortcutBar;
        private myDataGridView dataGridView1;

        private Label lblTotalRowsVal;
        private Label lblErrorRowsVal;
        private Label lblCleanRowsVal;
        private Label lblMultiMarkVal;
        private Label lblScoredVal;
        private Label lblAccuracyVal;

        private ComboBox cmbFileSelector;
        private ComboBox cmbFilterMode;
        private Button btnNextError;
        private Button btnAnswerKey;
        private Button btnAddCourseAns;
        private Button btnCalcMarks;
        private Button btnSyncMcq;
        private Button btnExportExcel;
        private Button btnFinish;
        private Button btnRelease;
        private Button btnBack;

        private static readonly Font FontCellBold = new Font("Consolas", 10f, FontStyle.Bold);

        private static readonly HashSet<string> EditableColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "course_code", "roll_no", "reg_no", "col_code", "semester", "exm_year",
            "mca1", "mca2", "mca3", "mca4", "mca5", "mca6", "mca7", "mca8", "mca9", "mca10",
            "mca11", "mca12", "mca13", "mca14", "mca15", "mca16", "mca17", "mca18", "mca19", "mca20"
        };

        public McqSolveForm(string filename, string username, Form caller = null)
        {
            this.filename = filename ?? "";
            this.username = string.IsNullOrEmpty(username) ? "solver" : username;
            this.caller = caller;

            InitializeUi();
            UITheme.ApplyTheme(this, "MCQ Solving: " + this.filename + " (User: " + this.username + ")");
            this.Text = "NU MCQ Solver - " + this.filename;

            LoadAvailableMcqFiles();
            LoadMcqData();
        }

        private void InitializeUi()
        {
            this.Size = new Size(1340, 780);
            this.MinimumSize = new Size(1060, 620);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.WindowState = FormWindowState.Maximized;
            this.FormClosed += McqSolveForm_FormClosed;

            // 1. Top Stats Bar
            pnlTopStatsBar = new Panel
            {
                Name = "pnlTopStatsBar",
                Dock = DockStyle.Top,
                Height = 36,
                BackColor = Color.FromArgb(240, 253, 244),
                Padding = new Padding(12, 4, 12, 4)
            };
            pnlTopStatsBar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            Label lblTotalT = new Label { Text = "📊 Total:", AutoSize = true, Location = new Point(14, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblTotalRowsVal = new Label { Text = "0", AutoSize = true, Location = new Point(78, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.GreenHeader };

            Label lblErrT = new Label { Text = "⚠️ Errors:", AutoSize = true, Location = new Point(145, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblErrorRowsVal = new Label { Text = "0", AutoSize = true, Location = new Point(218, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.ErrorRed };

            Label lblCleanT = new Label { Text = "✨ Clean:", AutoSize = true, Location = new Point(285, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblCleanRowsVal = new Label { Text = "0", AutoSize = true, Location = new Point(352, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.GreenHeader };

            Label lblMultiT = new Label { Text = "✴️ Multi-Mark (*):", AutoSize = true, Location = new Point(425, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblMultiMarkVal = new Label { Text = "0", AutoSize = true, Location = new Point(545, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.SecondaryDark };

            Label lblScoredT = new Label { Text = "🎯 Scored:", AutoSize = true, Location = new Point(615, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblScoredVal = new Label { Text = "0", AutoSize = true, Location = new Point(690, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.Primary };

            Label lblAccT = new Label { Text = "📈 Progress:", AutoSize = true, Location = new Point(765, 8), Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.TextBlack };
            lblAccuracyVal = new Label { Text = "100.0%", AutoSize = true, Location = new Point(850, 8), Font = new Font("Segoe UI", 9.5f, FontStyle.Bold), ForeColor = UITheme.GreenHeader };

            pnlTopStatsBar.Controls.AddRange(new Control[]
            {
                lblTotalT, lblTotalRowsVal, lblErrT, lblErrorRowsVal,
                lblCleanT, lblCleanRowsVal, lblMultiT, lblMultiMarkVal,
                lblScoredT, lblScoredVal, lblAccT, lblAccuracyVal
            });

            // 2. Action Toolbar
            pnlToolbar = new Panel
            {
                Name = "pnlMcqToolbar",
                Dock = DockStyle.Top,
                Height = 48,
                BackColor = Color.White,
                Padding = new Padding(6, 6, 6, 6)
            };
            pnlToolbar.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 1, BackColor = UITheme.BorderColor });

            FlowLayoutPanel flowTools = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoScroll = false,
                BackColor = Color.Transparent
            };

            Label lblFile = new Label
            {
                Text = "File:",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = new Padding(2, 8, 2, 0)
            };

            cmbFileSelector = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Width = 132,
                Margin = new Padding(2, 5, 6, 0)
            };
            cmbFileSelector.SelectedIndexChanged += CmbFileSelector_SelectedIndexChanged;

            Label lblFilter = new Label
            {
                Text = "View:",
                AutoSize = true,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Margin = new Padding(2, 8, 2, 0)
            };

            cmbFilterMode = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 9f),
                Width = 108,
                Margin = new Padding(2, 5, 6, 0)
            };
            cmbFilterMode.Items.AddRange(new object[] { "All Rows", "Errors Only", "Multi-Mark (*) Only" });
            cmbFilterMode.SelectedIndex = 0;
            cmbFilterMode.SelectedIndexChanged += CmbFilterMode_SelectedIndexChanged;

            btnNextError = MakeToolbarButton("Next Error (+)", 108, UITheme.Secondary, Color.White);
            btnNextError.Click += (s, e) => JumpToNextError();

            btnAnswerKey = MakeToolbarButton("Answer Key", 96, UITheme.Primary, Color.White);
            btnAnswerKey.Click += (s, e) => OpenAnswerKeyDialog(false);

            btnAddCourseAns = MakeToolbarButton("+ Add Course Ans", 132, Color.FromArgb(37, 99, 235), Color.White);
            btnAddCourseAns.Click += (s, e) => OpenAnswerKeyDialog(true);

            btnCalcMarks = MakeToolbarButton("Calc Marks", 92, UITheme.PrimaryDark, Color.White);
            btnCalcMarks.Click += BtnCalcMarks_Click;

            btnSyncMcq = MakeToolbarButton("Sync to mcq", 102, Color.FromArgb(15, 118, 110), Color.White);
            btnSyncMcq.Click += BtnSyncMcq_Click;

            btnExportExcel = MakeToolbarButton("Export", 74, Color.FromArgb(71, 85, 105), Color.White);
            btnExportExcel.Click += BtnExportExcel_Click;

            btnFinish = MakeToolbarButton("Finish (/)", 84, Color.FromArgb(22, 163, 74), Color.White);
            btnFinish.Click += (s, e) => FinishFile();

            btnRelease = MakeToolbarButton("Release", 78, Color.FromArgb(217, 119, 6), Color.White);
            btnRelease.Click += (s, e) => ReleaseFile();

            btnBack = MakeToolbarButton("Back", 68, Color.FromArgb(100, 116, 139), Color.White);
            btnBack.Click += (s, e) => this.BeginInvoke(new Action(ReturnToCaller));

            flowTools.Controls.AddRange(new Control[]
            {
                lblFile, cmbFileSelector, lblFilter, cmbFilterMode,
                btnNextError, btnAnswerKey, btnAddCourseAns, btnCalcMarks, btnSyncMcq,
                btnExportExcel, btnFinish, btnRelease, btnBack
            });
            pnlToolbar.Controls.Add(flowTools);

            // 3. Bottom Shortcut Legend
            pnlShortcutBar = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 26,
                BackColor = Color.FromArgb(241, 245, 249)
            };
            pnlShortcutBar.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = UITheme.BorderColor });
            Label lblShortcuts = new Label
            {
                Text = "Shortcuts:  [Enter] Edit Cell   |   [+] Next Error   |   [-] Copy Prev Course/Col   |   [A] Toggle Errors Only   |   [E] Error Summary   |   [/] Finish File   |   [R] Release File",
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 0, 0),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Regular),
                ForeColor = UITheme.TextSecondary
            };
            pnlShortcutBar.Controls.Add(lblShortcuts);

            // 4. Main DataGridView
            dataGridView1 = new myDataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                CellBorderStyle = DataGridViewCellBorderStyle.Single,
                ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
                EditMode = DataGridViewEditMode.EditOnF2,
                ScrollBars = ScrollBars.Both
            };
            dataGridView1.KeyPress += DataGridView1_KeyPress;
            dataGridView1.CellBeginEdit += DataGridView1_CellBeginEdit;
            dataGridView1.CellValueChanged += DataGridView1_CellValueChanged;
            dataGridView1.CellFormatting += DataGridView1_CellFormatting;

            this.Controls.Add(dataGridView1);
            this.Controls.Add(pnlToolbar);
            this.Controls.Add(pnlTopStatsBar);
            this.Controls.Add(pnlShortcutBar);
        }

        private Button MakeToolbarButton(string text, int width, Color backColor, Color foreColor)
        {
            Button btn = new Button
            {
                Text = text,
                Width = width,
                Height = 30,
                FlatStyle = FlatStyle.Flat,
                BackColor = backColor,
                ForeColor = foreColor,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Cursor = Cursors.Hand,
                Margin = new Padding(3, 2, 3, 0),
                Tag = "CUSTOM_STYLE"
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private void LoadAvailableMcqFiles()
        {
            try
            {
                cmbFileSelector.SelectedIndexChanged -= CmbFileSelector_SelectedIndexChanged;
                cmbFileSelector.Items.Clear();

                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con != null)
                    {
                        McqManager.EnsureMcqSchema(con);
                        string sql = @"
                            SELECT DISTINCT file_name
                            FROM dbo.mcq_file_list
                            UNION
                            SELECT DISTINCT filename FROM dbo.MCQ_solving WHERE filename IS NOT NULL
                            ORDER BY 1";
                        using (SqlCommand cmd = new SqlCommand(sql, con))
                        using (SqlDataReader rdr = cmd.ExecuteReader())
                        {
                            while (rdr.Read())
                            {
                                string fn = rdr[0] != DBNull.Value ? rdr[0].ToString().Trim() : "";
                                if (!string.IsNullOrEmpty(fn))
                                {
                                    cmbFileSelector.Items.Add(fn);
                                }
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(filename) && !cmbFileSelector.Items.Contains(filename))
                {
                    cmbFileSelector.Items.Add(filename);
                }

                if (!string.IsNullOrEmpty(filename) && cmbFileSelector.Items.Contains(filename))
                {
                    cmbFileSelector.SelectedItem = filename;
                }
                else if (cmbFileSelector.Items.Count > 0)
                {
                    cmbFileSelector.SelectedIndex = 0;
                    filename = cmbFileSelector.SelectedItem.ToString();
                }

                cmbFileSelector.SelectedIndexChanged += CmbFileSelector_SelectedIndexChanged;
            }
            catch { }
        }

        private void CmbFileSelector_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmbFileSelector.SelectedItem == null) return;
            string nextFile = cmbFileSelector.SelectedItem.ToString();
            if (!string.Equals(nextFile, filename, StringComparison.OrdinalIgnoreCase))
            {
                filename = nextFile;
                this.Text = "NU MCQ Solver - " + filename;
                LoadMcqData();
            }
        }

        private void LoadMcqData()
        {
            isLoadingGrid = true;
            try
            {
                dataGridView1.CellValueChanged -= DataGridView1_CellValueChanged;

                dt = new DataTable();
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) return;
                    McqManager.EnsureMcqSchema(con);
                    answerKeys = McqManager.LoadAnswerKeys(con);

                    string sql = @"
                        SELECT id, sl, ISNULL(err_dscr, '') AS err_dscr,
                               ISNULL(course_code, '') AS course_code,
                               ISNULL(roll_no, '') AS roll_no,
                               ISNULL(reg_no, '') AS reg_no,
                               ISNULL(col_code, '') AS col_code,
                               ISNULL(mca1, '') AS mca1, ISNULL(mca2, '') AS mca2, ISNULL(mca3, '') AS mca3, ISNULL(mca4, '') AS mca4, ISNULL(mca5, '') AS mca5,
                               ISNULL(mca6, '') AS mca6, ISNULL(mca7, '') AS mca7, ISNULL(mca8, '') AS mca8, ISNULL(mca9, '') AS mca9, ISNULL(mca10, '') AS mca10,
                               ISNULL(mca11, '') AS mca11, ISNULL(mca12, '') AS mca12, ISNULL(mca13, '') AS mca13, ISNULL(mca14, '') AS mca14, ISNULL(mca15, '') AS mca15,
                               ISNULL(mca16, '') AS mca16, ISNULL(mca17, '') AS mca17, ISNULL(mca18, '') AS mca18, ISNULL(mca19, '') AS mca19, ISNULL(mca20, '') AS mca20,
                               mark, ISNULL(semester, '') AS semester, ISNULL(exm_year, '') AS exm_year
                        FROM dbo.MCQ_solving
                        WHERE filename = @fn
                        ORDER BY CASE WHEN ISNUMERIC(sl) = 1 THEN CAST(sl AS INT) ELSE 0 END, id";

                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@fn", filename);
                        using (SqlDataAdapter da = new SqlDataAdapter(cmd))
                        {
                            da.Fill(dt);
                        }
                    }
                }

                dataGridView1.DataSource = dt;
                ConfigureGridColumns();
                UITheme.StyleDataGridView(dataGridView1);

                // Ensure docking z-order keeps header, stats bar, toolbar, and grid cleanly stacked
                pnlToolbar.SendToBack();
                pnlTopStatsBar.SendToBack();
                foreach (Control c in this.Controls)
                {
                    if (c.Name == "pnlHeaderBanner") c.SendToBack();
                }
                dataGridView1.BringToFront();

                ApplyFilter();
                UpdateTopStats();

                dataGridView1.CellValueChanged += DataGridView1_CellValueChanged;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading MCQ file data:\n" + ex.Message, "MCQ Load Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                isLoadingGrid = false;
            }
        }

        private void ConfigureGridColumns()
        {
            if (dataGridView1.Columns.Count == 0) return;

            dataGridView1.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;

            if (dataGridView1.Columns["id"] != null) dataGridView1.Columns["id"].Visible = false;

            SetCol("sl", "SL", 48, true, 10, DataGridViewContentAlignment.MiddleCenter);
            SetCol("err_dscr", "Error Description", 150, true, 255, DataGridViewContentAlignment.MiddleLeft);
            SetCol("course_code", "Course", 78, false, 6, DataGridViewContentAlignment.MiddleCenter);
            SetCol("roll_no", "Roll No", 85, false, 7, DataGridViewContentAlignment.MiddleCenter);
            SetCol("reg_no", "Reg No", 112, false, 11, DataGridViewContentAlignment.MiddleCenter);
            SetCol("col_code", "Col", 55, false, 4, DataGridViewContentAlignment.MiddleCenter);

            for (int i = 1; i <= 20; i++)
            {
                string colKey = "mca" + i;
                SetCol(colKey, "Q" + i, 38, false, 1, DataGridViewContentAlignment.MiddleCenter);
                if (dataGridView1.Columns[colKey] != null)
                {
                    dataGridView1.Columns[colKey].SortMode = DataGridViewColumnSortMode.NotSortable;
                    dataGridView1.Columns[colKey].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
            }

            SetCol("mark", "Mark", 54, true, 5, DataGridViewContentAlignment.MiddleCenter);
            SetCol("semester", "Sem", 48, false, 10, DataGridViewContentAlignment.MiddleCenter);
            SetCol("exm_year", "Year", 56, false, 4, DataGridViewContentAlignment.MiddleCenter);
        }

        private void SetCol(string name, string header, int width, bool readOnly, int maxLen, DataGridViewContentAlignment align)
        {
            if (dataGridView1.Columns[name] == null) return;
            var col = dataGridView1.Columns[name];
            col.HeaderText = header;
            col.Width = width;
            col.ReadOnly = readOnly;
            col.DefaultCellStyle.Alignment = align;
            DataGridViewTextBoxColumn txtCol = col as DataGridViewTextBoxColumn;
            if (txtCol != null && maxLen > 0)
            {
                txtCol.MaxInputLength = maxLen;
            }
        }

        private void CmbFilterMode_SelectedIndexChanged(object sender, EventArgs e)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            if (dt == null) return;
            int idx = cmbFilterMode != null ? cmbFilterMode.SelectedIndex : 0;
            if (idx == 1)
            {
                dt.DefaultView.RowFilter = "err_dscr <> ''";
            }
            else if (idx == 2)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 1; i <= 20; i++)
                {
                    if (i > 1) sb.Append(" OR ");
                    sb.AppendFormat("mca{0} = '*'", i);
                }
                dt.DefaultView.RowFilter = sb.ToString();
            }
            else
            {
                dt.DefaultView.RowFilter = string.Empty;
            }
        }

        private void UpdateTopStats()
        {
            if (dt == null) return;
            int total = 0;
            int errors = 0;
            int clean = 0;
            int multiMarkRows = 0;
            int scoredRows = 0;

            foreach (DataRow r in dt.Rows)
            {
                if (r.RowState == DataRowState.Deleted) continue;
                total++;
                string err = r["err_dscr"] != DBNull.Value ? r["err_dscr"].ToString().Trim() : "";
                if (!string.IsNullOrEmpty(err)) errors++;
                else clean++;

                bool hasMulti = false;
                for (int i = 1; i <= 20; i++)
                {
                    if (r["mca" + i] != DBNull.Value && r["mca" + i].ToString().Trim() == "*")
                    {
                        hasMulti = true;
                        break;
                    }
                }
                if (hasMulti) multiMarkRows++;

                if (r["mark"] != DBNull.Value && r["mark"].ToString().Trim() != "")
                    scoredRows++;
            }

            double pct = total > 0 ? ((double)clean / total) * 100.0 : 100.0;
            if (lblTotalRowsVal != null) lblTotalRowsVal.Text = total.ToString();
            if (lblErrorRowsVal != null) lblErrorRowsVal.Text = errors.ToString();
            if (lblCleanRowsVal != null) lblCleanRowsVal.Text = clean.ToString();
            if (lblMultiMarkVal != null) lblMultiMarkVal.Text = multiMarkRows.ToString();
            if (lblScoredVal != null) lblScoredVal.Text = scoredRows.ToString();
            if (lblAccuracyVal != null) lblAccuracyVal.Text = string.Format("{0:F1}%", pct);
        }

        private void DataGridView1_CellFormatting(object sender, DataGridViewCellFormattingEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex < 0 || e.RowIndex >= dataGridView1.Rows.Count) return;

            DataRowView drv = dataGridView1.Rows[e.RowIndex].DataBoundItem as DataRowView;
            if (drv == null) return;
            DataRow dr = drv.Row;

            string err = (dr.Table.Columns.Contains("err_dscr") && dr["err_dscr"] != DBNull.Value)
                ? dr["err_dscr"].ToString().Trim()
                : "";

            // Base row tint (error rows highlighted in soft red; clean rows alternate white/mint)
            if (!string.IsNullOrEmpty(err))
            {
                e.CellStyle.BackColor = Color.FromArgb(254, 242, 242);
                e.CellStyle.ForeColor = UITheme.ErrorRed;
            }
            else
            {
                e.CellStyle.BackColor = (e.RowIndex % 2 == 0) ? UITheme.LightSurface : UITheme.GreenLightTint;
                e.CellStyle.ForeColor = UITheme.TextBlack;
            }

            string colName = dataGridView1.Columns[e.ColumnIndex].Name;
            if (colName.StartsWith("mca", StringComparison.OrdinalIgnoreCase))
            {
                string val = e.Value != null ? e.Value.ToString().Trim().ToUpperInvariant() : "";
                if (val == "*")
                {
                    e.CellStyle.BackColor = Color.FromArgb(255, 237, 213);
                    e.CellStyle.ForeColor = Color.FromArgb(194, 65, 12);
                }
                else if (val == "A" || val == "B" || val == "C" || val == "D")
                {
                    int qIdx;
                    if (int.TryParse(colName.Substring(3), out qIdx) && qIdx >= 1 && qIdx <= 20)
                    {
                        string cc = dr["course_code"] != DBNull.Value ? dr["course_code"].ToString().Trim() : "";
                        string ey = dr["exm_year"] != DBNull.Value ? dr["exm_year"].ToString().Trim() : "";
                        McqAnswerKey key = McqManager.FindAnswerKey(answerKeys, cc, ey);
                        if (key != null && !string.IsNullOrEmpty(key.Mcas[qIdx - 1]) && val == key.Mcas[qIdx - 1])
                        {
                            e.CellStyle.BackColor = Color.FromArgb(220, 252, 231);
                            e.CellStyle.ForeColor = Color.FromArgb(6, 95, 70);
                        }
                    }
                }
            }
            else if (colName == "mark")
            {
                if (e.Value != null && e.Value != DBNull.Value && e.Value.ToString() != "")
                {
                    e.CellStyle.ForeColor = UITheme.PrimaryDark;
                }
            }
        }

        private void DataGridView1_CellBeginEdit(object sender, DataGridViewCellCancelEventArgs e)
        {
            if (e.RowIndex >= 0 && e.ColumnIndex >= 0)
            {
                object v = dataGridView1.Rows[e.RowIndex].Cells[e.ColumnIndex].Value;
                currentCellBeforeEdit = (v != null && v != DBNull.Value) ? v.ToString() : "";
            }
        }

        private void DataGridView1_CellValueChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (isLoadingGrid || e.RowIndex < 0 || e.ColumnIndex < 0) return;

            string colName = dataGridView1.Columns[e.ColumnIndex].Name;
            if (!EditableColumns.Contains(colName)) return;

            DataGridViewRow gridRow = dataGridView1.Rows[e.RowIndex];
            long id = Convert.ToInt64(gridRow.Cells["id"].Value);

            string rawVal = gridRow.Cells[colName].Value != null ? gridRow.Cells[colName].Value.ToString().Trim() : "";
            if (colName.StartsWith("mca", StringComparison.OrdinalIgnoreCase))
            {
                rawVal = rawVal.ToUpperInvariant();
                if (gridRow.Cells[colName].Value == null || gridRow.Cells[colName].Value.ToString() != rawVal)
                {
                    isLoadingGrid = true;
                    gridRow.Cells[colName].Value = rawVal;
                    isLoadingGrid = false;
                }
            }

            // Re-validate row (including duplicate reg_no check)
            string cc = GetCellStr(gridRow, "course_code");
            string roll = GetCellStr(gridRow, "roll_no");
            string reg = GetCellStr(gridRow, "reg_no");
            string col = GetCellStr(gridRow, "col_code");
            string ey = GetCellStr(gridRow, "exm_year");
            string[] mcas = GetRowMcas(gridRow);

            bool isDup = IsDuplicateRegInTable(id, reg, cc);
            string newErr = McqManager.ValidateMcqRow(cc, roll, reg, col, mcas, isDup);

            // Auto-recalculate mark if answer key exists
            McqAnswerKey key = McqManager.FindAnswerKey(answerKeys, cc, ey);
            int? newMark = McqManager.CalculateMark(mcas, key);

            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) throw new Exception("Cannot open database connection.");

                    string auditTag = string.Format("({0}={1} by {2} {3})", colName, rawVal, username, DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
                    string sql = string.Format(
                        "UPDATE dbo.MCQ_solving SET [{0}] = @val, err_dscr = @err, mark = @mk, solver = @solver, last_update = CURRENT_TIMESTAMP, updates = LEFT(@tag + ISNULL(updates, ''), 1024) WHERE id = @id",
                        colName);

                    using (SqlCommand cmd = new SqlCommand(sql, con))
                    {
                        cmd.Parameters.AddWithValue("@val", rawVal);
                        cmd.Parameters.AddWithValue("@err", newErr);
                        cmd.Parameters.AddWithValue("@mk", newMark.HasValue ? (object)newMark.Value : DBNull.Value);
                        cmd.Parameters.AddWithValue("@solver", username);
                        cmd.Parameters.AddWithValue("@tag", auditTag);
                        cmd.Parameters.AddWithValue("@id", id);
                        cmd.ExecuteNonQuery();
                    }
                }

                isLoadingGrid = true;
                gridRow.Cells["err_dscr"].Value = newErr;
                gridRow.Cells["mark"].Value = newMark.HasValue ? (object)newMark.Value : DBNull.Value;
                isLoadingGrid = false;

                UpdateTopStats();
                dataGridView1.InvalidateRow(e.RowIndex);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database update failed:\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
                isLoadingGrid = true;
                gridRow.Cells[colName].Value = currentCellBeforeEdit;
                isLoadingGrid = false;
            }
        }

        private bool IsDuplicateRegInTable(long currentId, string regNo, string courseCode)
        {
            if (dt == null || !Regex.IsMatch(regNo, @"^\d{11}$")) return false;
            foreach (DataRow r in dt.Rows)
            {
                if (r.RowState == DataRowState.Deleted) continue;
                if (Convert.ToInt64(r["id"]) == currentId) continue;
                string rReg = r["reg_no"] != DBNull.Value ? r["reg_no"].ToString().Trim() : "";
                string rCrs = r["course_code"] != DBNull.Value ? r["course_code"].ToString().Trim() : "";
                if (rReg == regNo && rCrs == courseCode)
                    return true;
            }
            return false;
        }

        private string GetCellStr(DataGridViewRow row, string colName)
        {
            if (row == null || !dataGridView1.Columns.Contains(colName)) return "";
            object v = row.Cells[colName].Value;
            return (v != null && v != DBNull.Value) ? v.ToString().Trim() : "";
        }

        private string[] GetRowMcas(DataGridViewRow row)
        {
            string[] mcas = new string[20];
            for (int i = 0; i < 20; i++)
            {
                mcas[i] = GetCellStr(row, "mca" + (i + 1));
            }
            return mcas;
        }

        private void DataGridView1_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (dataGridView1.CurrentCell == null || dataGridView1.IsCurrentCellInEditMode)
                return;

            if (e.KeyChar == (char)Keys.Enter)
            {
                currentCellBeforeEdit = dataGridView1.CurrentCell.Value != null ? dataGridView1.CurrentCell.Value.ToString() : "";
                dataGridView1.BeginEdit(true);
                e.Handled = true;
            }
            else if (e.KeyChar == '+')
            {
                JumpToNextError();
                e.Handled = true;
            }
            else if (e.KeyChar == '-')
            {
                int rIdx = dataGridView1.CurrentCell.RowIndex;
                string cName = dataGridView1.Columns[dataGridView1.CurrentCell.ColumnIndex].Name;
                if (rIdx > 0 && (cName == "course_code" || cName == "col_code"))
                {
                    string curVal = dataGridView1.CurrentCell.Value != null ? dataGridView1.CurrentCell.Value.ToString() : "";
                    if (!Regex.IsMatch(curVal, @"^\d+$"))
                    {
                        dataGridView1.CurrentCell.Value = dataGridView1.Rows[rIdx - 1].Cells[cName].Value;
                    }
                }
                e.Handled = true;
            }
            else if (e.KeyChar == 'a' || e.KeyChar == 'A')
            {
                cmbFilterMode.SelectedIndex = (cmbFilterMode.SelectedIndex == 1) ? 0 : 1;
                e.Handled = true;
            }
            else if (e.KeyChar == 'e' || e.KeyChar == 'E')
            {
                ShowErrorSummary();
                e.Handled = true;
            }
            else if (e.KeyChar == '/')
            {
                FinishFile();
                e.Handled = true;
            }
            else if (e.KeyChar == 'r' || e.KeyChar == 'R')
            {
                ReleaseFile();
                e.Handled = true;
            }
        }

        private void JumpToNextError()
        {
            if (dataGridView1.RowCount == 0) return;

            int startRow = dataGridView1.CurrentCell != null ? dataGridView1.CurrentCell.RowIndex : 0;
            for (int offset = 0; offset < dataGridView1.RowCount; offset++)
            {
                int r = (startRow + offset) % dataGridView1.RowCount;
                string err = dataGridView1.Rows[r].Cells["err_dscr"].Value != null
                    ? dataGridView1.Rows[r].Cells["err_dscr"].Value.ToString().Trim()
                    : "";

                if (!string.IsNullOrEmpty(err))
                {
                    // If we are already sitting on this row's offending cell, skip on offset==0 unless it's the only error
                    string targetCol = "course_code";
                    if (err.Contains("Course")) targetCol = "course_code";
                    else if (err.Contains("Roll")) targetCol = "roll_no";
                    else if (err.Contains("Reg")) targetCol = "reg_no";
                    else if (err.Contains("Col")) targetCol = "col_code";
                    else if (err.Contains("MCQ"))
                    {
                        targetCol = "mca1";
                        for (int q = 1; q <= 20; q++)
                        {
                            string v = GetCellStr(dataGridView1.Rows[r], "mca" + q).ToUpperInvariant();
                            if (v != "" && v != "A" && v != "B" && v != "C" && v != "D" && v != "*")
                            {
                                targetCol = "mca" + q;
                                break;
                            }
                        }
                    }

                    if (offset == 0 && dataGridView1.CurrentCell != null &&
                        dataGridView1.CurrentCell.RowIndex == r &&
                        dataGridView1.Columns[dataGridView1.CurrentCell.ColumnIndex].Name == targetCol)
                    {
                        continue;
                    }

                    dataGridView1.CurrentCell = dataGridView1.Rows[r].Cells[targetCol];
                    dataGridView1.FirstDisplayedScrollingRowIndex = Math.Max(0, r - 3);
                    return;
                }
            }

            MessageBox.Show("All rows in this file are clean (0 errors remaining)!", "No Errors Found", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowErrorSummary()
        {
            int totalErr = 0, crsErr = 0, rollErr = 0, regErr = 0, colErr = 0, dupErr = 0, mcqErr = 0, multiMark = 0;
            foreach (DataRow r in dt.Rows)
            {
                if (r.RowState == DataRowState.Deleted) continue;
                string err = r["err_dscr"] != DBNull.Value ? r["err_dscr"].ToString() : "";
                if (!string.IsNullOrEmpty(err))
                {
                    totalErr++;
                    if (err.Contains("Course")) crsErr++;
                    if (err.Contains("Roll")) rollErr++;
                    if (err.Contains("Reg")) regErr++;
                    if (err.Contains("Col")) colErr++;
                    if (err.Contains("Dup")) dupErr++;
                    if (err.Contains("MCQ")) mcqErr++;
                }
                for (int i = 1; i <= 20; i++)
                {
                    if (r["mca" + i] != DBNull.Value && r["mca" + i].ToString().Trim() == "*")
                    {
                        multiMark++;
                        break;
                    }
                }
            }

            string msg = string.Format(
                "MCQ File Error Summary ({0}):\n" +
                "----------------------------------------\n" +
                "Total Rows with Errors : {1}\n" +
                "  • Course Code Errors : {2}\n" +
                "  • Roll No Errors     : {3}\n" +
                "  • Reg No Errors      : {4}\n" +
                "  • College Code Errs  : {5}\n" +
                "  • Duplicate Reg No   : {6}\n" +
                "  • Invalid MCQ Chars  : {7}\n\n" +
                "Rows with Multi-Mark (*) bubbles: {8}",
                filename, totalErr, crsErr, rollErr, regErr, colErr, dupErr, mcqErr, multiMark);

            MessageBox.Show(msg, "MCQ Error Summary", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void OpenAnswerKeyDialog(bool addNewCourseMode)
        {
            // Collect distinct valid course codes and exam year from current file
            List<string> courses = new List<string>();
            string defaultYear = DateTime.Now.Year.ToString();
            string defaultSem = "";

            foreach (DataRow r in dt.Rows)
            {
                if (r.RowState == DataRowState.Deleted) continue;
                string cc = r["course_code"] != DBNull.Value ? r["course_code"].ToString().Trim() : "";
                if (Regex.IsMatch(cc, @"^\d{6}$") && !courses.Contains(cc))
                    courses.Add(cc);
                if (r["exm_year"] != DBNull.Value && !string.IsNullOrEmpty(r["exm_year"].ToString().Trim()))
                    defaultYear = r["exm_year"].ToString().Trim();
                if (string.IsNullOrEmpty(defaultSem) && r["semester"] != DBNull.Value && !string.IsNullOrEmpty(r["semester"].ToString().Trim()))
                    defaultSem = r["semester"].ToString().Trim();
            }

            using (McqAnswerKeyDialog dlg = new McqAnswerKeyDialog(courses, defaultYear, defaultSem, addNewCourseMode))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    RecalculateAndReload(true);
                }
            }
        }

        private void BtnCalcMarks_Click(object sender, EventArgs e)
        {
            RecalculateAndReload(false);
        }

        private void RecalculateAndReload(bool silentIfZero)
        {
            try
            {
                int updated = 0;
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) return;
                    updated = McqManager.RecalculateMarksForFile(con, filename);
                }

                LoadMcqData();

                if (updated > 0)
                {
                    MessageBox.Show(string.Format("Calculated and saved MCQ marks for {0} row(s) using dbo.mcq_answer.", updated),
                        "MCQ Marks Calculated", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                else if (!silentIfZero)
                {
                    MessageBox.Show("No matching Answer Key found in dbo.mcq_answer for the course(s) in this file.\n\nClick '🔑 Answer Key' or '➕ Add Course Ans' first to enter the 20 correct answers.",
                        "No Answer Key Found", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error calculating MCQ marks:\n" + ex.Message, "Calculation Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnSyncMcq_Click(object sender, EventArgs e)
        {
            DialogResult dr = MessageBox.Show(
                string.Format("Sync solved records for '{0}' from [dbo].[MCQ_solving] into [dbo].[mcq]?\n\n(This makes the MCQ marks immediately available for Mtemp OPT -> Update MCQ Marks.)", filename),
                "Sync to dbo.mcq",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (dr != DialogResult.Yes) return;

            try
            {
                int synced = 0;
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) return;
                    synced = McqManager.SyncMcqFormatToMcqTable(con, filename);
                }
                MessageBox.Show(string.Format("Successfully synced {0} row(s) into [dbo].[mcq]!", synced),
                    "Sync Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error syncing to dbo.mcq:\n" + ex.Message, "Sync Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void BtnExportExcel_Click(object sender, EventArgs e)
        {
            try
            {
                using (SaveFileDialog sfd = new SaveFileDialog())
                {
                    sfd.Title = "Export MCQ Solving Data";
                    sfd.FileName = Path.GetFileNameWithoutExtension(filename) + "_MCQ.xls";
                    sfd.Filter = "Excel 97-2003 Spreadsheet (*.xls)|*.xls|CSV (Comma delimited) (*.csv)|*.csv";
                    sfd.DefaultExt = "xls";

                    if (sfd.ShowDialog(this) == DialogResult.OK)
                    {
                        int cnt = McqManager.ExportMcqToExcel(sfd.FileName, filename);
                        MessageBox.Show(string.Format("Exported {0} MCQ rows to:\n{1}", cnt, sfd.FileName),
                            "Export Complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Export failed:\n" + ex.Message, "Export Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void FinishFile()
        {
            if (MessageBox.Show(
                "Mark this MCQ file as SOLVED?\n\nRemaining errors (if any) are your responsibility.\nPress 'Yes' to finish solving this file.",
                "Finish MCQ File",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Information) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) throw new Exception("Unable to connect to database.");
                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE dbo.mcq_file_list SET solve_status = 'SOLVED', solver_name = @u, end_date = CURRENT_TIMESTAMP WHERE file_name = @fn", con))
                    {
                        cmd.Parameters.AddWithValue("@u", username);
                        cmd.Parameters.AddWithValue("@fn", filename);
                        cmd.ExecuteNonQuery();
                    }
                }

                // Write local Backup .SLV file just like H_solve
                try
                {
                    if (!Directory.Exists("Backup")) Directory.CreateDirectory("Backup");
                    using (StreamWriter sw = new StreamWriter(Path.Combine("Backup", filename + ".MCQ.SLV"), false, Encoding.UTF8))
                    {
                        foreach (DataRow r in dt.Rows)
                        {
                            if (r.RowState == DataRowState.Deleted) continue;
                            StringBuilder ans = new StringBuilder(20);
                            for (int i = 1; i <= 20; i++)
                            {
                                string v = r["mca" + i] != DBNull.Value ? r["mca" + i].ToString() : "";
                                ans.Append(string.IsNullOrEmpty(v) ? " " : v.Substring(0, 1));
                            }
                            sw.WriteLine("{0,6} {1,6} {2,7} {3,11} {4,20} {5,4} {6,4} {7}",
                                r["sl"], r["course_code"], r["roll_no"], r["reg_no"], ans.ToString(), r["col_code"], r["mark"], r["err_dscr"]);
                        }
                    }
                }
                catch { }

                MessageBox.Show(string.Format("File '{0}' marked as SOLVED!", filename), "Completed", MessageBoxButtons.OK, MessageBoxIcon.Information);
                ReturnToCaller();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error while finishing file:\n" + ex.Message, "Finish Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ReleaseFile()
        {
            if (MessageBox.Show(
                "Release this MCQ file back to Unassigned?\n\nOther solvers will be able to pick it up.",
                "Release MCQ File",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) throw new Exception("Unable to connect to database.");
                    using (SqlCommand cmd = new SqlCommand(
                        "UPDATE dbo.mcq_file_list SET solver_name = NULL, solve_status = 'PENDING', start_date = NULL WHERE file_name = @fn", con))
                    {
                        cmd.Parameters.AddWithValue("@fn", filename);
                        cmd.ExecuteNonQuery();
                    }
                }

                ReturnToCaller();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error while releasing file:\n" + ex.Message, "Release Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void ReturnToCaller()
        {
            isReturningToCaller = true;
            if (caller != null && !caller.IsDisposed)
            {
                UploaderDashboard dash = caller as UploaderDashboard;
                if (dash != null) dash.LoadDashboardData();

                H_file_list fl = caller as H_file_list;
                if (fl != null) fl.loadFreeFiles();

                caller.Show();
                caller.BringToFront();
            }
            else
            {
                H_file_list fl = new H_file_list(username, null);
                fl.Show();
            }
            this.Close();
        }

        private void McqSolveForm_FormClosed(object sender, FormClosedEventArgs e)
        {
            if (!isReturningToCaller)
            {
                if (caller != null && !caller.IsDisposed)
                {
                    UploaderDashboard dash = caller as UploaderDashboard;
                    if (dash != null) dash.LoadDashboardData();
                    H_file_list fl = caller as H_file_list;
                    if (fl != null) fl.loadFreeFiles();
                    caller.Show();
                }
                else
                {
                    Application.Exit();
                }
            }
        }
    }

    public class McqAnswerKeyDialog : Form
    {
        private ComboBox cmbCourseCode;
        private TextBox txtExamYear;
        private TextBox txtSemester;
        private TextBox txtMaxMark;
        private TextBox txtQuickPaste;
        private TextBox[] txtQuestions = new TextBox[20];
        private Button btnApplyPaste;
        private Button btnAddNewCourse;
        private Label lblKeyStatus;
        private Button btnSave;
        private Button btnCancel;

        private Dictionary<string, McqAnswerKey> existingKeys = new Dictionary<string, McqAnswerKey>(StringComparer.OrdinalIgnoreCase);

        public McqAnswerKeyDialog(List<string> courses, string defaultExamYear, string defaultSemester, bool startInAddNewMode = false)
        {
            InitializeUi();
            UITheme.ApplyTheme(this, "MCQ Answer Key Manager (dbo.mcq_answer)");

            txtExamYear.Text = string.IsNullOrEmpty(defaultExamYear) ? DateTime.Now.Year.ToString() : defaultExamYear;
            txtSemester.Text = defaultSemester ?? "";

            LoadExistingKeys(courses);

            if (startInAddNewMode)
            {
                SwitchToAddNewCourseMode();
            }
        }

        private void InitializeUi()
        {
            this.Size = new Size(640, 420);
            this.FormBorderStyle = FormBorderStyle.FixedDialog;
            this.MaximizeBox = false;
            this.MinimizeBox = false;
            this.StartPosition = FormStartPosition.CenterParent;
            this.Text = "MCQ Answer Key";

            int y = 58;
            Label lblCrs = new Label { Text = "Course Code:", Location = new Point(20, y + 3), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            cmbCourseCode = new ComboBox { Location = new Point(112, y), Width = 125, Font = new Font("Consolas", 10f, FontStyle.Bold) };
            cmbCourseCode.SelectedIndexChanged += (s, e) => PopulateKeyForCurrentCourse();
            cmbCourseCode.TextChanged += (s, e) => PopulateKeyForCurrentCourse();

            Label lblYr = new Label { Text = "Exam Year:", Location = new Point(250, y + 3), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtExamYear = new TextBox { Location = new Point(325, y), Width = 68, Font = new Font("Consolas", 10f) };
            txtExamYear.Leave += (s, e) => PopulateKeyForCurrentCourse();

            Label lblSem = new Label { Text = "Sem:", Location = new Point(405, y + 3), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtSemester = new TextBox { Location = new Point(445, y), Width = 45, Font = new Font("Consolas", 10f) };

            Label lblMk = new Label { Text = "Max:", Location = new Point(502, y + 3), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold) };
            txtMaxMark = new TextBox { Location = new Point(540, y), Width = 50, Text = "20", Font = new Font("Consolas", 10f) };

            y += 38;
            Label lblQuick = new Label { Text = "Quick 20-Char Key:", Location = new Point(20, y + 4), AutoSize = true, Font = new Font("Segoe UI", 9f, FontStyle.Bold), ForeColor = UITheme.PrimaryDark };
            txtQuickPaste = new TextBox { Location = new Point(150, y), Width = 315, MaxLength = 20, CharacterCasing = CharacterCasing.Upper, Font = new Font("Consolas", 11f, FontStyle.Bold) };
            btnApplyPaste = new Button
            {
                Text = "Fill Q1-Q20",
                Location = new Point(474, y - 1),
                Size = new Size(116, 27),
                BackColor = UITheme.Secondary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                Tag = "CUSTOM_STYLE"
            };
            btnApplyPaste.FlatAppearance.BorderSize = 0;
            btnApplyPaste.Click += BtnApplyPaste_Click;

            y += 42;
            GroupBox gbGrid = new GroupBox
            {
                Text = "Correct Answers (A / B / C / D) for Questions 1 - 20",
                Location = new Point(20, y),
                Size = new Size(575, 165),
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };

            for (int i = 0; i < 20; i++)
            {
                int row = i / 10;
                int col = i % 10;
                int xPos = 18 + col * 54;
                int yPos = 28 + row * 64;

                Label lblQ = new Label
                {
                    Text = "Q" + (i + 1),
                    Location = new Point(xPos, yPos),
                    Width = 44,
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                    ForeColor = UITheme.TextSecondary
                };

                TextBox tb = new TextBox
                {
                    Location = new Point(xPos + 4, yPos + 18),
                    Width = 36,
                    MaxLength = 1,
                    CharacterCasing = CharacterCasing.Upper,
                    TextAlign = HorizontalAlignment.Center,
                    Font = new Font("Consolas", 11f, FontStyle.Bold)
                };
                int idxCopy = i;
                tb.TextChanged += (s, e) =>
                {
                    if (tb.Text.Length == 1 && idxCopy < 19)
                    {
                        txtQuestions[idxCopy + 1].Focus();
                        txtQuestions[idxCopy + 1].SelectAll();
                    }
                };
                txtQuestions[i] = tb;
                gbGrid.Controls.Add(lblQ);
                gbGrid.Controls.Add(tb);
            }

            btnSave = new Button
            {
                Text = "💾 Save Key & Recalculate Marks",
                Location = new Point(250, 322),
                Size = new Size(245, 36),
                BackColor = UITheme.Primary,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                Tag = "CUSTOM_STYLE"
            };
            btnSave.FlatAppearance.BorderSize = 0;
            btnSave.Click += BtnSave_Click;

            btnAddNewCourse = new Button
            {
                Text = "➕ Add Course Code Answer",
                Location = new Point(20, 322),
                Size = new Size(215, 36),
                BackColor = Color.FromArgb(37, 99, 235),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Tag = "CUSTOM_STYLE"
            };
            btnAddNewCourse.FlatAppearance.BorderSize = 0;
            btnAddNewCourse.Click += (s, e) => SwitchToAddNewCourseMode();

            lblKeyStatus = new Label
            {
                Text = "",
                Location = new Point(20, 364),
                Size = new Size(575, 18),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Italic),
                ForeColor = UITheme.TextSecondary
            };

            btnCancel = new Button
            {
                Text = "Cancel",
                Location = new Point(505, 322),
                Size = new Size(90, 36),
                DialogResult = DialogResult.Cancel,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };

            this.Size = new Size(640, 435);

            this.Controls.AddRange(new Control[]
            {
                lblCrs, cmbCourseCode, lblYr, txtExamYear, lblSem, txtSemester, lblMk, txtMaxMark,
                lblQuick, txtQuickPaste, btnApplyPaste, gbGrid, btnAddNewCourse, btnSave, btnCancel, lblKeyStatus
            });
            this.CancelButton = btnCancel;
        }

        private void LoadExistingKeys(List<string> courses)
        {
            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con != null)
                    {
                        existingKeys = McqManager.LoadAnswerKeys(con);
                    }
                }
            }
            catch { }

            cmbCourseCode.Items.Clear();
            if (courses != null)
            {
                foreach (string c in courses)
                {
                    if (!cmbCourseCode.Items.Contains(c)) cmbCourseCode.Items.Add(c);
                }
            }
            foreach (var kv in existingKeys)
            {
                if (!string.IsNullOrEmpty(kv.Value.CourseCode) && !cmbCourseCode.Items.Contains(kv.Value.CourseCode))
                {
                    cmbCourseCode.Items.Add(kv.Value.CourseCode);
                }
            }

            if (cmbCourseCode.Items.Count > 0)
            {
                cmbCourseCode.SelectedIndex = 0;
            }
            UpdateKeyStatusLabel();
        }

        private void SwitchToAddNewCourseMode()
        {
            cmbCourseCode.SelectedIndex = -1;
            cmbCourseCode.Text = "";
            txtQuickPaste.Text = "";
            for (int i = 0; i < 20; i++)
            {
                txtQuestions[i].Text = "";
            }
            txtMaxMark.Text = "20";
            if (lblKeyStatus != null)
            {
                lblKeyStatus.Text = "Add New Course Mode: Enter a 6-digit Course Code, paste or fill Q1-Q20 answers, and click Save.";
                lblKeyStatus.ForeColor = Color.FromArgb(37, 99, 235);
            }
            cmbCourseCode.Focus();
        }

        private void UpdateKeyStatusLabel()
        {
            if (lblKeyStatus == null) return;
            int savedCount = 0;
            HashSet<string> uniqueCourses = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in existingKeys)
            {
                if (!string.IsNullOrEmpty(kv.Value.CourseCode))
                    uniqueCourses.Add(kv.Value.CourseCode + "|" + kv.Value.ExamYear);
            }
            savedCount = uniqueCourses.Count;
            lblKeyStatus.Text = string.Format("{0} course answer key(s) saved in dbo.mcq_answer.", savedCount);
            lblKeyStatus.ForeColor = UITheme.TextSecondary;
        }

        private void PopulateKeyForCurrentCourse()
        {
            string cc = cmbCourseCode.Text.Trim();
            string ey = txtExamYear.Text.Trim();
            McqAnswerKey found = McqManager.FindAnswerKey(existingKeys, cc, ey);
            if (found != null)
            {
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < 20; i++)
                {
                    txtQuestions[i].Text = found.Mcas[i] ?? "";
                    sb.Append(string.IsNullOrEmpty(found.Mcas[i]) ? " " : found.Mcas[i]);
                }
                txtQuickPaste.Text = sb.ToString().TrimEnd();
                if (!string.IsNullOrEmpty(found.Semester)) txtSemester.Text = found.Semester;
                txtMaxMark.Text = (found.MaxMark > 0 ? found.MaxMark : 20).ToString();
            }
        }

        private void BtnApplyPaste_Click(object sender, EventArgs e)
        {
            string s = txtQuickPaste.Text.Trim().ToUpperInvariant();
            for (int i = 0; i < 20; i++)
            {
                txtQuestions[i].Text = i < s.Length ? s[i].ToString() : "";
            }
        }

        private void BtnSave_Click(object sender, EventArgs e)
        {
            string cc = cmbCourseCode.Text.Trim();
            string ey = txtExamYear.Text.Trim();
            if (string.IsNullOrEmpty(cc))
            {
                MessageBox.Show("Please enter or select a Course Code.", "Course Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (string.IsNullOrEmpty(ey))
            {
                MessageBox.Show("Please enter an Exam Year.", "Exam Year Required", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            McqAnswerKey key = new McqAnswerKey
            {
                CourseCode = cc,
                ExamYear = ey,
                Semester = txtSemester.Text.Trim()
            };
            int maxMk = 20;
            int.TryParse(txtMaxMark.Text.Trim(), out maxMk);
            key.MaxMark = maxMk > 0 ? maxMk : 20;

            for (int i = 0; i < 20; i++)
            {
                string v = txtQuestions[i].Text.Trim().ToUpperInvariant();
                if (v != "" && v != "A" && v != "B" && v != "C" && v != "D")
                {
                    MessageBox.Show(string.Format("Question Q{0} has invalid answer '{1}'. Only A, B, C, D or blank are allowed.", i + 1, v),
                        "Invalid Answer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    txtQuestions[i].Focus();
                    return;
                }
                key.Mcas[i] = v;
            }

            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) throw new Exception("Unable to connect to database.");
                    McqManager.SaveAnswerKey(con, key);
                }
                this.DialogResult = DialogResult.OK;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to save answer key:\n" + ex.Message, "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
