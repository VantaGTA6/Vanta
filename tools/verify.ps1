<#
.SYNOPSIS
  Build do Vanta + testes de integração do GTA6. Exit code != 0 se algo falhar.
.PARAMETER Filter
  Filtro opcional do dotnet test, ex.: -Filter "Category=Golden"
#>
param([string]$Filter = "")

$ErrorActionPreference = "Continue"
$root  = Split-Path -Parent $PSScriptRoot
$src   = Join-Path $root "src"
$tests = Join-Path $src  "Vanta.Games.GTA6.Integration.Tests"
$trx   = Join-Path ([IO.Path]::GetTempPath()) ("verify_{0}.trx" -f [guid]::NewGuid().ToString("N"))

Write-Host "== BUILD: dotnet build Vanta\Vanta.csproj =="
Push-Location -LiteralPath $src
$buildOut = dotnet build "Vanta\Vanta.csproj" 2>&1 | Out-String
$buildExit = $LASTEXITCODE
Pop-Location
# Contagens do resumo final do MSBuild (pt-BR ou en)
$warn = [regex]::Match($buildOut, '(\d+)\s+Aviso\(s\)|(\d+)\s+Warning\(s\)')
$err  = [regex]::Match($buildOut, '(\d+)\s+Erro\(s\)|(\d+)\s+Error\(s\)')
$warnN = if ($warn.Success) { [int]($warn.Groups[1].Value + $warn.Groups[2].Value) } else { -1 }
$errN  = if ($err.Success)  { [int]($err.Groups[1].Value  + $err.Groups[2].Value)  } else { -1 }
$buildOut -split "`r?`n" | Where-Object { $_ -match ': error ' } | Select-Object -Unique -First 20 | ForEach-Object { Write-Host $_ }

Write-Host "== TESTES: dotnet test $(Split-Path -Leaf $tests) $(if ($Filter) { "--filter $Filter" }) =="
$args = @("test", $tests, "--logger", "trx;LogFileName=$trx", "--logger", "console;verbosity=normal")
if ($Filter) { $args += @("--filter", $Filter) }
$testOut = & dotnet @args 2>&1 | Out-String
$testExit = $LASTEXITCODE
$testOut -split "`r?`n" | Where-Object { $_ -match '^\s*(Passed|Failed|Skipped|Aprovado|Com falha|Ignorado)\s' -or $_ -match 'Error Message|Mensagem de Erro|Assert|esperado' } | ForEach-Object { Write-Host $_ }

$passed = 0; $failed = 0; $skipped = 0; $total = 0
if (Test-Path -LiteralPath $trx) {
    [xml]$x = Get-Content $trx -Raw
    $c = $x.TestRun.ResultSummary.Counters
    $total = [int]$c.total; $passed = [int]$c.passed; $failed = [int]$c.failed
    $skipped = [int]$c.notExecuted
    Remove-Item $trx -ErrorAction SilentlyContinue
}

Write-Host ""
Write-Host "================ RESUMO ================"
Write-Host ("Build : {0} erro(s), {1} aviso(s) (exit {2})" -f $errN, $warnN, $buildExit)
Write-Host ("Testes: {0} passaram, {1} falharam, {2} pulados, {3} total (exit {4})" -f $passed, $failed, $skipped, $total, $testExit)

$ok = ($buildExit -eq 0) -and ($errN -eq 0) -and ($testExit -eq 0) -and ($failed -eq 0) -and ($total -gt 0)
if ($ok) { Write-Host "RESULTADO: OK"; exit 0 }
Write-Host "RESULTADO: FALHOU"; exit 1
