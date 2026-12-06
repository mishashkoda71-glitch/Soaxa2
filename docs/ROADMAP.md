# SOAXA2 Development Roadmap

This roadmap is staged so that each layer can be tested before the next one depends on it.

## Phase 0 — Repository foundation
- [x] Define the initial architecture and component boundaries.
- [x] Define default settings and device-profile format.
- [ ] Add build scripts and contribution workflow.
- [ ] Select and document a license with the project owner.

## Phase 1 — Windows host and QEMU proof of concept
- [ ] Detect Windows version, CPU virtualization capabilities, RAM, GPU, and available render backends.
- [ ] Package or locate a pinned QEMU build.
- [ ] Start and stop a minimal test virtual machine.
- [ ] Document the non-Hyper-V execution path and its performance trade-offs.
- [ ] Add structured logs and diagnostic export.

## Phase 2 — Android boot
- [ ] Select a compatible Android guest image and machine type.
- [ ] Boot Android to a usable interface.
- [ ] Validate storage, networking, input, audio, and ADB.
- [ ] Record supported Android versions and known limitations.

## Phase 3 — Kernel and root
- [ ] Establish a reproducible kernel build.
- [ ] Match kernel configuration to the selected Android image.
- [ ] Build and validate a KernelSU-enabled guest kernel/boot image for the selected Android image.
- [x] Add an optional Root preference in the launcher, disabled by default, with a safe startup guard until the guest integration is ready.
- [ ] Apply Root mode by selecting the matching boot image/kernel after a full guest restart.
- [ ] Add user-visible root permission management inside Android.

## Phase 4 — Device Manager and settings
- [ ] Implement editable device profiles.
- [ ] Add manufacturer, brand, model, device identifiers, Android version, screen resolution, DPI, orientation, and refresh-rate target.
- [ ] Add CPU-core and RAM allocation controls with host-aware validation.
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
- [ ] Multi-instance support after single-instance stability.

## Phase 7 — AXIOM Mod Center
- [ ] Create separate folders for DLL modules, Android `.so` libraries, visuals, and plugins.
- [ ] Add manual import, enable/disable, removal, and per-game profiles.
- [ ] Do not add automatic DLL cheat classification or filename-based blocking.
- [ ] Keep any game-specific module integration opt-in and limited to games that permit it.
- [ ] Document that third-party DLLs are executable code and can affect the Windows host.

## Phase 8 — Quality and release
- [ ] Snapshots and restore.
- [ ] Backup and import/export profiles.
- [ ] Crash recovery and diagnostics.
- [ ] Installer and uninstaller.
- [ ] Update mechanism and release checks.
- [ ] Compatibility matrix and clean-machine testing.

## Release rule

A feature is not considered complete because its settings control exists. It must be connected to a real implementation, validated on a supported host, and report unsupported configurations honestly.
