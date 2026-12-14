# QA checklist: uncommitted feature work

Everything below compiles and its pure rules are unit-tested, but none of it
has been run in Unity yet. Use Multiplayer Play Mode with the host plus one
virtual player (two for team balance). Tick each line; anything that fails,
press **F8** at that moment and keep `Player.log` plus the screenshot.

## Joining and hosting

- [ ] Host with a password; join without one: refused with "This game has a password…"
- [ ] Join with a wrong password: "Wrong password…"; with the right one: joins
- [ ] Host panel (Esc) lists both players; your own row says "you", the other has **Kick**
- [ ] **Kick** → **Sure?** removes the player; they cannot rejoin until you re-host
- [ ] Team screen shows player counts; with 2 more on one side that team shows FULL and is greyed out

## Spawning (the fall-through fix)

- [ ] Start a round, deploy at **HQ** several times on both teams: you stand on the ground every time
- [ ] Die, then come back at HQ: still on the ground

## HUD, chat, overlay

- [ ] Top-right shows version, FPS and ping (host shows HOST); Options > Gameplay toggle hides it
- [ ] **T** chats to all, **Y** to team; while typing, WASD/fire/Esc do nothing in game
- [ ] Hold **Tab**: scoreboard with K/D/REV/CAP/PING; kill feed top-right on a kill
- [ ] Downed player sees "BEING REVIVED BY <name>" while a medic holds E; the medic sees "REVIVING <NAME>"
- [ ] Options > Keybinds has **Revive** (E); rebind it and the prompt says "HOLD <key> TO REVIVE" and the new key works
- [ ] **F8**: toast appears (not in the screenshot); `bug-….png` and a "BUG MARKER" block in Player.log
- [ ] Options > Graphics > **Field of View**: view widens live; aiming zoom unchanged

## Attack and Secure

- [ ] Host panel **GAME MODE** shows Conquest selected; pick **Attack and Secure** in warmup
- [ ] Start the match: countdown says ATTACK AND SECURE (plus YOU ARE ATTACKING / DEFENDING once you have spawned before); the team buttons show ATTACKING / DEFENDING
- [ ] Round 1: Allied attack. All points start Central; B and C are faded and say LOCKED
- [ ] Clock shows 5:00 and "SECTOR 1 / 3"; Central ticket counter says DEFENDING
- [ ] Capture A: "SECTOR 1 TAKEN - ADVANCE" (attacker) / "LOST - FALL BACK" (defender); A stays Allied and fades to LOCKED, B unlocks, clock refills, Allied tickets +100
- [ ] Allied can now spawn on A from the deploy map
- [ ] Let the clock run out while standing on B: OVERTIME; step off (or die): round ends "Central Powers held sector 2 of 3"
- [ ] Take all three: "Allied Powers took every sector"
- [ ] Round 2: sides swap (Central attack, C is first, all points start Allied)
- [ ] Switch back to **Conquest** mid-match: match restarts, nothing locked, ticket bleed works again

## Downed bodies

- [ ] Get downed in the open: body falls backwards as before
- [ ] Get downed with your back to a wall or sandbags: body lies the other way or to the side, head not in the wall
- [ ] Get downed on a slope: body lies along the slope, not sticking out of it or into it
- [ ] Get downed mid-jump: body lands and lies flat
- [ ] Revive: stands up normally

## Hit checks

- [ ] Shoot a running player from the virtual player and the host: hits land as before
- [ ] Console/Player.log: note any `Hit accepted on the 2.5 m rule only` lines (expected: none or rare)
- [ ] Shovel/axe a moving player: hits land as before

## Dedicated server and bots (from a build)

Already checked headlessly with `tools/Smoke-Test.ps1` (2026-12-13): server
boots in both modes, 3 bots join and spawn, Attack and Secure round 1 went
live and sector 1 fell to the bots, `[Stats]` every 30 s at 30 ticks/s, no
exceptions. Also headless (`Smoke-Test.ps1 -Lag 150 -Loss 2 -Bots 6`,
4 minutes of Attack and Secure): no movement corrections, no kicks, no
rejected or "2.5 m rule only" hits; about 1.7 KB/s upload per player. Again
with 8 bots that hop every 4-12 s (Conquest): same result. Bots do not jump
off sandbags, climb ladders or stand on built floors, so WAR-9 still needs
those by hand. 20 bots (release build, Conquest): 16.7 ms frames,
30 ticks/s, 84 MB, 107 KB/s upload, no exceptions. Still worth one pass with
a real player:

- [ ] `StartServer.bat` with `-mode attack` added: `server.log` says "Attack and Secure"; join it and play a round
- [ ] `server.log` gets a `[Stats]` line every 30 s
- [ ] `StartBots.bat 3`: three bots join, pick teams, run to points and shoot; `StopBots.bat` stops them
- [ ] With bots in Attack and Secure, bots go to the active sector, not locked points
