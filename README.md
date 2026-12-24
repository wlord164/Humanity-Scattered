# Humanity Scattered 0.3.1 — The Living Galaxy

A single-player overhaul for **ORION** on Windows x64. Lead one of fifty human successor states or edit a nation in the workshop. The same war can unfold in a fleet action, on a colony's roads and in the assembly at home.

**[Download the Windows release](https://github.com/wlord164/Humanity-Scattered/releases/tag/v0.3.1)** · [Player guide](Files/Play-Humanity-Scattered.md) · [Field manual](Files/Living-Galaxy.md) · [Changes](CHANGELOG.md) · [Known issues](KNOWN-ISSUES.md)

## 0.3.1 hotfix

AI empires can assemble invasions before orbital fighting ends and commit supplied forces under fire. Large fleets load ship models with less memory churn. See the [cumulative patch notes](CHANGELOG.md) for this hotfix and earlier releases.

## Install

You need Steam **ORION 0.3.2, build 27602014**, the [Windows x64 .NET 10 Runtime](https://dotnet.microsoft.com/en-us/download/dotnet/10), [WebView2](https://developer.microsoft.com/en-us/microsoft-edge/webview2/) for the workshop and at least 10 GB of free space. Setup checks the original asset pack and simulation core. Keep Steam and other HS installations separate.

1. Download **Humanity-Scattered-0.3.1-win-x64.zip** and the matching **.zip.sha256** file. Choose the Windows ZIP under release assets. GitHub's source archives require a [local build](BUILD.md).
2. In PowerShell in the download folder, run the check below. Stop if the digest differs.
3. Close ORION. Extract the ZIP into a **new writable folder outside Steam**. Keep the extracted files together. Run **Install.cmd**. If prompted, paste the Steam ORION folder path from Browse local files. You can also run `./Install.cmd "D:\Steam Library\steamapps\common\ORION"` with your own path.
4. Setup verifies the payload and base build, builds a separate local game copy, checks all 50 nations and reloads an in-memory campaign. On success, open **Humanity Scattered → Launcher → Humanity Scattered.exe**. Keep Steam running. Select **Play Humanity Scattered**, then **HS / New Campaign**. Always start through this launcher.

```powershell
$zip = 'Humanity-Scattered-0.3.1-win-x64.zip'
if ((Get-FileHash -Algorithm SHA256 $zip).Hash -ne ((Get-Content "$zip.sha256" -Raw) -split '\s+')[0]) {
    throw 'Checksum mismatch'
}
```

## Start playing

* **Your first government.** Try the Union of Socialist Republics. Decide whether to divert steel or charter oxygen tankers. Check the delegates before calling a vote. [State and Fleet](Files/State-and-Fleet.md) covers the budget, emergency and service register.
* **Planetary operations.** Select a surveyed colony in system view, open Ground Operations and choose Field Map. Inspect a site, protect the route from port to capital and compare control with title. Temperate, Ocean, Desert, Glacial, Toxic and Jungle worlds support surface campaigns. Barren, Molten and Gas Giant bodies support orbital work only.
* **Empire management.** Open Cabinet beside Field Map for shipping, industry, political support, national priorities, the home front, negotiations, guarantees and intelligence.
* **Fleet action.** Use Operations watch to choose doctrine, sensors and convoy policy. Use the service register for promotions, crew, boarding and recovery. Press **F8** for the battle camera, **F7** to change shot and **Escape** to return. [Fleet orders](Files/Fleet-Orders.txt) covers formations, operations and pace.

## Compatibility and rollback

| Campaign | Launcher |
| --- | --- |
| HS 0.3.1, schema 14 and generator 2 | This installation, matching roster and settings |
| Earlier HS, including 0.3.0, Foundation and 0.1.0 | Its original installation |
| Vanilla ORION | Steam |

Start a fresh campaign. No conversion is provided. Back up **Humanity Scattered/Profile**, **Flight.ini** and custom work before changing versions. Do not move saves between installations. To roll back, close HS and launch the previous copy. Setup leaves previous folders in place. If installation is interrupted, keep the original profiles, check free space and start again from a fresh extraction. Launcher updates rebuild local files. They do not download new releases.

This is an unofficial mod. ORION is required and remains the property of its rights holders. Keep the generated Play directory and Profile private. See [dependencies and build instructions](BUILD.md) and [artwork credits](Files/Icon-Credits.md).
