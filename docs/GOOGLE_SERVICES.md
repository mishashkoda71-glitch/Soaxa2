# Google services and tester profile plan

## Requested experience

The target Google ecosystem for a supported x86_64 Android guest is:

- Google Play Store.
- Google Play Services.
- Google app and Google account sign-in.
- Gmail.
- Google Play app updates and installation.
- Notifications and background services where the guest supports them.

These are separate compatibility checks. A Play Store icon appearing in the launcher does not prove that Play Services, Google sign-in, Gmail, licensing, or push notifications work.

## Licensing and package sourcing

Google Play Services, Play Store, Google app, and Gmail are proprietary Google software. SOAXA2 must not silently bundle or redistribute these APKs unless the project has the required authorization. The planned integration is therefore based on a user-supplied Google Apps package whose licence permits the intended installation, or a separately documented alternative.

Do not download random "GApps" archives from file-sharing sites. Verify the publisher, package architecture (x86_64), Android API compatibility, and file hashes. Never combine packages intended for different Android versions or architectures.

## Compatibility gate

The current documented first-boot target, Android-x86 9.0-r2, is Android 9 and is an old engineering image. Do not promise current Google Play compatibility or use a personal Google account on this image. Before selecting a Google Apps package, choose and boot-test a maintained Android x86_64 guest and verify:

1. Android API level and x86_64 userspace.
2. Google Apps package support for that exact Android version and architecture.
3. System partition size and installation method.
4. Play Services startup and account sign-in.
5. Play Store installation/update flow.
6. Gmail launch and account sync.
7. Push notifications after a guest restart.

Google Apps packages often need privileged/system placement and permissions; installing a few APK files through ordinary `adb install` is not equivalent to a complete GApps integration. The installer must be matched to the guest image and must preserve a recoverable stock image.

## microG alternative

microG is an open-source reimplementation of parts of Google Play Services, not Google's official Play Services or the official Play Store. It requires ROM-level signature-spoofing support for its normal setup. The current Android-x86 image has not been verified to provide that support, so microG is not enabled as a drop-in replacement. If selected later, validate signature spoofing and each required app independently.

## Sister / external tester profile

Create a separate QCOW2 clone for the tester while the VM is fully shut down. Never share the same writable QCOW2 file between simultaneous VM instances. Keep the primary profile and tester profile separate, with independent app data, Google accounts, and snapshots.

For initial testing, use a non-sensitive test account and a game APK obtained from its official publisher. Do not share Google passwords, recovery codes, or payment details with the project or in chat. The tester should enter credentials directly into the Android guest.

## Release gate

Do not mark Google services as complete until Play Store, Play Services, Google sign-in, Gmail, notifications, and a guest restart have all been tested on the exact image shipped by SOAXA2. If the selected image cannot support these components, state that clearly and choose a different guest image rather than showing non-functional Google app shortcuts.
