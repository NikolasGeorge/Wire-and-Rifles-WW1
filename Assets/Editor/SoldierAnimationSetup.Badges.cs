using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The Sentry's badges (the user's wish): Union Jack and Iron Cross painted on both shoulder plates and either side of the
// helmet, like the Medic's cross and a little larger. Raised ones in metal were too thick, the whole flag in its colours "too
// complete and complex looking": his choice is the jack in white strokes alone on the bare steel, old and worn.
public static partial class SoldierAnimationSetup
{
    // Years old: half way to the steel under it (fresh paint stood out too much for him).
    private static readonly Color PaintWhite = new Color(0.33f, 0.315f, 0.278f), PaintPale = new Color(0.27f, 0.272f, 0.252f), PaintBlack = new Color(0.076f, 0.081f, 0.084f);

    // Put on a side of the finished hat.
    private static void HatBadges(Facets f, Figure b, bool allied)
    {
        int own = b.Layers;
        b.PutOn(f);
        foreach (int side in Sides)
        {
            Vector3 from = new Vector3(0f, b.eyeY + (allied ? 0.1f : 0.08f), b.headZ), way = Way(side * 88f);
            if (!b.Feel(from + way * 0.4f, -way, 0.4f, out Vector3 at, out Vector3 normal)) continue;
            Badge(f, b, allied, at, (way + Vector3.up * (allied ? 0.28f : 0.42f)).normalized, Vector3.up);
        }
        b.Undress(own);
    }

    private static Facets ShoulderBadge(Facets f, Figure b, int side, bool allied)
    {
        Vector3 joint = b.upper[side].position, along = (b.lower[side].position - joint).normalized, outward = Vector3.ProjectOnPlane(Vector3.up, along).normalized;
        float arm = Vector3.Distance(joint, b.lower[side].position);
        int own = b.Layers;
        b.PutOn(f);
        Vector3 over = joint + along * 0.118f * arm;
        if (b.Feel(over + outward * 0.3f, -outward, 0.3f, out Vector3 at, out _)) Badge(f, b, allied, at, outward, -along);
        b.Undress(own);
        return f;
    }

    // Lies on what it is painted on: that is felt out and evened (a bowl, no facets or rivets of it).
    private static void Badge(Facets f, Figure b, bool allied, Vector3 at, Vector3 outward, Vector3 up)
    {
        up = Vector3.ProjectOnPlane(up, outward).normalized;
        Vector3 right = Vector3.Cross(up, outward), behind = at - outward * 0.1f;
        const float wide = 0.036f, tall = 0.024f, arm = 0.032f;
        float reachX = allied ? wide : arm, reachY = allied ? tall : arm;
        var felt = new List<(float x, float y, float z)>();
        for (int i = -4; i <= 4; i++) for (int j = -4; j <= 4; j++)
        {
            float x = i / 4f * reachX, y = j / 4f * reachY;
            Vector3 from = at + right * x + up * y + outward * 0.06f;
            if (b.Feel(from, -outward, 0.12f, out Vector3 hit, out _)) felt.Add((x, y, Vector3.Dot(hit - at, outward)));
        }

        float[] bowl = Bowl(felt);
        float Deep(float x, float y) => bowl[0] + bowl[1] * x + bowl[2] * y + bowl[3] * x * x + bowl[4] * x * y + bowl[5] * y * y;
        float clear = Mathf.Min(0.0016f, felt.Select(p => p.z - Deep(p.x, p.y)).OrderBy(z => z).ElementAt(felt.Count * 9 / 10));
        Vector3 On(Vector2 q, float lift) => at + right * q.x + up * q.y + outward * (Deep(q.x, q.y) + Mathf.Max(0f, clear) + lift);

        // How far within the paint a spot is, in metres; less than 0 = bare steel.
        float Jack(float x, float y)
        {
            const float half = 0.0052f, stripe = 0.0032f, open = 0.0021f;
            Vector2 way = new Vector2(wide, tall).normalized;
            x = Mathf.Abs(x);
            y = Mathf.Abs(y);
            float straight = Mathf.Max(half - x, half - y), slanting = Mathf.Min(stripe - Mathf.Abs(y * way.x - x * way.y), -straight - open);
            return Mathf.Min(Mathf.Max(straight, slanting), Mathf.Min(wide - x, tall - y));
        }

        // Its arms ever wider.
        float Cross(float x, float y)
        {
            float along = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)), beside = Mathf.Min(Mathf.Abs(x), Mathf.Abs(y)), v = Mathf.InverseLerp(0.0052f, arm - 0.0026f, along);
            return Mathf.Min(arm - 0.0026f - along, 0.0052f + 0.0136f * Mathf.Pow(v, 1.55f) - beside);
        }

        float seed = Mathf.Abs(at.x * 37f + at.y * 11f + at.z * 23f) % 50f + (at.x < 0f ? 60f : 0f);
        if (allied) Stencil(f, outward, On, new Vector2(reachX, reachY), 0.0015f, seed, 0f, arm, (PaintWhite, (x, y, _) => Jack(x, y), 1f));
        // Black with a pale edge.
        else Stencil(f, outward, On, new Vector2(reachX, reachY), 0.0015f, seed, 0f, arm, (PaintPale, (x, y, _) => Mathf.Min(Cross(x, y) + 0.0036f, 0.0008f - Cross(x, y)), 1f), (PaintBlack, (x, y, _) => Cross(x, y), 1.6f));
    }

    // Old paint, coat over coat. within: how far within the paint a spot is, in metres, less than 0 = bare steel (true: seen from
    // afar, no small things). It is worn away in patches, most of all at the edges and to one side; wear: how much more.
    private static void Stencil(Facets f, Vector3 outward, System.Func<Vector2, float, Vector3> on, Vector2 reach, float fine, float seed, float wear, float size, params (Color colour, System.Func<float, float, bool, float> within, float over)[] coats)
    {
        Vector2 lean = Quaternion.Euler(0f, 0f, seed * 97f) * Vector2.right;
        float Left(float x, float y, float within) => (0.62f * Mathf.PerlinNoise(seed + 20f + x * 120f, 30f + y * 120f) + 0.38f * Mathf.PerlinNoise(70f + x * 310f, seed + 80f + y * 310f)
            - 0.255f - wear - 0.055f * Vector2.Dot(lean, new Vector2(x, y)) / size - 0.075f * Mathf.Exp(-Mathf.Max(0f, within) / 0.0012f)) * 0.02f;

        foreach (var coat in coats) Cloths.Add(coat.colour);
        f.OnlyNear(() => Paint(f, fine, 0.0005f, false));
        f.OnlyAfar(g => Paint(g, 0.0032f, 0.0025f, true));

        void Paint(Facets g, float step, float lift, bool afar)
        {
            int across = Mathf.CeilToInt((reach.x + 0.004f) / step), down = Mathf.CeilToInt((reach.y + 0.004f) / step);
            foreach ((Color colour, System.Func<float, float, bool, float> within, float over) in coats)
            {
                var d = new float[across * 2 + 1, down * 2 + 1];
                for (int i = 0; i <= across * 2; i++) for (int j = 0; j <= down * 2; j++)
                {
                    float x = (i - across) * step, y = (j - down) * step, z = within(x, y, afar);
                    d[i, j] = afar || z <= 0f ? z : Mathf.Min(z, Left(x, y, z));
                }

                bool Full(int i, int j) => i < across * 2 && d[i, j] > 0f && d[i + 1, j] > 0f && d[i + 1, j + 1] > 0f && d[i, j + 1] > 0f;
                Vector2 Corner(int i, int j) => new Vector2(i - across, j - down) * step;
                for (int j = 0; j < down * 2; j++) for (int i = 0; i < across * 2; i++)
                {
                    // All painted: several in one.
                    int long1 = 0;
                    while (long1 < 5 && Full(i + long1, j)) long1++;
                    if (long1 > 0)
                    {
                        g.Spot(colour, outward, new[] { on(Corner(i, j), lift * over), on(Corner(i + long1, j), lift * over), on(Corner(i + long1, j + 1), lift * over), on(Corner(i, j + 1), lift * over) });
                        i += long1 - 1;
                        continue;
                    }

                    // What of this little square is painted.
                    var at = new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1) };
                    if (at.All(c => d[c.Item1, c.Item2] <= 0f)) continue;
                    var left = new List<Vector3>();
                    for (int k = 0; k < 4; k++)
                    {
                        ((int, int) a, (int, int) c) = (at[k], at[(k + 1) % 4]);
                        float own = d[a.Item1, a.Item2], next = d[c.Item1, c.Item2];
                        if (own > 0f) left.Add(on(Corner(a.Item1, a.Item2), lift * over));
                        if (own > 0f != next > 0f) left.Add(on(Vector2.Lerp(Corner(a.Item1, a.Item2), Corner(c.Item1, c.Item2), own / (own - next)), lift * over));
                    }
                    if (left.Count == 3) left.Add(left[2]);
                    if (left.Count == 5) left.Add(left[4]);
                    if (left.Count > 3) g.Spot(colour, outward, left.ToArray());
                }
            }
        }
    }

    // ---- On the front of the Raiders' helmets ----

    // Painted pictures (the user's wish; flat shapes in few colours were "too cartoony"): the Imperial hussars' skull for the
    // German, a maple leaf after the Canadian Corps for the British one. Drawn by tools/Badges (node); the ones in the game lie in
    // BadgeFolder, helmet-badges.png shows the takes in Builds/badges by number.
    private const string BadgeFolder = "Assets/Data/Weapons/Badges";

    private static string BadgeOf(bool allied) => BadgeFolder + (allied ? "/Maple Leaf.png" : "/Totenkopf.png");

    // over: how high over the brow it begins; the straps go to either side of it.
    private static void HelmetBadge(Facets f, Figure b, string picture, float low)
    {
        const float wide = 0.092f, tall = wide * 272f / 320f;
        int own = b.Layers;
        b.PutOn(f);
        b.Feel(new Vector3(0f, low + tall * 0.47f, 1f), Vector3.back, 1f, out Vector3 at, out _);
        Vector3 outward = new Vector3(0f, 0.36f, 1f).normalized, up = Vector3.ProjectOnPlane(Vector3.up, outward).normalized;
        Vector3 On(float u, float v, float lift)
        {
            Vector3 on = at + Vector3.left * (u - 0.5f) * wide + up * (v - 0.5f) * tall;
            return (b.Feel(on + outward * 0.08f, -outward, 0.2f, out Vector3 hit, out _) ? hit : on) + outward * lift;
        }

        Color key = Facets.PictureKey(picture);
        f.OnlyNear(() => f.Picture(key, 18, 15, (u, v) => On(u, v, 0.0008f), outward));
        f.OnlyAfar(g => g.Picture(key, 6, 5, (u, v) => On(u, v, 0.0045f), outward));
        b.Undress(own);
    }

    private sealed partial class Facets
    {
        // Paint with a picture on it goes by a colour that is none: its number below nothing.
        private static readonly List<string> pictures = new List<string>();
        private readonly Dictionary<int, Vector2> pictured = new Dictionary<int, Vector2>();

        public static Color PictureKey(string file)
        {
            if (!pictures.Contains(file)) pictures.Add(file);
            return new Color(-1f - pictures.IndexOf(file), 0f, 0f);
        }

        // Laid on something: at gives the place of every spot of it, from its left lower corner.
        public void Picture(Color key, int across, int down, System.Func<float, float, Vector3> at, Vector3 outward)
        {
            var on = new Vector3[across + 1, down + 1];
            for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) on[i, j] = at(i / (float)across, j / (float)down);
            for (int i = 0; i < across; i++) for (int j = 0; j < down; j++)
            {
                var corners = new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1) };
                Vector3 P(int k) => on[corners[k].Item1, corners[k].Item2];
                if (Vector3.Dot(Vector3.Cross(P(1) - P(0), P(2) - P(0)), outward) < 0f) System.Array.Reverse(corners);
                int from = points.Count;
                Quad(key, P(0), P(1), P(2), P(3));
                for (int k = 0; k < 4; k++) pictured[from + k] = new Vector2(corners[k].Item1 / (float)across, corners[k].Item2 / (float)down);
            }
        }

        private void Pictured(Mesh mesh)
        {
            if (pictured.Count > 0) mesh.uv = Enumerable.Range(0, points.Count).Select(i => pictured.TryGetValue(i, out Vector2 uv) ? uv : Vector2.zero).ToArray();
        }

        private static Material PicturePaint(string file)
        {
            string path = Path.ChangeExtension(file, ".mat");
            bool kept = file.StartsWith("Assets/");
            Material paint = kept ? AssetDatabase.LoadAssetAtPath<Material>(path) : null;
            if (paint != null) return paint;
            Texture2D picture;

            if (kept)
            {
                var import = (TextureImporter)AssetImporter.GetAtPath(file);
                import.alphaIsTransparency = true;
                import.npotScale = TextureImporterNPOTScale.None;
                import.mipMapsPreserveCoverage = true;
                import.alphaTestReferenceValue = 0.5f;
                import.wrapMode = TextureWrapMode.Clamp;
                import.anisoLevel = 4;
                import.textureCompression = TextureImporterCompression.CompressedHQ;
                import.SaveAndReimport();
                picture = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            }
            else
            {
                picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
                picture.LoadImage(File.ReadAllBytes(file));
            }

            // Where there is no paint one looks through it. Years old: not as white as it was.
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.8f, 0.8f, 0.8f), renderQueue = 2450 };
            paint.SetTexture("_BaseMap", picture);
            paint.SetFloat("_AlphaClip", 1f);
            paint.SetFloat("_Cutoff", 0.5f);
            paint.EnableKeyword("_ALPHATEST_ON");
            paint.SetOverrideTag("RenderType", "TransparentCutout");
            paint.SetFloat("_Metallic", 0f);
            paint.SetFloat("_Smoothness", 0.15f);
            if (kept) AssetDatabase.CreateAsset(paint, path);
            return paint;
        }
    }

    // z = a + bx + cy + dx2 + exy + fy2 through these, as near as can be.
    private static float[] Bowl(List<(float x, float y, float z)> through)
    {
        const float to = 100f; // in centimetres, or the numbers are too small
        var m = new double[6, 7];
        foreach ((float x, float y, float z) in through)
        {
            double px = x * to, py = y * to;
            double[] t = { 1d, px, py, px * px, px * py, py * py };
            for (int i = 0; i < 6; i++) { for (int j = 0; j < 6; j++) m[i, j] += t[i] * t[j]; m[i, 6] += t[i] * z; }
        }

        for (int i = 0; i < 6; i++)
        {
            m[i, i] += 1e-9;
            for (int r = 0; r < 6; r++)
            {
                if (r == i) continue;
                double by = m[r, i] / m[i, i];
                for (int c = i; c < 7; c++) m[r, c] -= by * m[i, c];
            }
        }

        double Of(int i) => m[i, 6] / m[i, i];
        return new[] { (float)Of(0), (float)(Of(1) * to), (float)(Of(2) * to), (float)(Of(3) * to * to), (float)(Of(4) * to * to), (float)(Of(5) * to * to) };
    }

    // helmet-badges.png: the skulls in Builds/badges by number across, each from the front and whole with his gun.
    public static void HelmetBadgesFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Helmet badges]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(34f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        (Vector3 from, Vector3 at)[] views = { (new Vector3(0.11f, 1.76f, 0.56f), new Vector3(0.05f, 1.7f, 0.1f)), (new Vector3(-0.3f, 1.55f, 1.9f), new Vector3(0f, 1.3f, 0f)) };
        const int six = 6;
        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[six * views.Length];

        for (int s = 0; s < 1; s++)
        {
            const bool allied = false;
            const int side = 1;
            const string body = CentralSoldier;
            const Team team = Team.CentralPowers;
            SoldierKit.Item[] before = kit.sides[side].elites, own = before.Where(e => e.elite == EliteKind.TrenchRaider && e.name != "Skull Cap").ToArray();
            Object.DestroyImmediate(Soldier.Spawn(body, controller, avatar, log).root);
            GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(body));
            rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(k => k.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            var b = new Figure(rest, animator, kit.sides[side], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);
            (Color steel, Color worn) = RaiderSteel(allied);

            SoldierKit.Item[][] looks = Enumerable.Range(1, six).Select(n =>
            {
                Facets piece = SkullCap(b, steel, worn, allied, "Builds/badges/Totenkopf-" + n + ".png");
                if (n == 1) log.AppendFormat("  {0}: {1} triangles, afar {2}\n", team, piece.Triangles, piece.FromAfar().Triangles);
                GameObject shown = piece.In(b.helmet.worldToLocalMatrix).Show("Skull Cap");
                shown.transform.position = Vector3.down * 500f;
                return own.Prepend(new SoldierKit.Item { name = "Skull Cap", prefab = shown, elite = EliteKind.TrenchRaider, bone = HumanBodyBones.Head, place = SoldierKit.Place.ForHelmet, classes = new PlayerClass[0], hides = Hidden("Skull Cap") }).ToArray();
            }).ToArray();
            b.Undress(0);
            Object.DestroyImmediate(rest);

            for (int view = 0; view < views.Length; view++)
            for (int n = 0; n < six; n++)
            {
                kit.sides[side].elites = looks[n];
                Soldier man = Soldier.Spawn(body, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Assault, 11, true), man.driver);
                SoldierKit.FitMask(man.root, helmet, team, man.root, () => false);
                SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.TrenchRaider, man.driver);
                bool armed = view == 1;
                if (armed) man.driver.SetPrimary(visuals.GetWorld(EliteRules.Gun(EliteRules.Get(EliteKind.TrenchRaider), team) ?? WeaponId.Sturmgewehr, team));
                foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
                Vector3 at = new Vector3(n * 40f + view * 11f, 0f, s * 600f + view * 200f + n * 30f), from = views[view].from, aim = views[view].at;
                shots[(s * views.Length + view) * six + n] = (() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, armed ? HeldStance.Rifle : HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + aim));
            }

            kit.sides[side].elites = before;
        }

        Sheet("Builds/soldier-shots", "helmet-badges", six, shots);
        Sheet("Builds/soldier-shots", "helmet-badges", six, shots);
        Debug.Log(log.ToString());
        Finished();
    }
}
