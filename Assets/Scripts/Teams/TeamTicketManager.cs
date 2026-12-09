using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public enum MatchState : byte
{
    InProgress = 0,
    AlliedWin = 1,
    CentralWin = 2
}

public class TeamTicketManager : NetworkBehaviour
{
    public static TeamTicketManager Instance { get; private set; }

    public static event Action OnTicketsChanged;

    // True once either team has run out of tickets. Spawning stops, tickets
    // freeze, and every client shows the result.
    public static bool IsMatchOver => Instance != null && Instance.matchState != MatchState.InProgress;

    [Header("Tickets")]
    public int startingTickets = 1000;
    public int alliedPowersTickets;
    public int centralPowersTickets;

    [Header("Ticket Bleed")]
    public bool enableObjectiveTicketBleed = true;
    public float bleedInterval = 10f;
    public ObjectiveCaptureZone[] objectives;

    [Header("Match Restart")]
    [Tooltip("Seconds the victory screen stays up before the server starts a fresh round: players go back to the deploy " +
        "screen, tickets, objectives and fortifications reset. 0 keeps the old behavior (re-host to play again).")]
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

    // Whole seconds until the next round, for the victory banner. 0 when no
    // restart is pending.
    private readonly SyncVar<int> syncRestartSeconds = new SyncVar<int>();
    private float serverRestartTimer;

    public MatchState CurrentMatchState => matchState;
    public int RestartSecondsRemaining => syncRestartSeconds.Value;

    private GUIStyle resultStyle;
    private GUIStyle resultSubStyle;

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
            FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include, FindObjectsSortMode.None));

        if (found.Count > 0)
        {
            objectives = found.ToArray();
        }
    }

    // True on a connected client that is not the server. Offline single-player
    // keeps the original fully-local behavior.
    private bool IsRemoteClientOnly => IsClientInitialized && !IsServerInitialized;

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
    }

    private void ServerResetMatchState()
    {
        alliedPowersTickets = startingTickets;
        centralPowersTickets = startingTickets;
        matchState = MatchState.InProgress;
        bleedTimer = 0f;
        serverRestartTimer = 0f;

        syncAlliedTickets.Value = alliedPowersTickets;
        syncCentralTickets.Value = centralPowersTickets;
        syncMatchState.Value = matchState;
        syncRestartSeconds.Value = 0;

        OnTicketsChanged?.Invoke();
    }

    private void ServerTickRestartCountdown()
    {
        serverRestartTimer -= Time.deltaTime;
        syncRestartSeconds.Value = Mathf.Max(1, Mathf.CeilToInt(serverRestartTimer));

        if (serverRestartTimer <= 0f)
        {
            ServerRestartMatch();
        }
    }

    // A fresh round on the same server: everyone drops back to the deploy
    // screen (the same despawn a death uses), and every piece of match state
    // returns to its starting value. Terrain dug during the round stays.
    private void ServerRestartMatch()
    {
        foreach (PlayerNetworkHealth player in FindObjectsByType<PlayerNetworkHealth>(FindObjectsSortMode.None))
        {
            if (player.IsSpawned)
            {
                player.Despawn();
            }
        }

        foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            zone.ServerResetForNewMatch();
        }

        if (FortificationManager.Instance != null)
        {
            FortificationManager.Instance.ServerResetForNewMatch();
        }

        ServerResetMatchState();

        Debug.Log("New round started.");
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

        if (IsServerInitialized && matchState != MatchState.InProgress && restartDelay > 0f)
        {
            ServerTickRestartCountdown();
            return;
        }

        if (!enableObjectiveTicketBleed || matchState != MatchState.InProgress)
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

        if (amount <= 0 || team == Team.Neutral || matchState != MatchState.InProgress)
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
            EndMatch(MatchState.CentralWin);
        }
        else if (team == Team.CentralPowers && centralPowersTickets <= 0)
        {
            Debug.Log("Central Powers have no tickets remaining.");
            EndMatch(MatchState.AlliedWin);
        }
    }

    private void EndMatch(MatchState result)
    {
        if (matchState != MatchState.InProgress)
        {
            return;
        }

        matchState = result;

        if (IsServerInitialized)
        {
            syncMatchState.Value = result;

            if (restartDelay > 0f)
            {
                serverRestartTimer = restartDelay;
                syncRestartSeconds.Value = Mathf.CeilToInt(restartDelay);
            }
        }

        Debug.Log("Match over: " + (result == MatchState.AlliedWin ? "Allied Powers" : "Central Powers") + " win.");
    }

    private void OnGUI()
    {
        if (matchState == MatchState.InProgress)
        {
            return;
        }

        GuiScale.Begin();

        if (resultStyle == null)
        {
            resultStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 46,
                fontStyle = FontStyle.Bold
            };

            resultSubStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 20
            };
            resultSubStyle.normal.textColor = Color.white;
        }

        bool alliedWon = matchState == MatchState.AlliedWin;
        resultStyle.normal.textColor = alliedWon ? new Color(0.35f, 0.55f, 1f) : new Color(1f, 0.3f, 0.25f);

        float width = GuiScale.Width;
        float height = GuiScale.Height;

        GUI.Label(new Rect(0f, height * 0.3f, width, 60f),
            (alliedWon ? "ALLIED POWERS" : "CENTRAL POWERS") + " VICTORY", resultStyle);
        GUI.Label(new Rect(0f, height * 0.3f + 60f, width, 30f),
            (alliedWon ? "Central Powers" : "Allied Powers") + " ran out of tickets", resultSubStyle);

        int restartSeconds = RestartSecondsRemaining;

        if (restartSeconds > 0)
        {
            GUI.Label(new Rect(0f, height * 0.3f + 92f, width, 30f),
                "Next round in " + restartSeconds + "s", resultSubStyle);
        }
    }

    public int GetTickets(Team team)
    {
        if (team == Team.AlliedPowers)
        {
            return alliedPowersTickets;
        }

        if (team == Team.CentralPowers)
        {
            return centralPowersTickets;
        }

        return 0;
    }
}
