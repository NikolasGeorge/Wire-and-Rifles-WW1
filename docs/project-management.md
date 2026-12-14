# Project management: Jira + GitHub

**Jira plans the work. GitHub holds the code and takes public reports.** The
two are joined by the Jira key: any branch, commit or PR that contains a key
such as `WAR-52` shows up on that ticket automatically.

- **Jira:** https://wire-and-rifles.atlassian.net, space **Wire and Rifles
  WW1**, key **`WAR`** (team-managed Scrum, Free plan)
- **GitHub:** https://github.com/NikolasGeorge/Wire-and-Rifles-WW1

| What | Where |
|---|---|
| Backlog, sprints, priorities, estimates | Jira |
| Epics and roadmap | Jira (see also [ROADMAP.md](ROADMAP.md)) |
| Releases | Jira versions, mirrored as GitHub Milestones with the same names |
| Code, branches, reviews, CI | GitHub |
| Bug reports and playtest feedback from outside the team | GitHub Issues (templates provided) |

---

## How the Jira space is set up

Already done, recorded here so it can be repeated or checked:

- **Space:** team-managed Scrum, key `WAR`. Board 1, first sprint `WAR Sprint 1`.
- **Releases** feature turned on (Space settings → Features), with four
  versions: `v0.2.0 Networking Stable`, `v0.3.0 Playtest 1`,
  `v0.4.0 Dedicated Server`, `v0.5.0 Attack and Secure`.
- **Priority** field added to Epic, Story, Task and Bug (Space settings →
  Work types → drag *Priority* from the side panel into the layout).
  Team-managed spaces leave it off by default.
- **Areas are labels**, not components: `area-networking`, `area-weapons`,
  `area-health`, `area-objectives`, `area-fortifications`, `area-terrain`,
  `area-characters`, `area-ui`, `area-tooling`. Other labels in use: `qa`,
  `playtest`, `design-decision`, `server-authority`, `spike`, `docs`.
- **Backlog** imported from [jira-backlog.csv](jira-backlog.csv): 7 epics and
  34 tickets. The CSV stays in the repo as the record of the original plan;
  Jira is the live copy from here on.

| Epic | Key |
|---|---|
| Networking stabilization | WAR-1 |
| Playtest 1 | WAR-3 |
| Dedicated server and 32-player scale | WAR-5 |
| Attack and Secure game mode | WAR-7 |
| Downed body and revive polish | WAR-9 |
| Reusable unit prefab | WAR-11 |
| Team workflow and tooling | WAR-13 |

### Importing the CSV into another Jira site

Only needed if the backlog ever has to be rebuilt somewhere else.

1. Jira → **Filters** → **View all issues** → **⋯** → **Import issues from
   CSV**, pick the target space, encoding UTF-8, delimiter comma.
2. Map: `Issue Id` → Issue ID, `Parent Id` → Parent, `Issue Type`,
   `Summary`, `Priority`, `Description` to the fields of the same name, both
   `Labels` columns → Labels, `Fix Version` → Fix versions. In a team-managed
   space map `Component` → Labels; in a company-managed one, → Components.
   Skip `Epic Name` unless Jira lists it.
3. If parent links don't come through, import the 7 epic rows first, then the
   rest with `Parent Id` replaced by the epic keys Jira assigned.

---

## Remaining one-time setup

### Connect GitHub to Jira (WAR-31)

1. Jira → **Apps** → **Explore more apps** → install **GitHub for Jira**
   (by Atlassian).
2. **Get started** → connect the GitHub account `NikolasGeorge` → allow access
   to `Wire-and-Rifles-WW1`.
3. Test it: push a branch called `feature/WAR-31-test`. Within a minute it
   should appear in the **Development** panel of WAR-31. Delete the branch
   afterwards.

Optional, **smart commits**: a commit message like
`WAR-23 Reset dug terrain on restart #comment fixed in TerrainDigManager`
adds a comment to the ticket, and `#done` moves it to Done. This only works
when the commit's author email matches the person's Jira account email.

### Create GitHub labels and milestones (WAR-33)

GitHub → **Actions** → **Sync labels and milestones** → **Run workflow**.

It reads [`.github/labels.json`](../.github/labels.json) and
[`.github/milestones.json`](../.github/milestones.json), creates what is
missing and updates what changed. It renames GitHub's default `bug`,
`enhancement` and `documentation` labels to their `type:` versions instead of
duplicating them, and never deletes anything. It also runs by itself whenever
those two files change on `main`.

### Protect `main` (WAR-35)

GitHub → **Settings** → **Rules** → **Rulesets** → **New branch ruleset**:

- Target: `main`
- Require a pull request before merging, 1 approval
- Require status checks to pass: `Tests (ubuntu-latest)`, `Tests (windows-latest)`
- Block force pushes

---

## Daily flow

1. **Pick a ticket** from the sprint in Jira and move it to *In Progress*.
2. **Branch** from `main` with the key in the name:
   `feature/WAR-52-attack-timer`, `fix/WAR-23-terrain-reset`.
3. **Commit** with the key first: `WAR-52 Add server-owned attack phase timer`.
4. **Open a PR** with the key in the title. The PR template asks how you
   tested it.
5. **Review**: one teammate approves, CI passes.
6. **Merge** (squash or merge commit — pick one as a team and stick to it).
   Move the ticket to *Done*.

## Triage of GitHub issues

New issues from the templates arrive labelled `status: needs-triage`. Once or
twice a week, someone on the team:

1. Reads the issue. If it can't be reproduced, label `status: needs-repro` and
   ask for detail.
2. Creates a Jira ticket (Bug or Story) with a link to the GitHub issue, and
   sets the area label, priority and fix version.
3. Comments the Jira key on the GitHub issue, swaps `status: needs-triage` for
   `status: tracked-in-jira`, and sets the GitHub milestone if one applies.
4. Closes the GitHub issue when the Jira ticket ships, with a note naming the
   version.

Playtest feedback forms are usually summarised into a few tickets rather than
one ticket per form.

### Reading attached logs

Drag a `Player.log`, `server.log` or `botN.log` onto
`tools/SummarizeLog.bat` (or run `tools/Summarize-Log.ps1 <file>`). It
prints, in order:

- every F8 bug marker block (time, version, round, player state, screenshot name)
- exceptions grouped by message, most frequent first
- rounds, results and Attack and Secure sector changes
- joins, refusals and kicks
- shots the server turned away, grouped by reason, and hits that passed only
  the loose 2.5 m rule (see docs/spikes/lag-compensation.md)
- movement corrections per player
- `[Stats]` lines: most players, worst frame times, lowest tick rate, memory

Start from the bug marker nearest the reported problem; the screenshot named
in it is in the same folder as the log.

## Mapping cheat sheet

| Jira | GitHub |
|---|---|
| Fix version `v0.2.0 Networking Stable` | Milestone `v0.2.0 Networking Stable` |
| Label `area-networking` | Label `area: networking` |
| Priority Highest / High / Medium / Low | Label `priority: P0` / `P1` / `P2` / `P3` |
| Work type Bug / Story / Task | Label `type: bug` / `type: feature` / `type: task` |
| Label `design-decision`, `server-authority` | Labels with the same names |
