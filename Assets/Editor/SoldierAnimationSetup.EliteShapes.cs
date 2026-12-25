using System.Linq;
using UnityEditor;
using UnityEngine;

// How the elites' guns look: Battlefield 1's, most of them (the user's wish), drawn after its
// pictures and photographs of the real ones, part by part. The British in walnut, the Germans in
// dark steel (his too). Their paint is in GunPaint.cs.
public static partial class SoldierAnimationSetup
{
    // ---- What several of them have ----

    private static void Heads(Facets f, float x, params (float z, float y, float radius)[] at)
    {
        foreach ((float z, float y, float radius) in at) f.Screw(Worn, new Vector3(x, y, z), Vector3.right * Mathf.Sign(x), radius, z * 700f + y * 900f);
    }

    private static void HeadsBoth(Facets f, float x, params (float z, float y, float radius)[] at)
    {
        foreach (int side in Sides) Heads(f, side * x, at);
    }

    // What the sling goes through.
    private static void SlingLoop(Facets f, Vector3 at, float size = 0.011f)
    {
        f.Turned(Iron, at + new Vector3(0f, -0.0015f, 0f), new Vector3(0.012f, 0.005f, 0.02f), Quaternion.identity, 0.0014f);
        f.Lathe(Worn, at + new Vector3(-0.0055f, -0.0065f, 0f), Vector3.right, 10, (0f, 0.0028f), (0.0008f, 0.0036f), (0.0102f, 0.0036f), (0.011f, 0.0028f));
        f.Sweep(Worn, 8, 1f, Vector3.right, true, new[] { (-1f, 0f), (-1f, -0.9f), (-0.72f, -1.2f), (0.72f, -1.2f), (1f, -0.9f), (1f, 0f) }.Select(p => (at + new Vector3(p.Item1 * size, -0.0065f + p.Item2 * size, 0f), 0.0014f, 0.0014f)).ToArray());
    }

    // The plate on the end of a wooden stock: as the stock ends there, drawn a little round.
    private static void ButtPlate(Facets f, Color colour, float back, float y, float wide, float high)
    {
        f.Stock(colour, 20, 0.62f, (back - 0.0072f, y, wide - 0.0042f, high - 0.005f), (back - 0.0055f, y, wide - 0.0012f, high - 0.0015f), (back - 0.003f, y, wide + 0.0004f, high + 0.0004f), (back + 0.0018f, y, wide + 0.0006f, high + 0.0006f));
        f.Turned(colour, new Vector3(0f, y + high + 0.0008f, back + 0.012f), new Vector3(0.015f, 0.0028f, 0.03f), Quaternion.Euler(-3f, 0f, 0f), 0.0012f);
        f.Screw(Worn, new Vector3(0f, y + high + 0.0024f, back + 0.02f), Vector3.up, 0.0034f, 20f);
        foreach (float at in new[] { 0.55f, -0.6f }) f.Screw(Worn, new Vector3(0f, y + high * at, back - 0.0074f), Vector3.back, 0.0052f, at * 90f);
        f.Turned(Iron, new Vector3(0f, y + high * 0.05f, back - 0.0074f), new Vector3(0.017f, 0.034f, 0.002f), Quaternion.identity, 0.0008f);
    }

    // A round of metal let into the side of the wood.
    private static void Disc(Facets f, float x, float y, float z, float radius)
    {
        Vector3 way = Vector3.right * Mathf.Sign(x);
        f.Lathe(Brass, new Vector3(x, y, z) - way * 0.003f, way, 20, (0f, radius), (0.0034f, radius), (0.0042f, radius * 0.92f));
        f.Screw(Worn, new Vector3(x, y, z) + way * 0.0014f, way, radius * 0.26f, 40f);
    }

    // A trigger guard: a flat band drawn round through these (height, length).
    private static void Guard(Facets f, Color colour, float wide, params (float y, float z)[] through) =>
        f.Sweep(colour, 8, 0.5f, Vector3.right, false, Facets.Curve(through.Select(p => new Vector3(0f, p.y, p.z)).ToArray(), 4).Select(p => (p, 0.0018f, wide * 0.5f)).ToArray());

    // Round the trigger of the MP 18, which three of them have, with the plate it is screwed to.
    private static void RifleGuard(Facets f)
    {
        Guard(f, Iron, 0.013f, (-0.0225f, -0.03f), (-0.034f, -0.0375f), (-0.05f, -0.0405f), (-0.063f, -0.0525f), (-0.0668f, -0.07f), (-0.06f, -0.087f), (-0.046f, -0.0955f), (-0.036f, -0.106f));
        f.Turned(Iron, new Vector3(0f, -0.0275f, -0.013f), new Vector3(0.015f, 0.0035f, 0.044f), Quaternion.Euler(0.5f, 0f, 0f), 0.0014f);
        f.Screw(Worn, new Vector3(0f, -0.0292f, 0.0f), Vector3.down, 0.0036f, 25f);
    }

    // A front sight between two ears, and a notch; both up to `top`.
    private static void FrontSight(Facets f, float x, float from, float top, float z)
    {
        f.Turned(Iron, new Vector3(x, from + 0.003f, z), new Vector3(0.0178f, 0.0075f, 0.02f), Quaternion.identity, 0.0016f);
        f.Cut(Worn, x - 0.0013f, x + 0.0013f, 0.0003f, (z - 0.0065f, from + 0.004f), (z - 0.0028f, top), (z + 0.003f, top), (z + 0.0068f, from + 0.004f));

        foreach (int side in Sides)
        {
            float near = x + side * 0.0068f, far = x + side * 0.0088f;
            f.Cut(Iron, Mathf.Min(near, far), Mathf.Max(near, far), 0.0006f, (z - 0.0088f, from + 0.005f), (z - 0.0064f, Mathf.Lerp(from, top, 0.62f)), (z - 0.0058f, top - 0.0012f), (z - 0.0038f, top + 0.0012f), (z + 0.0038f, top + 0.0012f), (z + 0.0058f, top - 0.0012f), (z + 0.0064f, Mathf.Lerp(from, top, 0.62f)), (z + 0.0088f, from + 0.005f));
            f.Screw(Worn, new Vector3(x + side * 0.0089f, from + 0.0035f, z), Vector3.right * side, 0.0022f, 30f);
        }
    }

    private static void Notch(Facets f, float x, float top, float z, float high = 0.007f, float wide = 0.0052f)
    {
        foreach (int side in Sides) f.Turned(Iron, new Vector3(x + side * (wide * 0.5f + 0.002f), top + 0.001f - high * 0.5f, z), new Vector3(wide, high, 0.0032f), Quaternion.identity, 0.0006f);
    }

    // A drum lying along the barrel: pressed ribs round it and on its ends, a key to wind it.
    private static void Drum(Facets m, Vector3 from, float round, float deep, params float[] ribs)
    {
        m.Lathe(Steel, from, Vector3.forward, 28, (-0.0006f, round * 0.28f), (0.0012f, round * 0.33f), (0.0012f, round * 0.85f), (0.0002f, round * 0.88f), (0.0002f, round * 0.95f), (0.0032f, round), (deep - 0.0032f, round),
            (deep - 0.0002f, round * 0.95f), (deep - 0.0002f, round * 0.88f), (deep - 0.0012f, round * 0.85f), (deep - 0.0012f, round * 0.33f), (deep + 0.0006f, round * 0.28f));
        foreach (float at in ribs) m.Lathe(Steel, from + Vector3.forward * (deep * at - 0.0032f), Vector3.forward, 28, (0f, round * 0.995f), (0.0016f, round + 0.0017f), (0.0048f, round + 0.0017f), (0.0064f, round * 0.995f));

        for (int i = 0; i < 6; i++)
        foreach (float z in new[] { 0.0008f, deep - 0.0008f })
        {
            Quaternion turn = Quaternion.Euler(0f, 0f, i * 60f + 30f);
            m.Turned(Steel, from + turn * Vector3.up * (round * 0.6f) + Vector3.forward * z, new Vector3(round * 0.13f, round * 0.4f, 0.0026f), turn, 0.001f);
        }

        m.Lathe(Worn, from + Vector3.forward * 0.001f, Vector3.back, 16, (0f, round * 0.2f), (0.003f, round * 0.2f), (0.0042f, round * 0.17f), (0.0042f, round * 0.09f), (0.0085f, round * 0.09f));
        m.Turned(Worn, from + new Vector3(0f, 0f, -0.0072f), new Vector3(round * 0.62f, round * 0.15f, 0.003f), Quaternion.Euler(0f, 0f, 24f), 0.0011f);
        m.Turned(Iron, from + new Vector3(round * 0.72f, round * 0.72f, deep * 0.5f), new Vector3(0.012f, 0.005f, 0.024f), Quaternion.Euler(0f, 0f, -45f), 0.0014f);
    }

    // The bolt's handle at the right side, with its slot; it goes back by `far`.
    private static void BoltKnob(Facets f, Vector3 at, float far = 0.05f, float deep = 0.003f)
    {
        f.Opening(Iron, new Vector3(at.x, at.y, at.z - far * 0.5f), deep, 0.0072f, far + 0.012f);
        Facets b = f.Part("Bolt");
        b.Turned(Worn, at + new Vector3(0.0012f, 0f, 0f), new Vector3(0.0036f, 0.0066f, 0.016f), Quaternion.identity, 0.0008f);
        b.Lathe(Worn, at, Vector3.right, 16, (0f, 0.0038f), (0.012f, 0.0034f), (0.0126f, 0.0052f), (0.014f, 0.0068f), (0.0195f, 0.0074f), (0.0245f, 0.0066f), (0.0262f, 0.005f), (0.0264f, 0.0024f));
    }

    // A pistol's long magazine, out of the grip from there: one sees the rounds in it.
    // So much of it is up in the grip (m).
    private const float PistolMagazineIn = 0.098f;

    private static void PistolMagazine(Facets f, Vector3 from, float leaning, float wide, float deep)
    {
        Facets m = f.Part("Mag");
        Quaternion lean = Quaternion.Euler(leaning, 0f, 0f);
        Vector3 On(float down, float x = 0f, float ahead = 0f) => from + new Vector3(x, 0f, 0f) + lean * new Vector3(0f, -down, ahead);
        // As long as the grip too: all of it is seen when it comes out. Open at the top, with the
        // first round between its lips.
        const float top = -PistolMagazineIn, bottom = 0.078f;
        m.Turned(Steel, On((top + bottom) * 0.5f), new Vector3(wide, bottom - top, deep), lean, 0.0022f);
        m.Turned(Dark, On(top - 0.0002f), new Vector3(wide - 0.0034f, 0.0006f, deep - 0.004f), lean, 0f);
        foreach (int side in Sides) m.Turned(Worn, On(top - 0.0022f, side * (wide * 0.5f - 0.0013f), -deep * 0.14f), new Vector3(0.0018f, 0.0062f, deep * 0.62f), lean * Quaternion.Euler(0f, 0f, side * 14f), 0.0006f);
        m.Lathe(Brass, On(top - 0.0034f, 0f, -deep * 0.44f), lean * new Vector3(0f, 0.1f, 1f).normalized, 14, (0f, 0.0036f), (0.0006f, 0.0046f), (0.0016f, 0.0046f), (0.0022f, 0.004f), (0.003f, 0.0045f), (deep * 0.52f, 0.0044f));
        m.Lathe(Worn, On(top - 0.0034f, 0f, -deep * 0.44f) + lean * new Vector3(0f, 0.1f, 1f).normalized * deep * 0.52f, lean * new Vector3(0f, 0.1f, 1f).normalized, 14, (0f, 0.0041f), (deep * 0.16f, 0.0036f), (deep * 0.27f, 0.0022f), (deep * 0.31f, 0f));

        // Where it goes in: dark while it is out.
        f.Turned(Dark, On(0.0036f), new Vector3(wide - 0.0012f, 0.0012f, deep - 0.0012f), lean, 0f);
        m.Turned(Iron, On(0.0795f), new Vector3(wide + 0.0034f, 0.0062f, deep + 0.0044f), lean, 0.0018f);
        m.Turned(Iron, On(0.0725f), new Vector3(wide + 0.0016f, 0.0035f, deep + 0.0018f), lean, 0.001f);

        foreach (int side in Sides)
        {
            Vector3 way = Vector3.right * side;
            m.Turned(Steel, On(-0.012f, side * wide * 0.5f, -deep * 0.27f), new Vector3(0.0018f, 0.157f, 0.0034f), lean, 0.0007f);

            for (int i = -8; i < 5; i++)
            {
                m.Lathe(Iron, On(0.0175f + i * 0.0116f, side * (wide * 0.5f - 0.0008f), 0.004f), way, 12, (0f, 0.0031f), (0.0011f, 0.0031f), (0.0014f, 0.0026f));
                m.Lathe(Brass, On(0.0175f + i * 0.0116f, side * (wide * 0.5f - 0.0008f), 0.004f), way, 10, (0f, 0.0021f), (0.0016f, 0.002f));
            }
        }
    }

    // ---- The Officers' silencers ----

    // Maxim's of 1909 (the user wanted one on both): a smooth tube that hangs a little below the
    // bore, so that one still sees over it, with a knurled collar behind and a cap in front.
    // from: where it begins on the barrel, on the bore.
    private const float SilencerLong = 0.138f;

    private static void Silencer(Facets f, Vector3 from, float barrel)
    {
        const float round = 0.0158f;
        Vector3 axis = from + new Vector3(0f, -0.0042f, 0.0105f);
        f.Lathe(Worn, from, Vector3.forward, 24, (0f, barrel + 0.0004f), (0f, 0.0102f), (0.0012f, 0.0112f), (0.0085f, 0.0112f), (0.0098f, 0.0102f), (0.0112f, 0.0102f));
        for (int i = 0; i < 22; i++) f.Turned(Steel, from + Quaternion.Euler(0f, 0f, i * 360f / 22f) * Vector3.up * 0.0111f + Vector3.forward * 0.0048f, new Vector3(0.0017f, 0.0011f, 0.0066f), Quaternion.Euler(0f, 0f, i * 360f / 22f), 0f);
        f.Lathe(Steel, axis, Vector3.forward, 28, (0f, 0.0062f), (0.0002f, round - 0.0022f), (0.0024f, round), (0.0086f, round), (0.0092f, round - 0.0005f), (0.0102f, round - 0.0005f), (0.0108f, round), (0.1108f, round), (0.1114f, round - 0.0005f), (0.1124f, round - 0.0005f), (0.113f, round),
            (0.1212f, round), (0.1245f, round - 0.0014f), (0.1262f, round - 0.0042f), (0.1264f, 0.0052f));
        // Seams, a dent, what is struck into it, and the hole in the front, above its middle.
        foreach (float z in new[] { 0.0097f, 0.1119f }) f.Ring(Dark, axis + Vector3.forward * z, Vector3.forward, round - 0.0005f, 0.0004f, 28, 4);
        foreach (int side in Sides) for (int i = 0; i < 5; i++) f.Turned(Dark, axis + new Vector3(side * (round - 0.0001f), 0.0016f, 0.03f + i * 0.0034f), new Vector3(0.0005f, 0.0024f, 0.0006f), Quaternion.identity, 0f);
        f.Screw(Worn, axis + new Vector3(0f, -round + 0.0002f, 0.106f), Vector3.down, 0.0022f, 40f);
        foreach (int side in Sides) f.Rivet(Dark, axis + new Vector3(side * 0.0092f, -0.0012f, 0.1258f), Vector3.forward, 0.0017f);
        f.Lathe(Worn, new Vector3(from.x, from.y, axis.z + 0.1256f), Vector3.forward, 16, (0f, 0.0066f), (0.0014f, 0.0062f), (0.002f, 0.0052f));
        f.Lathe(Dark, new Vector3(from.x, from.y, axis.z + 0.1277f), Vector3.forward, 14, (0f, 0.0047f), (0.0002f, 0f));
    }

    // ---- The British bayonet ----

    // The sword bayonet of 1907 on every British gun, in place of the packs' broad dagger with its
    // brass and beads (the user: "just stop using" it): a long straight blade, blued, with a groove
    // almost to the point, a plain guard, walnut on the grip. The same place and way as the thin
    // one's: the guard at the middle, the blade ahead, the barrel above it.
    private const string BritishBayonetPath = EquipmentFolder + "/Bayonet1907.prefab";

    private static GameObject BritishBayonet(bool anew = false)
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(BritishBayonetPath);
        if (made != null && !anew) return made;
        var f = new Facets { fine = true };
        const float tip = 0.385f;

        // The blade: a flat back, thicker there than at the edge, which runs up to the point.
        foreach (int side in Sides)
        {
            Vector3 P(float x, float y, float z) => new Vector3(side * x, y, z);
            const float back = 0.0086f, edge = -0.0096f;
            void Quad(Color c, Vector3 a, Vector3 b, Vector3 d, Vector3 e) => f.Face(c, Vector3.right * side, a, b, d, e);
            float to = tip - 0.062f;
            Quad(Steel, P(0.0031f, back, 0.004f), P(0.0027f, back, to), P(0.0027f, 0.0062f, to), P(0.0031f, 0.0062f, 0.004f));
            Quad(Steel, P(0.0031f, -0.0018f, 0.004f), P(0.0026f, -0.0018f, to), P(0.0024f, -0.0046f, to), P(0.0029f, -0.0046f, 0.004f));
            // Ground bright along the edge.
            Quad(Worn, P(0.0029f, -0.0046f, 0.004f), P(0.0024f, -0.0046f, to), P(0.0003f, edge, to), P(0.0003f, edge, 0.004f));
            // The groove between them, open at the guard, run out before the point.
            Quad(Iron, P(0.0031f, 0.0062f, 0.004f), P(0.0027f, 0.0062f, to), P(0.0012f, 0.0044f, to - 0.012f), P(0.0012f, 0.0044f, 0.004f));
            Quad(Dark, P(0.0012f, 0.0044f, 0.004f), P(0.0012f, 0.0044f, to - 0.012f), P(0.0012f, 0f, to - 0.012f), P(0.0012f, 0f, 0.004f));
            Quad(Iron, P(0.0012f, 0f, 0.004f), P(0.0012f, 0f, to - 0.012f), P(0.0026f, -0.0018f, to), P(0.0031f, -0.0018f, 0.004f));
            Quad(Iron, P(0.0012f, 0.0044f, to - 0.012f), P(0.0027f, 0.0062f, to), P(0.0026f, -0.0018f, to), P(0.0012f, 0f, to - 0.012f));
            // Up to the point.
            Quad(Steel, P(0.0027f, back, to), P(0.0004f, 0.0068f, tip), P(0.0004f, 0.0068f, tip), P(0.0024f, -0.0046f, to));
            Quad(Worn, P(0.0024f, -0.0046f, to), P(0.0004f, 0.0068f, tip), P(0.0003f, -0.0022f, tip - 0.021f), P(0.0003f, edge, to));
        }

        f.Face(Worn, Vector3.up, new Vector3(-0.0031f, 0.0086f, 0.004f), new Vector3(0.0031f, 0.0086f, 0.004f), new Vector3(0.0027f, 0.0086f, tip - 0.062f), new Vector3(-0.0027f, 0.0086f, tip - 0.062f));
        f.Face(Worn, Vector3.up, new Vector3(-0.0027f, 0.0086f, tip - 0.062f), new Vector3(0.0027f, 0.0086f, tip - 0.062f), new Vector3(0.0004f, 0.0068f, tip), new Vector3(-0.0004f, 0.0068f, tip));

        // Guard, straight, with the collar of the blade and the ring for the muzzle on top.
        f.Cut(Steel, -0.0058f, 0.0058f, 0.0015f, (-0.0034f, 0.0152f), (0.0036f, 0.0152f), (0.0036f, -0.0195f), (0.0018f, -0.0215f), (-0.0016f, -0.0215f), (-0.0034f, -0.0195f));
        f.Turned(Steel, new Vector3(0f, -0.0005f, 0.0062f), new Vector3(0.0088f, 0.0225f, 0.0062f), Quaternion.identity, 0.0016f);
        f.Lathe(Steel, new Vector3(0f, 0.0222f, -0.0035f), Vector3.forward, 24, (0f, 0.0098f), (0f, 0.0125f), (0.0012f, 0.0134f), (0.0058f, 0.0134f), (0.007f, 0.0125f), (0.007f, 0.0098f), (0f, 0.0098f));
        f.Rivet(Worn, new Vector3(0f, -0.017f, 0.0036f), Vector3.forward, 0.0016f);

        // The tang between two plates of walnut, swelling towards the pommel.
        f.Turned(Iron, new Vector3(0f, -0.0008f, -0.051f), new Vector3(0.0052f, 0.0214f, 0.096f), Quaternion.identity, 0.0012f);

        foreach (int side in Sides)
        {
            (float a, float b) = side < 0 ? (-0.0098f, -0.0025f) : (0.0025f, 0.0098f);
            f.Cut(Walnut, a, b, 0.0029f, Facets.Drawn(3, (-0.0045f, 0.0096f), (-0.03f, 0.0089f), (-0.058f, 0.0092f), (-0.0905f, 0.0104f), (-0.0905f, -0.0132f), (-0.074f, -0.0126f), (-0.052f, -0.0108f), (-0.03f, -0.0106f), (-0.0045f, -0.0114f)));
            foreach (float z in new[] { -0.024f, -0.066f })
            {
                f.Lathe(Iron, new Vector3(side * 0.0089f, -0.0008f, z), Vector3.right * side, 16, (0f, 0.0046f), (0.0011f, 0.0046f), (0.0014f, 0.0039f));
                f.Screw(Worn, new Vector3(side * 0.0101f, -0.0008f, z), Vector3.right * side, 0.0031f, z * 900f);
            }
        }

        // Pommel: the slot for the lug, the catch and its spring, the hole that lets the mud out.
        f.Cut(Steel, -0.0092f, 0.0092f, 0.0026f, Facets.Drawn(2, (-0.0895f, 0.0118f), (-0.1155f, 0.0118f), (-0.121f, 0.0062f), (-0.1215f, -0.007f), (-0.1165f, -0.015f), (-0.1035f, -0.0162f), (-0.0895f, -0.0142f)));
        f.Turned(Dark, new Vector3(0f, 0.0116f, -0.106f), new Vector3(0.0056f, 0.0008f, 0.026f), Quaternion.identity, 0f);
        f.Lathe(Worn, new Vector3(-0.0096f, 0.0042f, -0.1125f), Vector3.right, 14, (0f, 0.0028f), (0.001f, 0.0038f), (0.018f, 0.0038f), (0.0192f, 0.0028f));
        foreach (int side in Sides) f.Lathe(Dark, new Vector3(side * 0.0092f, -0.0078f, -0.1055f), Vector3.right * side, 12, (0f, 0.0024f), (0.0003f, 0.0024f), (0.0003f, 0f));
        return SaveForAfar("Bayonet1907", BritishBayonetPath, f, Matrix4x4.identity);
    }

    // ---- Bayonets of the two Trench Raiders ----

    // Thin ones (the user's wish), a quarter larger than they were at first (BladeBy, his wish too). Under the barrel, their guard at the middle, the barrel so much
    // higher; the point ahead. The British is a sword bayonet with walnut on its grip, the
    // German's quill-backed and all steel.
    private const float BladeBy = 1.25f;

    private static void ThinBayonet(Facets f, bool british, float barrel)
    {
        barrel /= BladeBy; // the ring stays round the barrel
        float tip = british ? 0.315f : 0.29f, high = british ? 0.0082f : 0.0072f;

        // Blade: straight back, the edge runs up to the point; a groove along it, or a stiff back.
        f.Cut(Worn, -0.0021f, 0.0021f, 0.0013f, Facets.Drawn(1, (0.004f, high * 0.5f), (tip - 0.05f, high * 0.5f), (tip - 0.012f, high * 0.36f), (tip, 0f), (tip - 0.02f, -high * 0.42f), (tip - 0.05f, -high * 0.62f), (0.004f, -high * 0.62f)));

        if (british) foreach (int side in Sides) f.Turned(Steel, new Vector3(side * 0.0021f, high * 0.08f, 0.115f), new Vector3(0.0007f, high * 0.3f, 0.19f), Quaternion.identity, 0.0002f);
        else f.Turned(Worn, new Vector3(0f, high * 0.5f, 0.125f), new Vector3(0.0056f, 0.0026f, 0.235f), Quaternion.identity, 0.0009f);

        // Guard with a collar for the blade and a ring round the barrel's end.
        f.Cut(Steel, -0.0052f, 0.0052f, 0.0014f, Facets.Drawn(2, (-0.0028f, 0.0125f), (0.0032f, 0.0125f), (0.0035f, -0.0085f), (0.0062f, -0.0135f), (0.0035f, -0.0165f), (-0.0012f, -0.0145f), (-0.0028f, -0.0085f)));
        f.Turned(Steel, new Vector3(0f, -0.0004f, 0.0055f), new Vector3(0.0066f, high + 0.0052f, 0.0065f), Quaternion.identity, 0.0015f);
        f.Turned(Steel, new Vector3(0f, 0.0135f, 0f), new Vector3(0.0085f, 0.0085f, 0.0062f), Quaternion.identity, 0.0015f);
        f.Ring(Steel, new Vector3(0f, barrel, 0f), Vector3.forward, 0.0185f / BladeBy, 0.0021f, 24, 8);

        // Grip: two plates with their screws on the tang, a head with its catch.
        Color plates = british ? Walnut : Ebony;
        f.Turned(Iron, new Vector3(0f, -0.0005f, -0.05f), new Vector3(0.0046f, 0.0165f, 0.095f), Quaternion.identity, 0.0012f);

        foreach (int side in Sides)
        {
            (float a, float b) = side < 0 ? (-0.0078f, -0.0022f) : (0.0022f, 0.0078f);
            f.Cut(plates, a, b, 0.0021f, Facets.Drawn(2, (-0.0045f, 0.0072f), (-0.05f, 0.0066f), (-0.0885f, 0.0072f), (-0.0885f, -0.0092f), (-0.066f, -0.0082f), (-0.045f, -0.0098f), (-0.022f, -0.0078f), (-0.0045f, -0.009f)));
            foreach (float z in new[] { -0.026f, -0.066f }) f.Screw(Worn, new Vector3(side * 0.0076f, -0.001f, z), Vector3.right * side, 0.0031f, z * 900f);
            if (!british) for (int i = 0; i < 7; i++) f.Turned(Dark, new Vector3(side * 0.0078f, -0.001f, -0.036f - i * 0.0033f), new Vector3(0.0006f, 0.0115f, 0.0009f), Quaternion.Euler(24f, 0f, 0f), 0f);
        }

        f.Cut(Steel, -0.0074f, 0.0074f, 0.0022f, Facets.Drawn(2, (-0.0875f, 0.0092f), (-0.104f, 0.0088f), (-0.1085f, 0.0035f), (-0.1085f, -0.0065f), (-0.1035f, -0.0118f), (-0.0925f, -0.0112f), (-0.0875f, -0.0092f)));
        f.Lathe(Worn, new Vector3(-0.0076f, -0.0008f, -0.0985f), Vector3.right, 12, (0f, 0.0026f), (0.0009f, 0.0034f), (0.0145f, 0.0034f), (0.0152f, 0.0026f));
        f.Turned(Iron, new Vector3(0f, 0.0105f, -0.0955f), new Vector3(0.0058f, 0.0045f, 0.017f), Quaternion.identity, 0.0012f);
    }

    // ---- Assault: the Howell ----

    // Curved like the Bren's, which the Charlton could take.
    private static void CurvedMagazine(Facets f, float z)
    {
        const float bend = 0.36f;
        float middle = z + bend;
        Vector3 On(float degrees, float r = bend) => new Vector3(0f, -r * Mathf.Sin(degrees * Mathf.Deg2Rad), middle - r * Mathf.Cos(degrees * Mathf.Deg2Rad));
        Facets m = f.Part("Mag");
        m.Sweep(Steel, 16, 0.36f, Vector3.forward, false, Enumerable.Range(0, 13).Select(i => (On(-3f + i * 3.24f), 0.0172f, 0.0385f)).ToArray());
        m.Turned(Iron, On(36.4f), new Vector3(0.041f, 0.0075f, 0.086f), Quaternion.Euler(-36.4f, 0f, 0f), 0.0022f);
        m.Turned(Iron, On(34.9f), new Vector3(0.0375f, 0.004f, 0.0805f), Quaternion.Euler(-34.9f, 0f, 0f), 0.0012f);

        foreach (int side in Sides)
        {
            foreach (float r in new[] { bend - 0.0225f, bend - 0.0075f, bend + 0.0075f, bend + 0.0225f })
                m.Sweep(Steel, 8, 0.6f, Vector3.right, false, Enumerable.Range(0, 9).Select(i => (On(4.5f + i * 3.4f, r) + Vector3.right * side * 0.0166f, 0.0026f, 0.0021f)).ToArray());
            // Spots where it is welded, and what it hangs by.
            foreach (float at in new[] { 6f, 18f, 30f }) m.Rivet(Worn, On(at, bend + 0.0335f) + Vector3.right * side * 0.0155f, Vector3.right * side, 0.0017f);
        }

        m.Turned(Iron, On(1.5f, bend + 0.0405f), new Vector3(0.012f, 0.014f, 0.006f), Quaternion.identity, 0.0014f);
    }

    // What a Lee-Enfield needs to go on firing. The Howell's: a curved cam that works the bolt
    // (its gas tube along the right side is gone, the user's wish). The Charlton's (his wish: "more of a Charlton shape"): a
    // plate over the left side, fins on the barrel, a grip for the left hand, a bipod and a large
    // piece at the muzzle.
    private static void HowellParts(Facets f)
    {
        const float bore = 0.056f;

        // Well of the magazine, and the grip behind the trigger.
        f.Turned(Steel, new Vector3(0f, 0.002f, 0.106f), new Vector3(0.0465f, 0.014f, 0.092f), Quaternion.identity, 0.003f);
        f.Turned(Iron, new Vector3(0f, -0.0055f, 0.106f), new Vector3(0.0495f, 0.005f, 0.0955f), Quaternion.identity, 0.0018f);
        HeadsBoth(f, 0.0236f, (0.07f, 0.0035f, 0.003f), (0.142f, 0.0035f, 0.003f));
        f.Sweep(Walnut, 18, 0.7f, Vector3.forward, false, (new Vector3(0f, 0.004f, -0.05f), 0.0205f, 0.031f), (new Vector3(0f, -0.01f, -0.0542f), 0.0198f, 0.0286f), (new Vector3(0f, -0.024f, -0.0588f), 0.0194f, 0.0262f), (new Vector3(0f, -0.04f, -0.0655f), 0.0194f, 0.0248f), (new Vector3(0f, -0.056f, -0.0724f), 0.0197f, 0.0244f),
            (new Vector3(0f, -0.072f, -0.0792f), 0.0203f, 0.0249f), (new Vector3(0f, -0.088f, -0.086f), 0.0209f, 0.0259f), (new Vector3(0f, -0.103f, -0.0924f), 0.0213f, 0.0267f), (new Vector3(0f, -0.112f, -0.0962f), 0.0205f, 0.0258f), (new Vector3(0f, -0.1165f, -0.098f), 0.0172f, 0.0222f));
        f.Turned(Iron, new Vector3(0f, -0.1165f, -0.098f), new Vector3(0.027f, 0.0036f, 0.036f), Quaternion.Euler(23f, 0f, 0f), 0.0014f);

        foreach (int side in Sides)
        {
            Disc(f, side * 0.0194f, -0.05f, -0.07f, 0.0068f);
            Vector3 On(float down, float ahead) => new Vector3(side * 0.0202f, -0.064f, -0.0758f) + Quaternion.Euler(23f, 0f, 0f) * new Vector3(0f, -down, ahead);
            f.Chequered(WalnutDark, On(0f, -0.013f), On(0f, 0.013f), On(0.036f, 0.0135f) + Vector3.right * side * 0.0009f, On(0.036f, -0.0135f) + Vector3.right * side * 0.0009f, Vector3.right * side, 7, 9, 0.0011f);
        }

        CurvedMagazine(f, 0.106f);

        // The front of the trigger guard, which went with the old magazine.
        f.Sweep(Iron, 8, 0.5f, Vector3.forward, false, (new Vector3(0f, -0.034f, 0.0485f), 0.0074f, 0.0021f), (new Vector3(0f, -0.022f, 0.0522f), 0.0074f, 0.0024f), (new Vector3(0f, -0.011f, 0.0528f), 0.0074f, 0.003f));

        // The plate at the left: a lid on it, a lever, what the armourer stamped.
        f.Cut(Steel, -0.0325f, -0.0245f, 0.0014f, (0.198f, 0.074f), (0.02f, 0.074f), (-0.026f, 0.06f), (-0.03f, 0.05f), (-0.018f, 0.0385f), (0.198f, 0.0385f));
        f.Cut(Iron, -0.0347f, -0.0315f, 0.001f, (0.158f, 0.0695f), (0.076f, 0.0695f), (0.07f, 0.0655f), (0.07f, 0.0495f), (0.076f, 0.0455f), (0.158f, 0.0455f), (0.164f, 0.0495f), (0.164f, 0.0655f));
        f.Opening(Iron, new Vector3(-0.0346f, 0.0625f, 0.117f), 0.0012f, 0.0045f, 0.058f);
        foreach (float at in new[] { 0.0535f, 0.0502f }) f.Turned(Dark, new Vector3(-0.0347f, at, 0.117f), new Vector3(0.0006f, 0.0009f, at > 0.052f ? 0.05f : 0.036f), Quaternion.identity, 0f);
        f.Lathe(Worn, new Vector3(-0.032f, 0.0545f, 0.045f), Vector3.left, 16, (0f, 0.0062f), (0.0022f, 0.0062f), (0.0032f, 0.005f));
        f.Turned(Worn, new Vector3(-0.0346f, 0.0525f, 0.03f), new Vector3(0.0028f, 0.0062f, 0.032f), Quaternion.Euler(-14f, 0f, 0f), 0.001f);
        Heads(f, -0.0325f, (0.185f, 0.0665f, 0.0036f), (0.185f, 0.0465f, 0.0036f), (0.026f, 0.0675f, 0.0032f), (-0.016f, 0.0535f, 0.0036f), (0.055f, 0.0435f, 0.0032f));

        // The same plate at the right, for the cam to run on.
        f.Cut(Steel, 0.0215f, 0.0252f, 0.0012f, (0.198f, 0.074f), (0.02f, 0.074f), (-0.026f, 0.06f), (-0.03f, 0.05f), (-0.018f, 0.0385f), (0.198f, 0.0385f));
        Heads(f, 0.0252f, (0.185f, 0.0665f, 0.0036f), (0.185f, 0.0465f, 0.0036f), (-0.016f, 0.0535f, 0.0036f));

        // What turns and pulls the bolt; it goes back with it.
        Facets c = f.Part("Cam");
        c.Cut(Iron, 0.0252f, 0.0304f, 0.0013f, Facets.Drawn(3, (0.036f, 0.046f), (0.034f, 0.062f), (0.044f, 0.0765f), (0.064f, 0.0848f), (0.085f, 0.0862f), (0.107f, 0.0815f), (0.127f, 0.069f), (0.135f, 0.054f), (0.135f, 0.046f)));
        c.Sweep(Dark, 6, 0.7f, Vector3.right, false, Facets.Curve(new[] { new Vector3(0.0304f, 0.0565f, 0.05f), new Vector3(0.0304f, 0.0665f, 0.06f), new Vector3(0.0304f, 0.0735f, 0.078f), new Vector3(0.0304f, 0.0738f, 0.099f) }, 3).Select(p => (p, 0.004f, 0.0006f)).ToArray());
        c.Lathe(Worn, new Vector3(0.0298f, 0.055f, 0.106f), Vector3.right, 18, (0f, 0.0048f), (0.006f, 0.0044f), (0.0066f, 0.0066f), (0.0082f, 0.0084f), (0.0165f, 0.0089f), (0.0245f, 0.0084f), (0.0272f, 0.0066f), (0.0276f, 0.003f));
        Heads(c, 0.0304f, (0.121f, 0.0555f, 0.0028f));

        // The Lee's wood ends in a steel cap with a loop; from there the barrel with its fins.
        f.Stock(Steel, 20, 0.62f, (0.4325f, 0.0435f, 0.0228f, 0.034f), (0.4345f, 0.0435f, 0.0247f, 0.036f), (0.45f, 0.0435f, 0.0247f, 0.036f), (0.4525f, 0.0435f, 0.0225f, 0.0335f));
        SlingLoop(f, new Vector3(0f, 0.0095f, 0.41f), 0.0125f);
        HeadsBoth(f, 0.0247f, (0.4425f, 0.03f, 0.003f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.445f), Vector3.forward, 20, (0f, 0.0128f), (0.172f, 0.0128f), (0.176f, 0.0106f), (0.43f, 0.0094f));
        for (int i = 0; i < 15; i++) f.Lathe(Steel, new Vector3(0f, bore, 0.4565f + i * 0.0102f), Vector3.forward, 20, (0f, 0.0125f), (0.0004f, 0.0196f), (0.0014f, 0.0208f), (0.0036f, 0.0208f), (0.0046f, 0.0196f), (0.005f, 0.0125f));

        // A collar for the bayonet, where the bipod was (the user's wish).
        f.Lathe(Iron, new Vector3(0f, bore, 0.61f), Vector3.forward, 20, (0f, 0.0165f), (0.002f, 0.0186f), (0.0085f, 0.0186f), (0.0095f, 0.0176f), (0.0165f, 0.0176f), (0.0175f, 0.0186f), (0.024f, 0.0186f), (0.026f, 0.0165f));
        // Muzzle and front sight.
        f.Lathe(Steel, new Vector3(0f, bore, 0.862f), Vector3.forward, 20, (0f, 0.0098f), (0.003f, 0.0162f), (0.0045f, 0.0168f), (0.018f, 0.0168f), (0.0192f, 0.0156f), (0.0215f, 0.0156f), (0.0227f, 0.0168f), (0.084f, 0.0168f), (0.087f, 0.0148f), (0.087f, 0.0078f), (0.06f, 0.006f));
        foreach (int side in Sides) foreach (float z in new[] { 0.9f, 0.9145f, 0.929f }) f.Lathe(Dark, new Vector3(side * 0.0163f, bore + 0.002f, z), Vector3.right * side, 12, (0f, 0.0044f), (0.0008f, 0.0044f));
        f.Turned(Steel, new Vector3(0f, 0.0745f, 0.885f), new Vector3(0.0165f, 0.0085f, 0.024f), Quaternion.identity, 0.0018f);
        FrontSight(f, 0f, 0.0755f, 0.0965f, 0.885f);

        // The left hand's grip, cut for the fingers.
        f.Turned(Steel, new Vector3(0f, 0.0075f, 0.288f), new Vector3(0.034f, 0.007f, 0.082f), Quaternion.identity, 0.0024f);
        foreach (float z in new[] { 0.2555f, 0.3205f }) f.Screw(Worn, new Vector3(0f, 0.0042f, z), Vector3.down, 0.0036f, z * 300f);
        var held = new System.Collections.Generic.List<(Vector3, float, float)> { (new Vector3(0f, 0.007f, 0.288f), 0.0172f, 0.0275f), (new Vector3(0f, -0.002f, 0.2846f), 0.0166f, 0.0236f) };
        for (int i = 0; i <= 24; i++)
        {
            float down = i / 24f, y = Mathf.Lerp(-0.0085f, -0.108f, down), wave = Mathf.Cos(down * Mathf.PI * 2f * 3.5f);
            held.Add((new Vector3(0f, y, Mathf.Lerp(0.2822f, 0.2452f, down) + 0.0011f * wave), 0.0168f + 0.0012f * down + 0.0005f * wave, 0.0207f + 0.0028f * down + 0.0019f * wave));
        }
        held.Add((new Vector3(0f, -0.1155f, 0.2425f), 0.0166f, 0.0222f));
        held.Add((new Vector3(0f, -0.1175f, 0.2418f), 0.0138f, 0.0192f));
        f.Sweep(Walnut, 18, 0.7f, Vector3.forward, false, held.ToArray());
        foreach (int side in Sides) f.Screw(Worn, new Vector3(side * 0.0172f, -0.0195f, 0.278f), Vector3.right * side, 0.004f, 50f);
        f.Screw(Worn, new Vector3(0f, -0.1178f, 0.2418f), Vector3.down, 0.0052f, 15f);
    }

    // ---- Medic: Automatico M1918 and Hellriegel 1915 ----

    // Beretta's: stocked like a carbine, the magazine on top, so that its sights stand to the left.
    // Blued all over, but for the housing of its trigger, the sights and small parts.
    private static Color SturmgewehrSteel(string part, Vector3 at)
    {
        if (part.EndsWith("_Bolt")) return Worn;
        if (part.EndsWith("_Sight") || part.EndsWith("Port")) return Iron;
        if (part.EndsWith("_Barrel")) return at.y > 0.092f && at.z > 0.55f ? Iron : Steel;
        return part.EndsWith("_Receiver") && at.z < 0.083f && at.y < 0.0745f && (at.z > -0.075f || at.y < 0.02f) ? Iron : Steel;
    }

    // What the StG 44 gets on top of the packs' own shape: steel at the butt, chequered grips,
    // screws and pins of bright steel, a lever, a nut at the muzzle, a loop for the sling.
    private static void SturmgewehrParts(Facets f)
    {
        const float bore = 0.0795f;
        ButtPlate(f, Iron, -0.413f, 0.0055f, 0.0182f, 0.0672f);
        SlingLoop(f, new Vector3(0f, 0.0645f, 0.436f), 0.0095f);

        f.Lathe(Iron, new Vector3(0f, bore, 0.7015f), Vector3.forward, 20, (0f, 0.0092f), (0.0012f, 0.0104f), (0.0165f, 0.0104f), (0.0178f, 0.0092f));
        f.Lathe(Dark, new Vector3(0f, bore, 0.7222f), Vector3.forward, 14, (0f, 0.0048f), (0.0012f, 0.0048f));

        HeadsBoth(f, 0.0228f, (-0.1f, 0.045f, 0.0046f));
        HeadsBoth(f, 0.0222f, (-0.033f, 0.0405f, 0.0044f), (0.1065f, -0.006f, 0.0046f));
        HeadsBoth(f, 0.0272f, (0.038f, 0.04f, 0.0046f));
        HeadsBoth(f, 0.0242f, (0.211f, 0.056f, 0.0042f));
        HeadsBoth(f, 0.0202f, (-0.352f, 0.032f, 0.0036f), (-0.352f, -0.022f, 0.0036f));

        // Along the grip and across it, as it leans.
        Vector3 down = new Vector3(0f, -0.852f, -0.525f), ahead = new Vector3(0f, -0.525f, 0.852f);

        foreach (int side in Sides)
        {
            Vector3 On(float along, float across) => new Vector3(side * (0.0217f - Mathf.Max(0f, along) * 0.016f), -0.0465f, -0.066f) + down * along + ahead * across;
            f.Chequered(Ebony, On(-0.034f, -0.0115f), On(-0.034f, 0.0115f), On(0.036f, 0.0115f), On(0.036f, -0.0115f), Vector3.right * side, 14, 6, 0.0011f);
            f.Lathe(Iron, On(0f, 0f) - Vector3.right * side * 0.001f, Vector3.right * side, 16, (0f, 0.0066f), (0.0026f, 0.0066f), (0.0034f, 0.0056f));
            f.Screw(Worn, On(0f, 0f) + Vector3.right * side * 0.0024f, Vector3.right * side, 0.0042f, 30f);
        }

        // At the left: the safety, and the button that lets the magazine go.
        f.Lathe(Worn, new Vector3(-0.0205f, 0.0145f, -0.0055f), Vector3.left, 16, (0f, 0.0062f), (0.0026f, 0.0062f), (0.0036f, 0.005f));
        f.Turned(Worn, new Vector3(-0.0236f, 0.0115f, -0.0195f), new Vector3(0.0026f, 0.0058f, 0.027f), Quaternion.Euler(-11f, 0f, 0f), 0.001f);
        f.Lathe(Worn, new Vector3(-0.0215f, 0.018f, 0.117f), Vector3.left, 16, (0f, 0.0064f), (0.0032f, 0.0064f), (0.0044f, 0.0052f), (0.0046f, 0.003f));
    }

    private static void AutomaticoParts(Facets f)
    {
        const float bore = 0.03f, aside = -0.034f;
        f.Carved(Walnut, 22, 0.62f, (-0.413f, -0.087f, 0.0224f, 0.0595f), (-0.36f, -0.0755f, 0.0232f, 0.0558f), (-0.3f, -0.0575f, 0.0232f, 0.0488f), (-0.25f, -0.0425f, 0.0224f, 0.041f), (-0.218f, -0.0352f, 0.0212f, 0.0312f), (-0.185f, -0.0338f, 0.0198f, 0.0246f), (-0.146f, -0.0275f, 0.0196f, 0.0232f),
            (-0.105f, -0.0115f, 0.0214f, 0.0244f), (-0.06f, -0.0025f, 0.0232f, 0.0258f), (0f, 0f, 0.0241f, 0.0264f), (0.1f, 0.0015f, 0.0236f, 0.0248f), (0.2f, 0.0062f, 0.0214f, 0.0206f), (0.272f, 0.0098f, 0.0196f, 0.0172f));
        ButtPlate(f, Steel, -0.416f, -0.087f, 0.0224f, 0.0592f);
        foreach (int side in Sides) Disc(f, side * 0.0229f, -0.071f, -0.345f, 0.0105f);
        SlingLoop(f, new Vector3(0f, -0.1245f, -0.345f), 0.012f);
        f.Carved(Walnut, 18, 0.74f, (0.119f, 0.0292f, 0.0184f, 0.0148f), (0.15f, 0.0292f, 0.0184f, 0.0146f), (0.21f, 0.0288f, 0.0172f, 0.0132f), (0.268f, 0.0285f, 0.0158f, 0.0116f));
        foreach (int side in Sides) foreach (float z in new[] { 0.152f, 0.196f, 0.24f }) f.Turned(Dark, new Vector3(side * Mathf.Lerp(0.0178f, 0.0162f, (z - 0.15f) / 0.09f), 0.0245f, z), new Vector3(0.0016f, 0.0032f, 0.019f), Quaternion.identity, 0.0006f);
        RifleGuard(f);
        // The spur behind the guard, as on the first ones, which had two triggers.
        Guard(f, Iron, 0.009f, (-0.0575f, -0.088f), (-0.0655f, -0.0945f), (-0.0745f, -0.1005f), (-0.0835f, -0.102f));

        // Receiver: its cap, the tube, the rings the barrel is held by.
        f.Lathe(Steel, new Vector3(0f, bore, -0.128f), Vector3.forward, 24, (0f, 0.0125f), (0.003f, 0.0164f), (0.005f, 0.017f), (0.0065f, 0.017f), (0.0076f, 0.0159f), (0.0095f, 0.0159f), (0.0106f, 0.017f), (0.044f, 0.017f), (0.0455f, 0.0154f), (0.168f, 0.0154f), (0.1692f, 0.0174f), (0.176f, 0.0174f), (0.1772f, 0.0162f), (0.179f, 0.0162f), (0.1802f, 0.0174f), (0.187f, 0.0174f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.106f), Vector3.forward, 24, (0f, 0.0172f), (0.01f, 0.0172f), (0.012f, 0.0156f), (0.016f, 0.0156f));
        f.Lathe(Worn, new Vector3(0f, bore, -0.127f), Vector3.back, 18, (0f, 0.0086f), (0.005f, 0.0086f), (0.0062f, 0.0074f), (0.0078f, 0.0074f), (0.009f, 0.006f));
        f.Turned(Dark, new Vector3(0f, bore, -0.1362f), new Vector3(0.0095f, 0.0016f, 0.0008f), Quaternion.Euler(0f, 0f, 35f), 0f);
        for (int i = 0; i < 12; i++) f.Turned(Dark, new Vector3(0f, bore, -0.0965f) + Quaternion.Euler(0f, 0f, i * 30f) * new Vector3(0f, 0.0169f, 0f), new Vector3(0.0016f, 0.0008f, 0.015f), Quaternion.Euler(0f, 0f, i * 30f), 0f);
        BoltKnob(f, new Vector3(0.0152f, bore + 0.004f, -0.002f));
        Heads(f, 0.0166f, (-0.092f, bore + 0.002f, 0.0028f));

        // Band, loop and barrel.
        f.Stock(Steel, 20, 0.62f, (0.2625f, 0.0182f, 0.0196f, 0.0252f), (0.2645f, 0.0182f, 0.0215f, 0.0272f), (0.2895f, 0.0182f, 0.0212f, 0.0266f), (0.292f, 0.0182f, 0.0192f, 0.0244f));
        foreach (float z in new[] { 0.2685f, 0.2855f }) f.Stock(Steel, 20, 0.62f, (z - 0.0022f, 0.0182f, 0.0212f, 0.0268f), (z - 0.0012f, 0.0182f, 0.0224f, 0.028f), (z + 0.0012f, 0.0182f, 0.0224f, 0.028f), (z + 0.0022f, 0.0182f, 0.0212f, 0.0268f));
        HeadsBoth(f, 0.0216f, (0.277f, 0.0128f, 0.0046f));
        SlingLoop(f, new Vector3(0f, -0.0085f, 0.277f), 0.0125f);
        f.Lathe(Worn, new Vector3(0f, bore, 0.285f), Vector3.forward, 20, (0f, 0.0112f), (0.012f, 0.0112f), (0.014f, 0.0096f), (0.052f, 0.0088f), (0.0532f, 0.0082f), (0.1f, 0.0078f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.362f), Vector3.forward, 20, (0f, 0.0085f), (0.002f, 0.0122f), (0.008f, 0.0122f), (0.0092f, 0.0112f), (0.0325f, 0.0112f), (0.0337f, 0.0122f), (0.044f, 0.0122f), (0.0465f, 0.0102f), (0.054f, 0.0098f), (0.054f, 0.0055f), (0.035f, 0.0045f));
        // Where the bayonet went, folded away under it.
        f.Cut(Iron, -0.0042f, 0.0042f, 0.0014f, Facets.Drawn(2, (0.3665f, 0.021f), (0.3655f, 0.0105f), (0.3695f, 0.0035f), (0.3785f, 0.0025f), (0.3835f, 0.0065f), (0.3895f, 0.0025f), (0.3985f, 0.0035f), (0.4025f, 0.0105f), (0.4015f, 0.021f)));
        HeadsBoth(f, 0.0043f, (0.3755f, 0.0105f, 0.0032f), (0.3935f, 0.0105f, 0.0026f));

        // The magazine's place, with its catch; the cases fall out below.
        f.Turned(Steel, new Vector3(0f, 0.044f, 0.085f), new Vector3(0.0335f, 0.017f, 0.06f), Quaternion.identity, 0.003f);
        f.Turned(Steel, new Vector3(0f, 0.0535f, 0.085f), new Vector3(0.0305f, 0.013f, 0.046f), Quaternion.identity, 0.0022f);
        f.Turned(Iron, new Vector3(0f, 0.0592f, 0.085f), new Vector3(0.0335f, 0.0034f, 0.049f), Quaternion.identity, 0.0012f);
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0168f, 0.0445f, 0.085f), new Vector3(0.0006f, 0.0014f, 0.05f), Quaternion.identity, 0f);
        HeadsBoth(f, 0.0168f, (0.0625f, 0.0405f, 0.003f), (0.1075f, 0.0405f, 0.003f));
        f.Turned(Iron, new Vector3(0f, 0.0555f, 0.0555f), new Vector3(0.0135f, 0.008f, 0.016f), Quaternion.Euler(-20f, 0f, 0f), 0.0018f);
        for (int i = 0; i < 4; i++) f.Turned(Worn, new Vector3(0f, 0.0605f - i * 0.0011f, 0.0545f - i * 0.0031f), new Vector3(0.0125f, 0.0016f, 0.0015f), Quaternion.Euler(-20f, 0f, 0f), 0.0005f);
        f.Cut(Steel, -0.0125f, 0.0125f, 0.0025f, (0.105f, -0.018f), (0.065f, -0.018f), (0.067f, -0.045f), (0.0645f, -0.0495f), (0.1055f, -0.0495f), (0.103f, -0.045f));
        f.Turned(Dark, new Vector3(0f, -0.0494f, 0.085f), new Vector3(0.017f, 0.0012f, 0.033f), Quaternion.identity, 0f);

        Facets m = f.Part("Mag");
        const float bend = 0.78f;
        Vector3 On(float degrees, float r = bend) => new Vector3(0f, 0.05f + r * Mathf.Sin(degrees * Mathf.Deg2Rad), 0.085f + bend - r * Mathf.Cos(degrees * Mathf.Deg2Rad));
        m.Sweep(Steel, 16, 0.34f, Vector3.forward, false, Enumerable.Range(0, 10).Select(i => (On(-0.3f + i * 1.6f), 0.0108f, 0.0185f)).ToArray());
        m.Turned(Iron, On(14.2f), new Vector3(0.0268f, 0.0085f, 0.0425f), Quaternion.Euler(14.2f, 0f, 0f), 0.002f);
        m.Turned(Worn, On(14.6f, bend - 0.0195f), new Vector3(0.008f, 0.006f, 0.0045f), Quaternion.Euler(14.2f, 0f, 0f), 0.0012f);

        foreach (int side in Sides)
        {
            Vector3 out_ = Vector3.right * side;
            foreach (float r in new[] { bend - 0.0098f, bend + 0.0098f }) m.Sweep(Steel, 8, 0.6f, Vector3.right, false, Enumerable.Range(0, 7).Select(i => (On(1.7f + i * 1.85f, r) + out_ * 0.0103f, 0.0024f, 0.0019f)).ToArray());
            for (int i = 0; i < 5; i++)
            {
                m.Lathe(Iron, On(2.6f + i * 2.3f) + out_ * 0.0098f, out_, 12, (0f, 0.0034f), (0.0012f, 0.0034f), (0.0015f, 0.0028f));
                m.Lathe(Brass, On(2.6f + i * 2.3f) + out_ * 0.0098f, out_, 10, (0f, 0.0023f), (0.0017f, 0.0022f));
            }
        }

        // Sights on arms at the left.
        f.Sweep(Iron, 10, 0.7f, Vector3.forward, false, (new Vector3(-0.004f, bore + 0.006f, 0.384f), 0.0052f, 0.0075f), (new Vector3(-0.0195f, 0.0415f, 0.384f), 0.0042f, 0.0065f), (new Vector3(aside, 0.0535f, 0.384f), 0.0042f, 0.0065f));
        FrontSight(f, aside, 0.052f, 0.069f, 0.384f);
        f.Turned(Iron, new Vector3(-0.0245f, 0.0435f, -0.03f), new Vector3(0.027f, 0.0065f, 0.02f), Quaternion.Euler(0f, 0f, -28f), 0.0018f);
        f.Lathe(Iron, new Vector3(0f, bore, -0.041f), Vector3.forward, 24, (0f, 0.0154f), (0.0015f, 0.0169f), (0.0205f, 0.0169f), (0.022f, 0.0154f));
        f.Turned(Iron, new Vector3(aside, 0.0545f, -0.03f), new Vector3(0.0165f, 0.0135f, 0.0085f), Quaternion.identity, 0.0014f);
        f.Lathe(Worn, new Vector3(aside - 0.008f, 0.0545f, -0.03f), Vector3.left, 14, (0f, 0.0048f), (0.0042f, 0.0048f), (0.0052f, 0.0038f));
        Notch(f, aside, 0.069f, -0.03f, 0.01f);
    }

    // The Hellriegel: a barrel in water, wrapped in leather, with its hose; a short round receiver
    // with two rods behind it, the drum under it.
    private static void HellriegelParts(Facets f)
    {
        const float bore = 0.03f;
        f.Carved(WalnutDark, 22, 0.62f, (-0.413f, -0.0612f, 0.0226f, 0.0592f), (-0.36f, -0.0468f, 0.0234f, 0.0535f), (-0.3f, -0.0305f, 0.0234f, 0.0452f), (-0.25f, -0.0175f, 0.0228f, 0.0362f), (-0.226f, -0.0165f, 0.0222f, 0.0298f), (-0.204f, -0.0275f, 0.021f, 0.0254f), (-0.18f, -0.0352f, 0.0198f, 0.0216f), (-0.146f, -0.0318f, 0.0196f, 0.0205f),
            (-0.105f, -0.0185f, 0.0208f, 0.0186f), (-0.06f, -0.0135f, 0.0218f, 0.017f), (0.016f, -0.0125f, 0.0216f, 0.0162f));
        ButtPlate(f, Iron, -0.416f, -0.0612f, 0.0226f, 0.059f);
        foreach (int side in Sides) Disc(f, side * 0.0231f, -0.0435f, -0.345f, 0.0105f);
        SlingLoop(f, new Vector3(0f, -0.0945f, -0.345f), 0.012f);
        RifleGuard(f);
        f.Turned(Iron, new Vector3(0f, -0.0125f, 0.0175f), new Vector3(0.034f, 0.025f, 0.004f), Quaternion.identity, 0.0014f);

        // Receiver, its rear ring, the rods the bolt runs back on.
        f.Lathe(Steel, new Vector3(0f, bore, -0.098f), Vector3.forward, 28, (0f, 0.0225f), (0.0022f, 0.0262f), (0.004f, 0.0268f), (0.0155f, 0.0268f), (0.0168f, 0.0256f), (0.0185f, 0.0256f), (0.0205f, 0.0236f), (0.112f, 0.0236f), (0.1132f, 0.0252f), (0.1205f, 0.0252f), (0.1217f, 0.0242f), (0.1232f, 0.0242f), (0.1244f, 0.0252f), (0.129f, 0.0252f), (0.131f, 0.02f));
        for (int i = 0; i < 20; i++) f.Turned(Dark, new Vector3(0f, bore, -0.0882f) + Quaternion.Euler(0f, 0f, i * 18f) * new Vector3(0f, 0.0267f, 0f), new Vector3(0.0018f, 0.0007f, 0.0085f), Quaternion.Euler(0f, 0f, i * 18f), 0f);
        f.Lathe(Steel, new Vector3(0f, bore, -0.096f), Vector3.back, 24, (0f, 0.0185f), (0.004f, 0.0185f), (0.0055f, 0.0168f), (0.0055f, 0.0135f), (0.0035f, 0.0128f), (0.0035f, 0.005f));
        foreach (int side in Sides) f.Lathe(Worn, new Vector3(side * 0.0062f, bore, -0.098f), Vector3.back, 14, (0f, 0.0044f), (0.034f, 0.0044f), (0.0355f, 0.0032f));
        f.Turned(Iron, new Vector3(0f, bore, -0.1295f), new Vector3(0.0235f, 0.0108f, 0.0065f), Quaternion.identity, 0.0022f);
        BoltKnob(f, new Vector3(0.0232f, bore + 0.006f, -0.006f));

        // On its left: a slot with the latch in it, and the lever that sets it to safe.
        f.Opening(Iron, new Vector3(-0.0232f, bore + 0.0035f, -0.04f), 0.0024f, 0.0075f, 0.038f);
        f.Turned(Worn, new Vector3(-0.0246f, bore + 0.0035f, -0.0485f), new Vector3(0.004f, 0.0066f, 0.0125f), Quaternion.identity, 0.0012f);
        f.Lathe(Worn, new Vector3(-0.0205f, bore - 0.0125f, -0.062f), Vector3.left, 14, (0f, 0.0052f), (0.0042f, 0.0052f), (0.0052f, 0.0042f));
        f.Turned(Worn, new Vector3(-0.0245f, bore - 0.0165f, -0.0535f), new Vector3(0.0022f, 0.0048f, 0.0185f), Quaternion.Euler(28f, 0f, 0f), 0.0009f);
        foreach (int side in Sides) foreach (float z in new[] { 0.004f, -0.072f }) f.Rivet(Worn, new Vector3(side * 0.0188f, bore + 0.0143f, z), new Vector3(side, 0.76f, 0f), 0.0026f);
        foreach (float z in new[] { -0.066f, 0.0f })
        {
            f.Turned(Iron, new Vector3(0f, 0.004f, z), new Vector3(0.0375f, 0.015f, 0.017f), Quaternion.identity, 0.0026f);
            HeadsBoth(f, 0.0188f, (z, 0.0045f, 0.0032f));
        }

        // Where the drum feeds it.
        f.Lathe(Worn, new Vector3(0f, bore, 0.03f), Vector3.forward, 20, (0f, 0.0132f), (0.0405f, 0.0132f), (0.042f, 0.0145f), (0.0475f, 0.0145f), (0.049f, 0.0125f), (0.065f, 0.0125f));
        f.Opening(Steel, new Vector3(-0.0128f, bore + 0.002f, 0.051f), 0.002f, 0.0082f, 0.03f);
        f.Turned(Steel, new Vector3(0f, 0.0085f, 0.0495f), new Vector3(0.0325f, 0.034f, 0.0425f), Quaternion.identity, 0.003f);
        f.Turned(Iron, new Vector3(0f, -0.0065f, 0.0495f), new Vector3(0.0362f, 0.0055f, 0.0455f), Quaternion.identity, 0.0018f);
        HeadsBoth(f, 0.0163f, (0.0345f, 0.0165f, 0.0028f), (0.0645f, 0.0165f, 0.0028f), (0.0345f, 0.0005f, 0.0028f), (0.0645f, 0.0005f, 0.0028f));
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0163f, 0.0085f, 0.0495f), new Vector3(0.0007f, 0.0014f, 0.021f), Quaternion.identity, 0f);
        Drum(f.Part("Mag"), new Vector3(0f, -0.0585f, 0.0285f), 0.053f, 0.042f, 0.38f, 0.62f);

        // The jacket in its leather, sewn together below, with a steel cap at either end.
        f.Lathe(Leather, new Vector3(0f, bore, 0.096f), Vector3.forward, 28, (0f, 0.0225f), (0.004f, 0.0233f), (0.05f, 0.0231f), (0.1f, 0.0234f), (0.15f, 0.023f), (0.2f, 0.0233f), (0.25f, 0.0231f), (0.302f, 0.0233f), (0.306f, 0.0225f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.084f), Vector3.forward, 28, (0f, 0.0165f), (0.003f, 0.0222f), (0.0045f, 0.024f), (0.0125f, 0.024f), (0.014f, 0.0228f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.4f), Vector3.forward, 28, (0f, 0.0228f), (0.0014f, 0.0242f), (0.0085f, 0.0242f), (0.0115f, 0.0218f), (0.0118f, 0.0165f), (0.0098f, 0.0158f), (0.0098f, 0.0095f));
        for (int i = 0; i < 6; i++) f.Rivet(Worn, new Vector3(0f, bore, 0.4112f) + Quaternion.Euler(0f, 0f, i * 60f) * new Vector3(0f, 0.0192f, 0f), Vector3.forward, 0.0022f);
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0032f, bore - 0.0229f, 0.249f), new Vector3(0.0009f, 0.0009f, 0.296f), Quaternion.identity, 0f);
        for (int i = 0; i < 27; i++) f.Turned(Walnut, new Vector3(0f, bore - 0.0233f, 0.108f + i * 0.0108f), new Vector3(0.0096f, 0.0011f, 0.0017f), Quaternion.Euler(0f, i % 2 == 0 ? 24f : -24f, 0f), 0f);

        // Straps round it, buckled at the left.
        foreach (float z in new[] { 0.176f, 0.338f })
        {
            f.Lathe(Iron, new Vector3(0f, bore, z), Vector3.forward, 28, (0f, 0.0233f), (0.001f, 0.0249f), (0.0115f, 0.0249f), (0.0125f, 0.0233f));
            f.Turned(Iron, new Vector3(-0.0252f, bore + 0.002f, z + 0.0062f), new Vector3(0.0042f, 0.0185f, 0.0092f), Quaternion.identity, 0.0014f);
            Heads(f, -0.0272f, (z + 0.0062f, bore + 0.0075f, 0.0026f), (z + 0.0062f, bore - 0.0035f, 0.0026f));
        }

        f.Lathe(Worn, new Vector3(0f, bore, 0.405f), Vector3.forward, 20, (0f, 0.0088f), (0.0095f, 0.0088f), (0.0105f, 0.0102f), (0.0155f, 0.0102f), (0.017f, 0.0086f), (0.0215f, 0.0082f), (0.0215f, 0.005f), (0.005f, 0.0045f));

        // The hose the steam goes out by.
        var hose = Facets.Curve(new[] { new Vector3(0f, 0.004f, 0.362f), new Vector3(0f, -0.012f, 0.356f), new Vector3(0f, -0.0205f, 0.332f), new Vector3(0f, -0.0125f, 0.303f), new Vector3(0f, -0.0055f, 0.278f), new Vector3(0f, -0.0145f, 0.254f), new Vector3(0f, -0.032f, 0.234f), new Vector3(0f, -0.0335f, 0.21f), new Vector3(0f, -0.0165f, 0.194f), new Vector3(0f, 0.004f, 0.191f) }, 7);
        f.Sweep(Dark, 12, 1f, Vector3.right, false, hose.Select((p, i) => (p, i % 2 == 0 ? 0.0057f : 0.0048f, i % 2 == 0 ? 0.0057f : 0.0048f)).ToArray());
        f.Lathe(Worn, new Vector3(0f, -0.0055f, 0.2745f), Vector3.forward, 14, (0f, 0.0058f), (0.001f, 0.007f), (0.0065f, 0.007f), (0.0075f, 0.0058f));
        f.Turned(Worn, new Vector3(0f, 0.0015f, 0.278f), new Vector3(0.0045f, 0.014f, 0.0055f), Quaternion.identity, 0.001f);
        foreach (float z in new[] { 0.191f, 0.362f }) f.Lathe(Worn, new Vector3(0f, 0.0085f, z), Vector3.down, 6, (0f, 0.0088f), (0.0052f, 0.0088f), (0.0062f, 0.0076f), (0.0075f, 0.0066f), (0.011f, 0.0066f), (0.012f, 0.0058f));

        // Where the water goes in.
        f.Lathe(Iron, new Vector3(0f, bore + 0.0215f, 0.128f), Vector3.up, 16, (0f, 0.0098f), (0.0028f, 0.0098f), (0.0036f, 0.0082f), (0.0052f, 0.0082f), (0.0058f, 0.0092f), (0.0092f, 0.0092f), (0.0104f, 0.0076f));
        f.Turned(Worn, new Vector3(0f, bore + 0.0325f, 0.128f), new Vector3(0.0032f, 0.0045f, 0.0135f), Quaternion.Euler(0f, 30f, 0f), 0.001f);

        FrontSight(f, 0f, 0.0525f, 0.0705f, 0.382f);
        f.Lathe(Iron, new Vector3(0f, bore, 0.3755f), Vector3.forward, 28, (0f, 0.0233f), (0.0008f, 0.0244f), (0.0122f, 0.0244f), (0.013f, 0.0233f));
        f.Turned(Iron, new Vector3(0f, 0.0555f, -0.072f), new Vector3(0.0185f, 0.0085f, 0.028f), Quaternion.identity, 0.0022f);
        f.Lathe(Worn, new Vector3(0.0085f, 0.0565f, -0.068f), Vector3.right, 14, (0f, 0.0042f), (0.0042f, 0.0042f), (0.0052f, 0.0032f));
        Notch(f, 0f, 0.0705f, -0.078f, 0.0125f);
    }

    // ---- Support: Huot and MG 15 n.A. ----

    // The handle on top that the Sentry carries them by (the user: "he holds it from above"), its front end higher.
    private const float HandleRises = 17f, HandleHalf = 0.0585f;
    private static readonly Vector3 HuotHandle = new Vector3(0f, 0.124f, 0.2f), Mg15Handle = new Vector3(0f, 0.158f, 0.235f);

    // grip: its middle. Two bent straps go down to rings round the tube (its middle and radius).
    private static void CarryHandle(Facets f, Color wood, Vector3 grip, float axis, float tube, float ringAhead, float ringBehind)
    {
        Quaternion lies = Quaternion.Euler(-HandleRises, 0f, 0f);
        Vector3 along = lies * Vector3.forward;
        Vector3 Up(float z) => grip + along * z;
        f.Lathe(wood, Up(-HandleHalf + 0.004f), along, 20, (0f, 0.0092f), (0.0022f, 0.0112f), (0.02f, 0.0124f), (0.055f, 0.0133f), (0.092f, 0.0124f), (0.1068f, 0.0112f), (0.109f, 0.0092f));
        foreach (float z in new[] { 0.022f, 0.031f, 0.04f, 0.0735f, 0.0825f, 0.0915f }) f.Lathe(Dark, Up(-HandleHalf + z), along, 20, (0f, 0.0124f), (0.0004f, 0.0133f), (0.0014f, 0.0133f), (0.0018f, 0.0124f));
        f.Lathe(Worn, Up(-HandleHalf - 0.0085f), along, 14, (0f, 0.0052f), (0.0018f, 0.0066f), (0.0125f, 0.0066f));
        f.Lathe(Worn, Up(HandleHalf + 0.0085f), -along, 14, (0f, 0.0052f), (0.0018f, 0.0066f), (0.0125f, 0.0066f));

        foreach ((float end, float ring) in new[] { (HandleHalf, ringAhead), (-HandleHalf, ringBehind) })
        {
            Vector3 top = Up(end), foot = new Vector3(0f, axis + tube, ring);
            f.Sweep(Iron, 10, 0.4f, Vector3.right, false, (top + lies * new Vector3(0f, 0.0125f, 0f), 0.0022f, 0.0075f), (top + lies * new Vector3(0f, 0.0085f, 0f), 0.0026f, 0.0098f), (top - lies * new Vector3(0f, 0.008f, 0f), 0.0026f, 0.0098f),
                (Vector3.Lerp(top, foot, 0.5f) + Vector3.forward * (end > 0f ? 0.003f : -0.003f), 0.0026f, 0.0082f), (foot + Vector3.up * 0.006f, 0.0028f, 0.0092f), (foot - Vector3.up * 0.002f, 0.0032f, 0.0125f));
            f.Lathe(Iron, new Vector3(0f, axis, ring - 0.0085f), Vector3.forward, 28, (0f, tube + 0.0002f), (0.0012f, tube + 0.0026f), (0.0158f, tube + 0.0026f), (0.017f, tube + 0.0002f));
            foreach (int side in Sides) f.Turned(Iron, new Vector3(side * (tube + 0.0042f), axis, ring), new Vector3(0.0085f, 0.0155f, 0.0125f), Quaternion.identity, 0.0018f);
            HeadsBoth(f, tube + 0.0085f, (ring, axis, 0.0038f));
        }
    }

    // The Huot, Canada's: a Ross rifle in a long tube, a lid over the bolt, open at the right
    // where the cases fly out, a drum below.
    private static void HuotParts(Facets f)
    {
        const float bore = 0.03f, tube = 0.0288f;
        f.Carved(Walnut, 22, 0.62f, (-0.413f, -0.0465f, 0.0228f, 0.0562f), (-0.36f, -0.0415f, 0.0236f, 0.0508f), (-0.3f, -0.0335f, 0.0236f, 0.0432f), (-0.262f, -0.0295f, 0.023f, 0.0365f), (-0.23f, -0.0325f, 0.0216f, 0.0286f), (-0.19f, -0.0358f, 0.02f, 0.0229f), (-0.146f, -0.0315f, 0.0197f, 0.0221f),
            (-0.105f, -0.0165f, 0.0212f, 0.0236f), (-0.06f, -0.0055f, 0.0232f, 0.0245f), (0.02f, -0.0015f, 0.0244f, 0.0248f), (0.1f, 0.0032f, 0.0246f, 0.0242f), (0.2f, 0.0082f, 0.0236f, 0.0215f), (0.306f, 0.0135f, 0.0214f, 0.0178f));
        ButtPlate(f, Steel, -0.416f, -0.0465f, 0.0228f, 0.056f);
        foreach (int side in Sides) Disc(f, side * 0.0233f, -0.0385f, -0.35f, 0.0105f);
        SlingLoop(f, new Vector3(0f, -0.0838f, -0.33f), 0.012f);
        SlingLoop(f, new Vector3(0f, -0.0035f, 0.3f), 0.0125f);
        f.Turned(Iron, new Vector3(0f, -0.001f, 0.305f), new Vector3(0.03f, 0.0065f, 0.02f), Quaternion.identity, 0.0022f);
        RifleGuard(f);

        // Wood over the sides of the tube, hollowed along the top, screwed on.
        foreach (int side in Sides)
        {
            float inner = side * 0.0245f, outer = side * 0.0345f;
            f.Cut(Walnut, Mathf.Min(inner, outer), Mathf.Max(inner, outer), 0.0042f, Facets.Drawn(4, (0.112f, 0.0445f), (0.18f, 0.0455f), (0.256f, 0.0445f), (0.283f, 0.0385f), (0.2985f, 0.0255f), (0.3045f, 0.009f), (0.3f, -0.0035f), (0.24f, -0.0055f), (0.17f, -0.0085f), (0.112f, -0.0125f), (0.1075f, 0.014f)));
            f.Cut(WalnutDark, Mathf.Min(outer, outer + side * 0.0012f), Mathf.Max(outer, outer + side * 0.0012f), 0.0005f, Facets.Drawn(3, (0.128f, 0.0375f), (0.19f, 0.0385f), (0.252f, 0.0372f), (0.262f, 0.0345f), (0.252f, 0.032f), (0.19f, 0.0325f), (0.128f, 0.032f), (0.1225f, 0.0348f)));
            Heads(f, side * 0.0345f, (0.121f, 0.0222f, 0.0044f), (0.121f, 0.0075f, 0.0036f), (0.281f, 0.0228f, 0.0044f), (0.262f, 0.001f, 0.0036f));
        }

        // The tube, in two lengths with a clamp between them.
        f.Lathe(Steel, new Vector3(0f, bore, 0.092f), Vector3.forward, 32, (0f, 0.0255f), (0.003f, tube), (0.395f, tube), (0.3962f, 0.0302f), (0.3985f, 0.0312f), (0.4055f, 0.0312f), (0.4078f, 0.0302f), (0.409f, tube), (0.667f, tube));
        f.Lathe(Worn, new Vector3(0f, bore, 0.757f), Vector3.forward, 32, (0f, tube), (0.0012f, 0.0302f), (0.0168f, 0.0302f), (0.02f, 0.0278f), (0.02f, 0.0232f), (0.0135f, 0.0222f), (0.0135f, 0.0125f), (0f, 0.0118f), (-0.06f, 0.011f));
        for (int i = 0; i < 4; i++) f.Turned(Dark, new Vector3(0f, bore, 0.7655f) + Quaternion.Euler(0f, 0f, 45f + i * 90f) * new Vector3(0f, 0.0302f, 0f), new Vector3(0.0058f, 0.0008f, 0.0095f), Quaternion.Euler(0f, 0f, 45f + i * 90f), 0f);
        foreach (int side in Sides)
        {
            f.Lathe(Worn, new Vector3(side * (tube - 0.0015f), bore, 0.4745f), Vector3.right * side, 16, (0f, 0.0072f), (0.0032f, 0.0072f), (0.0046f, 0.006f), (0.005f, 0.0035f));
            f.Rivet(Worn, new Vector3(side * tube, bore, 0.385f), Vector3.right * side, 0.0025f);
            f.Turned(Iron, new Vector3(side * 0.0318f, bore, 0.494f), new Vector3(0.0062f, 0.0125f, 0.0122f), Quaternion.identity, 0.002f);
            Heads(f, side * 0.0349f, (0.494f, bore, 0.0034f));
        }

        // Receiver; the lid over the bolt, which one sees at the right.
        f.Turned(Steel, new Vector3(0f, 0.0165f, 0.038f), new Vector3(0.0452f, 0.029f, 0.134f), Quaternion.identity, 0.004f);
        f.Turned(Iron, new Vector3(0f, 0.0085f, -0.075f), new Vector3(0.0335f, 0.0125f, 0.13f), Quaternion.Euler(-2.5f, 0f, 0f), 0.0028f);
        HeadsBoth(f, 0.0226f, (0.092f, 0.0165f, 0.0036f), (0.0545f, 0.0095f, 0.003f), (-0.0145f, 0.0165f, 0.0036f));
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0226f, 0.0245f, 0.045f), new Vector3(0.0007f, 0.0012f, 0.085f), Quaternion.identity, 0f);

        const float lid = 0.0232f;
        void Lid(float from, float to, float right, float left) => f.Sheet(Iron, (u, v) => new Vector3(Mathf.Cos(u * Mathf.Deg2Rad) * lid, bore + 0.0012f + Mathf.Sin(u * Mathf.Deg2Rad) * lid, v), new Vector2(right, left), new Vector2(from, to), 16, 1, 0.0022f, new Vector3(0f, bore, (from + to) * 0.5f));
        Lid(-0.286f, -0.09f, -24f, 204f);
        Lid(-0.09f, 0.032f, 42f, 204f);
        Lid(0.032f, 0.102f, -14f, 194f);
        f.Lathe(Iron, new Vector3(0f, bore + 0.0012f, -0.2835f), Vector3.back, 28, (0f, lid - 0.0006f), (0.0032f, lid - 0.0012f), (0.0068f, lid - 0.0042f), (0.0088f, lid - 0.0095f), (0.0092f, 0.0045f));
        f.Screw(Worn, new Vector3(0f, bore + 0.0012f, -0.2925f), Vector3.back, 0.0052f, 60f);
        foreach (float z in new[] { -0.262f, -0.098f }) f.Sheet(Steel, (u, v) => new Vector3(Mathf.Cos(u * Mathf.Deg2Rad) * lid, bore + 0.0012f + Mathf.Sin(u * Mathf.Deg2Rad) * lid, v), new Vector2(-24f, 204f), new Vector2(z - 0.005f, z + 0.005f), 16, 1, 0.0022f, new Vector3(0f, bore, z), 0.0013f);

        // What he sees of it himself: a rib along its top between two grooves, a lid for the oil.
        f.Turned(Iron, new Vector3(0f, bore + 0.0248f, -0.178f), new Vector3(0.0062f, 0.0026f, 0.142f), Quaternion.identity, 0.001f);
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0078f, bore + 0.0229f, -0.178f), new Vector3(0.0011f, 0.0012f, 0.138f), Quaternion.Euler(0f, 0f, -side * 19f), 0f);
        foreach (float z in new[] { -0.112f, -0.244f }) f.Screw(Worn, new Vector3(0f, bore + 0.0262f, z), Vector3.up, 0.0026f, z * 900f);
        f.Lathe(Worn, new Vector3(0f, bore + 0.0235f, 0.066f), Vector3.up, 14, (0f, 0.0058f), (0.0022f, 0.0058f), (0.0032f, 0.0046f), (0.0036f, 0.0022f));

        // Lips it is held by, along both sides.
        foreach (int side in Sides) foreach ((float z, float far) in new[] { (-0.215f, 0.075f), (-0.135f, 0.05f), (0.066f, 0.052f) })
        {
            f.Turned(Iron, new Vector3(side * 0.0228f, 0.0212f, z), new Vector3(0.0052f, 0.0042f, far), Quaternion.identity, 0.0013f);
            foreach (int end in Sides) f.Rivet(Worn, new Vector3(side * 0.0232f, 0.0233f, z + end * (far * 0.5f - 0.006f)), Vector3.up, 0.0021f);
        }

        f.Lathe(Dark, new Vector3(0f, bore + 0.001f, -0.1f), Vector3.forward, 14, (0f, 0.0185f), (0.004f, 0.0185f));
        f.Lathe(Worn, new Vector3(0f, bore + 0.001f, -0.098f), Vector3.forward, 18, (0f, 0.0126f), (0.052f, 0.0126f), (0.0535f, 0.0112f), (0.06f, 0.0112f), (0.0615f, 0.0126f), (0.13f, 0.0126f));
        f.Tube(Iron, new Vector3(0.0165f, 0.0265f, -0.092f), new Vector3(0.0165f, 0.0265f, 0.034f), 0.0036f, 0.0036f, 12);
        f.Turned(Steel, new Vector3(0f, -0.004f, -0.262f), new Vector3(0.0165f, 0.0225f, 0.0165f), Quaternion.identity, 0.0026f);
        HeadsBoth(f, 0.0083f, (-0.262f, 0.0005f, 0.003f));
        Facets b = f.Part("Bolt");
        b.Turned(Worn, new Vector3(0.0158f, 0.0345f, 0.012f), new Vector3(0.0095f, 0.0125f, 0.026f), Quaternion.identity, 0.0022f);
        b.Sweep(Worn, 14, 1f, Vector3.forward, false, (new Vector3(0.0165f, 0.0345f, 0.01f), 0.0046f, 0.0046f), (new Vector3(0.0265f, 0.0318f, 0.0095f), 0.0038f, 0.0038f), (new Vector3(0.0345f, 0.026f, 0.0085f), 0.0036f, 0.0036f));
        b.Ball(Worn, new Vector3(0.0375f, 0.0232f, 0.0082f), 0.0076f, 14, 7);

        // The drum on its plate, with the catch the thumb finds.
        f.Turned(Steel, new Vector3(0f, -0.0205f, 0.0145f), new Vector3(0.0555f, 0.018f, 0.094f), Quaternion.identity, 0.004f);
        f.Turned(Iron, new Vector3(0f, -0.0302f, 0.0145f), new Vector3(0.0855f, 0.0032f, 0.1f), Quaternion.identity, 0.0012f);
        HeadsBoth(f, 0.0278f, (-0.018f, -0.0195f, 0.0032f), (0.047f, -0.0195f, 0.0032f));
        f.Turned(Iron, new Vector3(0f, -0.0415f, -0.0385f), new Vector3(0.0125f, 0.026f, 0.0042f), Quaternion.Euler(14f, 0f, 0f), 0.0014f);
        f.Turned(Worn, new Vector3(0f, -0.0545f, -0.0435f), new Vector3(0.0155f, 0.0065f, 0.0062f), Quaternion.Euler(14f, 0f, 0f), 0.0018f);
        Drum(f.Part("Mag"), new Vector3(0f, -0.067f, -0.0295f), 0.0565f, 0.088f, 0.16f, 0.5f, 0.84f);

        // Sights: the front one on a saddle, the rear one with a leaf at either side.
        f.Sheet(Iron, (u, v) => new Vector3(Mathf.Cos(u * Mathf.Deg2Rad) * tube, bore + Mathf.Sin(u * Mathf.Deg2Rad) * tube, v), new Vector2(38f, 142f), new Vector2(0.694f, 0.734f), 10, 1, 0.002f, new Vector3(0f, bore, 0.713f), 0.0016f);
        foreach (int side in Sides) foreach (float z in new[] { 0.7f, 0.728f }) f.Rivet(Worn, new Vector3(side * 0.0188f, bore + 0.0238f, z), new Vector3(side * 0.62f, 0.78f, 0f), 0.0025f);
        f.Turned(Iron, new Vector3(0f, 0.064f, 0.713f), new Vector3(0.0105f, 0.013f, 0.0165f), Quaternion.identity, 0.002f);
        FrontSight(f, 0f, 0.0675f, 0.0855f, 0.713f);
        f.Turned(Iron, new Vector3(0f, 0.0585f, 0.124f), new Vector3(0.023f, 0.0085f, 0.058f), Quaternion.identity, 0.002f);

        foreach (int side in Sides)
        {
            f.Cut(Iron, side < 0 ? -0.0112f : 0.0088f, side < 0 ? -0.0088f : 0.0112f, 0.0007f, (0.096f, 0.0605f), (0.096f, 0.0665f), (0.114f, 0.0785f), (0.1225f, 0.0785f), (0.152f, 0.0635f), (0.152f, 0.0605f));
            f.Lathe(Worn, new Vector3(side * 0.0108f, 0.068f, 0.119f), Vector3.right * side, 14, (0f, 0.0046f), (0.0038f, 0.0046f), (0.0048f, 0.0036f));
        }

        f.Turned(Worn, new Vector3(0f, 0.0695f, 0.119f), new Vector3(0.0165f, 0.013f, 0.0028f), Quaternion.identity, 0.0008f);
        Notch(f, 0f, 0.0855f, 0.119f, 0.0125f);
        CarryHandle(f, Walnut, HuotHandle, bore, tube, 0.268f, 0.164f);
    }

    // Bergmann's MG 15 n.A.: a square steel box, a thin barrel in a long jacket cut open, a hooked
    // shoulder piece, the belt in a drum at its left side, legs under the jacket.
    private static void Mg15Parts(Facets f)
    {
        const float bore = 0.0694f;

        // The box, with plates let into its sides.
        f.Cut(Steel, -0.0265f, 0.0265f, 0.0036f, (0.123f, 0.03f), (0.123f, 0.117f), (0.118f, 0.123f), (-0.452f, 0.119f), (-0.452f, 0.043f), (-0.31f, 0.03f));

        foreach (int side in Sides)
        {
            (float, float) Plate(float from, float to) => side < 0 ? (-to, -from) : (from, to);
            (float a, float b) = Plate(0.0255f, 0.0288f);
            f.Cut(Steel, a, b, 0.0011f, (-0.112f, 0.042f), (-0.112f, 0.1105f), (-0.142f, 0.1105f), (-0.146f, 0.107f), (-0.146f, 0.042f));
            f.Cut(Iron, a, b, 0.0011f, (-0.196f, 0.044f), (-0.196f, 0.109f), (-0.386f, 0.108f), (-0.386f, 0.052f), (-0.31f, 0.044f));
            // The long slot with its hook, and the round case of the spring.
            f.Opening(Iron, new Vector3(side * 0.0288f, 0.0795f, -0.292f), 0.0016f, 0.0082f, 0.13f);
            f.Turned(Worn, new Vector3(side * 0.0298f, 0.0795f, -0.246f), new Vector3(0.0026f, 0.006f, 0.02f), Quaternion.identity, 0.0009f);
            f.Lathe(Steel, new Vector3(side * 0.0222f, 0.0355f, -0.17f), Vector3.up, 16, (0f, 0.0085f), (0.0025f, 0.0108f), (0.066f, 0.0108f), (0.0695f, 0.0085f));
            f.Turned(Iron, new Vector3(side * 0.027f, 0.0805f, -0.418f), new Vector3(0.0042f, 0.072f, 0.0165f), Quaternion.identity, 0.0013f);
            Heads(f, side * 0.0288f, (-0.129f, 0.101f, 0.0038f), (-0.129f, 0.0515f, 0.0038f), (-0.207f, 0.099f, 0.0036f), (-0.207f, 0.0535f, 0.0036f), (-0.375f, 0.099f, 0.0036f), (-0.375f, 0.0605f, 0.0036f));
            Heads(f, side * 0.0266f, (0.108f, 0.0425f, 0.0036f), (-0.035f, 0.0425f, 0.0032f), (-0.085f, 0.0425f, 0.0032f), (-0.085f, 0.1105f, 0.0032f));
            Heads(f, side * 0.0291f, (-0.418f, 0.108f, 0.0032f), (-0.418f, 0.0535f, 0.0032f));
            f.Lathe(Worn, new Vector3(side * 0.031f, 0.045f, 0.134f), Vector3.right * side, 18, (0f, 0.0105f), (0.0038f, 0.0105f), (0.0052f, 0.0092f), (0.0052f, 0.0052f), (0.0075f, 0.0052f), (0.0085f, 0.0042f));
        }

        // Front and rear plates.
        f.Turned(Steel, new Vector3(0f, 0.076f, 0.134f), new Vector3(0.062f, 0.1f, 0.025f), Quaternion.identity, 0.005f);
        foreach (int side in Sides) foreach (float y in new[] { 0.115f, 0.0655f }) f.Screw(Worn, new Vector3(side * 0.0236f, y, 0.1466f), Vector3.forward, 0.0038f, y * 900f);
        f.Turned(Steel, new Vector3(0f, 0.0815f, -0.449f), new Vector3(0.0585f, 0.086f, 0.021f), Quaternion.identity, 0.004f);
        f.Lathe(Worn, new Vector3(-0.0135f, 0.1225f, -0.449f), Vector3.right, 14, (0f, 0.0052f), (0.0012f, 0.0064f), (0.0258f, 0.0064f), (0.027f, 0.0052f));

        // Its top, which he sees most of: a long lid with ribs, screwed on, a latch at its end.
        Quaternion level = Quaternion.Euler(-0.4f, 0f, 0f);
        Vector3 Top(float x, float up, float z) => new Vector3(x, 0.1222f + (z - 0.0f) * 0.007f + up, z);
        f.Turned(Iron, Top(0f, 0.0008f, -0.288f), new Vector3(0.0425f, 0.0042f, 0.268f), level, 0.0015f);
        foreach (float x in new[] { -0.0098f, 0.0098f }) f.Turned(Iron, Top(x, 0.0032f, -0.288f), new Vector3(0.0056f, 0.0026f, 0.212f), level, 0.001f);
        foreach (float x in new[] { -0.0168f, 0.0168f }) foreach (float z in new[] { -0.166f, -0.247f, -0.329f, -0.41f }) f.Screw(Worn, Top(x, 0.0032f, z), Vector3.up, 0.003f, z * 800f + x * 900f);
        f.Turned(Steel, Top(0f, 0.0036f, -0.288f), new Vector3(0.0082f, 0.0012f, 0.078f), level, 0.0004f);
        for (int i = 0; i < 3; i++) f.Turned(Dark, Top((i - 1) * 0.0021f, 0.0043f, -0.288f), new Vector3(0.0008f, 0.0004f, 0.066f - i * 0.012f), level, 0f);
        f.Turned(Worn, Top(0f, 0.0045f, -0.4165f), new Vector3(0.0125f, 0.0048f, 0.0165f), Quaternion.Euler(-9f, 0f, 0f), 0.0016f);
        foreach (int side in Sides) f.Turned(Dark, Top(side * 0.0228f, 0.0004f, -0.02f), new Vector3(0.0011f, 0.0012f, 0.2f), level, 0f);

        // The lid where the belt goes in: hinge, ribs, latch; brass in the opening under it.
        f.Turned(Iron, new Vector3(0f, 0.1245f, 0.045f), new Vector3(0.0475f, 0.0095f, 0.13f), Quaternion.identity, 0.0032f);
        foreach (float x in new[] { -0.0145f, 0f, 0.0145f }) f.Turned(Steel, new Vector3(x, 0.1298f, 0.045f), new Vector3(0.0058f, 0.003f, 0.108f), Quaternion.identity, 0.0012f);
        f.Lathe(Worn, new Vector3(-0.0245f, 0.1262f, 0.1155f), Vector3.right, 16, (0f, 0.0062f), (0.0012f, 0.0074f), (0.0478f, 0.0074f), (0.049f, 0.0062f));
        f.Turned(Worn, new Vector3(0f, 0.1302f, -0.0225f), new Vector3(0.019f, 0.0052f, 0.0125f), Quaternion.Euler(-8f, 0f, 0f), 0.0016f);
        foreach (int side in Sides)
        {
            f.Opening(Iron, new Vector3(side * 0.0262f, 0.1015f, 0.06f), 0.0024f, 0.0152f, 0.078f);
            for (int i = 0; i < 6; i++) f.Lathe(Brass, new Vector3(side * 0.0262f, 0.1015f, 0.0295f + i * 0.0122f), Vector3.right * side, 12, (0f, 0.0048f), (0.0024f, 0.0048f), (0.003f, 0.0042f), (0.003f, 0.0018f), (0.0024f, 0.0016f));
        }

        f.Turned(Steel, new Vector3(-0.041f, 0.0945f, 0.1f), new Vector3(0.034f, 0.0245f, 0.052f), Quaternion.identity, 0.0034f);
        f.Turned(Iron, new Vector3(-0.0425f, 0.1075f, 0.1f), new Vector3(0.024f, 0.0032f, 0.04f), Quaternion.identity, 0.001f);
        BoltKnob(f, new Vector3(0.0262f, 0.078f, 0.012f));

        // Below: the trigger's case, stepped, with its pins.
        f.Cut(Iron, -0.0205f, 0.0205f, 0.0028f, (0.1f, 0.034f), (0.1f, 0.021f), (0.064f, 0.0125f), (-0.078f, 0.0125f), (-0.098f, 0.0085f), (-0.108f, -0.0055f), (-0.196f, -0.0055f), (-0.208f, 0.0035f), (-0.236f, 0.0065f), (-0.252f, 0.034f));
        HeadsBoth(f, 0.0206f, (-0.13f, 0.0085f, 0.0042f), (-0.156f, 0.0045f, 0.0052f), (-0.18f, 0.0125f, 0.0036f), (-0.058f, 0.0225f, 0.0034f), (0.052f, 0.0225f, 0.0034f), (-0.222f, 0.0205f, 0.003f));
        foreach (int side in Sides)
        {
            f.Turned(Worn, new Vector3(side * 0.0222f, 0.0225f, -0.088f), new Vector3(0.0032f, 0.0058f, 0.026f), Quaternion.Euler(-18f, 0f, 0f), 0.0011f);
            f.Lathe(Worn, new Vector3(side * 0.02f, 0.0185f, -0.0985f), Vector3.right * side, 14, (0f, 0.0056f), (0.0036f, 0.0056f), (0.0046f, 0.0046f));
        }

        // Shoulder piece, on its steel tongue.
        f.Cut(Ebony, -0.0195f, 0.0195f, 0.0075f, Facets.Drawn(4, (-0.452f, 0.119f), (-0.49f, 0.1255f), (-0.523f, 0.1295f), (-0.5325f, 0.1235f), (-0.5305f, 0.096f), (-0.5275f, 0.06f), (-0.532f, 0.018f), (-0.545f, -0.022f), (-0.5605f, -0.056f), (-0.5585f, -0.0685f), (-0.5455f, -0.0695f), (-0.521f, -0.0445f), (-0.492f, -0.002f), (-0.466f, 0.03f), (-0.452f, 0.044f)));
        foreach (int side in Sides)
        {
            f.Cut(Iron, side < 0 ? -0.0212f : 0.0182f, side < 0 ? -0.0182f : 0.0212f, 0.0009f, (-0.455f, 0.106f), (-0.488f, 0.099f), (-0.499f, 0.0855f), (-0.488f, 0.072f), (-0.455f, 0.062f));
            Heads(f, side * 0.0212f, (-0.467f, 0.0955f, 0.0036f), (-0.467f, 0.0725f, 0.0036f), (-0.487f, 0.0855f, 0.0036f));
        }
        f.Cut(Iron, -0.012f, 0.012f, 0.0016f, Facets.Drawn(3, (-0.5335f, 0.118f), (-0.5325f, 0.08f), (-0.531f, 0.045f), (-0.5375f, 0.008f), (-0.5415f, 0.0085f), (-0.5352f, 0.045f), (-0.5365f, 0.08f), (-0.5375f, 0.118f)));

        // Grip and guard.
        f.Sweep(Ebony, 20, 0.72f, Vector3.forward, false, Facets.Curve(new[] { new Vector3(0f, 0.018f, -0.034f), new Vector3(0f, -0.008f, -0.0425f), new Vector3(0f, -0.036f, -0.0535f), new Vector3(0f, -0.066f, -0.0655f), new Vector3(0f, -0.096f, -0.0785f), new Vector3(0f, -0.121f, -0.0885f) }, 4).Select((p, i) => { float t = i / 20f; return (p, Mathf.Lerp(0.0162f, 0.0186f, t) + (i == 20 ? -0.0012f : 0f), 0.0235f - 0.0035f * Mathf.Sin(t * Mathf.PI) + 0.0042f * t); }).Append((new Vector3(0f, -0.1285f, -0.0915f), 0.0142f, 0.0215f)).ToArray());
        foreach (int side in Sides)
        {
            Vector3 On(float down, float ahead, float out_) => new Vector3(side * out_, -0.022f, -0.049f) + Quaternion.Euler(22.5f, 0f, 0f) * new Vector3(0f, -down, ahead);
            f.Chequered(Ebony, On(0f, -0.0125f, 0.0163f), On(0f, 0.0125f, 0.0163f), On(0.076f, 0.0145f, 0.0182f), On(0.076f, -0.0145f, 0.0182f), Vector3.right * side, 7, 18, 0.0011f);
            f.Lathe(Worn, new Vector3(side * 0.0158f, -0.0555f, -0.0625f), Vector3.right * side, 16, (0f, 0.0075f), (0.0026f, 0.0075f), (0.0034f, 0.0062f));
            f.Screw(Worn, new Vector3(side * 0.0192f, -0.0555f, -0.0625f), Vector3.right * side, 0.0045f, 40f);
        }
        Guard(f, Steel, 0.014f, (0.016f, 0.06f), (-0.006f, 0.0585f), (-0.026f, 0.053f), (-0.042f, 0.042f), (-0.0505f, 0.022f), (-0.0475f, -0.004f), (-0.035f, -0.027f), (-0.028f, -0.034f));

        // Jacket and barrel; a collar behind, a nose in front.
        f.Pierced(Steel, new Vector3(0f, bore, 0.15f), 0.738f, 0.0232f, 0.0024f, 9, 0.054f, 27f);
        f.Lathe(Steel, new Vector3(0f, bore, 0.1435f), Vector3.forward, 24, (0f, 0.0268f), (0.0065f, 0.0268f), (0.0085f, 0.0248f), (0.0155f, 0.0248f), (0.017f, 0.0232f));
        f.Lathe(Steel, new Vector3(0f, bore, 0.8785f), Vector3.forward, 24, (0f, 0.0232f), (0.0012f, 0.0247f), (0.0165f, 0.0247f), (0.02f, 0.0222f), (0.0215f, 0.0165f), (0.0215f, 0.0125f));
        f.Lathe(Worn, new Vector3(0f, bore, 0.895f), Vector3.forward, 18, (0f, 0.0118f), (0.012f, 0.0118f), (0.0132f, 0.0105f), (0.0152f, 0.0105f), (0.0164f, 0.0118f), (0.0215f, 0.0118f), (0.023f, 0.0102f), (0.023f, 0.006f), (0.005f, 0.005f));

        CarryHandle(f, Ebony, Mg15Handle, bore, 0.0232f, 0.3f, 0.193f);

        // The legs come down when he sets it up.
        f.Lathe(Iron, new Vector3(0f, bore, 0.627f), Vector3.forward, 24, (0f, 0.0233f), (0.002f, 0.0264f), (0.0085f, 0.0264f), (0.0097f, 0.0252f), (0.0183f, 0.0252f), (0.0195f, 0.0264f), (0.026f, 0.0264f), (0.028f, 0.0233f));
        f.Turned(Iron, new Vector3(0f, 0.0375f, 0.641f), new Vector3(0.045f, 0.0225f, 0.0235f), Quaternion.identity, 0.0045f);
        HeadsBoth(f, 0.0226f, (0.641f, 0.0375f, 0.0048f));

        foreach (int side in Sides)
        {
            Facets leg = f.Part(side < 0 ? "LegLeft" : "LegRight");
            float x = side * 0.0168f;
            leg.Cut(Iron, x - 0.0062f, x + 0.0062f, 0.0016f, (0.652f, 0.0385f), (0.652f, 0.0245f), (0.4f, 0.0238f), (0.4f, 0.0362f));
            foreach (int face in Sides) leg.Turned(Dark, new Vector3(x + face * 0.0062f, 0.0307f, 0.515f), new Vector3(0.0006f, 0.0058f, 0.185f), Quaternion.identity, 0f);
            leg.Turned(Iron, new Vector3(x, 0.0285f, 0.3935f), new Vector3(0.0165f, 0.031f, 0.0135f), Quaternion.identity, 0.003f);
            leg.Lathe(Worn, new Vector3(x, 0.0265f, 0.388f), Vector3.back, 10, (0f, 0.0052f), (0.004f, 0.0048f), (0.021f, 0.0008f));
            Heads(leg, x + side * 0.0062f, (0.431f, 0.0305f, 0.0032f), (0.603f, 0.0312f, 0.0032f));
        }

        // The drum, its mouth up to the box, a strap over it.
        Facets m = f.Part("Mag");
        const float round = 0.068f, deep = 0.078f;
        Drum(m, new Vector3(-0.116f, 0.046f, 0.1f - deep * 0.5f), round, deep, 0.2f, 0.8f);
        m.Turned(Steel, new Vector3(-0.07f, 0.097f, 0.1f), new Vector3(0.042f, 0.02f, 0.066f), Quaternion.Euler(0f, 0f, 14f), 0.003f);
        m.Sweep(Leather, 8, 0.5f, Vector3.forward, false, Facets.Curve(new[] { new Vector3(-0.151f, 0.105f, 0.1f), new Vector3(-0.146f, 0.1185f, 0.1f), new Vector3(-0.124f, 0.127f, 0.1f), new Vector3(-0.102f, 0.1235f, 0.1f), new Vector3(-0.094f, 0.111f, 0.1f) }, 4).Select(p => (p, 0.0018f, 0.0085f)).ToArray());

        // High sights: over the box. The front one on a tower with holes in it.
        f.Cut(Iron, -0.0048f, 0.0048f, 0.0013f, Facets.Drawn(2, (0.858f, 0.0905f), (0.8625f, 0.1f), (0.8655f, 0.115f), (0.8665f, 0.1285f), (0.8795f, 0.1285f), (0.8805f, 0.115f), (0.8835f, 0.1f), (0.888f, 0.0905f)));
        foreach (int side in Sides) foreach ((float y, float r) in new[] { (0.0985f, 0.0042f), (0.1095f, 0.0036f), (0.1192f, 0.003f) }) f.Lathe(Dark, new Vector3(side * 0.0042f, y, 0.873f), Vector3.right * side, 12, (0f, r), (0.0009f, r));
        FrontSight(f, 0f, 0.127f, 0.15f, 0.873f);
        f.Turned(Iron, new Vector3(0f, 0.1235f, -0.1f), new Vector3(0.023f, 0.0115f, 0.062f), Quaternion.identity, 0.002f);
        f.Lathe(Worn, new Vector3(0.011f, 0.1255f, -0.095f), Vector3.right, 18, (0f, 0.0085f), (0.0072f, 0.0085f), (0.0085f, 0.0074f), (0.0085f, 0.0038f), (0.0072f, 0.0034f));
        for (int i = 0; i < 10; i++) f.Turned(Dark, new Vector3(0.0148f, 0.1255f, -0.095f) + Quaternion.Euler(i * 36f, 0f, 0f) * new Vector3(0f, 0.0085f, 0f), new Vector3(0.0062f, 0.0007f, 0.0012f), Quaternion.Euler(i * 36f, 0f, 0f), 0f);
        f.Turned(Iron, new Vector3(0f, 0.1345f, -0.08f), new Vector3(0.0175f, 0.0145f, 0.0036f), Quaternion.identity, 0.0008f);
        Notch(f, 0f, 0.15f, -0.08f, 0.0245f, 0.0065f);
    }

    // ---- Officer: Mars and Steyr M1912/P16 ----

    // The Mars, the strongest pistol of its day: a long barrel that runs back over the hand with
    // every shot, the spring in a box under it.
    private static void MarsParts(Facets f)
    {
        const float bore = 0.087f;

        // Frame: the grip's ends, the case over it, the box of the spring in front.
        f.Cut(Steel, -0.0118f, 0.0118f, 0.0026f, Facets.Drawn(3, (-0.034f, 0.045f), (0.036f, 0.045f), (0.0325f, 0.03f), (0.0265f, 0.01f), (0.0185f, -0.026f), (0.0105f, -0.0655f), (-0.02f, -0.063f), (-0.0485f, -0.0585f), (-0.0405f, -0.036f), (-0.0335f, -0.008f), (-0.0305f, 0.02f)));
        f.Cut(Steel, -0.0126f, 0.0126f, 0.0026f, (-0.071f, 0.0945f), (-0.0745f, 0.091f), (-0.0745f, 0.062f), (-0.064f, 0.0495f), (-0.034f, 0.0385f), (0.034f, 0.0385f), (0.046f, 0.0445f), (0.06f, 0.0495f), (0.071f, 0.0565f), (0.071f, 0.0915f), (0.066f, 0.0945f));
        f.Cut(Iron, -0.0088f, 0.0088f, 0.0016f, (0.064f, 0.0572f), (0.064f, 0.0785f), (0.184f, 0.0785f), (0.184f, 0.0622f), (0.1815f, 0.0572f));
        f.Turned(Iron, new Vector3(0f, 0.0602f, 0.124f), new Vector3(0.0205f, 0.0044f, 0.118f), Quaternion.identity, 0.0014f);

        // The plates on its sides, one let into the other along a stepped line.
        foreach (int side in Sides)
        {
            (float a, float b) = side < 0 ? (-0.0141f, -0.012f) : (0.012f, 0.0141f);
            f.Cut(Steel, a, b, 0.0007f, (-0.0725f, 0.0868f), (-0.0725f, 0.0605f), (-0.055f, 0.0562f), (-0.034f, 0.0618f), (0.0185f, 0.0618f), (0.0205f, 0.0645f), (0.0372f, 0.0645f), (0.039f, 0.0785f), (0.0425f, 0.0815f), (0.07f, 0.0815f), (0.07f, 0.0868f));
            f.Cut(Iron, a, b, 0.0007f, (-0.0535f, 0.0542f), (-0.0325f, 0.0598f), (0.0198f, 0.0598f), (0.022f, 0.0625f), (0.0372f, 0.0625f), (0.0372f, 0.0512f), (0.0325f, 0.0455f), (-0.043f, 0.0408f));
            f.Turned(Dark, new Vector3(side * 0.0087f, 0.0705f, 0.127f), new Vector3(0.001f, 0.0098f, 0.103f), Quaternion.identity, 0f);
            f.Turned(Iron, new Vector3(side * 0.0088f, 0.0705f, 0.127f), new Vector3(0.0016f, 0.0052f, 0.097f), Quaternion.identity, 0.0005f);
            f.Lathe(Worn, new Vector3(side * 0.0118f, 0.0522f, -0.0655f), Vector3.right * side, 18, (0f, 0.0072f), (0.0028f, 0.0072f), (0.0042f, 0.006f), (0.0048f, 0.0035f));
            Heads(f, side * 0.0136f, (-0.046f, 0.0512f, 0.0034f), (0.0295f, 0.0565f, 0.0034f), (0.0445f, 0.0742f, 0.0036f));
            f.Rivet(Worn, new Vector3(side * 0.0136f, 0.0528f, -0.0545f), Vector3.right * side, 0.002f);
            f.Rivet(Worn, new Vector3(side * 0.014f, 0.0625f, -0.029f), Vector3.right * side, 0.0018f);
        }

        // Rings: the guard, and the small one that is only there on this pistol.
        f.Sweep(Steel, 10, 0.55f, Vector3.right, true, Enumerable.Range(0, 24).Select(i => (new Vector3(0f, 0.0232f + Mathf.Sin(i * 15f * Mathf.Deg2Rad) * 0.0182f, 0.0468f + Mathf.Cos(i * 15f * Mathf.Deg2Rad) * 0.0178f), 0.0018f, 0.0058f)).ToArray());
        f.Sweep(Steel, 10, 0.55f, Vector3.right, true, Enumerable.Range(0, 20).Select(i => (new Vector3(0f, 0.0462f + Mathf.Sin(i * 18f * Mathf.Deg2Rad) * 0.0098f, 0.0688f + Mathf.Cos(i * 18f * Mathf.Deg2Rad) * 0.0098f), 0.0018f, 0.0052f)).ToArray());

        // Grips: chequered walnut in a smooth border, arched on top.
        foreach (int side in Sides)
        {
            (float a, float b) = side < 0 ? (-0.0162f, -0.0108f) : (0.0108f, 0.0162f);
            f.Cut(Walnut, a, b, 0.0022f, Facets.Drawn(3, (-0.0275f, 0.004f), (-0.0255f, 0.019f), (-0.0185f, 0.029f), (-0.0045f, 0.0335f), (0.0095f, 0.0318f), (0.0195f, 0.0238f), (0.0225f, 0.0125f), (0.0185f, -0.006f), (0.0125f, -0.032f), (0.0068f, -0.0595f), (-0.017f, -0.058f), (-0.0432f, -0.0532f), (-0.0365f, -0.033f), (-0.0308f, -0.012f)));
            f.Chequered(WalnutDark, new Vector3(side * 0.0163f, 0.022f, -0.0195f), new Vector3(side * 0.0163f, 0.022f, 0.0145f), new Vector3(side * 0.0163f, -0.05f, 0.0032f), new Vector3(side * 0.0163f, -0.0465f, -0.0355f), Vector3.right * side, 13, 24, 0.0009f);
            f.Lathe(Walnut, new Vector3(side * 0.0152f, -0.0098f, -0.0085f), Vector3.right * side, 18, (0f, 0.0072f), (0.0022f, 0.0072f), (0.003f, 0.0062f));
            f.Screw(Worn, new Vector3(side * 0.0182f, -0.0098f, -0.0085f), Vector3.right * side, 0.0044f, 80f);
        }

        // Behind: the bolt's end, the hammer with its spur; below: the plate and its ring.
        f.Lathe(Worn, new Vector3(0f, bore - 0.0005f, -0.0735f), Vector3.back, 18, (0f, 0.0074f), (0.0045f, 0.0074f), (0.0055f, 0.0064f), (0.0075f, 0.0064f), (0.0085f, 0.0074f), (0.0115f, 0.0074f), (0.013f, 0.006f));
        f.Cut(Worn, -0.0038f, 0.0038f, 0.0009f, Facets.Drawn(3, (-0.0725f, 0.062f), (-0.0765f, 0.0745f), (-0.0835f, 0.0925f), (-0.0878f, 0.0965f), (-0.0868f, 0.0885f), (-0.0825f, 0.074f), (-0.0785f, 0.06f)));
        f.Cut(Worn, -0.0042f, 0.0042f, 0.001f, Facets.Drawn(3, (-0.066f, 0.055f), (-0.0765f, 0.0535f), (-0.0855f, 0.0555f), (-0.0925f, 0.0525f), (-0.0908f, 0.0498f), (-0.0835f, 0.0505f), (-0.0745f, 0.0478f), (-0.066f, 0.0482f)));
        f.Turned(Worn, new Vector3(0f, -0.0635f, -0.0385f), new Vector3(0.0165f, 0.0036f, 0.0185f), Quaternion.Euler(9f, 0f, 0f), 0.0011f);
        f.Ring(Worn, new Vector3(0f, -0.0735f, -0.0425f), Vector3.right, 0.0066f, 0.0013f, 18, 8);

        // Barrel with its rib, the eight-sided piece behind it, sights: all of it runs back.
        Facets s = f.Part("Slide");
        s.Lathe(Steel, new Vector3(0f, bore, 0.03f), Vector3.forward, 20, (0f, 0.0086f), (0.05f, 0.0086f), (0.058f, 0.0076f), (0.06f, 0.0072f), (0.1925f, 0.0068f), (0.194f, 0.0058f), (0.194f, 0.0044f), (0.17f, 0.0042f));
        s.Turned(Steel, new Vector3(0f, bore + 0.0022f, 0.0015f), new Vector3(0.0192f, 0.0125f, 0.064f), Quaternion.identity, 0.0036f);
        s.Cut(Steel, -0.0072f, 0.0072f, 0.0022f, (0.03f, 0.0905f), (0.03f, 0.0955f), (0.068f, 0.0945f), (0.078f, 0.093f), (0.078f, 0.09f));
        s.Turned(Steel, new Vector3(0f, bore + 0.0066f, 0.138f), new Vector3(0.0044f, 0.0026f, 0.142f), Quaternion.Euler(0.35f, 0f, 0f), 0.0008f);
        s.Cut(Worn, -0.0014f, 0.0014f, 0.0003f, Facets.Drawn(2, (0.202f, 0.0935f), (0.2085f, 0.0975f), (0.214f, 0.1045f), (0.218f, 0.1045f), (0.2205f, 0.0985f), (0.2212f, 0.0925f)));
        f.Cut(Iron, -0.0082f, 0.0082f, 0.0011f, Facets.Drawn(2, (-0.036f, 0.0935f), (-0.034f, 0.0992f), (-0.0265f, 0.1005f), (-0.019f, 0.099f), (-0.008f, 0.0952f), (-0.004f, 0.0935f)));
        Notch(f, 0f, 0.1045f, -0.0265f, 0.0072f);
        Silencer(s, new Vector3(0f, bore, 0.2045f), 0.0068f);
        PistolMagazine(f, new Vector3(0f, -0.06f, -0.0195f), 16.7f, 0.0158f, 0.0405f);
    }

    // Steyr's M1912 as the P16: made to go on firing in 1916, with a magazine longer than its grip.
    private static void SteyrAutoParts(Facets f)
    {
        // Frame and guard.
        f.Cut(Steel, -0.0118f, 0.0118f, 0.0024f, Facets.Drawn(2, (-0.039f, 0.0485f), (0.02f, 0.049f), (0.09f, 0.049f), (0.09f, 0.0425f), (0.078f, 0.0388f), (0.044f, 0.0385f), (0.036f, 0.033f), (0.0325f, 0.022f), (0.0235f, -0.018f), (0.0142f, -0.0615f), (-0.01f, -0.0595f), (-0.0368f, -0.0572f), (-0.0312f, -0.026f), (-0.0268f, 0.008f), (-0.0285f, 0.024f), (-0.0395f, 0.036f)));
        f.Sweep(Steel, 10, 0.55f, Vector3.right, false, Facets.Curve(new[] { new Vector3(0f, 0.011f, 0.0275f), new Vector3(0f, 0.0062f, 0.0415f), new Vector3(0f, 0.0072f, 0.056f), new Vector3(0f, 0.0138f, 0.0695f), new Vector3(0f, 0.0245f, 0.0762f), new Vector3(0f, 0.0345f, 0.0752f), new Vector3(0f, 0.0405f, 0.0705f) }, 4).Select(p => (p, 0.0017f, 0.0056f)).ToArray());
        f.Turned(Iron, new Vector3(0f, 0.0447f, 0.126f), new Vector3(0.0215f, 0.0036f, 0.074f), Quaternion.identity, 0.0012f);

        // Grips: ribbed aslant in a raised border.
        foreach (int side in Sides)
        {
            (float a, float b) = side < 0 ? (-0.0152f, -0.0108f) : (0.0108f, 0.0152f);
            f.Cut(Ebony, a, b, 0.0019f, Facets.Drawn(2, (-0.0215f, 0.032f), (0.004f, 0.0335f), (0.0265f, 0.032f), (0.0242f, 0.015f), (0.0168f, -0.0205f), (0.0092f, -0.0542f), (-0.0115f, -0.0545f), (-0.0325f, -0.052f), (-0.0278f, -0.022f), (-0.0225f, 0.01f)));
            float x = side * 0.0153f;
            f.Ribbed(Ebony, new Vector3(x, 0.0265f, -0.0178f), new Vector3(x, 0.0275f, 0.0208f), new Vector3(x, -0.0455f, 0.0058f), new Vector3(x, -0.0438f, -0.0268f), Vector3.right * side, 30, 0.0012f);
            foreach ((Vector3 p, Vector3 q) in new[] { (new Vector3(x, 0.0275f, -0.019f), new Vector3(x, 0.0285f, 0.0222f)), (new Vector3(x, 0.0285f, 0.0222f), new Vector3(x, -0.0468f, 0.0068f)), (new Vector3(x, -0.0468f, 0.0068f), new Vector3(x, -0.045f, -0.0282f)), (new Vector3(x, -0.045f, -0.0282f), new Vector3(x, 0.0275f, -0.019f)) }) f.Tube(Ebony, p, q, 0.0013f, 0.0013f, 8);
            f.Screw(Worn, new Vector3(side * 0.0154f, -0.0498f, -0.0115f), Vector3.right * side, 0.0026f, 20f);
            f.Lathe(Worn, new Vector3(side * 0.0112f, 0.0378f, -0.0338f), Vector3.right * side, 16, (0f, 0.0052f), (0.0018f, 0.0052f), (0.0028f, 0.0042f));
            f.Turned(Dark, new Vector3(side * 0.0141f, 0.0378f, -0.0338f), new Vector3(0.0006f, 0.0011f, 0.0082f), Quaternion.Euler(50f, 0f, 0f), 0f);
            f.Rivet(Worn, new Vector3(side * 0.0117f, 0.0432f, -0.0235f), Vector3.right * side, 0.0021f);
            f.Rivet(Worn, new Vector3(side * 0.0117f, 0.0412f, 0.0482f), Vector3.right * side, 0.0021f);
            f.Turned(Dark, new Vector3(side * 0.0118f, 0.0386f, 0.0125f), new Vector3(0.0006f, 0.0009f, 0.056f), Quaternion.Euler(0f, 0f, 0f), 0f);
        }

        // Hammer, safety, what sets it to go on firing, the loop for the cord.
        f.Cut(Worn, -0.0036f, 0.0036f, 0.0008f, Facets.Drawn(3, (-0.0315f, 0.0465f), (-0.0368f, 0.0585f), (-0.0425f, 0.0632f), (-0.0525f, 0.0622f), (-0.0548f, 0.0648f), (-0.0465f, 0.069f), (-0.0385f, 0.072f), (-0.0308f, 0.068f), (-0.0275f, 0.052f)));
        for (int i = 0; i < 4; i++) f.Turned(Dark, new Vector3(0f, 0.0668f + i * 0.001f, -0.0512f + i * 0.0027f), new Vector3(0.0066f, 0.0007f, 0.0009f), Quaternion.Euler(-20f, 0f, 0f), 0f);
        f.Lathe(Worn, new Vector3(0.0115f, 0.0432f, 0.0565f), Vector3.right, 16, (0f, 0.0052f), (0.0028f, 0.0052f), (0.0038f, 0.0042f));
        f.Turned(Worn, new Vector3(0.0148f, 0.0432f, 0.0635f), new Vector3(0.0022f, 0.0038f, 0.0145f), Quaternion.identity, 0.0008f);
        f.Turned(Worn, new Vector3(-0.0134f, 0.0425f, -0.0185f), new Vector3(0.0032f, 0.0052f, 0.019f), Quaternion.Euler(-12f, 0f, 0f), 0.001f);
        f.Lathe(Worn, new Vector3(-0.0115f, 0.0412f, -0.0258f), Vector3.left, 14, (0f, 0.0042f), (0.0032f, 0.0042f), (0.004f, 0.0034f));
        f.Sweep(Iron, 8, 0.7f, Vector3.right, true, new[] { new Vector3(0f, -0.0592f, -0.0345f), new Vector3(0f, -0.0665f, -0.0365f), new Vector3(0f, -0.0702f, -0.0405f), new Vector3(0f, -0.0702f, -0.046f), new Vector3(0f, -0.0655f, -0.0482f), new Vector3(0f, -0.0585f, -0.0455f) }.Select(p => (p, 0.0014f, 0.0042f)).ToArray());

        f.Lathe(Worn, new Vector3(0f, 0.0625f, 0.06f), Vector3.forward, 20, (0f, 0.0078f), (0.104f, 0.0078f), (0.1125f, 0.0076f), (0.114f, 0.0064f), (0.114f, 0.0045f), (0.09f, 0.0042f));

        // Slide: low at the breech, a hump before it, the opening, the long front.
        Facets s = f.Part("Slide");
        s.Cut(Steel, -0.0126f, 0.0126f, 0.0028f, Facets.Drawn(1, (-0.0325f, 0.0485f), (-0.0372f, 0.0585f), (-0.0365f, 0.068f), (-0.0325f, 0.071f), (0.0305f, 0.071f), (0.0332f, 0.0768f), (0.0455f, 0.0768f), (0.0495f, 0.0695f), (0.0728f, 0.0685f), (0.0775f, 0.0735f), (0.1605f, 0.0735f), (0.1635f, 0.071f), (0.1635f, 0.0465f), (0.0935f, 0.0465f), (0.0905f, 0.0485f)));
        // Its rounded top, and the breech's.
        s.Stock(Steel, 20, 0.85f, (0.0772f, 0.0672f, 0.0098f, 0.0086f), (0.0782f, 0.0672f, 0.0108f, 0.0096f), (0.1618f, 0.0672f, 0.0108f, 0.0096f), (0.1632f, 0.0672f, 0.0098f, 0.0086f));
        s.Stock(Iron, 20, 0.85f, (-0.0322f, 0.0655f, 0.0092f, 0.0072f), (-0.031f, 0.0655f, 0.0104f, 0.0084f), (0.031f, 0.0655f, 0.0104f, 0.0084f));
        s.Turned(Iron, new Vector3(0f, 0.0705f, -0.0185f), new Vector3(0.0242f, 0.0172f, 0.0148f), Quaternion.identity, 0.0024f);

        foreach (int side in Sides)
        {
            for (int i = 0; i < 6; i++) s.Turned(Iron, new Vector3(side * 0.0121f, 0.0692f, -0.0242f + i * 0.0023f), new Vector3(0.0018f, 0.0162f, 0.0012f), Quaternion.identity, 0.0004f);
            s.Turned(Dark, new Vector3(side * 0.0126f, 0.0502f, 0.0465f), new Vector3(0.0006f, 0.0009f, 0.165f), Quaternion.identity, 0f);
            s.Cut(Iron, side < 0 ? -0.0142f : 0.0122f, side < 0 ? -0.0122f : 0.0142f, 0.0007f, Facets.Drawn(2, (0.131f, 0.0465f), (0.1305f, 0.0525f), (0.1335f, 0.0575f), (0.1395f, 0.0586f), (0.1482f, 0.0586f), (0.1545f, 0.0575f), (0.1568f, 0.0525f), (0.1562f, 0.0465f)));
            s.Turned(Worn, new Vector3(side * 0.0142f, 0.0521f, 0.1436f), new Vector3(0.0014f, 0.0058f, 0.0125f), Quaternion.identity, 0.0005f);
            s.Turned(Dark, new Vector3(side * 0.0143f, 0.0521f, 0.1436f), new Vector3(0.0016f, 0.003f, 0.0082f), Quaternion.identity, 0f);
        }

        s.Turned(Dark, new Vector3(0.0035f, 0.0692f, 0.0612f), new Vector3(0.0152f, 0.0032f, 0.0225f), Quaternion.identity, 0f);
        s.Turned(Iron, new Vector3(0f, 0.0772f, 0.1498f), new Vector3(0.0062f, 0.0024f, 0.0155f), Quaternion.identity, 0.0008f);
        s.Cut(Worn, -0.0014f, 0.0014f, 0.0003f, (0.143f, 0.0775f), (0.1472f, 0.0855f), (0.1515f, 0.0855f), (0.1555f, 0.0775f));
        Notch(s, 0f, 0.0855f, -0.0165f, 0.0072f);
        Silencer(f, new Vector3(0f, 0.0625f, 0.1658f), 0.0078f);
        PistolMagazine(f, new Vector3(0f, -0.0545f, -0.0105f), 11.5f, 0.0155f, 0.0375f);
    }
}
