# 빌드 · 테스트 시간 기록 (Docs/build-times.csv). release-friends.ps1과 run-tests.ps1이 점 소싱해서 쓴다.
#   한 줄 = 한 단계: 날짜, 커밋, 단계, 초, 수(테스트 수 · MB 등), 실패, 메모
#   같은 단계의 최근 5회 중간값보다 1.5배 넘게 늘면 경고한다
$script:BuildTimesCsv = Join-Path $PSScriptRoot '../Docs/build-times.csv'
$script:SlowFactor = 1.5
$script:TrendRuns = 5

function Add-BuildTime([string]$Stage, [double]$Seconds, [double]$Count = 0, [int]$Failed = 0, [string]$Note = '', [string]$Commit = '') {
    if (-not $Commit) { $Commit = (git -C $PSScriptRoot rev-parse --short HEAD 2>$null) }
    $row = [pscustomobject]@{
        date = (Get-Date).ToString('yyyy-MM-dd HH:mm'); commit = $Commit; stage = $Stage
        seconds = [math]::Round($Seconds, 1); count = $Count; failed = $Failed; note = $Note
    }
    $before = Get-BuildTimes | Where-Object { $_.stage -eq $Stage } | Select-Object -Last $script:TrendRuns
    $exists = Test-Path $script:BuildTimesCsv
    $line = ($row | ConvertTo-Csv -NoTypeInformation | Select-Object -Skip ([int]$exists))
    [IO.File]::AppendAllLines($script:BuildTimesCsv, [string[]]$line, (New-Object System.Text.UTF8Encoding($false)))
    Show-BuildTimeTrend $row $before
}

function Get-BuildTimes {
    if (-not (Test-Path $script:BuildTimesCsv)) { return @() }
    return @(Import-Csv $script:BuildTimesCsv -Encoding UTF8)
}

# 지난번 · 최근 중간값과 비교해 한 줄로 보여 준다
function Show-BuildTimeTrend($row, $before) {
    $text = "  [{0}] {1}초" -f $row.stage, $row.seconds
    if ($row.count) { $text += " · $($row.count)" }
    if ($row.failed) { $text += " · 실패 $($row.failed)" }
    if (-not $before -or @($before).Count -eq 0) { Write-Host "$text (첫 기록)"; return }
    $last = [double](@($before)[-1].seconds)
    $sorted = @($before | ForEach-Object { [double]$_.seconds } | Sort-Object)
    $median = $sorted[[int][math]::Floor(($sorted.Count - 1) / 2)]
    $text += " (지난번 {0}초, 최근 {1}회 중간값 {2}초)" -f $last, $sorted.Count, $median
    if ($median -gt 0 -and $row.seconds -gt $median * $script:SlowFactor) {
        Write-Host "$text  ← 갑자기 늘었습니다 (중간값의 $([math]::Round($row.seconds / $median, 1))배)" -ForegroundColor Yellow
    } else { Write-Host $text }
}

function Measure-Stage([scriptblock]$Block) {
    $sw = [Diagnostics.Stopwatch]::StartNew()
    & $Block
    $sw.Stop()
    return $sw.Elapsed.TotalSeconds
}
