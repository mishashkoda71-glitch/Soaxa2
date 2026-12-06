[CmdletBinding()]
param()

$ErrorActionPreference = "Stop"
$repoRoot = Split-Path -Parent $PSScriptRoot

function Get-RepoPath([string]$RelativePath) {
    return Join-Path $repoRoot $RelativePath
}

$jsonPaths = @(
    "config/defaults.json",
    "config/device-presets.json",
    "emulator/config/qemu-defaults.json"
)

foreach ($relativePath in $jsonPaths) {
    $path = Get-RepoPath $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required configuration file is missing: $relativePath"
    }

    Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -Depth 100 | Out-Null
    Write-Host "[OK] JSON: $relativePath"
}

$presetsPath = Get-RepoPath "config/device-presets.json"
$presets = Get-Content -LiteralPath $presetsPath -Raw | ConvertFrom-Json -Depth 100
$presetIds = @($presets.presets | ForEach-Object { [string]$_.id })
if ($presetIds.Count -ne (@($presetIds | Select-Object -Unique)).Count) {
    throw "Device preset IDs must be unique."
}

$launcherPath = Get-RepoPath "launcher/MainWindow.xaml.cs"
$xamlPath = Get-RepoPath "launcher/MainWindow.xaml"
$qemuServicePath = Get-RepoPath "launcher/QemuProcessService.cs"
$hostDiagnosticsPath = Get-RepoPath "launcher/HostDiagnosticsService.cs"
$launcherCode = Get-Content -LiteralPath $launcherPath -Raw
$xamlText = Get-Content -LiteralPath $xamlPath -Raw
$qemuServiceCode = Get-Content -LiteralPath $qemuServicePath -Raw
$hostDiagnosticsCode = Get-Content -LiteralPath $hostDiagnosticsPath -Raw

$codeProfileIds = @(
    [regex]::Matches($launcherCode, 'new\("([^"]+)"')
    | ForEach-Object { $_.Groups[1].Value }
)
$missingPresets = @($codeProfileIds | Where-Object { $_ -notin $presetIds })
$missingProfiles = @($presetIds | Where-Object { $_ -notin $codeProfileIds })
if ($missingPresets.Count -gt 0 -or $missingProfiles.Count -gt 0) {
    throw "Launcher and JSON device presets do not match. Missing JSON: $($missingPresets -join ', '); missing launcher: $($missingProfiles -join ', ')."
}
Write-Host "[OK] Launcher and JSON device profile IDs match."

try {
    [xml]$parsedXaml = $xamlText
}
catch {
    throw "MainWindow.xaml is not valid XML: $($_.Exception.Message)"
}
Write-Host "[OK] MainWindow.xaml is well-formed XML."

$handlerNames = @(
    [regex]::Matches(
        $launcherCode,
        '\b(?:private|public|protected)\s+(?:async\s+)?(?:void|Task(?:<[^>]+>)?)\s+([A-Za-z_]\w*)\s*\('
    ) | ForEach-Object { $_.Groups[1].Value }
)
$eventNames = @(
    [regex]::Matches($xamlText, '\b(?:Click|SelectionChanged)="([^"]+)"')
    | ForEach-Object { $_.Groups[1].Value }
)
$missingHandlers = @($eventNames | Where-Object { $_ -notin $handlerNames })
if ($missingHandlers.Count -gt 0) {
    throw "XAML event handlers are missing from MainWindow.xaml.cs: $($missingHandlers -join ', ')"
}
Write-Host "[OK] All XAML event handlers exist."

if ($qemuServiceCode -notmatch 'tcp:127\.0\.0\.1:\{qmpPort\},server=on,wait=off' -or
    $qemuServiceCode -notmatch 'hostfwd=tcp:127\.0\.0\.1:\{adbHostPort\}' -or
    $qemuServiceCode -notmatch 'FindAvailableLoopbackPort' -or
    $launcherCode -notmatch 'FindAvailableLoopbackPort' -or
    $launcherCode -notmatch 'RequestGuestShutdownAsync\(_qmpPort' -or
    (Get-Content -LiteralPath (Get-RepoPath "launcher/ApkInstallService.cs") -Raw) -notmatch '127\.0\.0\.1:\{adbHostPort\}') {
    throw "QEMU ADB/QMP endpoints must use dynamically allocated localhost-only ports."
}
Write-Host "[OK] QEMU management endpoint is loopback-only."

$qemuDefaultsPath = Get-RepoPath "emulator/config/qemu-defaults.json"
$qemuDefaults = Get-Content -LiteralPath $qemuDefaultsPath -Raw | ConvertFrom-Json -Depth 100
if ($qemuDefaults.network.adbForward.hostAddress -ne "127.0.0.1" -or
    $qemuDefaults.network.adbForward.guestPort -ne 5555 -or
    $qemuDefaults.network.adbForward.hostPort -ne 0 -or
    $qemuDefaults.network.adbForward.hostPortAllocation -ne "dynamic-loopback" -or
    $qemuDefaults.management.listenAddress -ne "127.0.0.1" -or
    $qemuDefaults.management.port -ne 0 -or
    $qemuDefaults.management.portAllocation -ne "dynamic-loopback") {
    throw "QEMU defaults must describe dynamic localhost-only ADB and QMP ports; zero is a launcher-side template sentinel."
}
Write-Host "[OK] QEMU config template matches dynamic localhost port allocation."

if ($hostDiagnosticsCode -notmatch 'GlobalMemoryStatusEx' -or
    $hostDiagnosticsCode -notmatch 'CreateReport' -or
    $launcherCode -notmatch 'HostDiagnosticsService\.CreateReport') {
    throw "Host diagnostics report must collect Windows host details and be wired into the launcher."
}
Write-Host "[OK] Host diagnostics report is wired and includes physical memory information."

if ($qemuServiceCode -notmatch 'maximumLogBytes' -or
    $qemuServiceCode -notmatch 'File\.Move\(path, backupPath, overwrite: true\)') {
    throw "QEMU log rotation is missing."
}
Write-Host "[OK] QEMU log rotation is configured."

if ($launcherCode -notmatch 'startedProcess\.Exited\s*\+=' -or
    $launcherCode -notmatch 'Dispatcher\.BeginInvoke' -or
    $launcherCode -notmatch 'Процесс QEMU завершился' -or
    $launcherCode -notmatch 'completedProcess\.Dispose\(\)') {
    throw "The launcher must report QEMU process exits on the UI thread and dispose completed process handles before relaunch."
}
Write-Host "[OK] QEMU exit notifications and completed-process cleanup are wired."

if ($launcherCode -notmatch 'ResolveInstanceId' -or
    $launcherCode -notmatch 'ResolveSettingsPath' -or
    $launcherCode -notmatch 'Path.Combine\(root, "Instances"' -or
    $launcherCode -notmatch 'FileShare\.None' -or
    $launcherCode -notmatch 'OpenNewInstanceButton_Click' -or
    $launcherCode -notmatch 'Path.GetDirectoryName\(_settingsPath\)!?, "Profiles"' -or
    $xamlText -notmatch 'OpenNewInstanceButton_Click' -or
    $xamlText -notmatch 'собственный QCOW2-диск') {
    throw "Named launcher instances must use isolated settings/profiles, an exclusive per-instance lock, and a separate-disk warning."
}
Write-Host "[OK] Named instances isolate settings and profiles and hold exclusive instance locks."

$diskLockPath = Get-RepoPath "launcher/QemuDiskLockService.cs"
$diskLockCode = Get-Content -LiteralPath $diskLockPath -Raw
$snapshotServiceCode = Get-Content -LiteralPath (Get-RepoPath "launcher/QemuDiskSnapshotService.cs") -Raw
if ($diskLockCode -notmatch 'FileShare\.None' -or
    $diskLockCode -notmatch '\.soaxa2\.lock' -or
    $diskLockCode -notmatch 'AcquireExclusiveForCreation' -or
    ($snapshotServiceCode -split 'QemuDiskLockService\.AcquireExclusive').Count -ne 5 -or
    $qemuServiceCode -notmatch 'QemuDiskLockService\.AcquireExclusive\(fullSourcePath\)' -or
    ($qemuServiceCode -split 'AcquireExclusiveForCreation').Count -ne 3 -or
    $launcherCode -notmatch 'AcquireActiveDiskLock\(disk\)' -or
    $launcherCode -notmatch 'ReleaseActiveDiskLock\(\)') {
    throw "QCOW2 disks must be exclusively locked during VM runtime, snapshot operations, and offline cloning."
}
Write-Host "[OK] QCOW2 sidecar locks protect VM runtime, snapshots, and cloning across SOAXA2 processes."

# Exercise the real lock service on the Windows CI host, not only source-pattern checks.
$lockSource = "#nullable enable" + [Environment]::NewLine + "global using System;" + [Environment]::NewLine + (Get-Content -LiteralPath $diskLockPath -Raw)
Add-Type -TypeDefinition $lockSource -ErrorAction Stop
$lockType = [AppDomain]::CurrentDomain.GetAssemblies() |
    ForEach-Object { $_.GetType("SOAXA2.Launcher.QemuDiskLockService", $false) } |
    Where-Object { $null -ne $_ } |
    Select-Object -First 1
if ($null -eq $lockType) {
    throw "QCOW2 disk lock service could not be loaded for runtime testing."
}
$publicStatic = [System.Reflection.BindingFlags]::Public -bor [System.Reflection.BindingFlags]::Static
$acquireExisting = $lockType.GetMethod("AcquireExclusive", $publicStatic)
$acquireNew = $lockType.GetMethod("AcquireExclusiveForCreation", $publicStatic)
if ($null -eq $acquireExisting -or $null -eq $acquireNew) {
    throw "QCOW2 disk lock methods are missing."
}

$lockTestRoot = Join-Path $env:TEMP ("SOAXA2-DiskLock-Test-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $lockTestRoot | Out-Null
try {
    $existingDisk = Join-Path $lockTestRoot "existing.qcow2"
    Set-Content -LiteralPath $existingDisk -Value "test-disk" -NoNewline
    $firstLock = $acquireExisting.Invoke($null, [object[]]@($existingDisk))
    try {
        $blocked = $false
        try {
            $secondLock = $acquireExisting.Invoke($null, [object[]]@($existingDisk))
            $secondLock.Dispose()
        }
        catch [System.Reflection.TargetInvocationException] {
            if ($_.Exception.InnerException -isnot [System.IO.IOException]) { throw }
            $blocked = $true
        }
        if (-not $blocked) {
            throw "A second process was not blocked from acquiring an in-use QCOW2 lock."
        }
    }
    finally {
        $firstLock.Dispose()
    }

    $newDisk = Join-Path $lockTestRoot "new.qcow2"
    $creationLock = $acquireNew.Invoke($null, [object[]]@($newDisk))
    try {
        $creationBlocked = $false
        try {
            $secondCreationLock = $acquireNew.Invoke($null, [object[]]@($newDisk))
            $secondCreationLock.Dispose()
        }
        catch [System.Reflection.TargetInvocationException] {
            if ($_.Exception.InnerException -isnot [System.IO.IOException]) { throw }
            $creationBlocked = $true
        }
        if (-not $creationBlocked) {
            throw "Concurrent QCOW2 creation was not protected by an exclusive lock."
        }
    }
    finally {
        $creationLock.Dispose()
    }
}
finally {
    Remove-Item -LiteralPath $lockTestRoot -Recurse -Force -ErrorAction SilentlyContinue
}
Write-Host "[OK] QCOW2 lock service blocks concurrent access and concurrent disk creation at runtime."

$projectPath = Get-RepoPath "launcher/SOAXA2.Launcher.csproj"
[xml]$project = Get-Content -LiteralPath $projectPath -Raw
$targetFrameworks = @($project.Project.PropertyGroup | ForEach-Object { $_.TargetFramework } | Where-Object { $_ })
if ("net8.0-windows" -notin $targetFrameworks -or $project.Project.PropertyGroup.UseWPF -notcontains "true") {
    throw "Launcher project must target net8.0-windows and enable WPF."
}
Write-Host "[OK] Launcher project targets .NET 8 Windows WPF."

$diagnosticBundlePath = Get-RepoPath "launcher/DiagnosticBundleService.cs"
$diagnosticBundleCode = Get-Content -LiteralPath $diagnosticBundlePath -Raw
if ($diagnosticBundleCode -notmatch 'ZipArchive' -or
    $diagnosticBundleCode -notmatch 'host-diagnostics.txt' -or
    $diagnosticBundleCode -notmatch 'qemu.log' -or
    $diagnosticBundleCode -notmatch 'Launcher settings and personal account data are not included' -or
    $launcherCode -notmatch 'DiagnosticBundleService.Create' -or
    $xamlText -notmatch 'ExportDiagnosticBundleButton_Click') {
    throw "Diagnostic ZIP export must include host diagnostics and QEMU logs, exclude settings/account data, and be wired into the launcher."
}
Write-Host "[OK] Diagnostic ZIP export is wired and avoids bundling launcher settings."
$snapshotServicePath = Get-RepoPath "launcher/QemuDiskSnapshotService.cs"
$snapshotServiceCode = Get-Content -LiteralPath $snapshotServicePath -Raw
if ($snapshotServiceCode -notmatch 'snapshot' -or
    $snapshotServiceCode -notmatch 'ValidateName' -or
    $snapshotServiceCode -notmatch 'CommandTimeout' -or
    $snapshotServiceCode -notmatch '\["-f", "qcow2", "snapshot"' -or
    $launcherCode -notmatch 'QemuDiskSnapshotService.CreateAsync' -or
    $launcherCode -notmatch 'QemuDiskSnapshotService.RestoreAsync' -or
    $launcherCode -notmatch 'GetSnapshotInputs' -or
    $xamlText -notmatch 'CreateSnapshotButton_Click' -or
    $xamlText -notmatch 'RestoreSnapshotButton_Click') {
    throw "QCOW2 snapshot management must validate names, use bounded commands, and be wired to the launcher."
}
Write-Host "[OK] QCOW2 snapshot management is wired with stopped-VM and name validation."
if ($launcherCode -notmatch 'TryBeginSnapshotOperation' -or
    $launcherCode -notmatch 'EndSnapshotOperation' -or
    ([regex]::Matches($launcherCode, 'finally\s*\{\s*EndSnapshotOperation\(\);\s*\}')).Count -ne 4) {
    throw "All four QCOW2 snapshot actions must share a single-operation guard and release it in finally."
}
Write-Host "[OK] QCOW2 snapshot actions are serialized and release the busy state."

if ($launcherCode -notmatch 'GetProfileDirectory' -or
    $launcherCode -notmatch 'SaveProfileButton_Click' -or
    $launcherCode -notmatch 'LoadProfileButton_Click' -or
    $launcherCode -notmatch 'DeleteProfileButton_Click' -or
    $xamlText -notmatch 'ProfileNameText') {
    throw "Named launcher configuration profiles must support save, load, and delete actions."
}
Write-Host "[OK] Named launcher configuration profiles are wired."

$saveProfileHandlerStart = $launcherCode.IndexOf("private void SaveProfileButton_Click")
$saveProfileHandlerEnd = $launcherCode.IndexOf("private void LoadProfileButton_Click")
if ($saveProfileHandlerStart -lt 0 -or $saveProfileHandlerEnd -le $saveProfileHandlerStart) {
    throw "Named profile save handler could not be located for safety checks."
}
$saveProfileHandler = $launcherCode.Substring(
    $saveProfileHandlerStart, $saveProfileHandlerEnd - $saveProfileHandlerStart)
if ($saveProfileHandler.IndexOf("GetNamedProfilePath()") -gt $saveProfileHandler.IndexOf("SaveCurrentSettings") -or
    $saveProfileHandler -notmatch 'File\.Exists\(path\)' -or
    $saveProfileHandler -notmatch 'MessageBoxResult\.Yes') {
    throw "Profile names must be validated before saving settings and existing profiles must require overwrite confirmation."
}
Write-Host "[OK] Profile saves validate the name first and confirm overwrites."
$moduleCatalogPath = Get-RepoPath "launcher/DllModuleCatalogService.cs"
$moduleCatalogCode = Get-Content -LiteralPath $moduleCatalogPath -Raw
if ($moduleCatalogCode -notmatch 'SearchOption.TopDirectoryOnly' -or
    $moduleCatalogCode -notmatch 'Path.GetFileName' -or
    $moduleCatalogCode -notmatch 'StringComparer.OrdinalIgnoreCase' -or
    $moduleCatalogCode -notmatch 'InvalidDataException' -or
    $moduleCatalogCode -notmatch 'File.Move' -or
    $moduleCatalogCode -notmatch 'Installed' -or
    $moduleCatalogCode -notmatch 'Disabled' -or
    $moduleCatalogCode -match 'LoadLibrary|CreateRemoteThread|WriteProcessMemory' -or
    $launcherCode -notmatch 'DllModuleCatalogService.SetEnabled' -or
    $xamlText -notmatch 'RefreshDllModulesButton_Click') {
    throw "DLL catalog must safely organize files without process injection or DLL loading."
}
Write-Host "[OK] AXIOM DLL catalog organizes files only and does not inject or load them."







Write-Host "SOAXA2 repository integrity checks passed."
