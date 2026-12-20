# Loadout Camera

**Nuclear Option · Version 1.5.1 · BepInEx 5**

Stop the automatic rotation in the loadout menu. Inspect the aircraft from any angle and keep the same view while you swap weapons.

[**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.5.1/LoadoutCamera.dll) · [Release notes](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/tag/v1.5.1) · [Installation](#installation) · [Build from source](#build-from-source)

## 1.5.1 hotfix · Flight Mode

On some custom aircraft, the small links on both main landing gear legs stayed suspended below the aircraft after retraction. They now follow the wheels as the gear retracts or extends, even when you reverse the animation midway. Updating Loadout Camera is enough.

## Open Weapon Bays

Select the **KR-67 Ifrit** and click **Open Weapon Bays** below **Lift Aircraft**. The side doors open faster than the belly doors. Click again at any point to reverse the motion. Change a weapon while the doors are open to see where it sits.

| Ifrit with bays closed | Ifrit with bays open |
| --- | --- |
| ![Underside of the Ifrit with the weapon bays closed](docs/Ifrit-closed.png) | ![Underside of the Ifrit showing the weapons inside the open center and side bays](docs/Ifrit-open.png) |

The switch works on the ground, while lifted and in Flight Mode. It appears on aircraft with weapon bay doors connected to their hardpoints. Cargo ramps are excluded. Custom aircraft that use their own door systems may behave differently.

## Controls

| Action | How to use it |
| --- | --- |
| Orbit | Hold the right mouse button over the preview and drag left or right. |
| Tilt | Drag down to move higher, or up to move lower. Drag diagonally to tilt and orbit together. |
| Hold the view | Release the right mouse button. |
| Zoom | Scroll up to zoom in or down to zoom out. Keep the pointer away from lists and sliders. |
| Inspect the underside | Turn on **Lift Aircraft** above **Value** and **Payload**, then right-drag up. |
| Preview a flight configuration | Click **Flight Mode** while raised. |
| Open or close internal bays | Click **Open Weapon Bays** on equipped aircraft. |
| Select weapons | Use the left mouse button as usual. |

### Lift Aircraft

The parked view ranges from level to 80° above the aircraft. Lift the preview to look straight up at the belly or straight down at the wings. Mounted equipment and lights follow the preview. The camera stays centered on the aircraft.

### Flight Mode

With **Lift Aircraft** on, click **Flight Mode** above it. Watch the canopy close, flaps retract and gear fold away. The gear doors close after the wheels fold and open before the wheels extend. Click again to reverse the animation. Equipment and movement vary by aircraft.

Lowering the preview turns off Flight Mode. Switching aircraft resets lift, Flight Mode, weapon bays and zoom. These changes apply only to the preview. Aircraft physics, spawning and the map and flight cameras are unchanged.

**UI Plus is optional.** It supplies **Snap to Pylon** and **Show pylon labels**. With both mods installed, **Open Weapon Bays** sits between **Lift Aircraft** and **Snap to Pylon**.

## Installation

Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6. This plugin works on its own.

1. Close Nuclear Option. In Steam, right-click the game and choose **Manage → Browse local files** to open the folder containing `NuclearOption.exe`.
2. If you already have BepInEx 5, skip this step. Otherwise install the Windows x64 build of [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in the game folder, launch the game once and close it.
3. [Download LoadoutCamera.dll](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.5.1/LoadoutCamera.dll) and place it in `BepInEx\plugins`.

**Updating?** Replace the existing `LoadoutCamera.dll` wherever you installed it. Keep only one copy under `plugins`, including subfolders.

**Restart required.** BepInEx loads this plugin when the game starts. If you copied the DLL while Nuclear Option was running, fully exit the game and launch it again. Check `BepInEx\LogOutput.log` for `Loading [Loadout Camera 1.5.1]` to confirm that the plugin loaded.

### Uninstall

Close the game and remove `LoadoutCamera.dll` from `BepInEx\plugins` or its `LoadoutCamera` subfolder.

## Quick check

Open the loadout screen, wait a few seconds and check that the preview holds still. Drag diagonally with the right mouse button, release, then scroll up and down. Turn on **Lift Aircraft** and drag up until you can see the underside. Toggle **Flight Mode** twice during retraction to check that the gear reverses smoothly. On the Ifrit, open the weapon bays, change a weapon and check that the doors stay open. Switch to the A-19 and check that the bay switch disappears.

If the wheel scrolls a list, move the pointer over the aircraft preview. If the preview still rotates automatically, check the log for **Loadout Camera** and test with other loadout camera plugins disabled.

## Build from source

Use a Windows PC with PowerShell 7, the 64-bit .NET Framework C# compiler, a local Nuclear Option installation and BepInEx 5. The script references the installed game and BepInEx assemblies directly. It builds a single DLL.

1. Download the source for your version or clone this repository. Open PowerShell 7 in the folder containing `build.ps1`.
2. Run the following command, replacing the example path with the folder containing your `NuclearOption.exe`.

```powershell
.\build.ps1 -GamePath 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option'
```

3. Copy `build\LoadoutCamera.dll` into `BepInEx\plugins` or replace your existing copy, then restart the game.

The [build script](build.ps1) compiles [src/LoadoutCamera.cs](src/LoadoutCamera.cs). If the compiler reports a missing assembly, check your game path and BepInEx installation.

## Reporting problems

Include the mod version, game version, steps to reproduce the issue and the relevant BepInEx log lines in an issue. Remove personal information from logs before posting.

## AI assistance disclosure

OpenAI Codex generated the C# plugin code, including the camera controls, preview animations, switches and Harmony patches, and helped prepare the build script and documentation. The plugin uses the aircraft models already installed in your game.
