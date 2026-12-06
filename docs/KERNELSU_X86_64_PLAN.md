# KernelSU on x86_64 — implementation decision

## Current blocker

The first documented bring-up image, Android-x86 9.0-r2, ships Linux kernel 4.19.110. It is an old non-GKI kernel. Current KernelSU documentation describes official support for GKI 2.0 kernels 5.10+; the older non-GKI integration path is archival and limited to KernelSU v0.9.5. Therefore, the current Android-x86 9.0-r2 image must not be presented as a ready target for current KernelSU.

KernelSU supports x86_64, but its current x86_64 documentation warns that newer kernel syscall hardening can prevent its syscall hook from working. The documented workaround, `KSU_X86_PATCH_SYSCALL_DISPATCHER`, intentionally weakens/bypasses a speculative-execution mitigation. SOAXA2 must not silently enable that option. Any decision to use it requires an explicit security review and user-facing disclosure.

## Required implementation

A real Root toggle needs two bootable guest configurations built from the same, pinned Android/kernel source:

- **Root OFF:** stock guest kernel and matching boot assets.
- **Root ON:** KernelSU-integrated guest kernel and matching boot assets.

The launcher must select the matching complete boot configuration, stop the running QEMU process, and start the guest again. Merely changing Android properties, saving a boolean, or installing the KernelSU Manager APK does not provide kernel root.

Before enabling the feature for a release, validate both variants against the exact same Android system image and QEMU machine profile. Confirm Root ON with the KernelSU Manager and a controlled `su` check, and confirm Root OFF has no usable `su` path. Preserve the virtual disk and user data across mode changes.

## Work sequence

1. Select a maintained x86_64 Android guest whose kernel source and boot process can be reproduced.
2. Pin the Android source revision, kernel source revision, toolchain, and KernelSU release.
3. Build and boot the stock kernel variant first.
4. Integrate KernelSU using the documented x86_64-compatible method; do not silently weaken kernel mitigations.
5. Build and boot the KernelSU variant; verify root grant/revoke behavior.
6. Add the two validated boot profiles to SOAXA2 and connect the UI toggle to a full guest restart.
7. Test switching OFF → ON → OFF while preserving the same virtual disk.

## Current SOAXA2 status

The launcher has a persisted Root preference, disabled by default, and currently blocks VM startup when Root is requested because no validated KernelSU boot profile exists. This guard is intentional and must remain until both boot variants have been built and tested. The Windows launcher CI passing does not validate Android boot or KernelSU.
