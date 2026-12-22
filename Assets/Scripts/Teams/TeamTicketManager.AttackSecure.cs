using System.Collections.Generic;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Attack and Secure, run by the server on top of the normal round cycle.
// The rules (sector order, when a sector falls, overtime, who pays tickets)
// are in AttackSecureRules.cs and unit-tested.
//
// Each round: one team attacks (sides swap every round by default) and every
// objective starts held by the defenders. Only the active sector can be
// captured; the others are locked. Taking every point in the active sector
// locks it to the attackers, refills the sector clock, gives the attackers
// bonus tickets and opens the next sector. Spawns follow on their own:
// players may spawn on points their team fully holds, so the attackers'
// forward spawns move up as sectors fall.
//
// Conquest is the original mode and is untouched by this file; Front Line (the
// default) is in TeamTicketManager.FrontLine.cs.
public partial class TeamTicketManager
{
    [Header("Game Mode")]
    [Tooltip("Front Line: take your trench, dig in, hold the middle, then attack the enemy trench. Conquest: hold most " +
        "objectives to drain the enemy's tickets. Attack and Secure: one team takes the objectives sector by sector " +
        "against the clock. The host can switch mode from the host panel.")]
    public GameMode gameMode = GameMode.FrontLine;

    [Header("Attack and Secure")]
    [Tooltip("The team that attacks in round 1.")]
    public Team firstAttackingTeam = Team.AlliedPowers;

    [Tooltip("Swap attackers and defenders every round, so in a best-of-three both teams attack.")]
    public bool swapAttackersEachRound = true;

    [Tooltip("Minutes the attackers have to take each sector. The clock refills when a sector falls.")]
    public float sectorTimeMinutes = 5f;

    [Tooltip("Attacker tickets at the start of a round. Each attacker death costs one; the defenders have no limit.")]
    public int attackerStartingTickets = 300;

    [Tooltip("Tickets the attackers gain each time they take a sector.")]
    public int attackerTicketsPerSector = 100;

    [Tooltip("Overtime holds this many seconds after the last attacker leaves a point (or goes down), so a teammate " +
        "stepping in to replace them keeps it alive.")]
    public float overtimeGraceSeconds = 2f;

    // Set before the server starts (the dedicated server's -mode option) and
    // applied when it does.
    public static GameMode? PendingGameMode;

    private readonly SyncVar<GameMode> syncGameMode = new SyncVar<GameMode>();
    private readonly SyncVar<Team> syncAttacker = new SyncVar<Team>();
    private readonly SyncVar<int> syncActiveSector = new SyncVar<int>();
    private readonly SyncVar<int> syncSectorCount = new SyncVar<int>();
    private readonly SyncVar<bool> syncOvertime = new SyncVar<bool>();

    // Neutral when the current round is not an Attack and Secure round.
    private Team attacker = Team.Neutral;
    private int activeSector;
    private int sectorCount;
    private bool overtime;
    private float lastPressingTime = float.NegativeInfinity;

    private readonly List<ObjectiveCaptureZone> sectorZones = new List<ObjectiveCaptureZone>();
    private int[] zoneSectors = new int[0];
    private Team[] zoneOwners = new Team[0];

    public GameMode CurrentGameMode => IsRemoteClientOnly ? syncGameMode.Value : gameMode;

    // Attacker is set only once a round has been set up in this mode, so an
    // offline game or a mode switch waiting for the next round plays as
    // before.
    public Team Attacker => IsRemoteClientOnly ? syncAttacker.Value : attacker;
    public bool IsAttackRound => Attacker != Team.Neutral;
    public Team Defender => AttackSecureRules.OtherTeam(Attacker);

    // 0-based; SectorCount once every sector has fallen.
    public int ActiveSector => IsRemoteClientOnly ? syncActiveSector.Value : activeSector;
    public int SectorCount => IsRemoteClientOnly ? syncSectorCount.Value : sectorCount;
    public bool InOvertime => IsRemoteClientOnly ? syncOvertime.Value : overtime;

    // False for defenders in an Attack and Secure round: they have no limit.
    public bool PaysTickets(Team team)
    {
        return !IsAttackRound || AttackSecureRules.PaysTickets(GameMode.AttackAndSecure, team, Attacker);
    }

    private bool UsesObjectiveBleed => !IsAttackRound && !IsFrontRound;

    // ---- Host controls ----

    // Switches mode. Takes effect straight away in warmup; otherwise the
    // match restarts in the new mode.
    public void ServerSetGameMode(GameMode mode)
    {
        if (!IsServerInitialized || mode == gameMode)
        {
            return;
        }

        gameMode = mode;
        syncGameMode.Value = mode;
        Debug.Log("Game mode: " + AttackSecureRules.DisplayName(mode) + ".");

        if (phase != RoundPhase.Warmup)
        {
            ServerStartPreRound(true);
        }
        else
        {
            frontWarmupSet = false;
        }
    }

    private void ServerApplyPendingGameMode()
    {
        if (PendingGameMode.HasValue)
        {
            gameMode = PendingGameMode.Value;
            PendingGameMode = null;
        }

        syncGameMode.Value = gameMode;
    }

    // ---- Round setup ----

    // Called after the world reset, once the round number is known.
    private void ServerSetUpGameModeForRound()
    {
        syncGameMode.Value = gameMode;
        overtime = false;
        activeSector = 0;
        sectorZones.Clear();
        zoneSectors = new int[0];
        ServerClearFrontLine();

        RefreshObjectivesList();

        if (gameMode == GameMode.FrontLine && objectives != null && ServerSetUpFrontLine())
        {
            attacker = Team.Neutral;
            sectorCount = 0;
            ServerSyncAttackState();
            return;
        }

        if (gameMode == GameMode.AttackAndSecure && objectives != null)
        {
            foreach (ObjectiveCaptureZone zone in objectives)
            {
                if (zone != null)
                {
                    sectorZones.Add(zone);
                }
            }
        }

        if (sectorZones.Count == 0)
        {
            if (gameMode == GameMode.AttackAndSecure)
            {
                Debug.LogWarning("[Attack and Secure] No objectives in the scene; playing Conquest instead.");
            }

            attacker = Team.Neutral;
            sectorCount = 0;
            ServerSyncAttackState();
            return;
        }

        // Letter order first, so equal distances fall back to A, B, C.
        sectorZones.Sort((a, b) => string.CompareOrdinal(a.objectiveLetter, b.objectiveLetter));

        attacker = AttackSecureRules.AttackerForRound(firstAttackingTeam, roundNumber, swapAttackersEachRound);
        Team defender = AttackSecureRules.OtherTeam(attacker);

        zoneSectors = AttackSecureRules.AssignSectors(DistancesFrom(attacker, sectorZones), ManualSectors(), attacker);
        sectorCount = AttackSecureRules.SectorCount(zoneSectors);
        lastPressingTime = float.NegativeInfinity;

        for (int i = 0; i < sectorZones.Count; i++)
        {
            sectorZones[i].ServerSetAttackState(defender, zoneSectors[i] != activeSector);
        }

        ServerSetTickets(attacker, attackerStartingTickets);
        ServerSyncAttackState();

        Debug.Log("[Attack and Secure] Round " + roundNumber + ": " + attacker + " attack " + sectorCount
            + " sector(s) " + DescribeSectors() + ".");
    }

    // How far each objective lies along the line from a team's base to the
    // enemy's. Without both bases, letter order stands in.
    private static float[] DistancesFrom(Team team, List<ObjectiveCaptureZone> zones)
    {
        float[] distances = new float[zones.Count];
        Transform attackBase = TeamSpawnArea.GetSpawnPoint(team);
        Transform defendBase = TeamSpawnArea.GetSpawnPoint(AttackSecureRules.OtherTeam(team));

        if (attackBase == null || defendBase == null)
        {
            for (int i = 0; i < distances.Length; i++)
            {
                distances[i] = team == Team.CentralPowers ? -i : i;
            }

            return distances;
        }

        Vector3 from = attackBase.position;
        Vector3 direction = defendBase.position - from;
        direction.y = 0f;
        direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;

        for (int i = 0; i < distances.Length; i++)
        {
            Vector3 offset = zones[i].transform.position - from;
            offset.y = 0f;
            distances[i] = Vector3.Dot(offset, direction);
        }

        return distances;
    }

    private int[] ManualSectors()
    {
        int[] manual = new int[sectorZones.Count];

        for (int i = 0; i < manual.Length; i++)
        {
            manual[i] = sectorZones[i].attackSector;
        }

        return manual;
    }

    private string DescribeSectors()
    {
        System.Text.StringBuilder text = new System.Text.StringBuilder();

        for (int sector = 0; sector < sectorCount; sector++)
        {
            text.Append(sector == 0 ? "" : " -> ").Append('[');

            bool first = true;

            for (int i = 0; i < sectorZones.Count; i++)
            {
                if (zoneSectors[i] == sector)
                {
                    text.Append(first ? "" : " ").Append(sectorZones[i].objectiveLetter);
                    first = false;
                }
            }

            text.Append(']');
        }

        return text.ToString();
    }

    private float SectorSeconds => Mathf.Max(10f, sectorTimeMinutes * 60f);

    // ---- Live round ----

    // Replaces the plain round time limit while an attack round is live.
    private void ServerTickAttackRound()
    {
        if (ServerIsActiveSectorTaken())
        {
            ServerAdvanceSector();
            return;
        }

        bool timeUp = TickPhaseTimer();

        if (ServerAttackersPressing())
        {
            lastPressingTime = Time.time;
        }

        bool pressing = Time.time - lastPressingTime <= Mathf.Max(0f, overtimeGraceSeconds);

        switch (AttackSecureRules.TimerOutcome(timeUp, pressing))
        {
            case AttackTimerOutcome.Overtime:
                if (!overtime)
                {
                    overtime = true;
                    syncOvertime.Value = true;
                    Debug.Log("[Attack and Secure] Overtime: " + attacker + " are still on a point.");
                }

                break;

            case AttackTimerOutcome.DefendersWin:
                Debug.Log("[Attack and Secure] " + Defender + " held sector " + (activeSector + 1) + ".");
                EndRound(AttackSecureRules.WinFor(Defender), RoundEndReason.AttackHeld);
                break;
        }
    }

    private bool ServerIsActiveSectorTaken()
    {
        // Checked every frame: reuse one array.
        if (zoneOwners.Length != sectorZones.Count)
        {
            zoneOwners = new Team[sectorZones.Count];
        }

        for (int i = 0; i < zoneOwners.Length; i++)
        {
            zoneOwners[i] = sectorZones[i] != null ? sectorZones[i].controllingTeam : Team.Neutral;
        }

        return AttackSecureRules.IsSectorTaken(zoneSectors, zoneOwners, activeSector, attacker);
    }

    private bool ServerAttackersPressing()
    {
        for (int i = 0; i < sectorZones.Count; i++)
        {
            ObjectiveCaptureZone zone = sectorZones[i];

            if (zone == null || zoneSectors[i] != activeSector)
            {
                continue;
            }

            int attackersOnPoint = attacker == Team.AlliedPowers ? zone.AlliedPowerCount : zone.CentralPowerCount;
            bool fullyHeld = Mathf.Abs(zone.ControlPercent) >= 99.5f;

            if (AttackSecureRules.IsPressing(attackersOnPoint, zone.controllingTeam, fullyHeld, attacker))
            {
                return true;
            }
        }

        return false;
    }

    private void ServerAdvanceSector()
    {
        int takenSectorNumber = activeSector + 1;

        for (int i = 0; i < sectorZones.Count; i++)
        {
            if (sectorZones[i] != null && zoneSectors[i] == activeSector)
            {
                sectorZones[i].ServerSetAttackState(attacker, true);
            }
        }

        activeSector++;
        overtime = false;

        if (activeSector >= sectorCount)
        {
            ServerSyncAttackState();
            Debug.Log("[Attack and Secure] " + attacker + " took every sector.");
            EndRound(AttackSecureRules.WinFor(attacker), RoundEndReason.SectorsTaken);
            return;
        }

        for (int i = 0; i < sectorZones.Count; i++)
        {
            if (sectorZones[i] != null && zoneSectors[i] == activeSector)
            {
                sectorZones[i].ServerSetLocked(false);
            }
        }

        ObserversSectorTaken(takenSectorNumber, attacker);

        // Fresh clock for the new sector, and reinforcements.
        ServerSetPhase(RoundPhase.Live, SectorSeconds);
        ServerSetTickets(attacker, GetTickets(attacker) + Mathf.Max(0, attackerTicketsPerSector));
        ServerSyncAttackState();

        Debug.Log("[Attack and Secure] Sector " + activeSector + " taken; sector " + (activeSector + 1) + " of "
            + sectorCount + " is open.");
    }

    private void ServerSyncAttackState()
    {
        syncAttacker.Value = attacker;
        syncActiveSector.Value = activeSector;
        syncSectorCount.Value = sectorCount;
        syncOvertime.Value = overtime;
    }

    private void ServerSetTickets(Team team, int tickets)
    {
        if (team == Team.AlliedPowers)
        {
            alliedPowersTickets = Mathf.Max(0, tickets);
        }
        else if (team == Team.CentralPowers)
        {
            centralPowersTickets = Mathf.Max(0, tickets);
        }

        syncAlliedTickets.Value = alliedPowersTickets;
        syncCentralTickets.Value = centralPowersTickets;
        OnTicketsChanged?.Invoke();
    }

    // ---- HUD ----

    private const float SectorBannerSeconds = 5f;

    private string sectorBanner = "";
    private bool sectorBannerGood;
    private float sectorBannerUntil;

    [ObserversRpc]
    private void ObserversSectorTaken(int sectorNumber, Team takenBy)
    {
        Team local = LocalPlayerTeam();

        if (local == Team.Neutral)
        {
            sectorBanner = "SECTOR " + sectorNumber + " TAKEN";
            sectorBannerGood = true;
        }
        else if (local == takenBy)
        {
            sectorBanner = "SECTOR " + sectorNumber + " TAKEN - ADVANCE";
            sectorBannerGood = true;
        }
        else
        {
            sectorBanner = "SECTOR " + sectorNumber + " LOST - FALL BACK";
            sectorBannerGood = false;
        }

        sectorBannerUntil = Time.unscaledTime + SectorBannerSeconds;
    }

    private void DrawSectorBanner()
    {
        if (sectorBanner.Length == 0 || Time.unscaledTime > sectorBannerUntil)
        {
            return;
        }

        Color color = sectorBannerGood ? AlliedColor : CentralColor;
        DrawShadowedLabel(new Rect(0f, 96f, GuiScale.Width, 40f), sectorBanner, statusTitleStyle, color);
    }

    // The local player's team as the scoreboard knows it, else the team the
    // deploy screen last spawned them on.
    private Team LocalPlayerTeam()
    {
        if (IsClientInitialized && syncScores.TryGetValue(ClientManager.Connection.ClientId, out PlayerScore score)
            && score.Team != Team.Neutral)
        {
            return score.Team;
        }

        return ClassSelectHud.LastKnownTeam;
    }

    // "ATTACKING" / "DEFENDING" for a team, or empty outside an attack round.
    public string RoleLabel(Team team)
    {
        if (!IsAttackRound || team == Team.Neutral)
        {
            return "";
        }

        return team == Attacker ? "ATTACKING" : "DEFENDING";
    }

    private void DrawAttackRoundStatus(out string title, out string sub, out Color titleColor)
    {
        int secondsLeft = PhaseSecondsRemaining;

        if (InOvertime)
        {
            title = "OVERTIME";
            titleColor = new Color(1f, 0.6f, 0.15f);
        }
        else
        {
            title = RoundRules.FormatClock(secondsLeft);
            titleColor = secondsLeft <= 60 ? CentralColor : Color.white;
        }

        Team local = LocalPlayerTeam();
        string role = RoleLabel(local);
        int sector = Mathf.Min(ActiveSector + 1, Mathf.Max(1, SectorCount));

        sub = (role.Length > 0 ? role + "   |   " : TeamName(Attacker).ToUpper() + " ATTACKING   |   ")
            + "SECTOR " + sector + " / " + SectorCount;

        if (roundsToWinMatch > 1)
        {
            sub += "   |   ROUND " + RoundNumber + "   |   " + ScoreLine();
        }
    }

    private string AttackReasonLine(MatchState result)
    {
        if (LastEndReason == RoundEndReason.SectorsTaken)
        {
            return TeamName(Attacker) + " took every sector";
        }

        int sector = Mathf.Min(ActiveSector + 1, Mathf.Max(1, SectorCount));
        return TeamName(Defender) + " held sector " + sector + " of " + SectorCount;
    }

    private static string TeamName(Team team)
    {
        return team == Team.AlliedPowers ? "Allied Powers" : team == Team.CentralPowers ? "Central Powers" : "";
    }
}
