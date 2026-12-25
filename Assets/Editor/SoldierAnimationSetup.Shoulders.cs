using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The butts of the long guns against his shoulder and not in it (the user saw it): felt out on
// his own body, what an elite wears too, how far the end of every stock is inside him, at the
// hip and aimed; SoldierAnimationDriver.SeatGun holds the gun that much further out
// (WeaponVisuals.WorldWeapon.shoulder). Batch ShouldersFromCommandLine measures all of them anew
// and renders shoulders.png: a gun a column, before and after, aimed and at the hip. Nothing
// else is touched.
public static partial class SoldierAnimationSetup
{
    private const float ShoulderGap = 0.002f;
    private static readonly Vector2 ShoulderMost = new Vector2(0.17f, 0.115f);

    private static readonly (string name, bool aim, Vector2 move, float crouch, float pitch)[] ShoulderPoses =
    {
        ("hip", false, Vector2.zero, 0f, 0f), ("walking", false, new Vector2(0f, 2f), 0f, 0f), ("crouched", false, Vector2.zero, 1f, 0f),
        ("aimed", true, Vector2.zero, 0f, 0f), ("up", true, Vector2.zero, 0f, 25f), ("down", true, Vector2.zero, 0f, -25f), ("aimed crouched", true, Vector2.zero, 1f, 0f)
    };

    private static PlayerClass? EliteWith(WeaponId gun, Team team)
    {
        foreach (PlayerClass who in System.Enum.GetValues(typeof(PlayerClass)))
            if (EliteRules.Gun(EliteRules.Get(EliteRules.For(who)), team) == gun) return who;
        return null;
    }

    private static Soldier ShoulderMan(WeaponVisuals visuals, WeaponVisuals.WorldWeapon gun, Vector2 shoulder, AnimatorController controller, Avatar avatar)
    {
        Team team = gun.team == Team.CentralPowers ? gun.team : Team.AlliedPowers;
        PlayerClass? elite = EliteWith(gun.weapon, team);
        if (gun.team == Team.Neutral && elite == null && EliteWith(gun.weapon, Team.CentralPowers) is PlayerClass theirs) (elite, team) = (theirs, Team.CentralPowers);
        Soldier man = Soldier.Spawn(team == Team.AlliedPowers ? AlliedSoldier : CentralSoldier, controller, avatar, new StringBuilder());

        if (elite is PlayerClass who)
        {
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who, 11, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => false);
            SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteRules.For(who), man.driver);
        }

        Vector2 kept = gun.shoulder;
        gun.shoulder = shoulder;
        Carry(visuals, man, new Loadout { primary = gun });
        gun.shoulder = kept;
        return man;
    }

    // His trunk and upper arms as he stands now; not what holds the gun, nor his head at its side.
    private static List<GameObject> Trunk(Soldier man, bool aim)
    {
        var made = new List<GameObject>();
        HumanBodyBones[] not = { HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.Head, HumanBodyBones.LeftUpperArm };
        // Aimed the butt lies in the hollow beside that arm.
        Transform[] off = not.Concat(aim ? new[] { HumanBodyBones.RightUpperArm } : new HumanBodyBones[0]).Select(man.Bone).Where(b => b != null).ToArray();
        bool Off(Transform bone) => bone != null && off.Any(o => bone == o || bone.IsChildOf(o));

        void Solid(Mesh mesh, Transform at)
        {
            var surface = new GameObject("Trunk");
            surface.transform.SetPositionAndRotation(at.position, at.rotation);
            surface.transform.localScale = at.lossyScale;
            surface.AddComponent<MeshCollider>().sharedMesh = mesh;
            made.Add(surface);
        }

        foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.enabled && s.name.Contains("LOD0")))
        {
            var baked = new Mesh();
            skin.BakeMesh(baked, true);
            BoneWeight[] weights = skin.sharedMesh.boneWeights;
            Transform[] bones = skin.bones;
            bool[] gone = weights.Select(w => Off(bones[w.boneIndex0])).ToArray();
            int[] all = baked.triangles;
            baked.triangles = Enumerable.Range(0, all.Length / 3).Where(t => !gone[all[t * 3]] && !gone[all[t * 3 + 1]] && !gone[all[t * 3 + 2]]).SelectMany(t => new[] { all[t * 3], all[t * 3 + 1], all[t * 3 + 2] }).ToArray();
            Solid(baked, skin.transform);
        }

        // His plates; not what swings with the gun's own hand.
        foreach (MeshFilter plate in man.root.GetComponentsInChildren<MeshFilter>())
        {
            if (!plate.name.StartsWith("Elite") || !plate.TryGetComponent(out Renderer drawn) || !drawn.enabled || plate.sharedMesh == null || Off(plate.transform.parent)) continue;
            if (plate.name.Contains("Rack") || plate.name.Contains("Belt") || plate.name.Contains("Holster") || plate.name.Contains("Strap")) continue;
            Solid(plate.sharedMesh, plate.transform);
        }

        Physics.SyncTransforms();
        return made;
    }

    // How far the end of the stock is inside him (m): along the gun when aimed, out from his chest
    // at the hip; below nothing = so much air. A quarter of it may sink into his coat.
    private static float ButtInside(Soldier man, WeaponVisuals.WorldWeapon gun, bool aim)
    {
        GameObject held = man.driver.HeldInstance(1);
        Quaternion frame = gun.grips.Frame(held.transform.rotation);
        Vector3 ahead = frame * Vector3.forward;
        Vector3[] points = held.GetComponentsInChildren<MeshFilter>().Where(m => m.sharedMesh != null && !m.name.EndsWith("_Far") && !m.name.Contains("LOD1") && !m.name.Contains("LOD2") && !m.name.Contains("LOD3"))
            .SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
        float end = points.Min(p => Vector3.Dot(p, ahead));
        Vector3[] butt = points.Where(p => Vector3.Dot(p, ahead) < end + (aim ? 0.012f : 0.12f)).ToArray();
        Vector3 way = aim ? ahead : man.root.transform.forward;
        const float from = 0.3f;
        List<GameObject> trunk = Trunk(man, aim);
        var inside = new List<float>();

        foreach (Vector3 p in butt)
        {
            // In from ahead: what it meets first is his front.
            RaycastHit[] met = Physics.RaycastAll(p + way * from, -way, from + 0.15f);
            if (met.Length > 0) inside.Add(from - met.Min(h => h.distance));
        }

        foreach (GameObject surface in trunk) { Object.DestroyImmediate(surface.GetComponent<MeshCollider>().sharedMesh.name == "" ? surface.GetComponent<MeshCollider>().sharedMesh : null); Object.DestroyImmediate(surface); }
        if (inside.Count < butt.Length / 4) return -1f;
        inside.Sort();
        return inside[(int)(inside.Count * 0.75f)];
    }

    public static void ShouldersFromCommandLine()
    {
        var log = new StringBuilder("[Shoulders] cm the butt is inside him, before -> after; the left hand's miss after\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Camera other in Object.FindObjectsByType<Camera>()) Object.DestroyImmediate(other.gameObject);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);

        float[] Feel(WeaponVisuals.WorldWeapon gun, Vector2 shoulder, out float miss)
        {
            Soldier man = ShoulderMan(visuals, gun, shoulder, controller, avatar);
            miss = 0f;
            var all = new float[ShoulderPoses.Length];

            for (int i = 0; i < all.Length; i++)
            {
                var pose = ShoulderPoses[i];
                man.Pose(pose.move, pose.aim, pose.crouch, pose.pitch, null, 0f, HeldStance.Rifle);
                all[i] = ButtInside(man, gun, pose.aim);
                if (man.driver.LeftHandTarget(out Vector3 wanted)) miss = Mathf.Max(miss, Vector3.Distance(wanted, man.Bone(HumanBodyBones.LeftHand).position));
            }

            Object.DestroyImmediate(man.root);
            return all;
        }

        foreach (WeaponVisuals.WorldWeapon gun in visuals.worldWeapons.Where(w => w.stance == HeldStance.Rifle && w.model != null && w.grips.valid && !w.grips.fromAbove))
        {
            float[] before = Feel(gun, Vector2.zero, out _), after = before;
            float miss = 0f;
            gun.shoulder = Vector2.zero;

            // His arm moves with it: felt again where it is then.
            for (int round = 0; round < 3; round++)
            {
                float hip = after.Take(3).Max(), aim = after.Skip(3).Max();
                gun.shoulder = new Vector2(Mathf.Clamp(gun.shoulder.x + Mathf.Max(hip, -0.03f) + ShoulderGap, 0.001f, ShoulderMost.x), Mathf.Clamp(gun.shoulder.y + Mathf.Max(aim, -0.03f) + ShoulderGap, 0.001f, ShoulderMost.y));
                after = Feel(gun, gun.shoulder, out miss);
            }

            log.AppendFormat("  {0} {1}: {2} | moved {3:0.0}, {4:0.0} | left hand off by {5:0.0}\n", gun.weapon, gun.team,
                string.Join("  ", ShoulderPoses.Select((p, i) => p.name + " " + (before[i] <= -1f ? "free" : (before[i] * 100f).ToString("0.0")) + ">" + (after[i] <= -1f ? "free" : (after[i] * 100f).ToString("0.0")))), gun.shoulder.x * 100f, gun.shoulder.y * 100f, miss * 100f);
        }

        EditorUtility.SetDirty(visuals);
        AssetDatabase.SaveAssets();
        ShoulderPictures(visuals, controller, avatar);
        Debug.Log(log.ToString());
        Finished();
    }

    private static void ShoulderPictures(WeaponVisuals visuals, AnimatorController controller, Avatar avatar)
    {
        (WeaponId gun, Team team)[] some = { (WeaponId.BoltAction, Team.CentralPowers), (WeaponId.SemiAutoRifle, Team.AlliedPowers), (WeaponId.Shotgun, Team.AlliedPowers), (WeaponId.Lmg, Team.AlliedPowers), (WeaponId.Mp18, Team.CentralPowers), (WeaponId.Howell, Team.AlliedPowers), (WeaponId.Mg15, Team.CentralPowers), (WeaponId.TankGewehr, Team.CentralPowers) };
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        foreach ((bool aim, bool after, int view) in new[] { (true, false, 1), (true, true, 1), (true, true, 2), (false, true, 2) })
        foreach ((WeaponId id, Team team) in some)
        {
            WeaponVisuals.WorldWeapon gun = visuals.GetWorld(id, team);
            Soldier man = ShoulderMan(visuals, gun, after ? gun.shoulder : Vector2.zero, controller, avatar);
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            var at = new Vector3(shots.Count * 40f, 0f, shots.Count * 25f);
            bool aimed = aim;
            shots.Add((() => { man.Pose(Vector2.zero, aimed, 0f, 0f, null, 0f, HeldStance.Rifle); man.root.transform.position = at; },
                () => (at + (view == 1 ? new Vector3(1.55f, 1.6f, 0.5f) : new Vector3(-0.75f, 1.65f, 1.6f)), at + new Vector3(0f, 1.38f, view == 1 ? 0.22f : 0.15f))));
        }

        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "shoulders", some.Length, shots.ToArray());
        Sheet("Builds/soldier-shots", "shoulders", some.Length, shots.ToArray());
    }
}
