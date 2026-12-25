using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Engineer's grenade satchel (others pull two out of it) and the tin a flare burns in. In the
// paint of the rest of the equipment (KitPaint.cs). Batch SatchelFromCommandLine makes both anew,
// fits the satchel to his hand and renders equipment.png, -held.png and -fp.png of it alone;
// FlaresFromCommandLine renders Builds/soldier-shots/flares-lit.png on the real map.
public static partial class SoldierAnimationSetup
{
    // The front +z, up +y, its bottom at 0: a canvas bag, its flap thrown back, bombs and stick
    // grenades standing in it, carried by its strap drawn short.
    private static void SatchelParts(Bench b)
    {
        const float wide = 0.142f, deep = 0.05f, high = 0.205f;
        Vector3 Up(float y, float z = 0f, float x = 0f) => new Vector3(x, y, z);

        // The bag: it sags and bulges with what is in it.
        b.Draw(f => f.Sweep(Canvas, 24, 0.42f, Vector3.forward, false, (Up(0f), wide - 0.02f, deep - 0.014f), (Up(0.004f), wide - 0.007f, deep - 0.004f), (Up(0.022f), wide + 0.003f, deep + 0.006f), (Up(0.05f, 0.002f), wide + 0.0065f, deep + 0.011f),
            (Up(0.075f, 0.001f), wide + 0.004f, deep + 0.0085f), (Up(0.1f, 0.002f), wide + 0.0055f, deep + 0.0095f), (Up(0.14f), wide + 0.0015f, deep + 0.0055f), (Up(0.168f), wide + 0.0025f, deep + 0.005f), (Up(high), wide - 0.001f, deep)));

        // Leather sewn round its foot, a seam down either side.
        b.Draw(f => f.Sweep(Leather, 24, 0.42f, Vector3.forward, false, (Up(-0.001f), wide - 0.018f, deep - 0.012f), (Up(0.0035f), wide - 0.004f, deep - 0.001f), (Up(0.02f), wide + 0.0055f, deep + 0.0085f), (Up(0.0265f), wide + 0.0062f, deep + 0.0095f), (Up(0.0272f), wide + 0.003f, deep + 0.006f)));
        foreach (int side in Sides)
        {
            b.Draw(f => f.Sweep(LinenDark, 6, 0.6f, Vector3.forward, false, (Up(0.028f, 0f, side * (wide + 0.0055f)), 0.0022f, 0.0075f), (Up(0.075f, 0f, side * (wide + 0.0055f)), 0.0022f, 0.0075f), (Up(0.14f, 0f, side * (wide + 0.003f)), 0.0022f, 0.0075f), (Up(high - 0.002f, 0f, side * wide), 0.0022f, 0.0075f)));
            // Rivets where the leather is under strain.
            b.Draw(f => { foreach (float x in new[] { 0.05f, 0.105f }) f.Rivet(Brass, Up(0.0165f, deep + 0.0085f - (x > 0.1f ? 0.004f : 0f), side * x), Vector3.forward, 0.0034f); });
        }

        // The rim: bound, and dark inside.
        Vector3[] Rim(float y, float less) => Enumerable.Range(0, 24).Select(i =>
        {
            float a = (i + 0.5f) * Mathf.PI * 2f / 24f, x = Mathf.Cos(a), z = Mathf.Sin(a);
            return Up(y, Mathf.Sign(z) * Power(Mathf.Abs(z), 0.42f) * (deep - less), Mathf.Sign(x) * Power(Mathf.Abs(x), 0.42f) * (wide - less));
        }).ToArray();
        b.Draw(f => f.Sweep(LinenDark, 6, 0.75f, Vector3.up, true, Rim(high - 0.004f, 0.0005f).Select(p => (p, 0.0024f, 0.0062f)).ToArray()));
        b.Draw(f => f.Turned(Dark, Up(high - 0.022f), new Vector3(wide * 1.86f, 0.03f, deep * 1.8f), Quaternion.identity, 0f));

        // A pocket on the front, its flap shut with a stud, and what is stencilled on it.
        const float face = deep + 0.0085f;
        b.Draw(f => f.Sweep(Canvas, 16, 0.4f, Vector3.forward, false, (Up(0.036f, face, 0f), 0.05f, 0.006f), (Up(0.04f, face, 0f), 0.056f, 0.0105f), (Up(0.07f, face + 0.0005f, 0f), 0.0575f, 0.0135f), (Up(0.11f, face, 0f), 0.0555f, 0.0105f), (Up(0.114f, face - 0.001f, 0f), 0.053f, 0.007f)));
        b.Draw(f => f.Sweep(Canvas, 10, 0.4f, Vector3.back, false, (Up(0.122f, face - 0.006f), 0.0585f, 0.0016f), (Up(0.1195f, face + 0.006f), 0.0588f, 0.0019f), (Up(0.111f, face + 0.0122f), 0.0588f, 0.0019f), (Up(0.093f, face + 0.0146f), 0.0578f, 0.0019f), (Up(0.083f, face + 0.0152f), 0.05f, 0.0019f), (Up(0.078f, face + 0.0152f), 0.034f, 0.0017f)));
        b.Draw(f => f.Lathe(Brass, Up(0.0875f, face + 0.0158f), Vector3.forward, 14, (0f, 0.0062f), (0.0016f, 0.0062f), (0.0022f, 0.0044f), (0.0038f, 0.0048f), (0.0052f, 0.0034f), (0.0056f, 0f)));
        b.Draw(f => f.OnlyNear(() =>
        {
            foreach ((float x, float y, float w) in new[] { (-0.028f, 0.062f, 0.011f), (-0.013f, 0.062f, 0.009f), (0.004f, 0.062f, 0.012f), (0.022f, 0.062f, 0.014f), (-0.018f, 0.053f, 0.02f), (0.012f, 0.053f, 0.026f) }) f.Turned(KitStencil, Up(y, face + 0.0133f, x), new Vector3(w, 0.0052f, 0.0011f), Quaternion.Euler(0f, 0f, b.Rnd(-2f, 2f)), 0f);
        }));

        // The flap, thrown back and hanging down behind, two straps on it with their buckles.
        Vector3[] way = { Up(high * 0.82f, -deep - 0.0045f), Up(high - 0.003f, -deep - 0.0035f), Up(high + 0.0125f, -deep - 0.011f), Up(high + 0.015f, -deep - 0.0235f), Up(high + 0.002f, -deep - 0.0345f), Up(high - 0.035f, -deep - 0.038f), Up(high - 0.08f, -deep - 0.032f), Up(high - 0.118f, -deep - 0.0265f) };
        List<Vector3> line = Facets.Curve(way, 3);
        int last = line.Count - 1;
        b.Draw(f => f.Sweep(Canvas, 10, 0.4f, Vector3.back, false, line.Select((p, i) => (p, wide - 0.001f - 0.018f * Mathf.Pow(Mathf.InverseLerp(last - 4, last, i), 2f), 0.0019f)).ToArray()));
        foreach (int side in Sides) b.Draw(f => f.Sweep(LinenDark, 6, 0.6f, Vector3.back, false, line.Select((p, i) => (p + Vector3.right * side * (wide - 0.0035f - 0.018f * Mathf.Pow(Mathf.InverseLerp(last - 4, last, i), 2f)), 0.0036f, 0.0029f)).ToArray()));

        foreach (int side in Sides)
        {
            float x = side * 0.082f;
            b.Draw(f => f.Sweep(Leather, 6, 0.4f, Vector3.back, false, line.Skip(3).Select(p => (p + new Vector3(x, 0.0004f, -0.0028f), 0.0105f, 0.0016f)).Concat(new[] { (line[last] + new Vector3(x + side * 0.004f, -0.03f, 0.004f), 0.0105f, 0.0016f), (line[last] + new Vector3(x + side * 0.011f, -0.056f, 0.013f), 0.0062f, 0.0014f) }).ToArray()));

            // On the bag's front the buckle it goes into.
            b.Draw(f => f.Sweep(Leather, 6, 0.4f, Vector3.back, false, (Up(0.168f, deep + 0.0062f, x), 0.0105f, 0.0016f), (Up(0.148f, deep + 0.0072f, x), 0.0105f, 0.0016f), (Up(0.126f, deep + 0.009f, x), 0.0105f, 0.0016f)));
            b.Draw(f =>
            {
                Vector3 at = Up(0.129f, deep + 0.0115f, x);
                foreach (int s in Sides) f.Turned(Worn, at + Vector3.right * s * 0.013f, new Vector3(0.0028f, 0.022f, 0.0028f), Quaternion.identity, 0.0006f);
                foreach (int s in Sides) f.Turned(Worn, at + Vector3.up * s * 0.0105f, new Vector3(0.0288f, 0.0028f, 0.0028f), Quaternion.identity, 0.0006f);
                f.Turned(Worn, at + Vector3.forward * 0.0012f, new Vector3(0.0022f, 0.021f, 0.0018f), Quaternion.identity, 0.0004f);
                f.Rivet(Brass, Up(0.158f, deep + 0.0085f, x), Vector3.forward, 0.003f);
            });
        }

        // Its strap, drawn short: up from a ring at either end, over the hand's place in the middle.
        Vector3[] arch = { Up(0.172f, 0f, -wide - 0.006f), Up(high + 0.02f, 0f, -wide - 0.004f), Up(high + 0.075f, 0f, -wide + 0.03f), Up(high + 0.118f, 0f, -0.062f), Up(high + 0.13f, 0f, 0f), Up(high + 0.118f, 0f, 0.062f), Up(high + 0.075f, 0f, wide - 0.03f), Up(high + 0.02f, 0f, wide + 0.004f), Up(0.172f, 0f, wide + 0.006f) };
        b.Draw(f => f.Sweep(KitOlive, 8, 0.4f, Vector3.forward, false, Facets.Curve(arch, 3).Select(p => (p, 0.0021f, 0.0135f)).ToArray()));
        b.Draw(f => f.Sweep(Leather, 10, 0.7f, Vector3.forward, false, Facets.Curve(new[] { Up(high + 0.1255f, 0f, -0.045f), Up(high + 0.1305f, 0f, 0f), Up(high + 0.1255f, 0f, 0.045f) }, 4).Select((p, i) => (p, i == 0 || i == 8 ? 0.0032f : 0.0052f, 0.0148f)).ToArray()));
        foreach (int side in Sides)
        {
            b.Draw(f => f.Ring(Worn, Up(0.172f, 0f, side * (wide + 0.0085f)), Vector3.right, 0.0145f, 0.0021f, 18, 6));
            b.Draw(f => f.Sweep(Leather, 6, 0.4f, Vector3.forward, false, (Up(0.156f, 0f, side * (wide + 0.0068f)), 0.0018f, 0.0125f), (Up(0.126f, 0f, side * (wide + 0.0072f)), 0.0018f, 0.0125f), (Up(0.112f, 0f, side * (wide + 0.007f)), 0.0016f, 0.009f)));
            b.Draw(f => { foreach (float y in new[] { 0.146f, 0.126f }) f.Rivet(Brass, Up(y, 0f, side * (wide + 0.0088f)), Vector3.right * side, 0.0032f); });
        }

        // What is in it: four bombs before, three handles behind them, one lying askew.
        void Bomb(Vector3 at, float lean, float aside, float turn)
        {
            b.Put(at, Quaternion.Euler(lean, turn, aside), f =>
            {
                f.Lathe(Iron, Vector3.down * 0.045f, Vector3.up, 14, (0f, 0.016f), (0.006f, 0.0225f), (0.0165f, 0.0278f), (0.0178f, 0.0262f), (0.0202f, 0.0262f), (0.0215f, 0.0294f), (0.0345f, 0.0302f), (0.036f, 0.0284f), (0.0384f, 0.0284f), (0.0398f, 0.0302f), (0.0525f, 0.0288f), (0.054f, 0.0268f), (0.0564f, 0.0266f), (0.0578f, 0.0272f), (0.069f, 0.0215f), (0.0762f, 0.0145f));
                // Its grooves the other way.
                f.OnlyNear(() => { for (int i = 0; i < 8; i++) { Quaternion round = Quaternion.Euler(0f, i * 45f + 12f, 0f); f.Turned(Dark, round * new Vector3(0f, -0.004f, 0.0288f), new Vector3(0.0022f, 0.052f, 0.0028f), round, 0f); } });
                f.Lathe(Brass, Vector3.up * 0.03f, Vector3.up, 12, (0f, 0.0142f), (0.0045f, 0.0142f), (0.0055f, 0.0108f), (0.0125f, 0.0104f), (0.0135f, 0.0084f), (0.0142f, 0f));
                f.Sweep(Worn, 6, 0.5f, Vector3.back, false, (new Vector3(0f, 0.0455f, -0.007f), 0.0052f, 0.0014f), (new Vector3(0f, 0.0475f, 0.012f), 0.0052f, 0.0014f), (new Vector3(0f, 0.037f, 0.0272f), 0.005f, 0.0013f), (new Vector3(0f, 0.008f, 0.0335f), 0.0048f, 0.0012f), (new Vector3(0f, -0.022f, 0.0325f), 0.0046f, 0.0012f));
                f.Ring(Worn, new Vector3(0.0165f, 0.0425f, -0.004f), new Vector3(0.35f, 0.2f, 1f).normalized, 0.0098f, 0.0012f, 16, 5);
            });
        }

        void Stick(Vector3 at, float lean, float aside)
        {
            b.Put(at, Quaternion.Euler(lean, 0f, aside), f =>
            {
                f.Lathe(Walnut, Vector3.down * 0.06f, Vector3.up, 14, (0f, 0.0115f), (0.05f, 0.0112f), (0.105f, 0.0116f), (0.125f, 0.0132f), (0.131f, 0.0136f), (0.1325f, 0.0128f));
                f.Lathe(Worn, Vector3.up * 0.071f, Vector3.up, 14, (0f, 0.0138f), (0.0008f, 0.0144f), (0.0105f, 0.0144f), (0.0122f, 0.0128f), (0.0126f, 0f));
                // The cord's bead, out already for whoever takes it.
                f.OnlyNear(() => f.Sweep(Cord, 5, 1f, Vector3.forward, false, (new Vector3(0.004f, 0.083f, 0f), 0.0011f, 0.0011f), (new Vector3(0.012f, 0.088f, 0.004f), 0.0011f, 0.0011f), (new Vector3(0.0185f, 0.078f, 0.009f), 0.0011f, 0.0011f), (new Vector3(0.0195f, 0.064f, 0.0105f), 0.0011f, 0.0011f)));
                f.Ball(Cream, new Vector3(0.0196f, 0.0605f, 0.0108f), 0.0042f, 10, 6);
            });
        }

        Bomb(Up(high - 0.004f, 0.0185f, -0.094f), 8f, 7f, 20f);
        Bomb(Up(high - 0.009f, 0.0195f, -0.031f), 12f, -4f, -35f);
        Bomb(Up(high - 0.002f, 0.0185f, 0.033f), 6f, 5f, 48f);
        Bomb(Up(high - 0.008f, 0.0185f, 0.096f), 10f, -9f, -12f);
        Stick(Up(high + 0.004f, -0.024f, -0.078f), -7f, 9f);
        Stick(Up(high + 0.011f, -0.026f, -0.012f), -4f, -3f);
        Stick(Up(high + 0.001f, -0.024f, 0.064f), -8f, -12f);
    }

    // More than life size, to be seen from the ground. Its nose +z, its burning end at 0.
    private static void FlareCandleParts(Bench b)
    {
        const float r = 0.043f;
        b.Draw(f =>
        {
            // The mouth: scorched, beaded with slag.
            f.Lathe(Dark, Vector3.back * 0.004f, Vector3.forward, 18, (0f, r * 0.72f), (0.001f, r * 0.96f), (0.004f, r * 1.05f), (0.03f, r * 1.03f), (0.046f, r * 1.005f));
            f.Lathe(Dark, Vector3.forward * 0.006f, Vector3.back, 14, (0f, r * 0.8f), (0.0105f, r * 0.5f), (0.012f, 0f));
        });
        b.Draw(f =>
        {
            f.Lathe(KitTin, Vector3.forward * 0.04f, Vector3.forward, 18, (0f, r * 1.002f), (0.05f, r), (0.0505f, r * 1.05f), (0.0565f, r * 1.05f), (0.057f, r), (0.15f, r), (0.1505f, r * 1.05f), (0.1565f, r * 1.05f), (0.157f, r));
            f.Lathe(Brass, Vector3.forward * 0.196f, Vector3.forward, 18, (0f, r * 1.0f), (0.0008f, r * 1.07f), (0.022f, r * 1.07f), (0.026f, r * 0.98f), (0.036f, r * 0.72f), (0.039f, r * 0.4f), (0.0395f, 0f));
            f.Turned(KitTin, new Vector3(0f, r, 0.12f), new Vector3(0.008f, 0.003f, 0.15f), Quaternion.identity, 0.0008f); // its seam
        });
        // Paper round it, half burnt away, and slag run down over the tin.
        b.Draw(f => f.Lathe(KitPaper, Vector3.forward * 0.106f, Vector3.forward, 18, (0f, r * 0.99f), (0.0008f, r * 1.03f), (0.04f, r * 1.03f), (0.0405f, r * 0.99f)));
        b.Draw(f =>
        {
            for (int i = 0; i < 9; i++)
            {
                Quaternion round = Quaternion.Euler(0f, 0f, i * 40f + b.Rnd(-9f, 9f));
                float runs = b.Rnd(0.02f, 0.06f);
                f.Sweep(Dark, 6, 0.8f, round * Vector3.up, false, (round * new Vector3(0f, r * 1.0f, 0f), 0.0062f, 0.0042f), (round * new Vector3(0f, r * 1.02f, runs * 0.6f), 0.0044f, 0.0034f), (round * new Vector3(0f, r * 1.0f, runs), 0.0058f, 0.0036f), (round * new Vector3(0f, r * 0.97f, runs + 0.006f), 0.0016f, 0.0012f));
            }
        });
        // Three small fins at its nose, to turn it.
        b.Draw(f => { for (int i = 0; i < 3; i++) { Quaternion round = Quaternion.Euler(0f, 0f, i * 120f + 60f); f.Turned(Worn, round * new Vector3(0f, r + 0.012f, 0.178f), new Vector3(0.0022f, 0.028f, 0.034f), round * Quaternion.Euler(0f, 9f, 0f), 0.0006f); } });
    }

    public static void SatchelFromCommandLine()
    {
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        grenades.flareCandle = Equipment("FlareCandle", true);
        EditorUtility.SetDirty(grenades);
        EquipmentAnew(new[] { "GrenadeSatchel", "FlareCandle" }, new[] { (WeaponVisuals.Satchel, 5) }, new StringBuilder("[Satchel]\n"));
    }

    // Close by and as one sees them: flying, lying, a strike's under its parachute; above his own
    // side's, below the enemy's.
    public static void FlaresFromCommandLine()
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        Physics.SyncTransforms();
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        ShellBarrage barrage = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/ShellBarrage.prefab").GetComponent<ShellBarrage>();
        Vector3 ground = Ground(new Vector3(40f, 0f, 84f));

        foreach (bool enemy in new[] { false, true })
        {
            void Add(Vector3 at, Vector3 velocity, bool strike, Vector3 from, Vector3 to, float time)
            {
                FlareFire fire = FlareFire.Light(new GameObject("Flare").transform, enemy, strike);
                fire.transform.parent.position = at;
                StrikeFlare chute = strike ? Object.Instantiate(barrage.strikeFlare, at, Quaternion.identity) : null;
                if (chute != null) chute.Colour(enemy);
                fire.transform.parent.gameObject.SetActive(false);
                if (chute != null) chute.gameObject.SetActive(false);
                shots.Add((() =>
                {
                    foreach (FlareFire other in Object.FindObjectsByType<FlareFire>(FindObjectsInactive.Include)) other.transform.parent.gameObject.SetActive(other == fire);
                    foreach (StrikeFlare other in Object.FindObjectsByType<StrikeFlare>(FindObjectsInactive.Include)) other.gameObject.SetActive(other == chute);
                    fire.Burn(time, velocity, 1f, at + from);
                    foreach (ParticleSystem part in fire.GetComponentsInChildren<ParticleSystem>()) part.Simulate(1.5f, false, true);
                    if (chute != null) foreach (ParticleSystem part in chute.GetComponentsInChildren<ParticleSystem>()) part.Simulate(6f, false, true);
                }, () => (at + from, at + to)));
            }

            Add(ground + Vector3.up * 6f, new Vector3(0f, 3f, 14f), false, new Vector3(1.7f, -0.2f, 0.3f), Vector3.zero, 1.3f);
            Add(ground + Vector3.up * 0.1f, Vector3.zero, false, new Vector3(1.1f, 0.75f, 1.2f), new Vector3(0f, 0.15f, 0f), 2.1f);
            Add(ground + Vector3.up * 0.1f, Vector3.zero, false, new Vector3(6f, 1.5f, 5f), new Vector3(0f, 0.6f, 0f), 2.6f);
            Add(ground + Vector3.up * 26f, new Vector3(0f, -0.9f, 0.4f), false, new Vector3(29f, -24.3f, 18f), Vector3.down * 3f, 3.4f);
            Add(ground + Vector3.up * 26f, Vector3.down * 0.9f, true, new Vector3(9f, -4f, 6f), Vector3.up * 1.3f, 4.7f);
        }

        Sheet("Builds/soldier-shots", "flares-lit", 5, shots.ToArray(), 620, 460);
        Sheet("Builds/soldier-shots", "flares-lit", 5, shots.ToArray(), 620, 460);
        Finished();
    }
}
