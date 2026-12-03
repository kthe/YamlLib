[CmdletBinding()]
param(
    [string]$Root = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
)

$ErrorActionPreference = "Stop"
$repositoryRoot = (Resolve-Path $Root).Path
$relativePaths = @(git -C $repositoryRoot ls-files --cached --others --exclude-standard -- "*.md")
if ($LASTEXITCODE -ne 0)
{
    throw "Could not enumerate Markdown files."
}

$errors = @()
foreach ($relativePath in $relativePaths)
{
    $file = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $file -PathType Leaf))
    {
        continue
    }

    $text = Get-Content -LiteralPath $file -Raw
    $fenceCount = ([regex]::Matches($text, '(?m)^```')).Count
    if (($fenceCount % 2) -ne 0)
    {
        $errors += "${file}: unbalanced fenced code blocks ($fenceCount)"
    }

    $lineNumber = 0
    foreach ($line in (Get-Content -LiteralPath $file))
    {
        $lineNumber++
        if ($line -match '\s+$')
        {
            $errors += "${file}:${lineNumber}: trailing whitespace"
        }
    }

    foreach ($match in [regex]::Matches($text, '!?\[[^\]]*\]\(([^)]+)\)'))
    {
        $target = $match.Groups[1].Value.Split('#', 2)[0].Trim('<>')
        if ([string]::IsNullOrWhiteSpace($target) -or $target -match '^(https?:|mailto:|#)')
        {
            continue
        }

        $decoded = [Uri]::UnescapeDataString($target)
        $resolved = [IO.Path]::GetFullPath((Join-Path (Split-Path $file) $decoded))
        if (-not (Test-Path -LiteralPath $resolved))
        {
            $errors += "${file}: missing local link '$target'"
        }
    }
}

if ($errors.Count -ne 0)
{
    $errors | ForEach-Object { Write-Error $_ }
    exit 1
}

Write-Host "Validated $($relativePaths.Count) Markdown files: code fences, whitespace, and local links are clean."
