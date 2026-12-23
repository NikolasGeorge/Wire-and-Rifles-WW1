using System.Collections.Generic;
using UnityEngine;

// A trench that players have finished begins to look lived in: against the rear
// wall of a stretch with walls and duckboards stand a table, crates, a brew.
// Only to look at: no colliders, never on the duckboards, gone when the wall or
// the boards go. Nothing is sent: every client reads it off what is built
// (TrenchDressingRules), so all see the same. Installs itself; not on servers
// without a screen.
public class TrenchDressing : MonoBehaviour
{
    private const float LookEvery = 1f;
    private static float WallHalfThick => FortificationManager.TrenchWallHalfThick;

    private struct Placed
    {
        public GameObject scene;
        public int which;
        public float height;
    }

    private readonly Dictionary<int, Placed> placed = new Dictionary<int, Placed>();
    private readonly List<FortificationStructure> boards = new List<FortificationStructure>();
    private readonly List<FortificationStructure> others = new List<FortificationStructure>();
    private readonly HashSet<int> wanted = new HashSet<int>();
    private readonly List<int> gone = new List<int>();
    private TrenchDressingKit kit;
    private float[] deep;
    private Terrain terrain;
    private float lookAt;
    private int seen = -1;
    private bool dug;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!FrontAmbience.Headless && FortificationManager.Instance != null && TrenchDressingKit.Load() != null)
        {
            new GameObject("Trench Dressing").AddComponent<TrenchDressing>();
        }
    }

    private void Awake()
    {
        kit = TrenchDressingKit.Load();
        terrain = Terrain.activeTerrain;
        deep = new float[kit.scenes.Length];

        for (int i = 0; i < deep.Length; i++)
        {
            deep[i] = kit.scenes[i].prefab != null ? kit.scenes[i].deep : float.MaxValue;
        }

        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnReset;
    }

    private void OnDestroy()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private void OnDug(Vector3 point, float radius) => dug = true;
    private void OnReset() => dug = true;

    private void Update()
    {
        if (Time.time < lookAt || terrain == null || (seen == FortificationStructure.Changes && !dug))
        {
            return;
        }

        lookAt = Time.time + LookEvery;
        seen = FortificationStructure.Changes;
        dug = false;
        Look();
    }

    private void Look()
    {
        boards.Clear();
        others.Clear();
        wanted.Clear();

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.complete && structure.type == FortificationType.DuckBoards)
            {
                boards.Add(structure);
            }
            else if (!FortificationManager.IsTrenchWall(structure.type) && !FortificationManager.KeepsPlacedHeight(structure.type))
            {
                others.Add(structure);
            }
        }

        if (boards.Count > 0)
        {
            foreach (FortificationStructure wall in FortificationStructure.All)
            {
                if (wall.complete && wall.type == FortificationType.TrenchWall)
                {
                    Dress(wall);
                }
            }
        }

        gone.Clear();

        foreach (KeyValuePair<int, Placed> scene in placed)
        {
            if (!wanted.Contains(scene.Key))
            {
                gone.Add(scene.Key);
            }
        }

        foreach (int id in gone)
        {
            Destroy(placed[id].scene);
            placed.Remove(id);
        }
    }

    private void Dress(FortificationStructure wall)
    {
        Vector3 at = wall.transform.position;

        // Out from it towards the enemy: only a rear wall has a trench there.
        Vector3 off = wall.transform.forward;

        if (!TryGetFront(wall.team, out Vector3 front) || Mathf.Abs(Vector3.Dot(off, front)) < 0.5f)
        {
            return;
        }

        off *= Mathf.Sign(Vector3.Dot(off, front));
        float free = FreeFloor(wall, at, off);

        if (free <= 0f)
        {
            return;
        }

        int which = TrenchDressingRules.Pick(TrenchDressingRules.Seed(at.x, at.z), free, deep);

        if (which < 0)
        {
            return;
        }

        // A level floor well below the top, and the bank behind the wall.
        float low = float.MaxValue, high = float.MinValue;

        for (int i = -1; i <= 1; i++)
        {
            float floor = Ground(at + wall.transform.right * i + off * (WallHalfThick + 0.45f));
            low = Mathf.Min(low, floor);
            high = Mathf.Max(high, floor);
        }

        if (at.y + wall.Shape.max.y - low < TrenchDressingRules.Deep || high - low > 0.3f || Ground(at - off * 1.6f) < low + 0.8f)
        {
            return;
        }

        Vector3 middle = at + off * (WallHalfThick + deep[which] * 0.5f);
        middle.y = low + 0.4f;

        foreach (FortificationStructure other in others)
        {
            if (other.DistanceTo(middle) < 1.3f)
            {
                return;
            }
        }

        wanted.Add(wall.id);

        if (placed.TryGetValue(wall.id, out Placed there) && there.scene != null)
        {
            if (there.which == which && Mathf.Abs(there.height - low) < 0.02f)
            {
                return;
            }

            Destroy(there.scene);
        }

        GameObject scene = Instantiate(kit.scenes[which].prefab, new Vector3(at.x, low, at.z) + off * WallHalfThick, Quaternion.LookRotation(off), transform);
        placed[wall.id] = new Placed { scene = scene, which = which, height = low };
    }

    // From the wall to the nearest duckboard of its own side along it, metres;
    // 0 = there is none.
    private float FreeFloor(FortificationStructure wall, Vector3 at, Vector3 off)
    {
        float nearest = 0f;

        foreach (FortificationStructure board in boards)
        {
            Vector3 to = board.transform.position - at;

            if (board.team != wall.team || to.sqrMagnitude > 25f || Mathf.Abs(Vector3.Dot(to, wall.transform.right)) > 2.2f)
            {
                continue;
            }

            Vector3 half = board.Shape.extents;
            float reach = Mathf.Abs(Vector3.Dot(board.transform.right, off)) * half.x + Mathf.Abs(Vector3.Dot(board.transform.forward, off)) * half.z;
            float edge = Vector3.Dot(to, off) - reach - WallHalfThick;

            if (edge > 0.05f && edge < 2.2f && (nearest <= 0f || edge < nearest))
            {
                nearest = edge;
            }
        }

        return nearest;
    }

    private static bool TryGetFront(Team team, out Vector3 front)
    {
        front = Vector3.zero;
        Team enemy = team == Team.CentralPowers ? Team.AlliedPowers : Team.CentralPowers;

        if (!TeamSpawnArea.TryGetCentre(team, out Vector3 home) || !TeamSpawnArea.TryGetCentre(enemy, out Vector3 theirs))
        {
            return false;
        }

        front = theirs - home;
        front.y = 0f;
        front.Normalize();
        return true;
    }

    private float Ground(Vector3 at) => terrain.SampleHeight(at) + terrain.transform.position.y;
}
