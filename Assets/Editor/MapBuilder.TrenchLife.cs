using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

// The spawn trenches as somewhere men lived: duckboards down the floor,
// ladders up the back wall, small hand-set scenes against the back wall (a
// brew on a crate, a chess game left mid-move, letters by a lantern, a card
// game, washing kit) and the four dugouts in front of each spawn trench
// furnished (an officers' dugout, bunks, a mess with a card game, stores)
// with lanterns that glow. Spawn trenches only: the front line stays bare
// dirt to be dug. It never gets in the way of play: dugout furniture keeps
// off the firing windows and the door lane, trench scenes keep to the back
// wall, and nothing medical (it would read as a pickup). The one exception is
// fire steps along the front wall.
//
// Everything goes in "Map (generated)/Trench Life", which has GroundSettle on
// it so the pieces follow the ground down when someone digs or blows a hole
// under them. The front edge of the floor, where the trench walls stand, and
// the middle, where players spawn, are kept clear; the scenes sit within
// 1.4 m of the back wall.
public static partial class MapBuilder
{
    private const string LifeGroup = "Trench Life";
    private static readonly Dictionary<int, Trench> spawnTrenchBySide = new Dictionary<int, Trench>();
    private static readonly List<(Vector2 door, int side)> spawnBunkers = new List<(Vector2, int)>();
    private static readonly Dictionary<string, float> prefabBottoms = new Dictionary<string, float>();
    private static readonly List<Vector2> bunkerSpots = new List<Vector2>();   // every bunker's middle, painted bare earth

    // Along the back wall of each spawn trench, west to east, on its straights and
    // in its traverses; the steps on the front wall are where a communication trench
    // is defended from (MapBuilder.SpawnLine). The middle (x 27-63, where the spawn
    // points are) gets small scenes only. Nothing
    // medical (dressings, red crosses): it would read as a pickup.
    private static readonly (float x, string scene)[] TrenchScenes =
    {
        (-0.4f, "shelter"), (6f, "brew"), (12f, "ladder"), (22f, "table"), (28.4f, "letters"), (31.2f, "cards"),
        (40.5f, "chess"), (49.5f, "ladder"), (59.2f, "kit"), (61.8f, "brew"), (70f, "table"), (78f, "ladder"),
        (84f, "letters"), (90f, "stores"), (98f, "wash"), (16f, "crates"), (102f, "crates"),
        (6.9f, "step"), (13.3f, "step"), (23.7f, "step"), (66.4f, "step"), (72.8f, "step"), (83.2f, "step"), (-5.3f, "step"), (95.3f, "step"),
        (-22.1f, "step"), (-15.7f, "step"), (105.7f, "step"), (112.1f, "step")
    };

    private struct Frame
    {
        public Vector2 origin;
        public Vector2 along;
        public Vector2 rear;
        public float wall;      // the face of its back wall from the middle

        // The scenes were set for a wall at 1.4.
        public Vector2 At(float a, float b) => origin + along * a + rear * (b + wall - 1.4f);
        public float Yaw(float local) => FacingYaw(along) + local;
    }

    // Its own sequence: drawing from the map's would shift everything
    // placed after it (wire), and with it the hand edits kept on those.
    private static System.Random lifeRng = new System.Random(1917);

    private static float LifeRand(float min, float max) => min + (float)lifeRng.NextDouble() * (max - min);

    private static void ClearTrenchLife()
    {
        lifeRng = new System.Random(1917);
        spawnTrenchBySide.Clear();
        spawnBunkers.Clear();
        prefabBottoms.Clear();
        bunkerSpots.Clear();
    }

    private static void PlaceTrenchLife(Transform root)
    {
        Transform group = new GameObject(LifeGroup).transform;
        group.SetParent(root, false);
        int before = 0;
        int lights = 0;

        foreach (KeyValuePair<int, Trench> pair in spawnTrenchBySide)
        {
            Boards(group, pair.Value);

            foreach ((float x, string scene) in TrenchScenes)
            {
                TrenchScene(group, TrenchFrame(pair.Value, x, pair.Key), pair.Key, scene);
            }
        }

        int trenchPieces = group.childCount - before;

        var perSide = new Dictionary<int, int>();

        foreach ((Vector2 door, int side) in spawnBunkers)
        {
            perSide.TryGetValue(side, out int index);
            perSide[side] = index + 1;
            lights += Dugout(group, door, side, index % 4);
        }

        // Duckboards up the communication trenches; last, so that nothing before
        // them comes out differently.
        int boards = group.childCount;

        foreach (Trench trench in trenches)
        {
            if (trench.lined && trench.depthEnd >= 0f)
            {
                Boards(group, trench);
            }
        }

        boards = group.childCount - boards;
        group.gameObject.AddComponent<GroundSettle>();
        report.AppendLine("Trench life: " + trenchPieces + " pieces in the spawn trenches, " +
            (group.childCount - trenchPieces - boards) + " in " + spawnBunkers.Count + " dugouts, " + lights + " lanterns lit, " + boards + " duckboards in the communication trenches");
    }

    // ---- The trench floor ----

    // The dice of the scenes go on as if it still ran as it did.
    private static void Boards(Transform group, Trench trench)
    {
        if (trench.former == null)
        {
            Duckboards(group, trench);
            return;
        }

        Duckboards(null, trench.former);
        System.Random dice = lifeRng;
        lifeRng = new System.Random(1922 + Mathf.RoundToInt(trench.points[0].x + trench.points[0].y));
        Duckboards(group, trench);
        lifeRng = dice;
    }

    // Duckboards end to end down the middle of every straight, stopping
    // short of the corners and the shallow ends; now and then one is missing.
    private static void Duckboards(Transform group, Trench trench)
    {
        for (int i = 0; i + 1 < trench.points.Count; i++)
        {
            Vector2 a = trench.points[i];
            Vector2 b = trench.points[i + 1];
            float length = Vector2.Distance(a, b);
            Vector2 along = (b - a) / length;
            Vector2 side = new Vector2(-along.y, along.x);
            float start = i == 0 ? 6f : 1.7f;
            float end = length - (i + 2 == trench.points.Count ? 6f : 1.7f);

            for (float s = start + 1.5f; s + 1.5f <= end; s += 3.05f)
            {
                if (LifeRand(0f, 1f) < 0.06f)
                {
                    continue;
                }

                Vector2 p = a + along * s + side * LifeRand(-0.06f, 0.06f);
                Vector3 normal = Vector3.Slerp(Vector3.up, GroundNormal(p.x, p.y), 0.7f);
                Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, FacingYaw(along) + LifeRand(-2f, 2f), 0f);
                if (group == null) continue;
                GameObject board = Put(group, "Prop_Trench_Planks_02", new Vector3(p.x, GroundAt(p.x, p.y) - 0.03f, p.y), 0f);

                if (board != null)
                {
                    board.transform.rotation = rotation;
                    board.transform.localScale = Vector3.Scale(board.transform.localScale, new Vector3(2f, 1f, 1f)); // as wide as those a player lays
                }
            }
        }
    }

    // The centreline point at this x (the spawn trench runs west to east),
    // the way along it and the way to its back wall.
    private static Frame TrenchFrame(Trench trench, float x, int side)
    {
        int i = 0;

        while (i + 2 < trench.points.Count && trench.points[i + 1].x < x)
        {
            i++;
        }

        Vector2 a = trench.points[i];
        Vector2 b = trench.points[i + 1];
        Vector2 along = (b - a).normalized;
        Vector2 rear = new Vector2(-along.y, along.x);

        if (rear.y * side < 0f)
        {
            rear = -rear;
        }

        return new Frame { origin = Vector2.Lerp(a, b, Mathf.InverseLerp(a.x, b.x, x)), along = along, rear = rear, wall = trench.linedFloor - TimberHalfThick };
    }

    // One scene against the back wall: a = metres along the trench, b =
    // metres from the centreline towards the back wall (the floor is flat to
    // 1.4 m).
    private static void TrenchScene(Transform g, Frame f, int side, string scene)
    {
        string helmet = side > 0 ? "Chr_Attach_Eng_Helmet_01" : "Chr_Attach_Ger_Helmet_01";

        switch (scene)
        {
            case "shelter":
            {
                // A sheet of curved iron against the back wall, a sandbag to
                // sit on under it and a helmet left on it.
                Floor(g, "Prop_Iron_Sheet_03", f.At(0f, 1.05f), f.Yaw(0f));
                GameObject seat = Floor(g, "Prop_Sandbag_Singles_01", f.At(0.4f, 1.0f), f.Yaw(80f));
                On(g, seat, helmet, f.At(0.4f, 1.0f), f.Yaw(150f));
                Floor(g, "Prop_Lantern_01", f.At(-0.7f, 1.15f), f.Yaw(30f));
                break;
            }
            case "brew":
            {
                GameObject crate = Floor(g, "Prop_Crate_02_01", f.At(0f, 1.05f), f.Yaw(LifeRand(-6f, 6f)));
                On(g, crate, "Prop_TeaPot_01", f.At(-0.13f, 1.05f), f.Yaw(LifeRand(0f, 360f)));
                On(g, crate, "Prop_Cup_01", f.At(0.16f, 0.95f), f.Yaw(LifeRand(0f, 360f)));
                On(g, crate, "Prop_Cup_02", f.At(0.19f, 1.17f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, "Prop_Sandbag_Singles_02", f.At(0.85f, 0.95f), f.Yaw(85f));
                Floor(g, "Prop_Pan_01", f.At(-0.6f, 1.1f), f.Yaw(LifeRand(0f, 360f)));
                break;
            }
            case "ladder":
            {
                // Leaning on the back wall, top over the parapet: a way out.
                Vector2 foot = f.At(LifeRand(-0.3f, 0.3f), 0.72f);
                Put(g, "Prop_Ladder_01", new Vector3(foot.x, GroundAt(foot.x, foot.y) - 0.02f, foot.y), FacingYaw(f.rear), FortificationManager.LadderLean);
                break;
            }
            case "table":
            {
                GameObject table = Floor(g, "Prop_Table_01", f.At(0f, 0.9f), f.Yaw(LifeRand(-2f, 2f)));
                On(g, table, "Prop_Gramophone_01", f.At(-0.5f, 1.0f), FacingYaw(-f.rear) + 25f);
                On(g, table, "Prop_Lantern_02", f.At(0.05f, 1.15f), f.Yaw(20f));
                On(g, table, "Prop_Bottle_02", f.At(0.4f, 1.1f), 0f);
                On(g, table, "Prop_Cup_01", f.At(0.55f, 0.8f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, "Prop_Crate_01_01", f.At(1.5f, 1.05f), f.Yaw(LifeRand(-5f, 5f)));
                break;
            }
            case "crates":
            {
                GameObject under = Floor(g, "Prop_Crate_03_01", f.At(-0.4f, 1.02f), f.Yaw(LifeRand(-4f, 4f)));
                On(g, under, "Prop_Crate_02_01", f.At(-0.4f, 1.05f), f.Yaw(LifeRand(-12f, 12f)));
                GameObject beside = Floor(g, "Prop_Crate_01_01", f.At(0.45f, 1.05f), f.Yaw(LifeRand(-6f, 6f)));
                On(g, beside, "Prop_Lantern_01", f.At(0.45f, 1.05f), f.Yaw(30f));
                break;
            }
            case "step":
            {
                // Against the front wall, its tread to the middle.
                Vector2 at = f.origin - f.rear * (f.wall - 0.57f);
                Put(g, TrenchKitSetup.Step, new Vector3(at.x, GroundAt(at.x, at.y) - 0.02f, at.y), FacingYaw(f.rear));
                break;
            }
            case "stores":
            {
                Floor(g, "Prop_Tin_Slatbox_01", f.At(0f, 1.05f), f.Yaw(LifeRand(-5f, 5f)));
                Floor(g, "Prop_Potatoe_Slatbox_01", f.At(0.8f, 1.05f), f.Yaw(LifeRand(-5f, 5f)));
                Floor(g, "Prop_Milk_Container_01", f.At(-0.65f, 1.1f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, "Prop_Tin_Stak_01", f.At(1.45f, 1.05f), f.Yaw(LifeRand(0f, 360f)));
                break;
            }
            case "letters":
            {
                // A lantern and a photograph from home on a crate, a letter
                // on the sandbag beside it.
                GameObject crate = Floor(g, "Prop_Crate_03_01", f.At(0f, 1.0f), f.Yaw(LifeRand(-5f, 5f)));
                On(g, crate, "Prop_Lantern_02", f.At(-0.15f, 1.05f), f.Yaw(0f));
                On(g, crate, "Prop_Photo_01", f.At(0.17f, 1.12f), f.Yaw(LifeRand(-15f, 15f)));
                GameObject seat = Floor(g, "Prop_Sandbag_Singles_01", f.At(0.75f, 0.95f), f.Yaw(90f));
                On(g, seat, "Prop_Paper_01", f.At(0.75f, 0.95f), f.Yaw(LifeRand(-25f, 25f)));
                break;
            }
            case "cards":
            {
                GameObject crate = Floor(g, "Prop_Crate_01_01", f.At(0f, 1.0f), f.Yaw(0f));
                On(g, crate, "Prop_Playing_Card_StaK_01", f.At(-0.1f, 1.0f), f.Yaw(LifeRand(0f, 360f)));

                for (int i = 0; i < 4; i++)
                {
                    On(g, crate, "Prop_Playing_Card_0" + (1 + i * 2), f.At(LifeRand(0.02f, 0.2f) * (i % 2 == 0 ? 1f : -1f), LifeRand(0.85f, 1.15f)), LifeRand(0f, 360f));
                }

                On(g, crate, "Prop_Cigarette_Case_01", f.At(0.17f, 1.17f), f.Yaw(LifeRand(-20f, 20f)));
                Floor(g, "Prop_Bottle_02", f.At(0.5f, 1.2f), 0f);
                Floor(g, "Prop_Sandbag_Singles_01", f.At(-0.8f, 0.95f), f.Yaw(90f));
                Floor(g, "Prop_Sandbag_Singles_02", f.At(0.85f, 0.9f), f.Yaw(95f));
                break;
            }
            case "chess":
            {
                // A game left mid-move on a long crate, a seat at each end.
                GameObject crate = Floor(g, "Prop_Crate_04", f.At(0f, 1.0f), f.Yaw(0f));
                Vector2 centre = f.At(0f, 1.0f);
                float boardYaw = f.Yaw(8f);
                GameObject board = On(g, crate, "Prop_Chess_Board_01", centre, boardYaw);
                ChessPieces(g, board, centre, boardYaw);
                On(g, crate, "Prop_Cup_01", f.At(0.48f, 1.15f), 0f);
                Floor(g, "Prop_Sandbag_Singles_01", f.At(-0.95f, 1.0f), f.Yaw(LifeRand(-10f, 10f)));
                Floor(g, "Prop_Sandbag_Singles_02", f.At(0.95f, 1.0f), f.Yaw(LifeRand(-10f, 10f)));
                break;
            }
            case "kit":
            {
                GameObject seat = Floor(g, "Prop_Sandbag_Singles_02", f.At(0f, 1.0f), f.Yaw(90f));
                On(g, seat, helmet, f.At(0f, 1.0f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, side > 0 ? "Chr_Attach_Eng_Backpack_01" : "Chr_Attach_Ger_Backpack_01", f.At(0.75f, 1.05f), FacingYaw(-f.rear));
                Floor(g, "Prop_Flask_01", f.At(-0.5f, 1.15f), f.Yaw(LifeRand(0f, 360f)));
                break;
            }
            case "wash":
            {
                Floor(g, "Prop_Bucket_01", f.At(0f, 1.1f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, "Prop_Pan_02", f.At(0.45f, 1.05f), f.Yaw(LifeRand(0f, 360f)));
                Floor(g, "Prop_Bottle_01", f.At(-0.35f, 1.15f), 0f);
                break;
            }
        }
    }

    // A middle game: both kings, a queen, a rook, a knight, a bishop and
    // pawns on squares of the board (8 x 6.25 cm).
    private static void ChessPieces(Transform g, GameObject board, Vector2 centre, float yaw)
    {
        if (board == null)
        {
            return;
        }

        (string piece, int file, int rank)[] game =
        {
            ("Prop_Chess_King_01", 6, 0), ("Prop_Chess_King_01", 2, 7), ("Prop_Chess_Queen_01", 3, 3),
            ("Prop_Chess_Rook_01", 0, 0), ("Prop_Chess_Horse_01", 5, 5), ("Prop_Chess_Elephant_01", 2, 2),
            ("Prop_Chess_Pawn_01", 5, 1), ("Prop_Chess_Pawn_01", 6, 1), ("Prop_Chess_Pawn_01", 4, 3),
            ("Prop_Chess_Pawn_01", 1, 6), ("Prop_Chess_Pawn_01", 3, 4), ("Prop_Chess_Pawn_01", 6, 5)
        };

        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);

        foreach ((string piece, int file, int rank) in game)
        {
            Vector3 offset = turn * new Vector3((file - 3.5f) * 0.0625f, 0f, (rank - 3.5f) * 0.0625f);
            On(g, board, piece, centre + new Vector2(offset.x, offset.z), yaw + LifeRand(-20f, 20f));
        }
    }

    // ---- Dugouts ----

    // The four dugouts in front of a spawn trench, furnished. Local
    // coordinates from the door (the bunker's pivot): x across, z in. The
    // room (Bld_Bunker_01 at 1.5x) is x +/-3.5, z 0.6-3.2 with the corners
    // cut off at the back, 2.25 m to the ceiling. The firing windows are in
    // the back wall and the cut corners, so furniture only goes in the door
    // half (z < 2.0) beside the lane in from the door (|x| < 0.9): both stay
    // clear, and men can walk straight to the windows and shoot from them.
    // Returns the lanterns lit.
    private static int Dugout(Transform g, Vector2 door, int side, int kind)
    {
        float yaw = side > 0 ? 180f : 0f;
        Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
        Vector2 At(float x, float z) { Vector3 o = turn * new Vector3(x, 0f, z); return door + new Vector2(o.x, o.z); }
        string helmet = side > 0 ? "Chr_Attach_Eng_Helmet_01" : "Chr_Attach_Ger_Helmet_01";
        int lit = 0;

        switch (kind)
        {
            case 0:
            {
                // Officers' dugout: a crate with the maps and a lantern, the
                // gramophone across the lane. No tables in dugouts: too big.
                GameObject desk = Floor(g, "Prop_Crate_03_01", At(-2.0f, 1.0f), yaw + 4f);
                On(g, desk, "Prop_Map_01", At(-2.0f, 1.0f), yaw + 4f);
                lit += Light(On(g, desk, "Prop_Lantern_02", At(-2.2f, 1.1f), yaw));
                On(g, desk, "Prop_Binocular_01", At(-1.8f, 0.9f), yaw + 35f);
                GameObject crate = Floor(g, "Prop_Crate_03_01", At(1.7f, 1.0f), yaw + 8f);
                On(g, crate, "Prop_Book_Stak_01", At(1.7f, 1.0f), yaw + 20f);
                Floor(g, "Prop_Gramophone_01", At(2.8f, 1.3f), yaw - 35f);
                break;
            }
            case 1:
            {
                // A bunk either side of the door, kit and a lantern on them.
                GameObject left = Floor(g, "Prop_Bed_Frame_02", At(-2.2f, 1.2f), yaw + 90f);
                GameObject right = Floor(g, "Prop_Bed_Frame_02", At(2.2f, 1.2f), yaw + 90f);
                On(g, left, helmet, At(-2.7f, 1.25f), yaw + 40f);
                On(g, left, side > 0 ? "Chr_Attach_Eng_Backpack_01" : "Chr_Attach_Ger_Backpack_01", At(-1.7f, 1.2f), yaw - 90f);
                On(g, right, "Prop_Book_01", At(1.8f, 1.15f), yaw + 15f);
                On(g, right, "Prop_Photo_02", At(2.7f, 1.3f), yaw + 180f);
                lit += Light(On(g, right, "Prop_Lantern_01", At(1.4f, 1.0f), yaw));
                break;
            }
            case 2:
            {
                // The mess: a card game on a crate with a sandbag to sit on,
                // stores across the lane.
                GameObject cards = Floor(g, "Prop_Crate_01_01", At(-2.0f, 1.0f), yaw);
                On(g, cards, "Prop_Playing_Card_StaK_01", At(-2.1f, 1.0f), yaw + 10f);
                On(g, cards, "Prop_Playing_Card_02", At(-1.85f, 0.9f), yaw + 20f);
                On(g, cards, "Prop_Playing_Card_06", At(-1.9f, 1.12f), yaw - 35f);
                On(g, cards, "Prop_Cup_01", At(-2.2f, 1.12f), yaw);
                lit += Light(On(g, cards, "Prop_Lantern_02", At(-2.25f, 0.9f), yaw));
                Floor(g, "Prop_Sandbag_Singles_01", At(-2.9f, 1.1f), yaw + 90f);
                GameObject crate = Floor(g, "Prop_Crate_04", At(2.0f, 1.1f), yaw);
                On(g, crate, "Prop_Tin_Stak_01", At(2.0f, 1.1f), yaw);
                Floor(g, "Prop_Barrel_01", At(2.95f, 1.35f), yaw);
                break;
            }
            default:
            {
                // Stores: crates and a barrel against the door wall either side
                // (no aid post: medical kit would read as a pickup).
                Floor(g, "Prop_Potatoe_Slatbox_01", At(-1.7f, 1.0f), yaw + 4f);
                Floor(g, "Prop_Tin_Slatbox_01", At(-2.5f, 1.0f), yaw - 3f);
                Floor(g, "Prop_Barrel_01", At(-3.0f, 1.6f), yaw);
                GameObject crate = Floor(g, "Prop_Crate_03_01", At(1.6f, 1.0f), yaw);
                Floor(g, "Prop_Crate_03_02", At(2.35f, 1.0f), yaw + 6f);
                lit += Light(On(g, crate, "Prop_Lantern_01", At(1.5f, 0.95f), yaw));
                On(g, crate, "Prop_Flask_01", At(1.75f, 1.1f), yaw + 40f);
                Floor(g, "Prop_Bottle_Slatbox_01", At(3.0f, 1.5f), yaw + 90f);
                break;
            }
        }

        return lit;
    }

    // A small warm light in the lantern (no shadows, short reach so it stays
    // inside the dugout), flickering (LanternGlow).
    private static int Light(GameObject lantern)
    {
        if (lantern == null)
        {
            return 0;
        }

        var flame = new GameObject("Flame");
        flame.transform.SetParent(lantern.transform, false);
        flame.transform.localPosition = new Vector3(0f, 0.3f, 0f);
        Light light = flame.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.72f, 0.42f);
        light.range = 3.2f;
        light.intensity = 1.6f;
        light.shadows = LightShadows.None;
        // URP adds this the first time the editor draws the light; added
        // here, opening the scene does not change the piece.
        flame.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
        flame.AddComponent<LanternGlow>();
        return 1;
    }

    // ---- Placing ----

    private static GameObject Put(Transform group, string prefabName, Vector3 position, float yaw, float pitch = 0f)
    {
        GameObject prefab = LoadPrefab(prefabName);

        if (prefab == null)
        {
            report.AppendLine("  missing prefab " + prefabName);
            return null;
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, group);
        instance.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
        EnsureColliders(instance);
        return instance;
    }

    // Standing on the ground (its lowest point on it, a touch sunk in).
    private static GameObject Floor(Transform group, string prefabName, Vector2 at, float yaw)
    {
        float y = GroundAt(at.x, at.y) - Bottom(prefabName) - 0.01f;
        return Put(group, prefabName, new Vector3(at.x, y, at.y), yaw);
    }

    // Standing on top of another piece, where a ray from above meets it.
    private static GameObject On(Transform group, GameObject under, string prefabName, Vector2 at, float yaw)
    {
        if (under == null)
        {
            return null;
        }

        Physics.SyncTransforms();
        float top = float.NegativeInfinity;

        foreach (RaycastHit hit in Physics.RaycastAll(new Vector3(at.x, under.transform.position.y + 10f, at.y), Vector3.down, 12f,
                     Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(under.transform))
            {
                top = Mathf.Max(top, hit.point.y);
            }
        }

        if (float.IsNegativeInfinity(top))
        {
            top = RendererTop(under);
            report.AppendLine("  " + prefabName + " on " + under.name + ": no collider under it, set on its bounds");
        }

        return Put(group, prefabName, new Vector3(at.x, top - Bottom(prefabName), at.y), yaw);
    }

    private static float RendererTop(GameObject go)
    {
        float top = go.transform.position.y;

        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
        {
            top = Mathf.Max(top, r.bounds.max.y);
        }

        return top;
    }

    // How far below its pivot a prefab reaches (its lowest point; 0 for
    // most pack props).
    private static float Bottom(string prefabName)
    {
        if (prefabBottoms.TryGetValue(prefabName, out float known))
        {
            return known;
        }

        float bottom = 0f;
        GameObject prefab = LoadPrefab(prefabName);

        if (prefab != null)
        {
            var probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            bool any = false;

            foreach (Renderer r in probe.GetComponentsInChildren<Renderer>())
            {
                bottom = any ? Mathf.Min(bottom, r.bounds.min.y) : r.bounds.min.y;
                any = true;
            }

            Object.DestroyImmediate(probe);
        }

        prefabBottoms[prefabName] = bottom;
        return bottom;
    }

    private static float FacingYaw(Vector2 direction)
    {
        return Mathf.Atan2(direction.x, direction.y) * Mathf.Rad2Deg;
    }

    // ---- Pictures ----

    private static void TrenchLifeShots(string folder, string prefix)
    {
        if (!spawnTrenchBySide.TryGetValue(1, out Trench allied))
        {
            return;
        }

        Frame chess = TrenchFrame(allied, 40.5f, 1);
        Vector2 eye = chess.At(-2.6f, -0.3f);
        Shoot(folder, prefix + "-22-trench-life-chess", new Vector3(eye.x, GroundAt(eye.x, eye.y) + 1.6f, eye.y),
            Quaternion.LookRotation(new Vector3(chess.origin.x + chess.rear.x - eye.x, -1.0f, chess.origin.y + chess.rear.y - eye.y)), 0f);

        Frame brew = TrenchFrame(allied, 6f, 1);
        eye = brew.At(3.5f, -0.5f);
        Shoot(folder, prefix + "-23-trench-life-along", new Vector3(eye.x, GroundAt(eye.x, eye.y) + 1.6f, eye.y),
            Quaternion.LookRotation(new Vector3(-brew.along.x, -0.35f, -brew.along.y)), 0f);

        // A few of the scenes close up.
        foreach (float x in new[] { -2f, 27f, 33f, 57f, 92f })
        {
            Frame f = TrenchFrame(allied, x, 1);
            Vector2 from = f.At(2.2f, -0.9f);
            Vector2 to = f.At(0f, 1.0f);
            Shoot(folder, prefix + "-25-trench-scene-" + x.ToString("0"), new Vector3(from.x, GroundAt(from.x, from.y) + 1.5f, from.y),
                Quaternion.LookRotation(new Vector3(to.x - from.x, -1.2f, to.y - from.y)), 0f);
        }

        // The Allied dugouts from just inside the door, left and right half.
        for (int i = 0; i < spawnBunkers.Count && i < 4; i++)
        {
            (Vector2 door, int side) = spawnBunkers[i];
            Vector3 inward = new Vector3(0f, 0f, -side);
            Vector2 at = door + new Vector2(inward.x, inward.z) * 0.65f;
            Vector3 eyeAt = new Vector3(at.x, GroundAt(door.x, door.y) + 1.55f, at.y);

            foreach (float turn in new[] { -38f, 38f })
            {
                Vector3 look = Quaternion.Euler(0f, turn, 0f) * inward + Vector3.down * 0.4f;
                Shoot(folder, prefix + "-24-dugout-" + i + (turn < 0f ? "-left" : "-right"), eyeAt, Quaternion.LookRotation(look), 0f);
            }
        }
    }
}
