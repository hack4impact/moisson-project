# Windows installer

The desktop app and its API are installed from one `.msi` file. It includes .NET, installs for every user of the computer in `C:\Program Files\Moisson Montreal`, adds the Windows service `MoissonMontreal` a shortcut in the Start menu and one on the desktop, and replaces an earlier version.

## Build a release

On Windows, with the .NET 10 SDK and `installer/settings.json` (see [deployment.md](../hosting/deployment.md#first-installation)):

```powershell
./installer/build.ps1 -Version 1.0.0 -CertificateThumbprint <thumbprint>
```

- **Version**: three numbers. Raise it for each release, otherwise Windows does not replace the installed version.
- **CertificateThumbprint**: the certificate that signs the app and the installer. Without it, the installer works but is not signed.

The file is `installer/output/MoissonMontreal-<version>.msi`. It holds no password. The CI also builds it, installs it on a throwaway computer, connects it to a database and removes it.

## Signature

The installer is signed with the internal code-signing certificate of Moisson Montréal's IT. No certificate is bought.

1. IT creates a code-signing certificate from its internal certificate authority.
2. IT installs it, with its private key, on the computer that builds the release. The private key never goes in the repository or in GitHub.
3. The employees' computers must trust the authority that issued it. This is already the case when they are managed by the same domain. Otherwise IT distributes the certificate in Trusted Root Certification Authorities and Trusted Publishers.
4. Check the signature: `Get-AuthenticodeSignature <file>` must answer `Valid`.

The signature is timestamped, so an installer stays valid after the certificate expires. Outside Moisson Montréal's computers, Windows shows the publisher as unknown.

## Install

- On one computer: open the `.msi` and follow the steps. The application opens at the end. An administrator password is required.
- On all computers: IT deploys the `.msi` with Intune or a group policy. The silent command is `msiexec /i MoissonMontreal-1.0.0.msi /qn`.

The computer connects to the database at the first sign-in of an employee (see [deployment.md](../hosting/deployment.md)). If the function that does it is not available, an administrator can send the password on the standard input:

```powershell
$password | & "$env:ProgramFiles\Moisson Montreal\api\MoissonMontreal.Api.exe" configure
```

The exit code is 0 when the computer is connected. A new version keeps the password. Uninstalling leaves it in `C:\ProgramData\Moisson Montreal`, to delete by hand when a computer changes hands.

The employees need no setting. They sign in with their work account, once an Admin added them.
