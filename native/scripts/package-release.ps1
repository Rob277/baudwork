param(
    [string]$Version = "",
    [string]$CertificatePath = "",
    [string]$CertificatePassword = "",
    [string]$CertificateThumbprint = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com",
    [switch]$SkipTests
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root "src/Baudwork.App/Baudwork.App.csproj"
$artifacts = Join-Path $root "artifacts"
$stage = Join-Path $artifacts "stage"
. (Join-Path $PSScriptRoot "packaging-common.ps1")

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = Get-BaudworkVersion $project
}
if ($Version -notmatch '^[0-9A-Za-z][0-9A-Za-z.-]*$') {
    throw "Version '$Version' contains characters that are not safe in a file name."
}

if (-not $SkipTests) {
    Write-Host "Running Release tests..."
    & dotnet test (Join-Path $root "Baudwork.sln") -c Release
    if ($LASTEXITCODE -ne 0) { throw "Release tests failed." }
}

if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item (Join-Path $stage "Baudwork") -ItemType Directory -Force | Out-Null

Write-Host "Publishing Baudwork $Version for win-x64..."
& dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=None `
    -p:DebugSymbols=false `
    -o (Join-Path $stage "Baudwork")
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed." }

if (-not [string]::IsNullOrWhiteSpace($CertificatePath) -or
    -not [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
    $signArgs = @{
        Path = @((Join-Path $stage "Baudwork/Baudwork.exe"))
        CertificatePath = $CertificatePath
        CertificatePassword = $CertificatePassword
        CertificateThumbprint = $CertificateThumbprint
        TimestampUrl = $TimestampUrl
    }
    & (Join-Path $PSScriptRoot "sign-release.ps1") @signArgs
}

Copy-Item (Join-Path $root "README.md") (Join-Path $stage "Baudwork/README.md")
Copy-Item (Join-Path $root "THIRD-PARTY-NOTICES.txt") (Join-Path $stage "Baudwork/THIRD-PARTY-NOTICES.txt")
$license = Join-Path (Split-Path -Parent $root) "LICENSE"
if (-not (Test-Path $license)) { $license = Join-Path $root "LICENSE" }
if (-not (Test-Path $license)) {
    throw "Project LICENSE was not found. Add it before building a release."
}
Copy-Item $license (Join-Path $stage "Baudwork/LICENSE")

$zip = Join-Path $artifacts "Baudwork-$Version-win-x64.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}

# Compress-Archive on Windows PowerShell writes backslash entry names. Build
# the archive directly so the ZIP is portable across Windows and Unix tools.
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$source = Join-Path $stage "Baudwork"
$zipStream = [System.IO.File]::Open($zip, [System.IO.FileMode]::Create)
$archive = New-Object -TypeName System.IO.Compression.ZipArchive `
    -ArgumentList $zipStream, ([System.IO.Compression.ZipArchiveMode]::Create)
try {
    Get-ChildItem $source -Recurse -File | ForEach-Object {
        $relative = $_.FullName.Substring($source.Length).TrimStart(
            [System.IO.Path]::DirectorySeparatorChar,
            [System.IO.Path]::AltDirectorySeparatorChar).Replace('\', '/')
        $entry = "Baudwork/$relative"
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $archive, $_.FullName, $entry,
            [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
}
finally {
    $archive.Dispose()
    $zipStream.Dispose()
}

$hash = Get-FileHash $zip -Algorithm SHA256
$checksum = Join-Path $artifacts "SHA256SUMS.txt"
[System.IO.File]::WriteAllText(
    $checksum,
    "$($hash.Hash.ToLowerInvariant())  $(Split-Path -Leaf $zip)`n",
    [System.Text.Encoding]::ASCII)

Remove-Item $stage -Recurse -Force

Write-Host ""
Write-Host "Release:  $zip"
Write-Host "Checksum: $checksum"
Get-Content $checksum
