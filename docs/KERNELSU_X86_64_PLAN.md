# SOAXA2 KernelSU x86_64 implementation plan

## Goal

Provide two boot configurations for the same Android guest and the same user-data disk:

- **Root OFF:** stock Android-x86 kernel and matching boot files.
- **Root ON:** a KernelSU Next-enabled kernel built from the exact same Android-x86 source revision and configuration baseline.

The launcher must stop the guest completely before switching configurations. It must preserve the QCOW2 user-data disk. A successful launcher build is not proof that guest root works.

## Pinned proof-of-concept target

- Android-x86 release: 9.0-r2 x86_64.
- Android release kernel: Linux 4.19.110.
- Android-x86 source manifest: `pie-x86`, manifest `android-x86-9.0-r2.xml`.
- KernelSU implementation: KernelSU Next legacy branch.
- KernelSU Next commit pinned for this experiment: `e5f5ec998de88b9fc43c62cff8f7ae12d3f4800a`.
- KernelSU Next integration method: built-in legacy integration using kprobes, subject to verifying that the exact x86_64 kernel supports the required hooks.

KernelSU Next documents support for x86_64 and older Android kernels, but also warns of x86_64-specific compatibility problems that can cause failures or kernel panics. The 4.19.110 Android-x86 kernel is not a GKI device kernel; do not infer compatibility from GKI version tables. The exact build must be proven.

This Android 9 image is an isolated engineering target only. It is not the selected production guest; see [Android guest image selection](ANDROID_GUEST_SELECTION.md). It is old and must not be used for sensitive accounts or as a secure daily-use Android installation. If KernelSU Next cannot boot reliably on this kernel, move to a newer Android-x86/Bliss-based guest and re-evaluate compatibility rather than silently forcing the integration.

## Kernel build requirements

1. Obtain the exact Android-x86 manifest and sync the pinned `pie-x86` / `android-x86-9.0-r2.xml` source tree.
2. Build the unmodified x86_64 kernel and save the stock kernel plus matching modules and initramfs as the Root OFF profile.
3. Preserve a clean copy of the exact kernel source tree.
4. Integrate KernelSU Next from the pinned legacy commit in a separate kernel source copy/worktree.
5. Verify the final generated kernel .config includes the options required by that pinned KernelSU Next legacy revision, including kprobes and its KernelSU hook options. Do not trust only a defconfig fragment.
6. Build the KernelSU Next kernel and its matching modules/initramfs as the Root ON profile.
7. Record source commits, compiler/toolchain versions, kernel config hashes, and SHA-256 hashes for all boot files in a profile manifest.
8. Boot-test both variants in QEMU using disposable QCOW2 clones before testing against a user's persistent disk.
9. Verify Root ON with KernelSU Next Manager and a controlled `su -c id` check. Verify Root OFF has no working KernelSU superuser path.

## x86_64 safety gate

KernelSU Next publishes an x86_64 compatibility warning. Do not enable undocumented syscall patches, disable CPU mitigations, or apply speculative-execution mitigation workarounds automatically. If the pinned legacy branch needs an x86_64-specific patch, stop and document the exact patch, affected mitigation, and security trade-off before proceeding.

## Launcher integration contract

Once both boot profiles are built and tested:

- Store Root preference as a boolean, default false.
- Resolve the selected profile to a complete, validated boot set (kernel, initramfs, modules and profile manifest).
- Refuse to start if any required file is missing, its SHA-256 does not match, or the manifest does not match the selected Android image.
- Start QEMU with the selected kernel/initramfs and the exact Android-x86 kernel command line for the pinned guest build.
- A mode change while QEMU is running must request a clean guest shutdown; never replace files under a running VM.
- Preserve the user's QCOW2 disk across OFF/ON/OFF changes.
- If the Root ON profile fails to boot, retain Root OFF as the default recovery profile.
- Show the active boot profile separately from the requested preference. Never show Root as active before the guest boot verification succeeds.

## Current implementation status

The Windows launcher currently stores the Root preference and blocks startup when Root is requested because no validated KernelSU Next boot profile exists. This guard is intentional. The next deliverable is the reproducible pair of guest kernel profiles and QEMU boot tests, not another cosmetic UI change.
