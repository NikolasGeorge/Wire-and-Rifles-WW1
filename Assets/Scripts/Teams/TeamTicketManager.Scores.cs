using System.Collections.Generic;
using System.Text;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

// Scoreboard and kill feed.
//
// The server keeps one row per player (kills, deaths, revives, captures),
// synced to everyone. Stats only count in a live round and start again each
// round; rows leave when the player disconnects. Hold Tab to see it; it also
// shows under the result banner when a round ends.
//
// Deaths are reported by PlayerNetworkHealth with whoever last hurt the
// player (see ServerNoteAttacker there), so a bleedout after being downed
// still credits the player who downed them. Every death goes to the kill
// feed, warmup included.
public partial class TeamTicketManager
{
    private readonly SyncDictionary<int, PlayerScore> syncScores = new SyncDictionary<int, PlayerScore>();

    private struct KillFeedEntry
    {
        public KillReport Report;
        public float ShownAt;
    }

    private const int KillFeedMaxEntries = 5;
    private const float KillFeedSeconds = 7f;

    private readonly List<KillFeedEntry> killFeed = new List<KillFeedEntry>();

    private GUIStyle feedStyle;
    private GUIStyle boardTitleStyle;
    private GUIStyle boardHeaderStyle;
    private GUIStyle boardRowStyle;
    private GUIStyle boardNumberStyle;
    private GUIStyle boardSummaryStyle;

    private static readonly Color FriendlyColor = new Color(0.45f, 0.68f, 1f);
    private static readonly Color EnemyColor = new Color(1f, 0.42f, 0.35f);

    // ---- Server ----

    private void ServerStartScores()
    {
        syncScores.Clear();

        ServerManager.OnRemoteConnectionState -= OnRemoteConnectionStateForScores;
        ServerManager.OnRemoteConnectionState += OnRemoteConnectionStateForScores;
    }

    public override void OnStopServer()
    {
        base.OnStopServer();

        if (ServerManager != null)
        {
            ServerManager.OnRemoteConnectionState -= OnRemoteConnectionStateForScores;
        }
    }

    private void OnRemoteConnectionStateForScores(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
        {
            syncScores.Remove(connection.ClientId);
        }
    }

    // Called each time a player spawns, so the row follows name and team
    // changes. Stats carry over.
    public void ServerTrackPlayer(int clientId, string playerName, Team team)
    {
        if (!IsServerInitialized || clientId < 0)
        {
            return;
        }

        PlayerScore score = syncScores.TryGetValue(clientId, out PlayerScore existing) ? existing : new PlayerScore();
        score.ClientId = clientId;
        score.Name = playerName;
        score.Team = team;
        score.IsHost = ServerManager.Clients.TryGetValue(clientId, out NetworkConnection connection) && connection.IsLocalClient;
        syncScores[clientId] = score;
    }

    // ---- Ping ----
    // Fish-Net only measures round trip on the client, so each client
    // reports its own every few seconds for the scoreboard.

    private const float PingReportSeconds = 3f;
    private float nextPingReportTime;

    private void ClientTickPingReport()
    {
        if (!IsClientInitialized || IsServerInitialized || Time.unscaledTime < nextPingReportTime)
        {
            return;
        }

        nextPingReportTime = Time.unscaledTime + PingReportSeconds;
        ServerReportPing((int)Mathf.Min(TimeManager.RoundTripTime, 9999));
    }

    [ServerRpc(RequireOwnership = false)]
    private void ServerReportPing(int ping, NetworkConnection sender = null)
    {
        if (sender == null || !syncScores.TryGetValue(sender.ClientId, out PlayerScore score))
        {
            return;
        }

        ping = Mathf.Clamp(ping, 0, 9999);

        // Small wobbles are not worth a sync to every client.
        if (Mathf.Abs(score.Ping - ping) < 5)
        {
            return;
        }

        score.Ping = ping;
        syncScores[sender.ClientId] = score;
    }

    // Players on a team by their last spawn, on any machine. Used by the team
    // picker to show sizes and which team is full.
    public int CountTeam(Team team, int excludeClientId)
    {
        int count = 0;

        foreach (PlayerScore score in syncScores.Values)
        {
            if (score.Team == team && score.ClientId != excludeClientId)
            {
                count++;
            }
        }

        return count;
    }

    // The team a connected player last spawned on, kept while they are dead
    // or choosing a class. Neutral if they have not spawned yet.
    public Team ServerGetTeam(int clientId)
    {
        return IsServerInitialized && syncScores.TryGetValue(clientId, out PlayerScore score) ? score.Team : Team.Neutral;
    }

    // The round trip a client last reported, in ms. The host plays on the
    // server and reports 1 (it sees the world with no network delay); 0 means
    // not known yet.
    public int ServerGetPing(int clientId)
    {
        if (!IsServerInitialized || !syncScores.TryGetValue(clientId, out PlayerScore score))
        {
            return 0;
        }

        return score.IsHost ? 1 : score.Ping;
    }

    public void ServerRecordDeath(KillReport report)
    {
        if (!IsServerInitialized)
        {
            return;
        }

        if (RoundRules.CountsTickets(CurrentPhase))
        {
            ScoreRules.ApplyDeath(syncScores, report);
        }

        ObserversKillFeed(report);
    }

    public void ServerRecordRevive(int clientId)
    {
        ServerAddStat(clientId, revive: true);
    }

    public void ServerRecordCapture(int clientId)
    {
        ServerAddStat(clientId, revive: false);
    }

    private void ServerAddStat(int clientId, bool revive)
    {
        if (!IsServerInitialized || !RoundRules.CountsTickets(CurrentPhase)
            || !syncScores.TryGetValue(clientId, out PlayerScore score))
        {
            return;
        }

        if (revive)
        {
            score.Revives++;
        }
        else
        {
            score.Captures++;
        }

        syncScores[clientId] = score;
    }

    // New round: same players and teams, numbers back to zero.
    private void ServerClearScores()
    {
        foreach (int clientId in new List<int>(syncScores.Keys))
        {
            syncScores[clientId] = ScoreRules.Cleared(syncScores[clientId]);
        }
    }

    [ObserversRpc]
    private void ObserversKillFeed(KillReport report)
    {
        killFeed.Add(new KillFeedEntry { Report = report, ShownAt = Time.unscaledTime });

        while (killFeed.Count > KillFeedMaxEntries)
        {
            killFeed.RemoveAt(0);
        }
    }

    // ---- HUD ----

    private void EnsureScoreStyles()
    {
        if (feedStyle != null)
        {
            return;
        }

        feedStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = 14,
            fontStyle = FontStyle.Bold,
            richText = true,
            wordWrap = false
        };

        boardTitleStyle = GuiFonts.Heading(new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold });
        boardHeaderStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        boardHeaderStyle.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
        boardRowStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, clipping = TextClipping.Clip };
        boardNumberStyle = new GUIStyle(boardRowStyle) { alignment = TextAnchor.MiddleCenter };
        boardSummaryStyle = new GUIStyle(boardRowStyle) { alignment = TextAnchor.MiddleRight, fontSize = 12 };
        boardSummaryStyle.normal.textColor = new Color(1f, 1f, 1f, 0.75f);
    }

    private Color ColorForTeam(Team team)
    {
        if (team == Team.Neutral || ClassSelectHud.LastKnownTeam == Team.Neutral)
        {
            return team == Team.AlliedPowers ? AlliedColor : team == Team.CentralPowers ? CentralColor : Color.white;
        }

        return team == ClassSelectHud.LastKnownTeam ? FriendlyColor : EnemyColor;
    }

    private static string Colored(string text, Color color)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }

    // Top-right list of recent deaths.
    private void DrawKillFeed()
    {
        float now = Time.unscaledTime;
        killFeed.RemoveAll(entry => now - entry.ShownAt > KillFeedSeconds);

        if (killFeed.Count == 0)
        {
            return;
        }

        EnsureScoreStyles();

        float width = 640f; // two long names and a gun's
        float x = GuiScale.Width - width - 16f;
        float y = 70f;

        foreach (KillFeedEntry entry in killFeed)
        {
            string line = DescribeDeath(entry.Report);
            float age = now - entry.ShownAt;
            float alpha = Mathf.Clamp01((KillFeedSeconds - age) / 1f);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.8f * alpha);
            GUI.Label(new Rect(x + 1f, y + 1f, width, 22f), StripColor(line), feedStyle);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(x, y, width, 22f), line, feedStyle);
            GUI.color = previous;

            y += 22f;
        }
    }

    private string DescribeDeath(KillReport report)
    {
        string victim = Colored(report.VictimName ?? PlayerNameRules.Fallback, ColorForTeam(report.VictimTeam));
        string method = string.IsNullOrEmpty(report.Method) ? "" : "  [" + report.Method + "]  ";

        if (ScoreRules.HasKiller(report))
        {
            string killer = Colored(report.KillerName ?? PlayerNameRules.Fallback, ColorForTeam(report.KillerTeam));
            string suffix = ScoreRules.IsTeamKill(report) ? "  (teamkill)" : "";
            return killer + method + victim + suffix;
        }

        return ScoreRules.IsSuicide(report) ? victim + method : method.TrimStart() + victim;
    }

    // Plain copy of a rich-text line, for the drop shadow.
    private static string StripColor(string richText)
    {
        StringBuilder builder = new StringBuilder(richText.Length);
        bool inTag = false;

        foreach (char c in richText)
        {
            if (c == '<')
            {
                inTag = true;
            }
            else if (c == '>')
            {
                inTag = false;
            }
            else if (!inTag)
            {
                builder.Append(c);
            }
        }

        return builder.ToString();
    }

    private bool ShouldShowScoreboard()
    {
        if (RoundRules.IsRoundDecided(CurrentPhase))
        {
            return true;
        }

        return Keyboard.current != null && Keyboard.current.tabKey.isPressed && !PauseMenu.IsOpen && !ChatBox.IsTyping;
    }

    // Two columns, Allied left and Central right. Under the result banner at
    // round end, near the top while Tab is held.
    private void DrawScoreboard()
    {
        if (!ShouldShowScoreboard())
        {
            return;
        }

        EnsureScoreStyles();

        const float columnWidth = 460f;
        const float gap = 24f;
        float left = (GuiScale.Width - columnWidth * 2f - gap) * 0.5f;
        // Held Tab: below the objective markers and their percentages.
        float top = RoundRules.IsRoundDecided(CurrentPhase) ? GuiScale.Height * 0.3f + 172f : 250f;

        int localClientId = IsClientInitialized ? ClientManager.Connection.ClientId : -1;

        DrawTeamColumn(Team.AlliedPowers, "ALLIED POWERS", left, top, columnWidth, localClientId);
        DrawTeamColumn(Team.CentralPowers, "CENTRAL POWERS", left + columnWidth + gap, top, columnWidth, localClientId);
    }

    private void DrawTeamColumn(Team team, string title, float x, float y, float width, int localClientId)
    {
        List<PlayerScore> rows = ScoreRules.SortedTeam(syncScores.Values, team);

        const float rowHeight = 22f;
        float height = 58f + Mathf.Max(1, rows.Count) * rowHeight + 6f;

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.72f);
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = ColorForTeam(team);
        GUI.DrawTexture(new Rect(x, y, width, 3f), Texture2D.whiteTexture);
        GUI.color = previous;

        boardTitleStyle.normal.textColor = ColorForTeam(team);
        GUI.Label(new Rect(x + 10f, y + 6f, width - 20f, 24f), title, boardTitleStyle);

        // Attack and Secure: role first; defenders have no ticket count.
        string role = RoleLabel(team);
        string summary = (role.Length > 0 ? role + "    " : "") + (PaysTickets(team) ? "Tickets " + GetTickets(team) : "");
        summary = summary.TrimEnd();

        if (FortificationManager.Instance != null)
        {
            summary += "    Supplies " + FortificationManager.Instance.GetSupplies(team);
        }

        GUI.Label(new Rect(x + 10f, y + 6f, width - 20f, 24f), summary, boardSummaryStyle);

        float nameWidth = width - 20f - 5f * 50f;
        float headerY = y + 32f;
        DrawNumberHeader("K", x + 10f + nameWidth, headerY);
        DrawNumberHeader("D", x + 10f + nameWidth + 50f, headerY);
        DrawNumberHeader("REV", x + 10f + nameWidth + 100f, headerY);
        DrawNumberHeader("CAP", x + 10f + nameWidth + 150f, headerY);
        DrawNumberHeader("PING", x + 10f + nameWidth + 200f, headerY);

        float rowY = y + 56f;

        if (rows.Count == 0)
        {
            boardRowStyle.normal.textColor = new Color(1f, 1f, 1f, 0.45f);
            GUI.Label(new Rect(x + 10f, rowY, width - 20f, rowHeight), "No players yet", boardRowStyle);
            return;
        }

        foreach (PlayerScore row in rows)
        {
            bool isLocal = localClientId >= 0 && row.ClientId == localClientId;

            if (isLocal)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.12f);
                GUI.DrawTexture(new Rect(x + 4f, rowY, width - 8f, rowHeight), Texture2D.whiteTexture);
                GUI.color = previous;
            }

            Color textColor = isLocal ? new Color(1f, 0.92f, 0.55f) : Color.white;
            boardRowStyle.normal.textColor = textColor;
            boardNumberStyle.normal.textColor = textColor;

            GUI.Label(new Rect(x + 10f, rowY, nameWidth, rowHeight), row.Name ?? PlayerNameRules.Fallback, boardRowStyle);
            GUI.Label(new Rect(x + 10f + nameWidth, rowY, 50f, rowHeight), row.Kills.ToString(), boardNumberStyle);
            GUI.Label(new Rect(x + 10f + nameWidth + 50f, rowY, 50f, rowHeight), row.Deaths.ToString(), boardNumberStyle);
            GUI.Label(new Rect(x + 10f + nameWidth + 100f, rowY, 50f, rowHeight), row.Revives.ToString(), boardNumberStyle);
            GUI.Label(new Rect(x + 10f + nameWidth + 150f, rowY, 50f, rowHeight), row.Captures.ToString(), boardNumberStyle);

            boardNumberStyle.normal.textColor = row.IsHost ? textColor : PerformanceOverlay.PingColor(row.Ping);
            GUI.Label(new Rect(x + 10f + nameWidth + 200f, rowY, 50f, rowHeight), row.IsHost ? "HOST" : row.Ping.ToString(), boardNumberStyle);

            rowY += rowHeight;
        }
    }

    private void DrawNumberHeader(string text, float x, float y)
    {
        GUI.Label(new Rect(x, y, 50f, 20f), text, boardHeaderStyle);
    }
}
