param(
    [string]$OutputPath = "$PSScriptRoot\SleepTimer.exe"
)

$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path $csc)) {
    throw "Cannot locate .NET Framework 4.x csc.exe"
}

$wpfDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\WPF"
if (-not (Test-Path $wpfDir)) {
    $wpfDir = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\WPF"
}

$sources = @(
    "$PSScriptRoot\src\Program.cs",
    "$PSScriptRoot\src\Services\BrightnessService.cs",
    "$PSScriptRoot\src\Services\PowerKeeper.cs",
    "$PSScriptRoot\src\Services\StartupManager.cs",
    "$PSScriptRoot\src\Services\StateStore.cs",
    "$PSScriptRoot\src\Services\SystemActions.cs",
    "$PSScriptRoot\src\UI\NightThemes.cs",
    "$PSScriptRoot\src\UI\MainWindow.cs"
)

$argsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:anycpu",
    "/optimize+",
    "/utf8output",
    "/out:$OutputPath",
    "/win32icon:$PSScriptRoot\app.ico",
    "/win32manifest:$PSScriptRoot\app.manifest",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:System.Xaml.dll",
    "/r:System.Management.dll"
) + $sources

& $csc @argsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}

$fi = Get-Item $OutputPath
Write-Host "Build succeeded: $($fi.FullName) ($($fi.Length) bytes)"
