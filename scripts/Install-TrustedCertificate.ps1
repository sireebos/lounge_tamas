<#
.SYNOPSIS
    Installs the imax Digital Fusion publisher certificate into the local computer trust stores
    so Tamas Lounge POS Setup and TamasLounge.exe show "Verified publisher: imax Digital Fusion"
    without Windows "Untrusted App" warnings on local or LAN PCs.
#>
param(
    [string]$CertPath = (Join-Path $PSScriptRoot "imaxDigitalFusion_CodeSigning.cer")
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path $CertPath)) {
    $fallback = Join-Path (Split-Path $PSScriptRoot -Parent) "certs\imaxDigitalFusion_CodeSigning.cer"
    if (Test-Path $fallback) {
        $CertPath = $fallback
    } else {
        Write-Error "Certificate file not found: $CertPath"
        exit 1
    }
}

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator
)

if (-not $isAdmin) {
    Write-Host "Requesting Administrator privileges to install trusted publisher certificate..."
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = "powershell.exe"
    $psi.Arguments = "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -CertPath `"$CertPath`""
    $psi.Verb = "RunAs"
    $proc = [System.Diagnostics.Process]::Start($psi)
    $proc.WaitForExit()
    exit $proc.ExitCode
}

Import-Certificate -FilePath $CertPath -CertStoreLocation "Cert:\LocalMachine\Root" | Out-Null
Import-Certificate -FilePath $CertPath -CertStoreLocation "Cert:\LocalMachine\TrustedPublisher" | Out-Null

Write-Host ""
Write-Host "SUCCESS: Publisher certificate installed into LocalMachine Root & TrustedPublisher stores." -ForegroundColor Green
Write-Host "Certificate: $CertPath"
