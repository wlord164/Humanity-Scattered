@echo off
setlocal
cd /d "%~dp0"
if not exist "%ProgramFiles%\dotnet\dotnet.exe" (
  echo Install the Windows x64 .NET 10 Runtime from Microsoft first.
  pause
  exit /b 1
)
set "TEMP=%CD%\SetupCache"
set "TMP=%TEMP%"
set "DOTNET_CLI_HOME=%TEMP%\cli"
set "DOTNET_CLI_TELEMETRY_OPTOUT=1"
set "DOTNET_NOLOGO=1"
if not exist "%TEMP%" mkdir "%TEMP%"
"%ProgramFiles%\dotnet\dotnet.exe" Setup.dll %*
set "status=%ERRORLEVEL%"
if not defined HS_NONINTERACTIVE pause
exit /b %status%

