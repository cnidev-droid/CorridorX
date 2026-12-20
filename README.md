# CorridorX – 3D Maze

CorridorX is a Wolfenstein 3D-inspired first-person maze game developed in C# using WPF.

The game recreates the classic raycasting-based 3D experience, featuring textured environments, weapons, enemies, collectibles and multiple levels.

Explore the maze, find your way through the corridors, collect items and fight your enemies.

## Screenshots

### Main corridor
![CorridorX Main](Screenshots/CorridorX_Main.png)

### Combat and weapons
![CorridorX Combat](Screenshots/CorridorX_Combat.png)

### Collectibles and environment
![CorridorX Collectibles](Screenshots/CorridorX_Collectibles.png)

## Features

- First-person 3D rendering using raycasting.
- Textured walls, floors and ceilings.
- Multiple levels and maze layouts.
- Doors, including locked doors requiring codes.
- Weapons and weapon animations.
- Enemies and combat.
- Collectible items and treasures.
- Minimap showing the level layout.
- HUD displaying score, lives, health, ammunition and current weapon.

## Controls

| Key | Action |
|---|---|
| Up Arrow | Move forward |
| Down Arrow | Move backward |
| Left Arrow | Turn left |
| Right Arrow | Turn right |
| Space | Open / close doors |
| Ctrl | Fire weapon |
| 1, 2, 3, 4 | Select weapon |
| F5 | Quick save |
| F9 | Quick load |
| R | Restart game |

## Restarting the game

Press **R** to restart the game.

- If you have lives remaining, your score is preserved and the game restarts from the current level.
- If you have no lives remaining, the game restarts from the first level.

## Requirements

- Windows
- .NET Framework
- Original Wolfenstein 3D data files (WL1 version 1.0)

## Installation

1. Download or clone the CorridorX repository.
2. Build the project in Visual Studio.
3. Obtain the required Wolfenstein 3D data files using WolfMaps.
4. Copy the complete `Wolf3DData` folder into the same directory as `CorridorX.exe`.
5. Start CorridorX.

### Wolfenstein 3D data files

CorridorX uses original Wolfenstein 3D shareware version 1.0 data files.

These files are not included in this repository.

You can use my companion project **WolfMaps** to obtain and install the required files:

[WolfMaps – GitHub](https://github.com/cnidev-droid/WolfMaps)

The resulting directory structure should look like this:

```text
CorridorX
│
├── CorridorX.exe
│
└── Wolf3DData
    ├── VSWAP.WL1
    ├── MAPHEAD.WL1
    └── MAPTEMP.WL1
```

After installing the data files, restart CorridorX if the game was already running.

## Disclaimer

CorridorX is an independent fan-made project and is not affiliated with, endorsed by or sponsored by id Software.

Wolfenstein 3D and its original game assets are the property of their respective owners. No original game data files are included in this repository.

The CorridorX source code is released under the MIT License.
