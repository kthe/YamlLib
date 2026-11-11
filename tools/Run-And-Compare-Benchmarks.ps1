[CmdletBinding()]
param(
    [switch]$CompareExistingResults,
    [switch]$Quick,
    [switch]$ShortRun,
    [switch]$Quiet,
    [switch]$ShowTable
)

$ErrorActionPreference = "Stop"
if (($CompareExistingResults -and ($Quick -or $ShortRun)) -or ($Quick -and $ShortRun)) {
    throw "Choose only one of -CompareExistingResults, -Quick, or -ShortRun."
}

$timer = [Diagnostics.Stopwatch]::StartNew()
$yamlLib1Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$yamlLib2Root = (Resolve-Path (Join-Path $yamlLib1Root "..\yaml_lib2")).Path
$roots = @($yamlLib1Root, $yamlLib2Root)
$labels = @("YamlLib1", "YamlLib2")
$dataDirectory = "C:\temp77\perf"
$manifestPath = Join-Path $dataDirectory "manifest.tsv"
$benchmarkJob = if ($ShortRun) { "ShortRun" } else { "Dry" }
$expectedCaseCount = if ($CompareExistingResults) { 0 } elseif ($Quick) { 4 } else { 60 }
$expectedIterationCount = if ($ShortRun) { 3 } else { 1 }
$timestamp = Get-Date -Format "yyyyMMdd-HHmmss"
$logDirectory = Join-Path $env:TEMP "YamlLib-BenchmarkRuns\$timestamp"
$previousDataDirectory = $env:YAMLLIB_BENCHMARK_DATA
New-Item -ItemType Directory -Path $logDirectory -Force | Out-Null
$env:YAMLLIB_BENCHMARK_DATA = $dataDirectory

function Get-ProjectSettings([string]$root) {
    $projectPath = Join-Path $root "benchmarks\YamlLib.Benchmarks\YamlLib.Benchmarks.csproj"
    [xml]$project = Get-Content -LiteralPath $projectPath -Raw
    $targetFramework = $project.SelectSingleNode("//TargetFramework")
    $yamlDotNet = $project.SelectSingleNode("//PackageReference[@Include='YamlDotNet']")
    $benchmarkDotNet = $project.SelectSingleNode("//PackageReference[@Include='BenchmarkDotNet']")
    if ($null -eq $targetFramework -or $null -eq $yamlDotNet -or $null -eq $benchmarkDotNet) {
        throw "Could not verify target framework and shared benchmark dependencies in $projectPath"
    }

    [pscustomobject]@{
        ProjectPath = $projectPath
        TargetFramework = $targetFramework.InnerText
        YamlDotNetVersion = $yamlDotNet.GetAttribute("Version")
        BenchmarkDotNetVersion = $benchmarkDotNet.GetAttribute("Version")
    }
}

function Get-FieldValue($row, [string]$name) {
    $property = $row.PSObject.Properties[$name]
    if ($null -eq $property -or $null -eq $property.Value) {
        return ""
    }
    return [string]$property.Value
}

function Convert-MeanToMicroseconds([string]$mean, [string]$context) {
    $match = [regex]::Match($mean, '^\s*([0-9][0-9,]*(?:\.[0-9]+)?)\s*(ns|[u\u00B5\u03BC]s|ms|s)\s*$')
    if (-not $match.Success) {
        throw "Could not parse BenchmarkDotNet mean '$mean' ($context)."
    }

    $value = [double]::Parse(
        $match.Groups[1].Value.Replace(",", ""),
        [Globalization.CultureInfo]::InvariantCulture)
    switch -Regex ($match.Groups[2].Value) {
        "^ns$" { return $value / 1000 }
        "^[u\u00B5\u03BC]s$" { return $value }
        "^ms$" { return $value * 1000 }
        "^s$" { return $value * 1000000 }
    }
    throw "Unsupported BenchmarkDotNet time unit in '$mean' ($context)."
}

function Format-AsciiTableRow([object[]]$values, [int[]]$widths) {
    $cells = [System.Collections.Generic.List[string]]::new()
    for ($index = 0; $index -lt $widths.Length; $index++) {
        $value = if ($null -eq $values[$index]) { "" } else { [string]$values[$index] }
        if ($value.Length -gt $widths[$index]) {
            $value = $value.Substring(0, $widths[$index] - 1) + "~"
        }
        $cells.Add(" " + $value.PadRight($widths[$index]) + " ")
    }
    return "|" + ($cells -join "|") + "|"
}

function Get-CorpusIndex([string]$manifest) {
    $sizes = @{}
    $lines = $manifest -split "\r?\n"
    if ($lines.Count -lt 3 -or
        $lines[0] -ne "# Shared YAML benchmark corpus v1" -or
        $lines[1] -ne "Scenario`tSize`tItems`tFile`tBytes`tSHA256") {
        throw "The shared YAML corpus manifest has an unexpected header."
    }

    foreach ($line in $lines | Select-Object -Skip 2) {
        if ([string]::IsNullOrWhiteSpace($line)) {
            continue
        }
        $fields = $line -split "`t"
        if ($fields.Count -ne 6) {
            throw "Invalid shared YAML corpus manifest row: $line"
        }
        $items = 0
        $bytes = 0
        if (-not [int]::TryParse($fields[2], [ref]$items) -or
            -not [int]::TryParse($fields[4], [ref]$bytes)) {
            throw "Invalid item count or byte count in shared YAML corpus manifest row: $line"
        }
        $key = "$($fields[0])|$($fields[1])"
        if ($sizes.ContainsKey($key)) {
            throw "Duplicate shared YAML fixture entry: $key"
        }
        $sizes[$key] = [pscustomobject]@{
            Items = $items
            File = $fields[3]
            Bytes = $bytes
            Sha256 = $fields[5]
        }
    }

    if ($sizes.Count -ne 15) {
        throw "Expected 15 shared YAML fixture entries; found $($sizes.Count)."
    }
    return $sizes
}

function Get-LatestReportInfo(
    [string]$label,
    [string]$reportPath,
    [string]$metadataPath,
    [string]$manifestSha256
) {
    if (-not (Test-Path -LiteralPath $reportPath) -or -not (Test-Path -LiteralPath $metadataPath)) {
        throw "Missing $label latest report or metadata. Run that project's BenchmarkDotNet command once first."
    }

    $metadata = Get-Content -LiteralPath $metadataPath -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($metadata.Project -cne $label) {
        throw "$label latest report metadata identifies '$($metadata.Project)' instead."
    }
    if ($metadata.ManifestSha256 -cne $manifestSha256) {
        throw "$label latest report was produced from a different shared YAML corpus. Rerun the project."
    }

    $actualReportSha256 = (Get-FileHash -LiteralPath $reportPath -Algorithm SHA256).Hash
    if ($metadata.ReportSha256 -cne $actualReportSha256) {
        throw "$label latest report does not match its metadata; it may still be updating. Retry after the benchmark finishes."
    }

    $rows = @(Import-Csv -LiteralPath $reportPath -Encoding UTF8)
    if ($rows.Count -eq 0) {
        throw "$label latest report has no benchmark rows: $reportPath"
    }

    $configurationFields = @(
        "Job", "Toolchain", "Runtime", "RunStrategy", "InvocationCount",
        "IterationCount", "LaunchCount", "WarmupCount", "IterationTime", "UnrollFactor"
    )
    $configuration = [ordered]@{}
    foreach ($field in $configurationFields) {
        $values = @($rows | Select-Object -ExpandProperty $field -Unique)
        if ($values.Count -ne 1) {
            throw "$label latest report contains mixed BenchmarkDotNet values for $field."
        }
        $configuration[$field] = [string]$values[0]
    }

    $iterationCount = 0
    if (-not [int]::TryParse($configuration["IterationCount"], [ref]$iterationCount)) {
        throw "$label latest report has an invalid iteration count '$($configuration["IterationCount"])'."
    }

    return [pscustomobject]@{
        Job = $configuration["Job"]
        IterationCount = $iterationCount
        Configuration = $configuration
    }
}

function Get-BenchmarkRows(
    [string]$label,
    [string]$reportPath,
    [string]$job,
    [int]$expectedCount,
    [int]$iterationCount,
    [DateTime]$notBeforeUtc,
    [hashtable]$corpusIndex
) {
    if (-not (Test-Path -LiteralPath $reportPath)) {
        throw "Missing $label YAML benchmark report: $reportPath"
    }
    if ((Get-Item -LiteralPath $reportPath).LastWriteTimeUtc -lt $notBeforeUtc) {
        throw "$label YAML benchmark report is stale: $reportPath"
    }

    $items = [System.Collections.Generic.List[object]]::new()
    foreach ($row in (Import-Csv -LiteralPath $reportPath -Encoding UTF8)) {
        if ($row.Job -ne $job -or $row.IterationCount -ne [string]$iterationCount) {
            throw "Expected $job with $iterationCount measured iteration(s) in $reportPath."
        }

        $scenario = Get-FieldValue $row "Scenario"
        $size = Get-FieldValue $row "Size"
        $fixtureKey = "$scenario|$size"
        if (-not $corpusIndex.ContainsKey($fixtureKey)) {
            throw "No shared YAML fixture size is recorded for $scenario/$size."
        }

        $method = $row.Method -replace "YamlLib[12]$", "YamlLib"
        $category = Get-FieldValue $row "Categories"
        $key = @("YamlDocumentBenchmarks", $method, $category, $scenario, $size) -join "`t"
        $fixture = $corpusIndex[$fixtureKey]
        $items.Add([pscustomobject]@{
            Key = $key
            Report = "YamlDocumentBenchmarks"
            Method = $method
            Type = "YAML"
            Category = $category
            Scenario = $scenario
            Size = $size
            Items = $fixture.Items
            RawFileSizeBytes = $fixture.Bytes
            File = $fixture.File
            MeanUs = Convert-MeanToMicroseconds $row.Mean "$label/$scenario/$size/$($row.Method)"
            Error = Get-FieldValue $row "Error"
            StdDev = Get-FieldValue $row "StdDev"
            Gen0 = Get-FieldValue $row "Gen0"
            Gen1 = Get-FieldValue $row "Gen1"
            Gen2 = Get-FieldValue $row "Gen2"
            Allocated = Get-FieldValue $row "Allocated"
            Runtime = Get-FieldValue $row "Runtime"
        })
    }

    if ($items.Count -eq 0) {
        throw "$label produced no YAML benchmark rows in $reportPath."
    }
    if ($expectedCount -gt 0 -and $items.Count -ne $expectedCount) {
        throw "$label produced $($items.Count) YAML benchmark rows; expected $expectedCount."
    }
    return $items.ToArray()
}

try {
    if (-not (Test-Path -LiteralPath $manifestPath)) {
        throw "Shared YAML corpus not found at $manifestPath. Run .\tools\Generate-Shared-YamlCorpus.ps1 first."
    }
    $corpusManifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8
    $corpusIndex = Get-CorpusIndex $corpusManifest

    $settings = @(
        Get-ProjectSettings $yamlLib1Root
        Get-ProjectSettings $yamlLib2Root
    )
    foreach ($property in @("TargetFramework", "YamlDotNetVersion", "BenchmarkDotNetVersion")) {
        if ($settings[0].$property -cne $settings[1].$property) {
            throw "The projects use different $property values: $($settings[0].$property) vs $($settings[1].$property)."
        }
    }

    if ($Quick) {
        & (Join-Path $PSScriptRoot "Verify-BenchmarkParity.ps1") -SourceOnly *> (Join-Path $logDirectory "parity.log")
    }
    else {
        & (Join-Path $PSScriptRoot "Verify-BenchmarkParity.ps1") *> (Join-Path $logDirectory "parity.log")
    }
    if (-not $?) {
        Get-Content -LiteralPath (Join-Path $logDirectory "parity.log") -Tail 60 | Write-Host
        throw "Shared source and corpus verification failed."
    }

    $runStartedUtc = if ($CompareExistingResults) { [DateTime]::MinValue } else { [DateTime]::UtcNow }
    $runDirectories = @($null, $null)
    if ($CompareExistingResults) {
        Write-Host "Comparing the latest independently produced YAML reports."
    }
    else {
        foreach ($index in 0..1) {
            $root = $roots[$index]
            $artifactsRoot = Join-Path $root "BenchmarkDotNet.Artifacts"
            if ($Quick) {
                $runDirectories[$index] = Join-Path (Join-Path $yamlLib1Root "BenchmarkDotNet.Artifacts\comparisons") "Quick-$timestamp\$($labels[$index])"
                New-Item -ItemType Directory -Path $runDirectories[$index] -Force | Out-Null
                $artifactsRoot = $runDirectories[$index]
            }

            $runLog = Join-Path $logDirectory "$($labels[$index])-benchmark.log"
            Push-Location -LiteralPath $root
            try {
                if ($Quick) {
                    & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*ISA95-B2MML*Large*' --job dry -i --artifacts $artifactsRoot *> $runLog
                }
                elseif ($ShortRun) {
                    & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job short *> $runLog
                }
                else {
                    & dotnet run -c Release --project benchmarks\YamlLib.Benchmarks -- --filter '*' --job dry -i *> $runLog
                }
                if ($LASTEXITCODE -ne 0) {
                    Get-Content -LiteralPath $runLog -Tail 80 | Write-Host
                    throw "$($labels[$index]) BenchmarkDotNet run failed with exit code $LASTEXITCODE."
                }
            }
            finally {
                Pop-Location
            }
        }
    }

    $reportPaths = @()
    foreach ($index in 0..1) {
        if ($Quick) {
            $reportPaths += Join-Path (Join-Path $runDirectories[$index] "results") "YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv"
        }
        elseif ($CompareExistingResults) {
            $latestFileName = if ($index -eq 0) { "lib1_latest.csv" } else { "lib2_latest.csv" }
            $reportPaths += Join-Path (Join-Path $dataDirectory "results") $latestFileName
        }
        else {
            $reportPaths += Join-Path (Join-Path $roots[$index] "BenchmarkDotNet.Artifacts\results") "YamlLib.Benchmarks.YamlDocumentBenchmarks-report.csv"
        }
    }

    if ($CompareExistingResults) {
        $manifestSha256 = (Get-FileHash -LiteralPath $manifestPath -Algorithm SHA256).Hash
        $metadataDirectory = Join-Path $dataDirectory "results"
        $latestInfo = @(
            Get-LatestReportInfo "YamlLib1" $reportPaths[0] (Join-Path $metadataDirectory "lib1_latest.metadata.json") $manifestSha256
            Get-LatestReportInfo "YamlLib2" $reportPaths[1] (Join-Path $metadataDirectory "lib2_latest.metadata.json") $manifestSha256
        )
        foreach ($field in $latestInfo[0].Configuration.Keys) {
            if ($latestInfo[0].Configuration[$field] -cne $latestInfo[1].Configuration[$field]) {
                throw "The latest projects use different BenchmarkDotNet $field settings: YamlLib1='$($latestInfo[0].Configuration[$field])', YamlLib2='$($latestInfo[1].Configuration[$field])'."
            }
        }
        $benchmarkJob = $latestInfo[0].Job
        $expectedIterationCount = $latestInfo[0].IterationCount
    }

    $yamlLib1Rows = @(Get-BenchmarkRows "YamlLib1" $reportPaths[0] $benchmarkJob $expectedCaseCount $expectedIterationCount $runStartedUtc $corpusIndex)
    $yamlLib2Rows = @(Get-BenchmarkRows "YamlLib2" $reportPaths[1] $benchmarkJob $expectedCaseCount $expectedIterationCount $runStartedUtc $corpusIndex)
    if ($yamlLib1Rows.Count -ne $yamlLib2Rows.Count) {
        throw "Latest benchmark reports have different row counts: YamlLib1=$($yamlLib1Rows.Count), YamlLib2=$($yamlLib2Rows.Count)."
    }
    $yamlLib2ByKey = @{}
    foreach ($row in $yamlLib2Rows) {
        if ($yamlLib2ByKey.ContainsKey($row.Key)) {
            throw "Duplicate YamlLib2 YAML benchmark case: $($row.Key)"
        }
        $yamlLib2ByKey[$row.Key] = $row
    }

    $comparison = [System.Collections.Generic.List[object]]::new()
    $matchedPairs = [System.Collections.Generic.List[object]]::new()
    foreach ($left in $yamlLib1Rows) {
        if (-not $yamlLib2ByKey.ContainsKey($left.Key)) {
            throw "No matching YamlLib2 YAML benchmark case for: $($left.Key)"
        }
        $right = $yamlLib2ByKey[$left.Key]
        if ($left.Runtime -cne $right.Runtime) {
            throw "Runtime mismatch for $($left.Key): $($left.Runtime) vs $($right.Runtime)."
        }
        $delta = if ($left.MeanUs -eq 0) {
            [double]::NaN
        }
        else {
            [Math]::Round((($right.MeanUs / $left.MeanUs) - 1) * 100, 2)
        }

        $comparison.Add([pscustomobject]@{
            Method = $left.Method
            Type = "YAML"
            Category = $left.Category
            Scenario = $left.Scenario
            Size = $left.Size
            Items = $left.Items
            File = $left.File
            RawYamlBytes = $left.RawFileSizeBytes
            YamlLib1_MeanUs = [Math]::Round($left.MeanUs, 3)
            YamlLib2_MeanUs = [Math]::Round($right.MeanUs, 3)
            YamlLib2_DeltaPercent = $delta
            YamlLib1_Error = $left.Error
            YamlLib2_Error = $right.Error
            YamlLib1_StdDev = $left.StdDev
            YamlLib2_StdDev = $right.StdDev
            YamlLib1_Allocated = $left.Allocated
            YamlLib2_Allocated = $right.Allocated
        })
        $matchedPairs.Add([pscustomobject]@{ Left = $left; Right = $right; Delta = $delta })
        $yamlLib2ByKey.Remove($left.Key)
    }
    if ($yamlLib2ByKey.Count -ne 0) {
        throw "YamlLib2 contains YAML benchmark cases that do not match YamlLib1."
    }

    $pairedByKey = @{}
    foreach ($pair in $matchedPairs) {
        $pairedByKey[$pair.Left.Key] = $pair
    }
    $detailedRows = [System.Collections.Generic.List[object]]::new()
    foreach ($pair in $matchedPairs) {
        $row = $pair.Left
        $controlMethod = if ($row.Category -eq "Parse") { "ParseYamlDotNet" } else { "WriteYamlDotNet" }
        $controlKey = @("YamlDocumentBenchmarks", $controlMethod, $row.Category, $row.Scenario, $row.Size) -join "`t"
        if (-not $pairedByKey.ContainsKey($controlKey)) {
            throw "No paired YamlDotNet control '$controlMethod' for $($row.Key)."
        }
        $control = $pairedByKey[$controlKey]

        foreach ($projectRow in @(
            [pscustomobject]@{ Project = "YamlLib1"; Order = 1; Result = $pair.Left; Control = $control.Left }
            [pscustomobject]@{ Project = "YamlLib2"; Order = 2; Result = $pair.Right; Control = $control.Right }
        )) {
            $isYamlDotNet = $projectRow.Result.Method -match "YamlDotNet$"
            $deltaToControl = if ($projectRow.Control.MeanUs -eq 0) {
                [double]::NaN
            }
            elseif ($isYamlDotNet) {
                0
            }
            else {
                [Math]::Round((($projectRow.Result.MeanUs / $projectRow.Control.MeanUs) - 1) * 100, 2)
            }
            $detailedRows.Add([pscustomobject]@{
                Project = $projectRow.Project
                Method = $projectRow.Result.Method
                Type = "YAML"
                Category = $projectRow.Result.Category
                Scenario = $projectRow.Result.Scenario
                Size = $projectRow.Result.Size
                Items = $projectRow.Result.Items
                File = $projectRow.Result.File
                RawYamlBytes = $projectRow.Result.RawFileSizeBytes
                MeanUs = [Math]::Round($projectRow.Result.MeanUs, 3)
                ComparedTo = if ($isYamlDotNet) { "Control measurement" } else { "YamlDotNet (same project)" }
                ControlMeanUs = [Math]::Round($projectRow.Control.MeanUs, 3)
                DeltaVsControlPercent = $deltaToControl
                YamlLib2VsYamlLib1Percent = $pair.Delta
                Error = $projectRow.Result.Error
                StdDev = $projectRow.Result.StdDev
                Gen0 = $projectRow.Result.Gen0
                Gen1 = $projectRow.Result.Gen1
                Gen2 = $projectRow.Result.Gen2
                Allocated = $projectRow.Result.Allocated
                _Group = @($row.Scenario, $row.Size, $row.Category) -join "`t"
                _MethodOrder = if ($isYamlDotNet) { 0 } else { 1 }
                _ProjectOrder = $projectRow.Order
            })
        }
    }

    $outputDirectory = Join-Path $yamlLib1Root "BenchmarkDotNet.Artifacts\comparisons"
    New-Item -ItemType Directory -Path $outputDirectory -Force | Out-Null
    $suffix = if ($Quick) { "Quick-Dry" } elseif ($CompareExistingResults) { "Latest-$benchmarkJob" } elseif ($ShortRun) { "ShortRun" } else { "Full-Dry" }
    $detailedPath = Join-Path $outputDirectory "YamlLib1-vs-YamlLib2-YAML-$suffix-$timestamp.csv"
    $pairedPath = Join-Path $outputDirectory "YamlLib1-vs-YamlLib2-YAML-$suffix-Paired-$timestamp.csv"
    $sortedSummary = @($comparison | Sort-Object Scenario, Size, Category, Method)
    $sortedDetailed = @($detailedRows | Sort-Object _Group, _MethodOrder, Method, _ProjectOrder)
    $sortedSummary | Export-Csv -LiteralPath $pairedPath -NoTypeInformation -Encoding UTF8
    $sortedDetailed |
        Select-Object Project, Method, Type, Category, Scenario, Size, Items, File, RawYamlBytes, MeanUs,
            ComparedTo, ControlMeanUs, DeltaVsControlPercent, YamlLib2VsYamlLib1Percent,
            Error, StdDev, Gen0, Gen1, Gen2, Allocated |
        Export-Csv -LiteralPath $detailedPath -NoTypeInformation -Encoding UTF8

    Write-Host ""
    if ($Quick) {
        Write-Host "Matched $($sortedSummary.Count) ISA95-B2MML Large Dry YAML cases ($($sortedDetailed.Count) measurement rows)."
        Write-Host "Screen only: BenchmarkDotNet Dry uses one iteration and cannot rank small gains."
    }
    elseif ($CompareExistingResults) {
        Write-Host "Matched $($sortedSummary.Count) latest $benchmarkJob YAML cases ($($sortedDetailed.Count) measurement rows)."
    }
    elseif ($ShortRun) {
        Write-Host "Matched $($sortedSummary.Count) full-matrix ShortRun YAML cases ($($sortedDetailed.Count) measurement rows)."
    }
    else {
        Write-Host "Matched $($sortedSummary.Count) full-matrix Dry YAML cases ($($sortedDetailed.Count) measurement rows)."
        Write-Host "Dry is a screen only; use -ShortRun for timing conclusions."
    }
    Write-Host "Shared fixture folder: $dataDirectory"
    Write-Host "Detailed results CSV: $detailedPath"
    Write-Host "Paired summary CSV: $pairedPath"
    Write-Host "All measurements come from BenchmarkDotNet. Native YAML rows compare with each project's YamlDotNet result; Lib2/Lib1% is the direct comparison."
    Write-Host "Allocations are per operation; CSV also includes error, standard deviation, and GC details."

    if ($ShowTable -and -not $Quiet) {
        $headers = @("Project", "Method", "Category", "Scenario", "Size", "Items", "YAML bytes", "Mean us", "Compared to", "Control us", "Delta %", "Lib2/Lib1 %", "Allocated")
        $widths = @(10, 17, 8, 14, 8, 5, 10, 10, 27, 13, 9, 12, 12)
        $border = "+" + (($widths | ForEach-Object { "-" * ($_ + 2) }) -join "+") + "+"
        Write-Host $border
        Write-Host (Format-AsciiTableRow $headers $widths)
        Write-Host $border
        for ($index = 0; $index -lt $sortedDetailed.Count; $index++) {
            $row = $sortedDetailed[$index]
            $cells = @(
                $row.Project,
                $row.Method,
                $row.Category,
                $row.Scenario,
                $row.Size,
                $row.Items,
                ([long]$row.RawYamlBytes).ToString("N0", [Globalization.CultureInfo]::InvariantCulture),
                ([double]$row.MeanUs).ToString("0.###", [Globalization.CultureInfo]::InvariantCulture),
                $row.ComparedTo,
                ([double]$row.ControlMeanUs).ToString("0.###", [Globalization.CultureInfo]::InvariantCulture),
                ([double]$row.DeltaVsControlPercent).ToString("0.##", [Globalization.CultureInfo]::InvariantCulture),
                ([double]$row.YamlLib2VsYamlLib1Percent).ToString("0.##", [Globalization.CultureInfo]::InvariantCulture),
                $row.Allocated
            )
            Write-Host (Format-AsciiTableRow $cells $widths)
            if ($index -lt $sortedDetailed.Count - 1 -and $row._Group -ne $sortedDetailed[$index + 1]._Group) {
                Write-Host ""
            }
        }
        Write-Host $border
    }

    if ($benchmarkJob -eq "ShortRun" -and $expectedIterationCount -eq 3) {
        $baselineDrift = @(
            $sortedSummary |
                Where-Object {
                    $_.Method -in @("ParseYamlDotNet", "WriteYamlDotNet") -and
                    $_.Size -eq "Large" -and
                    [Math]::Abs([double]$_.YamlLib2_DeltaPercent) -gt 15
                }
        )
        if ($baselineDrift.Count -gt 0) {
            Write-Warning "YamlDotNet baseline drift exceeds 15% for $($baselineDrift.Count) large YAML cases. Rerun on an idle machine before ranking native YAML results."
        }
        else {
            Write-Host "YamlDotNet control drift is within 15% for all large YAML cases."
        }
    }

    $timer.Stop()
    Write-Host "Total elapsed: $($timer.Elapsed.ToString('mm\:ss\.fff'))"
}
finally {
    $env:YAMLLIB_BENCHMARK_DATA = $previousDataDirectory
    if (Test-Path -LiteralPath $logDirectory) {
        Remove-Item -LiteralPath $logDirectory -Recurse -Force
    }
}
