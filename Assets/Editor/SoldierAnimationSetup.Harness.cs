using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The Trench Raider's grenades (the user's wish: from afar he looked like any other Assault),
// over his cuirass: a harness with two stick grenades behind each shoulder, upside down, so
// that he draws them by the handle over it (the user's design). The British in webbing, with
// their own kind; the German in leather. A harness of Mills bombs and a belt of sticks were
// tried before (GrenadeShapes.cs). And two belts slung low on his hips with his own country's grenades. Look only: what he throws is counted elsewhere.
public static partial class SoldierAnimationSetup
{
    private static readonly Color BombIron = new Color(0.152f, 0.156f, 0.132f), StickHead = new Color(0.222f, 0.25f, 0.226f), StickWood = new Color(0.45f, 0.342f, 0.212f), StickWoodDark = new Color(0.34f, 0.25f, 0.152f);
    private const float StickLong = 0.33f, StickRound = 0.031f;

    // His ribs or waist, felt all round, the folds evened out: from low up over so much of him.
    private static System.Func<float, float, float> Round(Figure b, float low, float tall)
    {
        System.Func<float, float, float> far = Even(36, 6, (u, v) => b.Reach(new Vector3(0f, low + v * tall, b.middleZ), Way(u * 180f), 0.1f, 0.27f), true, true, 2);
        return (turn, y) => far(Mathf.DeltaAngle(0f, turn) / 180f, (y - low) / tall);
    }

    private static Facets GrenadeHarness(Figure b)
    {
        var f = new Facets();
        Color strap = CanvasDark;
        var axis = new Vector3(0f, 0f, b.middleZ);
        float low = b.beltY + 0.142f;
        System.Func<float, float, float> far = Round(b, low - 0.12f, 0.3f);
        (Vector3 at, Vector3 outward) On(float turn, float y) => (axis + Vector3.up * y + Way(turn) * far(turn, y), Way(turn));
        f.Band(strap, 0.05f, 0.0045f, true, 0.004f, 1, Enumerable.Range(0, 24).Select(i => On(i * 15f - 180f, low)).ToArray());

        foreach (int side in Sides)
        {
            float x = side * 0.102f, high = b.shoulderY;
            var brace = new List<(Vector3 at, Vector3 outward)> { On(side * 29f, low) };
            foreach (float y in new[] { 0.13f, 0.08f, 0.03f }) brace.Add((b.Front(x, high - y).at, new Vector3(0f, 0.1f, 1f).normalized));
            foreach (float z in new[] { 0.05f, 0f, -0.05f }) brace.Add((b.Over(x, b.middleZ + z).at, new Vector3(0f, 1f, z * 8f).normalized));
            foreach (float y in new[] { 0.05f, 0.12f, 0.19f }) brace.Add((b.Back(x, high - y).at, Vector3.back));
            brace.Add(On(side * 151f, low));
            f.Band(strap, 0.036f, 0.004f, false, 0.006f, 2, brace.ToArray());
        }

        Bombs(f, On, low);
        return f;
    }

    // Three a side (sixteen were too many for the user), none behind: his gun is slung there. Hung by the lever, as they were.
    private static void Bombs(Facets f, System.Func<float, float, (Vector3 at, Vector3 outward)> on, float low)
    {
        foreach (int side in Sides)
        {
            foreach (float turn in new[] { 21f, 50f, 80f }) Bomb(f, on(side * turn, low - 0.012f), side * turn * 3f);
        }
    }

    private static void Bomb(Facets f, (Vector3 at, Vector3 outward) on, float spin)
    {
        const float r = 0.0325f;
        Vector3 up = (Vector3.up + on.outward * 0.1f).normalized, aside = Vector3.Cross(up, on.outward).normalized, foot = on.at + on.outward * (r + 0.008f) - up * 0.045f;
        // Grooved all round, a brass plug under it.
        f.Lathe(BombIron, foot, up, 9, (0.004f, 0.019f), (0.014f, r * 0.89f), (0.029f, r), (0.031f, r * 0.9f), (0.034f, r), (0.047f, r), (0.049f, r * 0.9f), (0.052f, r * 0.98f), (0.066f, r * 0.76f), (0.076f, 0.0125f), (0.086f, 0.0115f));
        f.Lathe(OldBrass, foot, up, 8, (0f, 0.0125f), (0.006f, 0.0155f));
        Vector3 P(float outward, float y) => foot + on.outward * outward + up * y;
        f.Band(Steel, 0.0125f, 0.0022f, false, 0f, 1, (P(-0.012f, 0.0865f), up), (P(0.018f, 0.0865f), (up + on.outward).normalized), (P(0.034f, 0.066f), on.outward), (P(0.0365f, 0.026f), on.outward));
        f.Ring(OldBrass, P(0f, 0.081f) + aside * 0.021f, Quaternion.AngleAxis(spin, up) * on.outward, 0.0095f, 0.0015f, 8, 3);
    }

    private const float RackLean = -14f; // degrees back, as he stands straight: they lie along his back, forward over the shoulders

    // Straps round the ribs and over the shoulders, and on his back a cup for every head.
    private static Facets GrenadeRack(Figure b, Color hide, bool british)
    {
        var f = new Facets();
        var axis = new Vector3(0f, 0f, b.middleZ);
        float low = b.beltY + 0.142f, high = b.shoulderY;
        System.Func<float, float, float> far = Round(b, low - 0.12f, 0.3f);
        (Vector3 at, Vector3 outward) On(float turn, float y) => (axis + Vector3.up * y + Way(turn) * far(turn, y), Way(turn));
        f.Band(hide, 0.046f, 0.005f, true, 0.004f, 1, Enumerable.Range(0, 24).Select(i => On(i * 15f - 180f, low)).ToArray());
        (Vector3 at, Vector3 outward) front = On(0f, low);
        f.Turned(Steel, front.at + front.outward * 0.012f, new Vector3(0.056f, 0.042f, 0.007f), Quaternion.LookRotation(front.outward, Vector3.up), 0.0025f);

        foreach (int side in Sides)
        {
            float x = side * 0.102f;
            var brace = new List<(Vector3 at, Vector3 outward)> { On(side * 29f, low) };
            foreach (float y in new[] { 0.13f, 0.08f, 0.03f }) brace.Add((b.Front(x, high - y).at, new Vector3(0f, 0.1f, 1f).normalized));
            foreach (float z in new[] { 0.05f, 0f, -0.05f }) brace.Add((b.Over(x, b.middleZ + z).at, new Vector3(0f, 1f, z * 8f).normalized));
            foreach (float y in new[] { 0.05f, 0.12f, 0.19f }) brace.Add((b.Back(x, high - y).at, Vector3.back));
            brace.Add(On(side * 151f, low));
            f.Band(hide, 0.038f, 0.0045f, false, 0.006f, 2, brace.ToArray());

            foreach (bool outer in new[] { false, true })
            {
                // High up, between neck and shoulder, to stand well out over them (the user's wish);
                // up along the handle: spread out clear of his helmet, and forward into the shoulders,
                // as his back slopes (his wish too).
                Vector3 up = Quaternion.Euler(-RackLean, 0f, -side * (outer ? 28f : 17f)) * Vector3.up, foot = new Vector3(side * (outer ? 0.146f : 0.086f), high - 0.108f, 0f);
                float back = 1f;

                for (int i = 0; i <= 6; i++)
                {
                    Vector3 p = foot + up * StickLong * i / 6f;
                    if (b.Feel(new Vector3(p.x, p.y, -1f), Vector3.forward, 1f, out Vector3 skin, out _)) back = Mathf.Min(back, skin.z - (i < 3 ? 0.038f : 0.016f) / Mathf.Cos(RackLean * Mathf.Deg2Rad) - 0.006f - p.z);
                }

                foot += Vector3.forward * back;
                Vector3 outward = Vector3.ProjectOnPlane(Vector3.back, up).normalized;
                Stick(f, foot + up * StickLong, -up, outward, british);
                f.Lathe(hide, foot - up * 0.006f, up, 12, (0f, 0.024f), (0.006f, 0.0345f), (0.066f, 0.0365f), (0.069f, 0.0365f), (0.069f, 0.0325f));
                f.Ring(hide, foot + up * 0.058f, up, 0.0365f, 0.0038f, 12, 4);
                f.Rivet(Brass, foot + up * 0.03f + outward * 0.0355f, outward, 0.0055f);
            }
        }

        // What the cups are sewn to.
        foreach (float y in new[] { 0.055f, 0.105f }) f.Band(hide, 0.03f, 0.0045f, false, 0.005f, 1, Enumerable.Range(-5, 11).Select(i => (b.Back(i * 0.034f, high - y).at, Vector3.back)).ToArray());
        return f;
    }

    // Crossed over his belly, each low on the other hip, with one grenade there (the user's wish).
    private static Facets LowBelts(Figure b, bool allied, Color strap)
    {
        var f = new Facets();

        foreach (int side in Sides)
        {
            (Vector3 at, Vector3 outward) Slung(float turn)
            {
                var middle = new Vector3(0f, b.beltY - 0.035f - 0.15f * (0.5f + 0.5f * Mathf.Cos((turn - 90f) * Mathf.Deg2Rad)), b.middleZ);
                Vector3 way = Way(side * turn);
                return (middle + way * b.Reach(middle, way, 0.05f, 0.27f), way);
            }

            f.Band(strap, 0.046f, 0.005f, true, side < 0 ? 0.004f : 0.0095f, 1, Enumerable.Range(0, 24).Select(i => Slung(i * 15f)).ToArray());
            (Vector3 at, Vector3 outward) = Slung(38f);
            // The buckle, as the belt lies there.
            Vector3 along = (Slung(44f).at - Slung(32f).at).normalized, off = Vector3.ProjectOnPlane(outward, along).normalized;
            Quaternion flat = Quaternion.LookRotation(off, Vector3.Cross(off, along));
            at += off * (side < 0 ? 0.01f : 0.0155f);
            f.Turned(allied ? OldBrass : Steel, at, new Vector3(0.032f, 0.054f, 0.005f), flat, 0.0015f);
            f.Turned(strap, at + off * 0.0015f, new Vector3(0.02f, 0.041f, 0.004f), flat, 0.001f);
            HangGrenade(f, b, Slung(82f), side * -8f, 0.13f, 82f, allied, strap);
        }

        return f;
    }

    // Either side's grenade there, so far up it; leaning in the plane of the cloth, and off him
    // by as much as he needs.
    private static void HangGrenade(Facets f, Figure b, (Vector3 at, Vector3 outward) on, float lean, float held, float spin, bool allied, Color strap)
    {
        if (allied) { Bomb(f, on, spin); return; }
        Vector3 outward = Vector3.ProjectOnPlane(on.outward, Vector3.up).normalized, way = Quaternion.AngleAxis(lean, outward) * Vector3.up, foot = on.at - way * held;
        float push = 0.018f;

        for (int i = 0; i <= 6; i++)
        {
            Vector3 p = foot + way * StickLong * i / 6f;
            if (b.Feel(p + outward * 0.3f, -outward, 0.42f, out Vector3 skin, out _)) push = Mathf.Max(push, Vector3.Dot(skin - p, outward) + (i > 3 ? StickRound : 0.014f) + 0.004f);
        }

        Stick(f, foot + outward * push, way, outward);
        f.Ring(strap, on.at + outward * push, way, 0.0165f, 0.0045f, 9, 4);
    }

    private static Facets GrenadeBelt(Figure b, Color hide)
    {
        var f = new Facets();
        var axis = new Vector3(0f, 0f, b.middleZ);
        float low = b.beltY + 0.004f;
        System.Func<float, float, float> far = Round(b, low - 0.16f, 0.4f);
        (Vector3 at, Vector3 outward) On(float turn, float y) => (axis + Vector3.up * y + Way(turn) * far(turn, y), Way(turn));
        f.Band(hide, 0.056f, 0.005f, true, 0.004f, 1, Enumerable.Range(0, 24).Select(i => On(i * 15f - 180f, low)).ToArray());

        // The soldiers' box buckle.
        (Vector3 at, Vector3 outward) front = On(0f, low);
        Quaternion flat = Quaternion.LookRotation(front.outward, Vector3.up);
        f.Turned(Steel, front.at + front.outward * 0.012f, new Vector3(0.064f, 0.05f, 0.007f), flat, 0.0025f);
        f.Lathe(Worn, front.at + front.outward * 0.015f, front.outward, 12, (0f, 0.0165f), (0.0022f, 0.0155f), (0.003f, 0.012f));

        // Three a side, heads up and leaning away from the buckle. Those in front higher and more
        // aslant, or his thighs would come through the handles as he runs.
        foreach (int side in Sides)
        foreach ((float turn, float under, float lean) in new[] { (29f, 0.085f, 34f), (59f, 0.1f, 25f), (90f, 0.13f, 15f) })
        {
            Vector3 outward = Way(side * turn), way = Quaternion.AngleAxis(-side * lean, outward) * Vector3.up, held = On(side * turn, low).at;
            Vector3 foot = held - way * (under / Mathf.Cos(lean * Mathf.Deg2Rad));
            float push = 0f;

            for (int i = 0; i <= 6; i++)
            {
                Vector3 p = foot + way * StickLong * i / 6f - axis;
                push = Mathf.Max(push, far(Mathf.Atan2(p.x, p.z) * Mathf.Rad2Deg, p.y) + (i > 3 ? StickRound : 0.014f) + 0.004f - new Vector2(p.x, p.z).magnitude);
            }

            Stick(f, foot + outward * Mathf.Max(push, 0.024f), way, outward);
            // A loop on the belt holds it.
            Vector3 middle = held + outward * Mathf.Max(push, 0.024f);
            f.Ring(hide, middle, way, 0.0165f, 0.0045f, 9, 4);
        }

        return f;
    }

    // From the end of its handle.
    private static void Stick(Facets f, Vector3 foot, Vector3 way, Vector3 outward, bool british = false)
    {
        const float r = StickRound;
        f.Lathe(StickWoodDark, foot, way, 8, (0f, 0.0115f), (0.004f, 0.0145f), (0.021f, 0.0145f), (0.024f, 0.0125f));
        f.Lathe(StickWood, foot + way * 0.024f, way, 8, (0f, 0.0115f), (0.1f, 0.0122f), (0.196f, 0.0135f));
        if (british)
        {
            // After their No. 1 grenade: a brass canister with an iron ring round it, to burst.
            f.Lathe(OldBrass, foot + way * 0.214f, way, 12, (0f, 0.0155f), (0.01f, 0.0165f), (0.016f, 0.0265f), (0.02f, 0.028f), (0.106f, 0.028f), (0.1165f, 0.019f));
            f.Lathe(BombIron, foot + way * 0.252f, way, 12, (0f, 0.028f), (0.001f, r), (0.012f, r), (0.0135f, 0.0288f), (0.015f, r), (0.026f, r), (0.0275f, 0.0288f), (0.029f, r), (0.04f, r), (0.041f, 0.028f));
            return;
        }

        f.Lathe(StickHead, foot + way * 0.214f, way, 12, (0f, 0.0155f), (0.013f, 0.0165f), (0.018f, r * 0.94f), (0.022f, r), (0.098f, r), (0.1f, r * 1.05f), (0.108f, r * 1.05f), (0.1115f, r * 0.94f), (0.1165f, r * 0.55f));
        Vector3 H(float along, float off) => foot + way * along + outward * off;
        f.Band(Steel, 0.011f, 0.002f, false, 0f, 1, (H(0.313f, r + 0.0015f), outward), (H(0.3f, r + 0.0075f), outward), (H(0.248f, r + 0.0075f), outward));
    }
}
