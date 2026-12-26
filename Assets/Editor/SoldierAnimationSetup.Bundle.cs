using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The bundle grenade, after a picture the user sent: a stick grenade with the heads of six more
// wired round its own. In the paint of the rest of the equipment (KitPaint.cs). Batch
// BundleFromCommandLine makes it anew, fits it to his hand and renders bundle.png (both ways up,
// close by), bundle-held.png, bundle-fp.png; its tile on the deploy screen: PicturesFromCommandLine.
public static partial class SoldierAnimationSetup
{
    private const string BundleItem = "Grenade.Bundle";

    // Half as wide as a head is; how far the six stand from the middle one; where a head begins, how high it is.
    private const float HeadWide = 0.0352f, HeadsApart = 0.0713f, HeadFoot = 0.2425f, HeadHigh = 0.0905f;

    // Letters in strokes, 0 to 1 across and up.
    private static readonly Dictionary<char, (float x, float y)[][]> letters = new Dictionary<char, (float x, float y)[][]>
    {
        ['A'] = new[] { new[] { (0f, 0f), (0.5f, 1f), (1f, 0f) }, new[] { (0.2f, 0.34f), (0.8f, 0.34f) } },
        ['B'] = new[] { new[] { (0f, 0f), (0f, 1f), (0.7f, 1f), (0.95f, 0.76f), (0.7f, 0.53f), (0f, 0.53f) }, new[] { (0.7f, 0.53f), (1f, 0.27f), (0.7f, 0f), (0f, 0f) } },
        ['C'] = new[] { new[] { (1f, 0.8f), (0.7f, 1f), (0.3f, 1f), (0f, 0.75f), (0f, 0.25f), (0.3f, 0f), (0.7f, 0f), (1f, 0.2f) } },
        ['E'] = new[] { new[] { (1f, 1f), (0f, 1f), (0f, 0f), (1f, 0f) }, new[] { (0f, 0.52f), (0.8f, 0.52f) } },
        ['G'] = new[] { new[] { (1f, 0.8f), (0.7f, 1f), (0.3f, 1f), (0f, 0.75f), (0f, 0.25f), (0.3f, 0f), (0.7f, 0f), (1f, 0.2f), (1f, 0.45f), (0.6f, 0.45f) } },
        ['H'] = new[] { new[] { (0f, 0f), (0f, 1f) }, new[] { (1f, 0f), (1f, 1f) }, new[] { (0f, 0.5f), (1f, 0.5f) } },
        ['I'] = new[] { new[] { (0.5f, 0f), (0.5f, 1f) } },
        ['K'] = new[] { new[] { (0f, 0f), (0f, 1f) }, new[] { (1f, 1f), (0f, 0.42f) }, new[] { (0.3f, 0.6f), (1f, 0f) } },
        ['L'] = new[] { new[] { (0f, 1f), (0f, 0f), (1f, 0f) } },
        ['N'] = new[] { new[] { (0f, 0f), (0f, 1f), (1f, 0f), (1f, 1f) } },
        ['O'] = new[] { new[] { (0f, 0.25f), (0.3f, 0f), (0.7f, 0f), (1f, 0.25f), (1f, 0.75f), (0.7f, 1f), (0.3f, 1f), (0f, 0.75f), (0f, 0.25f) } },
        ['P'] = new[] { new[] { (0f, 0f), (0f, 1f), (0.7f, 1f), (1f, 0.82f), (1f, 0.62f), (0.7f, 0.45f), (0f, 0.45f) } },
        ['R'] = new[] { new[] { (0f, 0f), (0f, 1f), (0.7f, 1f), (1f, 0.82f), (1f, 0.62f), (0.7f, 0.47f), (0f, 0.47f) }, new[] { (0.5f, 0.47f), (1f, 0f) } },
        ['S'] = new[] { new[] { (1f, 0.82f), (0.7f, 1f), (0.3f, 1f), (0f, 0.8f), (0.2f, 0.56f), (0.8f, 0.44f), (1f, 0.2f), (0.7f, 0f), (0.3f, 0f), (0f, 0.18f) } },
        ['T'] = new[] { new[] { (0f, 1f), (1f, 1f) }, new[] { (0.5f, 1f), (0.5f, 0f) } },
        ['U'] = new[] { new[] { (0f, 1f), (0f, 0.25f), (0.3f, 0f), (0.7f, 0f), (1f, 0.25f), (1f, 1f) } },
        ['V'] = new[] { new[] { (0f, 1f), (0.5f, 0f), (1f, 1f) } },
        ['Z'] = new[] { new[] { (0f, 1f), (1f, 1f), (0f, 0f), (1f, 0f) } }
    };

    // Painted on something round that stands along y, its middle towards +z; read from outside, up is up.
    private static void Lettered(Facets f, Color of, string words, float y, float high, float radius)
    {
        float wide = high * 0.54f, step = high * 0.75f, from = -((words.Length - 1) * step + wide) * 0.5f;

        (Vector3 at, Vector3 outward) On(float right, float up)
        {
            float a = -right / radius;
            Vector3 outward = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            return (outward * radius + Vector3.up * (y + (up - 0.5f) * high), outward);
        }

        for (int n = 0; n < words.Length; n++)
        {
            (float x, float y)[][] strokes = letters.TryGetValue(words[n], out var letter) ? letter : figures.TryGetValue(words[n], out var figure) ? new[] { figure } : null;
            if (strokes == null) continue;
            foreach ((float x, float y)[] line in strokes)
            for (int i = 1; i < line.Length; i++) f.Stroke(of, On(from + n * step + line[i - 1].x * wide, line[i - 1].y), On(from + n * step + line[i].x * wide, line[i].y), high * 0.16f);
        }
    }

    // One head, its foot at 0 and its lettering towards +z. Open below where its handle was, or on one.
    private static void GrenadeHead(Facets f, bool open)
    {
        const float r = HeadWide, h = HeadHigh;
        f.Lathe(KitShell, Vector3.zero, Vector3.up, 22, (0f, r - 0.0008f), (0.0008f, r + 0.0021f), (0.0036f, r + 0.0021f), (0.0045f, r), (h - 0.0044f, r), (h - 0.0036f, r + 0.0012f), (h - 0.0009f, r + 0.0012f), (h, r), (h, r - 0.0022f), (h - 0.0022f, r - 0.0034f), (h - 0.0022f, 0f));
        f.OnlyNear(() =>
        {
            f.Turned(KitShell, Quaternion.Euler(0f, 128f, 0f) * new Vector3(0f, h * 0.5f, r), new Vector3(0.0042f, h - 0.0092f, 0.0011f), Quaternion.Euler(0f, 128f, 0f), 0.0004f);
            Lettered(f, KitStencil, "VOR GEBRAUCH", 0.0735f, 0.0076f, r);
            Lettered(f, KitStencil, "SPRENGKAPSEL", 0.0615f, 0.0076f, r);
            Lettered(f, KitStencil, "EINSETZEN", 0.0495f, 0.0076f, r);
        });

        if (!open) return;

        // The thread the handle was screwed into, and nothing in it.
        f.Lathe(KitShell, Vector3.zero, Vector3.down, 18, (0f, 0.0226f), (0.0042f, 0.0226f), (0.0049f, 0.0207f), (0.0074f, 0.0207f), (0.0081f, 0.0226f), (0.0108f, 0.0226f), (0.0115f, 0.0207f), (0.0138f, 0.0207f), (0.0145f, 0.0228f), (0.0172f, 0.0228f), (0.018f, 0.0216f), (0.018f, 0.0184f), (0.0064f, 0.0178f), (0.0064f, 0f));
        f.Lathe(Dark, Vector3.down * 0.0062f, Vector3.down, 14, (0f, 0.0176f), (0.0006f, 0.0174f));
    }

    private static void BundleParts(Bench b)
    {
        // The handle, turned by hand, and the cap over its cord.
        // (drawn lying, or the grain goes across it)
        b.Put(Vector3.zero, Quaternion.Euler(-90f, 0f, 0f), f => f.Lathe(Walnut, Vector3.zero, Vector3.forward, 20, (0.014f, 0.0151f), (0.026f, 0.0163f), (0.045f, 0.0163f), (0.07f, 0.0152f), (0.1f, 0.0142f), (0.13f, 0.0141f), (0.16f, 0.0149f), (0.185f, 0.0157f), (0.205f, 0.0156f), (0.228f, 0.0147f)), new Vector3(0f, 0.05f, 0.11f));
        b.Draw(f => f.Lathe(KitShell, Vector3.up * 0.0172f, Vector3.down, 20, (0f, 0.0158f), (0.0007f, 0.0178f), (0.0042f, 0.0178f), (0.0049f, 0.0168f), (0.0062f, 0.0168f), (0.0069f, 0.0178f), (0.0098f, 0.0178f), (0.0105f, 0.0168f), (0.0118f, 0.0168f), (0.0125f, 0.0178f), (0.0162f, 0.0178f), (0.0172f, 0.0164f)));

        // Its own head on a sleeve with two screws.
        b.Draw(f => f.Lathe(KitShell, Vector3.up * HeadFoot, Vector3.down, 18, (0f, 0.0226f), (0.0042f, 0.0226f), (0.0052f, 0.0196f), (0.0165f, 0.0181f), (0.0171f, 0.0192f), (0.0208f, 0.0192f), (0.0215f, 0.0176f), (0.0215f, 0.0146f)));
        b.Put(Vector3.up * HeadFoot, Quaternion.Euler(0f, 24f, 0f), f => GrenadeHead(f, false));

        for (int k = 0; k < 6; k++)
        {
            float angle = k * 60f + 30f;
            Quaternion round = Quaternion.Euler(0f, angle, 0f);
            // Tied by hand: none quite level, each its own way round.
            b.Put(round * Vector3.forward * HeadsApart + Vector3.up * (HeadFoot + b.Rnd(-0.0022f, 0.0022f)), Quaternion.Euler(0f, angle + b.Rnd(-13f, 13f), 0f), f => GrenadeHead(f, true), new Vector3(0.037f * k, 0.021f * k, 0.013f * k));
        }

        // Wire, twice round all of them, below the lettering.
        const float wire = 0.0013f;

        for (int turn = 0; turn < 2; turn++)
        {
            var way = new List<(Vector3 at, float wide, float high)>();
            float high = HeadFoot + (turn == 0 ? 0.03f : 0.0325f), lean = turn == 0 ? 0.0035f : -0.0028f;

            for (int k = 0; k < 6; k++)
            foreach (float off in new[] { -30f, -15f, 0f, 15f, 30f })
            {
                float angle = k * 60f + 30f;
                Vector3 at = Quaternion.Euler(0f, angle, 0f) * Vector3.forward * HeadsApart + Quaternion.Euler(0f, angle + off, 0f) * Vector3.forward * (HeadWide + wire * 0.9f);
                way.Add((at + Vector3.up * (high + lean * Mathf.Sin((angle + off) * Mathf.Deg2Rad)), wire, wire));
            }

            b.Draw(f => f.Sweep(Iron, 6, 1f, Vector3.up, true, way.ToArray()));
        }

        // Its two ends twisted together, between two of them, and bent down.
        Vector3 knot = Vector3.forward * (HeadsApart * Mathf.Cos(30f * Mathf.Deg2Rad) + HeadWide + wire) + Vector3.up * (HeadFoot + 0.0312f);
        Vector3[] spine = { knot, knot + new Vector3(0.001f, 0f, 0.006f), knot + new Vector3(0.002f, -0.0045f, 0.0095f), knot + new Vector3(0.003f, -0.013f, 0.0085f), knot + new Vector3(0.0045f, -0.022f, 0.0055f) };
        List<Vector3> line = Facets.Curve(spine, 5);

        foreach (float start in new[] { 0f, 180f })
        {
            b.Draw(f => f.Sweep(Iron, 5, 1f, Vector3.right, false, line.Select((p, i) =>
            {
                Vector3 ahead = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 aside = Vector3.Cross(ahead, Vector3.right).normalized;
                return (p + Quaternion.AngleAxis(start + i * 62f, ahead) * aside * wire * 0.95f, wire * 0.9f, wire * 0.9f);
            }).ToArray()));
        }
    }

    public static void BundleFromCommandLine()
    {
        Facets.PaintKit();
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        grenades.bundleGrenade = Equipment("BundleGrenade", true);
        EditorUtility.SetDirty(grenades);
        AssetDatabase.SaveAssets();
        bool more = several;
        several = true; // not out yet
        EquipmentAnew(new[] { "BundleGrenade" }, new[] { (BundleItem, 4) }, new StringBuilder("[Bundle]\n"));
        several = more;
        BundleHeld();
        BundlePictures();
        Finished();
    }

    // bundle-held.png: carried, seen from before, his right and behind; wound up to throw; running, from before and above.
    // bundle-fp.png: as he sees it, wound up, and as it leaves his hand.
    private static void BundleHeld()
    {
        var log = new StringBuilder("[Bundle held]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals.WorldItem item = visuals.GetItem(BundleItem);
        Soldier man = Soldier.Spawn(AlliedSoldier, AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath), AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((Vector3 from, bool up, Vector2 pace) in new[] { (new Vector3(0.2f, 1.4f, 2.3f), false, Vector2.zero), (new Vector3(2.3f, 1.4f, 0.4f), false, Vector2.zero), (new Vector3(1.2f, 1.6f, -2f), false, Vector2.zero), (new Vector3(2f, 1.6f, 1.6f), true, Vector2.zero), (new Vector3(0.1f, 1.5f, 2.5f), false, new Vector2(0f, 6f)), (new Vector3(-0.5f, 3.4f, 0.6f), false, new Vector2(0f, 6f)) })
        {
            shots.Add((() =>
            {
                Carry(visuals, man, new Loadout { primary = visuals.GetWorld(WeaponId.SemiAutoRifle, Team.AlliedPowers) });
                for (int s = 2; s <= SoldierPoseRules.MaxSlot; s++) man.driver.SetItem(s, s == 4 ? item : null);
                man.Pose(pace, false, 0f, 0f, up ? "Throw" : null, up ? visuals.throwWindup : 0f, item.stance, 4);
            }, () => (from, new Vector3(0f, 1.05f, 0f))));
        }

        Sheet("Builds/soldier-shots", "bundle-held", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "bundle-held", 6, shots.ToArray());
        Object.DestroyImmediate(man.root);
        OwnView(visuals, new[] { (BundleItem, 4, HeldAction.None, 0f), (BundleItem, 4, HeldAction.None, -1f), (BundleItem, 4, HeldAction.Throw, 0.05f) }, "bundle-fp", log);
        Debug.Log(log.ToString());
    }

    // As in the user's picture: one standing on its handle, one on its heads; then close by and from below.
    private static void BundlePictures()
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 28f, 0f);

        foreach ((Vector3 at, Quaternion turn) in new[] { (new Vector3(0.16f, 0f, 0f), Quaternion.Euler(0f, 160f, 0f)), (new Vector3(-0.16f, 0.334f, 0f), Quaternion.Euler(0f, 24f, 180f)) })
        {
            var shown = (GameObject)PrefabUtility.InstantiatePrefab(Equipment("BundleGrenade"));
            shown.transform.SetPositionAndRotation(at, turn);
            shown.GetComponent<LODGroup>().ForceLOD(0);
        }

        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[]
        {
            (() => { }, () => (new Vector3(0f, 0.27f, -0.68f), new Vector3(0f, 0.17f, 0f))),
            (() => { }, () => (new Vector3(0.22f, 0.36f, -0.33f), new Vector3(0.16f, 0.28f, 0f))),
            (() => { }, () => (new Vector3(-0.24f, 0.3f, -0.3f), new Vector3(-0.16f, 0.09f, 0f)))
        };
        Sheet("Builds/soldier-shots", "bundle", 3, shots, 760, 620);
        Sheet("Builds/soldier-shots", "bundle", 3, shots, 760, 620);
    }
}
