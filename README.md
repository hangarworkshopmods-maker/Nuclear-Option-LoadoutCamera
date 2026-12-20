# Loadout Camera

**Nuclear Option · Version 1.3.1 · BepInEx 5**

Take control of the camera in the aircraft loadout menu. The preview stays still until you move it. Orbit around the aircraft, zoom in on a pylon or look straight up at the belly while you compare loadouts.

[**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.3.1/LoadoutCamera.dll) · [ZIP with folders and README](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.3.1/Nuclear-Option-LoadoutCamera-1.3.1.zip) · [Release notes](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/tag/v1.3.1)

## Hotfix 1.3.1

- The C-75 Mercator's AESA radar and the EW-25 Medusa's radome now rise with the aircraft, even when you change the loadout while the preview is raised.
- Navigation lights and landing lights now follow the raised preview, including the Q-4D Hammerhead's wingtip lights. Lowering the aircraft returns the lights to their original positions.

## Lift aircraft

Turn on **Lift aircraft** above **Value** and **Payload**. Hold the right mouse button over the preview and drag **up** to move underneath the aircraft. Scroll in to inspect the landing gear, centerline stores or weapons under the wings.

- The raised view gives you a full 360° orbit and a tilt range from −90° to +90°.
- Only the visual preview moves. The aircraft's physics stay on the ground, and the camera follows the raised model as you change weapons.
- Turn the switch off to lower the preview. If you're looking up from below, the camera returns to level as the aircraft descends.
- If you use UI Plus with compatible pylon markers, they follow the raised preview. UI Plus is optional.

## Controls

| Action | Mouse input |
| --- | --- |
| Raise or lower the preview | Click **Lift aircraft** in the loadout menu |
| Orbit around the aircraft | Hold the right button and drag left or right |
| Move the camera higher | Hold the right button and drag down |
| Move the camera lower | Hold the right button and drag up |
| Orbit and tilt together | Hold the right button and drag diagonally |
| Zoom in or out | Scroll up or down over the preview |
| Hold the current view | Release the right button |

With lift off, the camera moves from level to 80° above the aircraft. With lift on, it can look straight down or straight up. Start a drag or scroll over the preview, away from buttons, sliders and scrolling lists. Left click stays available for weapon selection.

Switching aircraft resets the lift and zoom. Map and flight cameras keep their usual controls.

## Installation

Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6. This plugin works on its own.

1. Close Nuclear Option. In Steam, right-click the game and choose **Manage → Browse local files** to open the folder containing `NuclearOption.exe`.
2. If you already have BepInEx 5, skip this step. Otherwise install the Windows x64 build of [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in the game folder, launch the game once and close it.
3. Choose **one** download below.

| Download | Where to put it |
| --- | --- |
| [**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.3.1/LoadoutCamera.dll) | Drop the file directly into `BepInEx\plugins`. |
| [ZIP with folders and README](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.3.1/Nuclear-Option-LoadoutCamera-1.3.1.zip) | Extract the included `BepInEx` folder next to `NuclearOption.exe` and merge the folders. |

**Updating?** Replace the existing `LoadoutCamera.dll` wherever you installed it. Keep only one copy under `plugins`, including subfolders.

**Restart required.** BepInEx loads this plugin when the game starts. If you copied the DLL while Nuclear Option was running, fully exit the game and launch it again. Check `BepInEx\LogOutput.log` for `Loading [Loadout Camera 1.3.1]` to confirm that the plugin loaded.

### Uninstall

Close the game and remove `LoadoutCamera.dll` from `BepInEx\plugins` or its `LoadoutCamera` subfolder.

## Quick check

Open the loadout screen, wait a few seconds and check that the preview holds still. Drag diagonally with the right mouse button, release, then scroll up and down. Turn on **Lift aircraft** and drag up until you can see the underside. Change a weapon, then switch aircraft to check that lift and zoom reset.

If the wheel scrolls a list, move the pointer over the aircraft preview. If the preview still rotates automatically, check the log for **Loadout Camera** and test with other loadout camera plugins disabled.

Offline tests on Nuclear Option 0.35 covered the stock A-19 Brawler and the F15-EX mod. Both aircraft remained intact through ten rapid lift toggles each. Tests also covered views from underneath, zooming and pylon marker alignment with UI Plus.

## Build from source

Use a Windows PC with PowerShell 7, the 64-bit .NET Framework C# compiler, a local Nuclear Option installation and BepInEx 5. The script references the installed game and BepInEx assemblies directly. It packages only the plugin DLL and the player instructions.

1. Download the source at tag `v1.3.1` or clone this repository. Open PowerShell 7 in the folder containing `build.ps1`.
2. Run the following command, replacing the example path with the folder containing your `NuclearOption.exe`.

```powershell
.\build.ps1 -GamePath 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option'
```

3. Find the compiled DLL at `build\LoadoutCamera.dll` and the installable ZIP at `build\Nuclear-Option-LoadoutCamera-1.3.1.zip`. The script checks the ZIP contents and compares the packaged DLL with the compiled one. To install your build, follow the installation steps above.

The source is in [src/LoadoutCamera.cs](src/LoadoutCamera.cs). The [build script](build.ps1) reads the [player instructions](package/README.txt) from this repository. A missing assembly error usually means the game path or BepInEx installation needs checking.

## Reporting problems

Include the mod version, game version, steps to reproduce the issue and the relevant BepInEx log lines in an issue. Remove personal information from logs before posting.

## AI assistance disclosure

OpenAI Codex generated the C# plugin code, including the lift switch, visual preview, mouse controls and Harmony patches, and helped prepare the build script and documentation.
