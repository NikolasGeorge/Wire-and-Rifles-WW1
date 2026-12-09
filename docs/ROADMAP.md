# Roadmap

Each milestone exists twice with the same name: as a **Fix Version** in Jira
and as a **Milestone** on GitHub. Jira holds the tickets; the GitHub milestone
collects the PRs and public issues that ship in it.

There are no dates here on purpose. Set them in Jira once the team has a feel
for its pace (after a sprint or two).

| Version | Goal | Jira epic |
|---|---|---|
| v0.1.0 | Playable single-player prototype, then networked listen server. **Released** (tag `v0.1.0`). | — |
| v0.2.0 Networking Stable | The merged build survives real sessions. | Networking stabilization, Team workflow and tooling |
| v0.3.0 Playtest 1 | Outsiders can download, host, join and give feedback. | Playtest 1 |
| v0.4.0 Dedicated Server | Headless server holding 32 players. | Dedicated server and 32-player scale |
| v0.5.0 Attack and Secure | A real game mode on top of the capture loop. | Attack and Secure game mode |
| Unscheduled | Polish that can slot in whenever there is room. | Downed body and revive polish, Reusable unit prefab |

## v0.2.0 Networking Stable

The networking work (phases 1–5 from the original plan, plus client-side
prediction and the source-review fixes) is merged into `main` but has not been
played hard.

- QA pass on the 18 source-review fixes in Multiplayer Play Mode
- No false movement-correction kicks under 150 ms latency and packet loss
- Fix: melee vs practice dummies online; dug terrain surviving a restart
- Decide: should barbed wire hurt downed players?
- Verify the terrain asset and the helmet pop-off work that came in with the merge
- Team setup: GitHub for Jira, labels and milestones, branch protection, Smart Merge

**Exit:** 8 players, listen server, 30 minutes, no desyncs, no false kicks, no
stuck states.

## v0.3.0 Playtest 1

- Repeatable Windows build with the version in the file name and in game
- Host/join menu a non-developer can use
- Hosting guide (UDP 7770 port forwarding, firewall)
- Version, FPS and ping overlay
- Log collection and a triage routine for the GitHub feedback form

**Exit:** two sessions with 8–12 outside players; all feedback triaged into
Jira within 48 hours.

## v0.4.0 Dedicated Server

- Built structures (ladders, floors) get collision on the server — required
  before a dedicated server can enforce movement checks
- Dedicated server build profile, command-line port and player count
- Audit of client-only code reachable on the server
- Bot clients, then a 32-player load test with profiling
- Spike: Fish-Net Pro lag compensation for hit registration

**Exit:** a dedicated server runs a full 32-player match within agreed tick
time and bandwidth limits.

## v0.5.0 Attack and Secure

- Attack phase timer and overtime
- Sequential sectors with locked captured points
- Spawns that move with the front
- Mode HUD and end-of-round scoreboard

**Exit:** a full attack from first sector to last (or defender hold) plays out
without manual intervention.

## Unscheduled

- Downed body clipping, wall push and ground snap tuning
- Revive UI polish
- Reusable animated unit prefab for dummies and future AI
