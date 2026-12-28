# Windows installer

The desktop app is installed from one `.msi` file. It includes .NET, installs for every user of the computer in `C:\Program Files\Moisson Montreal`, adds a shortcut to the Start menu and replaces an earlier version.

## Build a release

On Windows, with the .NET 10 SDK:

```powershell
./installer/build.ps1 -Version 1.0.0 -ApiUrl https://<api address> -CertificateThumbprint <thumbprint>
```

- **Version**: three numbers. Raise it for each release, otherwise Windows does not replace the installed version.
- **ApiUrl**: the address printed at the end of the [deployment](../hosting/deployment.md).
- **CertificateThumbprint**: the certificate that signs the app and the installer. Without it, the installer works but is not signed.

The file is `installer/output/MoissonMontreal-<version>.msi`. The CI also builds the installer on each pull request, to check that it still can be built.

## Signature

The installer is signed with the internal code-signing certificate of Moisson Montréal's IT. No certificate is bought.

1. IT creates a code-signing certificate from its internal certificate authority.
2. IT installs it, with its private key, on the computer that builds the release. The private key never goes in the repository or in GitHub.
3. The employees' computers must trust the authority that issued it. This is already the case when they are managed by the same domain. Otherwise IT distributes the certificate in Trusted Root Certification Authorities and Trusted Publishers.
4. Check the signature: `Get-AuthenticodeSignature <file>` must answer `Valid`.

The signature is timestamped, so an installer stays valid after the certificate expires. Outside Moisson Montréal's computers, Windows shows the publisher as unknown.

## Install

- On one computer: open the `.msi`. An administrator password is required.
- On all computers: IT deploys the `.msi` with Intune or a group policy. The silent command is `msiexec /i MoissonMontreal-1.0.0.msi /qn`.

The employees need no setting. They sign in with their work account, once an Admin added them.
