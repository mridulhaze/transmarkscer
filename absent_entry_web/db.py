import csv
import hashlib
import io
import os
import re
import sqlite3
from datetime import datetime, timedelta
import pyodbc

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
STATE_DB_PATH = os.path.join(BASE_DIR, "state.db")
LOCK_TTL_MINUTES = 15

FILTER_MODES = {
    "grouped_abs": "Absent / Wanting (Grouped: Col, Center, Reg, Paper)",
    "grouped_ems": "Absent / Wanting + EMS Present ('P')",
    "abs_only": "Absent / Wanting Only (All Rows)",
    "missing_fsl": "Missing Form SL Only",
    "all_top1000": "All Records (Top 1000)",
    "custom_sql": "Custom SQL Query (Admin Defined)",
}


def hash_password(password: str, salt: str = None) -> str:
    if salt is None:
        salt = os.urandom(16).hex()
    dk = hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt.encode("utf-8"), 100_000)
    return f"{salt}${dk.hex()}"


def verify_password(password: str, stored_hash: str) -> bool:
    if not stored_hash or "$" not in stored_hash:
        return False
    salt, _ = stored_hash.split("$", 1)
    return hash_password(password, salt) == stored_hash


def get_sqlite_conn():
    conn = sqlite3.connect(STATE_DB_PATH)
    conn.row_factory = sqlite3.Row
    return conn


def init_state_db():
    with get_sqlite_conn() as conn:
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS settings (
                id INTEGER PRIMARY KEY CHECK (id = 1),
                server TEXT NOT NULL,
                uid TEXT NOT NULL,
                pwd TEXT NOT NULL,
                database_name TEXT NOT NULL,
                table_name TEXT NOT NULL,
                filter_mode TEXT NOT NULL,
                heading TEXT NOT NULL,
                ems_present_only INTEGER NOT NULL DEFAULT 0,
                lock_operator_view INTEGER NOT NULL DEFAULT 1,
                custom_sql TEXT NOT NULL DEFAULT '',
                admin_password_hash TEXT NOT NULL,
                updated_at TEXT NOT NULL
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS college_progress (
                database_name TEXT NOT NULL,
                table_name TEXT NOT NULL,
                filter_mode TEXT NOT NULL,
                col_code TEXT NOT NULL,
                last_reg_no TEXT DEFAULT '',
                last_pap_code TEXT DEFAULT '',
                last_row_index INTEGER NOT NULL DEFAULT 0,
                status TEXT NOT NULL DEFAULT 'in_progress',
                entered_count INTEGER NOT NULL DEFAULT 0,
                total_count INTEGER NOT NULL DEFAULT 0,
                last_operator TEXT DEFAULT '',
                updated_at TEXT NOT NULL,
                PRIMARY KEY (database_name, table_name, filter_mode, col_code)
            )
            """
        )
        conn.execute(
            """
            CREATE TABLE IF NOT EXISTS college_locks (
                database_name TEXT NOT NULL,
                table_name TEXT NOT NULL,
                filter_mode TEXT NOT NULL,
                col_code TEXT NOT NULL,
                operator_name TEXT NOT NULL,
                session_id TEXT NOT NULL,
                locked_at TEXT NOT NULL,
                heartbeat_at TEXT NOT NULL,
                PRIMARY KEY (database_name, table_name, filter_mode, col_code)
            )
            """
        )
        # Lightweight migrations for existing state.db
        s_cols = {r[1] for r in conn.execute("PRAGMA table_info(settings)").fetchall()}
        if "custom_sql" not in s_cols:
            conn.execute("ALTER TABLE settings ADD COLUMN custom_sql TEXT NOT NULL DEFAULT ''")
        p_cols = {r[1] for r in conn.execute("PRAGMA table_info(college_progress)").fetchall()}
        if "last_operator" not in p_cols:
            conn.execute("ALTER TABLE college_progress ADD COLUMN last_operator TEXT DEFAULT ''")
        row = conn.execute("SELECT id FROM settings WHERE id = 1").fetchone()
        if not row:
            conn.execute(
                """
                INSERT INTO settings (
                    id, server, uid, pwd, database_name, table_name, filter_mode,
                    heading, ems_present_only, lock_operator_view, admin_password_hash, updated_at
                ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
                """,
                (
                    1,
                    "192.168.0.230",
                    "sa",
                    "1234",
                    "process_a",
                    "dbo.mtemp_bedhons_1y2s_24",
                    "grouped_abs",
                    "Absent / Wanting List",
                    0,
                    1,
                    hash_password("admin123"),
                    datetime.now().isoformat(timespec="seconds"),
                ),
            )
        conn.commit()


def get_settings() -> dict:
    init_state_db()
    with get_sqlite_conn() as conn:
        row = conn.execute("SELECT * FROM settings WHERE id = 1").fetchone()
        return dict(row)


def update_settings(updates: dict):
    allowed = {
        "server",
        "uid",
        "pwd",
        "database_name",
        "table_name",
        "filter_mode",
        "heading",
        "ems_present_only",
        "lock_operator_view",
        "custom_sql",
        "admin_password_hash",
    }
    fields = []
    values = []
    for k, v in updates.items():
        if k in allowed:
            fields.append(f"{k} = ?")
            values.append(v)
    if not fields:
        return
    fields.append("updated_at = ?")
    values.append(datetime.now().isoformat(timespec="seconds"))
    with get_sqlite_conn() as conn:
        conn.execute(f"UPDATE settings SET {', '.join(fields)} WHERE id = 1", values)
        conn.commit()


def pick_odbc_driver() -> str:
    drivers = pyodbc.drivers()
    preferred = [
        "ODBC Driver 18 for SQL Server",
        "ODBC Driver 17 for SQL Server",
        "ODBC Driver 13 for SQL Server",
        "ODBC Driver 11 for SQL Server",
        "SQL Server Native Client 11.0",
        "SQL Server",
    ]
    for d in preferred:
        if d in drivers:
            return d
    return drivers[0] if drivers else "SQL Server"


def get_sql_conn(cfg: dict, db_name: str = None, timeout: int = 10):
    driver = pick_odbc_driver()
    target_db = db_name or cfg.get("database_name") or "master"
    server = cfg["server"]
    uid = cfg["uid"]
    pwd = cfg["pwd"]
    conn_str = (
        f"DRIVER={{{driver}}};"
        f"SERVER={server};"
        f"DATABASE={target_db};"
        f"UID={uid};"
        f"PWD={pwd};"
        "TrustServerCertificate=yes;"
    )
    return pyodbc.connect(conn_str, timeout=timeout)


def quote_identifier(ident: str) -> str:
    clean = ident.strip().strip("[]")
    return "[" + clean.replace("]", "]]") + "]"


def quote_schema_table(raw_table: str) -> str:
    parts = [p for p in raw_table.split(".") if p.strip()]
    if len(parts) == 2:
        return f"{quote_identifier(parts[0])}.{quote_identifier(parts[1])}"
    return quote_identifier(raw_table)


def split_schema_table(raw_table: str):
    parts = [p.strip().strip("[]") for p in raw_table.split(".") if p.strip()]
    if len(parts) == 2:
        return parts[0], parts[1]
    return "dbo", parts[0]


def test_connection(cfg: dict) -> dict:
    with get_sql_conn(cfg, "master", timeout=6) as conn:
        cur = conn.cursor()
        cur.execute("SELECT @@SERVERNAME, DB_NAME()")
        row = cur.fetchone()
        return {"ok": True, "server_name": str(row[0]), "driver": pick_odbc_driver()}


def list_databases(cfg: dict) -> list:
    with get_sql_conn(cfg, "master") as conn:
        cur = conn.cursor()
        cur.execute(
            "SELECT name FROM sys.databases WHERE state_desc = 'ONLINE' "
            "AND name NOT IN ('master','tempdb','model','msdb') ORDER BY name"
        )
        return [r[0] for r in cur.fetchall()]


def list_mtemp_tables(cfg: dict, db_name: str) -> list:
    with get_sql_conn(cfg, db_name) as conn:
        cur = conn.cursor()
        cur.execute(
            """
            SELECT TABLE_SCHEMA + '.' + TABLE_NAME AS full_name
            FROM INFORMATION_SCHEMA.TABLES
            WHERE TABLE_TYPE = 'BASE TABLE'
              AND (TABLE_NAME LIKE 'mtemp%' OR TABLE_NAME LIKE '%mtemp%')
            ORDER BY
                CASE WHEN TABLE_NAME LIKE 'mtemp%' THEN 0 ELSE 1 END,
                TABLE_NAME
            """
        )
        return [r[0] for r in cur.fetchall()]


def get_table_columns(conn, raw_table: str) -> set:
    schema_name, table_name = split_schema_table(raw_table)
    cur = conn.cursor()
    cur.execute(
        "SELECT COLUMN_NAME FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_SCHEMA = ? AND TABLE_NAME = ?",
        (schema_name, table_name),
    )
    return {r[0].lower() for r in cur.fetchall()}


def build_where_clause(filter_mode: str, cols: set, col_code: str = None):
    clauses = []
    params = []

    has_marks1 = "marks1" in cols
    has_status = "status" in cols
    has_fsl = "form_sl" in cols
    has_ems = "ems_present" in cols

    if filter_mode in ("grouped_abs", "grouped_ems", "abs_only"):
        if has_marks1 and has_status:
            clauses.append("(marks1 = -999 OR marks1 IS NULL) AND (status <> 'abs' OR status IS NULL)")
        if filter_mode == "grouped_ems" and has_ems:
            clauses.append("ems_present = 'P'")
    elif filter_mode == "missing_fsl" and has_fsl:
        clauses.append("(form_sl IS NULL OR LTRIM(RTRIM(CAST(form_sl AS NVARCHAR(50)))) = '')")

    if col_code is not None and "col_code" in cols:
        clauses.append("LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) = ?")
        params.append(col_code.strip())

    where_sql = ("WHERE " + " AND ".join(clauses)) if clauses else ""
    return where_sql, params


def get_preset_sql(table_name: str, filter_mode: str) -> str:
    quoted = quote_schema_table(table_name or "dbo.mtemp_bedhons_1y2s_24")
    if filter_mode == "grouped_ems":
        return (
            f"SELECT\n"
            f"    col_code,\n"
            f"    c_code,\n"
            f"    reg_no,\n"
            f"    pap_code,\n"
            f"    MAX(ISNULL(CAST(form_sl AS NVARCHAR(50)), '')) AS form_sl\n"
            f"FROM {quoted}\n"
            f"WHERE (marks1 = -999 OR marks1 IS NULL)\n"
            f"  AND (status <> 'abs' OR status IS NULL)\n"
            f"  AND ems_present = 'P'\n"
            f"GROUP BY col_code, c_code, reg_no, pap_code\n"
            f"ORDER BY col_code, reg_no, pap_code"
        )
    if filter_mode == "abs_only":
        return (
            f"SELECT\n"
            f"    col_code,\n"
            f"    c_code,\n"
            f"    reg_no,\n"
            f"    pap_code,\n"
            f"    ISNULL(CAST(form_sl AS NVARCHAR(50)), '') AS form_sl,\n"
            f"    ISNULL(CAST(status AS NVARCHAR(20)), '') AS status,\n"
            f"    marks1\n"
            f"FROM {quoted}\n"
            f"WHERE (marks1 = -999 OR marks1 IS NULL)\n"
            f"  AND (status <> 'abs' OR status IS NULL)\n"
            f"ORDER BY col_code, reg_no, pap_code"
        )
    if filter_mode == "missing_fsl":
        return (
            f"SELECT\n"
            f"    col_code,\n"
            f"    c_code,\n"
            f"    reg_no,\n"
            f"    pap_code,\n"
            f"    ISNULL(CAST(form_sl AS NVARCHAR(50)), '') AS form_sl,\n"
            f"    ISNULL(CAST(status AS NVARCHAR(20)), '') AS status\n"
            f"FROM {quoted}\n"
            f"WHERE form_sl IS NULL OR LTRIM(RTRIM(CAST(form_sl AS NVARCHAR(50)))) = ''\n"
            f"ORDER BY col_code, reg_no, pap_code"
        )
    if filter_mode == "all_top1000":
        return (
            f"SELECT TOP 1000\n"
            f"    col_code,\n"
            f"    c_code,\n"
            f"    reg_no,\n"
            f"    pap_code,\n"
            f"    ISNULL(CAST(form_sl AS NVARCHAR(50)), '') AS form_sl,\n"
            f"    ISNULL(CAST(status AS NVARCHAR(20)), '') AS status\n"
            f"FROM {quoted}\n"
            f"ORDER BY col_code, reg_no, pap_code"
        )
    # Default: grouped_abs
    return (
        f"SELECT\n"
        f"    col_code,\n"
        f"    c_code,\n"
        f"    reg_no,\n"
        f"    pap_code,\n"
        f"    MAX(ISNULL(CAST(form_sl AS NVARCHAR(50)), '')) AS form_sl\n"
        f"FROM {quoted}\n"
        f"WHERE (marks1 = -999 OR marks1 IS NULL)\n"
        f"  AND (status <> 'abs' OR status IS NULL)\n"
        f"GROUP BY col_code, c_code, reg_no, pap_code\n"
        f"ORDER BY col_code, reg_no, pap_code"
    )


def strip_outer_order_by(sql_text: str) -> str:
    """Strip trailing semicolon and top-level ORDER BY so SQL Server allows wrapping in a CTE/subquery."""
    cleaned = (sql_text or "").strip().rstrip(";").strip()
    if not cleaned:
        return ""
    depth = 0
    in_single = False
    last_order_pos = -1
    i = 0
    n = len(cleaned)
    while i < n:
        ch = cleaned[i]
        if ch == "'":
            in_single = not in_single
        elif not in_single:
            if ch == "(":
                depth += 1
            elif ch == ")":
                depth = max(0, depth - 1)
            elif depth == 0 and cleaned[i : i + 5].lower() == "order":
                prev_ok = (i == 0) or not (cleaned[i - 1].isalnum() or cleaned[i - 1] == "_")
                m = re.match(r"order\s+by\b", cleaned[i:], re.IGNORECASE)
                if prev_ok and m:
                    last_order_pos = i
        i += 1
    if last_order_pos != -1:
        return cleaned[:last_order_pos].strip()
    return cleaned


def test_custom_query(cfg: dict, db_name: str, custom_sql: str) -> dict:
    base_sql = strip_outer_order_by(custom_sql)
    if not base_sql:
        return {"ok": False, "error": "Query cannot be empty."}
    if not re.match(r"^\s*(SELECT|WITH)\b", base_sql, re.IGNORECASE):
        return {"ok": False, "error": "Only SELECT / WITH queries are allowed."}
    with get_sql_conn(cfg, db_name) as conn:
        cur = conn.cursor()
        cur.execute(f"SELECT TOP 1 * FROM ({base_sql}) AS q")
        cols = [d[0].lower() for d in (cur.description or [])]
        missing = [req for req in ("col_code", "reg_no") if req not in cols]
        if missing:
            return {
                "ok": False,
                "error": f"Query must return columns: {', '.join(missing)}. Found: {', '.join(cols)}",
            }
        cur.execute(f"SELECT COUNT(*), COUNT(DISTINCT col_code) FROM ({base_sql}) AS q")
        cnt_row = cur.fetchone()
        return {
            "ok": True,
            "total_rows": int(cnt_row[0] or 0),
            "total_colleges": int(cnt_row[1] or 0),
            "columns": cols,
        }


def get_colleges_summary(cfg: dict, db_name: str, table_name: str, filter_mode: str) -> list:
    custom_sql = (cfg.get("custom_sql") or "").strip()
    with get_sql_conn(cfg, db_name) as conn:
        if filter_mode == "custom_sql" and custom_sql:
            base_sql = strip_outer_order_by(custom_sql)
            cur = conn.cursor()
            cur.execute(f"SELECT TOP 0 * FROM ({base_sql}) AS q")
            q_cols = {d[0].lower() for d in (cur.description or [])}
            has_fsl = "form_sl" in q_cols or "sl_no" in q_cols
            fsl_col = "form_sl" if "form_sl" in q_cols else ("sl_no" if "sl_no" in q_cols else "''")
            fsl_expr = (
                f"SUM(CASE WHEN {fsl_col} IS NOT NULL AND LTRIM(RTRIM(CAST({fsl_col} AS NVARCHAR(50)))) <> '' THEN 1 ELSE 0 END)"
                if has_fsl
                else "0"
            )
            miss_expr = (
                f"SUM(CASE WHEN {fsl_col} IS NULL OR LTRIM(RTRIM(CAST({fsl_col} AS NVARCHAR(50)))) = '' THEN 1 ELSE 0 END)"
                if has_fsl
                else "COUNT(*)"
            )
            sql = f"""
                SELECT
                    LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) AS col_code,
                    COUNT(*) AS total_rows,
                    {fsl_expr} AS entered_rows,
                    {miss_expr} AS missing_rows,
                    0 AS abs_rows
                FROM ({base_sql}) AS q
                GROUP BY LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50))))
                ORDER BY col_code
            """
            cur.execute(sql)
            rows = cur.fetchall()
        else:
            quoted = quote_schema_table(table_name)
            cols = get_table_columns(conn, table_name)
            if "col_code" not in cols:
                return []

            where_sql, params = build_where_clause(filter_mode, cols)
            has_fsl = "form_sl" in cols
            has_status = "status" in cols
            is_grouped = filter_mode in ("grouped_abs", "grouped_ems")

            if is_grouped:
                group_cols = ["LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50))))"]
                if "c_code" in cols:
                    group_cols.append("LTRIM(RTRIM(CAST(ISNULL(c_code,'') AS NVARCHAR(50))))")
                if "reg_no" in cols:
                    group_cols.append("LTRIM(RTRIM(CAST(reg_no AS NVARCHAR(50))))")
                if "pap_code" in cols:
                    group_cols.append("LTRIM(RTRIM(CAST(pap_code AS NVARCHAR(50))))")

                fsl_agg = "MAX(LTRIM(RTRIM(ISNULL(CAST(form_sl AS NVARCHAR(50)), ''))))" if has_fsl else "''"
                sql = f"""
                    SELECT
                        t.col_code,
                        COUNT(*) AS total_rows,
                        SUM(CASE WHEN t.form_sl <> '' THEN 1 ELSE 0 END) AS entered_rows,
                        SUM(CASE WHEN t.form_sl = '' THEN 1 ELSE 0 END) AS missing_rows,
                        0 AS abs_rows
                    FROM (
                        SELECT
                            LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) AS col_code,
                            {fsl_agg} AS form_sl
                        FROM {quoted}
                        {where_sql}
                        GROUP BY {', '.join(group_cols)}
                    ) t
                    GROUP BY t.col_code
                    ORDER BY t.col_code
                """
            else:
                fsl_expr = (
                    "SUM(CASE WHEN form_sl IS NOT NULL AND LTRIM(RTRIM(CAST(form_sl AS NVARCHAR(50)))) <> '' THEN 1 ELSE 0 END)"
                    if has_fsl
                    else "0"
                )
                miss_expr = (
                    "SUM(CASE WHEN form_sl IS NULL OR LTRIM(RTRIM(CAST(form_sl AS NVARCHAR(50)))) = '' THEN 1 ELSE 0 END)"
                    if has_fsl
                    else "COUNT(*)"
                )
                abs_expr = (
                    "SUM(CASE WHEN LOWER(LTRIM(RTRIM(ISNULL(CAST(status AS NVARCHAR(20)), '')))) = 'abs' THEN 1 ELSE 0 END)"
                    if has_status
                    else "0"
                )
                sql = f"""
                    SELECT
                        LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) AS col_code,
                        COUNT(*) AS total_rows,
                        {fsl_expr} AS entered_rows,
                        {miss_expr} AS missing_rows,
                        {abs_expr} AS abs_rows
                    FROM {quoted}
                    {where_sql}
                    GROUP BY LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50))))
                    ORDER BY col_code
                """

            cur = conn.cursor()
            cur.execute(sql, params)
            rows = cur.fetchall()

    progress_map = get_progress_map(db_name, table_name, filter_mode)
    locks_map = get_locks_map(db_name, table_name, filter_mode)
    result = []
    for r in rows:
        cc = (r[0] or "").strip()
        prog = progress_map.get(cc, {})
        lock = locks_map.get(cc)
        total = int(r[1] or 0)
        entered = int(r[2] or 0)
        missing = int(r[3] or 0)
        abs_cnt = int(r[4] or 0)
        result.append(
            {
                "col_code": cc,
                "total_rows": total,
                "entered_rows": entered,
                "missing_rows": missing,
                "abs_rows": abs_cnt,
                "progress_status": prog.get("status", "not_started"),
                "last_row_index": prog.get("last_row_index", 0),
                "last_reg_no": prog.get("last_reg_no", ""),
                "last_pap_code": prog.get("last_pap_code", ""),
                "last_operator": prog.get("last_operator", ""),
                "updated_at": prog.get("updated_at", ""),
                "locked_by": lock["operator_name"] if lock else "",
                "locked_session": lock["session_id"] if lock else "",
                "locked_at": lock["locked_at"] if lock else "",
            }
        )
    return result


def get_college_rows(cfg: dict, db_name: str, table_name: str, filter_mode: str, col_code: str) -> list:
    custom_sql = (cfg.get("custom_sql") or "").strip()
    with get_sql_conn(cfg, db_name) as conn:
        if filter_mode == "custom_sql" and custom_sql:
            base_sql = strip_outer_order_by(custom_sql)
            cur = conn.cursor()
            cur.execute(f"SELECT TOP 0 * FROM ({base_sql}) AS q")
            q_cols = {d[0].lower() for d in (cur.description or [])}
            c_expr = "LTRIM(RTRIM(ISNULL(CAST(c_code AS NVARCHAR(50)), '')))" if "c_code" in q_cols else "''"
            reg_expr = "LTRIM(RTRIM(ISNULL(CAST(reg_no AS NVARCHAR(50)), '')))" if "reg_no" in q_cols else "''"
            pap_expr = "LTRIM(RTRIM(ISNULL(CAST(pap_code AS NVARCHAR(50)), '')))" if "pap_code" in q_cols else "''"
            col_expr = "LTRIM(RTRIM(ISNULL(CAST(col_code AS NVARCHAR(50)), '')))"
            fsl_src = "form_sl" if "form_sl" in q_cols else ("sl_no" if "sl_no" in q_cols else None)
            fsl_expr = f"LTRIM(RTRIM(ISNULL(CAST({fsl_src} AS NVARCHAR(50)), '')))" if fsl_src else "''"
            st_expr = "LTRIM(RTRIM(ISNULL(CAST(status AS NVARCHAR(20)), '')))" if "status" in q_cols else "''"
            mk_expr = "ISNULL(CAST(marks1 AS NVARCHAR(20)), '')" if "marks1" in q_cols else "''"
            ems_expr = "ISNULL(CAST(ems_present AS NVARCHAR(10)), '')" if "ems_present" in q_cols else "''"
            order_by = f"{col_expr}, {reg_expr}, {pap_expr}" if ("reg_no" in q_cols and "pap_code" in q_cols) else col_expr
            sql = f"""
                SELECT
                    ROW_NUMBER() OVER (ORDER BY {order_by}) AS [no],
                    {col_expr} AS col_code,
                    {c_expr} AS c_code,
                    {reg_expr} AS reg_no,
                    {pap_expr} AS pap_code,
                    {fsl_expr} AS form_sl,
                    {st_expr} AS status,
                    {mk_expr} AS marks1,
                    {ems_expr} AS ems_present
                FROM ({base_sql}) AS q
                WHERE LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) = ?
                ORDER BY {order_by}
            """
            cur.execute(sql, [col_code.strip()])
        else:
            quoted = quote_schema_table(table_name)
            cols = get_table_columns(conn, table_name)
            where_sql, params = build_where_clause(filter_mode, cols, col_code=col_code)
            is_grouped = filter_mode in ("grouped_abs", "grouped_ems")

            c_col = "LTRIM(RTRIM(ISNULL(CAST(c_code AS NVARCHAR(50)), '')))" if "c_code" in cols else "''"
            reg_col = "LTRIM(RTRIM(ISNULL(CAST(reg_no AS NVARCHAR(50)), '')))" if "reg_no" in cols else "''"
            pap_col = "LTRIM(RTRIM(ISNULL(CAST(pap_code AS NVARCHAR(50)), '')))" if "pap_code" in cols else "''"
            col_col = "LTRIM(RTRIM(ISNULL(CAST(col_code AS NVARCHAR(50)), '')))" if "col_code" in cols else "''"
            fsl_col = "LTRIM(RTRIM(ISNULL(CAST(form_sl AS NVARCHAR(50)), '')))" if "form_sl" in cols else "''"

            if is_grouped:
                group_by = [col_col, c_col, reg_col, pap_col]
                group_by = [g for g in group_by if g != "''"]
                fsl_agg = f"MAX({fsl_col})" if "form_sl" in cols else "''"
                ems_agg = "MAX(ISNULL(CAST(ems_present AS NVARCHAR(10)), ''))" if "ems_present" in cols else "''"
                order_by = f"{col_col}, {reg_col}, {pap_col}" if ("reg_no" in cols and "pap_code" in cols) else col_col
                sql = f"""
                    SELECT
                        ROW_NUMBER() OVER (ORDER BY {col_col}, {c_col}, {reg_col}, {pap_col}) AS [no],
                        {col_col} AS col_code,
                        {c_col} AS c_code,
                        {reg_col} AS reg_no,
                        {pap_col} AS pap_code,
                        {fsl_agg} AS form_sl,
                        '' AS status,
                        '' AS marks1,
                        {ems_agg} AS ems_present
                    FROM {quoted}
                    {where_sql}
                    GROUP BY {', '.join(group_by)}
                    ORDER BY {order_by}
                """
            else:
                top_clause = "TOP 1000 " if filter_mode == "all_top1000" else ""
                status_col = "LTRIM(RTRIM(ISNULL(CAST(status AS NVARCHAR(20)), '')))" if "status" in cols else "''"
                marks_col = "ISNULL(CAST(marks1 AS NVARCHAR(20)), '')" if "marks1" in cols else "''"
                ems_col = "ISNULL(CAST(ems_present AS NVARCHAR(10)), '')" if "ems_present" in cols else "''"
                order_by = f"{col_col}, {reg_col}, {pap_col}" if ("reg_no" in cols and "pap_code" in cols) else col_col
                sql = f"""
                    SELECT {top_clause}
                        ROW_NUMBER() OVER (ORDER BY {order_by}) AS [no],
                        {col_col} AS col_code,
                        {c_col} AS c_code,
                        {reg_col} AS reg_no,
                        {pap_col} AS pap_code,
                        {fsl_col} AS form_sl,
                        {status_col} AS status,
                        {marks_col} AS marks1,
                        {ems_col} AS ems_present
                    FROM {quoted}
                    {where_sql}
                    ORDER BY {order_by}
                """

            cur = conn.cursor()
            cur.execute(sql, params)
        out = []
        for idx, r in enumerate(cur.fetchall()):
            out.append(
                {
                    "idx": idx,
                    "no": int(r[0]),
                    "col_code": r[1] or "",
                    "c_code": r[2] or "",
                    "reg_no": r[3] or "",
                    "pap_code": r[4] or "",
                    "form_sl": r[5] or "",
                    "status": r[6] or "",
                    "marks1": r[7] or "",
                    "ems_present": r[8] or "",
                }
            )
        return out


def save_form_sl(
    cfg: dict,
    db_name: str,
    table_name: str,
    reg_no: str,
    pap_code: str,
    form_sl: str,
    col_code: str = None,
    expected_form_sl: str = None,
    force: bool = False,
) -> dict:
    quoted = quote_schema_table(table_name)
    with get_sql_conn(cfg, db_name) as conn:
        cols = get_table_columns(conn, table_name)
        if "form_sl" not in cols:
            raise ValueError("Selected table does not have a form_sl column.")
        where_parts = ["LTRIM(RTRIM(CAST(reg_no AS NVARCHAR(50)))) = ?"]
        where_params = [reg_no.strip()]
        if pap_code and "pap_code" in cols:
            where_parts.append("LTRIM(RTRIM(CAST(pap_code AS NVARCHAR(50)))) = ?")
            where_params.append(pap_code.strip())
        if col_code and "col_code" in cols:
            where_parts.append("LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) = ?")
            where_params.append(col_code.strip())

        where_clause = " AND ".join(where_parts)
        cur = conn.cursor()

        # Optimistic concurrency check: prevent silent overwrite if another user modified this row
        if expected_form_sl is not None and not force:
            cur.execute(
                f"SELECT MAX(LTRIM(RTRIM(ISNULL(CAST([form_sl] AS NVARCHAR(50)), '')))) FROM {quoted} WHERE {where_clause}",
                where_params,
            )
            row = cur.fetchone()
            current_db_val = (row[0] or "").strip() if row else ""
            if current_db_val != expected_form_sl.strip():
                return {
                    "ok": False,
                    "conflict": True,
                    "current_form_sl": current_db_val,
                    "affected": 0,
                }

        new_val = None if not form_sl.strip() else form_sl.strip()
        sql = f"UPDATE {quoted} SET [form_sl] = ? WHERE {where_clause}"
        cur.execute(sql, [new_val] + where_params)
        affected = cur.rowcount
        conn.commit()
        return {"ok": True, "conflict": False, "affected": affected}


def update_absent_status(cfg: dict, db_name: str, table_name: str, items: list, mark_absent: bool) -> int:
    quoted = quote_schema_table(table_name)
    total_affected = 0
    with get_sql_conn(cfg, db_name) as conn:
        cols = get_table_columns(conn, table_name)
        if "status" not in cols:
            raise ValueError("Selected table does not have a status column.")
        has_marks1 = "marks1" in cols
        set_clause = "[status] = ?" + (", [marks1] = -999" if (mark_absent and has_marks1) else "")
        cur = conn.cursor()
        for it in items:
            reg = (it.get("reg_no") or "").strip()
            pap = (it.get("pap_code") or "").strip()
            if not reg:
                continue
            where_parts = ["LTRIM(RTRIM(CAST(reg_no AS NVARCHAR(50)))) = ?"]
            params = ["abs" if mark_absent else None, reg]
            if pap and "pap_code" in cols:
                where_parts.append("LTRIM(RTRIM(CAST(pap_code AS NVARCHAR(50)))) = ?")
                params.append(pap)
            sql = f"UPDATE {quoted} SET {set_clause} WHERE {' AND '.join(where_parts)}"
            cur.execute(sql, params)
            total_affected += cur.rowcount
        conn.commit()
    return total_affected


def get_progress_map(db_name: str, table_name: str, filter_mode: str) -> dict:
    init_state_db()
    with get_sqlite_conn() as conn:
        rows = conn.execute(
            """
            SELECT * FROM college_progress
            WHERE database_name = ? AND table_name = ? AND filter_mode = ?
            """,
            (db_name, table_name, filter_mode),
        ).fetchall()
        return {r["col_code"]: dict(r) for r in rows}


def get_college_progress(db_name: str, table_name: str, filter_mode: str, col_code: str) -> dict:
    init_state_db()
    with get_sqlite_conn() as conn:
        row = conn.execute(
            """
            SELECT * FROM college_progress
            WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ?
            """,
            (db_name, table_name, filter_mode, col_code),
        ).fetchone()
        return dict(row) if row else {}


def upsert_college_progress(
    db_name: str,
    table_name: str,
    filter_mode: str,
    col_code: str,
    last_reg_no: str,
    last_pap_code: str,
    last_row_index: int,
    status: str,
    entered_count: int = 0,
    total_count: int = 0,
    last_operator: str = "",
):
    init_state_db()
    now = datetime.now().isoformat(timespec="seconds")
    with get_sqlite_conn() as conn:
        conn.execute(
            """
            INSERT INTO college_progress (
                database_name, table_name, filter_mode, col_code,
                last_reg_no, last_pap_code, last_row_index, status,
                entered_count, total_count, last_operator, updated_at
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(database_name, table_name, filter_mode, col_code) DO UPDATE SET
                last_reg_no = excluded.last_reg_no,
                last_pap_code = excluded.last_pap_code,
                last_row_index = excluded.last_row_index,
                status = excluded.status,
                entered_count = CASE WHEN excluded.total_count > 0 THEN excluded.entered_count ELSE college_progress.entered_count END,
                total_count = CASE WHEN excluded.total_count > 0 THEN excluded.total_count ELSE college_progress.total_count END,
                last_operator = CASE WHEN excluded.last_operator <> '' THEN excluded.last_operator ELSE college_progress.last_operator END,
                updated_at = excluded.updated_at
            """,
            (
                db_name,
                table_name,
                filter_mode,
                col_code,
                last_reg_no,
                last_pap_code,
                int(last_row_index),
                status,
                int(entered_count),
                int(total_count),
                last_operator,
                now,
            ),
        )
        conn.commit()


def _prune_expired_locks(conn):
    cutoff = (datetime.now() - timedelta(minutes=LOCK_TTL_MINUTES)).isoformat(timespec="seconds")
    conn.execute("DELETE FROM college_locks WHERE heartbeat_at < ?", (cutoff,))


def get_locks_map(db_name: str, table_name: str, filter_mode: str) -> dict:
    init_state_db()
    with get_sqlite_conn() as conn:
        _prune_expired_locks(conn)
        conn.commit()
        rows = conn.execute(
            """
            SELECT * FROM college_locks
            WHERE database_name = ? AND table_name = ? AND filter_mode = ?
            """,
            (db_name, table_name, filter_mode),
        ).fetchall()
        return {r["col_code"]: dict(r) for r in rows}


def claim_college_lock(
    db_name: str, table_name: str, filter_mode: str, col_code: str, operator_name: str, session_id: str
) -> dict:
    init_state_db()
    now = datetime.now().isoformat(timespec="seconds")
    with get_sqlite_conn() as conn:
        conn.execute("BEGIN IMMEDIATE")
        _prune_expired_locks(conn)
        existing = conn.execute(
            """
            SELECT operator_name, session_id, locked_at FROM college_locks
            WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ?
            """,
            (db_name, table_name, filter_mode, col_code),
        ).fetchone()
        if existing and existing["session_id"] != session_id:
            conn.commit()
            return {
                "ok": False,
                "locked_by": existing["operator_name"],
                "locked_at": existing["locked_at"],
            }
        conn.execute(
            """
            INSERT INTO college_locks (
                database_name, table_name, filter_mode, col_code,
                operator_name, session_id, locked_at, heartbeat_at
            ) VALUES (?, ?, ?, ?, ?, ?, ?, ?)
            ON CONFLICT(database_name, table_name, filter_mode, col_code) DO UPDATE SET
                operator_name = excluded.operator_name,
                session_id = excluded.session_id,
                heartbeat_at = excluded.heartbeat_at
            """,
            (db_name, table_name, filter_mode, col_code, operator_name, session_id, now, now),
        )
        conn.commit()
        return {"ok": True}


def heartbeat_college_lock(db_name: str, table_name: str, filter_mode: str, col_code: str, session_id: str):
    init_state_db()
    now = datetime.now().isoformat(timespec="seconds")
    with get_sqlite_conn() as conn:
        conn.execute(
            """
            UPDATE college_locks SET heartbeat_at = ?
            WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ? AND session_id = ?
            """,
            (now, db_name, table_name, filter_mode, col_code, session_id),
        )
        conn.commit()


def release_college_lock(
    db_name: str, table_name: str, filter_mode: str, col_code: str = None, session_id: str = None
):
    init_state_db()
    with get_sqlite_conn() as conn:
        if col_code and session_id:
            conn.execute(
                """
                DELETE FROM college_locks
                WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ? AND session_id = ?
                """,
                (db_name, table_name, filter_mode, col_code, session_id),
            )
        elif col_code:
            conn.execute(
                """
                DELETE FROM college_locks
                WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ?
                """,
                (db_name, table_name, filter_mode, col_code),
            )
        else:
            conn.execute(
                """
                DELETE FROM college_locks
                WHERE database_name = ? AND table_name = ? AND filter_mode = ?
                """,
                (db_name, table_name, filter_mode),
            )
        conn.commit()


def reset_college_progress(db_name: str, table_name: str, filter_mode: str, col_code: str = None):
    init_state_db()
    with get_sqlite_conn() as conn:
        if col_code:
            conn.execute(
                """
                DELETE FROM college_progress
                WHERE database_name = ? AND table_name = ? AND filter_mode = ? AND col_code = ?
                """,
                (db_name, table_name, filter_mode, col_code),
            )
        else:
            conn.execute(
                """
                DELETE FROM college_progress
                WHERE database_name = ? AND table_name = ? AND filter_mode = ?
                """,
                (db_name, table_name, filter_mode),
            )
        conn.commit()


def export_csv_bytes(cfg: dict, db_name: str, table_name: str, filter_mode: str, col_code: str = None) -> bytes:
    custom_sql = (cfg.get("custom_sql") or "").strip()
    with get_sql_conn(cfg, db_name) as conn:
        cur = conn.cursor()
        if filter_mode == "custom_sql" and custom_sql:
            base_sql = strip_outer_order_by(custom_sql)
            if col_code:
                cur.execute(
                    f"SELECT * FROM ({base_sql}) AS q WHERE LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) = ?",
                    [col_code.strip()],
                )
            else:
                cur.execute(f"SELECT * FROM ({base_sql}) AS q")
        else:
            quoted = quote_schema_table(table_name)
            cols = get_table_columns(conn, table_name)
            where_sql, params = build_where_clause(filter_mode, cols, col_code=col_code)
            is_grouped = filter_mode in ("grouped_abs", "grouped_ems")

            c_col = "LTRIM(RTRIM(ISNULL(CAST(c_code AS NVARCHAR(50)), '')))" if "c_code" in cols else "''"
            reg_col = "LTRIM(RTRIM(ISNULL(CAST(reg_no AS NVARCHAR(50)), '')))" if "reg_no" in cols else "''"
            pap_col = "LTRIM(RTRIM(ISNULL(CAST(pap_code AS NVARCHAR(50)), '')))" if "pap_code" in cols else "''"
            col_col = "LTRIM(RTRIM(ISNULL(CAST(col_code AS NVARCHAR(50)), '')))" if "col_code" in cols else "''"
            fsl_col = "LTRIM(RTRIM(ISNULL(CAST(form_sl AS NVARCHAR(50)), '')))" if "form_sl" in cols else "''"

            if is_grouped:
                group_by = [col_col, c_col, reg_col, pap_col]
                group_by = [g for g in group_by if g != "''"]
                fsl_agg = f"MAX({fsl_col})" if "form_sl" in cols else "''"
                sql = f"""
                    SELECT
                        ROW_NUMBER() OVER (ORDER BY {col_col}, {c_col}, {reg_col}, {pap_col}) AS [no],
                        {col_col} AS col_code,
                        {c_col} AS c_code,
                        {reg_col} AS reg_no,
                        {pap_col} AS pap_code,
                        {fsl_agg} AS form_sl
                    FROM {quoted}
                    {where_sql}
                    GROUP BY {', '.join(group_by)}
                    ORDER BY {col_col}, {reg_col}, {pap_col}
                """
            else:
                top_clause = "TOP 1000 " if filter_mode == "all_top1000" else ""
                status_col = "LTRIM(RTRIM(ISNULL(CAST(status AS NVARCHAR(20)), '')))" if "status" in cols else "''"
                sql = f"""
                    SELECT {top_clause}
                        {col_col} AS col_code,
                        {c_col} AS c_code,
                        {reg_col} AS reg_no,
                        {pap_col} AS pap_code,
                        {fsl_col} AS form_sl,
                        {status_col} AS status
                    FROM {quoted}
                    {where_sql}
                    ORDER BY {col_col}, {reg_col}, {pap_col}
                """

            cur.execute(sql, params)
        headers = [d[0] for d in cur.description]
        buf = io.StringIO()
        writer = csv.writer(buf)
        writer.writerow(headers)
        for row in cur.fetchall():
            writer.writerow(["" if v is None else str(v) for v in row])
        return buf.getvalue().encode("utf-8-sig")


def generate_absent_wanting_html(
    cfg: dict,
    db_name: str,
    table_name: str,
    heading: str,
    ems_present_only: bool = False,
    col_code: str = None,
) -> str:
    quoted = quote_schema_table(table_name)
    with get_sql_conn(cfg, db_name) as conn:
        cur = conn.cursor()
        if not ems_present_only and not col_code:
            cur.execute("SELECT OBJECT_ID('dbo.usp_AbsentWantingHTML', 'P')")
            proc_obj = cur.fetchone()
            if proc_obj and proc_obj[0] is not None:
                cur.execute("EXEC dbo.usp_AbsentWantingHTML @table_name = ?, @heading = ?", (table_name, heading))
                row = cur.fetchone()
                if row and row[0]:
                    return str(row[0])

        cols = get_table_columns(conn, table_name)
        c_col = "ISNULL(CAST(c_code AS NVARCHAR(50)), '')" if "c_code" in cols else "''"
        col_col = "ISNULL(CAST(col_code AS NVARCHAR(50)), '')" if "col_code" in cols else "''"
        fsl_col = "MAX(ISNULL(CAST(form_sl AS NVARCHAR(30)), ''))" if "form_sl" in cols else "''"
        clauses = []
        params = []
        if "marks1" in cols and "status" in cols:
            clauses.append("(marks1 = -999 OR marks1 IS NULL) AND (status <> 'abs' OR status IS NULL)")
        if ems_present_only and "ems_present" in cols:
            clauses.append("ems_present = 'P'")
        if col_code and "col_code" in cols:
            clauses.append("LTRIM(RTRIM(CAST(col_code AS NVARCHAR(50)))) = ?")
            params.append(col_code.strip())
        where_sql = ("WHERE " + " AND ".join(clauses)) if clauses else ""
        sql = f"""
            SELECT {col_col} AS col_code, {c_col} AS c_code,
                   CAST(reg_no AS NVARCHAR(30)) AS reg_no,
                   CAST(pap_code AS NVARCHAR(30)) AS pap_code,
                   {fsl_col} AS form_sl
            FROM {quoted}
            {where_sql}
            GROUP BY {col_col}, {c_col}, reg_no, pap_code
            ORDER BY {col_col}, {c_col}, reg_no, pap_code
        """
        cur.execute(sql, params)
        rows = cur.fetchall()

    if not rows:
        return ""

    groups = {}
    for r in rows:
        key = (str(r[0] or "").strip(), str(r[1] or "").strip())
        groups.setdefault(key, []).append((str(r[2] or "").strip(), str(r[3] or "").strip(), str(r[4] or "").strip()))

    now_str = datetime.now().strftime("%d %b %Y %H:%M")
    body_rows = []
    for (col_c, cen_c), items in groups.items():
        body_rows.append(
            f'<tr><td colspan="4" class="grouphead">College: {col_c} &nbsp;|&nbsp; Center: {cen_c}</td></tr>'
        )
        for idx, (reg, pap, fsl) in enumerate(items, start=1):
            fsl_html = fsl if fsl else "&nbsp;"
            body_rows.append(
                f'<tr><td class="sl">{idx}</td><td class="reg">{reg}</td><td class="pap">{pap}</td><td class="formsl">{fsl_html}</td></tr>'
            )

    return f"""<!DOCTYPE html>
<html>
<head>
<meta charset="UTF-8">
<title>{heading}</title>
<style>
  body {{ font-family: Arial, sans-serif; font-size: 11px; margin: 12px; }}
  .container {{ max-width: 720px; margin: 0 auto; }}
  h2 {{ text-align: center; margin: 0 0 2px 0; font-size: 16px; }}
  .sub {{ text-align: center; margin: 0 0 14px 0; font-size: 11px; color: #555; }}
  table {{ border-collapse: collapse; width: 100%; }}
  th, td {{ border: 1px solid #999; padding: 3px 8px; text-align: center; }}
  th {{ background-color: #f0f0f0; }}
  th.sl, td.sl {{ width: 36px; }}
  th.reg, td.reg {{ width: 110px; }}
  th.pap, td.pap {{ width: 90px; }}
  th.formsl, td.formsl {{ width: 90px; }}
  tr {{ page-break-inside: avoid; }}
  td.grouphead {{ text-align: left; font-weight: bold; background: #fafafa; padding-top: 8px; }}
  thead {{ display: table-header-group; }}
  tfoot {{ display: table-footer-group; }}
  tfoot td {{ text-align: left; border: none; padding-top: 24px; font-size: 11px; }}
  @media print {{ .no-print {{ display: none; }} }}
</style>
</head>
<body>
<div class="container">
  <div class="no-print" style="text-align:right;margin-bottom:8px;">
    <button onclick="window.print()" style="padding:6px 14px;cursor:pointer;">Print Sheet</button>
  </div>
  <h2>{heading}</h2>
  <div class="sub">Total Absent/Wanting: {len(rows)} &nbsp;|&nbsp; Generated: {now_str}</div>
  <table>
    <thead><tr><th class="sl">SL</th><th class="reg">Reg No</th><th class="pap">Paper Code</th><th class="formsl">Form SL</th></tr></thead>
    <tfoot><tr><td colspan="4">Signature of Invigilator: ________________________ &nbsp;&nbsp;&nbsp;&nbsp; Signature of Center-in-Charge: ________________________</td></tr></tfoot>
    <tbody>
      {''.join(body_rows)}
    </tbody>
  </table>
</div>
</body>
</html>"""
