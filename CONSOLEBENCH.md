# ConsoleBench — development branch

This preview extends X360GameHack's .NET Framework 4.8.1 WinForms shell rather than porting the existing Xbox engines. Original project credits and GPL-3.0 license remain. Main branch is unchanged.

## Native in this preview (new features are not hardware validated)
- Per-platform sidebar, dashboard, Android, shared library and troubleshooting.
- Local PS4 PKG magic/content ID inspection (not full package integrity or signature validation); bounded PARAM.SFO metadata parsing; filename-only Switch title ID hints; recursive read-only inventory, possible duplicate grouping and CSV export.
- SHA-256 calculation/verification, drive capacity/filesystem listing, ping and single-port TCP checks.
- Android authorized ADB device list, properties, battery, disk, installed apps, bounded recent logcat, explicit APK install and shared-storage folder pull to a unique destination. No app-private save access promised.
- Existing Xbox functionality and shared FTP browser preserved. Use the actual server port shown by the console (GoldHEN often 2121).
- External tool launchers remember user-selected executables. No external binaries downloaded or copied from other projects by this change.
- Upstream automatic updates and launch counter are disabled in the main window. Settings are stored separately under %AppData%/ConsoleBench; existing Xbox binary name and licensing code remain; third-party Xbox features may still access their own services. Do not install over a working upstream copy.

## Not native yet
PS4 detailed inspection, validation and extraction are integrated batch actions via the user-installed OrbisPkgTool CLI. Merging, remote package installation and shadPS4 management remain delegated to PS4 PKG Tool; Switch advanced package functions to Switch Library Manager; emulator / compression tooling is external. Batch CHD (CD and DVD), RVZ conversion and verification are available via user-installed chdman and DolphinTool, with fresh destination folders and no source deletion. No multi-device sync, update/DLC download, Google Sheets connection, or new MCP commands in this preview. Xbox One/Series is Dev Mode documentation and diagnostics only; no retail backup installer.

## Build
Visual Studio with .NET desktop workload and .NET Framework 4.8.1 targeting pack. GitHub Actions compiles and runs synthetic fixtures (PS4 header, truncated file, SHA-256, scan, CSV, command quoting, SFO and bounds checks). The CI artifact is a compiled preview, not the full upstream payload or installer. Existing physical-drive helper requires the upstream protected installer setup; don't use raw-drive writes from this preview. See upstream TESTING.md for original feature status.

## References
- PS4 package layout: https://www.psdevwiki.com/ps4/PKG_files
- Advanced package app: https://github.com/pearlxcore/PS4PKGTool
- Package CLI: https://github.com/pearlxcore/OrbisPkgTool
- CHD: https://docs.mamedev.org/tools/chdman.html
- RVZ: https://github.com/dolphin-emu/dolphin/blob/master/Readme.md
- Android ADB: https://developer.android.com/tools/adb
- Existing Xbox code: https://github.com/IcyModz420/X360GameHack2025

Only work on devices and backups you own. Back up before writes; the existing Xbox flash tools remain experimental.

## Requirements and owned devices
The sidebar prioritizes PS4, Xbox 360, Retroid G2, Wii U and TrimUI Brick Hammer; Switch is lower priority. Requirements installs pinned x64 releases of OrbisPkgTool, PS4 PKG Tool and scrcpy/ADB into a per-user tools folder, verifies archive size and SHA-256, and records executable paths. No programs are executed automatically. Optional engines can be located manually. The new installer and Brick folder backup are not hardware tested. Reinstall creates a separate folder; no previous installation is deleted. A configured path is not proof the external executable works.

## Maintenance and Nintendo compatibility pass
Device health adds a read-only Xbox JRPC2 temperature watch (15 seconds), Android battery/thermal service inspection, manual readings, and local CSV history. Plain XBDM is insufficient for sensors. No remote PS4/Wii U/Brick sensor support is claimed. Wii/GameCube raw ISO header identification, Nintendont game/disc2 ISO preparation with no overwrite, and Wii ISO to split WBFS via manually configured Wiimms ISO Tools are added. Wii U installable folders, vWii loader files, and Cemu formats remain separate. Neither PC tooling nor FTP installs homebrew on the console. See https://wit.wiimm.de/wit/cmd-copy.html and https://github.com/FIX94/Nintendont for format references. New features are beta until tested with real consoles.

## Network device manager
Network (sidebar and Settings > Network) stores device nickname, console type, IP/hostname, FTP port and credentials, passive mode, and optional games/saves paths. Existing FTP profiles remain the shared storage; old entries are not deleted. Test FTP performs authenticated root listing; Browse saves the device and opens the existing file browser. XBDM is a separate Xbox 360-only connection; XeLL remains under Settings > Xbox network (advanced). FTP does not install games or guarantee access to protected files. Android/Brick require a compatible server, and Wii U requires console-side FTP homebrew. Plain FTP is for trusted LAN use only. Game and save paths are user-configured; no guessed destructive paths. Network integration is not yet tested on physical devices.

## Console workspace redesign
The main sidebar now prioritizes devices and shared utilities rather than individual Xbox functions. Existing Xbox tools remain accessible through its Games, Files & console, Saves & profiles, Advanced and Recent tabs. PS4, Wii U, Android and Brick workspaces use the same tab pattern, a searchable multi-column file library and direct saved-device FTP picker. PS4 adds CLI-backed GP4 generation/build, merge, repack, list and verify using the documented OrbisPkgTool commands; real PS4 compatibility remains experimental. Wii U folder inspection reads local meta.xml or recognizes possible WUP layout without claiming validation. Brick folder comparison is one-way, size/path based, and optionally copies missing files only, never overwrites. Android wireless ADB pairing/connect uses device-provided endpoint and pairing code. Shared operation logs remain visible below tabs. External engines are still requirements; no new physical-console validation is claimed.

## Queue, remote libraries and matching
PS4 header-based package grouping distinguishes base candidates, patches, and add-on candidates using content type/flags; it cannot guarantee update compatibility or infer version. Remote FTP inventory reads configured Games paths, with depth/directory/row limits and CSV export; it is a file inventory, not console database enumeration. Format advisor suggests destination-specific workflows. The persistent queue stores jobs locally and runs supported batch CLI actions one at a time after explicit start. Pause takes effect between jobs; interrupted jobs are never automatically restarted. PS4 build/merge/repack also use the queue; a merge checks matching content IDs before enqueueing. Queue is local-only and should not be imported from untrusted sources. See https://github.com/flatz/ps4_remote_pkg_installer/blob/master/pkg.h for header definitions.

## PS4 LAN installer and optional sensor endpoint
The PS4 Files & console tab opens a remote installer for a single local owned package. It uses the documented flatz direct /api/install and /api/get_task_progress interface, and serves one file over a random-port HTTP endpoint bound to a selected private IPv4 PC interface; only the selected private PS4 IP is accepted. GET/HEAD and single HTTP byte ranges are supported. Keep the server running until the console completes. Requires compatible console-side Remote Package Installer; no automatic payload injection. Firmware compatibility and real transfers are untested. Optional PS4 sensor read requests GET /sensors from an already-running WebRTE-compatible server on port 771. WebRTE documents firmware through 13.00 only; no 14.02 compatibility claim. Wii U has no verified live sensor adapter. References: https://github.com/flatz/ps4_remote_pkg_installer and https://github.com/saudid0s/WebRTE.

PS4 sensor watch polls every 15 seconds while Device Health is visible and records only documented numeric cpu_temp_c and soc_temp_c fields, stopping on failures or missing readings. No supported Wii U temperature interface has been identified.
