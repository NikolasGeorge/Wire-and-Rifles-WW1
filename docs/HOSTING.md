# Hosting a game

One player hosts and everyone else joins them. The host's PC runs the game
server, so it should be the player with the best PC and connection.

Everyone needs **the same build**. A player on a different version is
turned away with a message saying which version the host has.

## Quick start

**Host**

1. Start the game, type your name and click **Host**. To keep strangers
   out, type a **Password** first and give it only to your friends.
2. Click **Show** next to "Friends type" to see your public IP, or **Copy**
   to put it on the clipboard. Send it to your friends.
3. First time only: forward the port and allow the firewall (below).

**Friends**

1. Start the game and type your name.
2. Paste the host's address into "Host's address", type the host's
   password if they set one, and press **Join** (or Enter).

An address can be an IP (`81.2.3.4`), an IP with a port (`81.2.3.4:7770`)
or a host name. Leave it empty to join a game on your own PC.

The game remembers your name, password and the last address you joined.

## Game modes

The host panel (Esc while hosting) has a **GAME MODE** switch:

- **Front Line** (the default): every point starts neutral. Each side has 2
  minutes to take its own trench, dig and build; nobody can go past his
  trench until then. Then the middle opens. Whoever takes the middle must hold it for 5 minutes (it starts
  again for the other side if it changes hands). Then they have 5 minutes
  to take the enemy's trench, which wins the round. If they fail, they
  must hold the middle again while the other side attacks it. Every death costs a ticket.
- **Conquest**: hold most of the objectives to drain the other team's
  tickets. The team with tickets left wins.
- **Attack and Secure**: one team attacks, the other defends. Only the
  objectives in the current sector can be taken; the rest are locked (shown
  faded with LOCKED). Take every point in the sector to unlock the next one
  and refill the clock. The attackers win by taking the last sector. The
  defenders win if the clock runs out, unless an attacker is still on a
  point (then it is overtime until the point falls or is cleared), or if the
  attackers run out of tickets. Defenders have no ticket limit. Teams swap
  sides every round.

Switching mode in warmup applies straight away; later it restarts the match.
A dedicated server takes `-mode front`, `-mode conquest` or `-mode attack`.

## Managing players

While hosting, free the cursor (Esc) to see the host panel. It lists
everyone connected with their team. **Kick**, then **Sure?**, removes a
player. A kicked player cannot rejoin for 10 minutes. The block is on their
internet address, so others in the same house are blocked for that time too.

Teams stay even on their own: a team that already has 2 more players than
the other is shown as FULL on the team screen, and the server refuses it.

## One-time setup for the host

The game uses **UDP port 7770**. Friends outside your house can only reach
you if your router passes that port to your PC.

### 1. Find your PC's local address

While hosting, the panel shows it under "Same house or VPN". It usually looks
like `192.168.1.23`.

To stop it changing after a reboot, give your PC a fixed address in the
router. Routers call this a "DHCP reservation" or "static lease".

### 2. Forward the port on your router

1. Open your router's admin page. It is usually `192.168.1.1` or
   `192.168.0.1`, and the login is often printed on a sticker on the router.
2. Find **Port Forwarding**. Some routers call it Virtual Server, NAT or
   Applications.
3. Add a rule:

   | Setting | Value |
   |---|---|
   | Protocol | UDP |
   | External port | 7770 |
   | Internal port | 7770 |
   | Internal IP / device | your PC's local address from step 1 |

4. Save. Some routers need a restart.

### 3. Allow the game through Windows Firewall

The first time you host, Windows asks whether to allow the game on the
network. Tick **Private networks**, and **Public networks** too if Windows
thinks your home network is public. Then click **Allow access**.

If you dismissed that prompt:

1. Open **Windows Security**, then **Firewall & network protection**, then
   **Allow an app through firewall**.
2. Click **Change settings**, find the game in the list (or use **Allow
   another app** to browse to its `.exe`), and tick both Private and Public.

Or run this once in an administrator PowerShell:

```powershell
New-NetFirewallRule -DisplayName "Wire and Warfare (UDP 7770)" -Direction Inbound -Protocol UDP -LocalPort 7770 -Action Allow
```

### 4. Test it

Ask a friend to join. Joining your own public IP from inside your house
often fails even when everything is set up, because many routers do not
loop traffic back. If you want to test alone, join from a laptop on a phone
hotspot.

## Running a dedicated server

A dedicated server is the game running in the background with no window and
no player of its own. Use one when the host wants to play on a different PC,
or to keep a game up between sessions. Port forwarding and the firewall work
the same as for a normal host.

Every build folder has two scripts:

- **StartServer.bat** starts the server. Open it in Notepad to change the
  settings on its last command line:

  | Option | Meaning | Default |
  |---|---|---|
  | `-port` | UDP port players connect to | 7770 |
  | `-maxplayers` | Most players at once | 32 |
  | `-minplayers` | Players needed before warmup ends | 2 |
  | `-password` | Players must type this to join (no spaces) | none |
  | `-mode` | `front` (Front Line), `conquest` or `attack` (Attack and Secure) | front |

- **StopServer.bat** stops it. Closing the StartServer window does not stop
  the server, because the server has no window of its own.

The server writes `server.log` next to the scripts, including chat and who
joined and left. Players join it like any host. To play on the same PC, start
the game normally and join with the address box empty.

Rounds run on their own: warmup until enough players join, then the normal
round cycle. A dedicated server has no host panel, so rounds cannot be
skipped or restarted by hand. Restart the server instead.

## Load testing with bots

Bots are computer players for testing how the game holds up with many
players, without needing that many people. They join like real players,
pick a team and class, run to objectives and shoot at enemies they can see.
They are there to make load, not to be good opponents.

Every build folder has **StartBots.bat** and **StopBots.bat**:

```text
StartBots.bat 6                     6 bots join a game on this PC
StartBots.bat 6 81.2.3.4            6 bots join another host
StartBots.bat 6 81.2.3.4 trench42   ... that has a password
```

Each bot is a full copy of the game running without a window, so it uses
about 300 MB of memory. A PC with a few GB free runs 10-20; for 30 bots,
spread them over a few PCs. Each bot writes `bot1.log`, `bot2.log` and so
on next to the scripts. **StopBots.bat** stops every bot started from that
folder. A bot whose version or password is refused stops by itself and says
why in its log.

While a test runs, the dedicated server writes a `[Stats]` line to
`server.log` every 30 seconds:

```text
[Stats] 20 players | frame avg 16.7 ms, p95 16.8, max 16.8, 0 over 50 ms | 30.0 ticks/s (target 30) | 84 MB | out 107.2 KB/s (5.4 per player), in 11.5 KB/s
```

A dedicated server runs at 60 frames a second, so a healthy server shows
about 16.7 ms per frame. The ticks per second should stay at the target. If
the ticks drop, or the p95 frame time climbs well past 17 ms, the server is
overloaded. On one PC, 20 bots left plenty of room (the line above). A normal
host can log the same line by starting the game with `-stats`.

`out` is what the server uploads. It grows faster than the player count,
because every player has to hear about every other player: about 110 KB/s
for 20 players, so plan on roughly 300 KB/s (about 3 Mbit/s of upload) for
32. Home connections with a slow upload are the usual limit for hosting a
big game.

## If port forwarding is not possible

Some internet providers share one public IP between many customers (called
CGNAT), and then no router setting can open a port. Signs:

- the WAN or Internet IP on your router's status page is different from the
  public IP the game shows, or
- the router's WAN IP starts with `100.64` to `100.127`, `10.`, `172.16` to
  `172.31`, or `192.168.`.

Other options:

- **Ask your provider** for a public IP. Some do it for free on request.
- **Use a free virtual LAN** such as Tailscale, ZeroTier or Radmin VPN.
  Everyone installs it and joins the same network. Friends then join the
  host's address on that network, which the game also lists under "Same
  house or VPN". No port forwarding is needed.

## Troubleshooting

| What you see | What to check |
|---|---|
| "Version mismatch: you have X, the host has Y" | Everyone needs the build the host has. Get the latest zip from the host. |
| "Couldn't reach ..." after a while | The host is hosting, the address is right, the port is forwarded to the right PC, and the firewall allows the game. |
| "This game has a password" or "Wrong password" | Type the host's password in the Password box (it is case sensitive). |
| "You were kicked from this game. Try again in a few minutes." | The host removed you. You can rejoin after 10 minutes. |
| "That address doesn't look right" | Type only the IP, or IP:port. No `http://`, no spaces. |
| "Couldn't reach ..." on a dedicated server | `server.log` says which port it listens on, and whether something else was already using it. |
| Joined, but very laggy | Hold Tab: the scoreboard shows everyone's ping. Over about 150 ms will feel bad. The host's own connection matters most. |
| The game closed or froze | Send the log (below). |

## Sending logs

When something goes wrong, press **F8** straight away. It saves a
screenshot and marks the moment in the log with where you were and what the
round was doing, so the problem is easy to find later.

Press **Esc**, then **OPEN LOG FOLDER**. Send `Player.log` with your report,
plus any `bug-....png` screenshots from F8.
If the game crashed, send `Player-prev.log` too: the game starts a fresh
`Player.log` every time it launches.

The folder is
`%USERPROFILE%\AppData\LocalLow\Wire and Rifles\Wire and Warfare WW1\`.
