using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The British elite Officer as a whole: his service dress (ServiceDress.cs) and what makes a
// powerful gentleman of him: a monocle and a slouch hat (SlouchHat.cs; the other looks have
// gold on the cap). He had a greatcoat over his shoulders for a while: too much like the
// Flame Trooper's cloak (the user).
// officers.png shows GentlemanLooks by number; GentlemanLook = the one in the game.
public static partial class SoldierAnimationSetup
{
    private const int GentlemanLook = 3;
    private const float CoatHem = 0.5f;

    private static readonly (string name, int face, bool monocle, bool gold, bool cape, bool coat)[] GentlemanLooks =
    {
        ("Plain", ClippedKind, false, false, false, false),
        ("Kitchener, gold peak", KitchenerKind, false, true, false, false),
        ("Monocle", HandlebarKind, true, true, false, false),
        ("Slouch hat, monocle", KitchenerKind, true, true, false, false),
        ("Greatcoat", KitchenerKind, false, true, false, true),
        ("Cape", KitchenerKind, false, true, true, false),
    };

    private static readonly Color CoatCloth = new Color(0.376f, 0.309f, 0.216f), CoatSeam = new Color(0.25f, 0.202f, 0.138f), CoatLining = new Color(0.152f, 0.128f, 0.096f);

    // All but the coat, which is cut with his arms hanging. b: as he stands, left as it was.
    private static List<(string name, Facets shape, Transform to, HumanBodyBones bone, SoldierKit.Place place)> GentlemanWear(Figure b, SoldierKit.Side known, int number, Color cloth, Color fold, Color trim)
    {
        var look = GentlemanLooks[number];
        var parts = new List<(string, Facets, Transform, HumanBodyBones, SoldierKit.Place)>();
        int before = b.Layers;
        Vector3 lowest = OwnButton(b, b.beltY + 0.04f, b.beltY + 0.1f);
        Facets tunic = ServiceTunic(b, cloth, fold);
        parts.Add(("Service Tunic", tunic, b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone));
        b.PutOn(tunic);
        parts.Add(("Waist Belt", WaistBelt(b, lowest), b.spine, HumanBodyBones.Spine, SoldierKit.Place.OnBone));
        Facets strap = CrossStrap(b);
        parts.Add(("Cross Strap", strap, b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone));

        if (look.cape)
        {
            b.PutOn(strap);
            parts.Add(("Officer Cape", OfficerCape(b, cloth, trim), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone));
        }

        b.Undress(before);
        parts.Add(("Rank Cuff L", RankCuff(b, 0, cloth, fold), b.lower[0], HumanBodyBones.LeftLowerArm, SoldierKit.Place.OnBone));
        parts.Add(("Rank Cuff R", RankCuff(b, 1, cloth, fold), b.lower[1], HumanBodyBones.RightLowerArm, SoldierKit.Place.OnBone));
        if (known == null) return parts;
        if (number == GentlemanLook) parts.Add(("Slouch Hat", SlouchHat(b), b.helmet, HumanBodyBones.Head, SoldierKit.Place.ForHelmet));
        else parts.Add(("Cap Badge", CapBadge(b, known, look.gold), b.helmet, HumanBodyBones.Head, SoldierKit.Place.OnHelmet));

        if (look.monocle)
        {
            b.PutOnFace(known);
            parts.Add(("Monocle", Monocle(b), b.head, HumanBodyBones.Head, SoldierKit.Place.OverMouth));
            b.Undress(before);
        }

        return parts;
    }

    // In his right eye, on a black cord that goes down behind his collar.
    private static Facets Monocle(Figure b)
    {
        var f = new Facets();
        const float round = 0.0172f;
        Vector3 way = Way(7f), across = Vector3.Cross(Vector3.up, way), at = b.eyes[1] + way * 0.0115f + Vector3.down * 0.001f;
        f.Ring(Gilt, at, way, round, 0.0019f, 28, 8);
        f.Ring(Gilt, at - way * 0.0016f, way, round * 0.97f, 0.0012f, 28, 6);
        f.Lathe(ClearGlass, at - way * 0.0004f, way, 24, (0f, round * 0.96f), (0.0013f, round * 0.6f), (0.0018f, 0f));
        Vector3 eyelet = at + (across * 0.8f - Vector3.up * 0.6f) * (round + 0.0026f);
        f.Ring(Gilt, eyelet, way, 0.0026f, 0.0007f, 12, 5);
        var axis = new Vector3(0f, 0f, b.headZ);
        var cord = new List<Vector3> { eyelet };

        for (int i = 1; i <= 7; i++)
        {
            float t = i / 7f, y = Mathf.Lerp(eyelet.y, b.neckY + 0.052f, t) - 0.012f * Mathf.Sin(t * Mathf.PI);
            Vector3 out1 = Way(Mathf.Lerp(28f, 66f, t));
            cord.Add(axis + Vector3.up * y + out1 * (b.Reach(axis + Vector3.up * y, out1, 0.045f, 0.13f) + 0.003f));
        }

        cord.Add(new Vector3(cord[7].x * 0.92f, b.neckY + 0.012f, cord[7].z));
        f.Sweep(BlackLeather, 6, 1f, Vector3.forward, false, Facets.Curve(cord.ToArray(), 3).Select(p => (p, 0.0011f, 0.0011f)).ToArray());
        // Nothing of it is seen from afar.
        f.FarAs(_ => { });
        return f;
    }

    // A British Warm over his shoulders, its sleeves empty: broad collar and lapels, brass
    // buttons, his rank on the straps. b: with his arms hanging.
    private static Facets GreatCoat(Figure b, Color tunic, Color fold)
    {
        Color under = Color.Lerp(CoatCloth, CoatSeam, 0.3f);
        Cloths.UnionWith(new[] { CoatCloth, CoatSeam, CoatLining, under });
        var f = new Facets();
        const int across = 40, down = 20;
        int before = b.Layers;
        b.PutOn(ServiceTunic(b, tunic, fold));
        float Open(float v) => Mathf.Lerp(50f, 82f, Mathf.SmoothStep(0f, 1f, v * 1.9f));
        System.Func<float, float, Vector3> at = Draped(b, Open, u => CoatHem + 0.02f * Mathf.Abs(u) + 0.004f * Mathf.Sin(u * 31f), 0.6f);
        b.Undress(before);
        Vector3 behind = new Vector3(0f, 1f, b.middleZ), high = new Vector3(0f, b.shoulderY - 0.13f, b.middleZ);
        Vector2 all = new Vector2(-1f, 1f), whole = new Vector2(0f, 1f);
        f.Sheet(CoatCloth, at, all, whole, across, down, 0.006f, behind, 0f, CoatLining);

        Vector3 Out(float u, float v)
        {
            Vector3 a = at(Mathf.Min(1f, u + 0.01f), v) - at(Mathf.Max(-1f, u - 0.01f), v), c = at(u, Mathf.Min(1f, v + 0.01f)) - at(u, Mathf.Max(0f, v - 0.01f)), way = Vector3.Cross(a * 100f, c * 100f).normalized, from = v < CloakOver ? high : new Vector3(0f, at(u, v).y, b.middleZ);
            return Vector3.Dot(way, at(u, v) - from) < 0f ? -way : way;
        }

        Vector3 On(float u, float v, float off) => at(u, v) + Out(u, v) * off;

        // ---- Collar: up behind his neck and over, down on his shoulders ----
        Vector3 Collar(float u, float k)
        {
            float a = Mathf.Abs(u), foot = Mathf.Lerp(0.17f, 0.235f, a * a);
            Vector3 low = at(u, 0.012f), way = Vector3.ProjectOnPlane(low - new Vector3(0f, low.y, b.headZ - 0.012f), Vector3.up).normalized;
            Vector3 top = low + Vector3.up * Mathf.Lerp(0.034f, 0.016f, a * a) + way * 0.012f;
            if (k < 0.3f) return Vector3.Lerp(low, top, k / 0.3f);
            float t = (k - 0.3f) / 0.7f;
            Vector3 end = On(u, foot, 0.011f), bend = top + way * 0.026f + Vector3.up * 0.006f;
            return Vector3.Lerp(Vector3.Lerp(top, bend, t), Vector3.Lerp(bend, end, t), t);
        }

        f.Sheet(under, Collar, all, whole, 28, 7, 0.006f, high);
        f.Sweep(CoatSeam, 4, 1f, Vector3.up, false, Enumerable.Range(0, 29).Select(i => (Collar(-1f + i / 14f, 1f), 0.0036f, 0.0036f)).ToArray());

        foreach (int side in Sides)
        {
            foreach (float k in new[] { 0.65f }) f.Sweep(CoatSeam, 5, 1f, Vector3.up, false, Enumerable.Range(0, 5).Select(i => (Collar(side, Mathf.Lerp(k, 1f, i / 4f)), 0.0034f, 0.0034f)).ToArray());

            // ---- Lapels, turned back from the front edge, pointed at the top ----
            float Wide(float t) => 0.035f + 0.185f * Mathf.Pow(1f - t, 0.75f);
            Vector3 Lapel(float s, float t) => On(side * (1f - s * Wide(t)), Mathf.Lerp(0.2f + 0.035f * (1f - s), 0.66f, t), 0.0075f + 0.007f * Mathf.Sin(s * Mathf.PI) * (1f - t));
            f.Sheet(under, Lapel, whole, whole, 5, 12, 0.005f, behind);
            f.Sweep(CoatSeam, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 5).Select(i => (Lapel(i / 4f, 0f), 0.0032f, 0.0032f)).Concat(Enumerable.Range(1, 14).Select(i => (Lapel(1f, i / 14f), 0.0032f, 0.0032f))).ToArray());

            // ---- Buttons down both fronts, a pocket flap ----
            foreach (float v in new[] { 0.7f, 0.79f, 0.88f })
                f.Lathe(Gilt, On(side * 0.93f, v, 0.004f), Out(side * 0.93f, v), 14, (0f, 0.0138f), (0.003f, 0.0138f), (0.0044f, 0.012f), (0.005f, 0.0088f), (0.0062f, 0.004f), (0.0064f, 0f));
            f.Sheet(under, (s, t) => On(side * (0.76f - 0.05f * s), 0.735f + t * 0.055f, 0.0058f), all, whole, 6, 3, 0.004f, behind);

            // ---- A strap on the shoulder, a crown and two stars on it ----
            float Beside(float v) => side * 90f / (180f - Open(v));
            Vector3 Strap(float s, float t) { float v = Mathf.Lerp(0.115f, 0.265f, t); return On(Beside(v) + s * 0.034f * Mathf.Lerp(0.8f, 1.1f, t), v, 0.0085f + 0.0025f * Mathf.Sin(t * Mathf.PI)); }
            f.Sheet(under, Strap, all, whole, 4, 7, 0.005f, high);
            f.Sweep(CoatSeam, 5, 1f, Vector3.up, false, Enumerable.Range(0, 8).Select(i => (Strap(-1f, i / 7f), 0.0022f, 0.0022f)).Concat(Enumerable.Range(0, 8).Select(i => (Strap(1f, 1f - i / 7f), 0.0022f, 0.0022f))).ToArray());
            for (int i = 0; i < 3; i++)
            {
                Vector3 pip = Strap(0f, 0.24f + i * 0.28f), way = Out(Beside(0.2f), 0.2f), along = (Strap(0f, 0.6f) - Strap(0f, 0.4f)).normalized;
                f.Turned(Gilt, pip + way * 0.003f, new Vector3(0.0125f, 0.0125f, 0.003f), Quaternion.LookRotation(way, along) * Quaternion.Euler(0f, 0f, 45f), 0.0009f);
                f.Lathe(Gilt, pip + way * 0.004f, way, 10, (0f, 0.0038f), (0.0014f, 0.003f), (0.0018f, 0f));
            }

            // ---- The empty sleeve, flat against its side ----
            Vector3 Sleeve(float t) { float v = Mathf.Lerp(0.27f, 0.83f, t); return On(side * Mathf.Lerp(0.72f, 0.74f, t), v, Mathf.Lerp(-0.004f, 0.026f, Mathf.Clamp01(t * 5f))); }
            Vector3 aside = Out(side * 0.73f, 0.6f);
            f.Sweep(CoatCloth, 10, 0.8f, aside, false, Enumerable.Range(0, 10).Select(i => { float t = i / 9f; return (Sleeve(t), Mathf.Lerp(0.05f, 0.062f, Mathf.Sin(t * 2.4f)), Mathf.Lerp(0.02f, 0.028f, t) + 0.0025f * Mathf.Sin(t * 17f)); }).ToArray());
            f.Sweep(under, 12, 0.8f, aside, false, Enumerable.Range(0, 4).Select(i => (Sleeve(0.86f + i * 0.047f), 0.0655f, 0.0325f)).ToArray());
            f.Sweep(CoatLining, 12, 0.8f, aside, false, (Sleeve(1f), 0.056f, 0.024f), (Sleeve(1.004f), 0.056f, 0.024f));
            for (int i = 0; i < 3; i++) f.Rivet(Gilt, Sleeve(0.89f + i * 0.04f) + aside * 0.0325f, aside, 0.0052f);
        }

        // Its edges, and the seam down his back.
        f.Sweep(CoatSeam, 4, 1f, Vector3.up, false, Enumerable.Range(4, 17).Select(i => (at(-1f, i / 20f), 0.0036f, 0.0036f)).Concat(Enumerable.Range(1, 39).Select(i => (at(-1f + i / 20f, 1f), 0.0036f, 0.0036f))).Concat(Enumerable.Range(0, 17).Select(i => (at(1f, 1f - i / 20f), 0.0036f, 0.0036f))).ToArray());
        f.Sweep(CoatSeam, 4, 1f, Vector3.right, false, Enumerable.Range(0, 11).Select(i => (On(0f, 0.25f + i * 0.075f, 0.0035f), 0.0026f, 0.0026f)).ToArray());

        // The half-belt behind, pointed at both ends, a button on each.
        Vector3 Belt(float u, float t) => On(u * 0.26f, 0.55f + (t - 0.5f) * 0.062f * (Mathf.Abs(u) > 0.9f ? 1f - (Mathf.Abs(u) - 0.9f) * 7f : 1f), 0.0075f);
        f.Sheet(under, Belt, all, whole, 14, 2, 0.005f, behind);
        foreach (float edge in new[] { 0f, 1f }) f.Sweep(CoatSeam, 4, 1f, Vector3.up, false, Enumerable.Range(0, 15).Select(i => (Belt(-1f + i / 7f, edge), 0.0024f, 0.0024f)).ToArray());
        foreach (int side in Sides) f.Lathe(Gilt, Belt(side * 0.82f, 0.5f), Out(side * 0.21f, 0.55f), 12, (0f, 0.0128f), (0.003f, 0.0128f), (0.0044f, 0.0108f), (0.0056f, 0.0045f), (0.006f, 0f));
        return f;
    }

    // officers.png: GentlemanLooks by number: whole, close, from behind on the run.
    public static void OfficersFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Officers]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(34f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        SoldierKit.Item[] before = kit.sides[0].elites;
        Color cloth = new Color(0.306f, 0.278f, 0.224f), fold = new Color(0.385f, 0.345f, 0.275f);
        var looks = new List<SoldierKit.Item[]>();

        // The avatar is only right once one has been spawned.
        Object.DestroyImmediate(Soldier.Spawn(AlliedSoldier, controller, avatar, log).root);
        GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0")).rootBone;
        while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
        Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
        animator.avatar = avatar;
        float belt = rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y;
        var b = new Figure(rest, animator, kit.sides[0], belt);

        for (int look = 0; look < GentlemanLooks.Length; look++)
            looks.Add(GentlemanWear(b, kit.sides[0], look, cloth, fold, Piping(true)).Select(part =>
            {
                GameObject shown = part.shape.In(part.to.worldToLocalMatrix).Show(part.name);
                shown.transform.position = Vector3.down * 500f;
                return new SoldierKit.Item { name = part.name, prefab = shown, elite = EliteKind.Infiltrator, bone = part.bone, place = part.place, face = part.name == "Service Tunic" ? GentlemanLooks[look].face : -1, hides = Hidden(part.name) };
            }).ToArray());

        b.Undress(0);
        System.Action up = ArmsDown(animator);
        b = new Figure(rest, animator, kit.sides[0], belt);
        Facets coat = GreatCoat(b, cloth, fold);
        GameObject worn = CloakPrefab(coat, "Great Coat", null, b, animator, CoatHem);
        worn.transform.position = Vector3.down * 500f;
        log.AppendFormat("  coat: {0} triangles\n", coat.Triangles);
        for (int look = 0; look < looks.Count; look++) if (GentlemanLooks[look].coat) looks[look] = looks[look].Append(new SoldierKit.Item { name = "Great Coat", prefab = worn, elite = EliteKind.Infiltrator, bone = HumanBodyBones.Hips, hides = Hidden("Great Coat") }).ToArray();
        up();
        b.Undress(0);
        Object.DestroyImmediate(rest);

        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        (Vector3 from, float high, float run)[] views = { (new Vector3(-0.85f, 1.25f, 2.5f), 0.93f, 0f), (new Vector3(-0.3f, 1.55f, 0.95f), 1.5f, 0f), (new Vector3(-1.3f, 1.55f, -2.3f), 0.93f, 4f) };

        for (int row = 0; row < views.Length; row++)
        for (int i = 0; i < looks.Count; i++)
        {
            kit.sides[0].elites = looks[i];
            Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierLooks own = SoldierLookRules.Get(PlayerClass.Officer, 7, false);
            own.Tool = DigTool.Sword;
            own.Mud = 0.25f;
            own.Face = own.Face / Hair.Length * Hair.Length;
            SoldierKit.Dress(man.root, man.animator, helmet, Team.AlliedPowers, own, man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.AlliedPowers, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.AlliedPowers, EliteKind.Infiltrator, man.driver);
            man.driver.SetPrimary(visuals.GetWorld(WeaponId.Pistol, Team.AlliedPowers));
            man.driver.SetItem(3, visuals.GetItem(WeaponVisuals.AlliedSword));
            SoldierEyes eyes = man.root.GetComponentInChildren<SoldierEyes>(true);
            if (eyes != null) eyes.Show(EyeRules.Of(EyeMood.Calm), Vector2.zero, false);
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            WornCloak hangs = man.root.GetComponentInChildren<WornCloak>();
            var view = views[row];
            Vector3 at = new Vector3(i * 40f, 0f, row * 70f);
            shots.Add((() =>
            {
                man.Pose(new Vector2(0f, view.run), false, 0f, 0f, null, 0f, HeldStance.Pistol, 1);
                if (hangs != null) hangs.Settle(Vector3.forward * view.run, 0f);
                man.root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, view.from.z < 0f ? 180f : 0f, 0f));
            }, () => (at + (view.from.z < 0f ? new Vector3(-view.from.x, view.from.y, -view.from.z) : view.from), at + Vector3.up * view.high)));
        }

        // Where the coat could go wrong.
        var hard = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        kit.sides[0].elites = looks[GentlemanLook];

        for (int i = 0; i < 12; i++)
        {
            Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierLooks own = SoldierLookRules.Get(PlayerClass.Officer, 7, false);
            own.Tool = DigTool.Sword;
            SoldierKit.Dress(man.root, man.animator, helmet, Team.AlliedPowers, own, man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.AlliedPowers, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.AlliedPowers, EliteKind.Infiltrator, man.driver);
            man.driver.SetPrimary(visuals.GetWorld(WeaponId.Pistol, Team.AlliedPowers));
            man.driver.SetItem(3, visuals.GetItem(WeaponVisuals.AlliedSword));
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            WornCloak hangs = man.root.GetComponentInChildren<WornCloak>();
            int n = i % 6;
            bool behind = i >= 6;
            Vector3 at = new Vector3(i * 40f, 0f, 700f);
            hard.Add((() =>
            {
                if (n == 0) man.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol);
                else if (n == 1) man.Pose(Vector2.zero, false, 1f, 0f, null, 0f, HeldStance.Pistol);
                else if (n == 2) man.Pose(new Vector2(0f, 6f), false, 0f, 0f, null, 0f, HeldStance.Pistol);
                else if (n == 3) man.Pose(Vector2.zero, false, 0f, 0f, "Throw", 0.45f, HeldStance.Grenade, 2);
                else man.PoseFall("Fall" + (n - 3), 1f);
                if (hangs != null) hangs.Settle(n == 2 ? Vector3.forward * 6f : Vector3.zero, 0f);
                man.root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, behind ? 180f : 0f, 0f));
            }, () => (at + (n < 4 ? new Vector3(-1.4f, 1.55f, 2.4f) : new Vector3(-1.6f, 1.9f, 2.3f)), at + Vector3.up * (n < 4 ? 0.95f : 0.25f))));
        }

        Sheet("Builds/soldier-shots", "coat-hard", 6, hard.ToArray());
        Sheet("Builds/soldier-shots", "coat-hard", 6, hard.ToArray());
        kit.sides[0].elites = before;
        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "officers", looks.Count, shots.ToArray());
        Sheet("Builds/soldier-shots", "officers", looks.Count, shots.ToArray());
        Debug.Log(log.ToString());
        Finished();
    }
}
