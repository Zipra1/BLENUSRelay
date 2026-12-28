$work = Join-Path $env:TEMP ("blenus-package-" + [guid]::NewGuid().ToString("N"))
$moduleDir = Join-Path $work "module"
$windowsDir = Join-Path $work "windows"

Expand-Archive -LiteralPath "publish\linux\OpenShock.LocalRelay.module.zip" -DestinationPath $moduleDir
Expand-Archive -LiteralPath "publish\windows\OpenShock.LocalRelay.module.zip" -DestinationPath $windowsDir

$windowsBle = Join-Path $windowsDir "libs\InTheHand.BluetoothLE.dll"
if (!(Test-Path $windowsBle)) {
    throw "Could not find the Windows BLE assembly in the Windows publish ZIP."
}

$windowsLibDir = Join-Path $moduleDir "libs\win-x64"
New-Item -ItemType Directory -Force -Path $windowsLibDir | Out-Null
Copy-Item $windowsBle $windowsLibDir

Compress-Archive -Path "$moduleDir\*" `
    -DestinationPath "publish\OpenShock.LocalRelay.module.zip" -Force