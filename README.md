# JH Dynamic Controls

**A controller-to-keyboard cheat sheet for VODKA 0.9.2 (Windows).**

Made for people who have spent hours playing with a controller, then switch to keyboard and mouse and suddenly have no idea which keys do what. Keep the familiar controller layout on a second monitor or in a small floating window, and see your actual keyboard bindings as you play.

- DualSense, DualShock 4, Xbox Series and Xbox One layouts; gamepad or list view.
- Context-aware controls for on-foot play, driving, boats and other selected states. Automatic mode follows reported controller routing; manual selection is available when the game does not report a transition.
- Resizable, always-on-top, transparent and click-through modes; maximize or restore with the title-bar button, or drag a maximized window to float it again.
- Optional Half Throttle: choose a key and 10–90% acceleration target, and swap which combination gives full power. Works only in eligible cars with the optional patched VODKA core.

![Example controller-to-keyboard guide](docs/Preview.png)

## Install

1. Close the game and back up your VODKA folder.
2. Download the Windows ZIP from [Releases](https://github.com/JungleHam/JHDynamicControls/releases). Verify its SHA-256 hash; see below.
3. Extract the ZIP into the folder containing vodka.exe (merge mods). In VODKA's Mods tab, enable Native mods and JHDynamicControls.dll, then launch.
4. The floating guide opens automatically. You can reopen it by running mods/JHDynamicControls/Controls.exe. To disable it, close the game and uncheck the DLL.

The guide works on stock VODKA 0.9.2. **Half Throttle needs the optional source patch** to the matching 0.9.2 core; no patched launcher or game binary is shipped. See [build and install the optional extension](docs/Development.md). The main toolbar lets you turn Half Throttle on/off, swap modifier direction and configure the key/pressure. For example W at 50% and W + Left Alt at 100%, or the reverse. Modifier alone does not accelerate. Real-world gameplay validation of the extension remains outstanding.

## Review and verify

The entire mod and companion are available here: [C# UI and routing](Viewer.cs), [local integration](Vodka.cs), [native loader](native/mod.cpp), [throttle](Throttle.cs), [runtime patch](runtime/half-throttle.patch), [tests](tests/) and [build scripts](build.ps1). The companion reads local bindings and launcher log events; the native DLL communicates using a local named pipe. There is no updater, telemetry, network client or raw key logging in the mod. Native code runs in the VODKA process, so review the code before installing. This is not an independent security audit.

[Usage guide](docs/Usage.md) · [Build instructions](docs/Development.md) · [Technical integration](docs/Integration.md) · [Compatibility and test notes](docs/Compatibility.md) · [GitHub Actions](https://github.com/JungleHam/JHDynamicControls/actions)

Compare the ZIP hash with the release's SHA256SUMS file:

```powershell
Get-FileHash .\JHDynamicControls-0.3.3-win64.zip -Algorithm SHA256
```

For a CI-attested release, verify provenance with GitHub CLI:

```powershell
gh attestation verify .\JHDynamicControls-0.3.3-win64.zip -R JungleHam/JHDynamicControls
```

The workflow builds from the reviewed commit, runs automated headless checks, and generates SHA-256 checksums and provenance for the exact release files. A new version on main is tagged only after the build succeeds. A hash verifies integrity, not safety; a provenance record establishes build origin, not a proof of absence of malware. To inspect or build entirely yourself, clone this repo and follow the development instructions. No game or third-party product photographs are distributed.

## License

GPL-3.0-or-later. The optional runtime patch follows the upstream license. Original controller diagrams are generated from the included PowerShell script; third-party runtime notices are in assets. Not affiliated with the game, VODKA or controller manufacturers.

