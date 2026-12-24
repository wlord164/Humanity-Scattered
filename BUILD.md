# Build Humanity Scattered 0.3.1

Use Windows x64, PowerShell 7, the .NET 10 SDK, the Windows .NET Framework 4.x compiler and your own Steam ORION 0.3.2 installation, build 27602014. Close the game. Run from a clean source checkout with a new output path outside the game and checkout.

```powershell
./Build.ps1 -Game 'D:\SteamLibrary\steamapps\common\ORION' -Output 'D:\HS-Build-0.3.1'
```

The script locates the SDK's Roslyn compiler. The optional `-Compiler` parameter selects a compatible csc.dll. The build creates a Windows installer ZIP, its SHA-256 sidecar and an expanded Release directory. Use the checksum of your own build when testing it. Zip timestamps and compiler versions can change the digest.

## Local integration

* The build extracts local reference metadata into the output directory. It compiles the campaign module (Navy), presentation module (Deck), local integration tool (Weave), content builder (Forge), atlas builder, launcher and setup. The artwork tool generates original interface drawings.
* [Release.json](Files/Release.json) records the supported versions, world rules and module paths. The installer’s Files.sha256 covers the payload. Atlas.cs and Terrain.cs define planetary identity and generation. Routes.cs, Armies.cs and Field.cs resolve movement and supply. FieldDesk.cs, FieldChart.cs and Interface.cs provide controls, terrain rendering and panel construction.
* Extract the ZIP into a new directory and run Install.cmd. Setup checks the supported game files and world definitions, builds a separate play directory, applies the local integrations and verifies the roster, a campaign reload and the two opening decisions. Use the launcher to play. See the [installation guide](README.md).
* Keep generated game copies, reference metadata, profile data and build intermediates private. Only the mod installer ZIP and digest are release assets.

Deck compiles with the C# unsafe option for a read-only view of an already opened model file. The loader validates the path and size, holds the mapping for the synchronous decode and releases the view before returning the model. No extra runtime library is required.

## Dependencies and artwork

The package includes [Mono.Cecil](Files/Integration/bin/Mono.Cecil-LICENSE.txt) under its MIT licence, the [WebView2 SDK components](Files/Launcher/WebView2-License.txt) and their [third-party notices](Files/Launcher/WebView2-Notice.txt), [Jersey 10](Files/Integration/Interface/Resources/Fonts/Clay/OFL-Jersey10.txt) under the SIL Open Font License and [adapted flag icons](Files/Icon-Credits.md) under CC BY 3.0. Keep the notices and artist attributions with copies. The launcher uses the installed WebView2 runtime. Other game fonts, assets and code come from the owner's local game. Terrain, the relief preview and map symbols are computed by HS. No terrain texture pack or pre-generated world files are required.
