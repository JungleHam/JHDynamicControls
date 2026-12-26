# JH Dynamic Controls 0.3.3 • Windows x64

A desktop reference for stock VODKA 0.9.2. Your keyboard and mouse settings come from the selected INI. The controller selector changes the controller diagram and button names. It does not change the game's input scheme.

## Half Throttle

The main-screen bar is always visible, including the on-foot guide and compact/list views. **Half Throttle: ON/OFF** toggles the feature. **Modifier: 50%/100%** (or the selected reduced percentage) swaps the two acceleration targets. **Configure** opens the key and percentage settings, also available from the gear menu. Record a free key, adjust the target from 10% to 90%, then save. Escape cancels capture. The default is off, unassigned, with a 50% target. Shift and Ctrl control lean. Alt often controls the right stick. The 0.3.2 update is companion-only and uses the unchanged 0.3.1 core.


In an ordinary car, hold your accelerator for normal power. Add the modifier for the reduced target. Release it to return to full power. To reverse the behavior, enable **Hold modifier for 100% throttle**: acceleration alone then uses the configured reduced value, and adding the modifier requests full power. The default preserves the original direction. In either direction the modifier alone produces no throttle. VODKA's configured rise and fall times still apply. A stronger physical trigger or an independent digital action can override the displayed target.

The driving strip in Gamepad and List shows the configured chord. **Waiting for car** means there is no current eligible route. **Car ready** means live driving checks passed. **Active** means the keyboard limit is being applied. The final percentage beside the trigger shows merged input pressure. Selecting Driving only changes the guide. A disconnected, conflicted or unsupported setup cannot activate the limit.

The stock core supports the guide. Half Throttle requires the matching custom 0.9.2 core (the 0.3.1 v2 extension is needed for the inverse direction) described in [Development](Development.md). The normal ZIP contains no replacement core. See [Compatibility](Compatibility.md) for checks and rollback.

## Install or disable

1. Close the game. Make a backup of your VODKA installation and settings. Verify the release archive against SHA256SUMS.txt using Get-FileHash.
2. Extract the installation ZIP into the directory containing vodka.exe. Merge the mods folder. Keep mods/JHDynamicControls.dll and mods/JHDynamicControls/Controls.exe together with the assets directory. Avoid duplicate .dll.disabled files when upgrading.
3. Open the launcher’s Mods tab. Choose your profile, enable Native mods and JHDynamicControls.dll, then press Play. The guide works without VISE, administrator access or changes in the game folder.
4. To disable for the next run, exit the game and toggle JHDynamicControls.dll off. To remove, close the companion and game, delete only mods/JHDynamicControls.dll (or its .disabled/.off variant) and mods/JHDynamicControls/. Optionally remove %LOCALAPPDATA%/JHDynamicControls for a settings reset. Leave all other files in place.

For a complete rollback after a core upgrade, use the verified backup as described in [Compatibility](Compatibility.md). Avoid restoring old saves or overwriting current launcher settings. The application has no updater.

## Use

- Drag the header or diagram to any display. Use the maximize/restore button to switch sizes, or drag a maximized window to restore a regular floating size. Resize at an edge or corner. Pin means always on top. The diagram shows the primary key on each control. Hover to inspect the action and all alternatives. Choose List for the full table and Gamepad to return. Compact reduces the window and hides additional actions. The gear menu adjusts opacity, transparency and text size.
- **Ctrl+Alt+F11** toggles click-through and restores mouse control. If Windows cannot register this shortcut the option is disabled. The companion starts without activation. Clicking a control intentionally interacts with the desktop.
- Select a controller, primary context, then an optional secondary state. For example choose **Driving → Drive-by**. Acceleration and handbrake stay visible. Select **Automatic → Follow events** to return. In manual mode choose a secondary state explicitly. **Reference** is an on-foot guide while waiting for a report. It does not establish the player's position.
- **Last seat report** can be stale. The stock runtime logs some pad changes only once. A return to the same layout may produce no event. Use the manual selector whenever the guide differs from play. Standard and Classic refer to the four reported on-foot pad sources. Other assignments may be unreported. F5 in VODKA forces foot input and changes gameplay. Use the display selector for a visual-only override.
- LMB, RMB and MMB mean left, right and middle mouse buttons. WASD and IJKL correspond to the configured stick directions in the tested profile. L and R are stick movement in List. LS/RS (L3/R3) indicate clicks. Slashes separate alternatives. A plus sign means a chord. Direction arrows indicate the order of the movement keys. A dash means no displayed assignment. The INI's virtual-key names are preserved. The pressure guide assumes the fixed U/O and number keys are available. Conflicts, controller-specific touch gestures, runtime hotkeys and every conditional suppression rule cannot be reconstructed from the INI.
- **Connected** means the mod pipe is live. A missing seat report is possible while connected. When disconnected the open window keeps the last layout. Close the companion at any time. To reopen during play, run mods/JHDynamicControls/Controls.exe. If the game is closed, opening the viewer gives the saved bindings and last available seat report from the recent launcher log. The companion does not restart itself after a crash.
- If the window is missing, check the profile and native-mod switch, then System → Logs for “Mod JHDynamicControls loaded”. Verify the path to your key file in Launcher → Folders. Standard and portable profiles are supported. Files must be local fixed-drive .ini files. Custom log locations on manual reconnect, extra mod directories and multiple simultaneous VODKA installations are outside this release's tested setup.

See docs/Compatibility.md for validation and known gaps. docs/Integration.md describes the evidence, security review and optional future runtime change. Source builds include docs/Development.md. Diagram attribution and runtime notices ship in assets.




