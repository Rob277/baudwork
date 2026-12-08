param(
    [Parameter(Mandatory = $true)]
    [string[]]$Path,

    [string]$CertificatePath = "",
    [string]$CertificatePassword = "",
    [string]$CertificateThumbprint = "",
    [string]$TimestampUrl = "http://timestamp.digicert.com"
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest

. (Join-Path $PSScriptRoot "packaging-common.ps1")

$signtool = Find-SdkTool "signtool.exe"
if ([string]::IsNullOrWhiteSpace($signtool)) {
    throw "signtool.exe was not found. Install the Windows 10/11 SDK."
}

if ([string]::IsNullOrWhiteSpace($CertificatePath) -and
    [string]::IsNullOrWhiteSpace($CertificateThumbprint)) {
    throw "Provide -CertificatePath or -CertificateThumbprint to choose the signing certificate."
}

if ([string]::IsNullOrWhiteSpace($CertificatePassword) -and
    -not [string]::IsNullOrWhiteSpace($env:BAUDWORK_SIGNING_PFX_PASSWORD)) {
    $CertificatePassword = $env:BAUDWORK_SIGNING_PFX_PASSWORD
}

foreach ($file in $Path) {
    if (-not (Test-Path $file -PathType Leaf)) {
        throw "Cannot sign missing file: $file"
    }

    $arguments = @("sign", "/fd", "SHA256")
    if (-not [string]::IsNullOrWhiteSpace($CertificatePath)) {
        $arguments += @("/f", (Resolve-Path $CertificatePath).Path)
        if (-not [string]::IsNullOrWhiteSpace($CertificatePassword)) {
            $arguments += @("/p", $CertificatePassword)
        }
    }
    else {
        $arguments += @("/sha1", $CertificateThumbprint)
    }

    $arguments += @("/tr", $TimestampUrl, "/td", "SHA256", $file)
    & $signtool @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Signing failed for $file."
    }
}
