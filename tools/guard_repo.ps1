<#
.SYNOPSIS
  Repository guard: fails when a tracked file looks like game data, a dump, a build or crash artefact,
  an executable, a machine-specific path or a secret.

.DESCRIPTION
  Vanta must never distribute game files or data generated from them (see README.md), nor local paths,
  keys or tokens. This script checks every file tracked by git (or only the files changed against -Base)
  and exits 1 with one line per finding.

  Known, reviewed exceptions live in .github/guard-allowlist.txt as "<rule> <path-glob>" lines.

.PARAMETER Base
  Optional git ref. When set, only files added or changed since that ref are checked (pull requests).

.EXAMPLE
  powershell -File tools\guard_repo.ps1
  powershell -File tools\guard_repo.ps1 -Base origin/main
#>
param([string]$Base = "")

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $root
try {
    if ($Base) {
        $files = @(git -c core.quotepath=off diff --name-only --diff-filter=ACMR "$Base...HEAD")
    } else {
        $files = @(git -c core.quotepath=off ls-files)
    }
    if ($LASTEXITCODE -ne 0) { throw "git failed (exit $LASTEXITCODE)" }
} finally {
    Pop-Location
}

# ---------- allowlist ----------
$allow = @()
$allowFile = Join-Path $root ".github\guard-allowlist.txt"
if (Test-Path -LiteralPath $allowFile) {
    foreach ($line in Get-Content -LiteralPath $allowFile) {
        $t = $line.Trim()
        if (-not $t -or $t.StartsWith("#")) { continue }
        $parts = $t -split "\s+", 2
        if ($parts.Count -eq 2) { $allow += [pscustomobject]@{ Rule = $parts[0]; Glob = $parts[1] } }
    }
}
function Test-Allowed([string]$rule, [string]$path) {
    foreach ($a in $allow) {
        if (($a.Rule -eq $rule -or $a.Rule -eq "*") -and ($path -like $a.Glob)) { return $true }
    }
    return $false
}

# ---------- rules ----------
# RAGE resource and archive extensions (ydr, yft, ytd, ycd, ymap, ytyp, ybn, ynv, ... with or without a
# generation digit), audio banks, text tables and other game containers.
$gameExt = '^\.(rpf|y[a-z]{1,4}\d?|awc|rel|gxt2|cut|nametable|dat\d+|mrf|ide|ipl)$'
$notGameExt = '^\.(yml|yaml)$'
# Dumps, exports, build and crash artefacts, local settings, packed downloads.
$artefactExt = '^\.(pdb|dmp|mdmp|trx|log|ini|glb|gltf|blend\d?|fbx|zip|7z|rar|cab|msi|nupkg|exe|dll|sys|scr|so|dylib|cxf)$'
$pathRules = @(
    @{ Rule = "game-data";  Rx = '^export/' ;                              Why = "export/ holds dumps and exports (git-ignored)" },
    @{ Rule = "game-data";  Rx = '(^|/)tools/SixNG/' ;                    Why = "local third-party tool checkout" },
    @{ Rule = "game-data";  Rx = 'sixng_dumps' ;                          Why = "imported dumps" },
    @{ Rule = "game-data";  Rx = '(^|/)(names|toc_[a-z0-9_]+|shader_effects[a-z_]*|shader_bindings)\.json$'; Why = "game-derived dump file" },
    @{ Rule = "game-data";  Rx = '\.strings\.txt$' ;                      Why = "hash-name strings generated from the game" },
    @{ Rule = "game-data";  Rx = 'Integration\.Tests/.+/Data/' ;          Why = "test reference fixtures are generated from game files" },
    @{ Rule = "local-file"; Rx = 'TestEnv\.local\.json$' ;                Why = "local test settings" },
    @{ Rule = "local-file"; Rx = '(^|/)(bin|obj|TestResults|\.vs)/' ;     Why = "build output" },
    @{ Rule = "local-file"; Rx = '(^|/)(AGENTS|CLAUDE|GEMINI|CODEX)\.md$|(^|/)HANDOFF[^/]*\.md$|(^|/)\.(claude|codex|gemini|cursor|kiro)/'; Why = "assistant notes stay local" }
)

# Content rules, applied to text files only.
$contentRules = @(
    @{ Rule = "machine-path"; Why = "absolute path to a user profile";      Rx = '(?i)\b[A-Z]:[\\/]+(Users|Documents and Settings)[\\/]+(?!<|\{|%|\$|Public\b|Default\b)[^\\/\s"''<>]+' },
    @{ Rule = "machine-path"; Why = "absolute path to a home folder";       Rx = '(?<![\w.])/(home|Users)/(?!<|\$|\{|runner\b|user\b|username\b)[a-z][\w.-]+/' },
    @{ Rule = "machine-path"; Why = "absolute path to a local repository";  Rx = '(?i)\b[A-Z]:[\\/]+(Repositorios|Repos|source[\\/]+repos|DevHome|Projects|Projetos)[\\/]' },
    @{ Rule = "secret"; Why = "private key";               Rx = '-----BEGIN (RSA |EC |DSA |OPENSSH |PGP |ENCRYPTED )?PRIVATE KEY' },
    @{ Rule = "secret"; Why = "GitHub token";              Rx = '\b(ghp|gho|ghu|ghs|ghr)_[A-Za-z0-9]{36}\b|\bgithub_pat_[A-Za-z0-9_]{40,}' },
    @{ Rule = "secret"; Why = "AWS access key";            Rx = '\bAKIA[0-9A-Z]{16}\b' },
    @{ Rule = "secret"; Why = "Slack token";               Rx = '\bxox[abposr]-[A-Za-z0-9-]{10,}' },
    @{ Rule = "secret"; Why = "Discord bot token";         Rx = '\b[MNO][A-Za-z\d_-]{23,25}\.[A-Za-z\d_-]{6}\.[A-Za-z\d_-]{27,}\b' },
    @{ Rule = "secret"; Why = "Discord webhook";           Rx = 'discord(app)?\.com/api/webhooks/\d+/' },
    @{ Rule = "secret"; Why = "API key";                   Rx = '\bsk-(ant-|proj-)?[A-Za-z0-9_-]{32,}|\bAIza[0-9A-Za-z_-]{35}\b' },
    @{ Rule = "key-material"; Why = "hex key next to the word key";                 Rx = '(?im)^[^\r\n]*key[^\r\n]*(?<![:\w-])[0-9a-f]{32,}\b' },
    @{ Rule = "key-material"; Why = "very long hex run (possible key table or dump)"; Rx = '(?i)\b[0-9a-f]{128,}\b' },
    @{ Rule = "key-material"; Why = "cipher key wording";  Rx = '(?i)\b(aes|tfit|ng|rpf|toc)[ _-]?(decrypt(ion)?[ _-]?)?key(s|table)?\s*[=:]\s*["\[{0]' }
)

$maxBytes = 4MB
$findings = New-Object System.Collections.Generic.List[string]
function Add-Finding([string]$rule, [string]$path, [string]$why) {
    if (-not (Test-Allowed $rule $path)) { $findings.Add(("{0,-13} {1}  ({2})" -f $rule, $path, $why)) }
}

foreach ($rel in $files) {
    if (-not $rel) { continue }
    $rel = $rel.Trim('"')
    $full = Join-Path $root $rel
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) { continue }
    $ext = [IO.Path]::GetExtension($rel).ToLowerInvariant()

    if ($ext -match $gameExt -and $ext -notmatch $notGameExt) { Add-Finding "game-data" $rel "game resource or archive extension $ext" }
    if ($ext -match $artefactExt) { Add-Finding "artefact" $rel "build, crash, export or local file ($ext)" }
    foreach ($r in $pathRules) { if ($rel -cmatch $r.Rx) { Add-Finding $r.Rule $rel $r.Why } }

    $len = (Get-Item -LiteralPath $full).Length
    if ($len -gt $maxBytes) { Add-Finding "large-file" $rel ("{0:N1} MB > {1} MB" -f ($len / 1MB), ($maxBytes / 1MB)) }

    # Header: executables (PE, ELF, Mach-O) and binary detection.
    $fs = [IO.File]::OpenRead($full)
    try {
        $head = New-Object byte[] ([Math]::Min(8192, [int]$len))
        [void]$fs.Read($head, 0, $head.Length)
    } finally { $fs.Dispose() }
    if ($head.Length -ge 2 -and $head[0] -eq 0x4D -and $head[1] -eq 0x5A) { Add-Finding "executable" $rel "Windows executable header (MZ)" }
    if ($head.Length -ge 4 -and $head[0] -eq 0x7F -and $head[1] -eq 0x45 -and $head[2] -eq 0x4C -and $head[3] -eq 0x46) { Add-Finding "executable" $rel "ELF executable header" }
    if ($head.Length -ge 4 -and (($head[0] -eq 0xCF -and $head[1] -eq 0xFA) -or ($head[0] -eq 0xCA -and $head[1] -eq 0xFE -and $head[2] -eq 0xBA -and $head[3] -eq 0xBE))) { Add-Finding "executable" $rel "Mach-O executable header" }
    if ($head.Length -ge 4 -and $head[0] -eq 0x52 -and $head[1] -eq 0x50 -and $head[2] -eq 0x46 -and $head[3] -eq 0x39) { Add-Finding "game-data" $rel "RPF9 archive header" }
    if ([Array]::IndexOf($head, [byte]0) -ge 0) { continue }   # binary file: no text rules

    $text = [IO.File]::ReadAllText($full)
    foreach ($r in $contentRules) {
        $m = [regex]::Match($text, $r.Rx)
        if ($m.Success) {
            $lineNo = ($text.Substring(0, $m.Index) -split "`n").Count
            Add-Finding $r.Rule ("{0}:{1}" -f $rel, $lineNo) $r.Why
        }
    }
}

$scope = if ($Base) { "changed since $Base" } else { "tracked" }
if ($findings.Count -eq 0) {
    Write-Host ("guard: OK ({0} {1} files checked)" -f $files.Count, $scope)
    exit 0
}
Write-Host ("guard: {0} finding(s) in {1} {2} files" -f $findings.Count, $files.Count, $scope)
$findings | ForEach-Object { Write-Host "  $_" }
Write-Host "Remove the file or data. If a finding is a reviewed false positive, add '<rule> <path-glob>' to .github/guard-allowlist.txt."
exit 1
