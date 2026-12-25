using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The paint of the elites' guns, for the user found them too bare: one picture for all of them,
// a strip for each colour (wood with its grain, blued steel with scuffs and scratches, leather)
// and one more for its edges, rubbed bright. Drawn anew each time by PaintGuns; painted, not
// photographed, in few tones. Facets with `fine` set are painted with it by themselves: every
// edge taken off is a rubbed one, round things are shaded round. One material for a whole gun.
public static partial class SoldierAnimationSetup
{
    private static readonly Color Ebony = new Color(0.14f, 0.105f, 0.085f);

    private sealed partial class Facets
    {
        public bool fine;

        private const string PaintFolder = "Assets/Data/Weapons/Elite Guns";
        private const int Across = 2048, Strip = 128, Strips = 16;
        private const float PaintFrom = -0.62f, PaintLong = 1.64f, PaintHigh = 0.1f;

        // Edges have keys of their own: near their colour, for what is told apart by colour.
        private static Color EdgeOf(Color c) => new Color(c.r + 0.0101f, c.g, c.b);

        // From below: each colour and over it its edges.
        private static readonly (System.Func<Color> of, bool edges)[] strips =
        {
            (() => Steel, false), (() => Steel, true), (() => Iron, false), (() => Iron, true), (() => Worn, false), (() => Worn, true), (() => Dark, false), (() => Dark, true),
            (() => Ebony, false), (() => Ebony, true), (() => WalnutDark, false), (() => WalnutDark, true), (() => Walnut, false), (() => Walnut, true), (() => Leather, false), (() => Brass, false)
        };

        private static int StripOf(Color colour)
        {
            if (colour == Polished) colour = Worn;
            for (int i = 0; i < Strips; i++) if ((strips[i].edges ? EdgeOf(strips[i].of()) : strips[i].of()) == colour) return i;
            return System.Array.IndexOf(strips, strips.Where(s => !s.edges).OrderBy(s => Unlike(s.of(), colour)).First()); // the one most like it
        }

        private static float Unlike(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);

        public static Color Rubbing(Color colour) => strips.Any(s => s.edges && s.of() == colour) ? EdgeOf(colour) : colour;
        private Color Rubbed(Color colour) => plain ? colour : kit ? HasKitEdge(colour) ? EdgeOf(colour) : colour : fine ? Rubbing(colour) : colour;

        // A corner taken off, on what is turned on a lathe.
        private static bool IsEdge((float along, float radius) a, (float along, float radius) b)
        {
            float along = Mathf.Abs(a.along - b.along), across = Mathf.Abs(a.radius - b.radius);
            return along > 0.0003f && along < 0.0036f && across > 0.0003f && across < 0.0036f;
        }

        // How often the strip has been gone over from edge to edge there: it is folded at every
        // whole one, and a large triangle has to be cut there.
        public static float Folds(Vector3 at, Vector3 flat)
        {
            float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z);
            return (x >= y || z > y ? at.y + 0.31f : at.x + 0.27f) / PaintHigh;
        }

        // Along the gun is along the strip; across it whichever way the face lies.
        public static Vector2 OnPaint(Color colour, Vector3 at, Vector3 flat)
        {
            float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z);
            float along = z > x && z > y ? at.x * 0.8f + 0.2f : at.z, across = Folds(at, flat) * PaintHigh;
            float up = 0.06f + 0.88f * Mathf.PingPong(across, PaintHigh) / PaintHigh;
            return new Vector2((along - PaintFrom) / PaintLong, (StripOf(colour) + up) / Strips);
        }

        private Mesh Painted(out Material[] paints)
        {
            var mesh = new Mesh { indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces.Values.SelectMany(f => f).ToArray(), 0);
            mesh.RecalculateNormals();
            Vector3[] flat = mesh.normals;
            var on = new Vector2[points.Count];
            foreach (KeyValuePair<Color, List<int>> face in faces) foreach (int i in face.Value) on[i] = OnPaint(face.Key, laid.MultiplyPoint3x4(points[i]), laid.MultiplyVector(flat[i]));
            mesh.uv = on;
            Rounded(mesh, plain ? 0.7f : 0.86f);
            mesh.RecalculateBounds();
            paints = new[] { GunPaint() };
            return mesh;
        }

        // ---- The picture ----

        public static Material GunPaint() => AssetDatabase.LoadAssetAtPath<Material>(PaintFolder + "/Elite Guns.mat");

        public static void PaintGuns()
        {
            EnsureFolder(PaintFolder);
            var seen = new Color[Across * Strip * Strips];
            var shine = new Color[4 * 4 * Strips];

            for (int s = 0; s < Strips; s++)
            {
                Color of = strips[s].of();
                bool edges = strips[s].edges;
                float metal = 0f, smooth = 0.3f;
                System.Func<float, float, Color> tone;
                if (of == Walnut) (tone, smooth) = (Wood(new Color(0.345f, 0.222f, 0.135f), edges, 3f), 0.42f);
                else if (of == WalnutDark) (tone, smooth) = (Wood(new Color(0.255f, 0.165f, 0.11f), edges, 41f), 0.42f);
                else if (of == Ebony) (tone, smooth) = (Wood(new Color(0.135f, 0.1f, 0.082f), edges, 77f), 0.5f);
                else if (of == Leather) (tone, smooth) = (Hide(new Color(0.175f, 0.12f, 0.082f)), 0.32f);
                else if (of == Brass) (tone, metal, smooth) = (Metal(new Color(0.6f, 0.45f, 0.2f), new Color(0.8f, 0.64f, 0.34f), false, 13f), 0.5f, 0.6f);
                else if (of == Dark) (tone, smooth) = ((z, v) => edges ? new Color(0.13f, 0.13f, 0.13f) : new Color(0.04f, 0.04f, 0.042f), 0.2f);
                else if (of == Worn) (tone, metal, smooth) = (Metal(new Color(0.46f, 0.47f, 0.475f), new Color(0.66f, 0.67f, 0.67f), edges, 29f), 0.45f, 0.6f);
                else if (of == Iron) (tone, metal, smooth) = (Metal(new Color(0.265f, 0.262f, 0.25f), new Color(0.47f, 0.465f, 0.44f), edges, 53f), 0.35f, 0.5f);
                else (tone, metal, smooth) = (Metal(new Color(0.196f, 0.208f, 0.218f), new Color(0.43f, 0.445f, 0.455f), edges, 91f), 0.35f, 0.55f);

                for (int y = 0; y < Strip; y++)
                for (int x = 0; x < Across; x++) seen[(s * Strip + y) * Across + x] = tone(PaintFrom + x * PaintLong / Across, y * PaintHigh / Strip);
                for (int i = 0; i < 16; i++) shine[s * 16 + i] = new Color(metal, metal, metal, edges ? smooth + 0.08f : smooth);
            }

            // Scratches: short, bright, hardly crossing the way it was wiped.
            var dice = new System.Random(1918);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)dice.NextDouble());

            foreach (int s in new[] { 0, 2 })
            for (int n = 0; n < 420; n++)
            {
                float x = Next(0f, Across), y = Next(4f, Strip - 5f), lean = Next(-0.35f, 0.35f), strength = Next(0.1f, 0.3f);
                Color bright = s == 0 ? new Color(0.4f, 0.42f, 0.44f) : new Color(0.5f, 0.49f, 0.46f);

                for (float far = Next(8f, 46f); far > 0f; far--, x++, y += lean)
                {
                    int at = (s * Strip + Mathf.Clamp((int)y, 0, Strip - 1)) * Across + (int)x % Across;
                    seen[at] = Color.Lerp(seen[at], bright, strength);
                }
            }

            Texture2D picture = SavePicture("Paint", Across, Strip * Strips, seen, true), gloss = SavePicture("Shine", 4, 4 * Strips, shine, false);
            string path = PaintFolder + "/Elite Guns.mat";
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

        private static Texture2D SavePicture(string name, int wide, int high, Color[] seen, bool colours, string folder = PaintFolder)
        {
            string path = folder + "/" + name + ".png";
            var picture = new Texture2D(wide, high, TextureFormat.RGBA32, false, !colours);
            picture.SetPixels(seen);
            File.WriteAllBytes(path, picture.EncodeToPNG());
            Object.DestroyImmediate(picture);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.sRGBTexture = colours;
            importer.wrapModeU = colours ? TextureWrapMode.Mirror : TextureWrapMode.Clamp; // a gun longer than the picture
            importer.wrapModeV = TextureWrapMode.Clamp;
            importer.filterMode = colours ? FilterMode.Trilinear : FilterMode.Point;
            importer.mipmapEnabled = colours;
            importer.anisoLevel = colours ? 4 : 0;
            importer.maxTextureSize = 2048;
            importer.textureCompression = colours ? TextureImporterCompression.CompressedHQ : TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static float Grain(float x, float y) => Mathf.Clamp01(Mathf.PerlinNoise(x + 100f, y + 100f));
        private static Color Lit(Color c, float by) => new Color(c.r * by, c.g * by, c.b * by, 1f);

        // Long streaks in five tones, dark pores in them, a knot here and there bends them.
        private static System.Func<float, float, Color> Wood(Color of, bool edges, float seed) => (z, v) =>
        {
            float bent = v + (Grain(z * 4f + seed, v * 14f) - 0.5f) * 0.022f;
            float streak = Grain(z * 5.5f + seed, bent * 210f) * 0.68f + Grain(z * 13f + seed, bent * 520f + 7f) * 0.32f;
            float tone = streak < 0.33f ? 0.75f : streak < 0.43f ? 0.88f : streak < 0.56f ? 1f : streak < 0.66f ? 1.1f : 1.2f;
            tone *= 0.88f + 0.24f * Grain(z * 9f + seed, v * 26f + 31f);
            if (Grain(z * 30f + seed, bent * 900f) > 0.8f) tone *= 0.72f;
            if (edges) tone = Mathf.Lerp(tone, 1f, 0.5f) * Mathf.Lerp(1.15f, 1.5f, Mathf.SmoothStep(0f, 1f, Grain(z * 34f + seed, v * 60f) * 1.6f - 0.25f));
            Color c = Lit(of, tone);
            return tone > 1f ? new Color(c.r * 1.03f, c.g, c.b * 0.95f, 1f) : c;
        };

        // Blued, wiped lengthwise, browner where hands have been; its edges bright with gaps.
        private static System.Func<float, float, Color> Metal(Color of, Color bright, bool edges, float seed) => (z, v) =>
        {
            if (edges)
            {
                // Off and on along it, never in sharp patches.
                float worn = Grain(z * 38f + seed, v * 24f) * 0.6f + Grain(z * 150f + seed, v * 90f) * 0.4f;
                return Color.Lerp(of, bright, 0.42f + 0.58f * Mathf.SmoothStep(0f, 1f, worn * 2.2f - 0.6f));
            }

            float cloud = Grain(z * 16f + seed, v * 38f), wiped = Grain(z * 9f + seed, v * 620f);
            float tone = Mathf.Lerp(0.93f, 1.07f, Mathf.SmoothStep(0f, 1f, cloud * 1.8f - 0.4f)) * (0.93f + 0.14f * wiped);
            Color c = Lit(of, tone);
            float brown = Grain(z * 11f + seed + 40f, v * 30f);
            c = Color.Lerp(c, new Color(of.grayscale * 1.2f, of.grayscale * 1.0f, of.grayscale * 0.8f), 0.3f * Mathf.SmoothStep(0f, 1f, brown * 4f - 2.4f));
            if (Grain(z * 70f + seed, v * 170f) > 0.85f) c = Color.Lerp(c, bright, 0.2f);
            return c;
        };

        private static System.Func<float, float, Color> Hide(Color of) => (z, v) =>
        {
            float cloud = Grain(z * 24f, v * 50f), crack = Mathf.Abs(Grain(z * 95f, v * 150f) - 0.5f);
            return Lit(of, (cloud < 0.4f ? 0.82f : cloud < 0.62f ? 1f : 1.24f) * (crack < 0.03f ? 0.66f : 1f));
        };

        // ---- Finer tools ----

        // A stock carved smooth through these: length, height of its middle, half its width and
        // height; its ends are rounded off by themselves.
        public void Carved(Color colour, int sides, float square, params (float z, float y, float wide, float high)[] cuts)
        {
            var line = new List<(float z, float y, float wide, float high)>();
            float[] Of(int i) => new[] { cuts[i].y, cuts[i].wide, cuts[i].high };
            float[] Slope(int i) { int a = Mathf.Max(0, i - 1), b = Mathf.Min(cuts.Length - 1, i + 1); float[] p = Of(a), q = Of(b); return p.Select((x, k) => (q[k] - x) / (cuts[b].z - cuts[a].z)).ToArray(); }

            for (int i = 0; i + 1 < cuts.Length; i++)
            {
                float far = cuts[i + 1].z - cuts[i].z;
                int steps = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(far) / 0.021f));
                float[] a = Of(i), b = Of(i + 1), sa = Slope(i), sb = Slope(i + 1);

                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps, t2 = t * t, t3 = t2 * t;
                    float[] v = Enumerable.Range(0, 3).Select(k => (2f * t3 - 3f * t2 + 1f) * a[k] + (t3 - 2f * t2 + t) * far * sa[k] + (3f * t2 - 2f * t3) * b[k] + (t3 - t2) * far * sb[k]).ToArray();
                    line.Add((cuts[i].z + far * t, v[0], v[1], v[2]));
                }
            }

            line.Add(cuts[cuts.Length - 1]);
            var first = line[0];
            var last = line[line.Count - 1];
            float way = Mathf.Sign(last.z - first.z) * 0.003f;
            line.Insert(0, (first.z - way, first.y, first.wide - 0.0026f, first.high - 0.0026f));
            line.Add((last.z + way, last.y, last.wide - 0.0026f, last.high - 0.0026f));
            Stock(colour, sides, square, line.ToArray());
        }

        // The corners of an outline drawn round.
        public static (float z, float y)[] Drawn(int steps, params (float z, float y)[] through) => Curve(through.Select(p => new Vector3(p.z, p.y, 0f)).ToArray(), steps).Select(p => (p.x, p.y)).ToArray();

        // A jacket with long holes cut through it, their ends taken off at the corners: four rows
        // round it, so many along it. What is under it is dark.
        public void Pierced(Color colour, Vector3 from, float length, float radius, float thick, int holes, float hole, float turned)
        {
            float each = length / holes, corner = hole * 0.13f;
            var z = new List<float> { 0f };
            for (int h = 0; h < holes; h++) { float at = h * each + (each - hole) * 0.5f; z.AddRange(new[] { at, at + corner, at + hole - corner, at + hole }); }
            z.Add(length);
            float[] turns = { 0f, 8f, 28f, 36f, 54f, 72f, 90f };
            int around = 24;
            float Angle(int i) => (turned + (i / 6) * 90f + turns[i % 6]) * Mathf.Deg2Rad;
            Vector3 P(int i, int j, float r) => from + new Vector3(Mathf.Cos(Angle(i)) * r, Mathf.Sin(Angle(i)) * r, z[j]);
            // The corner that is left of a cell: -1 = all of it, 4 = nothing, else 0-3 (across, along).
            int Left(int i, int j)
            {
                int across = i % 6, along = (j - 1) % 4;
                if (j < 1 || j > holes * 4 - 1 || along == 3 || across > 2) return -1;
                if (along == 1 || across == 1) return 4;
                return (across == 0 ? 0 : 1) + (along == 0 ? 0 : 2);
            }

            // Whether there is anything along this side of a cell: 0 and 1 across it, 2 and 3 along it.
            bool Solid(int i, int j, int side)
            {
                if (j < 0 || j > z.Count - 2) return true;
                int left = Left((i + around) % around, j);
                if (left == -1) return true;
                if (left == 4) return false;
                return side < 2 ? left % 2 == side : left / 2 == side - 2;
            }

            Lathe(Dark, from, Vector3.forward, 20, (0f, radius - thick * 1.6f), (length, radius - thick * 1.6f));

            for (int i = 0; i < around; i++)
            for (int j = 0; j + 1 < z.Count; j++)
            {
                int left = Left(i, j);
                float outer = radius, inner = radius - thick;
                Vector3 a = P(i, j, outer), b = P(i + 1, j, outer), c = P(i + 1, j + 1, outer), d = P(i, j + 1, outer);
                Vector3 a2 = P(i, j, inner), b2 = P(i + 1, j, inner), c2 = P(i + 1, j + 1, inner), d2 = P(i, j + 1, inner);
                Vector3 up = (a + c) * 0.5f - from;
                up.z = 0f;
                if (left == -1) Face(colour, up, a, b, c, d);

                if (left >= 0 && left < 4)
                {
                    (Vector3 p, Vector3 q, Vector3 r, Vector3 q2, Vector3 r2) = left == 0 ? (a, b, d, b2, d2) : left == 1 ? (b, a, c, a2, c2) : left == 2 ? (d, a, c, a2, c2) : (c, b, d, b2, d2);
                    Face(colour, up, p, q, r, r);
                    Face(Rubbed(colour), (q + r) * 0.5f - p, q, r, r2, q2);
                }

                if (Solid(i, j, 1) != Solid(i + 1, j, 0)) Face(Rubbed(colour), Solid(i, j, 1) ? b - a : a - b, b, c, c2, b2);
                if (Solid(i, j, 3) != Solid(i, j + 1, 2)) Face(Rubbed(colour), Solid(i, j, 3) ? Vector3.forward : Vector3.back, d, c, c2, d2);
            }
        }

        // Chequering: small pyramids over a patch (its corners in turn), so many by so many.
        public void Chequered(Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int across, int down, float high)
        {
            Vector3 On(float u, float v) => Vector3.Lerp(Vector3.Lerp(a, b, u), Vector3.Lerp(d, c, u), v);

            for (int i = 0; i < across; i++)
            for (int j = 0; j < down; j++)
            {
                Vector3 p = On(i / (float)across, j / (float)down), q = On((i + 1f) / across, j / (float)down), r = On((i + 1f) / across, (j + 1f) / down), s = On(i / (float)across, (j + 1f) / down);
                Vector3 top = (p + r) * 0.5f + outward.normalized * high, middle = (p + r) * 0.5f;
                Face(Rubbed(colour), p + q - middle * 2f + outward, p, q, top, top);
                Face(colour, q + r - middle * 2f + outward, q, r, top, top);
                Face(colour, r + s - middle * 2f + outward, r, s, top, top);
                Face(Rubbed(colour), s + p - middle * 2f + outward, s, p, top, top);
            }

            if (!plain) Afar.Face(colour, outward, a, b, c, d);
        }

        // Fine ribs over a patch, from its first side to the one across.
        public void Ribbed(Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int ribs, float high)
        {
            for (int i = 0; i < ribs; i++)
            {
                Vector3 p = Vector3.Lerp(a, d, i / (float)ribs), q = Vector3.Lerp(b, c, i / (float)ribs), r = Vector3.Lerp(b, c, (i + 1f) / ribs), s = Vector3.Lerp(a, d, (i + 1f) / ribs);
                Vector3 up = outward.normalized * high, left = (p + s) * 0.5f + up, right = (q + r) * 0.5f + up;
                Face(Rubbed(colour), outward, p, q, right, left);
                Face(colour, outward, left, right, r, s);
            }

            if (!plain) Afar.Face(colour, outward, a, b, c, d);
        }

        // A dark opening in a side with a rim round it.
        public void Opening(Color rim, Vector3 at, float deep, float high, float along, float tilt = 0f)
        {
            Quaternion turn = Quaternion.Euler(tilt, 0f, 0f);
            Turned(rim, at, new Vector3(deep, high + 0.003f, along + 0.003f), turn, 0.0009f);
            Turned(Dark, at, new Vector3(deep + 0.0006f, high, along), turn, 0f);
        }
    }
}
