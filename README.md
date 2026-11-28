# LCD Panel Studio

![DigitalRCS.com](docs/DigitalRCSLogo.png)

**A Windows replacement for the LOY app.** LCD Panel Studio by [DigitalRCS.com](https://digitalrcs.com) lets you create and send images, GIFs, text, and animations to compatible Bluetooth panels directly from a Windows 11 PC. It is an independent application, not affiliated with or endorsed by the original app's developer.

## Choose your platform

| Platform | Project | Downloads |
| --- | --- | --- |
| **Windows 11 PC** | **[LCD Panel Studio for Windows](https://github.com/digitalrcs/LCDPanelStudio)** — this repository | [Windows installer / portable releases](https://github.com/digitalrcs/LCDPanelStudio/releases) |
| **Android phone / tablet** | [LCD Panel Studio Android](https://github.com/digitalrcs/LCDPanelStudioAndroid) | [Android APK releases](https://github.com/digitalrcs/LCDPanelStudioAndroid/releases) |

The [Android app](https://github.com/digitalrcs/LCDPanelStudioAndroid) programs compatible panels directly from a phone. Android 0.2 adds app update checks/downloads, per-letter colors, the same downloadable artwork library, GIF resizing, and short-video conversion. It also imports/exports `.lcdpanel` projects containing text, letter colors, drawings, and embedded images/GIFs; fonts are substituted between operating systems, and embedded Windows video projects must first be converted to GIF. Android remains a preview pending physical-phone/panel validation. Only one app should connect to a panel at a time.

This repository contains the Windows application.

An independent, English-language Windows 11 controller for compatible Bluetooth LED panels. Built and tested against a ZCCHESONG PBT-3C026-m7-2, with a 96 × 20 pixel display and V2.9.0 firmware.

## Run

Download and run [LCDPanelStudio-Setup-0.5.0.exe](https://github.com/digitalrcs/LCDPanelStudio/releases/download/v0.5.0/LCDPanelStudio-Setup-0.5.0.exe) to install for the current Windows user. The installer includes the .NET runtime, adds a Start menu shortcut, and offers an optional desktop shortcut. Uninstall through Windows Settings → Apps. Upgrading or uninstalling preserves your artwork library and saved projects. The installer is currently unsigned.

### Windows security warning

LCD Panel Studio is independently developed by DigitalRCS.com and is currently **unsigned**. Windows may display **“Windows protected your PC”** or identify the publisher as **“Unknown publisher”** because the download has no verified signing certificate or established reputation. Independent development alone is not the cause of the warning.

If you downloaded the installer from this project's [official GitHub releases](https://github.com/digitalrcs/LCDPanelStudio/releases) and trust it:

1. On the **Windows protected your PC** screen, click **More info**.
2. Confirm the file name matches the LCD Panel Studio installer you downloaded.
3. Click **Run anyway** to continue installation.

You can compare the download's SHA-256 with `SHA256SUMS.txt` on the same release page. This verifies that the file matches the published download; it is not a security certification. These steps apply to an unrecognized-app warning, not an antivirus malware detection. If **Run anyway** is unavailable, Smart App Control or your organization's policy may block the app; contact your administrator on a managed PC. You do not need to disable antivirus or SmartScreen globally.

See [Microsoft's explanation of SmartScreen reputation](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation).

### Start using the app

The artwork collection is available to everyone as a separate GitHub download. In the app, open **Artwork library → Download artwork**. No account is needed; the downloaded collection works offline. Your existing local artwork remains preserved.

Open `artifacts/LCDPanelStudio-win-x64/LCDPanelStudio.exe`, or use the `LCD Panel Studio.lnk` shortcut in this folder. The portable distribution includes the .NET runtime: extract the entire ZIP before launching. No Android phone, account, administrator privileges, or vendor server is needed for normal editing and panel control. Internet access is used for GitHub artwork downloads and update checks.

The PC needs a functioning Bluetooth Low Energy adapter. USB-C can remain connected to power the panel; display communication uses Bluetooth.

1. Power the panel and close any phone application connected to it.
2. Click **Scan for panels**, select the panel, and click **Connect**.
3. Create a message, choose artwork, or draw on the pixel preview.
4. Leave **Temporary preview** selected for experiments, then send the design.
5. To save a program, clear **Temporary preview**, choose a numbered slot, and send. This replaces that slot only. The default is program 61, which was absent from the initial active playlist; that does not prove the slot is empty. Inspect your panel before replacing slots.
6. Use **Play slot**, **Play all**, or the **Playlist** tab to choose playback.

Temporary previews use the dedicated preview program and request 65,535 playback cycles. Another display mode or a power cycle can end a preview. Panel-sized animated GIFs are uploaded unchanged, preserving their original compression, colors, and timing. The former arbitrary 60 KB preview restriction has been removed; the protocol encoder retains an 8 MB resource bound. Actual device capacity and transfer reliability depend on firmware and Bluetooth.

## Stored program slots

The app exposes **90 numbered storage slots**. A saved upload replaces the selected slot; an empty slot does not need to be deleted first. **Temporary preview** uses a separate reserved preview program and does not save into the numbered destination.

On connection, the app reads stored-program keys from the panel. The destination list shows **● Occupied**, **○ Empty**, or **? Unknown**. Selecting a destination refreshes that slot; **Refresh slot status** checks all 90. Status includes its last-check time and is cleared when disconnected. The playlist is a playback selection, not an inventory of stored data.

The available protocol reports program identifiers/occupancy, not downloadable image or GIF bytes. Selecting a slot shows its status; **Play slot** displays its contents on the physical panel. Existing panel artwork cannot be backed up or previewed in the Windows editor through this query.

**Delete slot** permanently removes the selected saved program. **Delete all 90 slots…** targets numbered slots 1–90, including preloaded artwork in those slots. Both require confirmation, default to No, and query the panel afterward to verify the slots are empty. They do not format storage or target firmware, settings, or other reserved programs. Deletion cannot be undone; files in your PC artwork library are kept. An interrupted deletion may be partial—refresh before proceeding.

## Features

- Bluetooth discovery, connection, device dimensions, command acknowledgements, cancellation, and diagnostic logs.
- Local text rendering with Windows fonts, foreground/background colors, bold text, and scrolling animations. Fonts do not need to be installed on the panel.
- PNG, JPEG, BMP, and animated GIF import; fit, crop-to-fill, and stretch modes.
- Downloadable artwork collection with name/ID search, animated/still filters, thumbnail pages, and one-click loading into the image editor.
- Startup and manual application update checks, verified installer download, and design recovery after updating.
- Local conversion of MP4 clips up to 15 seconds into 10 fps display animations. Uses Windows media codecs; audio is omitted. Choose fit mode before import. Formats/codecs unsupported by Windows cannot be imported.
- Pixel drawing, stroke undo, and PNG export.
- Embedded-artwork `.lcdpanel` projects for saving and reopening designs offline.
- Program-slot uploads, selected-program playback, panel playlists, pause/resume, brightness, power, and orientation.
- Panel-native clock/time synchronization, countdown, stopwatch, scoreboard, microphone visualization, color cycling, and two firmware game selections with direction controls.

GIF conversion uses a shared indexed palette. Animations with more than 256 distinct colors are quantized to a 3/3/2 RGB palette. This reduces transfer size but can change photographic colors. GIF timing is represented in 10 ms units; minimum delay is 20 ms. Text is rendered without antialiasing for clear pixels and smaller transfers. Animation import is limited to 400 frames; messages to 500 characters and 3,000 rendered pixels in width. Larger designs should be shortened before sending.

Panel-native tools depend on firmware. Acceptance of a command is not proof that a particular mode is visually correct. See `docs/VALIDATION.md` for verification status.

## Scope

This replaces the principal local creation and playback workflow. It is not a claim of complete feature parity with the original phone app. Live vendor catalog synchronization, accounts, remote-control pairing, car/vehicle integrations, online weather feeds, firmware upgrades, and Android are not included. Firmware upgrades and factory reset are deliberately not exposed by this first controller.

Existing normal program slots are not changed by temporary previews. Saved uploads replace the explicitly selected slot. Cancelling an upload cannot roll back packets already accepted by the panel; resend the full design after a failure. A partially replaced saved slot may need to be uploaded again.

## Build and verify

Install a .NET 10 SDK on Windows. From the project folder:

```powershell
dotnet run --project tests/Panel.Tests -c Release
dotnet run --project src/Panel.Desktop -c Release
pwsh -File ./build.ps1
```

`build.ps1` runs the checks and publishes a self-contained Windows x64 folder and ZIP. Close running copies from the build output before rebuilding. A sample welcome project and GIF are in `samples`.

Run `./build-installer.ps1` to build the application and installer with Inno Setup 6. Use `-IsccPath` if the compiler is installed elsewhere. The supplied logo is embedded in the application; its original PNG and generated Windows icon are in `src/Panel.Desktop/Assets`.

The optional hardware probe is for development:

```powershell
dotnet run --project src/Panel.Probe
dotnet run --project src/Panel.Probe -- BLUETOOTH_ADDRESS query
```

The first command scans. The second subscribes to notifications and queries identity, dimensions, power, and brightness. Other probe modes explicitly send test content; inspect their source before using them.

## Structure

- `src/Panel.Core`: independent protocol encoder/decoder, image resource format, BLE transport.
- `src/Panel.Desktop`: WPF desktop UI, rendering, image/GIF/video import, and projects.
- `src/Panel.Probe`: hardware diagnostic CLI.
- `tests/Panel.Tests`: executable protocol, framing, raster, GIF, and input-validation checks. An optional path to the generated two-second video fixture exercises Windows MP4 conversion.
- `research`: local APK and reverse-engineering material; excluded from the portable package and ignored by source control.

Microsoft API references used for the implementation: [Bluetooth GATT client](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/gatt-client), [Bluetooth advertisements](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/ble-beacon), and [media composition thumbnails](https://learn.microsoft.com/en-us/uwp/api/windows.media.editing.mediacomposition.getthumbnailasync).

The app implements the observed protocol independently. The downloaded APK and its JavaScript are not executed or required by the desktop application, and are not included in the distribution.


## Get the artwork collection

**In the app:** open **Artwork library → Download artwork**. The app downloads the 843-item collection from this public GitHub repository, verifies the archive and individual file checksums, and activates it only after installation succeeds. No GitHub login is required. Downloads can be cancelled; your previous collection stays available if a download fails. The collection has 809 animations and 34 still images for 96 × 20 panels.

**Manual download:** get [LCDPanelStudio-Artwork-v1.zip](https://github.com/digitalrcs/LCDPanelStudio/releases/download/artwork-v1/LCDPanelStudio-Artwork-v1.zip), unzip it, click **Open library folder** in the application, and copy the archive contents into that folder (not an additional nested folder). Click **Refresh**. This also works with the older v0.3.0 app.

Files are cached under `%LOCALAPPDATA%\LCDPanelStudio\Library` on each user's own PC for offline browsing. New automatic packs are staged in separate folders and activated using `active-pack.txt`. Previously downloaded or manually added artwork folders are preserved. The application's uninstall does not remove this data.

Click an artwork image to load it into the editor, then **Send image / animation**. Browsing and downloading artwork does not send anything to the panel.

The collection contains third-party artwork. Original public source URLs, author display names, titles, dimensions, frame counts, and checksums are recorded in `manifest.json`; see `ATTRIBUTION.txt` in the archive. Artwork ownership remains with its creators. DigitalRCS does not claim ownership or creator endorsement.

## Application updates

The app checks the public GitHub releases endpoint on startup. **Updates → Check now** checks manually; the startup check can be disabled in that same window. Only newer stable application versions are offered, never artwork releases or prereleases. If offline or rate-limited, the app remains usable and you can retry later.

**Install update** downloads the Windows installer and checks its size and SHA-256 against GitHub release metadata before launching it. It saves a recovery copy of your current design, closes the app, runs setup, and reopens the updated app with the design restored. Bluetooth must be reconnected after restart. A cancelled or failed download leaves the running app intact. Setup can still report Windows installation errors; the recovery copy remains available for the next launch.

Installed copies are upgraded in place. Updating a portable copy installs and opens the normal per-user Windows version; the original portable folder is preserved. Both use the same artwork cache. The app and installer are currently unsigned; checksums verify integrity against the trusted GitHub repository, not an independent publisher signature.

The recovery files are `%LOCALAPPDATA%\LCDPanelStudio\pending-update.lcdpanel` and, after successful recovery, `last-update-recovery.lcdpanel`. Your manually saved projects are not overwritten.
