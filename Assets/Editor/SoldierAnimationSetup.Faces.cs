using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Faces: the pack's men have none. Eyes, brows, a nose, a mouth, and what a man of
// 1916 wore under his nose, a few flat faces each, fitted to the head by feeling its
// surface and painted out of the uniform's own palette. SoldierKit puts one of them on
// each man (SoldierLookRules.Face). Batch: FacesFromCommandLine, renders faces.png.
public static partial class SoldierAnimationSetup
{
    private const string FacesPath = "Assets/Prefabs/Equipment/Faces_";

    // Half a shape, mirrored: across, its upper and its lower edge (metres, from between the eyes).
    // Relief, not paint: a ridge that shades the eye, the socket under it, a lid, bags,
    // lines. Tried and dropped: bright whites round a small pupil (uncanny), dark eyes in a
    // dark socket (scary), lips with a colour of their own, plain dots, slits.
    // Heavy lids, bags and brows that fall away at the sides made them sad and tired.
    private static bool bagsAre, linesAre = true, mouthIs;
    private static float socketShade = 0.85f;
    private static float browsSet = 1f;     // how far they come down to the nose: 0 level, 1 set, 2 stern

    private static (float x, float top, float foot)[] Set((float x, float top, float foot)[] brow)
    {
        return System.Array.ConvertAll(brow, b =>
        {
            float down = browsSet * Mathf.Lerp(0.0026f, -0.0012f, Mathf.InverseLerp(0.0085f, 0.047f, b.x));
            return (b.x, b.top - down, b.foot - down);
        });
    }

    private static readonly (float x, float top, float foot)[] Ridge = { (0.0085f, 0.0118f, 0.0052f), (0.022f, 0.0152f, 0.0074f), (0.036f, 0.016f, 0.0084f), (0.047f, 0.0125f, 0.0062f) };
    private static readonly (float x, float top, float foot)[] Socket = { (0.0145f, 0.004f, -0.0042f), (0.022f, 0.0076f, -0.006f), (0.0325f, 0.0086f, -0.0058f), (0.0425f, 0.0056f, -0.0026f) };
    private static readonly (float x, float top, float foot)[] Eye = { (0.0182f, -0.0014f, -0.0026f), (0.0235f, 0.003f, -0.0036f), (0.0315f, 0.004f, -0.0032f), (0.0382f, 0.0014f, 0f) };
    private static readonly (float x, float top, float foot)[] Iris = { (0.0242f, 0.0032f, -0.0026f), (0.0262f, 0.0038f, -0.0034f), (0.0298f, 0.004f, -0.0034f), (0.0318f, 0.0038f, -0.0026f) };
    private static readonly (float x, float top, float foot)[] UpperLid = { (0.017f, 0.0024f, -0.0004f), (0.0235f, 0.0064f, 0.0036f), (0.0315f, 0.0076f, 0.0046f), (0.0395f, 0.0052f, 0.0018f) };
    private static readonly (float x, float top, float foot)[] LidEdge = { (0.0175f, -0.0006f, -0.0016f), (0.0235f, 0.0038f, 0.0027f), (0.0315f, 0.0049f, 0.0037f), (0.0392f, 0.0022f, 0.001f) };
    private static readonly (float x, float top, float foot)[] Bag = { (0.0185f, -0.0058f, -0.0076f), (0.0245f, -0.0062f, -0.0104f), (0.032f, -0.006f, -0.01f), (0.0385f, -0.0042f, -0.0062f) };
    private static readonly (float x, float top, float foot)[] BagLine = { (0.019f, -0.0086f, -0.0092f), (0.0245f, -0.0112f, -0.0122f), (0.032f, -0.0108f, -0.0118f), (0.0385f, -0.0066f, -0.0072f) };
    private static readonly (float x, float top, float foot)[] CrowUp = { (0.0432f, 0.0012f, 0.0002f), (0.0492f, 0.0034f, 0.0028f) };
    private static readonly (float x, float top, float foot)[] CrowDown = { (0.0432f, -0.002f, -0.003f), (0.0486f, -0.0046f, -0.0052f) };
    private static readonly (float x, float top, float foot)[] Fold = { (0.0192f, -0.0462f, -0.0492f), (0.0258f, -0.0572f, -0.0612f), (0.0288f, -0.0668f, -0.0716f) };
    private static readonly (float x, float top, float foot)[] MouthLine = { (0f, -0.0726f, -0.0742f), (0.012f, -0.0724f, -0.0739f), (0.0195f, -0.0721f, -0.0732f) };
    private static readonly (float x, float top, float foot)[] Lid = { (0.015f, 0.0024f, -0.0034f), (0.0222f, 0.0072f, -0.0058f), (0.0325f, 0.0082f, -0.0056f), (0.042f, 0.0054f, -0.0022f) };
    private static readonly (float x, float top, float foot)[] Lash = { (0.0165f, -0.0018f, -0.0028f), (0.0225f, -0.0034f, -0.0049f), (0.032f, -0.0032f, -0.0047f), (0.0405f, -0.0008f, -0.0018f) };
    private static readonly (float x, float top, float foot)[] Brow = { (0.0095f, 0.014f, 0.0084f), (0.025f, 0.0174f, 0.0114f), (0.0455f, 0.0162f, 0.0126f) };

    private static readonly Color[] Hair = { new Color(0.2f, 0.13f, 0.08f), new Color(0.09f, 0.075f, 0.065f), new Color(0.45f, 0.32f, 0.17f), new Color(0.42f, 0.25f, 0.13f) };

    public static void FacesFromCommandLine()
    {
        var log = new StringBuilder("[Faces]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpFaces(log);
        FacePreviews(log);
        Debug.Log(log.ToString());
    }

    // Six to choose from, one picture each: faces-1.png and so on. Ends with the chosen one.
    public static void EyesFromCommandLine()
    {
        (bool, bool, float) chosen = (linesAre, mouthIs, browsSet);
        int n = 0;
        var log = new StringBuilder("[Faces]\n");

        foreach ((bool, bool, float) kind in new[] { (false, false, 0f), (true, false, 0f), (false, false, 1f), (true, false, 1f), (true, false, 2f), (true, true, 1f) })
        {
            (linesAre, mouthIs, browsSet) = kind;
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetUpFaces(log);
            FacePreviews(log);
            File.Copy("Builds/soldier-shots/faces.png", "Builds/soldier-shots/faces-" + ++n + ".png", true);
        }

        (linesAre, mouthIs, browsSet) = chosen;
        FacesFromCommandLine();
    }

    // Cartoon eyes that move (SoldierEyes) in place of the painted ones; the user's idea.
    private static bool cartoon = true;
    private static float eyeTop = 1f, eyeCorner = 0.55f;    // his usual shape: what the lid leaves free, how pointed
    private static EyeLook? previewLook;
    private static EyeMood previewMood;
    private static Vector2 previewGaze;
    private const float White = 0.0079f, Rim = 0.0096f, Pupil = 0.0053f, EyeApart = 0.0268f;

    // Six usual shapes to choose from, one picture each. The kit is as before afterwards.
    public static void ShapesFromCommandLine()
    {
        (float, float) chosen = (eyeTop, eyeCorner);
        int n = 0;
        var log = new StringBuilder("[Faces]\n");

        foreach ((float wide, float high, float top, float corner) in new[] { (1.06f, 0.76f, 1f, 0f), (0.8f, 1.04f, 1f, 0f), (1.18f, 0.8f, 1f, 0.55f), (1.05f, 0.95f, 0.4f, 0f), (1.1f, 0.8f, 0.45f, 0f), (1.18f, 0.85f, 0.45f, 0.35f) })
        {
            (eyeTop, eyeCorner) = (top, corner);
            previewLook = new EyeLook(wide, high, 0.83f, 0f);
            EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            SetUpFaces(log);
            FacePreviews(log);
            File.Copy("Builds/soldier-shots/faces.png", "Builds/soldier-shots/faces-" + ++n + ".png", true);
        }

        previewLook = null;
        (eyeTop, eyeCorner) = chosen;
        FacesFromCommandLine();
        Debug.Log(log.ToString());
    }

    // What they do, one picture each: faces-1.png and so on. The kit is as before afterwards.
    public static void MoodsFromCommandLine()
    {
        bool chosen = cartoon;
        int n = 0;
        var log = new StringBuilder("[Faces]\n");
        cartoon = true;
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpFaces(log);

        foreach ((EyeMood, float, float) at in new[] { (EyeMood.Calm, 0f, 0f), (EyeMood.Curious, 0f, 0f), (EyeMood.Aiming, 0f, 0f), (EyeMood.Startled, 0.8f, 0.2f), (EyeMood.Uneasy, -0.9f, 0f), (EyeMood.Downed, -0.5f, -0.3f) })
        {
            previewMood = at.Item1;
            previewGaze = new Vector2(at.Item2, at.Item3);
            FacePreviews(log);
            File.Copy("Builds/soldier-shots/faces.png", "Builds/soldier-shots/faces-" + ++n + ".png", true);
        }

        previewMood = EyeMood.Calm;
        previewGaze = Vector2.zero;
        cartoon = chosen;
        FacesFromCommandLine();
        Debug.Log(log.ToString());
    }

    private static void SetUpFaces(StringBuilder log)
    {
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;

        foreach (SoldierKit.Side side in kit.sides)
        {
            bool allied = side.team == Team.AlliedPowers;
            GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(allied ? AlliedSoldier : CentralSoldier));
            man.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            SkinnedMeshRenderer skin = man.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0"));
            Animator animator = man.GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                Transform rigRoot = skin.rootBone;
                while (rigRoot.parent != null && rigRoot.parent != man.transform) rigRoot = rigRoot.parent;
                animator = rigRoot.gameObject.AddComponent<Animator>();
            }

            animator.avatar = avatar;
            Transform head = animator.GetBoneTransform(HumanBodyBones.Head);
            var baked = new Mesh();
            skin.BakeMesh(baked);
            var feel = new GameObject("Head").AddComponent<MeshCollider>();
            feel.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            feel.sharedMesh = baked;
            Physics.SyncTransforms();

            bool At(float x, float y, out RaycastHit hit) => feel.Raycast(new Ray(new Vector3(head.position.x + x, y, head.position.z + 0.6f), Vector3.back), out hit, 0.7f);

            // The chin: from his forehead down, where the face turns in under it.
            float front = float.MinValue, chin = head.position.y;
            for (float y = head.position.y + 0.2f; y > head.position.y - 0.1f; y -= 0.002f)
            {
                if (!At(0f, y, out RaycastHit hit)) continue;
                front = Mathf.Max(front, hit.point.z);
                if (hit.point.z < front - 0.03f) break;
                chin = y;
            }

            float eyes = chin + 0.112f;
            At(0.02f, eyes - 0.03f, out RaycastHit cheek);
            Material paint = skin.sharedMaterials[SubmeshOf(baked, cheek.triangleIndex)];
            Texture2D palette = PaletteOf(paint.mainTexture);
            Color skinColour = palette.GetPixelBilinear(cheek.textureCoord.x, cheek.textureCoord.y);
            log.AppendFormat("  {0}: head bone {1:0.000}, chin {2:0.000}, eyes {3:0.000}, face out {4:0.000}, painted by {5}, skin {6}\n", side.team, head.position.y, chin, eyes, front - head.position.z, paint.name, skinColour);

            string path = FacesPath + (allied ? "Eng" : "Ger") + ".asset";
            var old = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().ToDictionary(m => m.name);
            var faces = new List<Mesh>();
            var brows = new List<(List<Vector3> points, List<Vector2> spots)>();

            // His head from all round, for beards: the radius that way, that high from the eyes.
            float inside = front - 0.085f;

            float Round1(float turn, float y)
            {
                Vector3 axis = new Vector3(head.position.x, eyes + y, inside), way = Way(turn);
                return feel.Raycast(new Ray(axis + way * 0.2f, -way), out RaycastHit hit, 0.2f) ? 0.2f - hit.distance : 0f;
            }

            // Under his chin it goes on as the chin is, not back to his neck.
            Vector3 Skin(float turn, float y, float off)
            {
                float far = 0f;
                for (int i = 0; i <= 5; i++) far = Mathf.Max(far, Round1(turn, y + i * 0.006f) - i * 0.0035f);
                if (y < -0.104f) far = Mathf.Max(far, Round1(turn, -0.104f) - (-0.104f - y) * 0.35f);
                return new Vector3(head.position.x, eyes + y, inside) + Way(turn) * (far + off);
            }

            // One more: his eyelids. And with the cartoon eyes the brows by themselves.
            int kinds = WhiskersOf(allied).Length;

            for (int kind = 0; kind <= kinds + (cartoon ? 1 : 0); kind++)
            {
                bool asleep = kind == kinds;

                for (int hair = 0; hair < (asleep ? 1 : Hair.Length); hair++)
                {
                    var points = new List<Vector3>();
                    var spots = new List<Vector2>();
                    Vector2 dark = Spot(palette, Hair[hair], log), lip = Spot(palette, skinColour * new Color(0.55f, 0.45f, 0.42f), log);

                    if (kind > kinds)
                    {
                        // Level at rest: how he feels turns them.
                        Strip(System.Array.ConvertAll(Brow, b => (b.x, b.top + 0.0032f, b.foot + 0.002f)), 0.0066f, dark);
                        brows.Add((points, spots));
                        continue;
                    }
                    else if (asleep)
                    {
                        Strip(Lid, 0.0036f, cheek.textureCoord);
                        Strip(Lash, 0.0038f, Spot(palette, skinColour * new Color(0.45f, 0.36f, 0.33f), log));
                    }
                    else
                    {
                        Vector2 Shade(float by) => Spot(palette, skinColour * new Color(by, by * 0.95f, by * 0.93f), log);

                        if (!cartoon)
                        {
                        Strip(Socket, 0.001f, Shade(socketShade));
                        Strip(Eye, 0.0014f, Spot(palette, new Color(0.66f, 0.56f, 0.47f), log));
                        Strip(Iris, 0.0019f, Spot(palette, new Color(0.24f, 0.16f, 0.1f), log));
                        Strip(LidEdge, 0.0024f, Shade(0.48f));
                        Strip(UpperLid, 0.0031f, Shade(0.95f));
                        Strip(Set(Ridge), 0.0046f, cheek.textureCoord);
                        Strip(Set(Brow), 0.0066f, dark);
                        }

                        if (bagsAre)
                        {
                            Strip(Bag, 0.003f, Shade(0.93f));
                            Strip(BagLine, 0.0012f, Shade(socketShade - 0.05f));
                        }

                        // Not on the boys: the clean-shaven of the first kind.
                        if (linesAre && kind > 0 && !cartoon)
                        {
                            Strip(CrowUp, 0.0012f, Shade(0.72f));
                            Strip(CrowDown, 0.0012f, Shade(0.72f));
                            Strip(Fold, 0.0012f, Shade(0.8f));
                        }

                        if (mouthIs) Strip(MouthLine, 0.0014f, lip);
                        GrowWhiskers(allied, kind, Skin, (a, b, c, towards) => Tri(a, b, c, towards, dark));
                        Nose();
                    }

                    string name = asleep ? "Lids" : "Face " + kind + " " + hair;
                    Mesh mesh = old.TryGetValue(name, out Mesh there) ? there : new Mesh { name = name };
                    mesh.Clear();
                    mesh.SetVertices(points.Select(p => head.InverseTransformPoint(p)).ToList());
                    mesh.SetUVs(0, spots);
                    mesh.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                    if (asleep) side.lids = mesh; else faces.Add(mesh);
                    Keep(mesh);

                    Vector3 On(float x, float y, float off) => At(x, eyes + y, out RaycastHit hit) ? hit.point + hit.normal * off : new Vector3(head.position.x + x, eyes + y, front);

                    void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 towards, Vector2 spot)
                    {
                        if (Vector3.Dot(Vector3.Cross(b - a, c - a), towards) < 0f) (b, c) = (c, b);
                        points.AddRange(new[] { a, b, c });
                        spots.AddRange(new[] { spot, spot, spot });
                    }

                    void Strip((float x, float top, float foot)[] half, float off, Vector2 spot)
                    {
                        foreach (float side2 in new[] { -1f, 1f })
                        {
                            for (int i = 0; i + 1 < half.Length; i++)
                            {
                                (float x, float top, float foot) a = half[i], b = half[i + 1];
                                Vector3 at = On(a.x * side2, a.top, off), bt = On(b.x * side2, b.top, off), af = On(a.x * side2, a.foot, off), bf = On(b.x * side2, b.foot, off);
                                Tri(at, bt, bf, Vector3.forward, spot);
                                Tri(at, bf, af, Vector3.forward, spot);
                                if (off < 0.003f) continue;     // flat on the skin
                                Vector3 at0 = On(a.x * side2, a.top, -0.001f), bt0 = On(b.x * side2, b.top, -0.001f), af0 = On(a.x * side2, a.foot, -0.001f), bf0 = On(b.x * side2, b.foot, -0.001f);
                                Tri(at, bt, bt0, Vector3.up, spot);
                                Tri(at, bt0, at0, Vector3.up, spot);
                                Tri(af, bf, bf0, Vector3.down, spot);
                                Tri(af, bf0, af0, Vector3.down, spot);
                            }
                        }
                    }

                    void Nose()
                    {
                        Vector2 spot = cheek.textureCoord;
                        Vector3 tip = On(0f, -0.041f, 0.021f), under = On(0f, -0.051f, -0.001f);

                        foreach (float side2 in new[] { -1f, 1f })
                        {
                            Vector3 bridge = On(0f, 0.006f, 0.004f), foot = On(0.0095f * side2, 0.007f, -0.001f), wing = On(0.0175f * side2, -0.045f, -0.001f), nostril = On(0.0125f * side2, -0.046f, 0.0085f);
                            Vector3 aside = new Vector3(side2, 0f, 0.6f);
                            Tri(bridge, tip, nostril, aside, spot);
                            Tri(bridge, nostril, foot, aside, spot);
                            Tri(foot, nostril, wing, aside, spot);
                            Tri(tip, under, nostril, Vector3.down, spot);
                            Tri(nostril, under, wing, Vector3.down, spot);
                        }
                    }
                }
            }

            void Keep(Mesh mesh)
            {
                if (!AssetDatabase.Contains(mesh))
                {
                    if (AssetDatabase.LoadMainAssetAtPath(path) == null) AssetDatabase.CreateAsset(mesh, path);
                    else AssetDatabase.AddObjectToAsset(mesh, path);
                }

                EditorUtility.SetDirty(mesh);
            }

            // Each eye lies on his face as that is shaped there, in axes of its own, z outwards.
            Mesh Round(string name, Pose at, List<(Vector3 a, Vector3 b, Vector3 c, Vector2 spot)> parts)
            {
                Mesh mesh = old.TryGetValue(name, out Mesh there) ? there : new Mesh { name = name };
                mesh.Clear();
                mesh.SetVertices(parts.SelectMany(t => new[] { t.a, t.b, t.c }).ToList());
                mesh.SetUVs(0, parts.SelectMany(t => new[] { t.spot, t.spot, t.spot }).ToList());
                mesh.SetTriangles(Enumerable.Range(0, parts.Count * 3).ToArray(), 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                Keep(mesh);
                return mesh;
            }

            side.eyes = side.eyesWide = new Mesh[0];
            side.eyeAt = new Pose[0];
            side.pupil = null;
            side.brows = new Mesh[0];
            side.browAt = new Pose[0];

            if (cartoon)
            {
                const int Corners = 14;
                float scale = head.lossyScale.x, furthest = 0f;
                Vector2 white = Spot(palette, new Color(0.86f, 0.83f, 0.76f), log), black = Spot(palette, new Color(0.1f, 0.08f, 0.07f), log);
                var pairs = new List<Mesh>();
                var places = new List<Pose>();

                foreach ((float side2, bool wide) in new[] { (1f, false), (-1f, false), (1f, true), (-1f, true) })
                {
                    float top = wide ? 1f : eyeTop, corner = wide ? 0f : eyeCorner;
                    At(EyeApart * side2, eyes, out RaycastHit middle);
                    Vector3 outwards = (middle.normal + Vector3.forward * 2f).normalized;
                    Quaternion turned = Quaternion.LookRotation(outwards, Vector3.up);
                    var at = new Pose(head.InverseTransformPoint(middle.point), Quaternion.Inverse(head.rotation) * turned);

                    Vector3 On(float round, float radius, float off)
                    {
                        float x = Mathf.Cos(round) * radius, y = Mathf.Sin(round) * radius * Mathf.Pow(Mathf.Abs(Mathf.Sin(round)), corner);
                        y = Mathf.Min(y, top * White + Mathf.Max(0f, radius - White));
                        Vector3 point = At(EyeApart * side2 + x, eyes + y, out RaycastHit hit) ? hit.point : middle.point + new Vector3(x, y, 0f);
                        Vector3 own = Quaternion.Inverse(at.rotation) * (head.InverseTransformPoint(point + outwards * off) - at.position);
                        furthest = off > 0f && radius <= White ? Mathf.Max(furthest, own.z) : furthest;
                        return own;
                    }

                    var parts = new List<(Vector3, Vector3, Vector3, Vector2)>();
                    void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 towards, Vector2 spot) => parts.Add(Vector3.Dot(Vector3.Cross(b - a, c - a), towards) < 0f ? (a, c, b, spot) : (a, b, c, spot));

                    for (int i = 0; i < Corners; i++)
                    {
                        float a = i * Mathf.PI * 2f / Corners, b = (i + 1) * Mathf.PI * 2f / Corners;
                        Vector3 aside = new Vector3(Mathf.Cos((a + b) / 2f), Mathf.Sin((a + b) / 2f), 0f);
                        Face(On(0f, 0f, 0.0024f), On(a, White, 0.0022f), On(b, White, 0.0022f), Vector3.forward, white);
                        Face(On(a, White, 0.0022f), On(a, Rim, 0.0024f), On(b, Rim, 0.0024f), Vector3.forward, black);
                        Face(On(a, White, 0.0022f), On(b, Rim, 0.0024f), On(b, White, 0.0022f), Vector3.forward, black);
                        Face(On(a, Rim, 0.0024f), On(a, Rim, -0.002f), On(b, Rim, -0.002f), aside, black);
                        Face(On(a, Rim, 0.0024f), On(b, Rim, -0.002f), On(b, Rim, 0.0024f), aside, black);
                    }

                    pairs.Add(Round((wide ? "Wide " : "Eye ") + (side2 > 0f ? "R" : "L"), at, parts));
                    places.Add(at);
                }

                var dot = new List<(Vector3, Vector3, Vector3, Vector2)>();

                for (int i = 0; i < Corners; i++)
                {
                    float a = i * Mathf.PI * 2f / Corners, b = (i + 1) * Mathf.PI * 2f / Corners;
                    Vector3 Out(float round) => new Vector3(Mathf.Cos(round) * Pupil / scale, Mathf.Sin(round) * Pupil / scale, furthest + 0.0007f / scale);
                    dot.Add((new Vector3(0f, 0f, furthest + 0.0007f / scale), Out(a), Out(b), black));
                }

                side.pupil = Round("Pupil", Pose.identity, dot);
                side.eyes = pairs.Take(2).ToArray();
                side.eyesWide = pairs.Skip(2).ToArray();
                side.eyeAt = places.Take(2).ToArray();
                side.eyeTop = eyeTop;
                side.eyeCorner = eyeCorner;
                side.eyeWhite = White / scale;
                side.eyePupil = Pupil / scale;
                side.browsUp = head.InverseTransformVector(Vector3.up);

                // Each brow turns about its own middle. The strips come left one first.
                var browAt = new Pose[2];
                var browMeshes = new List<Mesh>();

                for (int hair = 0; hair < brows.Count; hair++)
                {
                    int half = brows[hair].points.Count / 2;

                    for (int left = 0; left < 2; left++)
                    {
                        List<Vector3> own = brows[hair].points.GetRange(left == 0 ? half : 0, half);
                        var middle = new Bounds(own[0], Vector3.zero);
                        foreach (Vector3 point in own) middle.Encapsulate(point);
                        Pose at = browAt[left] = new Pose(head.InverseTransformPoint(middle.center), side.eyeAt[left].rotation);
                        Vector3 In(int i) => Quaternion.Inverse(at.rotation) * (head.InverseTransformPoint(own[i]) - at.position);
                        var parts = new List<(Vector3, Vector3, Vector3, Vector2)>();
                        for (int i = 0; i + 2 < half; i += 3) parts.Add((In(i), In(i + 1), In(i + 2), brows[hair].spots[i]));
                        browMeshes.Add(Round("Brow " + hair + (left == 0 ? " R" : " L"), at, parts));
                    }
                }

                side.brows = browMeshes.ToArray();
                side.browAt = browAt;
                log.AppendFormat("    cartoon eyes: head scale {0:0.000}, white bulges {1:0.0} mm\n", scale, furthest * scale * 1000f);
            }

            side.faces = faces.ToArray();
            side.facePaint = paint;
            Object.DestroyImmediate(feel.gameObject);
            Object.DestroyImmediate(man);
        }

        EditorUtility.SetDirty(kit);
        AssetDatabase.SaveAssets();
        foreach (SoldierKit.Side side in kit.sides) log.AppendFormat("  {0}: {1} faces, {2} triangles at most\n", side.team, side.faces.Length, side.faces.Max(f => f.triangles.Length / 3));
    }

    private static int SubmeshOf(Mesh mesh, int triangle)
    {
        for (int i = 0; i < mesh.subMeshCount; i++)
        {
            int count = (int)mesh.GetIndexCount(i) / 3;
            if (triangle < count) return i;
            triangle -= count;
        }

        return 0;
    }

    private static Texture2D PaletteOf(Texture of)
    {
        var copy = new Texture2D(2, 2);
        copy.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(of)));
        return copy;
    }

    private static readonly Dictionary<(int, Color), Vector2> found = new Dictionary<(int, Color), Vector2>();

    // Where the palette is nearest to a colour, in the middle of a patch of it.
    private static Vector2 Spot(Texture2D palette, Color wanted, StringBuilder log)
    {
        if (found.TryGetValue((palette.GetHashCode(), wanted), out Vector2 known)) return known;
        Color32[] all = palette.GetPixels32();
        int wide = palette.width, high = palette.height, step = Mathf.Max(1, wide / 256), round = Mathf.Max(1, wide / 256);
        float best = float.MaxValue;
        Vector2 spot = Vector2.zero;
        Color is_ = Color.black;

        float Off(int x, int y)
        {
            Color c = all[y * wide + x];
            return (c.r - wanted.r) * (c.r - wanted.r) + (c.g - wanted.g) * (c.g - wanted.g) + (c.b - wanted.b) * (c.b - wanted.b);
        }

        for (int y = round * 2; y < high - round * 2; y += step)
        {
            for (int x = round * 2; x < wide - round * 2; x += step)
            {
                float off = Off(x, y);
                if (off >= best) continue;
                off = Mathf.Max(off, Mathf.Max(Mathf.Max(Off(x - round, y), Off(x + round, y)), Mathf.Max(Off(x, y - round), Off(x, y + round))));
                if (off >= best) continue;
                best = off;
                spot = new Vector2((x + 0.5f) / wide, (y + 0.5f) / high);
                is_ = all[y * wide + x];
            }
        }

        log.AppendFormat("    wanted {0}, the palette has {1}\n", wanted, is_);
        return found[(palette.GetHashCode(), wanted)] = spot;
    }

    private static void FacePreviews(StringBuilder log)
    {
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun != null) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        var men = new List<Soldier>();

        foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers })
        {
            for (int i = 0; i < 6; i++)
            {
                Soldier man = Soldier.Spawn(team == Team.AlliedPowers ? AlliedSoldier : CentralSoldier, controller, setup.soldierAvatar, log);
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                man.root.transform.position = new Vector3(i * 3f, 0f, team == Team.AlliedPowers ? 0f : 40f);
                SoldierLooks looks = SoldierLookRules.Get(i == 5 ? PlayerClass.Officer : i == 4 ? PlayerClass.Scout : PlayerClass.Assault, 7, false);
                looks.Face = new[] { 0, 9, 14, 19, 5, 16 }[i];
                Transform helmet = man.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Helmet") && t.GetComponentInChildren<Renderer>(true) != null);
                SoldierKit.Dress(man.root, man.animator, helmet, team, looks, man.driver);
                men.Add(man);
                bool side = i == 2;
                Carry(visuals, man, new Loadout { primary = visuals.GetWorld(WeaponId.BoltAction, team) });
                // The second of them with his eyes shut.
                Eyelids eyes = man.root.GetComponentInChildren<Eyelids>(true);
                if (i == 1 && eyes != null) eyes.lids.enabled = true;
                SoldierEyes round = man.root.GetComponentInChildren<SoldierEyes>(true);
                if (round != null) round.Show(previewLook ?? EyeRules.Of(previewMood), previewGaze, false);
                shots.Add((() => man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle),
                    () => (man.Bone(HumanBodyBones.Head).position + new Vector3(side ? 0.62f : 0.24f, 0.1f, side ? 0.2f : 0.62f), man.Bone(HumanBodyBones.Head).position + Vector3.up * 0.07f)));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "faces", 6, shots.ToArray());
    }
}
