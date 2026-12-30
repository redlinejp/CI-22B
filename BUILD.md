# Building CI-22B Cricket 1.4.1

Use a Windows x64 installation of Nuclear Option 0.35.4 with BepInEx 5.4.23.6 for Mono. The build uses Windows PowerShell 5.1 or PowerShell 7 and the 64-bit .NET Framework C# compiler. No other mod is required.

1. Download the source or clone the repository. Extract it outside the game folder.
2. Open PowerShell in the checkout. In Steam, browse Nuclear Option's local files and copy the game folder path.
3. Run these commands and paste the folder containing `NuclearOption.exe` when prompted.

```powershell
$game = Read-Host 'Nuclear Option folder'
.\Build.ps1 -GameDir $game
```

The script reads managed libraries from `NuclearOption_Data\Managed` and `BepInEx\core`. It writes [the plugin](#using-the-build) to `bin\CI-22B.dll`. No game libraries are distributed here. The build runs locally and leaves the installed game unchanged.

## Using the build

With the game closed, follow the [installation instructions](README.md) using the new DLL in place of the one in the release. Keep only one active copy. Restore the release DLL to undo local changes.

## Source guide

[CI-22B.cs](src/CI-22B.cs) registers the aircraft. [Airframe](src/Airframe.cs) and [Aerodynamics](src/Aerodynamics.cs) describe the variant. [Surfaces](src/Surfaces.cs) and [Coating](src/Coating.cs) read the mod's geometry and finish data under [resources](resources/).

The six additional C# files in [tools/SurfaceBake](tools/SurfaceBake/) are the offline paint generator. It takes a neutral shell and an output directory. The finished geometry and texture data required to compile the plugin are included. Regenerating artwork from an authoring scene is separate from building the mod.

[AircraftRegistration](src/AircraftRegistration.cs) owns the catalog entry and network index. It verifies the template and checks ownership before replacing or removing entries.
