# SOAXA2 Development Roadmap

This roadmap is staged so that each layer can be tested before the next one depends on it.

## Phase 0 — Repository foundation
- [x] Define the initial architecture and component boundaries.
- [x] Define default settings and device-profile format.
- [x] Add launcher build script and GitHub Actions build workflow.
- [ ] Add contribution workflow.
- [ ] Select and document a license with the project owner.

## Phase 1 — Windows host and QEMU proof of concept
- [x] Export host diagnostics for Windows version/architecture, logical CPU count, physical RAM, system-drive free space, and configured QEMU/Android files.
- [ ] Detect firmware virtualization capabilities, GPU details, and available render backends.
- [ ] Package or locate a pinned QEMU build.
- [ ] Start and stop a minimal test virtual machine.
- [x] Document the non-Hyper-V execution path and its performance trade-offs.
- [x] Add QEMU log rotation and exportable host diagnostic report.
- [ ] Add structured machine-readable runtime logs.
- [x] Add diagnostic ZIP export with host report and bounded QEMU log inclusion (review logs before sharing).

## Phase 2 — Android boot
- [ ] Select a maintained production Android x86_64 guest; see [Android guest image selection](ANDROID_GUEST_SELECTION.md).
- [ ] Validate the legacy Android-x86 9.0-r2 image only as a separate KernelSU proof-of-concept, not as the production guest.
- [ ] Boot Android to a usable interface.
- [ ] Validate storage, networking, input, audio, and ADB.
- [x] Add APK file selection and installation through ADB with localhost-only QEMU port forwarding (guest ADB listener still must be available).
- [ ] Record supported Android versions and known limitations.
- [ ] Select and integrate a compatible Google Apps package supplied by the user or a legally redistributable alternative; validate Play Store, Play Services, Google sign-in, and Gmail on the chosen x86_64 Android build.

## Phase 3 — Kernel and root
- [ ] Establish a reproducible kernel build.
- [ ] Match kernel configuration to the selected Android image.
- [ ] Pin the Android-x86 9.0-r2 source manifest and verify the exact 4.19.110 kernel source/configuration.
- [ ] Build a stock x86_64 kernel + matching modules/initramfs (Root OFF).
- [ ] Integrate KernelSU Next legacy at pinned commit e5f5ec998de88b9fc43c62cff8f7ae12d3f4800a in a separate kernel source tree; verify x86_64 kprobes/configuration.
- [ ] Build and QEMU-boot-test both kernel profiles against the same Android guest and disposable disks.
- [ ] Add profile manifests with source revisions and SHA-256 validation for kernel/initramfs/modules.
- [ ] Connect Root ON/OFF to validated boot-profile selection and clean guest restart; show actual active mode only after verification.
- [x] Add an optional Root preference in the launcher, disabled by default, with a safe startup guard until the guest integration is ready.

- [ ] Add KernelSU Next Manager and verify controlled su permissions.
- [x] Add an offline QCOW2 clone action for a separate tester disk; full multi-profile management remains planned.

## Phase 4 — Device Manager and settings
- [ ] Implement editable device profiles.
- [ ] Add manufacturer, brand, model, device identifiers, Android version, screen resolution, DPI, orientation, and refresh-rate target.
- [x] Add CPU-core and RAM allocation controls with host-aware validation.
- [ ] Add audio, network, storage, GPS, and virtual-sensor settings.

## Phase 5 — Rendering and FPS
- [ ] Implement renderer abstraction and capability detection.
- [ ] Expose supported rendering backends and an Auto mode.
- [ ] Set default FPS cap to 120.
- [ ] Add FPS overlay and frame-time diagnostics.
- [ ] Keep FPS cap, display refresh rate, and render resolution independent.
- [ ] Test fallback behavior when 120 FPS or a selected renderer is unsupported.

## Phase 6 — Gaming experience
- [ ] Keyboard and mouse mapping.
- [ ] Gamepad support.
- [ ] Per-game control profiles.
- [ ] Fullscreen and windowed modes.
- [ ] Per-game resolution, FPS, and graphics profiles.
- [x] Dynamic localhost ADB/QMP ports and separate QEMU logs allow separate launcher processes to avoid fixed-port collisions.
- [x] Named instance windows with isolated settings/profiles, exclusive instance-name locks, cross-process QCOW2 locks for VM/snapshot/clone operations, and dynamic per-process ADB/QMP ports/logs.
- [ ] Dedicated multi-instance dashboard with lifecycle controls and automated safeguards against selecting a QCOW2 disk already in use.

## Phase 7 — AXIOM Mod Center
- [x] Create separate storage folders for DLL modules, Android `.so` libraries, visuals, and plugins.
- [x] Add an AXIOM DLL catalog organizer to list files and move them between `Installed` and `Disabled` (no loading or injection).
- [ ] Add safe manual import/removal and per-game module profiles.
- [ ] Do not add automatic DLL cheat classification or filename-based blocking.
- [ ] Keep any game-specific module integration opt-in and limited to games that permit it.
- [ ] Document that third-party DLLs are executable code and can affect the Windows host.

## Phase 8 — Quality and release
- [x] QCOW2 internal snapshots: create, list, restore, and delete while the guest is shut down (runtime validation still pending).
- [x] Named local launcher configuration profiles: save, load, and delete settings sets independently of Android disk contents.
- [ ] Backup and import/export Android data and profiles.
- [x] Host diagnostics report and privacy-conscious ZIP support bundle (review logs before sharing).
- [ ] Crash recovery, stale-process detection, and guided recovery.
- [ ] Installer and uninstaller.
- [ ] Update mechanism and release checks.
- [ ] Compatibility matrix and clean-machine testing.

## Release rule

A feature is not considered complete because its settings control exists. It must be connected to a real implementation, validated on a supported host, and report unsupported configurations honestly.

## Phase 2B — Google ecosystem and tester readiness
- [ ] Select a maintained x86_64 Android guest and verify its Android API level.
- [ ] Support a user-supplied, version-matched Google Apps package where its licence permits; do not redistribute proprietary Google APKs without authorization.
- [ ] Verify Google Play Store, Play Services, Google account sign-in, Gmail, notifications, and app installation.
- [ ] Add a separate tester VM disk/profile cloned from the base image; keep tester data separate from the owner's profile.
- [ ] Test game APK installation and launch with a non-sensitive test account.
