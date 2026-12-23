using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The line the teams spawn in, after drawings of the time (the user's wish):
//   - the trench steps back round traverses, so that nobody fires along all of it;
//   - where a communication trench comes in it bends: the last leg runs slantwise
//     to a barricade of sandbags with a way round it, and either side of its mouth
//     there is a step to throw grenades from. The leg beyond the bend points
//     straight at a step further along (the rifle's place), and the ground between
//     is worn down into a shallow lane, so that he sees into it;
//   - side trenches off the communication trenches to the guns, and covered ways to
//     the bunkers (MapBuilder.CoveredWays);
//   - behind the trench the earth is thrown up higher than before it (the parados).
//
// What was planned with the trenches as they were keeps its dice (Trench.former),
// and with them the hand edits; what then stands in the way is moved aside.
public static partial class MapBuilder
{
    // A communication trench's way into the spawn line, x only: where it opens, its
    // bend, and the step from which one looks up its far leg. In the order of CommsX.
    private static readonly (float mouth, float bend, float rifle)[] Junctions =
    {
        (-10.5f, -16.5f, -22.8f), (18.5f, 12.5f, 6.2f), (78f, 72f, 65.7f), (100.5f, 106.5f, 112.8f)
    };

    private const float BendAhead = 11.5f;      // of the spawn line
    private const float FarLegAhead = 25f;      // where the far leg ends
    private const float SpawnWestX = -28f, SpawnEastX = 118f;

    // The floor of a traverse, from x to x; it is TraverseStep further back and the
    // trench gets there over TraverseSlant.
    private static readonly (float from, float to)[] SpawnTraverses = { (-2.4f, 1.6f), (27.4f, 31.8f), (58.2f, 62.6f), (88.4f, 92.4f) };
    private const float TraverseStep = 4f, TraverseSlant = 1.8f;

    private const float LaneDeepest = 1.4f, LaneHalf = 0.9f, LaneTop = 2f;
    private const float LaneLooksTo = 12f;      // metres past the bend he sees a man to the waist
    private const float ParadosHigh = 0.5f, ParadosWide = 3.4f;

    private static readonly List<(Vector2 from, Vector2 to)> firingLanes = new List<(Vector2, Vector2)>();
    private static readonly List<(Vector2 at, Vector2 wall, float yaw, Team team)> barricades = new List<(Vector2, Vector2, float, Team)>();

    private static void ClearSpawnLine()
    {
        firingLanes.Clear();
        laneSights.Clear();
        ClearCoveredWays();
        barricades.Clear();
    }

    // How far behind SpawnZ the middle of the trench ran before, and runs now.
    private static readonly Vector2[] SpawnLineBefore =
    {
        new Vector2(-12f, 1.2f), new Vector2(4f, -1f), new Vector2(20f, 1f), new Vector2(30f, 0f),
        new Vector2(60f, 0f), new Vector2(70f, 1f), new Vector2(86f, -1f), new Vector2(102f, 1.2f)
    };

    private static float SpawnLineRear(float x)
    {
        int i = 0;
        while (i + 2 < SpawnLineBefore.Length && SpawnLineBefore[i + 1].x < x) i++;
        Vector2 a = SpawnLineBefore[i], b = SpawnLineBefore[i + 1];
        return Mathf.Lerp(a.y, b.y, Mathf.InverseLerp(a.x, b.x, x));
    }

    private static void SpawnLine(Trench spawn, int side)
    {
        var line = new List<Vector2> { new Vector2(SpawnWestX, SpawnLineRear(SpawnWestX)), new Vector2(SpawnEastX, SpawnLineRear(SpawnEastX)) };

        foreach (Vector2 p in SpawnLineBefore)
        {
            bool stepped = false;
            foreach ((float from, float to) in SpawnTraverses) stepped |= p.x > from - TraverseSlant - 1f && p.x < to + TraverseSlant + 1f;
            if (!stepped) line.Add(p);
        }

        foreach ((float from, float to) in SpawnTraverses)
        {
            line.Add(new Vector2(from - TraverseSlant, SpawnLineRear(from - TraverseSlant)));
            line.Add(new Vector2(from, SpawnLineRear(from) + TraverseStep));
            line.Add(new Vector2(to, SpawnLineRear(to) + TraverseStep));
            line.Add(new Vector2(to + TraverseSlant, SpawnLineRear(to + TraverseSlant)));
        }

        line.Sort((a, b) => a.x.CompareTo(b.x));
        spawn.former = spawn.Copy();
        spawn.points.Clear();
        foreach (Vector2 p in line) spawn.points.Add(new Vector2(p.x, (SpawnZ + p.y) * side));
        spawn.parados = side;
        spawn.Finish();
    }

    // The end of a communication trench: up to about 40 m from the spawn line as it
    // was, then the two legs.
    private static void BendIntoSpawnLine(Trench com, int which, int side)
    {
        (float mouth, float bend, float rifle) = Junctions[which];
        com.former = com.Copy();
        while (Mathf.Abs(com.points[com.points.Count - 1].y) > SpawnZ - 39f) com.points.RemoveAt(com.points.Count - 1);

        var step = new Vector2(rifle, SpawnZ + SpawnLineRear(rifle));
        var turn = new Vector2(bend, SpawnZ - BendAhead);
        Vector2 far = step + (turn - step) * ((step.y - (SpawnZ - FarLegAhead)) / (step.y - turn.y));
        var opens = new Vector2(mouth, SpawnZ + SpawnLineRear(mouth));
        Vector2 Of(Vector2 p) => new Vector2(p.x, p.y * side);
        com.points.Add(Of(far));
        com.points.Add(Of(turn));
        com.points.Add(Of(opens));
        com.Finish();
        firingLanes.Add((Of(step), Of(turn)));

        // The barricade: half walls, two high, first on the one side, then on the other.
        Vector2 leg = (Of(turn) - Of(opens)).normalized, left = new Vector2(-leg.y, leg.x);
        Team team = side > 0 ? Team.AlliedPowers : Team.CentralPowers;
        float off = com.linedFloor - TimberHalfThick - FortificationManager.HalfStep;

        foreach ((float along, float hand) in new[] { (4.9f, 1f), (7.5f, -1f) })
        {
            Vector2 wall = left * hand;
            barricades.Add((Of(opens) + leg * along + wall * off, wall, -Mathf.Atan2(-wall.y, -wall.x) * Mathf.Rad2Deg, team));
        }
    }

    // Side trenches: to the guns halfway back, and to the bunkers (MapBuilder.CoveredWays).
    private static void PlanSideTrenches(int side)
    {
        void Dig(float depth, bool planks, params Vector2[] way)
        {
            var spur = new Trench { rampStart = false, depth = depth, lined = planks, linedFloor = 1.85f, old = planks, easy = !planks, added = true };
            foreach (Vector2 p in way) spur.points.Add(new Vector2(p.x, p.y * side));
            spur.Finish();
            trenches.Add(spur);
        }

        Dig(1.5f, true, new Vector2(12.75f, 198f), new Vector2(21.8f, 198.6f));
        Dig(1.5f, true, new Vector2(71.25f, 198f), new Vector2(67.5f, 203.5f), new Vector2(63.5f, 201.5f));
        PlanCoveredWays(side);

        // No shell hole in what is new: it keeps its place in the list, for the dice.
        for (int i = 0; i < craters.Count; i++)
        {
            Crater hole = craters[i];
            if (InNewTrench(hole.center, hole.radius * 1.4f + 0.5f, out _, out _)) hole.depth = 0f;
            craters[i] = hole;
        }
    }

    // ---- The ground ----

    // 1 in the middle of a lane, 0 beside it. from: where it begins, seen from the step.
    // share: how far along it, which: the lane.
    private static float InFiringLane(Vector2 p, float half, float top, float from, out float share, out int which)
    {
        float most = 0f;
        share = 0f;
        which = -1;

        for (int i = 0; i < firingLanes.Count; i++)
        {
            (Vector2 a, Vector2 b) = firingLanes[i];
            Vector2 way = b - a, off = p - a;
            float length = way.magnitude;
            way /= length;
            float along = Vector2.Dot(off, way);
            if (along < from || along > length) continue;
            float here = 1f - Smooth(half, top, Mathf.Abs(off.x * way.y - off.y * way.x));

            if (here > most)
            {
                most = here;
                share = along / length;
                which = i;
            }
        }

        return most;
    }

    // His eye on the step, and as far as he should see down the leg: heights at the
    // step and at the bend of the line between them.
    private static readonly Dictionary<int, (float atStep, float atTurn)> laneSights = new Dictionary<int, (float, float)>();

    private static float FiringLaneCut(Vector2 p, float ground)
    {
        float inside = InFiringLane(p, LaneHalf, LaneTop, 0f, out float along, out int lane);
        if (inside <= 0f) return 0f;

        if (!laneSights.TryGetValue(lane, out (float atStep, float atTurn) sight))
        {
            (Vector2 step, Vector2 turn) = firingLanes[lane];
            float length = Vector2.Distance(step, turn);
            Vector2 way = (turn - step) / length, eye = step + way * 1.5f, waist = turn + way * LaneLooksTo;
            float high = Height(eye.x, eye.y, true) - SpawnDepth + 0.72f + 1.6f, low = Height(waist.x, waist.y, true) - 1.8f + 1f;
            float fall = (low - high) / (length - 1.5f + LaneLooksTo);
            laneSights[lane] = sight = (high - 1.5f * fall, high + (length - 1.5f) * fall);
        }

        return inside * Mathf.Clamp(ground - Mathf.Lerp(sight.atStep, sight.atTurn, along) + 0.2f, 0f, LaneDeepest);
    }

    // As high as anything may stand right before a rifle's step; no limit elsewhere.
    private static float UnderTheSight(Vector2 p, float half = 1.9f)
    {
        if (InFiringLane(p, half, half + 0.01f, 0.5f, out float share, out int lane) < 0.5f) return float.MaxValue;
        (Vector2 step, Vector2 turn) = firingLanes[lane];
        if (share * Vector2.Distance(step, turn) > 5f) return float.MaxValue;
        FiringLaneCut(p, 0f);
        return laneSights.TryGetValue(lane, out (float atStep, float atTurn) sight) ? Mathf.Lerp(sight.atStep, sight.atTurn, share) - 0.15f : float.MaxValue;
    }

    // Where the lane runs into the far trench: no planks, no earth behind them.
    private static bool OpenToTheLane(Vector2 p, float half)
    {
        return InFiringLane(p, half, half + 0.01f, 5f, out _, out _) > 0.5f;
    }

    // ---- What stood there ----

    // In a trench that is new or runs differently, and not in one as it was.
    private static bool InNewTrench(Vector2 p, float beside, out Vector2 out2, out float inside)
    {
        out2 = default;
        inside = 0f;

        foreach (Trench trench in trenches)
        {
            if (!trench.added && trench.former == null) continue;
            trench.Nearest(p, out float distance, out float along);
            float reach = trench.halfTop + beside;

            if (distance >= reach || trench.DepthFactor(along) <= 0f) continue;

            if (trench.former != null)
            {
                trench.former.Nearest(p, out float before, out _);
                if (before < reach) continue;
            }

            if (reach - distance > inside)
            {
                inside = reach - distance;
                Vector2 from = trench.PointAt(along);
                out2 = (p - from).sqrMagnitude > 0.01f ? (p - from).normalized : Vector2.right;
            }
        }

        return inside > 0f;
    }

    // Trees, stores and tents that would stand in the new trenches or in a rifle's way:
    // to the nearest spot beside them.
    private static void OutOfTheTrenches(Transform root)
    {
        int moved = 0, gone = 0;
        var names = new List<string>();

        bool Clear(Vector2 p, float beside)
        {
            foreach (Trench trench in trenches)
            {
                if (!trench.bounds.Contains(p)) continue;
                trench.Nearest(p, out float distance, out float along);
                if (distance < trench.halfTop + beside && trench.DepthFactor(along) > 0f) return false;
            }

            return InFiringLane(p, beside + 0.8f, beside + 0.81f, 0f, out _, out _) < 0.5f;
        }

        foreach (Transform group in root)
        {
            if (group.name == LifeGroup || group.name == "Trench Timber" || group.name == "Bridges" || group.name == "Brook"
                || group.name.Contains("Trenches") || group.name.Contains("Bunker"))
            {
                continue;
            }

            for (int i = group.childCount - 1; i >= 0; i--)
            {
                Transform piece = group.GetChild(i);
                var at = new Vector2(piece.position.x, piece.position.z);
                if (Mathf.Abs(at.y) < FrontZ + 5f || Mathf.Abs(at.y) > SpawnZ + 16f || at.x < SpawnWestX - 14f || at.x > SpawnEastX + 24f) continue;
                bool tree = piece.name.StartsWith("Env_Tree") || piece.name.StartsWith("Prop_Powerpole");
                Vector3 size = RendererBounds(piece.gameObject).size;
                float room = tree ? 0.5f : Mathf.Clamp(Mathf.Min(size.x, size.z) * 0.5f, 0.3f, 3.5f);
                bool inLane = InFiringLane(at, room + 0.4f, room + 0.41f, 0f, out _, out _) > 0.5f;
                if (!InNewTrench(at, room, out _, out _) && !inLane) continue;
                Vector2? to = null;

                for (float away = 0.5f; away < 12f && to == null; away += 0.5f)
                {
                    for (int k = 0; k < 16 && to == null; k++)
                    {
                        float turn = k * Mathf.PI / 8f;
                        Vector2 there = at + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * away;
                        if (Clear(there, room + 0.6f) && RoadDistance(there) > 3f && LaneDistance(there) > 2.5f) to = there;
                    }
                }

                if (to == null)
                {
                    gone++;
                    Object.DestroyImmediate(piece.gameObject);
                    continue;
                }

                piece.position = new Vector3(to.Value.x, piece.position.y + GroundAt(to.Value.x, to.Value.y) - GroundAt(at.x, at.y), to.Value.y);
                names.Add(piece.name);
                moved++;
            }
        }

        report.AppendLine("Spawn lines: " + moved + " pieces moved out of the new trenches and lanes, " + gone + " left out" + (moved > 0 ? ": " + string.Join(", ", names) : ""));
    }

    // ---- The barricades ----

    // Real sandbags of the side's own, back each round (MapFortification.half).
    private static void PlaceBarricades(Transform root)
    {
        Transform group = new GameObject("Barricades").transform;
        group.SetParent(root, false);
        FortificationVisuals visuals = FortificationVisuals.Load();
        float storey = FortificationManager.ShapeOf(FortificationType.Sandbags, new Vector2(-1f, 0f)).max.y - 0.02f;

        foreach ((Vector2 at, Vector2 _, float yaw, Team team) in barricades)
        {
            for (int level = 0; level < 2; level++)
            {
                var marker = new GameObject((team == Team.AlliedPowers ? "Allied " : "Central ") + "Half Sandbags");
                marker.transform.SetParent(group, false);
                marker.transform.SetPositionAndRotation(new Vector3(at.x, GroundAt(at.x, at.y) + level * storey, at.y), Quaternion.Euler(0f, yaw, 0f));
                MapFortification fortification = marker.AddComponent<MapFortification>();
                fortification.type = FortificationType.Sandbags;
                fortification.team = team;
                fortification.half = true;
                var look = level == 0 ? FortificationManager.HalfLook.Carrying : FortificationManager.HalfLook.Alone;
                GameObject preview = Object.Instantiate(visuals.sandbagHalves[(int)look].Model(true), marker.transform, false);
                preview.name = "Preview (editor only)";
                preview.tag = "EditorOnly";
                foreach (Collider c in preview.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            }
        }
    }

    // ---- The check ----

    // From each rifle's step: how much of a man standing in the far leg he sees.
    private static void CheckFiringLanes()
    {
        var line = new StringBuilder("Rifle steps, a man's head / chest seen up the far leg (of 12 spots):");

        foreach ((Vector2 step, Vector2 turn) in firingLanes)
        {
            Vector2 way = (turn - step).normalized, at = step + way * 1.5f;
            float floor = GroundAt(at.x, at.y);
            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, floor + 1.5f, at.y), Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)) floor = Mathf.Max(floor, hit.point.y);
            var eye = new Vector3(at.x, floor + 1.6f, at.y);
            int heads = 0, chests = 0;
            string before = "";

            for (int i = 0; i < 12; i++)
            {
                Vector2 there = turn + way * (1f + i);
                float ground = GroundAt(there.x, there.y);
                if (!Physics.Linecast(eye, new Vector3(there.x, ground + 1.65f, there.y), ~0, QueryTriggerInteraction.Ignore)) heads++;
                if (!Physics.Linecast(eye, new Vector3(there.x, ground + 1.2f, there.y), out RaycastHit stop, ~0, QueryTriggerInteraction.Ignore)) chests++;
                else if (before == "") before = " (" + stop.collider.name + " at " + stop.point.ToString("0.0") + ", ground " + GroundAt(stop.point.x, stop.point.z).ToString("0.0") + ")";
            }

            line.Append(" (" + at.x.ToString("0") + ", " + at.y.ToString("0") + ") step " + (floor - GroundAt(at.x, at.y)).ToString("0.0") + " m " + heads + "/" + chests + before);
        }

        report.AppendLine(line.ToString());
    }
}
