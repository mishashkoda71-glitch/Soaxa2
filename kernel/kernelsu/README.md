# KernelSU Next integration workspace

This directory is reserved for pinned KernelSU Next source references, integration notes, and build manifests. Do not commit generated kernel binaries here.

## Proof-of-concept target

- Android guest: Android-x86 9.0-r2 x86_64.
- Android kernel: Linux 4.19.110.
- Android-x86 source manifest: `pie-x86`, `android-x86-9.0-r2.xml`.
- KernelSU project: KernelSU Next.
- Integration branch: `legacy`.
- Pinned integration commit: `e5f5ec998de88b9fc43c62cff8f7ae12d3f4800a`.
- Architecture: x86_64.
- Status: NOT BUILT, NOT BOOT-TESTED.

## Required separation

Keep independent source/build trees for:

1. Stock kernel profile (Root OFF).
2. KernelSU Next kernel profile (Root ON).

Both must use the same pinned Android-x86 source revision and compatible configuration. Preserve matching kernel modules and initramfs for each profile. Never overwrite the stock profile with the KernelSU build.

## Release gate

Do not mark Root as working or remove the launcher's Root startup guard until:

- Both kernel variants build reproducibly.
- Both variants boot the same Android guest in QEMU.
- Root ON is verified using KernelSU Next Manager and a controlled superuser test.
- Root OFF is verified not to expose a working KernelSU superuser path.
- Switching OFF → ON → OFF preserves the same user-data disk.
- A failed Root ON boot can be recovered by selecting Root OFF.
- The x86_64 compatibility warning has been reviewed and no unapproved CPU mitigation bypass is introduced.

KernelSU Next documents x86_64 support but warns that x86_64-specific changes can cause failure or a kernel panic. The legacy branch is experimental for this guest until proven by tests. Do not use this proof-of-concept Android 9 guest for sensitive accounts or as a secure daily-use Android installation.
