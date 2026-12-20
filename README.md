# Loadout Camera

**Nuclear Option · Version 1.4.0 · BepInEx 5**

Take control of the camera in the aircraft loadout menu. The preview stays still until you move it. Orbit around the aircraft, zoom in on a pylon or look straight up at the belly while you compare loadouts.

[**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.4.0/LoadoutCamera.dll) · [Release notes](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/tag/v1.4.0)

## New in 1.4.0 · Animated Flight Mode

See your loadout in flight configuration before you spawn. In the loadout menu, turn on **Lift Aircraft** above **Value** and **Payload**. The **Flight Mode** switch appears directly above it.

1. Turn on **Flight Mode** to close the canopy, retract the flaps and fold the landing gear. The wheels move into the bays before the doors close.
2. Turn it off to watch the doors open and the gear extend. You can reverse the animation at any point, even halfway through a cycle.
3. Switch off **Lift Aircraft** to return to the parked view. Flight Mode resets automatically.

Try the Q-4D Hammerhead or A-19 Brawler from below. The preview uses each gear leg's hinge, travel, folding speed and support linkage targets. The A-19 also shows the canopy closing. Equipment varies by aircraft. Mods that replace the game's moving parts with custom meshes or scripts may animate differently.

Flight Mode affects only the raised preview. Spawning, aircraft physics and in-flight controls are unchanged.

## Inspect your loadout

With **Lift Aircraft** on, hold the right mouse button over the preview and drag **up** to move underneath the aircraft. Scroll in to inspect the landing gear, centerline stores or weapons under the wings. The camera stays centered on the model as you change weapons.

**UI Plus is optional.** When compatible pylon markers are enabled, they follow the raised preview. **Snap to Pylon** and **Show pylon labels** belong to UI Plus. The standalone camera download adds only **Lift Aircraft** and **Flight Mode**.

## Controls

| Action | Mouse input |
| --- | --- |
| Raise or lower the preview | Click **Lift Aircraft** |
| Toggle flight configuration | Click **Flight Mode** while raised |
| Orbit around the aircraft | Hold the right button and drag left or right |
| Move the camera higher | Hold the right button and drag down |
| Move the camera lower | Hold the right button and drag up |
| Orbit and tilt together | Hold the right button and drag diagonally |
| Zoom in or out | Scroll up or down over the preview |
| Hold the current view | Release the right button |

With lift off, the camera moves from level to 80° above the aircraft. With lift on, it can look straight down or straight up. Start a drag or scroll over the preview, away from buttons, sliders and scrolling lists. Left click stays available for weapon selection.

Switching aircraft resets lift, Flight Mode and zoom. Map and flight cameras keep their usual controls.

## Installation

Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6. This plugin works on its own.

1. Close Nuclear Option. In Steam, right-click the game and choose **Manage → Browse local files** to open the folder containing `NuclearOption.exe`.
2. If you already have BepInEx 5, skip this step. Otherwise install the Windows x64 build of [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in the game folder, launch the game once and close it.
3. [Download LoadoutCamera.dll](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.4.0/LoadoutCamera.dll) and place it in `BepInEx\plugins`.

**Updating?** Replace the existing `LoadoutCamera.dll` wherever you installed it. Keep only one copy under `plugins`, including subfolders.

**Restart required.** BepInEx loads this plugin when the game starts. If you copied the DLL while Nuclear Option was running, fully exit the game and launch it again. Check `BepInEx\LogOutput.log` for `Loading [Loadout Camera 1.4.0]` to confirm that the plugin loaded.

### Uninstall

Close the game and remove `LoadoutCamera.dll` from `BepInEx\plugins` or its `LoadoutCamera` subfolder.

## Quick check

Open the loadout screen, wait a few seconds and check that the preview holds still. Drag diagonally with the right mouse button, release, then scroll up and down. Turn on **Lift Aircraft** and drag up until you can see the underside. Toggle **Flight Mode** twice during retraction to check that the gear reverses smoothly. Change a weapon, then switch aircraft to check that the preview resets.

If the wheel scrolls a list, move the pointer over the aircraft preview. If the preview still rotates automatically, check the log for **Loadout Camera** and test with other loadout camera plugins disabled.

## Build from source

Use a Windows PC with PowerShell 7, the 64-bit .NET Framework C# compiler, a local Nuclear Option installation and BepInEx 5. The script references the installed game and BepInEx assemblies directly. It builds a single DLL.

1. Download the source at tag `v1.4.0` or clone this repository. Open PowerShell 7 in the folder containing `build.ps1`.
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
