# BlockPilot 1.8
## Current release: 1.8
Update through App setup & updates > Check for updates > Install 1.8 & restart. Adaptive efficiency defaults on for Auto-plan with motion commands. Uncheck Adaptive efficiency to restore 1.7 planning behavior. Existing calibration, goal, model and controls preferences are retained. The input policy, Windows controls and executor were compared against the published 1.7 source and are unchanged. Camera/hotbar tests and manual mode keep their existing path.

### Thirteen additions
| Addition | Behavior |
| --- | --- |
| Automatic walking calibration | Reads three visible HUD coordinate positions around two 750ms forward holds. Saves an estimate only when route, confidence, level ground, displacement, direction and consistency checks pass. |
| Low-progress detection | Compares central scenery before/after movement. Three low-change attempts request replanning; six pause. Animation and lighting can affect this heuristic; it is not position telemetry. |
| Turn oscillation damping | Reversing turns are reduced to fine adjustments; repeated reversals request a new plan. |
| Confidence-scaled strides | Model confidence below 0.85 caps requested walking to one estimated block; existing execution confidence guards still apply. |
| Event-driven replanning | Reassesses on stalled movement, repeated reversal or explicit recovery, with a 24-cycle periodic review. Fresh images still precede every command. |
| Adaptive image size | Travel uses 480px images; fine control uses the selected 640/960px size. Retries and pending reviews restore detail. Reduced image detail is a tradeoff, not a guaranteed speedup. |
| Compact prompts and history | Shorter system instructions, 72-character reasons and concise effective-action history. Reply cap is 192 tokens instead of 256. |
| Phase-specific command schema | Fine-control choices constrain distance/angle and reuse cached schema objects. All 14 command types remain available. |
| Model preflight and warmup | Checks local vision capability and runs a short model test before countdown; caches successful checks for five minutes. Separate models can still cause loading overhead. |
| Stale-view recovery | Discards an over-age decision and retries with a fresh view at most twice. It never bypasses the existing eight-second gate or replays stale input. |
| Efficiency report | Shows model calls, output tokens, inference and loading time; saves BlockPilot-last-session.json with completed commands, elapsed input time (including interrupted execution), replans, corrections, retries and outcome. No screenshots are included or uploaded. |
| Completion verification | A separate current-image check reports whether the original goal appears complete when a model/planner stops. It never resumes control or overrides STOP; its verdict remains a model assessment. |
| Contradictory phase correction | A requested turn above five degrees is not shrunk merely because the reply also says fine. Reversal damping still applies. This correction never enlarges near-target walking. |

A shortcut-save error discovered during compatibility testing is also now explicitly reported if Windows returns from Save without creating a file; the app no longer reports success for that case.

### Run walking calibration
1. Enable Minecraft's displayed Position coordinates yourself. Stand on level, dry, unobstructed ground with at least ten blocks clear ahead. Keep the usual movement settings and avoid sprinting, sneaking or movement effects.
2. In BlockPilot, enable controls, open App setup & updates, scroll to Travel and fine control, and click Auto-calibrate walking from coordinates.
3. Switch to Minecraft during the countdown. The app reads coordinates, walks for 750ms, reads again, repeats once and reads the final position. F8 or focus loss cancels.
4. On success, the walking estimate and measurement timestamp are saved. Unreadable coordinates, uncertain terrain, inconsistent movement or failed persistence retain the old calibration. A stale reading can stop the calibration before movement.

This is model-assisted reading of rounded HUD coordinates, not exact game telemetry. Calibration is an estimate and should be checked with Test forward 4 blocks. Camera calibration remains the saved manual estimate because no dependable angle telemetry is available. No Minecraft code or files are modified. No live calibration was performed during development because the Minecraft desktop was inaccessible.

### Validation
229 checks passed in both 64-bit and 32-bit runs. Desktop-shortcut COM integration is explicitly skipped where the restricted test environment prevents file creation; normal desktop installation remains unverified. The regression suite covers calibration rejection/acceptance, phase schemas, progress/reversal logic, model capability checks, bounded retries, token statistics, completion parsing, all existing movement and input-release tests, updater handling and interface layout. The retained motion suite exercises 1,116 command/phase/calibration combinations and the earlier 500-cycle simulated input run. Native interface renders were inspected at 900, 1080 and 1280px.

Eight real local Ollama 4B text-description probes returned complete JSON in 66-74 output tokens each. They exercised forward travel, right turn, water refusal, mining, fine walking/aiming, slot selection and menu stopping. Two semantic contradictions (wrong aim axis and large-turn/fine label) are corrected by deterministic checks with regression coverage. A separate synthetic coordinate-image probe read 12, 64, -30 correctly and returned clear=false, correctly preventing calibration on a non-game scene. These are NOT live Minecraft tests. Actual navigation success, visual performance at 480px and end-to-end calibration remain unverified; no measured gameplay speedup is claimed.
## Earlier release: 1.7
Auto-plan now uses travel commands followed by fine adjustments. Existing manual actions and input tests retain their low-level execution path. The new motion layer compiles into those same guarded controls. Update in App setup & updates, then Install 1.7 & restart. Existing goals, models and preferences remain; motion commands default on for Auto-plan. Disable Use motion commands with Auto-plan to return to the 1.6.9 planning action format.

The 1.6.9 run log showed repeated 18-pixel turns and 250ms strafes because the model repeatedly classified the target as near. Version 1.7 asks for explicit travel/fine phases instead of applying that near classification to every walking action. Ordinary clear-ground travel is prompted as a four-block stride (1000ms with default estimates), with up to 2000ms per command. Fine control still supports short intentional adjustments. Each completed command is followed by a fresh image; no AI request is made between its input segments.

### Model-accessible commands
| Command | Amount choices | Unit |
| --- | --- | --- |
| walk_forward | 0.25, 0.5, 1, 2, 4, 6, 8 | Estimated blocks |
| walk_back, strafe_left, strafe_right | 0.25, 0.5, 1, 2, 4 | Estimated blocks |
| turn_left, turn_right | 2, 5, 15, 30, 45, 90 | Estimated degrees |
| look_up, look_down | 2, 5, 15, 30 | Estimated degrees |
| jump | 1 | One jump press |
| attack | 0.5, 1, 2 | Seconds holding left mouse |
| use | 0.1, 0.2, 0.3 | Seconds holding right mouse |
| hotbar | 1 through 9 | Slot |
| wait | 0.25, 0.5, 1 | Seconds |
| stop | 0 | End session |

There are 14 command names and 62 command/amount choices. No game coordinates or rotation telemetry are read. Distances and angles depend on saved calibration estimates, mouse settings, terrain, collisions and game state. Movement is capped at two seconds even if a requested distance would take longer. Fine mode caps movement at one estimated block and aiming at five estimated degrees. Off-center walking becomes a turn first. Aiming direction is reconciled with the model-reported target side. Unknown/blocked/hazardous walking routes or missing targets stop walking. These checks cannot correct all visual misperceptions.

### Model roles and calibration
The Session model handles fine control. App setup & updates > Travel and fine control has an optional Planner / travel model field; enter an installed local model name, or leave blank to use the Session model for both roles. The planner chooses subgoals, the travel role selects larger commands, and a command marked fine hands subsequent decisions to the Session model. Returning to travel hands them back. The first fine command is selected by whichever role was active. Separate models are optional and may add loading latency; unchanged stale-image checks still apply.

Calibration defaults: 180 mouse pixels per 90 degrees and 250 milliseconds per block. They are estimates, not measured on this installation. Saved controls and Test right 30 degrees / Test forward 4 blocks are in the same settings section. Tests require enabled controls, active Minecraft, a five-second countdown and clear dry ground; F8/focus loss cancels. Compare before/after. If a turn achieves half the requested angle, double the pixel value; if walking covers twice the requested distance, halve the millisecond value. These measurements should be made in consistent game conditions. Calibration does not edit Minecraft settings or files.

### Validation and limits
177 automated checks passed, including 1,116 command/phase/calibration combinations, all movement mappings, multi-segment displacement totals, two-second walking, malformed responses, model-role selection, settings migration, preview isolation, confidence/staleness checks, cancellation, focus loss, key release, updater behavior, and the existing 500-cycle simulated input test. Native interface renders were reviewed at three sizes, including the new settings area. The Windows shortcut COM integration remains explicitly skipped in the restricted environment.

Eight real local Ollama 4B text-description probes exercised travel, right turns, water refusal, mining, fine walking, fine aiming, hotbar and menu stopping. One raw reply chose downward aim despite reporting a target to the left; deterministic horizontal alignment now corrects that mismatch and has regression tests. These probes are NOT real visual/gameplay tests. No accessible Minecraft desktop control or saved game image was available in this session. Exact movement calibration and real-world objective completion require a game run. Do not equate automated checks with guaranteed autonomous play.

## Earlier releases
## Changes in 1.5.2
Compact dark workspace informed by [no-slop-design](https://github.com/agshinrajabov/no-slop-design). Layout containers separate Session from App setup & updates, with a persistent action row. Update checks show progress, log errors, time out after 20 seconds for the feed and 90 seconds for a download, and restore the retry button. Installed copies offer Repair desktop shortcut rather than another installation prompt. Errors show the underlying failure.

66 automated checks passed, including UI update-success/failure paths and containment at three window widths. Native render review used 900, 1080 and 1280 pixel widths. The live network probe in the restricted build session received a socket-access error, which the new UI displayed and logged. This does not establish a network fault in the normal desktop app. Shortcut COM integration remains skipped in the build session. Minecraft input compatibility remains unverified.

If the old updater appears silent, close BlockPilot, download the executable above, open it, and use App setup & updates > Install + desktop shortcut. Close the downloaded copy and use the existing desktop shortcut. Existing settings are retained. Future updates are in App setup & updates.

1.5.1 fixes title/subtitle labels covering the install button and update status. It removes the completion chime, which also played when no input was sent, and logs privilege diagnostics for live runs. The Minecraft camera issue remains unverified; this release does not claim to fix game input compatibility. Existing installations can use **Check for updates**, then **Install 1.5.1 & restart**.

Portable Windows controller for Minecraft with local Ollama. No game mods, game-file edits, paid AI API, or administrator access required.

## Install once and create a desktop shortcut

1. Close older copies. Download [BlockPilot.exe 1.8](https://raw.githubusercontent.com/AdamDoesCode2/BlockPilot/main/releases/1.8/BlockPilot.exe). No extraction is needed for the executable.
2. Open BlockPilot.exe and confirm the title says BlockPilot 1.8.
3. Open **App setup & updates**, then click **Install + desktop shortcut**. This copies the executable to `%LOCALAPPDATA%\BlockPilot` and creates a **BlockPilot** shortcut on your desktop.
4. Close the portable window and launch the desktop shortcut from now on.

If Windows does not allow the shortcut button to create the link: open `%LOCALAPPDATA%\BlockPilot` in File Explorer, right-click BlockPilot.exe, select **Show more options > Send to > Desktop (create shortcut)**. The app must first have been copied to that permanent folder. Alternatively, keep the extracted app in a permanent folder and create the shortcut there. Do not move that folder afterward.

## Automatic downloading is ON by default

The app checks at launch and every four hours while open and idle. **Check for updates** checks manually. Newer versions download into `.updates`, with strict size and SHA-256 verification. Click **Install VERSION & restart** when ready. Installation is blocked during an active controller session. Downloading does not automatically close the game or restart the controller.

Only BlockPilot.exe is replaced. Settings and diagnostic logs remain. The previous executable is retained as BlockPilot.previous.exe. Live control is always unchecked on startup. The automatic-download checkbox, goal, step count and image detail are saved beside the app in BlockPilot-settings.json.

Update source: https://github.com/AdamDoesCode2/BlockPilot

Feed: https://raw.githubusercontent.com/AdamDoesCode2/BlockPilot/main/updates/latest.json

The updater only accepts the exact HTTPS release path in this repository. It does not follow redirects or execute a downloaded update until you choose installation. SHA-256 detects damaged or mismatched downloads; this is not code signing. Trust rests on HTTPS and control of this GitHub repository. Future versions must actually be published; the updater does not write or generate new versions itself. Update checks contact GitHub; game screenshots still go only to local Ollama. No GitHub credentials are stored in the app.

## Minecraft setup

Open Ollama and use **Get recommended model** once for qwen3-vl:2b-instruct, then **Connect + test**. Open Minecraft, resume gameplay in a Creative test world, and click **Find Minecraft**. Use **Preview only** to inspect a proposed action without sending controls. Live control must be explicitly enabled and defaults to one step. Return to Minecraft during the five-second countdown.

**F8** stops. Live sessions also stop on focus loss, modifier keys, time limits, stale observations, invalid model responses or low reported confidence. Mouse input checks the selected window/process, foreground focus, client bounds and the window under the pointer. Windows SendInput remains a global input API guarded by these checks, not a private Minecraft API.

## Current input troubleshooting

The model and capture path worked in prior testing, but the user reported no visible turn from injected mouse movement. That problem is not yet confirmed resolved. No Windows permission change is currently established as necessary.

Use **Test hotbar 2 (no AI)** after manually selecting slot 1; then use **Test camera (no AI)**. These do not require Ollama. Compare BEFORE / AFTER and read BlockPilot-diagnostics.txt beside the installed app. A completed test means Windows accepted the events, not that Minecraft applied them. The hotbar test changes only the selected slot. The camera test sends a short, bounded sequence of relative movement. No screenshots are saved to disk by BlockPilot.

The controller is experimental: no trained combat reflexes, pathfinding, automated crafting or reliable hazard detection. Ordinary gameplay actions can change blocks even though game files are never edited directly.

## Build and verification

Source: BlockPilot.cs, Updates.cs, Motion.cs and Efficiency.cs. Build.cmd uses the Windows .NET Framework C# compiler. Run-Tests.cmd builds and runs the test suite. Version 1.5 passed 58 tests, including malformed update rejection, bounded downloads, checksum validation, atomic executable replacement, backup retention and settings/log preservation. Windows COM shortcut saving is unavailable in the build sandbox and that integration test is explicitly skipped; shortcut creation must be verified from the normal desktop. A complete restart into a future release has not yet been exercised on the user's installation.

## Publishing the next version

Increment Updater.CurrentVersion, build and test, then upload the executable under releases/VERSION/BlockPilot.exe. Publish updates/latest.json with `version`, `sha256` (lowercase SHA-256), `size` in bytes, and `url` set to the exact raw.githubusercontent.com/AdamDoesCode2/BlockPilot/main/releases/VERSION/BlockPilot.exe URL. Publish the manifest only once the executable is available, or commit them atomically. Keep older release paths intact. Never publish local settings, diagnostics, screenshots, API credentials or user files.


## Version 1.6: efficient planning
Enable Auto-plan from my objective, enter a broad objective, choose a step budget and Preview first. For execution, enable keyboard/mouse control and Run LIVE. The planner chooses one short goal initially and every four decision cycles, while the action model still receives a fresh screenshot for each action. A fresh capture after planning prevents planner latency from aging the action observation. Any stop ends the session; subgoal completion does not automatically bypass the stop. This is bounded experimental planning, not reliable autonomous survival or verified task completion.

Removed duplicate schema text from action prompts. History now keeps three compact action descriptions rather than five explanations. Planner output is capped at 96 tokens. Existing action output cap stays at 192 to avoid truncating required JSON. Selected model is preserved across connection and restart. Auto-plan defaults off. There is no measured speedup claim; planning adds a model request periodically. 69 automated tests passed; real-game planning remains unverified.

## Version 1.6.1
Planner replies now require a brief visible-evidence explanation, shown in the decision panel and activity log, including STOP. Clarified that approaching is not merely centering and selecting a hotbar slot does not use its item. Fixed observation timing after planning to include capture time and display the refreshed capture. The observed 1.6 failures were planner STOP responses, not failed input injection. The original reasons cannot be recovered. No claim of verified real-world planning success.

## Extremely important: zero-input regressions (1.6.4)
The observed planner/action disagreement repeatedly ended runs without input. Action requests now retain the original objective alongside the advisory subgoal. Regression coverage checks the objective is preserved and manual goals stay unchanged. Zero-input live completion is explicitly labeled IMPORTANT - NO INPUT SENT, and intermediate no-op decisions include their reason. Model correctness is not guaranteed; never bypass stop, stale-observation or input guards to force activity. Real-game objective completion remains unverified.

## 1.6.5: highest-priority zero-input investigation
All three observed 1.6.4 runs were PREVIEW; no live execution was requested. One was canceled with F8; another proposed a 10px turn; another returned zero look. Preview is now explicitly labeled NO INPUT. The enable-controls checkbox stays beside the action bar and Run remains disabled until enabled. Session logs include mode, model, planning mode and budget. Execution gates reject zero look/zero-duration input actions. Preview reports these as invalid model actions. This does not establish that visual reasoning or tree chopping is reliable. Tests use simulated model responses and do not prove in-game completion.

## 1.6.6: explicit controls and longer holds
Move/wait supports up to 1000ms; attack supports up to 2000ms. Item use and jump remain bounded to 300ms. Schema and action-specific validation agree. The executor retains its 10ms cancellation/focus/emergency checks and release-on-exit behavior. Model prompts define attack as left-button block breaking and use as right-button item use, with explicit chopping guidance. Input duration is not a guarantee of block completion. Normal key/mouse actions may alter the world, but no Minecraft code or files are edited. Real-game success remains unverified; no claims of guaranteed autonomous chopping.

## 1.6.7: extended autonomous sessions
Default budget 500 decisions, adjustable 1-10000; existing settings migrate once to 500 and subsequent choices persist. Live session cap is one hour (including inference and input), replacing two minutes; Preview remains one decision. Scheduled planner refresh is every 12 cycles, replacing four; no-progress can trigger earlier replanning. Each action still uses a fresh capture. Explicit model stops, low confidence, stale observations, no-progress pauses, F8 and focus guards remain. Limits ending a session do not establish objective completion. No unattended one-hour in-game validation has been performed.

## 1.6.8: action-specific schema and bounded recovery
The 1.6.7 installed log showed an out-of-limits reply then move with direction none. New schema has eight action variants: move direction excludes none; each action has its own duration limit. Invalid replies are rejected and Live may retry twice with a fresh capture and validation feedback. Preview reports invalid replies without retrying. No direction is guessed and stale/focus guards remain.

Validation: 105 checks passed, including 500 simulated model-to-input cycles (450 valid dispatches with releases, 50 rejected malformed moves without input). A separate real Ollama 4B text-only schema probe returned six structurally valid outputs: forward, left, attack, hotbar and stop matched requests; use incorrectly returned move right. This demonstrates output-format compatibility but also a semantic model limitation. It is NOT a real Minecraft or visual-perception test. No desktop-control tool was available and the session process view did not expose Minecraft. Live autonomous task completion remains unverified.

Highest-priority next validation: real captured-game observations, aiming/movement calibration, sustained-mining completion checks, and repeatable short-task success rates. Do not equate passing synthetic tests with a working autonomous player.

## 1.6.9: highest-priority navigation repair
The confirmed failure was ten consecutive one-second forward moves followed by a report of being underwater; the user confirmed walking into water. Keyboard mappings are covered by tests. Without the original images we cannot establish whether the initial target/path perception was correct.

Auto-plan move replies now require target position, path condition and distance. The harness converts off-center target moves to a small turn, limits near-target movement to 250ms, and rejects walking when the model reports a missing target, unknown distance, blocked/unknown path or hazard. Clear distant movement remains up to one second. Three consecutive dispatched moves trigger a route/progress review. These checks depend on the model's visual assessment; they cannot guarantee water detection or successful navigation. Manual mode retains its existing action format.

Decision diagnostics include effective action and navigation evidence. The Session tab has Save game view for debugging (scroll the observation pane if needed). It saves the currently displayed preview beside the executable as BlockPilot-last-view.png only when clicked; it does not take a new capture or upload the image.

Verification: 126 automated checks passed, including all four movement mappings/releases, 48 navigation evidence combinations, malformed reply recovery, simulated 500-cycle execution, update UI behavior and layout checks at three window widths. Six real local Ollama 4B text-description probes produced correct harness outcomes for left/right targets, water, near/far targets and a missing target. These were text-only descriptions, not visual/gameplay validation. Native UI renders were reviewed. Windows shortcut COM integration is explicitly skipped in the restricted test environment. No desktop-control tool or accessible Minecraft window was available for a live game test; autonomous objective completion remains unverified.

To validate: update and restart; enable Auto-plan; use a short objective such as approaching a visible tree on dry ground; Preview, then enable controls and Run. F8 stops. If the scene is misread, stop and use Save game view for debugging so the exact displayed image can be compared with the diagnostic reason.