<#
.SYNOPSIS
Builds the Windows installer of the desktop application.

.DESCRIPTION
Publishes the application and its API with .NET included, so nothing else has to be installed, then makes the .msi file in
installer/output. The settings come from installer/settings.json (see settings.example.json) and hold no password. With a certificate, the program and the installer are signed. See docs/deployment/installer.md.

.EXAMPLE
./installer/build.ps1 -Version 1.0.0 -CertificateThumbprint 0123...
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [string]$SettingsPath,
    [string]$CertificateThumbprint,
    [string]$TimestampUrl = 'http://timestamp.digicert.com'
)

$ErrorActionPreference = 'Stop'
# Not a default value above: Windows PowerShell does not know the folder of the script there.
if (-not $SettingsPath) { $SettingsPath = Join-Path $PSScriptRoot 'settings.json' }
$root = Split-Path $PSScriptRoot -Parent
$app = Join-Path $PSScriptRoot 'obj\app'
$api = Join-Path $app 'api'
$apiUrl = 'http://127.0.0.1:5297'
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

function Edit-Settings([string]$Path, [scriptblock]$Change) {
    $settings = [IO.File]::ReadAllText($Path) | ConvertFrom-Json
    & $Change $settings
    [IO.File]::WriteAllText($Path, ($settings | ConvertTo-Json -Depth 10))
}

$release = [IO.File]::ReadAllText($SettingsPath) | ConvertFrom-Json
foreach ($name in 'DatabaseHost', 'ProjectReference') {
    if (-not $release.$name) { throw "$name is missing in $SettingsPath." }
}

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
foreach ($project in @{ Name = 'MoissonMontreal.Desktop'; Folder = $app }, @{ Name = 'MoissonMontreal.Api'; Folder = $api }) {
    Invoke-DotNet publish (Join-Path $root "src\$($project.Name)") --configuration Release --runtime win-x64 --self-contained true `
        --output $project.Folder "-p:Version=$Version" "-p:DebugType=none" --nologo
}
Remove-Item (Join-Path $api 'appsettings.Development.json') -ErrorAction SilentlyContinue

Edit-Settings (Join-Path $app 'appsettings.json') { param($settings) $settings.Api.BaseUrl = $apiUrl }
Edit-Settings (Join-Path $api 'appsettings.json') {
    param($settings)
    # Port 6543 shares a few connections between all the computers. The free plan of Supabase only allows about 15 on port 5432.
    $connection = "Host=$($release.DatabaseHost);Port=6543;Database=postgres;Username=moisson_app.$($release.ProjectReference);" +
        'SSL Mode=VerifyFull;Root Certificate=supabase-ca.crt;No Reset On Close=true;Maximum Pool Size=5'
    $settings | Add-Member ConnectionStrings @{ Moisson = $connection }
    $settings | Add-Member Database @{
        PasswordFile = '%ProgramData%\Moisson Montreal\database.bin'
        PasswordUrl = "https://$($release.ProjectReference).supabase.co/functions/v1/computer-password"
    }
    $settings | Add-Member Urls $apiUrl
    foreach ($detail in $release.ReceiptIssuer.PSObject.Properties) { $settings.ReceiptIssuer.($detail.Name) = $detail.Value }
}

Get-ChildItem $app -Recurse -Include 'MoissonMontreal.*.exe', 'MoissonMontreal.*.dll' | ForEach-Object { Set-Signature $_.FullName }

# WiX links its output to this file instead of copying it: without this, a new build would also change the earlier installers.
Get-ChildItem (Join-Path $PSScriptRoot 'obj') -Recurse -Filter 'MoissonMontreal.msi' | Remove-Item
Invoke-DotNet build (Join-Path $PSScriptRoot 'MoissonMontreal.Installer.wixproj') --configuration Release --output $output `
    "-p:Version=$Version" "-p:AppFolder=$app" --nologo

$installer = Join-Path $output "MoissonMontreal-$Version.msi"
Move-Item (Get-ChildItem $output -Recurse -Filter 'MoissonMontreal.msi' | Select-Object -First 1).FullName $installer -Force
Set-Signature $installer
if (-not $CertificateThumbprint) { Write-Warning 'The installer is not signed: Windows will warn the employees. Use -CertificateThumbprint for a real release.' }
Write-Output "Installer: $installer"
