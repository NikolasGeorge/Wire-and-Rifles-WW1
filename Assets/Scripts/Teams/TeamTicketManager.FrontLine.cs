using System.Collections.Generic;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Front Line, run by the server on top of the normal round cycle. The stages
// and what moves them on are in FrontLineRules.cs and unit-tested; this file
// counts the points, runs the clock, locks and unlocks, and shows it.
//
// Both sides pay a ticket per death and no point bleeds tickets. The round
// ends when a side takes the enemy's trench, or runs out of tickets.
public partial class TeamTicketManager
{
    [Header("Front Line")]
    [Tooltip("Seconds at the start of a round to take your own trench, dig and build, all in one. Nobody can go past his " +
        "trench until it is over; then the middle opens. A trench its side did not take is given to it.")]
    public float prepareSeconds = 120f;

    [Tooltip("How far in front of the middle of their trench players can go while they prepare, in metres: far enough to " +
        "dig and build on the parapet.")]
    public float prepareLineAhead = 8f;

    [Tooltip("Minutes the middle must be held before its holders may attack the enemy trench. Starts again for the " +
        "other side when the middle changes hands.")]
    public float holdMiddleMinutes = 5f;

    [Tooltip("Minutes an attack on the enemy trench has. If it fails, the attackers must hold the middle again.")]
    public float assaultMinutes = 5f;

    private readonly SyncVar<FrontStage> syncFrontStage = new SyncVar<FrontStage>();
    private readonly SyncVar<Team> syncFrontTeam = new SyncVar<Team>();

    private FrontStage frontStage;
    private Team frontTeam;
    private readonly List<ObjectiveCaptureZone> frontZones = new List<ObjectiveCaptureZone>();
    private Team[] frontSides = new Team[0];
    private bool frontWarmupSet;

    // None outside a Front Line round.
    public FrontStage CurrentFrontStage => IsRemoteClientOnly ? syncFrontStage.Value : frontStage;

    // Who holds the middle (Hold) or attacks (Assault).
    public Team FrontTeam => IsRemoteClientOnly ? syncFrontTeam.Value : frontTeam;
    public bool IsFrontRound => CurrentFrontStage != FrontStage.None;

    // ---- Server ----

    private void ServerClearFrontLine()
    {
        frontStage = FrontStage.None;
        frontTeam = Team.Neutral;
        frontZones.Clear();
        frontSides = new Team[0];
        ServerSyncFrontLine();
    }

    private void ServerSyncFrontLine()
    {
        syncFrontStage.Value = frontStage;
        syncFrontTeam.Value = frontTeam;
    }

    // Warmup is free play, on neutral points in this mode. Done once the
    // points are up (scene objects start one after another), and again when
    // the host changes mode.
    private void ServerTickFrontWarmup()
    {
        if (frontWarmupSet || objectives == null || objectives.Length == 0)
        {
            return;
        }

        foreach (ObjectiveCaptureZone zone in objectives)
        {
            if (zone != null && (zone.NetworkObject == null || !zone.IsServerInitialized))
            {
                return;
            }
        }

        frontWarmupSet = true;

        foreach (ObjectiveCaptureZone zone in objectives)
        {
            if (zone == null)
            {
                continue;
            }

            zone.ServerResetForNewMatch();

            if (gameMode == GameMode.FrontLine)
            {
                zone.ServerSetAttackState(Team.Neutral, false);
            }
        }
    }

    // Called after the world reset. False if this map has no line to fight
    // over (needs three points).
    private bool ServerSetUpFrontLine()
    {
        foreach (ObjectiveCaptureZone zone in objectives)
        {
            if (zone != null)
            {
                frontZones.Add(zone);
            }
        }

        frontZones.Sort((a, b) => string.CompareOrdinal(a.objectiveLetter, b.objectiveLetter));
        Team[] sides = FrontLineRules.SidesOf(DistancesFrom(Team.AlliedPowers, frontZones));

        if (sides == null)
        {
            frontZones.Clear();
            Debug.LogWarning("[Front Line] The map needs at least three objectives; playing Conquest instead.");
            return false;
        }

        frontSides = sides;
        ServerEnterFrontStage(FrontStage.Prepare, Team.Neutral);
        return true;
    }

    private float FrontStageSeconds(FrontStage stage)
    {
        switch (stage)
        {
            case FrontStage.Prepare: return Mathf.Max(5f, prepareSeconds);
            case FrontStage.Hold: return Mathf.Max(5f, holdMiddleMinutes * 60f);
            case FrontStage.Assault: return Mathf.Max(5f, assaultMinutes * 60f);
            default: return 0f;
        }
    }

    private void ServerEnterFrontStage(FrontStage stage, Team team)
    {
        frontStage = stage;
        frontTeam = team;
        overtime = false;
        syncOvertime.Value = false;
        lastPressingTime = float.NegativeInfinity;

        for (int i = 0; i < frontZones.Count; i++)
        {
            if (frontZones[i] == null)
            {
                continue;
            }

            FrontLineRules.PointState(stage, team, frontSides[i], out Team owner, out bool locked, out Team onlyTeam, out bool keep);

            // After a failed attack the middle is still locked: it opens again.
            if (!keep || frontZones[i].IsLocked)
            {
                frontZones[i].ServerSetAttackState(owner, locked);
                frontZones[i].ServerSetOnlyTeam(onlyTeam);
            }
        }

        ServerSyncFrontLine();

        // The first stage's clock starts with the round (ServerGoLive).
        if (phase == RoundPhase.Live)
        {
            ServerSetPhase(RoundPhase.Live, FrontStageSeconds(stage));
        }

        Debug.Log("[Front Line] " + stage + (team != Team.Neutral ? " (" + team + ")" : "") + ".");
    }

    // Replaces the round time limit while a Front Line round is live.
    private void ServerTickFrontLine()
    {
        FrontPoints points = ServerFrontPoints();
        bool timeUp = FrontLineRules.ClockRuns(frontStage, frontTeam, points.MiddleOwner) && TickPhaseTimer();

        if (ServerFrontPressing())
        {
            lastPressingTime = Time.time;
        }

        bool pressing = Time.time - lastPressingTime <= Mathf.Max(0f, overtimeGraceSeconds);
        FrontStep step = FrontLineRules.Next(frontStage, frontTeam, points, timeUp, pressing);

        if (step.Winner != Team.Neutral)
        {
            EndRound(AttackSecureRules.WinFor(step.Winner), RoundEndReason.TrenchTaken);
            return;
        }

        if (step.Stage != frontStage || step.Team != frontTeam)
        {
            ServerEnterFrontStage(step.Stage, step.Team);
            return;
        }

        if (step.Overtime != overtime)
        {
            overtime = step.Overtime;
            syncOvertime.Value = overtime;
        }
    }

    private FrontPoints ServerFrontPoints()
    {
        var points = new FrontPoints { MiddleOwner = Team.Neutral };
        bool firstMiddle = true;

        for (int i = 0; i < frontZones.Count; i++)
        {
            Team owner = frontZones[i] != null ? frontZones[i].controllingTeam : Team.Neutral;

            if (frontSides[i] == Team.Neutral)
            {
                points.MiddleOwner = firstMiddle || points.MiddleOwner == owner ? owner : Team.Neutral;
                firstMiddle = false;
            }

            if (frontStage == FrontStage.Assault && frontSides[i] == AttackSecureRules.OtherTeam(frontTeam))
            {
                points.TargetTaken = owner == frontTeam;
            }
        }

        return points;
    }

    // Hold: the other side is on the middle. Assault: attackers are on the
    // trench they are after.
    private bool ServerFrontPressing()
    {
        for (int i = 0; i < frontZones.Count; i++)
        {
            ObjectiveCaptureZone zone = frontZones[i];

            if (zone == null)
            {
                continue;
            }

            Team presser = frontStage == FrontStage.Hold && frontSides[i] == Team.Neutral ? AttackSecureRules.OtherTeam(frontTeam)
                : frontStage == FrontStage.Assault && frontSides[i] == AttackSecureRules.OtherTeam(frontTeam) ? frontTeam
                : Team.Neutral;

            if (presser != Team.Neutral && (presser == Team.AlliedPowers ? zone.AlliedPowerCount : zone.CentralPowerCount) > 0)
            {
                return true;
            }
        }

        return false;
    }

    // ---- The line nobody may cross while both sides prepare ----

    private ObjectiveCaptureZone alliedTrench;
    private ObjectiveCaptureZone centralTrench;

    private ObjectiveCaptureZone TrenchOf(Team team)
    {
        if ((alliedTrench == null || centralTrench == null) && objectives != null)
        {
            var zones = new List<ObjectiveCaptureZone>();

            foreach (ObjectiveCaptureZone zone in objectives)
            {
                if (zone != null)
                {
                    zones.Add(zone);
                }
            }

            Team[] sides = FrontLineRules.SidesOf(DistancesFrom(Team.AlliedPowers, zones));

            for (int i = 0; sides != null && i < sides.Length; i++)
            {
                if (sides[i] == Team.AlliedPowers) alliedTrench = zones[i];
                if (sides[i] == Team.CentralPowers) centralTrench = zones[i];
            }
        }

        return team == Team.AlliedPowers ? alliedTrench : team == Team.CentralPowers ? centralTrench : null;
    }

    // Where the two trenches are. False without a line to fight over.
    public bool TryGetTrenches(out Vector3 allied, out Vector3 central)
    {
        ObjectiveCaptureZone north = TrenchOf(Team.AlliedPowers);
        ObjectiveCaptureZone south = TrenchOf(Team.CentralPowers);
        allied = north != null ? north.transform.position : Vector3.zero;
        central = south != null ? south.transform.position : Vector3.zero;
        return north != null && south != null;
    }

    // While both sides prepare: how far a player is past his line (negative =
    // behind it) and which way is forward. False when he may go anywhere.
    // PlayerController holds its owner back by it; the server checks it too.
    public bool TryGetHeldLine(Team team, Vector3 position, out float metresPast, out Vector3 forward)
    {
        metresPast = float.NegativeInfinity;
        forward = Vector3.zero;

        if (CurrentPhase != RoundPhase.Live || CurrentFrontStage != FrontStage.Prepare)
        {
            return false;
        }

        ObjectiveCaptureZone own = TrenchOf(team);
        ObjectiveCaptureZone enemy = TrenchOf(AttackSecureRules.OtherTeam(team));

        if (own == null || enemy == null)
        {
            return false;
        }

        Vector3 from = own.transform.position;
        Vector3 to = enemy.transform.position;
        metresPast = FrontLineRules.MetresPast(position.x, position.z, from.x, from.z, to.x, to.z, prepareLineAhead);
        forward = to - from;
        forward.y = 0f;
        forward.Normalize();
        return true;
    }

    // ---- HUD ----

    private const float FrontBannerSeconds = 5f;

    private FrontStage shownFrontStage;
    private Team shownFrontTeam;
    private bool shownTrenchTaken;
    private float frontBannerUntil;

    // The letter the stage is about: the trench under attack, else the middle.
    private string FrontPointLetter(FrontStage stage, Team team)
    {
        if (objectives == null)
        {
            return "";
        }

        List<ObjectiveCaptureZone> zones = new List<ObjectiveCaptureZone>();

        foreach (ObjectiveCaptureZone zone in objectives)
        {
            if (zone != null)
            {
                zones.Add(zone);
            }
        }

        Team[] sides = FrontLineRules.SidesOf(DistancesFrom(Team.AlliedPowers, zones));
        Team wanted = stage == FrontStage.Assault ? AttackSecureRules.OtherTeam(team) : Team.Neutral;

        for (int i = 0; sides != null && i < sides.Length; i++)
        {
            if (sides[i] == wanted)
            {
                return zones[i].objectiveLetter;
            }
        }

        return "";
    }

    // Worked out once per stage: the points do not move.
    private string frontLetter = "";

    private void RefreshFrontStage()
    {
        FrontStage stage = CurrentFrontStage;
        Team team = FrontTeam;

        // The order changes once his side has its trench.
        ObjectiveCaptureZone trench = stage == FrontStage.Prepare ? TrenchOf(LocalPlayerTeam()) : null;
        bool trenchTaken = trench != null && trench.controllingTeam == LocalPlayerTeam();

        if (stage == shownFrontStage && team == shownFrontTeam && trenchTaken == shownTrenchTaken)
        {
            return;
        }

        shownFrontStage = stage;
        shownFrontTeam = team;
        shownTrenchTaken = trenchTaken;
        frontLetter = FrontPointLetter(stage, team);
        frontBannerUntil = stage != FrontStage.None ? Time.unscaledTime + FrontBannerSeconds : 0f;
    }

    private void DrawFrontRoundStatus(out string title, out string sub, out Color titleColor)
    {
        RefreshFrontStage();
        FrontStage stage = CurrentFrontStage;
        string order = FrontLineRules.Order(stage, FrontTeam, LocalPlayerTeam(), frontLetter, shownTrenchTaken);
        titleColor = Color.white;
        sub = roundsToWinMatch > 1 ? "ROUND " + RoundNumber + "   |   " + ScoreLine() : "";

        if (stage == FrontStage.Middle)
        {
            title = order;
            return;
        }

        int secondsLeft = PhaseSecondsRemaining;
        title = InOvertime ? "OVERTIME" : RoundRules.FormatClock(secondsLeft);
        titleColor = InOvertime ? new Color(1f, 0.6f, 0.15f)
            : secondsLeft <= 10 || (secondsLeft <= 60 && stage != FrontStage.Prepare) ? CentralColor : Color.white;
        sub = order + (sub.Length > 0 ? "   |   " + sub : "");
    }

    // The new order in large letters for a moment, when a stage starts. Clear
    // of the objective markers and the crosshair.
    private void DrawFrontBanner()
    {
        if (!IsFrontRound || CurrentPhase != RoundPhase.Live)
        {
            return;
        }

        Team local = LocalPlayerTeam();
        Camera viewer = PlayerNetworkSetup.LocalPlayerCamera;

        // At the line: why he gets no further.
        if (viewer != null && viewer.isActiveAndEnabled && TryGetHeldLine(local, viewer.transform.position, out float past, out _) && past > -1f)
        {
            DrawShadowedLabel(new Rect(0f, GuiScale.Height * 0.24f, GuiScale.Width, 44f),
                "DIG IN, PREPARE TO ATTACK IN " + RoundRules.FormatClock(PhaseSecondsRemaining), statusTitleStyle,
                new Color(1f, 0.85f, 0.4f));
            return;
        }

        if (Time.unscaledTime > frontBannerUntil)
        {
            return;
        }

        bool theirs = FrontTeam != Team.Neutral && local != Team.Neutral && local != FrontTeam;
        float fade = Mathf.Clamp01(frontBannerUntil - Time.unscaledTime);
        Color color = theirs ? CentralColor : new Color(1f, 0.85f, 0.4f);
        color.a = fade;
        DrawShadowedLabel(new Rect(0f, GuiScale.Height * 0.24f, GuiScale.Width, 44f),
            FrontLineRules.Order(CurrentFrontStage, FrontTeam, local, frontLetter, shownTrenchTaken), statusTitleStyle, color);
    }
}
