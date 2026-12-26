using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// All that is carried in slots 4 to 6, made in code in one style (the user's wish: they were from
// three packs): ammo box, med box, toolbox, both dressings, axe, both field glasses, flare pistol,
// whistle and morphine. The ammo pouch has a file of its own (AmmoPouch.cs), the periscope is in
// Models.cs. Paint: KitPaint.cs. Batch EquipmentFromCommandLine paints it, makes everything anew
// over the old, fits only these to the hands and renders Builds/soldier-shots/equipment.png,
// equipment-held.png and equipment-fp.png.
public static partial class SoldierAnimationSetup
{
    // Puts pieces together, each drawn at 0 and then moved, so that the grain goes with it.
    private sealed class Bench
    {
        public readonly Facets all = new Facets { smooth = true };
        private readonly System.Random dice;
        public Bench(int seed) => dice = new System.Random(seed);
        public float Rnd(float from, float to) => from + (float)dice.NextDouble() * (to - from);

        public void Put(Vector3 at, Quaternion turn, System.Action<Facets> draw, Vector3 shift = default)
        {
            var piece = new Facets { kit = true };
            draw(piece);
            all.Join(piece.Onto(shift).In(Matrix4x4.TRS(at, turn, Vector3.one)));
        }

        public void Draw(System.Action<Facets> draw) => Put(Vector3.zero, Quaternion.identity, draw);
        public void Join(Bench other, Vector3 at, Quaternion turn) => all.Join(other.all.In(Matrix4x4.TRS(at, turn, Vector3.one)));

        // A board by its middle: which way it runs and which way it faces.
        public void Plank(Color of, Vector3 middle, Vector3 along, Vector3 outward, float length, float wide, float thick, float bevel = 0.0026f) =>
            Put(middle, Quaternion.LookRotation(along, Vector3.Cross(along, outward)), f => f.Turned(of, Vector3.zero, new Vector3(thick, wide, length), Quaternion.identity, bevel), new Vector3(0f, Rnd(-0.09f, 0.09f), Rnd(-0.06f, 0.06f)));

        // A band of iron laid on, nailed down at so many places.
        public void Iron1(Color of, Vector3 middle, Vector3 along, Vector3 outward, float length, float wide, int nails, float thick = 0.0026f)
        {
            Vector3 across = Vector3.Cross(along, outward);
            Plank(of, middle + outward * thick * 0.5f, along, outward, length, wide, thick, 0.0007f);
            Draw(f => { for (int i = 0; i < nails; i++) f.Rivet(Worn, middle + outward * thick + along * (nails == 1 ? 0f : Mathf.Lerp(-0.5f, 0.5f, i / (nails - 1f)) * (length - 0.022f)) + across * (i % 2 == 0 ? 1f : -1f) * wide * 0.14f, outward, 0.0036f); });
        }
    }

    // ---- The boxes ----

    private const float AmmoLong = 0.6f, AmmoDeep = 0.3f, AmmoHigh = 0.24f, MedLong = 0.58f, MedDeep = 0.3f, MedHigh = 0.19f, ToolsLong = 0.7f, ToolsDeep = 0.27f;

    // Four sides of two boards each and a floor.
    private static void BoxSides(Bench b, Color of, float length, float deep, float high, float thick)
    {
        b.Plank(KitRaw, new Vector3(0f, thick * 0.5f + 0.001f, 0f), Vector3.right, Vector3.up, length - 0.006f, deep - 0.006f, thick);

        for (int i = 0; i < 2; i++)
        foreach (int side in Sides)
        {
            float y = (i + 0.5f) * high * 0.5f, h = high * 0.5f - 0.0016f;
            b.Plank(of, new Vector3(b.Rnd(-0.0015f, 0.0015f), y, side * (deep - thick) * 0.5f), Vector3.right, Vector3.forward * side, length + b.Rnd(-0.004f, 0.003f), h, thick);
            b.Plank(of, new Vector3(side * (length - thick) * 0.5f, y, 0f), Vector3.forward, Vector3.right * side, deep - thick * 2f + 0.002f, h, thick);
        }
    }

    // Rounds in their clips, points up, as in the pouch.
    private static void Clips(Bench b, Vector3 foot, float yaw)
    {
        Quaternion turn = Quaternion.Euler(b.Rnd(-2.5f, 2.5f), yaw, b.Rnd(-2.5f, 2.5f));
        b.Draw(f =>
        {
            f.OnlyNear(() =>
            {
                for (int i = 0; i < 5; i++)
                {
                    Vector3 at = foot + turn * new Vector3((i - 2) * 0.0128f, 0f, 0f), up = turn * Vector3.up;
                    f.Lathe(Brass, at, up, 6, (0f, 0.006f), (0.036f, 0.0057f), (0.0415f, 0.0043f), (0.0485f, 0.0042f));
                    f.Lathe(KitCopper, at + up * 0.0475f, up, 6, (0f, 0.0039f), (0.012f, 0.0033f), (0.0205f, 0.0016f), (0.0238f, 0f));
                }
            });
            f.OnlyAfar(g => g.Turned(Brass, foot + turn * new Vector3(0f, 0.03f, 0f), new Vector3(0.063f, 0.068f, 0.0095f), turn, 0f));
        });
    }

    // A paper packet tied up with string.
    private static void Packet(Bench b, Color of, Vector3 middle, Vector3 size, float yaw, bool tied = true)
    {
        b.Put(middle, Quaternion.Euler(0f, yaw, 0f), f =>
        {
            f.Turned(of, Vector3.zero, size, Quaternion.identity, 0.0022f);
            if (!tied) return;
            Vector3 h = size * 0.5f + Vector3.one * 0.0006f;
            f.Sweep(Cord, 4, 1f, Vector3.up, true, (new Vector3(0f, h.y, h.z), 0.0013f, 0.0013f), (new Vector3(0f, h.y, -h.z), 0.0013f, 0.0013f), (new Vector3(0f, -h.y, -h.z), 0.0013f, 0.0013f), (new Vector3(0f, -h.y, h.z), 0.0013f, 0.0013f));
            f.Sweep(Cord, 4, 1f, Vector3.up, true, (new Vector3(h.x, h.y, 0f), 0.0013f, 0.0013f), (new Vector3(-h.x, h.y, 0f), 0.0013f, 0.0013f), (new Vector3(-h.x, -h.y, 0f), 0.0013f, 0.0013f), (new Vector3(h.x, -h.y, 0f), 0.0013f, 0.0013f));
        }, new Vector3(b.Rnd(-0.04f, 0.04f), b.Rnd(-0.03f, 0.03f), b.Rnd(-0.05f, 0.05f)));
    }

    // A handle of rope at the end of a box, knotted behind the battens.
    private static void RopeHandle(Bench b, float x, int side, float high, float half)
    {
        Vector3 P(float outward, float y, float z) => new Vector3(side * (x + outward), high + y, z);
        b.Draw(f =>
        {
            f.Hose(Cord, 0.0078f, 7, 5, P(0.008f, 0f, -half - 0.03f), P(0.01f, 0f, -half), P(0.026f, -0.004f, -half * 0.86f), P(0.036f, -0.036f, -half * 0.45f), P(0.037f, -0.043f, 0f), P(0.036f, -0.036f, half * 0.45f), P(0.026f, -0.004f, half * 0.86f), P(0.01f, 0f, half), P(0.008f, 0f, half + 0.03f));
            foreach (int end in Sides) f.Ball(Cord, P(0.009f, 0f, end * (half + 0.036f)), 0.0135f, 8, 5, 1.1f);
        });
    }

    // Wooden, painted green, bound in iron, three rounds stencilled on it. Open: clips, packets, a
    // bandolier over the edge. Shut: carried by the rope on its lid.
    private static void AmmoBoxParts(Bench b, bool open)
    {
        const float l = AmmoLong, w = AmmoDeep, h = AmmoHigh, t = 0.02f;
        BoxSides(b, KitOlive, l, w, h, t);

        foreach (int side in Sides)
        {
            foreach (int end in Sides) b.Plank(KitOlive, new Vector3(side * (l * 0.5f + 0.009f), h * 0.5f, end * (w * 0.5f - 0.028f)), Vector3.up, Vector3.right * side, h - 0.006f, 0.05f, 0.018f);
            RopeHandle(b, l * 0.5f, side, h * 0.62f, w * 0.5f - 0.056f);
            foreach (int end in Sides) b.Iron1(Iron, new Vector3(end * l * 0.355f, h * 0.5f, side * w * 0.5f), Vector3.up, Vector3.forward * side, h - 0.004f, 0.032f, 3);
        }

        // The rounds, as the stencil leaves them: with a gap between case and bullet.
        Quaternion onFront = Quaternion.LookRotation(Vector3.up, Vector3.Cross(Vector3.up, Vector3.forward));
        for (int i = -1; i <= 1; i++)
        {
            b.Put(new Vector3(-0.075f + i * 0.033f, h * 0.47f, w * 0.5f), onFront, f =>
            {
                f.Cut(KitStencil, -0.0012f, 0.0008f, 0f, (-0.056f, -0.0115f), (0.012f, -0.0115f), (0.0205f, -0.0078f), (0.0205f, 0.0078f), (0.012f, 0.0115f), (-0.056f, 0.0115f));
                f.Cut(KitStencil, -0.0012f, 0.0008f, 0f, (0.0255f, -0.0072f), (0.034f, -0.0066f), (0.045f, -0.0042f), (0.0535f, 0f), (0.045f, 0.0042f), (0.034f, 0.0066f), (0.0255f, 0.0072f));
            }, new Vector3(0f, i * 0.03f, i * 0.05f));
        }
        b.Put(new Vector3(-0.075f, h * 0.17f, w * 0.5f), Quaternion.identity, f => f.Turned(KitStencil, Vector3.zero, new Vector3(0.094f, 0.0085f, 0.0016f), Quaternion.identity, 0f));

        // The hasp.
        b.Draw(f =>
        {
            f.Turned(Iron, new Vector3(0.115f, h - 0.04f, w * 0.5f + 0.0014f), new Vector3(0.046f, 0.05f, 0.0028f), Quaternion.identity, 0.0008f);
            foreach (int x in Sides) foreach (int y in Sides) f.Rivet(Worn, new Vector3(0.115f + x * 0.0165f, h - 0.04f + y * 0.0185f, w * 0.5f + 0.0028f), Vector3.forward, 0.003f);
            f.Ring(Iron, new Vector3(0.115f, h - 0.036f, w * 0.5f + 0.006f), Vector3.right, 0.0095f, 0.0022f, 10);
        });

        // The lid, from its hinge.
        var lid = new Bench(91);
        for (int i = 0; i < 3; i++) lid.Plank(KitOlive, new Vector3(lid.Rnd(-0.002f, 0.002f), 0.0095f, (i + 0.5f) * w / 3f), Vector3.right, Vector3.up, l + 0.012f + lid.Rnd(-0.004f, 0.004f), w / 3f - 0.0016f, 0.018f);
        foreach (int side in Sides)
        {
            lid.Plank(KitRaw, new Vector3(side * l * 0.29f, -0.0055f, w * 0.5f), Vector3.forward, Vector3.down, w - 0.07f, 0.044f, 0.012f);
            lid.Iron1(Iron, new Vector3(side * l * 0.355f, 0.0185f, w * 0.5f), Vector3.forward, Vector3.up, w + 0.002f, 0.032f, 4);
            lid.Draw(f => f.Tube(Iron, new Vector3(side * l * 0.355f - 0.022f, 0.004f, -0.004f), new Vector3(side * l * 0.355f + 0.022f, 0.004f, -0.004f), 0.0055f, 0.0055f, 8));
        }
        lid.Draw(f =>
        {
            // The rope to carry it by; the tongue of the hasp.
            f.Hose(Cord, 0.0078f, 7, 5, new Vector3(-0.1f, 0.006f, w * 0.5f), new Vector3(-0.1f, 0.022f, w * 0.5f), new Vector3(-0.085f, 0.052f, w * 0.5f), new Vector3(-0.045f, 0.07f, w * 0.5f), new Vector3(0f, 0.074f, w * 0.5f), new Vector3(0.045f, 0.07f, w * 0.5f), new Vector3(0.085f, 0.052f, w * 0.5f), new Vector3(0.1f, 0.022f, w * 0.5f), new Vector3(0.1f, 0.006f, w * 0.5f));
            foreach (int side in Sides) f.Lathe(Iron, new Vector3(side * 0.1f, 0.018f, w * 0.5f), Vector3.up, 12, (0f, 0.0165f), (0.0018f, 0.0165f), (0.0026f, 0.0155f), (0.0028f, 0.0085f));
            f.Turned(Iron, new Vector3(0.115f, 0.0188f, w - 0.03f), new Vector3(0.026f, 0.0024f, 0.066f), Quaternion.identity, 0.0007f);
            f.Turned(Iron, new Vector3(0.115f, -0.0085f, w + 0.0035f), new Vector3(0.026f, 0.054f, 0.0024f), Quaternion.identity, 0.0007f);
            foreach (float z in new[] { 0.05f, 0.025f }) f.Rivet(Worn, new Vector3(0.115f, 0.02f, w - z), Vector3.up, 0.003f);
        });
        b.Join(lid, new Vector3(0f, h, -w * 0.5f), open ? Quaternion.Euler(-104f, 0f, 0f) : Quaternion.identity);
        if (!open) return;

        // What is in it.
        const float level = h - 0.098f;
        b.Draw(f => f.Turned(Dark, new Vector3(0f, level - 0.012f, 0f), new Vector3(l - 2f * t + 0.002f, 0.022f, w - 2f * t + 0.002f), Quaternion.identity, 0f));
        for (int row = 0; row < 3; row++)
        for (int c = 0; c < 4; c++) Clips(b, new Vector3(-0.243f + c * 0.0715f + b.Rnd(-0.0015f, 0.0015f), level + b.Rnd(0f, 0.008f) + row * 0.004f, 0.095f - row * 0.0285f), b.Rnd(-2f, 2f));
        for (int i = 0; i < 3; i++) Packet(b, KitPaper, new Vector3(-0.225f + i * 0.099f, level + 0.034f, -0.078f), new Vector3(0.092f, 0.07f, 0.088f), b.Rnd(-3f, 3f));
        Packet(b, KitPaper, new Vector3(-0.115f, level + 0.09f, -0.083f), new Vector3(0.09f, 0.04f, 0.075f), 14f);
        Packet(b, KitPaper, new Vector3(0.215f, level + 0.036f, -0.055f), new Vector3(0.1f, 0.074f, 0.125f), -3f);
        Packet(b, KitPaper, new Vector3(0.091f, level + 0.03f, -0.076f), new Vector3(0.09f, 0.066f, 0.09f), 3f);
        Packet(b, KitPaper, new Vector3(0.108f, level + 0.024f, 0.028f), new Vector3(0.088f, 0.054f, 0.07f), -8f);
        Packet(b, KitPaper, new Vector3(0.212f, level + 0.034f, 0.077f), new Vector3(0.095f, 0.068f, 0.1f), 4f);

        // A bandolier hung over the edge: a strip of cotton, a pocket on it, points looking out.
        const float bx = 0.085f, front = w * 0.5f;
        b.Draw(f =>
        {
            List<Vector3> way = Facets.Curve(new[] { new Vector3(bx, level + 0.03f, front - 0.085f), new Vector3(bx, level + 0.062f, front - 0.05f), new Vector3(bx, h + 0.0075f, front - 0.02f), new Vector3(bx, h + 0.006f, front + 0.002f), new Vector3(bx, h - 0.03f, front + 0.0065f), new Vector3(bx, h - 0.09f, front + 0.0055f), new Vector3(bx - 0.003f, h - 0.15f, front + 0.007f), new Vector3(bx - 0.006f, h - 0.185f, front + 0.0095f) }, 4);
            f.Sweep(Linen, 8, 0.4f, Vector3.up, false, way.Select(p => (p, 0.036f, 0.0016f)).ToArray());
            for (int i = 0; i < 5; i++) f.Lathe(KitCopper, new Vector3(bx + (i - 2) * 0.0118f, h - 0.058f, front + 0.0165f), new Vector3(0f, 1f, 0.03f), 6, (-0.012f, 0.0039f), (0.004f, 0.0033f), (0.0125f, 0.0016f), (0.016f, 0f));
            f.Sweep(Linen, 14, 0.42f, Vector3.forward, false, (new Vector3(bx, h - 0.136f, front + 0.014f), 0.031f, 0.005f), (new Vector3(bx, h - 0.128f, front + 0.0155f), 0.036f, 0.0095f), (new Vector3(bx, h - 0.092f, front + 0.0165f), 0.0365f, 0.0112f), (new Vector3(bx, h - 0.062f, front + 0.0158f), 0.0355f, 0.0092f), (new Vector3(bx, h - 0.0605f, front + 0.0158f), 0.0325f, 0.0062f));
            f.Lathe(KitTin, new Vector3(bx, h - 0.079f, front + 0.026f), Vector3.forward, 8, (0f, 0.0042f), (0.0018f, 0.004f), (0.003f, 0.0022f), (0.0032f, 0f));
        });
    }

    // A worn red cross, flat.
    private static void RedCross(Bench b, Vector3 middle, Vector3 up, Vector3 outward, float size)
    {
        Quaternion turn = Quaternion.LookRotation(outward, up);
        float arm = size * 0.31f;
        b.Put(middle, turn, f =>
        {
            f.Turned(Red, Vector3.zero, new Vector3(arm, size, 0.0016f), Quaternion.identity, 0f);
            foreach (int side in Sides) f.Turned(Red, new Vector3(side * (size + arm) * 0.25f, 0f, 0f), new Vector3((size - arm) * 0.5f, arm, 0.0016f), Quaternion.identity, 0f);
        }, new Vector3(b.Rnd(-0.04f, 0.04f), b.Rnd(-0.03f, 0.03f), 0f));
    }

    // A strap with its buckle, down the front of something.
    private static void Buckled(Bench b, Vector3 top, float down, float wide)
    {
        b.Draw(f =>
        {
            f.Turned(Leather, top + Vector3.down * down * 0.5f + Vector3.forward * 0.0014f, new Vector3(wide, down, 0.0028f), Quaternion.identity, 0.0008f);
            f.Turned(Leather, top + new Vector3(0f, -down * 0.62f, 0.004f), new Vector3(wide * 0.94f, down * 0.6f, 0.0026f), Quaternion.identity, 0.0008f);
            Vector3 at = top + new Vector3(0f, -down * 0.33f, 0.0066f);
            float hx = wide * 0.5f + 0.0036f, hy = 0.0098f;
            foreach (int side in Sides)
            {
                f.Tube(Brass, at + new Vector3(side * hx, -hy, 0f), at + new Vector3(side * hx, hy, 0f), 0.0017f, 0.0017f, 6);
                f.Tube(Brass, at + new Vector3(-hx, side * hy, 0f), at + new Vector3(hx, side * hy, 0f), 0.0017f, 0.0017f, 6);
            }
            f.Tube(Brass, at + new Vector3(0f, hy, 0.0004f), at + new Vector3(0f, -hy - 0.001f, 0.0014f), 0.0014f, 0.0011f, 5);
            for (int i = 0; i < 3; i++) f.Lathe(Dark, top + new Vector3(0f, -down * (0.56f + i * 0.13f), 0.0052f), Vector3.forward, 6, (0f, 0.0018f), (0.0003f, 0.0018f));
        });
    }

    // Painted cream, tin at its corners, two straps, a red cross that has seen better days. Open:
    // rolls of linen, bottles, packets, scissors in the lid.
    private static void MedBoxParts(Bench b, bool open)
    {
        const float l = MedLong, w = MedDeep, h = MedHigh, t = 0.016f, lidHigh = 0.052f;
        BoxSides(b, KitCream, l, w, h, t);

        // Tin round the corners.
        void Corners(Bench on, float from, float to, float x, float zFrom, float zTo)
        {
            foreach (int side in Sides)
            foreach (float z in new[] { zFrom, zTo })
            {
                float outward = z == zTo ? 1f : -1f, y = (from + to) * 0.5f, high = to - from;
                on.Draw(f =>
                {
                    f.Turned(KitTin, new Vector3(side * (x + 0.0007f), y, z - outward * 0.0165f), new Vector3(0.0018f, high, 0.036f), Quaternion.identity, 0.0005f);
                    f.Turned(KitTin, new Vector3(side * (x - 0.0165f), y, z + outward * 0.0007f), new Vector3(0.036f, high, 0.0018f), Quaternion.identity, 0.0005f);
                    f.Rivet(Worn, new Vector3(side * (x + 0.0016f), y, z - outward * 0.026f), Vector3.right * side, 0.0028f);
                    f.Rivet(Worn, new Vector3(side * (x - 0.026f), y, z + outward * 0.0016f), Vector3.forward * outward, 0.0028f);
                });
            }
        }

        Corners(b, 0.001f, 0.042f, l * 0.5f, -w * 0.5f, w * 0.5f);
        Corners(b, h - 0.034f, h - 0.001f, l * 0.5f, -w * 0.5f, w * 0.5f);
        RedCross(b, new Vector3(0f, h * 0.49f, w * 0.5f + 0.0004f), Vector3.up, Vector3.forward, 0.118f);
        foreach (int side in Sides) RopeHandle(b, l * 0.5f, side, h * 0.66f, 0.055f);

        var lid = new Bench(57);
        for (int i = 0; i < 2; i++) lid.Plank(KitCream, new Vector3(0f, lidHigh - 0.007f, (i + 0.5f) * w * 0.5f), Vector3.right, Vector3.up, l + 0.004f, w * 0.5f - 0.0016f, 0.014f);
        foreach (int side in Sides)
        {
            lid.Plank(KitCream, new Vector3(0f, lidHigh * 0.5f - 0.0065f, w * 0.5f + side * (w - t) * 0.5f), Vector3.right, Vector3.forward * side, l + 0.004f, lidHigh - 0.0145f, t);
            lid.Plank(KitCream, new Vector3(side * (l + 0.004f - t) * 0.5f, lidHigh * 0.5f - 0.0065f, w * 0.5f), Vector3.forward, Vector3.right * side, w - 2f * t, lidHigh - 0.0145f, t);
            lid.Draw(f => f.Tube(Iron, new Vector3(side * l * 0.3f - 0.02f, -0.001f, -0.004f), new Vector3(side * l * 0.3f + 0.02f, -0.001f, -0.004f), 0.005f, 0.005f, 8));
        }
        Corners(lid, 0.002f, lidHigh - 0.0002f, l * 0.5f + 0.002f, 0f, w);
        RedCross(lid, new Vector3(0f, lidHigh + 0.0004f, w * 0.735f), Vector3.back, Vector3.up, 0.088f);
        // Its handle: leather over a core, on two rings.
        lid.Draw(f =>
        {
            const float z = w * 0.46f;
            f.Sweep(Leather, 9, 0.8f, Vector3.forward, false, Facets.Curve(new[] { new Vector3(-0.072f, lidHigh + 0.013f, z), new Vector3(-0.058f, lidHigh + 0.036f, z), new Vector3(-0.028f, lidHigh + 0.0475f, z), new Vector3(0.028f, lidHigh + 0.0475f, z), new Vector3(0.058f, lidHigh + 0.036f, z), new Vector3(0.072f, lidHigh + 0.013f, z) }, 4)
                .Select(p => (p, Mathf.Abs(p.x) < 0.045f ? 0.0062f : 0.004f, Mathf.Abs(p.x) < 0.045f ? 0.0125f : 0.0095f)).ToArray());
            foreach (int side in Sides)
            {
                f.Turned(Brass, new Vector3(side * 0.074f, lidHigh + 0.0012f, z), new Vector3(0.034f, 0.0026f, 0.03f), Quaternion.identity, 0.0007f);
                f.Ring(Brass, new Vector3(side * 0.073f, lidHigh + 0.0085f, z), Vector3.right, 0.0095f, 0.002f, 12);
                foreach (int end in Sides) f.Screw(Worn, new Vector3(side * 0.085f, lidHigh + 0.0028f, z + end * 0.009f), Vector3.up, 0.0027f, end * 40f + side * 20f);
            }
        });

        if (!open) foreach (int side in Sides) Buckled(b, new Vector3(side * l * 0.3f, h + 0.026f, w * 0.5f + 0.0004f), 0.098f, 0.026f);
        else foreach (int side in Sides) Buckled(b, new Vector3(side * l * 0.3f, h - 0.02f, w * 0.5f + 0.0004f), 0.052f, 0.026f);

        if (open)
        {
            // In the lid: a leather band, scissors and forceps through it.
            const float inside = lidHigh - 0.0155f;
            lid.Draw(f =>
            {
                f.Turned(Leather, new Vector3(0f, inside - 0.004f, w * 0.52f), new Vector3(l * 0.72f, 0.0022f, 0.026f), Quaternion.identity, 0.0007f);
                foreach (float x in new[] { -0.2f, -0.07f, 0.07f, 0.2f }) f.Rivet(Brass, new Vector3(x, inside - 0.005f, w * 0.52f), Vector3.down, 0.0034f);
                foreach (int side in Sides)
                {
                    f.Sweep(Worn, 6, 0.6f, Vector3.up, false, (new Vector3(-0.135f - side * 0.012f, inside - 0.0025f, w * 0.31f), 0.0026f, 0.0016f), (new Vector3(-0.135f, inside - 0.0025f, w * 0.52f), 0.0042f, 0.0016f), (new Vector3(-0.135f + side * 0.007f, inside - 0.0025f, w * 0.82f), 0.0006f, 0.0012f));
                    f.Ring(Worn, new Vector3(-0.135f - side * 0.0165f, inside - 0.0025f, w * 0.27f), Vector3.up, 0.0125f, 0.0021f, 14);
                    f.Sweep(Worn, 6, 0.6f, Vector3.up, false, (new Vector3(0.002f + side * 0.001f, inside - 0.0025f, w * 0.27f), 0.0028f, 0.0014f), (new Vector3(0.002f + side * 0.0065f, inside - 0.0025f, w * 0.5f), 0.0028f, 0.0014f), (new Vector3(0.002f + side * 0.0012f, inside - 0.0025f, w * 0.8f), 0.0012f, 0.0012f));
                }
            });
            Packet(lid, Cream, new Vector3(0.135f, inside - 0.0075f, w * 0.52f), new Vector3(0.075f, 0.011f, 0.105f), 0f, false);
        }

        b.Join(lid, new Vector3(0f, h, -w * 0.5f), open ? Quaternion.Euler(-103f, 0f, 0f) : Quaternion.identity);
        if (!open) return;

        const float level = h - 0.085f;
        b.Draw(f => f.Turned(Dark, new Vector3(0f, level - 0.012f, 0f), new Vector3(l - 2f * t + 0.002f, 0.022f, w - 2f * t + 0.002f), Quaternion.identity, 0f));
        foreach (float x in new[] { -0.075f, 0.105f }) b.Plank(KitRaw, new Vector3(x, h - 0.05f, 0f), Vector3.forward, Vector3.right, w - 2f * t, 0.075f, 0.008f, 0.0014f);

        // Rolls of linen on end, their turns to be seen; the odd loose end.
        void Roll(Vector3 foot, float r, float high)
        {
            b.Draw(f =>
            {
                float at = high;
                f.Lathe(Linen, foot, Vector3.up, 16, (0f, r * 0.96f), (0.003f, r), (at - 0.003f, r), (at, r * 0.955f), (at - 0.0022f, r * 0.86f), (at + 0.0008f, r * 0.8f), (at - 0.0016f, r * 0.68f), (at + 0.0012f, r * 0.62f), (at - 0.0012f, r * 0.48f), (at + 0.0008f, r * 0.42f), (at - 0.004f, r * 0.24f), (at - 0.004f, 0f));
            });
            float a = b.Rnd(0f, 360f);
            b.Put(foot + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, high * 0.5f, r + 0.0009f), Quaternion.Euler(0f, a, 0f), f => f.Turned(LinenDark, Vector3.zero, new Vector3(0.0022f, high * 0.98f, 0.0016f), Quaternion.identity, 0.0004f));
        }

        for (int i = 0; i < 6; i++) Roll(new Vector3(-0.232f + i / 2 * 0.0605f, level + b.Rnd(0f, 0.006f), i % 2 == 0 ? 0.088f : 0.027f), 0.0286f, 0.082f + b.Rnd(-0.004f, 0.008f));
        for (int i = 0; i < 3; i++) Packet(b, i == 1 ? Linen : LinenDark, new Vector3(-0.172f + b.Rnd(-0.004f, 0.004f), level + 0.014f + i * 0.0245f, -0.069f), new Vector3(0.155f - i * 0.006f, 0.023f, 0.115f - i * 0.004f), b.Rnd(-3f, 3f), i == 2);

        // Bottles with their corks and labels.
        for (int i = 0; i < 4; i++)
        {
            Vector3 foot = new Vector3(-0.028f + i % 2 * 0.066f, level - 0.004f, 0.082f - i / 2 * 0.066f);
            float r = i == 1 ? 0.021f : 0.0268f, high = i == 1 ? 0.082f : 0.072f, turn = b.Rnd(-30f, 30f);
            Color of = i == 2 ? Glass : KitBottle;
            b.Draw(f =>
            {
                f.Lathe(of, foot, Vector3.up, 14, (0f, r * 0.94f), (0.003f, r), (high * 0.78f, r), (high * 0.9f, r * 0.8f), (high, r * 0.46f), (high + 0.012f, r * 0.42f), (high + 0.013f, r * 0.54f), (high + 0.018f, r * 0.54f), (high + 0.019f, r * 0.4f));
                f.Lathe(KitRaw, foot + Vector3.up * (high + 0.016f), Vector3.up, 9, (0f, r * 0.36f), (0.008f, r * 0.42f), (0.0095f, r * 0.38f));
                f.Lathe(Cream, foot + Vector3.up * high * 0.2f, Vector3.up, 14, (0f, r * 1.002f), (0.0006f, r * 1.018f), (high * 0.42f, r * 1.018f), (high * 0.42f + 0.0006f, r * 1.002f));
            });
            b.Put(foot + Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, high * 0.46f, r * 1.02f), Quaternion.Euler(0f, turn, 0f), f => { for (int k = 0; k < 2; k++) f.Turned(Dark, new Vector3(0f, k * -0.006f, 0f), new Vector3(k == 0 ? 0.017f : 0.012f, 0.0018f, 0.0008f), Quaternion.identity, 0f); });
        }
        Packet(b, Cream, new Vector3(0.015f, level + 0.03f, -0.078f), new Vector3(0.14f, 0.06f, 0.1f), 2f);

        for (int i = 0; i < 3; i++)
        {
            float y = level + 0.032f, z = 0.093f - i * 0.052f;
            Packet(b, Cream, new Vector3(0.188f, y, z), new Vector3(0.13f, 0.08f, 0.046f), b.Rnd(-2f, 2f), false);
            RedCross(b, new Vector3(0.188f, y + 0.0402f, z), Vector3.back, Vector3.up, 0.026f);
        }
        Packet(b, Canvas, new Vector3(0.188f, level + 0.033f, -0.085f), new Vector3(0.135f, 0.07f, 0.08f), -2f);
    }

    // The carpenter's tray, as old as he is: gabled ends, a pole between them, the tools in it.
    private static void ToolboxParts(Bench b)
    {
        const float l = ToolsLong, w = ToolsDeep, side0 = 0.135f, top = 0.292f, t = 0.018f, pole = 0.264f;
        b.Plank(KitOld, new Vector3(0f, t * 0.5f + 0.001f, 0f), Vector3.right, Vector3.up, l - 0.01f, w - 0.01f, t);
        foreach (int s in Sides)
        {
            for (int i = 0; i < 2; i++) b.Plank(KitOld, new Vector3(b.Rnd(-0.002f, 0.002f), (i + 0.5f) * side0 * 0.5f, s * (w - t) * 0.5f), Vector3.right, Vector3.forward * s, l + b.Rnd(-0.003f, 0.003f), side0 * 0.5f - 0.0014f, t);
            b.Put(new Vector3(s * (l * 0.5f - 0.03f), 0.15f, 0f), Quaternion.identity, f => f.Cut(KitOld, -0.011f, 0.011f, 0.0028f, (-w * 0.5f + t, -0.148f), (w * 0.5f - t, -0.148f), (w * 0.5f - t, side0 - 0.152f), (w * 0.5f - 0.034f, side0 - 0.138f), (0.05f, top - 0.166f), (0.036f, top - 0.152f), (-0.036f, top - 0.152f), (-0.05f, top - 0.166f), (-w * 0.5f + 0.034f, side0 - 0.138f), (-w * 0.5f + t, side0 - 0.152f)), new Vector3(0f, 0f, s * 0.12f));
            // Iron round its corners, a plate where the pole goes through.
            foreach (int e in Sides) b.Iron1(Iron, new Vector3(e * (l * 0.5f - 0.03f), side0 * 0.5f, s * w * 0.5f), Vector3.up, Vector3.forward * s, side0 - 0.006f, 0.03f, 3);
            b.Draw(f => f.Lathe(Iron, new Vector3(s * (l * 0.5f - 0.0192f), pole, 0f), Vector3.right * s, 14, (0f, 0.0255f), (0.002f, 0.0255f), (0.0028f, 0.0245f), (0.003f, 0.015f)));
        }

        // The pole, thicker and darker where it is held.
        b.Put(new Vector3(0f, pole, 0f), Quaternion.LookRotation(Vector3.right), f =>
        {
            f.Lathe(Walnut, Vector3.back * (l * 0.5f - 0.006f), Vector3.forward, 14, (0f, 0.0118f), (0.002f, 0.0134f), (l * 0.32f, 0.014f), (l * 0.4f, 0.0172f), (l * 0.5f, 0.0178f), (l * 0.58f, 0.0172f), (l * 0.66f, 0.014f), (l - 0.014f, 0.0134f), (l - 0.012f, 0.0118f));
            foreach (int s in Sides) f.Lathe(Leather, Vector3.forward * s * 0.058f, Vector3.forward, 14, (-0.006f, 0.0168f), (-0.005f, 0.0186f), (0.005f, 0.0186f), (0.006f, 0.0168f));
        });
        b.Draw(f => f.Turned(Dark, new Vector3(0f, 0.052f, 0f), new Vector3(l - 0.08f, 0.012f, w - 2f * t + 0.002f), Quaternion.identity, 0f));

        // The saw: teeth up, its handle at the right end.
        b.Put(new Vector3(-0.015f, 0.128f, -0.072f), Quaternion.Euler(7f, 90f, 0f), f =>
        {
            var teeth = new List<(float z, float y)> { (0.215f, -0.052f), (-0.265f, -0.018f), (-0.27f, 0.026f) };
            for (int i = 0; i < 30; i++) { float z = -0.262f + i * 0.0157f; teeth.Add((z, 0.0335f)); teeth.Add((z + 0.0128f, 0.0405f)); }
            teeth.Add((0.215f, 0.0345f));
            f.Cut(Worn, -0.0009f, 0.0009f, 0f, teeth.ToArray());
            f.Cut(Walnut, -0.0095f, 0.0095f, 0.0032f, (0.17f, -0.03f), (0.17f, 0.03f), (0.19f, 0.052f), (0.214f, 0.056f), (0.222f, 0.04f), (0.21f, 0.028f), (0.206f, 0f), (0.21f, -0.024f), (0.224f, -0.042f), (0.21f, -0.058f), (0.186f, -0.052f));
            f.Cut(Walnut, -0.0095f, 0.0095f, 0.0032f, (0.214f, 0.056f), (0.24f, 0.06f), (0.262f, 0.046f), (0.266f, 0.018f), (0.258f, -0.012f), (0.262f, -0.04f), (0.25f, -0.06f), (0.224f, -0.064f), (0.21f, -0.058f), (0.224f, -0.042f), (0.236f, -0.036f), (0.24f, -0.014f), (0.242f, 0.016f), (0.236f, 0.036f), (0.222f, 0.04f));
            foreach (float y in new[] { -0.016f, 0.012f }) foreach (int s in Sides) f.Screw(Brass, new Vector3(s * 0.0096f, y, 0.186f), Vector3.right * s, 0.0052f, y * 2000f);
        }, new Vector3(0f, 0.02f, 0f));

        // A hammer, head up.
        b.Put(new Vector3(-0.2f, 0.128f, 0.03f), Quaternion.Euler(0f, 24f, 0f) * Quaternion.Euler(0f, 0f, 21f), f =>
        {
            f.Sweep(Walnut, 10, 0.7f, Vector3.forward, false, (new Vector3(0f, -0.085f, 0f), 0.0095f, 0.0135f), (new Vector3(0f, -0.02f, 0f), 0.0085f, 0.0125f), (new Vector3(0f, 0.05f, 0f), 0.0075f, 0.0105f), (new Vector3(0f, 0.105f, 0f), 0.0085f, 0.012f));
            f.Turned(Steel, new Vector3(0f, 0.088f, 0f), new Vector3(0.024f, 0.027f, 0.034f), Quaternion.identity, 0.003f);
            f.Lathe(Steel, new Vector3(0f, 0.088f, 0.015f), Vector3.forward, 12, (0f, 0.0105f), (0.012f, 0.0098f), (0.015f, 0.0132f), (0.029f, 0.0136f), (0.0315f, 0.012f));
            f.Lathe(Worn, new Vector3(0f, 0.088f, 0.046f), Vector3.forward, 12, (0f, 0.0119f), (0.0008f, 0.0112f));
            foreach (int s in Sides) f.Sweep(Steel, 6, 0.6f, Vector3.up, false, (new Vector3(s * 0.0062f, 0.09f, -0.014f), 0.0055f, 0.0095f), (new Vector3(s * 0.0078f, 0.092f, -0.034f), 0.0048f, 0.0068f), (new Vector3(s * 0.0092f, 0.086f, -0.052f), 0.0042f, 0.0042f), (new Vector3(s * 0.0098f, 0.074f, -0.064f), 0.0036f, 0.0018f));
        });

        // Chisels, a spanner, pincers.
        for (int i = 0; i < 3; i++)
        {
            float lean = b.Rnd(-14f, -6f);
            b.Put(new Vector3(0.165f + i * 0.042f, 0.055f, 0.083f - i * 0.006f), Quaternion.Euler(b.Rnd(-6f, 4f), 0f, lean), f =>
            {
                f.Turned(Worn, new Vector3(0f, 0.018f, 0f), new Vector3(0.012f + i * 0.004f, 0.06f, 0.0042f), Quaternion.identity, 0.001f);
                f.Lathe(Brass, new Vector3(0f, 0.044f, 0f), Vector3.up, 10, (0f, 0.0078f), (0.0012f, 0.0092f), (0.011f, 0.0098f), (0.0125f, 0.0088f));
                f.Lathe(i == 1 ? WalnutDark : Walnut, new Vector3(0f, 0.055f, 0f), Vector3.up, 10, (0f, 0.0088f), (0.012f, 0.0112f), (0.04f, 0.0128f), (0.066f, 0.0118f), (0.078f, 0.0128f), (0.084f, 0.0118f), (0.086f, 0.008f));
            });
        }
        b.Put(new Vector3(0.02f, 0.118f, 0.082f), Quaternion.Euler(0f, 90f, 0f) * Quaternion.Euler(-19f, 0f, 0f), f =>
        {
            f.Cut(Steel, -0.0042f, 0.0042f, 0.0014f, (-0.1f, -0.0085f), (0.075f, -0.0095f), (0.09f, -0.022f), (0.112f, -0.0235f), (0.124f, -0.014f), (0.106f, -0.0095f), (0.1f, 0f), (0.106f, 0.0095f), (0.124f, 0.014f), (0.112f, 0.0235f), (0.09f, 0.022f), (0.075f, 0.0095f), (-0.1f, 0.0085f));
        });
        foreach (int s in Sides) b.Put(new Vector3(-0.09f, 0.1f, 0.072f), Quaternion.Euler(0f, 12f, 0f), f => f.Sweep(Iron, 7, 0.75f, Vector3.forward, false, (new Vector3(s * 0.034f, 0.075f, 0f), 0.0058f, 0.0062f), (new Vector3(s * 0.026f, 0.035f, 0f), 0.0052f, 0.0058f), (new Vector3(s * 0.006f, -0.01f, 0f), 0.0062f, 0.0062f), (new Vector3(-s * 0.012f, -0.04f, 0f), 0.0072f, 0.0062f)));

        // Nails in a tin, wire on a nail outside.
        Vector3 tin = new Vector3(-0.255f, 0.058f, 0.07f);
        b.Draw(f =>
        {
            f.Lathe(KitTin, tin, Vector3.up, 16, (0f, 0.036f), (0.0015f, 0.0375f), (0.052f, 0.0375f), (0.054f, 0.0392f), (0.0565f, 0.0392f), (0.0575f, 0.0375f), (0.0565f, 0.036f), (0.046f, 0.0358f));
            f.Lathe(Dark, tin + Vector3.up * 0.045f, Vector3.up, 14, (0f, 0.0362f), (0.0004f, 0.0362f));
        });
        for (int i = 0; i < 9; i++)
        {
            Vector3 lean = new Vector3(b.Rnd(-0.5f, 0.5f), 1f, b.Rnd(-0.5f, 0.5f)).normalized, at = tin + new Vector3(b.Rnd(-0.018f, 0.018f), 0.046f, b.Rnd(-0.018f, 0.018f));
            b.Draw(f => f.OnlyNear(() => { f.Lathe(Worn, at, lean, 4, (0f, 0.0016f), (0.024f, 0.0016f)); f.Lathe(Worn, at + lean * 0.024f, lean, 7, (0f, 0.0036f), (0.0014f, 0.0034f)); }));
        }
        b.Draw(f =>
        {
            for (int i = 0; i < 4; i++) f.Ring(Iron, new Vector3(0.13f + i * 0.0016f, 0.066f - i * 0.0012f, w * 0.5f + 0.0048f + i * 0.0026f), new Vector3(0.05f * i - 0.08f, 0.06f, 1f), 0.0475f - i * 0.0012f, 0.0021f, 22, 5);
            foreach (float a in new[] { 25f, 150f }) f.Ring(Iron, new Vector3(0.132f, 0.065f, w * 0.5f + 0.0088f) + Quaternion.Euler(0f, 0f, a) * Vector3.right * 0.0465f, Quaternion.Euler(0f, 0f, a) * Vector3.up, 0.0072f, 0.0016f, 9, 4);
            f.Lathe(Worn, new Vector3(0.13f, 0.1105f, w * 0.5f), new Vector3(0f, 0.25f, 1f), 7, (0f, 0.0021f), (0.0185f, 0.0021f), (0.019f, 0.0046f), (0.021f, 0.0042f));
        });
    }

    // ---- What he holds ----

    // Everyone's: a roll of linen in its khaki wrapper, the end come loose, a pin through it.
    private static void BandageParts(Bench b)
    {
        const float r = 0.0265f, half = 0.036f;
        b.Draw(f =>
        {
            foreach (int end in Sides)
                f.Lathe(Linen, Vector3.zero, Vector3.up * end, 20, (-0.0002f, r), (half - 0.0022f, r), (half, r * 0.955f), (half - 0.0024f, r * 0.87f), (half + 0.0007f, r * 0.81f), (half - 0.002f, r * 0.7f), (half + 0.0009f, r * 0.64f), (half - 0.0018f, r * 0.53f), (half + 0.0006f, r * 0.47f), (half - 0.002f, r * 0.36f), (half - 0.0002f, r * 0.3f), (half - 0.005f, r * 0.16f), (half - 0.005f, 0f));

            // The layers at its side, a little askew.
            for (int i = 0; i < 3; i++) f.Lathe(i == 1 ? LinenDark : Linen, Vector3.up * (-half * 0.8f + i * half * 0.72f), new Vector3(0.05f, 1f, 0.03f * (i - 1)), 20, (0f, r * 0.995f), (0.0008f, r * 1.028f), (0.0072f, r * 1.028f), (0.008f, r * 0.995f));

            // The end that hangs off.
            List<Vector3> way = Facets.Curve(new[] { new Vector3(r * 0.2f, 0f, r * 0.99f), new Vector3(r * 0.75f, 0f, r * 0.74f), new Vector3(r * 1.18f, 0f, r * 0.2f), new Vector3(r * 1.32f, 0f, -r * 0.55f), new Vector3(r * 1.12f, 0f, -r * 1.3f), new Vector3(r * 1.3f, 0f, -r * 2f), new Vector3(r * 1.75f, 0f, -r * 2.45f) }, 4);
            f.Sweep(Linen, 8, 0.35f, Vector3.up, false, way.Select((p, i) => (p + Vector3.up * Mathf.Sin(i * 0.55f) * 0.0012f, 0.0009f, half * 0.965f)).ToArray());
        });

        // The wrapper round its middle, with what is printed on it; the safety pin.
        b.Draw(f =>
        {
            f.Lathe(Canvas, Vector3.down * 0.0145f, Vector3.up, 20, (0f, r * 1.02f), (0.0006f, r * 1.058f), (0.0284f, r * 1.058f), (0.029f, r * 1.02f));
            for (int i = 0; i < 3; i++) f.Turned(Dark, Quaternion.Euler(0f, -34f, 0f) * new Vector3(0f, 0.0072f - i * 0.0062f, r * 1.056f), new Vector3(i == 0 ? 0.02f : i == 1 ? 0.014f : 0.0175f, i == 0 ? 0.003f : 0.0016f, 0.0009f), Quaternion.Euler(0f, -34f, 0f), 0f);
        });
        b.Put(Quaternion.Euler(0f, 32f, 0f) * new Vector3(0f, 0f, r * 1.075f), Quaternion.Euler(0f, 32f, 0f) * Quaternion.Euler(0f, 0f, 24f), f =>
        {
            foreach (int side in Sides) f.Hose(Worn, 0.0009f, 5, 3, new Vector3(side * 0.0032f, -0.0115f, 0f), new Vector3(side * 0.0036f, 0f, 0.0006f), new Vector3(side * 0.003f, 0.0105f, 0f));
            f.Ring(Worn, new Vector3(0f, -0.0135f, 0f), Vector3.forward, 0.0028f, 0.0009f, 9, 4);
            f.Turned(Brass, new Vector3(0f, 0.0115f, 0f), new Vector3(0.0092f, 0.0046f, 0.003f), Quaternion.identity, 0.0008f);
        });
    }

    // The medic's: a paper packet torn open, lint and a roll coming out, a small red cross.
    private static void DressingParts(Bench b)
    {
        b.Draw(f =>
        {
            f.Turned(Cream, new Vector3(0f, 0.0125f, -0.006f), new Vector3(0.094f, 0.025f, 0.138f), Quaternion.identity, 0.004f);
            // Folded over at the back, sealed.
            f.Turned(Cream, new Vector3(0f, 0.0132f, -0.066f), new Vector3(0.0955f, 0.0262f, 0.024f), Quaternion.identity, 0.0024f);
            foreach (int side in Sides) f.Turned(LinenDark, new Vector3(side * 0.031f, 0.0125f, -0.006f), new Vector3(0.0075f, 0.0266f, 0.1396f), Quaternion.identity, 0.0008f);
            // Lint and the end of the bandage, layer on layer.
            f.Turned(Linen, new Vector3(-0.004f, 0.0075f, 0.07f), new Vector3(0.082f, 0.009f, 0.042f), Quaternion.Euler(2f, 3f, 0f), 0.0024f);
            f.Turned(LinenDark, new Vector3(0.003f, 0.0128f, 0.0665f), new Vector3(0.078f, 0.0032f, 0.036f), Quaternion.Euler(1f, -4f, 0f), 0.0008f);
            f.Turned(Linen, new Vector3(0.001f, 0.0168f, 0.0645f), new Vector3(0.083f, 0.0062f, 0.036f), Quaternion.Euler(-3f, 1f, 0f), 0.0018f);
            // The paper torn: tongues turned up.
            for (int i = 0; i < 6; i++) f.Turned(Cream, new Vector3(-0.0385f + i * 0.0154f, 0.0262f + i % 3 * 0.0011f, 0.064f), new Vector3(0.0148f, 0.0009f, 0.0125f + i * 5 % 4 * 0.0016f), Quaternion.Euler(-22f - i * 7 % 5 * 6f, i % 2 * 8f - 4f, 0f), 0.0002f);
        });
        RedCross(b, new Vector3(0f, 0.0254f, -0.004f), Vector3.back, Vector3.up, 0.043f);
        b.Draw(f => { foreach (int side in Sides) f.Turned(Dark, new Vector3(0f, 0.0252f, side * 0.029f - 0.004f), new Vector3(0.034f, 0.0008f, 0.0024f), Quaternion.identity, 0f); });
    }

    // The felling axe: hickory with a bend in it, black from the forge, the edge ground bright.
    private static void AxeParts(Bench b)
    {
        b.Draw(f =>
        {
            f.kit = true;
            f.Carved(Walnut, 14, 0.78f, (-0.36f, -0.0135f, 0.0132f, 0.0235f), (-0.345f, -0.011f, 0.0142f, 0.0245f), (-0.31f, -0.0035f, 0.0128f, 0.0185f), (-0.24f, 0.0045f, 0.012f, 0.0165f), (-0.1f, 0.0045f, 0.0118f, 0.0168f), (0.05f, -0.0015f, 0.0118f, 0.0178f), (0.18f, -0.002f, 0.0112f, 0.0185f), (0.3f, 0f, 0.0104f, 0.0192f), (0.352f, 0f, 0.0098f, 0.0186f));
            // The wedge driven into its end.
            f.Turned(Worn, new Vector3(0f, 0f, 0.3555f), new Vector3(0.0034f, 0.027f, 0.005f), Quaternion.Euler(0f, 0f, 8f), 0.0006f);
        });
        b.Draw(f =>
        {
            const float z = 0.312f;
            f.Sweep(Iron, 18, 0.4f, Vector3.forward, false, (new Vector3(0f, -0.0565f, z), 0.0125f, 0.0265f), (new Vector3(0f, -0.054f, z), 0.0152f, 0.0295f), (new Vector3(0f, -0.032f, z), 0.0158f, 0.0288f), (new Vector3(0f, -0.022f, z), 0.0192f, 0.0312f), (new Vector3(0f, 0.018f, z), 0.0188f, 0.031f), (new Vector3(0f, 0.034f, z + 0.0005f), 0.0132f, 0.0302f), (new Vector3(0f, 0.062f, z + 0.0015f), 0.0092f, 0.0345f), (new Vector3(0f, 0.088f, z + 0.0022f), 0.0058f, 0.0425f), (new Vector3(0f, 0.1f, z + 0.0024f), 0.0046f, 0.0468f));
            f.Sweep(Worn, 18, 0.4f, Vector3.forward, false, (new Vector3(0f, 0.0996f, z + 0.0024f), 0.0047f, 0.0468f), (new Vector3(0f, 0.112f, z + 0.0026f), 0.0026f, 0.0522f), (new Vector3(0f, 0.1235f, z + 0.0026f), 0.0005f, 0.0545f));
            // The smith's mark.
            foreach (int side in Sides) f.Lathe(Dark, new Vector3(side * 0.0098f, 0.058f, z), Vector3.right * side, 10, (-0.001f, 0.0068f), (0.0004f, 0.0068f));
        });
        // Leather wound round where he holds it, tied off with a cord.
        b.Draw(f =>
        {
            for (int i = 0; i < 9; i++) f.Sweep(Leather, 12, 0.8f, Vector3.up, false, (new Vector3(0f, 0.0042f - i * 0.0002f, -0.268f + i * 0.0128f), 0.0122f, 0.0168f), (new Vector3(0f, 0.0042f, -0.2665f + i * 0.0128f), 0.0141f, 0.0188f), (new Vector3(0f, 0.0044f, -0.257f + i * 0.0128f), 0.0141f, 0.0188f), (new Vector3(0f, 0.0044f, -0.2555f + i * 0.0128f), 0.0122f, 0.0168f));
            foreach (float z in new[] { -0.2715f, -0.151f }) for (int i = 0; i < 2; i++) f.Sweep(Cord, 5, 1f, Vector3.forward, true, Enumerable.Range(0, 12).Select(k => (new Vector3(Mathf.Cos(k * Mathf.PI / 6f) * 0.0138f, 0.0042f + Mathf.Sin(k * Mathf.PI / 6f) * 0.0184f, z + i * 0.0032f), 0.0016f, 0.0016f)).ToArray());
        });
    }

    // Glasses look +z, his eyes at -z. British: the plain pair of brass tubes, black leather on
    // them, a wheel between.
    private static void AlliedGlassesParts(Bench b)
    {
        foreach (int side in Sides)
        {
            Vector3 at = new Vector3(side * 0.0315f, 0f, 0f);
            b.Draw(f =>
            {
                // Eyecup, draw tube, body, the wide glass in front.
                f.Lathe(Ebony, at + Vector3.back * 0.062f, Vector3.forward, 18, (0.0028f, 0.0105f), (0.0004f, 0.0135f), (0f, 0.0192f), (0.0022f, 0.0206f), (0.0055f, 0.0204f), (0.0095f, 0.0168f), (0.012f, 0.0142f));
                f.Lathe(KitLens, at + Vector3.back * 0.0585f, Vector3.back, 14, (0f, 0.0112f), (0.0012f, 0.0075f), (0.0016f, 0f));
                f.Lathe(Brass, at + Vector3.back * 0.051f, Vector3.forward, 18, (0f, 0.0138f), (0.019f, 0.0138f));
                f.Lathe(Steel, at + Vector3.back * 0.034f, Vector3.forward, 18, (0f, 0.0142f), (0.0006f, 0.0176f), (0.0032f, 0.018f), (0.0065f, 0.018f), (0.0075f, 0.0172f));
                f.Lathe(KitHide, at + Vector3.back * 0.0268f, Vector3.forward, 18, (0f, 0.0172f), (0.0008f, 0.0182f), (0.05f, 0.0246f), (0.0508f, 0.0238f));
                f.Lathe(Steel, at + Vector3.forward * 0.0238f, Vector3.forward, 18, (0f, 0.0236f), (0.0006f, 0.0258f), (0.0042f, 0.0262f), (0.005f, 0.0252f), (0.0225f, 0.0258f), (0.0232f, 0.0274f), (0.0278f, 0.0274f), (0.0288f, 0.0264f), (0.0288f, 0.0232f), (0.0252f, 0.0228f));
                f.Lathe(KitLens, at + Vector3.forward * 0.0465f, Vector3.forward, 18, (0f, 0.0236f), (0.0022f, 0.0168f), (0.0032f, 0.0085f), (0.0034f, 0f));
                f.Ring(Brass, at + new Vector3(side * 0.0208f, 0.004f, -0.0302f), Vector3.forward, 0.0044f, 0.0011f, 10, 5);
            });
        }

        // Two bridges, the rod, the wheel; seams of the leather.
        b.Draw(f =>
        {
            foreach (float z in new[] { -0.0305f, 0.0262f })
            {
                float wide = z < 0f ? 0.034f : 0.021f;
                f.Turned(Steel, new Vector3(0f, 0f, z), new Vector3(wide, 0.0145f, 0.0062f), Quaternion.identity, 0.0013f);
                f.Lathe(Steel, new Vector3(0f, 0f, z - 0.0045f), Vector3.forward, 12, (0f, 0.0074f), (0.0008f, 0.0084f), (0.0082f, 0.0084f), (0.009f, 0.0074f));
            }
            f.Tube(Brass, new Vector3(0f, 0f, -0.05f), new Vector3(0f, 0f, 0.0375f), 0.0036f, 0.0036f, 10);
            f.Turned(Steel, new Vector3(0f, 0f, -0.0488f), new Vector3(0.047f, 0.0085f, 0.0048f), Quaternion.identity, 0.0011f);
            f.Lathe(Brass, new Vector3(0f, 0f, -0.0095f), Vector3.forward, 20, (0f, 0.0092f), (0.0012f, 0.0112f), (0.0098f, 0.0112f), (0.011f, 0.0092f));
            f.OnlyNear(() => { for (int i = 0; i < 20; i++) f.Turned(Dark, Quaternion.Euler(0f, 0f, i * 18f) * new Vector3(0f, 0.0112f, 0f) + Vector3.back * 0.004f, new Vector3(0.0009f, 0.0009f, 0.0082f), Quaternion.Euler(0f, 0f, i * 18f), 0f); });
            foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0315f, -0.0214f, -0.0018f), new Vector3(0.0009f, 0.0012f, 0.049f), Quaternion.Euler(7.3f, 0f, 0f), 0f);
        });
    }

    // German: the Fernglas 08, prisms in boxes, field grey over brass, two hinges.
    private static void CentralGlassesParts(Bench b)
    {
        foreach (int side in Sides)
        {
            Vector3 eye = new Vector3(side * 0.0325f, 0.0035f, 0f), front = new Vector3(side * 0.0515f, -0.0045f, 0f);
            b.Draw(f =>
            {
                f.Lathe(Ebony, eye + Vector3.back * 0.066f, Vector3.forward, 18, (0.0028f, 0.0095f), (0.0004f, 0.0118f), (0f, 0.0162f), (0.0022f, 0.0176f), (0.0065f, 0.0174f), (0.012f, 0.0146f), (0.014f, 0.0128f));
                f.Lathe(KitLens, eye + Vector3.back * 0.0622f, Vector3.back, 14, (0f, 0.0102f), (0.0012f, 0.0068f), (0.0016f, 0f));
                // The ring each eye is set by, knurled.
                f.Lathe(Steel, eye + Vector3.back * 0.0525f, Vector3.forward, 18, (0f, 0.013f), (0.0008f, 0.0152f), (0.0072f, 0.0152f), (0.008f, 0.0138f), (0.0165f, 0.0134f));
                f.OnlyNear(() => { for (int i = 0; i < 18; i++) f.Turned(Dark, eye + Quaternion.Euler(0f, 0f, i * 20f) * new Vector3(0f, 0.0152f, 0f) + Vector3.back * 0.0482f, new Vector3(0.0009f, 0.0009f, 0.0056f), Quaternion.Euler(0f, 0f, i * 20f), 0f); });
                // The tube in front.
                f.Lathe(KitField, front + Vector3.forward * 0.0085f, Vector3.forward, 18, (0f, 0.0166f), (0.022f, 0.0182f), (0.0225f, 0.0198f), (0.037f, 0.0202f), (0.0375f, 0.0214f), (0.0415f, 0.0214f), (0.0425f, 0.0202f), (0.0425f, 0.0176f), (0.039f, 0.0172f));
                f.Lathe(KitLens, front + Vector3.forward * 0.0465f, Vector3.forward, 18, (0f, 0.018f), (0.0018f, 0.0128f), (0.0026f, 0.0064f), (0.0028f, 0f));
            });

            // The box for the prisms: an outline seen from behind, so deep along the way he looks.
            Vector3 middle = new Vector3(side * 0.0425f, 0f, -0.0135f);
            Quaternion lie = Quaternion.LookRotation(Vector3.right * side, Vector3.up); // z of the outline = out from the middle, x along the glass
            float away = side > 0 ? -1f : 1f;
            (float z, float y)[] outline = { (-0.0265f, 0.0085f), (-0.022f, 0.0175f), (-0.0095f, 0.0208f), (0.009f, 0.0185f), (0.0232f, 0.0105f), (0.0288f, -0.002f), (0.0262f, -0.0142f), (0.0165f, -0.0218f), (0.0005f, -0.0225f), (-0.0145f, -0.0165f), (-0.0245f, -0.0055f) };
            b.Put(middle, lie, f =>
            {
                f.Cut(KitField, -0.0235f, 0.0235f, 0.0026f, outline);
                f.Cut(KitHide, -0.0172f, 0.0172f, 0.0006f, outline.Select(p => (p.z * 1.028f, p.y * 1.034f)).ToArray());
                foreach (float x in new[] { -0.0236f, 0.0236f }) foreach ((float z, float y) in new[] { (-0.0165f, 0.0098f), (0.0212f, -0.0085f), (0.004f, -0.0172f) }) f.Screw(Worn, new Vector3(x, y, z), Vector3.right * Mathf.Sign(x), 0.0021f, z * 4000f);
            });
            b.Draw(f =>
            {
                // Its lug, and the arms to the hinge.
                f.Ring(Brass, new Vector3(side * 0.0655f, 0.012f, -0.0325f), Vector3.forward, 0.0046f, 0.0012f, 10, 5);
                foreach (float z in new[] { -0.0325f, 0.0068f }) f.Sweep(KitField, 8, 0.55f, Vector3.forward, false, (new Vector3(side * 0.0235f, 0.0055f, z), 0.0078f, 0.0034f), (new Vector3(side * 0.012f, 0.0075f, z), 0.0062f, 0.0034f), (new Vector3(side * 0.003f, 0.0085f, z), 0.0068f, 0.0034f));
            });
        }

        b.Draw(f =>
        {
            f.Lathe(KitField, new Vector3(0f, 0.0085f, -0.0385f), Vector3.forward, 14, (0f, 0.0068f), (0.0008f, 0.0084f), (0.0108f, 0.0084f), (0.0116f, 0.0056f), (0.0345f, 0.0056f), (0.0353f, 0.0084f), (0.0498f, 0.0084f), (0.0506f, 0.0068f));
            f.Lathe(Brass, new Vector3(0f, 0.0085f, -0.0398f), Vector3.back, 12, (0f, 0.0062f), (0.0022f, 0.0058f), (0.003f, 0.0042f));
            f.Turned(Dark, new Vector3(0f, 0.0085f, -0.0427f), new Vector3(0.0074f, 0.0011f, 0.0008f), Quaternion.Euler(0f, 0f, 30f), 0f);
            // The maker's letters at the left, worn to dashes.
            for (int i = 0; i < 2; i++) f.Turned(Brass, new Vector3(-0.0405f, 0.0115f - i * 0.0042f, -0.0372f), new Vector3(i == 0 ? 0.0145f : 0.0095f, 0.0014f, 0.0006f), Quaternion.identity, 0f);
        });
    }

    // ---- Made and saved ----

    private static readonly string[] Equipments = { "AmmoBox", "AmmoBox_Shut", "MedBox", "MedBox_Shut", "Toolbox", "Bandage", "Dressing", "Axe", "Glasses_Eng", "Glasses_Ger", "FlarePistol", "Whistle", "Morphine", "GrenadeSatchel", "FlareCandle", "BundleGrenade", "GasGrenade", "RaiderClub", "RepairTool", "Mortar_Base", "Mortar_Tube", "Mortar_Bomb", "Heliograph" };

    private static Facets EquipmentShape(string name)
    {
        var b = new Bench(name.StartsWith("AmmoBox") ? 11 : name.StartsWith("MedBox") ? 23 : 37);

        switch (name)
        {
            case "AmmoBox": case "AmmoBox_Shut": AmmoBoxParts(b, name == "AmmoBox"); break;
            case "MedBox": case "MedBox_Shut": MedBoxParts(b, name == "MedBox"); break;
            case "Toolbox": ToolboxParts(b); break;
            case "Bandage": BandageParts(b); break;
            case "Dressing": DressingParts(b); break;
            case "Axe": AxeParts(b); break;
            case "Glasses_Eng": AlliedGlassesParts(b); break;
            case "Glasses_Ger": CentralGlassesParts(b); break;
            case "GrenadeSatchel": SatchelParts(b); break;
            case "FlareCandle": FlareCandleParts(b); break;
            case "BundleGrenade": BundleParts(b); break;
            case "GasGrenade": GasGrenadeParts(b); break;
            case "RaiderClub": RaiderClubParts(b); break;
            case "RepairTool": RepairToolParts(b); break;
            case "Mortar_Base": MortarBaseParts(b); break;
            case "Mortar_Tube": MortarTubeParts(b); break;
            case "Mortar_Bomb": MortarBombParts(b); break;
            case "Heliograph": HeliographParts(b); break;
            default:
                // The three that were made already, with the paint they lacked.
                var f = new Facets { kit = true };
                if (name == "Whistle") WhistleParts(f); else if (name == "Morphine") MorphineParts(f); else FlarePistolParts(f, 0);
                return f.Onto(new Vector3(0.05f, 0.03f, 0f));
        }

        return b.all;
    }

    private static GameObject Equipment(string name, bool anew = false)
    {
        string path = EquipmentFolder + "/" + name + ".prefab";
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (made != null && !anew) return made;
        made = SaveForAfar(name, path, EquipmentShape(name), Matrix4x4.identity);
        return name.StartsWith("Glasses") ? WithEyes(name, path) : made;
    }

    // The cartoon eyes on their front lenses (LensEyes), switched off as they are saved.
    private static GameObject WithEyes(string name, string path)
    {
        bool allied = name == "Glasses_Eng";
        float white = allied ? 0.0226f : 0.0172f, bulge = allied ? 0.0036f : 0.003f;
        Color egg = new Color(0.88f, 0.86f, 0.8f), black = new Color(0.03f, 0.028f, 0.027f);
        string Part(string part) => EquipmentFolder + "/" + name + part + ".prefab";
        var ball = new Facets { smooth = true };
        ball.Lathe(egg, Vector3.zero, Vector3.forward, 22, (0f, white), (bulge * 0.5f, white * 0.76f), (bulge * 0.85f, white * 0.42f), (bulge, 0f));
        var dot = new Facets { smooth = true };
        dot.Lathe(black, Vector3.zero, Vector3.forward, 18, (0f, white * 0.5f), (0.0003f, white * 0.47f), (0.0006f, 0f));
        // The glint that makes an eye of it.
        dot.Lathe(egg, new Vector3(white * 0.17f, white * 0.19f, 0.0004f), Vector3.forward, 10, (0f, white * 0.13f), (0.0004f, white * 0.1f), (0.0005f, 0f));
        GameObject whole = ball.Save(name + "_White", Part("_White")), pupil = dot.Save(name + "_Pupil", Part("_Pupil"));
        GameObject open = PrefabUtility.LoadPrefabContents(path);
        LensEyes eyes = open.AddComponent<LensEyes>();
        eyes.whites = new Transform[2];
        eyes.pupils = new Transform[2];
        eyes.room = white * 0.42f;
        eyes.glasses = open.GetComponent<Renderer>();
        eyes.enabled = false;
        var looks = new List<Renderer>();

        for (int i = 0; i < 2; i++)
        {
            Vector3 at = allied ? new Vector3(Sides[i] * 0.0315f, 0f, 0.0502f) : new Vector3(Sides[i] * 0.0515f, -0.0045f, 0.0484f);

            foreach (bool inner in new[] { false, true })
            {
                var part = new GameObject((inner ? "Pupil " : "White ") + i, typeof(MeshFilter), typeof(MeshRenderer));
                part.transform.SetParent(open.transform, false);
                part.transform.localPosition = at;
                GameObject of = inner ? pupil : whole;
                part.GetComponent<MeshFilter>().sharedMesh = of.GetComponent<MeshFilter>().sharedMesh;
                part.GetComponent<MeshRenderer>().sharedMaterials = of.GetComponent<MeshRenderer>().sharedMaterials;
                part.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                looks.Add(part.GetComponent<MeshRenderer>());
                (inner ? eyes.pupils : eyes.whites)[i] = part.transform;
                part.SetActive(false);
            }
        }

        eyes.bulge = bulge;
        LODGroup levels = open.GetComponent<LODGroup>();
        LOD[] far = levels.GetLODs();
        far[0].renderers = far[0].renderers.Concat(looks).ToArray();
        levels.SetLODs(far);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(open, path);
        PrefabUtility.UnloadPrefabContents(open);
        return saved;
    }

    private static readonly (string id, int slot)[] EquipmentHeld =
    {
        ("AmmoCrate", 4), ("MedicalKit", 4), ("Toolbox", 4), ("Bandages", 5), (MedicDressing, 5), ("Axe", 5), ("Binoculars.Allied", 5), ("Binoculars.Central", 5), ("FlareGun", 4), ("Whistle", 4), ("Morphine", 6), (WeaponVisuals.Satchel, 5), (BundleItem, 4), (GasItem, 2)
    };

    public static void EquipmentFromCommandLine() => EquipmentAnew(Equipments, EquipmentHeld, new StringBuilder("[Equipment]\n"));

    private static void EquipmentAnew(string[] names, (string id, int slot)[] carried, StringBuilder log)
    {
        Facets.PaintKit();
        foreach (string name in names) Equipment(name, true);
        SetUpEquipmentModels(log);
        string[] ids = carried.Select(e => e.id).ToArray();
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
        string only = names.Length < Equipments.Length ? "-one" : "";
        var held = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;

        foreach (bool raised in new[] { false, true })
        foreach ((string id, int slot) in carried)
        {
            WeaponVisuals.WorldItem item = visuals.GetItem(id);
            if (raised && !item.toEyes) continue;
            held.Add((() =>
            {
                Carry(visuals, soldier, new Loadout { primary = visuals.GetWorld(WeaponId.SemiAutoRifle, Team.AlliedPowers) });
                for (int s = 2; s <= SoldierPoseRules.MaxSlot; s++) soldier.driver.SetItem(s, s == slot ? item : null);
                soldier.Pose(Vector2.zero, raised || id == "FlareGun", 0f, 0f, null, 0f, item.stance, slot);
                foreach (LensEyes eyes in soldier.root.GetComponentsInChildren<LensEyes>()) if (raised) eyes.Show(new Vector2(0.75f, 0.1f), 1f, 1f);
            }, () => raised ? (new Vector3(0.5f, 1.68f, 1.1f), new Vector3(0f, 1.58f, 0.15f)) : (new Vector3(1.3f, 1.35f, 1.55f), soldier.Bone(HumanBodyBones.RightHand).position * 0.6f + new Vector3(0f, 0.45f, 0.1f))));
        }

        Sheet("Builds/soldier-shots", "equipment-held" + only, 7, held.ToArray());
        Sheet("Builds/soldier-shots", "equipment-held" + only, 7, held.ToArray());
        Object.DestroyImmediate(soldier.root);
        OwnView(visuals, carried.Select(e => (e.id, e.slot, HeldAction.None, 0f)).ToArray(), "equipment-fp" + only, log);
        EquipmentPictures(names, "equipment" + only, log);
        Debug.Log(log.ToString());
        Finished();
    }

    // equipment.png: every one by itself, as near as it fills its field.
    private static void EquipmentPictures(string[] names, string sheet, StringBuilder log)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(44f, 205f, 0f);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach (string name in names)
        {
            Vector3 at = new Vector3(shots.Count * 12f, 0f, 0f);
            var shown = (GameObject)PrefabUtility.InstantiatePrefab(Equipment(name));
            shown.transform.position = at;
            LODGroup levels = shown.GetComponent<LODGroup>();
            levels.ForceLOD(0);
            int Count(int level) => levels.GetLODs().Length <= level ? 0 : levels.GetLODs()[level].renderers.Sum(r => { Mesh m = r.GetComponent<MeshFilter>().sharedMesh; return Enumerable.Range(0, m.subMeshCount).Sum(k => (int)m.GetIndexCount(k)) / 3; });
            Bounds size = BoundsOf(shown);
            log.AppendFormat("  {0}: {1} triangles, from afar {2}; {3} m\n", name, Count(0), Count(1), size.size.ToString("F3"));
            Vector3 from = name == "Axe" || name == "FlarePistol" || name == "Whistle" || name == "Morphine" ? new Vector3(-1f, 0.45f, 0.35f) : name.StartsWith("Glasses") ? new Vector3(-0.55f, 0.6f, -0.9f) : name == "Bandage" ? new Vector3(-0.35f, 0.65f, 0.9f) : name == "Dressing" ? new Vector3(-0.4f, 1.1f, 0.75f) : new Vector3(-0.5f, 0.72f, 1f);
            Vector3 middle = size.center;
            float far = size.extents.magnitude * (name == "Axe" ? 3.3f : 3f);
            shots.Add((() => { }, () => (middle + from.normalized * far, middle)));
            if (name.StartsWith("Glasses")) shots.Add((() => { }, () => (middle + new Vector3(0.5f, 0.45f, 0.95f).normalized * far, middle)));
        }

        Sheet("Builds/soldier-shots", sheet, 5, shots.ToArray());
        Sheet("Builds/soldier-shots", sheet, 5, shots.ToArray());
    }
}
