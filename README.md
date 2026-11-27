# LCD Panel Studio

![DigitalRCS.com](docs/DigitalRCSLogo.png)

**A Windows replacement for the LOY app.** LCD Panel Studio by [DigitalRCS.com](https://digitalrcs.com) lets you create and send images, GIFs, text, and animations to compatible Bluetooth panels directly from a Windows 11 PC. It is an independent application, not affiliated with or endorsed by the original app's developer.

This project is Windows-only. An Android version is planned as a separate project and is not included here.

An independent, English-language Windows 11 controller for compatible Bluetooth LED panels. Built and tested against a ZCCHESONG PBT-3C026-m7-2, with a 96 × 20 pixel display and V2.9.0 firmware.

## Run

Download and run [LCDPanelStudio-Setup-0.3.0.exe](https://github.com/digitalrcs/LCDPanelStudio/releases/download/v0.3.0/LCDPanelStudio-Setup-0.3.0.exe) to install for the current Windows user. The installer includes the .NET runtime, adds a Start menu shortcut, and offers an optional desktop shortcut. Uninstall through Windows Settings → Apps. Upgrading or uninstalling preserves your artwork library and saved projects. The installer is currently unsigned.

Downloaded artwork is not bundled in the installer. Your existing local artwork library remains available.

Open `artifacts/LCDPanelStudio-win-x64/LCDPanelStudio.exe`, or use the `LCD Panel Studio.lnk` shortcut in this folder. The portable distribution includes the .NET runtime: extract the entire ZIP before launching. No Android phone, account, internet connection, administrator privileges, or vendor server is needed for normal use.

The PC needs a functioning Bluetooth Low Energy adapter. USB-C can remain connected to power the panel; display communication uses Bluetooth.

1. Power the panel and close any phone application connected to it.
2. Click **Scan for panels**, select the panel, and click **Connect**.
3. Create a message, choose artwork, or draw on the pixel preview.
4. Leave **Temporary preview** selected for experiments, then send the design.
5. To save a program, clear **Temporary preview**, choose a numbered slot, and send. This replaces that slot only. The default is program 61, which was absent from the initial active playlist; that does not prove the slot is empty. Inspect your panel before replacing slots.
6. Use **Play slot**, **Play all**, or the **Playlist** tab to choose playback.

Temporary previews use the dedicated preview program and request 65,535 playback cycles. Another display mode or a power cycle can end a preview. Panel-sized animated GIFs are uploaded unchanged, preserving their original compression, colors, and timing. The former arbitrary 60 KB preview restriction has been removed; the protocol encoder retains an 8 MB resource bound. Actual device capacity and transfer reliability depend on firmware and Bluetooth.

## Features

- Bluetooth discovery, connection, device dimensions, command acknowledgements, cancellation, and diagnostic logs.
- Local text rendering with Windows fonts, foreground/background colors, bold text, and scrolling animations. Fonts do not need to be installed on the panel.
- PNG, JPEG, BMP, and animated GIF import; fit, crop-to-fill, and stretch modes.
- Offline artwork library with name/ID search, animated/still filters, thumbnail pages, and one-click loading into the image editor.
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


## Downloaded artwork library

Open **Artwork library**, search or filter, then click any artwork card. The Images & GIFs editor previews the selected animation; **Send image / animation** uses the existing Bluetooth workflow. Browsing is offline and does not change the panel.

The artwork collection downloaded for this PC lives in `%LOCALAPPDATA%\LCDPanelStudio\Library\Artwork`. It is separate from the portable application ZIP and survives rebuilding or moving the application. **Open library folder** shows its files; **Refresh** reloads the manifest. To move your personal library to another PC, copy that folder to the same location under that user's LocalAppData.

The manifest records source URLs, original titles, author display names, dimensions, frame counts, and SHA-256 hashes. English vendor names are used when available; untranslated titles get neutral English labels and remain searchable by their original name or numeric ID. Artwork remains the property of its creators; redistribution permission has not been established, so vendor assets are not bundled in the app release. The local acquisition scripts and guest session are in ignored `research`, not the distribution.

