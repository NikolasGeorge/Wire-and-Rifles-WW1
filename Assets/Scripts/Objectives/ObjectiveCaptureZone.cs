using System;
using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class ObjectiveCaptureZone : NetworkBehaviour
{
    public static event Action<ObjectiveCaptureZone, ObjectiveEventType, Team> OnObjectiveEvent;

    [Header("Display")]
    public string objectiveLetter = "A";
    public string objectiveName = "Objective A";

    [Header("Ownership")]
    public Team controllingTeam = Team.Neutral;

    [Tooltip("Metres round the area where the side that holds it may build a dugout too. For one with no ground of its own (the bridge over the canal); 0 = only inside.")]
    public float dugoutMargin = 0f;

    [Range(-100f, 100f)]
    public float controlPercent;

    [Header("Capture")]
    public float captureTimeFromNeutral = 8f;
    public bool allowContestedTugOfWar = true;
    public float contestedCaptureMultiplier = 1f;
    [Tooltip("A team starting to take this point again within this many seconds sends no second " +
        "CaptureStarted (someone stepping in and out at the edge). The HUD has its own repeat limit.")]
    public float captureStartedRepeatSeconds = 10f;

    [Header("Attack and Secure")]
    [Tooltip("Sector for Attack and Secure, counted from the Allied base (1 = nearest it). Objectives with the same " +
        "number are taken together. 0 = automatic: one sector per objective, ordered by distance between the bases. " +
        "Numbers are only used when every objective has one.")]
    public int attackSector;

    [Header("Spawning")]
    [Tooltip("Optional: where Allied players spawn on this objective. Empty = a ring round the zone centre " +
        "(ClassSpawnManager.objectiveSpawnRingRadius). Use it where the ring would drop players somewhere bad, " +
        "e.g. off a bridge.")]
    public Transform[] alliedSpawnPoints;
    [Tooltip("Optional: where Central players spawn on this objective. Empty = the ring.")]
    public Transform[] centralSpawnPoints;

    public Transform[] SpawnPointsFor(Team team)
    {
        return team == Team.AlliedPowers ? alliedSpawnPoints : team == Team.CentralPowers ? centralSpawnPoints : null;
    }

    [Header("Decay")]
    public bool decayWhenNoTeamHasAdvantage = true;
    public float decayTimeToStableState = 10f;

    [Header("Debug")]
    public bool showDebugLogs = true;

    private readonly HashSet<PlayerTeam> playersInZone = new HashSet<PlayerTeam>();

    private bool wasContested;

    // The team the capture is moving for (Neutral = nobody / even), and the
    // last "started taking it" telegram, for captureStartedRepeatSeconds.
    private Team pushingTeam = Team.Neutral;
    private Team lastCaptureStartedTeam = Team.Neutral;
    private float lastCaptureStartedTime = float.NegativeInfinity;

    // Server-written replicated capture state. The public fields above remain
    // what UI reads; connected clients copy the synced values into them.
    private readonly SyncVar<float> syncControlPercent = new SyncVar<float>();
    private readonly SyncVar<Team> syncControllingTeam = new SyncVar<Team>();
    private readonly SyncVar<bool> syncIsContested = new SyncVar<bool>();
    private readonly SyncVar<bool> syncIsLocked = new SyncVar<bool>();

    private bool isLocked;

    // Front Line, while both sides prepare: the only side that can take this point (its own
    // trench). Neutral = both.
    private readonly SyncVar<Team> syncOnlyTeam = new SyncVar<Team>();
    private Team onlyTeam;
    public Team OnlyTeam => IsRemoteClientOnly ? syncOnlyTeam.Value : onlyTeam;

    public bool CanBeTakenBy(Team team) => !IsLocked && (OnlyTeam == Team.Neutral || OnlyTeam == team);

    public void ServerSetOnlyTeam(Team team)
    {
        onlyTeam = team;

        if (IsServerInitialized)
        {
            syncOnlyTeam.Value = team;
        }
    }

    // Attack and Secure, Front Line: a point away from the fight. It keeps its
    // owner, cannot be captured and does not decay.
    public bool IsLocked => IsRemoteClientOnly ? syncIsLocked.Value : isLocked;

    // True on a connected client that is not the server. Offline single-player
    // keeps the original fully-local simulation.
    // Safe before Fish-Net has set the object up (Awake, OnEnable of UI that
    // reads this early), when the NetworkObject reference is still empty.
    private bool IsRemoteClientOnly => NetworkObject != null && IsClientInitialized && !IsServerInitialized;

    public float ControlPercent => controlPercent;
    public float ControlProgress01 => Mathf.Clamp01(Mathf.Abs(controlPercent) / 100f);
    public bool IsContested { get; private set; }
    public int PlayerCount => playersInZone.Count;
    public int AlliedPowerCount { get; private set; }
    public int CentralPowerCount { get; private set; }

    protected override void Reset()
    {
        base.Reset();
        Collider zoneCollider = GetComponent<Collider>();
        zoneCollider.isTrigger = true;
    }

    // Owner at scene load, restored when the server starts a new round.
    private Team initialControllingTeam;

    private void Awake()
    {
        Collider zoneCollider = GetComponent<Collider>();
        zoneCollider.isTrigger = true;

        initialControllingTeam = controllingTeam;
        SetControlPercentFromTeam(controllingTeam);
    }

    // Spawning here needs the point fully held and nobody fighting over it.
    // Uses only replicated values, so the deploy screen and the server agree.
    public bool IsSpawnableFor(Team team)
    {
        return team != Team.Neutral
            && controllingTeam == team
            && !IsContested
            && Mathf.Abs(controlPercent) >= 99f;
    }

    public void ServerResetForNewMatch()
    {
        controllingTeam = initialControllingTeam;
        SetControlPercentFromTeam(controllingTeam);
        IsContested = false;
        wasContested = false;
        ResetCaptureStarted();
        SetLocked(false);
        ServerSetOnlyTeam(Team.Neutral);
    }

    private void ResetCaptureStarted()
    {
        pushingTeam = Team.Neutral;
        lastCaptureStartedTeam = Team.Neutral;
        lastCaptureStartedTime = float.NegativeInfinity;
    }

    // Attack and Secure: hand the point to a team, fully held, and lock or
    // unlock it. No capture event: this is the mode setting up the front.
    public void ServerSetAttackState(Team owner, bool locked)
    {
        controllingTeam = owner;
        SetControlPercentFromTeam(owner);
        IsContested = false;
        wasContested = false;
        ResetCaptureStarted();
        SetLocked(locked);
    }

    public void ServerSetLocked(bool locked)
    {
        SetLocked(locked);
    }

    private void SetLocked(bool locked)
    {
        // A fight that was going on when the point locked is over; tell the
        // HUD so a "contested" message does not hang around.
        if (locked && wasContested)
        {
            wasContested = false;
            IsContested = false;
            RaiseObjectiveEvent(ObjectiveEventType.ContestedEnded, Team.Neutral);
        }

        isLocked = locked;

        if (IsServerInitialized)
        {
            syncIsLocked.Value = locked;
        }
    }

    private void Update()
    {
        if (IsRemoteClientOnly)
        {
            controlPercent = syncControlPercent.Value;
            controllingTeam = syncControllingTeam.Value;
            IsContested = syncIsContested.Value;
            return;
        }

        // Points freeze once the round is decided and on the pre-round deploy
        // screen; the next round resets them.
        if (TeamTicketManager.CaptureAllowed && !isLocked)
        {
            SimulateCapture();
        }
        else if (isLocked)
        {
            // Nobody fights over a locked point; keep counts at zero so the
            // round logic never reads stale attackers on it.
            AlliedPowerCount = 0;
            CentralPowerCount = 0;
            IsContested = false;
        }

        if (IsServerInitialized)
        {
            syncControlPercent.Value = controlPercent;
            syncControllingTeam.Value = controllingTeam;
            syncIsContested.Value = IsContested;
        }
    }

    private void SimulateCapture()
    {
        CleanupMissingPlayers();
        CountTeams();
        UpdateContestState();

        float capturePower = GetCapturePower();
        UpdatePushingTeam(capturePower);

        if (Mathf.Approximately(capturePower, 0f))
        {
            if (decayWhenNoTeamHasAdvantage && !IsContested)
            {
                DecayTowardStableState();
            }

            return;
        }

        float captureSpeed = 100f / Mathf.Max(0.01f, captureTimeFromNeutral);
        controlPercent += capturePower * captureSpeed * Time.deltaTime;
        controlPercent = Mathf.Clamp(controlPercent, -100f, 100f);

        UpdateControllingTeam();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsRemoteClientOnly)
        {
            return;
        }

        PlayerTeam playerTeam = other.GetComponentInParent<PlayerTeam>();

        if (playerTeam == null || playerTeam.team == Team.Neutral)
        {
            return;
        }

        playersInZone.Add(playerTeam);

        if (showDebugLogs)
        {
            Debug.Log(playerTeam.team + " entered " + objectiveName);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsRemoteClientOnly)
        {
            return;
        }

        PlayerTeam playerTeam = other.GetComponentInParent<PlayerTeam>();

        // One arm or leg of his has left. He is off the point when his body is.
        if (playerTeam == null || IsInside(playerTeam.transform.position + Vector3.up * 0.9f))
        {
            return;
        }

        playersInZone.Remove(playerTeam);

        if (showDebugLogs)
        {
            Debug.Log(playerTeam.team + " left " + objectiveName);
        }
    }

    // Where a dugout of this objective may be.
    public bool TakesDugout(Vector3 point)
    {
        if (!TryGetComponent(out Collider zone))
        {
            return false;
        }

        Vector3 off = zone.ClosestPoint(point) - point;
        return Mathf.Abs(off.y) < 0.01f + dugoutMargin * 0.25f && new Vector2(off.x, off.z).magnitude < 0.01f + dugoutMargin;
    }

    private bool IsInside(Vector3 point)
    {
        return TryGetComponent(out Collider zone) && (zone.ClosestPoint(point) - point).sqrMagnitude < 0.0001f;
    }

    private void UpdateContestState()
    {
        IsContested = AlliedPowerCount > 0 && CentralPowerCount > 0;

        if (IsContested == wasContested)
        {
            return;
        }

        wasContested = IsContested;

        if (IsContested)
        {
            // Carries the side fighting the owner (Neutral on a neutral point).
            Team attacker = controllingTeam == Team.AlliedPowers ? Team.CentralPowers
                : controllingTeam == Team.CentralPowers ? Team.AlliedPowers : Team.Neutral;
            RaiseObjectiveEvent(ObjectiveEventType.ContestedStarted, attacker);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " contested.");
            }
        }
        else
        {
            // Whoever is still standing on it (Neutral = nobody). The pushing
            // team is looked at afresh, so an attacker who won the fight on
            // someone else's point counts as starting to take it.
            Team remaining = AlliedPowerCount > 0 ? Team.AlliedPowers : CentralPowerCount > 0 ? Team.CentralPowers : Team.Neutral;
            pushingTeam = Team.Neutral;
            RaiseObjectiveEvent(ObjectiveEventType.ContestedEnded, remaining);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " no longer contested, held by " + remaining + ".");
            }
        }
    }

    // A team starting to move the capture their way on a point they do not
    // hold: neutral (taking it) or the enemy's (attacking it). Silent while
    // contested (the contest has its own telegram) and when the owner tops
    // their own point back up.
    private void UpdatePushingTeam(float capturePower)
    {
        Team pushing = capturePower > 0f ? Team.AlliedPowers : capturePower < 0f ? Team.CentralPowers : Team.Neutral;

        if (pushing == pushingTeam)
        {
            return;
        }

        pushingTeam = pushing;

        if (pushing == Team.Neutral || pushing == controllingTeam || IsContested)
        {
            return;
        }

        if (pushing == lastCaptureStartedTeam && Time.time - lastCaptureStartedTime < captureStartedRepeatSeconds)
        {
            return;
        }

        lastCaptureStartedTeam = pushing;
        lastCaptureStartedTime = Time.time;
        RaiseObjectiveEvent(ObjectiveEventType.CaptureStarted, pushing);

        if (showDebugLogs)
        {
            Debug.Log(pushing + " started taking " + objectiveName + " (held by " + controllingTeam + ").");
        }
    }

    private float GetCapturePower()
    {
        int netPower = AlliedPowerCount - CentralPowerCount;

        if (netPower == 0)
        {
            return 0f;
        }

        if (IsContested && !allowContestedTugOfWar)
        {
            return 0f;
        }

        float power = netPower;

        if (IsContested)
        {
            power *= contestedCaptureMultiplier;
        }

        return power;
    }

    private void CountTeams()
    {
        AlliedPowerCount = 0;
        CentralPowerCount = 0;

        foreach (PlayerTeam playerTeam in playersInZone)
        {
            if (playerTeam == null || !playerTeam.CanCaptureObjective()
                || (onlyTeam != Team.Neutral && playerTeam.team != onlyTeam))
            {
                continue;
            }

            if (playerTeam.team == Team.AlliedPowers)
            {
                AlliedPowerCount++;
            }
            else if (playerTeam.team == Team.CentralPowers)
            {
                CentralPowerCount++;
            }
        }
    }

    private void UpdateControllingTeam()
    {
        // Neutralized carries the team that knocked the owner off.
        if (controllingTeam == Team.AlliedPowers && controlPercent <= 0f)
        {
            controllingTeam = Team.Neutral;
            controlPercent = 0f;

            RaiseObjectiveEvent(ObjectiveEventType.Neutralized, Team.CentralPowers);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " neutralized.");
            }

            return;
        }

        if (controllingTeam == Team.CentralPowers && controlPercent >= 0f)
        {
            controllingTeam = Team.Neutral;
            controlPercent = 0f;

            RaiseObjectiveEvent(ObjectiveEventType.Neutralized, Team.AlliedPowers);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " neutralized.");
            }

            return;
        }

        if (controllingTeam == Team.Neutral && controlPercent >= 100f)
        {
            controllingTeam = Team.AlliedPowers;
            controlPercent = 100f;

            RaiseObjectiveEvent(ObjectiveEventType.Captured, controllingTeam);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " captured by " + controllingTeam);
            }

            return;
        }

        if (controllingTeam == Team.Neutral && controlPercent <= -100f)
        {
            controllingTeam = Team.CentralPowers;
            controlPercent = -100f;

            RaiseObjectiveEvent(ObjectiveEventType.Captured, controllingTeam);

            if (showDebugLogs)
            {
                Debug.Log(objectiveName + " captured by " + controllingTeam);
            }
        }
    }

    private void DecayTowardStableState()
    {
        float targetPercent = GetStableControlPercent();
        float decaySpeed = 100f / Mathf.Max(0.01f, decayTimeToStableState);

        controlPercent = Mathf.MoveTowards(controlPercent, targetPercent, decaySpeed * Time.deltaTime);
        controlPercent = Mathf.Clamp(controlPercent, -100f, 100f);
    }

    private float GetStableControlPercent()
    {
        if (controllingTeam == Team.AlliedPowers)
        {
            return 100f;
        }

        if (controllingTeam == Team.CentralPowers)
        {
            return -100f;
        }

        return 0f;
    }

    private void SetControlPercentFromTeam(Team team)
    {
        if (team == Team.AlliedPowers)
        {
            controlPercent = 100f;
        }
        else if (team == Team.CentralPowers)
        {
            controlPercent = -100f;
        }
        else
        {
            controlPercent = 0f;
        }
    }

    private void RaiseObjectiveEvent(ObjectiveEventType eventType, Team relatedTeam)
    {
        if (IsServerInitialized)
        {
            if (eventType == ObjectiveEventType.Captured)
            {
                ServerCreditCapture(relatedTeam);
            }

            // All clients (including the host's client) receive it via the RPC.
            ObserversRaiseObjectiveEvent(eventType, relatedTeam);
            return;
        }

        OnObjectiveEvent?.Invoke(this, eventType, relatedTeam);
    }

    // Everyone on the capturing team who is standing in the zone and able to
    // capture at that moment gets a capture on the scoreboard.
    private void ServerCreditCapture(Team capturingTeam)
    {
        if (TeamTicketManager.Instance == null)
        {
            return;
        }

        foreach (PlayerTeam playerTeam in playersInZone)
        {
            if (playerTeam == null || playerTeam.team != capturingTeam || !playerTeam.CanCaptureObjective())
            {
                continue;
            }

            NetworkObject playerObject = playerTeam.GetComponentInParent<NetworkObject>();

            if (playerObject != null && playerObject.Owner != null && playerObject.Owner.IsValid)
            {
                TeamTicketManager.Instance.ServerRecordCapture(playerObject.Owner.ClientId);
            }
        }
    }

    [ObserversRpc]
    private void ObserversRaiseObjectiveEvent(ObjectiveEventType eventType, Team relatedTeam)
    {
        OnObjectiveEvent?.Invoke(this, eventType, relatedTeam);
    }

    private void CleanupMissingPlayers()
    {
        playersInZone.RemoveWhere(playerTeam => playerTeam == null || !playerTeam.gameObject.activeInHierarchy);
    }
}