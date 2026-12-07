# Windows installation and native scan validation — 2026-12-07

## Evidence

| Item | Result |
| --- | --- |
| GitHub Actions run | https://github.com/g-yeromin/device-cleanup/actions/runs/47839788548 |
| Source commit | `5e38aa1b51647316650f5cb7435cdc04407ec347` |
| Runner OS | Microsoft Windows Server 2025 Datacenter |
| Windows version/build | `10.0.26100.0` |
| Core scenarios | 49 passed |
| Installer and Portable checks | 76 passed |
| Read-only native scan checks | 6 passed |
| Device removal operations | None |
| Release upload | Skipped; existing releases were not replaced |

## Verified behavior

- Silent Setup installation to the default directory and a custom path containing spaces.
- Separate installed-build payload, MIT license and runtime notices.
- All-users desktop and Start menu shortcut existence, executable targets and icons.
- 64-bit Installed apps registration, version, location and quoted silent-uninstall command.
- Same-version reinstallation, including retention of an existing custom directory.
- Silent uninstall, removal of owned files/registration/shortcuts and retention
  of per-user preferences/logs and unrelated files in the installation directory.
- Portable extraction beside the downloaded archive while running from another
  working directory, repeated extraction, a custom `/D=` path containing spaces,
  and moving the extracted folder.
- Portable payload hashes, license/notices, local Data retention, relative UTF-16
  folder-icon metadata and the extractor's folder/helper file attributes.
- Portable ZIP extraction and the absence of installation registration/shortcuts
  after Portable operations.
- Neither installer nor extractor leaves the application running in silent mode.
- Real SetupAPI enumeration: 90 records, 61 present, 29 disconnected and zero
  unknown-presence records on this runner. Present records were excluded from
  the review list. Device names/instance IDs were not logged, and removal was not invoked.

## Bug found and fixed

The first installation test found that the Portable extractor reparsed `/D=` with
NSIS `GetOptions`, truncating paths at spaces. The fix defines the default using
`InstallDir "$EXEDIR\DeviceCleanup-Portable"` and preserves NSIS's built-in `/D=`
parsing. Both default-location and custom-path tests passed after the fix.

The published v0.4.2 files predate the fix. For those files, use the default
Portable extraction destination and move the whole folder, or use the ZIP.

## Review artifacts

Open the successful run above and find its **Artifacts** section:

- `DeviceCleanup-v0.4.2-win-x64`, artifact ID `16067739786`: unsigned Setup,
  Portable EXE, Portable ZIP, source archive and checksums built from the recorded
  source commit. This is a review candidate with fixes, not the published v0.4.2 binaries.
- `Windows-install-validation-47839788548`, artifact ID `16068877955`: JSON
  installation report with OS/build and individual check results.

Artifact availability follows GitHub's retention policy. Record the source commit
and hashes when evaluating these files; the version label alone does not distinguish
the review candidate from the older published files.

## Remaining Windows 11 validation

These are native tests on the recorded Windows Server runner. Interactive
installation/UAC, visible Explorer icons, launching shortcuts, themes, languages,
DPI, preference persistence through the application UI and real device removal
on Windows 11 remain manual tasks in the [checklist](../WINDOWS-VALIDATION.md).
The run does not establish a successful upgrade from every earlier app version.
This run tested unsigned builds. For the current signing status, see the
[code signing policy](../../CODE_SIGNING.md).
