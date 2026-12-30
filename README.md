# CI-22B Cricket

A separate single-player aircraft for Nuclear Option with straight wings, a revised tail and four custom finishes.

**[Download the latest CI-22B Cricket ZIP](https://github.com/redlinejp/CI-22B/releases/latest/download/CI-22B.zip)** · [All releases](https://github.com/redlinejp/CI-22B/releases) · [Build from source](BUILD.md) · by redline_jp

## Version 1.4.1

The aircraft can register again after the game rebuilds its catalog. It keeps the CI-22B filename, identifier, handling and finishes from 1.4.0.

**Upgrading** — If upgrading from before 1.4.0, remove the earlier variant DLL before installing. Its filename changed, so copying the new file alone leaves both versions active. Back up saves and custom missions first. Older loadouts may need the aircraft reselected. Saves or missions tied to its previous identifier may require the previous version.

## Screenshots

In-game screenshots of the CI-22B Cricket 1.4.0 in Temperate Camo. [Jump to installation](#installation).

**Straight wings**

The front quarter view shows the full span and the spacing between the wing pylons.

[![The camouflaged CI-22B flying over the coast with four wing stores](screenshots/cricket-coast.png)](screenshots/cricket-coast.png)

**Revised tail**

From behind, you can see how the raised tailplane bridges the two booms above the propeller.

[![Rear view of the pusher propeller between the twin tail booms](screenshots/cricket-tail.png)](screenshots/cricket-tail.png)

## Installation

Built for single player on Windows with Nuclear Option 0.35.4 and BepInEx 5.4.23.6. Close the game and back up your current mod and active pack outside the game folder. Extract the downloaded ZIP in Downloads. Choose one installation method.

### Nuclear Option Mod Manager (NOMM 5.6.0)

1. Disable and remove the previous version of this mod in NOMM. Keep your backup.
2. In **Library → Add from File**, select the extracted **NOMM/CI-22B.dll**. Keep the ZIP in case NOMM moves the file.
3. Enable the new entry in your active pack. If already enabled, toggle it off and on to refresh the pack. Launch Nuclear Option.

### Manual BepInEx installation

1. In Steam, right-click **Nuclear Option → Manage → Browse local files**. Make sure BepInEx 5 is installed and has run once.
2. Remove the previous version of this mod. Copy **CI-22B.dll** from the extracted NOMM folder directly into **Nuclear Option/BepInEx/plugins/**. Keep only one copy. Leave the ZIP and README outside the game.

## Flying the CI-22B

Open **Free Flight on Heartland** and choose a base that offers the CI-22. Select **CI-22B Cricket** in the aircraft list. The stock CI-22 keeps its own entry. Mission restrictions and supply still apply.

Choose Matte Gray or Temperate Camo for BDF, or Desert Camo or Matte Black for PALA. The first paint load can take a moment. The aircraft requires BC7 support and 4096-pixel textures.

[GP-06 Crossfire](https://github.com/redlinejp/GP-06-Crossfire/releases/latest) is optional. Use version 0.4.6 or later with this release.

## Uninstall

Close the game. Disable the entry in NOMM or remove **CI-22B.dll** from the plugins folder for a manual install. Restore your backup if you need the previous version.

## Source and compatibility

[Plugin source](src/) · [Build instructions](BUILD.md)

This mod can be installed on its own. The five standalone plugins passed offline loader checks individually and together on Nuclear Option 0.35.4. Combined gameplay, multiplayer and Steam Deck operation remain unverified for this set.

Other Nuclear Option mods — [GP-06-Crossfire](https://github.com/redlinejp/GP-06-Crossfire) · [Flightview](https://github.com/redlinejp/Flightview) · [AceTargeting](https://github.com/redlinejp/AceTargeting) · [TracerCam](https://github.com/redlinejp/TracerCam)
