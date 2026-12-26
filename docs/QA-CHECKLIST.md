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
- [ ] Howitzer, mortar strike and creeping barrage: once called, a line on the ground round the whole area till the last shell; blue for his side, red for the enemy (not the mortar strike's, he sees nothing of that); none for smoke, gas and flares
- [ ] Howitzer and creeping barrage: a thud and earth flying up, the shell sticks in the ground, half a second later it goes off there; time enough to duck or take two steps; whoever it lands on dies at the thud. Mortars go off as they land. On the bridge it lies on the deck, no earth
- [ ] **Mortar**: the first shell lands on the mark, 3 more close by; the enemy sees no signal
- [ ] **Smoke**: about 20 big clouds: a rough closed ring some 75 m wide and a few inside it, for about 30 s; it hurts only a man a shell lands on; you cannot see through one
- [ ] Smoke (grenade and shell) and gas run along trenches and into holes, go round houses and in at doors and windows, never through a wall or a roof
- [ ] **Gas**: the outline is a long box across the whole trench line wherever you mark along it; yellow-green gas creeps over it, along the trenches and into bunkers by the door, and a little past the box
- [ ] In gas without a mask: "GAS! [Q] PUT ON YOUR MASK", health runs out in about 5 s where it is thick, both sides alike; with the mask on, none
- [ ] Gas looks like soft, drifting billows: thin at its edge, no hard rim where it meets the ground, a wall or a man; wire, trees and the gun in your hands show no dots or outlines in front of it; also on the deploy map and in the film of a kill
- [ ] Smoke thrown in front of gas hides it, gas in front of smoke shows
- [ ] **Mist** over the whole map: a thin haze in the distance, nothing pale within 35 m, sky clear above; no dots, no rim round men, wire or the gun; still there in a BUILD (not only in the editor)
- [ ] Mist: men 100 m off are easy to see over the sights, 150 m through a scope; none on the deploy map, it comes in softly as the view flies down; pictures and film of a kill show the man
- [ ] Smoke and gas far off do not stand out oddly against the mist
- [ ] Medic, slot 2 on the deploy screen: Smoke Grenade or **Gas Grenade**, two a life; nobody else has it. A can with a red band and GAS on it, fuze up in the hand
- [ ] Gas grenade: no bang, a cloud about 10 m across that is gone after 15 s; kills an enemy who stays in it in about 6 s, does nothing to your own side, hurts you yourself; kill feed "Gas grenade"
- [ ] Gas grenade beside a bunker window or in a trench: runs along and in at the door, the men there put their masks on; a player who joins meanwhile sees it too
- [ ] **Q**: weapon goes down, both hands bring the mask up, eyes shut for a moment, two round glasses when they open; the same backwards to take it off; no shooting or item use meanwhile
- [ ] Others see the mask come out of the pouch, go on your face, and back; "AIR IS CLEAR" once it is
- [ ] Mask on: no aiming with any gun, scope, binoculars or periscope ("NO AIMING WITH THE MASK ON"), from the hip as without it; a machine gun can still be set up by holding aim; everything sounds dull; both gone as it comes off
- [ ] Revived in gas, or come in where there is some: the mask is on at once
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

## Machine guns

- [ ] Support, deploy screen: WEAPON has Lewis Gun, MG 08/15 and MG 42; the choice is kept for the next life
- [ ] MG 08/15 and MG 42: sights on the target when aimed (hold Left Alt to tune), same damage and rate of fire as the Lewis gun
- [ ] Reload of both, own view and seen by a second player: drum off and on again over the top; cover up, belt in, cover down
- [ ] Both on the back while the shovel is out; the Central bunker gunners have the MG 08/15

## Pistols

- [ ] Medic: MP 18 with 20 rounds and 60 in reserve, no bayonet and no charge (V); the left hand is on the wood just before the barrel, in both views, and back there after a reload
- [ ] Submachine guns (Medic and Assault): 600 rounds a minute on every computer (the Medic's 20 rounds are gone in 2 seconds), the machine guns as fast as ever (450); hold the trigger down on a joined player's screen: no "Shot rejected: fired faster" in the host's log; the recoil is a little less than that of a machine gun fired without setting it up, and short bursts can be held on a man at 20 m
- [ ] Officer: choose Service Pistol, M1911 or Mauser C96; same damage and rate of fire, sights on the crosshair, slide or bolt goes back with each shot
- [ ] Reload: M1911 a magazine from below, C96 a clip from above; holstered at the right hip for others

## Turning, landing, blinking (watch another player)

- [ ] Standing and turning slowly, then quickly, both ways: his feet stay put and follow in steps; aiming and crouched too, and the men in the bunkers
- [ ] Starting to walk out of a turn: no jerk in the legs
- [ ] Jumping down from something: his knees give as he lands
- [ ] Close up he has white cartoon eyes: they wander, blink, and look at you when you stand before him, now and then with one brow up; narrow with stern brows while he aims
- [ ] A shell, a grenade or a bullet close by: they go tall with a tiny pupil and the brows go up; he stares at where it burst, then glances worried at the nearest man, calm after 3 to 4 seconds; a hit narrows them under a hard frown for a moment
- [ ] Downed they are half shut with worried brows, dead they are a dark line; none of it shows through a gas mask

## Rats

- [ ] Now and then in the spawn trench (2 places a side, minutes apart): a rat runs along the foot of the boards from hole to hole; go up to it and it bolts

## Water in shell holes

- [ ] No man's land: dark rainwater in a few of the deepest holes (20 on the map), pale from far off; one walks through it, and it is gone where a shell bursts or somebody digs

## Behind the guns

- [ ] Empty shell cases in stacks and heaps behind the guns: none hangs over the ground, one can walk through every loose one, also the single shells in no man's land; stacks are solid

## Trench signs

- [ ] Eight arrow boards in the two spawn trenches: each points to its way to the front, is readable from the duckboards and hides nobody

## Grass

- [ ] Dead grass on the fields: it fits the ground, hides nobody, and the frame rate is as before (Options > Graphics > Grass switches it off; for everyone: Terrain > Ground Grass > Amount 0)
- [ ] Gone where one digs, a shell bursts or something is built

## Revived

- [ ] A revived man has a dressing round an arm or a thigh, seen by the others, until he dies; it fits while he runs, aims and crouches

## Own view

- [ ] Sprinting: the gun goes across him and is up again by the time he may shoot; no jump when he aims, reloads or swings right after
- [ ] Up a ladder and over an edge: his own hands go from rung to rung or lie on the edge, the gun is down; it comes up again when he stops

## Ladders and building, seen by a second player

- [ ] Going up and down a ladder: hands and feet on the rungs, rifle on the back; he stops or aims: rifle in his hands
- [ ] Off at the top, jumping off, and shot on the ladder: nothing stays bent
- [ ] Jumping: legs drawn up, no running in the air; over the edge of a trench: left hand on the edge, rifle in the right
- [ ] Holding F on a blueprint: his left hand works at it, in his own view too; back on the gun when he lets go

## Faces and the light railway

- [ ] British soldiers have English facial hair (side-whiskers, clipped, walrus, Kitchener, handlebar, thin), Germans German (Kaiser, Hindenburg, full, pointed and chin beards, whiskers); beards do not stick through gas masks or the elites' cloths
- [ ] Soldiers have faces, not all alike; nothing sticks through a gas mask; after a headshot the face is still there
- [ ] The railway behind both front trenches: walking over the track is smooth, one can walk round every wagon
- [ ] Dig or throw a grenade at the track: it goes down with the ground

## Dugout, bunkers, spawn trench

- [ ] Engineer, in a trench your side holds: DUGOUT in the build menu. Aimed at the rear trench wall it takes its place; at the wall towards the enemy: NOT ENOUGH EARTH HERE (ITS DOOR FACES THE ENEMY)
- [ ] Its door always points at the enemy, scroll and [ ] do not turn it; in a trench you dug yourself, at any angle, the blueprint slides to the nearest place that fits
- [ ] Refused with words: outside an objective, an objective that is not yours or is being fought over, a second one at the same objective, something in the way; a player who has one already: YOU ALREADY HAVE A DUGOUT (TEAR IT DOWN FIRST)
- [ ] Finished: stairs down to a room with a lantern, the ground over it whole; name over the door (A COY. H.Q. / A-KOMPANIE); on open ground steps lead down to it
- [ ] A roof goes from the doorway to the trench wall opposite and the other way round, always centred over the door; you walk in and out under it
- [ ] Trench walls snap on flush left and right of the doorway, against the earth, also when you aim at the earth itself
- [ ] The earth over it runs into the ground round it without an edge and has its paint, on grass, mud and in a trench; also after digging next to it
- [ ] The cloth goes aside when somebody walks through and hangs down to the knee otherwise; from the room you see the legs of a man outside
- [ ] Deploy map: small marker of its own with a doorway, never picked by itself. Picked: you stand in the room, looking to the stairs
- [ ] Marker says ENEMY CLOSE (an enemy within 9 m), GAS OR FIRE, FULL (4 men inside), POINT LOST, and opens again; it stays open while the point is only contested
- [ ] Digging and shells right over and beside it: the room is never laid open, no ditch before the door
- [ ] Bullets, axe, shells, and grenades outside or on top of it: no harm, no hit marker. One frag, stick or fire grenade that goes off in the room or on the lower half of the stairs (thrown by the enemy) blows it up; smoke and flare do not
- [ ] Blown up: whoever is inside dies ("Dugout" in the kill feed), the doorway is full of rubble, nobody gets in, no shot goes through; roofs, walls and earth round it stay; the marker says BLOWN UP
- [ ] Repair: hold F at it, COSTS 100 SUPPLIES (or NOT ENOUGH SUPPLIES), taken once as you begin; anyone of your side can go on with it; finished, the rubble is gone and it can be used
- [ ] Join late with a blown-up one: rubble in the door there too
- [ ] In the room: jump and walk under the rafters without bumping into them
- [ ] Pulled down with G: a hole is left and you can walk out of it; nobody falls through the map
- [ ] Hold G with somebody inside: SOMEBODY IS STILL DOWN THERE
- [ ] Join late with a dugout standing: door, stairs and room are there
- [ ] Next round of the same match: it still stands; new match: gone, ground whole
- [ ] Every bunker behind a trench is reached through a trench; the way gets narrower to the door, no place to stand beside it
- [ ] Spawn trench: nobody can fire along all of it; barricades can be walked round and are back every round; the steps look up the communication trenches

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
- [ ] Trench like the picture: dig 1.4 m in the open, trench walls along both sides (boards with sandbags between and on top; the face stands where you point, they snap end to end) and still two men pass each other, a fire step against the front one, duckboards. After a while a table, crates or a brew stand at the rear wall, never in the way
- [ ] Beside a house, a bunker, a wreck: 1 m deep and no further ("AS DEEP AS IT GOES HERE")
- [ ] A grenade 14 ft off: about 60 on flat ground; standing in a full foxhole about 40, crouched in it about 20 or less; crouched behind sandbags nothing, standing behind them about 20
- [ ] Stand at a finished trench wall while a grenade goes off behind or on top of it: about half the damage of the same one without a wall; at the map's old boards a fifth less. In the trench with you it hurts as before
- [ ] Grenades and shells on the enemy side of a trench wall: a slope of earth stays against the boards, never a bare wall. Someone who joins later sees the same ground
- [ ] Jump at the edge of a trench: he pulls himself over
- [ ] Next round of the same match: what was dug and built is still there; a new match: gone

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
- [ ] Shoot every gun: trigger moves; semi-auto bolt jerks back; the Lewis gun's round magazine turns with every shot; the pistol's toggle kicks up; the shotgun is pumped by the left hand after each shot
- [ ] Lewis gun (Support, both sides, and the bunker gunners): the bipod is folded under the barrel, down while aimed
- [ ] Muzzle flash stays on the barrel while running and turning; you see other players' too
- [ ] Wind up a grenade: it stays in front of you, not in your face
- [ ] Spawn at the base and at each point: you face the nearest objective to take
- [ ] Reload every gun: the left hand goes to the belt and brings something up
      (clip, magazine, shell), it goes into the gun, the bolt opens and shuts
- [ ] Trench shotgun, 3 or more shells: one hand trip per shell, each in the gun
      as the count goes up
- [ ] Lewis gun: at the hip both hands are on it; aimed, the front sight shows in the small ring and shots go there; reloading, the left hand lifts the round magazine off the top and puts a new one on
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
- [ ] Canal and trenches: no dead-straight edges or square corners; you still only get out of the canal by its ramps and its ends
- [ ] Spawn trench: out by the three ramps, by a ladder and by clambering; no gap behind the planks, nothing sticks through them
- [ ] Brook: walk through it anywhere, past the arches at the small village and the canal's head, over the road's bridge; lying in it you are hard to see
- [ ] Old boards (communication trenches and front line): aim a Trench Wall at them, the blueprint locks on and says REPLACE THE OLD WALL. In the front line the old one goes when the new one is finished and stays gone next round
- [ ] Finish a Trench Wall in a trench dug by hand: the gap behind it fills with earth, at the corners too; digging behind it leaves a slope against the boards
- [ ] Walk out of a hand-dug trench, a shell hole, the front trench and up the dirt behind a wall without jumping
- [ ] Mantle out of a trench and climb a ladder up and down: twice as fast as before, no snapping back online
- [ ] Fire steps meet in the corner of a trench; duckboards, fire steps and sandbags are refused on wire
- [ ] Sandbags aimed at a trench wall lie on top of it and stay there when you dig next to it; they come down when the wall is destroyed
- [ ] Roof: F on one wall, F on the other: it fits a narrow and a wide trench; wall to sandbags lies at a slope; X goes back one step
- [ ] Roof: refused on bare ground and longer than 6.5 m; the price goes up with the length
- [ ] Roof: iron poles stand at its corners and go into the walls; you and bullets go straight through them
- [ ] Sandbags break by halves: a grenade at one end takes only that half (about 1.5 m), the other stays; the half above a lost one falls down
- [ ] Half Sandbags in the build menu (5 supplies): an L by itself, its high end to the wall it is joined to; two that meet close up to a full wall; it snaps only within 0.4 m of the spot, along the top of a trench wall it goes where you aim (flush at the ends)
- [ ] Whole sandbags aimed at a gap: the blueprint is only the missing half (5 supplies); repair and tear-down work per half; two high at most
- [ ] The map's own sandbags break by halves and are whole again next round; a late joiner sees the same halves
- [ ] Two trench walls side by side: you can shoot (and be shot) through the gap between their sandbags; climbing over a wall works as before
- [ ] X while looking at a blueprint removes it, all supplies back; not on a finished piece, not on another man's unless you are an Engineer
- [ ] Dug trenches, shell holes and heaps have soft edges, no sharp ridges; a player who joins late sees and walks on the same ground
- [ ] Dig or blow a hole under a tree, a post, a fence, a wreck: it drops with the ground at once
- [ ] Dig beside the canal and the brook: no edge of the water to be seen, none floating at either end of the canal
- [ ] A ladder aimed at a trench wall, old boards or the floor just before them locks on straight, between two posts, and can be climbed
- [ ] Village: furniture stands only at blank walls; you can run through every street and alley without catching on anything
- [ ] No man's land rolls: no wire, fence, wreck or tree hangs in the air; the garrison still hits men on the way over
- [ ] Scouts of both sides wear their steel helmet with a camouflage net and strips of sacking on it, also with the gas mask on, aiming, crouched and dead; only the elite Scout has the hood of rags
- [ ] The German Officer wears a black Pickelhaube with a silver eagle and no spike, the British one his peaked cap; shot off, the woollen cap under it stays on; as an enemy its black and red do not turn garish, nor do the Scouts' nets
- [ ] Headshot a scout and an officer: helmet with its net, and cap, fly off and lie there
- [ ] Shoot an arm, a leg, a foot of a man of either side (and of a bunker soldier): blood and a hit marker, less damage than on the body (see "Arms and legs"); between his legs nothing
- [ ] Bandage at low health: 10 health a second for 10 s, also under fire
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

Loading spread over frames (23 December): 10 players at 1920x1080 take 6.6 ms a frame;
joining stops the picture for 0.33 s at worst (was 1.0 s).

- [ ] Join a running match: garrison men are at every bunker window, trench walls and wire are all there
- [ ] Host, and restart the round from the host panel at once: garrison men and map pieces still all there
- [ ] A new round: the old trench walls, wire and barricades are back by the time you deploy
- [ ] Slot list: counts, reload countdowns and the switch mark follow at once; health number too

64 players on the field (23 December, 21 connected, the rest run by the server): joining froze
for 25 s, now 1.5 s. Because of the change:

- [ ] A headshot still knocks the helmet off, it falls to the ground and nobody is shoved by it
- [ ] The helmet is back on after a revive
- [ ] Other players' bodies, weapons, kit and masks look as before; a downed teammate shows his marker and can be revived

Smoother for whoever joins (23 December): test as a client, not as the host.

- [ ] The objective circle and its percent move evenly while a point is taken, and jump at once to 0 in a new round
- [ ] The bar while you build moves evenly, and starts right when you go to another blueprint
- [ ] Health drops the moment you are hit; grenade counts at the throw; the downed clock runs to 0
- [ ] Others crouch, aim and go down without a delay

Men on the ground (23 December): only the own player is told to pass through them. Needs two
or more people:

- [ ] Walk over a downed teammate, a downed enemy and a dead man: nobody is blocked or lifted
- [ ] While you are down yourself, others walk over you without pushing you about
- [ ] After a revive he is solid again, for you and for others

Hit marker at once (23 December): as a joined player, best with some ping.

- [ ] Hitting an enemy shows a small mark at once; it becomes the usual one with the damage a moment later, without a blink
- [ ] A kill still turns red, with its sound; a headshot still has its own mark
- [ ] No mark for teammates, dead men, sandbags and men who have just spawned
- [ ] Shotgun and machine gun: one steady mark, no flicker

Own grenades at once (23 December): as a joined player, best with some ping.

- [ ] The grenade leaves the hand the moment you let go; only one is ever seen, and it lies there until it goes off
- [ ] One held almost to the end still flies and goes off right after
- [ ] Others see your grenades as before; smoke, gas and fire grenades too

Earth flies at once (23 December): as a joined player.

- [ ] Digging: clods fly up as the shovel or pickaxe comes down, the ground follows; filling: they fall onto the spot
- [ ] Never twice for one scoop; none on roads of planks, floors or where it says it cannot be dug
- [ ] Others digging nearby throw up earth too

Blueprints at once (23 December): as a joined Engineer, best with some ping.

- [ ] Pressing F leaves the blueprint standing there at once; it never blinks, jumps or stands there twice
- [ ] Sandbag halves, roofs (after the second press) and a wall in place of an old one too
- [ ] Two in quick succession: both stay

Tracers (23 December): the red line of every shot is gone.

- [ ] Your own bullet: a bright streak out to where it strikes, nothing in your face; the same while aimed and through the scope
- [ ] Every round of every gun has one, others' and the garrison's too; through the scope it is no thicker than without
- [ ] You can tell from the streaks where fire comes from, without a line that points at the man

After the match with two PCs (23 December, from 0.2.4):

- [ ] Engineer, B: every tile of the build menu has its picture (0.2.3 showed only names), as host and as joined player
- [ ] A dugout in the canal's bank: no water over its stairs or in its room; a board in the door holds it back
- [ ] High wire: no jumping over it, from the ground or off one row of sandbags; shots and grenades still go through and over
- [ ] Behind each front trench a wrecked tank with barrels, tins and a rope (x 56, z +/-175): stands on the ground, nobody gets stuck on it

Lighter big matches (23 December): nothing should look different.

- [ ] Turn round quickly, also while aimed: nobody stands stiff, is bent wrongly or has his gun beside his hand for a moment
- [ ] Shadows of men behind you are in motion
- [ ] The photograph and the film after a round: every man in them in a natural pose
- [ ] Digging and craters: seen at once, no flicker of the ground a moment later; far craters too
- [ ] Your health, spawn protection and the names over teammates are as before, also after dying and coming back
- [ ] Sandbags whose ground is dug away still sink with it
- [ ] The first shot, the first grenade and the first man to fall do not make the picture stop

Flares and boxes at once (23 December): as a joined player, best with some ping.

- [ ] Flare gun: the flare leaves the moment you click, one only; it still shows up enemies under it
- [ ] Ammo box, med box, toolbox: in the air at once, one only; where it lands the real one takes over without blinking
- [ ] Others see one flare and one box as before

No hitch when someone comes back, joining a full match (23 December):

- [ ] Round goes live with many players: everybody has his body within a second, nobody is a capsule or stays unseen
- [ ] Joining while men are down or dead: they lie there as they should
- [ ] Fallen men: nobody trips over them or shoves them, also when running past just as they fall; a grenade still throws them about

More Officers, longer cooldowns (23 December):

- [ ] One Officer on a side: cooldowns as ever (howitzer 240 s), no extra line in the B menu
- [ ] A second one comes in: both menus say "2 OFFICERS ON YOUR SIDE: YOUR COOLDOWNS +50%", and the next howitzer of either takes 360 s
- [ ] One of them calls a howitzer: the other's is still ready
- [ ] One of them comes back as another class or leaves: the line goes, the next call is back to normal

Distant guns and reloading (23 December):

- [ ] A teammate firing 100 m away is clearly heard, duller than one beside you; one across the map is faint
- [ ] Your own gun is still the loudest, also with machine guns firing all round
- [ ] Bolt action: open, clip, shut are heard as the hands do them; after a shot the bolt too
- [ ] Shotgun: the pump is heard after every shot, and each shell as it goes in
- [ ] Start a reload and sprint: it stops, the gun comes up at once, the ammo count is the old one
- [ ] Start a reload and switch to the shovel and back: not loaded, press R again
- [ ] Shotgun, break off after two shells: those two are in, and you can shoot them
- [ ] Watch another player do the same: his reload stops as well

Whistle and morphine (23 December):

- [ ] Officer, slot 4, left mouse: the whistle goes to the mouth and is heard; you and mates within 30 m get a WHISTLE chip beside your health and run faster for 30 s
- [ ] Then "OUT OF BREATH" for 90 s, longer with a second Officer on your side; dying does not shorten it
- [ ] Medic who took morphine: hold left mouse 2 s for yourself, right mouse 1 s for a mate close by; two a life. Faster and a quarter less hurt for 30 s
- [ ] The whistle sounds like a trench whistle, and not too loud

Deploy screen (23 December):

- [ ] Every class has its own sign; every item its picture; a click on a tile with CHANGE opens the list, a second one closes it
- [ ] Text readable and nothing overlapping at your resolution
- [ ] Clicking spawn markers on the map, CHANGE TEAM and DEPLOY as before

More guns and bayonets (23 December):

- [ ] Assault: Garand, K98k, Hunting Shotgun, MP 18, MP 40, Thompson, StG 44; Support: BAR; Engineer: K98k. Hands on the gun, sights on the middle when aimed, reload looks right
- [ ] The submachine guns: strong near, weak past 45 m (MP 18, MP 40, Thompson and StG 44 shoot alike)
- [ ] A bayonet on every two-handed gun except the Support's; not in the way while aiming; gone while the gun is slung

Bayonet charge (23 December): sprint with such a gun, then V.

- [ ] A yell, the blade levelled, a ring of dots round the crosshair that runs out in 3 s; turning is slow
- [ ] Meeting an enemy kills him at once, also a garrison man; then you stand for a moment
- [ ] Begun right in front of him: only 50 damage
- [ ] Missed: no sprint for 3 s, CHARGE IN counts 10 s. After a kill: ready at once
- [ ] Two at each other: the last to begin wins
- [ ] Others see and hear it; the yell is made up by the computer, so tell me if it sounds silly

Test range (24 December): start screen > Test range.

- [ ] You come in between two rows of elites, names and guns over their heads; F at one and you are him, with his gun in your hands and the mouse still captured
- [ ] The soldiers further off are always the other side's, show how far they are, and stand there again 3 s after they fell
- [ ] Esc > Another class or gun brings the deploy screen; every normal gun can be tried
- [ ] Disconnect, then Host: an ordinary game again

Elites (24 December): three wooden boxes: on the west bridge, and against the back wall in the middle of each spawn trench. Whoever stands at the one on the bridge is shot at by both village pillboxes. In the warm-up they are there at once; in a round after 90 s, and 180 s after one was taken. Hold F for 1 s.

- [ ] Every class becomes a better version of itself and keeps its own grenades and equipment
- [ ] Hit marker close by: elite Assault 50, Medic 26, Support 30, Officer 40, the last three as the normal guns do; box, drum and magazines come off and go back on while loading, also seen on others
- [ ] Assault (Trench Raider): Allied Howell Automatic (a Lee-Enfield with a finned barrel, curved magazine and two wooden grips; the left hand holds the front one, the sights are clear while aiming, bolt and cam go back with every shot), German Sturmgewehr 44 (wood grain, two tones of steel; the normal Assault's StG 44 is the plain one), 40 rounds, 500 a minute, quicker to load; 200 health, a club in slot 3 that kills in one blow and also digs
- [ ] Support (Sentry): Allied Huot (thick barrel tube, drum below), German MG 15 n.A. (long jacket with holes, drum at its left side, the bipod stays folded), 100 rounds, 500 a minute, steady at once; a headshot does no more than one to the body; slow, no gas mask
- [ ] Elite Support: the machine gun is held at the right hip, left hand on the handle on top, seen by others too (standing, crouched, walking, running, looking up and down, on a ladder, loading); the aim button zooms a little, keeps the crosshair and makes it a little tighter, "STEADY" while standing still = less kick, the crosshair gets no tighter; arm and gun stay low on the right, clear of the crosshair, also when firing, crouching and running, and come up to be loaded; the stock does not come through his hip plates in a way one notices
- [ ] Elite Support: German with the Farina helmet, mask and spike, British with the English visor; only black behind the openings, no eyes; Union Jack / Iron Cross painted on shoulders and helmet sides, near and far; a gas mask cannot be put on; the helmet flies off alone, the mask stays
- [ ] Elite Medics have the short visor with holes under the rim, a white surgeon's mask with loops round the ears, a small red cross at the side; gone while the gas mask is on, back afterwards; shot off, it goes with the helmet
- [ ] Engineer (Flame Trooper): flamethrower, fire and gas do nothing to him, builds and digs half as fast again; 300 health
- [ ] Scout (Tank Hunter): the anti-tank rifle with a scope, one hit downs, six times its damage to walls; 200 health
- [ ] Officer (Infiltrator): Allied Mars (its long barrel runs back with every shot), German Steyr M1912/P16 (its slide does): hold the trigger and it goes on firing, 16 rounds; call-ins and whistle in half the time; the British one has a slouch hat with the left side pinned up, the German a Pickelhaube; 200 health. The German: cape, eye patch and scar. The British one: shirt and tie, polished belt and cross strap, three stars on each cuff, a monocle on a cord, no scar, no coat
- [ ] German elites have a dark steel spike on helmet or hood, longest on the Support, then Assault, Engineer, Medic, Scout (the Officer's is on a Pickelhaube with an eagle, over the Scouts' woollen cap, which stays on); shot off, the helmet takes it along; it does not stick through roofs or bunker ceilings in a way that gives them away
- [ ] The elite Assault of both sides has two stick grenades upside down behind each shoulder, handles up, and two low belts with one Mills bomb (British) or stick grenade (German) on each hip; they do not come through his gun, helmet, arms or legs while aiming, running, crouched or on a ladder, and lie with him when he is dead
- [ ] The elite Support has three steel plates on each thigh; they go with his legs as he runs, crouches and climbs, and do not come through his coat or the plates over his belly
- [ ] Walking up to an elite from 25 m: at about 15 m his gear changes to the detailed one without a jump to be noticed; spikes, coloured lenses and red piping are there from afar too; the Flame Trooper's cloak still swings with his legs from afar; his flamethrower and the elite Scout's anti-tank rifle change the same way, and in first person they look as ever
- [ ] Germans' lenses are dark red: gas masks, the Raider's and Tank Hunter's goggles, the Flame Trooper's mask; the British ones are green with a hint of blue, the monocle too
- [ ] Medic (Field Surgeon): Allied Automatico M1918 (magazine on top: he looks past it on the left; the hand lifts it off upwards), German Hellriegel 1915 (thick jacket with a hose, drum below), 30 rounds, 600 a minute, no bayonet; revives in 1 second, bandages never run out; 300 health
- [ ] Flame Trooper's cloak: flies out behind him as he sprints, lies on the ground as he crouches, nothing of his legs or arms comes through it, also dead and on a ladder
- [ ] Flame Trooper keeping still for 2 s: cloak and hood take on what is behind him, patch by patch, for each player as he sees him; walking round him it goes with one's view without jumping; half of it as he creeps crouched; his own colours at once when he walks, fires, goes down or dies; at his most hidden it is still cloth (folds, seams, scorched hem), and the tank, mask, gun and legs are to be seen
- [ ] The same through a sniper's scope, in smoke, and with something in front of him (a wall before him is not painted on him)
- [ ] Others see the outfit at once, also on a man who joined later; gas mask on = goggles and cloth away
- [ ] Killed or downed as an elite: the outfit stays on the body; back as an ordinary man after the next deploy
- [ ] Are they too strong, or gone too soon? All numbers are in EliteRules.cs

Officer's sword (24 December): slot 3 on the deploy screen, in place of the shovel.

- [ ] Digs and fills exactly like the shovel; one blow takes 100 health
- [ ] British: straight, steel guard. German: a little bent, brass guard
- [ ] Others see it in the scabbard at his left hip while he holds something else, and the scabbard empty while he has it in hand
- [ ] In your own hand: carried, raised and brought down with one hand, nothing in the way of the crosshair
- [ ] As the elite Officer you keep it

Guns, bodies and fire (24 December):

- [ ] Test range: no elite wears his first helmet, cap or pouches under his own; also after becoming one, and after Another class or gun
- [ ] Tank Hunter reloading: the bolt comes right back, the chamber is open and empty, the round goes into it, the bolt shuts over it
- [ ] Elite Officers reloading: the magazine that comes out of the pistol is as long as the grip, a round at its top
- [ ] The Howell has no bipod; both Trench Raiders have a thin bayonet, also in the charge; the charge makes no yell
- [ ] Watching others: with any long gun the butt lies against the shoulder or before the chest, not in it; aiming up and down, crouched, walking, loading, bolting; the left hand is on the gun
- [ ] Bunker men aim out of their windows; no gun or arm comes through the wall
- [ ] Fire close past a bunker man: he steps back from the window, gun down, head down, ducks at each round, comes up just before he shoots and goes back; a few seconds after you stop he is up again. His gun never fires while it is lowered; also as a joined player
- [ ] Only the window you fire at is pinned, not the one beside it
- [ ] Toolbox within 3.5 m of a living bunker man of your side: the prompt offers a Sentry (gunner, 120 supplies) or a Trench Raider (rifleman, 60); after 2.5 s he wears the armour and has his side's elite gun (Huot / MG 15, Howell / StG 44), for everyone, also for who joins later; his gun and arms do not go through the wall
- [ ] The Sentry at the window holds his gun at the shoulder, left hand under the fore-end; the Raider fires bursts of 2 or 3 (4 or 5 beside an ammo box) and works no bolt; both guns have their own sound
- [ ] An elite bunker man: the Raider takes four rifle rounds to the body, two to the head, the Sentry six wherever they hit; one grenade, a charge or two blows of a shovel from behind are as good as on anybody; a med box heals him all the way; dead, his body keeps the armour and the next man at the post is an ordinary one; so are all of them after a round
- [ ] No prompt for an elite, without a toolbox or with the enemy's; a dead post comes first in the prompt
- [ ] Ammo box thrown into a bunker: its machine gun fires bursts of 8 to 12 with the usual pauses, the last rounds of each going wide; its riflemen shoot faster
- [ ] Crouch still at 80 m before a bunker: about 3 s before it shoots, running about 1 s; the soldier's head turns to you first
- [ ] Duck behind cover: the machine gun puts a burst on that spot and the rifles stay on it; come out there again and they shoot at once, a few metres on and you have a moment
- [ ] Bunker men step back and load: rifles after 5 shots, the machine gun after 47; Trench Raiders and Sentries with their own guns and magazines, heard close by
- [ ] Two or three of you before one bunker: its men shoot at different ones
- [ ] A grenade by the window: they duck away until it has gone off; shoot one of them and the others stop for a second
- [ ] Run up behind a bunker with nobody in front of it: one of them turns to look; crouch and nobody does
- [ ] Flank a bunker: the head turns first, then one soldier comes round with the gun down, not all of them at once
- [ ] Engineer (nobody else), slot 2 on the deploy screen: Incendiary Grenade x2 or Bundle Grenade x1; out of a satchel he gets one bundle at a time. Thrown much shorter than a frag (about 15 m at best), bursts like a mortar shell with a large crater; the trench wall it lies at is gone, the next one stands; wire within about 4 m is gone
- [ ] Bundle grenade thrown into an enemy dugout blows it up; held too long it kills you; beside an ammo crate the next one comes after a minute
- [ ] As a joined player: the bundle leaves your hand at once and flies the same way others see it
- [ ] Support, slot 4 or 5 on the deploy screen: Trench Mortar. Left mouse sets it down and you are at it; the click that set it down fires nothing
- [ ] At the mortar you see your own hands and the ground before you; the mouse only looks about; left/right keys turn it, forward/back tip the tube, sprint = quickly; nothing on the ground marks where a bomb will fall
- [ ] Right mouse: the map with 10 m squares; the pencil tells TURN and metres, left mouse puts a cross (3 at most, again on it = gone), they stay on the card at the right; no soldiers on it
- [ ] Dial the TURN of a cross and the tube for its metres out of the table: the bomb lands near it, carried off by the wind (2 to 14 m); 6 to 9 s in the air
- [ ] Wind: the objective flags point the way it blows, limp when it is light, and so does the mortar's smoke; bombs go that way. The next bomb with the same numbers lands by the last one; after a minute or two it has changed
- [ ] Spotter: look through field glasses or the periscope, left mouse: a yellow marker stands on that spot with its distance, for everybody of your side, and does not follow the men there; the enemy sees nothing. A new one takes the old one's place
- [ ] Officer picking a spot for his guns (B): the left mouse calls them down and puts no marker there
- [ ] Gunner: "A SPOTTER HAS MARKED A TARGET"; Reload turns and tips the mortar by itself, the dials go yellow, "ON THE MARK: FIRE"; turning it by hand stops that; Reload again = the next mark
- [ ] Turning the mortar alone is slow (4 degrees a second, 10 s for 40), tapping the key quickly is no faster; set down anew it says NOT FIRM YET for 4 s
- [ ] A mate walks up to a manned mortar: "HELP AT THE MORTAR"; Interact, his hands are at it; the gunner reads FASTER WITH <name>, turns three times as fast and has a bomb every 0.9 s in place of 2. He leaves by walking off, Interact, sprint, jump or left mouse, and can shoot at once
- [ ] Only one helper at a mortar; he is let go when the gunner leaves it or falls; not offered at an enemy's
- [ ] On the mortar's map (right mouse) the markers of the spotters are yellow dots; the pencil on one: "CLICK = FIRE AT IT"; a click turns and tips the mortar and fires one bomb by itself, another click the next as soon as it is loaded; turning it by hand calls it off. A click elsewhere pencils a cross as before
- [ ] One spotter: the bomb is about half as far off as without; a second one on the same spot (PIN POINT, filled marker): every bomb right on it, also in a strong wind
- [ ] The spotter reads SPOTTED NAME +100 for each man it brings down; dead, his mark is gone within a second
- [ ] Set the mortar down twice in the same place: TURN and the TUBE column of the table have other numbers each time, and laid by the new ones the bomb still goes to the pencilled spot
- [ ] A mortar throws a few metres off besides the wind: corrected by the first bomb, the second is within a few metres; at another target 80 m away, or set down anew, it is off differently
- [ ] A fire grenade beside an enemy ladder, fire step or duckboards: gone by the time it is out; a trench wall stands; sandbags and wire hardly touched. The flamethrower held on an enemy trench wall has it down in about 6 s
- [ ] Take an elite kit: 100 health like everybody, no armour bar; a rifle's round to the body takes 17 (Tank Hunter 35), to the head twice that; bandages, medic, med box and rest fill it, a revive all of it
- [ ] A shovel from the front does 12 to an elite, from behind 70; a bayonet charge kills him; once he is down he is finished like anybody
- [ ] Fire, grenades and shells hurt an elite as they do anybody, a bunker's elites too; the Flame Trooper is not hurt by burning ground
- [ ] The Tank Hunter's rifle: one round to the body downs any elite, the head kills him
- [ ] The Tank Hunter's rifle from the hip misses most men at 10 m; through the scope it is as true as before
- [ ] A shell that hits an elite directly kills him; a Sentry on morphine only goes down
- [ ] What is built, half (resistant), as it is, or double (weak), the number at the crosshair shows it: bullets half on sandbags, trench walls, wire, iron roofs; axe double on sandbags, wood, wire (one blow for any wire or wood); fire double on wood and trench walls, half on sandbags, wire and iron
- [ ] A fire grenade right at an enemy mortar destroys it; wire stands one, not two
- [ ] The Tankgewehr does less to sandbags and trench walls than before (it counts as a bullet) but still shoots through cover
- [ ] As a joined player: the flags fly the same way as at the host's, and bombs burst where they are seen to come down
- [ ] Two mates: one watches and says left, right, short or over, the other lays it again and hits
- [ ] One bomb, then "NEXT BOMB IN" counts down from 10 s (4.5 with a helper, also if he comes in the middle of it; 45 after yours was destroyed); it keeps the way it was laid
- [ ] Dying, or setting it down again, does not fill it up; F leaves it and mans it again; a second one replaces the first
- [ ] Not under a roof, not on a steep bank, not at the enemy's spawn, not before the middle opens: it says why
- [ ] A flare over the enemy: the marks over them tell the metres, turn it that way and look up the table
- [ ] As the enemy: a thump and a puff of smoke where it stands, the bomb whistles as it comes down; one blow of the axe, four of the shovel or a grenade destroy it (bullets go through it)
- [ ] Killed by an enemy's mortar (or bled out from it): the deploy map shows it in red for 8 s, "THIS MORTAR KILLED YOU"; not after your own bomb, a rifle or the Officer's guns, and the spawn markers can still be clicked
- [ ] Behind a finished trench wall a bomb does half the damage, under a roof or in a dugout next to none
- [ ] As a joined player, and seen by another: he crouches behind it with both hands at it, the tube turns and tips with his aim, the next bomb is put on
- [ ] Killed, downed or a gas mask on at the mortar: your own view is back at once
- [ ] A bunker's machine gun firing past you: edges dark, then your aim drifts and your gun shoots worse; behind cover it is gone in half a second
- [ ] A headshot from the bolt-action throws a man further than the semi-auto, the anti-tank rifle furthest, a submachine gun only a little
- [ ] Standing in a fire grenade's fire kills in about 5 s; running through it hurts as before; the flamethrower does as much as before
- [ ] On fire yourself: flames at the lower edge and sides, glowing edges, shaking, roar; the middle of the view stays clear; all of it is gone when it is out
- [ ] Another man on fire: flames and smoke over him, he turns dark; out again he has his colours back; dead he burns on and stays black; brought round he has his colours back
- [ ] Bunker men burn the same, and the next man at the post is not black
- [ ] Fire of the Allies is yellow with a little blue at its foot, that of the Central Powers orange: fire grenade, flamethrower, burning men, your own view when alight

Found by reading (24 December, evening):

- [ ] As a joined player, take an elite kit in the middle of loading: the new gun is full, and as many shots count as the magazine holds
- [ ] The film after a round, if a Flame Trooper made the last kill: flames come out of the lance, and the man burns
- [ ] The film after a round, if it was a bayonet charge of your own: the bayonet is levelled and goes in
- [ ] The film shows a Flame Trooper with his mask on
- [ ] A fire or flamethrower on the far side of the map is not to be heard; close by it is as loud as before
- [ ] The line above the slot list is whole: on opening an elite box ("FLAME TROOPER: BUILDS FASTER, ..."), with somebody's whistle, with morphine from a teammate
- [ ] Staying out of bounds or a blown-up dugout kills an elite Support with morphine in him too; a direct hit by a shell (575 damage) kills him too; with morphine in him he goes down instead
- [ ] Kill feed: a long name, "Scoped Bolt-Action (6x)" and another long name stand on one line
- [ ] At an elite box with something to build or repair beside it: holding F only opens the box, one prompt at a time; with a blueprint in hand F places it and the box waits
- [ ] A key of your own on V or 6 from before: it still does only that; Esc > Options shows the new action without a key

Gun balance (24 December; the numbers: node tools/Balance/balance.js):

- [ ] Semi-auto: two body hits down a man but do not kill him outright; a teammate can revive him
- [ ] Shotgun: one aimed shot downs a man at 10 m, two at 20 m; a submachine gun beats it from about 15 m on
- [ ] Machine gun close by: four hits to down a man, slower than a submachine gun; set up it climbs clearly less than before and stays on a man at 75 m
- [ ] Pistols fire as fast as you click, up to five a second; the elite Officer's is still 400 a minute
- [ ] Bunker soldiers do the same damage as those guns: a little less than before within 50 m
- [ ] Flame Trooper: a man within 5 m is down in about half a second, at 10 m in about one; one elite against three men at once loses
- [ ] Elite Support: the crosshair is clearly wider than a normal machine gunner's, standing still and aiming too; deadly in a trench, wasteful at 50 m

New gear (24 December, night):

- [ ] Scout, key 6: the trench periscope. Right mouse from inside a trench shows what is over the edge, head down; the wheel zooms 1.5x to 4x; under a roof it goes up no further than the roof
- [ ] Going down or dying while looking through it: the view is where the body lies, not under the ground
- [ ] Assault: the sawn-off can be picked. Close by it kills at once with both barrels, at 20 m it does next to nothing; no bayonet on it
- [ ] Ammo pouch (Assault): one small pouch, khaki or brown leather by side; in your own view the clips stand out of it
- [ ] Ammo box, med box and toolbox: carried and thrown shut, open once they lie on the ground; the toolbox is an open tray. Bullets on them sound of wood
- [ ] Bandage, medic's dressing, axe, both binoculars, flare pistol, whistle, syringe: no finger goes through them, own view and other players'
- [ ] The same boxes, axe and field glasses hang on Medic, Engineer, Scout and Officer
- [ ] Another player lifts his binoculars: cartoon eyes on the lenses that look about and blink. Esc > Options > Gameplay > The Funny off: plain glass at once
- [ ] Deploy screen: every item has its picture

Weapons in the new finish, whiskers (24 December, late):

- [ ] Every gun in your own view: wood grain and worn steel, nothing floating beside it, hands and sights where they were
- [ ] Reload each kind once (bolt action, pump gun, submachine gun, Lewis, pistol): bolt, magazine, pump and trigger still move, and what was put on them moves along
- [ ] Both shotguns: no rail on top; the pump gun has a ringed wooden pump and the left hand slides with it
- [ ] The same guns with other players, in their hands and slung on the back; from 15 m on they look the same, only plainer
- [ ] Grenades (Mills, stick, smoke, flare), club, pickaxe, shovel, swords and bayonets: in hand, thrown and on the belt
- [ ] No soldier is clean-shaven, garrison men included; elites with a mask have no hair poking through it

Nature (24 December, late):

- [ ] Brook: runs east, the light streaks follow its bends; one sees the mud at its edge, dark where it is deep
- [ ] Canal: stands nearly still; no pale line round the gun when it is held in front of the water
- [ ] A dugout in the canal or brook bank: still no water on its stairs
- [ ] Trees: roots in the ground, not in the air on slopes; twigs move a little, trunks do not
- [ ] Shooting at a trunk, and walking against one: as before (roots, twigs and leaves are not solid)
- [ ] A tree, a stump and a log at the edge of a shell hole or a dig go down with the ground
- [ ] Trees with leaves only behind the front trenches; now and then a leaf comes down
- [ ] Digging or building takes away reeds, brambles, clods and leaves there too; a new match puts them back
- [ ] Nobody lying or crouching in reeds or brambles is hidden
- [ ] Options > Graphics > Grass off: all that grows and lies on the ground is gone, the trees stay
- [ ] Low spots shine a little, no white glare towards the sun

Flamethrower (24 December, night; the Test Range has him):

- [ ] The flame is thin at the lance and a wide cloud at its end; a man at 14 m is alight though the middle of it goes past him
- [ ] Whoever is touched burns on for 5 s, garrison men and downed-at-once men too, and the ground under him burns
- [ ] Fire stays on the ground for 6 s, creeps along a trench and in at a door, never through a wall
- [ ] Being near the flame: the screen shakes and blurs at once, behind sandbags too; behind his back nothing
- [ ] Right mouse: he zooms, a flame swells at the lance, the crosshair closes; sparks = ready. Let go = shot, tank 25 less, one hit to the body downs at up to 45 m
- [ ] Let go too early, sprint, reload, open a menu or press left mouse: no shot, no fuel lost. With less than 25 it only zooms
- [ ] The same with Toggle ADS on: still held, not toggled
- [ ] A joined player: his shots are not refused ("not charged for long enough" in the server's log)
- [ ] Bayonet under the lance, each side its own; V while sprinting charges with it
- [ ] Other guns with a bayonet: the flash comes out of the barrel, not off the blade
- [ ] Many pools at once: frame rate, and the roar of the fire is not too loud


The 30 points (25 December):

- [ ] Deploy screen: icons chevron, cross, three rounds, scope, wrench, star; nobody has more than two pieces of equipment, no key 6; no gun of the next war in any list; British get the Lee-Enfield and the scoped Springfield, Germans the Gewehr 98 with and without scope
- [ ] Assault starts with the bolt action, Engineer with the trench shotgun, Officer has only his sword on key 3
- [ ] Assault of either side: Mondragón M1908 in the list with its picture; sights on the target when aimed, the handle at its right jerks back with every shot, the straight magazine comes out and goes in, bayonet under the barrel; the same seen on another player, and on his back
- [ ] Bolt actions down with one hit on the chest or belly, to 100 m (scoped 200); arms and legs take 75. Other guns: the whole trunk alike, arms and legs nine tenths. Buckshot the same everywhere, a head a little more
- [ ] Magazines: Lewis 47, MG 08/15 200, BAR 20, Lee-Enfield 10, Boss and sawn-off 2, P08 8, C96 10; a reload with rounds left takes another time than an empty one, the same as a joined player (no shot turned down right after it)
- [ ] Recoil: a burst climbs and the view comes down again after it, but not below where it was if you pulled it down yourself; the crosshair opens as a submachine gun fires; a machine gun's jumps open with the first round of a burst and closes over the next few. Set up, a machine gun kicks a quarter as much and firing no longer opens its spread, the first round neither, but it is no more accurate than its best when not set up
- [ ] A shotgun with its muzzle at him kills outright, no downed state (trench shotgun, Boss, sawn-off); a few metres on he only goes down
- [ ] Trench shotgun pumps in time with its faster shots, in your own view and on another player
- [ ] Elites of both sides shoot alike and all go on firing: Howell and StG 44 20 rounds, Mars and Steyr 16, Automatico and Hellriegel 60, Huot and MG 15 100
- [ ] Boss and sawn-off: a click fires one barrel at once; held down, the second follows right behind it and the view kicks once, after both; with one shell left it is an ordinary shot. As a joined player too
- [ ] Shotgun at the head from 5 m: kills outright where the chest often only downs
- [ ] A medal under the kill line: OVERKILL for one blow of 150 or more that kills (shotgun at his chest, bolt action to the head, a shell), EXECUTED for finishing a man who has been down a second; none for the burst that downed him
- [ ] Elites' helmets, masks and hoods count as headshots all over and do full extra damage, but none on the Sentry
- [ ] Empty the magazine: the gun loads itself; stop it by sprinting, click: it starts again
- [ ] A joined player walks up to a Medic, a Support and an Engineer of his side and presses F: bandage (10 a second for 10 s), a clip, two grenades (over the limit too, once a minute); not from an enemy, not through a wall
- [ ] Ammo crate: one grenade every 20 s
- [ ] Flare over the enemy: his class icon and how far he is over his head; Medics alone see the marks over downed mates
- [ ] Flares from pistol, grenade and strike: a burning tin, own side faint orange, enemy strong red, at 100 m still to be seen
- [ ] Anti-tank rifle: hardly climbs; hits a man behind sandbags, a trench wall or a house wall, not behind a bunker or the ground; the wall takes damage; also as a joined player
- [ ] Elite Officer: silencer, no flash, quiet, hardly heard at 40 m; both hands and the magazine sit right while loading
- [ ] Shoot at the edge of the Flame Trooper's cloak, at his tank and at the Sentry's shoulder plates: hit marker each time, also as a joined player
- [ ] Elites in gas: Assault, Medic and Officer put on their own mask with Q and others see it; the Engineer's is always on (round glasses, dull sound, he can still charge a shot); the Scout is unhurt and sees and aims as ever; the Support has none: "YOU HAVE NO MASK, GET OUT", and he dies of it
- [ ] Flame Trooper in his side's own cloak, mask brown (British) or grey (German); elite Scout with net and strips, crouched, running and dead too
- [ ] Sentry seen by others: left arm nearly straight, hand on the handle, walking, crouched and looking down

How the guns and his steps feel (25 December, after 0.2.11; Test Range):

- [ ] Every gun: the view goes up and comes down smoothly with a shot, the gun itself jumps back and settles; in a long burst over the sights they stay near the middle
- [ ] Aiming: gun and zoom arrive together, no creeping at the end; let go half way = back without a jump
- [ ] Scoped rifles and the Tankgewehr: the rifle comes up to the eye, a short dark, then the scope; let go = out of it at once; no gun seen through the scope
- [ ] Bolt action: a click just before the bolt is shut fires as it shuts; a click while loading or running on does nothing later
- [ ] Out of a run the gun is up again when it can fire
- [ ] Jumping, landing, falling into a trench: his head goes down with it; steps are felt more at a run; going sideways leans a little; not too much of any
- [ ] Crouch, periscope, ladder, over an edge, going down and being revived: his eyes end at the right height
- [ ] Gas mask on while aiming, switching to the shovel while aiming, opening the pause menu while aiming: the zoom is back to normal
- [ ] F9 shows 3.5 walking, 6 sprinting, 2.5 crouched, and walking while aiming 2.5 with pistols, 2.3 shotguns and submachine guns, 2 rifles, 1.8 scoped, 1.6 machine guns and Tankgewehr (no elite, whistle or morphine); other players' feet do not skate at any of them
- [ ] Sprint works forward and diagonally forward; straight sideways or backwards he walks, also with toggle sprint
- [ ] Tapping left and right: he no longer turns round at once; setting off and stopping feel weighty, not like ice; sliding along walls and round corners he does not hang
- [ ] Jump at one row of sandbags at a run, at a walk and from standing: over it, left hand on it, most of the run kept; two high, end on, sideways and backwards = an ordinary jump
- [ ] The same seen by others: hand on the bags, legs drawn up, lands without a jerk; high wire right behind the bags still stops him
- [ ] Bayonet charge into a man: he stands at once, does not slide through him
- [ ] Enemy and bunker rounds that just miss snap past on the side they pass; own side's do not; not too loud against the guns
- [ ] V with every kind of thing in hand (gun, grenade, bandage, binoculars): one blow with the tool, then back to it; never digs; seen by others with the full wind-up. Sprinting with a bayonet = charge; while that is not ready = a blow
- [ ] Bringing down a player: one line under the crosshair with DOWNED, KILLED or HEADSHOT, name and points; two quickly = points together; nothing for bunker men
- [ ] Flags at A, B and C: come down and go up with the circle on the HUD, bare pole while neutral; nobody is stuck on a pole; same for a late joiner
- [ ] Fire a machine gun just past a player in the open: his edges go dark and his ears ring from the first rounds; after about a second (54%) his aim drifts slowly, without a jerk, and his gun shoots worse; the middle of his screen stays sharp
- [ ] Pinned and aiming: a bolt action strays up to 0.5 degrees and kicks harder, a machine gun's burst spreads twice as much; the drift can be held against with the mouse; also through a scope
- [ ] One rifle or one submachine gun shooting past him: dark edges at most, his aim and gun are as ever
- [ ] Two of them at once (rifles, semi-autos, submachine guns, also mixed), three if he aims over a trench wall: within a second or two his aim drifts and his gun shoots worse
- [ ] Rounds more than 2.2 m from his head (over it, or at his mate beside him): nothing
- [ ] Aiming over a trench wall he can be pinned too, it only takes longer
- [ ] Ducking out of the gunner's sight clears it in about half a second, also with the gun still firing; not against the flamethrower
- [ ] A mate brings down a man you had pinned: "SUPPRESSED name +50" for you, the kill line for him; nothing if you got him yourself
