using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using HeldStance = WeaponVisuals.HeldStance;

// The hands part of Set Up Soldier Animations:
// - HandGrips on every gun and item (right hand, left hand on the fore-end,
//   bolt handle, where rounds go in), from the soldier's own aim pose, for the
//   third-person models and the first-person ones (WeaponVisuals.models and
//   the Player prefab's own rifle)
// - first-person arms: an arms-only copy of each team's soldier
//   (Assets/Prefabs/FirstPerson/FP_Arms_<team>.prefab, mesh in
//   Assets/Data/FirstPerson), where it sits under the camera, and how
//   grenades and equipment are held in first person
// - the throw clip's wind-up and release points (third-person cooking)
// - QA: Builds/soldier-shots/fp-hands.png (first person), fp-outside.png and
//   soldier-actions.png (the same actions seen by others), and in the log how
//   far the first-person arms reach and how far each hand misses its grip
public static partial class SoldierAnimationSetup
{
    private const string ArmsFolder = "Assets/Prefabs/FirstPerson";
    private const string ArmsMeshFolder = "Assets/Data/FirstPerson";
    private const string CentralSoldier = Ww1 + "Characters/Cha_Soldier_Ger_01.prefab";

    // The soldier's hands in the rifle and pistol aim poses (world), the
    // source of every grip's hand offsets.
    private sealed class AimHands
    {
        public Quaternion rifleHolder;
        public Vector3 rifleForward;
        public Vector3 rightGrip, rightBone;
        public Quaternion rightRotation;
        public Vector3 leftOffset; // left grip minus left hand bone
        public Quaternion leftRotation;
        public Vector3 leftThumb;
        public Quaternion pistolHolder;
        public Vector3 pistolGrip, pistolBone;
        public Quaternion pistolRotation;
    }

    // ---------------------------------------------------------------- grips

    // Grips on a gun measured at this scale (m per model unit). Hand offsets
    // are kept in the gun's own frame (x right, y up, z along the barrel), so
    // they carry over to any gun.
    private static WeaponVisuals.HandGrips GunGrips(WeaponId weapon, Shape shape, float scale, AimHands h, StringBuilder log, string label)
    {
        Quaternion toModel = Quaternion.Inverse(shape.toHolder);
        var g = new WeaponVisuals.HandGrips { valid = true, forward = toModel * Vector3.forward, up = toModel * Vector3.up };
        float m = 1f / Mathf.Max(1e-4f, scale); // metres -> model units

        // The left hand's hold on a fore-end, in the gun's frame.
        Quaternion turn = Quaternion.FromToRotation(h.leftThumb, h.rifleForward);
        Vector3 leftOffset = Quaternion.Inverse(h.rifleHolder) * -(turn * h.leftOffset);
        Quaternion leftRotation = Quaternion.Inverse(h.rifleHolder) * (turn * h.leftRotation);

        Vector3 load;
        Vector3 push;
        string how;

        if (WeaponProfiles.IsPistol(weapon))
        {
            Vector3 handle = PistolHandle(shape);
            g.rightGrip = toModel * handle;
            g.rightOffset = toModel * (Quaternion.Inverse(h.pistolHolder) * (h.pistolBone - h.pistolGrip));
            g.rightEuler = (toModel * (Quaternion.Inverse(h.pistolHolder) * h.pistolRotation)).eulerAngles;

            // The magazine goes in at the bottom of the grip.
            var grip = shape.held.Where(p => Mathf.Abs(p.z - handle.z) < 0.03f * m && p.y < handle.y).ToList();
            float bottom = grip.Count > 0 ? grip.Min(p => p.y) : handle.y - 0.05f * m;
            load = new Vector3(shape.centreX, bottom + 0.01f * m, handle.z);
            push = Vector3.up;
            how = "magazine in the grip";
        }
        else
        {
            float halfBand = 0.02f * m;
            Vector3 wrist = HasPistolGrip(weapon) && PistolGrip(shape, scale, out Vector3 pistolGripCentre)
                ? pistolGripCentre
                : Section(shape, shape.buttZ + WristFromButt(weapon) * m, halfBand);
            Vector3 foreEnd = Section(shape, wrist.z + ForeEndFromWrist(weapon) * m, halfBand);

            g.rightGrip = toModel * wrist;
            g.rightOffset = toModel * (Quaternion.Inverse(h.rifleHolder) * (h.rightBone - h.rightGrip));
            g.rightEuler = (toModel * (Quaternion.Inverse(h.rifleHolder) * h.rightRotation)).eulerAngles;
            g.leftHand = true;
            g.leftGrip = toModel * foreEnd;
            g.leftOffset = toModel * leftOffset;
            g.leftEuler = (toModel * leftRotation).eulerAngles;

            if (AsFitted(weapon) == WeaponId.BoltAction || weapon == WeaponId.K98k || AsFitted(weapon) == WeaponId.ScopedBoltAction || weapon == WeaponId.TankGewehr)
            {
                // The bolt handle: what sticks out furthest to the right just
                // ahead of the wrist, near the bore.
                var receiver = shape.held.Where(p => p.z > wrist.z && p.z < wrist.z + 0.14f * m && Mathf.Abs(p.y - shape.boreY) < 0.06f * m).ToList();
                Vector3 bolt = new Vector3(shape.centreX + 0.03f * m, shape.boreY, wrist.z + 0.07f * m);

                if (receiver.Count > 0)
                {
                    float right = receiver.Max(p => p.x);

                    if (right - shape.centreX > 0.025f * m)
                    {
                        var knob = receiver.Where(p => p.x > right - 0.01f * m).ToList();
                        bolt = new Vector3(right, knob.Average(p => p.y), knob.Average(p => p.z));
                    }
                }

                g.bolt = true;
                g.boltPoint = toModel * bolt;

                // Stripper clips go in from the top, just ahead of the bolt
                // (under the scope on the scoped rifle).
                float z = bolt.z + 0.05f * m;
                var band = shape.held.Where(p => Mathf.Abs(p.z - z) < 0.025f * m).ToList();
                float top = band.Count > 0 ? Mathf.Min(band.Max(p => p.y), shape.boreY + 0.035f * m) : shape.boreY + 0.03f * m;
                load = new Vector3(shape.centreX, top + 0.035f * m, z);
                push = Vector3.down;
                how = "bolt " + (bolt.x - shape.centreX) * scale * 100f + " cm right, clip from the top";
            }
            else
            {
                // A magazine sticks out above or below the receiver.
                var receiver = shape.held.Where(p => p.z > wrist.z + 0.03f * m && p.z < wrist.z + 0.28f * m).ToList();
                float above = receiver.Count > 0 ? receiver.Max(p => p.y) - shape.boreY : 0f;
                float below = receiver.Count > 0 ? shape.boreY - receiver.Min(p => p.y) : 0f;

                if (receiver.Count > 0 && above > 0.08f * m && above > below)
                {
                    float maxY = receiver.Max(p => p.y);
                    var magazine = receiver.Where(p => p.y > maxY - 0.03f * m).ToList();
                    load = new Vector3(shape.centreX, maxY - 0.02f * m, magazine.Average(p => p.z));
                    push = Vector3.down;
                    how = "magazine on top";
                }
                else if (receiver.Count > 0)
                {
                    float minY = receiver.Min(p => p.y);
                    var magazine = receiver.Where(p => p.y < minY + 0.03f * m).ToList();
                    load = new Vector3(shape.centreX, minY + 0.02f * m, magazine.Average(p => p.z));
                    push = Vector3.up;
                    how = "loads from below";
                }
                else
                {
                    load = new Vector3(shape.centreX, shape.boreY - 0.06f * m, wrist.z + 0.12f * m);
                    push = Vector3.up;
                    how = "loads from below (guessed)";
                }
            }
        }

        // The palm towards where the rounds go: cupped under it (as on a
        // fore-end) or turned over on top.
        Quaternion flip = push.y < 0f ? Quaternion.AngleAxis(180f, Vector3.forward) : Quaternion.identity;
        g.load = true;
        g.loadPoint = toModel * load;
        g.loadOffset = toModel * (flip * leftOffset);
        g.loadEuler = (toModel * (flip * leftRotation)).eulerAngles;
        g.loadPush = toModel * push;

        FitReload(g, weapon, scale, null, log);

        Quaternion turnBack = Quaternion.Inverse(toModel);
        log.AppendFormat("  grips {0}: {1}; hand bones from their grips (gun frame, cm): right {2}, left {3}; right fingers {4}, left fingers {5}\n", label, how,
            (turnBack * g.rightOffset * 100f).ToString("F0"), (turnBack * g.leftOffset * 100f).ToString("F0"),
            (Quaternion.Inverse(h.rifleHolder) * (h.rightRotation * Vector3.forward)).ToString("F1"), (turnBack * (toModel * leftRotation) * Vector3.forward).ToString("F1"));
        return g;
    }

    // Item grips from how each item sits in the hand (WorldItem.grip*). The
    // closed hand's middle (in the hand bone's frame, metres, as measured in
    // the pose the item was fitted in) is the grip.
    private static void ItemGrips(WeaponVisuals visuals, Vector3 toolGrip, Vector3 pistolGrip, float lossy, StringBuilder log)
    {
        foreach (WeaponVisuals.WorldItem item in visuals.worldItems)
        {
            if (item == null || item.model == null || item.gripScale <= 0f)
            {
                continue;
            }

            Vector3 gripLocal = (item.stance == HeldStance.Pistol ? pistolGrip : toolGrip) / lossy;

            Quaternion inverse = Quaternion.Inverse(Quaternion.Euler(item.gripEuler));
            item.grips = new WeaponVisuals.HandGrips
            {
                valid = true,
                rightGrip = inverse * (gripLocal - item.gripPosition) / item.gripScale,
                rightOffset = inverse * -gripLocal * lossy,
                rightEuler = inverse.eulerAngles
            };
        }

        log.Append("  item grips: ").Append(visuals.worldItems.Count(i => i != null && i.grips != null && i.grips.valid)).Append('\n');
    }

    // The first-person models: each WeaponVisuals entry under the weapon
    // holder, and the Player prefab's own rifle (the holder itself).
    private static void FitFirstPersonGrips(WeaponVisuals visuals, AimHands hands, StringBuilder log)
    {
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();

        if (rifle == null || rifle.weaponHolder == null || rifle.playerCamera == null)
        {
            log.Append("  first person: no weapon holder on the Player prefab\n");
            return;
        }

        float holderScale = rifle.weaponHolder.lossyScale.x / rifle.playerCamera.transform.lossyScale.x;
        GameObject copy = Object.Instantiate(rifle.weaponHolder.gameObject);
        Shape shape = MeasureGun(ModelPoints(copy), false, log, "first person default rifle");
        Object.DestroyImmediate(copy);

        if (shape != null)
        {
            visuals.defaultGrips = GunGrips(WeaponId.BoltAction, shape, holderScale, hands, log, "first person default rifle");
        }

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            if (entry == null || entry.model == null)
            {
                continue;
            }

            Shape model = MeasureGun(Measure(entry.model, entry), true, log, "first person " + entry.weapon);

            if (model != null)
            {
                entry.grips = GunGrips(entry.weapon, model, holderScale * entry.modelScale, hands, log, "first person " + entry.weapon);
            }
        }
    }

    // ---------------------------------------------------------------- throw

    // Where the (right-handed) throw is wound up furthest back, and where the
    // hand comes forward fastest (the grenade leaves it).
    private static void MeasureThrow(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        Transform head = soldier.Bone(HumanBodyBones.Head);
        Transform hand = soldier.Bone(HumanBodyBones.RightHand);
        Vector3 forward = soldier.root.transform.forward;
        var samples = new List<(float t, float ahead)>();
        float windup = 0.35f, furthestBack = float.MaxValue;

        for (float t = 0f; t <= 0.951f; t += 0.025f)
        {
            soldier.Pose(Vector2.zero, false, 0f, 0f, "Throw", t, HeldStance.Grenade, 2);
            float ahead = Vector3.Dot(hand.position - head.position, forward);
            samples.Add((t, ahead));

            if (ahead < furthestBack)
            {
                furthestBack = ahead;
                windup = t;
            }
        }

        float release = Mathf.Min(0.9f, windup + 0.15f), fastest = 0f;

        for (int i = 1; i < samples.Count; i++)
        {
            float speed = samples[i].ahead - samples[i - 1].ahead;

            if (samples[i].t > windup && speed > fastest)
            {
                fastest = speed;
                release = samples[i].t;
            }
        }

        visuals.throwWindup = windup;
        visuals.throwRelease = release;
        log.AppendFormat("  Throw clip: wound up at {0:0.00}, lets go at {1:0.00}\n", windup, release);
    }

    // ---------------------------------------------------------------- arms

    private static void BuildArms(WeaponVisuals visuals, AnimatorController controller, Avatar avatar, StringBuilder log)
    {
        EnsureFolder(ArmsFolder);
        EnsureFolder(ArmsMeshFolder);
        visuals.alliedArms = BuildArmsPrefab(AlliedSoldier, "Allied", controller, avatar, log);
        visuals.centralArms = BuildArmsPrefab(CentralSoldier, "Central", controller, avatar, log);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // The soldier with only its arms drawn, animated by the soldier
    // controller.
    private static GameObject BuildArmsPrefab(string characterPath, string team, AnimatorController controller, Avatar avatar, StringBuilder log)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);

        if (prefab == null)
        {
            log.Append("  arms: ").Append(characterPath).Append(" not found\n");
            return null;
        }

        GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PrefabUtility.UnpackPrefabInstance(root, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        root.name = "FP_Arms_" + team;
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;

        // The pack's prefabs carry both uniforms, one switched off.
        SkinnedMeshRenderer[] skins = root.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .Where(s => s.sharedMesh != null)
            .OrderByDescending(s => s.enabled && s.gameObject.activeInHierarchy)
            .ToArray();
        SkinnedMeshRenderer body = skins.FirstOrDefault(s => s.name.Contains("LOD0"))
            ?? skins.OrderByDescending(s => s.sharedMesh.vertexCount).FirstOrDefault();
        Animator animator = root.GetComponentInChildren<Animator>(true);

        if (body == null)
        {
            log.Append("  arms ").Append(team).Append(": no skinned mesh\n");
            Object.DestroyImmediate(root);
            return null;
        }

        if (animator == null)
        {
            Transform rigRoot = body.rootBone != null ? body.rootBone : body.transform;

            while (rigRoot.parent != null && rigRoot.parent != root.transform)
            {
                rigRoot = rigRoot.parent;
            }

            animator = rigRoot.gameObject.AddComponent<Animator>();
        }

        if (animator.avatar == null)
        {
            animator.avatar = avatar;
        }

        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.Rebind();

        if (!animator.isHuman)
        {
            log.Append("  arms ").Append(team).Append(": rig is not humanoid\n");
            Object.DestroyImmediate(root);
            return null;
        }

        Mesh arms = ArmsMesh(body, animator, team, log);
        body.sharedMesh = arms;
        body.enabled = true;

        for (Transform t = body.transform; t != null; t = t.parent)
        {
            t.gameObject.SetActive(true);
        }

        body.updateWhenOffscreen = true;
        body.shadowCastingMode = ShadowCastingMode.Off;

        // Nothing else: no LODs, attachments, colliders or scripts.
        foreach (Renderer other in root.GetComponentsInChildren<Renderer>(true))
        {
            if (other != body)
            {
                MeshFilter filter = other.GetComponent<MeshFilter>();
                Object.DestroyImmediate(other);

                if (filter != null)
                {
                    Object.DestroyImmediate(filter);
                }
            }
        }

        foreach (LODGroup lod in root.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(lod);
        foreach (MonoBehaviour script in root.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
        foreach (Joint joint in root.GetComponentsInChildren<Joint>(true)) Object.DestroyImmediate(joint);
        foreach (Rigidbody rigidbody in root.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rigidbody);
        foreach (Collider collider in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(collider);

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, ArmsFolder + "/FP_Arms_" + team + ".prefab");
        Object.DestroyImmediate(root);
        SkinnedMeshRenderer savedSkin = saved != null ? saved.GetComponentInChildren<SkinnedMeshRenderer>(true) : null;

        if (savedSkin == null || savedSkin.sharedMesh == null)
        {
            log.Append("  arms ").Append(team).Append(": the saved prefab lost its mesh\n");
        }
        return saved;
    }

    // The body mesh cut down to the triangles skinned (mostly) to the arms:
    // upper arms, forearms, hands, fingers.
    private static Mesh ArmsMesh(SkinnedMeshRenderer body, Animator animator, string team, StringBuilder log)
    {
        Mesh source = body.sharedMesh;
        Transform leftArm = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
        Transform rightArm = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
        bool[] armBone = body.bones.Select(b => b != null && (b.IsChildOf(leftArm) || b.IsChildOf(rightArm))).ToArray();
        BoneWeight[] weights = source.boneWeights;

        float Arm(int v)
        {
            BoneWeight w = weights[v];
            float sum = 0f;
            if (w.boneIndex0 < armBone.Length && armBone[w.boneIndex0]) sum += w.weight0;
            if (w.boneIndex1 < armBone.Length && armBone[w.boneIndex1]) sum += w.weight1;
            if (w.boneIndex2 < armBone.Length && armBone[w.boneIndex2]) sum += w.weight2;
            if (w.boneIndex3 < armBone.Length && armBone[w.boneIndex3]) sum += w.weight3;
            return sum;
        }

        bool[] keep = Enumerable.Range(0, source.vertexCount).Select(v => Arm(v) >= 0.5f).ToArray();

        // Arm triangles per submesh, and only the vertices they use.
        var remap = new Dictionary<int, int>();
        var used = new List<int>();
        var subTriangles = new List<List<int>>();
        int kept = 0, total = 0;

        for (int sub = 0; sub < source.subMeshCount; sub++)
        {
            int[] triangles = source.GetTriangles(sub);
            var armTriangles = new List<int>();

            for (int i = 0; i + 2 < triangles.Length; i += 3)
            {
                total++;

                if (!keep[triangles[i]] || !keep[triangles[i + 1]] || !keep[triangles[i + 2]])
                {
                    continue;
                }

                for (int k = 0; k < 3; k++)
                {
                    int v = triangles[i + k];

                    if (!remap.TryGetValue(v, out int index))
                    {
                        index = used.Count;
                        remap[v] = index;
                        used.Add(v);
                    }

                    armTriangles.Add(index);
                }

                kept++;
            }

            subTriangles.Add(armTriangles);
        }

        T[] Pick<T>(T[] all) => all != null && all.Length == source.vertexCount ? used.Select(v => all[v]).ToArray() : null;

        // Rebuilt in place when it exists: a prefab already pointing at it
        // keeps the reference (deleting and re-creating it loses it).
        string path = ArmsMeshFolder + "/FP_Arms_" + team + ".asset";
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool created = mesh == null;

        if (created)
        {
            mesh = new Mesh();
        }

        mesh.Clear();
        mesh.name = "FP_Arms_" + team;
        mesh.indexFormat = used.Count > 65535 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = Pick(source.vertices);
        Vector3[] normals = Pick(source.normals);
        Vector4[] tangents = Pick(source.tangents);
        Vector2[] uv = Pick(source.uv);
        Vector2[] uv2 = Pick(source.uv2);
        Color[] colors = Pick(source.colors);
        if (normals != null) mesh.normals = normals;
        if (tangents != null) mesh.tangents = tangents;
        if (uv != null) mesh.uv = uv;
        if (uv2 != null) mesh.uv2 = uv2;
        if (colors != null) mesh.colors = colors;
        mesh.boneWeights = Pick(weights);
        mesh.bindposes = source.bindposes;
        mesh.subMeshCount = source.subMeshCount;

        for (int sub = 0; sub < subTriangles.Count; sub++)
        {
            mesh.SetTriangles(subTriangles[sub], sub);
        }

        mesh.RecalculateBounds();

        if (created)
        {
            AssetDatabase.CreateAsset(mesh, path);
        }
        else
        {
            EditorUtility.SetDirty(mesh);
        }

        log.AppendFormat("  arms {0}: {1} of {2} triangles, {3} of {4} vertices from {5}\n", team, kept, total, used.Count, source.vertexCount, source.name);
        return mesh;
    }

    // Where the arms rig sits under the camera, and how grenades and
    // equipment are held in first person.
    private static void FitFirstPersonArms(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();

        if (visuals.alliedArms == null || rifle == null || rifle.weaponHolder == null)
        {
            return;
        }

        Transform holder = rifle.weaponHolder;
        float holderScale = holder.lossyScale.x / rifle.playerCamera.transform.lossyScale.x;
        WeaponVisuals.HandGrips g = visuals.defaultGrips;

        if (g == null || !g.valid)
        {
            return;
        }

        PlaceArms(visuals, rifle, holderScale, log);

        // Grenades and tools in the fist as the rifle is held at the hip,
        // crates hanging from it, the flare pistol as the pistol is.

        WeaponVisuals.HandGrips.Hand(g.rightGrip, g.rightOffset, g.rightEuler, holder.localPosition, holder.localRotation, holderScale,
            out Vector3 hipHand, out Quaternion hipRotation);
        visuals.itemHandPosition = hipHand + new Vector3(-0.03f, 0.05f, 0.05f);
        visuals.itemHandEuler = hipRotation.eulerAngles;

        Hand rightHand = soldier.HandAt(true);
        Transform bone = rightHand.bone;
        Vector3 fingers = bone.InverseTransformDirection(rightHand.fingers);
        Vector3 thumb = bone.InverseTransformDirection(rightHand.thumbSide);
        Quaternion kitRotation = Quaternion.Inverse(Quaternion.LookRotation(thumb, -fingers));
        // Carried kit is held up into the lower right of the view (hanging at
        // arm's length it would be off the bottom of the screen).
        Vector3 kitHand = new Vector3(0.2f, -0.1f, 0.4f);

        Vector3 pistolHand = visuals.itemHandPosition;
        Quaternion pistolRotation = hipRotation;
        WeaponVisuals.WeaponModel pistol = visuals.Get(WeaponId.Pistol);

        if (pistol != null && pistol.grips != null && pistol.grips.valid)
        {
            Vector3 modelPosition = holder.localPosition + holder.localRotation * (pistol.modelOffset * holderScale);
            WeaponVisuals.HandGrips.Hand(pistol.grips.rightGrip, pistol.grips.rightOffset, pistol.grips.rightEuler,
                modelPosition, holder.localRotation, holderScale * pistol.modelScale, out pistolHand, out pistolRotation);
        }

        float lossy = soldier.Bone(HumanBodyBones.RightHand).lossyScale.x;

        foreach (WeaponVisuals.WorldItem item in visuals.worldItems)
        {
            if (item == null || item.model == null || item.id == "Shovel")
            {
                continue;
            }

            if (item.id == WeaponVisuals.AlliedPouch || item.id == WeaponVisuals.CentralPouch)
            {
                HoldInView(item, lossy, new Vector3(0.1f, -0.15f, 0.38f), Quaternion.Euler(-10f, 0f, 0f) * Quaternion.Euler(0f, 194f, 0f));
                continue;
            }

            if (item.id == WeaponVisuals.Periscope)
            {
                // By the handle, its top well ahead and out of the way.
                item.fpScale = item.gripScale * lossy;
                Quaternion lean = Quaternion.Euler(64f, -10f, 0f);
                item.fpEuler = lean.eulerAngles;
                item.fpPosition = new Vector3(0.23f, -0.25f, 0.4f) - lean * new Vector3(0f, PeriscopeHandle * item.fpScale, 0f);
                continue;
            }

            if (item.toEyes)
            {
                HoldInView(item, lossy, new Vector3(0.15f, -0.19f, 0.42f), Quaternion.Euler(4f, -8f, -4f));
                continue;
            }

            if (item.OneHanded)
            {
                // Upright in his right hand, the edge ahead, the blade across the corner of his view.
                item.fpPosition = new Vector3(0.24f, -0.2f, 0.42f);
                item.fpEuler = Quaternion.LookRotation(new Vector3(-0.2f, 0.72f, 0.62f), new Vector3(0.12f, 0.6f, -0.75f)).eulerAngles;
                item.fpScale = item.gripScale * lossy;
                continue;
            }

            if (item.id == "Whistle" || item.id == "Morphine")
            {
                // Across his view, so that he can see what it is.
                HoldInView(item, lossy, new Vector3(0.13f, -0.14f, 0.36f), Quaternion.Euler(-22f, -38f, 0f) * (item.id == "Whistle" ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity));
                continue;
            }

            if (item.id == MedicDressing)
            {
                // The cross towards him.
                Vector3 face = new Vector3(-0.2f, 0f, -1f).normalized;
                HoldInView(item, lossy, new Vector3(0.09f, -0.13f, 0.4f), Quaternion.LookRotation(Vector3.ProjectOnPlane(new Vector3(-0.12f, 1f, 0f), face), face));
                continue;
            }

            Vector3 handPosition = visuals.itemHandPosition;
            Quaternion handRotation = Quaternion.Euler(visuals.itemHandEuler);

            if (item.stance == HeldStance.Kit)
            {
                handPosition = kitHand;
                handRotation = kitRotation;
            }
            else if (item.stance == HeldStance.Pistol)
            {
                handPosition = pistolHand;
                handRotation = pistolRotation;
            }

            if (item.id == "Pickaxe")
            {
                // Tipped forward, or its head is above the screen.
                handRotation = Quaternion.AngleAxis(36f, Vector3.right) * handRotation;
            }

            if (item.id == "Raider Club")
            {
                // Its head in the picture, at the right: his hand low, the club leaning in and ahead.
                handPosition += new Vector3(0.12f, -0.08f, 0.02f);
                handRotation = Quaternion.AngleAxis(-6f, Vector3.forward) * Quaternion.AngleAxis(15f, Vector3.right) * handRotation;
            }

            if (item.id == BundleItem)
            {
                // Low on the right and leaning out: its heads are as wide as his own, out of what he looks at.
                handPosition += new Vector3(0.05f, -0.085f, 0.02f);
                handRotation = Quaternion.AngleAxis(-34f, Vector3.forward) * Quaternion.AngleAxis(10f, Vector3.right) * handRotation;
            }

            item.fpPosition = handPosition + handRotation * (item.gripPosition * lossy);
            item.fpEuler = (handRotation * Quaternion.Euler(item.gripEuler)).eulerAngles;
            item.fpScale = item.gripScale * lossy;
        }
    }

    // Where the arms rig sits under the camera. Starting from its eye on the
    // camera, it is moved so both hands reach every gun at the hip and aimed
    // without the arms stretched straight or bunched up, the shoulders kept
    // out of view, and as little as that needs.
    private static void PlaceArms(WeaponVisuals visuals, BoltActionRifle rifle, float holderScale, StringBuilder log)
    {
        GameObject rig = (GameObject)PrefabUtility.InstantiatePrefab(visuals.alliedArms);
        rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(rig);
        SettleArms(arms, HeldStance.Rifle, true);
        Transform head = arms.animator.GetBoneTransform(HumanBodyBones.Head);
        Vector3 eye = head.position + Vector3.up * 0.08f + Vector3.forward * 0.09f;
        Vector3 start = -eye;

        float Length(Transform upper, Transform lower, Transform hand) => Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
        float rightLength = Length(arms.rightUpper, arms.rightLower, arms.rightHand);
        float leftLength = Length(arms.leftUpper, arms.leftLower, arms.leftHand);
        var shoulders = new Dictionary<HeldStance, (Vector3 right, Vector3 left)>();

        foreach (HeldStance stance in new[] { HeldStance.Rifle, HeldStance.Pistol })
        {
            SettleArms(arms, stance, stance == HeldStance.Rifle);
            shoulders[stance] = (arms.rightUpper.position + start, arms.leftUpper.position + start);
        }

        Object.DestroyImmediate(rig);

        // Hand targets under the camera (no view motion).
        var targets = new List<(string what, HeldStance stance, bool right, Vector3 at)>();
        Transform holder = rifle.weaponHolder;

        void Gun(string name, WeaponVisuals.HandGrips grips, Vector3 offset, float scale, HeldStance stance, Vector3 holderPosition, Quaternion holderRotation)
        {
            if (grips == null || !grips.valid)
            {
                return;
            }

            Vector3 modelPosition = holderPosition + holderRotation * (offset * holderScale);
            WeaponVisuals.HandGrips.Hand(grips.rightGrip, grips.rightOffset, grips.rightEuler, modelPosition, holderRotation, scale, out Vector3 right, out _);
            targets.Add((name, stance, true, right));

            if (grips.leftHand)
            {
                WeaponVisuals.HandGrips.Hand(grips.leftGrip, grips.leftOffset, grips.leftEuler, modelPosition, holderRotation, scale, out Vector3 left, out _);
                targets.Add((name, stance, false, left));
            }
        }

        Gun("default hip", visuals.defaultGrips, Vector3.zero, holderScale, HeldStance.Rifle, holder.localPosition, holder.localRotation);
        Gun("default aim", visuals.defaultGrips, Vector3.zero, holderScale, HeldStance.Rifle, rifle.aimWeaponLocalPosition, Quaternion.Euler(rifle.aimWeaponLocalRotation));

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            if (entry == null || entry.model == null)
            {
                continue;
            }

            HeldStance stance = WeaponProfiles.IsPistol(entry.weapon) ? HeldStance.Pistol : HeldStance.Rifle;
            Gun(entry.weapon + " hip", entry.grips, entry.modelOffset, holderScale * entry.modelScale, stance, holder.localPosition, holder.localRotation);
            Gun(entry.weapon + " aim", entry.grips, entry.modelOffset, holderScale * entry.modelScale, stance, entry.aimPosition, Quaternion.Euler(entry.aimEuler));
        }

        float Cost(Vector3 shift, out float worst, out float tightest)
        {
            float cost = 0.5f * shift.sqrMagnitude;
            worst = 0f;
            tightest = 9f;

            foreach (var target in targets)
            {
                (Vector3 right, Vector3 left) shoulder = shoulders[target.stance];
                Vector3 from = (target.right ? shoulder.right : shoulder.left) + shift;
                float reach = Vector3.Distance(from, target.at) / (target.right ? rightLength : leftLength);
                worst = Mathf.Max(worst, reach);
                tightest = Mathf.Min(tightest, reach);
                cost += 100f * Sq(Mathf.Max(0f, reach - 0.9f)) + 20f * Sq(Mathf.Max(0f, 0.45f - reach));
            }

            // A shoulder in front of the camera is in view.
            foreach (var pair in shoulders)
            {
                cost += 50f * Sq(Mathf.Max(0f, pair.Value.right.z + shift.z - 0.12f)) + 50f * Sq(Mathf.Max(0f, pair.Value.left.z + shift.z - 0.12f));
            }

            return cost;
        }

        Vector3 best = Vector3.zero;
        float bestCost = Cost(best, out float startWorst, out float startTightest);

        for (float x = -0.1f; x <= 0.101f; x += 0.02f)
        for (float y = -0.15f; y <= 0.151f; y += 0.025f)
        for (float z = -0.1f; z <= 0.501f; z += 0.025f)
        {
            var shift = new Vector3(x, y, z);
            float cost = Cost(shift, out _, out _);

            if (cost < bestCost)
            {
                bestCost = cost;
                best = shift;
            }
        }

        Cost(best, out float worstReach, out float tightestReach);
        visuals.armsPosition = start + best;
        log.AppendFormat("  First-person arms at {0} under the camera: eye there, moved {1} (reach {2:0.00}-{3:0.00}, was {4:0.00}-{5:0.00}; arms {6:0.00}/{7:0.00} m, {8} targets)\n",
            visuals.armsPosition.ToString("F3"), best.ToString("F3"), tightestReach, worstReach, startTightest, startWorst, rightLength, leftLength, targets.Count);
    }

    private static float Sq(float value) => value * value;

    private static void SettleArms(FirstPersonView.Arms arms, HeldStance stance, bool leftHolds)
    {
        arms.Fold(true, false);
        arms.Fold(false, false);
        arms.animator.Rebind();
        arms.SetStance(stance, leftHolds ? 1f : 0f);
        arms.animator.Update(0f);

        for (int i = 0; i < 24; i++)
        {
            arms.animator.Update(0.05f);
        }
    }

    // ---------------------------------------------------------------- QA

    // hold: only how the hands sit on the semi-auto, the shotgun and the pistol,
    // the pump, the shells and the grenade's wind-up (hold-fp.png).
    private static void FirstPersonPreviews(WeaponVisuals visuals, StringBuilder log, bool hold = false)
    {
        BoltActionRifle rifle = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>();

        if (visuals.alliedArms == null || rifle == null || rifle.weaponHolder == null)
        {
            return;
        }

        string folder = Path.GetFullPath("Builds/soldier-shots");
        Directory.CreateDirectory(folder);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = Vector3.one * 100f;
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };

        var cameraObject = new GameObject("FP Camera");
        // Away from the soldier the other previews pose at the origin.
        Vector3 site = new Vector3(40f, 0f, 0f);
        cameraObject.transform.position = site + new Vector3(0f, 1.6f, 0f);
        Camera cam = cameraObject.AddComponent<Camera>();
        cam.nearClipPlane = rifle.playerCamera.nearClipPlane;
        cam.farClipPlane = 200f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.62f, 0.68f, 0.72f);

        Transform motion = new GameObject("ViewMotion").transform;
        motion.SetParent(cameraObject.transform, false);
        Transform holderAsset = rifle.weaponHolder;
        GameObject holder = Object.Instantiate(holderAsset.gameObject, motion);
        holder.transform.SetLocalPositionAndRotation(holderAsset.localPosition, holderAsset.localRotation);
        holder.transform.localScale = holderAsset.localScale;
        Renderer[] defaultRenderers = holder.GetComponentsInChildren<Renderer>(true);
        float holderScale = holderAsset.lossyScale.x / rifle.playerCamera.transform.lossyScale.x;

        var rigs = new Dictionary<Team, FirstPersonView.Arms>();

        foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers })
        {
            GameObject prefab = team == Team.CentralPowers ? visuals.centralArms : visuals.alliedArms;

            if (prefab == null)
            {
                continue;
            }

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, cameraObject.transform);
            rig.transform.SetLocalPositionAndRotation(visuals.armsPosition, Quaternion.identity);
            rig.transform.localScale = Vector3.one;
            FirstPersonView.Arms arms = FirstPersonView.Arms.Wrap(rig);

            foreach (SkinnedMeshRenderer skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                skin.forceMatrixRecalculationPerRender = true;
            }

            rigs[team] = arms;
        }

        GameObject shown = null;

        void Clear()
        {
            GunParts.Settle(holder); // no clip left over from the last gun
            if (shown != null)
            {
                Object.DestroyImmediate(shown);
            }

            shown = null;
            holder.SetActive(true);
        }

        FirstPersonView.Held Weapon(WeaponId weapon, bool aim)
        {
            Clear();
            WeaponVisuals.WeaponModel entry = visuals.Get(weapon);

            foreach (Renderer part in defaultRenderers)
            {
                part.enabled = entry == null;
            }

            Transform model = holder.transform;

            if (entry != null)
            {
                shown = Object.Instantiate(entry.model, holder.transform);
                shown.name = "WeaponViewModel";
                shown.transform.SetLocalPositionAndRotation(entry.modelOffset, Quaternion.identity);
                shown.transform.localScale = Vector3.one * entry.modelScale;
                WeaponVisuals.Dress(shown, entry);
                model = shown.transform;
            }

            holder.transform.localPosition = aim ? (entry != null ? entry.aimPosition : rifle.aimWeaponLocalPosition) : holderAsset.localPosition;
            holder.transform.localRotation = aim ? Quaternion.Euler(entry != null ? entry.aimEuler : rifle.aimWeaponLocalRotation) : holderAsset.localRotation;

            return new FirstPersonView.Held
            {
                model = model,
                grips = entry != null ? entry.grips : visuals.defaultGrips,
                stance = WeaponProfiles.IsPistol(weapon) ? HeldStance.Pistol : HeldStance.Rifle,
                weapon = true
            };
        }

        FirstPersonView.Held Item(string id)
        {
            Clear();
            holder.SetActive(false);
            WeaponVisuals.WorldItem item = visuals.GetItem(id);

            if (id == "Shovel" && visuals.shovel != null)
            {
                shown = Object.Instantiate(visuals.shovel, motion);
                shown.transform.SetLocalPositionAndRotation(visuals.shovelPosition, Quaternion.Euler(visuals.shovelEuler));
                shown.transform.localScale = Vector3.one * visuals.shovelScale;
            }
            else if (item != null)
            {
                shown = Object.Instantiate(item.model, motion);
                shown.transform.SetLocalPositionAndRotation(item.fpPosition, Quaternion.Euler(item.fpEuler));
                shown.transform.localScale = Vector3.one * item.fpScale;
            }

            return new FirstPersonView.Held
            {
                model = shown != null ? shown.transform : null,
                grips = item != null ? item.grips : null,
                stance = item != null ? item.stance : HeldStance.Tool,
                weapon = false
            };
        }

        float Fov(WeaponId weapon, bool aim)
        {
            WeaponProfile profile = WeaponProfiles.Get(weapon);
            float hip = profile.hipFieldOfView > 0f ? profile.hipFieldOfView : rifle.hipFieldOfView;
            return aim ? Mathf.Max(30f, profile.aimFieldOfView > 0f ? profile.aimFieldOfView : rifle.aimFieldOfView) : hip;
        }

        var shots = new List<(string label, System.Func<FirstPersonView.Held> held, HeldAction action, float t, int strokes, bool bolt, float cook, float fov, Team team)>();
        var weapons = new List<WeaponId> { WeaponId.BoltAction };
        weapons.AddRange(visuals.models.Where(e => e != null && e.model != null && e.weapon != WeaponId.BoltAction).Select(e => e.weapon));

        foreach (WeaponId weapon in weapons)
        {
            WeaponProfile profile = WeaponProfiles.Get(weapon);
            bool boltAction = profile.fireMode == WeaponFireMode.BoltAction;
            int strokes = HeldActionRules.ReloadStrokes(3, profile.shellByShellReload);
            WeaponId w = weapon;
            shots.Add((weapon + " hip", () => Weapon(w, false), HeldAction.None, 0f, 1, false, 0f, Fov(w, false), Team.AlliedPowers));
            shots.Add((weapon + " aim", () => Weapon(w, true), HeldAction.None, 0f, 1, false, 0f, Fov(w, true), Team.AlliedPowers));

            if (boltAction)
            {
                shots.Add((weapon + " bolt", () => Weapon(w, false), HeldAction.Bolt, 0.5f, 1, false, 0f, Fov(w, false), Team.AlliedPowers));
            }

            shots.Add((weapon + " reload", () => Weapon(w, false), HeldAction.Reload, 0.45f, strokes, boltAction, 0f, Fov(w, false), Team.AlliedPowers));
        }

        float itemFov = Fov(WeaponId.BoltAction, false);
        shots.Add(("BoltAction draw", () => Weapon(WeaponId.BoltAction, false), HeldAction.Draw, 0.35f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("Central hip", () => Weapon(WeaponId.BoltAction, false), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.CentralPowers));
        shots.Add(("frag grenade", () => Item(WeaponVisuals.GrenadeItemId(GrenadeType.Frag)), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("stick grenade cooked", () => Item(WeaponVisuals.GrenadeItemId(GrenadeType.Stick)), HeldAction.None, 0f, 1, false, 1f, itemFov, Team.AlliedPowers));
        shots.Add(("frag throw", () => Item(WeaponVisuals.GrenadeItemId(GrenadeType.Frag)), HeldAction.Throw, 0.15f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("shovel", () => Item("Shovel"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("shovel swing", () => Item("Shovel"), HeldAction.Swing, 0.42f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("axe", () => Item("Axe"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("ammo box", () => Item("AmmoCrate"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("medical kit", () => Item("MedicalKit"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("toolbox", () => Item("Toolbox"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("bandages", () => Item("Bandages"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("pickaxe", () => Item("Pickaxe"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("pickaxe swing", () => Item("Pickaxe"), HeldAction.Swing, 0.42f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("medic's dressing", () => Item(MedicDressing), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("binoculars, Allied", () => Item("Binoculars.Allied"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));
        shots.Add(("binoculars, Central", () => Item("Binoculars.Central"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.CentralPowers));
        shots.Add(("flare pistol", () => Item("FlareGun"), HeldAction.None, 0f, 1, false, 0f, itemFov, Team.AlliedPowers));

        if (hold)
        {
            shots.Clear();

            foreach (WeaponId weapon in new[] { WeaponId.SemiAutoRifle, WeaponId.Pistol, WeaponId.Shotgun })
            {
                WeaponId w = weapon;
                shots.Add((w + " hip", () => Weapon(w, false), HeldAction.None, 0f, 1, false, 0f, Fov(w, false), Team.AlliedPowers));
                shots.Add((w + " aim", () => Weapon(w, true), HeldAction.None, 0f, 1, false, 0f, Fov(w, true), Team.AlliedPowers));
            }

            foreach (WeaponId weapon in new[] { WeaponId.SemiAutoRifle, WeaponId.Pistol, WeaponId.Lmg })
            {
                WeaponId w = weapon;
                shots.Add((w + " kicked", () => Weapon(w, w != WeaponId.SemiAutoRifle), HeldAction.None, 0f, 1, false, 0f, 45f, Team.AlliedPowers));
                shots.Add((w + " loaded", () => Weapon(w, false), HeldAction.Reload, 0.5f, 1, false, 0f, 60f, Team.AlliedPowers));
            }

            foreach (float t in new[] { 0.25f, 0.45f }) shots.Add(("pump " + t, () => Weapon(WeaponId.Shotgun, false), HeldAction.Pump, t, 1, false, 0f, Fov(WeaponId.Shotgun, false), Team.AlliedPowers));
            foreach (float t in new[] { 0.15f, 0.19f, 0.24f, 0.28f }) shots.Add(("shells " + t, () => Weapon(WeaponId.Shotgun, false), HeldAction.Reload, t, 3, false, 0f, Fov(WeaponId.Shotgun, false), Team.AlliedPowers));

            foreach (GrenadeType type in new[] { GrenadeType.Frag, GrenadeType.Stick })
            {
                GrenadeType grenade = type;
                shots.Add((type + " wound up", () => Item(WeaponVisuals.GrenadeItemId(grenade)), HeldAction.None, 0f, 1, false, 1f, itemFov, Team.AlliedPowers));
                shots.Add((type + " thrown", () => Item(WeaponVisuals.GrenadeItemId(grenade)), HeldAction.Throw, 0.15f, 1, false, 0f, itemFov, Team.AlliedPowers));
            }
        }

        const int width = 480, height = 300, columns = 4;
        int rows = Mathf.CeilToInt(shots.Count / (float)columns);
        var sheet = new Texture2D(width * columns, height * rows, TextureFormat.RGB24, false);
        var rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        log.Append("  First-person QA (fp-hands.png, left to right, top to bottom):\n");

        for (int i = 0; i < shots.Count; i++)
        {
            var shot = shots[i];

            foreach (var pair in rigs)
            {
                pair.Value.Show(false);
            }

            motion.localPosition = Vector3.zero;
            motion.localRotation = Quaternion.identity;
            FirstPersonView.Held held = shot.held();
            HeldPose pose = shot.cook > 0f
                ? HeldPose.Lerp(default, HeldActionRules.Cook, shot.cook)
                : HeldActionRules.Evaluate(shot.action, shot.t, shot.strokes, shot.bolt, held.grips != null && held.grips.HasMagazine);
            if (held.grips != null) pose = held.grips.Canted(pose);
            string note = "";

            if (held.model != null && rigs.TryGetValue(shot.team, out FirstPersonView.Arms arms))
            {
                FirstPersonView.PlaceMotionRoot(motion, held, pose, Vector3.zero, Vector3.zero);
                bool usable = held.grips != null && held.grips.valid && !pose.released;
                SettleArms(arms, held.stance, held.grips != null && held.grips.leftHand);

                if (held.weapon && held.grips.HasLegs) GunParts.Of(held.model, held.grips).Legs = shot.label.EndsWith("kicked") ? 1f : 0f;
                GunParts.PreviewKick = shot.label.EndsWith("kicked") ? 1f : 0f;

                if (usable)
                {
                    note = Reach(arms, held);
                    FirstPersonView.PoseArms(arms, held, pose, cam.transform, 0.085f, 0.03f);
                    note += Miss(arms, held, pose);
                }

                arms.Show(usable);

                if (pose.released)
                {
                    foreach (Renderer part in held.model.GetComponentsInChildren<Renderer>())
                    {
                        part.enabled = false;
                    }
                }
            }
            else
            {
                note = held.model == null ? " (nothing to hold)" : " (no arms)";
            }

            log.AppendFormat("    {0,2} {1}{2}\n", i + 1, shot.label, note);
            cam.fieldOfView = shot.fov;
            cam.Render();
            RenderTexture.active = rt;
            int column = i % columns, row = rows - 1 - i / columns;
            sheet.ReadPixels(new Rect(0, 0, width, height), column * width, row * height);
        }

        sheet.Apply();
        File.WriteAllBytes(Path.Combine(folder, hold ? "hold-fp.png" : "fp-hands.png"), sheet.EncodeToPNG());
        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(sheet);

        // The rig from outside (fp-outside.png: default rifle aimed, then at
        // the hip), and where its joints are under the camera.
        if (!hold && rigs.TryGetValue(Team.AlliedPowers, out FirstPersonView.Arms outside))
        {
            foreach (var pair in rigs)
            {
                pair.Value.Show(false);
            }

            motion.localPosition = Vector3.zero;
            motion.localRotation = Quaternion.identity;
            FirstPersonView.Held held = Weapon(WeaponId.BoltAction, false);
            SettleArms(outside, held.stance, true);
            FirstPersonView.PoseArms(outside, held, default, cam.transform, 0.085f, 0.03f);
            outside.Show(true);

            string Local(Transform t) => t == null ? "-" : cam.transform.InverseTransformPoint(t.position).ToString("F2");
            log.AppendFormat("  arms under the camera: head {0}, shoulders L {1} R {2}, elbows L {3} R {4}, hands L {5} R {6}\n",
                Local(outside.animator.GetBoneTransform(HumanBodyBones.Head)), Local(outside.leftUpper), Local(outside.rightUpper),
                Local(outside.leftLower), Local(outside.rightLower), Local(outside.leftHand), Local(outside.rightHand));

            var outsideCamera = new GameObject("Outside").AddComponent<Camera>();
            outsideCamera.clearFlags = CameraClearFlags.SolidColor;
            outsideCamera.backgroundColor = new Color(0.62f, 0.68f, 0.72f);
            outsideCamera.fieldOfView = 40f;
            var panels = new (Vector3 from, Vector3 at)[]
            {
                (new Vector3(1.6f, 1.6f, 0.4f), new Vector3(0f, 1.35f, 0.3f)),
                (new Vector3(0.5f, 1.9f, 1.9f), new Vector3(0f, 1.35f, 0.2f)),
                (new Vector3(-0.9f, 2.2f, -0.9f), new Vector3(0f, 1.4f, 0.2f))
            };
            var outsideSheet = new Texture2D(width * panels.Length, height * 4, TextureFormat.RGB24, false);
            var outsideTexture = new RenderTexture(width, height * 2, 24);
            outsideCamera.targetTexture = outsideTexture;

            // Top row aimed, bottom row at the hip.
            for (int row = 0; row < 2; row++)
            {
                if (row == 0)
                {
                    held = Weapon(WeaponId.BoltAction, true);
                    SettleArms(outside, held.stance, true);
                    FirstPersonView.PoseArms(outside, held, default, cam.transform, 0.085f, 0.03f);
                    outside.Fold(true, false);
                    outside.Fold(false, false);
                }
                else
                {
                    held = Weapon(WeaponId.BoltAction, false);
                    SettleArms(outside, held.stance, true);
                    FirstPersonView.PoseArms(outside, held, default, cam.transform, 0.085f, 0.03f);
                }

                for (int i = 0; i < panels.Length; i++)
                {
                    outsideCamera.transform.position = site + panels[i].from;
                    outsideCamera.transform.LookAt(site + panels[i].at);
                    outsideCamera.Render();
                    RenderTexture.active = outsideTexture;
                    outsideSheet.ReadPixels(new Rect(0, 0, width, height * 2), i * width, (1 - row) * height * 2);
                }
            }

            outsideSheet.Apply();
            File.WriteAllBytes(Path.Combine(folder, "fp-outside.png"), outsideSheet.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(outsideTexture);
            Object.DestroyImmediate(outsideSheet);
            Object.DestroyImmediate(outsideCamera.gameObject);
        }
        Object.DestroyImmediate(cameraObject);
        Object.DestroyImmediate(ground);
    }

    // How far each grip is from its shoulder, as a share of the arm's length
    // (over 1 = the hand cannot reach; well under 0.5 = a sharply bent arm).
    private static string Reach(FirstPersonView.Arms arms, FirstPersonView.Held held)
    {
        WeaponVisuals.HandGrips g = held.grips;
        Transform m = held.model;
        float scale = m.lossyScale.x;
        WeaponVisuals.HandGrips.Hand(g.rightGrip, g.rightOffset, g.rightEuler, m.position, m.rotation, scale, out Vector3 right, out _);
        float rightLength = Vector3.Distance(arms.rightUpper.position, arms.rightLower.position) + Vector3.Distance(arms.rightLower.position, arms.rightHand.position);
        Transform eye = arms.root.transform.parent;
        string text = string.Format(" | reach right {0:0.00} (at {1})", Vector3.Distance(arms.rightUpper.position, right) / rightLength, eye.InverseTransformPoint(right).ToString("F2"));

        if (g.leftHand)
        {
            WeaponVisuals.HandGrips.Hand(g.leftGrip, g.leftOffset, g.leftEuler, m.position, m.rotation, scale, out Vector3 left, out _);
            float leftLength = Vector3.Distance(arms.leftUpper.position, arms.leftLower.position) + Vector3.Distance(arms.leftLower.position, arms.leftHand.position);
            text += string.Format(" left {0:0.00} (at {1})", Vector3.Distance(arms.leftUpper.position, left) / leftLength, eye.InverseTransformPoint(left).ToString("F2"));
        }

        return text;
    }

    // How far the hand bones ended up from where the grips want them (cm),
    // and how far the closed hands are from the model's surface.
    private static string Miss(FirstPersonView.Arms arms, FirstPersonView.Held held, HeldPose pose)
    {
        WeaponVisuals.HandGrips g = held.grips;
        Transform m = held.model;
        float scale = m.lossyScale.x;
        string text = "";

        if (pose.rightToBolt < 0.01f)
        {
            WeaponVisuals.HandGrips.Hand(g.rightGrip, g.rightOffset, g.rightEuler, m.position, m.rotation, scale, out Vector3 right, out _);
            text += string.Format(" | miss right {0:0.0} cm, gap {1:0.0} cm", Vector3.Distance(arms.rightHand.position, right) * 100f,
                Gap(m.position + m.rotation * (g.rightGrip * scale), m.gameObject) * 100f);
        }

        if (g.leftHand && pose.leftToLoad < 0.01f)
        {
            WeaponVisuals.HandGrips.Hand(g.leftGrip, g.leftOffset, g.leftEuler, m.position, m.rotation, scale, out Vector3 left, out _);
            text += string.Format(", left {0:0.0} cm, gap {1:0.0} cm", Vector3.Distance(arms.leftHand.position, left) * 100f,
                Gap(m.position + m.rotation * (g.leftGrip * scale), m.gameObject) * 100f);
        }

        return text;
    }

    // The bolt, reload, draw and cook as other players see them.
    private static void ActionPreviews(WeaponVisuals visuals, Soldier soldier, StringBuilder log)
    {
        string folder = Path.GetFullPath("Builds/soldier-shots");
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.GetComponent<Renderer>().sharedMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.45f, 0.42f, 0.36f) };

        (Vector3, Vector3) Front() => (new Vector3(1.9f, 1.4f, 2.6f), new Vector3(0f, 0.95f, 0f));
        (Vector3, Vector3) Side() => (new Vector3(1.6f, 1.55f, 0.6f), new Vector3(0f, 1.3f, 0.3f));

        Loadout Kit(WeaponVisuals.WorldWeapon primary)
        {
            var loadout = new Loadout { primary = primary };
            loadout.items[2] = visuals.GetItem(WeaponVisuals.GrenadeItemId(GrenadeType.Frag));
            loadout.items[3] = visuals.GetItem("Shovel");
            loadout.items[4] = visuals.GetItem("AmmoCrate");
            return loadout;
        }

        WeaponVisuals.WorldWeapon World(WeaponId weapon) => visuals.GetWorld(weapon, Team.AlliedPowers);

        System.Action Shot(WeaponId weapon, bool aim, HeldAction action, float t, int strokes = 1, int slot = 1, string upper = null, float upperTime = 0f)
        {
            return () =>
            {
                WeaponVisuals.WorldWeapon primary = World(weapon);
                Carry(visuals, soldier, Kit(primary));
                HeldStance stance = slot == 1 ? primary.stance : slot == 2 ? HeldStance.Grenade : HeldStance.Tool;
                bool bolt = WeaponProfiles.Get(weapon).fireMode == WeaponFireMode.BoltAction;
                soldier.Pose(Vector2.zero, aim, 0f, 0f, upper, upperTime, stance, slot, action, t, strokes, bolt);
            };
        }

        var shots = new List<(System.Action pose, System.Func<(Vector3, Vector3)> view)>
        {
            (Shot(WeaponId.BoltAction, true, HeldAction.Bolt, 0.5f), Side),
            (Shot(WeaponId.BoltAction, true, HeldAction.Bolt, 0.5f), Front),
            (Shot(WeaponId.BoltAction, false, HeldAction.Reload, 0.15f), Side),
            (Shot(WeaponId.BoltAction, false, HeldAction.Reload, 0.45f), Side),
            (Shot(WeaponId.SemiAutoRifle, false, HeldAction.Reload, 0.45f), Side),
            (Shot(WeaponId.Lmg, false, HeldAction.Reload, 0.45f), Side),
            (Shot(WeaponId.Shotgun, false, HeldAction.Reload, 0.4f, 3), Side),
            (Shot(WeaponId.Pistol, true, HeldAction.Reload, 0.45f), Front),
            (Shot(WeaponId.BoltAction, false, HeldAction.Draw, 0.3f), Front),
            (Shot(WeaponId.BoltAction, false, HeldAction.None, 0f, 1, 2, "Throw", visuals.throwWindup), Front),
            (Shot(WeaponId.BoltAction, false, HeldAction.None, 0f, 1, 2, "Throw", visuals.throwRelease), Front),
            (Shot(WeaponId.BoltAction, false, HeldAction.Draw, 0.3f, 1, 3), Front),
        };

        Sheet(folder, "soldier-actions", 4, shots.ToArray());
        soldier.driver.PreviewAction(HeldAction.None, 0f);
        Object.DestroyImmediate(ground);
        log.Append("  soldier-actions.png: bolt (side, front), bolt-action reload opening and loading, carbine, LMG, shotgun and pistol reloads, draw, grenade wound up and let go, shovel draw\n");
    }
}
