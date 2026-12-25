using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The Flame Trooper's head, after a picture of the user's (Battlefield 1's own): a leather
// hood in place of the helmet, leather over his face (brown for the Allies, grey for the Central
// Powers, the user's wish), two big slanted glasses in riveted
// brass that go round to his temples, a steel tube down his nose into a round breathing piece
// with a valve on either side, a ribbed hose. No glowing eyes (he hated them): the light
// slides over the glass. gasmasks.png shows him from six sides (GasMasksFromCommandLine).
public static partial class SoldierAnimationSetup
{
    private static readonly Color Oxblood = new Color(0.27f, 0.112f, 0.078f), BlackLeather = new Color(0.088f, 0.08f, 0.076f), OldBrass = new Color(0.42f, 0.325f, 0.175f), Bright = new Color(0.44f, 0.455f, 0.46f);

    private static Facets BurnerMask(Figure b, bool allied)
    {
        var f = new Facets();
        Color hide = allied ? new Color(0.262f, 0.172f, 0.102f) : new Color(0.212f, 0.22f, 0.224f);
        const float half = 116f, low = -0.128f, high = 0.066f;
        System.Func<float, float, Vector3> face = FaceOf(b, half, low, high, 0.0085f, 4);
        System.Func<float, float> size = HeadSize(b, 0f);
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        Vector3 behind = middle + Vector3.down * 0.02f;

        // The leather, cut back under his jaw; it goes on under the hood.
        float Low(float turn) => Mathf.Lerp(low, -0.07f, Mathf.Pow(Mathf.Abs(turn) / half, 3f));
        Vector3 At(float u, float v) => face(u * half, Mathf.Lerp(Low(u * half), high, v)) + Way(u * half) * 0.0022f * Mathf.Sin(v * 15f + Mathf.Abs(u) * 9f) * Mathf.Clamp01(1.2f - v * 2f);
        f.Sheet(hide, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 30, 15, 0.0045f, behind);
        f.Sweep(Leather, 6, 1f, Vector3.up, false, Enumerable.Range(0, 25).Select(i => (At(-1f + i / 12f, 0f), 0.0044f, 0.0044f)).ToArray());
        // Seams from the breathing piece out over his cheeks.
        foreach (int s in Sides) f.Sweep(hide, 6, 0.8f, Vector3.forward, false, Enumerable.Range(0, 8).Select(i => (face(s * Mathf.Lerp(20f, 78f, i / 7f), Mathf.Lerp(-0.098f, -0.064f, i / 7f)) + Way(s * 40f) * 0.001f, 0.0026f, 0.0034f)).ToArray());

        // ---- The glasses: high towards his temples, low at the nose ----
        Vector3 On(float turn, float up, float off) => middle + Vector3.up * up + Way(turn) * (Mathf.Max(size(turn) + 0.0135f, Vector3.Distance(middle + Vector3.up * up, face(turn, up)) + 0.003f) + off);

        foreach (int s in Sides)
        {
            Vector2[] corners = { new Vector2(8f, 0.0265f), new Vector2(62f, 0.0315f), new Vector2(58f, -0.0415f), new Vector2(10.5f, -0.0135f) }; // turn, height
            Vector2 Inside(float u, float v) => Vector2.Lerp(Vector2.Lerp(corners[3], corners[2], u), Vector2.Lerp(corners[0], corners[1], u), v);
            f.Sheet(LensOf(allied), (u, v) => { Vector2 p = Inside(u, v); return On(s * p.x, p.y, 0.001f); }, new Vector2(0.02f, 0.98f), new Vector2(0.03f, 0.97f), 9, 4, 0.003f, behind);

            // Its frame, the corners rounded, riveted all the way round.
            var edge = new List<Vector2>();
            for (int c = 0; c < 4; c++)
            {
                Vector2 at = corners[c], from = Vector2.Lerp(at, corners[(c + 3) % 4], c % 2 == 0 ? 0.24f : 0.12f), to = Vector2.Lerp(at, corners[(c + 1) % 4], c % 2 == 0 ? 0.12f : 0.24f);
                for (int i = 0; i <= 3; i++) { float k = i / 3f; edge.Add(Vector2.Lerp(Vector2.Lerp(from, at, k), Vector2.Lerp(at, to, k), k)); }
                Vector2 next = Vector2.Lerp(corners[(c + 1) % 4], at, (c + 1) % 2 == 0 ? 0.24f : 0.12f);
                for (int i = 1; i < 4; i++) edge.Add(Vector2.Lerp(to, next, i / 4f));
            }
            f.Band(OldBrass, 0.0102f, 0.0042f, true, 0.003f, 1, edge.Select(p => (On(s * p.x, p.y, 0f), Way(s * p.x))).ToArray());
            f.Band(BlackLeather, 0.018f, 0.003f, true, 0.0002f, 1, edge.Select(p => (On(s * p.x, p.y, 0f), Way(s * p.x))).ToArray());
            for (int i = 0; i < edge.Count; i += 2) f.Rivet(Steel, On(s * edge[i].x, edge[i].y, 0.0072f), Way(s * edge[i].x), 0.0024f);
            // A thin plate folded over the upper edge.
            f.Band(Bright, 0.0075f, 0.0034f, false, 0.0072f, 1, Enumerable.Range(0, 7).Select(i => { Vector2 p = Inside(0.34f + i * 0.095f, 1f); return (On(s * p.x, p.y + 0.0035f, 0f), Way(s * p.x)); }).ToArray());
        }

        // ---- The breathing piece ----
        Vector3 mouth = face(0f, -0.077f) + Vector3.forward * 0.006f, ahead = new Vector3(0f, -0.14f, 1f).normalized, over = Vector3.Cross(Vector3.left, ahead).normalized;
        if (over.y < 0f) over = -over;
        Vector3 M(float x, float y, float z) => mouth + Vector3.right * x + over * y + ahead * z;
        f.Lathe(BlackLeather, mouth - ahead * 0.016f, ahead, 24, (0f, 0.046f), (0.012f, 0.0445f), (0.018f, 0.0395f));
        f.Lathe(Steel, mouth, ahead, 26, (0f, 0.0375f), (0.007f, 0.0385f), (0.017f, 0.0375f), (0.027f, 0.0325f), (0.0345f, 0.0235f), (0.038f, 0.0115f), (0.0388f, 0f));
        f.Ring(OldBrass, M(0f, 0f, 0.0075f), ahead, 0.0388f, 0.003f, 26, 7);
        // A bright half shell on either side of it, and the bar down the middle.
        foreach (int s in Sides)
            f.Sheet(Bright, (u, v) => { float a = Mathf.Lerp(38f, 142f, u) * Mathf.Deg2Rad, r = Mathf.Lerp(0.0405f, 0.0245f, v); return M(s * Mathf.Sin(a) * r, Mathf.Cos(a) * r, Mathf.Lerp(0.0105f, 0.0355f, Mathf.Pow(v, 0.72f))); }, new Vector2(0f, 1f), new Vector2(0f, 1f), 11, 4, 0.0036f, M(0f, 0f, -0.01f));
        f.Sweep(OldBrass, 10, 0.5f, ahead, false, (M(0f, 0.037f, 0.016f), 0.0068f, 0.005f), (M(0f, 0.024f, 0.036f), 0.0075f, 0.0058f), (M(0f, 0f, 0.0415f), 0.0078f, 0.006f), (M(0f, -0.024f, 0.036f), 0.0075f, 0.0058f), (M(0f, -0.038f, 0.017f), 0.0068f, 0.005f));
        foreach (float y in new[] { 0.017f, -0.017f }) f.Screw(Bright, M(0f, y, 0.0452f), ahead, 0.0042f, y * 900f);

        // Up his nose between the glasses: a round-headed tube.
        Vector3 nose = face(0f, -0.004f) + Vector3.forward * 0.004f, foot = M(0f, 0.031f, 0.014f), rise = (nose - foot).normalized;
        f.Lathe(Bright, foot, rise, 18, (0f, 0.0118f), (0.006f, 0.0118f), (0.008f, 0.0102f), (Vector3.Distance(foot, nose) - 0.006f, 0.0102f), (Vector3.Distance(foot, nose), 0.0085f), (Vector3.Distance(foot, nose) + 0.005f, 0.0045f), (Vector3.Distance(foot, nose) + 0.0062f, 0f));
        f.Ring(OldBrass, foot + rise * 0.0065f, rise, 0.0118f, 0.0018f, 18, 5);

        // His right: a leather horn that tapers off. His left: a pipe with an elbow, up.
        f.Lathe(OldBrass, M(0.03f, -0.018f, 0.012f), new Vector3(0.92f, -0.3f, 0.25f).normalized, 14, (0f, 0.0128f), (0.014f, 0.0128f), (0.016f, 0.0112f), (0.019f, 0.0112f));
        Vector3[] horn = { M(0.043f, -0.022f, 0.0155f), M(0.066f, -0.032f, 0.012f), M(0.089f, -0.034f, -0.002f), M(0.108f, -0.026f, -0.022f) };
        f.Sweep(BlackLeather, 12, 1f, Vector3.up, false, (horn[0], 0.0112f, 0.0112f), (horn[1], 0.0108f, 0.0105f), (horn[2], 0.0082f, 0.0078f), (horn[3], 0.0036f, 0.0034f));
        f.Lathe(OldBrass, M(-0.03f, -0.013f, 0.012f), new Vector3(-0.96f, 0.1f, 0.2f).normalized, 14, (0f, 0.0132f), (0.013f, 0.0132f), (0.015f, 0.0118f), (0.018f, 0.0118f));
        f.Hose(Steel, 0.0108f, 14, 6, M(-0.044f, -0.0115f, 0.015f), M(-0.066f, -0.006f, 0.011f), M(-0.087f, 0.004f, -0.006f), M(-0.094f, 0.0165f, -0.026f));
        f.Ring(Bright, M(-0.056f, -0.0085f, 0.0152f), new Vector3(-0.95f, 0.25f, 0f).normalized, 0.0112f, 0.002f, 14, 5);
        f.Ball(Steel, M(-0.0942f, 0.0172f, -0.0265f), 0.0131f, 14);
        f.Hose(Steel, 0.0104f, 14, 4, M(-0.0942f, 0.0172f, -0.0265f), M(-0.0925f, 0.031f, -0.036f), M(-0.088f, 0.041f, -0.053f));

        // Below: a short drain pipe, and the hose, down over his right breast.
        f.Lathe(Bright, M(-0.0145f, -0.03f, 0.014f), (Vector3.down + ahead * 0.12f).normalized, 12, (0f, 0.0062f), (0.026f, 0.0062f), (0.027f, 0.0072f), (0.032f, 0.0072f), (0.032f, 0.0045f));
        f.Lathe(OldBrass, M(0.004f, -0.027f, 0.012f), (Vector3.down + ahead * 0.2f).normalized, 16, (0f, 0.0158f), (0.013f, 0.0158f), (0.015f, 0.0178f), (0.022f, 0.0178f), (0.024f, 0.0155f));
        Vector3 start = M(0.004f, -0.045f, 0.0155f);
        float Out(float x, float y) => b.Front(x, y).at.z;
        Vector3[] line = { start, start + new Vector3(0.006f, -0.032f, 0.008f), new Vector3(0.036f, b.neckY - 0.075f, Mathf.Max(start.z - 0.004f, Out(0.036f, b.neckY - 0.075f) + 0.04f)), new Vector3(0.068f, b.neckY - 0.15f, Out(0.068f, b.neckY - 0.15f) + 0.036f), new Vector3(0.094f, b.neckY - 0.205f, Out(0.094f, b.neckY - 0.205f) + 0.006f) };
        f.Hose(BlackLeather, 0.0132f, 14, 7, line);
        f.Coil(new Color(0.15f, 0.137f, 0.128f), 0.0142f, 0.0044f, 0.0098f, line);

        // Straps from the breathing piece round behind him, steel at the ends.
        foreach (int s in Sides)
        {
            float Up(float turn) => Mathf.Lerp(-0.064f, -0.057f, Mathf.InverseLerp(24f, 100f, turn));
            f.Band(Leather, 0.0165f, 0.0034f, false, 0.0085f, 2, Enumerable.Range(0, 7).Select(i => { float turn = 24f + i * 13f; return (face(s * turn, Up(turn)), Way(s * turn)); }).ToArray());
            f.Band(Bright, 0.0135f, 0.0028f, false, 0.0118f, 1, Enumerable.Range(0, 4).Select(i => { float turn = 25f + i * 7f; return (face(s * turn, Up(turn)), Way(s * turn)); }).ToArray());
            foreach (float turn in new[] { 28f, 43f }) f.Rivet(Steel, face(s * turn, Up(turn)) + Way(s * turn) * 0.0144f, Way(s * turn), 0.003f);
        }

        return f;
    }

    // Soft leather over all of his head, close round his face and shut under the chin, a thick
    // black roll over his brow. In the helmet's place: it comes off like one.
    private static Facets BurnerHood(Figure b, Color hide, Color seam)
    {
        Cloths.Add(hide); // worn dull
        var f = new Facets();
        System.Func<float, float> size = HeadSize(b, 0.0195f);
        float brow = b.eyeY + 0.044f, crown = b.headTop + 0.013f - brow, low = b.neckY - 0.014f;
        var axis = new Vector3(0f, 0f, b.headZ);
        Vector3 behind = axis + Vector3.up * brow;
        System.Func<float, float, float> far = Even(28, 10, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(low, brow, v), Way(u * 180f), 0.055f, 0.13f), true, true, 3);
        // Creases, never the same on both sides; none where the seams hold it.
        float Crease(float turn, float y) => (0.0016f * Mathf.Sin(turn * 0.11f + y * 60f) + 0.0011f * Mathf.Sin(turn * 0.23f - y * 95f + 1f)) * (1f - Mathf.Pow(Mathf.Abs(Mathf.Cos(turn * Mathf.Deg2Rad * 2f)), 8f));

        Vector3 Top(float turn, float v)
        {
            float rise = Mathf.Lerp(90f, 0f, v) * Mathf.Deg2Rad, y = brow + crown * Power(Mathf.Sin(rise), 0.95f);
            return axis + Way(turn) * ((size(turn) + Crease(turn, y) * Mathf.Cos(rise)) * Power(Mathf.Cos(rise), 0.84f)) + Vector3.up * y;
        }

        // How far round it is open at this height: past his temples, then in under the jaw.
        float Open(float y) { float h = y - b.eyeY; return h > -0.045f ? 69f : Mathf.Lerp(69f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.045f, -0.152f, h))); }
        Vector3 Side(float u, float v)
        {
            float y = Mathf.Lerp(brow + 0.002f, low, v), turn = 180f + u * (180f - Open(y)), loose = Mathf.SmoothStep(0f, 1f, v * 1.7f);
            float r = Mathf.Lerp(size(turn), far(Mathf.DeltaAngle(0f, turn) / 180f, 1f - v) + 0.0115f, loose);
            return axis + Way(turn) * (r + Crease(turn, y) * 1.4f + 0.0034f * Mathf.Sin(v * 19f + turn * 0.05f) * loose * v) + Vector3.up * y;
        }

        f.Sheet(hide, (u, v) => Top(u * 180f, v), new Vector2(-1f, 1f), new Vector2(0.004f, 1f), 44, 12, 0.004f, behind);
        f.Sheet(hide, Side, new Vector2(-1f, 1f), new Vector2(0f, 1f), 44, 14, 0.004f, behind + Vector3.down * 0.06f);
        // Seams fore and aft and from ear to ear, half sunk in; a hem round his face.
        foreach (float turn in new[] { 0f, 90f }) f.Sweep(seam, 6, 0.7f, Way(turn + 90f), false, Enumerable.Range(0, 23).Select(i => { float v = i / 11f - 1f; Vector3 at = Top(v < 0f ? turn : turn + 180f, Mathf.Max(0.02f, Mathf.Abs(v))); return (at - (at - behind).normalized * 0.0004f, 0.0024f, 0.003f); }).ToArray());
        foreach (int s in Sides) f.Sweep(seam, 6, 1f, Vector3.up, false, Enumerable.Range(0, 15).Select(i => (Side(s, i / 14f), 0.0036f, 0.0036f)).ToArray());

        // The roll: from under one ear over his brow to the other.
        var roll = new List<(Vector3 at, float wide, float high)>();
        for (int i = 0; i <= 24; i++)
        {
            float turn = -74f + i * 74f / 12f, k = Mathf.Abs(turn) / 74f, y = Mathf.Lerp(brow + 0.004f, b.eyeY - 0.05f, Mathf.Pow(k, 4f)), thick = Mathf.Lerp(0.0122f, 0.0058f, Mathf.Pow(k, 2f));
            float r = y > brow ? size(turn) : Mathf.Lerp(size(turn), far(turn / 180f, Mathf.InverseLerp(low, brow, y)) + 0.0115f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(brow, low, y) * 1.7f));
            roll.Add((axis + Way(turn) * (r + 0.0035f) + Vector3.up * y, thick, thick * 0.8f));
        }
        f.Sweep(BlackLeather, 10, 0.8f, Vector3.up, false, roll.ToArray());
        return f;
    }

    // gasmasks.png: FireLooks by number: before, behind, sprinting, crouched, close.
    public static void GasMasksFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Gas masks]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        var looks = new SoldierKit.Item[2, FireLooks.Length][];
        SoldierKit.Item[][] before = kit.sides.Select(s => s.elites).ToArray();

        for (int side = 0; side < 2; side++)
        {
            string soldier = side == 0 ? AlliedSoldier : CentralSoldier;
            Soldier still = Soldier.Spawn(soldier, controller, avatar, log);
            Object.DestroyImmediate(still.root);
            GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(soldier));
            rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            System.Action up = ArmsDown(animator);
            var b = new Figure(rest, animator, kit.sides[side], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);

            SoldierKit.Item Made(string name, Facets shape, Transform to, SoldierKit.Place place)
            {
                log.AppendFormat("  {0}: {1} triangles\n", name, shape.Triangles);
                GameObject shown = shape.In(to.worldToLocalMatrix).Show(name);
                shown.transform.position = Vector3.down * 500f;
                return new SoldierKit.Item { name = name, prefab = shown, elite = EliteKind.FlameTrooper, bone = HumanBodyBones.Head, place = place };
            }

            SoldierKit.Item mask = Made("Burner Mask", BurnerMask(b, side == 0), b.head, SoldierKit.Place.ForMask);

            for (int look = 0; look < FireLooks.Length; look++)
            {
                (Facets cloak, Facets hood) = FireClothes(b, look, side == 0);
                GameObject worn = CloakPrefab(cloak, "Fire Cloak", null, b, animator, FireLooks[look].hem);
                worn.transform.position = Vector3.down * 500f;
                log.AppendFormat("  {0}: cloak {1} triangles\n", FireLooks[look].name, cloak.Triangles);
                looks[side, look] = new[] { mask, Made("Fire Hood", hood, b.helmet, SoldierKit.Place.ForHelmet), new SoldierKit.Item { name = "Fire Cloak", prefab = worn, elite = EliteKind.FlameTrooper, bone = HumanBodyBones.Hips } };
            }

            up();
            b.Undress(0);
            Object.DestroyImmediate(rest);
        }

        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        // from, at, how fast ahead, crouched
        (Vector3 from, float high, float run, float crouch)[] views = { (new Vector3(0.95f, 1.55f, 2.5f), 0.95f, 0f, 0f), (new Vector3(-1.1f, 1.6f, -2.45f), 0.95f, 0f, 0f), (new Vector3(2.7f, 1.4f, -0.7f), 0.95f, 6f, 0f), (new Vector3(-2.2f, 1.3f, -1.5f), 0.7f, 0f, 1f), (new Vector3(0.55f, 1.62f, 1.05f), 1.45f, 0f, 0f) };

        for (int row = 0; row < views.Length; row++)
        for (int i = 0; i < FireLooks.Length; i++)
        {
            int side = row % 2;
            Team team = side == 0 ? Team.AlliedPowers : Team.CentralPowers;
            kit.sides[side].elites = before[side].Where(e => !e.name.StartsWith("Burner") && !e.name.StartsWith("Fire ")).Concat(looks[side, i]).ToArray();
            Soldier man = Soldier.Spawn(side == 0 ? AlliedSoldier : CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Engineer, 7, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => true);
            SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.FlameTrooper, man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(true);
            face.Settle();
            var view = views[row];
            bool close = row == views.Length - 1;
            if (!close) man.driver.SetPrimary(visuals.GetWorld(WeaponId.Flamethrower, team));
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            WornCloak cloak = man.root.GetComponentInChildren<WornCloak>();
            Vector3 at = new Vector3(i * 40f, 0f, row * 70f);
            shots.Add((() => { man.Pose(new Vector2(0f, view.run), false, view.crouch, 0f, null, 0f, close ? HeldStance.Pistol : HeldStance.Rifle, 1); cloak.Settle(Vector3.forward * view.run, 0f); man.root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, view.from.z < 0f ? 180f : 0f, 0f)); },
                () => (at + (view.from.z < 0f ? new Vector3(-view.from.x, view.from.y, -view.from.z) : view.from), at + Vector3.up * view.high)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "gasmasks", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "gasmasks", 6, shots.ToArray());

        // Where it could go wrong: aiming, throwing, on the run, falling.
        kit.sides[0].elites = before[0].Where(e => !e.name.StartsWith("Burner") && !e.name.StartsWith("Fire ")).Concat(looks[0, FireLook]).ToArray();
        var hard = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int i = 0; i < 12; i++)
        {
            Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, Team.AlliedPowers, SoldierLookRules.Get(PlayerClass.Engineer, 7, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.AlliedPowers, man.root, () => true);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.AlliedPowers, EliteKind.FlameTrooper, man.driver);
            man.root.GetComponent<WornMask>().mask.SetActive(true);
            man.root.GetComponent<WornMask>().Settle();
            man.driver.SetPrimary(visuals.GetWorld(WeaponId.Flamethrower, Team.AlliedPowers));
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            WornCloak cloak = man.root.GetComponentInChildren<WornCloak>();
            int n = i % 6;
            bool behind = i >= 6;
            Vector3 at = new Vector3(i * 40f, 0f, 700f);
            hard.Add((() =>
            {
                if (n == 0) man.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle);
                else if (n == 1) man.Pose(Vector2.zero, false, 0f, 0f, "Throw", 0.45f, HeldStance.Grenade, 2);
                else if (n == 2) man.Pose(new Vector2(0f, 3f), true, 0f, 0f, null, 0f, HeldStance.Rifle);
                else man.PoseFall("Fall" + (n - 2), 1f);
                cloak.Settle(n == 2 ? Vector3.forward * 3f : Vector3.zero, 0f);
                man.root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, behind ? 180f : 0f, 0f));
            }, () => (at + (n < 3 ? new Vector3(1.3f, 1.55f, 2.4f) : new Vector3(1.6f, 1.9f, 2.3f)), at + Vector3.up * (n < 3 ? 0.95f : 0.25f))));
        }

        Sheet("Builds/soldier-shots", "cloak-hard", 6, hard.ToArray());
        Sheet("Builds/soldier-shots", "cloak-hard", 6, hard.ToArray());
        for (int n = 0; n < 2; n++) kit.sides[n].elites = before[n];
        Debug.Log(log.ToString());
        Finished();
    }
}
