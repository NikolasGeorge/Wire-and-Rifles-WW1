using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// Builds the animations other players see on a soldier and fits everything
// it can carry to its hands:
// - Assets/PlayerSoldierAnimator.controller, rebuilt in place (the Player
//   prefab keeps pointing at it) from the Kevin Iglesias Human Animations
//   pack: 8-way walk/run blend (rings at the Player's crouch, walk and
//   sprint speeds), a rifle-holding arms layer, a finger grip layer for
//   everything else and an upper-body layer for rifle and pistol aiming,
//   firing and reloading, grenade throws and tool swings. Driven by
//   SoldierAnimationDriver (Stance = WeaponVisuals.HeldStance).
// - WeaponVisuals.worldWeapons: each class weapon in the right hand, pointing
//   where the soldier looks in its aim pose, the stock through the closed
//   hand; long guns get a left-hand point on the fore-end (the driver pins
//   the hand there by IK) and a sling spot on the back, pistols a holster
//   spot on the hip. The plain bolt-action is the team's own rifle
//   (Lee-Enfield / Gewehr 98).
// - WeaponVisuals.worldItems: grenades, shovel, axe, flare pistol and the
//   carried crates, each in the closed right hand.
// Entries that already have their model keep their (maybe hand-tuned) fit
// unless -refit.
// - Hand grips (WeaponVisuals.HandGrips) on every model, third and first
//   person: right and left hand, bolt handle, loading point. First person:
//   arms-only rigs per team (Assets/Prefabs/FirstPerson), where they sit
//   under the camera and how grenades and equipment are held
//   (SoldierAnimationSetup.FirstPerson.cs).
// - QA: Builds/soldier-shots/*.png (poses, weapons, hand close-ups, items,
//   actions, first person) and, in the log, how far each hand is from what
//   it holds and how far the first-person arms reach.
//
// Batch (Unity closed): Unity.exe -batchmode -quit -projectPath <project>
//     -executeMethod SoldierAnimationSetup.RunFromCommandLine [-refit]
public static partial class SoldierAnimationSetup
{
    private const string ControllerPath = "Assets/PlayerSoldierAnimator.controller";
    private const string VisualsPath = "Assets/Resources/WeaponVisuals.asset";
    private const string GrenadesPath = "Assets/Resources/GrenadeVisuals.asset";
    private const string FortificationsPath = "Assets/Resources/FortificationVisuals.asset";
    private const string PlayerPrefab = "Assets/Prefabs/Player.prefab";
    private const string Anims = "Assets/Kevin Iglesias/Human Animations/Animations/";
    private const string Ww1 = "Assets/Stylized World War 1 - Western front/Prefabs/";
    private const string AlliedSoldier = Ww1 + "Characters/Cha_Soldier_Eng_01.prefab";

    private const string PistolAimClip = "Male/Combat/Gun/HumanM@Gun_Aim01";
    private const string PistolShootClip = "Male/Combat/Gun/HumanM@Gun_Aim01_Shoot01";
    private const string ThrowClip = "Male/Combat/Grenade/HumanM@ThrowGrenade01_L";

    // From the palm to the middle of what a closed hand holds (m).
    private const float GripDepth = 0.025f;

    private static readonly string[] Directions = { "Forward", "ForwardRight", "Right", "BackwardRight", "Backward", "BackwardLeft", "Left", "ForwardLeft" };

    private static readonly Vector2[] DirectionVectors =
    {
        new Vector2(0f, 1f), new Vector2(0.7071f, 0.7071f), new Vector2(1f, 0f), new Vector2(0.7071f, -0.7071f),
        new Vector2(0f, -1f), new Vector2(-0.7071f, -0.7071f), new Vector2(-1f, 0f), new Vector2(-0.7071f, 0.7071f)
    };

    // Overall length each weapon is scaled to in the soldier's hands (m).
    private static float TargetLength(WeaponId weapon, Team team)
    {
        switch (weapon)
        {
            case WeaponId.BoltAction: return team == Team.CentralPowers ? 1.25f : 1.13f;
            case WeaponId.LeeEnfield: return 1.13f;
            case WeaponId.ScopedGewehr: return 1.25f;
            case WeaponId.ScopedBoltAction: return 1.1f;
            case WeaponId.SemiAutoRifle: return 0.9f;
            case WeaponId.Shotgun: return 1.0f;
            case WeaponId.Lmg: return 1.28f;
            case WeaponId.Mg08: return 1.32f;
            case WeaponId.Mg42: return 1.2f;
            case WeaponId.Pistol: return 0.24f;
            case WeaponId.M1911: return 0.23f;
            case WeaponId.C96: return 0.3f;
            case WeaponId.Bar: return 1.21f;
            case WeaponId.Mp18: return 0.82f;
            case WeaponId.Mp40: return 0.85f;
            case WeaponId.TankGewehr: return 1.57f;
            case WeaponId.Flamethrower: return 1.16f;
            case WeaponId.SawnOff: return 0.47f;
            case WeaponId.Thompson: return 0.83f;
            case WeaponId.Stg44: return 0.95f;
            default: return 1.1f;
        }
    }

    // Long guns: the right hand round the wrist of the stock, this far from
    // the butt, and the left hand under the fore-end this far in front of it.
    private static float WristFromButt(WeaponId weapon) => weapon == WeaponId.SemiAutoRifle || weapon == WeaponId.K98k || weapon == WeaponId.Mp18 ? 0.27f : 0.29f;

    // The hand round a grip of its own, not the wrist of the stock.
    private static bool HasPistolGrip(WeaponId weapon) => WeaponProfiles.IsLmg(weapon) || weapon == WeaponId.Mp40 || weapon == WeaponId.Thompson || weapon == WeaponId.Stg44
        || WeaponProfiles.IsElite(weapon);

    private static float ForeEndFromWrist(WeaponId weapon)
    {
        switch (weapon)
        {
            case WeaponId.SemiAutoRifle: return 0.29f;
            case WeaponId.Shotgun: return 0.36f;
            case WeaponId.Lmg:
            case WeaponId.Mg08:
            case WeaponId.Mg42: return 0.36f;
            case WeaponId.Mp18: return 0.29f;
            case WeaponId.Mp40: return 0.2f;
            case WeaponId.TankGewehr: return 0.38f;
            case WeaponId.Flamethrower: return 0.36f;
            case WeaponId.SawnOff: return 0.2f;
            case WeaponId.Stg44: return 0.33f;
            default: return 0.34f;
        }
    }

    [MenuItem("Tools/Wire and Warfare/Set Up Soldier Animations", priority = 33)]
    public static void RunFromMenu()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            string scene = EditorSceneManager.GetActiveScene().path;
            Debug.Log(SetUp(false));

            if (!string.IsNullOrEmpty(scene))
            {
                EditorSceneManager.OpenScene(scene);
            }
        }
    }

    public static void RunFromCommandLine()
    {
        Debug.Log(SetUp(System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-refit") >= 0));
    }

    // Only the animator controller (new states or layers), leaving every
    // fitted grip, item and arms prefab alone.
    public static void RebuildControllerFromCommandLine()
    {
        var log = new StringBuilder("[SoldierAnimations] Controller only\n");
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        BuildController(player.GetComponent<PlayerController>(), log);

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        PlayerNetworkSetup setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);

        if (soldier != null)
        {
            MirrorThrowToRightHand(controller, soldier, log);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            FallPreviews(AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath), soldier);
            Object.DestroyImmediate(soldier.root);
        }

        Debug.Log(log.ToString());
    }

    // Builds/soldier-shots/falls.png: each fall and each hit, part by part.
    private static void FallPreviews(WeaponVisuals visuals, Soldier soldier)
    {
        soldier.driver.SetPrimary(visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers));
        GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
        floor.transform.localScale = new Vector3(12f, 0.02f, 12f);
        floor.transform.position = Vector3.down * 0.01f;

        // Many renders in one frame: skin the body again for each.
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            skin.forceMatrixRecalculationPerRender = true;
        }

        int hitLayer = soldier.animator.GetLayerIndex("Hit");
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int i = 1; i <= DownedPoseRules.Falls; i++)
        {
            string state = "Fall" + i;
            float side = DownedPoseRules.FallHeadYaw(i - 1) == 0f ? 0.4f : -0.6f;

            foreach (float t in new[] { 0f, 0.2f, 0.4f, 0.6f, 1f })
            {
                shots.Add((() => soldier.PoseFall(state, t),
                    () => (new Vector3(4.4f, 2.4f, side + 0.6f), new Vector3(0f, 0.6f, side))));
            }
        }

        foreach ((string state, float t) in new[] { ("Hit1", 0f), ("Hit1", 0.4f), ("Hit2", 0.2f), ("Hit2", 0.4f), ("Hit2", 0.7f) })
        {
            shots.Add((() =>
            {
                soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle);
                soldier.animator.Play(state, hitLayer, t);
                soldier.animator.Update(0f);
                soldier.driver.PostAnimate();
            }, () => (new Vector3(3f, 1.7f, 0.8f), new Vector3(0f, 1f, 0f))));
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "falls", 5, shots.ToArray());
        Object.DestroyImmediate(floor);
    }

    private static string SetUp(bool refit)
    {
        var log = new StringBuilder("[SoldierAnimations]\n");
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab);
        PlayerNetworkSetup setup = player != null ? player.GetComponent<PlayerNetworkSetup>() : null;
        PlayerController controllerPrefab = player != null ? player.GetComponent<PlayerController>() : null;
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);

        if (setup == null || controllerPrefab == null || visuals == null)
        {
            return log.Append("Player prefab or WeaponVisuals not found").ToString();
        }

        AnimatorController controller = BuildController(controllerPrefab, log);

        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        // A new scene unloads assets nothing holds: load them again.
        controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        setup = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>();
        Soldier soldier = Soldier.Spawn(AlliedSoldier, controller, setup.soldierAvatar, log);

        if (soldier == null)
        {
            return log.Append("Soldier rig could not be animated").ToString();
        }

        MirrorThrowToRightHand(controller, soldier, log);
        MeasureThrow(visuals, soldier, log);
        AimHands hands = FitWeapons(visuals, soldier, refit, log);
        SetUpEquipmentModels(log);
        FitItems(visuals, soldier, refit, log);
        FitFirstPersonGrips(visuals, hands, log);
        FitReloads(visuals, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();

        BuildArms(visuals, controller, setup.soldierAvatar, log);
        FitFirstPersonArms(visuals, soldier, log);
        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();

        Previews(visuals, soldier, log);
        ActionPreviews(visuals, soldier, log);
        FirstPersonPreviews(visuals, log);
        Object.DestroyImmediate(soldier.root);
        return log.ToString();
    }

    // ---------------------------------------------------------------- controller

    private static AnimationClip Clip(string relative)
    {
        string path = Anims + relative + ".fbx";
        Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
        AnimationClip clip = assets.OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"))
            ?? AssetDatabase.LoadAssetAtPath<AnimationClip>(path);

        // The pack's clips copy their humanoid avatar from HumanM_Model. One
        // that lost it imports with no clip at all: point it back and retry.
        if (clip == null && AssetImporter.GetAtPath(path) is ModelImporter importer
            && importer.animationType == ModelImporterAnimationType.Human && importer.sourceAvatar == null
            && AssetImporter.GetAtPath(Anims + "Male/Idles/HumanM@Idle01.fbx") is ModelImporter reference
            && reference.sourceAvatar != null)
        {
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = reference.sourceAvatar;
            importer.SaveAndReimport();
            Debug.Log("[SoldierAnimations] Repaired the avatar of " + path);
            clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        }

        if (clip == null)
        {
            throw new System.Exception("Animation clip not found: " + path + " (holds: "
                + string.Join(", ", assets.Where(a => a != null).Select(a => a.GetType().Name + " " + a.name)) + ")");
        }

        return clip;
    }

    // Natural speed of a walk/run cycle, from the pack's root-motion copy.
    private static float CycleSpeed(string folder, string name, float fallback)
    {
        AnimationClip rootMotion = Clip("Male/Movement/" + folder + "/RootMotion/HumanM@" + name + " [RM]");
        float speed = new Vector2(rootMotion.averageSpeed.x, rootMotion.averageSpeed.z).magnitude;
        return speed > 0.3f ? speed : fallback;
    }

    private static AvatarMask Mask(string name, params AvatarMaskBodyPart[] parts)
    {
        var mask = new AvatarMask { name = name };

        for (int i = 0; i < (int)AvatarMaskBodyPart.LastBodyPart; i++)
        {
            mask.SetHumanoidBodyPartActive((AvatarMaskBodyPart)i, System.Array.IndexOf(parts, (AvatarMaskBodyPart)i) >= 0);
        }

        return mask;
    }

    private static AnimatorController BuildController(PlayerController player, StringBuilder log)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath)
            ?? AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

        // Rebuilt in place: same asset and GUID, nothing left of the old graph.
        controller.layers = new AnimatorControllerLayer[0];
        controller.parameters = new AnimatorControllerParameter[0];

        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(ControllerPath))
        {
            if (sub != null && sub != controller)
            {
                Object.DestroyImmediate(sub, true);
            }
        }

        controller.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        controller.AddParameter("MoveZ", AnimatorControllerParameterType.Float);
        controller.AddParameter("Aim", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Stance", AnimatorControllerParameterType.Int);

        // 0 holds the throw at full wind-up while a grenade is cooked.
        controller.AddParameter(new AnimatorControllerParameter { name = "ThrowSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        AvatarMask arms = Mask("Arms", AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
            AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK);
        AvatarMask leftFingers = Mask("LeftFingers", AvatarMaskBodyPart.LeftFingers);
        AvatarMask rightFingers = Mask("RightFingers", AvatarMaskBodyPart.RightFingers);
        AvatarMask upper = Mask("Upper", AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head,
            AvatarMaskBodyPart.LeftArm, AvatarMaskBodyPart.RightArm,
            AvatarMaskBodyPart.LeftFingers, AvatarMaskBodyPart.RightFingers,
            AvatarMaskBodyPart.LeftHandIK, AvatarMaskBodyPart.RightHandIK);
        AssetDatabase.AddObjectToAsset(arms, controller);
        AssetDatabase.AddObjectToAsset(leftFingers, controller);
        AssetDatabase.AddObjectToAsset(rightFingers, controller);
        AssetDatabase.AddObjectToAsset(upper, controller);
        AvatarMask trunk = Mask("Trunk", AvatarMaskBodyPart.Body, AvatarMaskBodyPart.Head);
        AssetDatabase.AddObjectToAsset(trunk, controller);

        controller.AddLayer("Base Layer");
        controller.AddLayer("Hold");
        controller.AddLayer("Upper");
        controller.AddLayer("LeftGrip");
        controller.AddLayer("RightGrip");
        controller.AddLayer("Hit");
        AnimatorControllerLayer[] layers = controller.layers;
        layers[0].iKPass = true;
        layers[1].defaultWeight = 1f;
        layers[1].avatarMask = arms;
        layers[2].defaultWeight = 1f;
        layers[2].avatarMask = upper;
        layers[3].defaultWeight = 0f;
        layers[3].avatarMask = leftFingers;
        layers[4].defaultWeight = 0f;
        layers[4].avatarMask = rightFingers;
        layers[5].defaultWeight = 1f;
        layers[5].avatarMask = trunk;
        controller.layers = layers;

        // Locomotion: idle in the middle, walk cycles at crouch speed, run
        // cycles at walk and sprint speed, each played fast enough that the
        // feet keep up with the body.
        float walkCycle = CycleSpeed("Walk", "Walk01_Forward", 1.5f);
        float runCycle = CycleSpeed("Run", "Run01_Forward", 3.8f);
        float crouchSpeed = player.walkSpeed * player.crouchSpeedMultiplier;
        var rings = new[]
        {
            (folder: "Walk", clip: "Walk01_", radius: crouchSpeed, cycle: walkCycle),
            (folder: "Run", clip: "Run01_", radius: player.walkSpeed, cycle: runCycle),
            (folder: "Run", clip: "Run01_", radius: player.sprintSpeed, cycle: runCycle),
        };

        var tree = new BlendTree
        {
            name = "Locomotion",
            blendType = BlendTreeType.FreeformDirectional2D,
            blendParameter = "MoveX",
            blendParameterY = "MoveZ",
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };
        AssetDatabase.AddObjectToAsset(tree, controller);

        AnimationClip idle = Clip("Male/Idles/HumanM@MilitaryIdle01");
        var children = new List<ChildMotion> { new ChildMotion { motion = idle, position = Vector2.zero, timeScale = 1f } };

        foreach (var ring in rings)
        {
            for (int i = 0; i < Directions.Length; i++)
            {
                AnimationClip cycle = Clip("Male/Movement/" + ring.folder + "/HumanM@" + ring.clip + Directions[i]);
                children.Add(new ChildMotion
                {
                    motion = cycle,
                    position = DirectionVectors[i] * ring.radius,
                    timeScale = ring.radius / ring.cycle
                });

                if (!cycle.isLooping)
                {
                    log.Append("  WARNING: ").Append(cycle.name).Append(" does not loop\n");
                }
            }
        }

        tree.children = children.ToArray();
        log.AppendFormat("  Locomotion: walk cycle {0:0.00} m/s, run cycle {1:0.00} m/s; rings at {2:0.0} / {3:0.0} / {4:0.0} m/s\n",
            walkCycle, runCycle, crouchSpeed, player.walkSpeed, player.sprintSpeed);

        AnimatorStateMachine baseMachine = controller.layers[0].stateMachine;
        AnimatorState locomotion = baseMachine.AddState("Locomotion");
        locomotion.motion = tree;
        baseMachine.defaultState = locomotion;

        // Downed or killed: started from code (SoldierAnimationDriver.
        // PlayFall), held on the last frame until StandUp. Room and heading
        // of each are in DownedPoseRules.
        for (int i = 1; i <= DownedPoseRules.Falls; i++)
        {
            baseMachine.AddState("Fall" + i).motion = Clip("Male/Combat/HumanM@Death0" + i);
        }

        // Hit but standing: back and head only, so the hands stay on the gun.
        AnimatorStateMachine hitMachine = controller.layers[5].stateMachine;
        AnimatorState noHit = hitMachine.AddState("Empty");
        hitMachine.defaultState = noHit;

        for (int i = 1; i <= 2; i++)
        {
            AnimatorState hit = hitMachine.AddState("Hit" + i);
            hit.motion = Clip("Male/Combat/HumanM@Damage0" + i);
            Transition(hit, noHit, 0.15f, 0.8f);
        }

        // Arms carrying a rifle; the driver fades this out for anything else.
        AnimatorStateMachine holdMachine = controller.layers[1].stateMachine;
        AnimatorState hold = holdMachine.AddState("Hold");
        hold.motion = Clip("Masked Poses/HumanM@WeaponHold_Rifle01");
        holdMachine.defaultState = hold;

        // Fingers closed round what the hand holds, over everything else
        // (the left on a rifle's fore-end, the right on a pistol, tool,
        // grenade or crate handle; the arms keep the walk cycle's swing).
        AnimationClip gripPose = Clip("Masked Poses/Human@ObjectGripHands01");

        foreach (int layer in new[] { 3, 4 })
        {
            AnimatorStateMachine gripMachine = controller.layers[layer].stateMachine;
            AnimatorState grip = gripMachine.AddState("Grip");
            grip.motion = gripPose;
            gripMachine.defaultState = grip;
        }

        AnimatorStateMachine upperMachine = controller.layers[2].stateMachine;
        AnimatorState empty = upperMachine.AddState("Empty");
        AnimatorState aim = upperMachine.AddState("Aim");
        aim.motion = Clip("Male/Combat/Rifle/HumanM@Rifle_Aim01");
        AnimatorState pistolAim = upperMachine.AddState("PistolAim");
        pistolAim.motion = Clip(PistolAimClip);
        upperMachine.defaultState = empty;

        Transition(empty, aim, 0.15f, -1f, ("Aim", AnimatorConditionMode.If, 0f), ("Stance", AnimatorConditionMode.Equals, (float)HeldStance.Rifle));
        Transition(empty, pistolAim, 0.15f, -1f, ("Aim", AnimatorConditionMode.If, 0f), ("Stance", AnimatorConditionMode.Equals, (float)HeldStance.Pistol));
        Transition(aim, empty, 0.25f, -1f, ("Aim", AnimatorConditionMode.IfNot, 0f));
        Transition(aim, empty, 0.15f, -1f, ("Stance", AnimatorConditionMode.NotEqual, (float)HeldStance.Rifle));
        Transition(pistolAim, empty, 0.25f, -1f, ("Aim", AnimatorConditionMode.IfNot, 0f));
        Transition(pistolAim, empty, 0.15f, -1f, ("Stance", AnimatorConditionMode.NotEqual, (float)HeldStance.Pistol));

        // One-shots, started from code (SoldierAnimationDriver.PlayFire etc.),
        // then back to aiming or to just carrying. Reloads are not clips:
        // the driver moves the gun and hands (HeldActionRules).
        foreach (var (name, path, exitTime, speed) in new[]
        {
            ("Shoot", "Male/Combat/Rifle/HumanM@Rifle_Aim01_Shoot01", 0.8f, 1f),
            ("PistolShoot", PistolShootClip, 0.8f, 1f),
            ("Throw", ThrowClip, 0.85f, 1f),
        })
        {
            AnimatorState shot = upperMachine.AddState(name);
            shot.motion = Clip(path);
            shot.speed = speed;

            if (name == "Throw")
            {
                shot.speedParameterActive = true;
                shot.speedParameter = "ThrowSpeed";
            }
            Transition(shot, aim, 0.15f, exitTime, ("Aim", AnimatorConditionMode.If, 0f), ("Stance", AnimatorConditionMode.Equals, (float)HeldStance.Rifle));
            Transition(shot, pistolAim, 0.15f, exitTime, ("Aim", AnimatorConditionMode.If, 0f), ("Stance", AnimatorConditionMode.Equals, (float)HeldStance.Pistol));
            Transition(shot, empty, 0.25f, exitTime, ("Aim", AnimatorConditionMode.IfNot, 0f));
            Transition(shot, empty, 0.25f, exitTime, ("Stance", AnimatorConditionMode.Greater, (float)HeldStance.Pistol));
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static void Transition(AnimatorState from, AnimatorState to, float duration, float exitTime,
        params (string parameter, AnimatorConditionMode mode, float threshold)[] conditions)
    {
        AnimatorStateTransition transition = from.AddTransition(to);

        foreach (var condition in conditions)
        {
            transition.AddCondition(condition.mode, condition.threshold, condition.parameter);
        }

        transition.hasFixedDuration = true;
        transition.duration = duration;
        transition.hasExitTime = exitTime >= 0f;
        transition.exitTime = Mathf.Max(0f, exitTime);
    }

    // The pack's throw may be with the left hand; everything is carried in
    // the right, so mirror the throw (and the swing made from it) if so.
    private static void MirrorThrowToRightHand(AnimatorController controller, Soldier soldier, StringBuilder log)
    {
        float leftTop = float.MinValue, rightTop = float.MinValue;
        Transform head = soldier.animator.GetBoneTransform(HumanBodyBones.Head);

        for (float t = 0f; t < 0.95f; t += 0.05f)
        {
            soldier.Pose(Vector2.zero, false, 0f, 0f, "Throw", t, HeldStance.Grenade);
            leftTop = Mathf.Max(leftTop, soldier.animator.GetBoneTransform(HumanBodyBones.LeftHand).position.y - head.position.y);
            rightTop = Mathf.Max(rightTop, soldier.animator.GetBoneTransform(HumanBodyBones.RightHand).position.y - head.position.y);
        }

        bool mirror = leftTop > rightTop;
        log.AppendFormat("  Throw clip: highest hand left {0:0.00} / right {1:0.00} m from the head -> {2}\n",
            leftTop, rightTop, mirror ? "mirrored to the right hand" : "right-handed already");

        if (!mirror)
        {
            return;
        }

        foreach (ChildAnimatorState child in controller.layers.First(l => l.name == "Upper").stateMachine.states)
        {
            if (child.state.name == "Throw" || child.state.name == "Swing")
            {
                child.state.mirror = true;
            }
        }

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        soldier.animator.runtimeAnimatorController = null;
        soldier.animator.runtimeAnimatorController = controller;
        soldier.driver.CacheRig();
    }

    // ---------------------------------------------------------------- soldier rig

    // A hand, in the world: where a closed hand's grip is and how it faces.
    private struct Hand
    {
        public Transform bone;
        public Vector3 palm;
        public Vector3 grip;       // middle of what the closed hand holds
        public Vector3 fingers;    // wrist -> knuckles
        public Vector3 thumbSide;  // little finger -> index, across the knuckles
        public Vector3 normal;     // out of the palm
    }

    private sealed class Soldier
    {
        public GameObject root;
        public Animator animator;
        public SoldierAnimationDriver driver;
        public int upperLayer;
        public bool runs;

        // Set up the way PlayerNetworkSetup.EnsureSoldierModel does it.
        public static Soldier Spawn(string prefabPath, AnimatorController controller, Avatar avatar, StringBuilder log)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            if (prefab == null)
            {
                log.Append("  ").Append(prefabPath).Append(" not found\n");
                return null;
            }

            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Animator animator = root.GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                SkinnedMeshRenderer mesh = root.GetComponentInChildren<SkinnedMeshRenderer>(true);

                if (mesh == null || avatar == null)
                {
                    log.Append("  no skinned mesh or avatar\n");
                    Object.DestroyImmediate(root);
                    return null;
                }

                Transform rigRoot = mesh.rootBone != null ? mesh.rootBone : mesh.transform;

                while (rigRoot.parent != null && rigRoot.parent != root.transform)
                {
                    rigRoot = rigRoot.parent;
                }

                animator = rigRoot.gameObject.AddComponent<Animator>();
                animator.avatar = avatar;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();

            var soldier = new Soldier
            {
                root = root,
                animator = animator,
                driver = animator.gameObject.AddComponent<SoldierAnimationDriver>(),
                upperLayer = animator.GetLayerIndex("Upper")
            };
            soldier.driver.animator = animator;
            soldier.driver.movementRoot = root.transform;
            soldier.driver.groundFeet = false;   // previews and measurements stay in the rig's own frame
            soldier.driver.CacheRig();

            log.AppendFormat("  Rig: animator on '{0}', human {1}, upper layer {2}\n",
                AnimationUtility.CalculateTransformPath(animator.transform, root.transform), animator.isHuman, soldier.upperLayer);

            if (!animator.isHuman)
            {
                Object.DestroyImmediate(root);
                return null;
            }

            // Feet on y = 0, as the runtime does with the renderer bounds.
            soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle);
            root.transform.position += Vector3.up * -soldier.BodyPoints().Min(p => p.y);
            return soldier;
        }

        public Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);

        // Poses the rig the way the driver does at runtime, then applies the
        // after-animation work (pitch, left hand on the weapon).
        public void Pose(Vector2 move, bool aim, float crouch, float pitch, string upperState, float upperTime, HeldStance stance, int slot = 1,
            HeldAction action = HeldAction.None, float actionTime = 0f, int strokes = 1, bool boltAction = false)
        {
            driver.PreviewAction(action, actionTime, strokes, boltAction);
            driver.StanceOverride = stance;
            driver.HeldSlot = slot;
            driver.Aiming = aim;
            driver.Sprinting = runs;
            driver.CrouchWeight = crouch;
            driver.PitchDegrees = pitch;

            animator.Rebind();
            animator.SetFloat("MoveX", move.x);
            animator.SetFloat("MoveZ", move.y);
            driver.ApplyToAnimator(0f);
            animator.Update(0f);

            for (int i = 0; i < 24; i++)
            {
                animator.Update(0.05f);
            }

            if (upperState != null)
            {
                animator.Play(upperState, upperLayer, upperTime);
                animator.Update(0f);
            }

            driver.ApplyToAnimator(0f);
            driver.PostAnimate();
            foreach (WornCloak cloak in root.GetComponentsInChildren<WornCloak>()) cloak.Settle(Vector3.zero, 0f);
        }

        // Part way through a fall, as SoldierAnimationDriver plays it.
        public void PoseFall(string state, float t)
        {
            Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle);

            for (int layer = 1; layer < animator.layerCount; layer++)
            {
                animator.SetLayerWeight(layer, animator.GetLayerName(layer) == "RightGrip" ? 1f : 0f);
            }

            animator.Play(state, 0, t);
            animator.Update(0f);
        }

        public void ClearProps()
        {
            driver.SetPrimary(null);

            for (int slot = 2; slot <= 4; slot++)
            {
                driver.SetItem(slot, null);
            }
        }

        public Hand HandAt(bool right)
        {
            Transform hand = Bone(right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            Transform middle = Bone(right ? HumanBodyBones.RightMiddleProximal : HumanBodyBones.LeftMiddleProximal);
            Transform index = Bone(right ? HumanBodyBones.RightIndexProximal : HumanBodyBones.LeftIndexProximal);
            Transform little = Bone(right ? HumanBodyBones.RightLittleProximal : HumanBodyBones.LeftLittleProximal);
            Vector3 f = (middle.position - hand.position).normalized;
            Vector3 a = Vector3.ProjectOnPlane(index.position - little.position, f).normalized;
            Vector3 n = (right ? Vector3.Cross(f, a) : Vector3.Cross(a, f)).normalized;
            Vector3 palm = Vector3.Lerp(hand.position, middle.position, 0.6f);
            return new Hand { bone = hand, palm = palm, grip = palm + n * GripDepth, fingers = f, thumbSide = a, normal = n };
        }

        // Where the soldier is looking: far ahead at eye height.
        public Vector3 LookTarget()
        {
            return Bone(HumanBodyBones.Head).position + Vector3.up * 0.08f + root.transform.forward * 20f;
        }

        // The body's skin in the world, as it is posed now (LOD0 only).
        public List<Vector3> BodyPoints()
        {
            var points = new List<Vector3>();
            var baked = new Mesh();
            SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>();

            foreach (SkinnedMeshRenderer skin in skins)
            {
                if (skins.Length > 1 && !skin.name.Contains("LOD0"))
                {
                    continue;
                }

                skin.BakeMesh(baked);
                Matrix4x4 toWorld = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                points.AddRange(baked.vertices.Select(v => toWorld.MultiplyPoint3x4(v)));
            }

            Object.DestroyImmediate(baked);
            return points;
        }
    }

    // ---------------------------------------------------------------- shapes

    // Mesh points of a model in its own space (LOD0 only, visible parts only).
    private static List<Vector3> ModelPoints(GameObject instance)
    {
        var points = new List<Vector3>();
        LODGroup lod = instance.GetComponentInChildren<LODGroup>();
        HashSet<Renderer> lod0 = lod != null && lod.lodCount > 0
            ? new HashSet<Renderer>(lod.GetLODs()[0].renderers.Where(r => r != null))
            : null;

        foreach (MeshFilter filter in instance.GetComponentsInChildren<MeshFilter>(false))
        {
            if (filter.sharedMesh == null || (lod0 != null && !lod0.Contains(filter.GetComponent<Renderer>())))
            {
                continue;
            }

            Matrix4x4 toModel = instance.transform.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            points.AddRange(filter.sharedMesh.vertices.Select(v => toModel.MultiplyPoint3x4(v)));
        }

        return points;
    }

    private static List<Vector3> WorldPoints(GameObject instance)
    {
        Matrix4x4 toWorld = instance.transform.localToWorldMatrix;
        return ModelPoints(instance).Select(p => toWorld.MultiplyPoint3x4(p)).ToList();
    }

    private static List<Vector3> Measure(GameObject prefab, WeaponVisuals.WeaponModel dress)
    {
        GameObject probe = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        probe.transform.localScale = Vector3.one;

        if (dress != null && dress.model == prefab)
        {
            WeaponVisuals.Dress(probe, dress);
        }

        List<Vector3> points = ModelPoints(probe);
        Object.DestroyImmediate(probe);
        return points;
    }

    // A gun's frame from its mesh: the barrel is the long axis, the muzzle the
    // thin end, up the taller side axis, pointing from the gun's middle
    // towards the bore.
    private sealed class Shape
    {
        public Quaternion toHolder;   // model rotation under a +z-forward, +y-up holder
        public List<Vector3> held;    // points in holder space, scale 1
        public float length;
        public float buttZ;
        public float boreY;
        public float centreX;
    }

    private static Shape MeasureGun(List<Vector3> points, bool knownForward, StringBuilder log, string label)
    {
        if (points.Count == 0)
        {
            return null;
        }

        Vector3 min = points.Aggregate(Vector3.Min);
        Vector3 max = points.Aggregate(Vector3.Max);
        Vector3 size = max - min;
        Quaternion toHolder = Quaternion.identity;

        if (!knownForward)
        {
            int along = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
            int[] others = Enumerable.Range(0, 3).Where(a => a != along).ToArray();
            float endBand = size[along] * 0.1f;

            float Spread(bool high)
            {
                var end = points.Where(p => high ? p[along] > max[along] - endBand : p[along] < min[along] + endBand).ToList();
                return end.Count == 0 ? 0f : others.Sum(a => end.Max(p => p[a]) - end.Min(p => p[a]));
            }

            bool muzzleHigh = Spread(true) < Spread(false);
            int vertical = size[others[0]] >= size[others[1]] ? others[0] : others[1];
            // Up from the stock's drop: the butt hangs below the bore, so the
            // middle of the butt's height is below the middle of the
            // muzzle's (extents, not vertex averages, which a detailed
            // receiver or sight skews: the Gewehr 98 came out upside down).
            var muzzleEnd = points.Where(p => muzzleHigh ? p[along] > max[along] - endBand : p[along] < min[along] + endBand).ToList();
            var buttEnd = points.Where(p => muzzleHigh ? p[along] < min[along] + endBand : p[along] > max[along] - endBand).ToList();
            float Middle(List<Vector3> end) => end.Count == 0 ? 0f : (end.Max(p => p[vertical]) + end.Min(p => p[vertical])) * 0.5f;
            float boreSide = Middle(muzzleEnd) - Middle(buttEnd);

            Vector3 forward = Vector3.zero;
            forward[along] = muzzleHigh ? 1f : -1f;
            Vector3 up = Vector3.zero;
            up[vertical] = boreSide >= 0f ? 1f : -1f;
            toHolder = Quaternion.Inverse(Quaternion.LookRotation(forward, up));
        }

        var held = points.Select(p => toHolder * p).ToList();
        Vector3 hMin = held.Aggregate(Vector3.Min);
        Vector3 hMax = held.Aggregate(Vector3.Max);
        float lengthZ = hMax.z - hMin.z;
        var tip = held.Where(p => p.z > hMax.z - lengthZ * 0.08f).ToList();

        // Its middle, unless something as large as a drum hangs on one side of it.
        float tipX = (tip.Min(p => p.x) + tip.Max(p => p.x)) * 0.5f;

        var shape = new Shape
        {
            toHolder = toHolder,
            held = held,
            length = lengthZ,
            buttZ = hMin.z,
            boreY = tip.Average(p => p.y),
            centreX = Mathf.Abs((hMin.x + hMax.x) * 0.5f - tipX) > 0.04f * lengthZ ? tipX : (hMin.x + hMax.x) * 0.5f
        };

        log.AppendFormat("  {0}: {1:0.000} long at scale 1, frame {2}\n", label, shape.length, toHolder.eulerAngles);
        return shape;
    }

    // Middle of the gun's cross-section this far along it (holder space).
    private static Vector3 Section(Shape shape, float z, float halfBand)
    {
        var band = shape.held.Where(p => Mathf.Abs(p.z - z) < halfBand).ToList();
        float y = band.Count > 0 ? (band.Min(p => p.y) + band.Max(p => p.y)) * 0.5f : shape.boreY;
        return new Vector3(shape.centreX, y, z);
    }

    // A long gun's pistol grip: the rearmost thing hanging well below the
    // bore in the back half, but for the butt (the magazine is further forward).
    private static bool PistolGrip(Shape shape, float scale, out Vector3 centre)
    {
        var low = shape.held.Where(p => p.y < shape.boreY - 0.075f / scale && p.z > shape.buttZ + 0.22f / scale && p.z < shape.buttZ + shape.length * 0.55f).ToList();
        centre = default;

        if (low.Count == 0)
        {
            return false;
        }

        float rear = low.Min(p => p.z);
        var handle = low.Where(p => p.z < rear + 0.07f / scale).ToList();
        centre = new Vector3(shape.centreX, handle.Average(p => p.y), handle.Average(p => p.z));
        return true;
    }

    // Middle of a pistol's grip: the lower half, behind the trigger.
    private static Vector3 PistolHandle(Shape shape)
    {
        float top = shape.held.Max(p => p.y);
        float bottom = shape.held.Min(p => p.y);
        var handle = shape.held.Where(p => p.y < (top + bottom) * 0.5f && p.z < shape.buttZ + shape.length * 0.55f).ToList();

        if (handle.Count == 0)
        {
            return new Vector3(shape.centreX, (top + bottom) * 0.5f, shape.buttZ + shape.length * 0.25f);
        }

        return new Vector3(shape.centreX, handle.Average(p => p.y), handle.Average(p => p.z));
    }

    // A tool or stick grenade: a shaft with a head on the wide end.
    private sealed class ItemShape
    {
        public Vector3 axis;     // thin end -> head
        public Vector3 side;     // across the head (an axe: towards the edge)
        public Vector3 min, max;
        public float length;
        public float width;      // smallest outside size
        public float thinEnd;    // along the axis
        public Vector2 shaft;    // shaft centre across the other two axes
        public int along;
        public int[] others;

        public Vector3 ShaftPoint(float fromThinEnd)
        {
            Vector3 p = Vector3.zero;
            p[along] = thinEnd + Mathf.Sign(axis[along]) * fromThinEnd;
            p[others[0]] = shaft.x;
            p[others[1]] = shaft.y;
            return p;
        }
    }

    private static ItemShape MeasureItem(List<Vector3> points)
    {
        Vector3 min = points.Aggregate(Vector3.Min);
        Vector3 max = points.Aggregate(Vector3.Max);
        Vector3 size = max - min;
        int along = size.x >= size.y && size.x >= size.z ? 0 : size.y >= size.z ? 1 : 2;
        int[] others = Enumerable.Range(0, 3).Where(a => a != along).ToArray();
        float band = size[along] * 0.25f;

        List<Vector3> End(bool high) => points.Where(p => high ? p[along] > max[along] - band : p[along] < min[along] + band).ToList();
        float Spread(List<Vector3> end) => end.Count == 0 ? 0f : others.Sum(a => end.Max(p => p[a]) - end.Min(p => p[a]));

        bool headHigh = Spread(End(true)) >= Spread(End(false));
        List<Vector3> head = End(headHigh);
        List<Vector3> tail = End(!headHigh);

        var shape = new ItemShape
        {
            min = min,
            max = max,
            length = size[along],
            width = Mathf.Min(size.x, Mathf.Min(size.y, size.z)),
            thinEnd = headHigh ? min[along] : max[along],
            along = along,
            others = others,
            shaft = new Vector2(tail.Average(p => p[others[0]]), tail.Average(p => p[others[1]]))
        };

        shape.axis = Vector3.zero;
        shape.axis[along] = headHigh ? 1f : -1f;

        // The head's wider cross axis, signed towards where most of it is.
        int wide = head.Max(p => p[others[0]]) - head.Min(p => p[others[0]]) >= head.Max(p => p[others[1]]) - head.Min(p => p[others[1]])
            ? 0 : 1;
        float offset = head.Average(p => p[others[wide]]) - (wide == 0 ? shape.shaft.x : shape.shaft.y);
        shape.side = Vector3.zero;
        shape.side[others[wide]] = offset >= 0f ? 1f : -1f;
        return shape;
    }

    // Stores a world placement relative to a bone.
    private static void Relative(Transform bone, Vector3 position, Quaternion rotation, float scale,
        out Vector3 localPosition, out Vector3 localEuler, out float localScale)
    {
        localPosition = bone.InverseTransformPoint(position);
        localEuler = (Quaternion.Inverse(bone.rotation) * rotation).eulerAngles;
        localScale = scale / bone.lossyScale.x;
    }

    // ---------------------------------------------------------------- weapons

    private static AimHands FitWeapons(WeaponVisuals visuals, Soldier soldier, bool refit, StringBuilder log)
    {
        var wanted = new List<(WeaponId weapon, Team team, GameObject model, bool knownForward)>
        {
            (WeaponId.BoltAction, Team.AlliedPowers, OrFinished(Ww1 + "Weapons/Wep_Rifle_LeeEnfield_01.prefab"), false),
            (WeaponId.BoltAction, Team.CentralPowers, OrFinished(Ww1 + "Weapons/Wep_Rifle_Gewehr_98_01.prefab"), false),
        };

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            if (entry != null && entry.model != null && entry.weapon != WeaponId.BoltAction)
            {
                wanted.Add((entry.weapon, Team.Neutral, entry.model, true));
            }
        }

        soldier.ClearProps();
        Transform root = soldier.root.transform;
        Transform rightBone = soldier.Bone(HumanBodyBones.RightHand);

        // Long guns: the rifle aim, standing still. The gun points where the
        // soldier looks, sights up, the stock's wrist through the right hand.
        soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle);
        Hand right = soldier.HandAt(true);
        Hand left = soldier.HandAt(false);
        Vector3 rifleForward = (soldier.LookTarget() - right.grip).normalized;
        Quaternion rifleHolder = Quaternion.LookRotation(rifleForward, Vector3.ProjectOnPlane(Vector3.up, rifleForward));
        Vector3 rightHandPosition = right.bone.position;
        Quaternion rightHandRotation = right.bone.rotation;
        Vector3 leftHandPosition = left.bone.position;
        Vector3 leftHandOffset = left.grip - leftHandPosition;
        Quaternion leftHandRotation = left.bone.rotation;
        Vector3 leftThumbSide = left.thumbSide;
        log.AppendFormat("  Rifle aim: palms {0:0.00} m apart, palm line {1:0} deg off the look line; right palm faces {2}, right index side {3}, left palm faces {4}\n",
            Vector3.Distance(left.palm, right.palm), Vector3.Angle(left.palm - right.palm, rifleForward),
            Facing(right.normal, root), Facing(right.thumbSide, root), Facing(left.normal, root));

        // Pistols: the pistol aim; the grip in the right hand, pointing where
        // the soldier looks, the slide towards the index finger.
        soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol);
        Hand pistolHand = soldier.HandAt(true);
        Vector3 pistolForward = (soldier.LookTarget() - pistolHand.grip).normalized;
        Quaternion pistolHolder = Quaternion.LookRotation(pistolForward, Vector3.ProjectOnPlane(pistolHand.thumbSide, pistolForward));
        Vector3 forearm = pistolHand.bone.position - soldier.Bone(HumanBodyBones.RightLowerArm).position;
        Vector3 pistolGrip = pistolHand.grip;
        Quaternion pistolHandRotation = pistolHand.bone.rotation;
        Vector3 pistolHandPosition = pistolHand.bone.position;
        log.AppendFormat("  Pistol aim: barrel {0:0} deg off the forearm\n", Vector3.Angle(forearm, pistolForward));

        var hands = new AimHands
        {
            rifleHolder = rifleHolder,
            rifleForward = rifleForward,
            rightGrip = right.grip,
            rightBone = rightHandPosition,
            rightRotation = rightHandRotation,
            leftOffset = leftHandOffset,
            leftRotation = leftHandRotation,
            leftThumb = leftThumbSide,
            pistolHolder = pistolHolder,
            pistolGrip = pistolGrip,
            pistolBone = pistolHandPosition,
            pistolRotation = pistolHandRotation
        };

        // The holster spot is measured here, where both arms are clear of
        // the right side of the waist.
        Transform hipsBone = soldier.Bone(HumanBodyBones.Hips);
        Vector3 holsterHipsPosition = hipsBone.position;
        Quaternion holsterHipsRotation = hipsBone.rotation;
        float beltY = holsterHipsPosition.y - 0.03f;
        float waistSide = soldier.BodyPoints()
            .Where(p => Mathf.Abs(p.y - beltY) < 0.05f && Mathf.Abs(Vector3.Dot(p - holsterHipsPosition, root.forward)) < 0.1f)
            .Select(p => Vector3.Dot(p - holsterHipsPosition, root.right)).DefaultIfEmpty(0.18f).Max();

        // Slung on the back / in the holster: from the plain standing pose.
        soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Kit);
        List<Vector3> body = soldier.BodyPoints();
        Transform chest = soldier.Bone(HumanBodyBones.Chest) ?? soldier.Bone(HumanBodyBones.Spine);
        Transform hips = soldier.Bone(HumanBodyBones.Hips);
        Vector3 forwardFlat = root.forward;
        float backDepth = body.Where(p => Mathf.Abs(p.y - chest.position.y) < 0.08f && Mathf.Abs(Vector3.Dot(p - chest.position, root.right)) < 0.14f)
            .Select(p => Vector3.Dot(p - chest.position, forwardFlat)).DefaultIfEmpty(-0.15f).Min();
        log.AppendFormat("  Body: back {0:0.00} m behind the chest bone, right of the waist {1:0.00} m out\n", -backDepth, waistSide);

        var list = new List<WeaponVisuals.WorldWeapon>(visuals.worldWeapons ?? new WeaponVisuals.WorldWeapon[0]);

        foreach (var want in wanted)
        {
            if (want.model == null)
            {
                log.Append("  missing model for ").Append(want.weapon).Append('\n');
                continue;
            }

            WeaponVisuals.WorldWeapon existing = list.FirstOrDefault(w => w != null && w.weapon == want.weapon && w.team == want.team);

            WeaponVisuals.WeaponModel dress = visuals.Get(want.weapon);
            Shape shape = MeasureGun(Measure(want.model, dress), want.knownForward, log, want.weapon + " " + want.team + " (" + want.model.name + ")");

            if (shape == null || shape.length <= 0.01f)
            {
                continue;
            }

            // A kept fit still gets its grips (bolt, loading point) measured.
            if (existing != null && existing.model == want.model && !refit)
            {
                existing.grips = GunGrips(want.weapon, shape, existing.gripScale * rightBone.lossyScale.x, hands, log, want.weapon + " " + want.team);
                log.Append("  ").Append(want.weapon).Append(' ').Append(want.team).Append(": kept\n");
                continue;
            }

            if (existing == null)
            {
                existing = new WeaponVisuals.WorldWeapon { weapon = want.weapon, team = want.team };
                list.Add(existing);
            }

            float scale = TargetLength(want.weapon, want.team) / shape.length;
            existing.model = want.model;
            existing.stow = true;
            Vector3 holderCentre = new Vector3(shape.centreX, (shape.held.Min(p => p.y) + shape.held.Max(p => p.y)) * 0.5f, shape.buttZ + shape.length * 0.5f);

            if (WeaponProfiles.IsPistol(want.weapon))
            {
                existing.stance = HeldStance.Pistol;
                Vector3 handle = PistolHandle(shape);
                Quaternion rotation = pistolHolder * shape.toHolder;
                Vector3 position = pistolGrip - pistolHolder * (handle * scale);
                RelativeToHand(pistolHandPosition, pistolHandRotation, rightBone, position, rotation, scale,
                    out existing.gripPosition, out existing.gripEuler, out existing.gripScale);
                existing.grips = GunGrips(want.weapon, shape, scale, hands, log, want.weapon + " " + want.team);
                existing.leftHand = false;
                existing.leftHandOnlyAiming = false;

                // Holstered on the belt at the right of the waist: muzzle
                // down, slide forward, flat against the side.
                float halfThick = (shape.held.Max(p => p.x) - shape.held.Min(p => p.x)) * 0.5f * scale;
                Quaternion holster = Quaternion.LookRotation(Vector3.down, forwardFlat);
                Vector3 holsterCentre = holsterHipsPosition + root.right * (waistSide + halfThick + 0.005f) + Vector3.down * 0.03f;
                existing.stowBone = HumanBodyBones.Hips;
                RelativeToHand(holsterHipsPosition, holsterHipsRotation, hips, holsterCentre - holster * (holderCentre * scale), holster * shape.toHolder, scale,
                    out existing.stowPosition, out existing.stowEuler, out existing.stowScale);
                log.AppendFormat("  {0} {1}: pistol grip, scale {2:0.000}\n", want.weapon, want.team, scale);
                continue;
            }

            existing.stance = HeldStance.Rifle;
            float halfBand = 0.02f / scale;
            Vector3 wrist = HasPistolGrip(want.weapon) && PistolGrip(shape, scale, out Vector3 pistolGripCentre)
                ? pistolGripCentre
                : Section(shape, shape.buttZ + WristFromButt(want.weapon) / scale, halfBand);
            Vector3 foreEnd = Section(shape, wrist.z + ForeEndFromWrist(want.weapon) / scale, halfBand);
            Quaternion modelRotation = rifleHolder * shape.toHolder;
            Vector3 modelPosition = right.grip - rifleHolder * (wrist * scale);
            RelativeToHand(rightHandPosition, rightHandRotation, rightBone, modelPosition, modelRotation, scale,
                out existing.gripPosition, out existing.gripEuler, out existing.gripScale);
            existing.grips = GunGrips(want.weapon, shape, scale, hands, log, want.weapon + " " + want.team);

            // Left hand under the fore-end, index towards the muzzle.
            Vector3 foreEndWorld = modelPosition + rifleHolder * (foreEnd * scale);
            Quaternion turn = Quaternion.FromToRotation(leftThumbSide, rifleForward);
            Vector3 boneTarget = foreEndWorld - turn * leftHandOffset;
            Quaternion boneRotation = turn * leftHandRotation;
            existing.leftHand = true;
            existing.leftHandOnlyAiming = false;
            existing.leftHandPosition = Quaternion.Inverse(modelRotation) * (boneTarget - modelPosition) / scale;
            existing.leftHandEuler = (Quaternion.Inverse(modelRotation) * boneRotation).eulerAngles;

            // Slung across the back: stock up by the right shoulder, barrel
            // pointing down to the left hip.
            Vector3 barrel = Quaternion.AngleAxis(-35f, forwardFlat) * Vector3.down;
            // Sights on the upper side; the MG 08/15 the other way up, or its drum is in his back.
            Quaternion sling = Quaternion.LookRotation(barrel, Vector3.Cross(barrel, forwardFlat) * (want.weapon == WeaponId.Mg08 ? -1f : 1f));
            Vector3 slingCentre = chest.position + forwardFlat * (backDepth - 0.07f) + Vector3.down * 0.12f;
            existing.stowBone = chest == soldier.Bone(HumanBodyBones.Chest) ? HumanBodyBones.Chest : HumanBodyBones.Spine;
            Relative(chest, slingCentre - sling * (holderCentre * scale), sling * shape.toHolder, scale,
                out existing.stowPosition, out existing.stowEuler, out existing.stowScale);

            log.AppendFormat("  {0} {1}: fitted, scale {2:0.000}; left hand moved {3:0.00} m and turned {4:0} deg from the clip\n",
                want.weapon, want.team, scale, Vector3.Distance(boneTarget, leftHandPosition), Quaternion.Angle(Quaternion.identity, turn));
        }

        visuals.worldWeapons = list.ToArray();
        return hands;
    }

    // A placement relative to a hand bone as it was in the fitting pose.
    private static void RelativeToHand(Vector3 handPosition, Quaternion handRotation, Transform handBone, Vector3 position, Quaternion rotation, float scale,
        out Vector3 localPosition, out Vector3 localEuler, out float localScale)
    {
        Vector3 lossy = handBone.lossyScale;
        localPosition = Vector3.Scale(Quaternion.Inverse(handRotation) * (position - handPosition), new Vector3(1f / lossy.x, 1f / lossy.y, 1f / lossy.z));
        localEuler = (Quaternion.Inverse(handRotation) * rotation).eulerAngles;
        localScale = scale / lossy.x;
    }

    private static string Facing(Vector3 direction, Transform root)
    {
        float right = Vector3.Dot(direction, root.right);
        float up = Vector3.Dot(direction, Vector3.up);
        float forward = Vector3.Dot(direction, root.forward);
        return string.Format("right {0:0.0} up {1:0.0} fwd {2:0.0}", right, up, forward);
    }

    // ---------------------------------------------------------------- items

    private static void FitItems(WeaponVisuals visuals, Soldier soldier, bool refit, StringBuilder log)
    {
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        FortificationVisuals forts = AssetDatabase.LoadAssetAtPath<FortificationVisuals>(FortificationsPath);
        GameObject Prefab(string path) => OrFinished(Ww1 + path);

        var wanted = new List<(string id, GameObject model, HeldStance stance, float length)>();

        foreach (GrenadeType type in System.Enum.GetValues(typeof(GrenadeType)))
        {
            wanted.Add((WeaponVisuals.GrenadeItemId(type), grenades != null ? grenades.GetGrenadeModel(type) : null, HeldStance.Grenade, 0f));
        }

        wanted.Add(("Shovel", visuals.shovel, HeldStance.Tool, 0.75f));
        wanted.Add(("Axe", Equipment("Axe"), HeldStance.Tool, 0.7f));
        wanted.Add(("Pickaxe", Prefab("Weapons/Wep_Melee_Pickaxe_01.prefab"), HeldStance.Tool, 0.8f));
        wanted.Add(("Raider Club", Equipment("RaiderClub"), HeldStance.Tool, 0.66f));
        wanted.Add((WeaponVisuals.AlliedSword, SwordThing(true, false), HeldStance.Tool, 0f));
        wanted.Add((WeaponVisuals.CentralSword, SwordThing(false, false), HeldStance.Tool, 0f));
        wanted.Add(("FlareGun", Equipment("FlarePistol"), HeldStance.Pistol, 0.2f));
        wanted.Add(("Whistle", Equipment("Whistle"), HeldStance.Grenade, 0f));
        wanted.Add(("Morphine", Equipment("Morphine"), HeldStance.Grenade, 0f));
        wanted.Add((WeaponVisuals.Periscope, Gadget(WeaponVisuals.Periscope), HeldStance.Tool, 0f));
        wanted.Add((WeaponVisuals.AlliedPouch, AmmoPouch(true), HeldStance.Grenade, 0.112f));
        wanted.Add((WeaponVisuals.CentralPouch, AmmoPouch(false), HeldStance.Grenade, 0.102f));
        // The deployed boxes, carried smaller; bandages are only ever carried.
        wanted.Add(("AmmoCrate", Equipment("AmmoBox_Shut"), HeldStance.Kit, 0.4f));
        wanted.Add(("MedicalKit", Equipment("MedBox_Shut"), HeldStance.Kit, 0.4f));
        wanted.Add(("Toolbox", Equipment("Toolbox"), HeldStance.Kit, 0.42f));
        wanted.Add((WeaponVisuals.Satchel, Equipment("GrenadeSatchel"), HeldStance.Kit, 0.3f));
        wanted.Add(("Mortar", CarriedMortar(false), HeldStance.Kit, 0.46f));
        wanted.Add(("Bandages", Equipment("Bandage"), HeldStance.Grenade, 0.1f));
        // The medic's own dressing, with the red cross; each side's binoculars.
        wanted.Add((MedicDressing, Equipment("Dressing"), HeldStance.Grenade, 0.17f));
        wanted.Add(("Binoculars.Allied", Equipment("Glasses_Eng"), HeldStance.Grenade, 0.17f));
        wanted.Add(("Binoculars.Central", Equipment("Glasses_Ger"), HeldStance.Grenade, 0.17f));

        soldier.ClearProps();
        Transform rightBone = soldier.Bone(HumanBodyBones.RightHand);

        // The hand frame does not depend on the pose (the knuckles are fixed
        // to the hand), so one pose does for every carried item; the pistol
        // aim pose is used for the flare pistol to point it.
        soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool);
        Hand hand = soldier.HandAt(true);
        Vector3 handPosition = hand.bone.position;
        Quaternion handRotation = hand.bone.rotation;
        Hand otherHand = soldier.HandAt(false);
        Quaternion otherTurn = Quaternion.Inverse(Quaternion.LookRotation(otherHand.thumbSide, otherHand.fingers));
        Vector3 otherPalm = otherTurn * (otherHand.palm - otherHand.bone.position);
        Quaternion otherRotation = otherTurn * otherHand.bone.rotation;

        soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol);
        Hand aimHand = soldier.HandAt(true);
        Vector3 aimForward = (soldier.LookTarget() - aimHand.grip).normalized;
        Quaternion aimHolder = Quaternion.LookRotation(aimForward, Vector3.ProjectOnPlane(aimHand.thumbSide, aimForward));
        Vector3 aimHandPosition = aimHand.bone.position;
        Quaternion aimHandRotation = aimHand.bone.rotation;

        var list = new List<WeaponVisuals.WorldItem>(visuals.worldItems ?? new WeaponVisuals.WorldItem[0]);

        foreach (WeaponVisuals.WorldItem dropped in list.Where(w => w == null || !wanted.Any(x => x.id == w.id)).ToList())
        {
            log.Append("  dropped item entry ").Append(dropped != null ? dropped.id : "(empty)").Append('\n');
            list.Remove(dropped);
        }

        foreach (var want in wanted)
        {
            if (want.model == null)
            {
                log.Append("  missing model for ").Append(want.id).Append('\n');
                continue;
            }

            WeaponVisuals.WorldItem existing = list.FirstOrDefault(w => w != null && w.id == want.id);

            if (existing != null && existing.model == want.model && !refit)
            {
                log.Append("  ").Append(want.id).Append(": kept\n");
                continue;
            }

            List<Vector3> points = Measure(want.model, null);

            if (points.Count == 0)
            {
                continue;
            }

            if (existing == null)
            {
                existing = new WeaponVisuals.WorldItem { id = want.id };
                list.Add(existing);
            }

            existing.model = want.model;
            existing.stance = want.stance;
            Vector3 position;
            Quaternion rotation;
            float scale;
            string how;

            if (want.stance == HeldStance.Pistol)
            {
                // The flare pistol is our own: barrel +z, the butt here.
                scale = 1f;
                rotation = aimHolder;
                position = aimHand.grip - aimHolder * new Vector3(0f, -0.036f, -0.036f);
                RelativeToHand(aimHandPosition, aimHandRotation, rightBone, position, rotation, scale,
                    out existing.gripPosition, out existing.gripEuler, out existing.gripScale);
                log.AppendFormat("  {0}: pistol grip, scale {1:0.000}\n", want.id, scale);
                continue;
            }

            Vector3 min = points.Aggregate(Vector3.Min);
            Vector3 max = points.Aggregate(Vector3.Max);
            Vector3 size = max - min;

            if (existing.OneHanded)
            {
                // The sword is our own: its grip at 0, the bow before his knuckles.
                scale = 1f;
                rotation = Quaternion.LookRotation(hand.thumbSide, -hand.fingers);
                position = hand.grip;
                how = "by the grip";
                HangSword(existing, want.id == WeaponVisuals.AlliedSword, log);
            }
            else if (want.id == WeaponVisuals.Periscope)
            {
                scale = 1f; // our own, as large as it was
                how = FitPeriscope(existing, hand, otherPalm, otherRotation, out position, out rotation);
            }
            else if (want.id.StartsWith("Binoculars."))
            {
                scale = want.length / size.z;
                how = FitBinoculars(existing, min, max, scale, hand, otherPalm, otherRotation, out position, out rotation);
            }
            else if (want.id == "Whistle" || want.id == "Morphine")
            {
                scale = 1.3f;
                how = FitSmall(existing, min, max, scale, hand, out position, out rotation);
            }
            else if (want.id == MedicDressing)
            {
                // By one long edge, the fingers behind it.
                scale = want.length / size.z;
                rotation = Quaternion.LookRotation(hand.thumbSide, -hand.fingers);
                position = hand.palm + hand.normal * 0.01f - rotation * (new Vector3(max.x - 0.003f, 0.004f, (min.z + max.z) * 0.5f) * scale);
                how = "by its edge";
            }
            else if (want.id == WeaponVisuals.AlliedPouch || want.id == WeaponVisuals.CentralPouch)
            {
                scale = want.length / size.x;
                how = FitPouch(min, max, scale, hand, out position, out rotation);
            }
            else if (want.id == "Mortar")
            {
                // By the bar at the edge of its plate, the tube away from his leg.
                scale = want.length / size.x;
                rotation = Quaternion.LookRotation(hand.thumbSide, -hand.fingers) * Quaternion.Inverse(Quaternion.LookRotation(Vector3.right, Vector3.up));
                position = hand.grip + hand.fingers * 0.012f - rotation * (MortarBar * scale);
                how = "by the bar of its plate";
            }
            else if (want.stance == HeldStance.Kit)
            {
                // Hanging from the hand by a handle along its top, long side
                // along the knuckles.
                Vector3 longAxis = size.x >= size.z ? Vector3.right : Vector3.forward;
                scale = want.length / Mathf.Max(size.x, size.z);
                rotation = Quaternion.LookRotation(hand.thumbSide, -hand.fingers) * Quaternion.Inverse(Quaternion.LookRotation(longAxis, Vector3.up));
                Vector3 topCentre = new Vector3((min.x + max.x) * 0.5f, max.y, (min.z + max.z) * 0.5f);
                float depth = (longAxis == Vector3.right ? size.z : size.x) * scale;

                // Held out from the leg: the crate's inner side at the hand.
                position = hand.grip + hand.fingers * 0.03f - hand.normal * (depth * 0.5f + 0.01f) - rotation * (topCentre * scale);
                how = "carried by the handle";
            }
            else
            {
                ItemShape shape = MeasureItem(points);
                bool round = want.stance == HeldStance.Grenade && want.id != BundleItem && (shape.length < shape.width * 2.5f || want.id == "Grenade.Flare");
                float length = want.length > 0f ? want.length : round ? (shape.length < shape.width * 1.4f ? 0.095f : 0.13f) : 0.36f;
                scale = length / shape.length;

                if (round)
                {
                    // Fuze up (towards the thumb): the fuze end, with its
                    // lever, ring and pin, is the more detailed one. The
                    // widest end is no guide (the Mills bomb came out upside
                    // down by it).
                    int along = shape.along;
                    float band = shape.length * 0.2f;
                    int high = points.Count(p => p[along] > max[along] - band);
                    int low = points.Count(p => p[along] < min[along] + band);
                    shape.axis = Vector3.zero;
                    shape.axis[along] = high >= low || want.id == GasItem ? 1f : -1f; // (ours stands on its foot, which has as many corners as its fuze)

                    // In the palm, the fingers round it.
                    rotation = Quaternion.LookRotation(hand.thumbSide, -hand.fingers) * Quaternion.Inverse(Quaternion.LookRotation(shape.axis, shape.side));

                    Vector3 centre = (min + max) * 0.5f;
                    position = hand.palm + hand.normal * (shape.width * scale * 0.5f + 0.008f) - rotation * (centre * scale);
                    how = "in the palm";
                }
                else
                {
                    // Shaft through the fist, head past the thumb, the axe's
                    // edge (or the shovel's blade) leading.
                    rotation = Quaternion.LookRotation(hand.thumbSide, hand.fingers) * Quaternion.Inverse(Quaternion.LookRotation(shape.axis, shape.side));
                    float gripAt = want.stance == HeldStance.Grenade ? 0.15f : want.id == "Raider Club" ? 0.19f : 0.3f; // the club: on its leather
                    position = hand.grip - rotation * (shape.ShaftPoint(shape.length * gripAt) * scale);
                    how = "by the shaft";
                }
            }

            RelativeToHand(handPosition, handRotation, rightBone, position, rotation, scale,
                out existing.gripPosition, out existing.gripEuler, out existing.gripScale);
            log.AppendFormat("  {0}: {1}, scale {2:0.000}\n", want.id, how, scale);
        }

        visuals.worldItems = list.ToArray();
        ItemGrips(visuals, Quaternion.Inverse(handRotation) * (hand.grip - handPosition), Quaternion.Inverse(aimHandRotation) * (aimHand.grip - aimHandPosition), rightBone.lossyScale.x, log);

        foreach (WeaponVisuals.WorldItem item in visuals.worldItems)
        {
            if (item.id == WeaponVisuals.AlliedPouch || item.id == WeaponVisuals.CentralPouch) HoldPouch(item, hand, handPosition, handRotation);
        }
    }

    // ---------------------------------------------------------------- previews and QA

    private sealed class Loadout
    {
        public WeaponVisuals.WorldWeapon primary;
        public Dictionary<int, WeaponVisuals.WorldItem> items = new Dictionary<int, WeaponVisuals.WorldItem>();
    }

    private static void Carry(WeaponVisuals visuals, Soldier soldier, Loadout loadout)
    {
        GameObject model = soldier.driver.SetPrimary(loadout.primary);

        if (model != null)
        {
            WeaponVisuals.WeaponModel dress = visuals.Get(loadout.primary.weapon);

            if (dress != null && dress.model == loadout.primary.model)
            {
                WeaponVisuals.Dress(model, dress);
            }
        }

        for (int slot = 2; slot <= 4; slot++)
        {
            soldier.driver.SetItem(slot, loadout.items.TryGetValue(slot, out WeaponVisuals.WorldItem item) ? item : null);
        }
    }

    // Distance from a point to the prop's surface (its triangles, LOD0).
    private static float Gap(Vector3 point, GameObject prop)
    {
        if (prop == null)
        {
            return -1f;
        }

        LODGroup lod = prop.GetComponentInChildren<LODGroup>();
        HashSet<Renderer> lod0 = lod != null && lod.lodCount > 0
            ? new HashSet<Renderer>(lod.GetLODs()[0].renderers.Where(r => r != null))
            : null;
        float best = float.MaxValue;

        foreach (MeshFilter filter in prop.GetComponentsInChildren<MeshFilter>(false))
        {
            if (filter.sharedMesh == null || (lod0 != null && !lod0.Contains(filter.GetComponent<Renderer>())))
            {
                continue;
            }

            Matrix4x4 toWorld = filter.transform.localToWorldMatrix;
            Vector3[] vertices = filter.sharedMesh.vertices.Select(v => toWorld.MultiplyPoint3x4(v)).ToArray();
            int[] triangles = filter.sharedMesh.triangles;

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                Vector3 closest = ClosestOnTriangle(point, vertices[triangles[i]], vertices[triangles[i + 1]], vertices[triangles[i + 2]]);
                best = Mathf.Min(best, Vector3.Distance(point, closest));
            }
        }

        return best == float.MaxValue ? -1f : best;
    }

    // Ericson, Real-Time Collision Detection 5.1.5.
    private static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a, ap = p - a;
        float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
        if (d1 <= 0f && d2 <= 0f) return a;

        Vector3 bp = p - b;
        float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
        if (d3 >= 0f && d4 <= d3) return b;

        float vc = d1 * d4 - d3 * d2;
        if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));

        Vector3 cp = p - c;
        float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
        if (d6 >= 0f && d5 <= d6) return c;

        float vb = d5 * d2 - d1 * d6;
        if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));

        float va = d3 * d6 - d5 * d4;
        if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));

        float denom = 1f / (va + vb + vc);
        return a + ab * (vb * denom) + ac * (vc * denom);
    }

    private static void Previews(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        string folder = Path.GetFullPath("Builds/soldier-shots");
        Directory.CreateDirectory(folder);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };

        // Edit-mode renders can skin with the bones of an earlier update;
        // make them use the pose as it is now.
        foreach (SkinnedMeshRenderer skin in soldier.root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            skin.forceMatrixRecalculationPerRender = true;
        }

        var player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerController>();
        float walk = player.walkSpeed, sprint = player.sprintSpeed, crouchWalk = walk * player.crouchSpeedMultiplier;
        Transform root = soldier.root.transform;

        WeaponVisuals.WorldWeapon rifle = visuals.GetWorld(WeaponId.BoltAction, Team.AlliedPowers);
        WeaponVisuals.WorldWeapon pistol = visuals.worldWeapons.FirstOrDefault(w => w != null && w.weapon == WeaponId.Pistol);
        WeaponVisuals.WorldItem Item(string id) => visuals.GetItem(id);
        Loadout Kit(WeaponVisuals.WorldWeapon primary, WeaponVisuals.WorldItem grenade, WeaponVisuals.WorldItem equipment)
        {
            var loadout = new Loadout { primary = primary };
            loadout.items[2] = grenade;
            loadout.items[3] = Item("Shovel");
            loadout.items[4] = equipment;
            return loadout;
        }

        Loadout rifleman = Kit(rifle, Item(WeaponVisuals.GrenadeItemId(GrenadeType.Frag)), Item("AmmoCrate"));
        Carry(visuals, soldier, rifleman);

        (Vector3, Vector3) Front() => (new Vector3(1.9f, 1.4f, 2.6f), new Vector3(0f, 0.95f, 0f));
        (Vector3, Vector3) Side() => (new Vector3(2.8f, 1.3f, 0.2f), new Vector3(0f, 1f, 0.2f));
        (Vector3, Vector3) Back() => (new Vector3(-1.3f, 1.6f, -2.5f), new Vector3(0f, 1.05f, 0f));
        (Vector3, Vector3) Near(Vector3 target, Vector3 from) => (target + from, target);
        Vector3 Hands()
        {
            Hand r = soldier.HandAt(true), l = soldier.HandAt(false);
            return (r.grip + l.grip) * 0.5f;
        }

        // ---- the rifleman's poses
        var poses = new (string name, System.Action pose, System.Func<(Vector3, Vector3)> view)[]
        {
            ("idle", () => soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("walk", () => soldier.Pose(new Vector2(0f, walk), false, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("sprint", () => soldier.Pose(new Vector2(0f, sprint), false, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("strafe right", () => soldier.Pose(new Vector2(walk, 0f), false, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("aim", () => soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("aim, look down 30", () => soldier.Pose(Vector2.zero, true, 0f, 30f, null, 0f, HeldStance.Rifle), Front),
            ("aim, look up 30", () => soldier.Pose(Vector2.zero, true, 0f, -30f, null, 0f, HeldStance.Rifle), Front),
            ("fire", () => soldier.Pose(Vector2.zero, true, 0f, 0f, "Shoot", 0.12f, HeldStance.Rifle), Front),
            ("crouch", () => soldier.Pose(Vector2.zero, false, 1f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("crouch walk", () => soldier.Pose(new Vector2(0f, crouchWalk), false, 1f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("crouch aim", () => soldier.Pose(Vector2.zero, true, 1f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("reload", () => soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Rifle, 1, HeldAction.Reload, 0.45f, 1, true), Front),
            ("walk back left", () => soldier.Pose(new Vector2(-walk, -walk) * 0.7071f, false, 0f, 0f, null, 0f, HeldStance.Rifle), Front),
            ("aim, side view", () => soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Rifle), Side),
            ("crouch aim, look down 30", () => soldier.Pose(Vector2.zero, true, 1f, 30f, null, 0f, HeldStance.Rifle), Front),
            ("sprint, side view", () => soldier.Pose(new Vector2(0f, sprint), false, 0f, 0f, null, 0f, HeldStance.Rifle), Side),
        };

        Transform hips = soldier.Bone(HumanBodyBones.Hips);

        foreach (int i in new[] { 0, 4, 8, 10 })
        {
            poses[i].pose();
            log.AppendFormat("  hips at {0:0.000} m: {1}\n", hips.position.y, poses[i].name);
        }

        Sheet(folder, "soldier-poses", 4, poses.Select(p => (p.pose, p.view)).ToArray());
        log.Append("  soldier-poses.png: ").Append(string.Join(" | ", poses.Select(p => p.name))).Append('\n');

        // ---- every class weapon: aim and carry, with the hand gaps measured
        log.Append("  Hand QA (m from the grip centre to the nearest weapon surface; floating > 0.05):\n");
        var weaponShots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        var handShots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        var weaponNames = new List<string>();

        foreach (WeaponVisuals.WorldWeapon weapon in visuals.worldWeapons.Where(w => w != null && w.model != null))
        {
            Loadout loadout = Kit(weapon, null, null);
            HeldStance stance = weapon.stance;
            string label = weapon.weapon + (weapon.team != Team.Neutral ? " " + weapon.team : "");
            weaponNames.Add(label);

            System.Action aim = () => { Carry(visuals, soldier, loadout); soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, stance); };
            System.Action carry = () => { Carry(visuals, soldier, loadout); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, stance); };
            System.Action walking = () => { Carry(visuals, soldier, loadout); soldier.Pose(new Vector2(0f, walk), false, 0f, 0f, null, 0f, stance); };

            weaponShots.Add((aim, () => Near(Hands(), root.right * 1.1f + Vector3.up * 0.15f + root.forward * 0.5f)));
            weaponShots.Add((carry, () => Near(Hands(), root.right * 0.7f + Vector3.up * 0.2f + root.forward * 1.1f)));
            handShots.Add((aim, () => Near(soldier.HandAt(true).grip, root.right * 0.42f + Vector3.up * 0.08f + root.forward * 0.12f)));
            handShots.Add((aim, () => Near(stance == HeldStance.Rifle ? soldier.HandAt(false).grip : soldier.HandAt(true).grip,
                -root.right * 0.4f + Vector3.down * 0.12f + root.forward * 0.25f)));

            foreach (var (pose, name) in new[] { (aim, "aim"), (carry, "carry"), (walking, "walk") })
            {
                pose();
                GameObject held = soldier.driver.HeldInstance(1);
                string leftPart = "";

                if (soldier.driver.LeftHandTarget(out Vector3 target))
                {
                    leftPart = string.Format(", left {0:0.000} (IK miss {1:0.000})", Gap(soldier.HandAt(false).grip, held),
                        Vector3.Distance(target, soldier.Bone(HumanBodyBones.LeftHand).position));
                }

                log.AppendFormat("    {0,-26} {1,-6} right {2:0.000}{3}\n", label, name, Gap(soldier.HandAt(true).grip, held), leftPart);
            }
        }

        Sheet(folder, "soldier-weapons", 4, weaponShots.ToArray());
        Sheet(folder, "soldier-hands", 4, handShots.ToArray());
        log.Append("  soldier-weapons.png (aim, carry per weapon) and soldier-hands.png (right hand, left hand per weapon): ")
            .Append(string.Join(" | ", weaponNames)).Append('\n');

        // ---- the pistol, items and stowed weapons
        Loadout pistolman = Kit(pistol, Item(WeaponVisuals.GrenadeItemId(GrenadeType.Stick)), Item("FlareGun"));
        var itemShots = new List<(string name, System.Action pose, System.Func<(Vector3, Vector3)> view)>
        {
            ("pistol idle", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol); }, Front),
            ("pistol walk", () => { Carry(visuals, soldier, pistolman); soldier.Pose(new Vector2(0f, walk), false, 0f, 0f, null, 0f, HeldStance.Pistol); }, Front),
            ("pistol aim", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol); }, Front),
            ("pistol aim, side", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol); }, Side),
            ("pistol fire", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 0f, 0f, "PistolShoot", 0.1f, HeldStance.Pistol); }, Front),
            ("pistol reload", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol, 1, HeldAction.Reload, 0.45f); }, Front),
            ("pistol crouch aim", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 1f, 0f, null, 0f, HeldStance.Pistol); }, Front),
            ("stick grenade, pistol holstered", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Grenade, 2); }, Front),
            ("frag grenade, rifle slung", () => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Grenade, 2); }, Front),
            ("throw", () => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, "Throw", 0.4f, HeldStance.Grenade, 2); }, Front),
            ("shovel, rifle on back", () => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3); }, Back),
            ("shovel walk", () => { Carry(visuals, soldier, rifleman); soldier.Pose(new Vector2(0f, walk), false, 0f, 0f, null, 0f, HeldStance.Tool, 3); }, Front),
            ("shovel swing", () => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3, HeldAction.Swing, 0.4f); }, Front),
            ("ammo crate", () => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Kit, 4); }, Front),
            ("flare pistol aim", () => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, true, 0f, 0f, null, 0f, HeldStance.Pistol, 4); }, Front),
            ("smoke grenade", () => { Carry(visuals, soldier, Kit(rifle, Item(WeaponVisuals.GrenadeItemId(GrenadeType.Smoke)), null)); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Grenade, 2); }, Front),
        };

        foreach (WeaponId slung in new[] { WeaponId.Lmg, WeaponId.ScopedBoltAction })
        {
            Loadout loadout = Kit(visuals.GetWorld(slung, Team.Neutral), null, null);
            itemShots.Add((slung + " slung", () => { Carry(visuals, soldier, loadout); soldier.Pose(new Vector2(0f, walk), false, 0f, 0f, null, 0f, HeldStance.Tool, 3); }, Back));
        }

        Loadout central = Kit(visuals.GetWorld(WeaponId.BoltAction, Team.CentralPowers), null, null);
        itemShots.Add(("Gewehr slung, side", () => { Carry(visuals, soldier, central); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3); },
            () => (new Vector3(-2.6f, 1.4f, -0.6f), new Vector3(0f, 1.1f, 0f))));

        foreach (string id in new[] { "Axe", "Pickaxe", "MedicalKit", "Toolbox", "Bandages", MedicDressing })
        {
            WeaponVisuals.WorldItem item = Item(id);
            HeldStance stance = item != null ? item.stance : HeldStance.Kit;
            Loadout loadout = Kit(rifle, null, item);
            itemShots.Add((id.ToLowerInvariant(), () => { Carry(visuals, soldier, loadout); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, stance, 4); }, Front));
        }

        // Binoculars down, then at the eyes: from the front, the side, and
        // looking up and crouched.
        foreach (string id in new[] { "Binoculars.Allied", "Binoculars.Central" })
        {
            Loadout loadout = Kit(rifle, null, Item(id));
            System.Action Look(bool up, float crouch, float pitch) => () => { Carry(visuals, soldier, loadout); soldier.Pose(Vector2.zero, up, crouch, pitch, null, 0f, HeldStance.Grenade, 4); };
            (Vector3, Vector3) Face() => Near(soldier.Bone(HumanBodyBones.Head).position, root.forward * 1.1f + root.right * 0.7f + Vector3.up * 0.1f);
            (Vector3, Vector3) Cheek() => Near(soldier.Bone(HumanBodyBones.Head).position, root.right * 1.3f + root.forward * 0.15f);
            itemShots.Add((id + " down", Look(false, 0f, 0f), Front));
            itemShots.Add((id + " up", Look(true, 0f, 0f), Face));
            itemShots.Add((id + " up, side", Look(true, 0f, 0f), Cheek));
            itemShots.Add((id + " crouched, looking up", Look(true, 1f, -20f), Front));
        }

        Sheet(folder, "soldier-items", 4, itemShots.Select(s => (s.pose, s.view)).ToArray());
        log.Append("  soldier-items.png: ").Append(string.Join(" | ", itemShots.Select(s => s.name))).Append('\n');

        // Close-ups of each item in the hand, gaps logged.
        var itemHandShots = new List<(System.Action, System.Func<(Vector3, Vector3)>)>();
        var itemHandNames = new List<string>();

        foreach (WeaponVisuals.WorldItem item in visuals.worldItems.Where(w => w != null && w.model != null))
        {
            int slot = item.id.StartsWith("Grenade.") ? 2 : item.id == "Shovel" ? 3 : 4;
            Loadout loadout = Kit(rifle, null, null);
            loadout.items[slot] = item;
            HeldStance stance = item.stance;
            System.Action pose = () => { Carry(visuals, soldier, loadout); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, stance, slot); };
            pose();
            log.AppendFormat("    {0,-26} carry  right {1:0.000}\n", item.id, Gap(soldier.HandAt(true).grip, soldier.driver.HeldInstance(slot)));
            itemHandShots.Add((pose, () => Near(soldier.HandAt(true).grip, root.right * 0.45f + Vector3.up * 0.1f + root.forward * 0.35f)));
            itemHandNames.Add(item.id);
        }

        // Stowed weapons, close.
        itemHandShots.Add((() => { Carry(visuals, soldier, rifleman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3); },
            () => Near(soldier.Bone(HumanBodyBones.Chest).position, -root.forward * 1.2f + root.right * 0.5f + Vector3.up * 0.2f)));
        itemHandShots.Add((() => { Carry(visuals, soldier, pistolman); soldier.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Tool, 3); },
            () => Near(soldier.Bone(HumanBodyBones.Hips).position, root.right * 0.8f + root.forward * 0.4f + Vector3.up * 0.1f)));
        itemHandNames.Add("rifle slung");
        itemHandNames.Add("pistol holstered");

        Sheet(folder, "soldier-item-hands", 4, itemHandShots.ToArray());
        log.Append("  soldier-item-hands.png: ").Append(string.Join(" | ", itemHandNames)).Append('\n');

        soldier.ClearProps();
        Object.DestroyImmediate(ground);
    }

    private static Color sheetBack = new Color(0.62f, 0.68f, 0.72f);

    private static void Sheet(string folder, string name, int columns, (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[] shots, int width = 420, int height = 520)
    {
        int rows = Mathf.CeilToInt(shots.Length / (float)columns);
        var sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
        var go = new GameObject("ShotCamera");
        Camera cam = go.AddComponent<Camera>();
        cam.fieldOfView = 40f;
        cam.nearClipPlane = 0.02f;
        cam.farClipPlane = 50f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = sheetBack;
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;

        for (int i = 0; i < shots.Length; i++)
        {
            shots[i].pose();
            var view = shots[i].view();
            go.transform.position = view.position;
            go.transform.LookAt(view.target);
            cam.Render();
            RenderTexture.active = rt;
            int column = i % columns, row = rows - 1 - i / columns;
            sheet.ReadPixels(new Rect(0, 0, width, height), column * width, row * height);
        }

        sheet.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(sheet);
        Object.DestroyImmediate(go);
    }
}
