using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// What the men of either side wear on their faces (the user's wish: English kinds for the
// British, German kinds for the Germans). Shapes run round the head: how far to the side in
// metres along the skin, how high from the eyes (the nose ends at -0.051, the chin at -0.112).
// SetUpFaces makes a face of each kind in each colour of hair. Batch: WhiskersFromCommandLine
// renders whiskers.png, the British above, numbered as here.
public static partial class SoldierAnimationSetup
{
    // The first of every side is clean-shaven: only elites whose mouth is covered have that one. Everybody
    // else has a moustache, a beard or both (the user's wish; SoldierLookRules.FaceAt).
    private static readonly string[] BritishWhiskers = { "Clean", "Side-whiskers", "Clipped", "Walrus", "Kitchener", "Handlebar", "Thin", "Navy beard" };
    private static readonly string[] GermanWhiskers = { "Clean", "Bismarck", "Kaiser Wilhelm", "Hindenburg", "Full beard", "Pointed beard", "Whiskers", "Chin beard" };
    private const int ClippedKind = 2, KitchenerKind = 4, HandlebarKind = 5, KaiserKind = 2;

    private static string[] WhiskersOf(bool allied) => allied ? BritishWhiskers : GermanWhiskers;

    private delegate void HairTriangle(Vector3 a, Vector3 b, Vector3 c, Vector3 towards);

    // skin: the point of his head that way round (degrees, 0 = ahead), that high from the eyes, that far off it.
    private static void GrowWhiskers(bool allied, int kind, System.Func<float, float, float, Vector3> skin, HairTriangle tri)
    {
        string name = WhiskersOf(allied)[kind];
        const float DegreesPerMetre = 57.3f / 0.085f;
        Vector3 Way1(float turn) => new Vector3(Mathf.Sin(turn * Mathf.Deg2Rad), 0f, Mathf.Cos(turn * Mathf.Deg2Rad));

        // A moustache: from under his nose out to its end, both sides alike. wide = half of it.
        void Tache(float thick, params (float x, float y, float wide)[] path)
        {
            foreach (int side in Sides)
            {
                Vector3[] Row(int i)
                {
                    (float x, float y, float wide) p = path[i], a = path[Mathf.Max(i - 1, 0)], b = path[Mathf.Min(i + 1, path.Length - 1)];
                    Vector2 along = new Vector2(b.x - a.x, b.y - a.y).normalized, over = p.x == 0f ? Vector2.up : new Vector2(-along.y, along.x);
                    float full = thick * Mathf.Clamp01(0.3f + p.wide / 0.006f);
                    Vector3 At(float off, float out1) => skin(side * (p.x + over.x * off * p.wide) * DegreesPerMetre, p.y + over.y * off * p.wide, out1);
                    return new[] { At(1f, 0.0004f), At(0.45f, full * 0.85f), At(-0.25f, full), At(-1f, full * 0.5f), At(-0.85f, -0.001f) };
                }

                for (int i = 0; i + 1 < path.Length; i++)
                {
                    Vector3[] a = Row(i), b = Row(i + 1);
                    Vector3 ahead = Way1(side * path[i].x * DegreesPerMetre), down = (a[3] - a[1]).normalized;

                    for (int row = 0; row < 4; row++)
                    {
                        Vector3 towards = row == 0 ? ahead - down * 0.6f : row == 3 ? down : ahead + down * 0.2f;
                        tri(a[row], b[row], b[row + 1], towards);
                        tri(a[row], b[row + 1], a[row + 1], towards);
                    }
                }
            }
        }

        // Hair on cheeks and chin, from one way round to another. narrow: drawn together towards the foot.
        void Beard(float from, float to, int across, int down, System.Func<float, float> top, System.Func<float, float> foot, System.Func<float, float, float> thick, float narrow = 0f)
        {
            var p = new Vector3[across + 1, down + 2];

            for (int i = 0; i <= across; i++)
            {
                float turn = Mathf.Lerp(from, to, i / (float)across);

                for (int j = 0; j <= down; j++)
                {
                    // Uneven, as hair is; the same both sides.
                    float v = j / (float)down, uneven = 0.78f + 0.44f * Mathf.Repeat(Mathf.Sin((Mathf.Abs(turn) + 3f) * 7.13f + j * 3.7f) * 43.7f, 1f);
                    p[i, j] = skin(turn * (1f - narrow * v), Mathf.Lerp(top(turn), foot(turn), v), j == 0 ? 0.0004f : thick(turn, v) * uneven);
                }

                p[i, down + 1] = skin(turn * (1f - narrow), foot(turn) + 0.004f, -0.004f);
            }

            for (int i = 0; i < across; i++)
            {
                Vector3 out1 = Way1(Mathf.Lerp(from, to, (i + 0.5f) / across));

                for (int j = 0; j <= down; j++)
                {
                    Vector3 towards = j == down ? Vector3.down : out1;
                    tri(p[i, j], p[i + 1, j], p[i + 1, j + 1], towards);
                    tri(p[i, j], p[i + 1, j + 1], p[i, j + 1], towards);
                }
            }

            // Shut at either end.
            foreach (int end in new[] { 0, across })
                for (int j = 1; j < down; j++)
                    tri(p[end, j], p[end, j + 1], p[end, 0], Way1((end == 0 ? from : to) + (end == 0 ? -90f : 90f)));
        }

        float Between(float turn, params (float at, float y)[] line)
        {
            turn = Mathf.Abs(turn);
            for (int i = 1; i < line.Length; i++) if (turn <= line[i].at) return Mathf.Lerp(line[i - 1].y, line[i].y, Mathf.InverseLerp(line[i - 1].at, line[i].at, turn));
            return line[line.Length - 1].y;
        }

        float Full(float v) => Mathf.Sin(Mathf.Clamp01(0.12f + v * 0.72f) * Mathf.PI);

        switch (name)
        {
            // ---- British ----
            case "Side-whiskers":
                foreach (int side in Sides) Beard(side * 55f, side * 80f, 4, 6, t => 0.058f, t => Between(t, (55f, -0.052f), (66f, -0.056f), (80f, -0.034f)), (t, v) => Mathf.Lerp(0.003f, 0.0075f, v) * Between(t, (55f, 0.5f), (66f, 1f), (80f, 0.6f)));
                Tache(0.0082f, (0f, -0.0596f, 0.005f), (0.0115f, -0.0606f, 0.0068f), (0.0235f, -0.0634f, 0.0064f), (0.033f, -0.0672f, 0.0036f), (0.037f, -0.0695f, 0.0008f));
                break;

            // As the sailors have it, and the King: full, trimmed short, the moustache grown into it.
            case "Navy beard":
                Beard(-78f, 78f, 18, 5, t => Between(t, (0f, -0.0775f), (16f, -0.076f), (30f, -0.069f), (48f, -0.05f), (62f, -0.014f), (70f, 0.028f)), t => Between(t, (0f, -0.1275f), (22f, -0.123f), (48f, -0.101f), (78f, -0.056f)),
                    (t, v) => Mathf.Lerp(0.0105f, 0.0045f, Mathf.InverseLerp(20f, 72f, Mathf.Abs(t))) * Full(v));
                Tache(0.0092f, (0f, -0.0598f, 0.0054f), (0.0125f, -0.0618f, 0.0074f), (0.026f, -0.0672f, 0.0068f), (0.0375f, -0.0745f, 0.0044f), (0.043f, -0.0795f, 0.001f));
                break;

            // As the King's Regulations had it.
            case "Clipped":
                Tache(0.0075f, (0f, -0.0594f, 0.0048f), (0.011f, -0.06f, 0.0062f), (0.022f, -0.0616f, 0.0054f), (0.0285f, -0.0636f, 0.002f));
                break;

            case "Walrus":
                Tache(0.0115f, (0f, -0.0612f, 0.0082f), (0.011f, -0.0628f, 0.0102f), (0.0225f, -0.0685f, 0.0102f), (0.0325f, -0.078f, 0.0072f), (0.037f, -0.088f, 0.0018f));
                break;

            case "Kitchener":
                Tache(0.0095f, (0f, -0.0598f, 0.0056f), (0.013f, -0.0618f, 0.0076f), (0.027f, -0.0655f, 0.0066f), (0.04f, -0.064f, 0.0044f), (0.049f, -0.0565f, 0.0026f), (0.053f, -0.05f, 0.0006f));
                break;

            // Waxed, its ends curled.
            case "Handlebar":
                Tache(0.0078f, (0f, -0.0598f, 0.004f), (0.012f, -0.0618f, 0.0056f), (0.025f, -0.0665f, 0.0046f), (0.0365f, -0.067f, 0.0034f), (0.045f, -0.061f, 0.0028f), (0.0468f, -0.053f, 0.0023f), (0.0422f, -0.0482f, 0.0018f), (0.0375f, -0.051f, 0.0006f));
                break;

            case "Thin":
                Tache(0.004f, (0.0022f, -0.0605f, 0.0022f), (0.011f, -0.0612f, 0.0034f), (0.022f, -0.0632f, 0.0028f), (0.0315f, -0.0638f, 0.0008f));
                break;

            // ---- German ----
            // The old Chancellor's: heavy, over the lip, down past the corners of his mouth.
            case "Bismarck":
                Tache(0.0132f, (0f, -0.0618f, 0.0088f), (0.013f, -0.0642f, 0.0112f), (0.027f, -0.0706f, 0.0116f), (0.0395f, -0.0815f, 0.0098f), (0.046f, -0.0935f, 0.0062f), (0.0475f, -0.102f, 0.0012f));
                break;

            // "Es ist erreicht": its ends stand up.
            case "Kaiser Wilhelm":
                Tache(0.0095f, (0f, -0.0598f, 0.005f), (0.013f, -0.0622f, 0.0072f), (0.0255f, -0.0652f, 0.0062f), (0.035f, -0.0612f, 0.0056f), (0.041f, -0.0515f, 0.0046f), (0.0448f, -0.039f, 0.0033f), (0.0468f, -0.0265f, 0.0006f));
                break;

            // Square and heavy, out over the cheeks.
            case "Hindenburg":
                Tache(0.0125f, (0f, -0.0606f, 0.0068f), (0.014f, -0.0634f, 0.0102f), (0.029f, -0.0692f, 0.0112f), (0.045f, -0.0722f, 0.0104f), (0.058f, -0.0675f, 0.0064f), (0.066f, -0.0595f, 0.0012f));
                break;

            case "Full beard":
                Beard(-78f, 78f, 18, 5, t => Between(t, (0f, -0.076f), (16f, -0.074f), (30f, -0.066f), (48f, -0.046f), (62f, -0.012f), (70f, 0.028f)), t => Between(t, (0f, -0.136f), (22f, -0.13f), (48f, -0.106f), (78f, -0.062f)),
                    (t, v) => Mathf.Lerp(0.015f, 0.006f, Mathf.InverseLerp(20f, 72f, Mathf.Abs(t))) * Full(v));
                Tache(0.0115f, (0f, -0.0606f, 0.0062f), (0.013f, -0.0632f, 0.0086f), (0.027f, -0.0698f, 0.0082f), (0.039f, -0.0755f, 0.0044f), (0.046f, -0.078f, 0.0008f));
                break;

            case "Pointed beard":
                Beard(-24f, 24f, 8, 5, t => Between(t, (0f, -0.0805f), (24f, -0.092f)), t => Between(t, (0f, -0.143f), (12f, -0.135f), (24f, -0.117f)), (t, v) => 0.0135f * Full(v) * Between(t, (0f, 1f), (24f, 0.5f)), 0.38f);
                Tache(0.0085f, (0f, -0.0598f, 0.0046f), (0.013f, -0.0622f, 0.0066f), (0.026f, -0.0662f, 0.0052f), (0.0365f, -0.0645f, 0.0036f), (0.0435f, -0.0565f, 0.0026f), (0.0465f, -0.049f, 0.0006f));
                break;

            // The old Emperor's: down his cheeks and into the moustache, the chin bare.
            case "Whiskers":
                foreach (int side in Sides)
                    Beard(side * 26f, side * 78f, 7, 4, t => Between(t, (26f, -0.062f), (42f, -0.05f), (60f, -0.012f), (68f, 0.028f)), t => Between(t, (26f, -0.08f), (40f, -0.098f), (56f, -0.104f), (78f, -0.058f)),
                        (t, v) => Between(t, (26f, 0.009f), (50f, 0.0165f), (78f, 0.006f)) * Full(v));
                Tache(0.0115f, (0f, -0.0604f, 0.0062f), (0.013f, -0.0628f, 0.0086f), (0.027f, -0.0682f, 0.0092f), (0.041f, -0.0722f, 0.0088f));
                break;

            // Round under his chin, lip and cheeks bare.
            case "Chin beard":
                Beard(-78f, 78f, 18, 4, t => Between(t, (0f, -0.097f), (24f, -0.094f), (46f, -0.074f), (62f, -0.03f), (70f, 0.028f)), t => Between(t, (0f, -0.136f), (22f, -0.13f), (48f, -0.106f), (78f, -0.056f)),
                    (t, v) => Mathf.Lerp(0.0135f, 0.0055f, Mathf.InverseLerp(20f, 72f, Mathf.Abs(t))) * Full(v));
                break;
        }
    }

    public static void WhiskersFromCommandLine()
    {
        var log = new StringBuilder("[Faces]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        SetUpFaces(log);
        WhiskerPreviews(log);
        Debug.Log(log.ToString());
    }

    private static void WhiskerPreviews(StringBuilder log)
    {
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        Light sun = Object.FindFirstObjectByType<Light>();
        if (sun != null) sun.transform.rotation = Quaternion.Euler(30f, 200f, 0f);
        var shots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();

        foreach (bool allied in new[] { true, false })
        {
            for (int n = 0; n < 7; n++)
            {
                int kind = n + 1;
                Soldier man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, setup.soldierAvatar, log);
                foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
                man.root.transform.position = new Vector3(n * 3f, 0f, allied ? 0f : 40f);
                SoldierLooks looks = SoldierLookRules.Get(PlayerClass.Assault, 7, false);
                looks.Mud = 0.2f;
                looks.Face = (kind - 1) * Hair.Length + n % Hair.Length;
                Transform helmet = man.root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name.Contains("Helmet") && t.GetComponentInChildren<Renderer>(true) != null);
                SoldierKit.Dress(man.root, man.animator, helmet, allied ? Team.AlliedPowers : Team.CentralPowers, looks, man.driver);
                SoldierEyes round = man.root.GetComponentInChildren<SoldierEyes>(true);
                if (round != null) round.Show(EyeRules.Of(EyeMood.Calm), Vector2.zero, false);
                shots.Add((() => man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle),
                    () => (man.Bone(HumanBodyBones.Head).position + new Vector3(0.21f, 0.06f, 0.44f), man.Bone(HumanBodyBones.Head).position + Vector3.up * 0.055f)));
            }
        }

        Sheet("Builds/soldier-shots", "whiskers", 7, shots.ToArray());
        Sheet("Builds/soldier-shots", "whiskers", 7, shots.ToArray());
    }
}
