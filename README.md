# Ultrawide Loading

Fixes STAGE TOUR's loading screens and startup intro on 21:9 and 32:9 monitors.

The game's loading pictures and logo videos are 16:9. On a wider monitor it zooms them in until they fill the width, so the top and bottom are cut off: at 32:9 you only see half of each one. This mod shows them whole, at the full height of your screen, and fills the space on both sides with the same colours.

<!-- github -->
**Loading screens, without and with the mod** (5120x1440)

![A loading screen without the mod: zoomed in, the poster cut off at the top and bottom](docs/loading-before.jpg)
![The same loading screen with the mod: the whole picture, with soft blurred sides](docs/loading-after.jpg)

**Startup intro, without and with the mod**

![The intro without the mod: the top of the logo is cut off](docs/intro-before.jpg)
![The intro with the mod: the whole logo, its glow fading out to the sides](docs/intro-after.jpg)

<!-- /github -->
## What it does

- **Loading screens:** every venue's picture, the default one, and the "Checking for a game update" screen. The sides are a blurred, darker continuation of the picture, with no hard edge.
- **Startup intro:** both company logo videos. The sides follow the colours at the video's edge and fade to black.
- **Text and icon:** "Loading..." and its icon sit beside the picture instead of in the far corners.

There is nothing to set up. On 16:9 and narrower screens it changes nothing. It only affects your own PC, so nobody else in your party needs it.

## Installing

Use a mod manager (Thunderstore Mod Manager or r2modman) and start the game from it.

By hand: install [BepInExPack IL2CPP](https://thunderstore.io/c/stage-tour/p/BepInEx/BepInExPack_IL2CPP/), then copy this package's `BepInEx` folder into the game's folder, next to `StageTour.exe`.

## Reporting a problem

Open an issue at https://github.com/matintosh/stage-tour-ultrawide-loading/issues. Say your screen's resolution and the mod's version, and add a picture of what looks wrong.

## Good to know

- Tested in the game at 5120x1440 (32:9). On 21:9, the loading pictures were only checked outside the game, and the intro hasn't been checked.
- If a game update breaks the mod, it switches itself off and you get the game's own look back.
- This is a fan-made mod, not affiliated with RedOctane Games. The code was written with AI.
- The code is on [GitHub](https://github.com/matintosh/stage-tour-ultrawide-loading), under the MIT license.
<!-- github -->

## Building it yourself

You need a .NET SDK (6 or newer) and the game with BepInExPack IL2CPP installed. Start the game once first: BepInEx then makes the files the project builds against. They come from the game, so they aren't in this repo.

If the game isn't in Steam's default folder, create `local.props` next to this file:

```xml
<Project>
  <PropertyGroup>
    <GameDir>D:\SteamLibrary\steamapps\common\STAGE TOUR</GameDir>
  </PropertyGroup>
</Project>
```

If BepInEx came from a mod manager, also add `<BepInExDir>` there, with the path of the `BepInEx` folder in your profile.

| Command | What it does |
| --- | --- |
| `dotnet build src -c Release` | Builds the mod and copies it into the game. Close the game first. |
| `dotnet build src -c Release -p:Preview=true` | Same, as a test build that can show any loading picture on demand (see `src/Preview.cs`) |
| `.\pack.ps1` | Makes the Thunderstore zip in `dist\thunderstore` |

| File | What's in it |
| --- | --- |
| `src/Plugin.cs` | Finds the loading screens and lays them out |
| `src/Sides.cs` | Paints the sides of a loading picture. Doesn't need the game. |
| `src/Intro.cs` | The logo videos at startup |
| `package/` | Thunderstore's manifest and icon |

To release a new version, raise the number in `src/Plugin.cs` and `package/manifest.json`, and add it to `CHANGELOG.md`. The text between the `github` marks in this README is left out of the Thunderstore page.
<!-- /github -->
