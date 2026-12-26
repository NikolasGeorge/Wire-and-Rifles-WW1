# Contributing

Work is planned in **Jira** ([wire-and-rifles.atlassian.net](https://wire-and-rifles.atlassian.net), key `WAR`) and reviewed on **GitHub**.
How the two fit together, and the one-time setup, is in
[docs/project-management.md](docs/project-management.md). Where the project
is heading is in [docs/ROADMAP.md](docs/ROADMAP.md).

## What you need

- **Unity 6000.4.6f1** (install through Unity Hub; other versions will
  re-serialize assets and produce noisy diffs)
- **Git** and **Git LFS**. Models, textures, audio and plugins (over 1,100
  files) are stored in LFS; without it you get pointer files instead of assets.
- **.NET 8 SDK** to run the tests

## First-time Git setup

```powershell
git lfs install
git clone https://github.com/NikolasGeorge/Wire-and-Rifles-WW1.git
cd Wire-and-Rifles-WW1
```

Then turn on Unity Smart Merge for scenes, prefabs and assets. The repo's
`.gitattributes` already routes those files to a merge driver called
`unityyamlmerge`; each machine has to tell Git where it lives. Adjust the path
if Unity is installed somewhere else:

```powershell
git config merge.unityyamlmerge.name "Unity SmartMerge"
git config merge.unityyamlmerge.driver "'C:/Program Files/Unity/Hub/Editor/6000.4.6f1/Editor/Data/Tools/UnityYAMLMerge.exe' merge -p %O %B %A %A"
git config merge.unityyamlmerge.recursive binary
```

## Files that aren't in the repository

Three things are left out because of their licenses. Without them the project
opens and runs, but shells fall without sound, fire or smoke, and there is no
mist over the map. Add the first two before you work on anything that has to do
with shelling:

1. **Shelling sounds:** ask a maintainer for `Team-Shelling-Sounds.zip` and unzip
   it into the project folder **before** you open Unity. The `.meta` files in it
   have to come along, or Unity won't connect the sounds.
2. **Particle Pack:** get Unity's free "Particle Pack" from the Asset Store and
   import only `Fire & Explosion Effects`.
3. **Mist:** get the free "AERO - Volumetric Fog and Mist" by Mirza Beig from the
   Asset Store and import all of it.

## Workflow

`main` is the only long-lived branch. Everything else is a short-lived branch
that ends in a PR.

1. Take a Jira ticket and move it to *In Progress*.
2. Branch from an up-to-date `main`, with the Jira key in the name:

   | Kind | Branch name |
   |---|---|
   | Feature | `feature/WAR-52-attack-timer` |
   | Bug fix | `fix/WAR-23-terrain-reset` |
   | Chore, tooling, docs | `chore/WAR-37-smart-merge-docs` |

3. Commit messages start with the key and use the imperative:
   `WAR-23 Reset dug terrain on match restart`
4. Open a PR into `main` with the key in the title and fill in the template.
5. One approval and green CI, then merge. Delete the branch.

Keep PRs small. A PR that touches a scene and a dozen scripts is hard to
review and painful to merge.

## Definition of Done

A ticket is done when all of these hold:

- [ ] The acceptance criteria in the Jira ticket are met
- [ ] Unity compiles it with no new errors or warnings in the Console
- [ ] `dotnet test Tests/WireAndRifles.Tests` passes and CI is green
- [ ] Gameplay or networking changes were tested in **Multiplayer Play Mode**
      with a host and at least one client, and checked from the client's view
- [ ] Changes to synced state were checked with a player joining late
- [ ] The PR was approved by a teammate
- [ ] Docs were updated if setup or behaviour changed

## Unity rules

- **One person edits a scene at a time.** There is one main scene
  (`Assets/Scenes/SampleScene.unity`). Say so in the team chat or on the Jira
  ticket before changing it, and merge quickly. Prefer prefab changes over
  scene changes where you can.
- **Commit `.meta` files with their assets**, and never delete or recreate a
  `.meta` on its own; that breaks every reference to the asset.
- **Never hand-edit `fileID` or `guid` values** in `.unity`, `.prefab` or
  `.asset` YAML. A hand-typed reference has broken the Fish-Net spawn
  handshake before. Make the change in the editor.
- **Don't commit** `Library/`, `Temp/`, `Logs/`, `UserSettings/` or
  `Assets/_Recovery/` (Unity's crash autosaves). The `.gitignore` covers most
  of this; check `git status` before committing anyway.
- **When hosting in Play Mode, click Disconnect before you stop Play Mode.**
  Stopping while hosting can leave UDP port 7770 held until Unity restarts.

## Networking rules

The server owns the game. Clients ask; the server checks and decides.

- Damage, health, tickets, objective progress and structure state are only
  ever written on the server.
- Every new `ServerRpc` validates what the client sent: numbers are finite,
  positions are within range of the sender, the sender is alive and on the
  right team, and the call is not arriving faster than it should. See
  `ServerValidation.cs` for the shared helpers.
- Visual-only effects (muzzle flash, helmets, markers, downed poses) run on
  clients from `ObserversRpc` calls or `SyncVar` callbacks.
- `PlayerClass`, `WeaponId`, `DamageType` and `WeaponFireMode` are serialized
  as bytes, so their numbers *are* the network format. **Add new members at
  the end only.** The tests fail if an existing value changes.

## Tests

```powershell
dotnet test Tests/WireAndRifles.Tests
```

The suite covers rules and data that don't need Unity (see [docs/TESTING.md](docs/TESTING.md)). If you
add or change code that has no Unity dependency, add a test for it there.

## Reporting bugs

Use the GitHub issue forms (bug report, feature request, playtest feedback).
The team triages them into Jira; see
[docs/project-management.md](docs/project-management.md#triage-of-github-issues).
