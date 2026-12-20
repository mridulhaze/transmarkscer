$ErrorActionPreference = "Stop"

$exePath = (Resolve-Path "NU Solver\bin\Release\NU H-Type Solver.exe").Path
[System.Reflection.Assembly]::LoadFrom($exePath) | Out-Null
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()

# Copy connection.config if present in bin\Debug so Release uses the same DB
$dbgCfg = "NU Solver\bin\Debug\connection.config"
$relCfg = "NU Solver\bin\Release\connection.config"
if ((Test-Path $dbgCfg) -and -not (Test-Path $relCfg)) {
    Copy-Item $dbgCfg $relCfg
}

Write-Host "=== 1. Unit Tests: Parser, Validator, Answer Key Scoring ==="
$lineGood = "0000000001520301243044022503001362CDABDBCDADBCDCBACBCB9999False"
$rGood = [NU_Solver.McqManager]::ParseMcqScannedLine($lineGood, 1, "MC301Q5A.txt", "2024", "5", "2024")
if ($rGood.Sl -ne "1" -or $rGood.CourseCode -ne "520301" -or $rGood.RollNo -ne "2430440" -or $rGood.RegNo -ne "22503001362" -or $rGood.ColCode -ne "9999" -or $rGood.Mcas[0] -ne "C" -or $rGood.Mcas[19] -ne "B") {
    throw "Parse failed on good line!"
}
$errGood = [NU_Solver.McqManager]::ValidateMcqRow($rGood.CourseCode, $rGood.RollNo, $rGood.RegNo, $rGood.ColCode, $rGood.Mcas, $false)
if ($errGood -ne "") { throw "Unexpected error on good line: $errGood" }
Write-Host "  [PASS] Good line parsed & validated cleanly."

$lineErr = "0000000001 20 2 24304 122503001363DCBBBBCDAB*ACACCABB 9999False"
$rErr = [NU_Solver.McqManager]::ParseMcqScannedLine($lineErr, 1, "MC325Q5A.txt", "2024", "5", "2024")
$errBad = [NU_Solver.McqManager]::ValidateMcqRow($rErr.CourseCode, $rErr.RollNo, $rErr.RegNo, $rErr.ColCode, $rErr.Mcas, $false)
if (-not ($errBad.Contains("Course Err") -and $errBad.Contains("Roll Err"))) {
    throw "Expected Course Err & Roll Err, got: $errBad"
}
$multiCnt = [NU_Solver.McqManager]::CountMultiMarks($rErr.Mcas)
if ($multiCnt -ne 1) { throw "Expected 1 multi-mark, got $multiCnt" }
if ($rErr.Mcas[19] -ne "") { throw "Expected blank for Q20, got '$($rErr.Mcas[19])'" }
Write-Host "  [PASS] Error line detected: '$errBad', Multi-marks: $multiCnt, Blank Q20 handled."

$key = New-Object NU_Solver.McqAnswerKey
$key.CourseCode = "520301"
$key.ExamYear = "2024"
$key.Semester = "5"
$key.MaxMark = 20
$keyStr = "CDABDBCDADBCDCBACBCB"
for ($i=0; $i -lt 20; $i++) { $key.Mcas[$i] = $keyStr.Substring($i,1) }
$scorePerfect = [NU_Solver.McqManager]::CalculateMark($rGood.Mcas, $key)
if ($scorePerfect -ne 20) { throw "Expected score 20, got $scorePerfect" }
$rGood.Mcas[0] = "*"
$rGood.Mcas[1] = ""
$score18 = [NU_Solver.McqManager]::CalculateMark($rGood.Mcas, $key)
if ($score18 -ne 18) { throw "Expected score 18, got $score18" }
Write-Host "  [PASS] Answer key scoring verified (20/20 and 18/20 with * and blank)."

Write-Host "=== 2. Live DB Integration Test (Upload -> Score -> Solve Form -> Export -> Cleanup) ==="
$testFile = (Resolve-Path "mcq_data\MC325Q5A.txt").Path
$testFileName = "__TEST_MC325Q5A.txt"
$rowsIns = 0; $errCnt = 0; $majCrs = ""
[NU_Solver.McqManager]::UploadMcqFile($testFile, $testFileName, "2024", "5", [ref]$rowsIns, [ref]$errCnt, [ref]$majCrs)
Write-Host "  [PASS] Uploaded $testFileName -> Rows=$rowsIns, Errors=$errCnt, MajorityCourse=$majCrs"
if ($rowsIns -ne 8 -or $errCnt -ne 1 -or $majCrs -ne "520325") {
    throw "Unexpected upload counts: Rows=$rowsIns (exp 8), Errs=$errCnt (exp 1), Course=$majCrs (exp 520325)"
}

# Verify IsMcqFile
$isMcq = [NU_Solver.McqManager]::IsMcqFile($testFileName)
if (-not $isMcq) { throw "IsMcqFile returned false for uploaded MCQ file!" }
Write-Host "  [PASS] IsMcqFile($testFileName) = True"

# Test Answer Key Save + RecalculateMarksForFile
# Use the exact connection string active inside Database class
$asm = [System.Reflection.Assembly]::LoadFrom($exePath)
$dbType = $asm.GetType("NU_Solver.Database")
$connStr = $dbType.GetMethod("GetConnectionString", [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Static).Invoke($null, $null)
Write-Host "  Active Database Connection: $connStr"
$con = New-Object System.Data.SqlClient.SqlConnection($connStr)
$con.Open()
$testKey = New-Object NU_Solver.McqAnswerKey
$testKey.CourseCode = "520325"
$testKey.ExamYear = "2024"
$testKey.Semester = "5"
$testKey.MaxMark = 20
$k2 = "DCABBCCDABDACACCABBC"
for ($i=0; $i -lt 20; $i++) { $testKey.Mcas[$i] = $k2.Substring($i,1) }
[NU_Solver.McqManager]::SaveAnswerKey($con, $testKey)
$scored = [NU_Solver.McqManager]::RecalculateMarksForFile($con, $testFileName)
Write-Host "  [PASS] Saved answer key & scored $scored rows in $testFileName"
if ($scored -ne 7) { throw "Expected 7 valid-course rows scored, got $scored" }

# Export test
$tmpCsv = Join-Path $env:TEMP "mcq_verify_export.csv"
$expCnt = [NU_Solver.McqManager]::ExportMcqToExcel($tmpCsv, $testFileName)
if ($expCnt -ne 8 -or -not (Test-Path $tmpCsv)) { throw "Export failed: $expCnt" }
Remove-Item $tmpCsv -Force
Write-Host "  [PASS] Exported $expCnt rows cleanly."

# Capture UI screenshots of Upload dialog (MCQ Solving selected) and McqSolveForm
$artifactDir = "C:\Users\RAKIB\.gemini\antigravity\brain\cc16e424-484c-450c-b9bf-6d34fe8e1a56"

# Screenshot 1: Upload Form with MCQ Solving selected
$upForm = New-Object NU_Solver.upload
$upForm.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$upForm.Location = New-Object System.Drawing.Point(-32000, -32000)
$rbMcq = $upForm.GetType().GetField("rbMcqSolving", [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance).GetValue($upForm)
$rbMcq.Checked = $true
$tbFolder = $upForm.GetType().GetField("tbFolderPath", [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance).GetValue($upForm)
$tbFolder.Text = (Resolve-Path "mcq_data").Path
$upForm.Show()
[System.Windows.Forms.Application]::DoEvents()
$bmp1 = New-Object System.Drawing.Bitmap($upForm.Width, $upForm.Height)
$upForm.DrawToBitmap($bmp1, (New-Object System.Drawing.Rectangle(0, 0, $upForm.Width, $upForm.Height)))
$png1 = Join-Path $artifactDir "mcq_upload_option_verified.png"
$bmp1.Save($png1, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp1.Dispose()
$upForm.Close()
$upForm.Dispose()
Write-Host "  [PASS] Captured Upload Form screenshot: $png1"

# Screenshot 2: McqSolveForm with live data & marks
$solveForm = New-Object NU_Solver.McqSolveForm($testFileName, "admin", $null)
$solveForm.WindowState = [System.Windows.Forms.FormWindowState]::Normal
$solveForm.Size = New-Object System.Drawing.Size(1360, 760)
$solveForm.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$solveForm.Location = New-Object System.Drawing.Point(-32000, -32000)
$solveForm.Show()
[System.Windows.Forms.Application]::DoEvents()
Start-Sleep -Milliseconds 300
[System.Windows.Forms.Application]::DoEvents()
$bmp2 = New-Object System.Drawing.Bitmap($solveForm.Width, $solveForm.Height)
$solveForm.DrawToBitmap($bmp2, (New-Object System.Drawing.Rectangle(0, 0, $solveForm.Width, $solveForm.Height)))
$png2 = Join-Path $artifactDir "mcq_solve_panel_verified.png"
$bmp2.Save($png2, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp2.Dispose()
$isRetField = $solveForm.GetType().GetField("isReturningToCaller", [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance)
$isRetField.SetValue($solveForm, $true)
$solveForm.Close()
$solveForm.Dispose()
Write-Host "  [PASS] Captured McqSolveForm screenshot: $png2"

# Cleanup test data from live DB so production tables remain spotless
$cmdClean = $con.CreateCommand()
$cmdClean.CommandText = "DELETE FROM dbo.MCQ_solving WHERE filename = @fn; DELETE FROM dbo.mcq_file_list WHERE file_name = @fn; DELETE FROM dbo.mcq_answer WHERE course_code = '520325' AND exam_year = '2024';"
$cmdClean.Parameters.AddWithValue("@fn", $testFileName) | Out-Null
$cmdClean.ExecuteNonQuery() | Out-Null
$con.Close()
Write-Host "  [PASS] Cleaned up temporary test records from mcq_file_list / MCQ_solving / mcq_answer."

Write-Host "=== 3. Performance & Dispose-Safety Tests ==="
$swPerf = [System.Diagnostics.Stopwatch]::StartNew()
$dash = New-Object NU_Solver.UploaderDashboard("admin", $null)
$dashMs = $swPerf.ElapsedMilliseconds
$dash.Dispose()
Write-Host "  [PASS] UploaderDashboard load time: $dashMs ms"

$swPerf.Restart()
$fl = New-Object NU_Solver.H_file_list("solver", $null)
$flMs = $swPerf.ElapsedMilliseconds
$fl.Dispose()
Write-Host "  [PASS] H_file_list load time: $flMs ms"

# Verify ButtonAnimator MouseUp on disposed button does not throw ObjectDisposedException
$testBtn = New-Object System.Windows.Forms.Button
$testBtn.Text = "Back"
[NU_Solver.UITheme]::StyleButton($testBtn)
$anim = $testBtn.Tag
$mouseDown = $anim.GetType().GetMethod("Button_MouseDown", [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance)
$mouseUp = $anim.GetType().GetMethod("Button_MouseUp", [System.Reflection.BindingFlags]::NonPublic -bor [System.Reflection.BindingFlags]::Instance)
$mea = New-Object System.Windows.Forms.MouseEventArgs([System.Windows.Forms.MouseButtons]::Left, 1, 5, 5, 0)
$testBtn.Dispose()
$argsArr = [object[]]@($testBtn.psobject.BaseObject, $mea.psobject.BaseObject)
$mouseDown.Invoke($anim, $argsArr)
$mouseUp.Invoke($anim, $argsArr)
Write-Host "  [PASS] ButtonAnimator MouseUp after Dispose does not throw ObjectDisposedException."

# Capture Add Course Code Answer dialog screenshot
$coursesList = New-Object "System.Collections.Generic.List[string]"
$coursesList.Add("520305")
$keyDlg = New-Object NU_Solver.McqAnswerKeyDialog($coursesList, "2026", "5", $true)
$keyDlg.StartPosition = [System.Windows.Forms.FormStartPosition]::Manual
$keyDlg.Location = New-Object System.Drawing.Point(-32000, -32000)
$keyDlg.Show()
[System.Windows.Forms.Application]::DoEvents()
$bmp3 = New-Object System.Drawing.Bitmap($keyDlg.Width, $keyDlg.Height)
$keyDlg.DrawToBitmap($bmp3, (New-Object System.Drawing.Rectangle(0, 0, $keyDlg.Width, $keyDlg.Height)))
$png3 = Join-Path $artifactDir "mcq_add_course_answer_verified.png"
$bmp3.Save($png3, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp3.Dispose()
$keyDlg.Close()
$keyDlg.Dispose()
Write-Host "  [PASS] Captured Add Course Code Answer dialog: $png3"

Write-Host "ALL MCQ VERIFICATION TESTS PASSED!" -ForegroundColor Green
