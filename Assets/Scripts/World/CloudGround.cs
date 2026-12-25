using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

// The real ground for CloudFlow: terrain, buildings, bridges and what players
// have built. Men do not stop a cloud.
public sealed class CloudGround : ICloudGround
{
    public static readonly CloudGround Here = new CloudGround();

    private const float Over = 1.6f;    // higher than sandbags, lower than a bunker's door
    private const float RoundIt = 5f;   // metres round a spot that it is measured against
    private const float Deepest = 40f;
    private const float Beside = 3.1f;  // metres to look for anything solid

    // To the side of the straight way, in cells: finds a door a metre wide.
    private static readonly float[] Sides = { 0.24f, -0.24f, 0.47f, -0.47f };

    private static readonly RaycastHit[] hits = new RaycastHit[16];
    private static readonly Collider[] close = new Collider[64];
    private Terrain terrain;

    // near: the height it is asked for; down in a dugout the terrain is overhead.
    private bool TryGround(float x, float near, float z, out float y)
    {
        if (FortificationManager.InADugout(new Vector3(x, near + 0.3f, z), out y))
        {
            return true;
        }

        if (terrain == null)
        {
            terrain = Terrain.activeTerrain;
        }

        y = terrain != null ? terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y : 0f;
        return terrain != null;
    }

    public float Headroom(float x, float y, float z, float tall, out bool solid)
    {
        int count = Physics.OverlapBoxNonAlloc(new Vector3(x, y + tall * 0.5f - 2f, z), new Vector3(Beside, tall * 0.5f + 2f, Beside), close,
            Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        solid = false;

        for (int i = 0; i < count && !solid; i++)
        {
            solid = IsSolid(close[i]);
        }

        if (solid && FirstSolid(new Vector3(x, y + 0.3f, z), Vector3.up, tall, out RaycastHit roof))
        {
            return Mathf.Max(0.5f, roof.point.y - y);
        }

        return tall;
    }

    public bool Way(float x, float y, float z, float tall, bool solid, ref float toX, ref float toZ, out float floor)
    {
        bool hasGround = TryGround(toX, y, toZ, out float ground);
        floor = ground;

        if (!solid)
        {
            return hasGround && ground - y < tall;
        }

        // Down the stairs of a dugout the ceiling comes down with them.
        float from = y + (FortificationManager.InADugout(new Vector3(toX, y + 0.3f, toZ), out _) ? 0.9f : Mathf.Min(Over, tall * 0.8f));

        if (!Through(x, z, ref toX, ref toZ, from))
        {
            // Over it, if the cloud is that high.
            from = y + tall - 0.6f;

            if (tall < Over + 1f || !Through(x, z, ref toX, ref toZ, from))
            {
                return false;
            }
        }

        hasGround = TryGround(toX, y, toZ, out ground);

        if (FirstSolid(new Vector3(toX, from, toZ), Vector3.down, Deepest, out RaycastHit hit) && (!hasGround || hit.point.y > ground))
        {
            floor = hit.point.y;
            return true;
        }

        floor = ground;
        return hasGround && ground - y < tall;
    }

    // Straight across, or a little to one side: through a door or a window.
    private static bool Through(float x, float z, ref float toX, ref float toZ, float height)
    {
        Vector3 a = new Vector3(x, height, z), b = new Vector3(toX, height, toZ);

        if (Clear(a, b))
        {
            return true;
        }

        Vector3 aside = Vector3.Cross(Vector3.up, b - a);
        aside *= Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.z - a.z)) / Mathf.Max(0.0001f, aside.magnitude);

        foreach (float side in Sides)
        {
            Vector3 a2 = a + aside * side, b2 = b + aside * side;

            if (Clear(a, a2) && Clear(a2, b2))
            {
                if (!Clear(b2, b))
                {
                    toX = b2.x;
                    toZ = b2.z;
                }

                return true;
            }
        }

        return false;
    }

    public bool Open(float ax, float ay, float az, float bx, float by, float bz) => Clear(new Vector3(ax, ay, az), new Vector3(bx, by, bz));

    // What anything let go of there comes down on.
    public static float FloorUnder(Vector3 at)
    {
        bool hasGround = Here.TryGround(at.x, at.y, at.z, out float ground);
        float floor = FirstSolid(at, Vector3.down, Deepest, out RaycastHit hit) ? hit.point.y : ground;
        return hasGround ? Mathf.Max(ground, floor) : floor;
    }

    // Nothing solid between, looked at from both ends: some walls have only one side.
    public static bool Clear(Vector3 a, Vector3 b)
    {
        Vector3 way = b - a;
        float metres = way.magnitude;
        return metres < 0.01f || !FirstSolid(a, way / metres, metres, out _) && !FirstSolid(b, -way / metres, metres, out _);
    }

    private static bool FirstSolid(Vector3 from, Vector3 way, float metres, out RaycastHit first)
    {
        int count = Physics.RaycastNonAlloc(from, way, hits, metres, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        first = default;
        float nearest = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance < nearest && IsSolid(hits[i].collider))
            {
                nearest = hits[i].distance;
                first = hits[i];
            }
        }

        return nearest < float.MaxValue;
    }

    // How far something flies that way before it meets the ground or anything solid.
    public static bool Reaches(Vector3 from, Vector3 way, float metres, out float reach)
    {
        bool stopped = FirstSolid(from, way, metres, out RaycastHit hit);
        reach = stopped ? hit.distance : metres;

        if (Terrain.activeTerrain != null && Terrain.activeTerrain.TryGetComponent(out TerrainCollider ground) && ground.Raycast(new Ray(from, way), out hit, reach))
        {
            reach = hit.distance;
            stopped = true;
        }

        return stopped;
    }

    public float Hollow(float x, float y, float z)
    {
        // Up on something: a roof, a bridge.
        if (!TryGround(x, y, z, out float here) || y > here + 0.5f)
        {
            return 0f;
        }

        float sum = 0f;

        for (int i = 0; i < 8; i++)
        {
            float angle = i * Mathf.PI * 0.25f;
            TryGround(x + Mathf.Cos(angle) * RoundIt, 1000f, z + Mathf.Sin(angle) * RoundIt, out float around);
            sum += around;
        }

        return Mathf.Clamp(sum / 8f - here, 0f, 3f);
    }

    // Not the ground itself, nor men, nor small things, nor what is mostly holes.
    private static bool IsSolid(Collider collider)
    {
        if (!known.TryGetValue(collider, out bool solid))
        {
            if (known.Count > 8000)
            {
                known.Clear(); // of what is long gone, too
            }

            known[collider] = solid = LooksSolid(collider);
        }

        return solid;
    }

    private static readonly Dictionary<Collider, bool> known = new Dictionary<Collider, bool>();

    private static bool LooksSolid(Collider collider)
    {
        if (collider is TerrainCollider || collider is CharacterController
            || collider.TryGetComponent(out HitboxDamageZone _) || collider.TryGetComponent(out GarrisonBody _)
            || collider.GetComponentInParent<PlayerNetworkSetup>() != null)
        {
            return false;
        }

        FortificationStructure built = collider.GetComponentInParent<FortificationStructure>();

        if (built != null)
        {
            return built.type == FortificationType.Sandbags || FortificationManager.IsTrenchWall(built.type)
                || built.type == FortificationType.CorrugatedRoof || built.type == FortificationType.MakeshiftFloor || built.type == FortificationType.Dugout;
        }

        Transform part = collider.transform;

        for (int i = 0; i < 3 && part != null; i++, part = part.parent)
        {
            bool? stops = CloudRules.StopsByName(part.name);

            if (stops.HasValue)
            {
                return stops.Value;
            }
        }

        Vector3 size = collider.bounds.size;
        return Mathf.Max(size.x, Mathf.Max(size.y, size.z)) >= CloudRules.WallFrom;
    }

    // ---- For the look: puffs that stay on their side of a wall ----

    // A puff is a lumpy ball: up to 0.58 of its size out from the middle.
    private const float PuffRadius = 0.58f;

    // Up and down, all round, and slanting to the edges of roofs.
    private static readonly Vector3[] Ways = AllWays();

    private static Vector3[] AllWays()
    {
        var ways = new List<Vector3> { Vector3.up, Vector3.down };

        for (int i = 0; i < 8; i++)
        {
            var level = new Vector3(Mathf.Cos(i * Mathf.PI * 0.25f), 0f, Mathf.Sin(i * Mathf.PI * 0.25f));
            ways.Add(level);
            ways.Add((level + Vector3.down).normalized);
            if (i % 2 == 0) ways.Add((level + Vector3.up).normalized);
        }

        return ways.ToArray();
    }

    // Moves a puff off the walls round it and makes it as small as it has to be
    // there. What is no higher than a man's chest over the floor, or as thin as
    // a tree, it may swallow. Returns its size.
    public static float Fit(ref Vector3 at, float size, float floor)
    {
        for (int pass = 0; ; pass++)
        {
            float radius = size * PuffRadius, least = radius;
            Vector3 push = Vector3.zero;

            // Most have nothing within reach, and need no closer look.
            int count = Physics.OverlapSphereNonAlloc(at, radius, close, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            bool any = false;

            for (int i = 0; i < count && !any; i++)
            {
                any = IsSolid(close[i]);
            }

            if (!any)
            {
                return size;
            }

            for (int i = 0; i < Ways.Length; i++)
            {
                Vector3 way = Ways[i];

                if (!FirstSolid(at, way, radius, out RaycastHit hit))
                {
                    continue;
                }

                // Under it the floor it lies on, if that is a roof or a bridge.
                if (way.y < 0f && Mathf.Abs(hit.point.y - floor) < 0.25f || hit.collider.bounds.max.y > floor + Over && (i < 2 || Broad(at, way, hit)))
                {
                    if (way.y >= 0f) push -= way * ((radius - hit.distance) * 0.5f); // not lifted off what it lies on
                    least = Mathf.Min(least, hit.distance);
                }
            }

            if (least >= radius)
            {
                return size;
            }

            // Not far, or all of a small room would end up in the middle of it.
            push = Vector3.ClampMagnitude(push, 0.35f);

            if (pass == 2 || !Clear(at, at + push))
            {
                return Mathf.Max(0.25f, least * 0.94f / PuffRadius);
            }

            at += push;
        }
    }

    private static bool Broad(Vector3 at, Vector3 way, RaycastHit hit)
    {
        Vector3 aside = Vector3.Cross(Vector3.up, way) * 0.5f;
        return FirstSolid(at + aside, way, hit.distance + 0.8f, out _) || FirstSolid(at - aside, way, hit.distance + 0.8f, out _);
    }

    // ---- Large clouds a little every frame ----

    private const float MillisecondsAFrame = 1f;
    private static readonly List<CloudFlow> running = new List<CloudFlow>();
    private static Runner runner;

    public static void Run(CloudFlow flow)
    {
        if (!Application.isPlaying)
        {
            flow.Finish();
            return;
        }

        running.Add(flow);

        if (runner == null)
        {
            var go = new GameObject("CloudFlowRunner") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        running.Clear();
        known.Clear();
    }

    private sealed class Runner : MonoBehaviour
    {
        private readonly Stopwatch watch = new Stopwatch();

        private void Update()
        {
            watch.Restart();

            while (running.Count > 0 && watch.Elapsed.TotalMilliseconds < MillisecondsAFrame)
            {
                running[0].Step(8);

                if (running[0].Done)
                {
                    running.RemoveAt(0);
                }
            }
        }
    }
}
