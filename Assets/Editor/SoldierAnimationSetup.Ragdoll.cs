using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Shows and measures the ragdolls (SoldierRagdoll). Batch:
// SoldierAnimationSetup.RagdollsFromCommandLine renders Builds/soldier-shots/
// ragdolls.png (a row per way to die, left to right as he falls) and logs how
// far he goes, whether a knee or an elbow ever bends the wrong way, whether a
// joint comes apart, whether he sinks into the ground, and when he lies still.
public static partial class SoldierAnimationSetup
{
    private static readonly (string name, RagdollCause cause, float strength, bool head, Vector3 walking, bool crouched)[] Deaths =
    {
        ("slump", RagdollCause.Slump, 0f, false, Vector3.zero, false),
        ("bullet, running", RagdollCause.Bullet, 0f, false, Vector3.forward * 5f, false),
        ("headshot", RagdollCause.Headshot, 0f, true, Vector3.zero, false),
        ("headshot, crouched", RagdollCause.Headshot, 0f, true, Vector3.zero, true),
        ("headshot, wall behind him", RagdollCause.Headshot, 0f, true, Vector3.zero, false),
        ("buckshot", RagdollCause.Buckshot, 0f, false, Vector3.zero, false),
        ("grenade", RagdollCause.Blast, 0.35f, false, Vector3.zero, false),
        ("shell", RagdollCause.Blast, 1f, false, Vector3.zero, false),
        ("lying there, a grenade beside him", RagdollCause.Slump, 0f, false, Vector3.zero, false),
        ("lying there, shot in the body", RagdollCause.Slump, 0f, false, Vector3.zero, false)
    };

    public static void RagdollsFromCommandLine()
    {
        // Saved with the project settings: left on Script nothing would fall in
        // the game any more, so it is put back whatever happens.
        SimulationMode mode = Physics.simulationMode;

        try
        {
            RenderRagdolls();
        }
        finally
        {
            Physics.simulationMode = mode;
        }
    }

    private static void RenderRagdolls()
    {
        var log = new StringBuilder("[Ragdoll] ");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Physics.simulationMode = SimulationMode.Script;

        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(60f, 1f, 60f);
        floor.transform.position = Vector3.down * 0.5f;

        GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.localScale = new Vector3(4f, 2.2f, 0.4f);
        wall.transform.position = new Vector3(0f, 1.1f, -1.4f);

        const float step = 0.02f;
        float[] times = { 0f, 0.14f, 0.3f, 0.5f, 0.8f, 1.2f, 7.5f };
        float[] thrown = { 0f, 7.5f, 7.65f, 7.8f, 8.1f, 8.6f, 15f };
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();
        Soldier soldier = null;
        SoldierRagdoll ragdoll = null;
        float now = 0f;

        foreach (var death in Deaths)
        {
            var worst = new Dictionary<string, (float min, float max)>();
            float top = 0f, lowest = 0f, apart = 0f, rest = -1f;
            Vector3 start = Vector3.zero;
            float[] lengths = null;

            bool again = death.name.StartsWith("lying");
            bool burst = false;

            foreach (float time in again ? thrown : times)
            {
                shots.Add((() =>
                {
                    if (time == 0f)
                    {
                        if (soldier != null) Object.DestroyImmediate(soldier.root);

                        now = 0f;
                        hinges.Clear();
                        wrongWay = 0f;
                        wall.SetActive(death.name.Contains("wall"));
                        soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);
                        soldier.driver.SetPrimary(visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers));
                        soldier.Pose(death.walking.sqrMagnitude > 0f ? Vector2.up : Vector2.zero, false, death.crouched ? 1f : 0f, 0f, null, 0f, HeldStance.Rifle);

                        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>())
                        {
                            skin.forceMatrixRecalculationPerRender = true;
                        }

                        // Shot from the front: thrown to -z.
                        ragdoll = SoldierRagdoll.Go(soldier.animator, death.walking, SoldierRagdoll.PushFor(death.cause, Vector3.back, death.strength), death.head, 3);
                        Physics.SyncTransforms();
                        start = ragdoll.Hips.position;
                        lengths = Lengths(soldier.animator);
                        Measure(soldier.animator, worst);
                    }

                    while (now < time - 0.001f)
                    {
                        if (again && !burst && now >= 7.5f)
                        {
                            burst = true;
                            log.Append("\n  he lay still: ").Append(!ragdoll.Moving);
                            if (death.name.Contains("shot"))
                            {
                                Vector3 body = soldier.animator.GetBoneTransform(HumanBodyBones.Chest).position;
                                SoldierRagdoll.Shot(body + new Vector3(0f, 1.2f, 3f), body + new Vector3(0f, -0.4f, -1f));
                            }
                            else
                            {
                                SoldierRagdoll.Blast(ragdoll.Hips.position + new Vector3(0.3f, 0.1f, 1.2f), 14f);
                            }

                            log.Append(", thrown about: ").Append(ragdoll.Moving);
                        }

                        if (ragdoll.Moving)
                        {
                            Physics.Simulate(step);
                            ragdoll.Step(step);

                            if (!ragdoll.Moving) rest = now;
                        }

                        now += step;
                        Measure(soldier.animator, worst);
                        top = Mathf.Max(top, ragdoll.Hips.position.y);
                        float[] have = Lengths(soldier.animator);
                        for (int i = 0; i < have.Length; i++) apart = Mathf.Max(apart, Mathf.Abs(have[i] - lengths[i]));
                        if (now > 1f) lowest = Mathf.Min(lowest, Lowest(soldier.animator));
                    }

                    if (time == (again ? thrown : times)[times.Length - 1])
                    {
                        Vector3 gone = ragdoll.Hips.position - start;
                        log.Append("\n  ").Append(death.name).Append(": hips went ").Append(new Vector2(gone.x, gone.z).magnitude.ToString("0.0")).Append(" m (z ")
                            .Append(gone.z.ToString("0.0")).Append("), top ").Append(top.ToString("0.0")).Append(" m, end ").Append(ragdoll.Hips.position.y.ToString("0.00"))
                            .Append(" m, still at ").Append(rest.ToString("0.0")).Append(" s, joints apart ").Append((apart * 100f).ToString("0.0"))
                            .Append(" cm, lowest bone ").Append(lowest.ToString("0.00")).Append(" m, bent the wrong way for ").Append(wrongWay.ToString("0.00")).Append(" s;");

                        foreach (var joint in worst)
                        {
                            log.Append(' ').Append(joint.Key).Append(' ').Append(joint.Value.min.ToString("0")).Append("..").Append(joint.Value.max.ToString("0"));
                        }
                    }
                }, () =>
                {
                    Vector3 at = ragdoll.Hips.position;
                    return death.cause == RagdollCause.Blast
                        ? (new Vector3(11f, 2.6f, at.z * 0.7f), new Vector3(0f, 1.8f, at.z * 0.7f))
                        : (new Vector3(5.2f, 1.9f, at.z * 0.8f + 0.4f), new Vector3(0f, 0.8f, at.z * 0.8f));
                }));
            }
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "ragdolls", times.Length, shots.ToArray());
        Debug.Log(log.ToString());
    }

    // How far each knee and elbow is bent the way it should, in degrees: below
    // about -10 it is bent backwards.
    private static void Measure(Animator animator, Dictionary<string, (float min, float max)> worst)
    {
        Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);

        void Note(string name, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones end)
        {
            Vector3 thigh = (Bone(lower).position - Bone(upper).position).normalized, shin = (Bone(end).position - Bone(lower).position).normalized;

            Vector3 hinge = Bone(upper).rotation * Hinge(animator, upper, lower);
            float bent = Vector3.SignedAngle(thigh, shin, hinge);
            (float min, float max) had = worst.TryGetValue(name, out var value) ? value : (180f, -180f);
            worst[name] = (Mathf.Min(had.min, bent), Mathf.Max(had.max, bent));

            // Folded right up it reads as either sign; a real one is not.
            if (bent < -15f && bent > -130f) wrongWay += 0.02f;
        }

        Note("knee L", HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot);
        Note("knee R", HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot);
        Note("elbow L", HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
        Note("elbow R", HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
    }

    private static readonly Dictionary<HumanBodyBones, Vector3> hinges = new Dictionary<HumanBodyBones, Vector3>();

    // The axis a knee or elbow folds about, in its upper bone's own frame: the
    // joint's own, as it was when he was hit.
    private static Vector3 Hinge(Animator animator, HumanBodyBones upper, HumanBodyBones lower)
    {
        if (!hinges.TryGetValue(upper, out Vector3 hinge))
        {
            Transform a = animator.GetBoneTransform(upper), b = animator.GetBoneTransform(lower);
            hinge = Quaternion.Inverse(a.rotation) * (b.rotation * b.GetComponent<CharacterJoint>().axis);
            hinges[upper] = hinge;
        }

        return hinge;
    }

    private static readonly HumanBodyBones[] Measured =
    {
        HumanBodyBones.Hips, HumanBodyBones.Chest, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
        HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
        HumanBodyBones.LeftFoot, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
    };

    // How far each bone is from the one it hangs on: that must not change.
    private static float wrongWay; // seconds, all four together

    private static float[] Lengths(Animator animator)
    {
        var lengths = new List<float>();

        foreach (HumanBodyBones bone in Measured)
        {
            Transform here = animator.GetBoneTransform(bone);
            if (here != null && bone != HumanBodyBones.Hips) lengths.Add(Vector3.Distance(here.position, here.parent.position));
        }

        return lengths.ToArray();
    }

    private static float Lowest(Animator animator)
    {
        float lowest = float.MaxValue;

        foreach (HumanBodyBones bone in Measured)
        {
            Transform here = animator.GetBoneTransform(bone);
            if (here != null) lowest = Mathf.Min(lowest, here.position.y);
        }

        return lowest;
    }
}
