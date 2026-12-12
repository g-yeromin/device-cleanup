# Device Cleanup

**Find and remove old, disconnected devices from Windows 11 Device Manager. Keep your driver packages.**

Windows can retain device entries long after you unplug a USB drive, move a headset to another USB port, or replace a network card. Device Cleanup shows these disconnected (also called *ghost*) entries so you can review and remove the ones you no longer need.

Connected devices and manually disabled devices are excluded from removal. Nothing is selected automatically, and every removal requires confirmation.

## Download

**Windows 11 · x64 · Version 0.5.1 · No separate .NET installation required**

| Version | Download | What it does |
| --- | --- | --- |
| **Setup** | [Download installer (.exe)](https://github.com/g-yeromin/device-cleanup/releases/download/v0.5.1/DeviceCleanup-Setup-0.5.1-win-x64.exe) | Installs the app and creates desktop and Start menu shortcuts. |
| **Portable** | [Download portable (.exe)](https://github.com/g-yeromin/device-cleanup/releases/download/v0.5.1/DeviceCleanup-Portable-0.5.1-win-x64.exe) | Extracts a portable folder next to the downloaded file. No installation. |
| Portable ZIP | [Download archive (.zip)](https://github.com/g-yeromin/device-cleanup/releases/download/v0.5.1/DeviceCleanup-Portable-0.5.1-win-x64.zip) | Extract manually, then run `DeviceCleanup.exe`. |

[All releases](https://github.com/g-yeromin/device-cleanup/releases) · [SHA-256 checksums](https://github.com/g-yeromin/device-cleanup/releases/download/v0.5.1/DeviceCleanup-0.5.1-SHA256SUMS.txt)

The downloads are unsigned. Windows may show an unknown-publisher prompt. Administrator rights are required to run the device-cleanup application; portable extraction itself does not require them.

[Code signing policy](CODE_SIGNING.md) · [Privacy policy](PRIVACY.md) · [MIT license](LICENSE)

Device Cleanup is free and MIT-licensed. There is no activation, paid subscription
or account requirement. Releases remain unsigned; no signing service is active.

## How to use it

1. Install **Setup**, or extract **Portable** into a writable folder.
2. Launch **Device Cleanup** and accept the Windows administrator prompt.
3. Click **Scan**. Scanning does not change any devices.
4. Review the devices, their interfaces and status. Open **Details and activity** for the full explanation, or enable **Show skipped** to inspect excluded entries.
5. Click anywhere in an entry's checkbox cell to select it, or focus that cell and press **Space**. Click **Remove selected** and review the confirmation. Clicking device text only changes row focus.

By default, only confirmed disconnected **USB** entries can be selected. To review old **SATA, PCI or other/unknown interfaces**, enable **Allow other interfaces (manual selection)**. Those entries still require your explicit selection and the same state checks.

Two entries with the same name can represent different device instances. For example, a headset used in several USB ports may leave several old entries; its currently connected instance is excluded.

## Check for updates

Click **Check for updates** in the top bar. The app contacts the public GitHub API
only after this action, compares stable release versions, and reports whether a
newer release is available. If you choose **Open release page**, your browser opens
the project’s official GitHub releases page, where you can choose Setup or Portable.
Downloads and installation are manual. There are no startup checks, background
checks, automatic installers or account requirements. See the [privacy policy](PRIVACY.md).

## Features

- Review disconnected device entries with names, classes, interfaces, instance IDs and skip reasons.
- Protect connected, manually disabled and unreadable-state records; recheck device states before each removal.
- Review related child entries in the confirmation and remove them before their parent.
- Export CSV, save scan reports and keep an audit log of removal attempts.
- Windows 11 style interface, compact device table, light/dark themes and a globe language picker.
- English, Ukrainian, French, German and Spanish; switch languages without restarting.
- Separate installed and portable builds with a multi-resolution application icon.

## What removal means

Device Cleanup asks Windows to uninstall a specific **device instance** using `pnputil.exe /remove-device`. It keeps driver packages in the Driver Store, does not force removal of a device subtree, and does not restart your computer automatically.

When you reconnect a Plug and Play device, Windows will usually create its entry again using the retained driver. Individual device settings may need to be restored. Being a USB device does not guarantee that all its settings can be recovered automatically.

This is not a full registry cleaner: Windows may retain related information, such as volume records or drive-letter assignments. See [device checks, removal behavior and logs](docs/DEVICE-REMOVAL.md) for details.

## Setup or Portable?

**Setup** installs to `%ProgramFiles%\DeviceCleanup`, creates desktop and Start menu shortcuts, and adds an entry to Windows Installed apps. Settings and logs are stored per user in `%LOCALAPPDATA%\UnpluggedDeviceCleaner`. Uninstalling retains those settings and logs.

**Portable** keeps settings and logs in `Data` beside `DeviceCleanup.exe`. The self-extracting download defaults to a `DeviceCleanup-Portable` folder next to the downloaded archive; you can choose another location. It includes a folder icon and preserves existing `Data` when extracting an update. Move the entire folder to keep your preferences and logs. Some ZIP tools discard folder-icon attributes; use the portable EXE for automatic icon setup.

Version 0.5.0 fixes Portable command-line extraction destinations containing spaces.
The default destination remains beside the downloaded archive.

Both distributions contain a self-contained application. Portable extraction does not register the app or create shortcuts. The application itself still needs administrator rights.

Setup supports silent installation and uninstallation:

```bat
DeviceCleanup-Setup-0.5.1-win-x64.exe /S
"%ProgramFiles%\DeviceCleanup\Uninstall.exe" /S
```

See [deployment and package-manager details](packaging/AUTOMATION.md). Inclusion in catalogs such as Ninite is controlled by their maintainers.

## Build from source

Requires **.NET SDK 10**, **PowerShell 7**, and **NSIS 3.11+** (`makensis` on PATH) for Setup and the portable self-extractor:

```powershell
.\build.ps1
# App builds and Portable ZIP without NSIS:
.\build.ps1 -SkipInstaller
# ARM64 app builds and Portable ZIP; no packaged ARM64 Setup:
.\build.ps1 -Runtime win-arm64 -SkipInstaller
```

Release files are written to `artifacts/release`. The two application builds are in `artifacts/app/<runtime>/portable` and `artifacts/app/<runtime>/installed`.

Run the automated scenarios separately:

```text
dotnet run --project tests/Cleaner.Tests -c Release
```

## Validation status

59 automated scenarios cover device eligibility, removal plans, state changes, logging, localization, portable/installed storage and update-check behavior. Release packages are built on Windows through GitHub Actions. Earlier Linux builds also had payload and icon verification. The workflow can build an existing version tag and upload files to its draft release.

The workflow also exercises installation/uninstallation and Portable extraction
on a disposable Windows runner and performs a read-only native device scan.
Reports record the runner's actual Windows edition/build. See the
[Windows validation checklist](docs/WINDOWS-VALIDATION.md) for automated coverage
and remaining interactive Windows 11 checks.

The [0.5.1 release report](docs/validation/0.5.1.md)
records 59 core scenarios, 76 installer/Portable checks, six read-only native
scan checks and 14 mouse/keyboard UI checks passing on Windows Server 2025.

Native Windows 11 installation, extraction, upgrades, shortcuts, folder icons, silent mode, uninstallation, themes/DPI and actual device removal still need end-to-end testing. These automated scenarios do not replace testing SetupAPI and PnPUtil on Windows.

## License

Device Cleanup is licensed under the [MIT license](LICENSE), copyright 2026
Georgiy Yeromin. See [third-party notices](THIRD-PARTY-NOTICES.md) for bundled
runtime components and packaging tools.

## Code signing policy

See the [code signing policy](CODE_SIGNING.md) for team roles, build provenance,
manual approval requirements, current unsigned status and planned SignPath
attribution. [Archived application materials](docs/SIGNPATH-APPLICATION.md) retain
the earlier SignPath preparation packet as a reference.
