param(
    [string]$Version = "1.0.0",
    [string]$Output = ""
)

$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $PSScriptRoot

if ([string]::IsNullOrWhiteSpace($Output)) {
    $Output = Join-Path $root "artifacts/packages"
}

New-Item -ItemType Directory -Force -Path $Output | Out-Null

$projects = @(
    "Core/PlugBotSharp.Api/PlugBotSharp.Api.csproj",
    "build/MetaGen/MetaGen.csproj"
)

foreach ($project in $projects) {
    $path = Join-Path $root $project

    Write-Host "pack $project $Version"
    dotnet pack $path -c Release -o $Output -p:Version=$Version --nologo

    if ($LASTEXITCODE -ne 0) {
        throw "pack failed: $project"
    }
}

Write-Host ""
Get-ChildItem -LiteralPath $Output -Filter "PlugBotSharp.*.nupkg" |
    Sort-Object Name |
    Select-Object Name, Length, LastWriteTime |
    Format-Table -AutoSize
