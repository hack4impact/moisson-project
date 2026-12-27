<#
.SYNOPSIS
Builds the Windows installer of the desktop application.

.DESCRIPTION
Publishes the application with .NET included, so nothing else has to be installed, points it to the API, then makes the
.msi file in installer/output. With a certificate, the program and the installer are signed. See docs/deployment/installer.md.

.EXAMPLE
./installer/build.ps1 -Version 1.0.0 -ApiUrl https://moisson-api.example.azurecontainerapps.io -CertificateThumbprint 0123...
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][ValidatePattern('^https://')][string]$ApiUrl,
    [string]$CertificateThumbprint,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $PSScriptRoot 'obj\app'
$output = Join-Path $PSScriptRoot 'output'

function Invoke-DotNet {
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "dotnet $($args[0]) failed." }
}

function Set-Signature([string]$Path) {
    if (-not $CertificateThumbprint) { return }
    $certificate = Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My |
        Where-Object { $_.Thumbprint -eq $CertificateThumbprint -and $_.HasPrivateKey } | Select-Object -First 1
    if (-not $certificate) { throw "The certificate $CertificateThumbprint with its private key is not on this computer." }
    $signature = Set-AuthenticodeSignature -FilePath $Path -Certificate $certificate -HashAlgorithm SHA256 -TimestampServer $TimestampUrl
    if ($signature.Status -ne 'Valid') { throw "$Path was not signed: $($signature.StatusMessage)" }
}

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
Invoke-DotNet publish (Join-Path $root 'src\MoissonMontreal.Desktop') --configuration Release --runtime win-x64 --self-contained true `
    --output $app "-p:Version=$Version" "-p:DebugType=none" --nologo

$settingsPath = Join-Path $app 'appsettings.json'
$settings = [IO.File]::ReadAllText($settingsPath) | ConvertFrom-Json
$settings.Api.BaseUrl = $ApiUrl.TrimEnd('/')
[IO.File]::WriteAllText($settingsPath, ($settings | ConvertTo-Json -Depth 10))

Set-Signature (Join-Path $app 'MoissonMontreal.Desktop.exe')
Set-Signature (Join-Path $app 'MoissonMontreal.Desktop.dll')
Set-Signature (Join-Path $app 'MoissonMontreal.Core.dll')

Invoke-DotNet build (Join-Path $PSScriptRoot 'MoissonMontreal.Installer.wixproj') --configuration Release --output $output `
    "-p:Version=$Version" "-p:AppFolder=$app" --nologo

$installer = Join-Path $output "MoissonMontreal-$Version.msi"
Move-Item (Get-ChildItem $output -Recurse -Filter 'MoissonMontreal.msi' | Select-Object -First 1).FullName $installer -Force
Set-Signature $installer
if (-not $CertificateThumbprint) { Write-Warning 'The installer is not signed: Windows will warn the employees. Use -CertificateThumbprint for a real release.' }
Write-Output "Installer: $installer"
