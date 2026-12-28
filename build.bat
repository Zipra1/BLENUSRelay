@echo off
dotnet publish LocalRelay\LocalRelay.csproj -c Release -f net10.0 -o publish\linux
dotnet publish LocalRelay\LocalRelay.csproj -c Release -f net10.0-windows10.0.19041.0 -o publish\windows

Powershell.exe -executionpolicy remotesigned -File build.ps1
