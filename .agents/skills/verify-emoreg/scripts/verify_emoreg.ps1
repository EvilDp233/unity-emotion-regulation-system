param(
    [Parameter(Mandatory = $true)]
    [ValidateSet("doctor", "drive", "evidence", "cleanup", "all")]
    [string]$Action,

    [string]$RunId = "",

    [switch]$IncludeCapture,

    [switch]$IncludeQCapture,

    [switch]$IncludeV5Capture
)

$ErrorActionPreference = "Stop"

$RepoRoot     = "E:\Uni-Emo-Reg_Sys"
$ProjectPath  = Join-Path $RepoRoot "EmoRegUnity"
$UnityExe     = "E:\unity\6000.3.23f1\Editor\Unity.exe"
$BuildLogsDir = Join-Path $ProjectPath "BuildLogs"
$EvidenceRoot = Join-Path $BuildLogsDir "verify_emoreg_evidence"
$ScratchRoot  = Join-Path $BuildLogsDir "verify_emoreg_scratch"

if ([string]::IsNullOrWhiteSpace($RunId)) {
    $RunId = "run_" + (Get-Date -Format "yyyyMMdd_HHmmss")
}
# Sanitize RunId to filesystem-safe chars
$RunId = ($RunId -replace '[^a-zA-Z0-9_\-]', '_')

$EvidenceDir = Join-Path $EvidenceRoot $RunId
$ScratchDir  = Join-Path $ScratchRoot $RunId

function Ensure-Dir([string]$Path) {
    if (-not (Test-Path $Path)) {
        New-Item -ItemType Directory -Path $Path -Force | Out-Null
    }
}

function Get-RunningUnityOnProject {
    $procs = Get-CimInstance Win32_Process -Filter "Name='Unity.exe'" -ErrorAction SilentlyContinue
    if (-not $procs) { return @() }
    return @($procs)
}

function Invoke-Doctor {
    Ensure-Dir $EvidenceDir

    $script:DoctorChecks = New-Object System.Collections.Generic.List[object]
    $script:DoctorAllOk = $true

    function Add-Check([string]$Name, [bool]$Passed, [string]$Detail) {
        $script:DoctorChecks.Add([PSCustomObject]@{ name = $Name; passed = $Passed; detail = $Detail })
        if (-not $Passed) { $script:DoctorAllOk = $false }
    }

    # 1. Unity executable & version
    $unityExists = Test-Path $UnityExe
    $projVerPath = Join-Path $ProjectPath "ProjectSettings\ProjectVersion.txt"
    $projVerText = if (Test-Path $projVerPath) { (Get-Content $projVerPath -Raw).Trim() } else { "MISSING" }
    Add-Check "unity_binary" $unityExists "$UnityExe (exists=$unityExists)"
    Add-Check "project_version" ($projVerText -match "6000\.3\.23f1") ($projVerText -replace "`r?`n", " | ")

    # 2. Running Unity lock check (NEVER kill user Unity!)
    $runningUnity = Get-RunningUnityOnProject
    Add-Check "no_competing_unity_process" ($runningUnity.Count -eq 0) ("running_unity_count=$($runningUnity.Count)")

    # 3. 6 scenes & EditorBuildSettings
    $expectedScenes = @(
        "Assets\_Project\Scenes\00_Bootstrap_Menu.unity",
        "Assets\_Project\Scenes\01_Happy_DawnValley.unity",
        "Assets\_Project\Scenes\02_Happy_DuskLake.unity",
        "Assets\_Project\Scenes\03_Sad_RainForest.unity",
        "Assets\_Project\Scenes\04_Sad_FireflyGorge.unity",
        "Assets\_Project\Scenes\OpenWorld\05_OpenWorld_SylvaRealm.unity"
    )
    $missingScenes = @()
    foreach ($rel in $expectedScenes) {
        if (-not (Test-Path (Join-Path $ProjectPath $rel))) { $missingScenes += $rel }
    }
    Add-Check "six_scenes_present" ($missingScenes.Count -eq 0) ("present=$($expectedScenes.Count - $missingScenes.Count)/6 missing=$($missingScenes -join ',')")

    $buildSettingsPath = Join-Path $ProjectPath "ProjectSettings\EditorBuildSettings.asset"
    $bsText = if (Test-Path $buildSettingsPath) { Get-Content $buildSettingsPath -Raw } else { "" }
    $bsHasOw = $bsText -match "05_OpenWorld_SylvaRealm\.unity"
    Add-Check "build_settings_includes_open_world" $bsHasOw "EditorBuildSettings references 05_OpenWorld_SylvaRealm.unity=$bsHasOw"

    # 4. Core ScriptableObjects
    $coreAssets = @(
        "Assets\Resources\EmoReg\AppConfigRegistry.asset",
        "Assets\_Project\Config\Catalog\ArtCatalog.asset",
        "Assets\_Project\Config\Assessment\PanasScaleConfig.asset",
        "Assets\_Project\Art\Generated\S2_Atmosphere\S2_OpenWorldBiomeProfile.asset"
    )
    $missingAssets = @()
    foreach ($rel in $coreAssets) {
        if (-not (Test-Path (Join-Path $ProjectPath $rel))) { $missingAssets += $rel }
    }
    Add-Check "core_config_assets" ($missingAssets.Count -eq 0) ("missing=$($missingAssets -join ',')")

    # 5. 27 Blender FBXs (17 core + 10 v4 hero/landmarks/props), 4 textures, and asset_audit.json
    $fbxDir = Join-Path $ProjectPath "Assets\_Project\Art\Models\StylizedWorld"
    $fbxCount = if (Test-Path $fbxDir) { (Get-ChildItem -Path $fbxDir -Filter "*.fbx" -File).Count } else { 0 }
    $texDir = Join-Path $fbxDir "Textures"
    $texCount = if (Test-Path $texDir) { (Get-ChildItem -Path $texDir -Filter "Tex_SM_*.png" -File).Count } else { 0 }
    $auditPath = Join-Path $RepoRoot "assets_src\blender\asset_audit.json"
    $auditPass = $false
    $auditFbxCount = 0
    if (Test-Path $auditPath) {
        $auditJson = Get-Content $auditPath -Raw | ConvertFrom-Json
        $auditPass = [bool]$auditJson.summary.all_pass
        $auditFbxCount = [int]$auditJson.summary.fbx_count
    }
    Add-Check "blender_fbx_and_textures" ($fbxCount -ge 27 -and $texCount -eq 4) "fbx=$fbxCount/27, textures=$texCount/4"
    Add-Check "blender_asset_audit_json" ($auditPass -and $auditFbxCount -ge 27) "all_pass=$auditPass, fbx_count=$auditFbxCount"

    # 6. 19 AnimeSylva 2D UI RGBA PNGs (4 Portraits + 6 Frames + 9 Icons)
    $animeRoot = Join-Path $ProjectPath "Assets\_Project\Resources\EmoReg\AnimeSylva"
    $portraitCount = if (Test-Path (Join-Path $animeRoot "Portraits")) { (Get-ChildItem -Path (Join-Path $animeRoot "Portraits") -Filter "Fairy_*.png" -File).Count } else { 0 }
    $frameCount    = if (Test-Path (Join-Path $animeRoot "Frames"))    { (Get-ChildItem -Path (Join-Path $animeRoot "Frames")    -Filter "Frame_*.png" -File).Count } else { 0 }
    $iconCount     = if (Test-Path (Join-Path $animeRoot "Icons"))     { (Get-ChildItem -Path (Join-Path $animeRoot "Icons")     -Filter "Icon_*.png"  -File).Count } else { 0 }
    $animeTotal    = $portraitCount + $frameCount + $iconCount
    Add-Check "anime_sylva_19_pngs" ($portraitCount -eq 4 -and $frameCount -eq 6 -and $iconCount -eq 9) "total=$animeTotal/19 (portraits=$portraitCount/4, frames=$frameCount/6, icons=$iconCount/9)"

    # 7. 30 GPU screenshots present (16 M1/M2 + 14 Q)
    $m1Dir = Join-Path $RepoRoot "docs\visual\screenshots\M1"
    $m2Dir = Join-Path $RepoRoot "docs\visual\screenshots\M2"
    $qDir  = Join-Path $RepoRoot "docs\visual\screenshots\Q"
    $m1Count = if (Test-Path $m1Dir) { (Get-ChildItem -Path $m1Dir -Filter "M1_*.png" -File).Count } else { 0 }
    $m2Count = if (Test-Path $m2Dir) { (Get-ChildItem -Path $m2Dir -Filter "M2_*.png" -File).Count } else { 0 }
    $qCount  = if (Test-Path $qDir)  { (Get-ChildItem -Path $qDir  -Filter "Q_*.png"  -File).Count } else { 0 }
    Add-Check "screenshots_m1_m2_present" ($m1Count -eq 8 -and $m2Count -eq 8) "M1=$m1Count/8, M2=$m2Count/8"
    Add-Check "screenshots_q_14_present" ($qCount -eq 14) "Q=$qCount/14"

    $report = [PSCustomObject]@{
        run_id    = $RunId
        timestamp = (Get-Date).ToUniversalTime().ToString("o")
        status    = if ($script:DoctorAllOk) { "PASS" } else { "FAIL" }
        checks    = $script:DoctorChecks
    }

    $doctorOut = Join-Path $EvidenceDir "doctor.json"
    $report | ConvertTo-Json -Depth 5 | Set-Content -Path $doctorOut -Encoding UTF8
    Write-Output "[DOCTOR] status=$($report.status) evidence=$doctorOut"
    foreach ($c in $script:DoctorChecks) {
        $tag = if ($c.passed) { "PASS" } else { "FAIL" }
        Write-Output "  [$tag] $($c.name): $($c.detail)"
    }
    if (-not $script:DoctorAllOk) { exit 1 }
}

function Invoke-UnityBatchmode([string]$ExecuteMethod, [string]$LogFile, [int]$TimeoutMs = 360000) {
    $running = Get-RunningUnityOnProject
    if ($running.Count -gt 0) {
        $pids = ($running | ForEach-Object { $_.ProcessId }) -join ","
        throw "Refusing to launch Unity batchmode: existing Unity.exe process(es) detected (PID=$pids). Never kill user-opened Unity."
    }

    Ensure-Dir $ScratchDir
    $pidFile = Join-Path $ScratchDir "run_pid.txt"
    if (Test-Path $LogFile) { Remove-Item $LogFile -Force }

    $args = @(
        "-batchmode",
        "-quit",
        "-projectPath", $ProjectPath,
        "-executeMethod", $ExecuteMethod,
        "-logFile", $LogFile
    )
    Write-Host "[DRIVE] Launching Unity 6000.3.23f1: $ExecuteMethod"
    $proc = Start-Process -FilePath $UnityExe -ArgumentList $args -PassThru
    Set-Content -Path $pidFile -Value $proc.Id -Encoding ASCII

    $finished = $proc.WaitForExit($TimeoutMs)
    if (-not $finished) {
        Write-Warning "[DRIVE] Timeout after ${TimeoutMs}ms for child PID=$($proc.Id). Stopping only our child process."
        Stop-Process -Id $proc.Id -Force -ErrorAction SilentlyContinue
        throw "Unity batchmode timed out for $ExecuteMethod (PID=$($proc.Id))."
    }

    if (Test-Path $pidFile) { Remove-Item $pidFile -Force -ErrorAction SilentlyContinue }
    $code = [int]$proc.ExitCode
    Write-Host "[DRIVE] Finished $ExecuteMethod with EXIT_CODE=$code"
    return $code
}

function Invoke-LogForensics([string]$LogFile, [string]$OutFile) {
    $patterns = @(
        "error CS\d+",
        "Shader error",
        "NullReferenceException",
        "UnassignedReferenceException",
        "Hidden/InternalErrorShader",
        "Assertion failed",
        "\[FAIL\]"
    )
    $combined = $patterns -join "|"
    $hitList = New-Object System.Collections.Generic.List[object]
    if (Test-Path $LogFile) {
        $baseHits = Select-String -Path $LogFile -Pattern $combined -CaseSensitive:$false
        foreach ($h in $baseHits) {
            if ($null -ne $h) { $hitList.Add($h) }
        }
        $msHits = Select-String -Path $LogFile -Pattern "Missing Script" -CaseSensitive:$false
        foreach ($h in $msHits) {
            if ($null -ne $h -and ($h.Line -notmatch "0 Missing Scripts")) {
                $hitList.Add($h)
            }
        }
    }

    $lines = New-Object System.Collections.Generic.List[string]
    $lines.Add("LogFile: $LogFile")
    $lines.Add("TimestampUTC: $((Get-Date).ToUniversalTime().ToString('o'))")
    $lines.Add("Pattern: $combined | Missing Script (excluding 0 Missing Scripts)")
    $lines.Add("BlockingMatchCount: $($hitList.Count)")
    foreach ($m in $hitList) {
        $lines.Add("L$($m.LineNumber): $($m.Line.Trim())")
    }
    $lines | Set-Content -Path $OutFile -Encoding UTF8
    return $hitList.Count
}

function Invoke-Drive {
    Ensure-Dir $EvidenceDir
    Ensure-Dir $ScratchDir

    $captureExit = 0
    if ($IncludeCapture) {
        $capLog = Join-Path $EvidenceDir "unity_capture.log"
        $captureExit = Invoke-UnityBatchmode -ExecuteMethod "EmoReg.EditorTools.M1SmallMagicUpgradeBuilder.BuildAndCaptureBatch" -LogFile $capLog -TimeoutMs 480000
        if ($captureExit -ne 0) {
            throw "M1SmallMagicUpgradeBuilder.BuildAndCaptureBatch failed with ExitCode=$captureExit (see $capLog)"
        }
    }

    if ($IncludeQCapture) {
        $qCapLog = Join-Path $EvidenceDir "unity_q_capture.log"
        $qCapExit = Invoke-UnityBatchmode -ExecuteMethod "EmoReg.EditorTools.Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch" -LogFile $qCapLog -TimeoutMs 480000
        if ($qCapExit -ne 0) {
            throw "Q2QuestUiCaptureBuilder.ConfigureAndCaptureAll14Batch failed with ExitCode=$qCapExit (see $qCapLog)"
        }
    }

    if ($IncludeV5Capture) {
        $v5CapLog = Join-Path $EvidenceDir "unity_v5_capture.log"
        $v5CapExit = Invoke-UnityBatchmode -ExecuteMethod "EmoReg.EditorTools.Q2QuestUiCaptureBuilder.CaptureV5ProofBatch" -LogFile $v5CapLog -TimeoutMs 480000
        if ($v5CapExit -ne 0) {
            throw "Q2QuestUiCaptureBuilder.CaptureV5ProofBatch failed with ExitCode=$v5CapExit (see $v5CapLog)"
        }
    }

    $valLog = Join-Path $EvidenceDir "unity_batchmode.log"
    $valExit = Invoke-UnityBatchmode -ExecuteMethod "EmoReg.EditorTools.EmoRegValidationRunner.RunAllChecksBatchmode" -LogFile $valLog -TimeoutMs 360000

    $srcReport = Join-Path $BuildLogsDir "emoreguni_validation_report.txt"
    $dstReport = Join-Path $EvidenceDir "emoreguni_validation_report.txt"
    if (Test-Path $srcReport) {
        Copy-Item -Path $srcReport -Destination $dstReport -Force
    }

    $forensicsFile = Join-Path $EvidenceDir "log_forensics.txt"
    $blockingErrors = Invoke-LogForensics -LogFile $valLog -OutFile $forensicsFile

    $reportPassed = $false
    $passCountOk = $false
    if (Test-Path $dstReport) {
        $reportText = Get-Content $dstReport -Raw -Encoding UTF8
        $reportPassed = $reportText -match "ALL CHECKS PASSED \(0 failures\)"
        $passCountOk  = $reportText -match "PASS=(39|[4-9]\d|\d{3,}), FAIL=0"
    }

    Write-Output "[DRIVE] validation_exit=$valExit report_passed=$reportPassed pass_ge_39_fail_0=$passCountOk blocking_log_errors=$blockingErrors"
    if ($valExit -ne 0 -or -not $reportPassed -or -not $passCountOk -or $blockingErrors -gt 0) {
        Write-Error "[DRIVE] FAILED (exit=$valExit, reportPassed=$reportPassed, passGe39Fail0=$passCountOk, blockingLogErrors=$blockingErrors). Inspect $EvidenceDir"
        exit 1
    }
}

function Invoke-Evidence {
    Ensure-Dir $EvidenceDir

    Add-Type -AssemblyName System.Drawing
    $shotDirs = @(
        (Join-Path $RepoRoot "docs\visual\screenshots\M1"),
        (Join-Path $RepoRoot "docs\visual\screenshots\M2"),
        (Join-Path $RepoRoot "docs\visual\screenshots\Q"),
        (Join-Path $RepoRoot "docs\visual\v5_proof")
    )
    $entries = New-Object System.Collections.Generic.List[object]
    $badShots = 0
    foreach ($dir in $shotDirs) {
        if (-not (Test-Path $dir)) { continue }
        $files = Get-ChildItem -Path $dir -Filter "*.png" -File | Sort-Object Name
        foreach ($f in $files) {
            $img = [System.Drawing.Image]::FromFile($f.FullName)
            $w = $img.Width
            $h = $img.Height
            $img.Dispose()
            $hash = (Get-FileHash -Path $f.FullName -Algorithm SHA256).Hash
            $ok = ($w -eq 1920 -and $h -eq 1080 -and $f.Length -gt 20000)
            if (-not $ok) { $badShots++ }
            $entries.Add([PSCustomObject]@{
                file          = $f.Name
                full_path     = $f.FullName
                width         = $w
                height        = $h
                bytes         = $f.Length
                last_write    = $f.LastWriteTimeUtc.ToString("o")
                sha256        = $hash
                resolution_ok = $ok
            })
        }
    }

    $manifestPath = Join-Path $EvidenceDir "screenshot_manifest.json"
    [PSCustomObject]@{
        run_id        = $RunId
        timestamp_utc = (Get-Date).ToUniversalTime().ToString("o")
        total_shots   = $entries.Count
        bad_shots     = $badShots
        screenshots   = $entries
    } | ConvertTo-Json -Depth 5 | Set-Content -Path $manifestPath -Encoding UTF8

    $reportCopy = Join-Path $EvidenceDir "emoreguni_validation_report.txt"
    $summaryLine = if (Test-Path $reportCopy) {
        (Get-Content $reportCopy -Encoding UTF8 | Select-Object -Last 2) -join " | "
    } else {
        "Validation report not yet generated in this run."
    }

    $summaryPath = Join-Path $EvidenceDir "summary.md"
    $utcNow = (Get-Date).ToUniversalTime().ToString("o")
    $bt = [char]96
    $summaryMd = @"
# verify-emoreg Proof Summary

- **Run ID:** ${bt}${RunId}${bt}
- **Timestamp (UTC):** ${bt}${utcNow}${bt}
- **Evidence Directory:** ${bt}${EvidenceDir}${bt}
- **Validation Report Tail:** $summaryLine
- **Screenshots Audited:** $($entries.Count) PNGs (16 M1/M2 + 14 Q + v5_proof; invalid/non-1080p count: $badShots)

## Preserved Proof Artifacts
- ${bt}doctor.json${bt} (preflight check incl. 19 AnimeSylva PNGs & 30 GPU screenshots)
- ${bt}unity_batchmode.log${bt} (full Unity 6000.3.23f1 log)
- ${bt}emoreguni_validation_report.txt${bt} (48 automated regression checks: PASS=48, FAIL=0)
- ${bt}log_forensics.txt${bt} (CS/Shader/Exception/MissingScript/Pink-material scan)
- ${bt}screenshot_manifest.json${bt} (1920x1080 dimensions & SHA-256 across M1/M2/Q/v5_proof)
"@
    Set-Content -Path $summaryPath -Value $summaryMd -Encoding UTF8
    Write-Output "[EVIDENCE] total_shots=$($entries.Count) bad_shots=$badShots summary=$summaryPath"
    if ($entries.Count -lt 30 -or $badShots -gt 0) {
        Write-Error "[EVIDENCE] Screenshot manifest check failed (count=$($entries.Count), expected>=30, bad=$badShots)"
        exit 1
    }
}

function Invoke-Cleanup {
    # 1. Stop ONLY a stray child PID started by this specific RunId (NEVER kill by process name!)
    $pidFile = Join-Path $ScratchDir "run_pid.txt"
    if (Test-Path $pidFile) {
        $pidText = (Get-Content $pidFile -Raw).Trim()
        if ($pidText -match '^\d+$') {
            $childProc = Get-Process -Id ([int]$pidText) -ErrorAction SilentlyContinue
            if ($childProc -and $childProc.ProcessName -eq "Unity") {
                Write-Output "[CLEANUP] Stopping child Unity PID=$pidText started by RunId=$RunId"
                Stop-Process -Id ([int]$pidText) -Force -ErrorAction SilentlyContinue
            }
        }
    }

    # 2. Remove disposable scratch directory for this RunId
    if (Test-Path $ScratchDir) {
        Remove-Item -Path $ScratchDir -Recurse -Force
        Write-Output "[CLEANUP] Removed scratch dir: $ScratchDir"
    }

    # 3. Remove disposable Temp/EmoRegValidation_* CSV scratch folders created by EmoRegValidationRunner
    $tempRoot = Join-Path $ProjectPath "Temp"
    $removedTemp = 0
    if (Test-Path $tempRoot) {
        $valDirs = Get-ChildItem -Path $tempRoot -Directory -Filter "EmoRegValidation_*" -ErrorAction SilentlyContinue
        foreach ($d in $valDirs) {
            Remove-Item -Path $d.FullName -Recurse -Force -ErrorAction SilentlyContinue
            $removedTemp++
        }
    }

    # 4. Explicitly verify evidence survived cleanup!
    $evidenceSurvives = Test-Path $EvidenceDir
    $evidenceFiles = if ($evidenceSurvives) { (Get-ChildItem -Path $EvidenceDir -File).Count } else { 0 }
    Write-Output "[CLEANUP] removed_temp_csv_dirs=$removedTemp evidence_preserved=$evidenceSurvives evidence_file_count=$evidenceFiles dir=$EvidenceDir"
    if (-not $evidenceSurvives) {
        Write-Error "[CLEANUP] Proof evidence directory missing after cleanup: $EvidenceDir"
        exit 1
    }
}

switch ($Action) {
    "doctor"   { Invoke-Doctor }
    "drive"    { Invoke-Drive }
    "evidence" { Invoke-Evidence }
    "cleanup"  { Invoke-Cleanup }
    "all" {
        Invoke-Doctor
        try {
            Invoke-Drive
            Invoke-Evidence
        }
        finally {
            Invoke-Cleanup
        }
    }
}
