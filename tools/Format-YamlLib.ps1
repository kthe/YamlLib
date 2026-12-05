[CmdletBinding()]
param([switch]$Fix)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
[xml]$solution = Get-Content -LiteralPath (Join-Path $root "YamlLib.slnx")

Push-Location -LiteralPath $root
try {
    if ($Fix) {
        & dotnet build "YamlLib.slnx" -c Release --no-restore -m:1 -v quiet
        if ($LASTEXITCODE -ne 0) {
            throw "Cannot apply formatting fixes to a solution that does not build."
        }
    }
    # dotnet format loads Debug workspaces, including the generator analyzer.
    $generator = Join-Path $root "src\YamlLib.SourceGeneration\YamlLib.SourceGeneration.csproj"
    & dotnet build $generator -c Debug --no-restore
    if ($LASTEXITCODE -ne 0) {
        throw "Cannot format without the Debug source generator."
    }

    foreach ($entry in $solution.SelectNodes("//Project")) {
        $project = $entry.GetAttribute("Path")
        $properties = & dotnet msbuild $project -nologo "-getProperty:TargetFramework,TargetFrameworks"
        if ($LASTEXITCODE -ne 0) {
            throw "Cannot discover target frameworks for $project."
        }
        $properties = ($properties -join "`n" | ConvertFrom-Json).Properties
        $frameworks = $properties.TargetFrameworks
        if (-not $frameworks) {
            $frameworks = $properties.TargetFramework
        }
        if (-not $frameworks) {
            throw "No target framework declared for $project."
        }
        $directory = Split-Path -Parent (Join-Path $root $project)
        $files = @(Get-ChildItem -LiteralPath $directory -Filter "*.cs" -Recurse -File |
            Where-Object { $_.FullName -notmatch "[\\/](bin|obj)[\\/]" } |
            ForEach-Object { $_.FullName.Substring($root.Length + 1) })
        if (-not $files) {
            throw "No maintained C# files found for $project."
        }
        foreach ($framework in $frameworks.Split(";")) {
            $arguments = @("format", $project, "--framework", $framework, "--no-restore", "--severity", "info", "--include") + $files
            if (-not $Fix) {
                $arguments += "--verify-no-changes"
            }
            Write-Host "> dotnet $($arguments -join ' ')"
            & dotnet @arguments
            if ($LASTEXITCODE -ne 0) {
                throw "Formatting failed for $project ($framework)."
            }
        }
    }
}
finally {
    Pop-Location
}
