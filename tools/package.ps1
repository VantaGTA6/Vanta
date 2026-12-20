<#
.SYNOPSIS
  Builds Vanta Explorer and Vanta World Editor in Release and packs one versioned zip per app,
  plus SHA256SUMS.txt.

.DESCRIPTION
  - Builds with `dotnet build` (not `dotnet publish`, which once dropped the GTA VI plugin) into a
    clean, git-ignored folder under export\package, with deterministic, path-mapped output: PDBs and
    DLLs carry /_/ instead of the local checkout path.
  - Copies only an allow-list of files (exe, dll, pdb, deps.json, runtimeconfig.json) plus LICENSE,
    NOTICE.md and a short README.txt. Settings, logs, font caches, the hash-name strings file and any
    other local or game-derived file are never packed.
  - Verifies every zip after writing it: lists each entry, refuses game-data or local-file names and
    refuses any entry whose bytes contain the checkout path, the user profile path or the user name.
  - Writes SHA256SUMS.txt (sha256sum format) next to the zips.

.PARAMETER Version
  Release version without the leading v, e.g. 0.1.0. Default: the latest v* tag, else 0.0.0-dev.

.PARAMETER OutDir
  Where the zips go. Default: export\release (git-ignored).

.PARAMETER SkipBuild
  Reuse the last build under export\package\build.

.PARAMETER Verify
  Only verify existing zips (for example zips built by hand) with the same checks, then exit.

.EXAMPLE
  powershell -File tools\package.ps1 -Version 0.1.0
  powershell -File tools\package.ps1 -Verify Vanta-Explorer-0.1.0.zip
#>
param(
    [string]$Version = "",
    [string]$OutDir = "",
    [switch]$SkipBuild,
    [string[]]$Verify = @()
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$root = (Resolve-Path -LiteralPath (Split-Path -Parent $PSScriptRoot)).ProviderPath.TrimEnd('\')
if (-not $Version) {
    $ErrorActionPreference = "Continue"
    $tag = (git -C $root describe --tags --abbrev=0 --match "v*" 2>$null)
    $Version = if ($LASTEXITCODE -eq 0 -and $tag) { "$tag".Trim().TrimStart('v') } else { "0.0.0-dev" }
    $ErrorActionPreference = "Stop"
}
if ($Version -notmatch '^\d+\.\d+\.\d+([-.][0-9A-Za-z.-]+)?$') { throw "Version '$Version' is not like 1.2.3 or 1.2.3-beta.1" }
if (-not $OutDir) { $OutDir = Join-Path $root "export\release" }
if (-not [IO.Path]::IsPathRooted($OutDir)) { $OutDir = Join-Path (Get-Location).ProviderPath $OutDir }
$buildRoot = Join-Path $root "export\package\build"
$stageRoot = Join-Path $root "export\package\stage"

$apps = @(
    @{ Project = "src\Vanta.Explorer\Vanta.Explorer.csproj"; Bin = "Vanta.Explorer"; Exe = "Vanta.Explorer.exe"; Name = "Vanta-Explorer";    Title = "Vanta Explorer" },
    @{ Project = "src\Vanta\Vanta.csproj";                   Bin = "Vanta";          Exe = "Vanta.exe";          Name = "Vanta-WorldEditor"; Title = "Vanta World Editor" }
)
$required = @("Vanta.Core.dll", "Vanta.Forms.dll", "Vanta.Forms.Controls.dll", "Vanta.Games.GTA6.dll")
$include  = @("*.exe", "*.dll", "*.pdb", "*.deps.json", "*.runtimeconfig.json")

# ---------- build ----------
if (-not $SkipBuild -and $Verify.Count -eq 0) {
    if (Test-Path -LiteralPath $buildRoot) { Remove-Item -LiteralPath $buildRoot -Recurse -Force }
    foreach ($app in $apps) {
        Write-Host "== BUILD $($app.Title) $Version =="
        $proj = Join-Path $root $app.Project
        & dotnet build $proj -c Release -nologo -v:minimal `
            --artifacts-path $buildRoot `
            -p:ContinuousIntegrationBuild=true -p:Deterministic=true `
            "-p:PathMap=$root=/_/" `
            "-p:Version=$Version" | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed for $($app.Project)" }
    }
}

# ---------- verification helpers ----------
$forbiddenName = '(?i)(\.(rpf|y[a-z]{1,4}\d?|awc|ini|log|cxf|glb|gltf|blend\d?|trx|dmp|mdmp|zip)$)|(\.strings\.txt$)|((^|/)(names|toc_[a-z0-9_]+|shader_effects[a-z_]*)\.json$)|((^|/)(export|sixng_dumps|Data)/)'
$needles = New-Object System.Collections.Generic.List[string]
$needles.Add($root)
$needles.Add($root.Replace('\', '/'))
if ($env:USERPROFILE) { $needles.Add($env:USERPROFILE) }
if ($env:USERNAME -and $env:USERNAME.Length -ge 3 -and $env:USERNAME -notin @("runneradmin", "runner", "user", "admin")) { $needles.Add($env:USERNAME) }
$needles.Add("\Users\")
$patterns = foreach ($n in ($needles | Select-Object -Unique)) {
    [pscustomobject]@{ Text = $n; Ascii = [Text.Encoding]::UTF8.GetBytes($n); Wide = [Text.Encoding]::Unicode.GetBytes($n) }
}
function Find-Bytes([byte[]]$hay, [byte[]]$needle) {
    if ($needle.Length -eq 0 -or $hay.Length -lt $needle.Length) { return $false }
    $first = $needle[0]
    $i = [Array]::IndexOf($hay, $first)
    while ($i -ge 0 -and $i -le $hay.Length - $needle.Length) {
        $ok = $true
        for ($k = 1; $k -lt $needle.Length; $k++) {
            # case-insensitive for ASCII letters
            $a = $hay[$i + $k]; $b = $needle[$k]
            if ($a -ne $b -and -not (($a -bor 0x20) -eq ($b -bor 0x20) -and (($b -bor 0x20) -ge 0x61) -and (($b -bor 0x20) -le 0x7A))) { $ok = $false; break }
        }
        if ($ok) { return $true }
        $i = [Array]::IndexOf($hay, $first, $i + 1)
    }
    return $false
}
function Test-Zip([string]$zipPath) {
    $problems = @()
    $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        Write-Host ("-- {0}" -f (Split-Path -Leaf $zipPath))
        foreach ($e in $zip.Entries) {
            if ($e.FullName.EndsWith("/") -or $e.FullName.EndsWith("\")) { continue }
            if ($e.FullName.Contains("\")) { $problems += "backslash in entry name (use /): $($e.FullName)" }
            Write-Host ("   {0,10:N0}  {1}" -f $e.Length, $e.FullName)
            if ($e.FullName -match $forbiddenName) { $problems += "forbidden file name: $($e.FullName)" }
            $ms = New-Object IO.MemoryStream
            $s = $e.Open(); try { $s.CopyTo($ms) } finally { $s.Dispose() }
            $bytes = $ms.ToArray()
            if ($bytes.Length -ge 4 -and $bytes[0] -eq 0x52 -and $bytes[1] -eq 0x50 -and $bytes[2] -eq 0x46 -and $bytes[3] -eq 0x39) { $problems += "RPF9 archive: $($e.FullName)" }
            foreach ($p in $patterns) {
                if ((Find-Bytes $bytes $p.Ascii) -or (Find-Bytes $bytes $p.Wide)) { $problems += "local path or user name in $($e.FullName)" }
            }
        }
    } finally { $zip.Dispose() }
    return $problems
}

if ($Verify.Count -gt 0) {
    $problems = @()
    foreach ($z in $Verify) { $problems += Test-Zip ([IO.Path]::GetFullPath($z)) }
    if ($problems.Count -gt 0) { $problems | Select-Object -Unique | ForEach-Object { Write-Host "PROBLEM: $_" }; exit 1 }
    Write-Host "Verified: no local paths, user names or game-data files."
    exit 0
}

# ---------- stage, zip, verify ----------
if (Test-Path -LiteralPath $stageRoot) { Remove-Item -LiteralPath $stageRoot -Recurse -Force }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$zips = @()
$allProblems = @()
$commit = (git -C $root rev-parse --short HEAD 2>$null)
foreach ($app in $apps) {
    $bin = Join-Path $buildRoot ("bin\{0}\release" -f $app.Bin)
    if (-not (Test-Path -LiteralPath (Join-Path $bin $app.Exe))) { throw "Build output not found: $bin\$($app.Exe)" }
    foreach ($r in $required) {
        if (-not (Test-Path -LiteralPath (Join-Path $bin $r))) { throw "$($app.Title): $r is missing from the build output (the GTA VI plugin must ship with every app)" }
    }
    $name = "{0}-{1}-win-x64" -f $app.Name, $Version
    $stage = Join-Path $stageRoot $name
    New-Item -ItemType Directory -Force -Path $stage | Out-Null
    foreach ($pat in $include) {
        Get-ChildItem -LiteralPath $bin -Filter $pat -File | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $stage }
    }
    Copy-Item -LiteralPath (Join-Path $root "LICENSE") -Destination $stage
    Copy-Item -LiteralPath (Join-Path $root "NOTICE.md") -Destination $stage
    $readme = @"
$($app.Title) $Version (win-x64)
Built from commit $commit of https://github.com/VantaGTA6/Vanta

Requirements
- Windows 10 or 11, x64, a Direct3D 11 GPU
- .NET 10 Desktop Runtime (x64): https://dotnet.microsoft.com/download/dotnet/10.0
- Your own copy of GTA VI. Vanta ships no game files.

First run
Start $($app.Exe). The setup window asks for:
1. the game folder (the folder with the game's .rpf files, such as common.rpf) - required;
2. the SixNG dumps folder - optional, enables names, materials, map and ped data;
3. sixng.exe - optional, enables whole-character export to Blender.
The choices are saved in Vanta.Settings.ini next to the .exe. Start $($app.Exe) --setup to change them later.
The environment variables GTA6_GAME_DIR, SIXNG_DUMPS and SIXNG_EXE, when set, still take precedence.

Never share game files, dumps or data generated from them.
Licence: GPL-3.0, see LICENSE. Credits: NOTICE.md.
"@
    [IO.File]::WriteAllText((Join-Path $stage "README.txt"), $readme.Replace("`r`n", "`n").Replace("`n", "`r`n"), (New-Object Text.UTF8Encoding($false)))

    $zipPath = Join-Path $OutDir ($name + ".zip")
    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    $zip = [IO.Compression.ZipFile]::Open($zipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($f in (Get-ChildItem -LiteralPath $stage -File -Recurse | Sort-Object FullName)) {
            $entry = $name + "/" + $f.FullName.Substring($stage.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $f.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $zip.Dispose() }
    $zips += $zipPath
    $allProblems += Test-Zip $zipPath
}

if ($allProblems.Count -gt 0) {
    $allProblems | Select-Object -Unique | ForEach-Object { Write-Host "PROBLEM: $_" }
    $zips | ForEach-Object { Remove-Item -LiteralPath $_ -Force }
    throw "Packaging refused: $($allProblems.Count) problem(s). The zips were deleted."
}

$sums = foreach ($z in $zips) {
    "{0}  {1}" -f (Get-FileHash -LiteralPath $z -Algorithm SHA256).Hash.ToLowerInvariant(), (Split-Path -Leaf $z)
}
$sumsPath = Join-Path $OutDir "SHA256SUMS.txt"
[IO.File]::WriteAllText($sumsPath, (($sums -join "`n") + "`n"), (New-Object Text.UTF8Encoding($false)))

Write-Host ""
Write-Host "== PACKAGES ($Version) =="
Get-Content -LiteralPath $sumsPath | ForEach-Object { Write-Host "  $_" }
Write-Host "Verified: no local paths, user names or game-data files in the zips."
Write-Host "Output: $OutDir"
