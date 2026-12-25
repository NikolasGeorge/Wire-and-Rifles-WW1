using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The German elite Officer's: a Pickelhaube with the red band and black peak of his cap (the
// user's choice out of six hybrids of cap and helmet), a dark steel spike on it like all of
// theirs. officer-caps.png shows six by number (batch OfficerHelmetsFromCommandLine);
// OfficerHelmetLook = the one in the game.
public static partial class SoldierAnimationSetup
{
    private const int OfficerHelmetLook = 0;
    private const float OfficerSpike = 0.775f;

    private enum Over { Nothing, Cord, Scales }

    private sealed class Haube
    {
        public string Name;
        public Color Shell, Trim, Emblem;
        public float Taller, Eagle = 1f, BandTop = 0.074f;
        public Over Peak;
        public bool Cover, Lames, Brow, Cross;
    }

    private static readonly string[] OfficerHelmets = { "Silver eagle", "Gold eagle, chin scales", "Cuirassier, steel", "Field cover", "Brow plate", "Tall, red band" };

    // (Made when asked for: the colours stand in other files.)
    private static Haube HaubeOf(int look) => look switch
    {
        0 => new Haube { Shell = BlackLeather, Trim = CapEdge, Emblem = CapSilver },
        1 => new Haube { Shell = BlackLeather, Trim = Gilt, Emblem = Gilt, Eagle = 1.12f, Peak = Over.Scales },
        2 => new Haube { Shell = CapSteel, Trim = CapEdge, Emblem = CapSilver, Lames = true, Peak = Over.Cord },
        3 => new Haube { Shell = CoverCloth, Trim = CoverSeam, Emblem = CapRed, Cover = true },
        4 => new Haube { Shell = BlackLeather, Trim = CapEdge, Emblem = CapSilver, Eagle = 0.86f, Brow = true },
        _ => new Haube { Shell = BlackLeather, Trim = CapEdge, Emblem = CapSilver, Taller = 0.03f, Eagle = 1.1f, BandTop = 0.094f, Peak = Over.Cord, Cross = true },
    };

    private static readonly Color CapSteel = new Color(0.176f, 0.194f, 0.2f), CapEdge = new Color(0.3f, 0.325f, 0.33f), CapSilver = new Color(0.46f, 0.465f, 0.45f), CapWhite = new Color(0.6f, 0.585f, 0.54f), CapRed = new Color(0.405f, 0.128f, 0.112f),
        CoverCloth = new Color(0.262f, 0.274f, 0.243f), CoverSeam = new Color(0.186f, 0.195f, 0.172f);

    private static Vector3 HeadAt(Figure b, float turn, float radius, float high) => new Vector3(0f, b.eyeY + high, b.headZ) + Way(turn) * radius;

    // ---- What makes it an officer's cap ----

    // Red band from low to high, a peak with its edge, cord or scales over it, cockades.
    private static void CapParts(Facets f, Figure b, System.Func<float, float> size, float low, float high, Haube h)
    {
        Cloths.Add(CapRed);
        Vector3 inside = HeadAt(b, 0f, 0f, low);
        f.Sheet(CapRed, (u, v) => HeadAt(b, u * 180f, size(u * 180f) + 0.0035f, Mathf.Lerp(low, high, v)), new Vector2(-1f, 1f), new Vector2(0f, 1f), 32, 2, 0.003f, inside);
        f.Sweep(BlackLeather, 6, 1f, Vector3.up, true, Enumerable.Range(0, 32).Select(i => (HeadAt(b, i * 11.25f, size(i * 11.25f) + 0.004f, low), 0.0038f, 0.0038f)).ToArray());

        const float half = 68f;
        Vector3 Peak(float u, float k)
        {
            float turn = u * half, full = Power(Mathf.Cos(u * Mathf.PI * 0.5f), 0.55f);
            return HeadAt(b, turn, size(turn) + 0.002f + 0.042f * k * full, low + 0.005f - (0.013f * k + 0.009f * k * k) * full);
        }

        f.Sheet(h.Cover ? h.Shell : BlackLeather, Peak, new Vector2(-1f, 1f), new Vector2(0f, 1f), 22, 5, 0.0042f, HeadAt(b, 0f, 0.06f, low - 0.3f));
        f.Sweep(h.Trim, 7, 1f, Vector3.up, false, Enumerable.Range(0, 23).Select(i => (Peak(-1f + i / 11f, 1f), 0.0032f, 0.0032f)).ToArray());

        if (h.Peak == Over.Cord)
        {
            foreach (float strand in new[] { 0f, Mathf.PI })
                f.Sweep(CapSilver, 5, 1f, Vector3.up, false, Enumerable.Range(0, 45).Select(i => { float turn = Mathf.Lerp(-76f, 76f, i / 44f), wind = i * 1.05f + strand; return (HeadAt(b, turn, size(turn) + 0.0085f + 0.0022f * Mathf.Cos(wind), low + 0.0095f + 0.0022f * Mathf.Sin(wind)), 0.0024f, 0.0024f); }).ToArray());
            foreach (int side in Sides) f.Lathe(CapSilver, HeadAt(b, side * 78f, size(78f) + 0.004f, low + 0.0095f), Way(side * 78f), 12, (0f, 0.0076f), (0.0028f, 0.0074f), (0.0048f, 0.005f), (0.0056f, 0f));
        }

        // Chin scales, worn up: one over the other from the middle out, wider towards the rosettes.
        if (h.Peak == Over.Scales)
            foreach (int side in Sides)
            {
                for (int i = 0; i < 10; i++)
                {
                    float from = i * 7.6f, tall = Mathf.Lerp(0.0042f, 0.0074f, i / 9f);
                    f.Sweep(h.Trim, 8, 0.8f, Vector3.up, false, Enumerable.Range(0, 4).Select(k => { float t = k / 3f, turn = side * (from + 10f * t); return (HeadAt(b, turn, size(turn) + Mathf.Lerp(0.0068f, 0.0098f, t), low + 0.011f), 0.0014f, tall * (t > 0.9f ? 0.62f : 1f)); }).ToArray());
                }

                f.Lathe(h.Trim, HeadAt(b, side * 84f, size(84f) + 0.004f, low + 0.011f), Way(side * 84f), 14, (0f, 0.0115f), (0.004f, 0.0112f), (0.0056f, 0.0085f), (0.0068f, 0.0085f), (0.0085f, 0.0045f), (0.0095f, 0f));
            }

        if (!h.Cover) Cockade(f, HeadAt(b, 0f, size(0f) + 0.0064f, Mathf.Lerp(low, high, 0.62f)), Vector3.forward, 0.0092f);
    }

    // Black, white and red.
    private static void Cockade(Facets f, Vector3 at, Vector3 way, float radius)
    {
        f.Lathe(BlackLeather, at, way, 14, (-0.003f, radius), (0.0016f, radius), (0.0026f, radius * 0.8f), (0.0026f, radius * 0.66f));
        f.Lathe(CapWhite, at, way, 14, (0.0022f, radius * 0.7f), (0.003f, radius * 0.66f), (0.003f, radius * 0.42f));
        f.Lathe(CapRed, at, way, 12, (0.0026f, radius * 0.45f), (0.004f, radius * 0.38f), (0.0046f, 0f));
    }

    // Every German Officer has it, without the spike (the user's idea: both sides' had a peaked
    // cap and looked alike). The Scouts' woollen cap under it (his wish: he was bald there), on
    // the head itself, so that it stays when the helmet is shot off.
    private static void PlainOfficer(SoldierKit.Side side, GameObject man, Animator animator)
    {
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        var b = new Figure(man, animator, kit != null ? kit.Get(side.team) : null, 1f);
        Facets close = OfficerHelmet(b, OfficerHelmetLook, false), afar = FarHelmet(b, HaubeOf(OfficerHelmetLook));
        Debug.Log("[Officer's helmet] " + close.Triangles + " triangles, " + afar.Triangles + " from afar");
        side.cap = SaveNearAndFar("OfficerHelmet_Ger", EquipmentFolder + "/OfficerHelmet_Ger.prefab", close.In(b.helmet.worldToLocalMatrix), afar.In(b.helmet.worldToLocalMatrix));
        side.underCap = OnHead(b, "Beanie", side.hat, EliteKind.None);
        b.Undress(0);
    }

    // Dome, band, peaks and a spot of silver.
    private static Facets FarHelmet(Figure b, Haube h)
    {
        var f = new Facets();
        const float foot = 0.074f, low = 0.062f;
        float high = b.headTop + 0.021f - b.eyeY - foot;
        System.Func<float, float> size = HeadSize(b, 0.02f);
        Vector3 inside = HeadAt(b, 0f, 0f, foot);
        Vector2 all = new Vector2(-1f, 1f), whole = new Vector2(0f, 1f);
        f.Sheet(h.Shell, (u, v) => { float r = Mathf.Lerp(89f, 0f, v) * Mathf.Deg2Rad; return HeadAt(b, u * 180f, size(u * 180f) * Power(Mathf.Cos(r), 0.74f), foot + high * Power(Mathf.Sin(r), 0.94f)); }, all, whole, 14, 4, 0.004f, inside);
        f.Sheet(CapRed, (u, v) => HeadAt(b, u * 180f, size(u * 180f) + 0.0055f, Mathf.Lerp(low, h.BandTop, v)), all, whole, 14, 1, 0.003f, inside);
        foreach (bool rear in new[] { false, true })
            f.Sheet(h.Shell, (u, k) => { float full = Power(Mathf.Cos(u * Mathf.PI * 0.5f), 0.5f), turn = (rear ? 180f : 0f) + u * (rear ? 82f : 68f); return HeadAt(b, turn, size(turn) + 0.004f + (rear ? 0.03f : 0.042f) * k * full, 0.067f - (rear ? 0.034f : 0.022f) * k * full); }, all, whole, 8, 1, 0.004f, HeadAt(b, 0f, 0f, 0.2f));
        f.Turned(h.Emblem, HeadAt(b, 0f, size(0f) - 0.004f, foot + 0.036f), new Vector3(0.062f, 0.032f, 0.008f), Quaternion.Euler(-14f, 0f, 0f), 0f);
        return f;
    }

    // Made to sit where the helmet sits, but on the head itself: it stays when that flies.
    private static SoldierKit.Item OnHead(Figure b, string name, GameObject what, EliteKind who) => new SoldierKit.Item
    {
        name = name, prefab = what, elite = who, bone = HumanBodyBones.Head, place = SoldierKit.Place.OnBone,
        position = b.head.InverseTransformPoint(b.helmet.position), euler = (Quaternion.Inverse(b.head.rotation) * b.helmet.rotation).eulerAngles,
        scale = b.helmet.lossyScale.x / b.head.lossyScale.x, classes = new PlayerClass[0], hides = new string[0],
    };

    // Four lames down over ears and neck, as the cuirassiers' helmets had them.
    private static void NeckLames(Facets f, Figure b, System.Func<float, float> size, float high, Color plate, Color edge)
    {
        const float open = 76f;
        for (int lame = 3; lame >= 0; lame--)
        {
            float from = open + lame * 4f;
            Vector3 At(float u, float v)
            {
                float turn = 180f + u * (180f - from), full = Mathf.SmoothStep(0f, 1f, (1f - Mathf.Abs(u)) * 5f + 0.3f), back = Mathf.InverseLerp(100f, 180f, Mathf.Abs(Mathf.DeltaAngle(0f, turn)));
                return HeadAt(b, turn, size(turn) + 0.0035f + (lame * 0.0062f + 0.0085f * v) * (0.75f + 0.5f * back), high - lame * 0.0205f - 0.026f * v * full);
            }

            f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 26, 2, 0.003f, HeadAt(b, 0f, 0f, high));
            f.Sweep(edge, 6, 1f, Vector3.up, false, Enumerable.Range(0, 27).Select(i => (At(-1f + i / 13f, 1f), 0.0028f, 0.0028f)).ToArray());
            foreach (float u in new[] { -0.93f, -0.5f, 0f, 0.5f, 0.93f }) f.Rivet(edge, At(u, 0.55f), Way(180f + u * (180f - from)), 0.0038f);
        }
    }

    private static Facets OfficerHelmet(Figure b, int look, bool spiked = true)
    {
        var f = new Facets();
        Haube h = HaubeOf(look);
        const float low = 0.062f, foot = 0.074f;
        float high = b.headTop + 0.021f - b.eyeY - foot + h.Taller;
        System.Func<float, float> size = HeadSize(b, 0.02f);
        if (h.Cover) { Cloths.Add(CoverCloth); Cloths.Add(CoverSeam); }

        // On the dome: rise 0 at its foot, 90 at its top. By height: y metres over the foot.
        Vector3 Dome(float turn, float rise, float off = 0f)
        {
            float r = rise * Mathf.Deg2Rad, loose = h.Cover ? 0.0035f + 0.0013f * Mathf.Sin(turn * 0.157f) * Mathf.Cos(r) : 0f;
            return HeadAt(b, turn, (size(turn) + loose) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(r)), 0.74f) + off, foot + (high + loose) * Power(Mathf.Sin(r), 0.94f));
        }

        Vector3 Plate(float x, float y, float off = 0.0045f) => Dome(Mathf.Atan2(x, size(0f)) * Mathf.Rad2Deg, Mathf.Asin(Mathf.Pow(Mathf.Clamp01(y / high), 1f / 0.94f)) * Mathf.Rad2Deg, off);
        Vector3 Out(Vector3 p) => (p - HeadAt(b, 0f, 0f, foot - 0.01f)).normalized;

        f.Sheet(h.Shell, (u, v) => v < 0.88f ? Dome(u * 180f, Mathf.Lerp(89.6f, 0f, v / 0.88f)) : HeadAt(b, u * 180f, size(u * 180f), Mathf.Lerp(foot, low, (v - 0.88f) / 0.12f)), new Vector2(-1f, 1f), new Vector2(0f, 1f), 32, 14, 0.004f, HeadAt(b, 0f, 0f, foot));
        CapParts(f, b, turn => size(turn) + 0.002f, low, h.BandTop, h);

        // The peak behind, or the lames.
        if (h.Lames) NeckLames(f, b, size, 0.07f, CapSteel, CapEdge);
        else
        {
            Vector3 Rear(float u, float k) { float turn = 180f + u * 82f, full = Power(Mathf.Cos(u * Mathf.PI * 0.5f), 0.6f); return HeadAt(b, turn, size(turn) + 0.002f + 0.03f * k * full, 0.067f - 0.034f * k * full); }
            f.Sheet(h.Shell, Rear, new Vector2(-1f, 1f), new Vector2(0f, 1f), 20, 4, 0.004f, HeadAt(b, 180f, 0.05f, 0.1f));
            f.Sweep(h.Trim, 6, 1f, Vector3.up, false, Enumerable.Range(0, 21).Select(i => (Rear(-1f + i / 10f, 1f), 0.003f, 0.003f)).ToArray());
        }

        (Vector3, Vector3)[] Down(float turn, float from, float to, int steps) => Enumerable.Range(0, steps + 1).Select(i => { Vector3 p = Dome(turn, Mathf.Lerp(from, to, i / (float)steps)); return (p, Out(p)); }).ToArray();

        if (h.Cover)
        {
            // Sewn of four pieces, drawn in with a string, the regiment's number in red.
            foreach (float turn in new[] { 0f, 90f, 180f, 270f }) f.Sweep(h.Trim, 5, 1f, Vector3.up, false, Down(turn, 86f, turn == 0f ? 46f : 2f, 9).Select(p => (p.Item1, 0.0017f, 0.0017f)).ToArray());
            void Stroke(params (float x, float y)[] line) => f.Sweep(h.Emblem, 4, 1f, Vector3.forward, false, line.Select(p => (Plate(-p.x, p.y, 0.0012f), 0.0031f, 0.0012f)).ToArray());
            Stroke((-0.0145f, 0.046f), (-0.0145f, 0.034f), (-0.0145f, 0.017f));
            Stroke((-0.0225f, 0.0375f), (-0.0145f, 0.0455f));
            Stroke((-0.0015f, 0.0445f), (0.01f, 0.0445f), (0.0205f, 0.0445f));
            Stroke((0.02f, 0.0445f), (0.0125f, 0.03f), (0.008f, 0.017f));
        }
        else
        {
            f.Band(h.Trim, 0.012f, 0.0026f, false, 0.0006f, 1, Down(180f, 82f, 2f, 9));

            if (h.Brow)
            {
                // A riveted plate against bullets, as those for the steel helmet.
                float Top(float turn) => Mathf.Lerp(0.066f, 0.026f, Mathf.Pow(Mathf.Abs(turn) / 66f, 2.2f));
                Vector3 At(float u, float v) { float turn = u * 66f; return Dome(turn, Mathf.Asin(Mathf.Pow(Mathf.Clamp01(Mathf.Lerp(0.003f, Top(turn), v) / high), 1f / 0.94f)) * Mathf.Rad2Deg, 0.0062f); }
                f.Sheet(CapSteel, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 20, 5, 0.0045f, HeadAt(b, 0f, 0f, foot));
                f.Sweep(CapEdge, 6, 1f, Vector3.up, false, Enumerable.Range(0, 21).Select(i => (At(-1f + i / 10f, 1f), 0.0031f, 0.0031f)).ToArray());
                foreach (int s in Sides)
                {
                    f.Sweep(CapEdge, 6, 1f, Vector3.forward, false, (At(s, 0f), 0.003f, 0.003f), (At(s, 1f), 0.003f, 0.003f));
                    foreach (float u in new[] { 0.45f, 0.68f, 0.9f }) { Vector3 p = At(s * u, 0.8f); f.Rivet(CapEdge, p, Out(p), 0.0044f); }
                    f.Lathe(CapEdge, At(s * 0.93f, 0.4f), Way(s * 62f), 12, (-0.003f, 0.0095f), (0.003f, 0.0095f), (0.0045f, 0.0065f), (0.011f, 0.0065f), (0.0125f, 0.005f), (0.0125f, 0f));
                }
            }

            if (h.Cross)
                foreach (float turn in new[] { 45f, 135f, 225f, 315f })
                {
                    f.Band(h.Trim, 0.017f, 0.0028f, false, 0.0006f, 1, Down(turn, 84f, 56f, 4));
                    Vector3 p = Dome(turn, 59f, 0f);
                    f.Ball(h.Trim, p + Out(p) * 0.003f, 0.0052f, 10, 5);
                }

            Eagle(f, h, (x, y, off) => Plate(x * h.Eagle, 0.006f + y * h.Eagle, off + (h.Brow ? 0.0058f : 0f)));
        }

        Vector3 crown = HeadAt(b, 0f, 0f, foot + high + 0.0015f);
        if (spiked) f.Join(Spike(crown, Vector3.up, h.Cover, OfficerSpike));
        else
        {
            // Screwed off for the front, as they were ordered to: its plate is left.
            f.Lathe(h.Trim, crown - Vector3.up * 0.003f, Vector3.up, 16, (0f, 0.027f), (0.0045f, 0.026f), (0.0065f, 0.019f), (0.0075f, 0.0105f), (0.0125f, 0.01f), (0.014f, 0.0075f), (0.014f, 0f));
            foreach (float turn in new[] { 45f, 135f, 225f, 315f }) f.Rivet(h.Trim, crown + Way(turn) * 0.0215f + Vector3.up * 0.0025f, Vector3.up, 0.0036f);
        }
        return f;
    }

    // Spread wings, tail and feet, head and crown.
    private static void Eagle(Facets f, Haube h, System.Func<float, float, float, Vector3> at)
    {
        float s = h.Eagle;
        foreach (int side in Sides)
        {
            // Each wing: its arm up and out, seven feathers hanging from it, longest in the middle.
            f.Sweep(h.Emblem, 6, 0.8f, Vector3.forward, false, (at(side * 0.004f, 0.036f, 0.0045f), 0.0032f * s, 0.0026f), (at(side * 0.016f, 0.045f, 0.0045f), 0.0038f * s, 0.0028f), (at(side * 0.03f, 0.0505f, 0.0045f), 0.0032f * s, 0.0026f), (at(side * 0.043f, 0.0515f, 0.0045f), 0.0016f * s, 0.0016f));
            for (int i = 0; i < 7; i++)
            {
                float t = i / 6f, x = Mathf.Lerp(0.0095f, 0.041f, t), y = Mathf.Lerp(0.04f, 0.0515f, Mathf.Sqrt(t)), fall = Mathf.Lerp(0.019f, 0.034f, Mathf.Sin(Mathf.Lerp(0.2f, 0.85f, t) * Mathf.PI));
                f.Sweep(h.Emblem, 6, 0.7f, Vector3.forward, false, (at(side * x, y, 0.004f), 0.003f * s, 0.0016f), (at(side * (x + 0.002f * t), y - fall * 0.6f, 0.004f), 0.0031f * s, 0.0016f), (at(side * (x + 0.005f * t), y - fall, 0.004f), 0.001f, 0.001f));
            }

            f.Sweep(h.Emblem, 5, 0.8f, Vector3.forward, false, (at(side * 0.004f, 0.021f, 0.0045f), 0.002f * s, 0.0016f), (at(side * 0.013f, 0.0125f, 0.0045f), 0.0014f * s, 0.0014f));
            f.Sweep(h.Emblem, 5, 0.8f, Vector3.forward, false, (at(side * 0.0015f, 0.02f, 0.0045f), 0.0026f * s, 0.0016f), (at(side * 0.0055f, 0.007f, 0.0045f), 0.0018f * s, 0.0012f));
        }

        f.Sweep(h.Emblem, 8, 0.8f, Vector3.forward, false, (at(0f, 0.014f, 0.0045f), 0.003f * s, 0.002f), (at(0f, 0.022f, 0.0045f), 0.0062f * s, 0.0036f), (at(0f, 0.034f, 0.0045f), 0.0078f * s, 0.0048f), (at(0f, 0.046f, 0.0045f), 0.0044f * s, 0.004f), (at(0f, 0.053f, 0.0045f), 0.0042f * s, 0.0042f), (at(0f, 0.0575f, 0.0045f), 0.002f * s, 0.0022f));
        f.Lathe(BlackLeather, at(0f, 0.034f, 0.0085f), Vector3.forward, 10, (0f, 0.0058f * s), (0.002f, 0.005f * s), (0.0024f, 0f));
        for (int i = -1; i <= 1; i++) f.Ball(h.Emblem, at(i * 0.0036f, 0.061f, 0.005f), 0.0024f * s, 7, 4);

        // From afar its feathers run into one another.
        f.OnlyAfar(g =>
        {
            g.Sweep(h.Emblem, 4, 1f, Vector3.forward, false, (at(0f, 0.008f, 0.007f), 0.005f * s, 0.003f), (at(0f, 0.032f, 0.008f), 0.0085f * s, 0.004f), (at(0f, 0.058f, 0.007f), 0.004f * s, 0.003f));
            foreach (int side in Sides) g.Sweep(h.Emblem, 4, 1f, Vector3.up, false, (at(side * 0.004f, 0.034f, 0.0065f), 0.003f, 0.008f * s), (at(side * 0.022f, 0.034f, 0.0065f), 0.003f, 0.014f * s), (at(side * 0.043f, 0.037f, 0.0065f), 0.003f, 0.013f * s));
        });
    }

    // officer-caps.png: OfficerHelmets by number, before and from his side.
    public static void OfficerHelmetsFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Officer's helmets]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(34f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        SoldierKit.Item[] before = kit.sides[1].elites, own = before.Where(e => e.elite == EliteKind.Infiltrator && e.name != "Officer Helmet" && e.name != "Beanie").ToArray();

        Object.DestroyImmediate(Soldier.Spawn(CentralSoldier, controller, avatar, log).root);
        GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(CentralSoldier));
        rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(s => s.name.Contains("LOD0")).rootBone;
        while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
        Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
        animator.avatar = avatar;
        var b = new Figure(rest, animator, kit.sides[1], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);
        var looks = new List<SoldierKit.Item>();

        for (int look = 0; look < OfficerHelmets.Length; look++)
        {
            Facets shape = OfficerHelmet(b, look);
            log.AppendFormat("  {0} {1}: {2} triangles\n", look + 1, OfficerHelmets[look], shape.Triangles);
            GameObject shown = shape.In(b.helmet.worldToLocalMatrix).Show("Officer Helmet");
            shown.transform.position = Vector3.down * 500f;
            looks.Add(new SoldierKit.Item { name = "Officer Helmet", prefab = shown, elite = EliteKind.Infiltrator, bone = HumanBodyBones.Head, place = SoldierKit.Place.ForHelmet });
        }

        b.Undress(0);
        Object.DestroyImmediate(rest);
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        (Vector3 from, float at)[] views = { (new Vector3(0.3f, 1.74f, 0.82f), 1.67f), (new Vector3(-0.72f, 1.82f, -0.42f), 1.67f), (new Vector3(1.1f, 1.5f, 3.1f), 1.0f) };

        for (int row = 0; row < views.Length; row++)
        for (int i = 0; i < looks.Count; i++)
        {
            kit.sides[1].elites = own.Append(looks[i]).ToArray();
            Soldier man = Soldier.Spawn(CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierLooks his = SoldierLookRules.Get(PlayerClass.Officer, 7, false);
            his.Mud = 0.2f;
            SoldierKit.Dress(man.root, man.animator, helmet, Team.CentralPowers, his, man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.CentralPowers, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.CentralPowers, EliteKind.Infiltrator, man.driver);
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, row * 70f), from = views[row].from, aim = Vector3.up * views[row].at;
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + aim)));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "officer-caps", looks.Count, shots.ToArray());
        Sheet("Builds/soldier-shots", "officer-caps", looks.Count, shots.ToArray());
        shots.Clear();

        // officer-beanie.png: the one in the game; then with the helmet shot off, twice; masked.
        kit.sides[1].elites = own.Append(looks[OfficerHelmetLook]).ToArray();
        for (int i = 0; i < 6; i++)
        {
            bool off = i == 2 || i == 3, masked = i > 3;
            Soldier man = Soldier.Spawn(CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, Team.CentralPowers, SoldierLookRules.Get(PlayerClass.Officer, 7, false), man.driver);
            SoldierKit.FitMask(man.root, helmet, Team.CentralPowers, man.root, () => masked);
            SoldierKit.DressElite(man.root, man.animator, helmet, Team.CentralPowers, EliteKind.Infiltrator, man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(masked);
            face.Settle();
            if (off) helmet.gameObject.SetActive(false);
            foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
            Vector3 at = new Vector3(i * 40f, 0f, 300f + i * 30f), from = i % 2 == 0 ? new Vector3(0.3f, 1.7f, 0.72f) : new Vector3(-0.68f, 1.76f, -0.1f), aim = new Vector3(0f, 1.66f, i % 2 == 0 ? 0f : 0.13f);
            shots.Add((() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + aim)));
        }

        Sheet("Builds/soldier-shots", "officer-beanie", 3, shots.ToArray());
        Sheet("Builds/soldier-shots", "officer-beanie", 3, shots.ToArray());
        kit.sides[1].elites = before;
        Debug.Log(log.ToString());
        Finished();
    }
}
