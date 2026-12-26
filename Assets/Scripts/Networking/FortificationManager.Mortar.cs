using System.Collections;
using System.Collections.Generic;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// The Support's trench mortar, run by the server: where it may stand, how many bombs its owner has,
// where each comes down and what it does there. It is one of the deployables like the ammo box (one
// a man, nothing solid, gone with the next round). Numbers in MortarRules, his own part in
// MortarCrew. His bombs outlive him: dying is no way to have a new one.
public partial class FortificationManager
{
    private class MortarStock
    {
        public int bombs = MortarRules.Bombs;
        public float lastAt = -999f;
        public float refill = MortarRules.RefillSeconds;
        public float firmAt = -999f; // after it was set down
        public Vector3? from; // where the last bomb was fired
        public int quirk;     // how this one throws off (MortarRules.Quirk): never told to anybody
        public int sights;    // where its dials begin (MortarRules.Sights): he has the table for it

        public int Now => MortarRules.BombsAt(bombs, Time.time - lastAt, refill);
    }

    private readonly Dictionary<int, MortarStock> serverMortars = new Dictionary<int, MortarStock>();
    private readonly Dictionary<int, float> serverMortarSetAt = new Dictionary<int, float>();

    // What a player's reach may be off by on its way here.
    private const float MortarReach = 2.4f;

    private MortarStock ServerStock(int clientId)
    {
        if (!serverMortars.TryGetValue(clientId, out MortarStock stock))
        {
            serverMortars[clientId] = stock = new MortarStock();
        }

        return stock;
    }

    // ---- Where it may stand ----

    // In front of a man who stands there looking that way; both his own game and the server ask.
    public static bool MortarSpot(Vector3 feet, Vector3 ahead, out Vector3 at, out string refusal)
    {
        ahead.y = 0f;
        ahead = ahead.sqrMagnitude > 0.001f ? ahead.normalized : Vector3.forward;
        at = feet + ahead * MortarGun.CrewBehind;
        refusal = null;

        if (FirstSolid(feet + Vector3.up * 0.45f, ahead, MortarGun.CrewBehind + 0.28f, out _))
        {
            refusal = "NO ROOM FOR IT HERE";
            return false;
        }

        return MortarStands(ref at, out refusal);
    }

    private static bool MortarStands(ref Vector3 at, out string refusal)
    {
        refusal = null;

        if (!FirstSolid(at + Vector3.up * 0.6f, Vector3.down, 1.3f, out RaycastHit ground) || ground.normal.y < 0.82f)
        {
            refusal = "TOO STEEP FOR IT HERE";
            return false;
        }

        at = ground.point;

        if (FirstSolid(at + Vector3.up * 0.35f, Vector3.up, 30f, out _))
        {
            refusal = "NOT UNDER A ROOF";
            return false;
        }

        return true;
    }

    // ---- Where it may shoot ----

    // Why it is not fired like that, or null. at, seconds: where that bomb comes down, and when.
    public string MortarRefusal(Team team, Vector3 muzzle, float worldYaw, float metres, out Vector3 at, out float seconds, Vector2 wind)
    {
        TeamTicketManager rounds = TeamTicketManager.Instance;

        if (!MortarGun.Trace(muzzle, worldYaw, metres, out at, out seconds, wind))
        {
            return "OFF THE MAP";
        }

        if (rounds != null && !GarrisonRules.PhaseFires(rounds.CurrentPhase))
        {
            return "THE GUNS ARE SILENT";
        }

        if (rounds != null && rounds.CurrentFrontStage == FrontStage.Prepare)
        {
            return "NOT UNTIL THE MIDDLE OPENS";
        }

        if (HorizontalDistance(at, muzzle) < MortarRules.TooNear)
        {
            return "SOMETHING IS IN THE WAY";
        }

        foreach (TeamSpawnArea area in SpawnAreas())
        {
            if (area == null || area.team == team)
            {
                continue;
            }

            if (area.transform.childCount == 0 && HorizontalDistance(at, area.transform.position) < strikeSpawnMargin)
            {
                return "TOO CLOSE TO THEIR SPAWN";
            }

            foreach (Transform point in area.transform)
            {
                if (HorizontalDistance(at, point.position) < strikeSpawnMargin)
                {
                    return "TOO CLOSE TO THEIR SPAWN";
                }
            }
        }

        return null;
    }

    // ---- Server ----

    private static bool ServerMayServe(NetworkConnection sender, out PlayerNetworkSetup setup)
    {
        setup = sender != null && sender.FirstObject != null ? sender.FirstObject.GetComponent<PlayerNetworkSetup>() : null;
        return setup != null && setup.Carries(EquipmentType.Mortar) && setup.IsAliveNow();
    }

    [ServerRpc(RequireOwnership = false)]
    public void RequestPlaceMortar(Vector3 at, float yaw, NetworkConnection sender = null)
    {
        if (!ServerMayServe(sender, out PlayerNetworkSetup setup) || !ServerValidation.IsFinite(at) || !ServerValidation.IsFinite(yaw)
            || Vector3.Distance(at, setup.transform.position) > MortarReach
            || (serverMortarSetAt.TryGetValue(sender.ClientId, out float last) && Time.time - last < MortarRules.SetUpWait * 0.8f)
            || !MortarStands(ref at, out _))
        {
            return;
        }

        serverMortarSetAt[sender.ClientId] = Time.time;
        ServerTakeMortar(sender.ClientId);
        ServerStock(sender.ClientId).quirk = Random.Range(int.MinValue, int.MaxValue);
        ServerStock(sender.ClientId).sights = Random.Range(int.MinValue, int.MaxValue);
        ServerStock(sender.ClientId).firmAt = Time.time + MortarRules.SettleSeconds;

        var record = new StructureRecord
        {
            id = nextStructureId++,
            type = FortificationType.Mortar,
            team = setup.AssignedTeam,
            position = at,
            yaw = Mathf.Repeat(yaw, 360f),
            progress = 1f,
            health = GetMaxHealth(FortificationType.Mortar),
            placerClientId = sender.ClientId,
            terrainOffset = HeightAboveTerrain(FortificationType.Mortar, at, yaw)
        };

        serverStructures.Add(record);
        ServerTellStock(sender); // first: its table is there when it is
        BroadcastSpawnStructure(record);
    }

    // He sets it down somewhere else, comes back without one, or leaves.
    private void ServerTakeMortar(int clientId)
    {
        for (int i = serverStructures.Count - 1; i >= 0; i--)
        {
            if (serverStructures[i].type == FortificationType.Mortar && serverStructures[i].placerClientId == clientId)
            {
                ServerRemoveStructure(serverStructures[i]);
            }
        }
    }

    // As he comes in: with another kit, or for the other side, his old one goes.
    public void ServerMortarOwnerIn(PlayerNetworkSetup setup)
    {
        StructureRecord his = serverStructures.Find(r => r.type == FortificationType.Mortar && r.placerClientId == setup.ServerClientId);

        if (his != null && (!setup.Carries(EquipmentType.Mortar) || his.team != setup.AssignedTeam))
        {
            ServerRemoveStructure(his);
        }
    }

    // Shot to pieces: the next one he sets down has no bombs for a while.
    private void ServerMortarLost(StructureRecord record)
    {
        MortarStock stock = ServerStock(record.placerClientId);
        stock.bombs = 0;
        stock.lastAt = Time.time;
        stock.refill = MortarRules.LostSeconds;

        if (FindPlayerByClientId(record.placerClientId) is PlayerNetworkSetup owner && owner != null)
        {
            ServerTellStock(owner.Owner);
        }
    }

    [ServerRpc(RequireOwnership = false)]
    public void RequestFireMortar(int structureId, float yaw, float metres, NetworkConnection sender = null)
    {
        StructureRecord record = FindRecord(structureId);

        if (!ServerMayServe(sender, out PlayerNetworkSetup setup) || record == null || record.type != FortificationType.Mortar
            || record.placerClientId != sender.ClientId || !ServerValidation.IsFinite(yaw) || !ServerValidation.IsFinite(metres)
            || Vector3.Distance(setup.transform.position, Settled(record)) > MortarReach)
        {
            return;
        }

        MortarStock stock = ServerStock(sender.ClientId);
        int left = stock.Now;
        bool helped = serverHelpers.ContainsKey(record.id);
        float loads = MortarRules.LoadTime(helped);

        // His own count began a trip over the network later.
        if (left <= 0 || Time.time - stock.lastAt < loads - 0.3f || Time.time < stock.firmAt - 0.3f)
        {
            ServerTellStock(sender);
            return;
        }

        // Where he lays it, and how far off that this one goes.
        float turn = yaw * Mathf.Deg2Rad;
        Vector2 off = Random.insideUnitCircle * MortarRules.Spread(Mathf.Clamp(metres, MortarRules.MinRange, MortarRules.MaxRange));
        float right = Mathf.Sin(turn) * metres, ahead = Mathf.Cos(turn) * metres;
        MortarRules.Hold(ref right, ref ahead);
        Vector3 muzzle = Settled(record) + Vector3.up * MortarGun.MuzzleHeight;
        Vector3 laid = muzzle + Quaternion.Euler(0f, record.yaw, 0f) * new Vector3(right, 0f, ahead);
        MortarRules.Quirk(stock.quirk, right, ahead, out float quirkRight, out float quirkAhead);
        right += off.x + quirkRight;
        ahead += off.y + quirkAhead;
        Vector2 wind = serverWind;
        WindRules.Gust(ref wind.x, ref wind.y, Random.value, Random.value);
        List<int> spotters = null;

        // On a marked spot: half as far off it as it would be, with two on it not at all.
        if (MortarGun.Trace(muzzle, record.yaw + Mathf.Atan2(right, ahead) * Mathf.Rad2Deg, Mathf.Min(MortarRules.MaxRange, new Vector2(right, ahead).magnitude), out Vector3 lands, out _, wind)
            && ServerMarkedFor(setup.AssignedTeam, laid, lands, out Vector3 marked, out spotters, out float share))
        {
            ServerLayOn(Vector3.Lerp(lands, marked, share), muzzle, record.yaw, wind, lands, ref right, ref ahead);
        }

        yaw = Mathf.Atan2(right, ahead) * Mathf.Rad2Deg;
        metres = Mathf.Min(MortarRules.MaxRange, new Vector2(right, ahead).magnitude);

        string refusal = MortarRefusal(setup.AssignedTeam, muzzle, record.yaw + yaw, metres, out Vector3 at, out float seconds, wind);

        if (refusal != null)
        {
            TargetMortarRefused(sender, refusal);
            return;
        }

        stock.bombs = left - 1;
        stock.lastAt = Time.time;
        stock.from = muzzle;
        stock.refill = MortarRules.RefillTime(helped);
        ObserversMortarFired(record.id, muzzle, record.yaw + yaw, yaw, metres, at, seconds, wind, record.team, stock.bombs > 0 ? loads : stock.refill);
        ServerTellStock(sender);
        RunPersistentEffect(ServerMortarBomb(at, seconds, setup, spotters));
    }

    private IEnumerator ServerMortarBomb(Vector3 at, float seconds, PlayerNetworkSetup gunner, List<int> spotters)
    {
        Team team = gunner.ServerSide;
        yield return new WaitForSeconds(seconds);

        serverBlastSpotters = spotters;
        PlayerNetworkSetup.ServerBlast(at + Vector3.up * 0.4f, MortarRules.BlastRadius, MortarRules.MaxDamage, team, FindCaller(gunner, team),
            MortarRules.KillLabel, MortarRules.DirectHit);
        serverBlastSpotters = null;

        if (TerrainDigManager.Instance != null && !InADugout(at, out _))
        {
            TerrainDigManager.Instance.ServerAddCrater(at, MortarRules.CraterScale);
        }

        ServerDamageStructuresInRadius(at, MortarRules.StructureRadius, MortarRules.StructureDamage, DamageType.Explosive, team);
    }

    // Which way he turns it, a few times a second: the others see it move.
    [ServerRpc(RequireOwnership = false)]
    public void RequestLayMortar(int structureId, float yaw, float metres, NetworkConnection sender = null)
    {
        StructureRecord record = FindRecord(structureId);

        if (sender != null && record != null && record.type == FortificationType.Mortar && record.placerClientId == sender.ClientId
            && ServerValidation.IsFinite(yaw) && ServerValidation.IsFinite(metres))
        {
            ObserversMortarLaid(record.id, Mathf.Clamp(yaw, -MortarRules.Traverse, MortarRules.Traverse), Mathf.Clamp(metres, MortarRules.MinRange, MortarRules.MaxRange));
        }
    }

    private void ServerTellStock(NetworkConnection connection)
    {
        if (connection != null && connection.IsActive)
        {
            MortarStock stock = ServerStock(connection.ClientId);
            TargetMortarStock(connection, stock.bombs, Time.time - stock.lastAt, stock.refill, stock.sights);
        }
    }

    // The user's rule, to keep it fair: whoever it kills sees on his deploy map where it stands.
    public void ServerShowMortarTo(NetworkConnection victim, int gunnerClientId)
    {
        if (victim != null && victim.IsActive && serverMortars.TryGetValue(gunnerClientId, out MortarStock stock) && stock.from.HasValue)
        {
            TargetMortarSeen(victim, stock.from.Value);
        }
    }

    private void ServerForgetMortars()
    {
        serverMortars.Clear();
        serverMortarSetAt.Clear();
        windChangesAt = -1f;
        serverMarks.Clear();
        serverMarkedAt.Clear();
        serverHelpers.Clear();
    }

    // ---- The wind (WindRules) ----

    // What everybody's flags and smoke go by; the server alone knows what is coming.
    private readonly SyncVar<Vector2> syncWind = new SyncVar<Vector2>();
    private Vector2 serverWind, windTo;
    private float windChangesAt = -1f, windToldAt;

    public Vector2 Wind => NetworkObject != null && IsServerInitialized ? serverWind : syncWind.Value;

    private void ServerTickWind()
    {
        bool first = windChangesAt < 0f;

        if (first || Time.time >= windChangesAt)
        {
            WindRules.Blow(Random.value, Random.value, out windTo.x, out windTo.y);
            windChangesAt = Time.time + Random.Range(WindRules.HoldsLeast, WindRules.HoldsMost);
        }

        serverWind = first ? windTo : Vector2.MoveTowards(serverWind, windTo, Time.deltaTime / WindRules.ShiftSeconds);

        if (Time.time - windToldAt >= 1f && syncWind.Value != serverWind)
        {
            windToldAt = Time.time;
            syncWind.Value = serverWind;
        }
    }

    // ---- Clients ----

    private readonly MortarStock ownMortar = new MortarStock();

    // How many bombs he has at this screen, and the seconds till he has all of them again.
    public int MortarBombs => ownMortar.Now;
    public int MortarSights => ownMortar.sights;
    public float MortarRefillLeft => Mathf.Max(0f, ownMortar.refill - (Time.time - ownMortar.lastAt));
    public float MortarLoadTime => MortarRules.LoadTime(MortarGun.Own is MortarGun own && own != null && own.Helped);
    public float MortarLoadLeft => Mathf.Max(0f, MortarLoadTime - (Time.time - ownMortar.lastAt), ownMortar.firmAt - Time.time);
    public bool MortarSettles => Time.time < ownMortar.firmAt;

    [TargetRpc]
    private void TargetMortarStock(NetworkConnection connection, int bombs, float since, float refill, int sights)
    {
        // Others on it: this is one that he has only just set down.
        if (ownMortar.sights != sights) ownMortar.firmAt = Time.time + MortarRules.SettleSeconds;
        ownMortar.sights = sights;
        ownMortar.bombs = bombs;
        ownMortar.lastAt = Time.time - since;
        ownMortar.refill = refill;
    }

    private Vector3 seenMortar;
    private float seenMortarTill = -1f, seenMortarSince = -1f;

    [TargetRpc]
    private void TargetMortarSeen(NetworkConnection connection, Vector3 at)
    {
        seenMortar = at;
        seenMortarTill = Time.unscaledTime + MortarRules.MarkWaits;
        seenMortarSince = -1f;
    }

    // Asked by the deploy map as it is drawn: its time runs from then on.
    public bool MortarSeen(out Vector3 at, out float shows)
    {
        at = seenMortar;
        shows = 0f;

        if (seenMortarSince < 0f)
        {
            if (Time.unscaledTime > seenMortarTill)
            {
                return false;
            }

            seenMortarSince = Time.unscaledTime;
        }

        shows = MortarRules.Mark(Time.unscaledTime - seenMortarSince);
        return shows > 0f;
    }

    [TargetRpc]
    private void TargetMortarRefused(NetworkConnection connection, string why)
    {
        if (MortarCrew.Local != null)
        {
            MortarCrew.Local.Refused(why);
        }
    }

    [ObserversRpc]
    private void ObserversMortarLaid(int id, float yaw, float metres)
    {
        if (MortarOf(id) is MortarGun gun && gun != null && !gun.Structure.placedHere)
        {
            gun.Lay(yaw, metres);
        }
    }

    [ObserversRpc]
    private void ObserversMortarFired(int id, Vector3 muzzle, float worldYaw, float yaw, float metres, Vector3 at, float seconds, Vector2 wind, Team team, float next)
    {
        MortarGun gun = MortarOf(id);

        if (gun != null)
        {
            gun.Fire(yaw, metres, next);

            if (gun.Structure.placedHere && MortarCrew.Local != null)
            {
                MortarCrew.Local.Fired();
            }
        }

        WeaponSounds.PlayFar(ProceduralAudio.MortarThump, muzzle, 0.75f * GameSettings.Volume(SoundCategory.Weapons), 45f);
        ShellBarrage.Lob(muzzle, worldYaw, metres, at, seconds, wind, team);
    }

    private MortarGun MortarOf(int id) => clientStructures.TryGetValue(id, out FortificationStructure structure) && structure != null
        ? structure.GetComponent<MortarGun>() : null;

    private void ClientForgetMortar()
    {
        ownMortar.bombs = MortarRules.Bombs;
        ownMortar.lastAt = ownMortar.firmAt = -999f;
        seenMortarTill = seenMortarSince = -1f;
        marks.Clear();
    }
}
