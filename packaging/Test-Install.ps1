param([string]$Runtime = 'win-x64')
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# The fixed uninstall key and all-users shortcuts must only be exercised on a
# disposable runner, never over a user's existing Device Cleanup installation.
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') {
    throw 'Run this installation test only on a disposable GitHub-hosted Windows runner.'
}
$identity = [Security.Principal.WindowsIdentity]::GetCurrent()
if (-not ([Security.Principal.WindowsPrincipal]::new($identity)).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
    throw 'The installation test requires an elevated runner.'
}

Push-Location (Split-Path $PSScriptRoot -Parent)
$registry = [Microsoft.Win32.RegistryKey]::OpenBaseKey('LocalMachine', 'Registry64')
$keyName = 'SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\DeviceCleanup'
$defaultInstall = Join-Path $env:ProgramFiles 'DeviceCleanup'
$profileData = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'UnpluggedDeviceCleaner'
$shortcuts = @(
    (Join-Path ([Environment]::GetFolderPath('CommonDesktopDirectory')) 'Device Cleanup.lnk'),
    (Join-Path ([Environment]::GetFolderPath('CommonPrograms')) 'Device Cleanup.lnk')
)
$existingKey = $registry.OpenSubKey($keyName)
if ($existingKey -or (Test-Path $defaultInstall) -or (Test-Path $profileData) -or
    @($shortcuts | Where-Object { Test-Path $_ }).Count -gt 0 -or
    @(Get-Process DeviceCleanup -ErrorAction SilentlyContinue).Count -gt 0) {
    if ($existingKey) { $existingKey.Dispose() }
    $registry.Dispose()
    Pop-Location
    throw 'Existing application state detected. No installation test was started.'
}

$scratch = Join-Path $env:RUNNER_TEMP ("DeviceCleanup install test " + [Guid]::NewGuid().ToString('N'))
New-Item $scratch -ItemType Directory | Out-Null
$results = [Collections.Generic.List[object]]::new()
$report = [ordered]@{
    SchemaVersion = 1
    SourceCommit = (git rev-parse HEAD)
    WindowsCaption = (Get-CimInstance Win32_OperatingSystem).Caption
    WindowsVersion = [Environment]::OSVersion.Version.ToString()
    RunnerEnvironment = $env:RUNNER_ENVIRONMENT
    DeviceOperationsPerformed = $false
    AppLaunched = $false
    Results = $results
    Passed = $false
}
$reportFile = Join-Path $PWD 'artifacts/validation/windows-install.json'
$activeInstall = $null
$profileCreated = $false
$keepFiles = [Collections.Generic.List[string]]::new()

function Check([string]$Name, [bool]$Condition) {
    $results.Add([pscustomobject]@{ Name = $Name; Passed = $Condition })
    if (-not $Condition) { throw "FAIL: $Name" }
    Write-Host "PASS: $Name"
}
function Run-Package([string]$File, [string[]]$Arguments, [string]$WorkingDirectory = $scratch) {
    $process = Start-Process -FilePath $File -ArgumentList $Arguments -WorkingDirectory $WorkingDirectory -PassThru
    try {
        if (-not $process.WaitForExit(60000)) {
            $process.Kill()
            throw 'Package process exceeded its 60-second timeout.'
        }
        if ($process.ExitCode -ne 0) { throw "Package exit code: $($process.ExitCode)" }
    } finally { $process.Dispose() }
}
function Wait-Until([scriptblock]$Condition) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.Elapsed.TotalSeconds -lt 30) {
        if (& $Condition) { return }
        Start-Sleep -Milliseconds 200
    }
    throw 'Timed out waiting for package changes to finish.'
}
function Registration-Exists {
    $key = $registry.OpenSubKey($keyName)
    if (-not $key) { return $false }
    $key.Dispose()
    return $true
}
function Same-File([string]$Left, [string]$Right) {
    return (Get-FileHash $Left -Algorithm SHA256).Hash -eq (Get-FileHash $Right -Algorithm SHA256).Hash
}
function Verify-Installed([string]$Directory) {
    Check 'Installed executable matches the installed build' (Same-File "$Directory/DeviceCleanup.exe" $installedApp)
    Check 'Installer includes MIT license and runtime notices' ((Same-File "$Directory/LICENSE.txt" $licenseFile) -and (Test-Path "$Directory/THIRD-PARTY-NOTICES.txt"))
    $key = $registry.OpenSubKey($keyName)
    Check 'Installed apps registration exists in 64-bit HKLM' ($null -ne $key)
    try {
        Check 'Installed apps version and installation location match' ($key.GetValue('DisplayVersion') -eq $version -and $key.GetValue('InstallLocation') -eq $Directory)
        Check 'Silent uninstall command quotes the uninstaller path' ($key.GetValue('QuietUninstallString') -eq ('"' + $Directory + '\Uninstall.exe" /S'))
    } finally { $key.Dispose() }
    $shell = New-Object -ComObject WScript.Shell
    foreach ($path in $shortcuts) {
        Check 'All-users desktop/Start menu shortcut exists' (Test-Path $path)
        $shortcut = $shell.CreateShortcut($path)
        $icon = $shortcut.IconLocation -split ',(?=[^,]*$)'
        Check 'Shortcut target and icon refer to the installed application' ($shortcut.TargetPath -eq "$Directory\DeviceCleanup.exe" -and $icon.Count -eq 2 -and $icon[0].Trim('"') -eq "$Directory\DeviceCleanup.exe" -and [int]$icon[1] -eq 0)
    }
    Check 'Silent installation does not leave the application running' (@(Get-Process DeviceCleanup -ErrorAction SilentlyContinue).Count -eq 0)
}
function Verify-Uninstalled([string]$Directory, [string]$KeepFile) {
    Run-Package "$Directory/Uninstall.exe" @('/S')
    Wait-Until { -not (Registration-Exists) -and -not (Test-Path "$Directory/DeviceCleanup.exe") -and -not (Test-Path "$Directory/Uninstall.exe") }
    Check 'Uninstall removes registration and both shortcuts' (-not (Registration-Exists) -and @($shortcuts | Where-Object { Test-Path $_ }).Count -eq 0)
    Check 'Uninstall removes owned license and notice files' (-not (Test-Path "$Directory/LICENSE.txt") -and -not (Test-Path "$Directory/THIRD-PARTY-NOTICES.txt"))
    Check 'Uninstall preserves unrelated files in the install directory' ((Get-Content $KeepFile -Raw) -eq 'keep this file')
    Check 'Uninstall preserves per-user preferences and logs' ((Get-Content "$profileData/settings.json" -Raw) -eq $settings -and (Get-Content "$profileData/Logs/probe.txt" -Raw) -eq 'keep this log')
}
function Verify-Portable([string]$Directory, [bool]$ShellAttributes) {
    Check 'Portable executable matches its separate build' (Same-File "$Directory/DeviceCleanup.exe" $portableApp)
    Check 'Portable license, notices and Data directory exist' ((Same-File "$Directory/LICENSE.txt" $licenseFile) -and (Test-Path "$Directory/THIRD-PARTY-NOTICES.txt") -and (Test-Path "$Directory/Data" -PathType Container))
    $ini = [IO.File]::ReadAllBytes("$Directory/desktop.ini")
    Check 'Folder icon metadata is UTF-16 and uses a relative icon path' ($ini[0] -eq 255 -and $ini[1] -eq 254 -and [Text.Encoding]::Unicode.GetString($ini).Contains('IconResource=.\DeviceCleanup.ico,0'))
    if ($ShellAttributes) {
        Check 'Extractor sets folder and icon-helper attributes' (
            ([IO.File]::GetAttributes($Directory) -band [IO.FileAttributes]::ReadOnly) -ne 0 -and
            ([IO.File]::GetAttributes("$Directory/desktop.ini") -band ([IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::System)) -eq ([IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::System) -and
            ([IO.File]::GetAttributes("$Directory/DeviceCleanup.ico") -band [IO.FileAttributes]::Hidden) -ne 0)
    }
    Check 'Portable extraction does not register or install the application' (-not (Registration-Exists) -and @($shortcuts | Where-Object { Test-Path $_ }).Count -eq 0 -and -not (Test-Path $defaultInstall))
    Check 'Portable extraction does not leave the application running' (@(Get-Process DeviceCleanup -ErrorAction SilentlyContinue).Count -eq 0)
}

try {
    [xml]$project = Get-Content 'src/Cleaner.Windows/Cleaner.Windows.csproj'
    $version = [string]$project.Project.PropertyGroup.Version
    $report['AppVersion'] = $version
    $release = Join-Path $PWD 'artifacts/release'
    $setup = (Resolve-Path "$release/DeviceCleanup-Setup-$version-$Runtime.exe").Path
    $extractor = (Resolve-Path "$release/DeviceCleanup-Portable-$version-$Runtime.exe").Path
    $installedApp = (Resolve-Path "artifacts/app/$Runtime/installed/DeviceCleanup.exe").Path
    $portableApp = (Resolve-Path "artifacts/app/$Runtime/portable/DeviceCleanup.exe").Path
    $licenseFile = (Resolve-Path 'LICENSE').Path
    $settings = '{"DarkTheme":true,"Language":"fr"}'
    New-Item "$profileData/Logs" -ItemType Directory -Force | Out-Null
    $profileCreated = $true
    [IO.File]::WriteAllText("$profileData/settings.json", $settings)
    [IO.File]::WriteAllText("$profileData/Logs/probe.txt", 'keep this log')

    foreach ($directory in @($defaultInstall, (Join-Path $scratch 'Custom install path with spaces'))) {
        $activeInstall = $directory
        $arguments = if ($directory -eq $defaultInstall) { @('/S') } else { @('/S', "/D=$directory") }
        Run-Package $setup $arguments
        Verify-Installed $directory
        $keep = Join-Path $directory 'unrelated-probe.txt'
        [IO.File]::WriteAllText($keep, 'keep this file')
        $keepFiles.Add($keep)
        Run-Package $setup @('/S')
        Verify-Installed $directory
        Check 'Reinstall retains an existing custom path and unrelated files' ((Get-Content $keep -Raw) -eq 'keep this file')
        Verify-Uninstalled $directory $keep
        $activeInstall = $null
        Remove-Item -LiteralPath $keep
        Remove-Item -LiteralPath $directory
    }

    $downloads = Join-Path $scratch 'Download folder with spaces'
    $working = Join-Path $scratch 'Different working directory'
    New-Item $downloads, $working -ItemType Directory | Out-Null
    $copy = Join-Path $downloads 'Portable.exe'
    Copy-Item $extractor $copy
    Run-Package $copy @('/S') $working
    $portable = Join-Path $downloads 'DeviceCleanup-Portable'
    Verify-Portable $portable $true
    Check 'Default extraction is beside the archive, not in the working directory' (-not (Test-Path "$working/DeviceCleanup-Portable"))
    [IO.File]::WriteAllText("$portable/Data/settings.json", $settings)
    New-Item "$portable/Data/Logs" -ItemType Directory | Out-Null
    [IO.File]::WriteAllText("$portable/Data/Logs/probe.txt", 'portable log')
    Run-Package $copy @('/S') $working
    Check 'Repeated extraction preserves portable preferences and logs' ((Get-Content "$portable/Data/settings.json" -Raw) -eq $settings -and (Get-Content "$portable/Data/Logs/probe.txt" -Raw) -eq 'portable log')
    $moved = Join-Path $scratch 'Moved Portable folder'
    Move-Item -LiteralPath $portable -Destination $moved
    Verify-Portable $moved $true
    Check 'Moving the portable folder retains its Data files' ((Get-Content "$moved/Data/settings.json" -Raw) -eq $settings)

    $custom = Join-Path $scratch 'Custom extraction path with spaces'
    Run-Package $copy @('/S', "/D=$custom") $working
    Verify-Portable $custom $true
    $zipDestination = Join-Path $scratch 'ZIP extraction'
    [IO.Compression.ZipFile]::ExtractToDirectory("$release/DeviceCleanup-Portable-$version-$Runtime.zip", $zipDestination)
    Verify-Portable (Join-Path $zipDestination 'DeviceCleanup-Portable') $false
    $report.Passed = $true
} catch {
    $report['Error'] = $_.Exception.Message
    throw
} finally {
    if ($activeInstall -and (Test-Path "$activeInstall/Uninstall.exe")) {
        try { Run-Package "$activeInstall/Uninstall.exe" @('/S') } catch { Write-Warning 'Cleanup uninstall did not complete.' }
    }
    foreach ($path in $keepFiles) { if (Test-Path $path) { Remove-Item -LiteralPath $path } }
    if ((Test-Path $defaultInstall) -and @(Get-ChildItem $defaultInstall -Force).Count -eq 0) { Remove-Item -LiteralPath $defaultInstall }
    if ($profileCreated) {
        Remove-Item -LiteralPath "$profileData/settings.json", "$profileData/Logs/probe.txt" -ErrorAction SilentlyContinue
        if (@(Get-ChildItem "$profileData/Logs" -Force).Count -eq 0) { Remove-Item -LiteralPath "$profileData/Logs" }
        if (@(Get-ChildItem $profileData -Force).Count -eq 0) { Remove-Item -LiteralPath $profileData }
    }
    New-Item (Split-Path $reportFile -Parent) -ItemType Directory -Force | Out-Null
    $report | ConvertTo-Json -Depth 5 | Set-Content $reportFile -Encoding utf8
    Write-Host "Installation report: passed=$($report.Passed); checks=$($results.Count); OS=$($report.WindowsCaption); build=$($report.WindowsVersion)"
    $registry.Dispose()
    Pop-Location
}
