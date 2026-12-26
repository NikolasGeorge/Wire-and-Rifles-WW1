using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// How well the hitboxes fit the men (batch HitboxesFromCommandLine): the scene's
// two dummies, which every player and garrison soldier is a copy of, posed as in
// the game and looked at from the front, the side and aslant, a ray every
// centimetre. Builds/soldier-shots/hitboxes.png: green = body and hitbox (bright =
// a headshot, turquoise = arms and legs), red = body that a bullet goes through, blue = a hitbox where there
// is nothing of him, grey = headgear without a hitbox. The log has the shares. The elites, with all
// they wear: batch EliteHitboxesFromCommandLine, hitboxes-elites.png (a row each, orange = what he
// wears that a bullet goes through).
public static partial class SoldierAnimationSetup
{
    private const float HitCell = 0.01f;

    public static void HitboxesFromCommandLine() => Hitboxes(new[] { EliteKind.None }, "hitboxes");

    public static void EliteHitboxesFromCommandLine() => Hitboxes(new[] { EliteKind.TrenchRaider, EliteKind.FieldSurgeon, EliteKind.Sentry, EliteKind.FlameTrooper, EliteKind.TankHunter, EliteKind.Infiltrator }, "hitboxes-elites");

    private static void Hitboxes(EliteKind[] kinds, string picture)
    {
        EditorSceneManager.OpenScene("Assets/Test Area.unity");
        var log = new StringBuilder("[Hitboxes]\n");
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        (string name, Vector2 move, bool aim, float crouch, float pitch)[] poses =
        {
            ("standing", Vector2.zero, false, 0f, 0f), ("aiming", Vector2.zero, true, 0f, 0f),
            ("running", new Vector2(0f, 1f), false, 0f, 0f), ("crouched, aiming", Vector2.zero, true, 1f, 0f),
            ("looking up", Vector2.zero, true, 0f, -35f)
        };
        if (kinds[0] != EliteKind.None) poses = new[] { poses[0], poses[2], poses[3] };
        const int wide = 170, high = 215, views = 3;
        int rows = 2 * kinds.Length;
        var sheet = new Texture2D(wide * poses.Length * views, high * rows, TextureFormat.RGB24, false);

        for (int row = 0; row < rows; row++)
        {
            int side = row % 2;
            EliteKind kind = kinds[row / 2];
            Team team = side == 0 ? Team.AlliedPowers : Team.CentralPowers;
            HealthComponent dummy = GarrisonSoldierView.FindDummySource(team);
            GameObject root = Object.Instantiate(dummy.gameObject);
            root.SetActive(true);
            root.transform.SetPositionAndRotation(new Vector3(0f, 500f, 0f), Quaternion.identity);
            Object.DestroyImmediate(root.GetComponent<HealthComponent>());
            HelmetPopOff pop = root.GetComponentInChildren<HelmetPopOff>(true);
            log.Append(team).Append(kind != EliteKind.None ? " " + kind : "").Append(": dummy '").Append(dummy.name).Append("', helmet '").Append(pop != null && pop.helmet != null
                ? AnimationUtility.CalculateTransformPath(pop.helmet, root.transform) : "NONE").Append("'\n");

            Animator animator = root.GetComponentInChildren<Animator>(true);

            if (animator == null)
            {
                Transform rig = root.GetComponentInChildren<SkinnedMeshRenderer>(true).rootBone;
                while (rig.parent != root.transform) rig = rig.parent;
                animator = rig.gameObject.AddComponent<Animator>();
            }

            animator.avatar = avatar;
            animator.runtimeAnimatorController = controller;
            animator.enabled = true;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Rebind();
            var man = new Soldier { root = root, animator = animator, driver = animator.gameObject.AddComponent<SoldierAnimationDriver>(), upperLayer = animator.GetLayerIndex("Upper") };
            man.driver.animator = animator;
            man.driver.movementRoot = root.transform;
            man.driver.groundFeet = false;
            man.driver.CacheRig();
            man.driver.SetPrimary(visuals.GetWorld(kind == EliteKind.None ? WeaponId.BoltAction : EliteRules.Gun(EliteRules.Get(kind), team) ?? WeaponId.BoltAction, team));
            if (kind != EliteKind.None) SoldierKit.DressElite(root, animator, pop != null ? pop.helmet : null, team, kind, man.driver);

            SoldierHitboxes limbs = SoldierHitboxes.Fit(root, animator);
            Collider[] boxes = root.GetComponentsInChildren<Collider>(true).Where(c => !c.isTrigger && c.enabled && c.gameObject.activeInHierarchy
                && (pop == null || pop.helmet == null || !c.transform.IsChildOf(pop.helmet))).ToArray();

            foreach (Collider box in boxes)
            {
                HitboxDamageZone zone = box.GetComponentInParent<HitboxDamageZone>();
                Vector3 s = box.transform.lossyScale;

                if (box.name == "BodyHitbox")
                {
                    float hips = animator.GetBoneTransform(HumanBodyBones.Hips).position.y;
                    float Above(float y) => box.transform.TransformPoint(0f, y, 0f).y - hips;
                    log.Append("  Trunk, metres above his hips: ").Append(Above(-0.375f).ToString("0.00")).Append(" to ").Append(Above(0.375f).ToString("0.00"))
                        .Append(", chest from ").Append(Above(HitboxRules.ChestFrom).ToString("0.00")).Append("; his neck is at ")
                        .Append((animator.GetBoneTransform(HumanBodyBones.Neck).position.y - hips).ToString("0.00")).Append('\n');
                }

                log.Append("  ").Append(box.name).Append(" on ").Append(box.transform.parent.name).Append(": ").Append(box switch
                {
                    BoxCollider b => "box " + Vector3.Scale(b.size, s).ToString("0.00") + " centre " + b.center.ToString("0.00"),
                    CapsuleCollider c => "capsule r " + (c.radius * Mathf.Max(s.x, s.z)).ToString("0.00") + " h " + (c.height * s.y).ToString("0.00") + " along " + c.direction + " centre " + c.center.ToString("0.00"),
                    SphereCollider c => "sphere r " + (c.radius * s.x).ToString("0.00") + " centre " + c.center.ToString("0.00"),
                    _ => box.GetType().Name
                }).Append(", at ").Append(box.transform.localPosition.ToString("0.00")).Append(" turned ").Append(box.transform.localEulerAngles.ToString("0"))
                .Append(zone != null ? ", x" + zone.damageMultiplier + (zone.countsAsHeadshot ? " HEADSHOT" : "") : ", NO ZONE").Append('\n');
            }

            // Which hitbox each bone's skin ought to be in: the one on it, or on
            // the nearest bone above.
            Collider Expected(Transform bone)
            {
                for (Transform t = bone; t != null && t != root.transform; t = t.parent)
                {
                    foreach (Collider box in boxes) if (box.transform.parent == t || box.transform == t) return box;
                }

                return null;
            }

            var part = new Dictionary<string, int[]>();   // seen, missed, right hitbox
            var zoneSeen = new Dictionary<string, int[]>(); // rays, of them past his body
            var gear = new int[2];
            var onHead = new int[3]; // seen, his head by its hitbox, his head by what he wears on it
            Transform skull = animator.GetBoneTransform(HumanBodyBones.Head);
            void Count(Dictionary<string, int[]> of, string key, int which) { if (!of.TryGetValue(key, out int[] n)) of[key] = n = new int[3]; n[which]++; }

            for (int p = 0; p < poses.Length; p++)
            {
                var pose = poses[p];
                man.Pose(pose.move, pose.aim, pose.crouch, pose.pitch, null, 0f, HeldStance.Rifle);
                Physics.SyncTransforms();
                SoldierHitboxes.Moved();
                var corners = new List<(Vector3 a, Vector3 b, Vector3 c, string name)>();
                var baked = new Mesh();

                foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.name.Contains("LOD0")))
                {
                    skin.BakeMesh(baked);
                    Matrix4x4 world = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
                    Vector3[] at = baked.vertices.Select(v => world.MultiplyPoint3x4(v)).ToArray();
                    BoneWeight[] weights = skin.sharedMesh.boneWeights;
                    string[] of = skin.bones.Select(b => { Collider e = b != null ? Expected(b) : null; return e != null ? e.name : "none"; }).ToArray();
                    int[] triangles = baked.triangles;
                    for (int i = 0; i < triangles.Length; i += 3) corners.Add((at[triangles[i]], at[triangles[i + 1]], at[triangles[i + 2]], of[weights[triangles[i]].boneIndex0]));
                }

                // All the elite wears, as he is seen from close by.
                if (kind != EliteKind.None)
                {
                    foreach (Transform piece in root.GetComponentsInChildren<Transform>().Where(t => t.name.StartsWith(SoldierKit.EliteName)))
                    foreach (Renderer worn in piece.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)))
                    {
                        LODGroup levels = worn.GetComponentInParent<LODGroup>();
                        if (levels != null && levels.transform.IsChildOf(piece) && !levels.GetLODs()[0].renderers.Contains(worn)) continue;
                        Vector3[] at;
                        int[] triangles;
                        bool[] headBones = null;
                        BoneWeight[] held = null;

                        if (worn is SkinnedMeshRenderer cloth)
                        {
                            cloth.BakeMesh(baked);
                            Matrix4x4 world = Matrix4x4.TRS(cloth.transform.position, cloth.transform.rotation, Vector3.one);
                            at = baked.vertices.Select(v => world.MultiplyPoint3x4(v)).ToArray();
                            triangles = baked.triangles;
                            held = cloth.sharedMesh.boneWeights;
                            headBones = cloth.bones.Select(b => b != null && b.IsChildOf(skull)).ToArray();
                        }
                        else
                        {
                            Mesh mesh = worn.GetComponent<MeshFilter>().sharedMesh;
                            at = mesh.vertices.Select(v => worn.transform.TransformPoint(v)).ToArray();
                            triangles = mesh.triangles;
                        }

                        string of = "worn: " + piece.name.Substring(SoldierKit.EliteName.Length);
                        for (int i = 0; i < triangles.Length; i += 3)
                        {
                            bool upTop = headBones != null ? headBones[held[triangles[i]].boneIndex0] : piece.IsChildOf(skull);
                            corners.Add((at[triangles[i]], at[triangles[i + 1]], at[triangles[i + 2]], upTop ? of + " (on his head)" : of));
                        }
                    }
                }
                else if (pop != null && pop.helmet != null)
                {
                    foreach (MeshFilter filter in pop.helmet.GetComponentsInChildren<MeshFilter>().Where(f => f.name.Contains("LOD0") || f.GetComponentInParent<LODGroup>() == null))
                    {
                        Vector3[] at = filter.sharedMesh.vertices.Select(v => filter.transform.TransformPoint(v)).ToArray();
                        int[] triangles = filter.sharedMesh.triangles;
                        for (int i = 0; i < triangles.Length; i += 3) corners.Add((at[triangles[i]], at[triangles[i + 1]], at[triangles[i + 2]], "headgear"));
                    }
                }

                for (int view = 0; view < views; view++)
                {
                    Quaternion turn = Quaternion.Euler(0f, new[] { 180f, 90f, 215f }[view], 0f);
                    Vector3 right = turn * Vector3.right, into = turn * Vector3.forward;
                    float foot = corners.Min(t => Mathf.Min(t.a.y, Mathf.Min(t.b.y, t.c.y)));
                    Vector3 hips = man.Bone(HumanBodyBones.Hips).position;
                    var depth = new float[wide, high];
                    var name = new string[wide, high];

                    foreach (var (a, b, c, of) in corners)
                    {
                        Vector2 A = new Vector2(Vector3.Dot(a - hips, right), a.y - foot), B = new Vector2(Vector3.Dot(b - hips, right), b.y - foot), C = new Vector2(Vector3.Dot(c - hips, right), c.y - foot);
                        float area = (B.x - A.x) * (C.y - A.y) - (B.y - A.y) * (C.x - A.x);
                        if (Mathf.Abs(area) < 1e-9f) continue;
                        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, Mathf.Min(B.x, C.x)) / HitCell) + wide / 2), x1 = Mathf.Min(wide - 1, Mathf.CeilToInt(Mathf.Max(A.x, Mathf.Max(B.x, C.x)) / HitCell) + wide / 2);
                        int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, Mathf.Min(B.y, C.y)) / HitCell) + 5), y1 = Mathf.Min(high - 1, Mathf.CeilToInt(Mathf.Max(A.y, Mathf.Max(B.y, C.y)) / HitCell) + 5);

                        for (int x = x0; x <= x1; x++)
                        for (int y = y0; y <= y1; y++)
                        {
                            Vector2 q = new Vector2((x - wide / 2) * HitCell, (y - 5) * HitCell);
                            float u = ((B.x - q.x) * (C.y - q.y) - (B.y - q.y) * (C.x - q.x)) / area, v = ((C.x - q.x) * (A.y - q.y) - (C.y - q.y) * (A.x - q.x)) / area, w = 1f - u - v;
                            if (u < 0f || v < 0f || w < 0f) continue;
                            float d = 10f + u * Vector3.Dot(a - hips, into) + v * Vector3.Dot(b - hips, into) + w * Vector3.Dot(c - hips, into);
                            if (name[x, y] == null || d < depth[x, y]) { depth[x, y] = d; name[x, y] = of; }
                        }
                    }

                    for (int x = 0; x < wide; x++)
                    for (int y = 0; y < high; y++)
                    {
                        Vector3 from = new Vector3(hips.x, foot + (y - 5) * HitCell, hips.z) + right * ((x - wide / 2) * HitCell) - into * 5f;
                        Collider hit = null;
                        float nearest = 10f;

                        foreach (Collider box in boxes)
                        {
                            if (box.Raycast(new Ray(from, into), out RaycastHit at, 10f) && at.distance < nearest) { nearest = at.distance; hit = box; }
                        }

                        // Head and body come before a limb in front of them, as in the game.
                        string zoneHit = hit != null ? hit.name : null;
                        bool past = hit == null, hat = false;

                        if (hit == null && (kind == EliteKind.None || name[x, y] != null) && limbs.Strike(new Ray(from, into), 10f, out _, out _, out BodyPart struck))
                        {
                            hat = struck == BodyPart.Head;
                            zoneHit = hat ? "hat or mask" : struck == BodyPart.Limb ? "limbs" : "sides";
                        }

                        string seen = name[x, y];
                        bool head = !past && hit.GetComponentInParent<HitboxDamageZone>() is HitboxDamageZone zone && zone.countsAsHeadshot;

                        if (seen != null && seen.EndsWith("(on his head)"))
                        {
                            onHead[0]++;
                            if (head) onHead[1]++; else if (hat) onHead[2]++;
                        }

                        head |= hat;
                        Color colour = new Color(0.08f, 0.08f, 0.1f);

                        if (seen == "headgear")
                        {
                            gear[zoneHit == null ? 1 : 0]++;
                            colour = zoneHit == null ? Color.grey : head ? new Color(1f, 1f, 0.3f) : new Color(0.2f, 0.6f, 0.2f);
                        }
                        else if (seen != null)
                        {
                            Count(part, seen, 0);
                            if (zoneHit == null) Count(part, seen, 1); else if (zoneHit == seen) Count(part, seen, 2);
                            colour = zoneHit == null ? seen.StartsWith("worn") ? new Color(1f, 0.55f, 0.1f) : Color.red : head ? new Color(0.6f, 1f, 0.3f) : zoneHit == "limbs" ? new Color(0.1f, 0.6f, 0.6f) : new Color(0.15f, 0.5f, 0.2f);
                        }

                        if (zoneHit != null)
                        {
                            Count(zoneSeen, zoneHit, 0);
                            if (seen == null) { Count(zoneSeen, zoneHit, 1); colour = head ? new Color(0.9f, 0.3f, 1f) : new Color(0.2f, 0.35f, 0.9f); }
                        }

                        sheet.SetPixel((p * views + view) * wide + x, (rows - 1 - row) * high + y, colour);
                    }
                }

                Object.DestroyImmediate(baked);
            }

            log.Append("  Body seen: share a bullet goes through, share in the right hitbox\n");
            foreach (var entry in part.OrderBy(e => e.Key)) log.Append("    ").Append(entry.Key).Append(": ").Append((100f * entry.Value[1] / entry.Value[0]).ToString("0")).Append("% missed, ")
                .Append((100f * entry.Value[2] / entry.Value[0]).ToString("0")).Append("% right (").Append(entry.Value[0]).Append(" cm2)\n");
            log.Append("  Hitboxes seen: share where there is nothing of him\n");
            foreach (var entry in zoneSeen.OrderBy(e => e.Key)) log.Append("    ").Append(entry.Key).Append(": ").Append((100f * entry.Value[1] / entry.Value[0]).ToString("0")).Append("% air (").Append(entry.Value[0]).Append(" cm2)\n");
            if (onHead[0] > 0) log.Append("  What he wears on his head: ").Append((100f * onHead[1] / onHead[0]).ToString("0")).Append("% is a headshot by the hitbox in it, ")
                .Append((100f * onHead[2] / onHead[0]).ToString("0")).Append("% more by itself\n");
            int bodyAll = part.Values.Sum(n => n[0]), missed = part.Values.Sum(n => n[1]), air = zoneSeen.Values.Sum(n => n[1]);
            log.Append("  All: ").Append((100f * missed / bodyAll).ToString("0.0")).Append("% of him is missed, ").Append((100f * air / bodyAll).ToString("0.0")).Append("% more is hit beside him; headgear without a hitbox ")
                .Append((100f * gear[1] / Mathf.Max(1, gear[0] + gear[1])).ToString("0")).Append("%\n");

            // Does what is on his head fly off?
            if (pop != null && pop.helmet != null && kind == EliteKind.None)
            {
                foreach (PlayerClass who in new[] { PlayerClass.Officer, PlayerClass.Scout })
                {
                    GameObject copy = Object.Instantiate(root);
                    HelmetPopOff off = copy.GetComponentInChildren<HelmetPopOff>(true);
                    SoldierKit.Dress(copy, copy.GetComponentInChildren<Animator>(), off.helmet, team, SoldierLookRules.Get(who, 7, false), null);
                    typeof(HelmetPopOff).GetMethod("Awake", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(off, null);
                    off.PopOff(Vector3.forward);
                    Renderer[] flown = off.helmet.GetComponentsInChildren<Renderer>(false).Where(r => r.enabled).ToArray();
                    log.Append("  ").Append(who).Append(" shot in the head: flies off with ").Append(flown.Length).Append(" visible parts (").Append(string.Join(", ", flown.Select(r => r.name)))
                        .Append("), off ").Append(off.IsOff).Append(", parent ").Append(off.helmet.parent == null ? "none" : off.helmet.parent.name).Append('\n');
                    Object.DestroyImmediate(off.helmet.gameObject);
                    Object.DestroyImmediate(copy);
                }
            }

            Object.DestroyImmediate(root);
        }

        sheet.Apply();
        Directory.CreateDirectory("Builds/soldier-shots");
        File.WriteAllBytes("Builds/soldier-shots/" + picture + ".png", sheet.EncodeToPNG());
        Debug.Log(log.ToString());
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Finished();
    }
}
