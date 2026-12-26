using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// The Officer's fire support, run by the server. On this manager like the
// other effects that must outlive whoever started them: the officer may be
// dead before his shells land. StrikeCaller is the officer's side of it (menu,
// marking), StrikeRules has every number.
public partial class FortificationManager
{
    [Header("Officer Fire Support")]
    [Tooltip("Furthest a target can be marked, in metres.")]
    public float strikeRange = 600f;

    [Tooltip("Shells never land closer to an enemy base spawn point than this, in metres.")]
    public float strikeSpawnMargin = 15f;

    [Tooltip("A creeping barrage starts no closer to the officer than this, in metres.")]
    public float strikeCallerMargin = 15f;

    private readonly Dictionary<(int client, StrikeType type), float> serverStrikeReadyAt = new Dictionary<(int, StrikeType), float>();

    // How the strike lies on the ground: which way its pattern runs, and for one
    // across the whole front its mark in the middle of it. The officer's marker
    // and the server both ask.
    public static void LayStrike(StrikeType type, Team team, Vector3 caller, ref Vector3 target, out Vector3 ahead)
    {
        ahead = Vector3.forward;
        StrikeLie lie = StrikeRules.Get(type).Lie;

        if (lie == StrikeLie.UpToTheMark)
        {
            ahead = Level(target - caller);
        }
        else if (lie == StrikeLie.AcrossTheFront && TeamSpawnArea.TryGetCentre(team, out Vector3 home)
            && TeamSpawnArea.TryGetCentre(AttackSecureRules.OtherTeam(team), out Vector3 enemy))
        {
            ahead = Level(enemy - home);
            Vector3 right = new Vector3(ahead.z, 0f, -ahead.x);
            target -= right * Vector3.Dot(target - home, right);
        }
    }

    private static Vector3 Level(Vector3 way)
    {
        way.y = 0f;
        return way.sqrMagnitude > 0.01f ? way.normalized : Vector3.forward;
    }

    // x metres to the right of the mark and z ahead of it.
    public static Vector3 StrikeSpot(Vector3 target, Vector3 ahead, float x, float z)
    {
        return target + new Vector3(ahead.z, 0f, -ahead.x) * x + ahead * z;
    }

    private static float MetresOutside(StrikeType type, Vector3 target, Vector3 ahead, Vector3 spot)
    {
        Vector3 off = spot - target;
        return StrikeRules.DistanceTo(type, Vector3.Dot(off, new Vector3(ahead.z, 0f, -ahead.x)), Vector3.Dot(off, ahead));
    }

    // Why a strike cannot be called there, or null if it can. The officer's
    // own game asks for the HUD, the server again when he calls.
    public string StrikeRefusal(StrikeType type, Team team, Vector3 caller, Vector3 target)
    {
        TeamTicketManager rounds = TeamTicketManager.Instance;

        if (rounds != null && !GarrisonRules.PhaseFires(rounds.CurrentPhase))
        {
            return "THE GUNS ARE SILENT";
        }

        if (rounds != null && rounds.CurrentFrontStage == FrontStage.Prepare)
        {
            return "NOT UNTIL THE MIDDLE OPENS";
        }

        if (Vector3.Distance(caller, target) > strikeRange)
        {
            return "TOO FAR";
        }

        LayStrike(type, team, caller, ref target, out Vector3 ahead);

        // It starts on his side of the mark: not on his own head.
        if (StrikeRules.Get(type).Lie == StrikeLie.UpToTheMark && MetresOutside(type, target, ahead, caller) < strikeCallerMargin)
        {
            return "TOO CLOSE, IT STARTS " + Mathf.RoundToInt(StrikeRules.Get(type).Behind) + " M SHORT OF THE MARK";
        }

        bool Reaches(Vector3 spawn) => MetresOutside(type, target, ahead, spawn) < strikeSpawnMargin;

        foreach (TeamSpawnArea area in SpawnAreas())
        {
            if (area == null || area.team == team)
            {
                continue;
            }

            if (area.transform.childCount == 0 && Reaches(area.transform.position))
            {
                return "TOO CLOSE TO THEIR SPAWN";
            }

            foreach (Transform point in area.transform)
            {
                if (Reaches(point.position))
                {
                    return "TOO CLOSE TO THEIR SPAWN";
                }
            }
        }

        return null;
    }

    // Part of the scene, so looked up once.
    private TeamSpawnArea[] spawnAreas;

    private TeamSpawnArea[] SpawnAreas()
    {
        if (spawnAreas == null || spawnAreas.Length == 0 || spawnAreas[0] == null)
        {
            spawnAreas = FindObjectsByType<TeamSpawnArea>();
        }

        return spawnAreas;
    }

    // ---- Server ----

    [ServerRpc(RequireOwnership = false)]
    public void RequestStrike(StrikeType type, Vector3 target, NetworkConnection sender = null)
    {
        if (sender == null || sender.FirstObject == null || !StrikeRules.Exists(type) || !ServerValidation.IsFinite(target))
        {
            return;
        }

        PlayerNetworkSetup setup = sender.FirstObject.GetComponent<PlayerNetworkSetup>();
        PlayerNetworkHealth health = sender.FirstObject.GetComponent<PlayerNetworkHealth>();

        if (setup == null || setup.AssignedClass != PlayerClass.Officer || (health != null && health.State != PlayerLifeState.Alive))
        {
            return;
        }

        (int, StrikeType) key = (sender.ClientId, type);
        float wait = serverStrikeReadyAt.TryGetValue(key, out float readyAt) ? readyAt - Time.time : 0f;
        string refusal = wait > 0f ? "NOT READY" : StrikeRefusal(type, setup.AssignedTeam, setup.transform.position, target);

        if (refusal != null)
        {
            TargetStrikeAnswer(sender, type, refusal, 0f, Mathf.Max(0f, wait));
            return;
        }

        float delay = StrikeRules.Delay(type, Vector3.Distance(setup.transform.position, target));
        float cooldown = StrikeRules.Cooldown(type, OfficersOn(setup.AssignedTeam)) * EliteRules.CallWait(setup.EliteStats);
        int seed = Random.Range(1, int.MaxValue);
        serverStrikeReadyAt[key] = Time.time + cooldown;
        Debug.Log("[Strikes] " + type + " called by client " + sender.ClientId + ", first shell in " + delay.ToString("0.0") + " s.");

        LayStrike(type, setup.AssignedTeam, setup.transform.position, ref target, out Vector3 ahead);
        TargetStrikeAnswer(sender, type, null, delay, cooldown);
        ObserversStrike(type, target, ahead, setup.AssignedTeam, seed, delay);
        RunPersistentEffect(ServerStrike(type, target, ahead, setup, seed, delay));

        if (StrikeRules.Get(type).Effect == StrikeEffect.Gas)
        {
            RunPersistentEffect(ServerGas(GasField.Add(type, target, ahead, seed, Time.time + delay), setup));
        }
    }

    // Whoever he is by now: he may have died and come back since. While he is
    // dead, the body that called it: still good for the credit.
    private PlayerNetworkSetup FindCaller(PlayerNetworkSetup officer, Team team)
    {
        PlayerNetworkSetup caller = officer.ServerStillPlays ? FindPlayerByClientId(officer.ServerClientId) : null;
        return caller != null && caller.AssignedTeam == team ? caller : officer;
    }

    // A client id is given out again: whoever gets it next starts afresh.
    public void ServerForgetCaller(int clientId)
    {
        foreach (StrikeType type in System.Enum.GetValues(typeof(StrikeType)))
        {
            serverStrikeReadyAt.Remove((clientId, type));
        }

        serverWhistleReadyAt.Remove(clientId);
        serverMortars.Remove(clientId);
        ServerNoteClass(clientId, Team.Neutral, false);
    }

    // ---- The Officer's whistle (PlayerNetworkSetup.Boosts) ----
    // Here for the same reason as his strikes: the wait outlives him.
    private readonly Dictionary<int, float> serverWhistleReadyAt = new Dictionary<int, float>();
    private float clientWhistleReadyAt;

    public float WhistleWaitLeft => Mathf.Max(0f, clientWhistleReadyAt - Time.time);

    public void ClientNoteWhistle(float wait) => clientWhistleReadyAt = Time.time + wait;

    // wait: till the next one, or what is left of the last.
    public bool ServerTryWhistle(int clientId, Team team, float share, out float wait)
    {
        // His own count began a trip over the network earlier.
        const float early = 0.5f;
        wait = serverWhistleReadyAt.TryGetValue(clientId, out float readyAt) ? readyAt - Time.time : 0f;

        if (wait > early)
        {
            return false;
        }

        wait = BoostRules.WhistleWait(OfficersOn(team)) * share;
        serverWhistleReadyAt[clientId] = Time.time + wait;
        return true;
    }

    // ---- How many Officers a side has ----
    // Everyone who came in as one, till he comes in as something else or leaves: one who is
    // dead for the moment counts. What is ready again already, or on its way to it, stays so.
    private readonly Dictionary<int, Team> serverOfficers = new Dictionary<int, Team>();
    private readonly SyncVar<int> syncAlliedOfficers = new SyncVar<int>();
    private readonly SyncVar<int> syncCentralOfficers = new SyncVar<int>();

    public int OfficersOn(Team team) => team == Team.CentralPowers ? syncCentralOfficers.Value : syncAlliedOfficers.Value;

    public void ServerNoteClass(int clientId, Team team, bool officer)
    {
        if (officer)
        {
            serverOfficers[clientId] = team;
        }
        else
        {
            serverOfficers.Remove(clientId);
        }

        ServerCountOfficers();
    }

    private void ServerCountOfficers()
    {
        if (!IsServerInitialized)
        {
            return;
        }

        int allied = 0, central = 0;

        foreach (Team team in serverOfficers.Values)
        {
            if (team == Team.CentralPowers) central++; else allied++;
        }

        syncAlliedOfficers.Value = allied;
        syncCentralOfficers.Value = central;
    }

    // A gas grenade goes off (PlayerNetworkSetup.ServerExplode). The gas outlives whoever threw it.
    public void ServerReleaseGas(Vector3 position, Team team, PlayerNetworkSetup thrower)
    {
        GasField field = GasField.Release(position, team, thrower.ServerClientId, Time.time);
        ObserversGasGrenade(position, team, thrower.ServerClientId);
        RunPersistentEffect(ServerGas(field, thrower, "Gas grenade"));
    }

    [ObserversRpc]
    private void ObserversGasGrenade(Vector3 position, Team team, int thrower) => ShellBarrage.ShowGasGrenade(position, team, thrower, Time.time);

    [TargetRpc]
    private void TargetGasGrenadeLying(NetworkConnection connection, Vector3 position, Team team, int thrower, float since)
    {
        if (!IsServerInitialized)
        {
            ShellBarrage.ShowGasGrenade(position, team, thrower, Time.time - since);
        }
    }

    // A barrage knows no sides: everyone in it without a mask, the officer's own men
    // too (their deaths are nobody's kill). A grenade spares its side (GasRules.Harms). Not the downed: they could do
    // nothing about it. The garrison has its masks on.
    private IEnumerator ServerGas(GasField field, PlayerNetworkSetup officer, string label = "Gas")
    {
        Team team = officer.ServerSide;
        var tick = new WaitForSeconds(GasRules.TickSeconds);

        while (Time.time < field.Start + field.Size.Seconds)
        {
            yield return tick;

            PlayerNetworkSetup caller = FindCaller(officer, team);

            foreach (PlayerNetworkHealth man in FindObjectsByType<PlayerNetworkHealth>())
            {
                if (man.State != PlayerLifeState.Alive || !man.TryGetComponent(out PlayerNetworkSetup who) || !field.Harms(who.AssignedTeam, who.ServerClientId))
                {
                    continue;
                }

                float damage = GasRules.Damage(field.ThicknessAt(man.transform.position), who.Masked, GasRules.TickSeconds);

                if (damage <= 0f)
                {
                    continue;
                }

                PlayerNetworkSetup credit = who.AssignedTeam != team ? caller : null;
                bool killed = man.ServerTakeGas(damage, credit, label);

                if (credit != null && man.State != PlayerLifeState.Alive)
                {
                    credit.ServerReportHit(damage, killed, false);
                }
            }
        }
    }

    private IEnumerator ServerStrike(StrikeType type, Vector3 target, Vector3 ahead, PlayerNetworkSetup officer, int seed, float delay)
    {
        Team team = officer.ServerSide;
        StrikeStats stats = StrikeRules.Get(type);
        float start = Time.time + delay;

        foreach (StrikeShell shell in StrikeRules.Plan(type, seed))
        {
            while (Time.time < start + shell.Time)
            {
                yield return null;
            }

            Vector3 at = StrikeSpot(target, ahead, shell.X, shell.Z);

            // It strikes, lies there for a moment, and only then goes off.
            if (stats.Fuse > 0f)
            {
                at.y = ShellBarrage.GroundY(at, out _);
                PlayerNetworkSetup.ServerBlast(at + Vector3.up * 0.5f, StrikeRules.FallsOnHim, 0f, team, FindCaller(officer, team), stats.KillLabel, StrikeRules.FallsOnHim);
                RunPersistentEffect(ServerShellBursts(stats, at, team, officer));
                continue;
            }

            at.y = ShellBarrage.SurfaceY(at);

            if (stats.Effect == StrikeEffect.Smoke)
            {
                SmokeField.Add(at, SmokeRules.Shell); // the garrison shoots badly through it
            }

            if (stats.Effect == StrikeEffect.Flare)
            {
                ServerRunFlare(at + Vector3.up * stats.BurstHeight, Vector3.zero, team, StrikeRules.FlareSeconds, StrikeRules.FlareRadius, true);
            }

            ServerBurst(stats, at, team, officer);
        }
    }

    private IEnumerator ServerShellBursts(StrikeStats stats, Vector3 at, Team team, PlayerNetworkSetup officer)
    {
        yield return new WaitForSeconds(stats.Fuse);
        ServerBurst(stats, at, team, officer);
    }

    private void ServerBurst(StrikeStats stats, Vector3 at, Team team, PlayerNetworkSetup officer)
    {
        if (stats.DirectHit > 0f)
        {
            PlayerNetworkSetup.ServerBlast(at + Vector3.up * 0.5f, Mathf.Max(stats.BlastRadius, stats.DirectHit), stats.MaxDamage,
                team, FindCaller(officer, team), stats.KillLabel, stats.DirectHit);
        }

        if (stats.Effect != StrikeEffect.Blast)
        {
            return;
        }

        if (TerrainDigManager.Instance != null)
        {
            TerrainDigManager.Instance.ServerAddCrater(at, stats.CraterScale);
        }

        // No hit markers for these: a barrage on a wire belt would be
        // nothing but markers.
        ServerDamageStructuresInRadius(at, stats.BlastRadius, stats.StructureDamage, DamageType.Explosive, team);
    }

    // A new round: nothing in the air, and every strike ready again.
    private void ServerClearStrikes()
    {
        serverStrikeReadyAt.Clear();
        serverWhistleReadyAt.Clear();
        ServerForgetMortars();
        serverOfficers.Clear();
        ServerCountOfficers();
        GasField.ClearAll();
        SmokeField.ClearAll();

        ObserversStrikesCleared();
    }

    // ---- Clients ----

    private readonly float[] clientStrikeReadyAt = new float[StrikeRules.MenuSlots];

    // For the officer who called: what he is told, and when his shells land.
    public string StrikeMessage { get; private set; } = "";
    public float StrikeMessageUntil { get; private set; }
    public float StrikeLandsAt { get; private set; }

    public float StrikeCooldownLeft(StrikeType type) => Mathf.Max(0f, clientStrikeReadyAt[(int)type] - Time.time);

    [TargetRpc]
    private void TargetStrikeAnswer(NetworkConnection connection, StrikeType type, string refusal, float delay, float cooldown)
    {
        clientStrikeReadyAt[(int)type] = Time.time + cooldown;
        bool coming = string.IsNullOrEmpty(refusal);
        StrikeMessage = coming ? StrikeRules.Get(type).Name.ToUpper() : refusal;
        StrikeLandsAt = coming ? Time.time + delay : 0f;
        StrikeMessageUntil = Time.time + (coming ? delay + 1f : 2.5f);
    }

    [ObserversRpc]
    private void ObserversStrike(StrikeType type, Vector3 target, Vector3 ahead, Team team, int seed, float delay)
    {
        StrikeStats stats = StrikeRules.Get(type);
        bool friendly = ClassSelectHud.LastKnownTeam == team;

        if (friendly || stats.WarnsEnemy)
        {
            // One is not seen from the far end of a whole front.
            int signals = stats.HalfWidth > 60f ? 3 : 1;

            for (int i = 0; i < signals; i++)
            {
                Vector3 at = StrikeSpot(target, ahead, signals == 1 ? 0f : (i - 1) * stats.HalfWidth * 0.66f, 0f);

                if (signals > 1)
                {
                    at.y = ShellBarrage.SurfaceY(at);
                }

                StrikeSignal.Show(at, friendly, stats.WarnsEnemy, delay + stats.Lasts);
            }

            // What explodes has its whole ground marked, not only the middle of it.
            if (stats.Effect == StrikeEffect.Blast)
            {
                StrikeArea.Show(type, target, ahead, friendly, delay + stats.Lasts + stats.Fuse);
            }
        }

        ShellBarrage.ShowStrike(type, target, ahead, team, seed, delay);
    }

    // since: seconds since the first shell of it (before it: less than 0).
    [TargetRpc]
    private void TargetGasLying(NetworkConnection connection, StrikeType type, Vector3 mark, Vector3 ahead, int seed, float since)
    {
        if (!IsServerInitialized && StrikeRules.Exists(type))
        {
            ShellBarrage.ShowGas(type, mark, ahead, seed, Time.time - since);
        }
    }

    [ObserversRpc]
    private void ObserversStrikesCleared()
    {
        ClientClearStrikes();
    }

    private void ClientClearStrikes()
    {
        ClientForgetMortar();
        clientWhistleReadyAt = 0f;
        System.Array.Clear(clientStrikeReadyAt, 0, clientStrikeReadyAt.Length);
        StrikeMessageUntil = 0f;
        StrikeSignal.ClearAll();
        StrikeArea.ClearAll();
        ShellBarrage.ClearStrikes();
        GasField.ClearAll();
    }

    public override void OnStartNetwork()
    {
        base.OnStartNetwork();
        serverStrikeReadyAt.Clear();
        ServerForgetMortars();
        ClientForgetMortar();
        serverOfficers.Clear();
        serverWhistleReadyAt.Clear();
        clientWhistleReadyAt = 0f;
        System.Array.Clear(clientStrikeReadyAt, 0, clientStrikeReadyAt.Length);
        StrikeMessageUntil = 0f;
    }
}
