# Shared helpers for the packaging and signing scripts. Dot-source this file.

function Get-BaudworkVersion([string]$project) {
    [xml]$xml = Get-Content $project
    $version = @($xml.Project.PropertyGroup |
        ForEach-Object { $_.Version } |
        Where-Object { -not [string]::IsNullOrWhiteSpace($_) }) |
        Select-Object -First 1
    if ([string]::IsNullOrWhiteSpace($version)) {
        throw "Could not read <Version> from $project"
    }
    return $version
}

function Find-SdkTool([string]$name) {
    $command = Get-Command $name -ErrorAction SilentlyContinue
    if ($null -ne $command) { return $command.Source }

    $kits = Join-Path ${env:ProgramFiles(x86)} "Windows Kits/10/bin"
    if (-not (Test-Path $kits)) { return $null }

    return Get-ChildItem $kits -Directory |
        Sort-Object Name -Descending |
        ForEach-Object { Join-Path $_.FullName "x64/$name" } |
        Where-Object { Test-Path $_ } |
        Select-Object -First 1
}
