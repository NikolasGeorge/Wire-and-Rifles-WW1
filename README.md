# Wire and Rifles WW1

[![CI](https://github.com/NikolasGeorge/Wire-and-Rifles-WW1/actions/workflows/ci.yml/badge.svg)](https://github.com/NikolasGeorge/Wire-and-Rifles-WW1/actions/workflows/ci.yml)

A multiplayer first-person shooter set on the Western Front, where you dig and
build the trenches you fight from. Made in Unity 6 with
[Fish-Net](https://fish-networking.gitbook.io/docs/).

| | |
|---|---|
| ![A front-line trench with boards, duckboards and fire steps](docs/images/front-trench.jpg) | ![A spawn trench with a chess board on a crate](docs/images/spawn-trench.jpg) |
| ![A light railway behind the front line](docs/images/light-railway.jpg) | ![A gun battery behind sandbags](docs/images/gun-battery.jpg) |

## The game

The **Allied Powers** and the **Central Powers** fight for a village, its canal
bridge and the trenches on either side.

- **Dig and build.** Dig trenches and foxholes anywhere the ground allows it.
  Engineers put up trench walls, sandbags, wire, roofs, ladders and dugouts,
  and teammates help build them.
- **Six classes.** Assault, Medic, Support, Scout, Engineer and Officer, each
  with its own weapons and equipment, and a bayonet charge for whoever carries
  a rifle, shotgun or submachine gun.
- **Elite kits.** Three wooden boxes on the map turn whoever opens one into a
  stronger version of his class: better gun, more armour.
- **Fire support.** Officers call in howitzers, mortars, smoke, gas, flares and
  creeping barrages.
- **Gas, smoke and fire** flow along trenches and in through doors and windows,
  but never through walls. Keep your gas mask at hand.
- **Down and revive.** Teammates can get you back on your feet before you bleed
  out.
- **Garrisons.** Computer-controlled soldiers hold the bunkers on both sides.

### Game modes

| Mode | How it's won |
|---|---|
| **Front Line** | Dig in, take and hold the middle, then storm the enemy trench |
| **Conquest** | Hold most of the objectives to drain the enemy's tickets |
| **Attack and Secure** | Take the objectives sector by sector against the clock, then swap sides |

## Playing

**[Download the game for Windows (zip)](https://github.com/NikolasGeorge/Wire-and-Rifles-WW1/releases/latest/download/Wire-and-Rifles-WW1-Client.zip)**,
unzip the whole folder and run it; `HOW TO PLAY.txt` is inside. Older versions
are on the [Releases page](https://github.com/NikolasGeorge/Wire-and-Rifles-WW1/releases).

One player hosts, and everyone else joins by address with the same version of
the game. A headless dedicated server works too. [Hosting a game](docs/HOSTING.md)
covers port forwarding, the firewall and troubleshooting.

<details>
<summary><b>Controls</b> (change them in Esc > Options)</summary>

| Key | Action |
|---|---|
| W A S D | Move |
| Space | Jump, climb over an edge, hop over sandbags |
| Left Shift / Left Ctrl | Sprint / crouch |
| Left mouse | Fire, use the item in hand |
| Right mouse | Aim, look through binoculars or the Scout's trench periscope |
| R | Reload |
| 1 to 5 | Switch item |
| F | Build / use (hold it at a wooden box for the elite kit) |
| V | Melee; while sprinting with a bayonet: bayonet charge |
| B | Engineer: build menu. Officer: fire support |
| X | Remove the blueprint you're looking at |
| Hold G | Take down a structure |
| Hold E | Revive a teammate |
| Q | Gas mask on / off |
| Tab | Scoreboard |
| T or Enter / Y | Chat to everyone / to your team |
| F8 | Mark a bug: saves a screenshot and a note in the log |

</details>

## Opening the project

1. Install **Unity 6000.4.6f1**, **Git** and **Git LFS**, then clone this
   repository. Without LFS you get placeholders instead of models and sounds.
2. Add the [three things that aren't in it](CONTRIBUTING.md#files-that-arent-in-the-repository):
   Unity's free Particle Pack, the shelling sounds and a free fog pack.
3. Open the scene `Assets/Test Area.unity` and press Play.

Most game rules are plain C# with unit tests that run without Unity:

```bash
dotnet test Tests/WireAndRifles.Tests
```

## Documentation

| Page | What's in it |
|---|---|
| [Hosting](docs/HOSTING.md) | Hosting, dedicated servers, load tests with bots |
| [Testing and builds](docs/TESTING.md) | Unit tests, smoke test, making a build to share |
| [Roadmap](docs/ROADMAP.md) | What's planned |
| [Contributing](CONTRIBUTING.md) | How we work |

## Status

A prototype in active development. All three modes are playable from start to
finish, and the server decides damage, objectives and building. Found a bug or
played a match? [Tell us](https://github.com/NikolasGeorge/Wire-and-Rifles-WW1/issues/new/choose).

Third-party art, sounds and code belong to their authors and keep their own
licenses.
