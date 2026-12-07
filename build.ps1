param(
    [ValidateSet('win-x64', 'win-arm64')]
    [string]$Runtime = 'win-x64',
    [switch]$SkipInstaller,
    [string]$Makensis = 'makensis'
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $project = 'src/Cleaner.Windows/Cleaner.Windows.csproj'
    [xml]$projectXml = Get-Content $project
    $version = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $icon = Join-Path $PSScriptRoot 'src/Cleaner.Windows/Assets/App.ico'
    $license = Join-Path $PSScriptRoot 'LICENSE'
    if (-not (Test-Path $icon)) { throw 'The approved Assets/App.ico is required.' }
    if (-not $SkipInstaller -and $Runtime -ne 'win-x64') {
        throw 'Setup is currently packaged for win-x64. Use -SkipInstaller for ARM64 builds.'
    }
    if (-not $SkipInstaller -and -not (Get-Command $Makensis -ErrorAction SilentlyContinue)) {
        throw 'NSIS 3 is required for Setup. Install NSIS or pass -SkipInstaller.'
    }
    dotnet run --project tests/Cleaner.Tests -c Release
    if ($LASTEXITCODE -ne 0) { throw 'Validation failed.' }

    $portable = Join-Path $PSScriptRoot "artifacts/app/$Runtime/portable"
    $installed = Join-Path $PSScriptRoot "artifacts/app/$Runtime/installed"
    $release = Join-Path $PSScriptRoot 'artifacts/release'
    New-Item -ItemType Directory -Force $release | Out-Null
    foreach ($distribution in @(@{ Directory = $portable; Portable = 'true' }, @{ Directory = $installed; Portable = 'false' })) {
        dotnet publish $project -c Release -r $Runtime --self-contained true `
            "-p:PortableBuild=$($distribution.Portable)" `
            -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
            -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false `
            -o $distribution.Directory
        if ($LASTEXITCODE -ne 0) { throw 'Publish failed.' }
    }

    $stage = Join-Path $PSScriptRoot "artifacts/staging/DeviceCleanup-Portable-$Runtime"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Force $stage | Out-Null
    Copy-Item (Join-Path $portable 'DeviceCleanup.exe') $stage
    Copy-Item 'README.md' (Join-Path $stage 'README.txt')
    Copy-Item $license (Join-Path $stage 'LICENSE.txt')
    Copy-Item $icon (Join-Path $stage 'DeviceCleanup.ico')
    Copy-Item 'packaging/desktop.ini' (Join-Path $stage 'desktop.ini')
    New-Item -ItemType Directory -Force (Join-Path $stage 'Data') | Out-Null

    # Preserve the licenses of the exact self-contained runtime packs used above.
    $assets = Get-Content 'src/Cleaner.Windows/obj/project.assets.json' -Raw | ConvertFrom-Json
    $downloads = @($assets.project.frameworks.PSObject.Properties | ForEach-Object { $_.Value.downloadDependencies })
    $noticeParts = [System.Collections.Generic.List[string]]::new()
    $noticeParts.Add((Get-Content 'THIRD-PARTY-NOTICES.md' -Raw).Trim())
    foreach ($packName in @("Microsoft.NETCore.App.Host.$Runtime", "Microsoft.NETCore.App.Runtime.$Runtime", "Microsoft.WindowsDesktop.App.Runtime.$Runtime")) {
        $dependency = $downloads | Where-Object { $_.name -eq $packName } | Select-Object -First 1
        if (-not $dependency) {
            if ($packName -eq "Microsoft.NETCore.App.Host.$Runtime") {
                # Native SDK installs can provide apphost without a NuGet download.
                $noticeParts.Add("$packName is supplied by the selected .NET SDK. The .NET runtime license and notices below also cover the app host from dotnet/runtime.")
                continue
            }
            throw "Resolved runtime pack is missing: $packName"
        }
        $versions = $dependency.version.Trim('[', ']').Split(',') | ForEach-Object { $_.Trim() }
        if ($versions.Count -ne 2 -or $versions[0] -ne $versions[1]) { throw "Runtime pack version is not exact: $packName" }
        $relative = Join-Path ($packName.ToLowerInvariant()) $versions[0]
        $pack = $assets.packageFolders.PSObject.Properties.Name |
            ForEach-Object { Join-Path $_ $relative } |
            Where-Object { Test-Path $_ -PathType Container } | Select-Object -First 1
        if (-not $pack) { throw "Runtime pack directory is missing: $packName" }
        $licenseFiles = @(Get-ChildItem $pack -File | Where-Object {
            $_.Name -match '^(LICENSE(\.TXT)?|THIRD[-_]?PARTY[-_]?NOTICES(\.TXT)?)$'
        } | Sort-Object Name)
        if (-not ($licenseFiles | Where-Object { $_.Name -match '^LICENSE' })) {
            throw "Runtime license is missing: $packName"
        }
        foreach ($file in $licenseFiles) {
            $noticeParts.Add("$packName $($versions[0]) / $($file.Name)")
            $noticeParts.Add((Get-Content $file.FullName -Raw).Trim())
        }
    }
    $notices = Join-Path $stage 'THIRD-PARTY-NOTICES.txt'
    [System.IO.File]::WriteAllText($notices, ($noticeParts -join "`n`n"), [System.Text.UTF8Encoding]::new($false))
    $portableFiles = @('DeviceCleanup.exe', 'DeviceCleanup.ico', 'desktop.ini', 'README.txt', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt')
    $fileHashes = $portableFiles | ForEach-Object {
        $hash = (Get-FileHash (Join-Path $stage $_) -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $_"
    }
    [System.IO.File]::WriteAllLines((Join-Path $stage 'SHA256.txt'), [string[]]$fileHashes)
    $portableZip = Join-Path $release "DeviceCleanup-Portable-$version-$Runtime.zip"
    # Include hidden helper files explicitly and preserve Windows folder flags.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    if (Test-Path $portableZip) { Remove-Item $portableZip -Force }
    $archive = [System.IO.Compression.ZipFile]::Open($portableZip, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        $rootEntry = $archive.CreateEntry('DeviceCleanup-Portable/')
        $rootEntry.ExternalAttributes = 0x11 # Directory + ReadOnly: Shell customization
        $dataEntry = $archive.CreateEntry('DeviceCleanup-Portable/Data/')
        $dataEntry.ExternalAttributes = 0x10
        foreach ($name in ($portableFiles + 'SHA256.txt')) {
            $entry = [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,
                (Join-Path $stage $name), "DeviceCleanup-Portable/$name", [System.IO.Compression.CompressionLevel]::Optimal)
            $entry.ExternalAttributes = switch ($name) {
                'desktop.ini' { 0x26 } # Archive + Hidden + System
                'DeviceCleanup.ico' { 0x22 } # Archive + Hidden
                default { 0x20 }
            }
        }
    } finally { $archive.Dispose() }

    if (-not $SkipInstaller) {
        $appFile = Join-Path $installed 'DeviceCleanup.exe'
        $output = Join-Path $release "DeviceCleanup-Setup-$version-$Runtime.exe"
        $sizeKB = [int][Math]::Ceiling((Get-Item $appFile).Length / 1024.0)
        $prefix = if ($env:OS -eq 'Windows_NT') { '/' } else { '-' }
        $arguments = @("${prefix}V3", "${prefix}WX", "${prefix}INPUTCHARSET", 'UTF8', "${prefix}DAPP_VERSION=$version", "${prefix}DAPP_FILE=$appFile",
            "${prefix}DOUTPUT_FILE=$output", "${prefix}DAPP_ICON=$icon", "${prefix}DAPP_SIZE_KB=$sizeKB",
            "${prefix}DAPP_LICENSE=$license", "${prefix}DAPP_NOTICES=$notices", 'packaging/DeviceCleanup.nsi')
        & $Makensis @arguments
        if ($LASTEXITCODE -ne 0) { throw 'Installer compilation failed.' }
        $portableOutput = Join-Path $release "DeviceCleanup-Portable-$version-$Runtime.exe"
        $arguments = @("${prefix}V3", "${prefix}WX", "${prefix}INPUTCHARSET", 'UTF8', "${prefix}DAPP_VERSION=$version",
            "${prefix}DPORTABLE_DIR=$stage", "${prefix}DAPP_ICON=$icon", "${prefix}DOUTPUT_FILE=$portableOutput", 'packaging/Portable.nsi')
        & $Makensis @arguments
        if ($LASTEXITCODE -ne 0) { throw 'Portable self-extractor compilation failed.' }
    }
    $checksums = Get-ChildItem $release -File | Where-Object { $_.Extension -in '.zip', '.exe' } | Sort-Object Name | ForEach-Object {
        $hash = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        "$hash  $($_.Name)"
    }
    [System.IO.File]::WriteAllLines((Join-Path $release 'SHA256SUMS.txt'), [string[]]$checksums)
    Write-Host "Built release artifacts in $release"
} finally {
    Pop-Location
}
