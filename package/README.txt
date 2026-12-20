Loadout Camera 1.2.1 for Nuclear Option
======================================

Stop automatic rotation in the aircraft loadout preview and inspect your
loadout from an angle you choose.

Requirements
------------
BepInEx 5 must already be installed. Tested on Nuclear Option 0.35 with
BepInEx 5.4.23.6. No aircraft mods are required.

Installation
------------
1. Close Nuclear Option.
2. Copy the BepInEx folder from the archive into the game folder next to
   NuclearOption.exe. Merge the folders and replace the old DLL if updating.
3. Make sure the plugin is installed exactly once at
   BepInEx\plugins\LoadoutCamera\LoadoutCamera.dll
4. Start the game and open the aircraft loadout menu.

Controls
--------
Hold the right mouse button over the preview, away from buttons and scroll
lists. Drag horizontally to orbit. Drag down to move above the aircraft
(up to 80 degrees) and up to return to a level view. Drag diagonally to
do both. The aircraft stays centered throughout.
Scroll up over the preview to zoom in and down to zoom out. The wheel
works without a mouse button. Switching aircraft resets the zoom.
Release to hold your angle. Use left click for the usual loadout selections.
The game's fixed views, flight cameras and map controls stay unchanged.

Removal
-------
Close the game and remove only BepInEx\plugins\LoadoutCamera.

AI assistance disclosure
------------------------
OpenAI Codex generated the C# plugin code, including the mouse controls and
Harmony patches, and helped write this README.
