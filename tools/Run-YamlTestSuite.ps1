[CmdletBinding()]
param(
    [string]$SuiteDirectory,
    [string]$ResultPath
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$suiteCommit = "6e6c296ae9c9d2d5c4134b4b64d01b29ac19ff6f"
if ([string]::IsNullOrWhiteSpace($SuiteDirectory)) {
    $SuiteDirectory = Join-Path $root "artifacts\yaml-test-suite"
}
if ([string]::IsNullOrWhiteSpace($ResultPath)) {
    $ResultPath = Join-Path $root "artifacts\yaml-test-suite-results.local.json"
}

if (-not (Test-Path (Join-Path $SuiteDirectory ".git"))) {
    git clone --depth 1 --branch data-2022-01-17 https://github.com/yaml/yaml-test-suite.git $SuiteDirectory
    if ($LASTEXITCODE -ne 0) {
        throw "Could not clone yaml-test-suite."
    }
}

$actualCommit = (git -C $SuiteDirectory rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0 -or $actualCommit -ne $suiteCommit) {
    throw "Expected yaml-test-suite commit $suiteCommit, found $actualCommit. Remove '$SuiteDirectory' and rerun."
}

& dotnet run -c Release --project (Join-Path $root "tools\YamlTestSuiteRunner") -- $SuiteDirectory $ResultPath
if ($LASTEXITCODE -ne 0) {
    throw "YAML Test Suite reported failures. See '$ResultPath'."
}

Write-Host "YAML Test Suite results: $ResultPath"
