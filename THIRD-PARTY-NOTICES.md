# Third-party components and notices

The [MIT license](LICENSE) covers this project's original source, build scripts,
translations and application artwork. It does not replace third-party copyrights
or licenses.

| Component | Purpose | Upstream license / information |
| --- | --- | --- |
| .NET runtime and app host | Included in self-contained application builds | [.NET runtime MIT license](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) and [third-party notices](https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT) |
| .NET Windows Desktop / Windows Forms | Included UI/runtime components | [Windows Desktop license](https://github.com/dotnet/windowsdesktop/blob/main/LICENSE), [Windows Forms license](https://github.com/dotnet/winforms/blob/main/LICENSE.TXT) |
| NSIS and its standard components | Installer, uninstaller and Portable extractor | [NSIS licensing information](https://nsis.sourceforge.io/License) |
| Windows SetupAPI, Configuration Manager and PnPUtil | Operating-system interfaces/tools used at runtime | Supplied by Windows; not redistributed or relicensed by this project |

The source projects have no additional application `PackageReference`
dependencies. The SDK downloads framework/runtime packs for self-contained
publishing. Building also uses the .NET SDK, PowerShell, NSIS, Git and GitHub
Actions; tool/action licenses remain with their upstream projects.

New packages include `LICENSE.txt` and `THIRD-PARTY-NOTICES.txt`. The latter
contains this component overview followed by the license/notice files from the
exact .NET runtime and Windows Desktop runtime packs resolved for that build.
The app host shares the .NET runtime licensing; its pack's notice files are also
included when it is resolved separately from NuGet. Native SDK installations can
supply apphost directly. The build fails if the resolved runtime packs' license
files cannot be located.

The existing v0.4.2 release predates this packaging change and has not been
replaced. Do not treat its old archives as containing these newly added files.
