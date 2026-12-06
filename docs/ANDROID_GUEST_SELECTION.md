# Android guest image selection

**Status: no production guest selected**  
**Last reviewed: 2026-12-06**

The Windows launcher can be built without an Android image, but the emulator cannot be called usable until one exact x86_64 guest is installed and boot-tested under the project's actual QEMU profile.

## Candidate review

### Android-x86 9.0-r2

- Android 9 / Pie, x86_64.
- The official release catalogue lists Android 9.0-r2 as the newest stable Android-x86 release line shown.
- The official changelog dates 9.0-r2 to 2020-03-25. The source project describes a newer Android 11 `r-x86` development branch, but that is not the same as a current, validated stable installer.
- Suitable only as a legacy engineering proof-of-concept while investigating the pinned KernelSU Next 4.19.110 integration.
- Not suitable as the production guest for sensitive accounts or a modern gaming product.

References:
- https://www.android-x86.org/releases
- https://www.android-x86.org/changelog.html
- https://www.android-x86.org/source

### Bliss OS x86_64

- The SourceForge listing currently exposes `BlissOS-v20.2-x86_64_tablet-OFFICIAL-vanilla-DesktopAlpha-20261204.zip` (about 2.4 GB) and publishes SHA-256 `f90fca3befb3ef137b5b92c4a0ae08626a45726fae0ed80345c72ebb19f9b784`.
- The package page describes emulated support as KVM/QEMU only. It does not establish that this DesktopAlpha image boots correctly with Windows QEMU TCG, which is the current non-Hyper-V profile.
- Bliss OS's own status page (updated August 2026) says public images are paused and older SourceForge builds are archives without updates or official support. The newly listed DesktopAlpha package and the project status page do not provide enough consistent release/support information to treat it as a production-ready supported guest.
- The ZIP packaging also means the exact installer/boot path must be inspected before adding it to the launcher's ISO selector.
- Keep it as a candidate for a controlled compatibility investigation, not as the default image. Do not silently download, bundle, or select it.

References:
- https://sourceforge.net/projects/blissos-x86/files/OTA/desktopalpha/x86_64_tablet/vanilla/
- https://sourceforge.net/projects/blissos-x86/files/OTA/desktopalpha/x86_64_tablet/vanilla/BlissOS-v20.2-x86_64_tablet-OFFICIAL-vanilla-DesktopAlpha-20261204.zip/download
- https://blissos.org/status.html

## Current project decision

1. Keep Android-x86 9.0-r2 only as the isolated KernelSU legacy proof-of-concept target.
2. Do not mark the guest image selection or Android boot phase complete.
3. Do not install Google services or use personal Google accounts in an old or unverified guest.
4. Do not switch the default image to a DesktopAlpha build until its license, exact image format, boot path, QEMU TCG compatibility, storage, network, input, audio, ADB, and update/support status are independently verified.
5. Prefer a maintained Android 11+ x86_64 guest with a documented QEMU-compatible boot flow. If no such image is supportable on Windows TCG, the project must state that limitation rather than claim BlueStacks-class compatibility.

## Acceptance checklist for a production guest

- [ ] Identified publisher, license, source URL, version, architecture, and SHA-256.
- [ ] Confirmed the image format and documented install/boot procedure.
- [ ] Booted from installer media under the exact Windows QEMU TCG profile.
- [ ] Installed to a disposable QCOW2 disk and booted from that disk after removing the ISO.
- [ ] Verified display, keyboard, mouse, storage persistence, networking, and clean shutdown.
- [ ] Verified localhost-only ADB forwarding and APK installation.
- [ ] Verified audio and at least one supported graphics path.
- [ ] Documented Android API level, security/update status, and known app compatibility.
- [ ] Evaluated Google Apps legality and compatibility separately.
- [ ] Built and tested Root OFF/ON profiles only after the guest/kernel pair is frozen.

A green Windows launcher CI build does not satisfy any of these guest acceptance checks.
