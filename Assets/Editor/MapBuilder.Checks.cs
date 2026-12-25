using System.Collections.Generic;
using UnityEngine;

// What stands in the air: every piece of the map is measured against the ground
// under its own foot, corner by corner. The ground rolls, and a long piece set down
// by its middle hangs over a dip at one end.
public static partial class MapBuilder
{
    private const float HangsFrom = 0.3f;       // metres of air under its foot that show

    // Wire is stood on the ground under its middle: near where it was planned, but
    // not across the edge of a trench or a shell hole.
    private static Vector2 OnFirmGround(Vector2 planned, float yaw, FortificationType type, out float least)
    {
        float half = type == FortificationType.HighWire ? 1.9f : 1.5f, deep = type == FortificationType.HighWire ? 0.7f : 0.45f;
        Vector3 way = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        var along = new Vector2(way.x, way.z);
        var across = new Vector2(-way.z, way.x);

        float Air(Vector2 at)
        {
            float middle = GroundAt(at.x, at.y), most = 0f;

            for (float t = -1f; t <= 1f; t += 0.25f)
            {
                for (int side = -1; side <= 1; side++)
                {
                    Vector2 p = at + along * (t * half) + across * (side * deep);
                    if (Height(p.x, p.y, true) - Height(p.x, p.y) > 0.25f) return 9f;     // in a trench: that stays clear
                    most = Mathf.Max(most, middle - GroundAt(p.x, p.y));
                }
            }

            return most;
        }

        Vector2 best = planned;
        least = Air(planned);

        for (float away = 0.7f; away <= 3.5f && least > 0.25f; away += 0.7f)
        {
            for (int turn = 0; turn < 8; turn++)
            {
                float angle = turn * Mathf.PI * 0.25f;
                Vector2 at = planned + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * away;
                float air = LaneDistance(at) < 3f ? float.MaxValue : Air(at);

                if (air < least - 0.02f)
                {
                    least = air;
                    best = at;
                }
            }
        }

        return best;
    }

    // Heaps of earth, logs and fences sink in till no corner hangs.
    private static void SettleHanging(Transform root)
    {
        int settled = 0;

        foreach (Transform group in root)
        {
            if (group.name == "Bridges" || group.name == "Trench Life" || group.name == "Trench Timber") continue;

            foreach (Transform piece in group)
            {
                bool heap = piece.name.StartsWith("Env_Mound");
                if (!heap && !piece.name.StartsWith("Env_Tree_Log") && !piece.name.StartsWith("Prop_Fence") && !piece.name.StartsWith("Prop_Iron_Sheet")
                    && !piece.name.StartsWith("Prop_LogPile") && !(piece.name.StartsWith("Veh_") && group.name != "Canal")) continue;
                float gap = Hangs(piece, out _);
                if (gap < 0.2f) continue;
                piece.position += Vector3.down * Mathf.Min(gap - 0.08f, heap ? 1f : 0.35f);
                settled++;
            }
        }

        report.AppendLine("Settled: " + settled + " heaps, logs and fences sunk in where the ground falls away under them");
    }

    // In the game: whatever stands on the ground goes down with it when it is dug or
    // blown away (GroundSettle). Bridges stand, structures look after themselves.
    private static void FollowTheGround(Transform root)
    {
        int groups = 0;

        foreach (Transform group in root)
        {
            if (group.name == "Bridges" || group.name == "Trench Timber" || group.name == "Trench Walls" || group.name == "Wire" || group.name == "Barricades"
                || group.name.Contains("Bounds") || group.name.Contains("Spawns") || group.childCount == 0 || group.GetComponent<Renderer>() != null
                || group.GetComponent<LODGroup>() != null) continue;
            if (group.GetComponent<GroundSettle>() == null) group.gameObject.AddComponent<GroundSettle>();
            groups++;
        }

        // And what was put in none of them.
        if (root.GetComponent<GroundSettle>() == null) root.gameObject.AddComponent<GroundSettle>();
        report.AppendLine("Follow the ground: the pieces of " + groups + " groups");
    }

    private static void CheckHanging(Transform root)
    {
        var hanging = new List<(float gap, string what)>();
        var kinds = new Dictionary<string, int>();
        Rect area = Rect.MinMaxRect(PlayArea.xMin - 20f, PlayArea.yMin - 20f, PlayArea.xMax + 20f, PlayArea.yMax + 20f);

        foreach (Transform group in root)
        {
            if (group.name == "Bridges" || group.name == "Trench Life" || group.name == "Village Life" || group.name == "Light Railway" || group.name == "Trench Signs" || group.name == "Shell Hole Water" || group.name == "Rats" || group.name == "Barricades" || group.name == "Covered Ways" || group.name == "Elite Kits" || group.name.Contains("Bounds")) continue;

            foreach (Transform piece in group)
            {
                if (piece.name.Contains(" Water") || piece.name.StartsWith("Prop_Trench_Bridge") || group.name == "Canal" && piece.name.StartsWith("Veh_")) continue;     // on the bridges
                if (!piece.gameObject.activeInHierarchy || !area.Contains(new Vector2(piece.position.x, piece.position.z))) continue;
                float gap = Hangs(piece, out Vector3 at);
                if (gap < HangsFrom) continue;
                hanging.Add((gap, group.name + "/" + piece.name + " at (" + at.x.ToString("0") + ", " + at.z.ToString("0") + ") " + gap.ToString("0.0") + " m"));
                kinds.TryGetValue(piece.name, out int count);
                kinds[piece.name] = count + 1;
            }
        }

        hanging.Sort((a, b) => b.gap.CompareTo(a.gap));
        report.AppendLine("Hanging: " + hanging.Count + " pieces with more than " + HangsFrom + " m of air under a corner");
        var most = new List<string>(kinds.Keys);
        most.Sort((a, b) => kinds[b].CompareTo(kinds[a]));
        report.AppendLine("  by kind: " + string.Join(", ", most.ConvertAll(name => name + " " + kinds[name]).GetRange(0, Mathf.Min(14, most.Count))));
        report.AppendLine("  worst: " + string.Join("; ", hanging.ConvertAll(h => h.what).GetRange(0, Mathf.Min(24, hanging.Count))));
    }

    // The most air under any part of its foot (what is within a hand of its own
    // lowest point, as it was modelled), metres.
    private static float Hangs(Transform piece, out Vector3 at)
    {
        at = piece.position;
        var corners = new List<(Vector3 world, float up)>();
        float lowest = float.MaxValue;
        var levels = new HashSet<Renderer>();
        var first = new HashSet<Renderer>();

        foreach (LODGroup group in piece.GetComponentsInChildren<LODGroup>())
        {
            LOD[] lods = group.GetLODs();

            for (int i = 0; i < lods.Length; i++)
            {
                foreach (Renderer r in lods[i].renderers)
                {
                    levels.Add(r);
                    if (i == 0) first.Add(r);
                }
            }
        }

        foreach (MeshFilter filter in piece.GetComponentsInChildren<MeshFilter>())
        {
            var renderer = filter.GetComponent<Renderer>();
            if (filter.sharedMesh == null || renderer == null || levels.Contains(renderer) && !first.Contains(renderer)) continue;

            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 world = filter.transform.TransformPoint(vertex);
                float up = Vector3.Dot(world - piece.position, piece.up);
                lowest = Mathf.Min(lowest, up);
                corners.Add((world, up));
            }
        }

        float most = 0f;

        foreach ((Vector3 world, float up) in corners)
        {
            if (up > lowest + 0.12f) continue;
            float gap = world.y - GroundAt(world.x, world.z);

            if (gap > most)
            {
                most = gap;
                at = world;
            }
        }

        return most;
    }
}
