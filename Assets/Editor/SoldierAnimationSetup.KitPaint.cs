using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The paint of everything carried in slots 4 to 6 (SoldierAnimationSetup.Equip.cs): one
// picture, Data/Weapons/Equipment/Equipment.png, a field for each stuff and along its top a
// strip for the edges, where paint and blueing are rubbed off. In broad tones, no fine grain.
// Facets with `kit` set draw in plain colours and mark their edges by themselves; Onto() puts
// what has been drawn on the picture, at the place it was drawn at.
public static partial class SoldierAnimationSetup
{
    private static readonly Color KitRaw = new Color(0.44f, 0.345f, 0.235f), KitOlive = new Color(0.235f, 0.25f, 0.16f), KitCream = new Color(0.565f, 0.53f, 0.43f), KitOld = new Color(0.33f, 0.25f, 0.175f),
        KitHide = new Color(0.085f, 0.08f, 0.077f), KitField = new Color(0.29f, 0.305f, 0.27f), KitPaper = new Color(0.52f, 0.43f, 0.29f), KitStencil = new Color(0.6f, 0.57f, 0.45f),
        KitBottle = new Color(0.19f, 0.105f, 0.05f), KitCopper = new Color(0.52f, 0.29f, 0.17f), KitTin = new Color(0.42f, 0.43f, 0.43f), KitLens = new Color(0.07f, 0.1f, 0.13f), KitShell = new Color(0.205f, 0.215f, 0.15f),
        KitGun = new Color(0.335f, 0.33f, 0.24f), KitBomb = new Color(0.33f, 0.075f, 0.055f), KitMirror = new Color(0.74f, 0.79f, 0.82f);

    private const string KitPaintFolder = "Assets/Data/Weapons/Equipment", KitPicture = KitPaintFolder + "/Equipment.png";

    private sealed partial class Facets
    {
        public bool kit;

        private const int KitWide = 512, KitHigh = 256, KitRim = 32, KitAcross = 4, KitUp = 8;

        // key; how it is painted; its tone and that of its edges; metal, smooth; metres across a field.
        private static (Color of, string how, Color tone, Color edge, float metal, float smooth, float wide)[] kitFields;

        private static (Color of, string how, Color tone, Color edge, float metal, float smooth, float wide)[] KitFields => kitFields ??= new[]
        {
            (Steel, "metal", new Color(0.196f, 0.208f, 0.218f), new Color(0.45f, 0.465f, 0.475f), 0.4f, 0.55f, 0.4f), (Worn, "metal", new Color(0.4f, 0.41f, 0.415f), new Color(0.66f, 0.67f, 0.67f), 0.5f, 0.6f, 0.4f),
            (Brass, "metal", new Color(0.54f, 0.405f, 0.18f), new Color(0.82f, 0.66f, 0.36f), 0.5f, 0.62f, 0.2f), (Iron, "rust", new Color(0.19f, 0.187f, 0.18f), new Color(0.42f, 0.41f, 0.39f), 0.35f, 0.4f, 0.6f),
            (Walnut, "wood", new Color(0.36f, 0.235f, 0.145f), Color.clear, 0f, 0.4f, 0.8f), (WalnutDark, "wood", new Color(0.255f, 0.165f, 0.11f), Color.clear, 0f, 0.4f, 0.8f), (Ebony, "wood", new Color(0.12f, 0.095f, 0.082f), Color.clear, 0f, 0.5f, 0.4f),
            (Leather, "hide", new Color(0.265f, 0.152f, 0.088f), new Color(0.43f, 0.275f, 0.17f), 0f, 0.38f, 0.4f),
            (KitRaw, "plank", new Color(0.445f, 0.345f, 0.235f), new Color(0.52f, 0.42f, 0.3f), 0f, 0.14f, 0.85f), (KitOlive, "painted", new Color(0.235f, 0.25f, 0.158f), new Color(0.44f, 0.36f, 0.25f), 0f, 0.2f, 0.85f),
            (KitCream, "painted", new Color(0.57f, 0.535f, 0.435f), new Color(0.44f, 0.355f, 0.25f), 0f, 0.22f, 0.85f), (KitOld, "plank", new Color(0.325f, 0.243f, 0.17f), new Color(0.45f, 0.355f, 0.255f), 0f, 0.16f, 0.85f),
            (KitHide, "pebble", new Color(0.088f, 0.082f, 0.078f), new Color(0.2f, 0.165f, 0.14f), 0f, 0.36f, 0.24f), (KitField, "enamel", new Color(0.27f, 0.285f, 0.25f), new Color(0.5f, 0.42f, 0.25f), 0.1f, 0.4f, 0.24f),
            (Linen, "cloth", new Color(0.6f, 0.575f, 0.5f), Color.clear, 0f, 0.05f, 0.3f), (LinenDark, "cloth", new Color(0.49f, 0.465f, 0.395f), Color.clear, 0f, 0.05f, 0.3f),
            (Canvas, "cloth", new Color(0.4f, 0.35f, 0.24f), Color.clear, 0f, 0.06f, 0.3f), (KitPaper, "paper", new Color(0.52f, 0.43f, 0.29f), new Color(0.62f, 0.54f, 0.4f), 0f, 0.1f, 0.3f),
            (Cord, "rope", new Color(0.46f, 0.37f, 0.24f), Color.clear, 0f, 0.06f, 0.3f), (Red, "chipped", new Color(0.44f, 0.085f, 0.065f), Color.clear, 0f, 0.2f, 0.3f),
            (KitStencil, "chipped", new Color(0.56f, 0.53f, 0.42f), Color.clear, 0f, 0.18f, 0.3f), (Cream, "paper", new Color(0.61f, 0.575f, 0.475f), new Color(0.68f, 0.65f, 0.55f), 0f, 0.1f, 0.2f),
            (Glass, "glass", new Color(0.5f, 0.58f, 0.56f), new Color(0.72f, 0.78f, 0.76f), 0.1f, 0.86f, 0.2f), (KitBottle, "glass", new Color(0.185f, 0.098f, 0.045f), new Color(0.42f, 0.25f, 0.12f), 0.05f, 0.85f, 0.2f),
            (Dark, "flat", new Color(0.035f, 0.033f, 0.032f), new Color(0.1f, 0.1f, 0.1f), 0f, 0.1f, 0.3f), (KitCopper, "metal", new Color(0.5f, 0.28f, 0.165f), new Color(0.7f, 0.44f, 0.28f), 0.5f, 0.6f, 0.2f),
            (KitTin, "metal", new Color(0.4f, 0.41f, 0.41f), new Color(0.62f, 0.63f, 0.63f), 0.45f, 0.45f, 0.3f), (KitLens, "glass", new Color(0.05f, 0.075f, 0.105f), new Color(0.3f, 0.36f, 0.42f), 0.2f, 0.94f, 0.12f),
            (KitShell, "enamel", new Color(0.195f, 0.205f, 0.145f), new Color(0.4f, 0.4f, 0.375f), 0.15f, 0.42f, 0.3f), (KitGun, "enamel", new Color(0.305f, 0.3f, 0.215f), new Color(0.5f, 0.495f, 0.45f), 0.2f, 0.45f, 0.3f),
            (KitBomb, "enamel", new Color(0.31f, 0.062f, 0.045f), new Color(0.43f, 0.3f, 0.26f), 0.15f, 0.42f, 0.3f), (KitMirror, "glass", new Color(0.8f, 0.84f, 0.86f), new Color(0.9f, 0.93f, 0.95f), 0.95f, 0.96f, 0.2f)
        }; // full: 32 of them have room

        private static bool HasKitEdge(Color colour) => KitFields.Any(k => k.of == colour && (k.edge != Color.clear || k.how == "wood"));

        private static Vector2 OnKit(Color colour, Vector3 at, Vector3 flat)
        {
            int field = System.Array.FindIndex(KitFields, k => k.of == colour);
            bool edge = field < 0;
            if (edge) field = System.Array.FindIndex(KitFields, k => EdgeOf(k.of) == colour);
            if (field < 0) (edge, field) = (false, Enumerable.Range(0, KitFields.Length).OrderBy(n => Unlike(KitFields[n].of, colour)).First()); // the one most like it
            float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z), wide = KitFields[field].wide;
            (float along, float across) = x >= y && x >= z ? (at.z, at.y) : y >= z ? (at.z, at.x) : (at.x, at.y);
            const int body = KitHigh - KitRim;
            float u = 0.01f + 0.98f * Mathf.PingPong(along / wide + 10.5f, 1f);
            float v = edge ? body + 6f + 20f * Mathf.PingPong(across / 0.02f + 10f, 1f) : 5f + (body - 10f) * Mathf.PingPong(across * KitWide / (wide * body) + 10.5f, 1f);
            return new Vector2((field % KitAcross + u) / KitAcross, (field / KitAcross * KitHigh + v) / (KitHigh * KitUp));
        }

        // What has been drawn so far, put on the picture; `shift` moves it there, that no two planks look the same.
        public Facets Onto(Vector3 shift)
        {
            var set = new Facets { smooth = true, plain = plain };
            set.points.AddRange(points);
            var all = new List<int>();

            foreach (KeyValuePair<Color, List<int>> face in faces)
            {
                if (face.Key == ClearVial || face.Key == ClearDose) continue; // last, see below
                int done = -1;
                all.AddRange(face.Value);

                foreach (int i in face.Value)
                {
                    int q = i - i % 4;
                    if (q == done) continue;
                    done = q;
                    Vector3 a = points[q], b = points[q + 1], c = points[q + 2], d = points[q + 3];
                    Vector3 flat = (Vector3.Cross((b - a) * 1000f, (c - a) * 1000f) + Vector3.Cross((c - a) * 1000f, (d - a) * 1000f)).normalized;
                    for (int k = 0; k < 4; k++) set.pictured[q + k] = OnKit(face.Key, points[q + k] + shift, flat);
                }
            }

            set.faces[PictureKey(KitPicture)] = all;
            // To be seen through, and what is within before what is round it.
            foreach (Color clear in new[] { ClearDose, ClearVial }) if (faces.TryGetValue(clear, out List<int> seen)) set.faces[clear] = seen;
            if (afar != null) set.afar = afar.Onto(shift);
            foreach ((string part, Facets shape) in parts) set.parts.Add((part, shape.Onto(shift)));
            return set;
        }

        // ---- The picture ----

        public static void PaintKit()
        {
            EnsureFolder(KitPaintFolder);
            const int across = KitWide * KitAcross, up = KitHigh * KitUp;
            var seen = new Color[across * up];
            var shine = new Color[KitAcross * KitUp * 4]; // each field a row for its edges too
            static float Soft(float x) => Mathf.SmoothStep(0f, 1f, x);
            static float Tone(float cloud) => cloud < 0.36f ? 0.86f : cloud < 0.47f ? 0.94f : cloud < 0.61f ? 1f : 1.08f;

            for (int field = 0; field < KitFields.Length; field++)
            {
                (Color _, string how, Color tone, Color edge, float metal, float smooth, float wide) = KitFields[field];
                float seed = field * 17.3f + 3f;
                System.Func<float, float, Color> body = how == "metal" || how == "rust" ? Metal(tone, edge, false, seed) : how == "wood" ? Wood(tone, false, seed) : null;
                System.Func<float, float, Color> rim = how == "metal" || how == "rust" ? Metal(tone, edge, true, seed) : how == "wood" ? Wood(tone, true, seed) : null;
                for (int r = 0; r < 4; r++) shine[(field / KitAcross * 4 + r) * KitAcross + field % KitAcross] = new Color(metal, metal, metal, smooth);

                for (int y = 0; y < KitHigh; y++)
                for (int x = 0; x < KitWide; x++)
                {
                    bool onRim = y >= KitHigh - KitRim;
                    float u = x * wide / KitWide, v = y * wide / KitWide;
                    float cloud = 0.62f * Grain(u * 14f + seed, v * 16f) + 0.38f * Grain(u * 42f + seed, v * 47f + 5f);
                    Color c = body != null ? body(u, v) : Lit(tone, Tone(cloud));

                    switch (how)
                    {
                        case "rust":
                            c = Color.Lerp(c, new Color(0.265f, 0.15f, 0.085f), 0.7f * Soft(Grain(u * 19f + seed, v * 24f + 15f) * 3.4f - 1.65f));
                            break;

                        case "plank":
                        case "painted":
                        {
                            // Broad streaks along it in three tones; a dark crack now and then.
                            Color wood = how == "plank" ? tone : new Color(0.42f, 0.335f, 0.235f);
                            float streak = 0.72f * Grain(u * 1.9f + seed, v * 64f) + 0.28f * Grain(u * 4.2f + seed, v * 140f + 9f);
                            Color bare = Lit(wood, streak < 0.39f ? 0.84f : streak < 0.58f ? 1f : 1.11f);
                            if (Mathf.Abs(Grain(u * 2.4f + seed + 50f, v * 30f) - 0.5f) < 0.006f) bare = Lit(bare, 0.62f);
                            if (how == "plank") { c = bare; break; }

                            // Painted by hand, the streaks just to be seen under it; worn off in long patches, rimmed by a lighter one.
                            c = Lit(tone, (streak < 0.39f ? 0.95f : streak < 0.58f ? 1f : 1.04f) * Mathf.Lerp(0.93f, 1.07f, cloud));
                            float off = 0.7f * Grain(u * 9f + seed + 20f, v * 34f) + 0.3f * Grain(u * 40f + seed, v * 95f + 60f);
                            if (off > 0.685f) c = bare; else if (off > 0.665f) c = Lit(c, 1.16f);
                            c = Color.Lerp(c, new Color(0.2f, 0.155f, 0.11f), 0.42f * Soft(Grain(u * 6f + seed + 70f, v * 8f) * 3f - 1.75f));
                            break;
                        }

                        case "hide":
                        case "pebble":
                        {
                            c = Lit(tone, Mathf.Lerp(1f, Tone(cloud), 0.8f));
                            float crease = Mathf.Abs(Grain(u * 30f + seed, v * 55f + 20f) - 0.5f);
                            if (how == "hide" && crease < 0.02f) c = Lit(c, Mathf.Lerp(0.8f, 1f, crease / 0.02f));
                            if (how == "pebble") c = Lit(c, Mathf.Lerp(0.8f, 1.25f, Grain(u * 620f, v * 620f)));
                            c = Color.Lerp(c, edge, 0.5f * Soft(Grain(u * 22f + seed + 30f, v * 26f) * 4.2f - 2.6f));
                            break;
                        }

                        case "enamel":
                            c = Lit(tone, Mathf.Lerp(0.95f, 1.05f, cloud));
                            if (0.6f * Grain(u * 45f + seed, v * 50f) + 0.4f * Grain(u * 160f + seed, v * 170f) > 0.71f) c = Lit(edge, 0.9f);
                            break;

                        case "cloth":
                            c = Lit(tone, Mathf.Lerp(1f, Tone(cloud), 0.35f) * ((x / 2 + y / 2) % 2 == 0 ? 0.965f : 1.03f));
                            c = Color.Lerp(c, Lit(tone, 0.74f), 0.42f * Soft(Grain(u * 9f + seed + 90f, v * 11f) * 2.2f - 1.15f));
                            break;

                        case "paper":
                        {
                            c = Lit(tone, Mathf.Lerp(0.95f, 1.05f, cloud));
                            c = Color.Lerp(c, new Color(0.34f, 0.25f, 0.15f), 0.4f * Soft(Grain(u * 13f + seed + 60f, v * 15f) * 3.4f - 2.1f));
                            break;
                        }

                        case "rope":
                            c = Lit(tone, ((x + y * 2) % 22 < 7 ? 0.66f : (x + y * 2) % 22 > 17 ? 0.88f : 1.08f) * (0.88f + 0.24f * Grain(u * 40f + seed, v * 60f)));
                            break;

                        // A thin coat with a brush: what is under it looks through where it has gone.
                        case "chipped":
                        {
                            c = Lit(tone, Mathf.Lerp(0.9f, 1.08f, cloud));
                            float gone = 0.6f * Grain(u * 60f + seed, v * 70f) + 0.4f * Grain(u * 170f + seed, v * 190f);
                            Color under = field % 2 == 1 ? new Color(0.5f, 0.45f, 0.36f) : new Color(0.25f, 0.255f, 0.165f);
                            if (gone > 0.6f) c = under; else if (gone > 0.56f) c = Color.Lerp(c, under, 0.45f);
                            break;
                        }

                        case "glass":
                            c = Lit(tone, Mathf.Lerp(0.9f, 1.1f, cloud));
                            break;
                    }

                    if (onRim)
                    {
                        // Rubbed off and on along it, never in sharp patches.
                        float worn = Soft((0.6f * Grain(u * 30f + seed, v * 24f) + 0.4f * Grain(u * 110f + seed, v * 90f)) * 2.4f - 0.55f);
                        c = rim != null ? rim(u, v) : edge != Color.clear ? Color.Lerp(c, Lit(edge, Mathf.Lerp(0.9f, 1.1f, cloud)), 0.25f + 0.75f * worn) : c;
                    }

                    c.a = 1f;
                    seen[(field / KitAcross * KitHigh + y) * across + field % KitAcross * KitWide + x] = c;
                }
            }

            Texture2D picture = SavePicture("Equipment", across, up, seen, true, KitPaintFolder), gloss = SavePicture("Shine", KitAcross, KitUp * 4, shine, false, KitPaintFolder);
            string path = System.IO.Path.ChangeExtension(KitPicture, ".mat");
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
}
