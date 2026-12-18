#requires -Version 5.1
<#
  Build the reference implementation (references/reference-src) on this machine using the
  .NET Framework 4.8 C# compiler, and optionally install it to -InstallDir.

  Examples:
    pwsh -NoProfile -File scripts/build.ps1
    pwsh -NoProfile -File scripts/build.ps1 -InstallDir "D:\Tools\WindowRelay"
    pwsh -NoProfile -File scripts/build.ps1 -InstallDir "$env:LOCALAPPDATA\Programs\WindowRelay" -Force

  This script never elevates, never downloads anything, and refuses to overwrite an existing
  installation unless -Force is explicitly given (only after the user agreed).
#>
[CmdletBinding()]
param(
    [string]$InstallDir,
    [switch]$Force
)

$ErrorActionPreference = 'Stop'
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$skillRoot = Split-Path -Parent $scriptDir
$srcDir    = Join-Path $skillRoot 'references\reference-src'
$outDir    = Join-Path $skillRoot 'dist'
$outExe    = Join-Path $outDir 'WindowRelay.exe'
$outCfg    = Join-Path $outDir 'WindowRelay.exe.config'

if (-not (Test-Path -LiteralPath $srcDir)) {
    throw "Reference sources not found: $srcDir"
}

# --- locate the .NET Framework C# compiler ---
$cscCandidates = @(
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
    (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $null
foreach ($c in $cscCandidates) {
    if (Test-Path -LiteralPath $c) { $csc = $c; break }
}
if (-not $csc) {
    throw 'csc.exe not found under %WINDIR%\Microsoft.NET\Framework64|Framework\v4.0.30319. .NET Framework 4.8 is required. Report this to the user; do not silently switch to another toolchain.'
}

$sources = @(Get-ChildItem -LiteralPath $srcDir -Filter '*.cs' | ForEach-Object { $_.FullName })
if ($sources.Count -eq 0) { throw "No .cs files found in $srcDir" }

New-Item -ItemType Directory -Force -Path $outDir | Out-Null

$cscArgs = @(
    '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/debug-', '/codepage:65001'
    ('/win32manifest:' + (Join-Path $srcDir 'app.manifest'))
    ('/win32icon:'     + (Join-Path $srcDir 'app.ico'))
    ('/out:' + $outExe)
    '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll'
) + $sources

Write-Output ("Compiler: {0}" -f $csc)
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Compilation failed with exit code $LASTEXITCODE" }

Copy-Item -LiteralPath (Join-Path $srcDir 'app.config') -Destination $outCfg -Force
$exeItem = Get-Item -LiteralPath $outExe
Write-Output ("Built: {0} ({1:N0} bytes)" -f $exeItem.FullName, $exeItem.Length)
Write-Output ("Config: {0}" -f $outCfg)

# --- optional install ---
if ($InstallDir) {
    $targetDir = [System.IO.Path]::GetFullPath($InstallDir)
    $targetExe = Join-Path $targetDir 'WindowRelay.exe'
    $targetCfg = Join-Path $targetDir 'WindowRelay.exe.config'

    if ((Test-Path -LiteralPath $targetExe) -and (-not $Force)) {
        throw "An existing installation was found at $targetDir. Ask the user before overwriting, then re-run with -Force."
    }
    New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
    Copy-Item -LiteralPath $outExe -Destination $targetExe -Force
    Copy-Item -LiteralPath $outCfg -Destination $targetCfg -Force
    Write-Output ("Installed: {0}" -f $targetExe)
    Write-Output ("Installed: {0}" -f $targetCfg)
}