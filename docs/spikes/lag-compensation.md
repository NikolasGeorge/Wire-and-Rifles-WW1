# Spike: lag compensation for hit registration

Roadmap item: v0.4.0, "Spike: Fish-Net Pro lag compensation for hit
registration". Status: done; a free middle step is in the code.

## What we have

The shooter's client raycasts and reports the hit (`ServerReportFire` in
BoltActionRifle). The server cannot re-run that raycast, so it checks what it
can:

- finite numbers, alive shooter, ammo, fire rate, range
- the shot starts near the shooter's eyes
- no world geometry between shooter and impact (`ServerValidation.HasLineOfSight`)
- the impact is near the target

The last check used to compare against where the target is **now** on the
server, with a fixed 2.5 m allowance. That is loose for players with a good
connection (an aimbot can claim hits 2.5 m off) and can still be too tight for
a high-ping shooter hitting a sprinting target.

## What Fish-Net offers

The free Fish-Net 4.7.2 package ships the lag-compensation components
(`ColliderRollback`, `RollbackManager` in
`Assets/FishNet/Runtime/Plugins/ColliderRollback`), but every public method
has an empty body. They compile and do nothing. The working version is in
Fish-Net Pro.

With Pro, the server would:

1. receive a `PreciseTick` with the shot (`TimeManager.GetPreciseTick`),
2. call `RollbackManager.Rollback(tick, RollbackPhysicsType.Physics)` to put
   every player's hitboxes back where the shooter saw them,
3. raycast itself, then `RollbackManager.Return()`.

That removes trust in the client's target, hitbox and damage multiplier.
Setup: a `ColliderRollback` on the Player prefab listing the hitbox bones, a
`RollbackManager` on the NetworkManager with a bounding-box layer of its own.

## What was added instead (free)

`PositionHistory` (unit-tested): the server records every player's position
each network tick for about 1.5 s. A hit report is checked against where the
target was during the shooter's latency: their reported round trip
(scoreboard ping) plus 4 ticks of interpolation plus 0.1 s. The ping is
reported by the client itself, so it is capped at 400 ms (an unknown ping
counts as 400 ms too): a cheat claiming a huge ping cannot search further
back than about 0.63 s.

- Within `serverHitHistoryTolerance` (1.5 m, BoltActionRifle) of that recent
  path: accepted.
- Farther, but within 2.5 m of the target now: still accepted, and logged as
  `Hit accepted on the 2.5 m rule only`. Nothing is rejected that was
  accepted before. The loose 2.5 m applies to the current position only,
  never to the history.
- `strictHitHistory` (off by default) turns those away instead.
- Downed targets and practice dummies keep the old 2.5 m rule only.

Melee uses the same history, also never stricter than before.

## Next steps

1. Playtest with logs. Search `Player.log` / `server.log` for
   `2.5 m rule only`. If honest players never produce it, turn on
   **Strict Hit History** on the Player prefab's BoltActionRifle.
2. If hit registration feels wrong at playtest pings, or cheating shows up,
   price Fish-Net Pro. The hit path is already one call site
   (`ServerHitIsNearTarget`) plus the RPC, so swapping in rollback is a
   contained change: add a `PreciseTick` argument to `ServerReportFire`, roll
   back, raycast on the server, and keep the current checks as a fallback.
