# Stationeers Blueprints

This is a very early WIP mod to add blueprint functionality to Stationeers. "Blueprints" meaning a group of objects that can be saved and shared with other players.

Example: You build a cool base and want to share it with your friends. You can select all the objects in your base, save them as a blueprint, and then your friends can load that blueprint into their own game and "build" it without having to manually place each object.

## Usage

### Create a Blueprint
To save a blueprint, build the structure you want to save in an isolated area (no other structures nearby). Then press `F3` to open the console and type
```
blueprint save <name> <radius>
```
where `<name>` is the name you want to give the blueprint and `<radius>` is the radius around the player to search for objects to include in the blueprint. For example:
```
blueprint save my_cool_base 10
```
The blueprint will be saved in a `blueprints` folder in your Stationeers saves directory.


### Build a Blueprint
Loaded blueprints are added as build variants to the steel frame structure, just scroll with the mouse wheel to cycle through them. The blueprints are alsos searchable in the Stationpedia.

### Limitations

- Blueprints must have at least one frame.
- After saving a blueprint, you must restart the game to see it in the build menu.

## Installation

This mode requires [BepInEx](https://github.com/BepInEx/BepInEx).
Download the latest release from the [releases page](https://github.com/aproposmath/stationeers-blueprints/releases) and unzip it into your `BepInEx/plugins` folder.
