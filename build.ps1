# Pass your own path if Steam is installed elsewhere: .\build.ps1 -SteamApps 'D:\SteamLibrary\steamapps'
param([string]$SteamApps = 'C:\Program Files (x86)\Steam\steamapps')
$ErrorActionPreference = 'Stop'
$gameManaged = Join-Path $SteamApps 'common\Cities_Skylines\Cities_Data\Managed'
$frameworkRef = $gameManaged
$sdkVersion = (& dotnet --version).Trim()
$compilerPath = Join-Path (Split-Path (Get-Command dotnet).Source) "sdk\$sdkVersion\Roslyn\bincore\csc.dll"
$references = @('mscorlib.dll','System.dll','System.Core.dll') | ForEach-Object { '/r:' + (Join-Path $frameworkRef $_) }
$references += @('Assembly-CSharp.dll','ICities.dll','ColossalManaged.dll','UnityEngine.dll') | ForEach-Object { '/r:' + (Join-Path $gameManaged $_) }
$references += '/r:' + (Join-Path $SteamApps 'workshop\content\255710\2040656402\CitiesHarmony.Harmony.dll')
# every .cs file here except the tests and the bench (v22: nothing to add to a list)
$sources = @(Get-ChildItem $PSScriptRoot -Filter '*.cs' | Where-Object { $_.Name -notlike 'Verify*' -and $_.Name -ne 'EngineBench.cs' } | ForEach-Object { '"' + $_.FullName + '"' })
$resources = @(foreach ($f in 'Logos.jpg','CarShops.bin') { if (Test-Path "$PSScriptRoot\$f") { "/resource:`"$PSScriptRoot\$f`",RaceLab.$f" } })
# the pictures of the instruments and the menu
$resources += @(Get-ChildItem "$PSScriptRoot\HudArt\*" -Include '*.png','*.jpg' | ForEach-Object { "/resource:`"$($_.FullName)`",RaceLab.Hud.$($_.Name)" })
$list = Join-Path $env:TEMP ('racelab-build-' + $PID + '.rsp'); [IO.File]::WriteAllLines($list, [string[]]($resources + $sources))
try { & dotnet $compilerPath /nologo /target:library /langversion:7.3 /nostdlib+ "/out:$PSScriptRoot\RaceLab.dll" @references "@$list" } finally { Remove-Item $list -ErrorAction SilentlyContinue }
if ($LASTEXITCODE -ne 0) { throw "Compilation failed" }
