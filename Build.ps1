# Build with PowerShell 7 on Windows x64 and the .NET 10 SDK.
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Output,[string]$Compiler)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if(Test-Path -LiteralPath $Output){throw 'Choose a new build directory.'}
if(!(Test-Path "$Game/ORION.exe")){throw 'Pass the ORION game directory to -Game.'}
if(!$Compiler){
 $sdk=dotnet --list-sdks|Where-Object {$_ -match '^10\.'}|Select-Object -Last 1
 if($sdk -notmatch '^(\S+) \[(.+)\]'){throw 'Install the .NET 10 SDK.'}
 $Compiler="$($Matches[2])/$($Matches[1])/Roslyn/bincore/csc.dll"
}
$outDir=[IO.Directory]::CreateDirectory($Output).FullName
$env:TEMP=$env:TMP=[IO.Directory]::CreateDirectory("$outDir/Temp").FullName
$env:DOTNET_CLI_HOME="$env:TEMP/cli"
$env:DOTNET_CLI_TELEMETRY_OPTOUT=1
$env:DOTNET_NOLOGO=1
$stage="$outDir/Release"
$files="$stage/Files"
$bin="$files/Integration/bin"
[void][IO.Directory]::CreateDirectory($stage)
Copy-Item -LiteralPath "$PSScriptRoot/Files" -Destination $stage -Recurse
Copy-Item -LiteralPath ./Install.cmd,./README.md,./BUILD.md,./CHANGELOG.md,./KNOWN-ISSUES.md -Destination $stage
$release=Get-Content "$files/Release.json" -Raw | ConvertFrom-Json
if($release.version -ne '0.3.1' -or $release.worlds.Count -ne 9 -or
   !(Select-String -Path Atlas.cs -Pattern ("AtlasVersion="+$release.generator+",") -Quiet) -or
   !(Select-String -Path Galaxy.cs -Pattern ("Schema="+$release.saveSchema+",") -Quiet)){throw 'Release metadata mismatch.'}
$runtime=(Get-ChildItem "$Game/DotNetRuntime/shared/Microsoft.NETCore.App/10.*" -Directory|Sort-Object {[version]$_.Name} | Select-Object -Last 1).FullName
$refs=Get-ChildItem "$runtime/*.dll"|ForEach-Object {try{[void][Reflection.AssemblyName]::GetAssemblyName($_.FullName);"/r:$($_.FullName)"}catch{}}
$deps=@("/r:$Game/AppDependencies/ChronosSimulationCore.dll","/r:$Game/AppDependencies/Newtonsoft.Json.dll","/r:$Game/Resources/Scripts/Crayon-ScriptCore.dll","/r:$Game/DotNet/Coral.Managed.dll","/r:$bin/Mono.Cecil.dll")
foreach($tool in 'Setup','Bridge','Weave','Forge'){
 $dir=if($tool -eq 'Setup'){$stage}else{$bin}
 $sources=@("$tool.cs");if($tool -eq "Forge"){$sources+="Incidents.cs"}
 if($tool -eq "Weave"){$sources+="Link.cs";$sources+="Integrate.cs"};if($tool -eq "Setup"){$sources+="Interface.cs"}
 dotnet --roll-forward LatestMajor $Compiler /nologo /nostdlib /optimize+ /target:exe /deterministic "/out:$dir/$tool.dll" @refs @deps @sources
 if($LASTEXITCODE){throw "Failed to build $tool"}
 '{"runtimeOptions":{"tfm":"net10.0","framework":{"name":"Microsoft.NETCore.App","version":"10.0.0"}}}'|Set-Content "$dir/$tool.runtimeconfig.json" -Encoding utf8NoBOM
}
dotnet "$bin/Weave.dll" reference $Game $outDir
if($LASTEXITCODE){throw "Metadata build failed"}
foreach($module in 'Navy','Deck'){
 $extra=@("/r:$outDir/Sim.dll","Timing.cs","Rigging.cs")
 if($module -eq 'Navy'){$extra+=@('Helm.cs','Captains.cs','Admiral.cs','Ballistics.cs','Survival.cs','Ordnance.cs','Tactics.cs','Operations.cs','Gunnery.cs','Statecraft.cs','Legislature.cs','History.cs','Galaxy.cs','Front.cs','Service.cs','Crews.cs','Doctrine.cs','Signals.cs','Boarding.cs','Readiness.cs','Convoys.cs','Recovery.cs','Expeditions.cs','Atlas.cs','Terrain.cs','Routes.cs','Armies.cs','Field.cs','Dispatches.cs','Shipping.cs','Council.cs','Industry.cs','Assembly.cs','Heritage.cs','HomeFront.cs','Congress.cs','Embassies.cs','Legations.cs','Bureau.cs','Intelligence.cs','DispatchOffice.cs')}
 if($module -eq 'Deck'){$extra+=@("Spectacle.cs","FieldDesk.cs","FieldChart.cs","/define:VIEW","/unsafe","/r:$outDir/Api.dll",$deps[2],$deps[3])}
 dotnet --roll-forward LatestMajor $Compiler /nologo /nostdlib /optimize+ /target:library /deterministic "/out:$bin/$module.dll" @refs @extra "$module.cs"
 if($LASTEXITCODE){throw "Failed to build $module"}
}
$csc="$env:windir/Microsoft.NET/Framework64/v4.0.30319/csc.exe"
& $csc /nologo /optimize+ /target:exe "/out:$outDir/Artwork.exe" Artwork.cs
if($LASTEXITCODE){throw 'Graphics build failed'}
& "$outDir/Artwork.exe" "$files/Integration/Interface/UIAssets/UI/Art/HS"
if($LASTEXITCODE){throw 'Graphics generation failed'}
& $csc /nologo /optimize+ /codepage:65001 /target:exe "/out:$bin/Cartography.exe" Cartography.cs
if($LASTEXITCODE){throw 'Cartography build failed'}
& $csc /nologo /optimize+ /codepage:65001 /platform:x64 /target:winexe "/out:$files/Launcher/Update.exe" Update.cs
if($LASTEXITCODE){throw 'Launcher updater build failed'}
$process=Start-Process -FilePath "$files/Launcher/Update.exe" -WorkingDirectory "$files/Launcher" -ArgumentList build -Wait -PassThru -WindowStyle Hidden
if($process.ExitCode -or !(Test-Path "$files/Launcher/Humanity Scattered.exe")){throw 'Launcher build failed'}
$items=Get-ChildItem $files -Recurse -File|Sort-Object FullName
$items|ForEach-Object {
 $relative=[IO.Path]::GetRelativePath($files,$_.FullName).Replace('\','/')
 if($relative -match '(^|/)(Play|SteamPath.txt|Cache|Profile|ORION.exe|AssetPack.cap|ChronosSimulationCore.dll|Newtonsoft.Json.dll|.*\.bak|.*\.log|.*\.clayprefab|.*\.claystyle)$'){throw "Forbidden artifact $relative"}
 (Get-FileHash -LiteralPath $_.FullName).Hash+'  '+$relative
}|Set-Content "$stage/Files.sha256" -Encoding utf8NoBOM
$zip="$outDir/Humanity-Scattered-0.3.1-win-x64.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$zip,[IO.Compression.CompressionLevel]::Optimal,$false)
$hash=(Get-FileHash $zip).Hash
($hash+'  '+[IO.Path]::GetFileName($zip))|Set-Content "$zip.sha256" -Encoding ascii
Write-Output "$($items.Count) mod files, SHA256 $hash"
