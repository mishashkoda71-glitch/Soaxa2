# Preparing the first Android guest image

## Current bring-up target

The first SOAXA2 Windows bring-up targets an x86_64 Android installer ISO and a QEMU QCOW2 virtual disk. The initial Windows profile uses QEMU TCG software emulation; it does not depend on Hyper-V, but it can be very slow.

For a conservative compatibility test, Android-x86 9.0-r2 is available from the project's SourceForge release page:

- https://sourceforge.net/projects/android-x86/files/

This is an old Android 9 release from the 2020-era 9.0-r2 line. It is suitable only for a basic boot/install experiment, not as a secure or modern daily-use Android system. Do not sign into personal accounts or use it for sensitive data.

BlissOS 20.2 Desktop Alpha is newer, but its published download notes describe emulated support for KVM/QEMU instances. SOAXA2's initial Windows TCG profile is not KVM, so this image is not the first recommended test target until compatibility is confirmed.

## Root / KernelSU compatibility note

Android-x86 9.0-r2 uses Linux kernel 4.19.110 and is only a basic QEMU boot/install experiment. It is not the selected production target for current KernelSU integration. Current KernelSU documentation focuses on GKI 2.0 kernels 5.10+; its older non-GKI integration path is archival. Do not assume that installing the KernelSU Manager APK grants root.

SOAXA2 keeps Root disabled by default and blocks VM startup if Root is requested until a matching, boot-tested KernelSU guest kernel and a stock kernel variant are available. See [KernelSU x86_64 implementation plan](KERNELSU_X86_64_PLAN.md).

## Files required on the Windows host

1. A Windows QEMU package containing:
   - `qemu-system-x86_64.exe`
   - `qemu-img.exe`
2. An x86_64 Android installer ISO.
3. Free disk space for a virtual disk. The default SOAXA2 disk is 32 GiB, dynamically allocated; it does not immediately occupy all 32 GiB.

## Install through SOAXA2

1. Open SOAXA2 and select `qemu-system-x86_64.exe`.
2. Select the Android x86_64 `.iso` installer.
3. Click **Create virtual disk (32 GB)** and choose a new `.qcow2` path.
4. Click **Start Android**. QEMU should boot the installer ISO first.
5. In the Android-x86 installer, choose the QEMU virtual disk as the installation target. Double-check the target: formatting it erases its contents. The selected QCOW2 file is the virtual disk, not a physical Windows drive.
6. If the installer asks to create a partition table, create a GPT/MBR partition layout as required by the installer, then install Android and its bootloader to that virtual disk.
7. Shut down the guest. Clear the ISO path in SOAXA2 and start again; the launcher then boots from the QCOW2 disk.

## Installing APK files from Windows

SOAXA2 includes an APK installer panel. It uses Android Debug Bridge (ADB) to install a selected APK into the running guest.

1. Install the Android SDK Platform-Tools package and locate `adb.exe` inside its `platform-tools` folder. Official download/documentation: https://developer.android.com/tools/adb
2. Start the Android guest from SOAXA2 and wait until the Android launcher is visible.
3. In SOAXA2, browse to `adb.exe`, choose the APK file, and click **Установить APK в Android**.
4. The launcher connects to the dynamically selected host-loopback ADB port shown in the status line and forwards it to guest TCP port 5555. It then runs `adb install -r -t` for the selected package. Existing app data is normally retained when Android permits an in-place update with the same signing key.

QEMU user-mode networking forwards a dynamically selected host port on `127.0.0.1` to guest TCP port 5555. The QMP control socket also uses a separate dynamically selected localhost port. Both ports are allocated per launcher process and displayed in the launcher status line; neither endpoint is exposed to the LAN. SOAXA2 uses QMP to request guest power-down. The launcher prevents closing while QEMU is still running so the VM is not silently orphaned. Android-x86 documents ADB connections on guest port 5555 and QEMU NAT port forwarding for this workflow: https://www.android-x86.org/documentation/debug.html

The guest image must have `adbd` listening on TCP port 5555. If ADB reports connection refused or times out, that image has not enabled the required ADB listener; the launcher will report the connection failure instead of claiming the APK was installed. ADB debugging grants powerful control over the guest, so keep the port bound to localhost and close the VM when not in use.

## Separate tester disk

Shut down the Android guest completely, then use **Создать отдельный диск для тестировщика** in the launcher. SOAXA2 uses `qemu-img convert` to create an independent QCOW2 copy and selects that copy as the active disk. The tester's installed games, accounts, and app data remain separate from the original disk. To return to the original profile, browse to the original QCOW2 path again.

### Separate SOAXA2 launcher instances

Use **Отдельные экземпляры SOAXA2** in the launcher to open another named window. Each instance name is validated and held by an exclusive lock so the same instance settings are not opened by two processes at once.

- The original/default instance keeps its existing settings path under `%LOCALAPPDATA%\\SOAXA2\\Configs`.
- Named instances store settings and named configuration profiles under `%LOCALAPPDATA%\\SOAXA2\\Instances\\<name>`.
- Each process receives its own dynamically allocated localhost ADB/QMP ports and QEMU log.
- Configure a different QCOW2 disk in every running instance. SOAXA2 uses an exclusive sidecar lock to prevent its own instances, snapshot commands, or clone commands from using the same disk simultaneously. This does not protect against launching QEMU manually outside SOAXA2.

Never open one writable QCOW2 disk from two running VM instances at the same time. Keep a backup before testing unfamiliar games or system modifications.

## Limitations of this first profile

- QEMU TCG is software CPU emulation and is expected to be much slower than hardware virtualization.
- The initial virtual display is standard VGA. GPU acceleration, audio tuning, and device-property profiles are not complete. QCOW2 snapshot create/list/restore/delete controls are implemented, but still need runtime validation against a real guest disk. ADB-based APK installation is implemented, but requires a guest image with ADB TCP port 5555 available.
- Android-x86 compatibility varies by image, kernel, and virtual hardware. A successful QEMU process start does not prove that Android has booted.
- The launcher does not download third-party operating-system images automatically. Verify the publisher and file integrity before use.
