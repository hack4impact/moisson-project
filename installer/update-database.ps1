<#
.SYNOPSIS
Prepares the Supabase database for the current version of the application.

.DESCRIPTION
Run it before installing a new version on the computers. It asks for the password of the postgres account of Supabase, applies the
missing migrations and sets what the account of the computers can do. See docs/hosting/deployment.md.

.PARAMETER FirstAdminEmail
Work email of the first Admin. Only used when the application has no account yet.

.PARAMETER NewApplicationPassword
Creates a new password for the account of the computers and copies it to the clipboard. Needed the first time. Afterwards, the
computers get the new one by themselves, but it must be changed in the backup.

.PARAMETER SignatureImage
PNG image of the signature to print on the receipts, 500 KB at most, on a transparent or white background. Needed the first time,
then only when the signatory changes. The receipts already issued keep the signature they had.

.PARAMETER OwnerPassword
Password of the postgres account of Supabase. Asked on the screen when it is not given.

.EXAMPLE
./installer/update-database.ps1 -FirstAdminEmail admin@example.org -NewApplicationPassword
#>
[CmdletBinding()]
param(
    [string]$SettingsPath,
    [string]$FirstAdminEmail,
    [switch]$NewApplicationPassword,
    [string]$SignatureImage,
    [securestring]$OwnerPassword = (Read-Host 'Password of the postgres account of Supabase' -AsSecureString)
)

$ErrorActionPreference = 'Stop'
# Not a default value above: Windows PowerShell does not know the folder of the script there.
if (-not $SettingsPath) { $SettingsPath = Join-Path $PSScriptRoot 'settings.json' }
$root = Split-Path $PSScriptRoot -Parent
$settings = [IO.File]::ReadAllText($SettingsPath) | ConvertFrom-Json

$connection = New-Object System.Data.Common.DbConnectionStringBuilder
$connection['Host'] = [string]$settings.DatabaseHost
$connection['Port'] = '5432'
$connection['Database'] = 'postgres'
$connection['Username'] = "postgres.$($settings.ProjectReference)"
$connection['Password'] = (New-Object System.Net.NetworkCredential('', $OwnerPassword)).Password
$connection['SSL Mode'] = 'VerifyFull'
$connection['Root Certificate'] = [string](Join-Path $root 'infra\db-backup\supabase-ca.crt')

try {
    $env:ConnectionStrings__Moisson = $connection.ConnectionString
    $env:FirstAdminEmail = $FirstAdminEmail
    if ($SignatureImage) { $env:SignatureFile = (Resolve-Path -LiteralPath $SignatureImage).ProviderPath }
    if ($NewApplicationPassword) {
        $letters = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789'
        $random = [Security.Cryptography.RandomNumberGenerator]::Create()
        $byte = New-Object byte[] 1
        $password = ''
        while ($password.Length -lt 28) {
            $random.GetBytes($byte)
            # Bytes above the last full turn are skipped, so that every character is as likely.
            if ($byte[0] -lt 224) { $password += $letters[$byte[0] % 56] }
        }
        $env:ApplicationPassword = $password
    }
    & dotnet run --project (Join-Path $root 'src\MoissonMontreal.Api') --configuration Release --no-launch-profile -- migrate
    if ($LASTEXITCODE -ne 0) { throw 'The database was not updated.' }
}
finally {
    Remove-Item Env:ConnectionStrings__Moisson, Env:FirstAdminEmail, Env:ApplicationPassword, Env:SignatureFile -ErrorAction SilentlyContinue
}

Write-Output 'The database is ready.'
if ($NewApplicationPassword) {
    Set-Clipboard $password
    Write-Output 'The password of moisson_app is in the clipboard. Save it now in Vaultwarden: it is not shown or kept anywhere else.'
}
