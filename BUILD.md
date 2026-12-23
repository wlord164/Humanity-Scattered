# Building Humanity Scattered

Use Windows x64, PowerShell 7, the .NET 10 SDK, the Windows .NET Framework 4.x compiler and a local copy of ORION 0.3.2 (27602014).

```powershell
./Build.ps1 -Game 'D:\SteamLibrary\steamapps\common\ORION' -Output 'D:\HS-Build-Foundation'
```

Choose an empty location that does not exist yet, outside the checkout and the game directory. The build produces the Windows ZIP and its SHA-256 digest. The optional `-Compiler` argument takes a path to a compatible Roslyn csc.dll.

Only the files under `Files` and the compiled mod tools enter the installer. Setup verifies the local base game, recreates the UI changes, builds a separate play directory, runs a campaign simulation and checks both congress decisions. Never distribute that generated directory or a player profile.

The dependencies include [Mono.Cecil](Files/Integration/bin/Mono.Cecil-LICENSE.txt), [WebView2](Files/Launcher/WebView2-License.txt), [Jersey 10](Files/Integration/Interface/Resources/Fonts/Clay/OFL-Jersey10.txt) and [adapted icon artwork](Files/Icon-Credits.md).
