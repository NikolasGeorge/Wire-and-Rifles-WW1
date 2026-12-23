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
- [ ] Dead and on the deploy screen: tickets and objective circles keep their blue and red; no crosshair over the map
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

- [ ] Officer: **B** opens FIRE SUPPORT with 6 tiles, all usable. 1 or a click: binoculars come out, a ring lies on the ground where you look
- [ ] Left mouse on the ground: countdown, longer the further away. X, or another item, cancels
- [ ] **Howitzer**: allies see a blue flare and smoke on the mark, enemies a red one; 16 shells over a wide circle
- [ ] Officer's shells can be seen falling nose first, howitzer slanted and fast, mortar steep and slower, and burst where they hit
- [ ] **Mortar**: the first shell lands on the mark, 3 more close by; the enemy sees no signal
- [ ] **Smoke**: about 20 big clouds: a rough closed ring some 75 m wide and a few inside it, for about 30 s; it hurts only a man a shell lands on; you cannot see through one
- [ ] Smoke (grenade and shell) and gas run along trenches and into holes, go round houses and in at doors and windows, never through a wall or a roof
- [ ] **Gas**: the outline is a long box across the whole trench line wherever you mark along it; yellow-green gas creeps over it, along the trenches and into bunkers by the door, and a little past the box
- [ ] In gas without a mask: "GAS! [Q] PUT ON YOUR MASK", health runs out in about 9 s, both sides alike; with the mask on, none
- [ ] **Q**: weapon goes down, both hands bring the mask up, eyes shut for a moment, two round glasses when they open; the same backwards to take it off; no shooting or item use meanwhile
- [ ] Others see the mask come out of the pouch, go on your face, and back; "AIR IS CLEAR" once it is
- [ ] Mask on: shots spread wider. Standing still with it is as bad as walking without it, walking or running with it far worse
- [ ] Men at the bunker windows have masks on when gas is near or about to land, and shoot badly into, out of and through it
- [ ] Gas, smoke or fire thrown into the middle of a bunker: nowhere to hide in it, crates and tables do not stop it; none behind its walls
- [ ] The same on and under a bridge: nothing comes through the deck, fire does not run off the edge
- [ ] **Flares**: 5 burst high up and drift down under parachutes, trailing smoke: faint blue for your side, strong red for the enemy; enemies under them are marked. Burnt out, they sink to the ground and go. A flare pistol has no parachute
- [ ] **Creeping**: starts about 100 m short of the mark on your side and walks up to it; refused right in front of you
- [ ] A shell landing on or right beside a man always kills outright, never downs him; behind a solid wall it does not
- [ ] LMG, pistol and bolt-action hit things at the far end of the map
- [ ] Shells kill enemies in the open, not behind cover, and never his own side; the kill feed says Howitzer / Mortar, even if he has died since
- [ ] The tile counts down (120 s / 60 s), also after a respawn; a new round clears it
- [ ] Refused with a reason: before the middle opens, close to the enemy's base spawn
- [ ] Flare marks: seen through walls, never over a soldier in sight, your gun or the HUD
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
- [ ] Before that the last seconds up to the kill play as a film in the photo's place and freeze on the photo; the men move, shoot and fall as they did
- [ ] Last kill by a grenade: the camera follows it from the hand, pulls back as it lies there, freezes 0.2 s after the blast. By the Officer's howitzer, mortar or creeping barrage: the same behind the shell
- [ ] Last kill by gas: the fallen man close up
- [ ] Grenades burst with a flash, sparks and a puff of smoke, not only a few dark specks
- [ ] Under the photo: rank and player name of the man who fell, and of who did it
- [ ] Killed with the scoped rifle while aiming: the photo is through the scope, on the man
- [ ] Central win: the German victory sound plays, stays under the typewriter, fades when the next round comes up; Allied win: the British one, about as loud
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

## Building (Engineer, B)

- [ ] Every piece is built exactly where its blueprint was, at any angle, the roof above all
- [ ] Roofs and floors: aim past any edge of one, also into the air: the next one snaps on there without a gap
- [ ] Red blueprint always says why (spawn, too steep, in the way, nothing to hold it up...)
- [ ] Sandbags: bullets stop right to the ends; high wire: bullets pass between the strands, you do not
- [ ] Axe and shovel damage enemy low wire anywhere you hit it
- [ ] Ladder: aim at a trench wall, it leans there. W up, S down, W at the top goes over the edge, Jump pushes off; walking past does nothing. The map's ladders in the spawn trenches too
- [ ] As a client (not the host) on a slow connection: no jerking back on a ladder
- [ ] Destroy the lower of two sandbag stacks: the upper one comes down
- [ ] Hold G or F: the piece you look at, not the one behind you
- [ ] Throw a med or ammo box at a wall and at a mate: it lands on the ground
- [ ] Esc closes the build menu only
- [ ] Leave and join again: nothing of the last game's building or digging is left

## Ragdolls (watch another player or a bot die)

- [ ] Killing headshot with any gun (also a garrison man's): thrown over backwards, away from the shooter
- [ ] Two players beside the same body: it lies in the same place and pose on both screens, also after a grenade has thrown it again
- [ ] Shell: flung through the air, tumbling, and lies where he lands; grenade less far
- [ ] Killed outright by anything else: folds up on the spot; running, he falls on forwards
- [ ] Downed: falls with the animation as before; bleeding out or giving up he goes limp where he lies
- [ ] Bodies do not twitch on, sink into the ground or hang in walls; you walk and shoot through them
- [ ] Dead men always go limp, also one who bled out; only the downed lie in the stiff pose. Their gun falls out of their hand
- [ ] Shoot a body, lying or falling: it jerks and bleeds, the bullet goes on
- [ ] Walk and run over a body, and over a downed man: neither moves at all, you are not slowed or lifted. A grenade or shell beside a body throws it
- [ ] After a minute and a half the mud takes a body in steps, with a heap over it, then nothing is left
- [ ] Your own body lies where you died when you come back
- [ ] Your own death: you see it from your own head, thrown back by a headshot or shell, no jerking or spinning, arms and body visible, no inside of a head or helmet; then black, and the next life starts normally
- [ ] The newspaper photograph or film of your death shows you with your head on
- [ ] Garrison soldiers go limp too, and stand up normally when the post is manned again

## Hands (own view, and watch another player do the same)
- [ ] Shoot every gun: trigger moves; semi-auto bolt and LMG handle jerk back; the pistol's toggle kicks up; the shotgun is pumped by the left hand after each shot
- [ ] LMG: the feed cover opens while it is loaded, the bipod is down while aimed
- [ ] Muzzle flash stays on the barrel while running and turning; you see other players' too
- [ ] Wind up a grenade: it stays in front of you, not in your face
- [ ] Spawn at the base and at each point: you face the nearest objective to take
- [ ] Reload every gun: the left hand goes to the belt and brings something up
      (clip, magazine, shell, belt), it goes into the gun, the bolt opens and shuts
- [ ] Trench shotgun, 3 or more shells: one hand trip per shell, each in the gun
      as the count goes up
- [ ] LMG: at the hip both hands are on it; the aim is where it was
- [ ] Shovel, pickaxe, axe: up over the shoulder, down in front; the hit, or the
      scoop of earth, comes exactly as it lands. Looking at the ground it goes down there
- [ ] Switch weapon halfway through a reload, and die halfway: no clip left in
      the air, bolt and magazine back in place
- [ ] Grenade: arm back while held, forward as it flies; a supply box the same
- [ ] Bandage (left mouse) and bandage a mate (right mouse), revive (E), gas mask
      (Q): the others see the hands do it, and stop when you let go
- [ ] Machine gun: keep the trigger down through a reload: it fires on at once
- [ ] Brought down: gun and crosshair drop out of view, and are back on a revive

## What is drawn on top (IMGUI layout pass, see CLAUDE.md)
- [ ] Newspaper over everything, also over a strike's countdown; scoreboard (Tab) over the HUD
- [ ] Death: your epitaph readable over the fade to black
- [ ] Build menu (B, Engineer) and fire support (B, Officer): tiles can be clicked

## Bug fixes outside the building code (2026-12-22)

- [ ] Medic: look at a downed mate, hold E for 3 s: he gets up, every time, also after you have died and come back. Not through a wall, not while you are down yourself
- [ ] Revive beside a dead bunker gunner: only the man gets up, no supplies spent
- [ ] Hold a grenade, press Escape, let go: it is thrown
- [ ] Throw a grenade or call a strike, die, wait for the deploy screen: the kill is still yours (feed, scoreboard, newspaper)
- [ ] Be shot with little health left: red flash, no healing sound. No sound on spawning
- [ ] A whole team deploys at once at the base: nobody inside anybody, nobody stuck
- [ ] Reload beside an ammo box: the count is right afterwards
- [ ] Jump under a roof: straight down again
- [ ] Throw two supply boxes quickly: "NEXT BOX IN 3s"
- [ ] Slot list: the gun's name, your own keys, flare gun with its seconds
- [ ] Leave a server at the end of a round (newspaper up, gas about) and join another: team screen comes up, you can deploy, no gas, no page, no old crosses
- [ ] HOST with a second copy of the game already hosting: it says the port is in use
- [ ] Bind a key that is taken: the two swap. Alt+Enter, then open and close the pause menu: the window stays
- [ ] Shoot over a helmet on the ground: the shot goes on

## Map and looks (2026-12-22)

- [ ] Walk in at the door of every kind of house and out at the other side
- [ ] Walk under the viaduct, not only through the middle of an arch; walk its ramps and its deck
- [ ] Canal and trenches: no dead-straight edges or square corners; you still only get out of the canal by its ramps
- [ ] Scouts of both sides wear a woollen cap under a hood of rags in their uniform's colours, also with the gas mask on, aiming, crouched and dead
- [ ] Headshot a scout and an officer: the cap flies off and lies there, the scout's hood stays on
- [ ] Shoot an arm, a leg, a foot of a man of either side (and of a bunker soldier): blood and a hit marker, three quarters of the damage; between his legs nothing
- [ ] Bandage at low health: +15 at once, then 15 more within 15 s, also under fire
- [ ] Bunker soldiers never headshot you: no helmet of yours comes off, no white flash
- [ ] Semi-auto within 50 m: two hits to the body, or one to the head, kill a man outright; at 50 to 100 m two hits down him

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
