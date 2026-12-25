using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Six ways for the elite Assault to carry his six grenades, to pick from by their shape (the
// user is trying out ideas). Pictures only: GrenadeShapesFromCommandLine renders
// grenade-shapes.png, in colour and all black, both sides. Changes nothing in the game.
public static partial class SoldierAnimationSetup
{
    private static readonly string[] GrenadeShapes = { "Round the waist", "Strapped to the thighs", "Two low-slung belts", "On his back", "Sash across", "One big load" };

    private static List<(Facets shape, HumanBodyBones bone)> GrenadeShape(int look, Figure b, Animator animator, bool allied, Color hide)
    {
        var all = new List<(Facets, HumanBodyBones)>();
        Color strap = allied ? CanvasDark : hide;
        var axis = new Vector3(0f, 0f, b.middleZ);
        float belt = b.beltY;

        // Where he is felt from outside, this way from a line up through him.
        (Vector3 at, Vector3 outward) On(Vector3 middle, float turn, float most) => (middle + Way(turn) * b.Reach(middle, Way(turn), 0.05f, most), Way(turn));

        void Hang(Facets f, (Vector3 at, Vector3 outward) on, float lean, float held, float spin = 40f) => HangGrenade(f, b, on, lean, held, spin, allied, strap);

        switch (look)
        {
            case 0:
                all.Add((allied ? GrenadeHarness(b) : GrenadeBelt(b, hide), allied ? HumanBodyBones.Chest : HumanBodyBones.Spine));
                break;
            case 1: // round each thigh, and so with it wherever it goes
                foreach (int side in Sides)
                {
                    var f = new Facets();
                    HumanBodyBones bone = side < 0 ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg;
                    Vector3 hip = animator.GetBoneTransform(bone).position, knee = animator.GetBoneTransform(side < 0 ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position;

                    (Vector3 at, Vector3 outward) Leg(float turn, float down)
                    {
                        Vector3 middle = Vector3.Lerp(hip, knee, down), way = Way(side * turn);
                        return (b.Feel(middle + way * 0.2f, -way, 0.2f, out Vector3 at, out _) ? middle + way * Mathf.Clamp(Vector3.Dot(at - middle, way), 0.06f, 0.125f) : middle + way * 0.08f, way);
                    }

                    foreach (float down in new[] { 0.42f, 0.68f }) f.Band(strap, 0.038f, 0.0045f, true, 0.004f, 1, Enumerable.Range(0, 16).Select(i => Leg(i * 22.5f, down)).ToArray());
                    foreach (float turn in new[] { 38f, 88f, 138f }) Hang(f, Leg(turn, allied ? 0.5f : 0.55f), side * (turn - 88f) * -0.08f, 0.16f, turn);
                    all.Add((f, bone));
                }
                break;
            case 2:
                all.Add((LowBelts(b, allied, strap), HumanBodyBones.Hips));
                break;
            case 3: // heads up over his shoulders; the British on a board
                {
                    var f = new Facets();
                    float high = b.shoulderY;
                    foreach (float y in new[] { 0.09f, 0.21f }) f.Band(strap, 0.036f, 0.004f, false, 0.006f, 1, Enumerable.Range(-5, 11).Select(i => (b.Back(i * 0.031f, high - y).at, Vector3.back)).ToArray());

                    if (allied)
                    {
                        float back = Mathf.Min(b.Back(0f, high - 0.1f).at.z, b.Back(0.1f, high - 0.1f).at.z) - 0.035f;
                        f.Turned(Canvas, new Vector3(0f, high - 0.075f, back - 0.02f), new Vector3(0.27f, 0.27f, 0.085f), Quaternion.identity, 0.016f);
                        f.Turned(CanvasDark, new Vector3(0f, high - 0.01f, back - 0.027f), new Vector3(0.276f, 0.15f, 0.085f), Quaternion.identity, 0.014f);
                        foreach (int side in Sides)
                        {
                            f.Turned(Leather, new Vector3(side * 0.08f, high - 0.075f, back - 0.071f), new Vector3(0.018f, 0.1f, 0.005f), Quaternion.identity, 0.0015f);
                            foreach (float y in new[] { 0f, 0.125f }) Bomb(f, (new Vector3(side * 0.13f, high + 0.005f - y, back - 0.02f), Vector3.right * side), 30f + y * 300f);
                            Bomb(f, (new Vector3(side * 0.085f, high + 0.112f, back + 0.015f), Vector3.back), side * 40f);
                        }
                    }
                    else
                        foreach (float x in new[] { -0.17f, -0.105f, -0.045f, 0.045f, 0.105f, 0.17f })
                        {
                            float aside = Mathf.Abs(x);
                            Hang(f, (b.Back(x * 0.62f, high - 0.15f).at, Vector3.back), x * (aside > 0.15f ? 215f : 170f), aside > 0.15f ? 0f : aside > 0.1f ? 0.04f : 0.1f);
                        }
                    all.Add((f, HumanBodyBones.Chest));
                }
                break;
            case 4: // over one shoulder and low on the other hip
                {
                    var f = new Facets();
                    List<(Vector3 at, Vector3 outward)> round = Sash(b);
                    f.Band(strap, 0.055f, 0.005f, true, 0.007f, 3, round.ToArray());
                    foreach (float t in new[] { 3.4f, 4.5f, 5.6f, 7f, 8.4f, 9.6f })
                    {
                        int at = (int)t;
                        (Vector3 at, Vector3 outward) on = (Vector3.Lerp(round[at].at, round[at + 1].at, t - at), Vector3.Slerp(round[at].outward, round[at + 1].outward, t - at));
                        Hang(f, on, t < 7f ? -28f : t > 7f ? 28f : 0f, 0.165f, t * 50f);
                    }
                    all.Add((f, HumanBodyBones.Chest));
                }
                break;
            case 5: // a bucket heaped with bombs; six heads tied round a seventh
                {
                    var f = new Facets();
                    List<(Vector3 at, Vector3 outward)> round = Sash(b).Select(p => (new Vector3(-p.at.x, p.at.y, p.at.z), new Vector3(-p.outward.x, p.outward.y, p.outward.z))).ToList();
                    f.Band(strap, 0.04f, 0.0045f, true, 0.007f, 3, round.ToArray());
                    (Vector3 at, Vector3 outward) hip = On(axis + Vector3.up * (belt - 0.04f), -92f, 0.27f);

                    if (allied)
                    {
                        Vector3 foot = hip.at + hip.outward * 0.098f + Vector3.down * 0.16f;
                        f.Lathe(Canvas, foot, Vector3.up, 16, (0f, 0.07f), (0.006f, 0.076f), (0.19f, 0.094f), (0.196f, 0.094f), (0.196f, 0.084f), (0.15f, 0.08f));
                        foreach (float y in new[] { 0.03f, 0.19f }) f.Ring(CanvasDark, foot + Vector3.up * y, Vector3.up, 0.078f + y * 0.09f, 0.006f, 16, 5);
                        for (int i = 0; i < 6; i++) { Vector3 way = Way(i * 72f); Bomb(f, (foot + Vector3.up * (i == 5 ? 0.255f : 0.2f) + (i == 5 ? Vector3.zero : way * 0.012f) - (i == 5 ? way * 0.04f : Vector3.zero), way), i * 60f); }
                    }
                    else
                    {
                        Vector3 way = (Quaternion.AngleAxis(24f, hip.outward) * Vector3.up).normalized, middle = hip.at + hip.outward * 0.104f + Vector3.up * 0.03f, aside = Vector3.Cross(way, hip.outward).normalized;
                        Stick(f, middle - way * 0.27f, way, hip.outward);
                        for (int i = 0; i < 6; i++)
                        {
                            Vector3 off = (hip.outward * Mathf.Cos(i * Mathf.PI / 3f) + aside * Mathf.Sin(i * Mathf.PI / 3f)) * 0.0635f;
                            f.Lathe(StickHead, middle - way * 0.058f + off, way, 12, (0f, 0.0155f), (0.005f, 0.029f), (0.009f, StickRound), (0.085f, StickRound), (0.087f, 0.0325f), (0.095f, 0.0325f), (0.0985f, 0.029f), (0.1035f, 0.017f));
                        }
                        foreach (float along in new[] { -0.03f, 0.012f }) f.Ring(Steel, middle + way * along, way, 0.0965f, 0.0035f, 18, 4);
                    }
                    all.Add((f, HumanBodyBones.Spine));
                }
                break;
        }

        return all;
    }

    public static void GrenadeShapesFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Grenade shapes]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        int six = GrenadeShapes.Length;
        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[six * 4];
        var black = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
        sheetBack = new Color(0.72f, 0.76f, 0.79f);

        for (int s = 0; s < 2; s++)
        {
            bool allied = s == 0;
            string body = allied ? AlliedSoldier : CentralSoldier;
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            Object.DestroyImmediate(Soldier.Spawn(body, controller, avatar, log).root);
            GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(body));
            rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(k => k.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            var b = new Figure(rest, animator, kit.sides[s], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);
            b.PutOn(BreastPlate(b, Steel, Worn, 0.055f, true, false));
            var looks = Enumerable.Range(0, six).Select(n => GrenadeShape(n, b, animator, allied, new Color(0.165f, 0.152f, 0.143f)).Select(piece =>
            {
                GameObject shown = piece.shape.In(animator.GetBoneTransform(piece.bone).worldToLocalMatrix).Show("Shape");
                shown.transform.position = Vector3.down * 500f;
                return (shown, piece.bone);
            }).ToArray()).ToArray();
            b.Undress(0);
            Object.DestroyImmediate(rest);

            for (int view = 0; view < 2; view++)
            for (int n = 0; n < six; n++)
            {
                Soldier man = Soldier.Spawn(body, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Assault, 11, true), man.driver);
                SoldierKit.FitMask(man.root, helmet, team, man.root, () => false);
                SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.TrenchRaider, man.driver);
                foreach (Transform old in man.root.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("Grenade Harness") || t.name.EndsWith("Grenade Rack") || t.name.EndsWith("Low Belts")).ToArray()) Object.DestroyImmediate(old.gameObject);
                foreach ((GameObject shown, HumanBodyBones bone) in looks[n]) Object.Instantiate(shown, man.animator.GetBoneTransform(bone)).transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                WornMask face = man.root.GetComponent<WornMask>();
                face.mask.SetActive(false);
                face.Settle();
                man.driver.SetPrimary(visuals.GetWorld(PlayerClasses.Options(PlayerClass.Assault, team)[0], team));
                foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
                if (view == 1) foreach (Renderer part in man.root.GetComponentsInChildren<Renderer>()) part.sharedMaterials = part.sharedMaterials.Select(_ => black).ToArray();
                Vector3 at = new Vector3(n * 40f + view * 11f, 0f, s * 200f + view * 90f + n * 9f), from = new Vector3(-1f, 1.3f, 2.68f), aim = Vector3.up * 0.95f;
                shots[(s * 2 + view) * six + n] = (() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle, 1); man.root.transform.position = at; }, () => (at + from, at + aim));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "grenade-shapes", six, shots);
        Sheet("Builds/soldier-shots", "grenade-shapes", six, shots);
        Debug.Log(log.ToString());
        Finished();
    }
}
