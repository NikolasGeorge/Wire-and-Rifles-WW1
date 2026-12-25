using System.Collections.Generic;
using System.Linq;
using FishNet;
using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// TEST RANGE on the start screen (the user's wish: somewhere to see and use the elites' guns).
// An ordinary game that only this PC can join and that never leaves the warm-up, on level ground
// far behind the lines: the elites of both sides stand in two rows, one press of Interact and he
// is that one; past them soldiers of the other side to shoot at. All of them are players like
// any other whom nobody plays (ClassSpawnManager.ServerPutIn), so damage, armour and hits are
// the real ones. Ammunition and grenades fill up by themselves.
//
// Any map with a terrain will do: the place is searched for (FindPlace).
public class TestRange : MonoBehaviour
{
    private static TestRange current;
    public static bool On => current != null;

    // Metres from the head of the two rows, where he comes in.
    private const float RowX = 4.6f, RowFrom = 5f, RowStep = 2.7f, FiringLine = 22f, HalfWide = 9f;
    private const float Reach = 2.8f, BackAfter = 3f, WalkerSpeed = 3f;

    private static readonly PlayerClass[] Classes = { PlayerClass.Assault, PlayerClass.Support, PlayerClass.Medic, PlayerClass.Officer, PlayerClass.Scout, PlayerClass.Engineer };

    // To the side and past the firing line.
    private static readonly (float x, float ahead)[] Targets = { (-3f, 10f), (3f, 10f), (-6f, 25f), (0f, 25f), (5f, 50f), (-2f, 50f), (-5f, 100f), (2f, 100f), (6f, 150f), (-1f, 200f) };
    private const float WalkerAhead = 35f;

    private class Man
    {
        public Team team;               // Neutral: whoever he is not
        public PlayerClass playerClass;
        public bool elite, walks, dressed;
        public float x, z, yaw, backAt;
        public PlayerNetworkSetup setup;
        public PlayerNetworkHealth health;
        public string name, gun;
    }

    private readonly List<Man> men = new List<Man>();
    private bool started, looked, found;
    private Vector3 place;
    private Quaternion turn;
    private float nextSupply;
    private PlayerNetworkSetup becoming;
    private GUIStyle nameStyle, gunStyle, promptStyle;

    // ---- Beginning and end ----

    // Before the server is started.
    public static void Begin()
    {
        End();
        var host = new GameObject("Test Range");
        DontDestroyOnLoad(host);
        current = host.AddComponent<TestRange>();
    }

    public static void End()
    {
        if (current != null) Destroy(current.gameObject);
        current = null;
    }

    private void Awake()
    {
        useGUILayout = false;

        for (int i = 0; i < Classes.Length; i++)
        foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers })
        {
            bool left = team == Team.AlliedPowers;
            EliteKit kit = EliteRules.Get(EliteRules.For(Classes[i]));
            WeaponId gun = EliteRules.Gun(kit, team) ?? PlayerClasses.Options(Classes[i], team)[0];
            men.Add(new Man { team = team, playerClass = Classes[i], elite = true, x = left ? -RowX : RowX, z = RowFrom + i * RowStep, yaw = left ? 90f : -90f,
                name = kit.Name.ToUpperInvariant(), gun = WeaponProfiles.Get(gun).displayName });
        }

        for (int i = 0; i < Targets.Length; i++) men.Add(new Man { playerClass = Classes[i % Classes.Length], x = Targets[i].x, z = FiringLine + Targets[i].ahead, yaw = 180f });
        men.Add(new Man { playerClass = PlayerClass.Assault, walks = true, z = FiringLine + WalkerAhead, yaw = 90f });
    }

    // Where everybody comes in, looking down the range.
    public static bool TryGetSpawn(out Vector3 position, out Quaternion rotation)
    {
        position = Vector3.zero;
        rotation = Quaternion.identity;
        if (current == null || !current.Look()) return false;
        position = current.Ground(0f, 0f);
        rotation = current.turn;
        return true;
    }

    // ---- The place ----

    private bool Look()
    {
        if (!looked)
        {
            looked = true;
            found = FindPlace(out place, out turn);
            Debug.Log(found ? "[TestRange] At " + place.ToString("F0") + ", looking " + turn.eulerAngles.y.ToString("F0") + "." : "[TestRange] No level ground found on this map.");
        }

        return found;
    }

    private static float Height(Terrain land, Vector3 at) => land.SampleHeight(at) + land.transform.position.y;

    private Vector3 Ground(float x, float z)
    {
        Vector3 at = place + turn * new Vector3(x, 0f, z);
        at.y = Height(Terrain.activeTerrain, at);
        return ClassSpawnManager.TryFindGround(at, out Vector3 ground) ? ground : at + Vector3.up * 0.05f;
    }

    // The most level strip of open country, far from the fighting, with nothing on it and every
    // target in sight from the firing line.
    public static bool FindPlace(out Vector3 at, out Quaternion way)
    {
        at = Vector3.zero;
        way = Quaternion.identity;
        Terrain land = Terrain.activeTerrain;
        if (land == null) return false;

        const float step = 20f, edge = 30f, fromTheMap = 90f, length = FiringLine + 205f;
        Vector3 low = land.transform.position, size = land.terrainData.size;
        Vector2[] outline = MapBounds.Current != null ? MapBounds.Current.outline : new Vector2[0];
        var good = new List<(float rough, Vector3 at, Quaternion way)>();

        bool Fits(Vector3 p) => p.x > low.x + edge && p.z > low.z + edge && p.x < low.x + size.x - edge && p.z < low.z + size.z - edge
            && (outline.Length == 0 || !MapBounds.Current.Inside(p) && outline.All(o => (o - new Vector2(p.x, p.z)).sqrMagnitude > fromTheMap * fromTheMap));

        for (float x = edge; x < size.x - edge; x += step)
        for (float z = edge; z < size.z - edge; z += step)
        {
            var from = new Vector3(low.x + x, 0f, low.z + z);
            if (!Fits(from)) continue;

            for (int quarter = 0; quarter < 4; quarter++)
            {
                Quaternion turned = Quaternion.Euler(0f, quarter * 90f, 0f);
                if (!Fits(from + turned * new Vector3(0f, 0f, length)) || !Fits(from + turned * new Vector3(0f, 0f, length * 0.5f))) continue;
                float rough = Rough(land, from, turned, length);
                if (rough < 1f) good.Add((rough, from, turned));
            }
        }

        foreach (var one in good.OrderBy(g => g.rough))
        {
            if (!Empty(land, one.at, one.way, length)) continue;
            (at, way) = (one.at, one.way);
            return true;
        }

        return false;
    }

    // 0 = level, 1 or more = no use.
    private static float Rough(Terrain land, Vector3 from, Quaternion turned, float length)
    {
        float At(float x, float z) => Height(land, from + turned * new Vector3(x, 0f, z));
        float start = At(0f, FiringLine), rough = 0f;

        for (float z = -3f; z <= FiringLine; z += 5f) foreach (float x in new[] { -HalfWide, 0f, HalfWide }) rough = Mathf.Max(rough, Mathf.Abs(At(x, z) - start) / 1.2f);
        if (rough >= 1f) return rough;

        // From his eyes to the knees of a man there, over everything between.
        foreach ((float x, float ahead) in Targets)
        {
            float there = At(x, FiringLine + ahead);
            rough = Mathf.Max(rough, Mathf.Abs(there - start) / (4f + ahead * 0.05f));

            for (float d = 5f; d < ahead; d += 8f)
            {
                float over = Mathf.Lerp(start + 1.5f, there + 0.5f, d / ahead) - At(x * d / ahead, FiringLine + d);
                if (over < 0.15f) return 1f;
            }
        }

        return rough;
    }

    private static bool Empty(Terrain land, Vector3 from, Quaternion turned, float length)
    {
        for (float z = -4f; z < length; z += 8f)
        {
            Vector3 middle = from + turned * new Vector3(0f, 0f, z + 4f);
            middle.y = Height(land, middle) + 2.2f;
            if (Physics.OverlapBox(middle, new Vector3(HalfWide, 1.4f, 4f), turned, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).Any(c => !(c is TerrainCollider))) return false;
        }

        return true;
    }

    // ---- The men ----

    private static NetworkConnection Me => InstanceFinder.IsServerStarted && InstanceFinder.IsClientStarted
        && InstanceFinder.ServerManager.Clients.TryGetValue(InstanceFinder.ClientManager.Connection.ClientId, out NetworkConnection me) ? me : null;

    private static PlayerNetworkSetup Own => Me?.FirstObject != null ? Me.FirstObject.GetComponent<PlayerNetworkSetup>() : null;

    private void Update()
    {
        bool up = InstanceFinder.IsServerStarted;

        if (!up)
        {
            // Off again: nothing of it stays for the next game.
            if (started) End();
            return;
        }

        started = true;
        ClassSpawnManager spawner = ClassSpawnManager.Instance;
        if (spawner == null || spawner.NetworkObject == null || !spawner.IsServerInitialized || Me == null || !Look()) return;

        PlayerNetworkSetup own = Own;

        if (becoming != null && Arrived(becoming))
        {
            becoming.ServerMakeElite();
            becoming = null;
        }

        Team enemy = own != null ? own.AssignedTeam == Team.AlliedPowers ? Team.CentralPowers : Team.AlliedPowers : Team.Neutral;
        bool put = false;
        foreach (Man man in men) Tend(man, spawner, enemy, ref put);
        if (own == null) return;

        if (Time.time >= nextSupply)
        {
            nextSupply = Time.time + 1.5f;
            if (own.TryGetComponent(out BoltActionRifle rifle)) rifle.ServerGrantReserveAmmo(200);
            own.ServerRestockGrenade(true);
        }

        if (InFrontOf(own) is Man chosen && GameSettings.Pressed(GameAction.Interact)) Become(chosen, own, spawner);
    }

    // Only then may he be made an elite: as the host's own screen first sees a new player, Fish-Net
    // shows all of him, and with it the helmet that had just been taken off.
    private static bool Arrived(PlayerNetworkSetup man) => man.NetworkObject != null && man.IsClientInitialized;

    private void Tend(Man man, ClassSpawnManager spawner, Team enemy, ref bool put)
    {
        Team team = man.team != Team.Neutral ? man.team : enemy;

        if (man.setup == null)
        {
            // One a frame, and the targets once he has a side.
            if (put || team == Team.Neutral || Time.time < man.backAt) return;
            put = true;
            man.setup = spawner.ServerPutIn(team, man.playerClass, Ground(man.x, man.z), turn * Quaternion.Euler(0f, man.yaw, 0f), null, man.name ?? "Target");
            man.health = man.setup.GetComponent<PlayerNetworkHealth>();
            man.backAt = 0f;
            man.dressed = !man.elite;
            return;
        }

        if (!man.dressed)
        {
            if (!Arrived(man.setup)) return;
            man.dressed = true;
            man.setup.ServerMakeElite();
        }

        // He has changed sides: other men to shoot at.
        if (man.team == Team.Neutral && team != Team.Neutral && man.setup.AssignedTeam != team)
        {
            InstanceFinder.ServerManager.Despawn(man.setup.NetworkObject);
            man.setup = null;
            return;
        }

        if (man.health.State != PlayerLifeState.Alive)
        {
            // Down or dead: a fresh one in his place, and nobody lies there bleeding for half a minute.
            if (man.backAt == 0f) man.backAt = Time.time + BackAfter;

            if (Time.time >= man.backAt && man.health.State != PlayerLifeState.Dead)
            {
                InstanceFinder.ServerManager.Despawn(man.setup.NetworkObject);
                man.setup = null;
            }

            return;
        }

        if (!man.walks) return;
        man.x += (man.yaw > 0f ? 1f : -1f) * WalkerSpeed * Time.deltaTime;
        if (Mathf.Abs(man.x) > HalfWide - 1f) man.yaw = man.x > 0f ? -90f : 90f;
        Transform body = man.setup.transform;
        body.SetPositionAndRotation(Ground(man.x, man.z), Quaternion.RotateTowards(body.rotation, turn * Quaternion.Euler(0f, man.yaw, 0f), 300f * Time.deltaTime));
    }

    private static bool IsFree(PlayerNetworkSetup own) => !PauseMenu.IsOpen && !FortificationBuilder.MenuOpen && !GasMask.HandsBusy && !SpawnSwoop.IsPlaying
        && own.TryGetComponent(out PlayerNetworkHealth health) && health.State == PlayerLifeState.Alive;

    // The elite he stands before and looks at, or null.
    private Man InFrontOf(PlayerNetworkSetup own)
    {
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;
        if (eyes == null || !IsFree(own)) return null;
        Man best = null;
        float most = 0.75f;

        foreach (Man man in men)
        {
            if (!man.elite || man.setup == null || man.health.State != PlayerLifeState.Alive) continue;
            Vector3 to = Vector3.ProjectOnPlane(man.setup.transform.position - own.transform.position, Vector3.up);
            float how = Vector3.Dot(to.normalized, Vector3.ProjectOnPlane(eyes.transform.forward, Vector3.up).normalized);
            if (to.magnitude <= Reach && how > most) (best, most) = (man, how);
        }

        return best;
    }

    // He steps out of one body and into another, where he stands.
    private void Become(Man man, PlayerNetworkSetup own, ClassSpawnManager spawner)
    {
        NetworkConnection me = Me;
        Vector3 at = own.transform.position;
        Quaternion looking = own.transform.rotation;
        InstanceFinder.ServerManager.Despawn(own.NetworkObject);
        becoming = spawner.ServerPutIn(man.team, man.playerClass, at + Vector3.up * 0.05f, looking, me);
        Debug.Log("[TestRange] He is the " + man.name + " (" + man.team + ") with the " + man.gun + ".");
    }

    // For every other class and gun: back to the deploy screen.
    public static void ToDeployScreen()
    {
        if (On && Own is PlayerNetworkSetup own) InstanceFinder.ServerManager.Despawn(own.NetworkObject);
    }

    // ---- What stands over them ----

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        PlayerNetworkSetup own = Own;
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;
        if (own == null || eyes == null || !eyes.isActiveAndEnabled || !IsFree(own)) return;

        nameStyle ??= GuiFonts.Heading(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 17 });
        gunStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
        promptStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, fontStyle = FontStyle.Bold };
        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();

        foreach (Man man in men)
        {
            if (man.setup == null || man.health.State != PlayerLifeState.Alive) continue;
            Vector3 over = man.setup.transform.position + Vector3.up * (man.elite ? 2.35f : 2.15f);
            float far = Vector3.Distance(eyes.transform.position, over);
            Vector3 on = eyes.WorldToScreenPoint(over);
            if (on.z <= 0f || man.elite && far > 12f) continue;
            float x = on.x / GuiScale.Factor, y = (Screen.height - on.y) / GuiScale.Factor;

            if (man.elite)
            {
                Words(new Rect(x - 130f, y - 34f, 260f, 22f), man.name, nameStyle, new Color(0.95f, 0.88f, 0.72f));
                Words(new Rect(x - 130f, y - 15f, 260f, 18f), man.gun, gunStyle, Color.white);
            }
            else
            {
                Words(new Rect(x - 60f, y - 20f, 120f, 18f), Mathf.RoundToInt(far) + " m", gunStyle, Color.white);
            }
        }

        if (InFrontOf(own) is Man chosen)
        {
            var panel = new Rect(GuiScale.Width * 0.5f - 210f, GuiScale.Height * 0.62f, 420f, 36f);
            GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
            GUI.Label(panel, GameSettings.DisplayName(GameAction.Interact) + ": BECOME THE " + chosen.name, promptStyle);
        }

        GUI.matrix = before;
    }

    private static void Words(Rect at, string words, GUIStyle style, Color colour)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.85f);
        GUI.Label(new Rect(at.x + 1f, at.y + 1f, at.width, at.height), words, style);
        style.normal.textColor = colour;
        GUI.Label(at, words, style);
    }
}
