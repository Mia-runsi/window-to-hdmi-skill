#requires -Version 5.1
<#
  Probe the local Windows environment for window-to-hdmi.
  Read-only: does not change any file, setting or policy. Always exits 0 and prints a report.
#>
$ErrorActionPreference = 'SilentlyContinue'

Write-Output '=== window-to-hdmi environment probe ==='

$os = Get-CimInstance Win32_OperatingSystem
if ($os) { Write-Output ("OS: {0} | version {1}" -f $os.Caption, $os.Version) }
Write-Output ("Arch: PROCESSOR_ARCHITECTURE={0}" -f $env:PROCESSOR_ARCHITECTURE)
Write-Output ("PowerShell: {0} ({1})" -f $PSVersionTable.PSVersion, $PSVersionTable.PSEdition)
Write-Output ("ExecutionPolicy (effective): {0}" -f (Get-ExecutionPolicy))

# --- .NET Framework C# compiler ---
$cscCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$cscFound = $null
foreach ($c in $cscCandidates) {
    if (Test-Path -LiteralPath $c) { $cscFound = $c; break }
}
if ($cscFound) {
    Write-Output ("csc: FOUND {0}" -f $cscFound)
    & $cscFound /help 2>$null | Select-Object -First 1 | ForEach-Object { Write-Output ("csc-version: {0}" -f $_.Trim()) }
} else {
    Write-Output 'csc: MISSING (looked for Framework64 and Framework v4.0.30319 csc.exe)'
}

# --- .NET SDK (optional fallback, requires user consent before adapting) ---
$dotnet = Get-Command dotnet -ErrorAction SilentlyContinue
if ($dotnet) {
    Write-Output ("dotnet: FOUND {0}" -f $dotnet.Source)
    $sdks = & dotnet --list-sdks 2>$null
    if ($sdks) { $sdks | ForEach-Object { Write-Output ("dotnet-sdk: {0}" -f $_) } } else { Write-Output 'dotnet-sdk: none listed' }
} else {
    Write-Output 'dotnet: not found'
}

# --- displays ---
try {
    Add-Type -AssemblyName System.Windows.Forms -ErrorAction Stop
    $screens = [System.Windows.Forms.Screen]::AllScreens
    Write-Output ("displays: {0}" -f $screens.Count)
    foreach ($s in $screens) {
        Write-Output ("  {0} primary={1} bounds={2}" -f $s.DeviceName, $s.Primary, $s.Bounds)
    }
} catch {
    Write-Output ('displays: failed to enumerate (' + $_.Exception.Message + ')')
}

# --- suggested install location ---
$defaultDir = Join-Path $env:LOCALAPPDATA 'Programs\WindowRelay'
Write-Output ("suggested-install-dir: {0}" -f $defaultDir)
if (Test-Path -LiteralPath (Join-Path $defaultDir 'WindowRelay.exe')) {
    Write-Output 'existing-install: YES (ask the user before overwriting; build.ps1 requires -Force)'
} else {
    Write-Output 'existing-install: no'
}

Write-Output '=== probe done ==='