$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root "SleepTimer.exe"
$statePath = Join-Path $env:LOCALAPPDATA "SleepTimer\state.json"
$runKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Run"
$runValName = "SleepTimerBrightnessRestore"

if (-not (Test-Path $exe)) { throw "Missing compiled executable: $exe" }

# Backup any pre-existing state.json so test leaves machine spotless
$hadPrevState = Test-Path $statePath
$prevStateContent = if ($hadPrevState) { Get-Content -Raw -Path $statePath } else { $null }

$passCount = 0
function Assert-True($cond, $msg) {
    if (-not $cond) { throw "ASSERTION FAILED: $msg" }
    $script:passCount++
    Write-Host "[PASS] $msg" -ForegroundColor Green
}

$orig = $null
try {
    # Load compiled assembly to test services directly
    $asm = [System.Reflection.Assembly]::LoadFrom($exe)
    $tBright = $asm.GetType("SleepTimerApp.Services.BrightnessService")
    $tPower  = $asm.GetType("SleepTimerApp.Services.PowerKeeper")
    $tStart  = $asm.GetType("SleepTimerApp.Services.StartupManager")
    $tState  = $asm.GetType("SleepTimerApp.Services.StateStore")
    $tAppSt  = $asm.GetType("SleepTimerApp.Services.AppState")
    $tSys    = $asm.GetType("SleepTimerApp.Services.SystemActions")

    Write-Host "=== TRACK A: POSITIVE FUNCTIONAL MATRIX ==="

    # A1: Executable integrity
    $fi = Get-Item $exe
    Assert-True ($fi.Length -gt 60000) "Compiled single-file exe valid ($($fi.Length) bytes)"

    # A2: PowerKeeper dual-layer lifecycle
    $pk = [Activator]::CreateInstance($tPower)
    Assert-True ($pk.Acquire($true) -eq $true) "PowerKeeper.Acquire(keepDisplayOn=true) succeeded"
    Assert-True ($pk.IsActive -and $pk.KeepDisplayOn) "PowerKeeper reports IsActive=true, KeepDisplayOn=true"
    $pk.Heartbeat()
    Assert-True ($pk.Acquire($false) -eq $true) "PowerKeeper.Acquire(keepDisplayOn=false) succeeded"
    Assert-True ($pk.IsActive -and (-not $pk.KeepDisplayOn)) "PowerKeeper reports IsActive=true, KeepDisplayOn=false"
    $pk.Release()
    Assert-True (-not $pk.IsActive) "PowerKeeper.Release() cleared active state"
    $pk.Dispose()
    $pk.Dispose() # Idempotent D4 check
    Assert-True $true "PowerKeeper.Dispose() is idempotent"

    # A3: Real hardware WMI brightness read + round-trip
    $origNullable = $tBright.GetMethod("TryGetBrightness").Invoke($null, @())
    Assert-True ($null -ne $origNullable) "WMI Brightness readable on host ($origNullable%)"
    $orig = [int]$origNullable
    $testLevel = if ($orig -ge 15) { $orig - 10 } else { $orig + 10 }

    # A4: Full End-to-End Startup Auto-Restore Lifecycle (--restore-brightness)
    $st = [Activator]::CreateInstance($tAppSt)
    $st.PendingRestore = $true
    $st.OriginalBrightness = $orig
    $st.DimBrightness = $testLevel
    $st.LastMinutes = 30
    $st.PreventSleep = $true
    $st.KeepDisplayOn = $true
    $st.ThemeIndex = 0
    Assert-True ($tState.GetMethod("Save").Invoke($null, @($st))) "StateStore.Save persisted pending restore state"
    Assert-True ($tBright.GetMethod("SetBrightness").Invoke($null, @($testLevel))) "SetBrightness temporarily dimmed to $testLevel%"
    Start-Sleep -Milliseconds 300
    $dimmedRead = [int]$tBright.GetMethod("TryGetBrightness").Invoke($null, @())
    Assert-True ([Math]::Abs($dimmedRead - $testLevel) -le 2) "Hardware confirmed dimmed brightness ($dimmedRead%)"

    Assert-True ($tStart.GetMethod("EnableRestoreOnStartup", [type[]]@([string])).Invoke($null, [object[]]@([string]$exe))) "StartupManager registered HKCU Run key"
    $regVal = (Get-ItemProperty -Path $runKey -Name $runValName -ErrorAction Stop).$runValName
    Assert-True ($regVal -eq "`"$exe`" --restore-brightness") "Registry Run value matches exact silent restore command"

    # Launch real SleepTimer.exe --restore-brightness process
    $proc = Start-Process -FilePath $exe -ArgumentList "--restore-brightness" -Wait -PassThru
    Assert-True ($proc.ExitCode -eq 0) "SleepTimer.exe --restore-brightness exited cleanly with code 0"

    $restoredRead = [int]$tBright.GetMethod("TryGetBrightness").Invoke($null, @())
    Assert-True ([Math]::Abs($restoredRead - $orig) -le 2) "Hardware WMI brightness restored to original ($restoredRead% vs $orig%)"

    $regAfter = Get-ItemProperty -Path $runKey -Name $runValName -ErrorAction SilentlyContinue
    Assert-True ($null -eq $regAfter) "Registry Run key automatically removed after restore"

    $stAfter = $tState.GetMethod("Load").Invoke($null, @())
    Assert-True (-not $stAfter.PendingRestore) "StateStore cleared pendingRestore=false after restore"

    # A5: Real shutdown schedule + immediate abort
    $errArgs = [object[]]@(3600, $null)
    $schedOk = $tSys.GetMethod("ScheduleShutdownSeconds").Invoke($null, $errArgs)
    Assert-True ($schedOk -eq $true) "SystemActions.ScheduleShutdownSeconds(3600) succeeded"
    $abortOk1 = $tSys.GetMethod("CancelShutdown").Invoke($null, @())
    Assert-True ($abortOk1 -eq $true) "SystemActions.CancelShutdown() aborted scheduled shutdown"
    $abortOk2 = $tSys.GetMethod("CancelShutdown").Invoke($null, @())
    Assert-True ($abortOk2 -eq $true) "SystemActions.CancelShutdown() idempotent when no shutdown active"

    Write-Host "=== TRACK B: FIVE-DIMENSIONAL NEGATIVE ADVERSARIAL VECTORS ==="

    # D1: Bounds / invalid inputs rejected (fail-closed)
    foreach ($badSec in @(0, -10, 999999)) {
        $badArgs = [object[]]@($badSec, $null)
        $badRes = $tSys.GetMethod("ScheduleShutdownSeconds").Invoke($null, $badArgs)
        Assert-True ((-not $badRes) -and (-not [string]::IsNullOrWhiteSpace($badArgs[1]))) "D1 Rejected invalid shutdown seconds=$badSec ($($badArgs[1]))"
    }
    Assert-True (($tBright.GetMethod("Clamp").Invoke($null, @(-50, 0, 100))) -eq 0) "D1 Brightness Clamp(-50) -> 0"
    Assert-True (($tBright.GetMethod("Clamp").Invoke($null, @(999, 0, 100))) -eq 100) "D1 Brightness Clamp(999) -> 100"

    # D2: Corrupted state.json resilience (no crash, safe clamp)
    $corruptFile = Join-Path $root "_corrupt_state_test.json"
    Set-Content -Path $corruptFile -Value "{ `"pendingRestore`": notabool, `"originalBrightness`": 999, `"dimBrightness`": -20, `"themeIndex`": 99, `"lastMinutes`": 0 " -Encoding UTF8
    $stCorrupt = $tState.GetMethod("LoadFrom").Invoke($null, [object[]]@([string]$corruptFile))
    Remove-Item -Force $corruptFile
    Assert-True ($stCorrupt.OriginalBrightness -eq 100 -and $stCorrupt.DimBrightness -eq 0 -and $stCorrupt.ThemeIndex -eq 3 -and $stCorrupt.LastMinutes -eq 1 -and (-not $stCorrupt.PendingRestore)) "D2 Corrupted JSON handled fail-safe with strict bounds clamping"

    # D2b: Stale startup cleanup when pendingRestore == false
    $tStart.GetMethod("EnableRestoreOnStartup", [type[]]@([string])).Invoke($null, [object[]]@([string]$exe)) | Out-Null
    $proc2 = Start-Process -FilePath $exe -ArgumentList "--restore-brightness" -Wait -PassThru
    $regAfter2 = Get-ItemProperty -Path $runKey -Name $runValName -ErrorAction SilentlyContinue
    Assert-True ($proc2.ExitCode -eq 0 -and $null -eq $regAfter2) "D2 Stale startup key cleaned even when pendingRestore=false"

    # D3: Preview snapshot renders cleanly (no residual artifacts outside requested path)
    $snap = Join-Path $root "_ui_verify_corner.png"
    $pSnap = Start-Process -FilePath $exe -ArgumentList @("--preview", $snap, "--theme", "0") -Wait -PassThru
    Assert-True ($pSnap.ExitCode -eq 0 -and (Test-Path $snap) -and ((Get-Item $snap).Length -gt 100000)) "D3 Live WPF preview render succeeded ($((Get-Item $snap).Length) bytes)"

    Write-Host "`nALL $passCount DUAL-TRACK VERIFICATION ASSERTIONS PASSED!" -ForegroundColor Cyan
}
finally {
    # Always guarantee cleanup of registry, brightness & state
    if ($null -ne $orig -and $null -ne $tBright) {
        try { $tBright.GetMethod("SetBrightness").Invoke($null, [object[]]@([int]$orig)) | Out-Null } catch {}
    }
    Remove-ItemProperty -Path $runKey -Name $runValName -ErrorAction SilentlyContinue
    if ($hadPrevState) {
        Set-Content -Path $statePath -Value $prevStateContent -Encoding UTF8
    } else {
        Remove-Item -Path $statePath -Force -ErrorAction SilentlyContinue
    }
}
