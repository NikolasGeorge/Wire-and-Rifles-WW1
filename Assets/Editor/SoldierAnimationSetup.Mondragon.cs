using System.Text;
using UnityEditor;
using UnityEngine;

// The Mondragón of 1908, Mexico's self-loading rifle made by SIG in Switzerland, which the Germans gave
// their airmen: the only one of its kind in the game, with a straight magazine for ten rounds (both the
// user's wish). Drawn part by part after a photograph of the one in the Royal Armouries in Leeds, in the
// elites' paint. Held like the Garand, whose trigger is all that is left of it, and loaded like the carbine.
// Batch MondragonFromCommandLine makes it anew, over the old one, and only this one: mondragon.png (left,
// right, from afar), mondragon-hip.png, -aim.png, reload-fp.png, reload-world.png. Then Shoulders, Pictures.
public static partial class SoldierAnimationSetup
{
    private static Hybrid Mondragon => new Hybrid
    {
        id = WeaponId.Mondragon, from = WeaponId.Garand, folder = "Guns", add = MondragonParts, cutAway = (part, at) => !part.Contains("Trigger"),
        muzzle = new Vector3(0f, MondragonBore, 0.955f), load = new Vector3(0f, -0.079f, 0.168f), loadedLike = WeaponId.SemiAutoRifle,
        wrist = new Vector3(0.0104f, 0.0075f, -0.041f), fore = new Vector3(0f, 0.044f, 0.305f),
        aim = gun => AimAlong(gun, new Vector3(0f, MondragonSights, 0.9125f), new Vector3(0f, MondragonSights, 0.3325f), 0.1f),
        moving = new[] { Pulled("WWII_Rifle_B_Trigger"), Back("Mondragon_Bolt", 0.07f) }
    };

    private const float MondragonBore = 0.056f, MondragonSights = 0.0885f;

    private static void MondragonParts(Facets f)
    {
        const float bore = MondragonBore, body = 0.0585f;

        // The stock in one piece to the band and on to the cap, wood over the barrel.
        f.Carved(Walnut, 22, 0.62f, (-0.375f, -0.0553f, 0.0215f, 0.0638f), (-0.33f, -0.0486f, 0.0222f, 0.0599f), (-0.27f, -0.038f, 0.0222f, 0.0527f), (-0.21f, -0.0274f, 0.0216f, 0.0454f), (-0.165f, -0.0193f, 0.0208f, 0.0401f), (-0.14f, -0.0154f, 0.0203f, 0.0365f),
            (-0.127f, -0.0151f, 0.02f, 0.0329f), (-0.114f, -0.0158f, 0.0197f, 0.0286f), (-0.098f, -0.0132f, 0.0194f, 0.0261f), (-0.07f, -0.0053f, 0.0195f, 0.0258f), (-0.04f, 0.0045f, 0.0205f, 0.026f), (-0.02f, 0.0115f, 0.022f, 0.024f), (0.004f, 0.0192f, 0.0232f, 0.0172f), (0.04f, 0.021f, 0.0237f, 0.0153f), (0.236f, 0.0212f, 0.0237f, 0.0152f));
        f.Carved(Walnut, 22, 0.62f, (0.211f, 0.0332f, 0.0237f, 0.0274f), (0.3f, 0.0338f, 0.0234f, 0.0272f), (0.46f, 0.0355f, 0.0225f, 0.0252f), (0.573f, 0.0377f, 0.0214f, 0.0231f), (0.757f, 0.0394f, 0.0198f, 0.0214f));
        f.Carved(Walnut, 20, 0.72f, (0.2715f, 0.0588f, 0.0212f, 0.0196f), (0.36f, 0.058f, 0.0206f, 0.0198f), (0.46f, 0.0575f, 0.0198f, 0.0184f), (0.573f, 0.0562f, 0.0189f, 0.0172f), (0.757f, 0.0548f, 0.0176f, 0.0146f));
        // Where the two meet, and a groove for the fingers along the lower one.
        foreach (int side in Sides)
        {
            f.Turned(Dark, new Vector3(side * 0.0214f, 0.0604f, 0.366f), new Vector3(0.0016f, 0.0011f, 0.19f), Quaternion.Euler(0f, side * 0.35f, 0f), 0f);
            f.Turned(Dark, new Vector3(side * 0.0196f, 0.0592f, 0.52f), new Vector3(0.0016f, 0.0011f, 0.1f), Quaternion.Euler(0.4f, side * 0.5f, 0f), 0f);
            f.Turned(Dark, new Vector3(side * 0.0184f, 0.0575f, 0.671f), new Vector3(0.0016f, 0.0011f, 0.166f), Quaternion.Euler(0.4f, side * 0.45f, 0f), 0f);
            Vector3 On(float z, float y) => new Vector3(side * Mathf.Lerp(0.0236f, 0.0227f, (z - 0.28f) / 0.16f), y, z);
            f.Chequered(WalnutDark, On(0.272f, 0.049f), On(0.425f, 0.05f), On(0.415f, 0.026f), On(0.282f, 0.0225f), Vector3.right * side, 26, 5, 0.001f);
        }

        ButtPlate(f, Steel, -0.378f, -0.0553f, 0.0215f, 0.0634f);
        foreach (int side in Sides) Disc(f, side * 0.0223f, -0.036f, -0.318f, 0.0092f);
        SlingLoop(f, new Vector3(0f, -0.0785f, -0.236f), 0.0112f);

        // Band with its loop, cap at the end of the wood, the piston's cylinder looking out below the barrel.
        f.Stock(Steel, 22, 0.66f, (0.5685f, 0.0438f, 0.0214f, 0.0298f), (0.57f, 0.0438f, 0.0228f, 0.0312f), (0.5855f, 0.0438f, 0.0226f, 0.0308f), (0.587f, 0.0438f, 0.0212f, 0.0294f));
        foreach (float z in new[] { 0.5715f, 0.584f }) f.Stock(Steel, 22, 0.66f, (z - 0.0015f, 0.0438f, 0.0226f, 0.0309f), (z - 0.0007f, 0.0438f, 0.0235f, 0.0318f), (z + 0.0007f, 0.0438f, 0.0235f, 0.0318f), (z + 0.0015f, 0.0438f, 0.0226f, 0.0309f));
        HeadsBoth(f, 0.0229f, (0.5778f, 0.028f, 0.0038f));
        SlingLoop(f, new Vector3(0f, 0.0115f, 0.5735f), 0.0115f);
        f.Stock(Steel, 22, 0.66f, (0.7535f, 0.0437f, 0.0192f, 0.0248f), (0.7555f, 0.0437f, 0.0206f, 0.0262f), (0.7745f, 0.0437f, 0.0204f, 0.026f), (0.7775f, 0.0437f, 0.0178f, 0.0234f));
        HeadsBoth(f, 0.0205f, (0.765f, 0.047f, 0.0034f));
        foreach (int side in Sides) f.Turned(Iron, new Vector3(side * 0.0214f, 0.0445f, 0.735f), new Vector3(0.0024f, 0.0078f, 0.042f), Quaternion.Euler(0f, -side * 1.2f, 0f), 0.0008f);
        f.Lathe(Iron, new Vector3(0f, 0.0318f, 0.771f), Vector3.forward, 18, (0f, 0.0102f), (0.0085f, 0.0102f), (0.01f, 0.0088f), (0.0135f, 0.0088f));
        f.Lathe(Worn, new Vector3(0f, 0.0318f, 0.784f), Vector3.forward, 18, (0f, 0.0074f), (0.0085f, 0.0074f), (0.0098f, 0.0062f), (0.0112f, 0.0062f), (0.0122f, 0.0074f), (0.0162f, 0.0074f), (0.0178f, 0.0056f), (0.0222f, 0.0052f), (0.0232f, 0.004f));
        for (int i = 0; i < 6; i++) f.Turned(Dark, new Vector3(0f, 0.0318f, 0.7885f) + Quaternion.Euler(0f, 0f, i * 60f) * new Vector3(0f, 0.0074f, 0f), new Vector3(0.0015f, 0.0008f, 0.0058f), Quaternion.Euler(0f, 0f, i * 60f), 0f);

        // Barrel, its sight on a ring, the catch for the bayonet below.
        f.Lathe(Steel, new Vector3(0f, bore, 0.76f), Vector3.forward, 22, (0f, 0.0088f), (0.018f, 0.0088f), (0.02f, 0.0081f), (0.12f, 0.0074f), (0.189f, 0.0072f), (0.1925f, 0.0062f), (0.1925f, 0.0036f), (0.17f, 0.0032f));
        f.Lathe(Iron, new Vector3(0f, bore, 0.9f), Vector3.forward, 22, (0f, 0.0076f), (0.0014f, 0.0096f), (0.0236f, 0.0096f), (0.025f, 0.0076f));
        FrontSight(f, 0f, 0.0645f, MondragonSights, 0.9125f);
        f.Turned(Iron, new Vector3(0f, 0.0452f, 0.8435f), new Vector3(0.0078f, 0.0105f, 0.0265f), Quaternion.identity, 0.0016f);
        f.Turned(Iron, new Vector3(0f, 0.0395f, 0.8435f), new Vector3(0.0128f, 0.0052f, 0.0225f), Quaternion.identity, 0.0014f);
        HeadsBoth(f, 0.0038f, (0.8435f, 0.0462f, 0.0024f));

        // Rear sight: a long leaf on its bed, the slide on it, the notch.
        f.Turned(Steel, new Vector3(0f, 0.0772f, 0.342f), new Vector3(0.0205f, 0.0064f, 0.146f), Quaternion.Euler(0.25f, 0f, 0f), 0.0018f);
        foreach (int side in Sides) f.Turned(Steel, new Vector3(side * 0.0088f, 0.0808f, 0.309f), new Vector3(0.0024f, 0.0042f, 0.072f), Quaternion.identity, 0.0008f);
        f.Turned(Iron, new Vector3(0f, 0.0818f, 0.349f), new Vector3(0.0118f, 0.0024f, 0.126f), Quaternion.Euler(0.4f, 0f, 0f), 0.0007f);
        for (int i = 0; i < 9; i++) f.Turned(Dark, new Vector3(i % 2 == 0 ? 0f : 0.0022f, 0.0831f - i * 0.00004f, 0.354f + i * 0.0062f), new Vector3(i % 2 == 0 ? 0.0088f : 0.0044f, 0.0004f, 0.0008f), Quaternion.identity, 0f);
        f.Turned(Worn, new Vector3(0f, 0.0822f, 0.3465f), new Vector3(0.0192f, 0.0046f, 0.0098f), Quaternion.identity, 0.0011f);
        foreach (int side in Sides) f.Lathe(Worn, new Vector3(side * 0.0094f, 0.0822f, 0.3465f), Vector3.right * side, 14, (0f, 0.0036f), (0.0034f, 0.0036f), (0.0042f, 0.0028f));
        f.Turned(Iron, new Vector3(0f, 0.0815f, 0.3325f), new Vector3(0.0142f, 0.0038f, 0.0046f), Quaternion.identity, 0.0008f);
        Notch(f, 0f, MondragonSights, 0.3325f, 0.0068f, 0.0046f);
        foreach (float z in new[] { 0.279f, 0.4065f }) f.Screw(Worn, new Vector3(0f, 0.0806f, z), Vector3.up, 0.0028f, z * 800f);

        // Receiver: the ring the barrel goes into, the tube with its long lid, the cap with the spring behind it.
        f.Lathe(Steel, new Vector3(0f, 0.0555f, 0.2165f), Vector3.forward, 26, (0f, 0.0174f), (0.0012f, 0.0188f), (0.0475f, 0.0188f), (0.0495f, 0.0174f), (0.056f, 0.0174f));
        f.Turned(Steel, new Vector3(0f, 0.044f, 0.243f), new Vector3(0.0448f, 0.0215f, 0.0545f), Quaternion.identity, 0.004f);
        f.Lathe(Steel, new Vector3(0f, body, -0.017f), Vector3.forward, 26, (0f, 0.0162f), (0.2355f, 0.0162f));
        f.Lathe(Steel, new Vector3(0f, body, -0.0405f), Vector3.forward, 26, (0f, 0.0174f), (0.0015f, 0.0196f), (0.0055f, 0.0204f), (0.0195f, 0.0204f), (0.0245f, 0.0192f), (0.0262f, 0.0166f));
        f.Turned(Steel, new Vector3(0f, 0.0455f, -0.0275f), new Vector3(0.0372f, 0.0255f, 0.0255f), Quaternion.identity, 0.0045f);
        f.Lathe(Iron, new Vector3(0f, body + 0.001f, -0.0395f), Vector3.back, 22, (0f, 0.0122f), (0.0105f, 0.0122f), (0.0118f, 0.0112f), (0.0128f, 0.0112f), (0.0138f, 0.0122f), (0.0165f, 0.0118f), (0.0185f, 0.0092f), (0.0192f, 0.0042f));
        for (int i = 0; i < 16; i++) f.Turned(Dark, new Vector3(0f, body + 0.001f, -0.0455f) + Quaternion.Euler(0f, 0f, i * 22.5f) * new Vector3(0f, 0.0122f, 0f), new Vector3(0.0011f, 0.0008f, 0.0078f), Quaternion.Euler(0f, 0f, i * 22.5f), 0f);
        f.Screw(Worn, new Vector3(0f, body + 0.001f, -0.0586f), Vector3.back, 0.0034f, 65f);

        const float lid = 0.0182f;
        f.Sheet(Iron, (u, v) => new Vector3(Mathf.Cos(u * Mathf.Deg2Rad) * lid, body + Mathf.Sin(u * Mathf.Deg2Rad) * lid, v), new Vector2(26f, 154f), new Vector2(-0.0155f, 0.137f), 14, 1, 0.0022f, new Vector3(0f, body, 0.06f), 0.0008f);
        f.Turned(Iron, new Vector3(0f, body + 0.0192f, 0.056f), new Vector3(0.0072f, 0.0022f, 0.128f), Quaternion.identity, 0.0008f);
        foreach (int side in Sides) f.Turned(Dark, new Vector3(side * 0.0066f, body + 0.0186f, 0.056f), new Vector3(0.001f, 0.0011f, 0.122f), Quaternion.Euler(0f, 0f, -side * 20f), 0f);
        f.Turned(Worn, new Vector3(0f, body + 0.0212f, 0.1245f), new Vector3(0.0096f, 0.0036f, 0.0105f), Quaternion.identity, 0.0011f);
        for (int i = 0; i < 3; i++) f.Turned(Dark, new Vector3(0f, body + 0.0231f, 0.1213f + i * 0.0032f), new Vector3(0.0078f, 0.0004f, 0.0009f), Quaternion.identity, 0f);

        // The walls at its sides: at the right two grooves for the handle to run in, at the left what the maker struck into it.
        f.Turned(Steel, new Vector3(0f, 0.0425f, 0.1f), new Vector3(0.0418f, 0.0185f, 0.234f), Quaternion.identity, 0.003f);
        f.Turned(Worn, new Vector3(0.0212f, 0.0462f, 0.082f), new Vector3(0.0032f, 0.0156f, 0.158f), Quaternion.identity, 0.001f);
        foreach (float y in new[] { 0.0497f, 0.0432f }) f.Turned(Dark, new Vector3(0.0229f, y, 0.0795f), new Vector3(0.0005f, 0.0013f, 0.15f), Quaternion.identity, 0f);
        f.Turned(Dark, new Vector3(0.0162f, 0.0592f, 0.114f), new Vector3(0.004f, 0.0086f, 0.202f), Quaternion.identity, 0f);
        f.Lathe(Worn, new Vector3(0.0062f, 0.0588f, 0.012f), Vector3.forward, 16, (0f, 0.0104f), (0.002f, 0.0118f), (0.146f, 0.0118f));
        f.Turned(Steel, new Vector3(-0.0208f, 0.0478f, 0.1f), new Vector3(0.0036f, 0.0128f, 0.226f), Quaternion.identity, 0.0011f);
        Heads(f, -0.0226f, (-0.002f, 0.0478f, 0.0032f), (0.202f, 0.0478f, 0.0032f));
        Heads(f, 0.0212f, (-0.0045f, 0.0462f, 0.003f));
        StruckFlat(f, -1, -0.0226f, 0.152f, 0.0479f, "1908", 0.0072f);
        StruckFlat(f, -1, -0.0226f, 0.062f, 0.0479f, "3751", 0.0054f);
        Heads(f, -0.0236f, (0.2435f, 0.0165f, 0.0044f), (0.0985f, 0.0195f, 0.0044f));
        Heads(f, 0.0236f, (0.2435f, 0.0165f, 0.0044f), (0.0985f, 0.0195f, 0.0044f));

        // What closes the bolt and cocks it by hand: a block on the rod, its catch to be pressed, the knob below.
        Facets b = f.Part("Bolt");
        b.Cut(Worn, 0.0176f, 0.0282f, 0.0014f, (0.1585f, 0.0405f), (0.1585f, 0.0588f), (0.1655f, 0.0655f), (0.2065f, 0.0655f), (0.2125f, 0.0608f), (0.2125f, 0.0405f), (0.2055f, 0.0368f), (0.1655f, 0.0368f));
        b.Turned(Iron, new Vector3(0.0288f, 0.0538f, 0.1835f), new Vector3(0.0036f, 0.0128f, 0.0262f), Quaternion.identity, 0.0011f);
        for (int i = 0; i < 6; i++) b.Turned(Worn, new Vector3(0.0307f, 0.0538f, 0.1735f + i * 0.004f), new Vector3(0.0011f, 0.0106f, 0.0017f), Quaternion.identity, 0.0004f);
        b.Lathe(Worn, new Vector3(0.0272f, 0.0425f, 0.1835f), Vector3.right, 18, (0f, 0.0052f), (0.0042f, 0.0048f), (0.0052f, 0.0062f), (0.0064f, 0.0078f), (0.0148f, 0.0084f), (0.0178f, 0.0076f), (0.0192f, 0.0056f), (0.0194f, 0.0024f));
        for (int i = 0; i < 10; i++) b.Turned(Dark, new Vector3(0.0378f, 0.0425f, 0.1835f) + Quaternion.Euler(i * 36f, 0f, 0f) * new Vector3(0f, 0.0083f, 0f), new Vector3(0.0062f, 0.0007f, 0.0011f), Quaternion.Euler(i * 36f, 0f, 0f), 0f);
        b.Lathe(Iron, new Vector3(0.0232f, 0.0648f, 0.1865f), Vector3.up, 14, (0f, 0.0052f), (0.0032f, 0.0052f), (0.0042f, 0.0042f));
        Heads(b, 0.0282f, (0.2065f, 0.0482f, 0.0026f), (0.1645f, 0.0482f, 0.0026f));

        // Trigger guard, the lever that sets it from fire to safe in front of it, the magazine's catch.
        Guard(f, Iron, 0.0135f, (0.0042f, -0.0035f), (-0.0082f, -0.0025f), (-0.022f, 0.0005f), (-0.034f, 0.009f), (-0.0405f, 0.0235f), (-0.039f, 0.0405f), (-0.0285f, 0.0512f), (-0.012f, 0.0552f), (0.003f, 0.0568f));
        f.Turned(Iron, new Vector3(0f, 0.0042f, 0.053f), new Vector3(0.0188f, 0.0052f, 0.118f), Quaternion.identity, 0.0018f);
        f.Turned(Iron, new Vector3(0f, -0.0032f, -0.0205f), new Vector3(0.0138f, 0.0036f, 0.038f), Quaternion.Euler(-24f, 0f, 0f), 0.0014f);
        foreach (float z in new[] { 0.0645f, 0.0035f }) f.Screw(Worn, new Vector3(0f, 0.0014f, z), Vector3.down, 0.0036f, z * 1500f);
        f.Cut(Worn, -0.0036f, 0.0036f, 0.0009f, Facets.Drawn(2, (0.0735f, 0.002f), (0.0745f, -0.0058f), (0.0805f, -0.0102f), (0.0868f, -0.0108f), (0.0905f, -0.0082f), (0.0862f, -0.0064f), (0.0815f, -0.0042f), (0.0812f, 0.002f)));
        f.Turned(Iron, new Vector3(0f, -0.0042f, 0.1005f), new Vector3(0.0128f, 0.0142f, 0.0058f), Quaternion.Euler(-9f, 0f, 0f), 0.0014f);
        f.Turned(Worn, new Vector3(0f, -0.0112f, 0.0988f), new Vector3(0.0152f, 0.0048f, 0.0078f), Quaternion.Euler(-9f, 0f, 0f), 0.0014f);
        for (int i = 0; i < 3; i++) f.Turned(Dark, new Vector3(0f, -0.0096f - i * 0.0017f, 0.0949f + i * 0.0002f), new Vector3(0.0125f, 0.0007f, 0.0006f), Quaternion.Euler(-9f, 0f, 0f), 0f);

        // Where the magazine goes in: a collar round it, dark while it is out.
        f.Turned(Steel, new Vector3(0f, 0.0032f, 0.168f), new Vector3(0.0412f, 0.0098f, 0.1235f), Quaternion.identity, 0.003f);
        f.Turned(Iron, new Vector3(0f, -0.0024f, 0.168f), new Vector3(0.0382f, 0.0036f, 0.119f), Quaternion.identity, 0.0012f);
        f.Turned(Dark, new Vector3(0f, -0.0042f, 0.168f), new Vector3(0.0286f, 0.0008f, 0.1042f), Quaternion.identity, 0f);
        HeadsBoth(f, 0.0206f, (0.2145f, 0.0035f, 0.0028f), (0.1215f, 0.0035f, 0.0028f));

        MondragonMagazine(f.Part("Mag"));
    }

    // Straight, for ten rounds in two rows: pressed ribs along its sides, holes to count by, a foot that is
    // pulled off to clean it. All of it, for it comes out: open at the top, the first round between its lips.
    private static void MondragonMagazine(Facets m)
    {
        const float z = 0.168f, wide = 0.0292f, deep = 0.1052f, top = 0.031f, foot = -0.0842f;
        m.Turned(Steel, new Vector3(0f, (top + foot) * 0.5f, z), new Vector3(wide, top - foot, deep), Quaternion.identity, 0.0028f);
        m.Turned(Dark, new Vector3(0f, top + 0.0002f, z), new Vector3(wide - 0.0042f, 0.0006f, deep - 0.006f), Quaternion.identity, 0f);
        foreach (int side in Sides) m.Turned(Worn, new Vector3(side * (wide * 0.5f - 0.0018f), top + 0.0022f, z - 0.012f), new Vector3(0.0018f, 0.0068f, deep * 0.6f), Quaternion.Euler(0f, 0f, side * 16f), 0.0006f);

        // The first round: rim, case and bullet.
        Vector3 round = new Vector3(0.0032f, top + 0.0035f, z - deep * 0.47f);
        m.Lathe(Brass, round, Vector3.forward, 14, (0f, 0.0042f), (0.0006f, 0.0056f), (0.0018f, 0.0056f), (0.0026f, 0.0046f), (0.0036f, 0.0056f), (0.056f, 0.0052f), (0.0625f, 0.0038f), (0.0695f, 0.0037f));
        m.Lathe(Worn, round + Vector3.forward * 0.0695f, Vector3.forward, 14, (0f, 0.0034f), (0.0085f, 0.0033f), (0.0175f, 0.0022f), (0.0235f, 0.0006f));

        // Foot plate with its catch, a band pressed round it above.
        m.Turned(Iron, new Vector3(0f, foot - 0.0012f, z), new Vector3(wide + 0.0042f, 0.0062f, deep + 0.0048f), Quaternion.identity, 0.0019f);
        m.Turned(Iron, new Vector3(0f, foot + 0.0058f, z), new Vector3(wide + 0.0014f, 0.0032f, deep + 0.0016f), Quaternion.identity, 0.0009f);
        m.Lathe(Worn, new Vector3(0f, foot - 0.0042f, z + 0.022f), Vector3.down, 14, (0f, 0.0044f), (0.0012f, 0.0044f), (0.002f, 0.0032f));
        m.Turned(Iron, new Vector3(0f, -0.011f, z - deep * 0.5f - 0.0012f), new Vector3(0.0135f, 0.0072f, 0.0038f), Quaternion.identity, 0.001f);

        foreach (int side in Sides)
        {
            float x = side * wide * 0.5f;
            foreach (float at in new[] { -0.0335f, 0.0035f, 0.0335f }) m.Turned(Steel, new Vector3(x, -0.0435f, z + at), new Vector3(0.0024f, 0.0615f, 0.0066f), Quaternion.identity, 0.001f);
            m.Turned(Dark, new Vector3(x + side * 0.0002f, -0.0435f, z - 0.0435f), new Vector3(0.0006f, 0.0585f, 0.0012f), Quaternion.identity, 0f);

            for (int i = 0; i < 4; i++)
            {
                Vector3 hole = new Vector3(x - side * 0.0006f, -0.0205f - i * 0.0152f, z - 0.015f);
                m.Lathe(Iron, hole, Vector3.right * side, 14, (0f, 0.0046f), (0.0012f, 0.0046f), (0.0016f, 0.0038f));
                m.Lathe(Brass, hole, Vector3.right * side, 12, (0f, 0.0032f), (0.0018f, 0.0031f));
            }

            StruckFlat(m, side, x, z + 0.0185f, -0.0265f, "10", 0.0086f);
        }
    }

    // Figures struck into a flat side: its x there.
    private static void StruckFlat(Facets f, int side, float x, float z, float y, string number, float high)
    {
        float wide = high * 0.58f, step = high * 0.86f, start = -(number.Length * step - (step - wide)) * 0.5f;

        for (int n = 0; n < number.Length; n++)
        {
            var line = figures[number[n]];
            Vector3 On((float x, float y) p) => new Vector3(x, y + (p.y - 0.5f) * high, z + side * (start + n * step + p.x * wide));
            for (int i = 1; i < line.Length; i++) f.Stroke(Dark, (On(line[i - 1]), Vector3.right * side), (On(line[i]), Vector3.right * side), high * 0.15f);
        }
    }

    public static void MondragonFromCommandLine()
    {
        var log = new StringBuilder("[Mondragon]\n");
        WeaponVisuals visuals = MakeHybrids(new[] { Mondragon }, log);
        EliteGunPictures(visuals, new[] { WeaponId.Mondragon }, "mondragon");
        ReloadPreviews(visuals, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log, false, WeaponId.Mondragon);
        HoldPreviews(visuals, new[] { WeaponId.Mondragon });
        Debug.Log(log.ToString());
        Finished();
    }
}
