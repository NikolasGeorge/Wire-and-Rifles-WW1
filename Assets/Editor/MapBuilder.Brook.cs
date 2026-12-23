using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// Why there is a canal: a brook runs across the country from west to east, north
// of the track to the small village, goes under its street in a stone culvert,
// comes out at the head of the canal (which is that brook, walled in and dug out
// for barges when the village grew) and runs on from the far end round the ruined
// farm, under the road and out of the map. About a metre deep with easy banks: it
// can be walked through anywhere, and a man lying in it is hard to see.
//
// Its middle is a line z = BrookZ(x), so how far a spot is from it costs nothing.
// Planned after everything else and without a die, so nothing else moves.
public static partial class MapBuilder
{
    private const float BrookDepth = 0.95f;
    private const float BrookFloor = 1f;        // half its bed
    private const float BrookTop = 3.1f;        // half from bank to bank
    private const float BrookWestEnd = -27f;    // into the culvert under the small village
    private const float BrookHead = 14.6f;      // and out of it, at the head of the canal
    private const float BrookFromX = -590f, BrookToX = 680f;
    private const float StoneBridgeLong = 20f, StoneBridgeWide = 4.66f;

    private static readonly Vector2[] BrookWest =
    {
        new Vector2(-600f, 10f), new Vector2(-460f, 15f), new Vector2(-360f, 8f), new Vector2(-270f, 17f), new Vector2(-195f, 9f), new Vector2(-135f, 16f),
        new Vector2(-95f, 11f), new Vector2(-78f, 14f), new Vector2(-62f, 9.5f), new Vector2(-50f, 12f), new Vector2(-40f, 9.5f), new Vector2(-32f, 5.5f),
        new Vector2(-26f, 3.6f), new Vector2(-20f, 3f)
    };

    private static readonly Vector2[] BrookEast =
    {
        new Vector2(10f, 0f), new Vector2(76f, 0f), new Vector2(81f, -0.6f), new Vector2(85f, -3f), new Vector2(89f, -7.2f), new Vector2(93f, -12.2f),
        new Vector2(97f, -16f), new Vector2(102f, -18.2f), new Vector2(109f, -17.6f), new Vector2(117f, -15.8f), new Vector2(125f, -13f), new Vector2(134f, -9.5f),
        new Vector2(143f, -8f), new Vector2(155f, -12f), new Vector2(170f, -9f), new Vector2(190f, -13f), new Vector2(225f, -8f), new Vector2(265f, -17f),
        new Vector2(310f, -9f), new Vector2(360f, -16f), new Vector2(430f, -18f), new Vector2(520f, -11f), new Vector2(600f, -19f), new Vector2(700f, -12f)
    };

    private static readonly float[] FootbridgeAbout = { -43f, 136f };     // planks over it, one each side of the village
    private static readonly float[] FootbridgeX = { -43f, 136f };

    private static float[] brookBed;    // its bed, metre by metre from BrookFromX; null while it is worked out

    private static void PlanBrook()
    {
        brookBed = null;
        int count = Mathf.CeilToInt(BrookToX - BrookFromX) + 1;
        var surface = new float[count];
        for (int i = 0; i < count; i++) surface[i] = Height(BrookFromX + i, BrookZ(BrookFromX + i), true);
        var bed = new float[count];

        for (int i = 0; i < count; i++)
        {
            // The canal's own bed is lower: there it runs in it.
            float sum = 0f, weight = 0f;

            for (int k = -9; k <= 9; k++)
            {
                float x = BrookFromX + i + k;
                if (i + k < 0 || i + k >= count || x > CanalWestX - 0.5f && x < CanalEastX + 0.5f) continue;
                sum += surface[i + k] * (10 - Mathf.Abs(k));
                weight += 10 - Mathf.Abs(k);
            }

            bed[i] = (weight > 0f ? sum / weight : GroundY) - BrookDepth;
        }

        brookBed = bed;

        // The footbridges where both banks are level, near where they should be.
        for (int i = 0; i < FootbridgeX.Length; i++)
        {
            float best = float.MaxValue, near = FootbridgeAbout[i];

            for (float x = near - 9f; x <= near + 9f; x += 0.5f)
            {
                var across = new Vector2(-(BrookZ(x + 0.5f) - BrookZ(x - 0.5f)), 1f).normalized * 3.4f;
                float z = BrookZ(x), one = Height(x + across.x, z + across.y), other = Height(x - across.x, z - across.y);
                float worse = Mathf.Abs(one - other) + Mathf.Max(0f, 0.8f - (Mathf.Min(one, other) - BrookBedAt(x))) * 2f;

                if (worse < best)
                {
                    best = worse;
                    FootbridgeX[i] = x;
                }
            }
        }
    }

    private static float BrookZ(float x) => Along(x < 0f ? BrookWest : BrookEast, x);

    // A smooth line through the points, x going up.
    private static float Along(Vector2[] points, float x)
    {
        int i = 0;
        while (i + 2 < points.Length && points[i + 1].x < x) i++;
        Vector2 a = points[i], b = points[i + 1];
        float Slope(int at)
        {
            Vector2 before = points[Mathf.Max(0, at - 1)], after = points[Mathf.Min(points.Length - 1, at + 1)];
            return (after.y - before.y) / (after.x - before.x);
        }

        float wide = b.x - a.x, t = Mathf.Clamp01((x - a.x) / wide), t2 = t * t, t3 = t2 * t;
        return (2f * t3 - 3f * t2 + 1f) * a.y + (t3 - 2f * t2 + t) * wide * Slope(i) + (3f * t2 - 2f * t3) * b.y + (t3 - t2) * wide * Slope(i + 1);
    }

    private static float BrookBedAt(float x)
    {
        float at = Mathf.Clamp(x - BrookFromX, 0f, brookBed.Length - 1.001f);
        return Mathf.Lerp(brookBed[(int)at], brookBed[(int)at + 1], at - (int)at);
    }

    private static float BrookDistance(float x, float z)
    {
        float middle = BrookZ(x), slope = (BrookZ(x + 0.5f) - BrookZ(x - 0.5f));
        return Mathf.Abs(z - middle) / Mathf.Sqrt(1f + slope * slope);
    }

    // 1 where it is open to the sky, 0 where there is none.
    private static float BrookOpen(float x)
    {
        return x < 0f ? Smooth(BrookWestEnd + 0.8f, BrookWestEnd - 0.8f, x) : Smooth(BrookHead - 0.8f, BrookHead + 0.8f, x);
    }

    private static float Brook(float x, float z, float h)
    {
        if (brookBed == null || Mathf.Abs(z) > 26f)
        {
            return h;
        }

        float open = BrookOpen(x);
        float distance = open > 0f ? BrookDistance(x, z) : float.MaxValue;

        if (distance > BrookTop + 1.4f)
        {
            return h;
        }

        // Its banks wander, wider here and narrower there.
        float ragged = 0.5f * Fbm(x + 8300f, z * 0.4f + 8100f, 0.09f, 2);
        float bank = 0.88f * (1f - Smooth(BrookFloor + ragged * 0.6f, BrookTop + ragged, distance)) + 0.12f * (1f - Smooth(BrookTop - 0.6f, BrookTop + 1.4f, distance));
        return Mathf.Min(h, Mathf.Lerp(h, BrookBedAt(x) + 0.05f * Fbm(x + 8500f, z + 8500f, 0.35f, 2), bank * open));
    }

    // The water, the culverts and the road's bridge, and stones along it.
    private static void PlaceBrook(Transform root)
    {
        Transform group = new GameObject("Brook").transform;
        group.SetParent(root, false);
        Transform bridges = root.Find("Bridges");

        // West of the village, and from the head of the canal and its far end on.
        Water(group, "Brook Water West", BrookFromX, BrookWestEnd);
        // Both run down the canal's slipways into it.
        Water(group, "Brook Water Head", BrookHead, CanalWestX + CanalRamp + 0.6f);
        Water(group, "Brook Water East", CanalEastX - CanalRamp - 0.6f, BrookToX);

        float roadAt = 117f;
        for (int i = 0; i < 8; i++) roadAt = RoadX(BrookZ(roadAt));
        StoneArch(bridges, BrookWestEnd, 7.5f, 2.4f, 0.14f);
        StoneArch(bridges, BrookHead, 7.5f, 2.2f, 0.1f);
        StoneArch(bridges, roadAt, 9f, 5.6f, 0.12f);

        foreach (float x in FootbridgeX) Footbridge(group, x);
        int trees = TreesOutOfTheWater(root);
        var dice = new System.Random(1921);
        int stones = 0;

        for (float x = -230f; x < 330f; x += 2.5f + 5f * (float)dice.NextDouble())
        {
            if (BrookOpen(x) < 1f || x > CanalWestX - 2f && x < CanalEastX + 1f || Mathf.Abs(x - roadAt) < 5f || Mathf.Abs(x - FootbridgeX[0]) < 2.5f || Mathf.Abs(x - FootbridgeX[1]) < 2.5f) continue;
            float side = dice.Next(2) == 0 ? 1f : -1f;
            var at = new Vector2(x, BrookZ(x) + side * (0.9f + 1.5f * (float)dice.NextDouble()));

            if (Instantiate("Env_Small_Rocks_0" + (1 + dice.Next(3)), group, at, 360f * (float)dice.NextDouble(), 0.7f + 0.8f * (float)dice.NextDouble(), 0.04f, 0.9f, 0f) != null)
            {
                stones++;
            }
        }

        report.AppendLine("Brook: from the west into a culvert at x " + BrookWestEnd + ", out at the head of the canal, on from its far end, under the road at ("
            + roadAt.ToString("0.0") + ", " + BrookZ(roadAt).ToString("0.0") + "); " + BrookDepth + " m deep, " + stones + " stones, " + trees + " trees moved to its banks");
    }

    // The canal bridges' own arch, made small. over: its deck above the ground
    // either side of the brook.
    private static void StoneArch(Transform group, float x, float length, float wide, float over)
    {
        var at = new Vector2(x, BrookZ(x));
        var way = new Vector2(1f, BrookZ(x + 0.5f) - BrookZ(x - 0.5f)).normalized;
        var across = new Vector2(-way.y, way.x);
        float half = length * 0.5f;
        Vector2 one = at + across * half, other = at - across * half;
        float deck = (GroundAt(one.x, one.y) + GroundAt(other.x, other.y)) * 0.5f + over, foot = BrookBedAt(x) - 0.12f;
        GameObject arch = Instantiate("Bld_Bridge_02", group, at, FacingYaw(way), 1f, GroundAt(at.x, at.y) - foot, 0f, 0f);

        if (arch != null)
        {
            arch.transform.localScale = new Vector3(length / StoneBridgeLong, (deck - foot) / StoneBridgeDeck, wide / StoneBridgeWide);
            report.AppendLine("  stone arch at (" + at.x.ToString("0.0") + ", " + at.y.ToString("0.0") + "): deck " + (deck - foot).ToString("0.00")
                + " m over the bed, size " + RendererBounds(arch).size.ToString("0.0"));
        }
    }

    // The woods were planned without it: what would stand in the water, or in the
    // way at a footbridge, stands on the bank instead.
    private static int TreesOutOfTheWater(Transform root)
    {
        int moved = 0;

        foreach (Transform group in root)
        {
            foreach (Transform piece in group)
            {
                if (!piece.name.StartsWith("Env_Tree") && !piece.name.StartsWith("Prop_Powerpole")) continue;
                float x = piece.position.x, z = piece.position.z;
                if (Mathf.Abs(z) > 26f || x < BrookFromX || x > BrookToX || BrookOpen(x) < 1f || x > CanalWestX - 0.5f && x < CanalEastX + 2f) continue;
                bool atBridge = Mathf.Abs(x - FootbridgeX[0]) < 2.4f || Mathf.Abs(x - FootbridgeX[1]) < 2.4f;
                float keep = atBridge ? 6f : BrookTop + 0.5f;
                if (BrookDistance(x, z) >= (atBridge ? 5f : BrookTop - 0.4f)) continue;
                var way = new Vector2(1f, BrookZ(x + 0.5f) - BrookZ(x - 0.5f)).normalized;
                float side = z >= BrookZ(x) ? 1f : -1f;
                var at = new Vector2(x, BrookZ(x)) + new Vector2(-way.y, way.x) * (side * keep);
                piece.position = new Vector3(at.x, piece.position.y + GroundAt(at.x, at.y) - GroundAt(x, z), at.y);
                moved++;
            }
        }

        return moved;
    }

    // The pack's bridge for crossing a trench, from bank to bank.
    private static void Footbridge(Transform group, float x)
    {
        const float span = 7.4f;
        var at = new Vector2(x, BrookZ(x));
        var way = new Vector2(1f, BrookZ(x + 0.5f) - BrookZ(x - 0.5f)).normalized;
        var across = new Vector2(-way.y, way.x);
        GameObject bridge = Instantiate("Prop_Trench_Bridge_01", group, at, 0f, 1f, 0f, 0f, 0f);
        if (bridge == null) return;
        Vector3 size = RendererBounds(bridge).size;
        bool lengthways = size.x > size.z;
        float longer = Mathf.Max(1f, span / Mathf.Max(size.x, size.z));
        bridge.transform.localScale = lengthways ? new Vector3(longer, 1f, 1f) : new Vector3(1f, 1f, longer);
        bridge.transform.rotation = Quaternion.Euler(0f, FacingYaw(across) - (lengthways ? 90f : 0f), 0f);
        Vector2 one = at + across * (span * 0.45f), other = at - across * (span * 0.45f);
        float first = GroundAt(one.x, one.y), second = GroundAt(other.x, other.y);
        bridge.transform.rotation = Quaternion.AngleAxis(Mathf.Atan2(first - second, span * 0.9f) * Mathf.Rad2Deg, new Vector3(-way.x, 0f, -way.y)) * bridge.transform.rotation;
        bridge.transform.position += Vector3.up * ((first + second) * 0.5f - 0.04f - bridge.transform.position.y);
        report.AppendLine("  footbridge at (" + at.x.ToString("0") + ", " + at.y.ToString("0.0") + "), model " + size.ToString("0.00") + ", ends at " + (first - GroundY).ToString("0.00")
            + " and " + (second - GroundY).ToString("0.00"));
    }

    private static bool OnSlipway(float x)
    {
        return x > CanalWestX && x < CanalWestX + CanalRamp + 0.7f || x > CanalEastX - CanalRamp - 0.7f && x < CanalEastX + 1f;
    }

    // Its water: level over the bed, and down the slipways of the canal a hand deep
    // over the stones.
    private static float BrookWaterAt(float x)
    {
        float level = BrookBedAt(x) + 0.13f;
        return OnSlipway(x) ? Mathf.Min(level, Mathf.Max(CanalWaterY - 0.02f, GroundAt(x, BrookZ(x)) + 0.09f)) : level;
    }

    // A little way off the brook nobody digs deeper than its water stands: a hole
    // beside it fills up, and one further off cannot show where the water ends.
    private static float DownToTheWater(float x, float z)
    {
        const float from = 3.6f, to = 13f;
        if (x < BrookFromX || x > BrookToX || BrookOpen(x) < 0.3f || OnSlipway(x) || x > CanalWestX && x < CanalEastX) return float.MaxValue;
        float distance = BrookDistance(x, z);
        return distance < from || distance > to ? float.MaxValue : Mathf.Max(0f, GroundAt(x, z) - BrookWaterAt(x) - 0.06f);
    }

    // Nobody digs there: the water would hang over the hole.
    private static bool UnderWater(float x, float z)
    {
        float ground = GroundAt(x, z);

        if (x > CanalWestX && x < CanalEastX && Mathf.Abs(z - CanalZ) < CanalWaterHalf && ground < CanalWaterY + 0.05f)
        {
            return true;
        }

        return x > BrookFromX && x < BrookToX && BrookOpen(x) > 0.3f && (x < CanalWestX + CanalRamp + 1f || x > CanalEastX - CanalRamp - 1f)
            && BrookDistance(x, z) < 2.6f && ground < BrookWaterAt(x) + 0.05f;
    }

    // A strip of water, much wider than it is wet: the banks cut off its edges, and
    // who digs into them finds water, not the end of it.
    private static void Water(Transform group, string name, float from, float to)
    {
        const float stream = 1.3f, widest = 5.6f;
        var corners = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();

        for (float x = from; ; x = Mathf.Min(to, x + (OnSlipway(x) || OnSlipway(x + 1.5f) ? 0.4f : 1.5f)))
        {
            float z = BrookZ(x), y = BrookWaterAt(x);
            var way = new Vector2(1f, BrookZ(x + 0.5f) - BrookZ(x - 0.5f)).normalized;
            Vector2 At(float side) => new Vector2(x - way.y * side, z + way.x * side);

            // As far as the ground is over it. On the slipway it is flat: there the
            // edge goes into the stones.
            float Edge(int side, out float height)
            {
                height = y;
                float edge = 2.1f;

                if (OnSlipway(x))
                {
                    Vector2 foot = At(side * edge);
                    height = Mathf.Min(y, GroundAt(foot.x, foot.y) - 0.12f);
                    return edge;
                }

                while (edge < widest)
                {
                    Vector2 next = At(side * (edge + 0.4f));
                    if (GroundAt(next.x, next.y) < y + 0.1f) break;
                    edge += 0.4f;
                }

                return edge;
            }

            float left = Edge(1, out float leftY), right = Edge(-1, out float rightY);

            foreach ((float side, float height) in new[] { (left, leftY), (stream, y), (-stream, y), (-right, rightY) })
            {
                Vector2 at = At(side);
                corners.Add(new Vector3(at.x, height, at.y));
                uv.Add(new Vector2(x / 10f, side / 10f));
            }

            int a = corners.Count - 8;

            for (int i = 0; i < 3 && a >= 0; i++)
            {
                triangles.AddRange(new[] { a + i, a + i + 4, a + i + 1, a + i + 1, a + i + 4, a + i + 5 });
            }

            if (x >= to) break;
        }

        string path = LayerFolder + "/" + name + ".asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool made = mesh == null;
        if (made) mesh = new Mesh { name = name }; else mesh.Clear();
        mesh.SetVertices(corners);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        if (made) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
        var strip = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        strip.transform.SetParent(group, false);
        strip.GetComponent<MeshFilter>().sharedMesh = mesh;
        strip.GetComponent<MeshRenderer>().sharedMaterial = CanalWaterMaterial();
        strip.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}
