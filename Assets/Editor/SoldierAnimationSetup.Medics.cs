using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Six looks for the Medic's elite to pick from by number (medics.png), made of the pieces
// below. MedicLook = the one in the game: number 3, the user's choice.
public static partial class SoldierAnimationSetup
{
    private const int MedicLook = 2;
    private static readonly string[] MedicLooks = { "Surgeon", "Stretcher bearer", "Armoured medic", "Gas medic", "Chaplain's cape", "Trench medic" };
    private static readonly Color Linen = new Color(0.6f, 0.575f, 0.5f), LinenDark = new Color(0.49f, 0.465f, 0.395f), Canvas = new Color(0.4f, 0.365f, 0.27f), CanvasDark = new Color(0.315f, 0.285f, 0.205f),
        Dried = new Color(0.33f, 0.15f, 0.115f), Slate = new Color(0.21f, 0.232f, 0.262f), SlateDark = new Color(0.16f, 0.178f, 0.202f);

    // A red cross on a white round, lying on something: middle, which way is out and up.
    private static void Badge(Facets f, Vector3 at, Vector3 outward, Vector3 up, float size, bool white = true)
    {
        Quaternion turn = Quaternion.LookRotation(outward, up);
        if (white) f.Lathe(Linen, at, outward, 18, (0f, size), (0.0012f, size));
        Vector3 on = at + outward * (white ? 0.0018f : 0.0008f);
        f.Turned(Red, on, new Vector3(size * 0.42f, size * 1.3f, 0.0016f), turn, 0f);
        foreach (int side in Sides) f.Turned(Red, on + turn * Vector3.right * side * size * 0.43f, new Vector3(size * 0.44f, size * 0.42f, 0.0016f), turn, 0f);
    }

    // A linen band round his sleeve with the cross on its outside.
    private static Facets Armband(Figure b, int side)
    {
        var f = new Facets();
        Vector3 joint = b.upper[side].position, along = (b.lower[side].position - joint).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along);
        float arm = Vector3.Distance(joint, b.lower[side].position);
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        System.Func<float, float, float> far = Even(16, 4, (u, v) => b.Reach(joint + along * Mathf.Lerp(0.42f, 0.8f, v) * arm, Out(u * 180f), 0.035f, 0.08f), false, true, 2);
        Vector3 At(float u, float v) => joint + along * Mathf.Lerp(0.44f, 0.78f, v) * arm + Out(u * 180f) * (far(u, v) + 0.0055f);
        f.Sheet(Linen, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 18, 4, 0.0035f, joint + along * 0.6f * arm);
        foreach (float v in new[] { 0f, 1f }) f.Sweep(LinenDark, 6, 1f, along, true, Enumerable.Range(0, 18).Select(i => (At(-1f + i / 9f, v), 0.0028f, 0.0028f)).ToArray());
        Badge(f, At(0f, 0.5f) + up * 0.0012f, up, along, 0.031f, false);
        return f;
    }

    // Cloth or leather hung before him: from his breast to the thigh, a bib above and a
    // string round neck and waist. part 0 = above the belt (chest), 1 = below it (hips).
    private static Facets ApronOf(Figure b, int part, Color cloth, Color hem, bool stained, bool cross)
    {
        var f = new Facets();
        var axis = new Vector3(0f, 0f, b.middleZ);
        float top = b.shoulderY - 0.045f, waist = b.beltY + 0.02f, low = b.beltY - 0.33f;
        float from = part == 0 ? waist - 0.012f : low, to = part == 0 ? top : waist + 0.006f;
        float Half(float v) => part == 0 ? Mathf.Lerp(66f, 33f, Mathf.SmoothStep(0f, 1f, v)) : Mathf.Lerp(74f, 66f, v);
        float Up(float u, float v) => Mathf.Lerp(from + (part == 1 ? 0.03f * u * u : 0f), to, v);
        System.Func<float, float, float> far = Even(20, 10, (u, v) => b.Reach(axis + Vector3.up * Up(u, v), Way(u * Half(v)), 0.09f, 0.3f), true, false, 3);
        float hang = part == 1 ? far(0f, 0.9f) : 0f;
        Vector3 At(float u, float v)
        {
            float r = far(u, v) + 0.012f;
            // It hangs straight down from his belt and swings a little free.
            if (part == 1) r = Mathf.Max(r, hang + 0.012f) + (1f - v) * 0.022f + 0.0055f * (1f - v) * Mathf.Sin(u * 11f);
            return axis + Vector3.up * Up(u, v) + Way(u * Half(v)) * r;
        }
        Vector3 behind = axis + Vector3.up * (from + to) * 0.5f;
        f.Sheet(cloth, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 20, 10, 0.004f, behind);
        var rim = new List<Vector3>();
        for (int i = 0; i <= 10; i++) rim.Add(At(-1f, 1f - i / 10f));
        if (part == 1) for (int i = 1; i <= 20; i++) rim.Add(At(-1f + i / 10f, 0f));
        f.Sweep(hem, 6, 1f, Vector3.forward, false, rim.Select(p => (p, 0.003f, 0.003f)).ToArray());
        f.Sweep(hem, 6, 1f, Vector3.forward, false, Enumerable.Range(0, 11).Select(i => (At(1f, 1f - i / 10f), 0.003f, 0.003f)).ToArray());

        if (stained)
        {
            // Blots, darker in the middle, more of them low down.
            foreach ((float u, float v, float size) in part == 0 ? new[] { (0.3f, 0.36f, 0.034f), (-0.32f, 0.16f, 0.028f), (0.06f, 0.12f, 0.02f) } : new[] { (-0.25f, 0.62f, 0.05f), (0.34f, 0.42f, 0.042f), (0.05f, 0.3f, 0.03f), (-0.5f, 0.32f, 0.026f), (0.6f, 0.7f, 0.024f) })
                f.Sheet(Dried, (a, r) => At(u + Mathf.Sin(a) * r * size * 5.2f * (1f + 0.35f * Mathf.Sin(a * 3f + u * 9f)), v + Mathf.Cos(a) * r * size * 3.2f * (1f + 0.3f * Mathf.Sin(a * 4f + v * 7f))), new Vector2(0f, Mathf.PI * 2f), new Vector2(0.05f, 1f), 12, 2, 0.001f, behind, 0.0016f);
        }

        if (part == 0)
        {
            f.Sweep(hem, 6, 1f, Vector3.forward, false, Enumerable.Range(0, 11).Select(i => (At(-1f + i / 5f, 1f), 0.0036f, 0.0036f)).ToArray());
            foreach (int side in Sides) f.Band(hem, 0.02f, 0.003f, false, 0.005f, 3, (At(side * 0.94f, 0.99f), new Vector3(0f, 0.2f, 1f).normalized), (b.Front(side * 0.088f, b.shoulderY + 0.015f).at, new Vector3(0f, 0.5f, 0.85f).normalized), (b.Over(side * 0.086f, b.middleZ + 0.01f).at, Vector3.up), (b.Back(side * 0.06f, b.shoulderY).at, Vector3.back), b.Back(-side * 0.09f, b.beltY + 0.05f));
            f.Band(hem, 0.022f, 0.003f, true, 0.013f, 1, Enumerable.Range(0, 24).Select(i => { Vector3 way = Way(i * 15f), middle = axis + Vector3.up * waist; return (middle + way * b.Reach(middle, way, 0.09f, 0.26f), way); }).ToArray());
            if (cross) Badge(f, At(0f, 0.62f) + Vector3.forward * 0.001f, (Vector3.forward + Vector3.up * 0.12f).normalized, Vector3.up, 0.046f, false);
        }

        return f;
    }

    // A linen strip round his helmet with a cross in front: on it, and off with it.
    private static Facets HelmetBand(Figure b, GameObject man)
    {
        var f = new Facets();
        Vector3[] shell = b.helmet.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0")).SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
        float high = shell.Max(p => p.y);
        var axis = new Vector3(0f, 0f, (shell.Min(p => p.z) + shell.Max(p => p.z)) * 0.5f);
        axis.z = shell.Where(p => p.y > high - 0.05f).Average(p => p.z);
        float Far(float turn, float y) { Vector3 way = Way(turn); Vector3[] near = shell.Where(p => Mathf.Abs(p.y - y) < 0.02f && Vector3.Dot(new Vector3(p.x, 0f, p.z - axis.z).normalized, way) > 0.93f).ToArray(); return near.Length == 0 ? 0.1f : near.Max(p => Vector3.Dot(p - axis, way)); }
        System.Func<float, float, float> far = Even(24, 2, (u, v) => Far(u * 180f, Mathf.Lerp(high - 0.092f, high - 0.055f, v)), true, true, 2);
        Vector3 At(float u, float v) => axis + Vector3.up * Mathf.Lerp(high - 0.092f, high - 0.055f, v) + Way(u * 180f) * (far(u, v) + 0.004f);
        f.Sheet(Linen, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 24, 2, 0.003f, axis + Vector3.up * (high - 0.07f));
        foreach (float turn in new[] { 0f, 180f }) Badge(f, At(turn / 180f, 0.5f) + Way(turn) * 0.002f, (Way(turn) + Vector3.up * 0.35f).normalized, Vector3.up, 0.027f);
        return f;
    }

    // Two canvas bags on crossed straps, a cross on the flap of each.
    private static Facets Haversacks(Figure b, bool cross = true)
    {
        var f = new Facets();
        List<(Vector3 at, Vector3 outward)> right = Sash(b), left = right.Select(p => (new Vector3(-p.at.x, p.at.y, p.at.z), new Vector3(-p.outward.x, p.outward.y, p.outward.z))).ToList();
        f.Band(CanvasDark, 0.032f, 0.0035f, true, 0.006f, 3, right.ToArray());
        f.Band(CanvasDark, 0.032f, 0.0035f, true, 0.0105f, 3, left.ToArray());

        foreach (int side in Sides)
        {
            Vector3 way = Way(side * 82f), high = new Vector3(0f, b.beltY + 0.035f, b.middleZ);
            float far = Mathf.Max(b.Reach(high, way, 0.1f, 0.26f), b.Reach(high + Vector3.down * 0.16f, way, 0.1f, 0.26f));
            Vector3 at = high + Vector3.down * 0.075f + way * (far + 0.04f);
            Quaternion turn = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(4f, 0f, 0f);
            Vector3 P(float x, float y, float z) => at + turn * new Vector3(x, y, z);
            f.Turned(Canvas, at, new Vector3(0.2f, 0.17f, 0.066f), turn, 0.014f);
            f.Turned(CanvasDark, P(0f, 0.032f, 0.0075f), new Vector3(0.206f, 0.115f, 0.064f), turn, 0.012f);
            foreach (int end in Sides)
            {
                f.Turned(Leather, P(end * 0.062f, -0.03f, 0.0405f), new Vector3(0.016f, 0.075f, 0.004f), turn, 0.0012f);
                f.Turned(Brass, P(end * 0.062f, -0.04f, 0.044f), new Vector3(0.022f, 0.017f, 0.004f), turn, 0.0012f);
                f.Turned(Leather, P(end * 0.062f, -0.04f, 0.0465f), new Vector3(0.012f, 0.007f, 0.002f), turn, 0f);
            }
            if (cross) Badge(f, P(0f, 0.034f, 0.0398f), turn * Vector3.forward, turn * Vector3.up, 0.036f);
            // A roll of dressings strapped on top.
            Vector3 roll = P(-0.075f, 0.1f, -0.002f);
            f.Lathe(Linen, roll, turn * Vector3.right, 14, (0f, 0.012f), (0.002f, 0.0235f), (0.148f, 0.0235f), (0.15f, 0.012f));
            foreach (float x in new[] { 0.035f, 0.115f }) f.Ring(Leather, roll + turn * Vector3.right * x, turn * Vector3.right, 0.0238f, 0.0025f, 16, 5);
        }

        return f;
    }

    // A surgeon's round cap, gathered at the top.
    private static Facets SurgeonCap(Figure b)
    {
        var f = new Facets();
        System.Func<float, float> size = HeadSize(b, 0.013f);
        float brow = b.eyeY + 0.058f, high = b.headTop + 0.012f - brow;
        var middle = new Vector3(0f, 0f, b.headZ);
        float Low(float turn) => Mathf.Lerp(brow, brow - 0.05f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(35f, 150f, Mathf.Abs(turn))));
        Vector3 At(float u, float v)
        {
            float turn = u * 180f, rise = Mathf.Lerp(90f, 0f, Mathf.Min(1f, v / 0.8f)) * Mathf.Deg2Rad, fold = 1f + 0.035f * Mathf.Sin(turn * 0.14f) * Mathf.Sin(rise);
            return middle + Way(turn) * (size(turn) * Power(Mathf.Cos(rise), 0.62f) * fold) + Vector3.up * (v < 0.8f ? brow + high * Power(Mathf.Sin(rise), 0.95f) : Mathf.Lerp(brow, Low(turn), (v - 0.8f) * 5f));
        }
        f.Sheet(Linen, At, new Vector2(-1f, 1f), new Vector2(0.01f, 1f), 26, 11, 0.004f, middle + Vector3.up * brow);
        System.Func<int, Vector3> rim = i => middle + Way(i * 15f) * (size(i * 15f) + 0.001f) + Vector3.up * (Low(i * 15f > 180f ? i * 15f - 360f : i * 15f) + 0.013f);
        f.Band(LinenDark, 0.028f, 0.003f, true, 0.0005f, 1, Enumerable.Range(0, 24).Select(i => (rim(i), Way(i * 15f))).ToArray());
        return f;
    }

    // The flame trooper's cape in cloth, with a cross on either shoulder's front.
    private static Facets MedicCape(Figure b)
    {
        Facets f = CapeOf(b, Slate, SlateDark, 0.8f);
        foreach (int side in Sides) { (Vector3 at, _) = b.Front(side * 0.105f, b.shoulderY - 0.075f); Badge(f, at + Vector3.forward * 0.031f, new Vector3(side * 0.25f, 0.2f, 1f).normalized, Vector3.up, 0.032f); }
        return f;
    }

    // Shears and a roll of tools in a leather belt pocket, clean dressings beside it.
    private static Facets ToolRoll(Figure b)
    {
        var f = new Facets();
        Vector3 at = b.Front(0.075f, b.beltY + 0.012f).at + Vector3.forward * 0.03f;
        f.Turned(Hide, at, new Vector3(0.1f, 0.085f, 0.03f), Quaternion.Euler(0f, 16f, 0f), 0.007f);
        for (int i = 0; i < 4; i++)
        {
            Vector3 p = at + new Vector3(-0.034f + i * 0.0225f, 0.045f, 0.007f - i * 0.005f);
            f.Lathe(i % 2 == 0 ? Worn : Brass, p, new Vector3(0f, 1f, 0.05f), 9, (-0.02f, 0.0042f), (0.02f + i % 3 * 0.007f, 0.0042f), (0.026f + i % 3 * 0.007f, 0.0062f), (0.034f + i % 3 * 0.007f, 0.0045f));
        }
        f.Turned(Leather, at + Vector3.forward * 0.0155f, new Vector3(0.102f, 0.014f, 0.004f), Quaternion.Euler(0f, 16f, 0f), 0.0012f);
        foreach (int side in Sides) f.Lathe(Linen, b.Front(-0.045f - side * 0.026f, b.beltY + 0.015f).at + new Vector3(0f, -0.03f, 0.024f), Vector3.up, 16, (0f, 0.02f), (0.002f, 0.0235f), (0.058f, 0.0235f), (0.06f, 0.02f), (0.06f, 0.008f));
        return f;
    }

    // The cloth of his side's elites, and its hems.
    private static (Color cloth, Color fold) MedicCloth(bool allied) => allied ? (new Color(0.306f, 0.278f, 0.224f), new Color(0.385f, 0.345f, 0.275f)) : (new Color(0.216f, 0.22f, 0.216f), new Color(0.3f, 0.305f, 0.297f));
    private static Color MedicPaint(bool allied) => allied ? new Color(0.255f, 0.232f, 0.165f) : new Color(0.232f, 0.25f, 0.215f);
    // The German one has his own steel helmet, without the plate before it (the user's wish).
    private static Facets MedicHat(Figure b, bool allied) => allied ? SurgeonBowler(b, MedicPaint(true)) : null;

    // medics.png: six columns, one for each look: from before, close, from behind.
    public static void MedicsFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Medics]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        SoldierKit.Item[] before = kit.sides[0].elites;

        // The pieces are made round one in his rest pose, far away.
        Soldier still = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
        GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(AlliedSoldier));
        rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Object.DestroyImmediate(still.root);
        SkinnedMeshRenderer skin = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0"));
        Animator animator = rest.GetComponentInChildren<Animator>(true);

        if (animator == null)
        {
            Transform rig = skin.rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            animator = rig.gameObject.AddComponent<Animator>();
        }

        animator.avatar = avatar;
        float belt = rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y;
        var b = new Figure(rest, animator, kit.sides[0], belt);
        var looks = new List<SoldierKit.Item[]>();

        for (int look = 0; look < MedicLooks.Length; look++)
        {
            int triangles = 0;
            looks.Add(MedicWear(b, rest, look, new Color(0.306f, 0.278f, 0.224f), new Color(0.385f, 0.345f, 0.275f), true).Select(piece =>
            {
                Transform to = piece.place == SoldierKit.Place.ForHelmet || piece.place == SoldierKit.Place.OnHelmet ? b.helmet : animator.GetBoneTransform(piece.bone);
                triangles += piece.shape.Triangles;
                GameObject shown = piece.shape.In(to.worldToLocalMatrix).Show(piece.name);
                shown.transform.position = Vector3.down * 500f;
                return new SoldierKit.Item { name = piece.name, prefab = shown, elite = EliteKind.FieldSurgeon, bone = piece.bone, place = piece.place, face = FaceUnder(piece.place), hides = Hidden(piece.name) };
            }).ToArray());
            log.AppendFormat("  {0} {1}: {2} triangles\n", look + 1, MedicLooks[look], triangles);
        }

        b.Undress(0);
        Object.DestroyImmediate(rest);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int row = 0; row < 3; row++)
        for (int i = 0; i < looks.Count; i++)
        {
            kit.sides[0].elites = looks[i];
            Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, Team.AlliedPowers, SoldierLookRules.Get(PlayerClass.Medic, 7, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.AlliedPowers, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.AlliedPowers, EliteKind.FieldSurgeon, man.driver);
            man.root.GetComponent<WornMask>().Settle();
            man.driver.SetPrimary(visuals.GetWorld(WeaponId.C96, Team.AlliedPowers));
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, row * 40f);
            float ahead = row < 2 ? 1f : -1f, near = row == 1 ? 0.52f : 0.92f;
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; },
                () => (at + new Vector3(0.9f * ahead * near, 1.6f, 2.6f * ahead * near), at + Vector3.up * (near < 0.6f ? 1.38f : 1f))));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "medics", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "medics", 6, shots.ToArray());
        kit.sides[0].elites = before;
        Debug.Log(log.ToString());
        Finished();
    }

    private static List<(string name, Facets shape, HumanBodyBones bone, SoldierKit.Place place)> MedicWear(Figure b, GameObject man, int look, Color cloth, Color fold, bool allied)
    {
        var all = new List<(string, Facets, HumanBodyBones, SoldierKit.Place)>();
        void On(string name, Facets shape, HumanBodyBones bone, SoldierKit.Place place = SoldierKit.Place.OnBone) => all.Add((name, shape, bone, place));
        void Bands() { On("Armband L", Armband(b, 0), HumanBodyBones.LeftUpperArm); On("Armband R", Armband(b, 1), HumanBodyBones.RightUpperArm); }
        void Gloves(Color hide) { On("Medic Glove L", Gauntlet(b, 0, hide), HumanBodyBones.LeftLowerArm); On("Medic Glove R", Gauntlet(b, 1, hide), HumanBodyBones.RightLowerArm); }
        void Aprons(Color of, Color hem, bool stained, bool cross) { On("Apron", ApronOf(b, 0, of, hem, stained, cross), HumanBodyBones.Chest); On("Apron Skirt", ApronOf(b, 1, of, hem, stained, false), HumanBodyBones.Hips); }

        switch (look)
        {
            case 0: // straight from the operating table
                Aprons(Linen, LinenDark, true, false);
                On("Surgeon Cap", SurgeonCap(b), HumanBodyBones.Head, SoldierKit.Place.ForHelmet);
                On("Medic Cloth", FaceCloth(b, Linen, LinenDark, false, true), HumanBodyBones.Head, SoldierKit.Place.OverMouth);
                Gloves(Hide);
                break;
            case 1: // bags full of dressings
                On("Haversacks", Haversacks(b), HumanBodyBones.Chest);
                On("Helmet Band", HelmetBand(b, man), HumanBodyBones.Head, SoldierKit.Place.OnHelmet);
                Bands();
                On("Medic Scarf", FaceCloth(b, cloth, fold, false), HumanBodyBones.Head);
                break;
            case 2: // the painted trench armour the Sentry had for a while (the user's wish), with his bags; no crosses (he found them too bold)
                Color paint = MedicPaint(allied);
                Facets vest = BreastPlate(b, paint, Iron, 0.115f, false, true), lames = Lames(b, paint, Iron, b.beltY + 0.115f);
                On("Medic Cuirass", vest, HumanBodyBones.Chest);
                On("Medic Lames", lames, HumanBodyBones.Spine);
                On("Arm Plate L", ArmPlate(b, 0, paint), HumanBodyBones.LeftUpperArm);
                On("Arm Plate R", ArmPlate(b, 1, paint), HumanBodyBones.RightUpperArm);
                int before = b.Layers;
                b.PutOn(vest);
                b.PutOn(lames);
                Facets bags = Haversacks(b, false);
                On("Haversacks", bags, HumanBodyBones.Chest);
                b.Undress(before);
                if (allied) On("Medic Bowler", MedicHat(b, true), HumanBodyBones.Head, SoldierKit.Place.ForHelmet);
                foreach ((string name, Facets shape, SoldierKit.Place place) in MedicFaceWear(b, MedicFace, cloth, fold, allied, MedicHat(b, allied))) On(name, shape, HumanBodyBones.Head, place);
                break;
            case 3: // rubber apron, goggles, cloth
                Aprons(Apron, Leather, false, true);
                On("Medic Cloth", FaceCloth(b, Linen, LinenDark, true), HumanBodyBones.Head, SoldierKit.Place.OverFace);
                On("Helmet Band", HelmetBand(b, man), HumanBodyBones.Head, SoldierKit.Place.OnHelmet);
                Gloves(Apron);
                break;
            case 4: // a cape of blue-grey cloth
                On("Medic Cape", MedicCape(b), HumanBodyBones.Chest);
                On("Helmet Band", HelmetBand(b, man), HumanBodyBones.Head, SoldierKit.Place.OnHelmet);
                On("Tool Roll", ToolRoll(b), HumanBodyBones.Hips);
                Gloves(Hide);
                break;
            case 5: // everything at once: short leather apron, bags, goggles
                Aprons(Hide, Leather, false, false);
                int bare = b.Layers;
                foreach ((_, Facets shape, _, _) in all) b.PutOn(shape);
                On("Haversacks", Haversacks(b), HumanBodyBones.Chest);
                b.Undress(bare);
                On("Medic Cloth", FaceCloth(b, cloth, fold, true), HumanBodyBones.Head, SoldierKit.Place.OverFace);
                On("Helmet Band", HelmetBand(b, man), HumanBodyBones.Head, SoldierKit.Place.OnHelmet);
                Bands();
                break;
        }

        return all;
    }
}
