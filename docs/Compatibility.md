# Compatibility and test report

## 0.3.3 - 26 December 2026

Adds an explicit maximize/restore control, background double-click, and drag-to-restore behavior. The previous floating bounds are preserved when maximizing; a full-size custom window can restore to a useful default. The optional core and native mod protocol are unchanged.

## 0.3.2 - 26 December 2026

The permanent main toolbar exposes both throttle switches and configured key combinations in every guide mode. The existing 0.3.1 core and native protocol are unchanged. The public project uses original schematic controller images, not locally tested third-party photography. The 56 companion and 15 synthetic host checks were passed on Windows. Real driving with the optional patched core has not been verified.

## 0.3.1 - 26 December 2026

Adds **Hold modifier for 100% throttle** in Half Throttle settings. Default OFF preserves 0.3.0: accelerator alone 100%, modifier plus accelerator the configured 10-90%. ON reverses the two targets; modifier alone still produces zero gas. The setting persists, updates the preview immediately, and cannot activate on the v1-only core. Existing Left Alt / Right Alt split remains intact. The guide shows both targets, and live runtime qualification is unchanged.

172 runtime tests passed (including reversed analog routes, input retention, independent physical input and safe release). 50 companion checks and 15 synthetic host integration checks passed, including the new two-target preview, persisted direction, binding conflict and v2 handshake. Real car driving and physical device behavior remain unverified for 0.3.1. Test both directions in a clear ordinary car, then check on foot, on a motorcycle and with menus open. The patched runtime remains a private local build, excluded from the distribution archives.

Rollback: close the game and companion and run Restore.ps1 from the verified 0.3.0 backup; direction falls back to the old behavior when that version is restored. This restores only core, DLL, companion and updated docs, leaving current bindings, saves, settings and shader cache unchanged.


## 0.3.0 • 26 December 2026

The companion still supports stock 0.9.2. The optional keyboard limit requires a core built against 330ec3044bb28214297d22537148ecd81efd78fd with the JH v1 extension. The launcher can issue a custom build warning. The installed shader pack matched its pinned 184-file manifest. Cache reuse depends on the driver and the current pipeline set.

Windows checks covered 171 runtime cases for keyboard routing, tap retention, native controls and vehicles, 46 viewer checks including 225 route pairs, and 14 smoke checks on stock and extended test hosts. All four photo layouts and the List view were rendered. The simulated car test fed keyboard states through the real evaluator, tap handler, merge, GameInput hub and current reading API. It returned 0, 1, 0.5, 1, 0, 0, 0.5, 0, 0 across both key orders with ramps disabled. A simulated LT route and stronger physical input were checked separately. The tests also confirmed that assigning Right Stick Mouse to RAlt frees LAlt and preserves the right-side action. Fixture host replies test transport only.

These automated results exclude actual gameplay and physical hardware. For an offline check use a car on a clear road. Verify 100% with the accelerator, 50% with the modifier, then 100% and 0% on release. Repeat starting with the modifier. Verify the status leaves Active on exit, seat change, bike, menu, map, minigame and loss of foreground. Check brake, aim, fire and steering separately. Close the companion to drop the lease. Status updates are sampled and may miss very short presses.

### Rollback

Uncheck the option or close the companion to stop the limit. For a complete restore, exit the game and companion and run the saved Restore.ps1 in the backup folder with PowerShell 7. It verifies both manifests, restores the previous core, DLL, companion and changed documentation, and leaves game data, bindings and launcher settings alone. The old viewer ignores the three additional settings. The original settings snapshot is under config. If a file has since been changed by an updater, the script stops before replacement.

## Earlier guide validation • 25 December 2026

Version 0.2.1 uses user-supplied transparent PNGs for Xbox One, Xbox Series and DualShock 4. The existing DualSense image and input logic are unchanged. All three new layouts were rendered and checked for label overlap. The automated checks were repeated with the new artwork. The original live gameplay observations below apply to the unchanged integration.

## Virtual controller assignments

The application reads the configured key names and follows VODKA's reported pad destinations. The latest on-foot report in the live session was 10 / 6 / 5 / 7. In the source PAD_SOURCES order, those mean LS / A / B / X for sprint, jump, crouch and reload. This is the Standard layout. Classic and literal UI controls have the identity route 6 / 7 / 10 / 5. Automatic layout routing requires AutoPadLayout and usable primary bindings. A gamepad photo changes labels only.

| Virtual position | Standard on foot, using the tested INI | Literal menu input | Normal driver, tested INI |
|---|---|---|---|
| A / Cross | Space or X | Shift or Enter | Space handbrake, Enter literal |
| X / Square | R or Backspace | Space or X | X |
| B / Circle | Ctrl | R or Backspace | R or Backspace |
| Y / Triangle | F | F | F |
| LS / L3 | Shift or Enter | Ctrl | LCtrl |
| RS / R3 | C or Mouse3 | C or Mouse3 | C or Mouse3 |
| LT / L2 | Mouse2 | Mouse2 | S |
| RT / R2 | Mouse1 | Mouse1 | W |
| LB / L1 | Tab | Tab | Tab |
| RB / R1 | Q or Mouse5 | Q or Mouse5 | Mouse1, Q or Mouse5 |
| Left stick up / left / down / right | W A S D | W A S D | Shift A RCtrl D |
| Right stick up / left / down / right | I J K L | I J K L | I J K L |
| D-pad up / left / down / right | Up, Left, Down, E or Right | Same | Same |
| View / Menu | V / Esc | Same | Same |

The camera also responds to mouse movement. Alt + Mouse forces manual stick control when available. Driving aim is a separate native action on Mouse2. CapsLock or Mouse4 synthesizes both stick clicks. X can be suppressed while aiming for the native shoulder action. Examples reflect the tested setup and are not hardcoded replacements for a missing INI.

## Coverage

| Surface | Results and limits |
|---|---|
| Windows x64, VODKA 0.9.2 | Installed in the supplied existing folder. Default profile showed 1 of 1 enabled. A verified isolated launcher copy toggled the DLL off and back on. The user's actual game log confirmed DLL initialization. No launcher recompilation or game-file change by this mod. |
| Foot, driving | Live session reported both routes and a later return to foot. UI inspection matched the changed states and LCtrl horn. Reports may be missing for repeated or unchanged layouts. A seat of None is interpreted as foot routing and cannot prove a playable scene. |
| Boat | INI-driven reference, observed in earlier logs and tested by replay and synthetic events. No live boating validation. |
| Minigames, radio, F5 | Digital/Idle reports seen live. Stick, trigger, F5 and overlapping state logic exercised with test events. The signal describes input routing, not the minigame identity. Inferred alone is ignored. |
| Running, sprint, aim, shoot, unarmed, melee, stealth, cover, drive-by | Manual secondary references. They retain the underlying bindings and show relevant key changes. Some are shared generic actions. No independent detection or live validation. |
| Passenger, motorcycle, airplane, helicopter, swim, dive | Manual references. Motorcycle shares the driver scheme. Airplane and helicopter share flight rules. Runtime conflict resolution, native yaw readiness and extra aircraft options cannot all be confirmed. |
| Map, phone, menus, wheel, quick navigation, interactions | Manual prompt references. No paired open/close API in the stock native DLL interface. UI prompts and game-specific special actions can override them. |
| Four controller photos | Rendered all four, checked compact and enlarged text, list and annotated views. DualSense selected on the actual desktop. The physical controller's custom hardware profile is not read. |
| Focus, monitors, DPI | Game foreground on primary, companion on the right display. Reopened on the same monitor with the same size. The test fixture also used negative coordinates. Both observed live windows ran at 96 DPI. PerMonitorV2 is declared. Differing DPI scales, hot-plug and every click-through mode were not physically tested. |
| Closing and recovery | Companion restarted on the running game without changing foreground window or game PID. A separate test host exercised forced companion termination, reopening, retained layout on disconnection and new-session reconnect. |
| Bindings and saves | Read the user's actual INI and replayed reports. A test file changed horn from LCtrl to Num9 while the viewer was attached. No save edits or writes to the game directory by this tool. User gameplay and the launcher can update their own data. |

The live session used the same native DLL and the earlier list UI. The final keycap UI was checked against the recorded routes, the actual local INI, rendered views, a fresh test-host connection and the installed window after reopening. No instrumentation of individual game inputs was used. Four source slots are visible in the log. Unreported swaps, partial or conflicting assignments, stale reports, transient held keys and precise suppression timing remain unverified. Use manual modes when needed.

## Measurements

- Routing-results.txt lists the assertions, the number of recorded events parsed and the route construction time. Building all mode pairs checks structural completeness. It does not validate every action in gameplay.
- Integration-results.txt reports end-to-end UI checks with the synthetic loader, including process startup and test polling. File length fallback checks run every 500 ms because a Windows watcher test saw no notifications on four open-handle writes and one on close.
- Earlier connected list build sampled about 239 MiB private memory and 264 MiB working set. The 30-second sample had no measurable additional CPU time and may include shutdown. The test host uses a blocking pipe worker. GPU frame-time impact and long-duration performance were not benchmarked.
- No raw input logging, scene capture or polling of game memory. The optional publisher proposal and source review are in Integration.md.


