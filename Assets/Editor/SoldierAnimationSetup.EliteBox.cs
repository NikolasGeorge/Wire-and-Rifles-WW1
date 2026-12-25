using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The box the elites' kits lie in, after a picture of Battlefield 1's that the user sent: long,
// of rough old planks in two lengths, rope handles between the battens at its ends, the lid
// thrown back, an ochre cloth over the rim, and in it one piece of each elite's (the user's wish).
// Batch EliteBoxFromCommandLine paints it, makes it anew over the old one (the map's two boxes
// are the same prefab, EliteKit) and renders elite-box.png.
public static partial class SoldierAnimationSetup
{
    private const string BoxFolder = "Assets/Data/Weapons/Elite Box", BoxPicture = BoxFolder + "/Box.png";
    private const float BoxWide = 1.5f, BoxDeep = 0.54f, BoxHigh = 0.42f, BoxBoard = 0.024f;
    private const float BedHigh = 0.31f, RimIn = 0.135f, RimMost = 0.32f;
    private static readonly Vector3 LidHinge = new Vector3(0.045f, BoxHigh + 0.016f, -BoxDeep * 0.5f - 0.006f);
    private static readonly Quaternion LidTurn = Quaternion.Euler(9f, -1.6f, 0f);

    // The picture from below: eight strips of wood, the cloth over the rim, that in the box, iron, rope, the dark.
    private const int BoxPixels = 2048, WoodStrip = 128, WoodStrips = 8;
    private const float WoodLong = 2.4f, HaspAt = -0.03f;
    private static float BoxRow(float pixel) => pixel / BoxPixels;

    // ---- Its pieces ----

    // A plank by itself, its length along z, its width along y: edges not quite straight, a splinter off here and there.
    private static Facets Board(Color key, System.Random dice, float length, float wide, float thick, float splinters = 0.25f)
    {
        float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        var f = new Facets();
        var outline = new List<(float z, float y)>();
        float hl = length * 0.5f, hw = wide * 0.5f;
        int parts = Mathf.Max(2, Mathf.RoundToInt(length / 0.15f));

        foreach (int side in Sides)
        for (int i = 0; i <= parts; i++)
        {
            bool end = i == 0 || i == parts;
            float z = side * (hl - length * i / parts), y = side * (hw - Rnd(0f, 0.0024f));
            if (end) { outline.Add((z - Mathf.Sign(z) * Rnd(0f, 0.005f), y)); continue; }
            z += Rnd(-0.03f, 0.03f);

            if (wide > 0.08f && Rnd(0f, 1f) < splinters)
            {
                float far = Rnd(0.012f, 0.03f);
                outline.Add((z + side * far, y));
                outline.Add((z + side * far * Rnd(-0.3f, 0.5f), y - side * Rnd(0.005f, 0.012f)));
                outline.Add((z - side * far * Rnd(0.7f, 1.3f), y));
            }
            else outline.Add((z, y));
        }

        int strip = dice.Next(WoodStrips);
        float start = Rnd(0.01f, 0.99f - Mathf.Min(0.95f, length / WoodLong));

        f.Printed((at, flat) =>
        {
            float x = Mathf.Abs(flat.x), y = Mathf.Abs(flat.y), z = Mathf.Abs(flat.z);
            float across = x > 0.55f * flat.magnitude || z > y ? at.y / wide + 0.5f : 0.3f + 0.2f * (at.x / thick + 0.5f);
            float along = z > x && z > y ? (at.x + thick) * 1.5f : at.z + hl;
            return new Vector2(start + along / WoodLong, BoxRow((strip + 0.02f + 0.96f * Mathf.Clamp01(across)) * WoodStrip));
        }, () => f.Cut(key, -thick * 0.5f, thick * 0.5f, 0.0028f, outline.ToArray()));

        return f;
    }

    private static Vector2 OnIron(Vector3 at, Vector3 flat) => new Vector2(Mathf.Repeat(at.x * 0.37f + at.z * 0.29f + 0.5f, 1f), BoxRow(1540f + 120f * Mathf.PingPong((at.y + at.z * 0.4f + at.x * 0.2f) * 7f, 1f)));
    private static Vector2 OnRope(Vector3 at, Vector3 flat) => new Vector2(Mathf.Clamp01(0.3f + (at.z + at.y) * 0.5f), BoxRow(1668f + 56f * Mathf.PingPong((at.x + at.y * 0.5f) * 30f, 1f)));
    private static Vector2 InTheDark(Vector3 at, Vector3 flat) => new Vector2(0.5f, BoxRow(1760f));

    // Along the rim, from the middle of the back round by the right: a place on it and the way out.
    private static (Vector3 at, Vector3 outward) OnRim(float s)
    {
        const float round = 0.03f, hx = BoxWide * 0.5f - BoxBoard * 0.5f, hz = BoxDeep * 0.5f - BoxBoard * 0.5f;
        float arc = Mathf.PI * 0.5f * round, x = hx - round, z = hz - round, far = Mathf.Repeat(s, 1f) * (4f * x + 4f * z + 4f * arc);
        (float length, Vector3 from, Vector3 way, Vector3 outward)[] path =
        {
            (x, new Vector3(0f, 0f, -hz), Vector3.right, Vector3.back), (arc, new Vector3(x, 0f, -z), Vector3.right, Vector3.back),
            (z * 2f, new Vector3(hx, 0f, -z), Vector3.forward, Vector3.right), (arc, new Vector3(x, 0f, z), Vector3.forward, Vector3.right),
            (x * 2f, new Vector3(x, 0f, hz), Vector3.left, Vector3.forward), (arc, new Vector3(-x, 0f, z), Vector3.left, Vector3.forward),
            (z * 2f, new Vector3(-hx, 0f, z), Vector3.back, Vector3.left), (arc, new Vector3(-x, 0f, -z), Vector3.back, Vector3.left),
            (x + 1f, new Vector3(-x, 0f, -hz), Vector3.right, Vector3.back)
        };

        for (int i = 0; ; i++)
        {
            if (far > path[i].length && i < path.Length - 1) { far -= path[i].length; continue; }
            if (i % 2 == 0) return (path[i].from + path[i].way * far, path[i].outward);
            float turn = far / round;
            Vector3 outward = path[i].outward * Mathf.Cos(turn) + path[i].way * Mathf.Sin(turn);
            return (path[i].from + outward * round, outward);
        }
    }

    private static float Waves(float x, float y) => Mathf.PerlinNoise(x + 50f, y + 50f) * 2f - 1f;

    // The cloth in the box and over its rim.
    private static void Lining(Facets f, Color key)
    {
        const int around = 140;
        const float over = BoxBoard * 0.5f + 0.011f, arch = Mathf.PI * over;
        float[] rows = { 0f, 0.25f, 0.5f, 0.75f, 1f, 1.25f, 1.5f, 1.75f, 2f, 2.25f, 2.5f, 2.75f, 3f, 3.12f };

        (Vector3 at, Vector3 outward, Vector2 uv) On(float s, float row)
        {
            (Vector3 on, Vector3 way) = OnRim(s);
            float round = s * 4f, behind = Mathf.Clamp01(-way.z * 1.2f);
            // How far it hangs down outside: here more, there less, at the back hardly.
            float hem = Mathf.Lerp(Mathf.Max(0.024f, 0.068f + 0.05f * Waves(round * 1.7f, 3f) + 0.034f * Waves(round * 6f, 9f)), 0.008f, behind);
            float fold = 0.55f * Waves(round * 6.5f + row * 0.3f, 20f) + 0.45f * Waves(round * 15f - row * 0.35f, 31f);
            // Flat under the hasp.
            fold = Mathf.Lerp(-0.2f, fold, way.z > 0.9f ? Mathf.Clamp01(Mathf.Abs(on.x - HaspAt) * 14f - 0.4f) : 1f);

            if (row <= 1f)
            {
                float down = 1f - row;
                float off = over + down * (0.006f + 0.1f * Mathf.Max(0f, 0.55f * Waves(round * 5f + down, 44f) + 0.45f * Waves(round * 12f - down * 0.6f, 52f) + 0.12f));
                return (on - way * off + Vector3.up * (BoxHigh - RimIn * down), -way, new Vector2(Mathf.Repeat(s, 1.0001f), BoxRow(1028f + 248f * row * RimIn / RimMost)));
            }

            if (row <= 2f)
            {
                float angle = (row - 1f) * Mathf.PI, lift = 0.85f + 1.6f * Mathf.Max(0f, fold);
                return (on - way * Mathf.Cos(angle) * over + Vector3.up * (BoxHigh + Mathf.Sin(angle) * over * lift), Vector3.up * Mathf.Sin(angle) - way * Mathf.Cos(angle), new Vector2(Mathf.Repeat(s, 1.0001f), BoxRow(1028f + 248f * (RimIn + (row - 1f) * arch) / RimMost)));
            }

            float hangs = Mathf.Min(row - 2f, 1f), curl = Mathf.Max(0f, row - 3f) / 0.12f;
            float outside = over + 0.002f + hangs * (0.005f + 0.1f * Mathf.Max(0f, fold + 0.06f)) - curl * 0.007f;
            return (on + way * outside + Vector3.up * (BoxHigh - hem * hangs + curl * 0.001f), curl > 0f ? Vector3.down : way, new Vector2(Mathf.Repeat(s, 1.0001f), BoxRow(1028f + 248f * Mathf.Min(1f, (RimIn + arch + hem * hangs) / RimMost))));
        }

        void Draw(Facets g, int steps, float[] at)
        {
            for (int i = 0; i < steps; i++)
            for (int r = 0; r + 1 < at.Length; r++)
            {
                float s = i / (float)steps, s2 = (i + 1f) / steps;
                var a = On(s, at[r]); var b = On(s2, at[r]); var c = On(s2, at[r + 1]); var d = On(s, at[r + 1]);
                g.Patch(key, a.outward + c.outward + On((s + s2) * 0.5f, (at[r] + at[r + 1]) * 0.5f).outward, a.at, b.at, c.at, d.at, a.uv, b.uv, c.uv, d.uv);
            }
        }

        f.OnlyNear(() => Draw(f, around, rows));
        f.OnlyAfar(g => Draw(g, 36, new[] { 0f, 1f, 1.5f, 2f, 3f }));

        const float hx = BoxWide * 0.5f - BoxBoard, hz = BoxDeep * 0.5f - BoxBoard;
        Vector3 Bed(float u, float v)
        {
            float edge = Mathf.Min(1f - Mathf.Abs(u), (1f - Mathf.Abs(v)) * 0.5f);
            return new Vector3(u * hx, BedHigh + 0.034f * Waves(u * 4f, v * 2f) + 0.022f * Waves(u * 11f, v * 5f + 8f) + 0.05f * Mathf.Clamp01(1f - edge * 7f), v * hz);
        }

        void Lay(Facets g, int across, int down)
        {
            for (int i = 0; i < across; i++)
            for (int j = 0; j < down; j++)
            {
                float u = i * 2f / across - 1f, u2 = (i + 1) * 2f / across - 1f, v = j * 2f / down - 1f, v2 = (j + 1) * 2f / down - 1f;
                Vector2 Uv(float x, float y) => new Vector2(0.02f + 0.72f * (x * 0.5f + 0.5f), BoxRow(1284f + 248f * (y * 0.5f + 0.5f)));
                g.Patch(key, Vector3.up, Bed(u, v), Bed(u2, v), Bed(u2, v2), Bed(u, v2), Uv(u, v), Uv(u2, v), Uv(u2, v2), Uv(u, v2));
            }
        }

        f.OnlyNear(() => Lay(f, 34, 13));
        f.OnlyAfar(g => Lay(g, 6, 2));
    }

    private static void CrateParts(Facets f)
    {
        f.smooth = true;
        Color key = Facets.PictureKey(BoxPicture);
        var dice = new System.Random(1918);
        float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        void Put(Facets board, Vector3 at, Quaternion turn) => f.Join(board.In(Matrix4x4.TRS(at, turn, Vector3.one)));
        void Nail(Vector3 at, Vector3 outward) => f.Printed(OnIron, () => f.Rivet(key, at + outward * 0.0006f, outward, Rnd(0.0042f, 0.0056f)));
        Quaternion level = Quaternion.LookRotation(Vector3.right, Vector3.up), upright = Quaternion.LookRotation(Vector3.up, Vector3.forward);
        const float row = BoxHigh / 3f, hx = BoxWide * 0.5f, hz = BoxDeep * 0.5f, half = BoxBoard * 0.5f;

        // Behind the gaps it is dark.
        f.Printed(InTheDark, () =>
        {
            f.Turned(key, new Vector3(0f, 0.016f, 0f), new Vector3(BoxWide - 0.05f, 0.02f, BoxDeep - 0.05f), Quaternion.identity, 0f);
            foreach (int side in Sides)
            {
                f.Turned(key, new Vector3(0f, BoxHigh * 0.48f, side * (hz - BoxBoard - 0.003f)), new Vector3(BoxWide - 0.056f, BoxHigh * 0.92f, 0.004f), Quaternion.identity, 0f);
                f.Turned(key, new Vector3(side * (hx - BoxBoard - 0.003f), BoxHigh * 0.48f, 0f), new Vector3(0.004f, BoxHigh * 0.92f, BoxDeep - 0.056f), Quaternion.identity, 0f);
            }
        });

        foreach (int side in Sides)
        {
            for (int r = 0; r < 3; r++)
            {
                float y = row * (r + 0.5f), seam = Rnd(-0.006f, 0.006f);

                // The long sides in two lengths that meet in the middle, on a batten inside.
                foreach (int end in Sides)
                {
                    float from = seam + end * 0.002f, to = end * hx, length = Mathf.Abs(to - from);
                    Vector3 at = new Vector3((from + to) * 0.5f, y + Rnd(-0.0015f, 0.0015f), side * (hz - half + Rnd(-0.0015f, 0.0022f)));
                    Put(Board(key, dice, length, row - 0.004f, BoxBoard), at, Quaternion.Euler(0f, 0f, Rnd(-0.22f, 0.22f)) * level);
                    foreach (float x in new[] { from + end * 0.022f, to - end * 0.02f }) foreach (float up in new[] { -0.034f, 0.036f }) Nail(new Vector3(x + Rnd(-0.005f, 0.005f), y + up + Rnd(-0.006f, 0.006f), at.z + side * half), Vector3.forward * side);
                }

                Put(Board(key, dice, BoxDeep - BoxBoard * 2f - 0.004f, row - 0.004f, BoxBoard), new Vector3(side * (hx - half - 0.002f + Rnd(-0.0015f, 0.0015f)), y, 0f), Quaternion.Euler(Rnd(-0.3f, 0.3f), 0f, 0f));
            }

            // The battens at either end stand out, the rope between them.
            foreach (int end in Sides)
            {
                Vector3 post = new Vector3(side * (hx + 0.0125f), BoxHigh * 0.5f - 0.004f, end * (hz - 0.036f));
                Put(Board(key, dice, BoxHigh + 0.004f, 0.07f, 0.027f), post, Quaternion.Euler(Rnd(-0.6f, 0.6f), 0f, 0f) * upright);
                for (int r = 0; r < 3; r++) foreach (int n in Sides) Nail(new Vector3(side * (hx + 0.026f), row * (r + 0.5f) + n * 0.022f, post.z + n * 0.014f), Vector3.right * side);
            }

            float x0 = side * (hx + 0.004f);
            Vector3[] hangs = { new Vector3(x0 - side * 0.012f, 0.322f, -0.135f), new Vector3(x0 + side * 0.012f, 0.312f, -0.127f), new Vector3(x0 + side * 0.026f, 0.225f, -0.085f), new Vector3(x0 + side * 0.03f, 0.18f, -0.01f), new Vector3(x0 + side * 0.026f, 0.215f, 0.078f), new Vector3(x0 + side * 0.012f, 0.312f, 0.127f), new Vector3(x0 - side * 0.012f, 0.322f, 0.135f) };
            f.Printed(OnRope, () =>
            {
                List<Vector3> line = Facets.Curve(hangs, 10);
                var strands = new (Vector3 at, float wide, float high)[3][];
                for (int k = 0; k < 3; k++) strands[k] = new (Vector3, float, float)[line.Count];
                Vector3 up = Vector3.up;
                float far = 0f;

                for (int i = 0; i < line.Count; i++)
                {
                    Vector3 ahead = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                    up = (up - ahead * Vector3.Dot(up, ahead)).normalized;
                    if (i > 0) far += Vector3.Distance(line[i], line[i - 1]);
                    for (int k = 0; k < 3; k++) strands[k][i] = (line[i] + Quaternion.AngleAxis(far / 0.062f * 360f + k * 120f, ahead) * up * 0.0072f, 0.0077f, 0.0077f);
                }

                f.OnlyNear(() => { foreach (var strand in strands) f.Sweep(key, 6, 1f, Vector3.up, false, strand); });
                f.OnlyAfar(g => g.Hose(key, 0.013f, 4, 1, hangs));
                foreach (int end in Sides) f.Ring(key, new Vector3(x0 + side * 0.004f, 0.32f, end * 0.133f), new Vector3(side, 0f, end * -0.6f), 0.013f, 0.0062f, 10, 5);
            });
        }

        // The lid: planks from end to end, two battens on its inner side, that now lies on top.
        const float lidRow = 0.1385f;
        for (int r = 0; r < 4; r++)
            Put(Board(key, dice, BoxWide + 0.03f + Rnd(-0.008f, 0.008f), lidRow - 0.003f, 0.022f, 0.12f), LidHinge + LidTurn * new Vector3(Rnd(-0.006f, 0.006f), Rnd(-0.001f, 0.001f), -(r + 0.5f) * lidRow), LidTurn * Quaternion.Euler(0f, Rnd(-0.25f, 0.25f), 0f) * Quaternion.LookRotation(Vector3.right, Vector3.forward));

        foreach (float x in new[] { -0.61f, 0.6f })
        {
            Put(Board(key, dice, lidRow * 4f - 0.03f, 0.075f, 0.024f), LidHinge + LidTurn * new Vector3(x, 0.0225f, -lidRow * 2f - 0.006f), LidTurn * Quaternion.Euler(0f, Rnd(-0.8f, 0.8f), 0f) * Quaternion.LookRotation(Vector3.forward, Vector3.right));
            for (int r = 0; r < 4; r++) foreach (int n in Sides) Nail(LidHinge + LidTurn * new Vector3(x + n * 0.018f, 0.0345f, -(r + 0.5f) * lidRow + n * 0.02f), LidTurn * Vector3.up);
        }

        // Iron: strap hinges, and the hasp folded over the cloth in front.
        f.Printed(OnIron, () =>
        {
            foreach (float x in new[] { -0.4f, 0.4f })
            {
                f.Lathe(key, new Vector3(x - 0.04f, BoxHigh + 0.012f, -hz - 0.008f), Vector3.right, 10, (0f, 0.006f), (0.002f, 0.0078f), (0.078f, 0.0078f), (0.08f, 0.006f));
                f.Turned(key, new Vector3(x, BoxHigh - 0.058f, -hz - 0.0035f), new Vector3(0.04f, 0.125f, 0.005f), Quaternion.identity, 0.0015f);
                f.Turned(key, LidHinge + LidTurn * new Vector3(x + 0.045f, 0.0135f, -0.1f), new Vector3(0.036f, 0.005f, 0.19f), LidTurn, 0.0015f);
                foreach (float z in new[] { -0.045f, -0.11f, -0.175f }) f.Rivet(key, LidHinge + LidTurn * new Vector3(x + 0.045f, 0.0158f, z), LidTurn * Vector3.up, 0.006f);
            }

            f.Turned(key, new Vector3(HaspAt, BoxHigh + 0.0255f, hz - 0.015f), new Vector3(0.05f, 0.005f, 0.074f), Quaternion.identity, 0.0015f);
            f.Turned(key, new Vector3(HaspAt, BoxHigh - 0.032f, hz + 0.0205f), new Vector3(0.05f, 0.12f, 0.005f), Quaternion.identity, 0.0015f);
            f.Ring(key, new Vector3(HaspAt, BoxHigh - 0.062f, hz + 0.029f), Vector3.right, 0.013f, 0.0032f, 14);
            foreach (float y in new[] { -0.006f, -0.028f }) f.Rivet(key, new Vector3(HaspAt, BoxHigh + y, hz + 0.0232f), Vector3.forward, 0.006f);
        });

        Lining(f, key);
    }

    // Planks on two beams, as high as the water in the canal and a little more.
    public const float StandHigh = 0.27f;

    private static void StandParts(Facets f)
    {
        f.smooth = true;
        Color key = Facets.PictureKey(BoxPicture);
        var dice = new System.Random(1917);
        float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);
        foreach (int side in Sides) f.Join(Board(key, dice, 0.96f, 0.36f, 0.14f, 0f).In(Matrix4x4.Translate(new Vector3(side * 0.7f, 0.058f, 0f))));

        for (int i = 0; i < 6; i++)
        {
            Vector3 at = new Vector3(Rnd(-0.03f, 0.03f), StandHigh - 0.016f, -0.4f + i * 0.16f);
            Quaternion turn = Quaternion.Euler(0f, Rnd(-1.4f, 1.4f), Rnd(-0.2f, 0.2f));
            f.Join(Board(key, dice, 1.92f + Rnd(-0.05f, 0.05f), 0.148f, 0.032f, 0.35f).In(Matrix4x4.TRS(at, turn * Quaternion.LookRotation(Vector3.right, Vector3.forward), Vector3.one)));
            foreach (int side in Sides) foreach (int end in Sides) f.Printed(OnIron, () => f.Rivet(key, at + turn * new Vector3(side * 0.7f + end * 0.02f, 0.0165f, end * 0.035f), Vector3.up, 0.0075f));
        }
    }

    private sealed partial class Facets
    {
        public bool smooth; // shaded round where it bends only a little

        // Whatever draw draws, near and far, gets its place on the picture from where it is and which way it faces.
        public void Printed(System.Func<Vector3, Vector3, Vector2> on, System.Action draw)
        {
            int near = points.Count, far = afar != null ? afar.points.Count : 0;
            draw();
            Print(this, near);
            if (afar != null) Print(afar, far);

            void Print(Facets f, int from)
            {
                for (int i = from; i + 3 < f.points.Count; i += 4)
                {
                    Vector3 a = f.points[i], b = f.points[i + 1], c = f.points[i + 2], d = f.points[i + 3];
                    Vector3 flat = (Vector3.Cross((b - a) * 1000f, (c - a) * 1000f) + Vector3.Cross((c - a) * 1000f, (d - a) * 1000f)).normalized;
                    for (int k = 0; k < 4; k++) f.pictured[i + k] = on(f.points[i + k], flat);
                }
            }
        }

        // One spot of a cloth with its place on the picture.
        public void Patch(Color key, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            int from = points.Count;
            Face(key, outward, a, b, c, d);
            if (points.Count == from) return;
            bool turned = points[from] == d && points[from + 3] == a;
            Vector2[] on = turned ? new[] { ud, uc, ub, ua } : new[] { ua, ub, uc, ud };
            for (int k = 0; k < 4; k++) pictured[from + k] = on[k];
        }

        // ---- The picture ----

        public static void PaintBox()
        {
            EnsureFolder(BoxFolder);
            var seen = new Color[BoxPixels * BoxPixels];
            var shine = new Color[4 * 128]; // one row for 16 of the picture's
            Color[] woods = { new Color(0.36f, 0.27f, 0.2f), new Color(0.3f, 0.23f, 0.172f), new Color(0.41f, 0.315f, 0.235f), new Color(0.345f, 0.283f, 0.225f), new Color(0.275f, 0.213f, 0.165f), new Color(0.385f, 0.285f, 0.2f), new Color(0.325f, 0.265f, 0.212f), new Color(0.43f, 0.345f, 0.268f) };
            Color old = new Color(0.43f, 0.4f, 0.36f), ochre = new Color(0.475f, 0.325f, 0.165f), stain = new Color(0.27f, 0.185f, 0.105f), iron = new Color(0.15f, 0.147f, 0.142f), rust = new Color(0.27f, 0.155f, 0.09f), hemp = new Color(0.5f, 0.405f, 0.27f);
            System.Func<float, float, Color> metal = Metal(iron, new Color(0.4f, 0.39f, 0.37f), false, 61f);
            static float Soft(float x) => Mathf.SmoothStep(0f, 1f, x);

            for (int y = 0; y < BoxPixels; y++)
            for (int x = 0; x < BoxPixels; x++)
            {
                Color c = new Color(0.035f, 0.03f, 0.026f);

                if (y < 1024)
                {
                    int s = y / WoodStrip;
                    float z = x * WoodLong / BoxPixels, v = (y % WoodStrip) * 0.15f / WoodStrip, edge = Mathf.Min(y % WoodStrip, WoodStrip - 1 - y % WoodStrip);
                    // Broad streaks in three flat tones, no more (the user: finer grain was too detailed for this game).
                    float streak = 0.72f * Grain(z * 1.5f + s * 17f, v * 62f) + 0.28f * Grain(z * 3.4f + s * 11f, v * 130f + 9f);
                    c = Lit(woods[s], streak < 0.39f ? 0.87f : streak < 0.58f ? 1f : 1.09f);
                    // Silvered by the weather here and there.
                    c = Color.Lerp(c, Lit(old, c.grayscale / woods[s].grayscale), 0.3f * Soft(Grain(z * 1.7f + s * 9f, v * 15f) * 3f - 1.35f));
                    // Its edges: bright where it has been knocked, else dark from the gap beside it.
                    float beside = s * 7f + (y % WoodStrip < 64 ? 0f : 33f), knocked = Soft(Grain(z * 5f, beside) * 3.4f - 1.5f), ragged = 2f + 6f * Grain(z * 13f, beside + 3f);
                    if (edge < ragged) c = Lit(c, Mathf.Lerp(0.84f, 1.13f, knocked));
                }
                else if (y < 1536)
                {
                    bool rim = y < 1280;
                    float across = (y - (rim ? 1024 : 1280)) / 256f, u = x * (rim ? 4f : 2f) / BoxPixels, v = across * (rim ? RimMost : 0.5f);
                    float cloud = 0.6f * Grain(u * 9f + (rim ? 0f : 40f), v * 13f) + 0.4f * Grain(u * 27f, v * 36f + 11f);
                    float tone = cloud < 0.36f ? 0.84f : cloud < 0.47f ? 0.93f : cloud < 0.6f ? 1f : 1.09f;
                    tone *= (x + y) % 4 < 2 ? 0.975f : 1.02f;
                    c = Lit(ochre, tone);
                    c = Color.Lerp(c, stain, 0.6f * Soft(Grain(u * 4.2f + 70f, v * 9f + (rim ? 0f : 20f)) * 3.6f - 2.05f));
                    // The light does not get down to the bottom, nor into its corners.
                    if (rim) c = Lit(c, Mathf.Lerp(0.42f, 1f, Soft(v / (RimIn * 1.05f))));
                    else c = Lit(c, Mathf.Lerp(0.42f, 0.82f, Soft(Mathf.Min(Mathf.Min(across, 1f - across) * 3.4f, Mathf.Min(x - 40f, 1516f - x) / 190f))));
                }
                else if (y < 1664)
                {
                    float z = x * 1.2f / BoxPixels, v = (y - 1536) * 0.12f / 128f;
                    c = Color.Lerp(metal(z, v), rust, 0.75f * Soft(Grain(z * 26f, v * 40f + 15f) * 3.4f - 1.6f));
                }
                else if (y < 1728) c = Lit(hemp, ((x * 2 + (y - 1664) * 3) % 26 < 8 ? 0.7f : 1.05f) * (0.85f + 0.3f * Grain(x / 40f, y / 9f)));

                c.a = 1f;
                seen[y * BoxPixels + x] = c;
            }

            // Cracks along the grain, and knots.
            var dice = new System.Random(1916);
            float Next(float from, float to) => Mathf.Lerp(from, to, (float)dice.NextDouble());

            for (int s = 0; s < WoodStrips; s++)
            {
                for (int n = 0; n < 2; n++)
                {
                    float x = Next(0f, BoxPixels), y = Next(10f, WoodStrip - 11f), long1 = Next(180f, 480f), wide = Next(1f, 1.9f), lean = Next(-0.018f, 0.018f);

                    for (int i = 0; i < long1; i++, x++, y += lean + (Grain(x * 0.05f, n * 7f + s) - 0.5f) * 0.16f)
                    {
                        float thick = wide * Mathf.Sin(Mathf.PI * i / long1);
                        for (int k = -2; k <= 2; k++) if (Mathf.Abs(k) <= thick) { int at = (s * WoodStrip + Mathf.Clamp((int)y + k, 1, WoodStrip - 2)) * BoxPixels + (int)x % BoxPixels; seen[at] = Lit(seen[at], Mathf.Abs(k) < thick - 0.5f ? 0.55f : 0.75f); }
                    }
                }

                for (int n = 0; n < 1; n++)
                {
                    float x = Next(60f, BoxPixels - 60f), y = Next(26f, WoodStrip - 27f), rx = Next(11f, 19f), ry = rx * Next(0.5f, 0.75f);

                    for (int i = -40; i <= 40; i++)
                    for (int j = -24; j <= 24; j++)
                    {
                        float r = Mathf.Sqrt(i * i / (rx * rx) + j * j / (ry * ry));
                        if (r > 1.25f || y + j < 1f || y + j > WoodStrip - 2) continue;
                        int at = (s * WoodStrip + (int)(y + j)) * BoxPixels + (int)(x + i);
                        seen[at] = Lit(seen[at], r < 0.55f ? 0.64f : 0.82f);
                    }
                }
            }

            for (int i = 0; i < 128; i++)
            {
                int y = i * 16;
                (float metallic, float smooth) = y < 1024 ? (0f, 0.16f) : y < 1536 ? (0f, 0.05f) : y < 1664 ? (0.4f, 0.42f) : (0f, 0.08f);
                for (int x = 0; x < 4; x++) shine[i * 4 + x] = new Color(metallic, metallic, metallic, smooth);
            }

            Texture2D picture = SavePicture("Box", BoxPixels, BoxPixels, seen, true, BoxFolder), gloss = SavePicture("Shine", 4, 128, shine, false, BoxFolder);
            string path = System.IO.Path.ChangeExtension(BoxPicture, ".mat");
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

    // ---- What lies in it: one piece of each elite's (the user's wish) ----

    // Turned so, it comes to stand with its lowest point at the height of `foot` and its middle over it.
    private static void SetDown(GameObject piece, Vector3 foot, Quaternion lean)
    {
        piece.transform.localPosition = Vector3.zero;
        piece.transform.localRotation = lean;
        Bounds size = BoundsOf(piece);
        piece.transform.position += piece.transform.parent.TransformPoint(foot) - new Vector3(size.center.x, size.min.y, size.center.z);
    }

    private static Bounds BoundsOf(GameObject piece)
    {
        Renderer[] looks = piece.GetComponentsInChildren<Renderer>();
        Bounds size = looks[0].bounds;
        foreach (Renderer look in looks) size.Encapsulate(look.bounds);
        return size;
    }

    private static void EliteBoxContents(Transform box, System.Text.StringBuilder log)
    {
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        var axes = new Dictionary<(bool, HumanBodyBones?), (Quaternion turn, Vector3 scale)>(); // no bone: the helmet's

        // How a man's chest, head and helmet are turned as he stands looking ahead: what he wears is made in their axes.
        foreach (bool allied in new[] { true, false })
        {
            GameObject man = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(allied ? AlliedSoldier : CentralSoldier));
            man.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = man.GetComponentsInChildren<SkinnedMeshRenderer>().First(k => k.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != man.transform) rig = rig.parent;
            Animator animator = man.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            Transform helmet = man.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            axes[(allied, null)] = (helmet.rotation, helmet.lossyScale);
            foreach (HumanBodyBones one in new[] { HumanBodyBones.Head, HumanBodyBones.Chest, HumanBodyBones.RightHand }) axes[(allied, one)] = (animator.GetBoneTransform(one).rotation, animator.GetBoneTransform(one).lossyScale);
            Object.DestroyImmediate(man);
        }

        void Lay(string name, bool allied, HumanBodyBones? on, Vector3 foot, Quaternion lean, params string[] pieces)
        {
            var group = new GameObject(name);
            group.transform.SetParent(box, false);

            foreach (string one in pieces)
            {
                var piece = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EliteFolder + "/" + one + (allied ? "_Eng" : "_Ger") + ".prefab"), group.transform);
                (piece.transform.localRotation, piece.transform.localScale) = axes[(allied, on)];
            }

            SetDown(group, foot, lean);
            log.AppendFormat("  {0}: {1}\n", name, BoundsOf(group).size.ToString("0.00"));
        }

        // grip: where the right hand would have it; ahead: where the barrel points; roll: so far on its side.
        void Gun(WeaponId id, Team team, Vector3 grip, Vector3 ahead, float roll)
        {
            WeaponVisuals.WorldWeapon world = visuals.GetWorld(id, team);
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(world.model, box);
            gun.transform.localScale = Vector3.one * world.gripScale * axes[(team == Team.AlliedPowers, HumanBodyBones.RightHand)].scale.x;
            gun.transform.localRotation = Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(0f, 0f, roll) * Quaternion.Inverse(world.grips.Frame(Quaternion.identity));
            gun.transform.position += box.TransformPoint(grip) - gun.transform.TransformPoint(world.grips.rightGrip);
            log.AppendFormat("  {0}: {1}\n", id, BoundsOf(gun).size.ToString("0.00"));
        }

        // The long gun at the back, out over the end; before it, side by side, what the others wear.
        Gun(WeaponId.TankGewehr, Team.CentralPowers, new Vector3(-0.3f, 0.4f, -0.17f), new Vector3(1f, 0.11f, 0.02f), -12f);
        Lay("Trench Raider", false, null, new Vector3(0.55f, 0.32f, 0.09f), Quaternion.Euler(-16f, 10f, 5f), "Skull Cap", "Spike Raider");
        Lay("Field Surgeon", true, null, new Vector3(0.21f, 0.31f, 0.1f), Quaternion.Euler(-14f, -14f, -4f), "Medic Bowler", "Pierced Visor");
        Lay("Sentry", false, HumanBodyBones.Chest, new Vector3(-0.15f, 0.27f, 0.02f), Quaternion.Euler(-42f, -6f, 3f), "Breastplate");
        Lay("Flame Trooper", false, HumanBodyBones.Head, new Vector3(-0.47f, 0.235f, 0.12f), Quaternion.Euler(-58f, -52f, 0f), "Burner Mask");
        Lay("Infiltrator", true, null, new Vector3(-0.53f, 0.45f, -0.11f), Quaternion.Euler(-10f, 24f, 7f), "Slouch Hat");

        foreach (Collider solid in box.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(solid);
        SoldierKit.KeepVisible(box.gameObject);
        AssetDatabase.DeleteAsset(BoxFolder + "/Contents.asset"); // what lay in it before
    }

    private static void PutEliteKitTogether(GameObject root, System.Text.StringBuilder log)
    {
        foreach (Transform child in root.transform.Cast<Transform>().ToArray()) Object.DestroyImmediate(child.gameObject);
        var stand = (GameObject)PrefabUtility.InstantiatePrefab(EliteThing("EliteStand"), root.transform);
        BoxCollider planks = stand.AddComponent<BoxCollider>();
        planks.center = new Vector3(0f, StandHigh * 0.5f - 0.06f, 0f);
        planks.size = new Vector3(1.86f, StandHigh + 0.12f, 0.92f);

        var body = (GameObject)PrefabUtility.InstantiatePrefab(EliteThing("EliteCrate"), root.transform);
        body.transform.localPosition = Vector3.up * StandHigh;
        EliteBoxContents(body.transform, log);

        // The solid parts a little smaller than what is seen: the box, and the lid behind it.
        BoxCollider chest = body.AddComponent<BoxCollider>();
        chest.center = new Vector3(0f, BoxHigh * 0.5f - 0.005f, 0f);
        chest.size = new Vector3(BoxWide - 0.02f, BoxHigh - 0.01f, BoxDeep - 0.02f);
        var lid = new GameObject("Lid Solid");
        lid.transform.SetParent(body.transform, false);
        lid.transform.localPosition = LidHinge;
        lid.transform.localRotation = LidTurn;
        BoxCollider back = lid.AddComponent<BoxCollider>();
        back.center = new Vector3(0f, 0f, -0.27f);
        back.size = new Vector3(BoxWide - 0.02f, 0.018f, 0.52f);
        EliteCrate crate = root.GetComponent<EliteCrate>();
        (crate != null ? crate : root.AddComponent<EliteCrate>()).body = body;
    }

    // The box on its stand as the map builder puts it down: Prefabs/Equipment/EliteKit.
    public static GameObject EliteKitBox()
    {
        const string path = EquipmentFolder + "/EliteKit.prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null) return made;
        var root = new GameObject("EliteKit");
        PutEliteKitTogether(root, new System.Text.StringBuilder());
        made = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return made;
    }

    public static void EliteBoxFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Elite box]\n");
        const string path = EquipmentFolder + "/EliteKit.prefab";
        Facets.PaintBox();
        EliteThingsAnew("EliteCrate", "EliteStand");
        EliteKitBox();

        // Opened, not written over: the two on the map are this one.
        GameObject open = PrefabUtility.LoadPrefabContents(path);
        PutEliteKitTogether(open, log);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(open, path);
        PrefabUtility.UnloadPrefabContents(open);

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(42f, 200f, 0f);
        (Vector3 from, Vector3 at, bool far)[] views =
        {
            (new Vector3(1.45f, 1.5f, 1.75f), new Vector3(-0.08f, 0.5f, 0f), false), (new Vector3(-0.1f, 1.6f, 1.7f), new Vector3(-0.05f, 0.48f, 0f), false), (new Vector3(-1.6f, 1.45f, 1.45f), new Vector3(-0.1f, 0.5f, 0f), false),
            (new Vector3(0.05f, 2.45f, 0.5f), new Vector3(0.05f, 0.5f, -0.06f), false), (new Vector3(1.5f, 1f, 0.75f), new Vector3(0.6f, 0.55f, 0.05f), false), (new Vector3(0.8f, 1.6f, -2.2f), new Vector3(0f, 0.5f, 0f), false),
            (new Vector3(1.45f, 1.5f, 1.75f), new Vector3(-0.08f, 0.5f, 0f), true), (new Vector3(0.45f, 1.35f, 0.95f), new Vector3(0.2f, 0.65f, 0f), false), (new Vector3(-5f, 2.2f, 7f), new Vector3(0f, 0.5f, 0f), false)
        };
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (var view in views)
        {
            var kit = (GameObject)PrefabUtility.InstantiatePrefab(saved);
            Vector3 stands = new Vector3(shots.Count * 40f, 0f, 0f);
            kit.transform.position = stands;
            if (view.far) foreach (LODGroup levels in kit.GetComponentsInChildren<LODGroup>()) levels.ForceLOD(Mathf.Min(1, levels.lodCount - 1));
            shots.Add((() => { }, () => (stands + view.from, stands + view.at)));
        }

        foreach (string name in new[] { "EliteCrate", "EliteStand" })
        foreach (MeshFilter shape in AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/" + name + ".prefab").GetComponentsInChildren<MeshFilter>()) log.AppendFormat("  {0}: {1} triangles\n", shape.name, shape.sharedMesh.triangles.Length / 3);
        log.AppendFormat("  body is set: {0}\n", saved.GetComponent<EliteCrate>().body != null);
        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "elite-box", 3, shots.ToArray(), 840, 600);
        Sheet("Builds/soldier-shots", "elite-box", 3, shots.ToArray(), 840, 600);
        Debug.Log(log.ToString());
        Finished();
    }
}
