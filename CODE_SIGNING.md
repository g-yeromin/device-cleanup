# Code signing policy

## Current status

**The maintainer reported submitting the SignPath Foundation application on
2026-12-07. It is awaiting review. No application approval, completed SignPath
configuration or production certificate is claimed.**

The published v0.4.2 downloads are unsigned. The presence of this policy, an MIT
license, checksums or a successful CI build does not make a file digitally signed.
Signing integration will be enabled only after SignPath onboarding and verification.

## Responsible team

| Role | Maintainer |
| --- | --- |
| Author / committer | Georgiy Yeromin — [g-yeromin](https://github.com/g-yeromin) |
| Reviewer of external contributions | [g-yeromin](https://github.com/g-yeromin) |
| Release and signing approver | [g-yeromin](https://github.com/g-yeromin) |

This is currently a single-maintainer project. Contributors' changes, including
build scripts and workflows, require maintainer review before release. Adding a
signing approver requires an explicit maintainer decision and an update to this policy.

All members with repository or signing access must use multi-factor authentication.
GitHub and SignPath MFA must be confirmed by the maintainer during onboarding;
this document does not assert that account settings have already been verified.

## Eligible artifacts and metadata

Signing is limited to Device Cleanup binaries built from this public repository:

- the installed and Portable variants of `DeviceCleanup.exe`;
- the Setup executable and its generated uninstaller;
- the Portable self-extracting executable;
- the application executable inside the Portable ZIP.

Third-party runtime libraries and operating-system tools must not be submitted
as if they were authored by this project. They retain their upstream licenses
and signatures. [Third-party notices](THIRD-PARTY-NOTICES.md) describe the components.

Candidate builds use the product name **Device Cleanup** for project-owned PE
files. File descriptions distinguish Setup, Portable and the application.
The product version must equal the application version for the same build.
SignPath artifact configuration must enforce these restrictions before production
signing. Signing configuration is reviewed alongside the source and build scripts.

## Build provenance and approval

1. Review the exact release commit, dependencies, packaging scripts and workflows.
2. Build from that commit with the public Windows GitHub Actions workflow. Keep
   the run URL, commit SHA, artifact ID, test results and checksums for review.
3. Configure SignPath's GitHub build-origin verification and artifact restrictions.
   A manually uploaded binary without verified origin is not an acceptable substitute.
4. Require the maintainer's explicit manual approval for each production signing
   request/release. A Git tag or a successful build alone is not signing approval.
5. Sign the application payloads before packaging. The generated NSIS uninstaller
   needs its own signing stage before it is embedded; signing only Setup does not
   sign that uninstaller. Then sign Setup and the Portable extractor, and create
   the ZIP from the signed Portable payload.
6. Require trusted Authenticode signatures and timestamps, verify all expected
   signatures, and calculate final SHA-256 values after signing and packaging.
7. Publish the verified outputs as a new release. Preserve previously published
   unsigned releases and their hashes; do not silently replace their files.

Signing credentials must never be committed or printed in logs. After onboarding,
use SignPath's protected signing service and appropriately scoped CI access.
Pull requests must not receive production signing credentials or approval rights.

## SignPath attribution after approval

If the project is accepted and a release is actually signed through the service,
its signing policy and release page will include this attribution:

> Free code signing provided by [SignPath.io](https://signpath.io/),
> certificate by [SignPath Foundation](https://signpath.org/).

This is planned attribution, not a claim that the current downloads were signed
or that the project has already been accepted.

## Privacy and verification

See the [privacy policy](PRIVACY.md). The application does not send local device
reports to the signing service.

For a future signed release, check the file's Digital Signatures tab or use:

```powershell
Get-AuthenticodeSignature .\DeviceCleanup.exe
signtool verify /pa /all /v .\DeviceCleanup.exe
```

A valid signature identifies the signer and protects file integrity. It does not
remove the administrator requirement or guarantee that SmartScreen will never
show a warning.
