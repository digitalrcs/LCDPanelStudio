# Validation record — November 24, 2026

## Hardware

ZCCHESONG PBT-3C026-m7-2. Device-reported screen: 96 × 20. Firmware: EXYS-AS#CXB7VOICE4 / V2.9.0#V01.

| Area | Evidence |
| --- | --- |
| BLE discovery and connection | Successfully exercised through the CLI and the desktop interface on this Windows PC. |
| Identity, screen size, brightness and power queries | Valid checksummed notifications received. |
| Clock | User confirmed the display visibly switched to the clock. |
| Static picture | User confirmed the red/green/blue test appeared. Initial preview played once and returned to existing content; playback repeat was then added. |
| Animation transfer | All packets of the optimized 37,006-byte, 229-frame scrolling-text GIF were acknowledged. Visual playback result recorded below when available. |
| Large temporary transfer | A larger GIF transfer timed out partway through and the device disconnected. The app reported failure. Added a conservative 60 KB temporary-resource limit and optimized palettes. The exact hardware limit is unknown. |
| Persistent program upload and power-cycle retention | A saved upload to program 61 was acknowledged for all 37,006 bytes. The active playlist was unchanged. Power-cycle retention and visual playback remain unverified; do not infer them from acknowledgement. |
| Other native modes | Implemented from the inspected command builders; not all visually verified on this panel. |

## Automated checks

13 checks pass: golden device-info request, every fragmentation boundary, junk and concatenated frames, checksum-error recovery, invalid-length recovery, minimum/checksummed-minimum frames, maximum size and bounded buffering, TLV length boundaries and truncation, RGB palette order and row packing, 24-bit fallback, resource segmentation, text/GIF round-trip with delays, and invalid-input limits.

A separate native Windows media test imported a generated two-second H.264 MP4 and produced 20 RGB frames at 96 × 20. The fixture was generated with an existing local FFmpeg installation; FFmpeg is not an application dependency.

The packaged desktop window was launched and visually inspected. Scan and connection succeeded in the desktop UI. The UI correctly reported the interrupted large transfer. File-dialog automation was unreliable in the computer-use helper, so opening/saving projects through the actual Windows file dialog is not claimed as an automated UI pass.

LM Studio was used for a bounded draft of framing-test cases. Its checklist was revised: a checksummed frame cannot use the ten-byte unchecksummed minimum because checksum bytes cannot overlap the flags/class fields. The primary agent implemented and ran the tests. No credentials, personal records, or deployment decisions were delegated.

## Remaining limits

No claim of full vendor-app parity or certification. Long-duration soak testing, unusual GIF disposal patterns, every firmware mode, multiple simultaneous panels, other Bluetooth adapters, and installation on a clean Windows 11 machine remain unverified. Self-contained publishing supplies the runtime but does not substitute for a clean-machine test.

## Artwork library — 2026-11-24 / v0.2.0

- Downloaded all 843 unique entries returned by the original app’s 96 × 20 shared catalog through its normal guest session: 809 animated assets and 34 still images; zero failed downloads. Catalog pagination ended with an empty page. This is that dimension-specific catalog snapshot, not every size in the vendor service.
- Pillow verified downloaded image files; all 843 also decoded through the Windows application's RenderService with matching frame counts. Local files and thumbnails total about 29 MB, with manifest provenance and SHA-256 hashes.
- Fifteen automated checks passed, including search/type filtering and handling missing files, unsafe paths and malformed manifests.
- Native Windows UI verified thumbnail display, ID search, and loading a 75-frame eye GIF into the existing editor; successive screenshots showed animated preview changing. No panel content was sent or replaced during library testing.
- Assets are stored in the current user's LocalAppData and excluded from the portable app ZIP. The portable application was rebuilt as v0.2.0.
- Local LM Studio supplied acceptance-check suggestions. They were revised (one filter assertion was contradictory); relevant behavior was checked in automated tests and native UI. Local-model output was not treated as execution evidence.


## Original GIF upload correction — v0.2.2

Removed the unverified 60 KB temporary-upload restriction, superseding the earlier safeguard. Panel-sized animated GIFs now retain their original bytes instead of being re-encoded; resized content still uses the existing renderer. Original palette, frame disposal, compression and timing are preserved in uploads.

The downloaded 75-frame eye animation 47182.gif is 23,486 bytes. The former conversion generated 115,442 bytes; byte-identical passthrough was verified on the new path. Seventeen checks passed, including passthrough under all fit modes, timing, resizing, static PNG raster conversion, packet reconstruction above 60 KB and the remaining 8 MB encoder bound.

The physical panel acknowledged the complete 62,736-byte 37330.gif temporary transfer and final playback command. Visual appearance was not independently confirmed. This validates a transfer beyond the removed cutoff, not unlimited device memory or all files. No normal program slot was replaced.

Local LM Studio drafted four regression cases; suggestions were adapted to executable checks. Its suggested 8 MB UI acceptance test was not treated as hardware-capacity evidence.

## GitHub downloads and updates — v0.4.0

Twenty automated checks pass, including stable-version ordering, release asset validation, checksum rejection, archive path traversal rejection, cancellation, and atomic artwork activation. The complete 843-item archive passed extraction and per-file checksum validation in an isolated temporary library. Existing library folders are preserved. The native application downloaded the public GitHub pack successfully, activated all 843 assets, and left the original manifest hash unchanged. The Updates dialog successfully queried GitHub and rejected the older published application version. Installer handoff is covered by post-release smoke verification.

## Published update verification — v0.4.1

On November 27, 2026, the installed v0.4.0 application detected the public v0.4.1 release, downloaded and verified its installer, saved the current test design, closed, upgraded in place, and reopened automatically. The reopened editor displayed the original test text and the recovery success message. No extra close-app prompt appeared. The installed DLL hash matched the published build, the registered installation version was 0.4.1, and the previous artwork manifest hash was unchanged.

This supersedes v0.4.0's early AppMutex check, which raced with application shutdown. Inno Setup retains its file-in-use handling. Public installer, portable ZIP, and checksum file digests matched local release artifacts. The updater was tested on this Windows PC, not a separate clean machine.

Local LM Studio supplied a bounded rewrite of download/update messages. Its wording was reviewed and slightly revised; the application behavior was verified with automated checks and the live native UI.


## Stored program management — v0.5.0

Read-only queries of all 90 numbered slots initially reported 16 occupied and 74 empty. With explicit user authorization, the numbered slots were deleted using tag 8 with an explicit list of IDs 0–89. Readback verified 90 empty, zero occupied, zero unknown. A saved color image in slot 1 then changed its state to occupied; deleting that slot changed it back to empty. No format or factory-reset command was used.

Twenty-two automated checks pass, including empty/occupied/unknown parsing, missing records, malformed or duplicate records, unrequested IDs, and exact single/bulk deletion command bytes. The original client's zero-key empty sentinel was confirmed on hardware; all-FF keys remain unknown conservatively. Local LM Studio drafted bounded test suggestions; these were revised against the source and hardware responses, then implemented and run locally.

Image/GIF byte readback is not implemented or established by the observed protocol. Slot selection reports occupancy; Play slot uses the physical screen. The playlist is not used as a storage inventory.


The native v0.5.0 UI reconnected after a panel power cycle, displayed Program 61 as Empty, and refreshed Program 1 to Empty when selected. The installed application was upgraded to 0.5.0, reopened successfully, and its DLL hash matched the release build. Public installer/portable/checksum assets were verified against GitHub digests.

