# Privacy policy

Device Cleanup is a local Windows utility. It has no application accounts,
advertising, telemetry, crash-report uploads or automatic update checks.

**This program will not transfer any information to other networked systems
unless specifically requested by the user or the person installing or operating it.**

The current application contains no network client or upload feature. It reads
Windows Plug and Play device information, displays it locally, and invokes the
Windows PnPUtil utility only for device removals selected and confirmed by the user.

## Information stored on your computer

- Preferences: the selected language and light/dark theme.
- Scan reports: device names, classes, instance and parent IDs, bus/location
  information, presence/problem/disable states, eligibility decisions, timestamps,
  application version, Windows version and architecture.
- Removal audit logs: device information, removal attempts, results and PnPUtil output.
- CSV files: device information exported to a location selected by the user.

Device identifiers and location paths can contain serial numbers. Reports may
therefore identify hardware associated with your computer. Review them before
sharing; the app does not send them to the maintainer or SignPath.

## Storage and deletion

| Distribution | Preferences and logs |
| --- | --- |
| Portable | `Data` beside `DeviceCleanup.exe` |
| Installed | `%LOCALAPPDATA%\UnpluggedDeviceCleaner` for the user running the app |

Preferences are stored in `settings.json`; reports and audit logs are in `Logs`.
Exports stay at the location you choose. The app does not automatically expire
these files. Close the app and delete the relevant files or data directory to
remove them. Uninstalling Setup retains per-user preferences and logs. Deleting
the Portable folder deletes data kept inside that folder.

## Windows and external websites

Windows device management, security checks, certificate validation and driver
services are controlled by Windows; this policy does not disable or describe all
network activity of the operating system.

Downloading releases, using GitHub, or applying for/signing builds with SignPath
involves those services separately from running the application:

- [GitHub privacy statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement)
- [SignPath Foundation service requirements](https://signpath.org/terms)
- [Microsoft privacy statement](https://privacy.microsoft.com/privacystatement)

Build/signing services receive release artifacts and build-origin information;
they do not receive users' device scans or local audit logs from this application.
SignPath signing is not active at the time this policy was introduced.
The maintainer must review the SignPath service's privacy notice during account
onboarding before providing contact or account information.

## Contact

Contact the maintainer through [g-yeromin on GitHub](https://github.com/g-yeromin).
Do not post unredacted device reports, secrets or other private information in
public issues. A privacy or security report can first describe the concern without
including identifying data.
