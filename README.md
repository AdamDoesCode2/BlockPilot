# BlockPilot 1.5.1

1.5.1 fixes title/subtitle labels covering the install button and update status. It removes the completion chime, which also played when no input was sent, and logs privilege diagnostics for live runs. The Minecraft camera issue remains unverified; this release does not claim to fix game input compatibility. Existing installations can use **Check for updates**, then **Install 1.5.1 & restart**.

Portable Windows controller for Minecraft with local Ollama. No game mods, game-file edits, paid AI API, or administrator access required.

## Install once and create a desktop shortcut

1. Download and extract the latest BlockPilot.zip. Close older copies.
2. Open BlockPilot.exe and confirm the title says BlockPilot 1.5.1.
3. Click **Install + desktop shortcut**. This copies the executable to `%LOCALAPPDATA%\BlockPilot` and creates a **BlockPilot** shortcut on your desktop.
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

Source: BlockPilot.cs and Updates.cs. Build.cmd uses the Windows .NET Framework C# compiler. Run-Tests.cmd builds and runs the test suite. Version 1.5 passed 58 tests, including malformed update rejection, bounded downloads, checksum validation, atomic executable replacement, backup retention and settings/log preservation. Windows COM shortcut saving is unavailable in the build sandbox and that integration test is explicitly skipped; shortcut creation must be verified from the normal desktop. A complete restart into a future release has not yet been exercised on the user's installation.

## Publishing the next version

Increment Updater.CurrentVersion, build and test, then upload the executable under releases/VERSION/BlockPilot.exe. Publish updates/latest.json with `version`, `sha256` (lowercase SHA-256), `size` in bytes, and `url` set to the exact raw.githubusercontent.com/AdamDoesCode2/BlockPilot/main/releases/VERSION/BlockPilot.exe URL. Publish the manifest only once the executable is available, or commit them atomically. Keep older release paths intact. Never publish local settings, diagnostics, screenshots, API credentials or user files.
