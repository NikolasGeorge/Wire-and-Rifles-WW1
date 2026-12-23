using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// What the people of the village left behind when they fled: a wardrobe that did
// not go on the cart, a table with the plates still on it, milk cans by the wall.
// Only against the blind walls of the houses that still stand, found by feeling
// the wall itself: never at a door or a window, on a street, near a spawn or in
// front of a pillbox. The same on both banks. Own dice, planned last.
public static partial class MapBuilder
{
    private struct WallSpot
    {
        public Vector2 at;      // on the wall, at the ground
        public Vector2 along, away;
        public float width;

        public Vector2 At(float u, float v) => at + along * u + away * v;
    }

    private static void PlaceVillageLife(Transform root)
    {
        Transform group = new GameObject("Village Life").transform;
        group.SetParent(root, false);
        group.gameObject.AddComponent<GroundSettle>();
        Physics.SyncTransforms();
        var keepClear = new List<Vector2>();

        foreach (ObjectiveCaptureZone zone in Object.FindObjectsByType<ObjectiveCaptureZone>())
        {
            foreach (Transform[] points in new[] { zone.alliedSpawnPoints, zone.centralSpawnPoints })
            {
                if (points == null) continue;
                foreach (Transform point in points) if (point != null) keepClear.Add(new Vector2(point.position.x, point.position.z));
            }
        }

        var houses = new List<Transform>();

        foreach (string name in new[] { "Village", "Small Village" })
        {
            Transform from = root.Find(name);
            if (from == null) continue;

            foreach (Transform piece in from)
            {
                if (piece.name.StartsWith("Bld_House_01") || piece.name.StartsWith("Bld_House_02")) houses.Add(piece);
            }
        }

        int scenes = 0, blind = 0;

        foreach (Transform house in houses)
        {
            // By its place without the bank, so that both banks get the same.
            var dice = new System.Random(Mathf.RoundToInt(house.position.x) * 31 + Mathf.RoundToInt(Mathf.Abs(house.position.z)) * 7 + 1922);
            List<WallSpot> spots = BlindWalls(house, keepClear);
            blind += spots.Count;

            int kind = dice.Next(4);

            for (int i = 0; i < 2 && spots.Count > 0; i++)
            {
                WallSpot spot = spots[dice.Next(spots.Count)];
                LeftBehind(group, spot, kind, dice);
                spots.RemoveAll(other => Vector2.Dot(other.away, spot.away) > 0.9f);     // one to a wall
                kind = (kind + 1 + dice.Next(3)) % 4;
                scenes++;
            }
        }

        report.AppendLine("Village life: " + scenes + " scenes at " + houses.Count + " houses (" + blind + " places by a blind wall)");
    }

    // Stretches of wall with nothing in them from the knee to the eyes, and nothing
    // in front of them.
    private static List<WallSpot> BlindWalls(Transform house, List<Vector2> keepClear)
    {
        const float step = 0.25f, wanted = 2.6f, from = 11f;
        var spots = new List<WallSpot>();
        var middle = new Vector2(house.position.x, house.position.z);
        float turn = house.eulerAngles.y * Mathf.Deg2Rad;
        var forward = new Vector2(Mathf.Sin(turn), Mathf.Cos(turn));

        foreach (Vector2 away in new[] { forward, -forward, new Vector2(forward.y, -forward.x), new Vector2(-forward.y, forward.x) })
        {
            // Along the wall always the same way on both banks.
            var along = new Vector2(away.y, -away.x);
            if (along.x < -0.01f || Mathf.Abs(along.x) <= 0.01f && along.y * middle.y < 0f) along = -along;
            float started = float.NaN, face = 0f;

            for (float t = -8f; t <= 8.01f; t += step)
            {
                bool solid = Feel(house, middle + along * t + away * from, -away, out float distance);
                bool goesOn = solid && !float.IsNaN(started) && Mathf.Abs(distance - face) < 0.08f;
                if (goesOn) continue;

                if (!float.IsNaN(started) && t - step - started >= wanted)
                {
                    float width = t - step - started;
                    int count = Mathf.Max(1, Mathf.FloorToInt(width / 3.4f));

                    for (int i = 0; i < count; i++)
                    {
                        float at = started + width * (i + 0.5f) / count;
                        var spot = new WallSpot { at = middle + along * at + away * (from - face), along = along, away = away, width = width / count };
                        if (IsFree(house, spot, keepClear)) spots.Add(spot);
                    }
                }

                started = solid ? t : float.NaN;
                face = distance;
            }
        }

        return spots;
    }

    private static bool Feel(Transform house, Vector2 from, Vector2 way, out float distance)
    {
        distance = 0f;
        float first = 0f, ground = GroundAt(from.x, from.y);

        foreach (float height in new[] { 0.45f, 1f, 1.4f, 1.8f })
        {
            float nearest = float.MaxValue;

            foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(from.x, ground + height, from.y), new Vector3(way.x, 0f, way.y), 10.8f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.IsChildOf(house)) nearest = Mathf.Min(nearest, hit.distance);
            }

            if (nearest == float.MaxValue) return false;
            if (first == 0f) first = nearest;
            if (Mathf.Abs(nearest - first) > 0.14f) return false;
            distance = Mathf.Max(distance, 0f) == 0f ? nearest : Mathf.Min(distance, nearest);
        }

        return true;
    }

    private static bool IsFree(Transform house, WallSpot spot, List<Vector2> keepClear)
    {
        Vector2 front = spot.At(0f, 0.7f);
        if (LaneDistance(front) < 2.6f || NearCanal(front, 3f)) return false;
        foreach (Vector2 point in keepClear) if (Vector2.Distance(point, front) < 5f) return false;
        float ground = GroundAt(front.x, front.y);
        if (Mathf.Abs(GroundAt(spot.at.x, spot.at.y) - ground) > 0.15f) return false;

        foreach (Collider solid in Physics.OverlapBox(new Vector3(front.x, ground + 1f, front.y), new Vector3(1.4f, 0.8f, 0.6f),
                     Quaternion.Euler(0f, FacingYaw(spot.away), 0f), ~0, QueryTriggerInteraction.Ignore))
        {
            if (!(solid is TerrainCollider) && !solid.transform.IsChildOf(house)) return false;
        }

        // Not in an alley: room to walk past it.
        for (float u = -1.2f; u <= 1.21f; u += 0.6f)
        {
            Vector2 start = spot.At(u, 0.3f);
            if (Physics.SphereCast(new Vector3(start.x, ground + 1f, start.y), 0.25f, new Vector3(spot.away.x, 0f, spot.away.y), out _, 3.6f, ~0, QueryTriggerInteraction.Ignore)) return false;
        }

        foreach (Collider solid in Physics.OverlapSphere(new Vector3(front.x, ground + 1f, front.y), 7f, ~0, QueryTriggerInteraction.Ignore))
        {
            for (Transform t = solid.transform; t != null; t = t.parent) if (t.name.StartsWith("Bld_Bunker")) return false;
        }

        return true;
    }

    // Its back flat against the wall, on the ground.
    private static GameObject AgainstWall(Transform group, WallSpot spot, string prefab, float u, float turned = 0f, float gap = 0.05f)
    {
        GameObject piece = Floor(group, prefab, spot.At(u, 2f), FacingYaw(spot.away) + turned);
        if (piece == null) return null;
        var wall = new Vector3(spot.at.x, 0f, spot.at.y);
        var away = new Vector3(spot.away.x, 0f, spot.away.y);
        float back = float.MaxValue;

        foreach (MeshFilter filter in piece.GetComponentsInChildren<MeshFilter>())
        {
            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                back = Mathf.Min(back, Vector3.Dot(filter.transform.TransformPoint(vertex) - wall, away));
            }
        }

        piece.transform.position -= away * (back - gap);
        Vector3 at = piece.transform.position;
        piece.transform.position = new Vector3(at.x, GroundAt(at.x, at.z) - Bottom(prefab) - 0.01f, at.z);
        return piece;
    }

    private static void LeftBehind(Transform group, WallSpot spot, int kind, System.Random dice)
    {
        float Any(float most) => ((float)dice.NextDouble() * 2f - 1f) * most;
        float out0 = FacingYaw(spot.away);

        switch (kind)
        {
            case 0: // It did not go on the cart.
                AgainstWall(group, spot, "Prop_Wardrobe_01", -0.55f, Any(4f));
                AgainstWall(group, spot, "Prop_Chair_01", 0.65f, 20f + Any(15f), 0.1f);
                AgainstWall(group, spot, "Prop_Book_Stak_01", 1.2f, Any(40f), 0.15f);
                break;
            case 1: // The meal they left.
            {
                GameObject table = AgainstWall(group, spot, "Prop_Table_01", 0f, 0f, 0.12f);
                if (table == null) break;
                var middle = new Vector2(table.transform.position.x, table.transform.position.z);
                On(group, table, "Prop_Tableware_Plate_01", middle + spot.along * 0.35f, out0 + Any(90f));
                On(group, table, "Prop_Bottle_01", middle - spot.along * 0.2f + spot.away * 0.1f, out0);
                On(group, table, "Prop_Cup_01", middle - spot.along * 0.45f, out0 + Any(90f));
                AgainstWall(group, spot, "Prop_Chair_01", 1.2f, -70f + Any(12f), 0.15f);
                break;
            }
            case 2: // Milk for the morning.
                AgainstWall(group, spot, "Prop_Milk_Container_01", -0.5f, Any(90f), 0.08f);
                AgainstWall(group, spot, "Prop_Milk_Container_01", 0f, Any(90f), 0.16f);
                AgainstWall(group, spot, "Prop_Bucket_01", 0.6f, Any(90f), 0.12f);
                AgainstWall(group, spot, "Prop_Potatoe_Slatbox_01", -1.15f, Any(8f), 0.08f);
                break;
            default: // Where the old man sat in the evening.
            {
                GameObject bench = AgainstWall(group, spot, "Prop_Bench_01", -0.1f, 0f, 0.1f);
                if (bench == null) break;
                On(group, bench, "Prop_Cup_01", new Vector2(bench.transform.position.x, bench.transform.position.z) + spot.along * 0.4f, out0 + Any(90f));
                AgainstWall(group, spot, "Prop_Barrel_Half_01", 1.25f, Any(90f), 0.08f);
                break;
            }
        }
    }
}
