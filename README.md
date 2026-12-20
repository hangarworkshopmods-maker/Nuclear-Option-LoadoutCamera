# Loadout Camera

**Nuclear Option · Version 1.2.1 · BepInEx 5**

Stop the automatic rotation in the aircraft loadout menu. Drag the view to the underside of a wing, zoom in on the pylons and let go. The aircraft stays centered and the camera holds its angle while you compare weapons or change a loadout.

[**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.2.1/LoadoutCamera.dll) · [ZIP with folders and README](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.2.1/Nuclear-Option-LoadoutCamera-1.2.1.zip) · [All releases](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases)

## Controls

| Action | Mouse input over the aircraft preview |
| --- | --- |
| Orbit around the aircraft | Hold the right button and drag left or right |
| Look down from above | Hold the right button and drag down, up to 80° above level |
| Return to a level view | Hold the right button and drag up |
| Orbit and tilt together | Hold the right button and drag diagonally |
| Zoom in or out | Scroll up or down without holding a button |
| Hold the current view | Release the right button |

Start a drag or scroll over the preview, away from buttons, sliders and scrolling lists. Left click stays available for weapon selection. Switching aircraft resets the zoom for the new model.

The plugin only handles the active aircraft preview. The map, flight cameras and the game's fixed views keep their usual controls.

### What's new in 1.2.1

The closest camera position is about 7% closer than in 1.2.0. The mouse wheel sensitivity stays the same.

## Installation

Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6. This plugin works on its own.

1. Close Nuclear Option. In Steam, right-click the game and choose **Manage → Browse local files** to open the folder containing `NuclearOption.exe`.
2. If you already have BepInEx 5, skip this step. Otherwise install the Windows x64 build of [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) in the game folder, launch the game once and close it.
3. Choose **one** download below.

| Download | Where to put it |
| --- | --- |
| [**Download LoadoutCamera.dll**](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.2.1/LoadoutCamera.dll) | Drop the file directly into `BepInEx\plugins`. |
| [ZIP with folders and README](https://github.com/hangarworkshopmods-maker/Nuclear-Option-LoadoutCamera/releases/download/v1.2.1/Nuclear-Option-LoadoutCamera-1.2.1.zip) | Extract the included `BepInEx` folder next to `NuclearOption.exe` and merge the folders. |

**Updating?** Replace the existing `LoadoutCamera.dll` wherever you installed it. Keep only one copy under `plugins`, including subfolders.

**Restart required.** BepInEx loads this plugin when the game starts. If you copied the DLL while Nuclear Option was running, fully exit the game and launch it again. Check `BepInEx\LogOutput.log` for `Loading [Loadout Camera 1.2.1]` to confirm that the plugin loaded.

### Uninstall

Close the game and remove `LoadoutCamera.dll` from `BepInEx\plugins` or its `LoadoutCamera` subfolder.

## Quick check

Open the loadout screen, wait a few seconds and check that the preview holds still. Drag diagonally with the right mouse button, release, then scroll up and down. Switch aircraft to check the zoom reset.

If the wheel scrolls a list, move the pointer over the aircraft preview. If the preview still rotates automatically, check the log for **Loadout Camera** and test with other loadout camera plugins disabled.

Offline tests covered the F15-EX mod and a stock aircraft, including centering, tilt, zoom limits, zoom reset, control handling and the map camera.

## Build from source

Use a Windows PC with PowerShell 7, the 64-bit .NET Framework C# compiler, a local Nuclear Option installation and BepInEx 5. The script references the installed game and BepInEx assemblies directly. It packages only the plugin DLL and the player instructions.

1. Download the source at tag `v1.2.1` or clone this repository. Open PowerShell 7 in the folder containing `build.ps1`.
2. Run the following command, replacing the example path with the folder containing your `NuclearOption.exe`.

```powershell
.\build.ps1 -GamePath 'C:\Program Files (x86)\Steam\steamapps\common\Nuclear Option'
```

3. Find the compiled DLL at `build\LoadoutCamera.dll` and the installable ZIP at `build\Nuclear-Option-LoadoutCamera-1.2.1.zip`. The script checks the ZIP contents and compares the packaged DLL with the compiled one. To install your build, follow the installation steps above.

The source is in [src/LoadoutCamera.cs](src/LoadoutCamera.cs). The [build script](build.ps1) reads the [player instructions](package/README.txt) from this repository. A missing assembly error usually means the game path or BepInEx installation needs checking.

## Reporting problems

Include the mod version, game version, steps to reproduce the issue and the relevant BepInEx log lines in an issue. Remove personal information from logs before posting.

## AI assistance disclosure

OpenAI Codex generated the C# plugin code, including the mouse controls, preview centering and Harmony patches, and helped prepare the build script and documentation.
