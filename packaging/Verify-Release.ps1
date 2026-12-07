param([string]$Runtime = 'win-x64')
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    [xml]$project = Get-Content 'src/Cleaner.Windows/Cleaner.Windows.csproj'
    $version = $project.Project.PropertyGroup.Version
    $release = Join-Path $PWD 'artifacts/release'
    $binaries = @(
        "artifacts/app/$Runtime/portable/DeviceCleanup.exe",
        "artifacts/app/$Runtime/installed/DeviceCleanup.exe",
        "$release/DeviceCleanup-Setup-$version-$Runtime.exe",
        "$release/DeviceCleanup-Portable-$version-$Runtime.exe"
    )
    foreach ($path in $binaries) {
        $info = [System.Diagnostics.FileVersionInfo]::GetVersionInfo((Resolve-Path $path).Path)
        if ($info.ProductName -ne 'Device Cleanup' -or $info.ProductVersion -ne $version) {
            throw "Unexpected product metadata: $path ($($info.ProductName), $($info.ProductVersion))"
        }
    }

    function Read-ZipText($Archive, [string]$Name) {
        $entry = $Archive.GetEntry($Name)
        if (-not $entry) { throw "Archive entry missing: $Name" }
        $reader = [System.IO.StreamReader]::new($entry.Open())
        try { return $reader.ReadToEnd() } finally { $reader.Dispose() }
    }
    function Get-ZipHash($Archive, [string]$Name) {
        $entry = $Archive.GetEntry($Name)
        if (-not $entry) { throw "Archive entry missing: $Name" }
        $stream = $entry.Open()
        try { return [Convert]::ToHexString([System.Security.Cryptography.SHA256]::HashData($stream)).ToLowerInvariant() }
        finally { $stream.Dispose() }
    }

    $zip = [System.IO.Compression.ZipFile]::OpenRead("$release/DeviceCleanup-Portable-$version-$Runtime.zip")
    try {
        $prefix = 'DeviceCleanup-Portable/'
        $license = Read-ZipText $zip ($prefix + 'LICENSE.txt')
        if ($license.Replace("`r`n", "`n") -ne (Get-Content 'LICENSE' -Raw).Replace("`r`n", "`n")) {
            throw 'Portable MIT license does not match the repository.'
        }
        $notices = Read-ZipText $zip ($prefix + 'THIRD-PARTY-NOTICES.txt')
        foreach ($component in @('Microsoft.NETCore.App.Host.', 'Microsoft.NETCore.App.Runtime.', 'Microsoft.WindowsDesktop.App.Runtime.', '.NET Foundation')) {
            if (-not $notices.Contains($component)) { throw "Missing third-party license: $component" }
        }
        $manifest = Read-ZipText $zip ($prefix + 'SHA256.txt')
        $entries = @($manifest -split '\r?\n' | Where-Object { $_ })
        if ($entries.Count -ne 6) { throw 'Expected six Portable payload hashes.' }
        foreach ($line in $entries) {
            if ($line -notmatch '^([a-f0-9]{64})  (.+)$') { throw 'Malformed Portable checksum.' }
            if ((Get-ZipHash $zip ($prefix + $Matches[2])) -ne $Matches[1]) { throw "Portable checksum mismatch: $line" }
        }
        if ($zip.GetEntry($prefix).ExternalAttributes -ne 0x11 -or
            $zip.GetEntry($prefix + 'desktop.ini').ExternalAttributes -ne 0x26) {
            throw 'Portable folder icon attributes were lost.'
        }
    } finally { $zip.Dispose() }

    $source = [System.IO.Compression.ZipFile]::OpenRead("$release/DeviceCleanup-source-$version.zip")
    try {
        $license = Read-ZipText $source "DeviceCleanup-source-$version/LICENSE"
        if ($license.Replace("`r`n", "`n") -ne (Get-Content 'LICENSE' -Raw).Replace("`r`n", "`n")) {
            throw 'Source archive MIT license does not match the repository.'
        }
    } finally { $source.Dispose() }
    foreach ($line in (Get-Content "$release/DeviceCleanup-$version-SHA256SUMS.txt")) {
        if ($line -notmatch '^([a-f0-9]{64})  (.+)$') { throw 'Malformed release checksum.' }
        $hash = (Get-FileHash (Join-Path $release $Matches[2]) -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($hash -ne $Matches[1]) { throw "Release checksum mismatch: $line" }
    }
    Write-Host 'Verified four PE products/versions, MIT licenses, runtime notices, Portable hashes/attributes and release checksums. Artifacts remain unsigned.'
} finally { Pop-Location }
