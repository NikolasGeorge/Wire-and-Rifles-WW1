using FishNet.Connection;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Round and match flow, driven by the server and replicated to every client.
//
//   Warmup     Free play until minPlayersToStart are connected. Nothing costs
//              tickets. Then the world resets and the first PreRound starts.
//   PreRound   Everyone is on the deploy screen. DEPLOY means "ready": the
//              client spawns itself the moment the round goes live, so both
//              teams go in together.
//   Live       The round. Tickets, bleed and captures count. With a time
//              limit, the team with more tickets wins at 0:00.
//   RoundOver  Result banner for restartDelay seconds, then the world resets
//              (players, objectives, fortifications, dug terrain, tickets)
//              and the next PreRound starts.
//   MatchOver  A team reached roundsToWinMatch. Banner for matchOverDelay
//              seconds, then a fresh match from round 1.
//
// Offline (no server running) the phase stays Live and the old single-round
// behavior applies.
public partial class TeamTicketManager
{
    [Header("Rounds")]
    [Tooltip("Players that must be connected before the first round starts. Until then the server is in warmup: " +
        "free play, no tickets lost. 1 starts as soon as the host is in.")]
    public int minPlayersToStart = 2;

    [Tooltip("Seconds on the deploy screen before each round. Players who press DEPLOY (READY) during it all spawn " +
        "together at zero. 0 skips the countdown.")]
    public float preRoundSeconds = 10f;

    [Tooltip("Round length in minutes. At 0:00 the team with more tickets wins; level tickets is a draw. " +
        "0 = no time limit, the round only ends on tickets.")]
    public float roundTimeLimitMinutes = 15f;

    [Tooltip("Round wins needed to take the match. 2 = best of three. 1 = every round is its own match.")]
    public int roundsToWinMatch = 2;

    [Tooltip("Seconds the match result stays up before a fresh match starts. 0 keeps it up for good.")]
    public float matchOverDelay = 20f;

    public static RoundPhase Phase => Instance != null ? Instance.CurrentPhase : RoundPhase.Live;

    public static bool CaptureAllowed => !IsMatchOver && RoundRules.AllowsCapture(Phase);

    public static bool SpawnAllowed => !IsMatchOver && RoundRules.AllowsSpawn(Phase);

    // Server-written; remote clients read the synced copies through the
    // properties below. Same split as the ticket counts.
    private readonly SyncVar<RoundPhase> syncPhase = new SyncVar<RoundPhase>();
    private readonly SyncVar<int> syncPhaseSeconds = new SyncVar<int>();
    private readonly SyncVar<int> syncRoundNumber = new SyncVar<int>();
    private readonly SyncVar<int> syncAlliedRoundWins = new SyncVar<int>();
    private readonly SyncVar<int> syncCentralRoundWins = new SyncVar<int>();
    private readonly SyncVar<RoundEndReason> syncEndReason = new SyncVar<RoundEndReason>();
    private readonly SyncVar<int> syncConnectedPlayers = new SyncVar<int>();

    private RoundPhase phase = RoundPhase.Live;
    private float phaseTimer;
    private int roundNumber = 1;
    private int alliedRoundWins;
    private int centralRoundWins;
    private RoundEndReason endReason;
    private int connectedPlayers;

    public RoundPhase CurrentPhase => IsRemoteClientOnly ? syncPhase.Value : phase;

    // Whole seconds left in the current phase: the pre-round countdown, the
    // round clock, or the wait before the next round / match.
    public int PhaseSecondsRemaining => IsRemoteClientOnly ? syncPhaseSeconds.Value : RoundRules.WholeSecondsLeft(phaseTimer);

    public int RoundNumber => IsRemoteClientOnly ? syncRoundNumber.Value : roundNumber;
    public int AlliedRoundWins => IsRemoteClientOnly ? syncAlliedRoundWins.Value : alliedRoundWins;
    public int CentralRoundWins => IsRemoteClientOnly ? syncCentralRoundWins.Value : centralRoundWins;
    public RoundEndReason LastEndReason => IsRemoteClientOnly ? syncEndReason.Value : endReason;
    public int ConnectedPlayers => IsRemoteClientOnly ? syncConnectedPlayers.Value : connectedPlayers;

    private GUIStyle statusTitleStyle;
    private GUIStyle statusSubStyle;
    private GUIStyle resultStyle;
    private GUIStyle resultSubStyle;

    private static readonly Color AlliedColor = new Color(0.35f, 0.55f, 1f);
    private static readonly Color CentralColor = new Color(1f, 0.3f, 0.25f);
    private static readonly Color DrawColor = new Color(0.85f, 0.85f, 0.85f);

    // ---- Server flow ----

    // A new server always starts a fresh match in warmup, even if this scene
    // object already played one (disconnect and re-host without a reload).
    private void ServerBeginMatchFlow()
    {
        roundNumber = 1;
        alliedRoundWins = 0;
        centralRoundWins = 0;
        endReason = RoundEndReason.None;
        ServerSyncScore();

        // Warmup is free play in any mode; the attack starts with round 1.
        attacker = Team.Neutral;
        ServerSyncAttackState();
        ServerClearFrontLine();
        frontWarmupSet = false;

        ServerSetPhase(RoundPhase.Warmup, 0f);
    }

    // Not those still at the door: one with another version or the wrong
    // password is about to be turned away.
    private int CountLetIn()
    {
        int count = 0;

        foreach (NetworkConnection client in ServerManager.Clients.Values)
        {
            if (client.IsAuthenticated)
            {
                count++;
            }
        }

        return count;
    }

    private void ServerTickRoundFlow()
    {
        switch (phase)
        {
            case RoundPhase.Warmup:
                connectedPlayers = CountLetIn();
                syncConnectedPlayers.Value = connectedPlayers;
                ServerTickFrontWarmup();

                if (!TestRange.On && RoundRules.HasEnoughPlayers(connectedPlayers, minPlayersToStart))
                {
                    ServerStartPreRound(true);
                }

                break;

            case RoundPhase.PreRound:
                if (TickPhaseTimer())
                {
                    ServerGoLive();
                }

                break;

            case RoundPhase.Live:
                if (IsAttackRound)
                {
                    ServerTickAttackRound();
                }
                else if (IsFrontRound)
                {
                    ServerTickFrontLine();
                }
                else if (roundTimeLimitMinutes > 0f && TickPhaseTimer())
                {
                    EndRound(RoundRules.ResultForTimeLimit(alliedPowersTickets, centralPowersTickets),
                        RoundEndReason.TimeLimit);
                }

                break;

            case RoundPhase.RoundOver:
                if (restartDelay > 0f && TickPhaseTimer())
                {
                    ServerStartPreRound(false);
                }

                break;

            case RoundPhase.MatchOver:
                if (matchOverDelay > 0f && TickPhaseTimer())
                {
                    ServerStartPreRound(true);
                }

                break;
        }
    }

    private bool TickPhaseTimer()
    {
        phaseTimer -= Time.deltaTime;
        syncPhaseSeconds.Value = RoundRules.WholeSecondsLeft(phaseTimer);

        return phaseTimer <= 0f;
    }

    private void ServerSetPhase(RoundPhase next, float seconds)
    {
        phase = next;
        phaseTimer = Mathf.Max(0f, seconds);

        syncPhase.Value = next;
        syncPhaseSeconds.Value = RoundRules.WholeSecondsLeft(phaseTimer);
    }

    private void ServerSyncScore()
    {
        syncRoundNumber.Value = roundNumber;
        syncAlliedRoundWins.Value = alliedRoundWins;
        syncCentralRoundWins.Value = centralRoundWins;
        syncEndReason.Value = endReason;
    }

    // Resets the battlefield and opens the deploy-screen countdown.
    // newMatch: round 1 with the score cleared. replayRound: the same round
    // number again with the score untouched. Otherwise the next round.
    [Header("Trenches")]
    [Tooltip("What was dug and built stays for all rounds of a match. Off: every round starts on the map as it was made.")]
    public bool keepTrenchesBetweenRounds = true;

    private void ServerStartPreRound(bool newMatch, bool replayRound = false)
    {
        ServerResetWorld(keepTrenchesBetweenRounds && !newMatch && !replayRound);
        ServerClearScores();
        ServerClearFallen(newMatch, replayRound ? roundNumber : -1);

        if (newMatch)
        {
            roundNumber = 1;
            alliedRoundWins = 0;
            centralRoundWins = 0;
        }
        else if (!replayRound)
        {
            roundNumber++;
        }

        endReason = RoundEndReason.None;
        ServerSyncScore();
        ServerSetUpGameModeForRound();

        if (preRoundSeconds > 0f)
        {
            ServerSetPhase(RoundPhase.PreRound, preRoundSeconds);
            Debug.Log("Round " + roundNumber + " starts in " + Mathf.CeilToInt(preRoundSeconds) + "s.");
        }
        else
        {
            ServerGoLive();
        }
    }

    private void ServerGoLive()
    {
        bleedTimer = 0f;
        float seconds = IsAttackRound ? SectorSeconds : IsFrontRound ? FrontStageSeconds(frontStage) : roundTimeLimitMinutes > 0f ? roundTimeLimitMinutes * 60f : 0f;
        ServerSetPhase(RoundPhase.Live, seconds);

        Debug.Log("Round " + roundNumber + " is live.");
    }

    private void EndRound(MatchState result, RoundEndReason reason)
    {
        if (matchState != MatchState.InProgress || result == MatchState.InProgress)
        {
            return;
        }

        matchState = result;
        endReason = reason;

        if (IsServerInitialized)
        {
            syncMatchState.Value = result;

            RoundRules.AddRoundWin(result, ref alliedRoundWins, ref centralRoundWins);
            ServerSyncScore();

            RoundPhase next = RoundRules.PhaseAfterRound(alliedRoundWins, centralRoundWins, roundsToWinMatch);
            ServerSetPhase(next, next == RoundPhase.MatchOver ? matchOverDelay : restartDelay);
        }

        Debug.Log("Round " + roundNumber + " over: " + ResultName(result) + " (" + reason + ").");
    }

    // ---- Host controls ----
    // Called directly by the host's connection panel (the host is the
    // server, so no RPC). Each does nothing on a client.

    // What the "move on" button does right now, or null when there is
    // nothing to skip (a live round).
    public string ServerAdvanceLabel
    {
        get
        {
            if (!IsServerInitialized)
            {
                return null;
            }

            switch (phase)
            {
                case RoundPhase.Warmup:
                    return "Start match now";
                case RoundPhase.PreRound:
                    return "Skip countdown";
                case RoundPhase.RoundOver:
                    return "Next round now";
                case RoundPhase.MatchOver:
                    return "New match now";
                default:
                    return null;
            }
        }
    }

    public void ServerAdvanceNow()
    {
        if (!IsServerInitialized)
        {
            return;
        }

        Debug.Log("Host: " + ServerAdvanceLabel + ".");

        switch (phase)
        {
            case RoundPhase.Warmup:
                ServerStartPreRound(true);
                break;
            case RoundPhase.PreRound:
                ServerGoLive();
                break;
            case RoundPhase.RoundOver:
                ServerStartPreRound(false);
                break;
            case RoundPhase.MatchOver:
                ServerStartPreRound(true);
                break;
        }
    }

    // Replay the current round from scratch, score unchanged. For when
    // something breaks mid-round.
    public bool ServerCanRestartRound => IsServerInitialized && (phase == RoundPhase.Live || phase == RoundPhase.PreRound);

    public void ServerRestartRound()
    {
        if (!ServerCanRestartRound)
        {
            return;
        }

        Debug.Log("Host: restarted round " + roundNumber + ".");
        ServerStartPreRound(false, true);
    }

    // Back to round 1 with the score cleared.
    public bool ServerCanRestartMatch => IsServerInitialized && phase != RoundPhase.Warmup;

    public void ServerRestartMatch()
    {
        if (!ServerCanRestartMatch)
        {
            return;
        }

        Debug.Log("Host: restarted the match.");
        ServerStartPreRound(true);
    }

    // Everyone drops back to the deploy screen (the same despawn a death
    // uses) and every piece of round state returns to its starting value.
    private void ServerResetWorld(bool keepWorks)
    {
        foreach (PlayerNetworkHealth player in FindObjectsByType<PlayerNetworkHealth>())
        {
            if (player.IsSpawned)
            {
                player.Despawn();
            }
        }

        foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
        {
            zone.ServerResetForNewMatch();
        }

        if (FortificationManager.Instance != null)
        {
            FortificationManager.Instance.ServerResetForNewMatch(keepWorks);
        }

        if (TerrainDigManager.Instance != null)
        {
            TerrainDigManager.Instance.ServerResetForNewMatch(keepWorks);
        }

        if (GarrisonManager.Instance != null)
        {
            GarrisonManager.Instance.ServerResetForNewMatch();
        }

        ServerResetMatchState();
    }

    // ---- HUD ----

    private void OnGUI()
    {
        bool networked = IsClientInitialized || IsServerInitialized;
        MatchState result = CurrentMatchState;

        if (!networked && result == MatchState.InProgress)
        {
            return;
        }

        GuiScale.Begin();

        // In front of the deploy screen's top bar.
        GUI.depth = -10;
        EnsureStyles();

        // The front page first; the banner and the scoreboard after it.
        if (Newspaper.IsUp)
        {
            return;
        }

        if (result != MatchState.InProgress)
        {
            DrawResultBanner(result, networked);
        }
        else
        {
            DrawRoundStatus();
            DrawSectorBanner();
            DrawFrontBanner();
        }

        if (networked)
        {
            DrawKillFeed();
            DrawScoreboard();
            DrawRollOfFallen();
        }
    }

    private void EnsureStyles()
    {
        if (statusTitleStyle != null)
        {
            return;
        }

        statusTitleStyle = GuiFonts.Heading(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 26,
            fontStyle = FontStyle.Bold
        });

        statusSubStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
            fontStyle = FontStyle.Bold
        });

        resultStyle = GuiFonts.Heading(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 46,
            fontStyle = FontStyle.Bold
        });

        resultSubStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 20
        });
    }

    // GuiScale units from the top of the screen to the bottom of the clock's
    // sub line below (DrawRoundStatus); the objective markers sit under it.
    public const float RoundStatusBottom = 62f;

    // Top-centre strip, above the ticket counters: warmup / countdown / clock.
    private void DrawRoundStatus()
    {
        string title = "";
        string sub = "";
        Color titleColor = Color.white;

        switch (CurrentPhase)
        {
            case RoundPhase.Warmup:
                title = "WARMUP";
                sub = "WAITING FOR PLAYERS  " + ConnectedPlayers + " / " + Mathf.Max(1, minPlayersToStart)
                    + "   |   NOTHING COUNTS YET";
                titleColor = new Color(1f, 0.85f, 0.4f);
                if (TestRange.On) (title, sub) = ("TEST RANGE", "WALK UP TO AN ELITE TO BE HIM   |   ESC FOR ANY OTHER CLASS OR GUN");
                break;

            case RoundPhase.PreRound:
                title = "ROUND " + RoundNumber + " STARTS IN " + PhaseSecondsRemaining;
                sub = ScoreLine();

                if (IsAttackRound)
                {
                    string role = RoleLabel(LocalPlayerTeam());
                    sub = "ATTACK AND SECURE   |   " + (role.Length > 0 ? "YOU ARE " + role + "   |   " : "") + sub;
                }
                else if (IsFrontRound)
                {
                    sub = "FRONT LINE   |   TAKE YOUR TRENCH   |   " + sub;
                }
                titleColor = new Color(1f, 0.85f, 0.4f);
                break;

            case RoundPhase.Live:
                if (IsAttackRound)
                {
                    DrawAttackRoundStatus(out title, out sub, out titleColor);
                    break;
                }

                if (IsFrontRound)
                {
                    DrawFrontRoundStatus(out title, out sub, out titleColor);
                    break;
                }

                if (roundTimeLimitMinutes > 0f)
                {
                    int secondsLeft = PhaseSecondsRemaining;
                    title = RoundRules.FormatClock(secondsLeft);
                    titleColor = secondsLeft <= 60 ? CentralColor : Color.white;
                }

                if (roundsToWinMatch > 1)
                {
                    sub = "ROUND " + RoundNumber + "   |   " + ScoreLine();
                }

                break;
        }

        float width = GuiScale.Width;

        if (title.Length > 0)
        {
            DrawShadowedLabel(new Rect(0f, 2f, width, 40f), title, statusTitleStyle, titleColor);
        }

        if (sub.Length > 0)
        {
            DrawShadowedLabel(new Rect(0f, 40f, width, 22f), sub, statusSubStyle, Color.white);
        }
    }

    private void DrawResultBanner(MatchState result, bool networked)
    {
        RoundPhase currentPhase = CurrentPhase;
        bool multiRound = networked && roundsToWinMatch > 1;

        string title;
        Color color = result == MatchState.AlliedWin ? AlliedColor : result == MatchState.CentralWin ? CentralColor : DrawColor;

        if (result == MatchState.Draw)
        {
            title = multiRound ? "ROUND " + RoundNumber + " DRAWN" : "DRAW";
        }
        else if (multiRound && currentPhase == RoundPhase.MatchOver)
        {
            title = ResultName(result).ToUpper() + " WIN THE MATCH";
        }
        else if (multiRound)
        {
            title = ResultName(result).ToUpper() + " WIN ROUND " + RoundNumber;
        }
        else
        {
            title = ResultName(result).ToUpper() + " VICTORY";
        }

        float width = GuiScale.Width;
        float y = GuiScale.Height * 0.3f;

        DrawShadowedLabel(new Rect(0f, y, width, 60f), title, resultStyle, color);
        y += 60f;

        DrawShadowedLabel(new Rect(0f, y, width, 30f), ReasonLine(result), resultSubStyle, Color.white);
        y += 32f;

        if (multiRound)
        {
            DrawShadowedLabel(new Rect(0f, y, width, 30f), "Rounds:  " + ScoreLine(), resultSubStyle, Color.white);
            y += 32f;
        }

        int secondsLeft = PhaseSecondsRemaining;

        if (networked && secondsLeft > 0 && RoundRules.IsRoundDecided(currentPhase))
        {
            string next = currentPhase == RoundPhase.MatchOver ? "New match in " : "Next round in ";
            DrawShadowedLabel(new Rect(0f, y, width, 30f), next + secondsLeft + "s", resultSubStyle, Color.white);
        }
    }

    private string ReasonLine(MatchState result)
    {
        int allied = GetTickets(Team.AlliedPowers);
        int central = GetTickets(Team.CentralPowers);

        if (LastEndReason == RoundEndReason.SectorsTaken || LastEndReason == RoundEndReason.AttackHeld)
        {
            return AttackReasonLine(result);
        }

        if (LastEndReason == RoundEndReason.TrenchTaken)
        {
            return ResultName(result) + " took the enemy trench";
        }

        if (LastEndReason == RoundEndReason.TimeLimit)
        {
            return result == MatchState.Draw
                ? "Time limit reached with tickets level (" + allied + " - " + central + ")"
                : "Time limit reached. Tickets: Allied " + allied + " - " + central + " Central";
        }

        return (result == MatchState.AlliedWin ? "Central Powers" : "Allied Powers") + " ran out of tickets";
    }

    private string ScoreLine()
    {
        return "ALLIED " + AlliedRoundWins + " - " + CentralRoundWins + " CENTRAL";
    }

    private static string ResultName(MatchState result)
    {
        switch (result)
        {
            case MatchState.AlliedWin:
                return "Allied Powers";
            case MatchState.CentralWin:
                return "Central Powers";
            case MatchState.Draw:
                return "Draw";
            default:
                return "In progress";
        }
    }

    private static void DrawShadowedLabel(Rect rect, string text, GUIStyle style, Color color)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, style);

        style.normal.textColor = color;
        GUI.Label(rect, text, style);
    }
}
