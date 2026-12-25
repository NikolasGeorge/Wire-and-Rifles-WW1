using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Assault's ammo pouch (it was the ammo box before): one small one off the belt, open, with
// two clips in it (the user: "just a single small pouch"). British webbing, German leather. One
// painted picture for both (Data/Weapons/Ammo Pouch), in broad tones. Batch PouchesFromCommandLine
// paints it, makes both anew, fits only these to the hands and renders Builds/soldier-shots/
// ammo-pouches.png, -held.png and -fp.png.
public static partial class SoldierAnimationSetup
{
    private const string PouchFolder = "Assets/Data/Weapons/Ammo Pouch", PouchPicture = PouchFolder + "/Pouch.png";

    // The fields of the picture, four across and four up.
    private const int PouchKhaki = 0, PouchWebbing = 1, PouchBrown = 2, PouchBrownStrap = 3,
        PouchBrass = 8, PouchSteel = 9, PouchCopper = 10, PouchDark = 11, PouchThread = 12;
    private const float PouchFieldWide = 0.24f, PouchFieldHigh = 0.16f;

    // Seen from the side it faces, its bottom where the mud is.
    private static System.Func<Vector3, Vector3, Vector2> OnPouch(int field) => (at, flat) =>
    {
        float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z);
        (float across, float up) = y > x && y > z ? (at.x, at.z + 0.09f) : x > z ? (at.z + 0.04f, at.y) : (at.x, at.y);
        float u = Mathf.PingPong(across / PouchFieldWide + 10.5f, 1f), v = Mathf.PingPong(up / PouchFieldHigh + 10.06f, 1f);
        return new Vector2((field % 4 + 0.015f + 0.97f * u) / 4f, (field / 4 + 0.03f + 0.94f * v) / 4f);
    };

    private static GameObject AmmoPouch(bool allied, bool anew = false)
    {
        string name = allied ? "AmmoPouch_Eng" : "AmmoPouch_Ger", path = EquipmentFolder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null && !anew) return made;
        var parts = new Facets { smooth = true };
        PouchParts(parts, allied);
        return SaveForAfar(name, path, parts, Matrix4x4.identity);
    }

    // ---- Its pieces ----

    // The front +z, up +y, its bottom at 0.
    private static void PouchParts(Facets f, bool allied)
    {
        Color key = Facets.PictureKey(PouchPicture);
        var dice = new System.Random(allied ? 302 : 304);
        float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        void In(int field, System.Action draw) => f.Printed(OnPouch(field), draw);

        // Round a pocket: a box with soft corners.
        Vector3[] Round(Vector3 at, float wide, float deep, float square, int sides) => Enumerable.Range(0, sides).Select(i =>
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / sides, x = Mathf.Cos(a), z = Mathf.Sin(a);
            return at + new Vector3(Mathf.Sign(x) * Power(Mathf.Abs(x), square) * wide, 0f, Mathf.Sign(z) * Power(Mathf.Abs(z), square) * deep);
        }).ToArray();

        // A row of thread, look only from close by.
        void Sewn(Vector3 from, Vector3 to, Vector3 outward, float apart = 0.0062f)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(from, to) / apart));
            Quaternion turn = Quaternion.LookRotation(to - from, outward);
            f.OnlyNear(() => In(PouchThread, () => { for (int i = 0; i < n; i++) f.Turned(key, Vector3.Lerp(from, to, (i + 0.5f) / n), new Vector3(0.0011f, 0.0012f, apart * 0.62f), turn, 0f); }));
        }

        void Stud(Vector3 at, Vector3 outward, float r, int field)
        {
            In(field, () => f.Lathe(key, at - outward * 0.001f, outward, 12, (0f, r * 1.25f), (0.0014f, r * 1.25f), (0.002f, r * 0.95f), (0.0032f, r), (0.0048f, r * 0.72f), (0.0053f, 0f)));
        }

        // One clip: five rounds, points up, not all pushed down as far.
        void Clip(Vector3 foot, float lean)
        {
            Quaternion turn = Quaternion.Euler(Rnd(-3f, 3f), 0f, lean);
            f.OnlyNear(() =>
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 at = foot + turn * new Vector3((i - 2) * 0.0128f, Rnd(-0.0012f, 0.0012f), 0f), up = turn * Vector3.up;
                    In(PouchBrass, () => f.Lathe(key, at, up, 7, (0f, 0.006f), (0.036f, 0.0057f), (0.0415f, 0.0043f), (0.0485f, 0.0042f)));
                    In(PouchCopper, () => f.Lathe(key, at + up * 0.0475f, up, 7, (0f, 0.0039f), (0.009f, 0.0036f), (0.0165f, 0.0025f), (0.0225f, 0.0011f), (0.0238f, 0f)));
                }

                // The strip that holds them, a tongue of it bent up at either end.
                In(PouchSteel, () => { foreach (int side in Sides) f.Turned(key, foot + turn * new Vector3(side * 0.0335f, 0.0245f, 0f), new Vector3(0.0014f, 0.016f, 0.0085f), turn * Quaternion.Euler(0f, 0f, side * -7f), 0.0003f); });
            });
            f.OnlyAfar(g => g.Printed(OnPouch(PouchBrass), () => g.Turned(key, foot + turn * new Vector3(0f, 0.03f, 0f), new Vector3(0.062f, 0.066f, 0.0085f), turn, 0f)));
        }

        // A pocket; so many clips beside each other in so many rows. Its flap thrown back, or shut
        // over it with a strap and a stud.
        void Pocket(Vector3 foot, float wide, float high, float deep, int cloth, int trim, int metal, float square, bool open, int beside = 1, int rows = 1, float bulge = 0.0035f, int studs = 1, bool pointed = false)
        {
            Vector3 Up(float y, float z = 0f, float x = 0f) => foot + new Vector3(x, y, z);
            float w = wide * 0.5f, d = deep * 0.5f;
            In(cloth, () => f.Sweep(key, 20, square, Vector3.forward, false, (Up(0f), w - 0.007f, d - 0.006f), (Up(0.0025f), w - 0.0025f, d - 0.002f), (Up(high * 0.16f), w + bulge * 0.5f, d + bulge * 0.7f), (Up(high * 0.45f), w + bulge * 0.7f, d + bulge),
                (Up(high * 0.75f), w + bulge * 0.2f, d + bulge * 0.5f), (Up(high - 0.001f), w - 0.0005f, d - 0.0005f)));

            // The piece sewn on round the foot, and the seams at the sides.
            In(trim, () => f.Sweep(key, 20, square, Vector3.forward, false, (Up(0.0008f), w - 0.0012f, d - 0.0006f), (Up(high * 0.12f), w + bulge * 0.42f + 0.0012f, d + bulge * 0.6f + 0.0012f), (Up(high * 0.17f), w + bulge * 0.52f + 0.0012f, d + bulge * 0.72f + 0.0012f), (Up(high * 0.176f), w + bulge * 0.5f, d + bulge * 0.7f)));
            Sewn(Up(high * 0.15f, d + bulge * 0.68f + 0.0014f, -w * 0.84f), Up(high * 0.15f, d + bulge * 0.68f + 0.0014f, w * 0.84f), Vector3.forward);
            foreach (int side in Sides)
            {
                In(trim, () => f.Sweep(key, 6, 0.6f, Vector3.forward, false, (Up(high * 0.17f, 0f, side * (w + bulge * 0.45f)), 0.0016f, 0.0048f), (Up(high * 0.45f, 0f, side * (w + bulge * 0.62f)), 0.0016f, 0.0048f), (Up(high * 0.75f, 0f, side * (w + bulge * 0.2f)), 0.0016f, 0.0048f), (Up(high - 0.002f, 0f, side * (w - 0.0004f)), 0.0016f, 0.0048f)));
                Sewn(Up(high * 0.2f, 0.0029f, side * (w + bulge * 0.5f + 0.0017f)), Up(high * 0.85f, 0.0029f, side * (w + bulge * 0.15f + 0.0017f)), Vector3.right * side);
            }

            if (open)
            {
                // The rim folded over, the lining, the dark further down.
                Vector3[] outer = Round(Up(high), w - 0.0003f, d - 0.0003f, square, 20), inner = Round(Up(high - 0.001f), w - 0.0026f, d - 0.0026f, square, 20), deepIn = Round(Up(high - 0.03f), w - 0.0032f, d - 0.0032f, square, 20);
                In(trim, () => f.Sweep(key, 6, 0.75f, Vector3.up, true, outer.Select(p => (p + Vector3.down * 0.0035f, 0.0017f, 0.0048f)).ToArray()));
                f.OnlyNear(() =>
                {
                    In(cloth, () => { for (int i = 0; i < 20; i++) { int j = (i + 1) % 20; f.Spot(key, foot - (inner[i] + inner[j]) * 0.5f, new[] { inner[i], inner[j], deepIn[j], deepIn[i] }); } });
                    In(PouchDark, () => { for (int i = 1; i + 1 < 19; i += 2) f.Spot(key, Vector3.up, new[] { deepIn[0], deepIn[i], deepIn[i + 1], deepIn[i + 2] }); });
                });
                f.OnlyAfar(g => g.Printed(OnPouch(PouchDark), () => g.Turned(key, Up(high - 0.02f), new Vector3(wide * 0.94f, 0.034f, deep * 0.9f), Quaternion.identity, 0f)));

                for (int row = 0; row < rows; row++)
                for (int c = 0; c < beside; c++)
                {
                    float x = (c - (beside - 1) * 0.5f) * (wide - 0.008f) / beside, z = (row - (rows - 1) * 0.5f) * Mathf.Min(0.0165f, (deep - 0.01f) / rows);
                    Clip(Up(high - 0.036f - (rows - 1 - row) * -0.005f + Rnd(-0.003f, 0.004f), -z, x), Rnd(-3.2f, 3.2f));
                }
            }

            // The flap: from the back of the rim over, or thrown back and hanging.
            float thick = cloth == PouchBrown ? 0.0019f : 0.0015f, over = w + 0.0022f;
            Vector3[] way = open
                ? new[] { Up(high * 0.72f, -d - 0.0016f), Up(high - 0.002f, -d - 0.002f), Up(high + 0.0135f, -d - 0.0072f), Up(high + 0.0175f, -d - 0.0185f), Up(high + 0.0075f, -d - 0.0315f), Up(high - 0.02f, -d - 0.038f), Up(high - 0.052f, -d - 0.0365f), Up(high - 0.068f, -d - 0.0345f) }
                : new[] { Up(high * 0.72f, -d - 0.0016f), Up(high - 0.004f, -d - 0.002f), Up(high + 0.0048f, -d + 0.0045f), Up(high + 0.0072f, 0f), Up(high + 0.005f, d - 0.003f), Up(high - 0.005f, d + 0.0042f), Up(high * 0.72f, d + bulge + 0.0034f), Up(high * 0.5f, d + bulge + 0.0036f) };
            List<Vector3> line = Facets.Curve(way, 3);
            int last = line.Count - 1;
            float Narrower(int i) { float end = Mathf.InverseLerp(last - 4, last, i); return pointed ? over * (1f - 0.42f * end) : over - 0.008f * end * end; }
            In(cloth, () => f.Sweep(key, 8, 0.4f, Vector3.back, false, line.Select((p, i) => (p, Narrower(i), thick)).ToArray()));

            // Its edge bound, and sewn.
            Vector3 Out(int i) { Vector3 along = (line[Mathf.Min(last, i + 1)] - line[Mathf.Max(0, i - 1)]).normalized; return Vector3.Cross(Vector3.right, along).normalized * -1f; }
            foreach (int side in Sides) In(trim, () => f.Sweep(key, 6, 0.6f, Vector3.back, false, line.Select((p, i) => (p + Vector3.right * side * (Narrower(i) - 0.0022f), 0.003f, thick + 0.0009f)).ToArray()));
            In(trim, () => f.Sweep(key, 6, 0.6f, Out(last), false, (line[last] - Vector3.right * Narrower(last), thick + 0.0009f, 0.003f), (line[last] + Vector3.right * Narrower(last), thick + 0.0009f, 0.003f)));

            for (int s = 0; s < studs; s++)
            {
                float x = (s - (studs - 1) * 0.5f) * wide * 0.52f;
                Vector3 at = Vector3.right * x;

                if (open)
                {
                    // The strap hangs from the flap's end, the stud it goes on is on the front.
                    In(trim, () => f.Sweep(key, 8, 0.45f, Vector3.back, false, (at + line[last - 3] + Vector3.back * 0.003f, 0.0072f, 0.0013f), (at + line[last - 1] + Vector3.back * 0.0036f, 0.0072f, 0.0013f), (at + line[last] + new Vector3(0f, -0.016f, 0.001f), 0.007f, 0.0013f), (at + line[last] + new Vector3(0f, -0.029f, 0.006f), 0.0064f, 0.0013f), (at + line[last] + new Vector3(0f, -0.033f, 0.008f), 0.0032f, 0.001f)));
                    Stud(Up(high * 0.42f, d + bulge, x), Vector3.forward, 0.0042f, metal);
                }
                else
                {
                    In(trim, () => f.Sweep(key, 8, 0.45f, Vector3.forward, false, (Up(high * 0.68f, d + bulge + 0.0062f, x), 0.0076f, 0.0014f), (Up(high * 0.5f, d + bulge + 0.0066f, x), 0.0076f, 0.0014f), (Up(high * 0.36f, d + bulge + 0.0044f, x), 0.0074f, 0.0014f), (Up(high * 0.27f, d + bulge + 0.0032f, x), 0.0066f, 0.0014f), (Up(high * 0.235f, d + bulge + 0.0028f, x), 0.003f, 0.0011f)));
                    Stud(Up(high * 0.36f, d + bulge + 0.0058f, x), Vector3.forward, 0.0042f, metal);
                    Sewn(Up(high * 0.655f, d + bulge + 0.0077f, x - 0.0055f), Up(high * 0.655f, d + bulge + 0.0077f, x + 0.0055f), Vector3.forward, 0.0036f);
                }
            }
        }

        // On the back what it goes on the belt with.
        int own = allied ? PouchKhaki : PouchBrown, trimmed = allied ? PouchWebbing : PouchBrownStrap, hard = allied ? PouchBrass : PouchSteel;
        if (allied) Pocket(Vector3.zero, 0.09f, 0.088f, 0.044f, own, trimmed, hard, 0.36f, true, 1, 2, pointed: true);
        else Pocket(Vector3.zero, 0.082f, 0.084f, 0.044f, own, trimmed, hard, 0.24f, true, 1, 2, 0.0014f);
        foreach (int side in Sides) In(trimmed, () => f.Sweep(key, 8, 0.45f, Vector3.back, false, (new Vector3(side * 0.022f, 0.012f, -0.0235f), 0.0085f, 0.0014f), (new Vector3(side * 0.022f, 0.02f, -0.0275f), 0.0085f, 0.0014f), (new Vector3(side * 0.022f, 0.045f, -0.0285f), 0.0085f, 0.0014f), (new Vector3(side * 0.022f, 0.06f, -0.0245f), 0.0085f, 0.0014f)));
    }

    private sealed partial class Facets
    {
        public static void PaintPouch()
        {
            const int wide = 512, high = 256, across = wide * 4, up = high * 4;
            EnsureFolder(PouchFolder);
            var seen = new Color[across * up];
            var shine = new Color[16];
            static float Soft(float x) => Mathf.SmoothStep(0f, 1f, x);
            static float Tone(float cloud) => cloud < 0.36f ? 0.85f : cloud < 0.47f ? 0.94f : cloud < 0.61f ? 1f : 1.08f;
            Color mud = new Color(0.215f, 0.165f, 0.115f);

            for (int field = 0; field < 16; field++)
            {
                (Color of, float metal, float smooth) = field switch
                {
                    PouchKhaki => (new Color(0.425f, 0.37f, 0.25f), 0f, 0.06f), PouchWebbing => (new Color(0.36f, 0.315f, 0.21f), 0f, 0.08f),
                    PouchBrown => (new Color(0.3f, 0.175f, 0.098f), 0f, 0.4f), PouchBrownStrap => (new Color(0.215f, 0.122f, 0.07f), 0f, 0.42f),
                    PouchBrass => (new Color(0.6f, 0.45f, 0.2f), 0.5f, 0.62f), PouchSteel => (new Color(0.33f, 0.33f, 0.325f), 0.45f, 0.5f), PouchCopper => (new Color(0.52f, 0.29f, 0.17f), 0.5f, 0.6f), PouchThread => (new Color(0.56f, 0.5f, 0.375f), 0f, 0.05f), _ => (new Color(0.035f, 0.03f, 0.026f), 0f, 0.05f)
                };
                shine[field] = new Color(metal, metal, metal, smooth);
                bool leather = field == PouchBrown || field == PouchBrownStrap, cloth = field == PouchKhaki || field == PouchWebbing;
                float seed = field * 13.7f;

                for (int y = 0; y < high; y++)
                for (int x = 0; x < wide; x++)
                {
                    float u = x * PouchFieldWide / wide, v = y * PouchFieldHigh / high;
                    float cloud = 0.62f * Grain(u * 21f + seed, v * 24f) + 0.38f * Grain(u * 62f + seed, v * 70f + 5f);
                    // Cloth in one tone, all but: patches on it look like camouflage.
                    Color c = Lit(of, cloth ? Mathf.Lerp(1f, Tone(cloud), 0.3f) : Tone(cloud));

                    if (cloth)
                    {
                        // The weave: only just to be seen. Webbing in ribs.
                        c = Lit(c, field == PouchWebbing ? (y % 10 < 3 ? 0.86f : 1.04f) : (x / 2 + y / 2) % 2 == 0 ? 0.97f : 1.025f);
                        // Bleached where it is rubbed, dark where it was wet.
                        c = Color.Lerp(c, Lit(of, 1.2f), 0.5f * Soft(Grain(u * 8f + seed + 50f, v * 10f) * 1.8f - 0.75f));
                        c = Color.Lerp(c, Lit(of, 0.72f), 0.5f * Soft(Grain(u * 7f + seed + 90f, v * 9f) * 1.9f - 0.95f));
                    }
                    else if (leather)
                    {
                        // Creased, and scuffed lighter in patches.
                        float crease = Mathf.Abs(Grain(u * 34f + seed, v * 62f + 20f) - 0.5f);
                        if (crease < 0.02f) c = Lit(c, Mathf.Lerp(0.82f, 1f, crease / 0.02f));
                        c = Color.Lerp(c, new Color(0.44f, 0.285f, 0.175f), 0.62f * Soft(Grain(u * 26f + seed + 30f, v * 31f) * 4.2f - 2.55f));
                    }
                    else if (field == PouchBrass || field == PouchCopper || field == PouchSteel)
                    {
                        c = Lit(c, 0.92f + 0.16f * Grain(u * 160f + seed, v * 40f));
                        if (field != PouchCopper) c = Color.Lerp(c, Lit(of, field == PouchSteel ? 1.7f : 1.36f), 0.4f * Soft(Grain(u * 90f + seed, v * 120f) * 4f - 2.4f));
                    }

                    // Mud up from the bottom, with a ragged edge; the odd splash above it.
                    if (cloth || leather)
                    {
                        float height = v - PouchFieldHigh * 0.06f, edge = 0.004f + 0.024f * Grain(u * 30f + seed, 3f) + 0.006f * Grain(u * 120f + seed, 8f);
                        float dirty = Mathf.Max(0.78f * Soft(1f - (height - edge * 0.55f) / 0.006f), 0.45f * Soft(Grain(u * 85f + seed, v * 85f + 60f) * 9f - 7.6f));
                        c = Color.Lerp(c, Lit(mud, Tone(Grain(u * 50f, v * 50f + seed))), dirty);
                    }

                    c.a = 1f;
                    seen[(field / 4 * high + y) * across + field % 4 * wide + x] = c;
                }
            }

            Texture2D picture = SavePicture("Pouch", across, up, seen, true, PouchFolder), gloss = SavePicture("Shine", 4, 4, shine, false, PouchFolder);
            string path = System.IO.Path.ChangeExtension(PouchPicture, ".mat");
            Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (paint == null) AssetDatabase.CreateAsset(paint = new Material(Shader.Find("Universal Render Pipeline/Lit")), path);
            paint.SetTexture("_BaseMap", picture);
            paint.SetColor("_BaseColor", Color.white);
            paint.SetTexture("_MetallicGlossMap", gloss);
            paint.EnableKeyword("_METALLICSPECGLOSSMAP");
            paint.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(paint);
            AssetDatabase.SaveAssets();
        }
    }

    // ---- In the game ----

    // Its back on his palm, the clips up as his arm hangs.
    private static string FitPouch(Vector3 min, Vector3 max, float scale, Hand hand, out Vector3 position, out Quaternion rotation)
    {
        rotation = Quaternion.LookRotation(hand.normal, -hand.fingers);
        position = hand.palm + hand.normal * 0.034f + hand.fingers * 0.03f - rotation * (new Vector3(0f, (min.y + max.y) * 0.5f, 0f) * scale);
        return "on the palm";
    }

    // He himself sees it held up by its side, the clips towards him: the palm against the end at
    // his right (-x: its front looks at him), the fingers round the back.
    private static void HoldPouch(WeaponVisuals.WorldItem item, Hand hand, Vector3 handPosition, Quaternion handRotation)
    {
        Quaternion turn = Quaternion.LookRotation(new Vector3(0f, 0.97f, 0.25f), new Vector3(0f, 0.25f, -0.97f)) * Quaternion.Inverse(Quaternion.LookRotation(hand.thumbSide, hand.fingers));
        Bounds size = BoundsOf(item.model);
        item.grips.rightGrip = new Vector3(size.min.x + 0.002f, 0.042f, 0.004f);
        item.grips.rightOffset = turn * (handPosition - hand.palm - hand.normal * 0.012f);
        item.grips.rightEuler = (turn * handRotation).eulerAngles;
    }

    public static void PouchesFromCommandLine()
    {
        var log = new StringBuilder("[Pouches]\n");
        Facets.PaintPouch();
        foreach (bool allied in new[] { true, false }) AmmoPouch(allied, true);
        string[] ids = { WeaponVisuals.AlliedPouch, WeaponVisuals.CentralPouch };
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        WeaponVisuals before = Object.Instantiate(visuals);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar, log);
        visuals.worldItems = visuals.worldItems.Where(i => !ids.Contains(i.id)).ToArray();
        FitItems(visuals, soldier, false, log);
        FitFirstPersonArms(visuals, soldier, log);

        // Everything else as it was.
        visuals.itemHandPosition = before.itemHandPosition;
        visuals.itemHandEuler = before.itemHandEuler;
        visuals.armsPosition = before.armsPosition;
        visuals.worldItems = visuals.worldItems.Select(i => ids.Contains(i.id) ? i : before.worldItems.First(b => b.id == i.id)).ToArray();
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        var held = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (string id in ids)
        foreach (bool close in new[] { false, true })
        {
            WeaponVisuals.WorldItem item = visuals.GetItem(id);
            held.Add((() =>
            {
                Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.SemiAutoRifle, Team.AlliedPowers) });
                for (int s = 2; s <= SoldierPoseRules.MaxSlot; s++) soldier.driver.SetItem(s, s == 4 ? item : null);
                soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, item.stance, 4);
            }, () =>
            {
                Vector3 hand = soldier.Bone(HumanBodyBones.RightHand).position;
                return close ? (hand + new Vector3(0.55f, 0.25f, 0.5f), hand + Vector3.down * 0.1f) : (new Vector3(1.3f, 1.35f, 1.55f), new Vector3(-0.2f, 1f, 0.1f));
            }));
        }

        Sheet("Builds/soldier-shots", "ammo-pouches-held", 4, held.ToArray());
        Sheet("Builds/soldier-shots", "ammo-pouches-held", 4, held.ToArray());
        Object.DestroyImmediate(soldier.root);
        OwnView(visuals, ids.Select(id => (id, 4, HeldAction.None, 0f)).ToArray(), "ammo-pouches-fp", log);
        PouchLooks(log);
        Debug.Log(log.ToString());
        Finished();
    }

    // ammo-pouches.png: both by themselves, from before and behind.
    private static void PouchLooks(StringBuilder log)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(42f, 205f, 0f);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (bool allied in new[] { true, false })
        {
            var parts = new Facets { smooth = true };
            PouchParts(parts, allied);
            Vector3 middle = new Vector3(allied ? 3f : 6f, 0.05f, 0f);
            parts.Show("Look").transform.position = middle + Vector3.down * 0.05f;
            log.Append("  ").Append(allied ? "British" : "German").Append(": ").Append(parts.Triangles).Append(" triangles\n");
            foreach (int side in Sides) shots.Add((() => { }, () => (middle + new Vector3(-0.13f, 0.14f, -side * 0.21f), middle)));
        }

        Sheet("Builds/soldier-shots", "ammo-pouches", 4, shots.ToArray());
        Sheet("Builds/soldier-shots", "ammo-pouches", 4, shots.ToArray());
    }
}
