param(
    [string]$Version = "",
    [string]$Publisher = "",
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
$releaseScript = Join-Path $PSScriptRoot "package-release.ps1"
$signScript = Join-Path $PSScriptRoot "sign-release.ps1"
$artifacts = Join-Path $root "artifacts"
$stage = Join-Path $artifacts "msix-stage"
$payload = Join-Path $stage "Baudwork"
. (Join-Path $PSScriptRoot "packaging-common.ps1")

# The manifest publisher must exactly match the signing certificate subject,
# otherwise Windows refuses the package. Read it from the certificate rather
# than keeping a copy in the command line that can drift.
function Get-SigningCertificateSubject([string]$path, [string]$password, [string]$thumbprint) {
    if (-not [string]::IsNullOrWhiteSpace($thumbprint)) {
        $thumb = $thumbprint -replace '\s', ''
        $cert = Get-ChildItem "Cert:\CurrentUser\My\$thumb" -ErrorAction SilentlyContinue
        if ($null -eq $cert) {
            throw "No certificate with thumbprint $thumb was found in Cert:\CurrentUser\My."
        }
        return $cert.Subject
    }

    $cert = New-Object -TypeName System.Security.Cryptography.X509Certificates.X509Certificate2 `
        -ArgumentList @((Resolve-Path $path).Path, $password)
    try {
        return $cert.Subject
    }
    finally {
        $cert.Dispose()
    }
}

$hasCertificate = -not [string]::IsNullOrWhiteSpace($CertificatePath) -or
                  -not [string]::IsNullOrWhiteSpace($CertificateThumbprint)
if ($hasCertificate) {
    if ([string]::IsNullOrWhiteSpace($CertificatePassword) -and
        -not [string]::IsNullOrWhiteSpace($env:BAUDWORK_SIGNING_PFX_PASSWORD)) {
        $CertificatePassword = $env:BAUDWORK_SIGNING_PFX_PASSWORD
    }
    $subject = Get-SigningCertificateSubject $CertificatePath $CertificatePassword $CertificateThumbprint
    if (-not [string]::IsNullOrWhiteSpace($Publisher) -and $Publisher -ne $subject) {
        throw "Publisher '$Publisher' does not match the signing certificate subject '$subject'. Omit -Publisher to derive it."
    }
    $Publisher = $subject
}
elseif ([string]::IsNullOrWhiteSpace($Publisher)) {
    $Publisher = "CN=Baudwork"
}

if ([string]::IsNullOrWhiteSpace($Version)) {
    $Version = Get-BaudworkVersion $project
}

$numeric = $Version.Split(".") | Select-Object -First 4
if ($numeric.Count -lt 1 -or ($numeric | Where-Object { $_ -notmatch '^\d+$' })) {
    throw "MSIX versions must contain numeric components; got '$Version'."
}
$numeric = @($numeric + @("0", "0", "0", "0"))[0..3]
$msixVersion = $numeric -join "."

$releaseArgs = @{
    Version = $Version
    CertificatePath = $CertificatePath
    CertificatePassword = $CertificatePassword
    CertificateThumbprint = $CertificateThumbprint
    TimestampUrl = $TimestampUrl
}
if ($SkipTests) { $releaseArgs.SkipTests = $true }
& $releaseScript @releaseArgs

$zip = Join-Path $artifacts "Baudwork-$Version-win-x64.zip"
if (-not (Test-Path $zip)) {
    throw "Expected portable release was not created: $zip"
}

if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
New-Item $stage -ItemType Directory -Force | Out-Null
Expand-Archive -Path $zip -DestinationPath $stage -Force

$manifestTemplate = Join-Path $root "installer/AppxManifest.template.xml"
$manifest = Get-Content $manifestTemplate -Raw
$escapedPublisher = [System.Security.SecurityElement]::Escape($Publisher)
$manifest = $manifest.Replace("__PUBLISHER__", $escapedPublisher).Replace("__VERSION__", $msixVersion)
$manifestPath = Join-Path $payload "AppxManifest.xml"
[System.IO.File]::WriteAllText(
    $manifestPath,
    $manifest,
    (New-Object System.Text.UTF8Encoding($false)))

$assets = Join-Path $root "installer/Assets"
if (-not (Test-Path $assets)) {
    throw "Installer assets are missing: $assets"
}
Copy-Item $assets (Join-Path $payload "Assets") -Recurse -Force

$makeappx = Find-SdkTool "makeappx.exe"
if ([string]::IsNullOrWhiteSpace($makeappx)) {
    throw "makeappx.exe was not found. Install the Windows 10/11 SDK."
}

$msix = Join-Path $artifacts "Baudwork-$Version-x64.msix"
if (Test-Path $msix) {
    Remove-Item $msix -Force
}

Write-Host "Building MSIX $msixVersion..."
& $makeappx pack /d $payload /p $msix /o
if ($LASTEXITCODE -ne 0) {
    throw "makeappx pack failed."
}

Write-Host "Verifying MSIX package..."
$verify = Join-Path $stage "verify"
& $makeappx unpack /p $msix /d $verify
if ($LASTEXITCODE -ne 0) {
    throw "The MSIX package could not be read back."
}

if ($hasCertificate) {
    $signArgs = @{
        Path = @($msix)
        CertificatePath = $CertificatePath
        CertificatePassword = $CertificatePassword
        CertificateThumbprint = $CertificateThumbprint
        TimestampUrl = $TimestampUrl
    }
    & $signScript @signArgs
}
else {
    Write-Warning "The MSIX is unsigned. Provide -CertificatePath or -CertificateThumbprint for a release build."
}

$hash = Get-FileHash $msix -Algorithm SHA256
$checksum = "$msix.sha256"
[System.IO.File]::WriteAllText(
    $checksum,
    "$($hash.Hash.ToLowerInvariant())  $(Split-Path -Leaf $msix)`n",
    [System.Text.Encoding]::ASCII)

Remove-Item $stage -Recurse -Force

Write-Host ""
Write-Host "MSIX:     $msix"
Write-Host "Checksum: $checksum"
Get-Content $checksum
