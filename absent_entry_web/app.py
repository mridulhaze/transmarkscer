import os
import uuid
from functools import wraps
from flask import Flask, jsonify, redirect, render_template, request, Response, session, url_for
import db

app = Flask(__name__)
app.secret_key = os.environ.get("ABSENT_WEB_SECRET", "nu-absent-entry-web-secret-2026")
db.init_state_db()


def get_operator_identity():
    if not session.get("operator_sid"):
        session["operator_sid"] = uuid.uuid4().hex[:12]
    return (session.get("operator_name") or "").strip(), session["operator_sid"]


def admin_required(fn):
    @wraps(fn)
    def wrapper(*args, **kwargs):
        if not session.get("is_admin"):
            if request.path.startswith("/api/"):
                return jsonify({"ok": False, "error": "Admin authentication required"}), 401
            return redirect(url_for("admin_login"))
        return fn(*args, **kwargs)

    return wrapper


@app.route("/")
def index():
    cfg = db.get_settings()
    op_name, op_sid = get_operator_identity()
    return render_template(
        "index.html",
        heading=cfg["heading"],
        filter_label=db.FILTER_MODES.get(cfg["filter_mode"], cfg["filter_mode"]),
        table_name=cfg["table_name"],
        database_name=cfg["database_name"],
        operator_name=op_name,
        operator_sid=op_sid,
    )


@app.route("/admin/login", methods=["GET", "POST"])
def admin_login():
    error = None
    if request.method == "POST":
        password = request.form.get("password", "")
        cfg = db.get_settings()
        if db.verify_password(password, cfg["admin_password_hash"]):
            session["is_admin"] = True
            return redirect(url_for("admin_panel"))
        error = "Invalid admin password."
    return render_template("admin_login.html", error=error)


@app.route("/admin/logout")
def admin_logout():
    session.pop("is_admin", None)
    return redirect(url_for("index"))


@app.route("/admin")
@admin_required
def admin_panel():
    cfg = db.get_settings()
    initial_query = (
        cfg["custom_sql"].strip()
        if cfg["filter_mode"] == "custom_sql" and (cfg.get("custom_sql") or "").strip()
        else db.get_preset_sql(cfg["table_name"], cfg["filter_mode"])
    )
    return render_template("admin.html", cfg=cfg, filter_modes=db.FILTER_MODES, initial_query=initial_query)


# -------------------- OPERATOR APIs --------------------

@app.route("/api/operator/identify", methods=["POST"])
def api_operator_identify():
    data = request.get_json(silent=True) or {}
    name = (data.get("operator_name") or "").strip()[:40]
    if not name:
        return jsonify({"ok": False, "error": "Please enter your name."}), 400
    session["operator_name"] = name
    _, sid = get_operator_identity()
    return jsonify({"ok": True, "operator_name": name, "operator_sid": sid})


@app.route("/api/operator/config")
def api_operator_config():
    cfg = db.get_settings()
    op_name, op_sid = get_operator_identity()
    return jsonify(
        {
            "ok": True,
            "heading": cfg["heading"],
            "database_name": cfg["database_name"],
            "table_name": cfg["table_name"],
            "filter_mode": cfg["filter_mode"],
            "filter_label": db.FILTER_MODES.get(cfg["filter_mode"], cfg["filter_mode"]),
            "operator_name": op_name,
            "operator_sid": op_sid,
        }
    )


@app.route("/api/operator/colleges")
def api_operator_colleges():
    cfg = db.get_settings()
    _, op_sid = get_operator_identity()
    try:
        colleges = db.get_colleges_summary(
            cfg, cfg["database_name"], cfg["table_name"], cfg["filter_mode"]
        )
        for c in colleges:
            c["locked_by_me"] = bool(c.get("locked_session") and c["locked_session"] == op_sid)
        return jsonify({"ok": True, "colleges": colleges})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/operator/college/<col_code>/rows")
def api_operator_college_rows(col_code):
    cfg = db.get_settings()
    op_name, op_sid = get_operator_identity()
    if not op_name:
        return jsonify({"ok": False, "error": "Please enter your operator name first."}), 400

    lock_res = db.claim_college_lock(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code, op_name, op_sid
    )
    if not lock_res["ok"]:
        return jsonify(
            {
                "ok": False,
                "locked": True,
                "error": f"College {col_code} is currently being entered by {lock_res['locked_by']}.",
                "locked_by": lock_res["locked_by"],
            }
        ), 409

    try:
        rows = db.get_college_rows(
            cfg, cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code
        )
        prog = db.get_college_progress(
            cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code
        )
        return jsonify({"ok": True, "rows": rows, "progress": prog})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/operator/college/<col_code>/heartbeat", methods=["POST"])
def api_operator_heartbeat(col_code):
    cfg = db.get_settings()
    _, op_sid = get_operator_identity()
    db.heartbeat_college_lock(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code, op_sid
    )
    return jsonify({"ok": True})


@app.route("/api/operator/save-row", methods=["POST"])
def api_operator_save_row():
    cfg = db.get_settings()
    op_name, op_sid = get_operator_identity()
    data = request.get_json(silent=True) or {}
    reg_no = (data.get("reg_no") or "").strip()
    pap_code = (data.get("pap_code") or "").strip()
    form_sl = (data.get("form_sl") or "").strip()
    col_code = (data.get("col_code") or "").strip()
    expected_form_sl = data.get("expected_form_sl")
    force = bool(data.get("force", False))
    row_index = int(data.get("row_index") or 0)
    entered_count = int(data.get("entered_count") or 0)
    total_count = int(data.get("total_count") or 0)

    if not reg_no:
        return jsonify({"ok": False, "error": "Registration number is required."}), 400

    try:
        res = db.save_form_sl(
            cfg,
            cfg["database_name"],
            cfg["table_name"],
            reg_no,
            pap_code,
            form_sl,
            col_code or None,
            expected_form_sl=expected_form_sl,
            force=force,
        )
        if res.get("conflict"):
            return jsonify(
                {
                    "ok": False,
                    "conflict": True,
                    "current_form_sl": res.get("current_form_sl", ""),
                    "error": f"Conflict: Reg {reg_no} was already updated to '{res.get('current_form_sl', '')}' by another user.",
                }
            ), 409

        if res.get("affected", 0) == 0:
            return jsonify({"ok": False, "error": f"No matching row for Reg {reg_no} / Paper {pap_code}."}), 404

        if col_code:
            db.heartbeat_college_lock(
                cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code, op_sid
            )
            status = "completed" if total_count > 0 and entered_count >= total_count else "in_progress"
            db.upsert_college_progress(
                cfg["database_name"],
                cfg["table_name"],
                cfg["filter_mode"],
                col_code,
                reg_no,
                pap_code,
                row_index,
                status,
                entered_count,
                total_count,
                last_operator=op_name,
            )
        return jsonify({"ok": True, "affected": res["affected"]})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/operator/mark-absent", methods=["POST"])
def api_operator_mark_absent():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    items = data.get("items") or []
    mark_absent = bool(data.get("mark_absent", True))
    if not items:
        return jsonify({"ok": False, "error": "No rows specified."}), 400
    try:
        affected = db.update_absent_status(
            cfg, cfg["database_name"], cfg["table_name"], items, mark_absent
        )
        return jsonify({"ok": True, "affected": affected})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/operator/progress/save-close", methods=["POST"])
def api_operator_save_close():
    cfg = db.get_settings()
    op_name, op_sid = get_operator_identity()
    data = request.get_json(silent=True) or {}
    col_code = (data.get("col_code") or "").strip()
    if not col_code:
        return jsonify({"ok": False, "error": "col_code is required."}), 400
    db.upsert_college_progress(
        cfg["database_name"],
        cfg["table_name"],
        cfg["filter_mode"],
        col_code,
        (data.get("last_reg_no") or "").strip(),
        (data.get("last_pap_code") or "").strip(),
        int(data.get("last_row_index") or 0),
        "saved_closed",
        int(data.get("entered_count") or 0),
        int(data.get("total_count") or 0),
        last_operator=op_name,
    )
    db.release_college_lock(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code, op_sid
    )
    return jsonify({"ok": True})


@app.route("/api/operator/progress/new-start", methods=["POST"])
def api_operator_new_start():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    col_code = (data.get("col_code") or "").strip()
    if not col_code:
        return jsonify({"ok": False, "error": "col_code is required."}), 400
    db.reset_college_progress(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code
    )
    return jsonify({"ok": True})


@app.route("/api/operator/college/<col_code>/export.csv")
def api_operator_export_csv(col_code):
    cfg = db.get_settings()
    try:
        csv_bytes = db.export_csv_bytes(
            cfg, cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code
        )
        fname = f"absent_col_{col_code}.csv"
        return Response(
            csv_bytes,
            mimetype="text/csv; charset=utf-8",
            headers={"Content-Disposition": f'attachment; filename="{fname}"'},
        )
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/operator/college/<col_code>/print.html")
def api_operator_print_html(col_code):
    cfg = db.get_settings()
    try:
        ems_only = cfg["filter_mode"] == "grouped_ems" or bool(cfg["ems_present_only"])
        html = db.generate_absent_wanting_html(
            cfg,
            cfg["database_name"],
            cfg["table_name"],
            f"{cfg['heading']} - College {col_code}",
            ems_present_only=ems_only,
            col_code=col_code,
        )
        if not html:
            return Response("<h3>No absent/wanting records found for this college.</h3>", mimetype="text/html")
        return Response(html, mimetype="text/html; charset=utf-8")
    except Exception as ex:
        return Response(f"<pre>Error: {ex}</pre>", status=500, mimetype="text/html")


# -------------------- ADMIN APIs --------------------

@app.route("/api/admin/preset-query")
@admin_required
def api_admin_preset_query():
    cfg = db.get_settings()
    mode = request.args.get("mode") or cfg["filter_mode"]
    table = request.args.get("table") or cfg["table_name"]
    if mode == "custom_sql" and (cfg.get("custom_sql") or "").strip():
        sql_text = cfg["custom_sql"]
    else:
        sql_text = db.get_preset_sql(table, mode)
    return jsonify({"ok": True, "sql": sql_text})


@app.route("/api/admin/state")
@admin_required
def api_admin_state():
    cfg = db.get_settings()
    safe_cfg = {k: v for k, v in cfg.items() if k != "admin_password_hash"}
    colleges = []
    conn_error = None
    try:
        colleges = db.get_colleges_summary(
            cfg, cfg["database_name"], cfg["table_name"], cfg["filter_mode"]
        )
    except Exception as ex:
        conn_error = str(ex)
    return jsonify({"ok": True, "settings": safe_cfg, "colleges": colleges, "conn_error": conn_error})


@app.route("/api/admin/test-connection", methods=["POST"])
@admin_required
def api_admin_test_conn():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    test_cfg = {
        "server": data.get("server") or cfg["server"],
        "uid": data.get("uid") or cfg["uid"],
        "pwd": data.get("pwd") if data.get("pwd") is not None else cfg["pwd"],
    }
    try:
        res = db.test_connection(test_cfg)
        return jsonify(res)
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 400


@app.route("/api/admin/test-query", methods=["POST"])
@admin_required
def api_admin_test_query():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    target_db = data.get("database_name") or cfg["database_name"]
    custom_sql = data.get("custom_sql") or ""
    try:
        res = db.test_custom_query(cfg, target_db, custom_sql)
        return jsonify(res), (200 if res["ok"] else 400)
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 400


@app.route("/api/admin/databases")
@admin_required
def api_admin_databases():
    cfg = db.get_settings()
    try:
        dbs = db.list_databases(cfg)
        return jsonify({"ok": True, "databases": dbs})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/admin/tables")
@admin_required
def api_admin_tables():
    cfg = db.get_settings()
    target_db = request.args.get("db") or cfg["database_name"]
    try:
        tables = db.list_mtemp_tables(cfg, target_db)
        return jsonify({"ok": True, "tables": tables})
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/admin/settings", methods=["POST"])
@admin_required
def api_admin_save_settings():
    data = request.get_json(silent=True) or {}
    updates = {}
    for k in ("server", "uid", "pwd", "database_name", "table_name", "filter_mode", "heading", "custom_sql"):
        if k in data and data[k] is not None:
            updates[k] = str(data[k]).strip()
    if "ems_present_only" in data:
        updates["ems_present_only"] = 1 if data["ems_present_only"] else 0
    if "new_admin_password" in data and str(data["new_admin_password"]).strip():
        updates["admin_password_hash"] = db.hash_password(str(data["new_admin_password"]).strip())

    db.update_settings(updates)
    return jsonify({"ok": True})


@app.route("/api/admin/reset-progress", methods=["POST"])
@admin_required
def api_admin_reset_progress():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    col_code = (data.get("col_code") or "").strip() or None
    db.reset_college_progress(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code
    )
    return jsonify({"ok": True})


@app.route("/api/admin/unlock-college", methods=["POST"])
@admin_required
def api_admin_unlock_college():
    cfg = db.get_settings()
    data = request.get_json(silent=True) or {}
    col_code = (data.get("col_code") or "").strip() or None
    db.release_college_lock(
        cfg["database_name"], cfg["table_name"], cfg["filter_mode"], col_code, None
    )
    return jsonify({"ok": True})


@app.route("/api/admin/export.csv")
@admin_required
def api_admin_export_csv():
    cfg = db.get_settings()
    try:
        csv_bytes = db.export_csv_bytes(
            cfg, cfg["database_name"], cfg["table_name"], cfg["filter_mode"], None
        )
        safe_tbl = cfg["table_name"].replace(".", "_")
        return Response(
            csv_bytes,
            mimetype="text/csv; charset=utf-8",
            headers={"Content-Disposition": f'attachment; filename="absent_{safe_tbl}.csv"'},
        )
    except Exception as ex:
        return jsonify({"ok": False, "error": str(ex)}), 500


@app.route("/api/admin/print.html")
@admin_required
def api_admin_print_html():
    cfg = db.get_settings()
    ems_only = request.args.get("ems") == "1" or cfg["filter_mode"] == "grouped_ems" or bool(cfg["ems_present_only"])
    heading = request.args.get("heading") or cfg["heading"]
    try:
        html = db.generate_absent_wanting_html(
            cfg, cfg["database_name"], cfg["table_name"], heading, ems_present_only=ems_only, col_code=None
        )
        if not html:
            return Response("<h3>No absent/wanting records found.</h3>", mimetype="text/html")
        return Response(html, mimetype="text/html; charset=utf-8")
    except Exception as ex:
        return Response(f"<pre>Error: {ex}</pre>", status=500, mimetype="text/html")


if __name__ == "__main__":
    port = int(os.environ.get("PORT", "8090"))
    print(f"NU Absent Entry Web running on http://0.0.0.0:{port}")
    app.run(host="0.0.0.0", port=port, debug=False, threaded=True)
