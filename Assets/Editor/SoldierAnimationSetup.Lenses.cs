using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// What they look through: the Germans' lenses are dark red, those of the Allies have a
// green tint with a hint of blue (the user's wishes; later half the colour in the green, three quarters in the red), on goggles, gas masks and the monocle alike, glass that shines a little and never glows. And the elite Officer's own:
// an eye patch on the German (the British one's monocle is in Gentleman.cs). SetUpEliteWearFromCommandLine makes them; lenses.png shows them.
public static partial class SoldierAnimationSetup
{
    private static readonly Color RedLens = new Color(0.168f, 0.026f, 0.025f), GreenLens = new Color(0.12f, 0.213f, 0.178f), ClearGlass = new Color(0.34f, 0.341f, 0.342f), ClearRed = new Color(0.343f, 0.34f, 0.341f), ClearVial = new Color(0.341f, 0.343f, 0.34f), ClearDose = new Color(0.342f, 0.34f, 0.343f), Wire = new Color(0.2f, 0.19f, 0.17f);

    private static Color LensOf(bool allied) => allied ? GreenLens : RedLens;

    // Glass one sees his face through, a little green: the British gas mask, the monocle.
    private static Material GreenGlass() => SeeThrough("GreenGlass", new Color(0.279f, 0.474f, 0.404f, 0.22f));
    private static Material RedGlass() => SeeThrough("RedGlass", new Color(0.419f, 0.111f, 0.096f, 0.26f));

    private static Material SeeThrough(string name, Color tint)
    {
        string path = "Assets/Data/Weapons/Gadgets/" + name + ".mat";
        Material glass = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (glass == null)
        {
            glass = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Stylized World War 1 - Western front/Materials/World_War_1_Glass 1.mat"));
            AssetDatabase.CreateAsset(glass, path);
        }

        glass.SetColor("_BaseColor", tint);
        glass.SetColor("_Color", tint);
        EditorUtility.SetDirty(glass);
        return glass;
    }

    // The pack's own gas mask with each side's glass in it.
    private static GameObject MaskOf(Team team)
    {
        bool allied = team == Team.AlliedPowers;
        GameObject packs = AssetDatabase.LoadAssetAtPath<GameObject>(Ww1 + "Characters/Chr_Attach_" + (allied ? "Eng" : "Ger") + "_Gasmask_01.prefab");
        string path = EquipmentFolder + (allied ? "/GasMask_Eng.prefab" : "/GasMask_Ger.prefab");
        Material glass = allied ? GreenGlass() : Facets.PaintOf(RedLens);
        var mask = (GameObject)PrefabUtility.InstantiatePrefab(packs);
        foreach (Renderer part in mask.GetComponentsInChildren<Renderer>(true)) part.sharedMaterials = part.sharedMaterials.Select(m => m != null && m.name.Contains("Glass") ? glass : m).ToArray();
        if (allied) SlimMask(mask);
        GameObject made = PrefabUtility.SaveAsPrefabAsset(mask, path);
        Object.DestroyImmediate(mask);
        return made;
    }

    // Black leather over his left eye (he aims with the right one), on a strap that goes up
    // over his brow, under the cap and round behind his ear.
    private static Facets EyePatch(Figure b)
    {
        var f = new Facets();
        Color edge = new Color(0.16f, 0.135f, 0.115f), patch = new Color(0.074f, 0.067f, 0.064f);
        Cloths.Add(patch); // worn dull: no glints on it
        Vector3 eye = b.eyes[0], way = Way(-9f), right = Vector3.Cross(Vector3.up, way);

        // Flat along the top, rounder below; hollow, so that the eye has room behind it.
        Vector3 At(float turn, float out1)
        {
            float x = Mathf.Cos(turn), y = Mathf.Sin(turn);
            x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.82f) * 0.0205f * (y < 0f ? 1f + 0.16f * y : 1f);
            y *= y > 0f ? 0.0165f : 0.0225f;
            Vector3 to = eye + right * (x * out1) + Vector3.up * (0.0025f + y * out1);
            float skin = b.Feel(to + way * 0.08f, -way, 0.13f, out Vector3 at, out _) ? Vector3.Dot(at - eye, way) : 0f;
            return to + way * Mathf.Lerp(0.0172f, Mathf.Clamp(skin + 0.0032f, -0.012f, 0.0105f), Mathf.Pow(out1, 2.7f));
        }

        const float round = Mathf.PI * 2f;
        Vector3 behind = eye - way * 0.05f;
        f.Sheet(patch, (u, v) => At(u * round, v), new Vector2(0f, 1f), new Vector2(0.09f, 1f), 24, 6, 0.0018f, behind);
        f.Lathe(patch, At(0f, 0f) - way * 0.0006f, way, 14, (0f, 0.0026f), (0.0008f, 0.0022f), (0.0013f, 0.0012f), (0.0014f, 0f));
        f.Sweep(edge, 6, 1f, way, true, Enumerable.Range(0, 28).Select(i => (At(i / 28f * round, 1f), 0.0015f, 0.0015f)).ToArray());
        for (int i = 0; i < 26; i++) { Vector3 at = At(i / 26f * round, 0.84f), next = At((i + 0.5f) / 26f * round, 0.84f); f.Turned(edge, at + way * 0.0006f, new Vector3(0.0008f, 0.0008f, Vector3.Distance(at, next)), Quaternion.LookRotation(next - at, way), 0f); }

        // The strap: from the outer corner round behind him, up over his other temple.
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        Vector3 outer = At(Mathf.PI * 0.8f, 0.98f), inner = At(Mathf.PI * 0.2f, 0.98f);
        float Turn(Vector3 p) => Mathf.Atan2(p.x, p.z - b.headZ) * Mathf.Rad2Deg;
        var path = new List<(Vector3, Vector3)> { (outer, Way(Turn(outer))) };

        // How high it runs, by degrees round from his left temple.
        (float turn, float up)[] line = { (-44f, 0.014f), (-74f, 0.016f), (-120f, 0.017f), (-170f, 0.021f), (-195f, 0.026f), (-245f, 0.039f), (-290f, 0.046f), (-310f, 0.044f), (-328f, 0.038f), (-346f, 0.029f), (-366f, 0.0185f) };

        for (float turn = -44f; turn >= -362f; turn -= 6f)
        {
            int k = System.Array.FindLastIndex(line, p => p.turn >= turn);
            float up = k + 1 < line.Length ? Mathf.Lerp(line[k].up, line[k + 1].up, Mathf.InverseLerp(line[k].turn, line[k + 1].turn, turn)) : line[k].up;
            Vector3 from = middle + Vector3.up * up, out2 = Way(turn);
            path.Add((from + out2 * (b.Reach(from, out2, 0.055f, 0.15f) + (turn < -318f ? 0.0042f : 0.0024f)), out2));
        }

        path.Add((inner, Way(Turn(inner))));
        f.Band(patch, 0.0072f, 0.0018f, false, 0f, 1, path.ToArray());
        return f;
    }

    // An old cut through his left brow and down the cheek, healed; the eye is whole.
    private static void Scar(Facets f, Figure b)
    {
        Color seam = new Color(0.4f, 0.185f, 0.155f), healed = new Color(0.59f, 0.335f, 0.285f);
        Vector3 eye = b.eyes[0];

        Vector3 At(float y, float off, float aside = 0f)
        {
            // Aslant, and not quite straight.
            float x = eye.x + y * 0.17f + Mathf.Sin(y * 130f) * 0.0009f + aside;
            (Vector3 at, Vector3 outward) = b.Front(x, eye.y + y);
            return at + outward * off;
        }

        foreach ((float from, float to) in new[] { (0.04f, 0.0095f), (-0.0095f, -0.049f) })
        {
            (Vector3, float, float)[] Line(float wide, float high, float off) => Enumerable.Range(0, 12).Select(i =>
            {
                // Pointed at its far end, open towards the eye.
                float t = i / 11f, far = Mathf.Abs(from) > Mathf.Abs(to) ? 1f - t : t;
                return (At(Mathf.Lerp(from, to, t), off), Mathf.Lerp(wide, wide * 0.18f, far * far), Mathf.Lerp(high, high * 0.5f, far));
            }).ToArray();
            f.Sweep(seam, 6, 0.9f, Vector3.forward, false, Line(0.0034f, 0.0012f, 0.0003f));
            f.Sweep(healed, 6, 0.9f, Vector3.forward, false, Line(0.0017f, 0.0013f, 0.0008f));
        }

        // Where it was stitched.
        foreach (float y in new[] { 0.027f, -0.0195f, -0.028f, -0.0365f })
            f.Sweep(seam, 5, 1f, Vector3.forward, false, (At(y + 0.0006f, 0.0004f, -0.0062f), 0.0007f, 0.0007f), (At(y, 0.0013f), 0.0009f, 0.001f), (At(y - 0.0006f, 0.0004f, 0.0062f), 0.0007f, 0.0007f));
    }

    // lenses.png: Germans above, British below: gas mask, Raider, Tank Hunter, Flame Trooper,
    // and the Infiltrator from the front and from his left.
    private static void LensPictures(AnimatorController controller, Avatar avatar, StringBuilder log)
    {
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        var who = new[] { PlayerClass.Assault, PlayerClass.Assault, PlayerClass.Scout, PlayerClass.Engineer, PlayerClass.Officer, PlayerClass.Officer };

        for (int row = 0; row < 2; row++)
        for (int i = 0; i < who.Length; i++)
        {
            Team team = row == 0 ? Team.CentralPowers : Team.AlliedPowers;
            Soldier man = Soldier.Spawn(row == 0 ? CentralSoldier : AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            bool masked = i == 0 || i == 3;
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who[i], 7, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => masked);
            if (i > 0) SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteRules.For(who[i]), man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(masked);
            face.Settle();
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, 300f + row * 40f), from = i == 5 ? new Vector3(-0.24f, 0f, 0.32f) : i == 4 ? new Vector3(0.05f, -0.02f, 0.42f) : new Vector3(-0.2f, 0.06f, 0.66f);
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; },
                () => { Vector3 eyes = man.Bone(HumanBodyBones.Head).position + Vector3.up * 0.045f; return (eyes + from, eyes); }));
        }

        Sheet("Builds/soldier-shots", "lenses", who.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "lenses", who.Length, shots.ToArray());
        shots.Clear();

        // spikes.png: the German elites close, by class.
        for (int i = 0; i < 6; i++)
        {
            var whose = (PlayerClass)System.Enum.GetValues(typeof(PlayerClass)).GetValue(i);
            EliteKind kind = EliteRules.For(whose);
            bool proof = EliteRules.Get(kind).GasProof;
            Soldier man = Soldier.Spawn(CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, Team.CentralPowers, SoldierLookRules.Get(whose, 7, false), man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.CentralPowers, man.root, () => proof);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.CentralPowers, kind, man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(proof);
            face.Settle();
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, 520f);
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + new Vector3(0.42f, 1.66f, 1.1f), at + Vector3.up * 1.57f)));
        }

        Sheet("Builds/soldier-shots", "spikes", 6, shots.ToArray());
        Sheet("Builds/soldier-shots", "spikes", 6, shots.ToArray());
        shots.Clear();

        // officer.png: the British elite Officer from all sides, the sword at his hip.
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        (Vector3 from, Vector3 to)[] views = { (new Vector3(-0.8f, 1.5f, 2.6f), new Vector3(0f, 0.95f, 0f)), (new Vector3(-0.15f, 1.42f, 1.05f), new Vector3(0f, 1.36f, 0f)), (new Vector3(-0.75f, 1.35f, 0.85f), new Vector3(0f, 1.28f, 0f)),
            (new Vector3(0.95f, 1.35f, 0.75f), new Vector3(0f, 1.25f, 0f)), (new Vector3(-0.5f, 1.5f, -1.6f), new Vector3(0f, 1.2f, 0f)), (new Vector3(0.1f, 1.72f, 0.62f), new Vector3(0f, 1.69f, 0f)) };

        for (int i = 0; i < views.Length; i++)
        {
            Soldier man = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierLooks looks = SoldierLookRules.Get(PlayerClass.Officer, 7, false);
            looks.Tool = DigTool.Sword;
            looks.Mud = 0.3f;
            SoldierKit.Dress(man.root, man.animator, helmet, Team.AlliedPowers, looks, man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.AlliedPowers, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.AlliedPowers, EliteKind.Infiltrator, man.driver);
            man.driver.SetPrimary(visuals.GetWorld(WeaponId.Pistol, Team.AlliedPowers));
            man.driver.SetItem(3, visuals.GetItem(WeaponVisuals.AlliedSword));
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, 420f);
            (Vector3 from, Vector3 to) = views[i];
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + to)));
        }

        Sheet("Builds/soldier-shots", "officer", views.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "officer", views.Length, shots.ToArray());
    }
}
