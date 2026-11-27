# ConsoleBench — development branch

This preview extends X360GameHack's .NET Framework 4.8.1 WinForms shell rather than porting the existing Xbox engines. Original project credits and GPL-3.0 license remain. Main branch is unchanged.

## Native in this preview (new features are not hardware validated)
- Per-platform sidebar, dashboard, Android, shared library and troubleshooting.
- Local PS4 PKG magic/content ID inspection (not full package integrity or signature validation); bounded PARAM.SFO metadata parsing; filename-only Switch title ID hints; recursive read-only inventory, possible duplicate grouping and CSV export.
- SHA-256 calculation/verification, drive capacity/filesystem listing, ping and single-port TCP checks.
- Android authorized ADB device list, properties, battery, disk, installed apps, bounded recent logcat, explicit APK install and shared-storage folder pull to a unique destination. No app-private save access promised.
- Existing Xbox functionality and shared FTP browser preserved. Use the actual server port shown by the console (GoldHEN often 2121).
- External tool launchers remember user-selected executables. No external binaries downloaded or copied from other projects by this change.
- Upstream automatic updates and launch counter are disabled in the main window. Existing Xbox settings, binary name and licensing code remain; third-party Xbox features may still access their own services. Do not install over a working upstream copy.

## Not native yet
PS4 full validation, extraction, merging, remote package installation and shadPS4 management are delegated to PS4 PKG Tool; Switch advanced package functions to Switch Library Manager; emulator / compression tooling is external. No automatic conversions, multi-device sync, update/DLC download, Google Sheets connection, or new MCP commands in this preview. Xbox One/Series is Dev Mode documentation and diagnostics only; no retail backup installer.

## Build
Visual Studio with .NET desktop workload and .NET Framework 4.8.1 targeting pack. GitHub Actions compiles and runs synthetic fixtures (PS4 header, truncated file, SHA-256, scan, CSV, command quoting, SFO and bounds checks). The CI artifact is a compiled preview, not the full upstream payload or installer. Existing physical-drive helper requires the upstream protected installer setup; don't use raw-drive writes from this preview. See upstream TESTING.md for original feature status.

## References
- PS4 package layout: https://www.psdevwiki.com/ps4/PKG_files
- Advanced package app: https://github.com/pearlxcore/PS4PKGTool
- Android ADB: https://developer.android.com/tools/adb
- Existing Xbox code: https://github.com/IcyModz420/X360GameHack2025

Only work on devices and backups you own. Back up before writes; the existing Xbox flash tools remain experimental.
