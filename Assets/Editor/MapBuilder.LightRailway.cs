using System.Collections.Generic;
using System.Text;
using UnityEngine;

// The trench railway behind each front line: from a dump before the spawn trench up
// beside the road to where the shells have cut it, short of the front trench, with a
// branch to the guns. Something to walk along on the long way up. The same on both
// sides, behind the lines only; no dice, planned last. Track is only to look at,
// wagons are solid.
public static partial class MapBuilder
{
    private const float RailX = 39.6f;

    private static void PlaceLightRailway(Transform root)
    {
        LightRailwaySetup.SetUp();
        IndexPrefabs();
        Transform group = new GameObject("Light Railway").transform;
        group.SetParent(root, false);
        Physics.SyncTransforms();
        var told = new StringBuilder();
        int laid = 0;

        foreach (int side in new[] { 1, -1 })
        {
            Vector2 P(float x, float z) => new Vector2(x, z * side);
            var line = Curve(P(RailX, 225f), P(RailX, 205f), P(RailX + 0.4f, 190f), P(RailX - 0.5f, 176f), P(RailX - 2.2f, 163f));
            var branch = Curve(P(RailX, 223f), P(RailX - 0.6f, 217.5f), P(RailX - 2.4f, 212f), P(RailX - 5.8f, 207f), P(RailX - 10.5f, 203.8f));

            laid += Lay(group, line, 0, told) + Lay(group, branch, 3, told);

            // A load waiting at the dump, one at the guns, one that never got through.
            GameObject load = OnTrack(group, "Rail_Wagon_01", line, 5.6f, told);
            if (load != null)
            {
                Vector3 at = load.transform.position, on = load.transform.forward;
                On(group, load, "Prop_Crate_01_01", new Vector2(at.x + on.x * 0.45f, at.z + on.z * 0.45f), FacingYaw(new Vector2(on.x, on.z)));
                On(group, load, "Prop_Crate_03_01", new Vector2(at.x - on.x * 0.45f, at.z - on.z * 0.45f), FacingYaw(new Vector2(on.x, on.z)) + 8f);
            }

            OnTrack(group, "Rail_Tipper_01", line, 8.3f, told);
            OnTrack(group, "Rail_Wagon_01", branch, Long(branch) - 1.9f, told);
            GameObject over = OnTrack(group, "Rail_Tipper_01", line, Long(line) - 8.5f, told);

            if (over != null)
            {
                // Thrown off the track, on its side.
                Vector3 beside = over.transform.position - over.transform.right * 1.25f * side;
                beside.y = GroundAt(beside.x, beside.z) + 0.44f;
                over.transform.SetPositionAndRotation(beside, over.transform.rotation * Quaternion.Euler(0f, 24f, 97f * side));
            }
        }

        report.AppendLine("Light railway: " + laid + " lengths of track, 60 cm" + (told.Length > 0 ? "; in its way:" + told : ""));
    }

    // Points a tenth of a metre or so apart through these, rounded.
    private static List<Vector2> Curve(params Vector2[] through)
    {
        var points = new List<Vector2>();

        for (int i = 0; i + 1 < through.Length; i++)
        {
            Vector2 a = through[Mathf.Max(0, i - 1)], b = through[i], c = through[i + 1], d = through[Mathf.Min(through.Length - 1, i + 2)];

            for (int k = 0; k < 120; k++)
            {
                float t = k / 120f;
                points.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
            }
        }

        points.Add(through[through.Length - 1]);
        return points;
    }

    private static float Long(List<Vector2> line)
    {
        float along = 0f;
        for (int i = 1; i < line.Count; i++) along += (line[i] - line[i - 1]).magnitude;
        return along;
    }

    private static Vector2 Along(List<Vector2> line, float metres)
    {
        for (int i = 1; i < line.Count; i++)
        {
            float step = (line[i] - line[i - 1]).magnitude;
            if (metres <= step) return Vector2.Lerp(line[i - 1], line[i], step > 0f ? metres / step : 0f);
            metres -= step;
        }

        return line[line.Count - 1];
    }

    // How a length of it lies on the ground there.
    private static void Lie(Vector2 from, Vector2 to, out Vector3 at, out Quaternion turn)
    {
        Vector2 across = Vector2.Perpendicular((to - from).normalized) * 0.4f, middle = (from + to) * 0.5f;
        Vector3 a = new Vector3(from.x, GroundAt(from.x, from.y), from.y), b = new Vector3(to.x, GroundAt(to.x, to.y), to.y);
        Vector3 left = new Vector3(across.x, GroundAt(middle.x + across.x, middle.y + across.y) - GroundAt(middle.x - across.x, middle.y - across.y), across.y);
        left.x *= 2f;
        left.z *= 2f;
        at = (a + b) * 0.5f;
        at.y = Mathf.Max(at.y, GroundAt(middle.x, middle.y)) - 0.012f;
        Vector3 up = Vector3.Cross(b - a, left);
        turn = Quaternion.LookRotation(b - a, up.y < 0f ? -up : up);
    }

    private static int Lay(Transform group, List<Vector2> line, int skip, StringBuilder told)
    {
        const float step = LightRailwaySetup.TrackLength;
        int count = Mathf.FloorToInt(Long(line) / step), laid = 0;

        for (int i = skip; i < count; i++)
        {
            Vector2 from = Along(line, i * step), to = Along(line, (i + 1) * step), middle = (from + to) * 0.5f;
            Lie(from, to, out Vector3 at, out Quaternion turn);

            if (InItsWay(at, turn, 0.45f, told) || NearTrench(middle, 1.2f))
            {
                continue;
            }

            // Not by Put, which gives everything a solid part.
            GameObject prefab = LoadPrefab(i == count - 1 && skip == 0 ? "Rail_End_01" : "Rail_Track_01");
            if (prefab == null) return laid;
            var piece = (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(prefab, group);
            piece.transform.SetPositionAndRotation(at, turn);
            laid++;
        }

        return laid;
    }

    private static GameObject OnTrack(Transform group, string prefab, List<Vector2> line, float metres, StringBuilder told)
    {
        Lie(Along(line, metres - 0.5f), Along(line, metres + 0.5f), out Vector3 at, out Quaternion turn);
        if (InItsWay(at, turn, 0.9f, told)) return null;
        GameObject wagon = Put(group, prefab, at, 0f);
        if (wagon != null) wagon.transform.rotation = turn;
        Physics.SyncTransforms();
        return wagon;
    }

    private static bool InItsWay(Vector3 at, Quaternion turn, float half, StringBuilder told)
    {
        foreach (Collider other in Physics.OverlapBox(at + Vector3.up * 0.75f, new Vector3(half, 0.5f, 0.6f), turn, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (other is TerrainCollider || other.transform.parent != null && other.transform.parent.name == "Light Railway") continue;
            told.Append(' ').Append(other.name).Append(" (").Append(at.x.ToString("0")).Append(", ").Append(at.z.ToString("0")).Append(')');
            return true;
        }

        return false;
    }
}
