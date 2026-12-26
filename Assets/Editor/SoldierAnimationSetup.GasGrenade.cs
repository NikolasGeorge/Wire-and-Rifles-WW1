using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Medic's gas grenade, after the sign of Battlefield 1's that the user sent: a can like a bottle, narrow at
// its foot and its neck, with a hoop round its shoulders and a long lever over its top and down one side. In the
// paint of the rest of the equipment (KitPaint.cs). Batch GasGrenadeFromCommandLine makes it anew, fits it to his
// hand and renders gas-grenade.png, equipment-held-one.png, equipment-fp-one.png; its tile: PicturesFromCommandLine.
public static partial class SoldierAnimationSetup
{
    private const string GasItem = "Grenade.Gas";

    private static void GasGrenadeParts(Bench b)
    {
        const int round = 28;

        // The can, drawn out of one piece, its foot let in and rolled over.
        b.Draw(f => f.Lathe(KitField, Vector3.zero, Vector3.up, round, (0.003f, 0f), (0.003f, 0.0195f), (0.0004f, 0.0208f), (0f, 0.022f), (0.0008f, 0.0236f), (0.0032f, 0.0242f), (0.0042f, 0.0234f), (0.012f, 0.0252f), (0.024f, 0.0278f), (0.036f, 0.0299f),
            (0.048f, 0.0312f), (0.06f, 0.0316f), (0.07f, 0.0309f), (0.078f, 0.0286f), (0.0845f, 0.0248f), (0.0895f, 0.0204f), (0.0935f, 0.0168f), (0.0965f, 0.0152f)));

        // The hoop round its shoulders, and where its ends meet.
        b.Draw(f =>
        {
            f.Lathe(Worn, Vector3.up * 0.0615f, Vector3.up, round, (0f, 0.0312f), (0.0004f, 0.0328f), (0.0012f, 0.0333f), (0.0052f, 0.0331f), (0.006f, 0.0325f), (0.0064f, 0.0308f));
            f.Turned(Worn, Quaternion.Euler(0f, 205f, 0f) * new Vector3(0f, 0.0647f, 0.0333f), new Vector3(0.0085f, 0.0062f, 0.0018f), Quaternion.Euler(0f, 205f, 0f), 0.0005f);
            foreach (float off in new[] { -3f, 3f }) f.Rivet(Steel, Quaternion.Euler(0f, 205f + off, 0f) * new Vector3(0f, 0.0647f, 0.0342f), Quaternion.Euler(0f, 205f, 0f) * Vector3.forward, 0.0011f);
        });

        // What is in it: a red band, and the word.
        b.Draw(f => f.Lathe(Red, Vector3.up * 0.0165f, Vector3.up, round, (0f, 0.0262f), (0.0002f, 0.02665f), (0.0063f, 0.02795f), (0.0065f, 0.0275f)));
        b.Draw(f => f.OnlyNear(() =>
        {
            foreach (float turn in new[] { 0f, 180f })
            {
                // (as wide round as the can is at the word's middle, and leaning out as it does)
                var word = new Facets { kit = true };
                Lettered(word, KitStencil, "GAS", 0f, 0.0165f, 0.0307f);
                f.Join(word.In(Matrix4x4.TRS(Vector3.up * 0.0425f, Quaternion.Euler(0f, turn, 0f), Vector3.one)));
            }

            // Its seam, on the far side of the lever.
            for (int i = 0; i < 4; i++) f.Turned(KitField, Quaternion.Euler(0f, 262f, 0f) * new Vector3(0f, 0.013f + i * 0.0115f, new[] { 0.0254f, 0.0279f, 0.0299f, 0.0311f }[i]), new Vector3(0.0026f, 0.0119f, 0.0009f), Quaternion.Euler(new[] { 11.5f, 10.5f, 7f, 3f }[i], 262f, 0f), 0.0003f);
        }));

        // Holes round its neck that the gas comes out of, taped over until then.
        b.Draw(f =>
        {
            for (int i = 0; i < 6; i++)
            {
                Quaternion turn = Quaternion.Euler(0f, 30f + i * 60f, 0f);
                Vector3 outward = turn * new Vector3(0f, 0.68f, 0.73f);
                f.Lathe(Dark, turn * new Vector3(0f, 0.0868f, 0.0229f), outward, 10, (0f, 0.0025f), (0.0005f, 0.0024f));
                f.Ring(Worn, turn * new Vector3(0f, 0.0868f, 0.0229f) + outward * 0.0004f, outward, 0.0027f, 0.0005f, 12, 4);
            }
        });

        // Collar, fuze and the cap on it.
        b.Draw(f =>
        {
            f.Lathe(Worn, Vector3.up * 0.0955f, Vector3.up, 20, (0f, 0.0152f), (0.0006f, 0.0163f), (0.0052f, 0.0163f), (0.006f, 0.0154f), (0.0072f, 0.0118f));
            for (int i = 0; i < 10; i++) f.Turned(Worn, Quaternion.Euler(0f, i * 36f, 0f) * new Vector3(0f, 0.0984f, 0.0163f), new Vector3(0.0024f, 0.004f, 0.0011f), Quaternion.Euler(0f, i * 36f, 0f), 0.0003f);
            f.Lathe(Brass, Vector3.up * 0.1025f, Vector3.up, 18, (0f, 0.0112f), (0.0052f, 0.0112f), (0.006f, 0.0102f), (0.0075f, 0.0102f), (0.0082f, 0.0108f), (0.0165f, 0.0104f), (0.0178f, 0.0092f), (0.0185f, 0.0058f), (0.0185f, 0f));
            // The two ears its lever turns in.
            foreach (int side in Sides) f.Turned(Iron, new Vector3(-0.0062f, 0.1185f, side * 0.0079f), new Vector3(0.0092f, 0.0135f, 0.0019f), Quaternion.identity, 0.0005f);
            f.Lathe(Steel, new Vector3(-0.0068f, 0.1222f, -0.0098f), Vector3.forward, 10, (0f, 0.0019f), (0.0196f, 0.0019f));
        });

        // The lever: up over the top, out in a bow and down the side of the can to its foot.
        b.Draw(f =>
        {
            f.Sweep(Worn, 10, 0.5f, Vector3.forward, false, (new Vector3(-0.0095f, 0.1205f, 0f), 0.0011f, 0.0056f), (new Vector3(-0.0066f, 0.125f, 0f), 0.0012f, 0.0058f), (new Vector3(0.002f, 0.1276f, 0f), 0.0012f, 0.0062f), (new Vector3(0.0135f, 0.1262f, 0f), 0.0012f, 0.0068f),
                (new Vector3(0.0238f, 0.1198f, 0f), 0.0012f, 0.0072f), (new Vector3(0.0312f, 0.1085f, 0f), 0.0012f, 0.0074f), (new Vector3(0.0356f, 0.0935f, 0f), 0.0012f, 0.0074f), (new Vector3(0.0378f, 0.0765f, 0f), 0.0012f, 0.0072f),
                (new Vector3(0.0378f, 0.058f, 0f), 0.0012f, 0.0068f), (new Vector3(0.0362f, 0.038f, 0f), 0.0012f, 0.0062f), (new Vector3(0.0336f, 0.0195f, 0f), 0.0011f, 0.0056f), (new Vector3(0.0334f, 0.0105f, 0f), 0.0011f, 0.0052f), (new Vector3(0.0362f, 0.004f, 0f), 0.001f, 0.0046f));
            // A rib pressed into it.
            f.Sweep(Worn, 6, 1f, Vector3.forward, false, (new Vector3(0.0324f, 0.1087f, 0f), 0.0009f, 0.0009f), (new Vector3(0.0368f, 0.0936f, 0f), 0.0012f, 0.0013f), (new Vector3(0.039f, 0.0765f, 0f), 0.0012f, 0.0013f), (new Vector3(0.039f, 0.058f, 0f), 0.0012f, 0.0013f), (new Vector3(0.0373f, 0.0385f, 0f), 0.0009f, 0.0009f));
        });

        // The pin through both ears, split and spread at its end, and its ring.
        b.Draw(f =>
        {
            f.Lathe(Worn, new Vector3(-0.0035f, 0.1148f, -0.0128f), Vector3.forward, 8, (0f, 0.0012f), (0.0262f, 0.0012f));
            f.Sweep(Worn, 6, 1f, Vector3.up, false, (new Vector3(-0.0035f, 0.1148f, -0.0125f), 0.0008f, 0.0008f), (new Vector3(-0.0012f, 0.1153f, -0.0148f), 0.0008f, 0.0008f), (new Vector3(0.0018f, 0.116f, -0.0152f), 0.0007f, 0.0007f));
            f.Ring(Worn, new Vector3(-0.0062f, 0.1022f, 0.0178f), new Vector3(0.3f, 0.35f, 1f), 0.0133f, 0.0012f, 26, 6);
        });
    }

    public static void GasGrenadeFromCommandLine()
    {
        Facets.PaintKit();
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        grenades.gasGrenade = Equipment("GasGrenade", true);
        EditorUtility.SetDirty(grenades);
        AssetDatabase.SaveAssets();
        bool more = several;
        several = true; // not out yet
        EquipmentAnew(new[] { "GasGrenade" }, new[] { (GasItem, 2) }, new StringBuilder("[Gas grenade]\n"));
        several = more;
        GasGrenadePictures(grenades);
        Finished();
    }

    // Both sides of it beside the smoke grenade, then close by, from the lever's side and from above.
    private static void GasGrenadePictures(GrenadeVisuals grenades)
    {
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 28f, 0f);

        void Stand(GameObject model, Vector3 at, float turn)
        {
            var shown = (GameObject)PrefabUtility.InstantiatePrefab(model);
            shown.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, turn, 0f));
            if (shown.TryGetComponent(out LODGroup far)) far.ForceLOD(0);
        }

        Stand(Equipment("GasGrenade"), Vector3.zero, 158f);
        Stand(Equipment("GasGrenade"), new Vector3(-0.11f, 0f, 0f), 30f);
        Stand(grenades.smokeGrenade, new Vector3(0.11f, 0.056f, 0f), 150f);
        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[]
        {
            (() => { }, () => (new Vector3(0f, 0.12f, -0.34f), new Vector3(0f, 0.06f, 0f))),
            (() => { }, () => (new Vector3(-0.02f, 0.12f, -0.19f), new Vector3(0f, 0.066f, 0f))),
            (() => { }, () => (new Vector3(-0.17f, 0.21f, -0.13f), new Vector3(-0.11f, 0.075f, 0f)))
        };
        Sheet("Builds/soldier-shots", "gas-grenade", 3, shots, 760, 620);
        Sheet("Builds/soldier-shots", "gas-grenade", 3, shots, 760, 620);
    }
}
