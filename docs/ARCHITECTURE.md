# SOAXA2 Architecture

**Project name:** System Open AXIOM Android Second Generation  
**Host:** Windows 11 x64  
**Virtualization core:** QEMU  
**Guest:** Android  
**Root integration:** KernelSU (where supported by the selected kernel/image)  
**Hyper-V:** Not a required dependency

## Product goals

SOAXA2 is a configurable Android virtual-device platform for gaming, app compatibility testing, and Android development. It is not a BlueStacks clone: its device profiles, rendering controls, instance management, and AXIOM modules are designed as independent components.

## Planned repository layout

```text
Soaxa2/
├── android/                 # Android images, system integration and build metadata
├── config/                  # Default settings and device profile definitions
├── docs/                    # Architecture and development plan
├── emulator/
│   ├── config/              # QEMU machine and device configuration
│   └── qemu/                # QEMU integration and launch layer
├── kernel/
│   ├── build/               # Kernel build configuration and scripts
│   └── kernelsu/            # KernelSU integration notes and patches
├── launcher/                # Windows desktop launcher and settings UI
├── modules/
│   ├── dll/                 # User-provided game DLL modules (Windows-side integrations)
│   ├── plugins/              # SOAXA2 extensions
│   └── visuals/              # Supported visual add-ons and presets
└── scripts/                 # Setup, validation and developer scripts
```

The runtime installer will create the user-facing directories under the selected installation directory. The default Windows application directory is `%ProgramFiles%\SOAXA2`; per-user writable settings, logs, caches, and profiles belong under `%LOCALAPPDATA%\SOAXA2` so normal use does not require administrator rights.

## Main components

### 1. Emulator Core
- Owns QEMU process lifecycle, virtual machine configuration, storage, networking, and snapshots.
- The first launcher integration targets an x86_64 Android guest disk in QCOW2 format.
- The initial Windows launch profile uses QEMU TCG software emulation (`-accel tcg,thread=multi`) and a standard VGA device. This avoids a Hyper-V dependency but can be substantially slower than hardware-assisted virtualization.
- Users select the QEMU executable and Android QCOW2 disk image in the launcher. No Android image or QEMU binary is bundled yet.
- The initial QEMU launch profile is a bring-up path, not a guarantee that every Android image boots or that advanced GPU acceleration is available.
- Exposes a stable internal interface to the launcher.
- Uses only acceleration backends actually available on the host. Windows builds must not silently depend on Hyper-V. A software-emulation fallback may be provided, with a clear performance notice.
- Hardware acceleration availability must be detected at runtime; do not promise a specific speed before checking host CPU and firmware settings.

### 2. Android and Kernel
- Android system images are versioned independently from the Windows launcher.
- Kernel and Android image compatibility is recorded per build.
- KernelSU is optional and disabled by default.
- The launcher stores the user's Root preference. Until a compatible KernelSU-enabled guest kernel/boot image is integrated and validated, enabling Root must stop VM startup with a clear warning; it must never silently boot an unrooted guest while claiming Root is active.
- Once supported images exist, changing the Root mode takes effect only after a full guest shutdown and restart. Root permission grants remain managed inside the guest by KernelSU.
- ADB is exposed through an explicit per-instance setting.

### 2A. Google Apps and account services
- Google Play Store, Play Services, Google app, and Gmail are proprietary components; SOAXA2 must not redistribute them without authorization.
- The guest build may support a user-supplied, licence-compatible GApps package, but only after its Android API level, x86_64 architecture, system partition requirements, and installation method are validated.
- Ordinary `adb install` of individual APKs is not a substitute for a complete privileged GApps integration.
- microG is an optional open-source compatibility layer, not official Google Play Services; it requires ROM signature-spoofing support and independent app testing.
- Do not report Google services as supported until Play Store, Play Services, sign-in, Gmail, notifications, and restart behavior have passed tests on the exact guest image.

### 3. Device Manager
Each virtual device profile may define:
- Display name, manufacturer, brand, model, and device identifier properties.
- Android image/API level compatibility.
- Screen width, height, density (DPI), orientation, and refresh-rate target.
- Virtual CPU count and RAM allocation.
- Available virtual sensors and location simulation settings.

A profile changes the virtual device configuration and reported Android properties where supported. It does not turn QEMU into the physical handset or guarantee that every application will accept the profile. Presets must be data-driven and user-editable.

### 4. Graphics and FPS
- A renderer abstraction separates the launcher settings from the selected graphics implementation.
- Renderer choices are shown only when supported by the installed QEMU build, host GPU, drivers, and guest image.
- Provide an **Auto** option and a safe fallback.
- The default frame-rate cap is **120 FPS**.
- The effective frame rate is bounded by the guest, game, renderer, host display, and selected cap. The UI must explain when 120 FPS cannot be achieved; it must never imply that changing the cap guarantees that frame rate.
- Keep render quality, resolution, frame-rate cap, and display refresh rate as separate settings.

### 5. AXIOM Mod Center
- DLL files are Windows PE modules and are distinct from Android native `.so` libraries.
- User-provided game DLLs are stored separately from emulator binaries and Android system files.
- The product will not implement an automatic DLL classifier or a heuristic "cheat detector". It will not reject a module solely because of its filename or an automated cheat classification.
- DLL loading/injection is not assumed to be universally supported. Any integration must be opt-in, game-specific, technically compatible, and used only with games whose rules permit it.
- Modules must not be loaded into unrelated processes. Keep module enablement scoped to an explicit game profile.
- The absence of a SOAXA2 classifier does not disable Windows security controls or make unknown DLLs safe. The UI should communicate that user-provided executable code can affect the host.

### 6. Launcher and Settings
The launcher owns:
- Device profiles, named instance windows, per-instance settings/profile folders guarded by exclusive instance locks, and QCOW2 sidecar locks held during VM/snapshot/clone operations.
- CPU, RAM, display, renderer, FPS, audio, input, storage, network, and ADB settings.
- Module management and per-game profiles.
- Logs, diagnostics, snapshots, and update status.

## Configuration principles

- Ship conservative defaults and validate resource limits before starting a VM.
- Default FPS cap: 120.
- Default renderer: Auto.
- Persist user settings outside Program Files.
- Do not overwrite user profiles during updates.
- Show effective settings separately from requested settings when a host or guest limitation applies.

## Diagnostics and logging

- The launcher can export a host report containing Windows version/architecture, process architecture, logical processor count, physical/available RAM, system-drive free space, and the configured QEMU/Android file paths.
- Each launcher process writes QEMU stdout/stderr to its own `%LOCALAPPDATA%\\SOAXA2\\Logs\\qemu-<instance-id>.log`; each active log is rotated at 5 MiB to a single `.1` backup. Logging failures do not terminate QEMU event handling.
- The diagnostic ZIP includes the host report and available QEMU logs, but excludes launcher settings and account data. Logs may contain local paths; review them before sharing.
- The report does not claim to detect firmware virtualization state, GPU capabilities, or working Android render backends.

## Current implementation status

This document combines the target architecture with the current bring-up status. The Windows WPF launcher, QEMU process wrapper, QCOW2 disk/snapshot utilities, named launcher profiles, isolated named instances, host diagnostics, ADB installer workflow, and DLL file organizer exist in source. The Android guest image, guest boot, renderer, KernelSU integration, Google services, and in-guest features remain unselected or unvalidated. A launcher build is not evidence that the Android guest works.

## QCOW2 snapshots

The launcher uses the adjacent `qemu-img.exe` to manage internal QCOW2 snapshots. Create/list/restore/delete operations are blocked while the QEMU guest process is running. Snapshot names are restricted to 1–48 ASCII letters, digits, dots, underscores, and hyphens. Each qemu-img operation has a five-minute timeout. Restore and delete require an explicit confirmation in the UI. Snapshots are stored inside the selected QCOW2 image; they are not a substitute for an independent backup or a cloned disk.

## AXIOM DLL catalog boundary

The launcher can enumerate top-level `.dll` files in the configured `Installed` and `Disabled` folders and move a selected file between them. This is file organization only: the launcher does not call Windows DLL loading APIs, inject code into processes, modify protected game memory, or bypass anti-cheat. The user remains responsible for confirming that a module is permitted by the target game's rules. The default directory is `%ProgramFiles%\\SOAXA2\\Modules\\DLL`; writing there may require Windows folder permissions.
