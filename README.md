# SOAXA2 — System Open AXIOM Android Second Generation

**Status: Developer Preview / first-boot bring-up**

SOAXA2 is a Windows 11 x64 launcher and QEMU-based Android virtual-device experiment. The repository contains the launcher and integration scaffolding; it does **not** include QEMU binaries or a bootable Android guest image.

## What currently exists

- WPF launcher targeting .NET 8 for Windows x64.
- QEMU TCG launch configuration (software emulation; Hyper-V is not required).
- QCOW2 virtual-disk creation, format/size validation, and offline tester-disk cloning.
- QEMU version and selected-disk diagnostics.
- Separate QEMU stdout/stderr logs per launcher process at `%LOCALAPPDATA%\SOAXA2\Logs\qemu-<instance>.log`, rotated at 5 MiB with one backup.
- Exportable Windows host diagnostics report with OS/architecture, processor count, physical RAM, system-drive free space, and configured QEMU/Android file paths.
- Exportable ZIP support bundle containing the host report and available QEMU logs; launcher settings and account data are excluded.
- Guest shutdown request through a dynamically allocated QMP monitor port bound to host loopback only; the launcher stays open while QEMU is still using the virtual disk.
- QEMU process-exit notifications in the launcher, including the exit code and the per-instance log path; completed process handles are cleaned up before a later relaunch.
- APK selection and ADB installation workflow through a dynamically allocated host-loopback port forwarded to guest TCP port 5555, provided the guest exposes ADB.
- Persistent launcher settings under `%LOCALAPPDATA%\SOAXA2\Configs\settings.json`.
- Named local configuration profiles with save, load, and delete operations.
- QCOW2 internal snapshots with create, list, restore, and delete operations; destructive actions require confirmation and the guest must be shut down.
- AXIOM DLL catalog organizer for moving files between `Installed` and `Disabled`; it does not load DLLs into games or inject into processes.
- Named launcher instances can be opened from the UI with isolated settings/profile folders and exclusive instance-name locks. A second cross-process QCOW2 lock protects VM runtime, snapshots, and cloning from conflicting SOAXA2 operations. Each process also gets dynamic localhost ADB/QMP ports and its own QEMU log.
- A safe Root preference guard: startup is blocked if Root is requested before a validated KernelSU guest profile exists.

## Not implemented or not yet validated

- No Android guest image is bundled or boot-tested in this repository.
- Host diagnostics do not yet detect firmware virtualization state, GPU capabilities, or supported guest render backends.
- Diagnostic ZIP logs can contain local paths; review the archive before sharing it.
- QEMU is not bundled; users must supply a Windows build containing `qemu-system-x86_64.exe` and `qemu-img.exe`.
- ADB installation depends on the guest image enabling `adbd` on TCP port 5555; this is not guaranteed by every image.
- Device identity templates do not spoof a real handset.
- Display resolution, DPI, renderer, FPS controls, FPS overlay, audio tuning, game input mapping, and actual graphics/input integration are not connected to a working guest implementation.
- Snapshot, profile, and DLL-catalog code has passed source-integrity checks, but has not yet been runtime-tested against a real QEMU/Android installation.
- KernelSU Next has not been built or boot-tested for the selected Android guest. Root remains unavailable.
- Google Play, Play Services, Google sign-in, and Gmail are not installed or supported yet. Proprietary Google components must not be redistributed without authorization.
- DLL folders are storage scaffolding only; no DLL loader or game-process injection feature is implemented.

A successful Windows launcher build proves only that the launcher compiles. It does not prove Android boots, graphics acceleration works, APK installation succeeds, Root works, or Google services are available.

## Requirements

- Windows 11 x64.
- .NET 8 SDK to build from source.
- A compatible Windows QEMU package with `qemu-system-x86_64.exe` and `qemu-img.exe` in the same directory.
- A compatible x86_64 Android installer ISO supplied by the tester.
- Free disk space for a dynamically allocated QCOW2 disk (the default virtual capacity is 32 GiB).
- Android SDK Platform-Tools (`adb.exe`) only if installing APKs through the launcher.

The initial QEMU profile uses TCG software emulation. Expect low performance compared with hardware-accelerated Android emulators. The project does not require Hyper-V.

## Build

From the repository root in PowerShell:

```powershell
.\launcher\Build.ps1 -Configuration Release
```

Or:

```powershell
dotnet restore .\launcher\SOAXA2.Launcher.csproj
dotnet build .\launcher\SOAXA2.Launcher.csproj --configuration Release --no-restore
```

GitHub Actions builds a self-contained Windows x64 launcher artifact when launcher source or its workflow changes.

## First-boot test

1. Build or download the Windows x64 launcher artifact from the repository's Actions page.
2. Select the Windows QEMU executable.
3. Select an x86_64 Android installer ISO.
4. Create a new QCOW2 disk and boot the ISO.
5. Install Android to the virtual disk, then shut down the guest.
6. Clear the ISO path and boot from the QCOW2 disk.
7. Test ADB only after the guest has fully booted and enabled its TCP listener on port 5555.
8. Clone the powered-off QCOW2 disk before giving a separate test profile to another tester.

Never open the same writable QCOW2 file from two running VM instances. Keep backups before testing unfamiliar system images or applications.

## Security and account guidance

- Treat third-party Android images, APKs, and user-provided DLLs as untrusted executable code.
- Verify image and APK publishers and hashes before use.
- The ADB host forwarding rule and QEMU management monitor bind to dynamically allocated `127.0.0.1` ports; neither is intended to be exposed to a LAN.
- Android 9-era images are old and should be used only for isolated compatibility experiments, not sensitive accounts or personal data.
- Never enter Google passwords, recovery codes, or payment information into an untrusted guest image.

## Project documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Android guest image selection](docs/ANDROID_GUEST_SELECTION.md)
- [Roadmap](docs/ROADMAP.md)
- [Android image setup](docs/ANDROID_IMAGE_SETUP.md)
- [KernelSU x86_64 plan](docs/KERNELSU_X86_64_PLAN.md)
- [Google services plan](docs/GOOGLE_SERVICES.md)
