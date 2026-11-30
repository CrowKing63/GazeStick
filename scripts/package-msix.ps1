param(
    [string]$Version  = "1.5.0",
    [string]$BuildDir = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent

$Version = $Version.TrimStart('v')
while ($Version.Split('.').Count -lt 4) { $Version += ".0" }
$msixVersion = $Version
if ((($msixVersion -split '\.').Count) -eq 3) { $msixVersion = "$msixVersion.0" }

if (-not (Test-Path $BuildDir)) {
    throw "BuildDir '$BuildDir' not found. Publish GazeStick first (see .DESCRIPTION)."
}

$exe = Join-Path $BuildDir "GazeStick.exe"
if (-not (Test-Path $exe)) { throw "GazeStick.exe not found in $BuildDir" }
$beamDll = Join-Path $BuildDir "beam_eye_tracker_client.dll"
if (-not (Test-Path $beamDll)) {
    throw "beam_eye_tracker_client.dll not found in $BuildDir — it must ship in every package. Copy lib\beam_eye_tracker_client.dll into the build dir first."
}

$staging = Join-Path $root "dist\msix-staging"
if (Test-Path $staging) { Remove-Item -Recurse -Force $staging }
New-Item -ItemType Directory -Force $staging | Out-Null
Copy-Item -Path (Join-Path $BuildDir "*") -Destination $staging -Recurse -Force

$assetsOut = Join-Path $staging "Assets"
New-Item -ItemType Directory -Force $assetsOut | Out-Null
Copy-Item (Join-Path $root "msix\Assets\*.png") $assetsOut -Force

$manifestSrc = Join-Path $root "msix\AppxManifest.xml"
$manifestText = [System.IO.File]::ReadAllText($manifestSrc, [System.Text.Encoding]::UTF8)
$manifestText = [regex]::Replace($manifestText, ' Version="\d+\.\d+\.\d+\.\d+"', (' Version="' + $msixVersion + '"'))
[System.IO.File]::WriteAllText((Join-Path $staging "AppxManifest.xml"), $manifestText, [System.Text.Encoding]::UTF8)

$makeappx = "C:\Program Files (x86)\Windows Kits\10\App Certification Kit\MakeAppx.exe"
if (-not (Test-Path $makeappx)) {
    $found = Get-ChildItem "C:\Program Files (x86)\Windows Kits\" -Recurse -Filter "MakeAppx.exe" -ErrorAction SilentlyContinue | Select-Object -First 1
    if ($found) { $makeappx = $found.FullName }
}
if (-not (Test-Path $makeappx)) { throw "MakeAppx.exe not found in Windows Kits — install the Windows SDK App Certification Kit." }

$msixOut = Join-Path $root "dist\GazeStick-$Version.msix"
if (Test-Path $msixOut) { Remove-Item -Force $msixOut }
& $makeappx pack /d $staging /p $msixOut /o /nv
if ($LASTEXITCODE -ne 0) { throw "MakeAppx pack failed (exit $LASTEXITCODE)" }

Write-Host "OK $msixOut created" -ForegroundColor Green
