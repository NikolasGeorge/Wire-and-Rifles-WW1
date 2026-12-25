using System.Linq;
using UnityEngine;

// The shapes of everything made in code: the elites' things (SoldierAnimationSetup.Elites.
// cs) and the small ones (Gadgets.cs), as detailed as the packs' own (the user's wish; a
// rifle of theirs has 2800 triangles, a machine gun 7300). Metres; guns point along +z.
public static partial class SoldierAnimationSetup
{
    // As muted as the packs' palette.
    private static readonly Color Brass = new Color(0.5f, 0.41f, 0.235f), Steel = new Color(0.235f, 0.25f, 0.26f), Worn = new Color(0.37f, 0.385f, 0.39f),
        Walnut = new Color(0.34f, 0.262f, 0.182f), WalnutDark = new Color(0.262f, 0.2f, 0.142f), Red = new Color(0.5f, 0.135f, 0.105f), Cream = new Color(0.665f, 0.625f, 0.52f),
        Glass = new Color(0.56f, 0.64f, 0.625f), Leather = new Color(0.235f, 0.17f, 0.118f), Olive = new Color(0.29f, 0.305f, 0.215f), Field = new Color(0.325f, 0.345f, 0.305f),
        Plank = new Color(0.37f, 0.312f, 0.232f), PlankDark = new Color(0.3f, 0.252f, 0.187f), Straw = new Color(0.51f, 0.44f, 0.285f), Dark = new Color(0.05f, 0.05f, 0.05f),
        Cord = new Color(0.36f, 0.262f, 0.17f), Iron = new Color(0.3f, 0.3f, 0.29f);

    private static readonly int[] Sides = { -1, 1 };

    // ---- The Tank Hunter's Tankgewehr ----

    // A Mauser grown to a man's height: long stepped barrel, a pistol grip of its own, a
    // machine gun's bipod.
    private static void TankGewehrParts(Facets f)
    {
        // Stock from the butt to its nose, the grip, the plate on the butt.
        f.Stock(Walnut, 14, 0.62f, (-0.45f, -0.066f, 0.0225f, 0.064f), (-0.44f, -0.066f, 0.0255f, 0.0685f), (-0.38f, -0.059f, 0.0268f, 0.065f), (-0.32f, -0.049f, 0.0258f, 0.057f),
            (-0.27f, -0.037f, 0.0242f, 0.046f), (-0.23f, -0.026f, 0.0228f, 0.036f), (-0.195f, -0.019f, 0.0225f, 0.0318f), (-0.16f, -0.014f, 0.0248f, 0.0318f), (-0.125f, -0.011f, 0.0282f, 0.0335f),
            (-0.06f, -0.009f, 0.0312f, 0.035f), (0.05f, -0.008f, 0.0322f, 0.035f), (0.17f, -0.007f, 0.0316f, 0.033f), (0.3f, -0.004f, 0.0296f, 0.03f), (0.41f, -0.001f, 0.0275f, 0.0272f),
            (0.47f, 0.001f, 0.0258f, 0.0252f), (0.487f, 0.003f, 0.021f, 0.02f));
        f.Stock(Steel, 14, 0.62f, (-0.46f, -0.0665f, 0.0215f, 0.0655f), (-0.457f, -0.0665f, 0.0262f, 0.0695f), (-0.447f, -0.0665f, 0.0262f, 0.0695f));
        foreach (float y in new[] { -0.03f, -0.105f }) f.Screw(Worn, new Vector3(0f, y, -0.46f), Vector3.back, 0.006f, y * 900f);
        f.Sweep(Walnut, 12, 0.7f, Vector3.forward, false, (new Vector3(0f, -0.028f, -0.1f), 0.0225f, 0.03f), (new Vector3(0f, -0.05f, -0.108f), 0.0205f, 0.0255f), (new Vector3(0f, -0.078f, -0.12f), 0.0208f, 0.0245f),
            (new Vector3(0f, -0.106f, -0.132f), 0.0222f, 0.0262f), (new Vector3(0f, -0.13f, -0.141f), 0.0228f, 0.0272f), (new Vector3(0f, -0.143f, -0.145f), 0.0185f, 0.022f));
        foreach (int side in Sides)
        {
            foreach (float z in new[] { -0.045f, 0.085f }) f.Screw(Worn, new Vector3(side * 0.0318f, -0.004f, z), Vector3.right * side, 0.0062f, z * 700f);
            f.Screw(Worn, new Vector3(side * 0.0212f, -0.088f, -0.124f), Vector3.right * side, 0.005f, 65f);
            // The groove for the fingers along the fore-end.
            f.Sweep(WalnutDark, 8, 0.6f, Vector3.up, false, (new Vector3(side * 0.0312f, 0.004f, 0.13f), 0.0012f, 0.001f), (new Vector3(side * 0.0312f, 0.004f, 0.14f), 0.0022f, 0.0045f),
                (new Vector3(side * 0.0294f, 0.005f, 0.27f), 0.0022f, 0.0045f), (new Vector3(side * 0.0292f, 0.005f, 0.28f), 0.0012f, 0.001f));
        }

        // Barrel in steps, open at the muzzle; receiver with its bridge and ring.
        f.Lathe(Steel, new Vector3(0f, 0.03f, 0.1f), Vector3.forward, 18, (0f, 0.0238f), (0.058f, 0.0238f), (0.066f, 0.0215f), (0.27f, 0.0207f), (0.278f, 0.0188f), (0.56f, 0.0176f), (0.567f, 0.0166f),
            (0.945f, 0.0152f), (0.948f, 0.0176f), (0.986f, 0.0176f), (0.989f, 0.0152f), (1.014f, 0.0148f), (1.02f, 0.0132f), (1.02f, 0.0085f), (0.995f, 0.0078f));
        f.Lathe(Dark, new Vector3(0f, 0.03f, 1.096f), Vector3.forward, 14, (0f, 0.0079f), (0.0004f, 0.0079f));
        f.Lathe(Steel, new Vector3(0f, 0.03f, -0.135f), Vector3.forward, 18, (0f, 0.0238f), (0.004f, 0.0272f), (0.046f, 0.0272f), (0.05f, 0.0252f), (0.05f, 0.0152f));
        TankGewehrChamber(f);
        f.Turned(Steel, new Vector3(-0.0275f, 0.033f, -0.1f), new Vector3(0.009f, 0.015f, 0.046f), Quaternion.identity, 0.003f);
        f.Screw(Worn, new Vector3(-0.0322f, 0.033f, -0.088f), Vector3.left, 0.0045f, 10f);

        // The bolt: it moves by itself.
        Facets b = f.Part("Bolt");
        b.Lathe(Worn, new Vector3(0f, 0.03f, -0.212f), Vector3.forward, 14, (0f, 0.0075f), (0.003f, 0.0118f), (0.018f, 0.0128f), (0.021f, 0.0174f), (0.05f, 0.0174f), (0.054f, 0.0142f), (0.236f, 0.0142f), (0.237f, 0.0128f), (0.241f, 0.0128f), (0.242f, 0.0142f), (0.253f, 0.0142f), (0.255f, 0.0126f), (0.255f, 0.0108f), (0.253f, 0.0106f));
        // Its head: the hollow for the round, the pin, two lugs, the long claw at its side.
        b.Lathe(Dark, new Vector3(0f, 0.03f, 0.0412f), Vector3.forward, 14, (0f, 0.0106f), (0.0004f, 0f));
        b.Lathe(Worn, new Vector3(0f, 0.03f, 0.0412f), Vector3.forward, 8, (0f, 0.0017f), (0.0018f, 0.0012f));
        foreach (int side in Sides) b.Turned(Steel, new Vector3(0f, 0.03f + side * 0.0146f, 0.0335f), new Vector3(0.0095f, 0.0035f, 0.0115f), Quaternion.identity, 0.0011f);
        b.Turned(Steel, new Vector3(0.0138f, 0.0345f, -0.005f), new Vector3(0.0032f, 0.0062f, 0.092f), Quaternion.Euler(0f, 0f, 18f), 0.001f);
        b.Ring(Steel, new Vector3(0f, 0.03f, -0.018f), Vector3.forward, 0.0145f, 0.0009f, 14, 4);
        for (int i = 0; i < 4; i++) b.Ring(Steel, new Vector3(0f, 0.03f, -0.185f + i * 0.006f), Vector3.forward, 0.0172f, 0.0011f, 14, 4);
        b.Cut(Worn, -0.0035f, 0.0035f, 0.001f, (-0.2f, 0.041f), (-0.203f, 0.058f), (-0.196f, 0.064f), (-0.184f, 0.063f), (-0.18f, 0.052f), (-0.182f, 0.041f));
        b.Sweep(Worn, 10, 0.9f, Vector3.forward, false, (new Vector3(0.008f, 0.031f, -0.107f), 0.0075f, 0.0105f), (new Vector3(0.03f, 0.029f, -0.107f), 0.0072f, 0.0092f), (new Vector3(0.048f, 0.022f, -0.108f), 0.0062f, 0.0068f),
            (new Vector3(0.063f, 0.008f, -0.11f), 0.0055f, 0.0057f), (new Vector3(0.0725f, -0.007f, -0.112f), 0.0052f, 0.0052f));
        b.Ball(Worn, new Vector3(0.0765f, -0.015f, -0.113f), 0.0128f, 12, 7);

        // Guard, trigger, the screws under it.
        f.Strap(Steel, 0f, 0.013f, 0.0036f, 3, (-0.0435f, 0.05f), (-0.0465f, 0.028f), (-0.062f, 0.016f), (-0.0755f, -0.004f), (-0.0775f, -0.03f), (-0.069f, -0.053f), (-0.052f, -0.0655f), (-0.041f, -0.071f));
        f.Part("Trigger").Strap(Worn, 0f, 0.0065f, 0.0048f, 3, (-0.034f, -0.018f), (-0.046f, -0.022f), (-0.058f, -0.02f), (-0.0665f, -0.012f));
        f.Screw(Worn, new Vector3(0f, -0.0455f, 0.043f), Vector3.down, 0.005f, 20f);

        // Bands round stock and barrel, with a swivel under the first and at the butt.
        foreach (float z in new[] { 0.262f, 0.43f })
        {
            f.Stock(Steel, 14, 0.7f, (z, 0.011f, 0.0322f, 0.0425f), (z + 0.003f, 0.011f, 0.0338f, 0.0445f), (z + 0.015f, 0.011f, 0.0332f, 0.0435f), (z + 0.018f, 0.011f, 0.0312f, 0.0415f));
            foreach (int side in Sides) f.Screw(Worn, new Vector3(side * 0.0334f, 0.008f, z + 0.009f), Vector3.right * side, 0.0042f, z * 500f);
        }
        f.Ring(Worn, new Vector3(0f, -0.045f, 0.271f), Vector3.forward, 0.0125f, 0.0022f, 14);
        f.Turned(Steel, new Vector3(0f, -0.1115f, -0.355f), new Vector3(0.017f, 0.008f, 0.034f), Quaternion.Euler(-11f, 0f, 0f), 0.002f);
        f.Ring(Worn, new Vector3(0f, -0.124f, -0.355f), Vector3.forward, 0.0125f, 0.0022f, 14);
        f.Sweep(Leather, 8, 0.45f, Vector3.right, false, SlingPath());

        // Rear sight: bed, leaf with its slider, notch. Front: ring, foot, blade.
        f.Cut(Steel, -0.0125f, 0.0125f, 0.0015f, (0.118f, 0.049f), (0.118f, 0.062f), (0.126f, 0.0665f), (0.15f, 0.0645f), (0.236f, 0.0585f), (0.243f, 0.049f));
        f.Turned(Worn, new Vector3(0f, 0.0662f, 0.182f), new Vector3(0.0165f, 0.0045f, 0.108f), Quaternion.Euler(3f, 0f, 0f), 0.0012f);
        f.Turned(Steel, new Vector3(0f, 0.0665f, 0.19f), new Vector3(0.0285f, 0.0095f, 0.0135f), Quaternion.Euler(3f, 0f, 0f), 0.002f);
        foreach (int side in Sides)
        {
            f.Lathe(Worn, new Vector3(side * 0.0135f, 0.0665f, 0.19f), Vector3.right * side, 10, (0f, 0.0042f), (0.005f, 0.0042f), (0.006f, 0.0034f));
            f.Cut(Steel, side * 0.0068f - 0.0037f, side * 0.0068f + 0.0037f, 0.0009f, (0.127f, 0.066f), (0.127f, 0.0785f), (0.131f, 0.0805f), (0.136f, 0.0785f), (0.137f, 0.066f));
        }
        f.Turned(Steel, new Vector3(0f, 0.0695f, 0.1315f), new Vector3(0.0205f, 0.0065f, 0.0085f), Quaternion.identity, 0.001f);
        f.Cut(Steel, -0.0072f, 0.0072f, 0.0015f, (1.05f, 0.043f), (1.054f, 0.0525f), (1.062f, 0.0555f), (1.079f, 0.0555f), (1.085f, 0.0525f), (1.088f, 0.043f));
        f.Cut(Worn, -0.0029f, 0.0029f, 0.0007f, (1.058f, 0.054f), (1.065f, 0.081f), (1.071f, 0.082f), (1.077f, 0.081f), (1.08f, 0.054f));

        // The telescope (the user's wish), high over the bolt on two mounts.
        Telescope(f, new Vector3(0f, 0.106f, 0f), 1f, (-0.108f, 0.052f), (0.058f, 0.052f));

        // The bipod: saddle, two legs with their braces, feet to stand on and spikes.
        f.Cut(Steel, -0.021f, 0.021f, 0.004f, (0.384f, -0.022f), (0.382f, -0.036f), (0.39f, -0.046f), (0.43f, -0.046f), (0.438f, -0.036f), (0.436f, -0.022f));
        f.Lathe(Worn, new Vector3(-0.027f, -0.0375f, 0.41f), Vector3.right, 12, (0f, 0.0055f), (0.003f, 0.0072f), (0.051f, 0.0072f), (0.054f, 0.0055f));
        foreach (int side in Sides)
        {
            Vector3 hip = new Vector3(side * 0.02f, -0.041f, 0.41f), foot = new Vector3(side * 0.168f, -0.305f, 0.45f), way = foot - hip;
            f.Sweep(Steel, 10, 0.75f, Vector3.forward, false, (hip, 0.0092f, 0.0125f), (hip + way * 0.08f, 0.0082f, 0.0105f), (hip + way * 0.52f, 0.0072f, 0.0088f), (hip + way * 0.53f, 0.0088f, 0.0104f), (hip + way * 0.58f, 0.0088f, 0.0104f),
                (hip + way * 0.59f, 0.0062f, 0.0072f), (foot, 0.006f, 0.007f));
            f.Lathe(Steel, foot + Vector3.up * 0.006f, Vector3.down, 14, (0f, 0.012f), (0.003f, 0.0235f), (0.0055f, 0.0265f), (0.0095f, 0.0265f), (0.011f, 0.022f));
            f.Lathe(Worn, foot, Vector3.down, 10, (0f, 0.009f), (0.014f, 0.0068f), (0.042f, 0f));
            f.Rivet(Worn, hip + way * 0.55f + Vector3.back * 0.0105f, Vector3.back, 0.0042f);
        }
        Vector3 brace = new Vector3(0.0805f, -0.149f, 0.4263f);
        f.Sweep(Steel, 8, 0.5f, Vector3.up, false, (new Vector3(-brace.x, brace.y, brace.z), 0.0022f, 0.0055f), (new Vector3(0f, brace.y - 0.012f, brace.z), 0.0022f, 0.0055f), (brace, 0.0022f, 0.0055f));
    }

    // A telescope of the time round `tube`, the eye behind it at -z: brass rings, two drums, blued.
    // k: how large; mounts: where along the gun, and how far down each reaches.
    private static void Telescope(Facets f, Vector3 tube, float k, params (float z, float low)[] mounts)
    {
        var o = new Facets { fine = true };
        o.Lathe(Steel, Vector3.back * 0.2f, Vector3.forward, 20, (0.012f, 0.0165f), (0f, 0.0175f), (0f, 0.0205f), (0.003f, 0.0215f), (0.034f, 0.0215f), (0.052f, 0.0152f), (0.055f, 0.0142f), (0.232f, 0.0142f), (0.236f, 0.0155f), (0.262f, 0.0225f), (0.312f, 0.0232f), (0.316f, 0.0222f), (0.316f, 0.0192f), (0.302f, 0.0185f));
        o.Lathe(Lens, Vector3.back * 0.189f, Vector3.back, 20, (0f, 0.0168f), (0.002f, 0.012f), (0.003f, 0f));
        o.Lathe(Lens, Vector3.forward * 0.1025f, Vector3.forward, 20, (0f, 0.0188f), (0.003f, 0.013f), (0.0045f, 0f));
        foreach (float z in new[] { -0.192f, -0.172f, 0.106f }) o.Ring(Brass, Vector3.forward * z, Vector3.forward, z > 0f ? 0.0228f : 0.0212f, 0.0016f, 20, 5);
        o.Turned(Steel, new Vector3(0f, 0f, -0.022f), new Vector3(0.036f, 0.036f, 0.034f), Quaternion.identity, 0.007f);
        foreach (Vector3 way in new[] { Vector3.up, Vector3.left })
        {
            Vector3 cap = new Vector3(0f, 0f, -0.022f) + way * 0.016f;
            o.Lathe(Steel, cap, way, 18, (0f, 0.0105f), (0.004f, 0.0105f), (0.005f, 0.0122f), (0.015f, 0.0122f), (0.0165f, 0.0108f));
            Quaternion turn = Quaternion.LookRotation(way, Vector3.forward);
            for (int i = 0; i < 14; i++) o.Turned(Worn, cap + way * 0.01f + turn * Quaternion.Euler(0f, 0f, i * 360f / 14f) * Vector3.up * 0.0121f, new Vector3(0.0016f, 0.0014f, 0.009f), turn * Quaternion.Euler(0f, 0f, i * 360f / 14f), 0f);
            o.Turned(Brass, cap + way * 0.0168f, new Vector3(0.0014f, 0.015f, 0.0008f), turn, 0f);
        }
        f.Part("Optic", o.In(Matrix4x4.TRS(tube, Quaternion.identity, Vector3.one * k)));

        foreach ((float z, float low) in mounts)
        {
            float top = tube.y - 0.009f * k, waist = Mathf.Lerp(low, top, 0.44f), neck = Mathf.Lerp(low, top, 0.8f);
            Vector3 at = new Vector3(tube.x, tube.y, z);
            f.Cut(Steel, -0.0085f * k, 0.0085f * k, 0.0018f, (z - 0.012f * k, low), (z - 0.01f * k, waist), (z - 0.0075f * k, neck), (z - 0.0075f * k, top), (z + 0.0075f * k, top), (z + 0.0075f * k, neck), (z + 0.01f * k, waist), (z + 0.012f * k, low));
            f.Lathe(Steel, at + Vector3.back * 0.0085f * k, Vector3.forward, 18, new[] { (0f, 0.0145f), (0f, 0.0172f), (0.0015f, 0.0184f), (0.0155f, 0.0184f), (0.017f, 0.0172f), (0.017f, 0.0145f) }.Select(p => (p.Item1 * k, p.Item2 * k)).ToArray());

            foreach (int side in Sides)
            {
                f.Turned(Steel, at + new Vector3(side * 0.0205f, 0f, 0f) * k, new Vector3(0.0075f, 0.0115f, 0.015f) * k, Quaternion.identity, 0.0018f);
                f.Screw(Worn, at + new Vector3(side * 0.0205f, 0.0058f, 0f) * k, Vector3.up, 0.0032f * k, z * 900f + side * 20f);
                f.Screw(Worn, new Vector3(side * 0.0086f * k, Mathf.Lerp(low, top, 0.31f), z), Vector3.right * side, 0.0042f * k, z * 700f);
            }
        }
    }

    // Open at the top between its bridge and its ring, where the round is laid in: a trough with
    // thick walls (lower at the right, for the case to fly out), at the front the mouth of the
    // chamber with the ramp up to it. The bolt lies in it when it is shut.
    private static void TankGewehrChamber(Facets f)
    {
        const float back = -0.086f, front = 0.046f, axis = 0.03f;
        Vector3 On(float degrees, float r, float z) => new Vector3(Mathf.Sin(degrees * Mathf.Deg2Rad) * r, axis + Mathf.Cos(degrees * Mathf.Deg2Rad) * r, z);
        f.Sheet(Steel, (u, v) => On(u, 0.0252f, v), new Vector2(66f, 312f), new Vector2(back, front), 14, 5, 0.0084f, new Vector3(0f, axis, (back + front) * 0.5f), 0f, Iron);

        // The rims, worn bright by every round.
        foreach (float degrees in new[] { 66f, 312f })
            f.Sweep(Worn, 6, 0.8f, On(degrees, 1f, 0f) - On(0f, 0f, 0f), false, (On(degrees, 0.0212f, back + 0.003f), 0.0036f, 0.0011f), (On(degrees, 0.0212f, front - 0.003f), 0.0036f, 0.0011f));

        // Two grooves for the lugs, dark at the bottom of it.
        foreach (float degrees in new[] { 150f, 210f }) f.Turned(Dark, On(degrees, 0.0166f, (back + front) * 0.5f), new Vector3(0.0045f, 0.0008f, front - back - 0.012f), Quaternion.Euler(0f, 0f, -degrees), 0f);

        // The ring over the chamber, its mouth and the dark in it.
        f.Lathe(Steel, new Vector3(0f, axis, front - 0.001f), Vector3.forward, 18, (0f, 0.0118f), (0f, 0.0268f), (0.0025f, 0.0288f), (0.0535f, 0.0288f), (0.0615f, 0.0244f));
        f.Lathe(Dark, new Vector3(0f, axis, front - 0.0008f), Vector3.back, 16, (0f, 0.012f), (0.0004f, 0f));
        f.Ring(Worn, new Vector3(0f, axis, front - 0.0012f), Vector3.forward, 0.0126f, 0.0013f, 18, 6);
        f.Cut(Worn, -0.0062f, 0.0062f, 0.0008f, (front - 0.02f, axis - 0.0172f), (front - 0.001f, axis - 0.0172f), (front - 0.001f, axis - 0.0122f), (front - 0.004f, axis - 0.0126f));

        // The stamps on the ring, the bolt's stop at the left.
        foreach (float z in new[] { 0.082f, 0.0885f }) f.Turned(Dark, new Vector3(0f, axis + 0.0288f, z), new Vector3(0.0125f, 0.0005f, 0.0012f), Quaternion.identity, 0f);
        f.Turned(Worn, On(286f, 0.0268f, back + 0.02f), new Vector3(0.0042f, 0.011f, 0.03f), Quaternion.Euler(0f, 0f, -14f), 0.0012f);
    }

    // A slack leather sling from swivel to swivel.
    private static (Vector3 at, float wide, float high)[] SlingPath()
    {
        var path = new (Vector3 at, float wide, float high)[13];

        for (int i = 0; i < path.Length; i++)
        {
            float t = i / (path.Length - 1f), slack = Mathf.Sin(t * Mathf.PI);
            path[i] = (new Vector3(0f, Mathf.Lerp(-0.137f, -0.058f, t) - slack * 0.035f, Mathf.Lerp(-0.355f, 0.271f, t)), 0.0016f, 0.0115f);
        }

        // Clear of the grip and the hand round it.
        for (int i = 3; i <= 8; i++) path[i].at.y = Mathf.Min(path[i].at.y, -0.168f);
        return path;
    }

    // ---- The Flame Trooper's ----

    // The lance: a long dark pipe with wooden grip and fore-end, valve block with lever and
    // gauge; in front a brass tap, a thin brass tube and the black nozzle with its sight
    // and the igniter under it; behind a tap and the hose, wound round with cord.
    private static void LanceParts(Facets f)
    {
        Vector3 pipe = new Vector3(0f, 0.02f, 0f);
        f.Lathe(Steel, pipe + Vector3.back * 0.25f, Vector3.forward, 18, (0f, 0.0125f), (0.003f, 0.0158f), (0.61f, 0.0158f), (0.613f, 0.0142f));

        // Fore-end, turned with grooves for the fingers.
        f.Lathe(Walnut, pipe + Vector3.forward * 0.135f, Vector3.forward, 18, (0f, 0.0185f), (0.004f, 0.0248f), (0.026f, 0.0278f), (0.05f, 0.0282f), (0.054f, 0.0258f), (0.06f, 0.0258f), (0.064f, 0.0286f), (0.092f, 0.0288f),
            (0.096f, 0.0262f), (0.102f, 0.0262f), (0.106f, 0.0288f), (0.134f, 0.0284f), (0.138f, 0.0256f), (0.144f, 0.0256f), (0.148f, 0.0278f), (0.176f, 0.0272f), (0.2f, 0.0245f), (0.204f, 0.0185f));
        foreach (float z in new[] { 0.139f, 0.335f }) f.Ring(Steel, pipe + Vector3.forward * z, Vector3.forward, 0.0238f, 0.0026f, 18);

        // The front tap: a union, a cross with its wings.
        f.Lathe(Brass, pipe + Vector3.forward * 0.352f, Vector3.forward, 6, (0f, 0.019f), (0.002f, 0.0212f), (0.02f, 0.0212f), (0.022f, 0.019f));
        f.Lathe(Brass, pipe + Vector3.forward * 0.374f, Vector3.forward, 16, (0f, 0.0165f), (0.006f, 0.0185f), (0.014f, 0.0205f), (0.026f, 0.0205f), (0.034f, 0.0175f), (0.04f, 0.0135f), (0.205f, 0.0118f));
        f.Lathe(Brass, pipe + new Vector3(-0.046f, 0f, 0.394f), Vector3.right, 12, (0f, 0.0062f), (0.004f, 0.0085f), (0.012f, 0.0085f), (0.016f, 0.0062f), (0.076f, 0.0062f), (0.08f, 0.0085f), (0.088f, 0.0085f), (0.092f, 0.0062f));
        f.Lathe(Brass, pipe + new Vector3(0f, 0.018f, 0.394f), Vector3.up, 12, (0f, 0.0105f), (0.008f, 0.0105f), (0.01f, 0.0075f), (0.015f, 0.0075f), (0.017f, 0.005f));
        foreach (float z in new[] { 0.46f, 0.52f }) f.Ring(Brass, pipe + Vector3.forward * z, Vector3.forward, 0.0126f, 0.0022f, 16);

        // The nozzle, ribbed for the hand, and open in front.
        f.Lathe(Steel, pipe + Vector3.forward * 0.56f, Vector3.forward, 20, (0f, 0.0125f), (0.004f, 0.0215f), (0.012f, 0.0235f), (0.018f, 0.0235f), (0.02f, 0.0215f), (0.026f, 0.0215f), (0.028f, 0.0235f), (0.034f, 0.0235f), (0.036f, 0.0215f), (0.042f, 0.0215f), (0.044f, 0.0235f), (0.05f, 0.0235f),
            (0.052f, 0.0215f), (0.09f, 0.0212f), (0.094f, 0.0262f), (0.128f, 0.0272f), (0.132f, 0.0252f), (0.138f, 0.0252f), (0.142f, 0.0282f), (0.196f, 0.0312f), (0.2f, 0.0302f), (0.2f, 0.0262f), (0.15f, 0.0212f));
        f.Lathe(Dark, pipe + Vector3.forward * 0.712f, Vector3.forward, 18, (0f, 0.0224f), (0.0005f, 0.0224f));
        f.Lathe(Brass, pipe + Vector3.forward * 0.71f, Vector3.forward, 12, (0f, 0.0085f), (0.022f, 0.0085f), (0.028f, 0.0045f));
        for (int i = 0; i < 16; i++) f.Turned(Worn, pipe + Vector3.forward * 0.67f + Quaternion.Euler(0f, 0f, i * 22.5f) * Vector3.up * 0.0266f, new Vector3(0.0042f, 0.0022f, 0.022f), Quaternion.Euler(0f, 0f, i * 22.5f), 0.0006f);
        for (int i = 0; i < 6; i++) f.Screw(Worn, pipe + Vector3.forward * 0.632f + Quaternion.Euler(0f, 0f, i * 60f + 30f) * Vector3.up * 0.0212f, Quaternion.Euler(0f, 0f, i * 60f + 30f) * Vector3.up, 0.0038f, i * 50f);
        f.Hose(Worn, 0.0022f, 7, 5, new Vector3(-0.009f, 0.04f, 0.622f), new Vector3(-0.0115f, 0.058f, 0.624f), new Vector3(-0.0095f, 0.0755f, 0.628f), new Vector3(0f, 0.0815f, 0.63f), new Vector3(0.0095f, 0.0755f, 0.628f), new Vector3(0.0115f, 0.058f, 0.624f), new Vector3(0.009f, 0.04f, 0.622f));

        // Igniter: its tube on two clips, the coil, the wire back to the grip.
        Vector3 spark = new Vector3(0f, -0.022f, 0f);
        f.Lathe(Brass, spark + Vector3.forward * 0.58f, Vector3.forward, 14, (0f, 0.006f), (0.003f, 0.0092f), (0.11f, 0.0092f), (0.114f, 0.0068f), (0.17f, 0.0068f), (0.17f, 0.0045f), (0.16f, 0.0045f));
        for (int i = 0; i < 7; i++) f.Ring(Worn, spark + Vector3.forward * (0.704f + i * 0.0062f), Vector3.forward, 0.0082f, 0.0014f, 12, 5);
        foreach (float z in new[] { 0.6f, 0.668f })
        {
            f.Ring(Steel, spark + Vector3.forward * z, Vector3.forward, 0.0108f, 0.0022f, 12);
            f.Turned(Steel, new Vector3(0f, -0.0065f, z), new Vector3(0.007f, 0.013f, 0.007f), Quaternion.identity, 0.001f);
        }
        f.Hose(Leather, 0.0028f, 6, 5, new Vector3(0f, -0.022f, 0.582f), new Vector3(0.004f, -0.026f, 0.545f), new Vector3(0.014f, -0.012f, 0.47f), new Vector3(0.0205f, -0.004f, 0.4f), new Vector3(0.026f, -0.004f, 0.33f), new Vector3(0.0285f, -0.004f, 0.23f), new Vector3(0.025f, 0.002f, 0.1f), new Vector3(0.0185f, 0.006f, -0.02f));
        foreach (float z in new[] { 0.43f, 0.12f }) f.Turned(Steel, new Vector3(0.0205f, 0f, z), new Vector3(0.013f, 0.011f, 0.007f), Quaternion.identity, 0.0015f);

        // What the bayonet sits on: a rail under the igniter, bolted to its two clips, and a cheek
        // on either side of the handle (FitBayonet hangs the blade under the lowest thing there).
        f.Turned(Steel, new Vector3(0f, -0.0352f, 0.666f), new Vector3(0.0135f, 0.0062f, 0.146f), Quaternion.identity, 0.0013f);
        foreach (float z in new[] { 0.6f, 0.668f })
        {
            f.Turned(Steel, new Vector3(0f, -0.0325f, z), new Vector3(0.0175f, 0.0085f, 0.0115f), Quaternion.identity, 0.0014f);
            foreach (int side in Sides) f.Screw(Worn, new Vector3(side * 0.0088f, -0.0325f, z), Vector3.right * side, 0.0036f, z * 900f + side * 20f);
        }

        // The valve block, the lever over it, the gauge on its left.
        f.Cut(Steel, -0.0225f, 0.0225f, 0.0045f, (-0.158f, -0.006f), (-0.162f, 0.012f), (-0.156f, 0.041f), (-0.142f, 0.049f), (-0.062f, 0.049f), (-0.04f, 0.041f), (-0.032f, 0.028f), (-0.032f, 0.004f), (-0.046f, -0.013f), (-0.142f, -0.016f));
        foreach (int side in Sides)
        foreach ((float z, float y) in new[] { (-0.146f, 0.034f), (-0.05f, 0.03f), (-0.05f, 0.001f), (-0.144f, -0.002f) }) f.Screw(Worn, new Vector3(side * 0.0226f, y, z), Vector3.right * side, 0.0045f, (z + y) * 4000f);
        f.Lathe(Worn, new Vector3(-0.012f, 0.0555f, -0.045f), Vector3.right, 12, (0f, 0.0058f), (0.002f, 0.0072f), (0.022f, 0.0072f), (0.024f, 0.0058f));
        f.Part("Trigger").Strap(Worn, 0f, 0.0065f, 0.005f, 3, (-0.012f, -0.062f), (-0.027f, -0.067f), (-0.041f, -0.065f), (-0.05f, -0.057f));
        f.Strap(Brass, 0f, 0.0145f, 0.0044f, 4, (0.0555f, -0.036f), (0.061f, -0.052f), (0.0655f, -0.09f), (0.0725f, -0.14f), (0.075f, -0.178f), (0.0715f, -0.192f));
        f.Lathe(Brass, new Vector3(-0.021f, 0.019f, -0.098f), Vector3.left, 18, (0f, 0.0105f), (0.009f, 0.0105f), (0.011f, 0.0235f), (0.021f, 0.0245f), (0.0245f, 0.0235f), (0.0245f, 0.0205f), (0.022f, 0.0202f));
        f.Lathe(Cream, new Vector3(-0.042f, 0.019f, -0.098f), Vector3.left, 18, (0f, 0.0204f), (0.0012f, 0.0204f));
        f.Turned(Red, new Vector3(-0.0436f, 0.0235f, -0.0945f), new Vector3(0.0008f, 0.0155f, 0.0018f), Quaternion.Euler(38f, 0f, 0f), 0f);
        for (int i = 0; i < 7; i++)
        {
            Vector3 way = Quaternion.Euler(-120f + i * 40f, 0f, 0f) * Vector3.up;
            f.Turned(Dark, new Vector3(-0.0434f, 0.019f, -0.098f) + way * 0.0165f, new Vector3(0.0006f, 0.0045f, 0.0012f), Quaternion.LookRotation(Vector3.Cross(Vector3.right, way), way), 0f);
        }

        // The grip, its guard.
        f.Sweep(Walnut, 12, 0.7f, Vector3.forward, false, (new Vector3(0f, -0.008f, -0.104f), 0.019f, 0.0275f), (new Vector3(0f, -0.03f, -0.111f), 0.0185f, 0.0235f), (new Vector3(0f, -0.058f, -0.121f), 0.0195f, 0.023f), (new Vector3(0f, -0.088f, -0.131f), 0.021f, 0.0245f),
            (new Vector3(0f, -0.112f, -0.138f), 0.0215f, 0.0255f), (new Vector3(0f, -0.123f, -0.141f), 0.017f, 0.0205f));
        foreach (int side in Sides) foreach (float y in new[] { -0.043f, -0.098f }) f.Screw(Worn, new Vector3(side * 0.0193f, y, -0.1155f + (y + 0.043f) * 0.33f), Vector3.right * side, 0.0045f, y * 900f);
        f.Strap(Steel, 0f, 0.0115f, 0.0034f, 3, (-0.012f, -0.034f), (-0.027f, -0.034f), (-0.05f, -0.043f), (-0.0605f, -0.064f), (-0.06f, -0.09f), (-0.052f, -0.106f));

        // The rear tap and the hose on its union, cord wound round it.
        f.Lathe(Brass, pipe + Vector3.back * 0.196f, Vector3.back, 6, (0f, 0.0195f), (0.002f, 0.022f), (0.02f, 0.022f), (0.022f, 0.0195f));
        f.Lathe(Brass, pipe + new Vector3(0.012f, 0f, -0.18f), Vector3.right, 12, (0f, 0.0098f), (0.018f, 0.0098f), (0.02f, 0.0062f), (0.03f, 0.0062f));
        f.Sweep(Brass, 8, 0.6f, Vector3.right, false, (new Vector3(0.04f, 0.0225f, -0.166f), 0.0038f, 0.0024f), (new Vector3(0.0405f, 0.02f, -0.18f), 0.0075f, 0.003f), (new Vector3(0.04f, 0.0175f, -0.194f), 0.0052f, 0.0026f), (new Vector3(0.0385f, 0.015f, -0.216f), 0.0038f, 0.0022f));
        f.Lathe(Steel, pipe + Vector3.back * 0.218f, Vector3.back, 16, (0f, 0.0172f), (0.04f, 0.0172f), (0.042f, 0.0156f));
        Vector3[] hose = { new Vector3(0f, 0.02f, -0.25f), new Vector3(0.002f, 0.012f, -0.29f), new Vector3(0.012f, -0.025f, -0.338f), new Vector3(0.032f, -0.085f, -0.37f), new Vector3(0.05f, -0.14f, -0.38f) };
        f.Hose(Leather, 0.0135f, 14, 6, hose);
        f.Coil(Cord, 0.0141f, 0.0026f, 0.0066f, hose);
        foreach (float z in new[] { 0.23f, 0.245f }) f.Ring(Worn, pipe + Vector3.back * z, Vector3.forward, 0.0174f, 0.0016f, 16, 5);
        f.Cut(Steel, -0.002f, 0.002f, 0.0006f, (0.342f, 0.036f), (0.347f, 0.052f), (0.353f, 0.053f), (0.357f, 0.036f));
    }

    // The Wex of 1917: fuel in a ring, the gas that drives it in a ball in the middle. Flat
    // against his back: the ring's axis is z, his back at +z.
    private static void WexParts(Facets f)
    {
        const float ring = 0.165f, thick = 0.0515f;
        f.Ring(Iron, Vector3.zero, Vector3.forward, ring, thick, 32, 14);
        f.Ring(Steel, Vector3.forward * 0.0005f, Vector3.forward, ring + thick, 0.0028f, 30, 5);

        // Straps round it with their bolts, the seams between.
        for (int i = 0; i < 4; i++)
        {
            Vector3 way = Quaternion.Euler(0f, 0f, 45f + i * 90f) * Vector3.right, along = Vector3.Cross(Vector3.forward, way);
            f.Sweep(Steel, 8, 0.45f, along, true, RoundTube(way * ring, way, thick + 0.0015f, 0.0016f, 0.0105f, 18));
            f.Turned(Steel, way * (ring + thick + 0.006f), new Vector3(0.017f, 0.02f, 0.016f), Quaternion.LookRotation(Vector3.forward, way), 0.003f);
            f.Lathe(Worn, way * (ring + thick + 0.008f) - Vector3.forward * 0.0125f, Vector3.forward, 6, (0f, 0.0052f), (0.0045f, 0.0058f), (0.0205f, 0.0058f), (0.025f, 0.0052f));
            Vector3 seam = Quaternion.Euler(0f, 0f, i * 90f) * Vector3.right;
            f.Ring(Iron, seam * ring, Vector3.Cross(Vector3.forward, seam), thick + 0.0004f, 0.0022f, 16, 5);
        }

        // The ball: two halves with a flange, a gauge behind, a valve to the ring.
        f.Ball(Iron, Vector3.zero, 0.0815f, 20, 12);
        f.Ring(Steel, Vector3.zero, Vector3.up, 0.082f, 0.0036f, 26, 6);
        for (int i = 0; i < 12; i++)
        {
            Vector3 way = Quaternion.Euler(0f, i * 30f + 15f, 0f) * Vector3.forward;
            f.Lathe(Worn, way * 0.0845f + Vector3.down * 0.0062f, Vector3.up, 6, (0f, 0.0036f), (0.0124f, 0.0036f));
        }
        foreach (int side in Sides)
        {
            f.Cut(Steel, side > 0 ? 0.072f : -0.122f, side > 0 ? 0.122f : -0.072f, 0.003f, (-0.0115f, -0.013f), (-0.0115f, 0.013f), (0.0115f, 0.013f), (0.0115f, -0.013f));
            f.Rivet(Worn, new Vector3(side * 0.1f, 0f, -0.0115f), Vector3.back, 0.0055f);
        }
        f.Lathe(Brass, Vector3.back * 0.078f, Vector3.back, 18, (0f, 0.0125f), (0.01f, 0.0125f), (0.012f, 0.0265f), (0.0225f, 0.0275f), (0.026f, 0.0265f), (0.026f, 0.0232f), (0.0235f, 0.0228f));
        f.Lathe(Cream, Vector3.back * 0.1005f, Vector3.back, 18, (0f, 0.023f), (0.0012f, 0.023f));
        f.Turned(Dark, new Vector3(0.0045f, 0.0045f, -0.1022f), new Vector3(0.002f, 0.0185f, 0.0008f), Quaternion.Euler(0f, 0f, -44f), 0f);
        f.Hose(Brass, 0.0068f, 10, 6, new Vector3(0.012f, 0.074f, -0.02f), new Vector3(0.026f, 0.1f, -0.045f), new Vector3(0.022f, 0.135f, -0.062f), new Vector3(0.006f, 0.165f, -0.05f));

        // Filler on top, the tap and its wheel below, the hose away to his right.
        f.Lathe(Brass, new Vector3(0f, ring + thick - 0.004f, 0f), Vector3.up, 16, (0f, 0.0195f), (0.012f, 0.0195f), (0.014f, 0.0235f), (0.026f, 0.0235f), (0.029f, 0.021f));
        for (int i = 0; i < 8; i++) f.Turned(Brass, new Vector3(0f, ring + thick + 0.016f, 0f) + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 0.0238f, new Vector3(0.0055f, 0.0105f, 0.004f), Quaternion.Euler(0f, i * 45f, 0f), 0.001f);
        f.Lathe(Brass, new Vector3(0f, -ring - thick + 0.004f, -0.012f), Vector3.down, 14, (0f, 0.0165f), (0.014f, 0.0165f), (0.016f, 0.0135f), (0.03f, 0.0135f), (0.032f, 0.0175f), (0.046f, 0.0175f), (0.05f, 0.0135f));
        Vector3 tap = new Vector3(0f, -ring - thick - 0.034f, -0.012f), wheel = tap + Vector3.back * 0.043f;
        f.Lathe(Brass, tap + Vector3.back * 0.012f, Vector3.back, 12, (0f, 0.0095f), (0.012f, 0.0095f), (0.014f, 0.0052f), (0.034f, 0.0052f));
        f.Ring(Red, wheel, Vector3.forward, 0.0265f, 0.0042f, 20, 7);
        for (int i = 0; i < 5; i++) { Vector3 way = Quaternion.Euler(0f, 0f, i * 72f) * Vector3.up; f.Sweep(Red, 6, 0.8f, Vector3.forward, false, (wheel, 0.0036f, 0.0026f), (wheel + way * 0.0255f, 0.0028f, 0.0024f)); }
        f.Lathe(Worn, wheel + Vector3.forward * 0.004f, Vector3.back, 6, (0f, 0.0072f), (0.0095f, 0.0072f));
        Vector3[] away = { tap + Vector3.right * 0.012f, tap + new Vector3(0.05f, -0.004f, 0.004f), tap + new Vector3(0.115f, 0.028f, 0.018f), tap + new Vector3(0.158f, 0.092f, 0.04f) };
        f.Hose(Leather, 0.0125f, 12, 6, away);
        f.Coil(Cord, 0.0131f, 0.0026f, 0.0066f, away);
        f.Lathe(Brass, tap + Vector3.right * 0.012f, Vector3.right, 6, (0f, 0.0165f), (0.002f, 0.0185f), (0.018f, 0.0185f), (0.02f, 0.0165f));

        // What lies against him: two pads and the straps' ends with their buckles.
        foreach (int side in Sides)
        {
            f.Turned(Leather, new Vector3(0f, side * 0.155f, 0.057f), new Vector3(0.245f, 0.06f, 0.024f), Quaternion.identity, 0.009f);
            f.Turned(Leather, new Vector3(side * 0.082f, 0.196f, 0.05f), new Vector3(0.034f, 0.07f, 0.007f), Quaternion.Euler(-18f, 0f, 0f), 0.002f);
            foreach (int end in Sides) f.Turned(Brass, new Vector3(side * 0.082f + end * 0.021f, 0.187f, 0.0465f), new Vector3(0.005f, 0.026f, 0.007f), Quaternion.Euler(-18f, 0f, 0f), 0.0015f);
            foreach (float y in new[] { 0.175f, 0.199f }) f.Turned(Brass, new Vector3(side * 0.082f, y, 0.0465f - (y - 0.187f) * 0.3f), new Vector3(0.042f, 0.005f, 0.007f), Quaternion.Euler(-18f, 0f, 0f), 0.0015f);
        }
    }

    // A flat band round a tube that lies along `along`: middle of the tube, way outwards.
    private static (Vector3 at, float wide, float high)[] RoundTube(Vector3 middle, Vector3 way, float radius, float thick, float half, int around)
    {
        var band = new (Vector3 at, float wide, float high)[around];

        for (int i = 0; i < around; i++)
        {
            float angle = i * Mathf.PI * 2f / around;
            band[i] = (middle + (way * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle)) * radius, thick, half);
        }

        return band;
    }

    // ---- The Infiltrator's sawn-off ----

    // Two barrels side by side cut down to a hand and a half, outside hammers, and hardly
    // any stock.
    private static void SawnOffParts(Facets f)
    {
        foreach (int side in Sides)
        {
            Vector3 bore = new Vector3(side * 0.0129f, 0.02f, 0.002f);
            f.Lathe(Steel, bore, Vector3.forward, 16, (0f, 0.0148f), (0.03f, 0.0146f), (0.05f, 0.0138f), (0.17f, 0.0126f), (0.306f, 0.0122f), (0.308f, 0.0115f), (0.308f, 0.0098f), (0.285f, 0.0094f));
            f.Lathe(Dark, bore + Vector3.forward * 0.286f, Vector3.forward, 14, (0f, 0.0095f), (0.0004f, 0.0095f));

            // Hammer, its screw, the pin it strikes, the lock plate and its engraving.
            float x = side * 0.0142f;
            f.Cut(Worn, x - 0.0036f, x + 0.0036f, 0.0011f, (-0.056f, 0.026f), (-0.057f, 0.0355f), (-0.0515f, 0.041f), (-0.0525f, 0.0455f), (-0.061f, 0.0455f), (-0.0695f, 0.0485f), (-0.0775f, 0.054f), (-0.082f, 0.0525f), (-0.0785f, 0.0455f), (-0.0725f, 0.0395f), (-0.07f, 0.032f), (-0.0705f, 0.026f));
            f.Lathe(Steel, new Vector3(x, 0.0405f, -0.044f), new Vector3(0f, 0.35f, -1f), 10, (0f, 0.0042f), (0.005f, 0.0042f), (0.006f, 0.003f));
            f.Cut(Steel, side > 0 ? 0.0222f : -0.0246f, side > 0 ? 0.0246f : -0.0222f, 0.0008f, (-0.092f, 0.006f), (-0.082f, 0.021f), (-0.058f, 0.0285f), (-0.022f, 0.0275f), (-0.013f, 0.017f), (-0.017f, 0.001f), (-0.046f, -0.009f), (-0.078f, -0.008f));
            foreach ((float z, float y, float r) in new[] { (-0.0635f, 0.0195f, 0.0052f), (-0.026f, 0.0185f, 0.0036f), (-0.05f, 0.0005f, 0.0036f), (-0.081f, 0.0035f, 0.003f) }) f.Screw(Worn, new Vector3(side * 0.0247f, y, z), Vector3.right * side, r, z * 3000f);
            for (int i = 0; i < 4; i++) f.Turned(Worn, new Vector3(side * 0.0248f, 0.0075f - i * 0.0006f, -0.041f + i * 0.0062f), new Vector3(0.0009f, 0.0085f, 0.0014f), Quaternion.Euler(35f, 0f, 0f), 0f);
        }

        // The rib between the barrels, filed against glare, and the bead.
        f.Cut(Steel, -0.0042f, 0.0042f, 0.001f, (0.004f, 0.024f), (0.004f, 0.0355f), (0.05f, 0.0332f), (0.306f, 0.0305f), (0.308f, 0.0225f));
        for (int i = 0; i < 22; i++) f.Turned(Dark, new Vector3(0f, 0.0352f - i * 0.00022f, 0.02f + i * 0.0118f), new Vector3(0.0066f, 0.0007f, 0.0016f), Quaternion.identity, 0f);
        f.Ball(Brass, new Vector3(0f, 0.0335f, 0.298f), 0.0032f, 10, 6);
        f.Cut(Steel, -0.0032f, 0.0032f, 0.001f, (0.17f, 0.018f), (0.17f, 0.0095f), (0.306f, 0.0098f), (0.308f, 0.018f));

        // The action: body, break, top lever, hinge pin.
        f.Cut(Worn, -0.0225f, 0.0225f, 0.0042f, (-0.1f, 0.002f), (-0.094f, 0.02f), (-0.07f, 0.031f), (-0.046f, 0.0385f), (-0.004f, 0.0395f), (0.002f, 0.0355f), (0.002f, 0.004f), (0.022f, 0.001f), (0.028f, -0.0095f), (0.02f, -0.0185f), (-0.03f, -0.0225f), (-0.074f, -0.0205f), (-0.094f, -0.011f));
        f.Sweep(Steel, 8, 0.6f, Vector3.up, false, (new Vector3(0f, 0.0405f, -0.046f), 0.0075f, 0.0032f), (new Vector3(0f, 0.0395f, -0.058f), 0.0062f, 0.0032f), (new Vector3(0.001f, 0.0365f, -0.076f), 0.0042f, 0.003f), (new Vector3(0.003f, 0.0335f, -0.091f), 0.0058f, 0.0032f), (new Vector3(0.004f, 0.0325f, -0.098f), 0.003f, 0.002f));
        f.Lathe(Steel, new Vector3(-0.0238f, -0.0085f, 0.016f), Vector3.right, 12, (0f, 0.0052f), (0.0015f, 0.0062f), (0.0461f, 0.0062f), (0.0476f, 0.0052f));

        // Fore-end with an iron tip, cut in diamonds.
        f.Stock(Walnut, 14, 0.65f, (0.03f, 0.002f, 0.0205f, 0.0135f), (0.036f, 0.0015f, 0.0236f, 0.0158f), (0.08f, 0.001f, 0.0252f, 0.0172f), (0.13f, 0.002f, 0.0244f, 0.0158f), (0.165f, 0.0045f, 0.0218f, 0.0125f), (0.172f, 0.006f, 0.0185f, 0.0095f));
        f.Stock(Steel, 14, 0.65f, (0.168f, 0.006f, 0.0208f, 0.0112f), (0.171f, 0.0062f, 0.0212f, 0.0116f), (0.181f, 0.0075f, 0.0188f, 0.0092f), (0.186f, 0.009f, 0.0125f, 0.0055f));
        foreach (int side in Sides)
        for (int i = 0; i < 7; i++)
        foreach (int lean in Sides) f.Turned(WalnutDark, new Vector3(side * 0.0243f, 0.001f, 0.058f + i * 0.01f), new Vector3(0.0016f, 0.0205f, 0.0012f), Quaternion.Euler(lean * 38f, 0f, 0f), 0f);
        f.Screw(Worn, new Vector3(0f, -0.016f, 0.1f), Vector3.down, 0.005f, 15f);

        // Guard and both triggers.
        f.Strap(Steel, 0f, 0.0105f, 0.0032f, 4, (-0.0205f, 0.012f), (-0.036f, 0.007f), (-0.0495f, -0.008f), (-0.0525f, -0.03f), (-0.0465f, -0.052f), (-0.0345f, -0.069f), (-0.0315f, -0.09f), (-0.037f, -0.106f));
        Facets trigger = f.Part("Trigger");
        foreach (float z in new[] { -0.018f, -0.04f }) trigger.Strap(Worn, z < -0.03f ? 0.0025f : -0.0025f, 0.0048f, 0.0042f, 3, (-0.018f, z), (-0.029f, z - 0.0035f), (-0.0385f, z - 0.0015f), (-0.0445f, z + 0.005f));

        // What they left of the stock: a bird's head, cut in diamonds where the hand is.
        f.Sweep(Walnut, 16, 0.8f, Vector3.up, false, (new Vector3(0f, 0.004f, -0.086f), 0.0208f, 0.0205f), (new Vector3(0f, 0f, -0.099f), 0.0192f, 0.0202f), (new Vector3(0f, -0.01f, -0.116f), 0.0178f, 0.0192f), (new Vector3(0f, -0.026f, -0.1315f), 0.0172f, 0.0188f),
            (new Vector3(0f, -0.046f, -0.1435f), 0.0174f, 0.0192f), (new Vector3(0f, -0.068f, -0.1515f), 0.0182f, 0.0206f), (new Vector3(0f, -0.088f, -0.1555f), 0.0194f, 0.0228f), (new Vector3(0f, -0.105f, -0.156f), 0.0198f, 0.0242f), (new Vector3(0f, -0.118f, -0.1535f), 0.0182f, 0.0225f), (new Vector3(0f, -0.126f, -0.1505f), 0.013f, 0.0165f), (new Vector3(0f, -0.129f, -0.149f), 0.005f, 0.007f));
        foreach (int side in Sides)
        {
            for (int i = 0; i < 9; i++)
            foreach (int lean in Sides) f.Turned(WalnutDark, new Vector3(side * (0.0171f + i * 0.00014f), -0.034f - i * 0.0054f, -0.1365f - i * 0.0021f), new Vector3(0.0016f, 0.0011f, 0.026f), Quaternion.Euler(20f + lean * 32f, 0f, 0f), 0f);
            f.Screw(Worn, new Vector3(side * 0.0197f, -0.106f, -0.1555f), Vector3.right * side, 0.0042f, 50f);
        }
        f.Strap(Steel, 0f, 0.011f, 0.003f, 4, (0.0285f, -0.09f), (0.0205f, -0.108f), (0.0045f, -0.1365f), (-0.016f, -0.153f));
    }

    private static void TankRoundParts(Facets f)
    {
        f.Lathe(Brass, Vector3.back * 0.05f, Vector3.forward, 14, (0f, 0.0098f), (0.001f, 0.0106f), (0.0028f, 0.0106f), (0.0036f, 0.0088f), (0.006f, 0.0088f), (0.0075f, 0.0104f), (0.062f, 0.0098f), (0.072f, 0.0072f), (0.086f, 0.007f));
        f.Lathe(Worn, Vector3.forward * 0.035f, Vector3.forward, 14, (0f, 0.0066f), (0.012f, 0.0066f), (0.024f, 0.0054f), (0.036f, 0.003f), (0.043f, 0f));
    }

    // ---- The small things ----

    // A trench whistle: a tube with a flat mouthpiece (at the back, -z), a slot in the top,
    // turned rims, a ring and a short leather strap.
    private static void WhistleParts(Facets f)
    {
        f.Lathe(Brass, new Vector3(0f, 0f, -0.012f), Vector3.forward, 18, (0f, 0.0082f), (0.0015f, 0.0098f), (0.004f, 0.0105f), (0.024f, 0.0105f), (0.025f, 0.0113f), (0.0275f, 0.0113f), (0.0285f, 0.0105f), (0.054f, 0.0105f), (0.055f, 0.0118f), (0.0585f, 0.0122f), (0.061f, 0.0115f), (0.062f, 0.0085f), (0.0625f, 0.0045f));
        f.Sweep(Brass, 12, 0.6f, Vector3.up, false, (new Vector3(0f, 0.0005f, -0.036f), 0.0068f, 0.0026f), (new Vector3(0f, 0.0005f, -0.0345f), 0.0082f, 0.0036f), (new Vector3(0f, 0.0006f, -0.029f), 0.0082f, 0.0038f), (new Vector3(0f, 0.0008f, -0.022f), 0.0085f, 0.0052f), (new Vector3(0f, 0.0004f, -0.0125f), 0.0092f, 0.0088f));
        f.Turned(Dark, new Vector3(0f, 0.0005f, -0.0361f), new Vector3(0.0098f, 0.0022f, 0.0006f), Quaternion.identity, 0f);
        f.Turned(Dark, new Vector3(0f, 0.0092f, 0.0005f), new Vector3(0.0112f, 0.0032f, 0.0068f), Quaternion.identity, 0.0004f);
        f.Turned(Brass, new Vector3(0f, 0.0102f, 0.0048f), new Vector3(0.0118f, 0.0018f, 0.0036f), Quaternion.Euler(24f, 0f, 0f), 0.0004f);
        f.Lathe(Brass, new Vector3(0f, 0f, 0.05f), Vector3.forward, 10, (0f, 0.0042f), (0.0035f, 0.0036f), (0.0045f, 0.0022f));
        f.Ring(Worn, new Vector3(0f, -0.0045f, 0.0558f), Vector3.right, 0.0068f, 0.0011f, 16);
        f.Strap(Leather, 0f, 0.0085f, 0.0022f, 3, (-0.0095f, 0.0585f), (-0.0125f, 0.0615f), (-0.024f, 0.0625f), (-0.042f, 0.06f));
        f.Strap(Leather, 0f, 0.0085f, 0.0022f, 3, (-0.0095f, 0.0585f), (-0.0145f, 0.057f), (-0.026f, 0.0585f), (-0.036f, 0.0585f));
        f.Rivet(Brass, new Vector3(0.0002f, -0.022f, 0.0635f), Vector3.forward, 0.0024f);
    }

    // A hypodermic as the doctors had them: a slim glass barrel with nickel ends, half drawn, fine
    // marks along it, a needle as thin as a hair (the user: "more realistic, less cartoon", so no
    // label, no cross and no brass).
    private static void MorphineParts(Facets f)
    {
        const int round = 24;
        // What is in it, and the glass round that; marks along the glass, every fifth longer.
        f.OnlyNear(() =>
        {
            f.Lathe(ClearDose, new Vector3(0f, 0f, -0.0045f), Vector3.forward, round, (0f, 0f), (0f, 0.0049f), (0.0375f, 0.0049f), (0.039f, 0.002f));
            f.Lathe(ClearVial, new Vector3(0f, 0f, -0.0345f), Vector3.forward, round, (0f, 0.0062f), (0.069f, 0.0062f), (0.071f, 0.0052f));
            for (int i = 0; i <= 12; i++)
            foreach (int half in Sides)
            {
                float wide = i % 6 == 0 ? 0.0028f : i % 3 == 0 ? 0.0022f : 0.0015f;
                Quaternion turn = Quaternion.Euler(0f, 0f, -14f + half * wide * 0.5f / 0.0062f * Mathf.Rad2Deg);
                f.Turned(Dark, turn * new Vector3(0f, 0.00628f, 0f) + Vector3.forward * (-0.003f + i * 0.0029f), new Vector3(wide, 0.0001f, 0.0003f), turn, 0f);
            }
        });
        f.OnlyAfar(g => g.Lathe(Glass, new Vector3(0f, 0f, -0.0345f), Vector3.forward, 8, (0f, 0.0062f), (0.071f, 0.0062f)));

        // The plunger: a ground steel piston, a thin rod, a small plate for the thumb.
        f.Lathe(Worn, new Vector3(0f, 0f, -0.0125f), Vector3.forward, round, (0f, 0.0018f), (0.0002f, 0.0046f), (0.0008f, 0.0052f), (0.0024f, 0.0052f), (0.0028f, 0.0047f), (0.0036f, 0.0047f), (0.004f, 0.0052f), (0.0074f, 0.0052f), (0.008f, 0.0044f), (0.008f, 0f));
        f.Lathe(Worn, new Vector3(0f, 0f, -0.0605f), Vector3.forward, 12, (0f, 0.0013f), (0.049f, 0.0013f));
        f.Lathe(Worn, new Vector3(0f, 0f, -0.0628f), Vector3.forward, round, (0f, 0f), (0f, 0.0052f), (0.0004f, 0.0064f), (0.0014f, 0.0066f), (0.0019f, 0.0061f), (0.0022f, 0.0026f), (0.0042f, 0.0014f));

        // Nickel at both ends of the glass; behind, a flat rest for two fingers.
        f.Lathe(Worn, new Vector3(0f, 0f, -0.0405f), Vector3.forward, round, (0f, 0.0016f), (0.0001f, 0.0046f), (0.0008f, 0.0052f), (0.0026f, 0.0052f), (0.0028f, 0.0072f), (0.0034f, 0.0076f), (0.0086f, 0.0076f), (0.0092f, 0.0072f), (0.0094f, 0.0063f));
        f.Turned(Worn, new Vector3(0f, 0f, -0.0372f), new Vector3(0.023f, 0.0098f, 0.0015f), Quaternion.identity, 0.0005f);
        foreach (int side in Sides) f.Lathe(Worn, new Vector3(side * 0.0115f, 0f, -0.03795f), Vector3.forward, 14, (0f, 0f), (0f, 0.0044f), (0.0005f, 0.0049f), (0.001f, 0.0049f), (0.0015f, 0.0044f), (0.0015f, 0f));
        f.Lathe(Worn, new Vector3(0f, 0f, 0.0335f), Vector3.forward, round, (0f, 0.0063f), (0.0002f, 0.0072f), (0.0008f, 0.0075f), (0.0056f, 0.0075f), (0.0062f, 0.007f), (0.0072f, 0.0058f), (0.0084f, 0.0034f), (0.0096f, 0.0025f), (0.0142f, 0.0021f));
        f.OnlyNear(() =>
        {
            // Milled, so that it can be screwed off with wet fingers.
            foreach (float z in new[] { -0.0345f, 0.0367f })
            for (int i = 0; i < 26; i++) f.Turned(Dark, Quaternion.Euler(0f, 0f, i * 360f / 26f) * new Vector3(0f, 0.00755f, 0f) + Vector3.forward * z, new Vector3(0.0004f, 0.0002f, 0.0036f), Quaternion.Euler(0f, 0f, i * 360f / 26f), 0f);
        });

        // The needle: its hub, a hair of steel cut off at a slant.
        f.Lathe(Worn, new Vector3(0f, 0f, 0.0445f), Vector3.forward, 6, (0f, 0.0026f), (0.0004f, 0.0033f), (0.0046f, 0.0033f), (0.005f, 0.0027f));
        f.Lathe(Worn, new Vector3(0f, 0f, 0.0495f), Vector3.forward, 14, (0f, 0.0023f), (0.0032f, 0.0016f), (0.0048f, 0.0009f));
        f.Lathe(Worn, new Vector3(0f, 0f, 0.054f), Vector3.forward, 7, (0f, 0.00048f), (0.0345f, 0.00046f), (0.0372f, 0.0001f));
    }

    // The trench periscope, after the wooden box ones: two mirrors, 0.75 m apart. Drawn lying, its
    // top at +z, the way he looks -y (Facets.Stood puts it upright: +y up, +z ahead), 0 where he
    // looks in. Measured from there: his eye a little behind the pad (the brim of his helmet
    // needs the room), the middle of the handle.
    private const float PeriscopeEye = 0.088f, PeriscopeHandle = -0.122f;

    private static void PeriscopeParts(Facets f)
    {
        const float top = LookRules.PeriscopeUp;
        // A frame round it, screwed on: a band of brass or iron.
        void Belt(Color colour, float z, float wide, float deep, float high)
        {
            f.Turned(colour, new Vector3(0f, 0f, z), new Vector3(wide, deep, high), Quaternion.identity, 0.0008f);
            foreach (int side in Sides)
            {
                f.Screw(Worn, new Vector3(side * wide * 0.5f, 0f, z), Vector3.right * side, 0.0032f, z * 3000f);
                foreach (int half in Sides) f.Screw(Worn, new Vector3(half * wide * 0.32f, side * deep * 0.5f, z), Vector3.up * side, 0.003f, z * 2000f + half * 50f);
            }
        }

        // The shaft: four boards, the ones at the sides let in between the others.
        foreach (int side in Sides)
        {
            f.Turned(WalnutDark, new Vector3(0f, side * 0.0252f, 0.37f), new Vector3(0.066f, 0.0066f, 0.6f), Quaternion.identity, 0.0016f);
            f.Turned(Walnut, new Vector3(side * 0.0288f, 0f, 0.37f), new Vector3(0.0066f, 0.0446f, 0.6f), Quaternion.identity, 0.0012f);
            for (int i = 0; i < 5; i++) f.Rivet(Brass, new Vector3(side * 0.0287f, 0.0285f, 0.14f + i * 0.115f), Vector3.up, 0.0021f);
            for (int i = 0; i < 5; i++) f.Rivet(Brass, new Vector3(side * 0.0287f, -0.0285f, 0.14f + i * 0.115f), Vector3.down, 0.0021f);
        }

        Belt(Brass, 0.215f, 0.0692f, 0.0602f, 0.013f);
        Belt(Brass, 0.525f, 0.0692f, 0.0602f, 0.013f);

        // Sacking cord wound round it, not to flash or knock, and its end tucked in.
        for (int i = 0; i < 9; i++)
        {
            float z = 0.33f + i * 0.0062f;
            f.Sweep(Leather, 5, 1f, Vector3.forward, true, (new Vector3(0.0345f, 0.0265f, z), 0.0031f, 0.0031f), (new Vector3(0.0318f, 0.0302f, z + 0.0004f), 0.0031f, 0.0031f), (new Vector3(-0.0318f, 0.0302f, z + 0.002f), 0.0031f, 0.0031f), (new Vector3(-0.0345f, 0.0265f, z + 0.0024f), 0.0031f, 0.0031f),
                (new Vector3(-0.0345f, -0.0265f, z + 0.0034f), 0.0031f, 0.0031f), (new Vector3(-0.0318f, -0.0302f, z + 0.0036f), 0.0031f, 0.0031f), (new Vector3(0.0318f, -0.0302f, z + 0.0012f), 0.0031f, 0.0031f), (new Vector3(0.0345f, -0.0265f, z + 0.0008f), 0.0031f, 0.0031f));
        }

        f.Hose(Leather, 0.0024f, 5, 5, new Vector3(0.0335f, 0.012f, 0.332f), new Vector3(0.0368f, 0.013f, 0.318f), new Vector3(0.0362f, 0.016f, 0.296f), new Vector3(0.0352f, 0.013f, 0.276f));

        // The lower box: a frame at either end, the plate he looks into, the pad for his brow.
        f.Turned(WalnutDark, new Vector3(0f, 0f, 0.02f), new Vector3(0.084f, 0.074f, 0.15f), Quaternion.identity, 0.003f);
        Belt(Steel, 0.0885f, 0.0872f, 0.0772f, 0.014f);
        Belt(Steel, -0.0485f, 0.0872f, 0.0772f, 0.014f);
        f.Turned(Brass, new Vector3(0f, 0.0382f, 0.0005f), new Vector3(0.074f, 0.0036f, 0.062f), Quaternion.identity, 0.0012f);
        f.Turned(Dark, new Vector3(0f, 0.0392f, 0f), new Vector3(0.058f, 0.0034f, 0.045f), Quaternion.identity, 0.0002f);
        f.Turned(Worn, new Vector3(0f, 0.0398f, 0f), new Vector3(0.054f, 0.0026f, 0.041f), Quaternion.identity, 0.0002f);
        foreach (int side in Sides) foreach (int up in Sides) f.Screw(Worn, new Vector3(side * 0.0335f, 0.04f, 0.0005f + up * 0.0275f), Vector3.up, 0.0024f, side * 40f + up * 25f);
        (Vector3, float, float)[] Pad(float y, float wide, float high, float thick) => Enumerable.Range(0, 20).Select(i =>
        {
            float a = i * Mathf.PI * 0.1f, x = Mathf.Cos(a), z = Mathf.Sin(a);
            return (new Vector3(Mathf.Sign(x) * Power(Mathf.Abs(x), 0.55f) * wide, y, Mathf.Sign(z) * Power(Mathf.Abs(z), 0.55f) * high), thick, thick * 1.15f);
        }).ToArray();
        f.Sweep(Leather, 6, 0.9f, Vector3.up, true, Pad(0.0425f, 0.0315f, 0.0245f, 0.0036f));
        f.Sweep(Leather, 7, 0.9f, Vector3.up, true, Pad(0.0498f, 0.0342f, 0.0268f, 0.0056f));

        // The maker's plate on its side, his own number scratched in under it.
        f.Turned(Brass, new Vector3(0.0424f, -0.004f, 0.035f), new Vector3(0.0014f, 0.04f, 0.022f), Quaternion.identity, 0.0004f);
        for (int i = 0; i < 3; i++) f.Turned(Dark, new Vector3(0.0432f, -0.004f + (i == 1 ? 0.004f : 0f), 0.0415f - i * 0.0062f), new Vector3(0.0004f, i == 0 ? 0.03f : i == 1 ? 0.02f : 0.026f, i == 0 ? 0.0026f : 0.0013f), Quaternion.identity, 0f);
        foreach (int up in Sides) f.Rivet(Worn, new Vector3(0.0431f, -0.004f + up * 0.0172f, 0.0275f), Vector3.right, 0.0014f);

        // The handle, turned, with an iron collar and a loop to hang it up by.
        f.Lathe(Steel, new Vector3(0f, 0f, -0.0545f), Vector3.back, 16, (0f, 0.024f), (0.0025f, 0.0252f), (0.0052f, 0.0252f), (0.0066f, 0.0235f), (0.0085f, 0.0172f), (0.02f, 0.0166f), (0.0215f, 0.0155f));
        for (int i = 0; i < 4; i++) f.Screw(Worn, new Vector3(Mathf.Cos(i * Mathf.PI * 0.5f + 0.78f) * 0.0208f, Mathf.Sin(i * Mathf.PI * 0.5f + 0.78f) * 0.0208f, -0.0602f), Vector3.back, 0.0026f, i * 33f);
        f.Lathe(Walnut, new Vector3(0f, 0f, -0.074f), Vector3.back, 16, (0f, 0.0142f), (0.004f, 0.0149f), (0.02f, 0.0164f), (0.04f, 0.0174f), (0.058f, 0.0168f), (0.076f, 0.0154f), (0.088f, 0.0158f), (0.096f, 0.0182f), (0.103f, 0.0184f), (0.109f, 0.0158f), (0.112f, 0.0112f));
        foreach (float z in new[] { 0.0285f, 0.0335f, 0.0635f, 0.0685f }) f.Lathe(WalnutDark, new Vector3(0f, 0f, -0.074f - z), Vector3.back, 16, (0f, 0.0166f), (0.0006f, 0.0177f), (0.0014f, 0.0177f), (0.002f, 0.0166f));
        f.Ring(Steel, new Vector3(0f, 0f, -0.1915f), Vector3.right, 0.0062f, 0.0015f, 14);
        f.Hose(Leather, 0.0019f, 5, 6, new Vector3(0f, 0.001f, -0.197f), new Vector3(0.007f, 0.004f, -0.222f), new Vector3(0.011f, 0.002f, -0.252f), new Vector3(0f, -0.002f, -0.271f), new Vector3(-0.011f, 0.001f, -0.25f), new Vector3(-0.006f, 0.003f, -0.22f), new Vector3(0f, 0.001f, -0.197f));

        // The upper box: open before, its back cut away along the mirror.
        const float front = -0.037f, back = 0.037f, under = top - 0.045f;
        foreach (int side in Sides)
        {
            f.Cut(WalnutDark, side > 0 ? 0.0352f : -0.042f, side > 0 ? 0.042f : -0.0352f, 0.0014f, (0.655f, front), (0.655f, back), (top - 0.036f, back), (top + 0.044f, front));
            f.Cut(Steel, side > 0 ? 0.0418f : -0.0434f, side > 0 ? 0.0434f : -0.0418f, 0.0004f, (top - 0.054f, back + 0.0004f), (top - 0.036f, back + 0.0004f), (top + 0.0445f, front), (top + 0.0445f, front + 0.018f), (top - 0.027f, back - 0.02f), (top - 0.054f, back - 0.013f));
            foreach ((float z, float y) in new[] { (top - 0.043f, back - 0.0065f), (top - 0.0125f, back - 0.03f), (top + 0.026f, front + 0.0275f) }) f.Rivet(Worn, new Vector3(side * 0.0434f, y, z), Vector3.right * side, 0.0022f);
        }

        Quaternion slope = Quaternion.LookRotation(new Vector3(0f, 0.08f, 0.074f), new Vector3(0f, -0.074f, 0.08f));
        Vector3 behind = new Vector3(0f, 0f, top + 0.004f), outward = new Vector3(0f, 0.734f, 0.679f);
        f.Turned(WalnutDark, behind - outward * 0.0036f, new Vector3(0.0706f, 0.108f, 0.0068f), slope, 0.0008f);
        f.Turned(Steel, behind + outward * 0.0008f, new Vector3(0.0866f, 0.111f, 0.0016f), slope, 0.0005f);
        foreach (int side in Sides) foreach (float along in new[] { -0.044f, 0f, 0.044f }) f.Screw(Worn, behind + outward * 0.0016f + slope * new Vector3(side * 0.0365f, along, 0f), outward, 0.0027f, along * 2000f + side * 30f);
        f.Turned(Worn, behind - outward * 0.0092f, new Vector3(0.066f, 0.097f, 0.0036f), slope, 0.0012f);
        f.Turned(Dark, new Vector3(0f, 0f, under - 0.026f), new Vector3(0.0706f, 0.066f, 0.006f), Quaternion.identity, 0f);
        f.Turned(WalnutDark, new Vector3(0f, front + 0.0034f, 0.68f), new Vector3(0.0706f, 0.0068f, 0.05f), Quaternion.identity, 0.0008f);
        f.Turned(WalnutDark, new Vector3(0f, back - 0.0034f, 0.6845f), new Vector3(0.0706f, 0.0068f, 0.059f), Quaternion.identity, 0.0008f);
        Belt(Steel, 0.6635f, 0.0872f, 0.0772f, 0.014f);

        // A frame of brass round the opening, wire across it against splinters, a tin brim against
        // the sun, which a mirror throws a long way.
        float low = top - 0.043f, high = top + 0.042f;
        foreach (float z in new[] { low, high }) f.Turned(Brass, new Vector3(0f, front - 0.0012f, z), new Vector3(0.0852f, 0.0034f, 0.0076f), Quaternion.identity, 0.0008f);
        foreach (int side in Sides)
        {
            f.Turned(Brass, new Vector3(side * 0.0388f, front - 0.0012f, top - 0.0005f), new Vector3(0.0076f, 0.0032f, 0.0785f), Quaternion.identity, 0.0008f);
            foreach (float z in new[] { low, high }) f.Screw(Worn, new Vector3(side * 0.0385f, front - 0.003f, z), Vector3.down, 0.0023f, z * 900f + side * 44f);
            f.Cut(Steel, side * 0.0428f - 0.0007f, side * 0.0428f + 0.0007f, 0.0002f, (high + 0.0045f, front), (high - 0.002f, front - 0.031f), (high - 0.03f, front - 0.012f), (high - 0.046f, front));
        }
        f.Turned(Steel, new Vector3(0f, front - 0.0155f, high + 0.0015f), new Vector3(0.0872f, 0.0325f, 0.0015f), Quaternion.Euler(11.5f, 0f, 0f), 0.0004f);
        for (int i = -1; i <= 1; i++) f.Turned(Worn, new Vector3(i * 0.0175f, front + 0.0004f, top), new Vector3(0.0011f, 0.0011f, 0.079f), Quaternion.identity, 0f);
    }

    // Six flare pistols to choose from (0 = the one in the game): after the brass Webley,
    // with a short wide barrel that breaks open. Barrel +z.
    private static void FlarePistolParts(Facets f, int look)
    {
        bool brass = look == 0 || look == 3, longBarrel = look == 2 || look == 3, flared = look == 1 || look == 3 || look == 5, band = look >= 4;
        Color barrel = brass ? Brass : Steel, frame = brass ? Steel : Worn, grip = look == 5 ? Leather : Walnut;
        float length = longBarrel ? 0.185f : 0.125f, r = look == 2 ? 0.0185f : 0.0215f, end = flared ? r * 1.42f : r * 1.13f;
        const float bore = 0.022f;
        Vector3 back = new Vector3(0f, bore, 0f);

        f.Lathe(barrel, back, Vector3.forward, 20, (0f, r * 0.98f), (0.002f, r * 1.16f), (0.018f, r * 1.16f), (0.021f, r), (length * 0.45f, r * 0.97f), (length * 0.46f, r * 1.05f), (length * 0.5f, r * 1.05f), (length * 0.51f, r * 0.97f),
            (length - 0.008f, r * 0.96f), (length, flared ? r * 1.06f : end), (length + 0.01f, end), (length + 0.013f, end * 0.96f), (length + 0.013f, r * 0.82f), (length - 0.03f, r * 0.78f));
        f.Lathe(Dark, back + Vector3.forward * (length - 0.028f), Vector3.forward, 18, (0f, r * 0.785f), (0.0005f, r * 0.785f));
        if (band) f.Lathe(Red, back + Vector3.forward * length * 0.64f, Vector3.forward, 20, (0f, r * 0.96f), (0.001f, r * 1.02f), (0.015f, r * 1.02f), (0.016f, r * 0.96f));
        f.Cut(frame, -0.0018f, 0.0018f, 0.0005f, (length - 0.012f, bore + r * 0.9f), (length - 0.006f, bore + r + 0.0068f), (length - 0.001f, bore + r + 0.0068f), (length + 0.002f, bore + r * 0.9f));

        // Frame with the hinge, side plate, hammer, the catch that lets the barrel tip.
        f.Cut(frame, -0.0132f, 0.0132f, 0.0032f, (-0.034f, 0.012f), (-0.03f, 0.031f), (-0.016f, 0.0405f), (0.002f, 0.0415f), (0.004f, 0.002f), (0.05f, -0.001f), (0.057f, -0.008f), (0.053f, -0.0165f), (0.03f, -0.018f), (0.006f, -0.0195f), (-0.012f, -0.022f), (-0.034f, -0.014f));
        f.Lathe(Worn, new Vector3(-0.0148f, -0.0085f, 0.046f), Vector3.right, 12, (0f, 0.0046f), (0.0012f, 0.0056f), (0.0284f, 0.0056f), (0.0296f, 0.0046f));
        f.Cut(frame, -0.0042f, 0.0042f, 0.0012f, (-0.028f, 0.026f), (-0.027f, 0.04f), (-0.033f, 0.049f), (-0.043f, 0.0535f), (-0.046f, 0.0505f), (-0.04f, 0.043f), (-0.037f, 0.034f), (-0.036f, 0.024f));
        for (int i = 0; i < 4; i++) f.Turned(Dark, new Vector3(0f, 0.0532f - i * 0.0012f, -0.0425f + i * 0.0023f), new Vector3(0.0078f, 0.0008f, 0.0009f), Quaternion.Euler(-25f, 0f, 0f), 0f);
        f.Sweep(frame, 8, 0.6f, Vector3.up, false, (new Vector3(0f, 0.0445f, -0.006f), 0.0058f, 0.0032f), (new Vector3(0f, 0.0468f, 0.004f), 0.0062f, 0.003f), (new Vector3(0f, 0.0472f, 0.017f), 0.005f, 0.0026f), (new Vector3(0f, 0.0462f, 0.021f), 0.0035f, 0.0018f));
        foreach (int side in Sides)
        {
            f.Cut(barrel, side > 0 ? 0.0128f : -0.0142f, side > 0 ? 0.0142f : -0.0128f, 0.0005f, (-0.026f, 0.012f), (-0.022f, 0.026f), (-0.01f, 0.032f), (-0.002f, 0.028f), (-0.002f, 0f), (-0.012f, -0.009f), (-0.024f, -0.004f));
            foreach ((float z, float y) in new[] { (-0.019f, 0.021f), (-0.0065f, 0.0015f), (0.021f, -0.01f) }) f.Screw(Worn, new Vector3(side * (z > 0f ? 0.0133f : 0.0143f), y, z), Vector3.right * side, 0.0036f, z * 4000f + y * 900f);
        }

        // The butt, raked back: two cheeks on the frame's tang, a cap and a ring.
        f.Sweep(grip, 14, 0.72f, Vector3.forward, false, (new Vector3(0f, -0.009f, -0.0235f), 0.0125f, 0.0165f), (new Vector3(0f, -0.018f, -0.027f), 0.0138f, 0.0175f), (new Vector3(0f, -0.036f, -0.0335f), 0.0142f, 0.0168f), (new Vector3(0f, -0.058f, -0.0415f), 0.0142f, 0.0175f),
            (new Vector3(0f, -0.078f, -0.0485f), 0.0148f, 0.0192f), (new Vector3(0f, -0.091f, -0.053f), 0.0148f, 0.0198f));
        f.Sweep(barrel, 14, 0.72f, Vector3.forward, false, (new Vector3(0f, -0.0885f, -0.0522f), 0.0152f, 0.0202f), (new Vector3(0f, -0.09f, -0.0527f), 0.0158f, 0.0208f), (new Vector3(0f, -0.0965f, -0.055f), 0.0155f, 0.0205f), (new Vector3(0f, -0.1f, -0.0562f), 0.0125f, 0.0172f));
        f.Strap(frame, 0f, 0.0088f, 0.003f, 3, (-0.004f, -0.0405f), (-0.018f, -0.0455f), (-0.04f, -0.0525f), (-0.062f, -0.0605f), (-0.0855f, -0.07f));
        foreach (int side in Sides)
        {
            f.Screw(Worn, new Vector3(side * 0.0141f, -0.05f, -0.0385f), Vector3.right * side, 0.0042f, side * 40f);
            if (look != 5) for (int i = 0; i < 6; i++) foreach (int lean in Sides) f.Turned(WalnutDark, new Vector3(side * 0.0143f, -0.063f - i * 0.0032f, -0.0435f - i * 0.0012f), new Vector3(0.0012f, 0.0009f, 0.0205f), Quaternion.Euler(20f + lean * 30f, 0f, 0f), 0f);
        }
        f.Lathe(frame, new Vector3(0f, -0.099f, -0.0558f), new Vector3(0f, -1f, -0.33f), 10, (0f, 0.0052f), (0.004f, 0.0045f), (0.006f, 0.003f));
        f.Ring(frame, new Vector3(0f, -0.111f, -0.0598f), Vector3.right, 0.0078f, 0.0015f, 16);

        // Guard and trigger.
        f.Strap(frame, 0f, 0.0085f, 0.0028f, 4, (-0.0165f, 0.0365f), (-0.028f, 0.0355f), (-0.0395f, 0.0265f), (-0.0435f, 0.01f), (-0.0405f, -0.006f), (-0.0325f, -0.0165f));
        f.Strap(Worn, 0f, 0.0052f, 0.0044f, 3, (-0.0165f, 0.009f), (-0.0255f, 0.0065f), (-0.0325f, 0.0085f), (-0.037f, 0.014f));
    }

    // Six flare grenades (0 = the one in the game): a paper candle in a tin, its cap, lever
    // and pull ring on top (+y), what it is shown by a band.
    private static void FlareGrenadeParts(Facets f, int look)
    {
        Color body = look == 1 ? Red : look == 2 ? Olive : look == 3 ? Worn : look == 4 ? Olive : Cream, band = look == 1 ? Cream : Red;
        bool stick = look == 4, thin = look == 5 || look == 0, ribs = look == 3;
        float r = thin ? 0.021f : 0.0265f, half = thin ? 0.062f : 0.046f;

        f.Lathe(body, Vector3.down * half, Vector3.up, 20, (0f, r * 0.97f), (0.001f, r), (half * 0.92f, r), (half * 0.93f, r * 0.985f), (half * 0.96f, r * 0.985f), (half * 0.97f, r), (half * 2f - 0.001f, r), (half * 2f, r * 0.97f));
        f.Lathe(Worn, Vector3.down * (half + 0.006f), Vector3.up, 20, (0f, r * 0.86f), (0.0012f, r * 0.98f), (0.003f, r * 1.05f), (0.0095f, r * 1.05f), (0.0105f, r * 0.99f));
        f.Lathe(Worn, Vector3.up * (half - 0.004f), Vector3.up, 20, (0f, r * 0.99f), (0.001f, r * 1.05f), (0.0075f, r * 1.05f), (0.0095f, r * 0.98f), (0.0125f, r * 0.72f), (0.0145f, r * 0.62f), (0.022f, r * 0.6f), (0.0235f, r * 0.52f), (0.0265f, r * 0.4f));
        f.Lathe(band, Vector3.up * (half * 0.3f), Vector3.up, 20, (0f, r * 0.99f), (0.0008f, r * 1.018f), (half * 0.42f - 0.0008f, r * 1.018f), (half * 0.42f, r * 0.99f));
        if (look == 0 || look == 2) f.Lathe(band, Vector3.down * (half * 0.72f), Vector3.up, 20, (0f, r * 0.99f), (0.0006f, r * 1.018f), (half * 0.14f - 0.0006f, r * 1.018f), (half * 0.14f, r * 0.99f));
        if (ribs) for (int i = 0; i < 4; i++) f.Ring(Steel, Vector3.down * (0.004f + i * 0.011f), Vector3.up, r, 0.0018f, 22, 6);

        if (stick)
        {
            f.Lathe(Walnut, Vector3.down * (half + 0.004f), Vector3.down, 14, (0f, 0.0135f), (0.008f, 0.0125f), (0.09f, 0.0112f), (0.112f, 0.0122f), (0.12f, 0.0135f), (0.128f, 0.0132f), (0.131f, 0.0105f));
            f.Lathe(Worn, Vector3.down * (half + 0.004f), Vector3.down, 14, (0f, 0.0148f), (0.009f, 0.0148f), (0.0105f, 0.0134f));
        }

        // Print on the paper, the seam up its side.
        if (look != 3) for (int i = 0; i < 3; i++) f.Turned(Dark, new Vector3(0f, -half * (0.08f + i * 0.14f), r * 1.001f), new Vector3(i == 1 ? 0.0072f : 0.0105f, 0.0021f, 0.0008f), Quaternion.identity, 0f);
        f.Turned(body, new Vector3(-r * 1.001f, -half * 0.02f, 0f), new Vector3(0.0012f, half * 1.76f, 0.0055f), Quaternion.identity, 0.0004f);

        // Lever, the fuze's nipple, pin and ring.
        f.Sweep(Brass, 8, 0.5f, Vector3.right, false, (new Vector3(0f, half + 0.023f, 0f), 0.0062f, 0.0014f), (new Vector3(r * 0.55f, half + 0.0225f, 0f), 0.006f, 0.0014f), (new Vector3(r * 0.98f, half + 0.0165f, 0f), 0.0058f, 0.0013f), (new Vector3(r * 1.13f, half + 0.004f, 0f), 0.0056f, 0.0013f),
            (new Vector3(r * 1.13f, half * 0.4f, 0f), 0.0052f, 0.0013f), (new Vector3(r * 1.22f, half * 0.1f, 0f), 0.0048f, 0.0012f));
        f.Lathe(Brass, new Vector3(0f, half + 0.022f, -0.0095f), Vector3.forward, 8, (0f, 0.0014f), (0.021f, 0.0014f));
        f.Ring(Worn, new Vector3(0f, half + 0.022f, 0.0215f), Vector3.right, 0.0098f, 0.0013f, 18);
    }
}
