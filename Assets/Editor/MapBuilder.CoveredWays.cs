using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

// Covered ways to the bunkers, after the number 2 in the drawings (the user's wish: they
// stood out in the open): a bunker behind a trench is the end of a narrow trench of its
// own that comes to its door from behind.
//   - the front line's (two in the middle, one towards each flank): off a communication
//     trench well behind them, slantwise forward and straight to the door;
//   - the spawn line's: out of the spawn trench, past the steps at its front edge.
// They stand SunkBy deep in the ground, so that the trench is still one at the door, and
// its last metres have trench walls on either side. Those close in on the door, ever
// narrower (WayWide), until they meet its frame: nobody who attacks it finds cover beside
// it (the user's wish). The village pillboxes have none: they stand among the houses.
public static partial class MapBuilder
{
    private const float WayHalf = 1.3f;         // to the planks
    private const float WayLevel = 3.1f;        // metres before the door that are as deep as its floor
    private const float WayRamp = 4.6f;         // and before those the way down from it
    private const float WayWalls = 6.2f;        // trench walls, no planks
    private const float ShortLevel = 1.1f, ShortRamp = 5.9f;    // the same behind the spawn line: there is less room
    private const float SunkBy = 0.6f;          // a man in it still looks out over the ground
    private const float DoorHalf = 0.5f;        // of the bunker's door

    // From the middle of the way to its trench walls, this far from the door: as wide as
    // the door there, and exponentially wider up to where the planks begin.
    private static float WayWide(float fromDoor)
    {
        return DoorHalf * Mathf.Pow((WayHalf - TimberHalfThick) / DoorHalf, Mathf.Clamp01(fromDoor / WayWalls));
    }

    // Where each leaves the spawn trench, in the order of the bunkers: x now, how far
    // behind SpawnZ, and the x in which it reaches the front edge.
    private static readonly (float from, float back, float edge)[] SpawnWays = { (3.3f, 1.5f, 3.7f), (27.2f, 3f, 26.2f), (62.9f, 2.5f, 63.2f), (86.2f, 0f, 85.2f) };

    private static readonly List<(Vector2 door, int side, string group)> bunkerDoors = new List<(Vector2, int, string)>();
    private static readonly List<(Trench way, string name)> coveredWays = new List<(Trench, string)>();

    private static void ClearCoveredWays()
    {
        bunkerDoors.Clear();
        coveredWays.Clear();
    }

    private static bool IsSunk(string group) => group == "Spawn Trenches" || group == "Trenches" || group == "Flank Bunkers";

    // The floor of those bunkers, up to the outside of their walls.
    private static float BunkerFloorCut(Vector2 p)
    {
        float most = 0f;

        foreach ((Vector2 door, int side, string group) in bunkerDoors)
        {
            float x = Mathf.Abs(p.x - door.x), z = (door.y - p.y) * side;
            if (x > 6f || z < -2f || z > 7f || !IsSunk(group)) continue;
            float half = z < 2.6f ? 3.75f : Mathf.Lerp(3.75f, 2f, (z - 2.6f) / 1.9f);
            most = Mathf.Max(most, SunkBy * (1f - Smooth(half, half + 0.8f, x)) * (1f - Smooth(4.5f, 5.3f, z)) * Smooth(-1f, -0.2f, z));
        }

        return most;
    }

    private static void PlanCoveredWays(int side)
    {
        int behindSpawn = 0;
        string team = side > 0 ? "Allied " : "Central ";

        foreach ((Vector2 door, int of, string group) in bunkerDoors)
        {
            if (of != side || !IsSunk(group)) continue;
            float x = door.x, z = Mathf.Abs(door.y);

            if (group == "Spawn Trenches")
            {
                (float from, float back, float edge) = SpawnWays[behindSpawn++];
                float line = SpawnZ + SpawnLineRear(from);
                AddWay(team + "spawn " + x.ToString("0"), side, SpawnDepth, true, false,
                    new Vector2(from, line + back), new Vector2(edge, line - 1.6f), new Vector2(x, z + 3.2f), new Vector2(x, z + 0.1f));
                continue;
            }

            // The nearest communication trench, from where it is deep already.
            Trench com = null;
            float nearest = float.MaxValue;

            foreach (Trench trench in trenches)
            {
                if (trench.former == null || !trench.old || trench.points[0].y * side < 0f || Mathf.Abs(trench.points[0].x - x) >= nearest) continue;
                nearest = Mathf.Abs(trench.points[0].x - x);
                com = trench;
            }

            float leaves = Mathf.Clamp(z + 8f + nearest * 0.35f, z + 13f, z + 20f), along = 0f;
            while (along < com.Length && com.PointAt(along).y * side < leaves) along += 0.25f;
            var start = new Vector2(com.PointAt(along).x, leaves);
            float hand = Mathf.Sign(start.x - x);
            var points = new List<Vector2> { start };

            // Not straight for 30 m: a bend halfway.
            if (nearest > 20f) points.Add(new Vector2(Mathf.Lerp(start.x, x, 0.45f), leaves - 0.5f));
            points.Add(new Vector2(x + hand * 2.6f, z + 10.4f));
            points.Add(new Vector2(x, z + 6.6f));
            points.Add(new Vector2(x, z + 0.1f));
            AddWay(team + (group == "Trenches" ? "front " : "flank ") + x.ToString("0"), side, 1.6f, false, true, points.ToArray());
        }
    }

    private static void AddWay(string name, int side, float depth, bool shorter, bool old, params Vector2[] points)
    {
        var way = new Trench
        {
            rampStart = false, rampEnd = false, depth = depth, depthEnd = SunkBy, halfFloor = 1.1f, halfTop = 1.7f, bermWidth = 2.2f, berm = 0.3f,
            lined = true, linedFloor = WayHalf, old = old, added = true, levelEnd = shorter ? ShortLevel : WayLevel, bareEnd = WayWalls
        };

        foreach (Vector2 p in points) way.points.Add(new Vector2(p.x, p.y * side));
        way.Finish();
        way.narrows = along => WayWide(way.Length - along);
        way.level = Mathf.Max(0f, way.Length - way.levelEnd - (shorter ? ShortRamp : WayRamp));
        trenches.Add(way);
        coveredWays.Add((way, name));
    }

    // ---- The trench walls by the door ----

    // Scenery like the rest of the way: the players' own model, bags and all.
    private static void PlaceWayWalls(Transform root)
    {
        Transform group = new GameObject("Covered Ways").transform;
        group.SetParent(root, false);
        GameObject model = LoadPrefab("Trench_Wall_01");
        Bounds[] solid = FortificationVisuals.Load().trenchWallSolid;
        int made = 0;

        foreach ((Trench way, string _) in coveredWays)
        {
            foreach (float fromDoor in new[] { 1.5f, 4.42f })
            {
                float along = way.Length - fromDoor;
                Vector2 middle = way.PointAt(along), on = (way.PointAt(along + 0.5f) - way.PointAt(along - 0.5f)).normalized, left = new Vector2(-on.y, on.x);
                float floor = GroundAt(middle.x, middle.y);

                foreach (float hand in new[] { -1f, 1f })
                {
                    // From end to end along that line, its face on it.
                    const float half = 1.5f;
                    float near = WayWide(fromDoor - half), far = WayWide(fromDoor + half), slant = Mathf.Atan((far - near) / (2f * half));
                    Vector2 along2 = (on * Mathf.Cos(slant) - left * (hand * Mathf.Sin(slant))).normalized, out2 = new Vector2(-along2.y, along2.x) * hand;
                    Vector2 at = middle + left * (hand * (near + far) * 0.5f) + out2 * FortificationManager.TrenchWallHalfThick;
                    var wall = (GameObject)PrefabUtility.InstantiatePrefab(model, group);
                    wall.transform.SetPositionAndRotation(new Vector3(at.x, floor - (fromDoor > 3f || way.levelEnd < 2f ? 0.3f : 0.05f), at.y),
                        Quaternion.Euler(0f, -Mathf.Atan2(along2.y, along2.x) * Mathf.Rad2Deg + (hand > 0f ? 0f : 180f), 0f));
                    foreach (Collider own in wall.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(own);

                    foreach (Bounds part in solid)
                    {
                        BoxCollider box = wall.AddComponent<BoxCollider>();
                        box.center = part.center;
                        box.size = part.size;
                    }

                    made++;
                }
            }
        }

        report.AppendLine("Covered ways: " + coveredWays.Count + " to the bunkers, " + made + " trench walls at their doors");
    }

    // What the garrison sees of the ground before it, and what it would see from a
    // bunker that is not sunk: a man's chest, up to 90 m out.
    private static string SeenFrom(List<Transform> posts)
    {
        int all = 0, seen = 0, higher = 0;

        foreach (Transform post in posts)
        {
            for (int turn = -20; turn <= 20; turn += 10)
            {
                Vector3 way = Quaternion.Euler(0f, turn, 0f) * post.forward, eye = post.position + Vector3.up * 1.5f + way * 3.5f;

                foreach (float far in new[] { 15f, 30f, 45f, 60f, 75f, 90f })
                {
                    Vector3 there = post.position + way * far;
                    there.y = GroundAt(there.x, there.z) + 1.2f;
                    all++;
                    if (!Physics.Linecast(eye, there, ~0, QueryTriggerInteraction.Ignore)) seen++;
                    if (!Physics.Linecast(eye + Vector3.up * SunkBy, there, ~0, QueryTriggerInteraction.Ignore)) higher++;
                }
            }
        }

        return all == 0 ? "-" : (100 * seen / all) + "% (not sunk " + (100 * higher / all) + "%)";
    }

    // ---- The check ----

    // Along each: how steep, how high the cover is on both sides of a man, and where he
    // would not fit.
    private static void CheckCoveredWays()
    {
        var line = new StringBuilder("Covered ways (steepest metre; lowest cover on either side, metres from the door; tight spots):");

        foreach ((Trench way, string name) in coveredWays)
        {
            var heights = new List<float>();
            float lowest = float.MaxValue, lowestAt = 0f, steep = 0f, steepAt = 0f;
            string tight = "";

            for (float along = 0f; along <= way.Length + 0.8f; along += 0.25f)
            {
                Vector2 p = along <= way.Length ? way.PointAt(along) : way.PointAt(way.Length) + (way.PointAt(way.Length) - way.PointAt(way.Length - 0.5f)).normalized * (along - way.Length);
                float floor = GroundAt(p.x, p.y);
                heights.Add(floor);
                float slope = heights.Count > 4 ? Mathf.Atan(Mathf.Abs(floor - heights[heights.Count - 5])) * Mathf.Rad2Deg : 0f;

                if (slope > steep)
                {
                    steep = slope;
                    steepAt = way.Length - along + 0.5f;
                }

                var foot = new Vector3(p.x, floor, p.y);

                if (tight.Length < 60 && Physics.CheckCapsule(foot + Vector3.up * 0.75f, foot + Vector3.up * 1.45f, 0.36f, ~0, QueryTriggerInteraction.Ignore))
                {
                    Collider[] with = Physics.OverlapCapsule(foot + Vector3.up * 0.75f, foot + Vector3.up * 1.45f, 0.36f, ~0, QueryTriggerInteraction.Ignore);
                    tight += " " + (way.Length - along).ToString("0.0") + " " + with[0].name;
                }

                if (along > way.Length - 0.3f) continue;
                bool opens = false;

                foreach (Trench other in trenches)
                {
                    if (other == way || !other.bounds.Contains(p)) continue;
                    other.Nearest(p, out float off, out float there);
                    opens |= off < other.halfTop + 1.4f && other.DepthFactor(there) > 0.2f;
                }

                if (opens) continue;
                Vector2 on = (way.PointAt(along + 0.3f) - way.PointAt(along - 0.3f)).normalized;
                var aside = new Vector3(-on.y, 0f, on.x);
                float cover = 0.4f;

                while (cover < 2f && Physics.Raycast(foot + Vector3.up * cover, aside, 7f, ~0, QueryTriggerInteraction.Ignore)
                    && Physics.Raycast(foot + Vector3.up * cover, -aside, 7f, ~0, QueryTriggerInteraction.Ignore))
                {
                    cover += 0.1f;
                }

                if (cover < lowest)
                {
                    lowest = cover;
                    lowestAt = way.Length - along;
                }
            }

            line.Append("\n    " + name + ": " + way.Length.ToString("0") + " m, " + steep.ToString("0") + " deg at " + steepAt.ToString("0.0") + ", cover " + lowest.ToString("0.0") + " m at " + lowestAt.ToString("0.0")
                + (tight == "" ? "" : ", TIGHT at" + tight));
        }

        report.AppendLine(line.ToString());
    }
}
