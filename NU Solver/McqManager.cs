using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace NU_Solver
{
    public class McqParsedRow
    {
        public string Sl { get; set; }
        public string Filename { get; set; }
        public string ColCode { get; set; }
        public string RollNo { get; set; }
        public string RegNo { get; set; }
        public string Year { get; set; }
        public string Semester { get; set; }
        public string ExmYear { get; set; }
        public string CourseCode { get; set; }
        public string[] Mcas { get; set; }
        public int? Mark { get; set; }
        public string ScannedRow { get; set; }
        public string ErrDscr { get; set; }

        public McqParsedRow()
        {
            Mcas = new string[20];
            for (int i = 0; i < 20; i++) Mcas[i] = "";
        }
    }

    public class McqAnswerKey
    {
        public string CourseCode { get; set; }
        public string Semester { get; set; }
        public string ExamYear { get; set; }
        public string[] Mcas { get; set; }
        public int MaxMark { get; set; }

        public McqAnswerKey()
        {
            Mcas = new string[20];
            for (int i = 0; i < 20; i++) Mcas[i] = "";
            MaxMark = 20;
        }
    }

    public static class McqManager
    {
        private static readonly HashSet<string> _verifiedSchemas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object _schemaLock = new object();

        public static void EnsureMcqSchema(SqlConnection con, bool force = false)
        {
            if (con == null) return;

            string cacheKey = (con.DataSource ?? "") + "|" + (con.Database ?? "");
            if (!force)
            {
                lock (_schemaLock)
                {
                    if (_verifiedSchemas.Contains(cacheKey)) return;
                }
            }

            string ddl = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[mcq_file_list]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[mcq_file_list] (
        [file_name] varchar(30) NOT NULL PRIMARY KEY,
        [solver_name] varchar(20) NULL,
        [solve_status] varchar(15) NULL,
        [start_date] date NULL,
        [end_date] date NULL,
        [solver_comments] varchar(255) NULL,
        [pap_code] varchar(6) NULL,
        [insert_date] datetime NULL,
        [rows] int NULL,
        [corrected_rows] int NULL,
        [master_file] varchar(255) NULL,
        [exm_code] varchar(6) NULL,
        [exm_year] varchar(4) NULL
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[MCQ_solving]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[MCQ_solving] (
        [id] bigint NOT NULL IDENTITY(1,1) PRIMARY KEY,
        [sl] varchar(10) NULL,
        [filename] varchar(255) NULL,
        [col_code] varchar(255) NULL,
        [roll_no] varchar(50) NULL,
        [reg_no] varchar(255) NULL,
        [year] varchar(255) NULL,
        [semester] varchar(255) NULL,
        [exm_year] varchar(255) NULL,
        [course_code] varchar(255) NULL,
        [mca1] varchar(255) NULL,
        [mca2] varchar(255) NULL,
        [mca3] varchar(255) NULL,
        [mca4] varchar(255) NULL,
        [mca5] varchar(255) NULL,
        [mca6] varchar(255) NULL,
        [mca7] varchar(255) NULL,
        [mca8] varchar(255) NULL,
        [mca9] varchar(255) NULL,
        [mca10] varchar(255) NULL,
        [mca11] varchar(255) NULL,
        [mca12] varchar(255) NULL,
        [mca13] varchar(255) NULL,
        [mca14] varchar(255) NULL,
        [mca15] varchar(255) NULL,
        [mca16] varchar(255) NULL,
        [mca17] varchar(255) NULL,
        [mca18] varchar(255) NULL,
        [mca19] varchar(255) NULL,
        [mca20] varchar(255) NULL,
        [mark] int NULL,
        [scanned_row] varchar(160) NULL,
        [err_dscr] varchar(255) NULL,
        [solver] varchar(50) NULL,
        [updates] varchar(1024) NULL,
        [last_update] datetime NULL
    );
END

IF NOT EXISTS (SELECT * FROM sys.indexes WHERE name = 'IX_MCQ_solving_filename' AND object_id = OBJECT_ID(N'[dbo].[MCQ_solving]'))
BEGIN
    CREATE INDEX [IX_MCQ_solving_filename] ON [dbo].[MCQ_solving] ([filename] ASC);
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[mcq_answer]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[mcq_answer] (
        [course_code] varchar(255) NOT NULL,
        [SEMESTER] varchar(255) NULL,
        [exam_year] varchar(255) NOT NULL,
        [mca1] varchar(255) NULL,
        [mca2] varchar(255) NULL,
        [mca3] varchar(255) NULL,
        [mca4] varchar(255) NULL,
        [mca5] varchar(255) NULL,
        [mca6] varchar(255) NULL,
        [mca7] varchar(255) NULL,
        [mca8] varchar(255) NULL,
        [mca9] varchar(255) NULL,
        [mca10] varchar(255) NULL,
        [mca11] varchar(255) NULL,
        [mca12] varchar(255) NULL,
        [mca13] varchar(255) NULL,
        [mca14] varchar(255) NULL,
        [mca15] varchar(255) NULL,
        [mca16] varchar(255) NULL,
        [mca17] varchar(255) NULL,
        [mca18] varchar(255) NULL,
        [mca19] varchar(255) NULL,
        [mca20] varchar(255) NULL,
        [mark] int NULL,
        CONSTRAINT [PK_mcq_answer] PRIMARY KEY ([course_code], [exam_year])
    );
END

IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[mcq]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[mcq] (
        [sl] nvarchar(255) NULL,
        [filename] nvarchar(255) NULL,
        [col_code] nvarchar(255) NULL,
        [reg_no] nvarchar(255) NULL,
        [year] nvarchar(255) NULL,
        [semester] nvarchar(255) NULL,
        [exm_year] nvarchar(255) NULL,
        [course_code] nvarchar(255) NULL,
        [mca1] nvarchar(255) NULL,
        [mca2] nvarchar(255) NULL,
        [mca3] nvarchar(255) NULL,
        [mca4] nvarchar(255) NULL,
        [mca5] nvarchar(255) NULL,
        [mca6] nvarchar(255) NULL,
        [mca7] nvarchar(255) NULL,
        [mca8] nvarchar(255) NULL,
        [mca9] nvarchar(255) NULL,
        [mca10] nvarchar(255) NULL,
        [mca11] nvarchar(255) NULL,
        [mca12] nvarchar(255) NULL,
        [mca13] nvarchar(255) NULL,
        [mca14] nvarchar(255) NULL,
        [mca15] nvarchar(255) NULL,
        [mca16] nvarchar(255) NULL,
        [mca17] nvarchar(255) NULL,
        [mca18] nvarchar(255) NULL,
        [mca19] nvarchar(255) NULL,
        [mca20] nvarchar(255) NULL,
        [mark] nvarchar(255) NULL
    );
END";

            using (SqlCommand cmd = new SqlCommand(ddl, con))
            {
                cmd.CommandTimeout = 60;
                cmd.ExecuteNonQuery();
            }

            lock (_schemaLock)
            {
                _verifiedSchemas.Add(cacheKey);
            }
        }

        public static bool IsMcqFile(string filename)
        {
            if (string.IsNullOrEmpty(filename)) return false;
            try
            {
                using (SqlConnection con = Database.GetConnectionObj())
                {
                    if (con == null) return false;
                    return IsMcqFile(con, filename);
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool IsMcqFile(SqlConnection con, string filename)
        {
            if (con == null || string.IsNullOrEmpty(filename)) return false;
            try
            {
                EnsureMcqSchema(con);
                using (SqlCommand cmd = new SqlCommand("SELECT TOP 1 1 FROM dbo.mcq_file_list WHERE file_name = @fn", con))
                {
                    cmd.Parameters.AddWithValue("@fn", filename);
                    object res = cmd.ExecuteScalar();
                    if (res != null && res != DBNull.Value)
                        return true;
                }

                using (SqlCommand cmd2 = new SqlCommand("SELECT TOP 1 1 FROM dbo.MCQ_solving WHERE filename = @fn", con))
                {
                    cmd2.Parameters.AddWithValue("@fn", filename);
                    object res2 = cmd2.ExecuteScalar();
                    return res2 != null && res2 != DBNull.Value;
                }
            }
            catch
            {
                return false;
            }
        }

        public static McqParsedRow ParseMcqScannedLine(
            string line,
            int lineNumber,
            string filename,
            string examYear,
            string semester,
            string year)
        {
            if (string.IsNullOrEmpty(line) || line.Length < 54)
                return null;

            McqParsedRow row = new McqParsedRow();
            row.Filename = filename;
            row.ExmYear = (examYear ?? "").Trim();
            row.Semester = (semester ?? "").Trim();
            row.Year = string.IsNullOrEmpty(year) ? row.ExmYear : year.Trim();
            row.ScannedRow = line.Length > 160 ? line.Substring(0, 160) : line;

            string rawSl = line.Substring(0, 10).Trim();
            long parsedSl;
            if (long.TryParse(rawSl, out parsedSl) && parsedSl > 0)
            {
                row.Sl = parsedSl.ToString();
            }
            else
            {
                row.Sl = lineNumber.ToString();
            }

            row.CourseCode = line.Substring(10, 6).Replace(' ', '*');
            row.RollNo = line.Substring(16, 7).Replace(' ', '*');
            row.RegNo = line.Substring(23, 11).Replace(' ', '*');

            string ansBlock = line.Substring(34, 20);
            for (int i = 0; i < 20; i++)
            {
                char ch = ansBlock[i];
                if (ch == ' ')
                    row.Mcas[i] = "";
                else
                    row.Mcas[i] = char.ToUpperInvariant(ch).ToString();
            }

            if (line.Length >= 58)
            {
                row.ColCode = line.Substring(54, 4).Replace(' ', '*');
            }
            else
            {
                row.ColCode = "";
            }

            return row;
        }

        public static string ValidateMcqRow(
            string courseCode,
            string rollNo,
            string regNo,
            string colCode,
            string[] mcas,
            bool isDuplicateReg = false)
        {
            StringBuilder err = new StringBuilder();

            string c = (courseCode ?? "").Trim();
            if (!Regex.IsMatch(c, @"^\d{6}$"))
                err.Append("Course Err. ");

            string roll = (rollNo ?? "").Trim();
            if (!Regex.IsMatch(roll, @"^\d{7}$"))
                err.Append("Roll Err. ");

            string reg = (regNo ?? "").Trim();
            if (!Regex.IsMatch(reg, @"^\d{11}$"))
                err.Append("Reg Err. ");

            string col = (colCode ?? "").Trim();
            if (!string.IsNullOrEmpty(col) && !Regex.IsMatch(col, @"^\d{4}$"))
                err.Append("Col Err. ");

            if (isDuplicateReg)
                err.Append("Dup Reg. ");

            if (mcas != null)
            {
                bool invalidAns = false;
                for (int i = 0; i < mcas.Length && i < 20; i++)
                {
                    string v = (mcas[i] ?? "").Trim().ToUpperInvariant();
                    if (v != "" && v != "A" && v != "B" && v != "C" && v != "D" && v != "*")
                    {
                        invalidAns = true;
                        break;
                    }
                }
                if (invalidAns)
                    err.Append("MCQ Invalid. ");
            }

            return err.ToString().Trim();
        }

        public static int CountMultiMarks(string[] mcas)
        {
            if (mcas == null) return 0;
            int cnt = 0;
            for (int i = 0; i < mcas.Length && i < 20; i++)
            {
                if ((mcas[i] ?? "").Trim() == "*")
                    cnt++;
            }
            return cnt;
        }

        public static Dictionary<string, McqAnswerKey> LoadAnswerKeys(SqlConnection con)
        {
            Dictionary<string, McqAnswerKey> dict = new Dictionary<string, McqAnswerKey>(StringComparer.OrdinalIgnoreCase);
            if (con == null) return dict;

            EnsureMcqSchema(con);
            string sql = @"SELECT course_code, SEMESTER, exam_year,
                mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
                mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20, mark
                FROM dbo.mcq_answer";

            using (SqlCommand cmd = new SqlCommand(sql, con))
            using (SqlDataReader rdr = cmd.ExecuteReader())
            {
                while (rdr.Read())
                {
                    McqAnswerKey key = new McqAnswerKey();
                    key.CourseCode = rdr["course_code"] != DBNull.Value ? rdr["course_code"].ToString().Trim() : "";
                    key.Semester = rdr["SEMESTER"] != DBNull.Value ? rdr["SEMESTER"].ToString().Trim() : "";
                    key.ExamYear = rdr["exam_year"] != DBNull.Value ? rdr["exam_year"].ToString().Trim() : "";
                    key.MaxMark = (rdr["mark"] != DBNull.Value && Convert.ToInt32(rdr["mark"]) > 0) ? Convert.ToInt32(rdr["mark"]) : 20;

                    for (int i = 0; i < 20; i++)
                    {
                        object v = rdr["mca" + (i + 1)];
                        key.Mcas[i] = (v != null && v != DBNull.Value) ? v.ToString().Trim().ToUpperInvariant() : "";
                    }

                    string compositeKey = key.CourseCode + "|" + key.ExamYear;
                    dict[compositeKey] = key;
                    if (!dict.ContainsKey(key.CourseCode))
                    {
                        dict[key.CourseCode] = key;
                    }
                }
            }
            return dict;
        }

        public static McqAnswerKey FindAnswerKey(Dictionary<string, McqAnswerKey> keys, string courseCode, string examYear)
        {
            if (keys == null || string.IsNullOrEmpty(courseCode)) return null;
            string c = courseCode.Trim();
            string y = (examYear ?? "").Trim();
            McqAnswerKey found;
            if (!string.IsNullOrEmpty(y) && keys.TryGetValue(c + "|" + y, out found))
                return found;
            if (keys.TryGetValue(c, out found))
                return found;
            return null;
        }

        public static void SaveAnswerKey(SqlConnection con, McqAnswerKey key)
        {
            if (con == null || key == null) return;
            EnsureMcqSchema(con);

            string sql = @"
IF EXISTS (SELECT 1 FROM dbo.mcq_answer WHERE course_code = @cc AND exam_year = @ey)
BEGIN
    UPDATE dbo.mcq_answer
    SET SEMESTER = @sem, mark = @mk,
        mca1=@m1, mca2=@m2, mca3=@m3, mca4=@m4, mca5=@m5,
        mca6=@m6, mca7=@m7, mca8=@m8, mca9=@m9, mca10=@m10,
        mca11=@m11, mca12=@m12, mca13=@m13, mca14=@m14, mca15=@m15,
        mca16=@m16, mca17=@m17, mca18=@m18, mca19=@m19, mca20=@m20
    WHERE course_code = @cc AND exam_year = @ey;
END
ELSE
BEGIN
    INSERT INTO dbo.mcq_answer (
        course_code, SEMESTER, exam_year,
        mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
        mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20, mark
    ) VALUES (
        @cc, @sem, @ey,
        @m1, @m2, @m3, @m4, @m5, @m6, @m7, @m8, @m9, @m10,
        @m11, @m12, @m13, @m14, @m15, @m16, @m17, @m18, @m19, @m20, @mk
    );
END";

            using (SqlCommand cmd = new SqlCommand(sql, con))
            {
                cmd.Parameters.AddWithValue("@cc", (key.CourseCode ?? "").Trim());
                cmd.Parameters.AddWithValue("@sem", (key.Semester ?? "").Trim());
                cmd.Parameters.AddWithValue("@ey", (key.ExamYear ?? "").Trim());
                cmd.Parameters.AddWithValue("@mk", key.MaxMark > 0 ? key.MaxMark : 20);
                for (int i = 0; i < 20; i++)
                {
                    string val = (key.Mcas != null && i < key.Mcas.Length) ? (key.Mcas[i] ?? "").Trim().ToUpperInvariant() : "";
                    cmd.Parameters.AddWithValue("@m" + (i + 1), val);
                }
                cmd.ExecuteNonQuery();
            }
        }

        public static int? CalculateMark(string[] studentMcas, McqAnswerKey key)
        {
            if (key == null || studentMcas == null || key.Mcas == null) return null;

            int validKeyCount = 0;
            int correctCount = 0;

            for (int i = 0; i < 20; i++)
            {
                string expected = (key.Mcas[i] ?? "").Trim().ToUpperInvariant();
                if (expected == "A" || expected == "B" || expected == "C" || expected == "D")
                {
                    validKeyCount++;
                    string given = (i < studentMcas.Length && studentMcas[i] != null) ? studentMcas[i].Trim().ToUpperInvariant() : "";
                    if (given == expected)
                    {
                        correctCount++;
                    }
                }
            }

            if (validKeyCount == 0) return null;
            if (key.MaxMark <= 0 || key.MaxMark == validKeyCount)
                return correctCount;

            return (int)Math.Round(correctCount * ((double)key.MaxMark / validKeyCount), MidpointRounding.AwayFromZero);
        }

        public static DataTable BuildUploadDataTable()
        {
            DataTable dt = new DataTable();
            dt.Columns.Add("sl", typeof(string));
            dt.Columns.Add("filename", typeof(string));
            dt.Columns.Add("col_code", typeof(string));
            dt.Columns.Add("roll_no", typeof(string));
            dt.Columns.Add("reg_no", typeof(string));
            dt.Columns.Add("year", typeof(string));
            dt.Columns.Add("semester", typeof(string));
            dt.Columns.Add("exm_year", typeof(string));
            dt.Columns.Add("course_code", typeof(string));
            for (int i = 1; i <= 20; i++)
            {
                dt.Columns.Add("mca" + i, typeof(string));
            }
            dt.Columns.Add("mark", typeof(int));
            dt.Columns.Add("scanned_row", typeof(string));
            dt.Columns.Add("err_dscr", typeof(string));
            dt.Columns.Add("updates", typeof(string));
            return dt;
        }

        public static void UploadMcqFile(
            string fullPath,
            string filename,
            string examYear,
            string semester,
            out int rowsInserted,
            out int errorRows,
            out string majorityCourseCode)
        {
            rowsInserted = 0;
            errorRows = 0;
            majorityCourseCode = filename.Length >= 6 ? filename.Substring(0, 6) : filename;

            string safeFileName = filename.Length > 30 ? filename.Substring(0, 30) : filename;
            string safeSem = (semester ?? "").Trim();
            string safeExmYear = (examYear ?? "").Trim();
            if (safeExmYear.Length > 4) safeExmYear = safeExmYear.Substring(0, 4);

            string[] allLines = File.ReadAllLines(fullPath);

            List<McqParsedRow> parsedRows = new List<McqParsedRow>(allLines.Length);
            Dictionary<string, int> courseFreq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, int> regCourseFreq = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < allLines.Length; i++)
            {
                string line = allLines[i];
                if (string.IsNullOrEmpty(line) || line.Trim().Length == 0) continue;

                McqParsedRow pr = ParseMcqScannedLine(line, i + 1, safeFileName, safeExmYear, safeSem, safeExmYear);
                if (pr == null) continue;

                parsedRows.Add(pr);

                if (Regex.IsMatch(pr.CourseCode, @"^\d{6}$"))
                {
                    if (!courseFreq.ContainsKey(pr.CourseCode)) courseFreq[pr.CourseCode] = 0;
                    courseFreq[pr.CourseCode]++;
                }

                if (Regex.IsMatch(pr.RegNo, @"^\d{11}$"))
                {
                    string dupKey = pr.RegNo + "|" + pr.CourseCode;
                    if (!regCourseFreq.ContainsKey(dupKey)) regCourseFreq[dupKey] = 0;
                    regCourseFreq[dupKey]++;
                }
            }

            int bestCount = 0;
            foreach (var kv in courseFreq)
            {
                if (kv.Value > bestCount)
                {
                    bestCount = kv.Value;
                    majorityCourseCode = kv.Key;
                }
            }

            using (SqlConnection con = Database.GetConnectionObj())
            {
                if (con == null) throw new Exception("Unable to connect to SQL Server.");

                EnsureMcqSchema(con);
                Dictionary<string, McqAnswerKey> answerKeys = LoadAnswerKeys(con);

                using (SqlCommand cmdDel = new SqlCommand("DELETE FROM dbo.MCQ_solving WHERE filename = @fn", con))
                {
                    cmdDel.Parameters.AddWithValue("@fn", safeFileName);
                    cmdDel.ExecuteNonQuery();
                }

                DataTable dt = BuildUploadDataTable();
                foreach (McqParsedRow pr in parsedRows)
                {
                    bool isDup = false;
                    if (Regex.IsMatch(pr.RegNo, @"^\d{11}$"))
                    {
                        int freq;
                        if (regCourseFreq.TryGetValue(pr.RegNo + "|" + pr.CourseCode, out freq) && freq > 1)
                            isDup = true;
                    }

                    pr.ErrDscr = ValidateMcqRow(pr.CourseCode, pr.RollNo, pr.RegNo, pr.ColCode, pr.Mcas, isDup);
                    if (!string.IsNullOrEmpty(pr.ErrDscr))
                        errorRows++;

                    McqAnswerKey key = FindAnswerKey(answerKeys, pr.CourseCode, pr.ExmYear);
                    pr.Mark = CalculateMark(pr.Mcas, key);

                    DataRow dr = dt.NewRow();
                    dr["sl"] = pr.Sl;
                    dr["filename"] = safeFileName;
                    dr["col_code"] = pr.ColCode;
                    dr["roll_no"] = pr.RollNo;
                    dr["reg_no"] = pr.RegNo;
                    dr["year"] = pr.Year;
                    dr["semester"] = pr.Semester;
                    dr["exm_year"] = pr.ExmYear;
                    dr["course_code"] = pr.CourseCode;
                    for (int m = 0; m < 20; m++)
                    {
                        dr["mca" + (m + 1)] = pr.Mcas[m];
                    }
                    if (pr.Mark.HasValue)
                        dr["mark"] = pr.Mark.Value;
                    else
                        dr["mark"] = DBNull.Value;
                    dr["scanned_row"] = pr.ScannedRow;
                    dr["err_dscr"] = pr.ErrDscr;
                    dr["updates"] = "";
                    dt.Rows.Add(dr);
                }

                // Upsert dbo.mcq_file_list (dedicated table for MCQ solving)
                string upsertSql = @"
IF EXISTS (SELECT 1 FROM dbo.mcq_file_list WHERE file_name = @fn)
BEGIN
    UPDATE dbo.mcq_file_list
    SET pap_code = @pc, exm_code = @ec, exm_year = @ey,
        insert_date = CURRENT_TIMESTAMP, solve_status = 'PENDING', rows = @rc
    WHERE file_name = @fn;
END
ELSE
BEGIN
    INSERT INTO dbo.mcq_file_list (file_name, pap_code, exm_code, exm_year, insert_date, solve_status, rows)
    VALUES (@fn, @pc, @ec, @ey, CURRENT_TIMESTAMP, 'PENDING', @rc);
END";
                using (SqlCommand cmdUp = new SqlCommand(upsertSql, con))
                {
                    cmdUp.Parameters.AddWithValue("@fn", safeFileName);
                    cmdUp.Parameters.AddWithValue("@pc", majorityCourseCode.Length > 6 ? majorityCourseCode.Substring(0, 6) : majorityCourseCode);
                    cmdUp.Parameters.AddWithValue("@ec", safeSem.Length > 6 ? safeSem.Substring(0, 6) : safeSem);
                    cmdUp.Parameters.AddWithValue("@ey", safeExmYear);
                    cmdUp.Parameters.AddWithValue("@rc", dt.Rows.Count);
                    cmdUp.ExecuteNonQuery();
                }

                if (dt.Rows.Count > 0)
                {
                    using (SqlBulkCopy bulkCopy = new SqlBulkCopy(con))
                    {
                        bulkCopy.DestinationTableName = "dbo.MCQ_solving";
                        bulkCopy.BulkCopyTimeout = 180;
                        bulkCopy.BatchSize = 5000;

                        foreach (DataColumn col in dt.Columns)
                        {
                            bulkCopy.ColumnMappings.Add(col.ColumnName, col.ColumnName);
                        }
                        bulkCopy.WriteToServer(dt);
                    }
                }

                rowsInserted = dt.Rows.Count;
            }
        }

        public static int RecalculateMarksForFile(SqlConnection con, string filename)
        {
            if (con == null || string.IsNullOrEmpty(filename)) return 0;
            EnsureMcqSchema(con);

            Dictionary<string, McqAnswerKey> keys = LoadAnswerKeys(con);
            if (keys.Count == 0) return 0;

            DataTable dt = new DataTable();
            string selSql = @"SELECT id, course_code, exm_year,
                mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
                mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20
                FROM dbo.MCQ_solving WHERE filename = @fn";
            using (SqlCommand cmdSel = new SqlCommand(selSql, con))
            {
                cmdSel.Parameters.AddWithValue("@fn", filename);
                using (SqlDataAdapter da = new SqlDataAdapter(cmdSel))
                {
                    da.Fill(dt);
                }
            }

            int updated = 0;
            using (SqlCommand cmdUpd = new SqlCommand("UPDATE dbo.MCQ_solving SET mark = @mk WHERE id = @id", con))
            {
                cmdUpd.Parameters.Add("@mk", SqlDbType.Int);
                cmdUpd.Parameters.Add("@id", SqlDbType.BigInt);

                foreach (DataRow r in dt.Rows)
                {
                    string cc = r["course_code"] != DBNull.Value ? r["course_code"].ToString().Trim() : "";
                    string ey = r["exm_year"] != DBNull.Value ? r["exm_year"].ToString().Trim() : "";
                    McqAnswerKey key = FindAnswerKey(keys, cc, ey);
                    if (key == null) continue;

                    string[] mcas = new string[20];
                    for (int i = 0; i < 20; i++)
                    {
                        object v = r["mca" + (i + 1)];
                        mcas[i] = (v != null && v != DBNull.Value) ? v.ToString().Trim() : "";
                    }

                    int? mark = CalculateMark(mcas, key);
                    if (mark.HasValue)
                    {
                        cmdUpd.Parameters["@mk"].Value = mark.Value;
                        cmdUpd.Parameters["@id"].Value = Convert.ToInt64(r["id"]);
                        cmdUpd.ExecuteNonQuery();
                        updated++;
                    }
                }
            }

            return updated;
        }

        public static int SyncMcqFormatToMcqTable(SqlConnection con, string filenameFilter = null)
        {
            if (con == null) return 0;
            EnsureMcqSchema(con);

            string delSql = string.IsNullOrEmpty(filenameFilter)
                ? "DELETE FROM dbo.mcq WHERE filename IN (SELECT DISTINCT filename FROM dbo.MCQ_solving)"
                : "DELETE FROM dbo.mcq WHERE filename = @fn";

            using (SqlCommand cmdDel = new SqlCommand(delSql, con))
            {
                if (!string.IsNullOrEmpty(filenameFilter))
                    cmdDel.Parameters.AddWithValue("@fn", filenameFilter);
                cmdDel.ExecuteNonQuery();
            }

            string insSql = @"
INSERT INTO dbo.mcq (
    sl, filename, col_code, reg_no, year, semester, exm_year, course_code,
    mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
    mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20, mark
)
SELECT
    sl, filename, col_code, reg_no, year, semester, exm_year, course_code,
    mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
    mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20,
    CASE WHEN mark IS NULL THEN NULL ELSE CAST(mark AS nvarchar(50)) END
FROM dbo.MCQ_solving";

            if (!string.IsNullOrEmpty(filenameFilter))
                insSql += " WHERE filename = @fn";

            using (SqlCommand cmdIns = new SqlCommand(insSql, con))
            {
                cmdIns.CommandTimeout = 180;
                if (!string.IsNullOrEmpty(filenameFilter))
                    cmdIns.Parameters.AddWithValue("@fn", filenameFilter);
                return cmdIns.ExecuteNonQuery();
            }
        }

        public static int ExportMcqToExcel(string destinationFilePath, string fileNameFilter = null)
        {
            using (SqlConnection con = Database.GetConnectionObj())
            {
                if (con == null) throw new Exception("Unable to connect to database.");
                EnsureMcqSchema(con);

                string sql = @"SELECT sl, filename, col_code, roll_no, reg_no, year, semester, exm_year, course_code,
                    mca1, mca2, mca3, mca4, mca5, mca6, mca7, mca8, mca9, mca10,
                    mca11, mca12, mca13, mca14, mca15, mca16, mca17, mca18, mca19, mca20,
                    mark, err_dscr, solver
                    FROM dbo.MCQ_solving";

                if (!string.IsNullOrEmpty(fileNameFilter))
                {
                    sql += " WHERE filename = @fn";
                }
                sql += " ORDER BY filename, CASE WHEN ISNUMERIC(sl)=1 THEN CAST(sl AS INT) ELSE 0 END, id";

                using (SqlCommand cmd = new SqlCommand(sql, con))
                {
                    cmd.CommandTimeout = 300;
                    if (!string.IsNullOrEmpty(fileNameFilter))
                        cmd.Parameters.AddWithValue("@fn", fileNameFilter);

                    using (SqlDataReader reader = cmd.ExecuteReader())
                    {
                        bool isCsv = destinationFilePath.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
                        int rowCount = 0;

                        using (StreamWriter writer = new StreamWriter(destinationFilePath, false, Encoding.UTF8))
                        {
                            int fieldCount = reader.FieldCount;
                            if (isCsv)
                            {
                                StringBuilder headerLine = new StringBuilder();
                                for (int i = 0; i < fieldCount; i++)
                                {
                                    if (i > 0) headerLine.Append(",");
                                    headerLine.Append(EscapeCsv(reader.GetName(i)));
                                }
                                writer.WriteLine(headerLine.ToString());

                                while (reader.Read())
                                {
                                    rowCount++;
                                    StringBuilder rowLine = new StringBuilder();
                                    for (int i = 0; i < fieldCount; i++)
                                    {
                                        if (i > 0) rowLine.Append(",");
                                        string val = reader.IsDBNull(i) ? "" : reader.GetValue(i).ToString();
                                        rowLine.Append(EscapeCsv(val));
                                    }
                                    writer.WriteLine(rowLine.ToString());
                                }
                            }
                            else
                            {
                                writer.WriteLine("<?xml version=\"1.0\" encoding=\"utf-8\"?>");
                                writer.WriteLine("<?mso-application progid=\"Excel.Sheet\"?>");
                                writer.WriteLine("<Workbook xmlns=\"urn:schemas-microsoft-com:office:spreadsheet\"");
                                writer.WriteLine(" xmlns:o=\"urn:schemas-microsoft-com:office:office\"");
                                writer.WriteLine(" xmlns:x=\"urn:schemas-microsoft-com:office:excel\"");
                                writer.WriteLine(" xmlns:ss=\"urn:schemas-microsoft-com:office:spreadsheet\">");
                                writer.WriteLine(" <Styles>");
                                writer.WriteLine("  <Style ss:ID=\"Default\"><Font ss:FontName=\"Calibri\" ss:Size=\"11\"/></Style>");
                                writer.WriteLine("  <Style ss:ID=\"Header\"><Interior ss:Color=\"#0A6E44\" ss:Pattern=\"Solid\"/><Font ss:FontName=\"Calibri\" ss:Size=\"11\" ss:Bold=\"1\" ss:Color=\"#FFFFFF\"/></Style>");
                                writer.WriteLine(" </Styles>");
                                writer.WriteLine(" <Worksheet ss:Name=\"MCQ_Solving\">");
                                writer.WriteLine("  <Table>");

                                writer.WriteLine("   <Row>");
                                for (int i = 0; i < fieldCount; i++)
                                {
                                    writer.WriteLine("    <Cell ss:StyleID=\"Header\"><Data ss:Type=\"String\">" + EscapeXml(reader.GetName(i)) + "</Data></Cell>");
                                }
                                writer.WriteLine("   </Row>");

                                while (reader.Read())
                                {
                                    rowCount++;
                                    writer.WriteLine("   <Row>");
                                    for (int i = 0; i < fieldCount; i++)
                                    {
                                        string val = reader.IsDBNull(i) ? "" : reader.GetValue(i).ToString();
                                        writer.WriteLine("    <Cell><Data ss:Type=\"String\">" + EscapeXml(val) + "</Data></Cell>");
                                    }
                                    writer.WriteLine("   </Row>");
                                }

                                writer.WriteLine("  </Table>");
                                writer.WriteLine(" </Worksheet>");
                                writer.WriteLine("</Workbook>");
                            }
                        }

                        return rowCount;
                    }
                }
            }
        }

        private static string EscapeCsv(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            if (s.Contains(",") || s.Contains("\"") || s.Contains("\n") || s.Contains("\r"))
                return "\"" + s.Replace("\"", "\"\"") + "\"";
            return s;
        }

        private static string EscapeXml(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
        }
    }
}
