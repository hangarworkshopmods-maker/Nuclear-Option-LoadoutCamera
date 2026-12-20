Loadout Camera 1.3.1 for Nuclear Option
======================================

Inspect weapons, pylons and landing gear from any angle in the loadout menu.

Requirements
------------
Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6.
Requires BepInEx 5. UI Plus and aircraft mods are optional.

Installation
------------
1. Close Nuclear Option.
2. If updating, replace your existing LoadoutCamera.dll in its current
   location with the one from the ZIP. Keep only one copy under plugins.
   For a new installation, merge the included BepInEx folder into the game
   folder next to NuclearOption.exe. The DLL will be installed at
   BepInEx\plugins\LoadoutCamera\LoadoutCamera.dll
3. Start the game and open the aircraft loadout menu.
4. To check the version, look for Loading [Loadout Camera 1.3.1] in
   BepInEx\LogOutput.log.

Lift aircraft
-------------
Turn on Lift aircraft above Value and Payload. Hold the right mouse button
over the preview and drag up to move underneath the aircraft. You can look
straight up at the belly or straight down at the wings. Only the visual
preview rises. The aircraft's physics stay on the ground.
Mounted radars, navigation lights and landing lights follow the preview.
Turn the switch off to lower the preview. Switching aircraft resets lift
and zoom.

Controls
--------
Hold the right mouse button over the preview, away from menus and sliders.
Drag left or right to orbit, down to move higher and up to move lower.
Release to hold your angle. Scroll up to zoom in or down to zoom out.
Left click still selects weapons. Map and flight cameras are unchanged.

Removal
-------
Close the game and remove LoadoutCamera.dll from BepInEx\plugins or its
LoadoutCamera subfolder.

AI assistance disclosure
------------------------
OpenAI Codex generated the C# plugin code, including the lift switch, visual
preview and camera controls, and helped write the documentation.
