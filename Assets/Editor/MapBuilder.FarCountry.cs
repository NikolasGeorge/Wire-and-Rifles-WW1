using System.Collections.Generic;
using UnityEngine;

// The world past the battlefield, so the map reads as one stretch of a long
// front rather than an arena: the trenches, wire and shell holes carry on
// past both ends, and behind each side open country goes back into the
// haze, with the roads and tracks running on out of the map (lined with
// poplars), copses, farms (wrecked near the front, standing further back)
// and a gun line. None of it can be reached for long (the out-of-bounds
// line), so none of it is gameplay.
//
// Also the old line: a shallow trench from an earlier year across no man's
// land, cover on the long way over.
//
// Everything here draws from its own sequence (farRng): drawing from the
// map's would shift the pieces placed after it, and the hand edits on them.
public static partial class MapBuilder
{
    // The front runs on unbroken from both ends of the trench to these x, far
    // into the haze. Out to just past the out-of-bounds line (FrontSplit) it
    // is the real front (the front trench's depth, trench walls, wire);
    // beyond that it is scenery (deeper so it reads from afar, sandbag and
    // wire props, bunkers nobody mans).
    private const float FarFrontWestX = -440f;
    private const float FarFrontEastX = 500f;
    private static readonly Dictionary<int, (float west, float east)> frontSplits = new Dictionary<int, (float, float)>();
    private static readonly List<(Trench trench, int side)> frontExtensions = new List<(Trench, int)>();
    private static readonly List<List<Vector2>> farTracks = new List<List<Vector2>>();
    private static System.Random farRng = new System.Random(1918);

    private static float FarRand(float min, float max) => min + (float)farRng.NextDouble() * (max - min);

    private static string FarPick(params string[] names) => names[farRng.Next(names.Length)];

    private static void ClearFarCountry()
    {
        farRng = new System.Random(1918);
        farTracks.Clear();
        frontSplits.Clear();
        frontExtensions.Clear();
    }

    // Where the front line leaves the battlefield on each side: a few metres
    // past the out-of-bounds line, going out from each end of the trench.
    private static (float west, float east) FrontSplit(int side)
    {
        if (frontSplits.TryGetValue(side, out (float west, float east) split))
        {
            return split;
        }

        float z = FrontZ * side;
        float west = TrenchWestX;
        float east = TrenchEastX;

        while (west > FarFrontWestX + 40f && EdgeDistance(new Vector2(west, z)) < BoundsEdgeDistance + 6f) west -= 1f;
        while (east < FarFrontEastX - 40f && EdgeDistance(new Vector2(east, z)) < BoundsEdgeDistance + 6f) east += 1f;

        split = (west, east);
        frontSplits[side] = split;
        return split;
    }

    private static IEnumerable<(float from, float to)> FarFrontX(int side)
    {
        (float west, float east) = FrontSplit(side);
        yield return (FarFrontWestX, west);
        yield return (east, FarFrontEastX);
    }

    // Past the out-of-bounds line: scenery only from here (the gameplay wire
    // and trench walls stop just short of it).
    private static bool PastBoundsLine(Vector2 p) => EdgeDistance(p) > BoundsEdgeDistance - 1f;

    // ---- Planning (before the terrain is shaped) ----

    // Tracks back from each camp to the rear, west from the small village
    // and east from the farm road, on to the edge of the land.
    private static void PlanFarLanes()
    {
        foreach (int side in new[] { 1, -1 })
        {
            float[] x = { 44f, 41f, 47f, 40f, 46f, 38f, 44f, 40f };
            float[] behind = { 15f, 37f, 72f, 122f, 182f, 262f, 342f, 432f };
            var track = new List<Vector2>();

            for (int i = 0; i < x.Length; i++)
            {
                track.Add(new Vector2(x[i], (SpawnZ + behind[i]) * side));
            }

            farTracks.Add(track);
        }

        farTracks.Add(new List<Vector2>
        {
            new Vector2(-17f, -1.5f), new Vector2(-34f, -4f), new Vector2(-56f, 1f), new Vector2(-88f, -3f), new Vector2(-135f, 4f),
            new Vector2(-195f, -2f), new Vector2(-270f, 5f), new Vector2(-360f, -3f), new Vector2(-460f, 4f), new Vector2(-610f, 0f)
        });
        farTracks.Add(new List<Vector2>
        {
            new Vector2(114f, 6f), new Vector2(135f, 8f), new Vector2(160f, 4f), new Vector2(205f, 9f), new Vector2(265f, 2f),
            new Vector2(340f, 7f), new Vector2(430f, 0f), new Vector2(540f, 5f), new Vector2(700f, 2f)
        });

        lanes.AddRange(farTracks);
    }

    // A shallow trench from an earlier year across no man's land, broken
    // where the road to the bridge runs and short of the farm road. Fire bays
    // and traverses like the front line, half filled in.
    private static void PlanOldLine()
    {
        int pieces = 0;

        foreach (int side in new[] { 1, -1 })
        {
            foreach ((float from, float to) in new[] { (-30f, 26f), (64f, 108f) })
            {
                Trench old = new Trench { depth = 0.6f, halfFloor = 1f, halfTop = 1.9f, berm = 0.25f, bermWidth = 2f };
                GreekKey(old, from, to, OldLineZ * side, (OldLineZ + 4f) * side, 10f, 6f);
                trenches.Add(old);
                pieces++;
            }
        }

        report.AppendLine("Old line: " + pieces + " stretches of shallow trench at z +/-" + OldLineZ);
    }

    // The front trench carried on past both ends of the map, joined to the
    // stretch that leaves the battlefield (PlanFrontExtension): no ramp where
    // they meet.
    private static void PlanFarFront()
    {
        foreach (int side in new[] { 1, -1 })
        {
            foreach ((float from, float to) in FarFrontX(side))
            {
                bool west = from <= FarFrontWestX;
                Trench far = new Trench { depth = 1.1f, berm = 0.35f, rampStart = west, rampEnd = !west };
                GreekKey(far, from, to, FrontZ * side, (FrontZ + TraverseRecess) * side, BayLength, TraverseLength);
                trenches.Add(far);
                frontExtensions.Add((far, side));
            }
        }
    }

    // The front trench on from both its ends to where it leaves the
    // battlefield, as dug as the rest of the line (trench walls up to the
    // out-of-bounds line), then bunkers along the far front behind it.
    // Planned with the flanks (late; farRng for the bunker spacing) so the
    // map's own sequence and the hand edits on it do not move.
    private static void PlanFrontExtension()
    {
        int walls = 0;
        int bunkers = 0;

        foreach (int side in new[] { 1, -1 })
        {
            (float splitWest, float splitEast) = FrontSplit(side);
            float z0 = FrontZ * side;
            float zBack = (FrontZ + TraverseRecess) * side;

            foreach ((float from, float to) in new[] { (splitWest, TrenchWestX), (TrenchEastX, splitEast) })
            {
                Trench near = new Trench { rampStart = false, rampEnd = false, easy = true };
                GreekKey(near, from, to, z0, zBack, BayLength, TraverseLength);
                trenches.Add(near);
                frontExtensions.Add((near, side));

                int before = wirePlans.Count;
                PlanTrenchWalls(near, side, z0, PastBoundsLine);
                walls += wirePlans.Count - before;
            }

            // Bunkers behind the far front every 70-100 m, like the two
            // behind the line in play. Out of bounds, so never garrisoned.
            foreach ((float from, float to) in FarFrontX(side))
            {
                bool west = from <= FarFrontWestX;
                float x = west ? to - FarRand(25f, 45f) : from + FarRand(25f, 45f);

                while (west ? x > from + 20f : x < to - 20f)
                {
                    if (PlanFarBunker(side, x))
                    {
                        bunkers++;
                    }

                    x += (west ? -1f : 1f) * FarRand(70f, 100f);
                }
            }
        }

        report.AppendLine("Front carried on past the line: " + walls + " trench walls in play, " + bunkers
            + " bunkers out past it; leaves the battlefield at x " + FrontSplit(1).west.ToString("0") + "/" + FrontSplit(1).east.ToString("0")
            + " (Allied), " + FrontSplit(-1).west.ToString("0") + "/" + FrontSplit(-1).east.ToString("0") + " (Central)");
    }

    private static bool PlanFarBunker(int side, float x)
    {
        float roomIn = 1.35f * BunkerScale;

        for (float dz = 15f; dz <= 25f; dz += 1.5f)
        {
            foreach (float dx in new[] { 0f, -4f, 4f, -8f, 8f })
            {
                Vector2 door = new Vector2(x + dx, (FrontZ + dz) * side);
                Vector2 room = door - new Vector2(0f, roomIn * side);

                if (EdgeDistance(room) < BoundsEdgeDistance + 10f || NearTrench(room, 4f) || !IsFree(room, 5f)
                    || RoadDistance(room) < 8f || LaneDistance(room) < 8f || InCrater(room))
                {
                    continue;
                }

                PlanBunker(door, side, "Far Country");
                return true;
            }
        }

        return false;
    }

    // Bays at z0 with traverses set back at zBack, west to east.
    private static void GreekKey(Trench trench, float from, float to, float z0, float zBack, float bay, float traverse)
    {
        float x = from;
        trench.points.Add(new Vector2(x, z0));

        while (x < to - 0.1f)
        {
            float bayEnd = Mathf.Min(x + bay, to);
            trench.points.Add(new Vector2(bayEnd, z0));
            x = bayEnd;

            if (x + traverse + 2f < to)
            {
                trench.points.Add(new Vector2(x, zBack));
                trench.points.Add(new Vector2(x + traverse, zBack));
                trench.points.Add(new Vector2(x + traverse, z0));
                x += traverse;
            }
        }

        trench.Finish();
    }

    // Shell holes between the far trenches.
    private static void PlanFarCraters()
    {
        int placed = 0;

        for (int attempt = 0; attempt < 4000 && placed < 150; attempt++)
        {
            bool west = FarRand(0f, 1f) < 0.5f;
            Vector2 p = new Vector2(west ? FarRand(-430f, -100f) : FarRand(190f, 490f), FarRand(-(WireZ1 - 4f), WireZ1 - 4f));
            float radius = FarRand(2f, 5.5f);

            if (EdgeDistance(p) < BoundsEdgeDistance + radius + 3f || NearTrench(p, radius + 2.5f)
                || RoadDistance(p) < radius + 3f || LaneDistance(p) < radius + 2.5f)
            {
                continue;
            }

            bool overlaps = false;

            foreach (Crater other in craters)
            {
                if (Vector2.Distance(other.center, p) < 0.8f * (other.radius + radius))
                {
                    overlaps = true;
                    break;
                }
            }

            if (!overlaps)
            {
                craters.Add(new Crater { center = p, radius = radius, depth = radius * FarRand(0.22f, 0.32f) });
                placed++;
            }
        }

        report.AppendLine("Far craters: " + placed);
    }

    // ---- Placing (after the terrain) ----

    private static int PlaceFarCountry(Transform g)
    {
        int count = 0;
        int trees = 0;
        float outside = BoundsEdgeDistance + 5f;
        float half = TerrainSize.x * 0.5f - 12f;

        bool Beyond(Vector2 p) => EdgeDistance(p) > outside && Mathf.Abs(p.x - CenterX) < half && Mathf.Abs(p.y) < half;

        GameObject Put(string prefab, Vector2 p, float yaw, float scale, float sink, float align, float tilt = 0f)
        {
            GameObject go = Instantiate(prefab, g, p, yaw, scale, sink, align, tilt);
            if (go != null) count++;
            return go;
        }

        void House(string prefab, Vector2 center, float yaw, float sink)
        {
            (Vector2 size, Vector2 offset) = Footprint(prefab);
            Vector3 shift = Quaternion.Euler(0f, yaw, 0f) * new Vector3(offset.x, 0f, offset.y);
            Put(prefab, HouseSpot(prefab, center - new Vector2(shift.x, shift.z), yaw), yaw, HouseScale, sink, 0f);
            occupied.Add(new Vector3(center.x, center.y, Mathf.Max(size.x, size.y) * 0.5f + 2f));
        }

        // A gun line well behind each side (the guns the sky glows are from).
        foreach (int side in new[] { 1, -1 })
        {
            bool allied = side > 0;
            string[] guns = allied ? new[] { "Veh_BL-9.2_01", "Veh_QF-18_01" } : new[] { "Veh_21-CM_01", "Veh_FK-96_01" };
            float facing = allied ? 180f : 0f;
            float[] gunX = { 0f, 28f, 62f, 90f };

            for (int i = 0; i < gunX.Length; i++)
            {
                Vector2 gun = new Vector2(gunX[i], (SpawnZ + 72f) * side);
                Put(guns[i % 2], gun, facing + FarRand(-8f, 8f), 1f, 0.05f, 0.5f);
                Put("Prop_Sandbag_Wall_01", gun + new Vector2(0f, -5f * side), 0f, 1f, 0.1f, 0f);
                Put("Prop_Sandbag_Wall_02", gun + new Vector2(-3.6f, -3f * side), 90f, 1f, 0.1f, 0f);
                Put("Prop_Sandbag_Wall_02", gun + new Vector2(3.6f, -3f * side), 90f, 1f, 0.1f, 0f);
                Put(FarPick("Prop_Shell_Stak_01", "Prop_Shell_Stak_02"), gun + new Vector2(3f, 3f * side), FarRand(0f, 360f), 1f, 0f, 0f);
                occupied.Add(new Vector3(gun.x, gun.y, 6f));
            }
        }

        // Farms: wrecked out on the flanks of the front, standing further
        // back (a hamlet on each rear track).
        string[] ruins = { "Bld_House_Destroyed_01", "Bld_House_Destroyed_03", "Bld_House_Destroyed_05", "Bld_House_Destroyed_06", "Bld_House_Destroyed_Preset_03" };
        (float x, float z, float yaw, bool standing)[] farms =
        {
            (-150f, 40f, 15f, false), (-235f, -75f, 100f, false), (-330f, 22f, -20f, false), (245f, -32f, 70f, false), (335f, 60f, 190f, false),
            (60f, SpawnZ + 172f, 90f, true), (25f, SpawnZ + 190f, -90f, true), (63f, SpawnZ + 208f, 90f, false), (22f, SpawnZ + 160f, -90f, false),
            (60f, -(SpawnZ + 172f), 90f, true), (25f, -(SpawnZ + 190f), -90f, true), (63f, -(SpawnZ + 208f), 90f, false), (22f, -(SpawnZ + 160f), -90f, false),
            (160f, SpawnZ + 120f, 0f, true), (-120f, SpawnZ + 95f, 30f, false), (-95f, -(SpawnZ + 125f), 160f, true), (175f, -(SpawnZ + 70f), 200f, false)
        };

        foreach (var farm in farms)
        {
            Vector2 at = new Vector2(farm.x, farm.z);

            if (!Beyond(at) || NearTrench(at, 9f) || RoadDistance(at) < 10f || LaneDistance(at) < 7f)
            {
                report.AppendLine("  far farm skipped (in the way): " + at);
                continue;
            }

            House(farm.standing ? FarPick("Bld_House_01", "Bld_House_02") : FarPick(ruins), at, farm.yaw, 0.12f);
        }

        // The front past the out-of-bounds line, on from where the gameplay
        // wire and trench walls stop: the same two belts (low wire close in,
        // runs of high wire further out) and sandbags along the fire bays.
        bool OnFarFront(Vector2 p) => PastBoundsLine(p) && Mathf.Abs(p.x - CenterX) < half;
        int farWire = 0;
        int farSandbags = 0;

        foreach (int side in new[] { 1, -1 })
        {
            foreach (int dir in new[] { 1, -1 })
            {
                float start = dir > 0 ? TrenchEastX + 1.6f : TrenchWestX - 1.6f;
                float end = dir > 0 ? FarFrontEastX : FarFrontWestX;

                for (float x = start; (end - x) * dir > 0f; x += 3.2f * dir)
                {
                    if (FarRand(0f, 1f) < 0.15f) continue;
                    Vector2 p = new Vector2(x + FarRand(-0.3f, 0.3f), WireZ1 * side + FarRand(-0.4f, 0.4f));
                    float yaw = FarRand(-6f, 6f);
                    if (!OnFarFront(p) || InCrater(p) || LaneDistance(p) < 3f) continue;
                    if (Put(FarPick("Prop_Wire_03_01", "Prop_Wire_03_01", "Prop_Wire_03_02", "Prop_Wire_03_03"), p, yaw, 1f, 0.05f, 0.6f) != null) farWire++;
                }

                for (float run = start + FarRand(0f, 6f) * dir; (end - run) * dir > 0f; run += (9.6f + FarRand(5f, 9f)) * dir)
                {
                    for (int i = 0; i < 3; i++)
                    {
                        Vector2 p = new Vector2(run + i * 3.2f * dir, WireZ2 * side + FarRand(-0.3f, 0.3f));
                        float yaw = FarRand(-4f, 4f);
                        if (!OnFarFront(p) || InCrater(p) || LaneDistance(p) < 3f) continue;
                        if (Put(FarPick("Prop_Wire_01_01", "Prop_Wire_01_01", "Prop_Wire_01_02", "Prop_Wire_01_03", "Prop_Wire_01_04"), p, yaw, 1f, 0.05f, 0.6f) != null) farWire++;
                    }
                }
            }
        }

        // Planks where the trench walls would be, top about 0.2 m over the ground
        // as in play (the wall model is 2.2 m, based 2 m under the ground; the
        // slope is ~0.8 of the depth down at that spot).
        foreach ((Trench trench, int side) in frontExtensions)
        {
            float sink = 2f - 0.81f * trench.depth;

            foreach ((Vector2 at, float yaw) in TrenchWallSlots(trench, side, FrontZ * side))
            {
                if (FarRand(0f, 1f) < 0.2f || !OnFarFront(at) || InCrater(at)) continue;
                if (Put(TrenchKitSetup.Old[farSandbags % TrenchKitSetup.Old.Length], at, yaw, 1f, sink, 0f) != null) farSandbags++;
            }
        }

        report.AppendLine("Far front: " + farWire + " wire and " + farSandbags + " trench walls past the line");

        // Telegraph poles on down the farm road.
        for (float pz = -620f; pz < 625f; pz += 24f)
        {
            Vector2 p = new Vector2(RoadX(pz) - 4.5f, pz);
            if (!Beyond(p)) continue;
            float tilt = FarRand(0f, 1f) < 0.35f ? FarRand(-8f, 8f) : 0f;
            Put(FarRand(0f, 1f) < 0.8f ? "Prop_Powerpole_01_01" : FarPick("Prop_Powerpole_01_02", "Prop_Powerpole_01_03"), p, 90f + FarRand(-5f, 5f), 1f, 0.2f, 0f, tilt);
            occupied.Add(new Vector3(p.x, p.y, 1f));
        }

        // Poplars along the road and the tracks, a few gone or snapped off.
        var lines = new List<(List<Vector2> line, float left, float right)> { (road, 8f, 6f) };
        foreach (List<Vector2> track in farTracks) lines.Add((track, 4.5f, 4.5f));

        foreach ((List<Vector2> line, float left, float right) in lines)
        {
            for (int i = 0; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i];
                Vector2 b = line[i + 1];
                float length = Vector2.Distance(a, b);
                Vector2 along = (b - a) / length;
                Vector2 normal = new Vector2(-along.y, along.x);

                for (float s = 6f; s < length; s += 12f)
                {
                    foreach (float offset in new[] { -left, right })
                    {
                        Vector2 p = a + along * (s + FarRand(-1.5f, 1.5f)) + normal * offset;
                        if (FarRand(0f, 1f) < 0.22f || !Beyond(p) || !Clear(p, 1.5f)) continue;
                        bool snapped = FarRand(0f, 1f) < 0.15f;
                        GameObject tree = snapped
                            ? Put(FarPick("Env_Tree_Shards_01", "Env_Tree_Shards_02", "Env_Tree_Log_01"), p, FarRand(0f, 360f), FarRand(1.4f, 2.2f), 0.1f, 0.3f)
                            : Put(TallTrees[farRng.Next(TallTrees.Length)], p, FarRand(0f, 360f), FarRand(2.1f, 2.9f), 0.1f, 0.3f);
                        if (tree != null) trees++;
                        occupied.Add(new Vector3(p.x, p.y, 1.5f));
                    }
                }
            }
        }

        // Copses out in the fields.
        int copses = 0;

        for (int attempt = 0; attempt < 400 && copses < 30; attempt++)
        {
            Vector2 c = new Vector2(FarRand(CenterX - half, CenterX + half), FarRand(-half, half));
            float edge = EdgeDistance(c);

            if (edge < 35f || edge > 330f || !Beyond(c) || LaneDistance(c) < 12f || RoadDistance(c) < 14f || NearTrench(c, 10f) || !Clear(c, 12f))
            {
                continue;
            }

            int wanted = 5 + farRng.Next(7);
            float spread = FarRand(6f, 16f);

            for (int i = 0; i < wanted * 3 && wanted > 0; i++)
            {
                Vector2 p = c + new Vector2(FarRand(-spread, spread), FarRand(-spread, spread));
                if (!Beyond(p) || !Clear(p, 1.2f) || LaneDistance(p) < 4f) continue;
                Put(TallTrees[farRng.Next(TallTrees.Length)], p, FarRand(0f, 360f), FarRand(1.6f, 2.8f), 0.1f, 0.4f);
                occupied.Add(new Vector3(p.x, p.y, 1.2f));
                trees++;
                wanted--;
            }

            occupied.Add(new Vector3(c.x, c.y, spread * 0.5f));
            copses++;
        }

        report.AppendLine("Far country: " + count + " pieces (" + trees + " trees, " + copses + " copses, farms, gun lines, the front past the map)");
        return count;
    }
}
