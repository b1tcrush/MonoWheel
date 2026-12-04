@echo off
cd /d "%~dp0"
dotnet publish MonoWheel\MonoWheel.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
if errorlevel 1 (echo Publishing failed.) else (echo Done. Your app is in the publish folder.)
pause
