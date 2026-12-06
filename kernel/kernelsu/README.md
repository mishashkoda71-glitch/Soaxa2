# KernelSU integration workspace

This directory is reserved for pinned KernelSU source references, integration notes, and build manifests. Do not commit generated kernel binaries here.

## Current proof-of-concept

- Guest: Android-x86 9.0-r2 x86_64.
- Guest kernel: Linux 4.19.110.
- KernelSU target: v0.9.5 only, because the official non-GKI integration guide states that non-GKI support was dropped from v1.0 onward.
- Integration method: evaluate kprobe-based integration first; verify the final kernel .config and kprobe behavior.
- Status: NOT BUILT, NOT BOOT-TESTED.

## Required separation

Keep independent source/build trees for:

1. Stock kernel profile (Root OFF).
2. KernelSU kernel profile (Root ON).

Both must use the same pinned Android-x86 source revision and compatible configuration. Preserve matching kernel modules and initramfs for each profile. Never overwrite the stock profile with the KernelSU build.

## Release gate

Do not mark Root as working or remove the launcher's Root startup guard until:

- Both kernel variants build reproducibly.
- Both variants boot the same Android guest in QEMU.
- Root ON is verified using KernelSU Manager and a controlled superuser test.
- Root OFF is verified not to expose a working KernelSU superuser path.
- Switching OFF → ON → OFF preserves the same user-data disk.
- A failed Root ON boot can be recovered by selecting Root OFF.

The legacy KernelSU v0.9.5 path is experimental and unmaintained. Do not use this proof-of-concept guest for sensitive accounts or as a secure daily-use Android installation.
