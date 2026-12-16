# Isolated A/B launcher. Does not build over or terminate any existing Vanta process.
param(
    [ValidateSet('Stable','Preview')][string]$Profile='Preview',
    [string]$SourceBuild,
    [string]$SettingsTemplate,
    [switch]$NoLaunch,
    [switch]$Trace,
    [switch]$Benchmark,
    [switch]$StaticRc2,
    [switch]$CutoutPassSplit,
    [switch]$DirtColorSpace,
    [switch]$CutoutMsaa1Depth,
    [switch]$CutoutMsaa1Clip,
    [switch]$StandardPrimaryPbr
)
$ErrorActionPreference='Stop'
$repo=Split-Path -Parent $PSScriptRoot
if($StaticRc2 -and $Profile -ne 'Preview'){throw '-StaticRc2 requires -Profile Preview'}
if($CutoutPassSplit -and !$StaticRc2){throw '-CutoutPassSplit requires -StaticRc2'}
if($DirtColorSpace -and !$CutoutPassSplit){throw '-DirtColorSpace requires -CutoutPassSplit'}
if($CutoutMsaa1Depth -and !$CutoutPassSplit){throw '-CutoutMsaa1Depth requires -CutoutPassSplit'}
if($CutoutMsaa1Clip -and (!$CutoutPassSplit -or $CutoutMsaa1Depth)){throw '-CutoutMsaa1Clip requires -CutoutPassSplit and excludes -CutoutMsaa1Depth'}
if($CutoutMsaa1Depth){Write-Warning 'Diagnostic only: depth-only MSAA1 experiment has known coverage artifacts; not an accepted preview.'}
if($StandardPrimaryPbr -and ($Profile -ne 'Preview' -or !$SourceBuild)){throw '-StandardPrimaryPbr requires Preview and explicit SourceBuild'}
if(!$SourceBuild){
    $SourceBuild=if($CutoutMsaa1Clip){Join-Path $repo 'export\diagnostics\static-rc2-clip-2026-12-04\final-explorer'}elseif($CutoutMsaa1Depth){Join-Path $repo 'export\diagnostics\static-rc2-color-2026-12-04\msaa1-explorer'}elseif($DirtColorSpace){Join-Path $repo 'export\diagnostics\static-rc2-color-2026-12-04\explorer'}elseif($CutoutPassSplit){Join-Path $repo 'export\diagnostics\static-rc2-refine-2026-12-04\explorer'}elseif($StaticRc2){Join-Path $repo 'export\diagnostics\static-rc2-2026-12-04\explorer'}else{Join-Path $repo 'export\diagnostics\materials-rc1-acceptance\controlled\explorer'}
}
if(!$SettingsTemplate){$SettingsTemplate=Join-Path $repo 'export\diagnostics\standard-dirt-preview-2026-12-03\explorer\Vanta.Settings.ini'}
$sourceExe=Join-Path $SourceBuild 'Vanta.Explorer.exe'
if(!(Test-Path -LiteralPath $sourceExe -PathType Leaf)){throw "Explorer build missing: $sourceExe"}
if(!(Test-Path -LiteralPath $SettingsTemplate -PathType Leaf)){throw "Settings template missing: $SettingsTemplate"}
$session=(Get-Date -Format 'yyyyMMdd-HHmmss-fff')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6)
$dst=Join-Path $repo "export\diagnostics\materials-rc1\$Profile-$session"
[IO.Directory]::CreateDirectory($dst)|Out-Null
Get-ChildItem -LiteralPath $SourceBuild -Force | Copy-Item -Destination $dst -Recurse
Copy-Item -LiteralPath $SettingsTemplate -Destination (Join-Path $dst 'Vanta.Settings.ini') -Force
$exe=Join-Path $dst 'Vanta.Explorer.exe'
$psi=[Diagnostics.ProcessStartInfo]::new($exe)
$psi.WorkingDirectory=$dst
$psi.UseShellExecute=$false
# Explicitly isolate inherited experimental options, without changing the parent/user environment.
foreach($key in @($psi.Environment.Keys)){
    if($key.StartsWith('VANTA_PREVIEW_',[StringComparison]::OrdinalIgnoreCase)){
        $null=$psi.Environment.Remove($key)
    }
}
$flags=@()
if($Profile -eq 'Preview'){
    $flags=@('VANTA_PREVIEW_STANDARD_DIRT','VANTA_PREVIEW_BATCH_DIRT',
        'VANTA_PREVIEW_PROP_TINT','VANTA_PREVIEW_AUTHORED_BUMP',
        'VANTA_PREVIEW_DIRT_RG_NORMALS','VANTA_PREVIEW_DIRT_PROPERTIES',
        'VANTA_PREVIEW_DIRT_SECONDARY_TINT','VANTA_PREVIEW_DIRT_UV',
        'VANTA_PREVIEW_DIRT_VERTEX_MASK','VANTA_PREVIEW_ALBEDO_SRGB')
    if($StaticRc2){$flags+=@('VANTA_PREVIEW_ALPHA_CUTOUT')}
    if($CutoutPassSplit){$flags+=@('VANTA_PREVIEW_CUTOUT_PASS_SPLIT')}
    if($DirtColorSpace){$flags+=@('VANTA_PREVIEW_DIRT_COLORSPACE')}
    if($CutoutMsaa1Depth){$flags+=@('VANTA_PREVIEW_CUTOUT_MSAA1_DEPTH')}
    if($CutoutMsaa1Clip){$flags+=@('VANTA_PREVIEW_CUTOUT_MSAA1_CLIP')}
    if($StandardPrimaryPbr){$flags+=@('VANTA_PREVIEW_STANDARD_PRIMARY_PBR')}
    foreach($flag in $flags){$psi.Environment[$flag]='1'}
}
$psi.Environment['SIXNG_DUMPS']=Join-Path $repo 'export\sixng_dumps'
$null=$psi.Environment.Remove('VANTA_MATERIAL_RC_TRACE')
if($Trace -or $Benchmark){
    $psi.Environment['VANTA_MATERIAL_RC_TRACE']=Join-Path $dst 'material-trace.log'
    $psi.Arguments='--material-diagnostics'
}
if($Benchmark){$psi.Arguments+=' --material-benchmark'}
# The plugin is loaded dynamically; an identical apphost EXE is not enough.
$assemblyHashes=[ordered]@{}
Get-ChildItem -LiteralPath $dst -Filter '*.dll' | Sort-Object Name | ForEach-Object {
    $assemblyHashes[$_.Name]=(Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash
}
if(!$assemblyHashes.Contains('Vanta.Games.GTA6.dll')){throw 'Missing GTA6 plugin in snapshot'}
$manifest=[ordered]@{profile=$Profile;sourceBuild=$SourceBuild;exeSHA256=(Get-FileHash -LiteralPath $exe -Algorithm SHA256).Hash;assemblySHA256=$assemblyHashes;settingsSHA256=(Get-FileHash -LiteralPath (Join-Path $dst 'Vanta.Settings.ini') -Algorithm SHA256).Hash;flags=$flags;trace=[bool]($Trace -or $Benchmark);benchmark=[bool]$Benchmark;workingDirectory=$dst;pid=$null}
$manifestPath=Join-Path $dst 'material-profile.json'
$manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
if(!$NoLaunch){
    $p=[Diagnostics.Process]::Start($psi)
    $manifest.pid=$p.Id
    $manifest | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $manifestPath -Encoding UTF8
    Start-Sleep -Seconds 3
    $p.Refresh()
    if($p.HasExited){throw "Explorer exited: $($p.ExitCode); manifest: $manifestPath"}
    Write-Output "EXPLORER_PID=$($p.Id) Responding=$($p.Responding) Title=$($p.MainWindowTitle)"
}
Write-Output "PROFILE_MANIFEST=$manifestPath"
$manifest | ConvertTo-Json -Depth 4
