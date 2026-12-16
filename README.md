# H-mobileEdite 1.1.0 preview

Arabic-first Windows x64 Android maintenance utility. **Development build, incomplete.** Use a spare owned test phone with a backup. No subscription, account, telemetry, licence server or embedded ADB. Core workflows are local. Network access is used for user-initiated platform-tools download, GitHub release checks and companion LAN transfers.

© Eng. Hayder Fuad — +967776797221 — asydalwr@gmail.com — https://github.com/asydalwr

[Downloads](https://github.com/asydalwr/H-mobileEdite1/releases) · [العربية](README.ar.md) · [Build and signing](BUILD-WINDOWS.md) · [MIT](LICENSE)

## Getting started

Run the self-contained EXE on Windows x64 or use the per-user installer. The installer uses a self-signed certificate for tamper detection. It does not establish publisher identity. Expect SmartScreen or unknown publisher warnings until a CA-issued certificate is used. Keep the installer in a clean directory and check SHA-256 before use. Inno Setup warns that Windows compatibility shims for the requested setup.exe name may load adjacent DLLs.

Select an official adb.exe in Settings or request a download from Google. Downloaded adb.exe must pass Windows Authenticode verification. An unsigned build may be refused. Enable USB debugging, connect over USB, check the computer fingerprint on the phone and authorize only your own computer. Choose the device and refresh the app list. Disable debugging when done.

Use Ctrl-click to select packages. Review the complete confirmation list before changing anything. Freeze uses Android's disable-user for the current user. Restore uses the local ledger. Uninstall can lose data permanently. Re-enabling a package does not restore erased data. Keep the device connected until read-back completes. Interrupted operations can leave state outside the ledger. The critical-package filter cannot recognize every vendor dependency.

Standard scan samples foreground activity for ten seconds. Leave the phone untouched. Smart scan observes for one minute. Scores are clues, never proof. Foreground +40, accessibility and admin +20 each, overlay, missing launcher and non-Play installation +15 each (unknown installer +5), recent installation +10. Smart scan adds repeated visits +20, dwell and ad activity +10 each. The cap is 100 and thresholds are 20, 40 and 70. Device output varies and unavailable indicators may be misclassified. Nothing is removed automatically.

Local files under %APPDATA%\H-mobileEdite include the ledger, blocklist, preferences and rotating JSONL logs. Logs and exports may contain personal filenames or app names. Protect these files.

## Companion

Android 10+, separate APK. Use only on a trusted private network. Select up to 100 files on the sender, transfer the complete HM1 payload directly to the receiving phone through a trusted channel and enter the six digits separately. Confirm filename and size. Keep both apps open. The receiver writes to Downloads after SHA-256 verification. The sender uses an ephemeral Android Keystore key, TLS 1.3 and port 29117. Pairing expires after five minutes. Do not accept pairing data supplied by a third party.

## Scope and verification gaps

- F1–F5 include manual refresh, screenshot, package inventory, blocklist, ledger, package actions, split APK installation and APK pull. Automatic discovery, labels and icon resource decoding, rich filters and robust bundle metadata handling remain incomplete.
- F7–F11 offer scored scans, current foreground capture, launcher queries and recent log monitoring. Guided baseline comparisons, precise event correlation, incremental monitoring, complete repair reports and tunable patterns remain open.
- F12–F16 provide basic browsing, upload, download, rename, mkdir, delete, trash search and Windows Shell folder import. No recovery of permanently deleted files. Apple detection and selective media catalogs, full transfer planning, verified backup manifests, retry, restore and contact workflows remain incomplete. Shell copy is asynchronous.
- F6, F17, F18 and F21 remain gated on desktop. History archive codecs and desktop count/date summaries exist. The companion supports batches of up to 100 files on a trusted LAN. QR scanning, resume, companion cable coordination, VPN, SMS, calls, app migration and other specialized kinds remain open.
- F19–F20 include OTA controls, official settings shortcuts, language switching, log, export, About and manual update lookup. Advanced maintenance, full settings persistence, complete localization and visual polish remain open.
- Needs Windows/device verification including WPF layout, installation, ADB, OTA, OEM differences, Apple devices and companion transfer.

## USB file copy preview

Connect and authorize two Android devices. In Transfer, browse the source selected in the header, select individual files and choose a different USB destination. Review the direction and confirm. Files pass through temporary PC storage into a fresh Download subdirectory. Both Android devices need sha256sum and stat support. A failed verification or interruption can leave a .partial file on the receiver. Completed files are retained. This preview uses test signing keys distinct from the published APK.
