## Jira ticket

WAR-

<!-- Put the key in the PR title too, e.g. "WAR-52 Add attack phase timer", so GitHub for Jira links it. -->

## What changed

## How I tested

- [ ] Compiles in Unity with no new Console errors or warnings
- [ ] `dotnet test Tests/WireAndRifles.Tests` passes (CI is green)
- [ ] Multiplayer Play Mode with a host and at least one client (gameplay or networking changes)
- [ ] Checked from the client's view, not only the host's
- [ ] Late join checked (changes to synced state)

## Server authority (networking changes only)

- [ ] Every new ServerRpc validates its inputs: finite numbers, range or distance, sender alive, team, rate
- [ ] Damage, tickets and objective state are only written on the server
- [ ] Visual-only effects run on clients (ObserversRpc or SyncVar callbacks)
- [ ] Byte-backed enums: new members appended at the end, never inserted

## Scenes and prefabs touched

<!-- List them, or write "none". Tell the team before merging scene changes. -->

## Screenshots or clips
