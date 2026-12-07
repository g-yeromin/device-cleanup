# SignPath Foundation application preparation

Application page: <https://signpath.org/apply>

This is a preparation packet, not a submitted application or an acceptance notice.
Adapt the answers below to the current form. Enter contact/account information
directly in SignPath's form; do not commit private contact details or credentials.

## Project information

| Field | Answer |
| --- | --- |
| Project name | Device Cleanup |
| Maintainer | Georgiy Yeromin, GitHub `g-yeromin` |
| Maintainer profile | https://github.com/g-yeromin |
| Homepage / repository | https://github.com/g-yeromin/device-cleanup |
| License | MIT — https://github.com/g-yeromin/device-cleanup/blob/main/LICENSE |
| Downloads | https://github.com/g-yeromin/device-cleanup/releases/latest |
| Existing released version | v0.4.2, unsigned |
| Code signing policy | https://github.com/g-yeromin/device-cleanup/blob/main/CODE_SIGNING.md |
| Privacy policy | https://github.com/g-yeromin/device-cleanup/blob/main/PRIVACY.md |
| Build workflow | https://github.com/g-yeromin/device-cleanup/blob/main/.github/workflows/release-packages.yml |
| Successful released-build run | https://github.com/g-yeromin/device-cleanup/actions/runs/47828807678 |
| Team roles | Author, reviewer and signing approver: `g-yeromin` |
| Platform | Windows 11 x64; .NET 10 Windows Forms; self-contained binaries; NSIS packaging |

## Short description

Device Cleanup is an MIT-licensed Windows 11 utility for reviewing and removing
old, disconnected Plug and Play device entries from Device Manager while retaining
driver packages. It provides installed and portable distributions with a multilingual
graphical interface.

## Detailed description and system changes

Windows can retain device-instance entries after a USB drive is unplugged, a
headset is used in different ports, or hardware is replaced. Device Cleanup scans
these entries and explains eligibility and skip decisions. Scanning does not
change device configuration. No device is selected automatically.

The default mode only permits confirmed disconnected USB entries. Other or
unknown interfaces require explicit manual mode and selection. Connected,
manually disabled and unreadable-state records are blocked. The application
rechecks state before each removal and reviews child records before their parent.

After explicit selection and confirmation, the application calls the Windows
system PnPUtil with one exact instance ID. It does not use forced subtree removal,
delete driver packages, perform blanket registry cleaning or initiate a restart.
Administrator rights are required. Individual device settings may reset when a
record is removed; this is explained to the user. Local scan reports and audit
logs support review.

Setup installs the application, creates desktop/Start menu shortcuts and an
Installed apps entry, and includes an uninstaller. The portable extractor creates
an application folder and local Data directory without registering an installation.
Installation, removal and data-retention behavior are documented in the repository.

## Why code signing is requested

The project distributes Windows executables that request administrator rights for
device management. We would like users to verify the publisher and integrity of
the application, installer and portable extractor, with a verifiable connection
between the public source repository and the distributed binaries. The current
downloads are unsigned; signing has not yet been enabled.

## Privacy answer

The application has no accounts, advertising, telemetry, crash uploads, automatic
update checks or network upload functionality. Device reports, preferences and
audit logs stay on the user's computer. Reports can include hardware serial
numbers; users are advised to review them before sharing. GitHub/SignPath build
and signing services do not receive device reports from the application.

## Build and artifact provenance

The public Windows GitHub Actions workflow runs 49 automated scenarios and builds
both application variants, Setup, the Portable extractor and Portable ZIP from
source. It uploads build artifacts and records the exact source commit.

For an application-review candidate built from current `main`, run:

```text
gh workflow run release-packages.yml --repo g-yeromin/device-cleanup -f tag=v0.4.2 -f source_ref=main -f upload_to_release=false
```

The candidate is unsigned and does not replace the published v0.4.2 release. It
contains the new license/notices and normalized PE product metadata. Supply its
run URL, commit SHA and artifact ID if SignPath asks for current build evidence.
The earlier successful released-build run above predates the license/metadata
preparation; its binaries must not be presented as already signed or as containing
the newer license files.

### Verified review candidate

Prepared and checked on 2026-12-07:

| Evidence | Value |
| --- | --- |
| Successful Windows run | https://github.com/g-yeromin/device-cleanup/actions/runs/47833447551 |
| Source commit | `17f3e3f7163dd8395d64c5c420f25152bce9442e` |
| GitHub Actions artifact | `DeviceCleanup-v0.4.2-win-x64` |
| Artifact ID | `16066730247` |
| Artifact SHA-256, reported by GitHub | `f0e6df1ccdc5631c080a60f8bd478ea2a125951e0ac551818c604c6783217b5b` |
| Retention expiry reported at preparation time | `2027-03-07T13:42:17Z` |

The run passed all 49 scenarios and built both distributions on Windows. The
package-verification step checked the four project PE product names/versions,
MIT licenses in the Portable and source archives, runtime notices, internal
Portable checksums, folder-icon attributes and release checksums. Setup and the
Portable extractor compiled with warnings treated as errors and include the
license/notice payloads. Release upload was skipped, as requested for this
unsigned candidate. These checks do not claim native device-removal testing.

If the artifact expires, rebuild the recorded commit with `source_ref` set to the
full SHA above and `upload_to_release=false`, then record the new run/artifact ID.
Documentation-only commits after that source revision do not change which source
commit produced this candidate.

After onboarding, configure SignPath's GitHub origin verification, artifact and
metadata restrictions, and manual production approval. Account/project IDs,
artifact-configuration slugs, signing-policy slugs and credentials are assigned
during onboarding and are deliberately not invented in this repository.

## Maintainer actions before submission

- Confirm the contact name/email in the live application form and ownership of the repository.
- Confirm MFA is enabled for GitHub and for the SignPath account when created.
- Read and personally accept any applicable service terms; this preparation does
  not accept agreements or grant SignPath/GitHub App access on the maintainer's behalf.
- Confirm that the proposed single-maintainer author/reviewer/approver roles are accurate.
- Review the privacy and code signing policies and the build evidence.
- Submit the application and retain the response/reference privately.

## Reputation and review limits

This is a new project with an initial public release. Do not invent adoption,
download counts, independent reviews or an established user community. SignPath
Foundation requires a verifiable reputation for executable applications and may
decline or defer an application even if the license and technical requirements
are met. Acceptance is not guaranteed.

Official requirements checked on 2026-12-07:

- <https://signpath.org/terms>
- <https://signpath.org/apply>
