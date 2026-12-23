# Testing and builds

## Unit tests

```bash
dotnet test Tests/WireAndRifles.Tests
```

About 700 tests over the game's data and rules. They run anywhere the .NET SDK is
installed — no Unity, no editor, no licence.

Unity's own Test Framework needs an activated licence to run in CI, which
means putting personal Unity credentials into a repository secret. The logic
most worth guarding here has no Unity dependency at all, so the test project
compiles those source files directly instead. It lives outside `Assets/`, so
Unity never sees it.

What the tests cover:

| Area | Why it's tested |
|---|---|
| **Wire protocol** | `PlayerClass`, `WeaponId`, `DamageType` and `WeaponFireMode` are byte-backed and serialized by Fish-Net, so their numeric values *are* the network format. Inserting an enum member in the middle renumbers everything after it — nothing fails to compile, and an old client keeps connecting to a new server while reading the wrong weapon. These pin the values. |
| **Class table** | Every enum member has a definition, every class has a weapon and both equipment slots, and the role abilities stay exclusive: Medic is the only class that can revive, Scout the only one that can spot, Engineer the only one that builds faster. `Get()` silently falls back to Assault on a bad index, so a missing definition would otherwise spawn everyone as Assault. |
| **Weapon profiles** | Damage never increases with distance, range bands stay ordered, aiming always improves accuracy and reduces movement speed, and the scoped rifle stays the most zoomed. These numbers drive server-side hit validation, so a zeroed profile changes what the server accepts from a client, not just how the gun feels. |
| **Rounds, scores, joining** | Which round phases count tickets and allow spawns, who wins on tickets or at the time limit, how kills, teamkills and suicides score, how join addresses, player names and chat messages are cleaned up, how fast chat may be sent, who may join (version, password, kicked), how teams stay balanced, how Attack and Secure orders sectors and decides overtime, where the server checks a hit against the target's recent positions, how a downed body is laid on the ground, server frame and bandwidth statistics, how bots turn toward a target, how the dedicated server and bots read their command line, and how the build version is bumped. |
| **Bad input** | An unrecognised class or weapon id — which any stale or malicious client can send — resolves to a valid fallback rather than indexing past the end of the table. |

CI runs the suite on Ubuntu and Windows.

## Smoke test (Windows, Unity closed)

```powershell
powershell -ExecutionPolicy Bypass -File tools\Smoke-Test.ps1 -Build
```

Builds the game, runs a headless dedicated server and three bot clients on
this PC for four minutes, then summarizes the logs. It passes when a round
went live, nothing threw an exception and no bot was kicked for movement.
`-Mode conquest`, `-Bots` and `-Seconds` change the run; without `-Build`
it reuses the last build. This catches problems that only show up in a real
build: Play Mode hides some.

`-Lag 150 -Loss 2` gives every bot a bad connection (150 ms added to
everything it sends, 2% of its unreliable packets dropped), to check that the
server's movement checks do not kick laggy players. With either set, `-Build`
makes a Development build, because Fish-Net's latency simulator only exists
there.

## Sharing a playtest build

In the Unity editor:

1. **Tools > Wire and Warfare > Bump Patch Version** (0.2.0 becomes 0.2.1).
   Players can only join a host on exactly the same version, so bump it for
   every build you hand out.
2. **Tools > Wire and Warfare > Build Windows Client (to share)**. This
   builds the Test Area scene into `Builds/<name>-v<version>-Client/` with a
   HOW TO PLAY.txt (joining, controls, reporting bugs) and zips it next to
   that folder, leaving out Unity's do-not-ship debug folders. Send the zip.
   **Build Windows Playtest** makes the same game plus the server and bot
   scripts, for whoever hosts.
3. Commit `ProjectSettings/ProjectSettings.asset` so the version bump is
   recorded.

Hosting, port forwarding, the firewall and what to do when friends cannot
connect: see [HOSTING.md](HOSTING.md).
