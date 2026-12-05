[CmdletBinding()]
param(
    [string]$Solution = (Join-Path (Join-Path $PSScriptRoot "..") "YamlLib.slnx")
)

$ErrorActionPreference = "Stop"
$solutionPath = (Resolve-Path $Solution).Path

dotnet restore $solutionPath /p:NuGetAuditMode=all
if ($LASTEXITCODE -ne 0) {
    throw "NuGet restore audit failed."
}

$output = & dotnet list $solutionPath package --vulnerable --include-transitive 2>&1
$output | ForEach-Object { Write-Host $_ }
if ($LASTEXITCODE -ne 0) {
    throw "NuGet vulnerability listing failed."
}

if (($output -join [Environment]::NewLine) -match '(?m)has the following vulnerable packages') {
    throw "One or more known vulnerable NuGet packages were found."
}

$repositoryRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$sourceRoot = Join-Path $repositoryRoot "src"
$productionProjects = @(
    (Join-Path (Join-Path $sourceRoot "YamlLib") "YamlLib.csproj")
)
foreach ($project in $productionProjects) {
    $projectPath = (Resolve-Path $project).Path
    $packages = & dotnet list $projectPath package --include-transitive 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Could not list the production dependency graph for $projectPath."
    }

    if (($packages -join [Environment]::NewLine) -match '(?m)>\s*YamlDotNet\s+') {
        throw "YamlDotNet is benchmark-only and must not enter a shipped package graph."
    }
}
