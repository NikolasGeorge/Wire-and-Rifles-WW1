using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The elite Scout's camouflage (the user's wish: the net and the bits of sacking of the other
// Scouts' helmets on his clothes, hood and face): a net over his shoulders, down both sleeves and
// over the hood, strips of green and brown drawn through it, more of them at his thighs and hanging
// over his mask. The same strings and colours as on the helmets (HelmetNet.cs).
public static partial class SoldierAnimationSetup
{
    // What lies on him: u from -1 to 1 round it, v from 0 to 1 down it.
    private sealed class Laid
    {
        public System.Func<float, float, Vector3> at;
        public Vector3 middle;                              // of what is under it
        public Vector3 hangs = Vector3.down;                // past its lower edge
        public float wide, tall;                            // metres
        public bool round = true;                           // u -1 and 1 are the same place
        public System.Func<float, float, bool> open;        // nothing there

        // From a place so many metres on.
        public Vector3 On(float u, float v, float off = 0f)
        {
            float down = Mathf.Max(0f, v - 1f) * tall, high = Mathf.Clamp01(v);
            Vector3 here = at(round ? Mathf.Repeat(u + 1f, 2f) - 1f : Mathf.Clamp(u, -1f, 1f), high) + hangs * down;
            return off == 0f ? here : here + Outward(u, high) * off;
        }

        public Vector3 Outward(float u, float v)
        {
            float du = 0.016f / wide, dv = 0.008f / tall;
            Vector3 way = Vector3.Cross((On(u + du, v) - On(u - du, v)) * 1000f, (On(u, Mathf.Min(1f, v + dv)) - On(u, Mathf.Max(0f, v - dv))) * 1000f).normalized, from = (On(u, v) - middle).normalized;
            return ((Vector3.Dot(way, from) < 0f ? -way : way) + from * 0.35f).normalized;
        }

        public bool Free(float u, float v) => open == null || !open(round ? Mathf.Repeat(u + 1f, 2f) - 1f : u, v);
    }

    private static float Chance(int seed, int n) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + n * 78.233f) * 43758.547f, 1f);

    private static void NetOver(Facets f, Laid on, Color[] colours, float cell, bool upperEdge = true)
    {
        // Strings aslant, both ways.
        int lines = Mathf.Max(3, Mathf.RoundToInt(on.wide / (cell * 1.4142f))), steps = Mathf.Max(2, Mathf.CeilToInt(on.tall / (cell * 0.7071f)));

        foreach (int way in Sides)
        for (int i = on.round ? 0 : -lines; i < (on.round ? lines : lines * 2); i++)
        {
            var run = new List<(Vector3, float, float)>();
            Vector3 first = Vector3.up;

            void End()
            {
                if (run.Count > 1) f.Sweep(colours[0], 3, 1f, first, false, run.ToArray());
                run.Clear();
            }

            for (int s = 0; s <= steps; s++)
            {
                float v = s / (float)steps, u = -1f + 2f * i / lines + way * 2f * v * on.tall / on.wide;
                int knot = Mathf.RoundToInt((on.round ? Mathf.Repeat(u + 1f, 2f) : u) * lines) * 53 + s;
                u += (Chance(knot, 1) - 0.5f) * 0.01f / on.wide;
                float w = s == 0 || s == steps ? v : v + (Chance(knot, 2) - 0.5f) * 0.006f / on.tall;
                if ((!on.round && Mathf.Abs(u) > 1f) || !on.Free(u, w)) { End(); continue; }
                if (run.Count == 0) first = on.Outward(u, w);
                run.Add((on.On(u, w, 0.0026f), 0.00135f, 0.00135f));
            }

            End();
        }

        // The cord it is bound with.
        foreach (float v in upperEdge ? new[] { 0f, 1f } : new[] { 1f })
        {
            int round = Mathf.Max(10, Mathf.RoundToInt(on.wide / 0.035f));
            f.Sweep(colours[0], 4, 1f, Vector3.up, on.round, Enumerable.Range(0, on.round ? round : round + 1).Select(i => (on.On(-1f + 2f * i / round, v, 0.003f), 0.0024f, 0.0024f)).ToArray());
        }
    }

    // Strips of sacking, torn off and not cut, most of them hanging down.
    private static void Strips(Facets f, Laid on, Color[] colours, int seed, IEnumerable<(float u, float v, float length)> places, float wide = 0.028f, float aslant = 34f)
    {
        int n = seed * 100;

        foreach ((float u0, float v0, float length) in places)
        {
            int own = ++n;
            float R(int k, float from, float to) => Mathf.Lerp(from, to, Chance(own, k));
            float lean = R(1, -aslant, aslant) * Mathf.Deg2Rad, broad = wide * R(2, 0.82f, 1.2f), sway = R(3, -0.008f, 0.008f), wave = R(4, 0f, 3f), loose = own % 3 == 0 ? R(5, 0.014f, 0.026f) : R(5, 0.003f, 0.01f), twist = R(6, -0.5f, 0.5f);
            Color cloth = colours[1 + (own % 3 == 1 ? 2 : own % 2)];
            (float u, float v) Flat(float t) { float s = (t - 0.35f) * length, a = sway * Mathf.Sin(t * 4f + wave); return (u0 + 2f * (Mathf.Sin(lean) * s + Mathf.Cos(lean) * a) / on.wide, v0 + (Mathf.Cos(lean) * s - Mathf.Sin(lean) * a) / on.tall); }
            Vector3 At(float t) { (float u, float v) = Flat(t); return on.On(u, Mathf.Max(0f, v)); }
            float Lift(float t) => 0.0045f + 0.0055f * Mathf.Pow(Mathf.Sin(t * 6.2f + wave), 2f) + loose * Mathf.Pow(Mathf.InverseLerp(0.5f, 1f, t), 2f) + 0.3f * loose * Mathf.Pow(Mathf.InverseLerp(0.25f, 0f, t), 2f);

            Vector3 On(float across, float t)
            {
                (float u, float v) = Flat(t);
                Vector3 outward = on.Outward(u, Mathf.Clamp01(v)), along = (At(t + 0.07f) - At(t - 0.07f)).normalized, aside = Vector3.Cross(outward, along).normalized;
                aside = Quaternion.AngleAxis(twist * 40f * t * t, along) * aside;
                return At(t) + outward * Lift(t) + aside * (across * broad * 0.5f * (0.94f + 0.12f * Chance(own, 10 + Mathf.RoundToInt(t * 8f))));
            }

            Vector3 Torn(float across, float t)
            {
                if (t > 0.001f && t < 0.999f) return On(across, t);
                float tooth = 0.13f * Chance(own, Mathf.RoundToInt(across * 7f) + (t > 0.5f ? 40 : 20));
                return On(across, t > 0.5f ? 1f - tooth : tooth);
            }

            f.Sheet(cloth, Torn, new Vector2(-1f, 1f), new Vector2(0f, 1f), 3, 4, 0.0011f, on.middle);

            for (int k = 0; k < 2; k++)
            {
                bool end = k < 1;
                float across = R(60 + k, -0.85f, 0.85f), longer = R(70 + k, 0.05f, 0.11f), bent = R(80 + k, -0.5f, 0.5f);
                float V(float t) => end ? Mathf.Lerp(0.85f, 1f + longer, t) : Mathf.Lerp(0.15f, -longer, t);
                f.Sweep(cloth, 3, 1f, on.Outward(u0, Mathf.Clamp01(v0)), false, Enumerable.Range(0, 2).Select(m => (On(across + bent * m * 0.6f, V(m)), 0.0013f, 0.0013f)).ToArray());
            }
        }
    }

    // So many spread out evenly, no two rows alike.
    private static IEnumerable<(float u, float v, float length)> Spread(Laid on, int count, int seed, float from, float to, float least, float most)
    {
        for (int i = 0; i < count; i++)
        {
            float u = Mathf.Repeat(i * 0.7639f + Chance(seed, i) * 0.12f, 2f) - 1f, v = Mathf.Lerp(from, to, Mathf.Repeat(i * 0.618f + 0.1f * Chance(seed, i + 50), 1f));
            if (on.Free(u, v)) yield return (u, v, Mathf.Lerp(least, most, Chance(seed, i + 100)));
        }
    }

    private static Color[] NetColours(bool allied)
    {
        Color[] colours = allied ? AlliedNet : CentralNet;
        foreach (Color cloth in colours) Cloths.Add(cloth);
        return colours;
    }

    // Over neck and shoulders, his arms hanging: lower before and behind, off his arms.
    private static Facets NetCape(Figure b, bool allied)
    {
        var middle = new Vector3(0f, b.shoulderY - 0.13f, b.middleZ);
        float Low(float turn) => Mathf.Lerp(-9f, 34f, Mathf.Pow(Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)), 1.4f)) + 3f * Mathf.Sin(turn * 0.11f);
        Vector3 To(float u, float v) { float up = Mathf.Lerp(66f, Low(u * 180f), v) * Mathf.Deg2Rad; return Way(u * 180f) * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up); }
        System.Func<float, float, float> far = Even(28, 10, (u, v) => b.Reach(middle, To(u, v), 0.1f, 0.265f), true, true, 3);
        var neck = new Vector3(0f, b.neckY - 0.012f, b.headZ - 0.012f);
        System.Func<float, float, float> round = Even(24, 1, (u, v) => b.Reach(neck, Way(u * 180f), 0.055f, 0.086f), true, true, 3);
        var on = new Laid
        {
            middle = middle, wide = 1.12f, tall = 0.27f,
            at = (u, v) => Vector3.Lerp(neck + Way(u * 180f) * (round(u, 0f) + 0.012f), middle + To(u, v) * (far(u, v) + 0.009f), Mathf.SmoothStep(0f, 1f, v * 4f))
        };
        var f = new Facets();
        Color[] colours = NetColours(allied);
        NetOver(f, on, colours, 0.036f, false);
        Strips(f, on, colours, allied ? 3 : 5, Spread(on, 34, 7, 0.3f, 0.98f, 0.075f, 0.125f));
        return f;
    }

    // One sleeve, from the shoulder to the gauntlet.
    private static Facets NetSleeve(Figure b, int side, bool allied)
    {
        Vector3 joint = b.upper[side].position, elbow = b.lower[side].position, along = (elbow - joint).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along);
        if (ahead.z < 0f) ahead = -ahead;
        float arm = Vector3.Distance(joint, elbow);
        const float from = 0.02f, to = 0.86f;
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        System.Func<float, float, float> far = Even(14, 8, (u, v) => b.Reach(joint + along * Mathf.Lerp(from, to, v) * arm, Out(u * 180f), 0.042f, 0.09f), false, true, 3);
        var on = new Laid
        {
            middle = joint + along * arm * 0.45f, wide = 0.42f, tall = arm * (to - from), hangs = along,
            at = (u, v) => joint + along * Mathf.Lerp(from, to, v) * arm + Out(u * 180f) * (far(u, v) + 0.006f),
            // Not in his armpit.
            open = (u, v) => Mathf.Abs(u) > 0.72f && v < 0.42f
        };
        var f = new Facets();
        Color[] colours = NetColours(allied);
        NetOver(f, on, colours, 0.036f, false);
        Strips(f, on, colours, 11 + side + (allied ? 0 : 4), Spread(on, 13, 20 + side, 0.08f, 0.92f, 0.07f, 0.115f), 0.027f);
        return f;
    }

    // Two cords round a thigh with strips tucked in, on the outside and before.
    private static Facets NetThigh(Figure b, Vector3 hip, Vector3 knee, int side, bool allied)
    {
        Vector3 down = (knee - hip).normalized;
        const float from = 0.5f, to = 0.9f;
        Vector3 Out(float turn) => Vector3.ProjectOnPlane(Way(side * turn), down).normalized;
        Vector3 Middle(float v) => Vector3.Lerp(hip, knee, Mathf.LerpUnclamped(from, to, v));
        System.Func<float, float, float> far = Even(18, 6, (u, v) => b.Feel(Middle(v) + Out(u * 180f) * 0.2f, -Out(u * 180f), 0.2f, out Vector3 at, out _) ? Mathf.Clamp(Vector3.Dot(at - Middle(v), Out(u * 180f)), 0.055f, 0.13f) : 0.08f, false, true, 3);
        var on = new Laid { middle = Middle(0.5f), wide = 0.54f, tall = Vector3.Distance(hip, knee) * (to - from), hangs = down, at = (u, v) => Middle(v) + Out(u * 180f) * (far(u, v) + 0.005f) };
        var f = new Facets();
        Color[] colours = NetColours(allied);
        foreach (float v in new[] { 0.08f, 0.62f }) f.Sweep(colours[0], 4, 1f, down, true, Enumerable.Range(0, 16).Select(i => (on.On(-1f + i / 8f, v, 0.003f), 0.0027f, 0.0027f)).ToArray());
        Strips(f, on, colours, 31 + side * 3 + (allied ? 0 : 7), Enumerable.Range(0, 9).Select(i => (Mathf.Lerp(-0.26f, 0.82f, (i + 0.5f * Chance(side + 60, i)) / 9f), i % 2 == 0 ? 0.24f : 0.76f, Mathf.Lerp(0.085f, 0.13f, Chance(side + 70, i)))), 0.03f, 16f);
        return f;
    }

    // Over the hood, but for his face; he has the hood on already (b.PutOnThing).
    private static Facets NetHood(Figure b, bool allied)
    {
        var middle = new Vector3(0f, b.eyeY + 0.015f, b.headZ);
        const float top = 88f, low = -47f;
        Vector3 To(float u, float v) { float up = Mathf.Lerp(top, low, v) * Mathf.Deg2Rad; return Way(u * 180f) * Mathf.Cos(up) + Vector3.up * Mathf.Sin(up); }
        System.Func<float, float, float> far = Even(26, 14, (u, v) => b.Reach(middle, To(u, v), 0.09f, 0.24f), true, true, 3);
        var on = new Laid
        {
            middle = middle, wide = 0.86f, tall = 0.36f,
            at = (u, v) => middle + To(u, v) * (far(u, v) + 0.005f),
            open = (u, v) => Mathf.Abs(u) < 0.36f && v > 0.455f
        };
        var f = new Facets();
        Color[] colours = NetColours(allied);
        NetOver(f, on, colours, 0.04f, false);
        // Round the edge over his brow, and strips out over it.
        f.Sweep(colours[0], 4, 1f, Vector3.up, false, Enumerable.Range(0, 11).Select(i => (on.On(Mathf.Lerp(-0.36f, 0.36f, i / 10f), 0.45f, 0.003f), 0.0024f, 0.0024f)).ToArray());
        Strips(f, on, colours, allied ? 41 : 43, Spread(on, 26, 90, 0.16f, 0.94f, 0.07f, 0.115f).Concat(Enumerable.Range(0, 5).Select(i => (Mathf.Lerp(-0.31f, 0.31f, i / 4f), 0.42f, Mathf.Lerp(0.055f, 0.075f, Chance(91, i))))), 0.027f, 28f);
        return f;
    }

    // On the sacking before his face, below the glasses: `at` turn and height as FaceOf has them.
    private static void NetFace(Facets f, Figure b, System.Func<float, float, Vector3> mask, bool allied)
    {
        var on = new Laid { middle = new Vector3(0f, b.eyeY - 0.06f, b.headZ), wide = 0.3f, tall = 0.12f, round = false, at = (u, v) => mask(u * 0.62f, Mathf.Lerp(0.6f, 0.05f, v)) };
        Color[] colours = NetColours(allied);
        NetOver(f, on, colours, 0.032f);
        Strips(f, on, colours, allied ? 51 : 53, new[] { (-0.88f, 0.12f, 0.09f), (-0.6f, 0.42f, 0.1f), (-0.3f, 0.7f, 0.095f), (-0.02f, 0.52f, 0.085f), (0.26f, 0.74f, 0.1f), (0.56f, 0.36f, 0.09f), (0.86f, 0.16f, 0.1f), (0.72f, 0.8f, 0.09f), (-0.74f, 0.84f, 0.095f) }, 0.025f, 20f);
    }
}
