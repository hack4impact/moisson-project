<#
.SYNOPSIS
Installs the .msi, connects it to a local PostgreSQL, checks it, then removes it. Only for the throwaway computers of the CI.
#>
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Installer)

$ErrorActionPreference = 'Stop'
if (-not $env:CI) { throw 'This script changes the computer: it only runs in the CI.' }
$folder = Join-Path $env:ProgramFiles 'Moisson Montreal\api'
$program = Join-Path $folder 'MoissonMontreal.Api.exe'
$passwordFile = Join-Path $env:ProgramData 'Moisson Montreal\database.bin'
$password = 'InstallTest12345678'

function Assert([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    Write-Output "OK: $Message"
}

function Get-Health {
    for ($try = 0; $try -lt 15; $try++) {
        try { return [int](Invoke-WebRequest 'http://127.0.0.1:5297/health' -SkipHttpErrorCheck -TimeoutSec 20).StatusCode }
        catch { Start-Sleep 2 }
    }
    return 0
}

function Invoke-Installer([string]$Option) {
    $process = Start-Process msiexec -ArgumentList $Option, "`"$Installer`"", '/qn', '/l*v', 'msi.log' -Wait -PassThru
    if ($process.ExitCode -ne 0) { Get-Content msi.log -Tail 80; throw "msiexec $Option ended with $($process.ExitCode)." }
}

Invoke-Installer '/i'
$shortcuts = @(Get-ChildItem "$env:ProgramData\Microsoft\Windows\Start Menu\Programs", "$env:PUBLIC\Desktop" -Filter 'Moisson*.lnk')
Assert ($shortcuts.Count -eq 2) 'the application has one shortcut in the Start menu and one on the desktop'
$targets = @($shortcuts | ForEach-Object { (New-Object -ComObject WScript.Shell).CreateShortcut($_.FullName).TargetPath } | Select-Object -Unique)
Assert ($targets.Count -eq 1 -and $targets[0] -like '*\Moisson Montreal\MoissonMontreal.Desktop.exe') "the shortcuts open the program directly, so Windows offers to uninstall it ($($targets -join ', '))"
$icons = $shortcuts | ForEach-Object { (New-Object -ComObject WScript.Shell).CreateShortcut($_.FullName).IconLocation }
Assert (-not ($icons | Where-Object { -not (Test-Path ($_ -replace ',\d+$')) })) "the shortcuts have an icon ($($icons -join ', '))"
Assert ((Get-Service MoissonMontreal).Status -eq 'Running') 'the service runs after the installation'
Assert ((Get-CimInstance Win32_Service -Filter "Name='MoissonMontreal'").StartName -like '*LocalService') 'the service has a limited Windows account'
Assert ((Get-Health) -eq 503) 'the API answers that the computer is not connected'
$listening = (Get-NetTCPConnection -LocalPort 5297 -State Listen).LocalAddress
Assert (($listening -join ' ') -eq '127.0.0.1') 'the API only listens to this computer'

# The PostgreSQL of the GitHub runner, whose documented password is root, replaces Supabase.
$settingsPath = Join-Path $folder 'appsettings.json'
$settings = Get-Content $settingsPath -Raw | ConvertFrom-Json
$settings.ConnectionStrings.Moisson = 'Host=localhost;Database=postgres;Username=moisson_app;No Reset On Close=true;Maximum Pool Size=5'
$settings | ConvertTo-Json -Depth 10 | Set-Content $settingsPath
Restart-Service MoissonMontreal

$env:ConnectionStrings__Moisson = "Host=localhost;Database=postgres;Username=postgres;Password=root"
$env:ApplicationPassword = $password
$env:FirstAdminEmail = 'admin@example.org'
& $program migrate --Database:PasswordFile=
Assert ($LASTEXITCODE -eq 0) 'the database is prepared'
Remove-Item Env:ConnectionStrings__Moisson, Env:ApplicationPassword, Env:FirstAdminEmail

'WrongPassword1234567' | & $program configure
Assert ($LASTEXITCODE -eq 1 -and -not (Test-Path $passwordFile)) 'a wrong password is refused and not saved'
$password | & $program configure
Assert ($LASTEXITCODE -eq 0) 'the right password is saved'
Assert ((Get-Health) -eq 200) 'the service reaches the database without a restart'

$accounts = (Get-Acl $passwordFile).Access.IdentityReference.Value | Sort-Object
Assert (($accounts -join ', ') -eq 'BUILTIN\Administrators, NT AUTHORITY\LOCAL SERVICE, NT AUTHORITY\SYSTEM') "only the service and the administrators can read the password ($($accounts -join ', '))"
Assert (-not [Text.Encoding]::UTF8.GetString([IO.File]::ReadAllBytes($passwordFile)).Contains($password)) 'the password is encrypted'

Invoke-Installer '/x'
Assert (-not (Get-Service MoissonMontreal -ErrorAction SilentlyContinue)) 'the service is removed with the application'
Assert (-not ($shortcuts | Where-Object { Test-Path $_.FullName })) 'the shortcuts are removed with the application'
