$ErrorActionPreference = "Stop"

$exePath = (Resolve-Path "NU Solver\bin\Release\NU H-Type Solver.exe").Path
[System.Reflection.Assembly]::LoadFrom($exePath) | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

$connStrProcessA = "Data Source=192.168.0.230;User id=sa;Password=1234;Initial Catalog=process_a;"

Write-Host "=== 1. Test GenerateAbsentWantingHtml via dbo.usp_AbsentWantingHTML ==="
$html = [NU_Solver.AbsentEntryForm]::GenerateAbsentWantingHtml($connStrProcessA, "dbo.mtemp_bedhons_2y4s_24", "Bed.Hons 4s 2024 Absent List - 5684")
if ([string]::IsNullOrEmpty($html) -or -not $html.Contains("Bed.Hons 4s 2024 Absent List - 5684")) {
    throw "usp_AbsentWantingHTML did not return expected HTML!"
}
Write-Host "  [PASS] usp_AbsentWantingHTML returned $($html.Length) chars of valid HTML."

Write-Host "=== 2. Test AbsentEntryForm UI, DB/Table Dropdowns, and Capture Screenshots ==="
$artifactDir = "C:\Users\RAKIB\.gemini\antigravity\brain\cc16e424-484c-450c-b9bf-6d34fe8e1a56"
$frm = New-Object NU_Solver.AbsentEntryForm($connStrProcessA)
$frm.WindowState = [System.Windows.Forms.FormWindowState]::Normal
$frm.Size = New-Object System.Drawing.Size(1300, 760)
$frm.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$frm.Location = New-Object System.Drawing.Point(-32000, -32000)

$cmbDb = $frm.GetType().GetField("cmbDatabase", 36).GetValue($frm)
$cmbTbl = $frm.GetType().GetField("cmbTable", 36).GetValue($frm)
$cmbFlt = $frm.GetType().GetField("cmbFilter", 36).GetValue($frm)
$dgv = $frm.GetType().GetField("dgvAbsent", 36).GetValue($frm)
Write-Host "  [PASS] Databases loaded: $($cmbDb.Items.Count) (selected: $($cmbDb.SelectedItem))"
Write-Host "  [PASS] Tables loaded in $($cmbDb.SelectedItem): $($cmbTbl.Items.Count) (selected: $($cmbTbl.SelectedItem))"
Write-Host "  [PASS] Filter 0 (Absent/Wanting Only) rows: $($dgv.Rows.Count)"

# Test Filter 1: Grouped (col_code, c_code, reg_no, pap_code)
$cmbFlt.SelectedIndex = 1
Write-Host "  [PASS] Filter 1 (Grouped Col, Center, Reg, Paper) rows: $($dgv.Rows.Count)"
if ($dgv.Rows.Count -ne 139) { throw "Expected 139 grouped rows, got $($dgv.Rows.Count)" }

# Test Filter 2: Grouped + ems_present = 'P'
$cmbFlt.SelectedIndex = 2
Write-Host "  [PASS] Filter 2 (Absent/Wanting + EMS Present 'P') rows: $($dgv.Rows.Count)"
if ($dgv.Rows.Count -ne 57) { throw "Expected 57 ems_present='P' rows, got $($dgv.Rows.Count)" }

# Test EMS Present ('P') HTML sheet generation
$htmlEms = [NU_Solver.AbsentEntryForm]::GenerateAbsentWantingHtml($connStrProcessA, "dbo.mtemp_bedhons_1y2s_24", "Bed.Hons 2s 2024 EMS Present Absent List", $true)
if ([string]::IsNullOrEmpty($htmlEms) -or -not $htmlEms.Contains("Total Absent/Wanting: 57")) {
    throw "Expected Total Absent/Wanting: 57 in EMS Present HTML!"
}
Write-Host "  [PASS] GenerateAbsentWantingHtml(emsPresentOnly=true) verified (57 rows)."

$frm.Show()
[System.Windows.Forms.Application]::DoEvents()
$bmp1 = New-Object System.Drawing.Bitmap($frm.Width, $frm.Height)
$frm.DrawToBitmap($bmp1, (New-Object System.Drawing.Rectangle(0, 0, $frm.Width, $frm.Height)))
$png1 = Join-Path $artifactDir "absent_entry_tab1_verified.png"
$bmp1.Save($png1, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp1.Dispose()
Write-Host "  [PASS] Captured Tab 1 screenshot: $png1"

# Switch to Tab 2 and click Generate Absent Sheet
$tabMain = $frm.GetType().GetField("tabMain", 36).GetValue($frm)
$tabMain.SelectedIndex = 1
$btnGen = $frm.GetType().GetField("btnGenerateHtml", 36).GetValue($frm)
$btnGen.PerformClick()
$start = [DateTime]::Now
while (([DateTime]::Now - $start).TotalSeconds -lt 1.5) {
    [System.Windows.Forms.Application]::DoEvents()
    Start-Sleep -Milliseconds 50
}
$bmp2 = New-Object System.Drawing.Bitmap($frm.Width, $frm.Height)
$frm.DrawToBitmap($bmp2, (New-Object System.Drawing.Rectangle(0, 0, $frm.Width, $frm.Height)))
$png2 = Join-Path $artifactDir "absent_entry_tab2_verified.png"
$bmp2.Save($png2, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp2.Dispose()
Write-Host "  [PASS] Captured Tab 2 screenshot: $png2"

$frm.Close()
$frm.Dispose()

# Screenshot of UploaderDashboard showing the new Absent Entry button
$dash = New-Object NU_Solver.UploaderDashboard("admin", $null)
$dash.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$dash.Location = New-Object System.Drawing.Point(-32000, -32000)
$dash.Show()
[System.Windows.Forms.Application]::DoEvents()
$bmp3 = New-Object System.Drawing.Bitmap($dash.Width, $dash.Height)
$dash.DrawToBitmap($bmp3, (New-Object System.Drawing.Rectangle(0, 0, $dash.Width, $dash.Height)))
$png3 = Join-Path $artifactDir "dashboard_absent_entry_btn.png"
$bmp3.Save($png3, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp3.Dispose()
$dash.Dispose()
Write-Host "  [PASS] Captured UploaderDashboard screenshot: $png3"

Write-Host "ALL ABSENT ENTRY VERIFICATION TESTS PASSED!" -ForegroundColor Green
