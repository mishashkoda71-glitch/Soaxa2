# SOAXA2 KernelSU x86_64 implementation plan

## Goal

Provide two boot configurations for the same Android guest and the same user-data disk:

- **Root OFF:** stock Android-x86 kernel and matching boot files.
- **Root ON:** a KernelSU-enabled kernel built from the exact same source revision and configuration baseline.

The launcher must stop the guest completely before switching configurations. It must preserve the QCOW2 user-data disk. A successful launcher build is not proof that guest root works.

## First proof-of-concept target

Use the repository's existing first bring-up target, Android-x86 9.0-r2 x86_64, only as an isolated compatibility experiment. Its kernel is 4.19.110. It is old and must not be used for sensitive accounts or as a secure daily-use Android installation.

The official KernelSU non-GKI integration guide is explicitly archival. It says non-GKI support was dropped from KernelSU 1.0 onward and identifies v0.9.5 as the last version for that integration path. It documents manual source integration and kprobe-based integration. Therefore:

- Do not use the current KernelSU main branch as if it supported this 4.19 non-GKI target.
- Pin KernelSU v0.9.5 for this experimental legacy target.
- Verify that the exact kernel source has working kprobes and the required configuration before producing an image.
- Treat this as a proof of concept only; it is not a current, maintained KernelSU release line.

If the legacy experiment is not acceptable, stop and move to a maintained Android guest/kernel target rather than silently mixing incompatible KernelSU versions.

## Kernel build requirements

1. Obtain the exact Android-x86 source manifest and pin its commit/revision.
2. Build the unmodified x86_64 kernel and save the stock kernel plus matching modules/initramfs as the Root OFF profile.
3. Clone/pin KernelSU v0.9.5 and integrate it into a separate worktree of the same kernel source.
4. Enable and verify the kprobe configuration required by the chosen integration method. Do not assume a config option was enabled just because it appears in a defconfig; inspect the final generated .config.
5. Build the KernelSU kernel and its matching modules/initramfs as the Root ON profile.
6. Compare the two build manifests and verify that Android userspace, initramfs, kernel config baseline, and module set match except for the intended KernelSU changes.
7. Boot-test both variants in QEMU using disposable QCOW2 clones before testing against a user's persistent disk.

## x86_64 security note

Modern x86_64 kernels may harden syscall dispatch in a way that prevents KernelSU syscall hooks from working. KernelSU documents the KSU_X86_PATCH_SYSCALL_DISPATCHER option for KernelSU 3.3.0+ and warns that the supported workarounds weaken a speculative-execution mitigation. Do not enable this option or apply syscall-hardening patches automatically. Any future modern-kernel target must have a separate security review and a clear user-facing disclosure before this tradeoff is accepted.

## Launcher integration contract

Once both boot profiles are built and tested:

- Store Root preference as a boolean, default false.
- Resolve the selected profile to a complete, validated boot set (kernel, initramfs, and any required modules).
- Refuse to start if any required file is missing or its manifest does not match the selected Android image.
- Start QEMU with the selected kernel/initramfs and the Android-x86 kernel command line for the pinned guest build.
- A mode change while QEMU is running must request a clean guest shutdown; never replace files under a running VM.
- Preserve the user's QCOW2 disk across OFF/ON/OFF changes.
- Verify Root ON with KernelSU Manager plus a controlled su check. Verify Root OFF has no usable KernelSU su path.
- If the Root ON profile fails to boot, retain Root OFF as the default recovery profile.

## Current implementation status

The Windows launcher currently stores the Root preference and blocks startup when Root is requested because no validated KernelSU boot profile exists. This guard is intentional. The next deliverable is a reproducible pair of guest kernel profiles, not another cosmetic UI change.
