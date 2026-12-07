# Installation and automated deployment

Setup is an NSIS Unicode installer for Windows 11 x64. It installs the
non-portable build. The Portable ZIP is a different build that keeps settings
and logs next to its executable.

## Interactive setup

Run `DeviceCleanup-Setup-0.5.0-win-x64.exe`. It installs:

- `%ProgramFiles%\DeviceCleanup\DeviceCleanup.exe`;
- `%ProgramFiles%\DeviceCleanup\Uninstall.exe`;
- all-users Start menu and desktop shortcuts;
- a Windows Installed apps entry with version and uninstall commands.

Setup requires elevation. The application is not started automatically; the
interactive finish page offers an unchecked launch option. The installer uses
English, Ukrainian, French, German and Spanish NSIS interface resources.

## Silent install

Run from an elevated process:

```bat
DeviceCleanup-Setup-0.5.0-win-x64.exe /S
```

The switch is case-sensitive. An optional custom directory must be the final
argument, without surrounding quotes, as required by NSIS:

```bat
DeviceCleanup-Setup-0.5.0-win-x64.exe /S /D=C:\Tools\DeviceCleanup
```

Silent installation does not show the language picker or start the application.
It does not bypass the operating system's elevation requirements. Exit code 0
means success; nonzero codes indicate cancellation or failure. Unsupported
platforms return 1633; explicit file/registry failures return 1603.

## Silent uninstall

```bat
"%ProgramFiles%\DeviceCleanup\Uninstall.exe" /S
```

New builds also install the MIT license and resolved runtime notices. Uninstall
removes those files, the app executable, uninstaller, both shortcuts and installer-owned
registration. The directory is removed only if it is empty. Per-user settings and
audit logs are retained. The uninstaller never removes Plug and Play device
records and never deletes unrelated files recursively.

## Detection and package managers

The installer registers this stable key in the 64-bit HKLM registry view:

```text
SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\DeviceCleanup
```

Use `DisplayName = Device Cleanup`, `Publisher = Device Cleanup`, and
`DisplayVersion` for detection. `InstallLocation`, `UninstallString`,
`QuietUninstallString`, `DisplayIcon` and `EstimatedSize` are also provided.

This gives automation systems a conventional NSIS setup, version detection and
silent uninstall. A future WinGet package can use installer type `nsis`, machine
scope, the published installer URL and its SHA-256 checksum. Ninite catalog
inclusion is controlled by Ninite; producing an installer does not add the app
to that service automatically. No package-manager submission is made by this
repository's build scripts.

## Validation status

The Windows app and installer can be cross-compiled in Linux. Native install,
upgrade, cancellation, file-lock handling, `/S`, Installed apps removal and
uninstallation must still be exercised on Windows 11 before claiming end-to-end
deployment validation.

## Portable self-extractor

`DeviceCleanup-Portable-0.5.0-win-x64.exe` is a self-extracting archive, not the
Setup installer. It requests `asInvoker` privileges and creates
`DeviceCleanup-Portable` alongside its own file by default (`$EXEDIR`), not in
the current working directory. It supports `/S` and a final `/D=...` override.
It does not register uninstall information, create desktop/Start menu shortcuts,
or run the application. The interactive finish page can open the folder.

The portable folder contains the app, `Data`, icon/INI helpers, English README
and checksums. Existing `Data` is kept. The UTF-16 `desktop.ini` uses relative
icon paths; the extractor sets the read-only folder customization flag and
hidden/system helper attributes, then sends a Shell update notification.
These are display attributes, not access-control changes. The ZIP alternative
records the same DOS flags; extraction software may discard them.

See [Microsoft's desktop.ini folder customization documentation](https://learn.microsoft.com/en-us/windows/win32/shell/how-to-customize-folders-with-desktop-ini).
