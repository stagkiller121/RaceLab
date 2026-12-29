# RaceLab

Street racing and Race Day for Cities: Skylines (the first game). Get the ready-to-play mod on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3840523422).

This source is version 36. A ready-built `RaceLab.dll` is on the [Releases page](https://github.com/stagkiller121/RaceLab/releases).

## What it does

- **Street races:** cars already driving in your city race each other on its real roads.
- **Police chases:** heat levels, roadblocks, spike strips, PIT manoeuvres and arrests.
- **Racer mode:** drive yourself, with a career, a garage, car upgrades and rivals.
- **Professional races:** tournaments around town on closed streets with curbs, barriers and spectators.
- **Multiplayer:** see your friends' cars and drive through one city together, on top of the free Workshop mod Cities: Skylines Multiplayer (CSM).
- **Race maker:** build your own routes.
- **Crashes:** physics, dents and crumpling.
- **Race Day tools:** a race director and incidents (this part needs the Race Day expansion).

Press **Ctrl+Shift+X** in a city, or use the **RaceLab** button at the top of the screen.

## Installing the ready-built version

1. Subscribe to [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) on the Workshop.
2. Close the game and unsubscribe from the Workshop version of RaceLab if you have it. Two copies must not run together.
3. Download `RaceLab-v36.zip` from the Releases page and unpack it into the game's `Addons/Mods` folder, so that you get `Addons/Mods/RaceLab/RaceLab.dll`. On Windows that folder is `%LOCALAPPDATA%\Colossal Order\Cities_Skylines\Addons\Mods`.
4. Start the game and turn on RaceLab under Content Manager, Mods.

## Building

You need Windows, the .NET SDK, the game, and [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) from the Workshop.

```powershell
.\build.ps1 -SteamApps 'C:\Program Files (x86)\Steam\steamapps'
```

This makes `RaceLab.dll`. Two files are not in this repository, and the build works without them: `Logos.jpg` (car makers' badges, which are their owners' trademarks) and `CarShops.bin` (the models of the five car shop buildings). A DLL you build yourself shows no badges and has no car shop buildings of its own.

## About this repository

- It holds the source code and the pictures of the instruments and the menu (`HudArt`). It started from version 29; the older history is not included.
- The code was written with AI assistance (Claude).
- This is an unofficial fan mod, not made or endorsed by Colossal Order or Paradox Interactive.

## License

The lettering is Chakra Petch, under the SIL Open Font License (`HudArt/OFL-ChakraPetch.txt`). The code in this repository is under the [MIT License](LICENSE). Car makers' names are trademarks of their owners and are used only to recognise car assets.
