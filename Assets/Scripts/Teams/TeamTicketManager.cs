using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Tickets, ticket bleed and the round result. The round/match cycle (warmup,
// pre-round countdown, time limit, best-of-N, resets) lives in
// TeamTicketManager.Rounds.cs.
public partial class TeamTicketManager : NetworkBehaviour
{
    public static TeamTicketManager Instance { get; private set; }

    public static event Action OnTicketsChanged;

    // True once the current round is decided (tickets or time limit).
    // Spawning stops, tickets freeze, and every client shows the result.
    public static bool IsMatchOver => Instance != null && Instance.CurrentMatchState != MatchState.InProgress;

    [Header("Tickets")]
    public int startingTickets = 1000;
    public int alliedPowersTickets;
    public int centralPowersTickets;

    [Header("Ticket Bleed")]
    public bool enableObjectiveTicketBleed = true;
    public float bleedInterval = 10f;
    public ObjectiveCaptureZone[] objectives;

    [Header("Match Restart")]
    [Tooltip("Seconds the round result stays up before the next round: players go back to the deploy screen; tickets, " +
        "objectives, fortifications and dug terrain reset. 0 keeps the result up for good (re-host to play again).")]
    public float restartDelay = 15f;

    [Header("Debug")]
    public bool showDebugLogs = true;

    // Server-written replicated ticket counts. The public fields above remain
    // what UI reads; connected clients copy the synced values into them.
    private readonly SyncVar<int> syncAlliedTickets = new SyncVar<int>();
    private readonly SyncVar<int> syncCentralTickets = new SyncVar<int>();

    // Same pattern for the match result: the server (or offline game) writes
    // matchState, clients copy the synced value. Late joiners get it too.
    private readonly SyncVar<MatchState> syncMatchState = new SyncVar<MatchState>();
    private MatchState matchState = MatchState.InProgress;

    // Read where it is synced, never from a copy: a value that is still at its
    // default is not sent to a player who joins, and a copy would keep what the
    // server he was on before had last said.
    public MatchState CurrentMatchState => IsRemoteClientOnly ? syncMatchState.Value : matchState;

    private float bleedTimer;
    private float objectivesRefreshTimer;

    // Fish-Net keeps scene NetworkObjects (the capture zones) deactivated
    // until their spawn message arrives, so a plain type search at Awake can
    // permanently miss zones that spawn later, understating the objective
    // count used for the majority-bleed threshold. Rescan periodically,
    // including inactive objects, until every configured zone is found.
    private void RefreshObjectivesList()
    {
        List<ObjectiveCaptureZone> found = new List<ObjectiveCaptureZone>(
            FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include));

        if (found.Count > 0)
        {
            objectives = found.ToArray();
        }
    }

    // True on a connected client that is not the server. Offline single-player
    // keeps the original fully-local behavior.
    // Safe before Fish-Net has set the object up (Awake, OnEnable of UI that
    // reads this early), when the NetworkObject reference is still empty.
    private bool IsRemoteClientOnly => NetworkObject != null && IsClientInitialized && !IsServerInitialized;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        alliedPowersTickets = startingTickets;
        centralPowersTickets = startingTickets;

        RefreshObjectivesList();

        syncAlliedTickets.OnChange += OnAlliedTicketsSynced;
        syncCentralTickets.OnChange += OnCentralTicketsSynced;
        syncMatchState.OnChange += OnMatchStateSynced;

        OnTicketsChanged?.Invoke();
    }

    // A new server always starts a fresh match, even if this scene object
    // already played one (disconnect and re-host without a scene reload).
    public override void OnStartServer()
    {
        base.OnStartServer();

        ServerResetMatchState();
        ServerStartScores();
        ServerApplyPendingGameMode();
        ServerBeginMatchFlow();
    }

    private void ServerResetMatchState()
    {
        alliedPowersTickets = startingTickets;
        centralPowersTickets = startingTickets;
        matchState = MatchState.InProgress;
        bleedTimer = 0f;

        syncAlliedTickets.Value = alliedPowersTickets;
        syncCentralTickets.Value = centralPowersTickets;
        syncMatchState.Value = matchState;

        OnTicketsChanged?.Invoke();
    }

    private void OnMatchStateSynced(MatchState previous, MatchState next, bool asServer)
    {
        if (asServer)
        {
            return;
        }

        matchState = next;
    }

    private void OnAlliedTicketsSynced(int previous, int next, bool asServer)
    {
        if (asServer)
        {
            return;
        }

        alliedPowersTickets = next;
        OnTicketsChanged?.Invoke();
    }

    private void OnCentralTicketsSynced(int previous, int next, bool asServer)
    {
        if (asServer)
        {
            return;
        }

        centralPowersTickets = next;
        OnTicketsChanged?.Invoke();
    }

    private void Update()
    {
        ClientTickPingReport();

        if (IsRemoteClientOnly)
        {
            return;
        }

        objectivesRefreshTimer += Time.deltaTime;

        if (objectivesRefreshTimer >= 1f)
        {
            objectivesRefreshTimer = 0f;
            RefreshObjectivesList();
        }

        if (IsServerInitialized)
        {
            ServerTickRoundFlow();
        }

        if (!enableObjectiveTicketBleed || !UsesObjectiveBleed || matchState != MatchState.InProgress
            || !RoundRules.CountsTickets(CurrentPhase))
        {
            return;
        }

        if (objectives == null || objectives.Length == 0)
        {
            return;
        }

        bleedTimer += Time.deltaTime;

        if (bleedTimer < bleedInterval)
        {
            return;
        }

        bleedTimer = 0f;
        ApplyObjectiveTicketBleed();
    }

    public void ConsumeDeathTicket(Team team)
    {
        ConsumeTickets(team, 1, "Death");
    }

    public void ConsumeTickets(Team team, int amount, string reason)
    {
        if (IsRemoteClientOnly)
        {
            return;
        }

        if (amount <= 0 || team == Team.Neutral || matchState != MatchState.InProgress
            || !RoundRules.CountsTickets(CurrentPhase) || !PaysTickets(team))
        {
            return;
        }

        if (team == Team.AlliedPowers)
        {
            alliedPowersTickets = Mathf.Max(0, alliedPowersTickets - amount);
        }
        else if (team == Team.CentralPowers)
        {
            centralPowersTickets = Mathf.Max(0, centralPowersTickets - amount);
        }

        if (IsServerInitialized)
        {
            syncAlliedTickets.Value = alliedPowersTickets;
            syncCentralTickets.Value = centralPowersTickets;
        }

        if (showDebugLogs)
        {
            Debug.Log(team + " lost " + amount + " ticket(s). Reason: " + reason);
        }

        OnTicketsChanged?.Invoke();

        CheckForTicketLoss(team);
    }

    private void ApplyObjectiveTicketBleed()
    {
        int alliedOwned = CountObjectivesOwnedBy(Team.AlliedPowers);
        int centralOwned = CountObjectivesOwnedBy(Team.CentralPowers);
        int totalObjectives = objectives.Length;

        int majorityThreshold = Mathf.FloorToInt(totalObjectives * 0.5f) + 1;

        if (alliedOwned >= majorityThreshold)
        {
            int bleedAmount = alliedOwned - majorityThreshold + 1;
            ConsumeTickets(Team.CentralPowers, bleedAmount, "Objective Bleed");
            return;
        }

        if (centralOwned >= majorityThreshold)
        {
            int bleedAmount = centralOwned - majorityThreshold + 1;
            ConsumeTickets(Team.AlliedPowers, bleedAmount, "Objective Bleed");
        }
    }

    private int CountObjectivesOwnedBy(Team team)
    {
        int count = 0;

        foreach (ObjectiveCaptureZone objective in objectives)
        {
            if (objective == null)
            {
                continue;
            }

            if (objective.controllingTeam == team)
            {
                count++;
            }
        }

        return count;
    }

    private void CheckForTicketLoss(Team team)
    {
        if (team == Team.AlliedPowers && alliedPowersTickets <= 0)
        {
            Debug.Log("Allied Powers have no tickets remaining.");
            EndRound(RoundRules.ResultForTicketLoss(team), RoundEndReason.Tickets);
        }
        else if (team == Team.CentralPowers && centralPowersTickets <= 0)
        {
            Debug.Log("Central Powers have no tickets remaining.");
            EndRound(RoundRules.ResultForTicketLoss(team), RoundEndReason.Tickets);
        }
    }

    public int GetTickets(Team team)
    {
        if (team == Team.AlliedPowers)
        {
            return IsRemoteClientOnly ? syncAlliedTickets.Value : alliedPowersTickets;
        }

        if (team == Team.CentralPowers)
        {
            return IsRemoteClientOnly ? syncCentralTickets.Value : centralPowersTickets;
        }

        return 0;
    }
}
