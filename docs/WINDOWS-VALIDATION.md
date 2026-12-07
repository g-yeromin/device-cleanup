# Windows 11 manual validation

This checklist records the native checks still needed alongside automated tests
and package/metadata validation. Run it on Windows 11 using the exact candidate
or release being evaluated. Record its version, distribution, Windows build,
display scaling and file SHA-256 with the results.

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
