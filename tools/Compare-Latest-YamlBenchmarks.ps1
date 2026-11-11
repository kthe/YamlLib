[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$dataDirectory = "C:\temp77\perf"
$resultsDirectory = Join-Path $dataDirectory "results"
$comparisonsDirectory = Join-Path (Split-Path -Parent $PSScriptRoot) "BenchmarkDotNet.Artifacts\comparisons"
$pairedScript = Join-Path $PSScriptRoot "Run-And-Compare-Benchmarks.ps1"
$comparisonStartedUtc = [DateTime]::UtcNow

function Convert-TimeToMicroseconds([string]$value, [string]$context) {
    $match = [regex]::Match($value, '^\s*([0-9][0-9,]*(?:\.[0-9]+)?)\s*(ns|[u\u00B5\u03BC]s|ms|s)\s*$')
    if (-not $match.Success) {
        throw "Could not parse BenchmarkDotNet time '$value' ($context)."
    }

    $number = [double]::Parse(
        $match.Groups[1].Value.Replace(",", ""),
        [Globalization.CultureInfo]::InvariantCulture)
    switch -Regex ($match.Groups[2].Value) {
        "^ns$" { return $number / 1000 }
        "^[u\u00B5\u03BC]s$" { return $number }
        "^ms$" { return $number * 1000 }
        "^s$" { return $number * 1000000 }
    }
    throw "Unsupported BenchmarkDotNet time unit '$($match.Groups[2].Value)' ($context)."
}

function Try-ConvertTimeToMicroseconds([string]$value) {
    if ([string]::IsNullOrWhiteSpace($value) -or $value -match '^\s*(NA|NaN)\s*$') {
        return $null
    }
    return Convert-TimeToMicroseconds $value "BenchmarkDotNet error interval"
}

function Convert-MeanToDouble([string]$value, [string]$context) {
    $number = 0.0
    if (-not [double]::TryParse(
        $value,
        [Globalization.NumberStyles]::Float,
        [Globalization.CultureInfo]::InvariantCulture,
        [ref]$number)) {
        throw "Could not parse numeric mean '$value' ($context)."
    }
    return $number
}

function Convert-AllocationToBytes([string]$value, [string]$context) {
    $match = [regex]::Match($value, '^\s*([0-9][0-9,]*(?:\.[0-9]+)?)\s*(B|KB|MB|GB)\s*$')
    if (-not $match.Success) {
        throw "Could not parse allocated memory '$value' ($context)."
    }

    $number = [double]::Parse(
        $match.Groups[1].Value.Replace(",", ""),
        [Globalization.CultureInfo]::InvariantCulture)
    switch ($match.Groups[2].Value) {
        "B" { return $number }
        "KB" { return $number * 1KB }
        "MB" { return $number * 1MB }
        "GB" { return $number * 1GB }
    }
    throw "Unsupported allocation unit '$($match.Groups[2].Value)' ($context)."
}

function Format-Number([double]$value, [string]$format = "0.###") {
    return $value.ToString($format, [Globalization.CultureInfo]::InvariantCulture)
}

function Get-ValidatedSnapshot(
    [string]$label,
    [string]$reportPath,
    [string]$metadataPath
) {
    if (-not (Test-Path -LiteralPath $reportPath) -or -not (Test-Path -LiteralPath $metadataPath)) {
        throw "Missing $label benchmark report or metadata: $reportPath"
    }

    $metadata = Get-Content -LiteralPath $metadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($metadata.Project -cne $label) {
        throw "$label report metadata identifies '$($metadata.Project)' instead."
    }
    $actualHash = (Get-FileHash -LiteralPath $reportPath -Algorithm SHA256).Hash
    if ($metadata.ReportSha256 -cne $actualHash) {
        throw "$label report does not match its metadata: $reportPath"
    }

    $rows = @(Import-Csv -LiteralPath $reportPath -Encoding UTF8)
    if ($rows.Count -eq 0) {
        throw "$label benchmark report contains no rows: $reportPath"
    }
    return [pscustomobject]@{
        Metadata = $metadata
        GeneratedUtc = [DateTimeOffset]::Parse(
            [string]$metadata.GeneratedUtc,
            [Globalization.CultureInfo]::InvariantCulture,
            [Globalization.DateTimeStyles]::RoundtripKind)
        ManifestSha256 = [string]$metadata.ManifestSha256
        Rows = $rows
        ReportPath = $reportPath
    }
}

function Test-SameBenchmarkRun($candidate, $current) {
    $settings = @(
        "Job", "Toolchain", "Runtime", "RunStrategy", "InvocationCount",
        "IterationCount", "LaunchCount", "WarmupCount", "IterationTime", "UnrollFactor"
    )
    foreach ($field in $settings) {
        if ([string]$candidate.$field -cne [string]$current.$field) {
            return $false
        }
    }

    $candidateCases = @(
        $candidate | ForEach-Object { "$($_.Method)|$($_.Scenario)|$($_.Size)|$($_.Category)" } | Sort-Object
    ) -join "`n"
    $currentCases = @(
        $current | ForEach-Object { "$($_.Method)|$($_.Scenario)|$($_.Size)|$($_.Category)" } | Sort-Object
    ) -join "`n"
    return $candidateCases -ceq $currentCases
}

function Get-PreviousComparableSnapshot(
    [string]$label,
    [string]$prefix,
    [string]$historyDirectory,
    [string]$manifestSha256,
    [object]$currentSnapshot
) {
    if (-not (Test-Path -LiteralPath $historyDirectory)) {
        return $null
    }

    $candidates = [System.Collections.Generic.List[object]]::new()
    foreach ($reportFile in Get-ChildItem -LiteralPath $historyDirectory -Filter "$prefix`_*.csv" -File) {
        $snapshot = Get-ValidatedSnapshot `
            $label `
            $reportFile.FullName `
            ([IO.Path]::ChangeExtension($reportFile.FullName, ".metadata.json"))
        if ($snapshot.ManifestSha256 -cne $manifestSha256 -or
            $snapshot.GeneratedUtc -ge $currentSnapshot.GeneratedUtc) {
            continue
        }
        if (Test-SameBenchmarkRun $snapshot.Rows $currentSnapshot.Rows) {
            $candidates.Add($snapshot)
        }
    }

    return $candidates |
        Sort-Object GeneratedUtc -Descending |
        Select-Object -First 1
}

function Get-ProgressRows([string]$label, $currentSnapshot, $previousSnapshot, [bool]$isDry) {
    if ($null -eq $previousSnapshot) {
        return @()
    }

    $itemsBySize = @{ Small = 1; Medium = 10; Large = 50 }
    $previousNative = @($previousSnapshot.Rows | Where-Object { $_.Method -notlike "*YamlDotNet*" })
    $previousByKey = @{}
    foreach ($row in $previousNative) {
        $previousByKey["$($row.Method)|$($row.Scenario)|$($row.Size)|$($row.Category)"] = $row
    }

    $result = [System.Collections.Generic.List[object]]::new()
    foreach ($row in $currentSnapshot.Rows | Where-Object { $_.Method -notlike "*YamlDotNet*" }) {
        $key = "$($row.Method)|$($row.Scenario)|$($row.Size)|$($row.Category)"
        if (-not $previousByKey.ContainsKey($key)) {
            throw "$label current report case has no matching previous result: $key"
        }

        $previous = $previousByKey[$key]
        $context = "$label $($row.Scenario)/$($row.Size)/$($row.Method)"
        $currentMean = Convert-TimeToMicroseconds $row.Mean "$context current"
        $previousMean = Convert-TimeToMicroseconds $previous.Mean "$context previous"
        $currentBytes = Convert-AllocationToBytes $row.Allocated "$context current"
        $previousBytes = Convert-AllocationToBytes $previous.Allocated "$context previous"
        if (-not $itemsBySize.ContainsKey([string]$row.Size)) {
            throw "Unknown shared corpus size '$($row.Size)' in $context."
        }
        $timeDeltaPercent = if ($previousMean -eq 0) { [double]::NaN } else { (($currentMean / $previousMean) - 1) * 100 }
        $allocationDeltaPercent = if ($previousBytes -eq 0) { [double]::NaN } else { (($currentBytes / $previousBytes) - 1) * 100 }

        if ($isDry) {
            $timeAssessment = "Dry screen only; no progress verdict"
        }
        else {
            $currentError = Try-ConvertTimeToMicroseconds $row.Error
            $previousError = Try-ConvertTimeToMicroseconds $previous.Error
            if ($null -eq $currentError -or $null -eq $previousError) {
                $timeAssessment = "No comparable error intervals"
            }
            elseif (($currentMean + $currentError) -lt ($previousMean - $previousError)) {
                $timeAssessment = "Improved; intervals do not overlap"
            }
            elseif (($previousMean + $previousError) -lt ($currentMean - $currentError)) {
                $timeAssessment = "Regressed; intervals do not overlap"
            }
            else {
                $timeAssessment = "Intervals overlap; no clear change"
            }
        }

        if ($isDry) {
            $allocationAssessment = if ($currentBytes -lt $previousBytes) {
                "Dry observation: fewer bytes"
            }
            elseif ($currentBytes -gt $previousBytes) {
                "Dry observation: more bytes"
            }
            else {
                "Dry observation: equal"
            }
        }
        else {
            $allocationAssessment = if ($currentBytes -lt $previousBytes) {
                "Fewer bytes"
            }
            elseif ($currentBytes -gt $previousBytes) {
                "More bytes"
            }
            else {
                "Equal"
            }
        }
        $result.Add([pscustomobject]@{
            Project = $label
            Scenario = $row.Scenario
            Size = $row.Size
            Items = $itemsBySize[[string]$row.Size]
            Operation = if ($row.Method -like "Parse*") { "Parse" } else { "Write" }
            PreviousMeanUs = $previousMean
            CurrentMeanUs = $currentMean
            PreviousBytes = $previousBytes
            CurrentBytes = $currentBytes
            TimeDeltaPercent = $timeDeltaPercent
            AllocationDeltaPercent = $allocationDeltaPercent
            TimeAssessment = $timeAssessment
            AllocationAssessment = $allocationAssessment
        })
    }
    return $result.ToArray()
}

if (-not (Test-Path -LiteralPath $pairedScript)) {
    throw "Shared paired-comparison script not found: $pairedScript"
}

& $pairedScript -CompareExistingResults -Quiet
if (-not $?) {
    throw "Latest report validation/comparison failed. Resolve the reported issue before assessing results."
}

$pairedReport = Get-ChildItem -LiteralPath $comparisonsDirectory -Filter "YamlLib1-vs-YamlLib2-YAML-Latest-*-Paired-*.csv" |
    Where-Object { $_.LastWriteTimeUtc -ge $comparisonStartedUtc } |
    Sort-Object LastWriteTimeUtc -Descending |
    Select-Object -First 1
if ($null -eq $pairedReport) {
    throw "The paired comparison did not produce a fresh report in $comparisonsDirectory."
}

$summaryRows = @(Import-Csv -LiteralPath $pairedReport.FullName -Encoding UTF8)
$nativeRows = @($summaryRows | Where-Object { $_.Method -in @("ParseYamlLib", "WriteYamlLib") })
$controlRows = @($summaryRows | Where-Object { $_.Method -in @("ParseYamlDotNet", "WriteYamlDotNet") })
if ($nativeRows.Count -eq 0 -or $controlRows.Count -eq 0) {
    throw "The paired report must contain native YAML results and YamlDotNet controls."
}

$lib1LatestPath = Join-Path $resultsDirectory "lib1_latest.csv"
$lib2LatestPath = Join-Path $resultsDirectory "lib2_latest.csv"
$manifestPath = Join-Path $dataDirectory "manifest.tsv"
$manifestSha256 = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash
$lib1Configuration = Import-Csv -LiteralPath $lib1LatestPath -Encoding UTF8 | Select-Object -First 1
$lib2Configuration = Import-Csv -LiteralPath $lib2LatestPath -Encoding UTF8 | Select-Object -First 1
if ($null -eq $lib1Configuration -or $null -eq $lib2Configuration) {
    throw "Could not read both latest project reports from $resultsDirectory."
}

$lib1Snapshot = Get-ValidatedSnapshot `
    "YamlLib1" `
    $lib1LatestPath `
    (Join-Path $resultsDirectory "lib1_latest.metadata.json")
$lib2Snapshot = Get-ValidatedSnapshot `
    "YamlLib2" `
    $lib2LatestPath `
    (Join-Path $resultsDirectory "lib2_latest.metadata.json")
if ($lib1Snapshot.ManifestSha256 -cne $manifestSha256 -or
    $lib2Snapshot.ManifestSha256 -cne $manifestSha256) {
    throw "A latest report was produced from a different shared YAML corpus."
}

$job = [string]$lib1Configuration.Job
$isDry = $job -eq "Dry"
$historyDirectory = Join-Path $resultsDirectory "history"
$lib1Previous = Get-PreviousComparableSnapshot `
    "YamlLib1" "lib1" $historyDirectory $manifestSha256 $lib1Snapshot
$lib2Previous = Get-PreviousComparableSnapshot `
    "YamlLib2" "lib2" $historyDirectory $manifestSha256 $lib2Snapshot
$progressRows = @(
    (Get-ProgressRows "Lib1" $lib1Snapshot $lib1Previous $isDry)
    (Get-ProgressRows "Lib2" $lib2Snapshot $lib2Previous $isDry)
)
$assessmentRows = [System.Collections.Generic.List[object]]::new()
foreach ($row in $nativeRows) {
    $context = "$($row.Scenario)/$($row.Size)/$($row.Category)"
    $lib1Mean = Convert-MeanToDouble $row.YamlLib1_MeanUs "$context Lib1"
    $lib2Mean = Convert-MeanToDouble $row.YamlLib2_MeanUs "$context Lib2"
    $lib1Bytes = Convert-AllocationToBytes $row.YamlLib1_Allocated "$context Lib1"
    $lib2Bytes = Convert-AllocationToBytes $row.YamlLib2_Allocated "$context Lib2"
    $timeDeltaPercent = if ($lib1Mean -eq 0) { [double]::NaN } else { (($lib2Mean / $lib1Mean) - 1) * 100 }
    $allocationDeltaPercent = if ($lib1Bytes -eq 0) { [double]::NaN } else { (($lib2Bytes / $lib1Bytes) - 1) * 100 }

    if ($isDry) {
        $timeAssessment = "Dry screen only; no time winner"
    }
    else {
        $lib1Error = Try-ConvertTimeToMicroseconds $row.YamlLib1_Error
        $lib2Error = Try-ConvertTimeToMicroseconds $row.YamlLib2_Error
        if ($null -eq $lib1Error -or $null -eq $lib2Error) {
            $timeAssessment = "No comparable error intervals"
        }
        elseif (($lib2Mean + $lib2Error) -lt ($lib1Mean - $lib1Error)) {
            $timeAssessment = "Lib2 faster; intervals do not overlap"
        }
        elseif (($lib1Mean + $lib1Error) -lt ($lib2Mean - $lib2Error)) {
            $timeAssessment = "Lib1 faster; intervals do not overlap"
        }
        else {
            $timeAssessment = "Intervals overlap; no clear time winner"
        }
    }

    $allocationAssessment = if ($lib2Bytes -lt $lib1Bytes) {
        "Lib2 lower"
    }
    elseif ($lib1Bytes -lt $lib2Bytes) {
        "Lib1 lower"
    }
    else {
        "Equal"
    }

    $assessmentRows.Add([pscustomobject]@{
        Scenario = $row.Scenario
        Size = $row.Size
        Items = $row.Items
        Operation = $row.Category
        Lib1MeanUs = $lib1Mean
        Lib2MeanUs = $lib2Mean
        Lib1Bytes = $lib1Bytes
        Lib2Bytes = $lib2Bytes
        TimeDeltaPercent = $timeDeltaPercent
        AllocationDeltaPercent = $allocationDeltaPercent
        TimeAssessment = $timeAssessment
        AllocationAssessment = $allocationAssessment
    })
}

$lib1AllocationWins = @($assessmentRows | Where-Object { $_.Lib1Bytes -lt $_.Lib2Bytes }).Count
$lib2AllocationWins = @($assessmentRows | Where-Object { $_.Lib2Bytes -lt $_.Lib1Bytes }).Count
$equalAllocations = $assessmentRows.Count - $lib1AllocationWins - $lib2AllocationWins
$clearLib1TimeWins = @($assessmentRows | Where-Object { $_.TimeAssessment -eq "Lib1 faster; intervals do not overlap" }).Count
$clearLib2TimeWins = @($assessmentRows | Where-Object { $_.TimeAssessment -eq "Lib2 faster; intervals do not overlap" }).Count
$overlappingTimeIntervals = @($assessmentRows | Where-Object { $_.TimeAssessment -eq "Intervals overlap; no clear time winner" }).Count

$controlDrift = @(
    foreach ($row in $controlRows) {
        [pscustomobject]@{
            Scenario = $row.Scenario
            Size = $row.Size
            Operation = $row.Category
            Delta = [double]::Parse($row.YamlLib2_DeltaPercent, [Globalization.CultureInfo]::InvariantCulture)
        }
    }
)
$maxControlDrift = ($controlDrift | ForEach-Object { [Math]::Abs($_.Delta) } | Measure-Object -Maximum).Maximum
$largeControlDrift = @($controlDrift | Where-Object { [Math]::Abs($_.Delta) -gt 15 })

$generatedUtc = [DateTimeOffset]::UtcNow
$assessmentPath = Join-Path $resultsDirectory "latest-assessment.md"
$pairedReportLink = $pairedReport.FullName.Replace("\", "/")
$sizeOrder = @{ Small = 1; Medium = 2; Large = 3 }
$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("# Latest YAML benchmark comparison")
$lines.Add("")
$lines.Add("Generated UTC: $($generatedUtc.ToString('yyyy-MM-dd HH:mm:ss'))")
$lines.Add("Job: **$job**; toolchain: **$($lib1Configuration.Toolchain)**; runtime: **$($lib1Configuration.Runtime)**; iterations: **$($lib1Configuration.IterationCount)**.")
$lines.Add("Latest report UTC: Lib1 $($lib1Snapshot.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')); Lib2 $($lib2Snapshot.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')).")
$lines.Add("Corpus manifest SHA-256: $manifestSha256")
$lines.Add("Inputs: [Lib1 latest](lib1_latest.csv), [Lib2 latest](lib2_latest.csv), [paired raw report]($pairedReportLink).")
$lines.Add("")
$lines.Add("## Neutral summary")
$lines.Add("")
$lines.Add("- Matched native YAML cases: $($assessmentRows.Count); each row compares the same workload, size, and operation.")
if ($isDry) {
    $lines.Add("- Timing: **Dry is a smoke screen only. No time winner is declared.** Use a multi-iteration job before deciding performance improved or regressed.")
}
else {
    $lines.Add("- Timing by non-overlapping BenchmarkDotNet error intervals: Lib1 faster in $clearLib1TimeWins cases; Lib2 faster in $clearLib2TimeWins; overlapping/inconclusive in $overlappingTimeIntervals.")
}
$lines.Add("- Allocation: Lib1 lower in $lib1AllocationWins cases; Lib2 lower in $lib2AllocationWins; equal in $equalAllocations. Allocation is reported per operation; no weighted overall score is used.")
$lines.Add("- YamlDotNet control maximum cross-project drift: $(Format-Number $maxControlDrift '0.00')%. Cases exceeding 15%: $($largeControlDrift.Count). Control drift is a diagnostic for run-condition noise, not an adjustment to native results.")
if ($maxControlDrift -gt 15) {
    $lines.Add("- **Control drift is high.** Avoid drawing timing conclusions from this paired run; use an idle machine and a longer BenchmarkDotNet job.")
}
$lines.Add("- A positive Lib2 delta means Lib2 took more time/allocated more memory than Lib1; a negative delta means less.")
$lines.Add("")
$lines.Add("## Progress since each library's previous comparable run")
$lines.Add("")
$lines.Add("This section compares each library with its own newest archived run using the same corpus, BenchmarkDotNet settings, and exact case set. Positive deltas mean more time or allocation in the current run.")
if ($null -eq $lib1Previous) {
    $lines.Add("- Lib1: no previous comparable archived run yet.")
}
else {
    $lines.Add("- Lib1 previous run: $($lib1Previous.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')) UTC.")
}
if ($null -eq $lib2Previous) {
    $lines.Add("- Lib2: no previous comparable archived run yet.")
}
else {
    $lines.Add("- Lib2 previous run: $($lib2Previous.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')) UTC.")
}
if ($progressRows.Count -gt 0) {
    if ($isDry) {
        $lines.Add("- Timing: **Dry is a smoke screen only; no run-over-run time improvement or regression is declared.**")
    }
    else {
        $improved = @($progressRows | Where-Object { $_.TimeAssessment -eq "Improved; intervals do not overlap" }).Count
        $regressed = @($progressRows | Where-Object { $_.TimeAssessment -eq "Regressed; intervals do not overlap" }).Count
        $unclear = $progressRows.Count - $improved - $regressed
        $lines.Add("- Timing by non-overlapping error intervals: improved in $improved cases; regressed in $regressed; no clear change in $unclear.")
    }
    if ($isDry) {
        $lines.Add("- Allocation: per-case run-to-run deltas are raw Dry observations only; no allocation progress verdict is declared.")
    }
    else {
        $fewerBytes = @($progressRows | Where-Object { $_.AllocationAssessment -eq "Fewer bytes" }).Count
        $moreBytes = @($progressRows | Where-Object { $_.AllocationAssessment -eq "More bytes" }).Count
        $sameBytes = $progressRows.Count - $fewerBytes - $moreBytes
        $lines.Add("- Allocation: fewer bytes in $fewerBytes cases; more in $moreBytes; unchanged in $sameBytes.")
    }
}
$lines.Add("")
$orderedAssessmentRows = @(
    $assessmentRows |
        Sort-Object Scenario, @{ Expression = { $sizeOrder[$_.Size] } }, Operation
)
$lines.Add("## Native YAML timing")
$lines.Add("")
$lines.Add("Times are per operation; positive Lib2 deltas mean Lib2 took longer.")
$lines.Add("")
$lines.Add("| Task | Lib1 time (us/op) | Lib2 time (us/op) | Lib2 vs Lib1 | Interpretation |")
$lines.Add("|---|---:|---:|---:|---|")
foreach ($row in $orderedAssessmentRows) {
    $scale = "$($row.Size) ($($row.Items))"
    $task = "$($row.Operation) - $($row.Scenario) - $scale"
    $lines.Add("| $task | $(Format-Number $row.Lib1MeanUs) | $(Format-Number $row.Lib2MeanUs) | $(Format-Number $row.TimeDeltaPercent '0.00')% | $($row.TimeAssessment) |")
}
$lines.Add("")
$lines.Add("## Native YAML allocation")
$lines.Add("")
$lines.Add("Allocations are per operation; positive Lib2 deltas mean Lib2 allocated more.")
$lines.Add("")
$lines.Add("| Task | Lib1 alloc (KB/op) | Lib2 alloc (KB/op) | Lib2 vs Lib1 | Lower observed allocation |")
$lines.Add("|---|---:|---:|---:|---|")
foreach ($row in $orderedAssessmentRows) {
    $scale = "$($row.Size) ($($row.Items))"
    $task = "$($row.Operation) - $($row.Scenario) - $scale"
    $lines.Add("| $task | $(Format-Number ($row.Lib1Bytes / 1KB)) | $(Format-Number ($row.Lib2Bytes / 1KB)) | $(Format-Number $row.AllocationDeltaPercent '0.00')% | $($row.AllocationAssessment) |")
}
$lines.Add("")
$lines.Add("YamlDotNet controls and per-project native-vs-control deltas are in the paired CSV. The assessment does not change or average measured values.")
$lines.Add("")
$lines.Add("## Run-over-run progress")
$lines.Add("")
if ($progressRows.Count -eq 0) {
    $lines.Add("No matching prior run is available yet. After each project has run with history enabled, rerun this assessment to compare the new results with its archived baseline.")
}
else {
    $orderedProgressRows = @(
        $progressRows |
            Sort-Object Project, Scenario, @{ Expression = { $sizeOrder[$_.Size] } }, Operation
    )
    $lines.Add("### Timing change")
    $lines.Add("")
    $lines.Add("| Project | Task | Previous (us/op) | Current (us/op) | Change | Interpretation |")
    $lines.Add("|---|---|---:|---:|---:|---|")
    foreach ($row in $orderedProgressRows) {
        $scale = "$($row.Size) ($($row.Items))"
        $task = "$($row.Operation) - $($row.Scenario) - $scale"
        $lines.Add("| $($row.Project) | $task | $(Format-Number $row.PreviousMeanUs) | $(Format-Number $row.CurrentMeanUs) | $(Format-Number $row.TimeDeltaPercent '0.00')% | $($row.TimeAssessment) |")
    }
    $lines.Add("")
    $lines.Add("### Allocation change")
    $lines.Add("")
    $lines.Add("| Project | Task | Previous (KB/op) | Current (KB/op) | Change | Interpretation |")
    $lines.Add("|---|---|---:|---:|---:|---|")
    foreach ($row in $orderedProgressRows) {
        $scale = "$($row.Size) ($($row.Items))"
        $task = "$($row.Operation) - $($row.Scenario) - $scale"
        $lines.Add("| $($row.Project) | $task | $(Format-Number ($row.PreviousBytes / 1KB)) | $(Format-Number ($row.CurrentBytes / 1KB)) | $(Format-Number $row.AllocationDeltaPercent '0.00')% | $($row.AllocationAssessment) |")
    }
}

[System.IO.File]::WriteAllText(
    $assessmentPath,
    ($lines -join [Environment]::NewLine),
    [System.Text.UTF8Encoding]::new($false))

Write-Host ""
Write-Host "Neutral latest-result assessment: $assessmentPath"
Write-Host "Job: $job; matched native cases: $($assessmentRows.Count); corpus SHA-256: $manifestSha256"
if ($null -ne $lib1Previous) {
    Write-Host "Lib1 progress baseline: $($lib1Previous.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')) UTC."
}
if ($null -ne $lib2Previous) {
    Write-Host "Lib2 progress baseline: $($lib2Previous.GeneratedUtc.ToString('yyyy-MM-dd HH:mm:ss')) UTC."
}
if ($isDry) {
    Write-Host "Progress conclusion: Dry smoke test only; no timing or allocation progress verdict declared."
}
else {
    Write-Host "Time intervals: Lib1 faster $clearLib1TimeWins; Lib2 faster $clearLib2TimeWins; overlapping/inconclusive $overlappingTimeIntervals."
}
Write-Host "Allocation counts: Lib1 lower $lib1AllocationWins; Lib2 lower $lib2AllocationWins; equal $equalAllocations."
Write-Host "YamlDotNet control maximum cross-project drift: $(Format-Number $maxControlDrift '0.00')%; >15% cases: $($largeControlDrift.Count)."
if ($maxControlDrift -gt 15) {
    Write-Host "Warning: high YamlDotNet control drift; do not draw timing conclusions from this run."
}
