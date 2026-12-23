using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using UnityEngine;

// One man who fell in a live round. Who he was comes from the seed
// (SoldierNames).
[System.Serializable]
public struct FallenSoldier
{
    public int Round;
    public Vector3 Position;
    public Team Team;
    public PlayerClass Class;
    public int Seed;
    public string PlayerName;

    public Soldier Soldier => SoldierNames.Get(Team, Class, Seed);
}

// The fallen of this match: the server writes down every full death in a live
// round, synced to everyone. When a round ends their names pass down either
// side of the scoreboard; from the next round on a cross stands where each
// fell (FallenCrosses). A new match starts with none.
public partial class TeamTicketManager
{
    private const int MaxFallen = 96;

    private readonly SyncList<FallenSoldier> syncFallen = new SyncList<FallenSoldier>();

    public IReadOnlyList<FallenSoldier> Fallen => syncFallen.Collection;

    // ---- Server ----

    public void ServerRecordFallen(Vector3 position, Team team, PlayerClass playerClass, int seed, string playerName)
    {
        if (!IsServerInitialized || !RoundRules.CountsTickets(CurrentPhase))
        {
            return;
        }

        if (syncFallen.Count >= MaxFallen)
        {
            syncFallen.RemoveAt(0);
        }

        syncFallen.Add(new FallenSoldier
        {
            Round = roundNumber,
            Position = position,
            Team = team,
            Class = playerClass,
            Seed = seed,
            PlayerName = playerName
        });
    }

    // Before a pre-round. A new match forgets everyone; a replayed round
    // forgets the men who fell in it.
    private void ServerClearFallen(bool newMatch, int replayedRound)
    {
        for (int i = syncFallen.Count - 1; i >= 0; i--)
        {
            if (newMatch || syncFallen[i].Round == replayedRound)
            {
                syncFallen.RemoveAt(i);
            }
        }
    }

    // ---- Clients ----

    public override void OnStartClient()
    {
        base.OnStartClient();
        OnTicketsChanged?.Invoke();

        if (!FrontAmbience.Headless && GetComponent<FallenCrosses>() == null)
        {
            gameObject.AddComponent<FallenCrosses>();
        }

        if (!FrontAmbience.Headless && GetComponent<Newspaper>() == null)
        {
            gameObject.AddComponent<Newspaper>();
            gameObject.AddComponent<KillPhotos>();
            gameObject.AddComponent<SoldierTracks>();
        }
    }

    // For the newspaper: the scoreboard's deaths, or the roll of the fallen
    // when it knows more (a player who left takes his row with him).
    public int DeathsThisRound
    {
        get
        {
            int deaths = 0;
            int written = 0;

            foreach (PlayerScore score in syncScores.Values)
            {
                deaths += score.Deaths;
            }

            foreach (FallenSoldier fallen in syncFallen)
            {
                written += fallen.Round == RoundNumber ? 1 : 0;
            }

            return Mathf.Max(deaths, written);
        }
    }

    public bool TryGetScore(int clientId, out PlayerScore score) => syncScores.TryGetValue(clientId, out score);

    private GUIStyle rollTitleStyle;
    private GUIStyle rollStyle;
    private float rollStartedAt;
    private bool rollShown;

    private const float RollRowHeight = 25f;
    private const float RollRowsPerSecond = 1.6f;
    private const float RollMinWidth = 300f;

    // While a round's result is up: its dead, Allied down the left of the
    // scoreboard and Central down the right.
    private void DrawRollOfFallen()
    {
        if (!RoundRules.IsRoundDecided(CurrentPhase))
        {
            rollShown = false;
            return;
        }

        if (!rollShown)
        {
            rollShown = true;
            rollStartedAt = Time.unscaledTime;
        }

        const float scoreboard = 460f * 2f + 24f;
        float side = (GuiScale.Width - scoreboard) * 0.5f;

        if (side < RollMinWidth)
        {
            return;
        }

        if (rollStyle == null)
        {
            rollTitleStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 });
            rollStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, clipping = TextClipping.Clip });
        }

        DrawRollColumn(Team.AlliedPowers, 0f, side);
        DrawRollColumn(Team.CentralPowers, GuiScale.Width - side, side);
    }

    private readonly List<FallenSoldier> rollScratch = new List<FallenSoldier>();

    private void DrawRollColumn(Team team, float x, float width)
    {
        rollScratch.Clear();

        foreach (FallenSoldier fallen in syncFallen)
        {
            if (fallen.Team == team && fallen.Round == RoundNumber)
            {
                rollScratch.Add(fallen);
            }
        }

        if (rollScratch.Count == 0)
        {
            return;
        }

        float fade = Mathf.Clamp01((Time.unscaledTime - rollStartedAt - 0.6f) / 1f);
        float top = GuiScale.Height * 0.3f + 172f;
        Color ink = new Color(0.93f, 0.89f, 0.8f, 0.95f * fade);

        DrawShadowedLabel(new Rect(x, top, width, 28f), rollScratch.Count == 1 ? "ONE MAN FELL" : rollScratch.Count + " MEN FELL",
            rollTitleStyle, new Color(ColorForTeam(team).r, ColorForTeam(team).g, ColorForTeam(team).b, 0.95f * fade));

        Rect window = new Rect(x, top + 36f, width, GuiScale.Height - top - 36f - 190f);
        int visible = Mathf.Max(1, Mathf.FloorToInt(window.height / RollRowHeight));
        float overflow = Mathf.Max(0, rollScratch.Count - visible);
        float scrolled = Mathf.Clamp((Time.unscaledTime - rollStartedAt - 2.5f) * RollRowsPerSecond, 0f, overflow);

        GUI.BeginGroup(window);

        for (int i = 0; i < rollScratch.Count; i++)
        {
            float y = (i - scrolled) * RollRowHeight;

            if (y < -RollRowHeight || y > window.height)
            {
                continue;
            }

            // Names come and go at the edges instead of being cut.
            Color line = ink;
            line.a *= Mathf.Clamp01(1f + y / RollRowHeight) * Mathf.Clamp01((window.height - y) / RollRowHeight);
            DrawShadowedLabel(new Rect(0f, y, width, RollRowHeight), rollScratch[i].Soldier.ShortLine, rollStyle, line);
        }

        GUI.EndGroup();
    }
}
