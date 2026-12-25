using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The Officer's sword, which he may take for his shovel (DigTool.Sword; the user's wish):
// the British one straight, its steel guard pierced; the German one a little bent, with a
// brass bow and eagle. The scabbard hangs at his left hip, the sword in it while it is not
// in his hand (WeaponVisuals.WorldItem.sheath). No pack has one, so they are made here.
// Batch SwordsFromCommandLine makes them anew, fits only these two and renders
// Builds/soldier-shots/swords.png (others) and swords-fp.png (his own view).
public static partial class SoldierAnimationSetup
{
    private static readonly string[] Swords = { WeaponVisuals.AlliedSword, WeaponVisuals.CentralSword };

    private static readonly Color Polished = new Color(0.5f, 0.52f, 0.525f), Groove = new Color(0.4f, 0.415f, 0.42f), Fishskin = new Color(0.115f, 0.112f, 0.11f),
        Tan = new Color(0.265f, 0.178f, 0.112f), TanDark = new Color(0.2f, 0.135f, 0.088f), Blacked = new Color(0.12f, 0.123f, 0.126f), Silver = new Color(0.55f, 0.55f, 0.53f);

    private const float BladeFrom = 0.066f, BladeTip = 0.85f;

    // Metres. The hand is at 0, the blade along +z, its edge and the bow at -y, the back
    // of his hand at +x.
    private static Vector3 AlongBlade(bool allied, float z)
    {
        float t = Mathf.Max(0f, z - BladeFrom) / (BladeTip - BladeFrom);
        return new Vector3(0f, allied ? 0f : 0.03f * t * t, z);
    }

    private static GameObject SwordThing(bool allied, bool sheath, bool anew = false)
    {
        string name = (allied ? "Sword_Eng" : "Sword_Ger") + (sheath ? "_Scabbard" : ""), path = EquipmentFolder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null && !anew) return made;
        var parts = new Facets { fine = true };
        if (sheath) ScabbardParts(parts, allied); else SwordParts(parts, allied);
        return parts.Save(name, path);
    }

    // From the plate before the hand round to the pommel; u = -1..1 across.
    private static Vector3 Guard(float u, float v, float wide, float narrow, float turned)
    {
        float a = 1f - v, b = 3f * a * a * v, c = 3f * a * v * v, d = v * v * v;
        a = a * a * a;
        float z = a * 0.064f + b * 0.074f + c * -0.012f + d * -0.071f, r = a * 0.014f + b * 0.078f + c * 0.092f + d * 0.0145f;
        float round = (turned + u * Mathf.Lerp(wide, narrow, Mathf.SmoothStep(0f, 1f, v))) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Sin(round) * r, -Mathf.Cos(round) * r, z);
    }

    private static void SwordParts(Facets f, bool allied)
    {
        // ---- The blade ----
        const int steps = 16;
        var blade = new List<(Vector3, float, float)>();

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps, z = Mathf.Lerp(BladeFrom, BladeTip - 0.055f, t);
            blade.Add((AlongBlade(allied, z), Mathf.Lerp(0.0036f, 0.0022f, t), Mathf.Lerp(0.0142f, 0.0104f, t)));
        }

        // To its point: in the middle, the German one's nearer the back.
        foreach ((float back, float high) in new[] { (0.036f, 0.0092f), (0.02f, 0.007f), (0.008f, 0.0038f), (0f, 0.0004f) })
            blade.Add((AlongBlade(allied, BladeTip - back) + Vector3.up * (allied ? 0f : (0.0098f - high) * 0.7f), 0.002f * high / 0.0092f, high));

        f.Sweep(Polished, 8, 1.15f, Vector3.up, false, blade.ToArray());

        // The groove along either side and the short square piece by the guard.
        foreach (int side in Sides)
        {
            var groove = Enumerable.Range(0, 13).Select(i =>
            {
                float t = i / 12f, z = Mathf.Lerp(BladeFrom + 0.03f, 0.62f, t);
                float thick = Mathf.Lerp(0.0036f, 0.0026f, t);
                return (AlongBlade(allied, z) + new Vector3(side * thick * 0.93f, allied ? 0f : 0.002f, 0f), 0.0004f, Mathf.Lerp(0.0042f, 0.0016f, t));
            }).ToArray();
            f.Sweep(Groove, 6, 0.7f, Vector3.up, false, groove);
        }

        f.Turned(Polished, AlongBlade(allied, BladeFrom + 0.016f), new Vector3(0.0082f, 0.0282f, 0.03f), Quaternion.identity, 0.0012f);

        Color metal = allied ? Polished : Brass, seam = allied ? Worn : new Color(0.42f, 0.34f, 0.19f);

        // ---- The grip: fishskin, wound with wire ----
        f.Sweep(Fishskin, 14, 0.9f, Vector3.up, false, (new Vector3(0f, 0f, -0.058f), 0.0112f, 0.0138f), (new Vector3(0f, 0f, -0.04f), 0.0122f, 0.0148f), (new Vector3(0f, 0f, -0.01f), 0.0132f, 0.0162f),
            (new Vector3(0f, 0f, 0.02f), 0.0126f, 0.0155f), (new Vector3(0f, 0f, 0.05f), 0.0112f, 0.0138f), (new Vector3(0f, 0f, 0.06f), 0.0108f, 0.0132f));

        for (int i = 0; i < 12; i++)
        {
            float z = -0.051f + i * 0.0092f, t = Mathf.InverseLerp(0.07f, 0f, Mathf.Abs(z + 0.008f));
            float wide = Mathf.Lerp(0.0104f, 0.0136f, t), high = Mathf.Lerp(0.0128f, 0.0166f, t);
            var turn = Enumerable.Range(0, 14).Select(s => { float a = s * Mathf.PI * 2f / 14f; return (new Vector3(Mathf.Cos(a) * wide, Mathf.Sin(a) * high, z + Mathf.Sin(a) * 0.0015f), 0.0008f, 0.0008f); }).ToArray();
            f.Sweep(allied ? Silver : Brass, 4, 1f, Vector3.forward, true, turn);
        }

        // Its back, the ferrule before the hand and the pommel with its button.
        f.Sweep(metal, 8, 0.8f, Vector3.up, false, (new Vector3(0f, 0.0125f, 0.06f), 0.0062f, 0.0028f), (new Vector3(0f, 0.0155f, 0.03f), 0.0068f, 0.003f), (new Vector3(0f, 0.0168f, -0.005f), 0.0072f, 0.003f),
            (new Vector3(0f, 0.0155f, -0.035f), 0.0078f, 0.0034f), (new Vector3(0f, 0.0125f, -0.058f), 0.0092f, 0.0044f));
        f.Sweep(metal, 14, 0.9f, Vector3.up, false, (new Vector3(0f, 0f, 0.05f), 0.0116f, 0.0142f), (new Vector3(0f, 0f, 0.052f), 0.0128f, 0.0154f), (new Vector3(0f, 0f, 0.062f), 0.0128f, 0.0154f));
        f.Sweep(metal, 14, 0.9f, Vector3.up, false, (new Vector3(0f, 0f, -0.052f), 0.012f, 0.0146f), (new Vector3(0f, 0f, -0.0545f), 0.0138f, 0.0165f), (new Vector3(0f, 0.0004f, -0.063f), 0.0142f, 0.0172f),
            (new Vector3(0f, 0.001f, -0.072f), 0.0126f, 0.0154f), (new Vector3(0f, 0.0015f, -0.0785f), 0.0085f, 0.0105f), (new Vector3(0f, 0.0018f, -0.081f), 0.004f, 0.005f));
        f.Lathe(seam, new Vector3(0f, 0.0018f, -0.0795f), Vector3.back, 10, (0f, 0.0044f), (0.0025f, 0.0042f), (0.0045f, 0.0028f), (0.0052f, 0f));

        // The plate the blade comes through.
        f.Sweep(metal, 18, 1f, Vector3.up, false, (new Vector3(0f, 0f, 0.0612f), 0.0212f, 0.0262f), (new Vector3(0f, 0f, 0.0622f), 0.0225f, 0.0275f), (new Vector3(0f, 0f, 0.0645f), 0.0225f, 0.0275f), (new Vector3(0f, 0f, 0.0658f), 0.0205f, 0.0255f));

        if (allied) BritishGuard(f); else GermanGuard(f, seam);
    }

    private static void BritishGuard(Facets f)
    {
        // Half a basket over the back of his hand, narrowing to a bow; leather inside.
        Vector3 On(float u, float v) => Guard(u, v, 84f, 11f, 24f);
        f.Sheet(Polished, On, new Vector2(-1f, 1f), new Vector2(0f, 1f), 14, 18, 0.0016f, Vector3.zero, 0f, TanDark);

        foreach (float u in new[] { -1f, 1f })
            f.Sweep(Polished, 6, 1f, Vector3.right, false, Enumerable.Range(0, 19).Select(i => (On(u, i / 18f), 0.0021f, 0.0021f)).ToArray());

        // Pierced: slim slots side by side, in two rows.
        foreach (bool upper in new[] { true, false })
        for (int slot = -4; slot <= 4; slot++)
        {
            float from = slot * 0.2f - 0.055f, to = slot * 0.2f + 0.055f, low = upper ? 0.14f + Mathf.Abs(slot) * 0.012f : 0.5f, high = upper ? 0.42f : 0.78f - Mathf.Abs(slot) * 0.025f;
            if (upper && slot == 0) high = 0.27f;

            Vector3 Hole(float u, float v)
            {
                float across = (u - (from + to) * 0.5f) / ((to - from) * 0.5f);
                return On(u, Mathf.Lerp((low + high) * 0.5f, v, Mathf.Sqrt(1f - 0.72f * across * across)));
            }

            f.Sheet(Dark, Hole, new Vector2(Mathf.Min(from, to), Mathf.Max(from, to)), new Vector2(low, high), 4, 5, 0.0004f, Vector3.zero, 0.0005f);
        }

        // The crown and cypher in the middle of it.
        Vector3 mark = On(0f, 0.36f), way = (mark - new Vector3(0f, 0f, 0.012f)).normalized;
        f.Lathe(Polished, mark - way * 0.0004f, way, 12, (0f, 0.0085f), (0.0014f, 0.0082f), (0.0022f, 0.0062f), (0.0024f, 0f));
        f.Ball(Silver, mark + way * 0.0022f, 0.0036f, 8, 4);

        // A leather knot wound round the bow, its acorn against it.
        for (int i = 0; i < 4; i++)
        {
            float v = 0.8f + i * 0.026f;
            Vector3 at = Guard(0f, v, 84f, 11f, 24f), along = (Guard(0f, v + 0.02f, 84f, 11f, 24f) - at).normalized;
            f.Ring(i % 2 == 0 ? Tan : TanDark, at, along, 0.0062f - i * 0.0004f, 0.0021f, 10, 6);
        }

        Vector3 hangs = Guard(0.2f, 0.79f, 84f, 11f, 24f) + new Vector3(0.004f, -0.005f, 0f);
        f.Lathe(Tan, hangs, new Vector3(0.15f, -0.25f, 1f), 10, (0f, 0.003f), (0.006f, 0.0052f), (0.014f, 0.0058f), (0.02f, 0.0046f), (0.024f, 0f));
    }

    private static void GermanGuard(Facets f, Color seam)
    {
        // A flat bow from the plate to the pommel, ridged, with two branches at its side.
        (Vector3, float, float) Bow(float turned, float v, float wide, float high) => (Guard(0f, v, 0f, 0f, turned), wide, high);
        Vector3 outward = Vector3.right;
        f.Sweep(Brass, 8, 0.7f, outward, false, Enumerable.Range(0, 21).Select(i => Bow(4f, i / 20f, 0.0024f, Mathf.Lerp(0.0078f, 0.0056f, i / 20f))).ToArray());
        f.Sweep(seam, 6, 1f, outward, false, Enumerable.Range(1, 18).Select(i => { (Vector3 at, float w, float h) = Bow(4f, i / 20f, 0.0012f, 0.0018f); return (at + (at - new Vector3(0f, 0f, at.z)).normalized * 0.0022f, w, h); }).ToArray());

        foreach ((float turned, float till) in new[] { (46f, 0.72f), (84f, 0.6f) })
        {
            // Out from the plate and back into the bow.
            f.Sweep(Brass, 8, 1f, outward, false, Enumerable.Range(0, 15).Select(i =>
            {
                float v = i / 14f * till, back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1f, i / 14f));
                return Bow(Mathf.Lerp(turned, 6f, back), v, 0.0026f, 0.0026f);
            }).ToArray());
        }

        // The shell at the side of his hand with the eagle on it.
        Vector3 Shell(float u, float v) => Guard(u, v, 38f, 26f, 62f);
        f.Sheet(Brass, Shell, new Vector2(-1f, 1f), new Vector2(0.04f, 0.33f), 8, 7, 0.0016f, Vector3.zero, 0.0008f);
        Vector3 mark = Shell(0f, 0.2f), out1 = (mark - new Vector3(0f, 0f, 0.03f)).normalized, up = Vector3.ProjectOnPlane(Vector3.up, out1).normalized;
        Quaternion facing = Quaternion.LookRotation(out1, up);
        mark += out1 * 0.0014f;
        f.Turned(seam, mark, new Vector3(0.0062f, 0.0125f, 0.0026f), facing, 0.0008f);
        f.Turned(seam, mark + up * 0.0082f, new Vector3(0.0034f, 0.005f, 0.0024f), facing, 0.0007f);
        foreach (int side in Sides)
        for (int i = 0; i < 4; i++)
            f.Turned(seam, mark + facing * new Vector3(side * (0.0062f + i * 0.0026f), 0.0028f - i * 0.0004f, -0.0002f), new Vector3(0.0022f, 0.0125f - i * 0.0018f, 0.002f), facing * Quaternion.Euler(0f, 0f, side * (12f + i * 8f)), 0.0005f);

        // The other end of the plate, curled over his thumb.
        f.Sweep(Brass, 8, 0.85f, outward, false, (new Vector3(0f, 0.022f, 0.0632f), 0.0026f, 0.0064f), (new Vector3(0f, 0.034f, 0.0655f), 0.0027f, 0.0058f), (new Vector3(0f, 0.044f, 0.0715f), 0.0027f, 0.005f), (new Vector3(0f, 0.0485f, 0.0785f), 0.0026f, 0.0044f));
        f.Ball(Brass, new Vector3(0f, 0.0495f, 0.0815f), 0.0056f, 10, 6);

        // The silver knot wound round the bow, its acorn against it.
        for (int i = 0; i < 5; i++)
        {
            float v = 0.76f + i * 0.026f;
            Vector3 at = Guard(0f, v, 0f, 0f, 4f), along = (Guard(0f, v + 0.02f, 0f, 0f, 4f) - at).normalized;
            f.Ring(i == 2 ? Red : i % 2 == 0 ? Silver : LinenDark, at, along, 0.0068f, 0.0021f, 10, 6);
        }

        Vector3 hangs = Guard(0f, 0.74f, 0f, 0f, 14f) + new Vector3(0.0035f, -0.005f, 0f);
        f.Lathe(Silver, hangs, new Vector3(0.12f, -0.25f, 1f), 10, (0f, 0.003f), (0.004f, 0.0056f), (0.007f, 0.005f), (0.0085f, 0.0062f), (0.018f, 0.0064f), (0.025f, 0.0042f), (0.028f, 0f));
    }

    // Brown leather with a steel tip, or blackened steel; the loop it hangs in is the belt's.
    private static void ScabbardParts(Facets f, bool allied)
    {
        Color body = allied ? Tan : Blacked, metal = allied ? Worn : Steel;
        const float from = BladeFrom + 0.004f, to = BladeTip + 0.03f;
        (Vector3, float, float) Cut(float z, float more) { float t = Mathf.InverseLerp(from, to, z); return (AlongBlade(allied, z), Mathf.Lerp(0.0092f, 0.0072f, t) + more, Mathf.Lerp(0.0205f, 0.0158f, t) + more); }
        f.Sweep(body, 12, 0.85f, Vector3.up, false, Enumerable.Range(0, 17).Select(i => Cut(Mathf.Lerp(from, to - 0.02f, i / 16f), 0f)).ToArray());

        // The mouth, the tip and its shoe.
        f.Sweep(metal, 12, 0.85f, Vector3.up, false, Cut(from - 0.0015f, 0f), Cut(from - 0.0005f, 0.0018f), Cut(from + 0.03f, 0.0016f), Cut(from + 0.032f, 0.0002f));
        f.Sweep(metal, 12, 0.85f, Vector3.up, false, Cut(to - (allied ? 0.12f : 0.05f), 0.0002f), Cut(to - (allied ? 0.118f : 0.048f), 0.0014f), Cut(to - 0.03f, 0.0012f), Cut(to - 0.012f, 0f), (AlongBlade(allied, to), 0.004f, 0.009f));
        f.Turned(metal, AlongBlade(allied, to + 0.001f), new Vector3(0.0062f, 0.0265f, 0.007f), Quaternion.identity, 0.002f);

        if (allied)
        {
            // Its seam at the back.
            f.Sweep(TanDark, 6, 0.8f, Vector3.right, false, Enumerable.Range(0, 11).Select(i => (AlongBlade(true, Mathf.Lerp(from + 0.034f, to - 0.125f, i / 10f)) + new Vector3(-0.0088f, 0f, 0f), 0.0022f, 0.0012f)).ToArray());
        }

        foreach (float z in allied ? new float[0] : new[] { 0.15f, 0.155f }) f.Sweep(metal, 12, 0.85f, Vector3.up, false, Cut(z - 0.0045f, 0.0002f), Cut(z - 0.004f, 0.0016f), Cut(z, 0.0016f), Cut(z + 0.0005f, 0.0002f));

        // The frog: a sleeve of leather, stitched, and its flap up to the belt on his side.
        Color frog = allied ? TanDark : new Color(0.15f, 0.12f, 0.1f), stitch = new Color(0.36f, 0.29f, 0.2f);
        f.Sweep(frog, 12, 0.8f, Vector3.up, false, Cut(0.112f, 0.0008f), Cut(0.113f, 0.0034f), Cut(0.205f, 0.0032f), Cut(0.206f, 0.0008f));
        foreach (float z in new[] { 0.12f, 0.198f })
        for (int i = 0; i < 9; i++) f.Turned(stitch, new Vector3(0.0126f, AlongBlade(allied, z).y - 0.0135f + i * 0.0034f, z), new Vector3(0.0008f, 0.002f, 0.0008f), Quaternion.identity, 0f);
        f.Cut(frog, -0.0165f, -0.0125f, 0.0012f, (0.2f, -0.002f), (0.17f, 0.016f), (0.112f, 0.052f), (0.086f, 0.028f), (0.112f, -0.018f), (0.15f, -0.019f));
        foreach ((float z, float y) in new[] { (0.112f, 0.038f), (0.132f, 0.014f) }) f.Rivet(Brass, new Vector3(-0.0125f, y, z), Vector3.right, 0.0042f);
    }

    // ---- On his belt ----

    // At the left hip, hilt before him, tip behind and a little out from his leg.
    private static void HangSword(WeaponVisuals.WorldItem item, bool allied, StringBuilder log)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        Soldier soldier = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
        soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol);
        Transform hips = soldier.Bone(HumanBodyBones.Hips);
        Vector3 at = hips.position;
        float belt = at.y + 0.02f;
        float side = soldier.BodyPoints().Where(p => Mathf.Abs(p.y - belt + 0.05f) < 0.06f && Mathf.Abs(p.z - at.z) < 0.09f && p.x > at.x - 0.3f).Min(p => p.x);
        Vector3 blade = new Vector3(-0.1f, -Mathf.Cos(48f * Mathf.Deg2Rad), -Mathf.Sin(48f * Mathf.Deg2Rad)).normalized;
        Vector3 back = Vector3.ProjectOnPlane(new Vector3(-0.05f, 1f, -0.1f), blade).normalized; // the edge down and ahead
        Quaternion turn = Quaternion.LookRotation(blade, back);
        Vector3 frog = new Vector3(side - 0.012f, belt - 0.045f, at.z + 0.02f);
        Vector3 origin = frog - turn * new Vector3(-0.0165f, 0f, 0.14f);
        Relative(hips, origin, turn, 1f, out item.stowPosition, out item.stowEuler, out item.stowScale);
        item.sheath = SwordThing(allied, true);
        log.AppendFormat("  {0}: at the hip, {1:0.00} m out, tip {2:0.00} m over the ground\n", item.id, at.x - side, (origin + turn * AlongBlade(allied, BladeTip + 0.03f)).y - soldier.root.transform.position.y);
        Object.DestroyImmediate(soldier.root);
    }

    public static void SwordsFromCommandLine()
    {
        var log = new StringBuilder("[Swords]\n");

        foreach (bool allied in new[] { true, false })
        foreach (bool sheath in new[] { false, true })
        {
            GameObject made = SwordThing(allied, sheath, true);
            log.AppendFormat("  {0}: {1} triangles\n", made.name, made.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh.triangles.Length / 3));
        }

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, avatar, log);
        visuals.worldItems = visuals.worldItems.Where(i => !Swords.Contains(i.id)).ToArray();
        FitItems(visuals, soldier, false, log);
        FitFirstPersonArms(visuals, soldier, log);

        // Everything else as it was.
        visuals.itemHandPosition = before.itemHandPosition;
        visuals.itemHandEuler = before.itemHandEuler;
        visuals.armsPosition = before.armsPosition;
        visuals.worldItems = visuals.worldItems.Select(i => Swords.Contains(i.id) ? i : before.worldItems.First(b => b.id == i.id)).ToArray();
        EditorUtility.SetDirty(visuals);

        // His satchel makes room for it.
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        foreach (SoldierKit.Item bag in kit.sides.SelectMany(s => s.items).Where(i => i.name == "Satchel")) bag.digTool = (int)DigTool.Shovel;
        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        Object.DestroyImmediate(soldier.root);
        SwordPictures(visuals, controller, avatar, log);
        SwordsOwnView(visuals, log);
        Debug.Log(log.ToString());
        Finished();
    }

    private static void SwordPictures(WeaponVisuals visuals, AnimatorController controller, Avatar avatar, StringBuilder log)
    {
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        Soldier man = null;

        foreach (bool allied in new[] { true, false })
        {
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;

            void Dress(int slot, bool crouched, float speed, HeldAction task, float t, float pitch = 0f)
            {
                if (man != null) Object.DestroyImmediate(man.root);
                man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(x => x.name.StartsWith("Chr_Attach") && x.name.Contains("Helmet"));
                SoldierLooks looks = SoldierLookRules.Get(PlayerClass.Officer, 5, false);
                looks.Tool = DigTool.Sword;
                SoldierKit.Dress(man.root, man.animator, helmet, team, looks, man.driver);
                var loadout = new Loadout { primary = visuals.GetWorld(WeaponId.Pistol, Team.Neutral) ?? visuals.GetWorld(WeaponId.Pistol, team) };
                loadout.items[3] = visuals.GetItem(WeaponVisuals.ToolItemId(DigTool.Sword, team));
                Carry(visuals, man, loadout);
                man.Pose(new Vector2(0f, speed), false, crouched ? 1f : 0f, pitch, null, 0f, slot == 3 ? HeldStance.Tool : HeldStance.Pistol, slot, task, t);
            }

            (Vector3, Vector3) Front() => (new Vector3(-1.7f, 1.45f, 2.1f), new Vector3(0f, 0.95f, 0f));
            (Vector3, Vector3) Left() => (new Vector3(-2.7f, 1.2f, 0.1f), new Vector3(0f, 0.95f, 0f));
            (Vector3, Vector3) Hand() { Vector3 h = man.Bone(HumanBodyBones.RightHand).position; return (h + new Vector3(0.55f, 0.2f, 0.45f), h + Vector3.up * 0.02f); }
            (Vector3, Vector3) Hip() { Vector3 h = man.Bone(HumanBodyBones.Hips).position; return (h + new Vector3(-0.85f, 0.2f, 0.55f), h + new Vector3(-0.15f, -0.08f, 0f)); }
            float swing = 1f / HeldActionRules.SwingSeconds;
            shots.Add((() => Dress(3, false, 0f, HeldAction.None, 0f), Front));
            shots.Add((() => Dress(3, false, 0f, HeldAction.None, 0f), Hand));
            shots.Add((() => Dress(3, false, 0f, HeldAction.Swing, 0.3f * swing), Front));
            shots.Add((() => Dress(3, false, 0f, HeldAction.Swing, 0.45f * swing), Front));
            shots.Add((() => Dress(1, false, 0f, HeldAction.None, 0f), Hip));
            shots.Add((() => Dress(1, false, 0f, HeldAction.None, 0f), Left));
            shots.Add((() => Dress(1, true, 0f, HeldAction.None, 0f), Left));
            shots.Add((() => Dress(1, false, 1f, HeldAction.None, 0.3f), Left));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "swords", 8, shots.ToArray());
        Sheet("Builds/soldier-shots", "swords", 8, shots.ToArray());
        if (man != null) Object.DestroyImmediate(man.root);
    }

    // swords-fp.png: carried, raised, landing, landed; and the swords alone.
    private static void SwordsOwnView(WeaponVisuals visuals, StringBuilder log)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        var eye = new GameObject("Eye");
        eye.transform.position = new Vector3(0f, 1.6f, 0f);
        Camera cam = eye.AddComponent<Camera>();
        cam.nearClipPlane = 0.02f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
        var motion = new GameObject("ViewMotion").transform;
        motion.SetParent(eye.transform, false);
        const int width = 520, height = 325;
        float[] times = { -1f, 0.3f, 0.38f, 0.45f };
        var sheet = new Texture2D(width * (times.Length + 1), height * 2, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int row = 0; row < 2; row++)
        {
            WeaponVisuals.WorldItem item = visuals.GetItem(Swords[row]);
            cam.fieldOfView = 80f;
            GameObject shown = Object.Instantiate(item.model, motion);
            shown.transform.SetLocalPositionAndRotation(item.fpPosition, Quaternion.Euler(item.fpEuler));
            shown.transform.localScale = Vector3.one * item.fpScale;
            GameObject armsRoot = Object.Instantiate(row == 0 ? visuals.alliedArms : visuals.centralArms, eye.transform);
            armsRoot.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(armsRoot);
            foreach (SkinnedMeshRenderer skin in armsRoot.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var held = new FirstPersonView.Held { model = shown.transform, grips = item.grips, stance = item.stance, weapon = false, edged = true, oneHanded = true };

            for (int i = 0; i <= times.Length; i++)
            {
                if (i < times.Length)
                {
                    motion.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    HeldPose pose = HeldActionRules.Evaluate(times[i] < 0f ? HeldAction.None : HeldAction.Swing, Mathf.Max(0f, times[i]) / HeldActionRules.SwingSeconds);
                    FirstPersonView.PlaceMotionRoot(motion, held, pose, Vector3.zero, Vector3.zero);
                    SettleArms(arms, held.stance, false);
                    FirstPersonView.PoseArms(arms, held, pose, cam.transform, 0.085f, 0.03f);
                }
                else
                {
                    // The hilt by itself, from the back of his hand.
                    armsRoot.SetActive(false);
                    motion.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                    cam.fieldOfView = 24f;
                    shown.transform.SetLocalPositionAndRotation(new Vector3(-0.05f, 0.02f, 0.6f), Quaternion.LookRotation(new Vector3(0.93f, 0f, 0.36f), Vector3.up) * Quaternion.Euler(0f, 0f, 0f));
                    shown.transform.localScale = Vector3.one;
                }

                cam.Render();
                cam.Render();
                RenderTexture.active = rt;
                sheet.ReadPixels(new Rect(0, 0, width, height), i * width, (1 - row) * height);
            }

            Object.DestroyImmediate(armsRoot);
            Object.DestroyImmediate(shown);
        }

        sheet.Apply();
        File.WriteAllBytes("Builds/soldier-shots/swords-fp.png", sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
    }
}
