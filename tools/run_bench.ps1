<#
.SYNOPSIS
  Runs the World Editor benchmark (Vanta.exe --bench) and waits for the JSON report.
.EXAMPLE
  powershell -File tools\run_bench.ps1 -Label baseline
  powershell -File tools\run_bench.ps1 -Label no-occlusion -Set "Render.OcclusionCulling=false"
  python tools\bench_compare.py bench\baseline.json bench\after.json
.PARAMETER Bin
  Run a copy of the build output (lets you rebuild while a benchmark runs).
.PARAMETER SettleSeconds
  Longest wait per view for streaming to finish (default 180).
.PARAMETER AbOcclusion
  Also time every view with occlusion culling off and on, alternating inside one process.
.PARAMETER Set
  Setting overrides for this run only, e.g. "GTA6Map.RadiusCells=6".
#>
param(
    [string]$Label = "run",
    [string]$Out = "",
    [string]$Views = "",
    [string]$Only = "",
    [int]$Frames = 60,
    [string]$Size = "1600x900",
    [string[]]$Set = @(),
    [switch]$Images,
    [switch]$AbOcclusion,
    [int]$SettleSeconds = 0,
    [switch]$Build,
    [string]$Bin = "",
    [int]$TimeoutMinutes = 30
)

$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$src  = Join-Path $repo "src"
$bin  = if ($Bin) { [IO.Path]::GetFullPath($Bin) } else { Join-Path $src "Vanta\bin\Debug\net10.0-windows7.0" }

if ($Build) {
    Push-Location -LiteralPath $src
    try { dotnet build Vanta\Vanta.csproj -v q; if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE } }
    finally { Pop-Location }
}
if (-not $Out) { $Out = Join-Path $repo ("export\bench\{0}.json" -f $Label) }
$Out = [IO.Path]::GetFullPath($Out)
New-Item -ItemType Directory -Force (Split-Path -Parent $Out) | Out-Null

function Quote([string]$s) { '"' + $s.Replace('"', '\"') + '"' }
$argv = @("--bench", "--bench-label", (Quote $Label), "--bench-out", (Quote $Out),
          "--bench-frames", $Frames, "--bench-size", $Size)
if ($Views)  { $argv += @("--bench-views", (Quote ([IO.Path]::GetFullPath($Views)))) }
if ($Only)   { $argv += @("--bench-only", (Quote $Only)) }
if ($AbOcclusion) { $argv += "--bench-ab-occlusion" }
if ($SettleSeconds -gt 0) { $argv += @("--bench-settle", $SettleSeconds) }
if ($Images) { $argv += @("--bench-images", (Quote (Join-Path (Split-Path -Parent $Out) ([IO.Path]::GetFileNameWithoutExtension($Out) + "_images")))) }
foreach ($s in $Set) { $argv += @("--set", (Quote $s)) }

$psi = New-Object System.Diagnostics.ProcessStartInfo (Join-Path $bin "Vanta.exe")
$psi.WorkingDirectory = $bin
$psi.UseShellExecute = $false
$psi.Arguments = ($argv -join " ")
$dumps = Join-Path $repo "export\sixng_dumps"
if (-not $env:SIXNG_DUMPS -and (Test-Path -LiteralPath $dumps)) { $psi.EnvironmentVariables["SIXNG_DUMPS"] = $dumps }

Write-Host "Vanta.exe $($psi.Arguments)"
$p = [System.Diagnostics.Process]::Start($psi)
if (-not $p.WaitForExit($TimeoutMinutes * 60000)) {
    Stop-Process -Id $p.Id -Force
    Write-Host "Benchmark timed out after $TimeoutMinutes min."
    exit 3
}
if ($p.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $Out)) {
    $err = [IO.Path]::ChangeExtension($Out, ".error.txt")
    if (Test-Path -LiteralPath $err) { Get-Content -LiteralPath $err | Select-Object -First 20 }
    Write-Host "Benchmark failed (exit $($p.ExitCode))."
    exit 1
}
Write-Host "Report: $Out"
