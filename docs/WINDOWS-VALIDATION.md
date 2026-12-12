# Windows 11 manual validation

This checklist records the native checks still needed alongside automated tests
and package/metadata validation. Run it on Windows 11 using the exact candidate
or release being evaluated. Record its version, distribution, Windows build,
display scaling and file SHA-256 with the results.

## Automated Windows runner coverage

The release workflow also runs `packaging/Test-Install.ps1` on a disposable,
elevated GitHub-hosted Windows runner. It checks default/custom silent installation,
desktop and Start menu shortcut targets/icons, 64-bit Installed apps registration,
reinstallation, silent uninstall and retention of preferences/logs and unrelated
files. Portable checks cover extraction beside the downloaded file from another
working directory, paths with spaces, repeated/custom extraction, moving the
folder, helper attributes and ZIP payloads.

The script refuses to run on a normal local machine or over existing Device Cleanup
state. It does not launch the application or remove device records. Its JSON report
records the actual Windows edition/build and is retained as a workflow artifact.
GitHub runners may use Windows Server; these results cover the recorded runner OS.

`tests/Cleaner.Windows.Tests` exercises the real SetupAPI enumeration backend in
read-only mode and checks that connected records are excluded. It logs counts,
not device identifiers, and never invokes the removal method.

Its separate `--selection` mode opens the real WinForms window with synthetic
devices and sends Windows mouse/keyboard messages to its table. It checks full
checkbox-cell clicks, the painted glyph, immediate selection/action updates,
Space, clearing, and blocked/disabled rows. No real device backend is used in this
mode and device removal is forbidden by the fake backend.

Interactive Windows 11 installation/UAC, visible folder icons, launching shortcuts,
UI/DPI, live language/theme persistence and actual device removal still require
the manual checks below. A same-version reinstall check is not a test of every
older-version upgrade path.

Completed automated results and a review-build link are recorded in the
[2026-12-07 Windows runner report](validation/2026-12-07-windows-runner.md).

## Setup

- Install to the default directory and confirm the application executable and
  uninstaller are present. New candidate builds also include license/notices files.
- Check desktop and Start menu shortcuts and the Windows Installed apps entry.
- Launch through both shortcuts and verify the displayed version and installed mode.
- Change language/theme, close the app and confirm preferences persist on relaunch.
- Uninstall through Installed apps. Check that the program files and shortcuts
  are removed while per-user settings/logs and unrelated files are retained.
- Test silent install and uninstall using the commands in [deployment documentation](../packaging/AUTOMATION.md).

## Portable

- Run the self-extractor and check that its default folder is beside the downloaded
  archive. Verify the app, Data directory and folder icon; new builds include licenses.
- Verify that the application identifies itself as Portable and saves preferences
  and logs in its Data directory.
- Extract an update over a copy of the portable folder and confirm existing Data
  is retained. Move the entire folder and verify that it still works.
- Check the ZIP alternative. Some ZIP tools may discard folder-icon attributes;
  distinguish that behavior from self-extractor results.

## Interface and device review

- Check English, Ukrainian, French, German and Spanish, both themes, keyboard
  navigation and the monitor's normal DPI/scaling.
- Click both the square and the surrounding area in the checkbox cell. Each
  click must toggle once and update the selection count immediately. Focus a
  checkbox with the keyboard and verify Space toggles it. Device-text clicks
  should focus the row without marking it; skipped rows must stay unselectable.
- Scan first. Confirm that scanning changes no device records.
- Check skip reasons, details/activity, search/filter behavior, CSV export and
  local scan reports/audit-log locations.
- Verify that a connected device and a deliberately disabled device cannot be
  selected for removal. Check that other interfaces require explicit manual mode.
- If testing actual removal, use a test system and a known unnecessary disconnected
  record; review its exact instance ID and the confirmation. Confirm the result
  in Device Manager and the audit log. Reconnection may reset individual settings.

Automated tests or a successful installer build do not mark these checks complete.
Do not post unredacted device identifiers or reports in public issues. This
checklist does not imply that SignPath signing has been approved or activated.
