# RaceLab

Street racing and Race Day for Cities: Skylines (the first game). Get the ready-to-play mod on the [Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3840523422).

This source is version 29.

## What it does

- **Street races:** cars already driving in your city race each other on its real roads.
- **Police chases:** heat levels, roadblocks, spike strips, PIT manoeuvres and arrests.
- **Racer mode:** drive yourself, with a career, a garage, car upgrades and rivals.
- **Race maker:** build your own routes.
- **Crashes:** physics, dents and crumpling.
- **Race Day tools:** a race director and incidents (this part needs the Race Day expansion).

Press **Ctrl+Shift+X** in a city, or use the **RaceLab** button at the top of the screen.

## Building

You need Windows, the .NET SDK, the game, and [Harmony 2](https://steamcommunity.com/sharedfiles/filedetails/?id=2040656402) from the Workshop.

```powershell
.\build.ps1 -SteamApps 'C:\Program Files (x86)\Steam\steamapps'
```

This makes `RaceLab.dll`. Two files are not in this repository, and the build works without them: `Logos.jpg` (car makers' badges, which are their owners' trademarks) and `CarShops.bin` (the models of the five car shop buildings). A DLL you build yourself shows no badges and has no car shop buildings of its own.

## About this repository

- It holds source code only and starts from the current version. The older history is not included.
- The code was written with AI assistance (Claude).
- This is an unofficial fan mod, not made or endorsed by Colossal Order or Paradox Interactive.

## License

The code in this repository is under the [MIT License](LICENSE). Car makers' names are trademarks of their owners and are used only to recognise car assets.
