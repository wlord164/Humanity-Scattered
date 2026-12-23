# State and Fleet • UI development notes

The 0.2 fleet interface targets the 0.3.2 client, Steam build 27602014. Keep the installed private game and the installer sources separate. The same Build.ps1 assembles all mod components. No generated game prefabs or runtime assemblies belong in this tree.

## Construction

1. Build.ps1 compiles Setup with Interface.cs and builds Artwork.cs using the Windows framework compiler. The graphics tool creates the navigation symbols, a ship diagram and a route plate directly in the package staging tree. The source art uses original drawing primitives.
2. Setup checks the manifest and source build, copies the licensed installation into a new folder and applies the existing HS integration. Interface.Apply reads local prefabs and roles, preferring the HS overlay when present. Native IDs, command strings and scripts remain attached to their original nodes.
3. Weave guards the embedded assembly version, adjusts the HUD's text abbreviation limit from 22 to 34 characters and leaves resource density calculations to ResourceHud. It copies the local UI tree and creates any missing subdirectories. Forge generates the human roster and validates it. The profile and assets remain local.
4. The launcher shows the same drawing as the fleet screen. The workshop, national gallery and reference use Interface.css. Keep the embedded workshop bridge contract intact.

## Design rules

Use the nearly black #030403 base and #0B0D0B content panels. #F2F1E9 is primary text, #B1B6AD is secondary. Reserve #9BE9A9 for selected or positive state and display type, #FFBF68 for attention and #FF8C7F for destructive controls or losses. The map, flags, resource symbols and 3D scenes retain their own colours. The header icon describes the screen. Grid and scanline effects stay within the illustrated or branded areas.

Use Jersey 10 for large titles, Inter for descriptions and IBM Plex Mono for timings and short readings. The native font alias is shared with the HS hover label. Native prefab overrides use seven layout units per font unit. Style sheet sizes are already in layout units. Keep any new information backed by a simulation reading or existing control. The ship plate is illustrative and never used for aim or collision.

## Maintenance

Build from this directory with PowerShell 7, the existing .NET 10 toolchain and the original game path. Pass a new directory as -Output. The optional -Compiler path points to Roslyn csc.dll. Run Setup.dll from an extracted build. For a native style change rebuild the installer since Update mod reuses the installed overlay. Keep the existing third-party notices and verify the official game input guard after any ORION update.
