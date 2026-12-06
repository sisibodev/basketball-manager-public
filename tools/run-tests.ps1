# 빌드 전 전체 테스트: sim(dotnet) + Unity EditMode. 걸린 시간 · 테스트 수 · 실패 · 느린 테스트 10개를 Docs/build-times.csv에 남긴다.
# 사용 (Windows PowerShell):
#   powershell -ExecutionPolicy Bypass -File tools/run-tests.ps1            # 둘 다
#   powershell -ExecutionPolicy Bypass -File tools/run-tests.ps1 -SimOnly   # sim만
#   powershell -ExecutionPolicy Bypass -File tools/run-tests.ps1 -UnityOnly # Unity만
param(
    [string]$UnityExe = $(if ($env:UNITY_EXE) { $env:UNITY_EXE } else { 'C:/Program Files/Unity/Hub/Editor/6000.3.11f1/Editor/Unity.exe' }),
    [switch]$SimOnly,
    [switch]$UnityOnly
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'build-times.ps1')
$root = Resolve-Path (Join-Path $PSScriptRoot '..')
$out = Join-Path ([IO.Path]::GetTempPath()) 'basketball-tests'
New-Item -ItemType Directory -Force $out | Out-Null
$failedAny = $false

# 느린 테스트 이름을 "이름 12.3s" 꼴로 줄인다
function Format-Slow($items) { ($items | ForEach-Object { '{0} {1:0.0}s' -f $_.name, $_.sec }) -join '; ' }

if (-not $UnityOnly) {
    Write-Host "`n== sim 테스트" -ForegroundColor Cyan
    $trx = Join-Path $out 'sim.trx'
    Remove-Item $trx -ErrorAction SilentlyContinue
    $sec = Measure-Stage { dotnet test (Join-Path $root 'tests/Basketball.Sim.Tests') -c Release --logger "trx;LogFileName=$trx" | Out-Host }
    if (-not (Test-Path $trx)) { throw "sim 테스트 결과(trx)가 없습니다: $trx" }
    [xml]$x = Get-Content $trx -Raw -Encoding UTF8
    $c = $x.TestRun.ResultSummary.Counters
    $slow = @($x.TestRun.Results.UnitTestResult | ForEach-Object { [pscustomobject]@{ name = $_.testName; sec = ([TimeSpan]$_.duration).TotalSeconds } } |
        Sort-Object sec -Descending | Select-Object -First 10)
    $failed = [int]$c.failed
    Add-BuildTime 'sim-tests' $sec ([int]$c.total) $failed (Format-Slow $slow)
    if ($failed -gt 0) { $failedAny = $true }
}

if (-not $SimOnly) {
    Write-Host "`n== Unity 테스트 (EditMode 전체)" -ForegroundColor Cyan
    $xml = Join-Path $out 'unity.xml'
    $log = Join-Path $out 'unity.log'
    Remove-Item $xml -ErrorAction SilentlyContinue
    $sec = Measure-Stage {
        Start-Process $UnityExe -Wait -NoNewWindow -ArgumentList @(
            '-batchmode', '-projectPath', "`"$(Join-Path $root 'unity')`"", '-runTests', '-testPlatform', 'EditMode',
            '-testResults', "`"$xml`"", '-logFile', "`"$log`"")
    }
    if (-not (Test-Path $xml)) { throw "Unity 테스트 결과가 없습니다. 로그: $log" }
    [xml]$x = Get-Content $xml -Raw -Encoding UTF8
    $run = $x.'test-run'
    $slow = @($x.SelectNodes('//test-case') | ForEach-Object { [pscustomobject]@{ name = $_.name; sec = [double]$_.duration } } |
        Sort-Object sec -Descending | Select-Object -First 10)
    $failed = [int]$run.failed
    Add-BuildTime 'unity-tests' $sec ([int]$run.total) $failed (Format-Slow $slow)
    if ($failed -gt 0) {
        $failedAny = $true
        $x.SelectNodes("//test-case[@result='Failed']") | ForEach-Object { Write-Host "  실패: $($_.fullname)" -ForegroundColor Red }
    }
}

Write-Host "`n기록: Docs/build-times.csv"
if ($failedAny) { exit 1 }
