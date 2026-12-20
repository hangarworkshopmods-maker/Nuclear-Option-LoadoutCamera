Loadout Camera 1.5.0 for Nuclear Option
======================================

Inspect weapons, pylons and landing gear from any angle in the loadout menu.

Requirements
------------
Tested on Windows with Nuclear Option 0.35 and BepInEx 5.4.23.6.
Requires BepInEx 5. UI Plus and aircraft mods are optional.

Installation
------------
1. Close Nuclear Option.
2. Place LoadoutCamera.dll in BepInEx\plugins. If updating, replace the
   existing DLL in its current location. Keep only one copy under plugins.
3. Start the game and open the aircraft loadout menu.
4. To check the version, look for Loading [Loadout Camera 1.5.0] in
   BepInEx\LogOutput.log.

Lift Aircraft
-------------
Turn on Lift Aircraft above Value and Payload. Hold the right mouse button
over the preview and drag up to move underneath the aircraft. You can look
straight up at the belly or straight down at the wings. Only the visual
preview rises. The aircraft's physics stay on the ground.
Mounted radars, navigation lights and landing lights follow the preview.
Turn the switch off to lower the preview. Switching aircraft resets lift,
Flight Mode, weapon bays and zoom.

Flight Mode
-----------
While lifted, click Flight Mode to close the canopy, retract the flaps
and fold the landing gear. Click again to reverse the animation. The
gear doors open before the wheels extend. Lowering the aircraft turns
Flight Mode off automatically. Custom aircraft animations may vary.
Snap to Pylon and Show pylon labels are separate UI Plus features.

Open Weapon Bays
----------------
Select the KR-67 Ifrit and click Open Weapon Bays below Lift Aircraft.
Click again to close the doors or reverse them mid-travel. The bays stay
open as you switch weapons. This works on the ground, while lifted and
in Flight Mode. The switch is hidden on aircraft without supported bays.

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
OpenAI Codex generated the C# plugin code, including the Flight Mode
animation, visual preview and camera controls, and helped write the
documentation.
