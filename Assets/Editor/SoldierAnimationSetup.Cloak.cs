using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The Flame Trooper's fireproof cloak and hood (the user's wish): heavy woven asbestos,
// quilted, scorched along its hem, a short cape over the shoulders and his side's piping. Made
// round him with his arms hanging, as cloth is fitted, and skinned by hand (WornCloak), so
// that it goes with his arms and swings clear of his legs. gasmasks.png shows FireLooks by
// number; FireLook = the one in the game.
public static partial class SoldierAnimationSetup
{
    private const int FireLook = 0;

    private static readonly (string name, Color allied, Color central, float hem, bool draped, bool roll, float burnt)[] FireLooks =
    {
        ("Asbestos, scorched", new Color(0.385f, 0.352f, 0.288f), new Color(0.312f, 0.326f, 0.318f), 0.47f, true, true, 1f),
        ("Asbestos, pale", new Color(0.53f, 0.505f, 0.44f), new Color(0.462f, 0.48f, 0.47f), 0.47f, true, true, 0.6f),
        ("Black leather", new Color(0.148f, 0.127f, 0.108f), new Color(0.112f, 0.118f, 0.12f), 0.47f, true, true, 0f),
        ("Uniform cloth", new Color(0.306f, 0.27f, 0.202f), new Color(0.222f, 0.232f, 0.22f), 0.47f, true, true, 0.8f),
        ("Asbestos, long", new Color(0.385f, 0.352f, 0.288f), new Color(0.312f, 0.326f, 0.318f), 0.3f, true, false, 1f),
        ("Asbestos, close hood", new Color(0.385f, 0.352f, 0.288f), new Color(0.312f, 0.326f, 0.318f), 0.62f, false, true, 1f),
    };

    private static readonly Color Char = new Color(0.098f, 0.086f, 0.077f);

    // The same man with his arms hanging. Call the way back when done.
    private static System.Action ArmsDown(Animator animator)
    {
        var arms = new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm }.Select(animator.GetBoneTransform).ToArray();
        Quaternion[] was = arms.Select(a => a.rotation).ToArray();

        foreach (Transform arm in arms)
        {
            Transform elbow = arm.GetChild(0);
            foreach (HumanBodyBones bone in new[] { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm }) if (animator.GetBoneTransform(bone).IsChildOf(arm)) elbow = animator.GetBoneTransform(bone);
            arm.rotation = Quaternion.FromToRotation(elbow.position - arm.position, new Vector3(Mathf.Sign(arm.position.x) * 0.2f, -1f, 0.03f)) * arm.rotation;
        }

        return () => { for (int i = 0; i < arms.Length; i++) arms[i].rotation = was[i]; };
    }

    private const float CloakOver = 0.3f; // the share of it that lies over his shoulders

    // What hangs from his shoulders, all round but for the opening in front: u from one edge of
    // it (-1) round his back to the other (1), v from the collar (0) to the hem (1).
    private static System.Func<float, float, Vector3> Draped(Figure b, System.Func<float, float> Open, System.Func<float, float> Hem, float folds = 1f)
    {
        var middle = new Vector3(0f, b.shoulderY - 0.13f, b.middleZ);
        const int across = 50;
        const float over = CloakOver, near = 14f; // the share of it that lies over his shoulders; how steep it leaves them

        float Turn(float u, float v) => 180f + u * (180f - Open(v));
        Vector3 To(float turn, float v) { float rise = Mathf.Lerp(66f, near, v / over) * Mathf.Deg2Rad; return Way(turn) * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise); }
        System.Func<float, float, float> top = Even(across, 10, (u, v) => b.Reach(middle, To(Turn(u, v * over), v * over), 0.1f, 0.34f), true, false, 3);
        var neck = new Vector3(0f, b.neckY - 0.014f, b.headZ - 0.012f);
        System.Func<float, float, float> round = Even(24, 1, (u, v) => b.Reach(neck, Way(u * 180f), 0.055f, 0.086f), true, true, 3);
        Vector3 Over(float u, float v)
        {
            float turn = Turn(u, v);
            Vector3 collar = neck + Way(turn) * (round(Mathf.DeltaAngle(0f, turn) / 180f, 0f) + 0.008f);
            return Vector3.Lerp(collar, middle + To(turn, v) * (top(u, v / over) + 0.012f + 0.022f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - 0.62f) / 0.24f, 2f)) * Mathf.Clamp01(v * 8f)), Mathf.SmoothStep(0f, 1f, v / over * 2.6f)); // room for his shoulders as his arms come up
        }

        // From there it hangs: never inwards again, whatever is under it (down to his elbows).
        float elbow = b.lower[0].position.y - 0.02f;
        System.Func<float, float, float> side = Even(across, 12, (u, k) => b.Reach(new Vector3(0f, Mathf.Lerp(middle.y + 0.05f, elbow, k), b.middleZ), Way(Turn(u, Mathf.Lerp(over, 0.6f, k))), 0.1f, 0.37f), true, false, 3);

        Vector3 At(float u, float v)
        {
            if (v <= over) return Over(u, v);
            Vector3 edge = Over(u, over);
            float k = (v - over) / (1f - over), y = Mathf.Lerp(edge.y, Hem(u), k), turn = Turn(u, v), far = new Vector2(edge.x, edge.z - b.middleZ).magnitude;
            for (float level = 0f; level <= 1f; level += 0.1f) if (Mathf.Lerp(middle.y + 0.05f, elbow, level) >= y - 0.02f) far = Mathf.Max(far, side(u, level) + 0.014f);
            // Folds from the shoulders down, deeper and wider the lower they are.
            float a = Mathf.Abs(u), fold = 0.55f * Mathf.Sin(u * 21f + 0.6f) + 0.3f * Mathf.Sin(u * 35f + 2f) + 0.15f * Mathf.Sin(u * 9f + k * 3f);
            float hang = far + 0.05f * k * (1f - 0.45f * a) + 0.03f * folds * Mathf.Pow(k, 0.8f) * fold;
            return new Vector3(0f, y, b.middleZ) + Way(turn) * hang;
        }

        // Smooth where the one goes over into the other.
        return (u, v) => v < 0.04f || v > 0.62f ? At(u, v) : (At(u, v - 0.035f) + At(u, v) * 2f + At(u, v + 0.035f)) * 0.25f;
    }

    // b: with his arms hanging. The cape over it is put on b, for the hood to lie on.
    private static Facets FireCloak(Figure b, Color cloth, Color trim, float hem, float burnt)
    {
        Color seam = Color.Lerp(cloth, Char, 0.42f), inner = Color.Lerp(cloth, Char, 0.3f);
        Cloths.UnionWith(new[] { cloth, seam, inner, Char });
        var f = new Facets();
        const int across = 50, down = 28;
        // How far round it is open in front: shut at the throat, off his forearms below.
        System.Func<float, float, Vector3> Soft = Draped(b, v => Mathf.Lerp(30f, 80f, Mathf.SmoothStep(0f, 1f, v * 2.1f)),
            u => { float a = Mathf.Abs(u); return hem + 0.05f * Mathf.SmoothStep(0f, 1f, a * 1.6f) + 0.17f * Mathf.Pow(a, 5f) + 0.008f * Mathf.Sin(u * 31f) + 0.006f * Mathf.Sin(u * 57f + 1f); });
        Vector3 behind = new Vector3(0f, 1f, b.middleZ);
        f.Sheet(cloth, Soft, new Vector2(-1f, 1f), new Vector2(0f, 1f), across, down, 0.005f, behind, 0.0025f, inner);

        // From afar the burnt hem is a piece of the cloth itself, not one lying on it.
        if (burnt > 0f)
        {
            var there = new Facets();
            there.Sheet(cloth, Soft, new Vector2(-1f, 1f), new Vector2(0f, 0.9f), across, down, 0.005f, behind, 0.0025f, inner);
            there.Sheet(Char, Soft, new Vector2(-1f, 1f), new Vector2(0.9f, 1f), across, 3, 0.005f, behind, 0.0025f);
            f.FarAs(_ => { });
            f.JoinAfar(there);
        }

        Vector3 Outward(float u, float v) { Vector3 way = Vector3.Cross(Soft(u + 0.01f, v) - Soft(u - 0.01f, v), Soft(u, Mathf.Min(1f, v + 0.01f)) - Soft(u, v - 0.01f)).normalized; return Vector3.Dot(way, Soft(u, v) - behind) < 0f ? -way : way; }
        (Vector3, float, float) Line(float u, float v, float thick) => (Soft(u, v) + Outward(u, v) * 0.0028f, thick, thick);

        // Quilted: long seams from the shoulders, three rows across.
        foreach (float u in new[] { -0.78f, -0.5f, -0.25f, 0f, 0.25f, 0.5f, 0.78f }) f.Sweep(seam, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 15).Select(i => Line(u, 0.16f + i * 0.058f, 0.0026f)).ToArray());
        foreach (float v in new[] { 0.47f, 0.66f, 0.85f }) f.Sweep(seam, 5, 1f, Vector3.up, false, Enumerable.Range(0, 49).Select(i => Line(-0.985f + i * 1.97f / 48f, v, 0.0022f)).ToArray());

        // Fire has been at it: black along the hem, licked up here and there.
        if (burnt > 0f)
        {
            float Black(float u) => 0.965f - burnt * (0.035f + 0.045f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * 13f + 0.7f), 2f) + 0.03f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * 29f + 2f), 3f));
            f.OnlyNear(() => f.Sheet(Char, (u, k) => Soft(u, Mathf.Lerp(Black(u), 1f, k)), new Vector2(-0.998f, 0.998f), new Vector2(0f, 1f), across, 2, 0.001f, behind, 0.0042f));
            foreach (Vector4 spot in new[] { new Vector4(-0.62f, 0.78f, 0.05f, 0.05f), new Vector4(-0.33f, 0.73f, 0.035f, 0.06f), new Vector4(0.12f, 0.8f, 0.045f, 0.045f), new Vector4(0.41f, 0.7f, 0.03f, 0.04f), new Vector4(0.68f, 0.76f, 0.05f, 0.06f), new Vector4(-0.8f, 0.58f, 0.03f, 0.035f), new Vector4(0.86f, 0.62f, 0.03f, 0.04f), new Vector4(-0.12f, 0.6f, 0.025f, 0.03f) })
                Blot(f, Color.Lerp(cloth, Char, 0.72f), Soft, spot.x, spot.y, spot.z * burnt, spot.w * burnt, behind, 0.0038f);
        }

        // His side's piping, down both edges and round the hem.
        var rim = new List<(Vector3, float, float)>();
        for (int i = 4; i <= 24; i++) rim.Add((Soft(-1f, i / 24f), 0.0044f, 0.0044f));
        for (int i = 1; i < 60; i++) rim.Add((Soft(-1f + i / 30f, 1f), 0.0044f, 0.0044f));
        for (int i = 24; i >= 4; i--) rim.Add((Soft(1f, i / 24f), 0.0044f, 0.0044f));
        f.Sweep(trim, 6, 1f, Vector3.up, false, rim.ToArray());
        return f;
    }

    private static Color Piping(bool allied) => allied ? new Color(0.5f, 0.435f, 0.3f) : Red;

    // Cloak with the cape over it, and hood. b: with his arms hanging; put back as it was.
    private static (Facets cloak, Facets hood) FireClothes(Figure b, int number, bool allied)
    {
        var look = FireLooks[number];
        Color cloth = allied ? look.allied : look.central, upper = Color.Lerp(cloth, Char, 0.16f), trim = Piping(allied);
        Cloths.Add(upper);
        int before = b.Layers;
        Facets cloak = FireCloak(b, cloth, trim, look.hem, look.burnt);
        b.PutOn(cloak);
        Facets cape = CapeOf(b, upper, trim, 0.3f);
        b.PutOn(cape);
        cloak.Join(cape);
        Facets hood = look.draped ? FireHood(b, cloth, trim, look.roll, look.burnt) : BurnerHood(b, cloth, Color.Lerp(cloth, Char, 0.42f));
        b.Undress(before);
        return (cloak, hood);
    }

    // Which bones hold it where: his upper arms its sides, the four tails what is below the hips.
    private static readonly HumanBodyBones[] CloakBones = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm };

    private static BoneWeight CloakHold(Vector3 p, Figure b, float waist, float[] tailX)
    {
        float Step(float from, float to, float at) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, at));
        var hold = new float[CloakBones.Length + tailX.Length + 2];
        float x = Mathf.Abs(p.x), elbow = b.lower[0].position.y;
        bool right = p.x > 0f;
        float arm = Step(0.125f, 0.225f, x) * Mathf.Lerp(1f, 0.12f, Step(elbow + 0.04f, elbow - 0.34f, p.y)) * Mathf.Lerp(1f, 0.45f, Step(b.shoulderY + 0.02f, b.shoulderY + 0.09f, p.y));
        float collar = 0.45f * Step(0.05f, 0.13f, x) * Step(b.shoulderY - 0.16f, b.shoulderY - 0.02f, p.y) * (1f - arm), rest = 1f - arm - collar;
        hold[right ? 6 : 5] = arm;
        hold[right ? 4 : 3] = collar;
        float tail = Step(waist + 0.03f, waist - 0.15f, p.y), high = Step(waist + 0.02f, waist + 0.32f, p.y);
        hold[0] = rest * (1f - tail) * Mathf.Clamp01(1f - high * 2f);
        hold[1] = rest * (1f - tail) * (1f - Mathf.Abs(high * 2f - 1f));
        hold[2] = rest * (1f - tail) * Mathf.Clamp01(high * 2f - 1f);

        for (int i = 0; i < tailX.Length; i++)
        {
            float left = i > 0 ? Mathf.InverseLerp(tailX[i - 1], tailX[i], p.x) : 1f, on = i < tailX.Length - 1 ? 1f - Mathf.InverseLerp(tailX[i], tailX[i + 1], p.x) : 1f;
            hold[CloakBones.Length + i] = rest * tail * Mathf.Min(left, on);
        }

        // Behind his arms it is pushed back by them.
        float back = Step(0f, 0.17f, x) * Step(b.middleZ, b.middleZ - 0.04f, p.z) * Step(b.shoulderY + 0.085f, b.shoulderY + 0.005f, p.y) * Step(waist - 0.2f, waist + 0.02f, p.y);
        for (int i = 0; i < hold.Length; i++) if (i != 5 && i != 6) hold[i] *= 1f - back;
        hold[CloakBones.Length + tailX.Length + (right ? 1 : 0)] = rest * back + collar * back;

        int[] most = Enumerable.Range(0, hold.Length).OrderByDescending(i => hold[i]).Take(4).ToArray();
        float sum = most.Sum(i => hold[i]);
        return new BoneWeight { boneIndex0 = most[0], weight0 = hold[most[0]] / sum, boneIndex1 = most[1], weight1 = hold[most[1]] / sum, boneIndex2 = most[2], weight2 = hold[most[2]] / sum, boneIndex3 = most[3], weight3 = hold[most[3]] / sum };
    }

    // As a prefab that puts itself on his bones; path null = only to be looked at.
    private static GameObject CloakPrefab(Facets shape, string name, string path, Figure b, Animator animator, float hem)
    {
        GameObject root = shape.Show(name);
        Mesh mesh = root.GetComponent<MeshFilter>().sharedMesh;
        Material[] paints = root.GetComponent<MeshRenderer>().sharedMaterials;
        GameObject plain = shape.FromAfar().Show(name + "_Far");
        Mesh afar = plain.GetComponent<MeshFilter>().sharedMesh;
        Material[] plainPaints = plain.GetComponent<MeshRenderer>().sharedMaterials;
        Object.DestroyImmediate(plain);
        Object.DestroyImmediate(root.GetComponent<MeshRenderer>());
        Object.DestroyImmediate(root.GetComponent<MeshFilter>());

        Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
        float waist = b.beltY + 0.02f;
        float[] tailX = { -0.29f, -0.1f, 0.1f, 0.29f };
        float back = b.Back(0.08f, waist).at.z - 0.02f;
        Vector3[] from = tailX.Select(x => new Vector3(x, waist, Mathf.Abs(x) > 0.2f ? b.middleZ - 0.02f : back)).ToArray();
        WornCloak cloak = root.AddComponent<WornCloak>();
        cloak.bones = CloakBones;
        cloak.upright = Quaternion.Inverse(hips.rotation);
        cloak.tailAt = from.Select(p => hips.InverseTransformPoint(p)).ToArray();
        cloak.tailOut = tailX.Select(x => Mathf.Abs(x) > 0.2f ? new Vector3(Mathf.Sign(x), 0f, -0.35f).normalized : new Vector3(Mathf.Sign(x) * 0.12f, 0f, -1f).normalized).ToArray();
        cloak.length = waist - hem;
        Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        cloak.chestUpright = Quaternion.Inverse(chest.rotation);
        cloak.armAt = b.upper.Select(arm => chest.InverseTransformPoint(arm.position)).ToArray();

        Transform[] tails = cloak.tailAt.Select((at, i) => WornCloak.Tail(hips, at, cloak.upright, i)).Concat(cloak.armAt.Select((at, i) => WornCloak.Tail(chest, at, cloak.chestUpright, 8 + i))).ToArray();
        foreach (Mesh cloth in new[] { mesh, afar })
        {
            cloth.boneWeights = cloth.vertices.Select(p => CloakHold(p, b, waist, tailX)).ToArray();
            cloth.bindposes = CloakBones.Select(animator.GetBoneTransform).Concat(tails).Select(t => t.worldToLocalMatrix).ToArray();
        }

        foreach (Transform tail in tails) Object.DestroyImmediate(tail.gameObject);

        if (path != null)
        {
            mesh = KeepCloth(mesh, Path.ChangeExtension(path, ".asset"));
            afar = KeepCloth(afar, Path.ChangeExtension(path, ".asset"));
        }

        float scale = Mathf.Max(0.0001f, hips.lossyScale.x);

        SkinnedMeshRenderer Skin(GameObject on, Mesh cloth, Material[] with, SkinQuality quality)
        {
            SkinnedMeshRenderer skin = on.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = cloth;
            skin.sharedMaterials = with;
            skin.quality = quality;
            skin.localBounds = new Bounds(hips.InverseTransformPoint(new Vector3(0f, 1f, 0f)), Vector3.one * 2.2f / scale);
            return skin;
        }

        cloak.skin = Skin(root, mesh, paints, SkinQuality.Bone4);
        var there = new GameObject(name + "_Far");
        there.transform.SetParent(root.transform, false);
        cloak.afar = Skin(there, afar, plainPaints, SkinQuality.Bone4);
        LODGroup levels = root.AddComponent<LODGroup>();
        levels.SetLODs(new[] { new LOD(FarShare(shape.Size), new Renderer[] { cloak.skin }), new LOD(0.002f, new Renderer[] { cloak.afar }) });
        levels.localReferencePoint = hips.InverseTransformPoint(new Vector3(0f, 1f, 0f));
        levels.size = shape.Size / scale;
        if (path == null) return root;
        AssetDatabase.SaveAssets();
        GameObject made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return made;
    }

    // Written over the one of its name, which what refers to it goes on using.
    private static Mesh KeepCloth(Mesh mesh, string path)
    {
        Mesh old = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault(m => m.name == mesh.name);

        if (old == null)
        {
            if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(mesh, path); else AssetDatabase.AddObjectToAsset(mesh, path);
            return mesh;
        }

        old.Clear();
        old.indexFormat = mesh.indexFormat;
        old.vertices = mesh.vertices;
        old.normals = mesh.normals;
        old.boneWeights = mesh.boneWeights;
        old.bindposes = mesh.bindposes;
        old.subMeshCount = mesh.subMeshCount;
        for (int part = 0; part < mesh.subMeshCount; part++) old.SetTriangles(mesh.GetTriangles(part), part);
        old.RecalculateBounds();
        EditorUtility.SetDirty(old);
        Object.DestroyImmediate(mesh);
        return old;
    }

    // A deep hood of the same cloth, over his head and down on the cape, shut under the chin.
    private static Facets FireHood(Figure b, Color cloth, Color trim, bool roll, float burnt)
    {
        Color seam = Color.Lerp(cloth, Char, 0.42f);
        Cloths.UnionWith(new[] { cloth, seam });
        var f = new Facets();
        System.Func<float, float> size = HeadSize(b, 0.026f);
        float brow = b.eyeY + 0.05f, crown = b.headTop + 0.02f - brow, low = b.neckY - 0.055f;
        var axis = new Vector3(0f, 0f, b.headZ);
        Vector3 behind = axis + Vector3.up * brow;
        System.Func<float, float, float> far = Even(36, 14, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(low, brow, v), Way(u * 180f), 0.055f, 0.235f), true, true, 3);
        float Crease(float turn, float y) => 0.0024f * Mathf.Sin(turn * 0.11f + y * 55f) + 0.0016f * Mathf.Sin(turn * 0.2f - y * 80f + 1f);

        Vector3 Top(float turn, float v)
        {
            float rise = Mathf.Lerp(90f, 0f, v) * Mathf.Deg2Rad, y = brow + crown * Power(Mathf.Sin(rise), 0.95f), back = Mathf.Max(0f, -Mathf.Cos(turn * Mathf.Deg2Rad));
            // Drawn back into a blunt corner.
            return axis + Way(turn) * ((size(turn) + Crease(turn, y) * Mathf.Cos(rise)) * Power(Mathf.Cos(rise), 0.8f) + 0.016f * back * Mathf.Sin(rise * 2f)) + Vector3.up * y;
        }

        float Open(float y) { float h = y - b.eyeY; return h > -0.05f ? 66f : Mathf.Lerp(66f, 0f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.05f, -0.165f, h))); }
        Vector3 Side(float u, float v)
        {
            float y = Mathf.Lerp(brow + 0.002f, low, v), turn = 180f + u * (180f - Open(y)), round = Mathf.DeltaAngle(0f, turn) / 180f, front = Mathf.Clamp01(Mathf.Cos(turn * Mathf.Deg2Rad));
            float under = far(round, 1f - v) + 0.013f, hang = size(turn) * Mathf.Lerp(1f, 0.93f - 0.16f * front, Mathf.SmoothStep(0f, 1f, v * 1.4f));
            float fold = (0.0075f * Mathf.Sin(turn * 0.128f + 0.4f) + 0.004f * Mathf.Sin(turn * 0.25f + 2f)) * Mathf.SmoothStep(0f, 1f, (v - 0.3f) * 1.6f);
            return axis + Way(turn) * (Mathf.Max(under, hang) + fold * (1f - 0.6f * front) + Crease(turn, y)) + Vector3.up * (y + 0.007f * Mathf.Sin(turn * 0.1f) * v * v);
        }

        f.Sheet(cloth, (u, v) => Top(u * 180f, v), new Vector2(-1f, 1f), new Vector2(0.004f, 1f), 44, 12, 0.005f, behind);
        f.Sheet(cloth, Side, new Vector2(-1f, 1f), new Vector2(0f, 1f), 48, 18, 0.005f, behind + Vector3.down * 0.08f);
        f.Sweep(seam, 6, 0.7f, Vector3.right, false, Enumerable.Range(0, 23).Select(i => { float v = i / 11f - 1f; return (Top(v < 0f ? 0f : 180f, Mathf.Max(0.02f, Mathf.Abs(v))), 0.0026f, 0.0034f); }).ToArray());
        f.Sweep(seam, 5, 0.7f, Vector3.right, false, Enumerable.Range(0, 12).Select(i => (Side(0f, i / 11f), 0.0026f, 0.0034f)).ToArray());
        f.Sweep(trim, 6, 1f, Vector3.up, false, Enumerable.Range(0, 49).Select(i => (Side(-1f + i / 24f, 1f), 0.0042f, 0.0042f)).ToArray());
        if (burnt > 0f) foreach (Vector4 spot in new[] { new Vector4(0.7f, 0.42f, 0.06f, 0.09f), new Vector4(-0.52f, 0.7f, 0.07f, 0.08f), new Vector4(0.2f, 0.55f, 0.05f, 0.06f) }) Blot(f, Color.Lerp(cloth, Char, 0.7f), Side, spot.x, spot.y, spot.z, spot.w, behind, 0.0014f);

        // A thick hem all round his face, under the chin and over the brow.
        var face = new List<(Vector3, float, float)>();
        for (int i = 14; i >= 0; i--) face.Add((Side(-1f, i * 0.058f), 0.0082f, 0.0082f));
        for (int i = 1; i < 14; i++) face.Add((Top(66f - i * 132f / 14f, 1f), 0.0086f, 0.0086f));
        for (int i = 0; i <= 14; i++) face.Add((Side(1f, i * 0.058f), 0.0082f, 0.0082f));
        f.Sweep(seam, 8, 0.8f, Vector3.up, false, Sorted(face));

        if (roll)
        {
            var band = new List<(Vector3 at, float wide, float high)>();
            for (int i = 0; i <= 24; i++)
            {
                float turn = -70f + i * 70f / 12f, k = Mathf.Abs(turn) / 70f, y = Mathf.Lerp(brow + 0.006f, b.eyeY - 0.045f, Mathf.Pow(k, 4f)), thick = Mathf.Lerp(0.0128f, 0.0062f, k * k);
                band.Add((axis + Way(turn) * (size(turn) + 0.007f) + Vector3.up * y, thick, thick * 0.8f));
            }
            f.Sweep(BlackLeather, 10, 0.8f, Vector3.up, false, band.ToArray());
        }

        return f;
    }

    // One line through the points, each next to the one nearest it.
    private static (Vector3, float, float)[] Sorted(List<(Vector3 at, float, float)> points)
    {
        var line = new List<(Vector3 at, float, float)> { points[0] };
        points.RemoveAt(0);

        while (points.Count > 0)
        {
            Vector3 last = line[line.Count - 1].at;
            int next = Enumerable.Range(0, points.Count).OrderBy(i => (points[i].at - last).sqrMagnitude).First();
            line.Add(points[next]);
            points.RemoveAt(next);
        }

        return line.Select(p => (p.at, p.Item2, p.Item3)).ToArray();
    }
}
