using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// The trenches as the pack's own picture has them: deep, planked up on both sides
// with the tops of the planks level with the ground. Behind the lines (the spawn
// trench, its ramps and the communication trenches as far as they are deep) that
// is scenery and always there. In the front line two bays a side are finished the
// same way out of what players build (walls, duckboards, fire steps), so they can
// be blown up, and the rest is left to be dug: it shows what a stretch can become.
//
// Also what the ground may be dug to, spot by spot (DigLimits), worked out from
// the plan and from what stands on the map.
public static partial class MapBuilder
{
    private const float TimberJoint = 2.845f;     // from post to post of a wall
    private const float TimberTall = 2.2f;
    private const float TimberOver = 0.15f;       // the tops stand this far out of the ground
    private const float TimberHalfThick = 0.26f;
    private const float TimberFrom = 1.15f;       // shallower than this: no planks
    private const string DigLimitsPath = LayerFolder + "/DigLimits.asset";

    // The fire bays either side of the one the road crosses.
    private static readonly int[] FinishedBays = { 3, 5 };

    private static readonly List<(Vector2 middle, int side)> finishedBays = new List<(Vector2, int)>();
    private static System.Random timberRng = new System.Random(1920);

    private static void ClearTrenchTimber()
    {
        finishedBays.Clear();
        timberRng = new System.Random(1920);
    }

    // ---- Scenery ----

    private static void PlaceTrenchTimber(Transform root)
    {
        Transform group = new GameObject("Trench Timber").transform;
        group.SetParent(root, false);
        GameObject even = LoadPrefab(TrenchKitSetup.WallA), uneven = LoadPrefab(TrenchKitSetup.WallB);
        GameObject[] old = System.Array.ConvertAll(TrenchKitSetup.Old, name => LoadPrefab(name));
        GameObject[] earth = { LoadPrefab(TrenchKitSetup.EarthA), LoadPrefab(TrenchKitSetup.EarthB) };
        GameObject corner = LoadPrefab(TrenchKitSetup.EarthCorner);
        int walls = 0;

        foreach (Trench trench in trenches)
        {
            if (!trench.lined)
            {
                continue;
            }

            EarthAtBends(group, trench, corner);

            foreach (float edge in new[] { trench.linedFloor, -trench.linedFloor })
            {
                List<Vector2> line = Beside(trench.points, edge);

                for (int i = 0; i + 1 < line.Count; i++)
                {
                    walls += PlankUp(group, trench, line[i], line[i + 1], edge > 0f, even, uneven, old, earth);
                }
            }
        }

        report.AppendLine("Trench timber: " + walls + " walls behind the lines; " + finishedBays.Count + " finished bays in the front line");
    }

    // Round the outside of a bend, where the earth behind the one wall and that
    // behind the next leave a wedge open.
    private static void EarthAtBends(Transform group, Trench trench, GameObject corner)
    {
        for (int i = 1; i + 1 < trench.points.Count; i++)
        {
            Vector2 at = trench.points[i], into = (at - trench.points[i - 1]).normalized, on = (trench.points[i + 1] - at).normalized;
            float turn = into.x * on.y - into.y * on.x;
            if (Mathf.Abs(turn) < 0.1f) continue;

            // Bending left, the outside is on the right.
            float edge = turn > 0f ? -trench.linedFloor : trench.linedFloor;
            Vector2 foot = Beside(trench.points, edge)[i], out2 = (foot - at).normalized;
            if (OpenToTheLane(foot, 1.7f) || !WantsPlanks(trench, foot - into * 0.4f) || !WantsPlanks(trench, foot + on * 0.4f)) continue;
            var earth = (GameObject)PrefabUtility.InstantiatePrefab(corner, group);
            earth.transform.SetPositionAndRotation(new Vector3(foot.x, Height(foot.x, foot.y, true) + TimberOver - TimberTall - 0.02f, foot.y),
                Quaternion.Euler(0f, FacingYaw(out2), 0f));
        }
    }

    // The same line this far to the side, its corners where the two sides meet.
    private static List<Vector2> Beside(List<Vector2> points, float off)
    {
        var line = new List<Vector2>();

        for (int i = 0; i < points.Count; i++)
        {
            Vector2 into = (points[i] - points[Mathf.Max(0, i - 1)]).normalized;
            Vector2 on = (points[Mathf.Min(points.Count - 1, i + 1)] - points[i]).normalized;
            if (i == 0) into = on;
            if (i == points.Count - 1) on = into;
            Vector2 first = new Vector2(-into.y, into.x), middle = (first + new Vector2(-on.y, on.x)).normalized;
            line.Add(points[i] + middle * (off / Mathf.Max(0.4f, Vector2.Dot(middle, first))));
        }

        return line;
    }

    // Walls from post to post along one straight, wherever the trench is deep
    // enough and no other opens into it. Behind each the earth is thrown up: the
    // ground's own bank is too coarse to end at the planks. left: the trench is on
    // the right of the way from from to to.
    private static int PlankUp(Transform group, Trench trench, Vector2 from, Vector2 to, bool left, GameObject even, GameObject uneven, GameObject[] old, GameObject[] earth)
    {
        const float step = 0.1f;
        float length = Vector2.Distance(from, to);
        Vector2 way = (to - from) / length;
        float yaw = -Mathf.Atan2(way.y, way.x) * Mathf.Rad2Deg;
        int made = 0;
        float start = -1f;

        for (float s = 0f; s <= length + step; s += step)
        {
            bool wanted = s <= length && WantsPlanks(trench, from + way * s);

            if (wanted)
            {
                if (start < 0f) start = s;
                continue;
            }

            if (start < 0f)
            {
                continue;
            }

            float end = Mathf.Min(s - step, length);
            float run = end - start;

            if (run > 1.2f)
            {
                // Old ones never longer than the wall that is put in their place.
                int count = Mathf.Max(1, trench.old ? Mathf.CeilToInt(run / TimberJoint - 0.05f) : Mathf.RoundToInt(run / TimberJoint));
                float one = run / count;

                for (int i = 0; i < count; i++)
                {
                    Vector2 at = from + way * (start + (i + 0.5f) * one);
                    double kindOf = timberRng.NextDouble();
                    var wall = (GameObject)PrefabUtility.InstantiatePrefab(trench.old ? old[(int)(kindOf * old.Length)] : kindOf < 0.72 ? even : uneven, group);
                    var foot = new Vector3(at.x, Height(at.x, at.y, true) + TimberOver - TimberTall, at.y);
                    foot.y = Mathf.Min(foot.y, UnderTheSight(at) - TimberTall);
                    wall.transform.SetPositionAndRotation(foot, Quaternion.Euler(0f, yaw + (timberRng.NextDouble() < 0.5 ? 180f : 0f), 0f));
                    wall.transform.localScale = new Vector3(one / TimberJoint, 1f, 1f);
                    made++;

                    // Not into a trench that opens at an angle behind its end.
                    GameObject kind = earth[timberRng.Next(earth.Length)];
                    Vector2 back = new Vector2(-way.y, way.x) * (left ? 1f : -1f);
                    float ground = Height(at.x, at.y, true) + TimberOver - TimberTall, first = float.NaN;

                    for (float t = -one * 0.5f; t <= one * 0.5f + 0.11f; t += 0.1f)
                    {
                        if (t <= one * 0.5f + 0.001f && !OpensBehind(trench, at + way * t, back))
                        {
                            if (float.IsNaN(first)) first = t;
                            continue;
                        }

                        if (float.IsNaN(first)) continue;
                        float last = Mathf.Min(t - 0.1f, one * 0.5f), from2 = first;
                        first = float.NaN;
                        if (last - from2 <= 0.4f) continue;
                        Vector2 middle = at + way * ((from2 + last) * 0.5f);
                        var bank = (GameObject)PrefabUtility.InstantiatePrefab(kind, group);
                        bank.transform.SetPositionAndRotation(new Vector3(middle.x, ground, middle.y), Quaternion.Euler(0f, yaw + (left ? 0f : 180f), 0f));
                        bank.transform.localScale = new Vector3((last - from2) / TimberJoint, 1f, 1f);
                    }
                }
            }

            start = -1f;
        }

        return made;
    }

    private static bool OpensBehind(Trench trench, Vector2 end, Vector2 back)
    {
        if (OpenToTheLane(end + back * 0.6f, 1f) || UnderTheSight(end + back * 0.6f, 0.95f) < float.MaxValue) return true;

        foreach (Trench other in trenches)
        {
            if (other == trench) continue;

            foreach (float away in new[] { 0.4f, 0.9f, 1.4f, 1.9f })
            {
                other.Nearest(end + back * away, out float distance, out float there);
                if (distance < (other.lined ? other.linedFloor : other.halfFloor) + 0.05f && other.DepthFactor(there) > 0.2f) return true;
            }
        }

        return false;
    }

    private static bool WantsPlanks(Trench trench, Vector2 p)
    {
        trench.Nearest(p, out _, out float along);

        if (trench.DepthAt(along) * trench.DepthFactor(along) < TimberFrom || along > trench.Length - trench.bareEnd || OpenToTheLane(p, 1.1f))
        {
            return false;
        }

        foreach (Trench other in trenches)
        {
            if (other == trench || !other.bounds.Contains(p))
            {
                continue;
            }

            other.Nearest(p, out float distance, out float there);

            if (distance < (other.lined ? other.linedFloor : other.halfTop) - 0.05f && other.DepthFactor(there) > 0.2f)
            {
                return false;
            }
        }

        return true;
    }

    // ---- The finished bays of the front line ----

    // After everything else on the wire list: the pieces already there keep their
    // places in it, and with them the hand edits.
    private static void PlanFinishedBays()
    {
        foreach ((Vector2 middle, int side) in finishedBays)
        {
            Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;
            float wall = 1.65f;     // as the walls along the front are (TrenchWallSlots)
            float front = side > 0 ? 0f : 180f, step = wall - TimberHalfThick - 0.57f;

            for (int i = -1; i <= 1; i++)
            {
                wirePlans.Add((FortificationType.OldTrenchWall, team, middle + new Vector2(i * TimberJoint, wall * side), front));
            }

            for (int i = 0; i < 4; i++)
            {
                wirePlans.Add((FortificationType.DuckBoards, team, middle + new Vector2((i - 1.5f) * 3f, -0.35f * side), 90f));
            }

            foreach (float x in new[] { -1.5f, 1.5f })
            {
                wirePlans.Add((FortificationType.FireStep, team, middle + new Vector2(x, -step * side), front));
            }
        }

        // Coils of wire over the spawn trench's front edge, clear of the ways out
        // and of the bunker doors.
        foreach (int side in new[] { 1, -1 })
        {
            if (!spawnTrenchBySide.TryGetValue(side, out Trench spawn))
            {
                continue;
            }

            Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;

            for (float x = -24f; x < SpawnEastX - 3f; x += 3.2f)
            {
                bool open = false;
                foreach (float gap in SapX) open |= Mathf.Abs(x - gap) < 4.2f;
                foreach ((float from, float to) in SpawnTraverses) open |= x > from - TraverseSlant - 1.2f && x < to + TraverseSlant + 1.2f;

                foreach ((float mouth, float bend, float rifle) in Junctions)
                {
                    open |= Mathf.Abs(x - Mathf.Lerp(mouth, bend, 3.5f / BendAhead)) < 4.4f || Mathf.Abs(x - Mathf.Lerp(rifle, bend, 3.5f / BendAhead)) < 3.4f;
                }

                foreach ((Vector2 door, int of) in spawnBunkers) open |= of == side && Mathf.Abs(x - door.x) < 3.4f;
                if (open) continue;
                Frame frame = TrenchFrame(spawn, x, side);
                Vector2 at = frame.origin - frame.rear * 3.5f;
                wirePlans.Add((FortificationType.HighWire, team, at, -Mathf.Atan2(frame.along.y, frame.along.x) * Mathf.Rad2Deg));
            }
        }
    }

    // ---- How deep it may be dug ----

    // Under a deck or a roof counts as beside the building.
    private static DigLimits BakeDigLimits(TerrainDigManager dig, bool final)
    {
        const float cell = 1.25f, fine = 0.625f;
        const int more = 5;
        Rect area = Rect.MinMaxRect(PlayArea.xMin - 40f, PlayArea.yMin - 30f, PlayArea.xMax + 40f, PlayArea.yMax + 30f);
        int across = Mathf.CeilToInt(area.width / cell) + 1, along = Mathf.CeilToInt(area.height / cell) + 1;
        int fineAcross = across * 2, fineAlong = along * 2;
        var stands = new bool[fineAcross * fineAlong];
        var founded = new float[fineAcross * fineAlong];     // how deep the building goes that stands there
        var foundations = new Dictionary<Collider, float>();
        var hits = new Collider[64];
        var kinds = new Dictionary<Collider, bool>();
        Physics.SyncTransforms();

        for (int k = 0; k < fineAlong; k++)
        {
            for (int i = 0; i < fineAcross; i++)
            {
                float x = area.xMin + i * fine, z = area.yMin + k * fine, ground = GroundAt(x, z);
                int count = Physics.OverlapCapsuleNonAlloc(new Vector3(x, ground + 0.2f, z), new Vector3(x, ground + 1.5f, z), 0.35f, hits,
                    ~0, QueryTriggerInteraction.Ignore);
                bool there = false;
                founded[k * fineAcross + i] = float.MaxValue;

                for (int h = 0; h < count; h++)
                {
                    if (!Counts(hits[h], kinds)) continue;
                    there = true;
                    founded[k * fineAcross + i] = Mathf.Min(founded[k * fineAcross + i], FoundationOf(hits[h], foundations));
                }

                stands[k * fineAcross + i] = there
                    || Physics.Raycast(new Vector3(x, ground + 0.3f, z), Vector3.up, out RaycastHit over, 14f, ~0, QueryTriggerInteraction.Ignore) && Counts(over.collider, kinds);
            }
        }

        var limits = AssetDatabase.LoadAssetAtPath<DigLimits>(DigLimitsPath);

        if (limits == null)
        {
            limits = ScriptableObject.CreateInstance<DigLimits>();
            AssetDatabase.CreateAsset(limits, DigLimitsPath);
        }

        limits.lowX = area.xMin;
        limits.lowZ = area.yMin;
        limits.cell = cell;
        limits.across = across;
        limits.along = along;
        limits.depth = new byte[across * along];
        int full = 0, beside = 0;

        for (int k = 0; k < along; k++)
        {
            for (int i = 0; i < across; i++)
            {
                float x = area.xMin + i * cell, z = area.yMin + k * cell;
                float nearest = float.MaxValue, founds = float.MaxValue;

                for (int dz = -more; dz <= more; dz++)
                {
                    for (int dx = -more; dx <= more; dx++)
                    {
                        int fx = i * 2 + dx, fz = k * 2 + dz;
                        if (fx < 0 || fz < 0 || fx >= fineAcross || fz >= fineAlong) continue;
                        if (!stands[fz * fineAcross + fx]) continue;
                        float off = Mathf.Sqrt(dx * dx + dz * dz) * fine - 0.35f;
                        nearest = Mathf.Min(nearest, off);

                        // Never out from under a building.
                        founds = Mathf.Min(founds, founded[fz * fineAcross + fx] + 0.8f * Mathf.Max(0f, off - 0.5f));
                    }
                }

                // The village and the canal keep the metre they always had.
                Vector2 p = new Vector2(x, z);
                float town = Mathf.Min(DistanceOutside(Village, p), DistanceOutside(Rect.MinMaxRect(CanalWestX, -8f, CanalEastX, 8f), p));
                float open = Mathf.Lerp(DigRules.BesideDepth, DigRules.OpenDepth, Smooth(0f, 6f, town));
                float dug = Mathf.Max(0f, Height(x, z, true) - Height(x, z));
                float depth = Mathf.Min(DigRules.Allowed(dug, open, nearest), Mathf.Min(founds, DownToTheWater(x, z)));
                int centimetres = PlankedAt(p) || UnderWater(x, z) ? 0 : Mathf.RoundToInt(depth * 100f);
                limits.depth[k * across + i] = (byte)Mathf.Clamp(centimetres, 0, 255);
                if (centimetres >= 139) full++;
                if (nearest <= DigRules.BesideClear) beside++;
            }
        }

        KeepWalkable(limits);
        EditorUtility.SetDirty(limits);

        if (dig != null && (dig.limits != limits || !Mathf.Approximately(dig.maxDigDepth, DigRules.OpenDepth)))
        {
            dig.limits = limits;
            dig.maxDigDepth = DigRules.OpenDepth;
            EditorUtility.SetDirty(dig);
        }

        if (final)
        {
            report.AppendLine("Digging: " + DigRules.OpenDepth + " m in " + (100f * full / limits.depth.Length).ToString("0") + "% of the ground, no more than " + DigRules.BesideDepth + " m beside anything that stands there ("
                + (100f * beside / limits.depth.Length).ToString("0.0") + "%); " + across + " x " + along + " values");
        }

        return limits;
    }

    // From where nothing may be dug to where it may, no steeper than a man walks up;
    // a little less yet than a scoop's own sides, the ground is not flat to begin with.
    private static void KeepWalkable(DigLimits limits)
    {
        const float slope = 0.55f;
        int across = limits.across, along = limits.along;
        var depth = System.Array.ConvertAll(limits.depth, d => (float)d);
        float straight = slope * limits.cell * 100f, corner = straight * 1.4142f;

        void From(int at, int i, int k, float more)
        {
            if (i >= 0 && k >= 0 && i < across && k < along) depth[at] = Mathf.Min(depth[at], depth[k * across + i] + more);
        }

        for (int k = 0; k < along; k++)
        {
            for (int i = 0; i < across; i++)
            {
                int at = k * across + i;
                From(at, i - 1, k, straight); From(at, i, k - 1, straight); From(at, i - 1, k - 1, corner); From(at, i + 1, k - 1, corner);
            }
        }

        for (int k = along - 1; k >= 0; k--)
        {
            for (int i = across - 1; i >= 0; i--)
            {
                int at = k * across + i;
                From(at, i + 1, k, straight); From(at, i, k + 1, straight); From(at, i + 1, k + 1, corner); From(at, i - 1, k + 1, corner);
            }
        }

        limits.depth = System.Array.ConvertAll(depth, d => (byte)Mathf.Clamp(Mathf.FloorToInt(d), 0, 255));
    }

    // In a trench that is finished and lined, or in the bank behind its planks: as
    // it is, for good. The planks and the earth on them follow nothing down.
    private static bool PlankedAt(Vector2 p)
    {
        bool planked = false;

        foreach (Trench trench in trenches)
        {
            if (!trench.lined && trench.finished.Count == 0 && !trench.bounds.Contains(p)) continue;
            trench.Nearest(p, out float distance, out float along);

            if (trench.Straight(along) > 0.3f)
            {
                planked |= distance < trench.linedFloor + (trench.lined ? 2.4f : 1.7f);
            }
            else if (distance < trench.halfTop)
            {
                return false;   // another opens into it: that one stays to be dug
            }
        }

        return planked;
    }

    // How far a building goes down into the ground, metres; what follows the ground
    // down (GroundSettle) has no need of it.
    private static float FoundationOf(Collider solid, Dictionary<Collider, float> known)
    {
        if (known.TryGetValue(solid, out float deep))
        {
            return deep;
        }

        Transform piece = solid.transform;
        while (piece.parent != null && !piece.name.StartsWith("Bld_")) piece = piece.parent;
        deep = float.MaxValue;

        if (piece.name.StartsWith("Bld_"))
        {
            Bounds all = RendererBounds(piece.gameObject);
            deep = Mathf.Max(0.05f, GroundAt(all.center.x, all.center.z) - all.min.y - 0.05f);
        }

        known[solid] = deep;
        return deep;
    }

    // Not the ground, planks, fences and wire, nor what follows the ground down by
    // itself.
    private static bool Counts(Collider solid, Dictionary<Collider, bool> known)
    {
        if (known.TryGetValue(solid, out bool counts))
        {
            return counts;
        }

        counts = !(solid is TerrainCollider);

        for (Transform t = solid.transform; t != null && counts; t = t.parent)
        {
            counts = !(t.name.StartsWith("Trench_") || t.name.StartsWith("Prop_Fence") || t.name.StartsWith("Prop_Wire") || t.name == LifeGroup
                || t.name.StartsWith("Garrison") || t.GetComponent<MapFortification>() != null);
        }

        known[solid] = counts;
        return counts;
    }
}
