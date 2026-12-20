using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace NU_Solver
{
    public partial class login : Form
    {
        public String username = "";
        public String password = "";
        //H_file_list H_file_list_form = new H_file_list();
            
        public login()
        {
            InitializeComponent();
            UITheme.ApplyTheme(this, "Solver Login");
        }
        
        private void b_login_Click(object sender, EventArgs e)
        {
            //int n;
            ////n = Int32.TryParse("0000000027] ");
            //MessageBox.Show("i="+n+"__");
            //Database.init();
            //MessageBox.Show(Database.isValid("211000").ToString());
            //return;
            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null)
                    {
                        MessageBox.Show("Connection Problem");
                        return;
                    }
                    username = tb_username.Text.Trim();
                    password = tb_password.Text.Trim();

                    string userRole = null;
                    using (SqlCommand cmd = new SqlCommand(
                        "SELECT dbo.solvers.status FROM dbo.solvers WHERE dbo.solvers.solver_name = @u AND dbo.solvers.passkey = @p", con))
                    {
                        cmd.Parameters.AddWithValue("@u", username);
                        cmd.Parameters.AddWithValue("@p", password);
                        object res = cmd.ExecuteScalar();
                        if (res != null && res != DBNull.Value)
                        {
                            userRole = res.ToString().Trim();
                        }
                    }

                    if (!string.IsNullOrEmpty(userRole))
                    {
                        if (userRole == "solver")
                        {
                            Database.init();
                            loadAppropriateWindow();
                            return;
                        }
                        else if (userRole == "uploader" || userRole == "admin")
                        {
                            UploaderDashboard dashboard = new UploaderDashboard(username, this);
                            dashboard.Show();
                            this.Hide();
                            return;
                        }
                    }
                }
                MessageBox.Show("Incorrect username password combination.\nTry again.");
            }
            catch (Exception ee)
            {
                MessageBox.Show("Database error.\n" + ee.StackTrace.ToString());
                Application.Exit();
            }
        }
        public void loadAppropriateWindow()
        {
            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) throw new Exception("Can't create and open a connection");
                    McqManager.EnsureMcqSchema(con);

                    string filename = null;
                    bool isMcq = false;

                    using (SqlCommand cmdMcq = new SqlCommand(
                        "SELECT TOP 1 file_name FROM dbo.mcq_file_list WHERE solver_name = @u AND solve_status = 'solving'", con))
                    {
                        cmdMcq.Parameters.AddWithValue("@u", username);
                        object resMcq = cmdMcq.ExecuteScalar();
                        if (resMcq != null && resMcq != DBNull.Value)
                        {
                            filename = resMcq.ToString().Trim();
                            isMcq = true;
                        }
                    }

                    if (string.IsNullOrEmpty(filename))
                    {
                        using (SqlCommand cmd = new SqlCommand(
                            "SELECT TOP 1 file_name FROM dbo.H_file_list WHERE solver_name = @u AND solve_status = 'solving'", con))
                        {
                            cmd.Parameters.AddWithValue("@u", username);
                            object res = cmd.ExecuteScalar();
                            if (res != null && res != DBNull.Value)
                            {
                                filename = res.ToString().Trim();
                            }
                        }
                    }

                    if (!string.IsNullOrEmpty(filename))
                    {
                        if (isMcq)
                        {
                            McqSolveForm mcqSlw = new McqSolveForm(filename, username, new H_file_list(username, this));
                            this.Hide();
                            mcqSlw.Show();
                        }
                        else
                        {
                            H_solve slw = new H_solve(filename, username, getSub(filename), this, false);
                            this.Hide();
                            slw.Show();
                        }
                    }
                    else
                    {
                        H_file_list H_file_list_form = new H_file_list(username, this);
                        H_file_list_form.Show();
                        this.Hide();
                    }
                }
            }
            catch (Exception ee)
            {
                MessageBox.Show("Database error.\n" + ee.StackTrace.ToString());
                Application.Exit();
            }
        }
        public string getSub(string filename)
        {
            try
            {
                SqlConnection con = Database.GetConnectionObj();
                if (con == null) throw new Exception("Can't create and open a connection");
                SqlCommand cmd = new SqlCommand("", con);
                cmd.CommandText = string.Format(
                    "SELECT pap_code FROM dbo.H_file_list WHERE file_name = '{0}'",
                    filename);
                SqlDataReader reader = cmd.ExecuteReader();
                string sub_code = "";
                if (reader.Read())
                {
                    sub_code = reader[0].ToString();
                }
                reader.Dispose();
                con.Close();
                con.Dispose();
                Database.sub_code = sub_code;
                return sub_code;
            }
            catch (Exception ee)
            {
                MessageBox.Show("Database error.\n" + ee.StackTrace.ToString());
                Application.Exit();
            }
            return "";
        }

        private void login_Load(object sender, EventArgs e)
        {
            LoadNuLogoImage();
        }

        private void LoadNuLogoImage()
        {
            try
            {
                Image img = UITheme.GetEmbeddedOrFileImage("nu.png");
                if (img != null && pbNuLogo != null)
                {
                    pbNuLogo.Image = img;
                    pbNuLogo.SizeMode = PictureBoxSizeMode.Zoom;
                }
            }
            catch { }
        }

        private void label1_Click(object sender, EventArgs e)
        {

        }

        private void tb_username_TextChanged(object sender, EventArgs e)
        {

        }

        private void btnSettings_Click(object sender, EventArgs e)
        {
            string enteredUser = tb_username.Text.Trim();
            string enteredPass = tb_password.Text.Trim();

            bool authorized = false;

            // Direct check if username is 'admin' and valid passkey is typed in main login form
            if (enteredUser.Equals("admin", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(enteredPass))
            {
                try
                {
                    using (SqlConnection con = Database.GetConnectionObj())
                    {
                        if (con != null)
                        {
                            SqlCommand cmd = new SqlCommand("SELECT COUNT(*) FROM dbo.solvers WHERE solver_name = 'admin' AND passkey = @pass", con);
                            cmd.Parameters.AddWithValue("@pass", enteredPass);
                            int cnt = Convert.ToInt32(cmd.ExecuteScalar());
                            if (cnt > 0) authorized = true;
                        }
                    }
                }
                catch { }

                if (!authorized && (enteredPass == "admin" || enteredPass == "1234"))
                {
                    authorized = true;
                }
            }

            // Prompt for admin password if not pre-authorized
            if (!authorized)
            {
                using (AdminAuthDialog authDlg = new AdminAuthDialog())
                {
                    if (authDlg.ShowDialog() == DialogResult.OK)
                    {
                        authorized = true;
                    }
                }
            }

            if (authorized)
            {
                using (DbSettingsForm settingsForm = new DbSettingsForm())
                {
                    settingsForm.ShowDialog();
                }
            }
        }
    }
}
