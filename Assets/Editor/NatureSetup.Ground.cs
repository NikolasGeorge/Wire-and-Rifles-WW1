using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// What grows and lies on the ground: grass, reeds, brambles, thistles, fallen leaves, twigs,
// clods (all of it the terrain's details, planted by MapBuilder.Grass.cs: nothing solid,
// nothing high enough to hide a man), and the last leaves of the trees behind the lines.
public static partial class NatureSetup
{
    public const string GrassFolder = "Assets/Prefabs/Grass";

    // In the order they are planted in; the first three have been there since before.
    public static readonly string[] OnTheGround = { "Grass_Olive", "Grass_Straw", "Grass_Dark", "Reeds", "Bramble", "Thistle", "Fallen_Leaves", "Twigs", "Clods" };

    public static readonly string[] Leafy = { "Env_Tree_Dead_05", "Env_Tree_Dead_06", "Env_Tree_Dead_07", "Env_Tree_Dead_08", "Env_Tree_Dead_09", "Env_Tree_Dead_10" };

    private static readonly Color[] Autumn =
    {
        new Color(0.375f, 0.235f, 0.115f), new Color(0.44f, 0.335f, 0.14f), new Color(0.3f, 0.215f, 0.125f), new Color(0.29f, 0.28f, 0.14f), new Color(0.4f, 0.285f, 0.125f)
    };

    public const string LastLeaves = "Last Leaves";      // on a tree; MapHandEdits looks past it

    public static GameObject OnGround(string name) => AssetDatabase.LoadAssetAtPath<GameObject>((name.StartsWith("Grass_") ? GrassFolder : Folder) + "/" + name + ".prefab");
    public static GameObject Dressed(string name, bool leaves) => AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + name + (leaves ? "_Leafy" : "") + ".prefab");

    private static void MakeGround(StringBuilder log)
    {
        Material low = Paint("Undergrowth", 0.045f, 0.6f, true), lying = Paint("On The Ground", 0f, 0.8f, true), leaves = Paint("Leaves", 0.12f, 0f, true);
        log.Append("  on the ground:");

        foreach (string name in OnTheGround)
        {
            var shape = new Shape { tile = 0.3f };
            var dice = new System.Random(name.Length * 31 + name[name.Length - 1]);
            float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);
            Vector3 Round(float turn) => new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
            Material paint = low;

            // One blade: broad below, bent over by its own weight, some of them broken.
            void Blade(Vector3 foot, Vector3 out1, float tall, float wide, float lean, Color colour, bool broken = false)
            {
                Vector3 across = Quaternion.Euler(0f, Rnd(50f, 130f), 0f) * out1 * wide, knee = foot + out1 * tall * lean * 0.2f + Vector3.up * tall * 0.45f, neck = foot + out1 * tall * lean * 0.55f + Vector3.up * tall * 0.8f;
                Vector3 tip = broken ? neck + out1 * tall * 0.4f - Vector3.up * tall * 0.3f : foot + out1 * tall * lean + Vector3.up * tall;
                foot -= Vector3.up * 0.03f;
                shape.Quad(foot - across, foot + across, knee + across * 0.85f, knee - across * 0.85f, Vector3.up, colour * 0.66f, Plain, Vector3.up, 0f, 0.35f, Vector3.up);
                shape.Quad(knee - across * 0.85f, knee + across * 0.85f, neck + across * 0.55f, neck - across * 0.55f, Vector3.up, colour * 0.88f, Plain, Vector3.up, 0.35f, 0.75f, Vector3.up);
                shape.Tri(neck - across * 0.55f, neck + across * 0.55f, tip, Vector3.up, colour, Plain, Vector3.up, 0.75f, 0.75f, 1f, Vector3.up);
            }

            void Leaf(Vector3 stem, Vector3 way, Vector3 up, float length, float wide, Color colour, float sway)
            {
                Vector3 across = Vector3.Cross(way, up).normalized * wide, middle = stem + way * length * 0.45f + up * length * 0.08f;
                shape.Tri(stem, middle - across, stem + way * length, up, colour, Plain, way, sway, sway, sway, Vector3.up);
                shape.Tri(stem, middle + across, stem + way * length, up, colour * 0.9f, Plain, way, sway, sway, sway, Vector3.up);
            }

            switch (name)
            {
                // White: the tint is on their own .mat, as it has always been.
                case "Grass_Olive": case "Grass_Straw": case "Grass_Dark":
                {
                    bool straw = name == "Grass_Straw", dark = name == "Grass_Dark";
                    int blades = straw ? 11 : 13;
                    for (int b = 0; b < blades; b++)
                    {
                        float way = (b + Rnd(0f, 0.9f)) / blades * Mathf.PI * 2f, tall = straw ? Rnd(0.15f, 0.34f) : dark ? Rnd(0.08f, 0.18f) : Rnd(0.1f, 0.25f);
                        Vector3 out1 = Round(way), foot = out1 * Rnd(0f, dark ? 0.1f : 0.07f), across = Quaternion.Euler(0f, Rnd(50f, 130f), 0f) * out1 * Rnd(0.007f, 0.013f);
                        float lean = Rnd(0.25f, dark ? 1.1f : 0.8f);
                        Vector3 knee = foot + out1 * tall * lean * 0.3f + Vector3.up * tall * 0.6f, tip = b % 5 == 4 ? knee + out1 * tall * 0.45f - Vector3.up * tall * 0.2f : foot + out1 * tall * lean + Vector3.up * tall;
                        Color shade = Color.white * Rnd(0.76f, 1f);
                        foot -= Vector3.up * 0.03f;
                        shape.Quad(foot - across, foot + across, knee + across * 0.75f, knee - across * 0.75f, Vector3.up, shade * 0.74f, Plain, Vector3.up, 0f, 0.5f, Vector3.up);
                        shape.Tri(knee - across * 0.75f, knee + across * 0.75f, tip, Vector3.up, shade, Plain, Vector3.up, 0.5f, 0.5f, 1f, Vector3.up);
                    }
                    paint = AssetDatabase.LoadAssetAtPath<Material>(GrassFolder + "/" + name + ".mat");
                    if (paint != null && paint.shader.name != "Wire and Warfare/Nature")
                    {
                        // As bright as it was: the blades are darker at the foot now.
                        Color tint = paint.color * 1.28f;
                        tint.a = 1f;
                        paint.shader = Shader.Find("Wire and Warfare/Nature");
                        paint.SetColor("_BaseColor", tint);
                        paint.SetFloat("_Sway", 0.04f);
                        paint.SetFloat("_GrainDepth", 0f);
                        paint.SetFloat("_Cull", 0f);
                        paint.enableInstancing = true;
                        EditorUtility.SetDirty(paint);
                    }
                    break;
                }

                // Thin, a man behind them is seen: dead stalks, a few with their brown heads on.
                case "Reeds":
                    for (int b = 0; b < 9; b++)
                    {
                        float turn = Rnd(0f, 6.28f), tall = Rnd(0.34f, 0.6f);
                        Vector3 foot = Round(turn) * Rnd(0.03f, 0.24f), lean = Round(Rnd(0f, 6.28f)) * tall * Rnd(0.05f, 0.24f);
                        Color straw = Color.Lerp(new Color(0.39f, 0.34f, 0.22f), new Color(0.28f, 0.275f, 0.155f), Rnd(0f, 1f));
                        Vector3 At(float t) => foot + Vector3.up * tall * t + lean * t * t;
                        shape.Tube(new[] { At(0f) - Vector3.up * 0.1f, At(0.5f), At(1f) }, new[] { 0.0055f, 0.0045f, 0.003f }, 3, (t, n) => straw, Plain, t => t * 0.8f);
                        if (b % 3 == 0) shape.Tube(new[] { At(0.8f), At(0.83f), At(0.95f), At(0.98f) }, new[] { 0.004f, 0.013f, 0.013f, 0.003f }, 5, (t, n) => new Color(0.21f, 0.135f, 0.085f), Plain, t => 0.7f);
                        Blade(foot, Round(turn), tall * Rnd(0.55f, 0.95f), 0.008f, Rnd(0.4f, 0.9f), straw, b % 4 == 1);
                    }
                    break;

                // Arching canes that root again where they touch the ground, a few leaves left.
                case "Bramble":
                    for (int b = 0; b < 8; b++)
                    {
                        float turn = (b + Rnd(0f, 0.8f)) / 8f * 6.28f, high = Rnd(0.14f, 0.34f), far = Rnd(0.35f, 0.72f), bend = Rnd(-0.25f, 0.25f);
                        Vector3 foot = Round(turn + 2f) * 0.07f;
                        Vector3 At(float t) => foot + Round(turn + bend * t) * far * t + Vector3.up * (high * 4f * t * (1f - t) - 0.02f);
                        Color cane = Color.Lerp(new Color(0.215f, 0.15f, 0.125f), new Color(0.255f, 0.215f, 0.155f), Rnd(0f, 1f));
                        shape.Tube(new[] { At(0f), At(0.2f), At(0.42f), At(0.64f), At(0.84f), At(1f) }, new[] { 0.0075f, 0.007f, 0.006f, 0.005f, 0.004f, 0.002f }, 3, (t, n) => cane, Plain, t => 0.6f * Mathf.Sin(t * Mathf.PI));

                        for (int l = 1; l < 6; l++)
                        {
                            if (Rnd(0f, 1f) < 0.35f) continue;
                            float t = l / 6f;
                            Vector3 aside = Quaternion.Euler(0f, l % 2 == 0 ? 75f : -75f, 0f) * Round(turn);
                            Leaf(At(t), (aside + Vector3.up * Rnd(-0.3f, 0.4f)).normalized, Vector3.up, Rnd(0.045f, 0.075f), Rnd(0.012f, 0.02f), Rnd(0f, 1f) < 0.45f ? Autumn[0] * 0.8f : new Color(0.2f, 0.205f, 0.11f) * Rnd(0.8f, 1.15f), 0.6f);
                        }
                    }
                    break;

                // Last summer's, dry: jagged leaves at the foot, spiny heads.
                case "Thistle":
                    for (int b = 0; b < 3; b++)
                    {
                        Vector3 foot = Round(b * 2.2f) * Rnd(0.02f, 0.1f), lean = Round(Rnd(0f, 6.28f)) * 0.08f;
                        float tall = Rnd(0.24f, 0.4f);
                        Color stalk = new Color(0.33f, 0.29f, 0.2f) * Rnd(0.85f, 1.1f);
                        Vector3 At(float t) => foot + Vector3.up * (tall * t - 0.02f) + lean * t;
                        shape.Tube(new[] { At(0f), At(0.6f), At(1f) }, new[] { 0.006f, 0.005f, 0.004f }, 3, (t, n) => stalk, Plain, t => t * 0.6f);

                        void Head(Vector3 at, float size)
                        {
                            shape.Tube(new[] { at - Vector3.up * size * 0.7f, at - Vector3.up * size * 0.1f, at + Vector3.up * size * 0.35f }, new[] { size * 0.2f, size * 0.55f, size * 0.36f }, 6, (t, n) => new Color(0.27f, 0.21f, 0.14f), Plain, t => 0.65f);
                            for (int s = 0; s < 6; s++) Leaf(at + Vector3.up * size * 0.25f, (Round(s * 1.047f) * 0.6f + Vector3.up).normalized, Round(s * 1.047f), size * 0.9f, size * 0.14f, new Color(0.44f, 0.38f, 0.27f), 0.7f);
                        }

                        Head(At(1f), 0.032f);
                        if (b < 2) { Vector3 side = At(0.62f) + Round(b * 3f + 1f) * 0.07f + Vector3.up * 0.07f; shape.Tube(new[] { At(0.55f), side }, new[] { 0.004f, 0.003f }, 3, (t, n) => stalk, Plain, t => 0.4f); Head(side, 0.024f); }
                        for (int l = 0; l < 5; l++) Leaf(At(0.06f + l * 0.07f), (Round(l * 2.4f + b) + Vector3.up * 0.25f).normalized, Vector3.up, Rnd(0.07f, 0.13f), 0.014f, new Color(0.27f, 0.265f, 0.17f) * Rnd(0.85f, 1.1f), 0.2f);
                    }
                    break;

                case "Fallen_Leaves":
                    paint = lying;
                    for (int l = 0; l < 15; l++)
                    {
                        Vector3 at = Round(Rnd(0f, 6.28f)) * Mathf.Sqrt(Rnd(0f, 1f)) * 0.55f + Vector3.up * Rnd(0.008f, 0.022f), up = (Vector3.up + Round(Rnd(0f, 6.28f)) * 0.3f).normalized;
                        Leaf(at, Vector3.ProjectOnPlane(Round(Rnd(0f, 6.28f)), up).normalized, up, Rnd(0.05f, 0.085f), Rnd(0.014f, 0.022f), Autumn[dice.Next(Autumn.Length)] * Rnd(0.6f, 0.95f), 0f);
                    }
                    break;

                case "Twigs":
                    paint = lying;
                    for (int b = 0; b < 4; b++)
                    {
                        float turn = Rnd(0f, 3.14f), length = Rnd(0.22f, 0.6f);
                        Vector3 way = Round(turn), at = Round(Rnd(0f, 6.28f)) * Rnd(0f, 0.3f) + Vector3.up * 0.008f, aside = Round(turn + 1.57f);
                        Color stick = Color.Lerp(new Color(0.235f, 0.215f, 0.185f), new Color(0.29f, 0.25f, 0.2f), Rnd(0f, 1f)) * Rnd(0.75f, 1f);
                        shape.Tube(new[] { at, at + way * length * 0.4f + aside * 0.02f + Vector3.up * 0.014f, at + way * length * 0.75f - aside * 0.015f + Vector3.up * 0.01f, at + way * length }, new[] { 0.012f, 0.011f, 0.007f, 0.003f }, 4, (t, n) => stick, Bark);
                        if (b % 2 == 0) shape.Tube(new[] { at + way * length * 0.45f + Vector3.up * 0.012f, at + way * length * 0.62f + aside * length * 0.16f + Vector3.up * 0.04f, at + way * length * 0.75f + aside * length * 0.3f + Vector3.up * 0.03f }, new[] { 0.007f, 0.005f, 0.002f }, 3, (t, n) => stick, Bark);
                    }
                    break;

                // Thrown out of the shell holes.
                case "Clods":
                    paint = lying;
                    for (int l = 0; l < 7; l++)
                    {
                        float size = Rnd(0.022f, l == 0 ? 0.095f : 0.05f), turn = Rnd(0f, 6.28f);
                        Vector3 at = Round(Rnd(0f, 6.28f)) * Mathf.Sqrt(Rnd(0f, 1f)) * 0.5f;
                        Color earth = new Color(0.175f, 0.158f, 0.128f) * Rnd(0.85f, 1.2f);
                        var ring = Enumerable.Range(0, 6).Select(s => at + Round(turn + s * 1.047f) * size * Rnd(0.75f, 1.2f) - Vector3.up * size * 0.25f).ToArray();
                        var upper = Enumerable.Range(0, 6).Select(s => at + Round(turn + s * 1.047f + 0.3f) * size * Rnd(0.5f, 0.8f) + Vector3.up * size * Rnd(0.35f, 0.6f)).ToArray();
                        Vector3 top = at + Vector3.up * size * 0.75f;

                        for (int s = 0; s < 6; s++)
                        {
                            int t = (s + 1) % 6;
                            shape.Quad(ring[s], ring[t], upper[t], upper[s], (ring[s] + ring[t]) * 0.5f - at, earth * Rnd(0.85f, 1.05f), Stone, Vector3.up);
                            shape.Tri(upper[s], upper[t], top, Vector3.up, earth * Rnd(1f, 1.12f), Stone, Vector3.right);
                        }
                    }
                    break;
            }

            Make(name, name.StartsWith("Grass_") ? GrassFolder : Folder, paint, shape, false);
            log.Append(' ').Append(name).Append(' ').Append(shape.corners.Count / 3);
        }

        log.Append("\n  leaves:");
        foreach (string tree in Leafy) log.Append(' ').Append(Crown(tree, leaves));
        log.Append('\n');
    }

    private static GameObject Make(string name, string folder, Material paint, Shape shape, bool shadow)
    {
        string path = folder + "/" + name + ".prefab";
        Mesh mesh = Save(shape, name, folder + "/" + name + ".asset");
        var root = new GameObject(name);
        root.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer skin = root.AddComponent<MeshRenderer>();
        skin.sharedMaterial = paint;
        skin.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        GameObject made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return made;
    }

    // What the autumn has left on a tree: thin bunches at the ends of its branches. Its own
    // prefab, for the trees behind the lines (LastLeaves puts it on them).
    private static int Crown(string tree, Material paint)
    {
        GameObject bought = AssetDatabase.LoadAssetAtPath<GameObject>(Pack + tree + ".prefab");
        MeshFilter trunk = bought.GetComponentsInChildren<MeshFilter>().First(m => m.name.EndsWith("_LOD0"));
        int seed = System.Array.IndexOf(Trees, tree);
        Texture2D colours = Readable(trunk.GetComponent<Renderer>().sharedMaterial.mainTexture);
        List<Face> faces = FacesOf(trunk.sharedMesh, colours);
        Object.DestroyImmediate(colours);
        List<Face> perches = Perches(faces, 12, 2100 + seed);
        string name = "Leaves_" + tree.Substring(tree.Length - 2), path = Folder + "/" + name + ".prefab";
        var root = new GameObject(name);
        var levels = new List<LOD>();
        int most = 0;

        for (int level = 0; level < 2; level++)
        {
            var shape = new Shape();
            var dice = new System.Random(2500 + seed);
            float Rnd(float a, float b) => a + (float)dice.NextDouble() * (b - a);

            foreach (Face f in perches)
            {
                Vector3 out1 = (f.normal + Vector3.up * Rnd(0.1f, 0.7f)).normalized, aside = Vector3.Cross(out1, Vector3.up).normalized;
                Color main = Autumn[dice.Next(Autumn.Length)], stick = BarkBrown * 0.8f;
                stick.a = 1f;
                float length = Rnd(0.34f, 0.7f);
                List<Vector3> ends = Twig(shape, f.middle - f.normal * 0.02f, out1, aside, length, 0.015f, stick, dice, 4);
                Vector3 middle = ends.Aggregate(Vector3.zero, (sum, p) => sum + p) / ends.Count;

                foreach (Vector3 end in ends)
                {
                    int count = dice.Next(3, 7);

                    for (int l = 0; l < count; l++)
                    {
                        Vector3 at = end + new Vector3(Rnd(-1f, 1f), Rnd(-1f, 0.6f), Rnd(-1f, 1f)) * 0.055f, way = new Vector3(Rnd(-1f, 1f), Rnd(-1.1f, 0.3f), Rnd(-1f, 1f)).normalized;
                        Vector3 up = Vector3.ProjectOnPlane(Vector3.up + new Vector3(Rnd(-0.6f, 0.6f), 0f, Rnd(-0.6f, 0.6f)), way).normalized, off = (at - middle) / (length * 0.5f);
                        Color colour = Color.Lerp(main, Autumn[dice.Next(Autumn.Length)], Rnd(0f, 0.6f)) * Mathf.Lerp(0.72f, 1.12f, Mathf.InverseLerp(-0.8f, 0.8f, off.y + Rnd(-0.3f, 0.3f)));
                        float leaf = Rnd(0.05f, 0.085f) * (level == 0 ? 1f : 1.8f);
                        if (level == 1 && l > 0) continue;
                        Vector3 across = Vector3.Cross(way, up).normalized * leaf * 0.34f, belly = at + way * leaf * 0.45f + up * leaf * 0.1f, lit = (off * 0.6f + Vector3.up * 0.8f).normalized;
                        shape.Tri(at, belly - across, at + way * leaf, up, colour, Plain, way, 0.4f, 0.7f, 0.9f, lit);
                        shape.Tri(at, belly + across, at + way * leaf, up, colour * 0.92f, Plain, way, 0.4f, 0.7f, 0.9f, lit);
                    }
                }
            }

            var part = new GameObject(name + "_LOD" + level);
            part.transform.SetParent(root.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = Save(shape, part.name, Folder + "/" + name + ".asset");
            MeshRenderer skin = part.AddComponent<MeshRenderer>();
            skin.sharedMaterial = paint;
            skin.shadowCastingMode = level == 0 ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            levels.Add(new LOD(level == 0 ? 0.4f : 0.05f, new Renderer[] { skin }));
            if (level == 0) most = shape.corners.Count / 3;
        }

        LODGroup group = root.AddComponent<LODGroup>();
        group.SetLODs(levels.ToArray());
        group.RecalculateBounds();
        Falling(root.transform, faces, paint);
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);

        var whole = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Folder + "/" + tree + ".prefab"));
        var on = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), whole.transform);
        on.name = LastLeaves;
        PrefabUtility.SaveAsPrefabAsset(whole, Folder + "/" + tree + "_Leafy.prefab");
        Object.DestroyImmediate(whole);
        return most;
    }

    // One leaf every few seconds, off with the wind.
    private static void Falling(Transform crown, List<Face> faces, Material paint)
    {
        float high = faces.Max(f => f.middle.y);
        var shape = new Shape();
        Color brown = Color.white;
        shape.Tri(new Vector3(0f, 0f, -0.5f), new Vector3(-0.3f, 0.06f, -0.05f), new Vector3(0f, 0f, 0.5f), Vector3.up, brown, Plain, Vector3.forward);
        shape.Tri(new Vector3(0f, 0f, -0.5f), new Vector3(0.3f, 0.06f, -0.05f), new Vector3(0f, 0f, 0.5f), Vector3.up, brown * 0.9f, Plain, Vector3.forward);
        Mesh leaf = Save(shape, "Leaf", Folder + "/Leaf.asset");
        var go = new GameObject("Falling Leaves");
        go.transform.SetParent(crown, false);
        go.transform.localPosition = Vector3.up * high * 0.72f;
        ParticleSystem falls = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = falls.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.16f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new ParticleSystem.MinMaxGradient(Autumn[0].gamma, Autumn[1].gamma);    // turned to linear twice
        main.gravityModifier = 0f;
        main.maxParticles = 8;
        main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
        ParticleSystem.EmissionModule emission = falls.emission;
        emission.rateOverTime = 0.3f;
        ParticleSystem.ShapeModule from = falls.shape;
        from.shapeType = ParticleSystemShapeType.Box;
        from.scale = new Vector3(0.7f, high * 0.4f, 0.7f);
        ParticleSystem.VelocityOverLifetimeModule wind = falls.velocityOverLifetime;
        wind.enabled = true;
        wind.space = ParticleSystemSimulationSpace.World;
        wind.x = new ParticleSystem.MinMaxCurve(0.7f, 1.5f);
        wind.y = new ParticleSystem.MinMaxCurve(-0.85f, -0.55f);
        wind.z = new ParticleSystem.MinMaxCurve(0.3f, 0.9f);
        ParticleSystem.NoiseModule noise = falls.noise;
        noise.enabled = true;
        noise.strength = 0.7f;
        noise.frequency = 0.35f;
        noise.quality = ParticleSystemNoiseQuality.Low;
        ParticleSystem.RotationOverLifetimeModule turns = falls.rotationOverLifetime;
        turns.enabled = true;
        turns.separateAxes = true;
        turns.x = turns.y = turns.z = new ParticleSystem.MinMaxCurve(-2.4f, 2.4f);
        ParticleSystemRenderer drawn = go.GetComponent<ParticleSystemRenderer>();
        drawn.renderMode = ParticleSystemRenderMode.Mesh;
        drawn.mesh = leaf;
        drawn.enableGPUInstancing = false;      // the shader has it for meshes only
        drawn.alignment = ParticleSystemRenderSpace.World;
        drawn.sharedMaterial = paint;
        drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    private static void GroundPictures()
    {
        Sheet("on-the-ground", OnTheGround.Length, 420, 420, 1, (row, i) => (OnGround(OnTheGround[i]), size => new Bounds(new Vector3(size.center.x, size.center.y, size.center.z), Vector3.Max(size.size, Vector3.one * 0.5f)), 14f));

        Sheet("trees-leaves", Leafy.Length, 420, 760, 1, (row, i) => (Dressed(Leafy[i], true), size => size, 14f));
    }
}
