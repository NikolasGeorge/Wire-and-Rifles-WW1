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

## Front Line

- [ ] Host panel **GAME MODE** shows Front Line selected; in warmup every point is grey
- [ ] Round 1: 2:00 on the clock, A and C grey, B says LOCKED; "TAKE YOUR TRENCH". Your side cannot take the enemy's trench
- [ ] Your trench taken: "DIG IN AND BUILD", the clock runs on; you can spawn in your trench
- [ ] A few metres past your trench you are held back: "DIG IN, PREPARE TO ATTACK IN 0:45" (try sprinting, jumping, the flanks)
- [ ] At 0:00 the line is gone and B opens. A small marker with letter and distance shows each point; bright = in play
- [ ] From 0:20 to 0:10 both sides' shells creep across no man's land, cross over B and stop short of the trenches: no damage, shaking and suppression when close
- [ ] Then "TAKE OBJECTIVE B". Take it: 5:00 "HOLD OBJECTIVE B"; the enemy taking it restarts 5:00 for them
- [ ] At 0:00 with no enemy on B: "ATTACK OBJECTIVE C" (5:00), attackers can spawn at B; an enemy on B = OVERTIME
- [ ] Take their trench: round won, "took the enemy trench". Time runs out: you are back to "HOLD OBJECTIVE B" (5:00), B is unlocked and the enemy attacks it, not your trench

## Officer's fire support

- [ ] Officer: **B** opens FIRE SUPPORT with 6 tiles (2 usable). 1 or a click: binoculars come out, a ring lies on the ground where you look
- [ ] Left mouse on the ground: countdown, longer the further away. X, or another item, cancels
- [ ] **Howitzer**: allies see a blue flare and smoke on the mark, enemies a red one; 16 shells over a wide circle
- [ ] Officer's shells can be seen falling nose first, howitzer slanted and fast, mortar steep and slower, and burst where they hit
- [ ] **Mortar**: the first shell lands on the mark, 3 more close by; the enemy sees no signal
- [ ] Shells kill enemies in the open, not behind cover, and never his own side; the kill feed says Howitzer / Mortar, even if he has died since
- [ ] The tile counts down (120 s / 60 s), also after a respawn; a new round clears it
- [ ] Refused with a reason: before the middle opens, close to the enemy's base spawn
- [ ] Flares: your side's are faint, the enemy's bright and red-orange

## Deploy map, melee, smoke

- [ ] Deploy map shows both bases and A, B, C; the HQ and trench markers can be clicked
- [ ] The HQ marker stands still; the spawn closest to the fight is picked when the screen opens and moves on as points change hands, until a marker is clicked
- [ ] A man under a bridge, the viaduct or in a ruin is hidden from the deploy map
- [ ] Shovel / pickaxe / axe: damage, dig and sound come as the tool lands, not at the click; the victim sees the wind-up first
- [ ] Killed or switched away during the wind-up: no damage
- [ ] Smoke grenade: grows from the canister, thick smoke (95%) with a man barely showing through for about 10 s, from inside too; no grain in it

## Newspaper

- [ ] End a round: the front page spins in and is typed out with the telegram's key taps
- [ ] Headline fits the winner, the line under it fits how the round ended, losses and score are right
- [ ] Its photo is the last man of the losing side to be shot down, seen through the eyes of whoever did it half a second later, the same for both players
- [ ] Under the photo: rank and player name of the man who fell, and of who did it
- [ ] Killed with the scoped rifle while aiming: the photo is through the scope, on the man
- [ ] Central win: the German victory sound plays, stays under the typewriter, fades when the next round comes up; none for an Allied win
- [ ] No hitch or flicker when a man goes down (each client takes a picture then)
- [ ] It goes by itself after about 10 s, banner and scoreboard follow; **Tab** puts it away at once
- [ ] Options > Audio > Interface turns the typewriter down

## Attack and Secure

- [ ] Host panel **GAME MODE**: pick **Attack and Secure** in warmup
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
