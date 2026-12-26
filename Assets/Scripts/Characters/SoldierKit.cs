using System.Collections.Generic;
using UnityEngine;

// What soldiers wear and carry, per side (Resources/SoldierKit, built by
// SoldierAnimationSetup.SetUpKit), and how one is dressed in it
// (SoldierLookRules says which man). Used on players' soldiers and the
// garrison. To look at only: nothing here stops a bullet or can be used.
public class SoldierKit : ScriptableObject
{
    // Where an elite's piece goes: on its bone, in the helmet's place (and off with it),
    // over his face, on the helmet he has, over his mouth only, or in the gas mask's place.
    public enum Place { OnBone, ForHelmet, OverFace, OnHelmet, OverMouth, ForMask, OnBrim }

    [System.Serializable]
    public class Item
    {
        public string name;
        public GameObject prefab;

        [Tooltip("Who carries it. Empty = every class.")]
        public PlayerClass[] classes = new PlayerClass[0];

        [Tooltip("1 = all of them, 3 = one man in three...")]
        public int oneIn = 1;

        [Tooltip("Fixed to the pack: left off without one.")]
        public bool onPack;

        [Tooltip("Elites, in place of the pack: how far out a slung gun hangs over it (m). 0 = 0.17.")]
        public float depth;

        [Tooltip("Only for the man who digs with it: 0 shovel, 1 pickaxe. -1 = whatever he digs with.")]
        public int digTool = -1;

        [Tooltip("Only on this elite (Side.elites).")]
        public EliteKind elite;
        public Place place;

        [Tooltip("Elites: the kind of face he has with it, in his own colour of hair (0 = clean-shaven). -1 = his own.")]
        public int face = -1;

        [Tooltip("Elites: what comes off him because it would stick out through this. By the names of the items; Belt pouches = those of the uniform itself.")]
        public string[] hides = new string[0];

        public HumanBodyBones bone = HumanBodyBones.Hips;
        public Vector3 position;
        public Vector3 euler;
        public float scale = 1f;
    }

    [System.Serializable]
    public class Dressing
    {
        public HumanBodyBones bone;
        [Tooltip("In the bone's own axes.")]
        public Mesh mesh;
    }

    [System.Serializable]
    public class Side
    {
        public Team team;

        [Tooltip("Sits where the helmet sits: same pivot on the head.")]
        public GameObject cap;

        [Tooltip("The scouts': a camouflage net over their helmet, and off with it. Same pivot.")]
        public GameObject net;

        [Tooltip("The elite scout's, for a helmet: on the head itself (it stays on), same pivot as the helmet.")]
        public GameObject hood;

        [Tooltip("A woollen cap in his uniform's cloth: under the elite scout's hood and the elite officer's helmet.")]
        public GameObject hat;

        [Tooltip("On his face when he has it on: same pivot as the helmet.")]
        public GameObject gasMask;

        [Tooltip("The same in his own two hands: without the strap round the back of the head, which would be in his eyes. Made by Set Up Soldier Kit.")]
        public Mesh gasMaskInHands;

        [Tooltip("The same under an elite's hat, whose brim is lower than the helmet's: its top corners came up through it. One a level of detail, none = as it is. Made by Set Up Elite Wear.")]
        public Mesh[] gasMaskLow = new Mesh[0];

        [Tooltip("Eyes, brows, nose, moustache: one of these on each man's head, in the head bone's own axes. Made by SoldierAnimationSetup.FacesFromCommandLine; none = the blank face of the pack.")]
        public Mesh[] faces = new Mesh[0];
        [Tooltip("Over his eyes when he blinks, and when he is dead. Made with the faces.")]
        public Mesh lids;
        [Tooltip("Cartoon eyes that show what happens to him (SoldierEyes): right and left eye, one pupil, a right and a left brow for each colour of hair. None = the painted eyes and the lids. Made with the faces.")]
        public Mesh[] eyes = new Mesh[0];
        [Tooltip("The same two wide open: round.")]
        public Mesh[] eyesWide = new Mesh[0];
        public Pose[] eyeAt = new Pose[0];
        public Mesh pupil;
        public Mesh[] brows = new Mesh[0];
        public Pose[] browAt = new Pose[0];
        public Vector3 browsUp;
        public float eyeWhite, eyePupil, eyeTop = 1f, eyeCorner;
        public Material facePaint;
        [Tooltip("Round an arm or a thigh of one who was revived. Made by SoldierAnimationSetup.DressingsFromCommandLine; none = no dressings.")]
        public Dressing[] dressings = new Dressing[0];

        public GameObject pack;

        [Tooltip("The pack relative to the chest bone.")]
        public Vector3 packPosition;
        public Vector3 packEuler;

        [Tooltip("How much further back a slung rifle hangs over it (m).")]
        public float packDepth = 0.12f;

        [Tooltip("On his head under the cap, and stays there when that is shot off.")]
        public Item underCap;

        public Item[] items = new Item[0];

        [Tooltip("Plates and tanks, put on when he takes an elite's kit.")]
        public Item[] elites = new Item[0];
    }

    public Side[] sides = new Side[0];
    public Material linen, stain;

    [Tooltip("The Flame Trooper's cloak as it blends in (OctopusCloak); none = it keeps its own colours.")]
    public Material octopus;

    [Tooltip("What a uniform is multiplied by when it is caked in mud.")]
    public Color mud = new Color(0.87f, 0.81f, 0.73f);

    private static SoldierKit cached;

    public static SoldierKit Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<SoldierKit>("SoldierKit");
        }

        return cached;
    }

    public Side Get(Team team)
    {
        foreach (Side side in sides)
        {
            if (side != null && side.team == team)
            {
                return side;
            }
        }

        return null;
    }

    // Before the enemy colour boost is put on, so it covers the kit too.
    // helmet: what a headshot knocks off; a cap goes in its place and flies
    // off the same way. A net is tied to the helmet and flies with it.
    public static void Dress(GameObject soldier, Animator animator, Transform helmet, Team team, SoldierLooks looks,
        SoldierAnimationDriver driver)
    {
        if (soldier == null)
        {
            return;
        }

        KeepVisible(soldier);
        SoldierKit kit = Load();
        Side side = kit != null ? kit.Get(team) : null;

        if (side == null)
        {
            return;
        }

        if (helmet != null && helmet.parent != null && looks.Cap && side.cap != null)
        {
            TakeOffHelmet(helmet);
            Add(side.cap, helmet).name = PlainName + "Cap";
        }
        else if (helmet != null && looks.Net && side.net != null)
        {
            Add(side.net, helmet).name = PlainName + "Net";
        }

        if (animator != null && animator.isHuman)
        {
            AddFace(animator.GetBoneTransform(HumanBodyBones.Head), side, looks, driver);
            HangItems(animator, side, looks, driver);

            if (looks.Cap && side.underCap != null && side.underCap.prefab != null && animator.GetBoneTransform(side.underCap.bone) is Transform head && head != null)
            {
                Transform under = Add(side.underCap.prefab, head);
                under.SetLocalPositionAndRotation(side.underCap.position, Quaternion.Euler(side.underCap.euler));
                under.localScale = Vector3.one * side.underCap.scale;
            }
        }

        Muddy(soldier, Color.Lerp(Color.white, kit.mud, looks.Mud));
    }

    // What takes its place goes under the same transform.
    private static void TakeOffHelmet(Transform helmet)
    {
        foreach (Renderer part in helmet.GetComponentsInChildren<Renderer>(true))
        {
            part.enabled = false;
        }

        // The British soldier has a woollen cap under his helmet.
        foreach (Transform piece in helmet.parent)
        {
            if (piece != helmet && piece.name.Contains("_Cap_"))
            {
                piece.gameObject.SetActive(false);
            }
        }
    }

    private const string FaceName = "Face";
    private const float SwordUnderCoat = 24f;

    // To look at only, and only from near by: a dozen metres off nobody sees it.
    private static void AddFace(Transform head, Side side, SoldierLooks looks, SoldierAnimationDriver driver)
    {
        if (head == null || side.faces == null || side.faces.Length == 0 || side.facePaint == null)
        {
            return;
        }

        var face = new GameObject(FaceName) { layer = head.gameObject.layer };
        face.transform.SetParent(head, false);
        face.AddComponent<MeshFilter>().sharedMesh = side.faces[SoldierLookRules.FaceAt(looks.Face, side.faces.Length, side.brows.Length / 2)];
        MeshRenderer skin = face.AddComponent<MeshRenderer>();
        skin.sharedMaterial = side.facePaint;
        skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        LODGroup near = face.AddComponent<LODGroup>();

        if (side.eyes.Length == 2 && side.eyeAt.Length == 2 && side.pupil != null)
        {
            near.SetLODs(new[] { new LOD(0.012f, AddEyes(face, skin, side, looks, driver)) });
            near.RecalculateBounds();
            return;
        }

        MeshRenderer lids = side.lids != null ? new GameObject("Lids") { layer = face.layer }.AddComponent<MeshRenderer>() : null;

        if (lids != null)
        {
            lids.transform.SetParent(face.transform, false);
            lids.gameObject.AddComponent<MeshFilter>().sharedMesh = side.lids;
            lids.sharedMaterial = side.facePaint;
            lids.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lids.enabled = false;
            Eyelids eyes = face.AddComponent<Eyelids>();
            eyes.lids = lids;
            eyes.animator = head.GetComponentInParent<Animator>(true);
        }

        near.SetLODs(new[] { new LOD(0.012f, lids != null ? new Renderer[] { skin, lids } : new Renderer[] { skin }) });
        near.RecalculateBounds();
    }

    private static Renderer[] AddEyes(GameObject face, MeshRenderer skin, Side side, SoldierLooks looks, SoldierAnimationDriver driver)
    {
        var shown = new System.Collections.Generic.List<Renderer> { skin };

        Transform Add(string name, Mesh mesh, Pose at)
        {
            var part = new GameObject(name) { layer = face.layer };
            part.transform.SetParent(face.transform, false);
            part.transform.localPosition = at.position;
            part.transform.localRotation = at.rotation;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer drawn = part.AddComponent<MeshRenderer>();
            drawn.sharedMaterial = side.facePaint;
            drawn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shown.Add(drawn);
            return part.transform;
        }

        SoldierEyes eyes = face.AddComponent<SoldierEyes>();
        eyes.eyes = new[] { Add("Eye R", side.eyes[0], side.eyeAt[0]), Add("Eye L", side.eyes[1], side.eyeAt[1]) };
        eyes.pupils = new[] { Add("Pupil R", side.pupil, side.eyeAt[0]), Add("Pupil L", side.pupil, side.eyeAt[1]) };

        if (side.brows.Length > 1 && side.browAt.Length == 2)
        {
            int hair = SoldierLookRules.FaceAt(looks.Face, side.faces.Length, side.brows.Length / 2) % (side.brows.Length / 2) * 2;
            eyes.brows = new[] { Add("Brow R", side.brows[hair], side.browAt[0]), Add("Brow L", side.brows[hair + 1], side.browAt[1]) };
            eyes.browAt = side.browAt;
        }

        eyes.shapes = System.Array.ConvertAll(eyes.eyes, e => e.GetComponent<MeshFilter>());
        eyes.usual = side.eyes;
        eyes.wide = side.eyesWide;
        eyes.top = side.eyeTop;
        eyes.corner = side.eyeCorner;
        eyes.browsUp = side.browsUp;
        eyes.white = side.eyeWhite;
        eyes.pupil = side.eyePupil;
        eyes.seen = skin;
        eyes.animator = face.GetComponentInParent<Animator>(true);
        eyes.driver = driver;
        return shown.ToArray();
    }

    private const string DressingName = "Dressing";

    // Somebody has seen to his wound: linen round an arm or a thigh for the rest of this
    // life, once. Which one goes by who he is, so it is the same for everyone.
    public static void Bandage(GameObject soldier, Animator animator, Team team, int seed)
    {
        SoldierKit kit = Load();
        Side side = kit != null ? kit.Get(team) : null;

        if (soldier == null || animator == null || !animator.isHuman || side == null || side.dressings == null || side.dressings.Length == 0 || kit.linen == null)
        {
            return;
        }

        Dressing dressing = side.dressings[(int)((uint)seed % (uint)side.dressings.Length)];
        Transform bone = animator.GetBoneTransform(dressing.bone);

        if (bone == null || dressing.mesh == null || bone.Find(DressingName) != null)
        {
            return;
        }

        var wound = new GameObject(DressingName) { layer = soldier.layer };
        wound.transform.SetParent(bone, false);
        wound.AddComponent<MeshFilter>().sharedMesh = dressing.mesh;
        wound.AddComponent<MeshRenderer>().sharedMaterials = new[] { kit.linen, kit.stain };
        LODGroup near = wound.AddComponent<LODGroup>();
        near.SetLODs(new[] { new LOD(0.006f, wound.GetComponents<Renderer>()) });
        near.RecalculateBounds();
    }

    // On his face, but out of sight until `worn` says so. It stays on when the
    // helmet comes off.
    public static void FitMask(GameObject soldier, Transform helmet, Team team, Object wearer, System.Func<bool> worn)
    {
        SoldierKit kit = Load();
        Side side = kit != null ? kit.Get(team) : null;

        if (soldier == null || helmet == null || helmet.parent == null || side == null || side.gasMask == null)
        {
            return;
        }

        Transform mask = Add(side.gasMask, helmet.parent);
        mask.SetLocalPositionAndRotation(helmet.localPosition, helmet.localRotation);
        mask.localScale = helmet.localScale;
        mask.gameObject.SetActive(false);

        WornMask on = soldier.AddComponent<WornMask>();
        on.mask = mask.gameObject;
        on.face = System.Array.Find(helmet.parent.GetComponentsInParent<Transform>(true), t => t.Find(FaceName) != null)?.Find(FaceName).gameObject;
        on.wearer = wearer;
        on.worn = worn;
        on.Fitted();
    }

    // The one in his own two hands as he puts it on (FirstPersonView): seen from
    // behind too, so with both sides drawn.
    public static Transform MaskInHands(Team team, Transform parent)
    {
        SoldierKit kit = Load();
        Side side = kit != null ? kit.Get(team) : null;

        if (side == null || side.gasMask == null)
        {
            return null;
        }

        Transform mask = Add(side.gasMask, parent);
        mask.name = "GasMaskInHands";
        LODGroup levels = mask.GetComponentInChildren<LODGroup>();

        if (levels != null)
        {
            levels.ForceLOD(0);

            if (side.gasMaskInHands != null)
            {
                levels.GetLODs()[0].renderers[0].GetComponent<MeshFilter>().sharedMesh = side.gasMaskInHands;
            }
        }

        foreach (Renderer part in mask.GetComponentsInChildren<Renderer>(true))
        {
            part.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Material[] own = part.sharedMaterials;

            for (int i = 0; i < own.Length; i++)
            {
                own[i] = BothSides(own[i]);
            }

            part.sharedMaterials = own;
        }

        return mask;
    }

    private static readonly Dictionary<Material, Material> bothSides = new Dictionary<Material, Material>();

    private static Material BothSides(Material of)
    {
        if (of == null)
        {
            return null;
        }

        if (!bothSides.TryGetValue(of, out Material made) || made == null)
        {
            made = new Material(of) { name = of.name + " both sides", doubleSidedGI = false };
            made.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            bothSides[of] = made;
        }

        return made;
    }

    private static void HangItems(Animator animator, Side side, SoldierLooks looks, SoldierAnimationDriver driver)
    {
        Transform chest = animator.GetBoneTransform(HumanBodyBones.Chest);
        bool pack = looks.Pack && chest != null && side.pack != null;

        if (pack)
        {
            Transform worn = Add(side.pack, chest);
            worn.SetLocalPositionAndRotation(side.packPosition, Quaternion.Euler(side.packEuler));
            worn.name = OnPack;

            if (driver != null)
            {
                driver.PackDepth = side.packDepth;
            }
        }

        for (int i = 0; i < side.items.Length; i++)
        {
            Item item = side.items[i];

            if (item == null || item.prefab == null || (item.onPack && !pack) || (item.digTool >= 0 && item.digTool != (int)looks.Tool)
                || (item.classes != null && item.classes.Length > 0 && System.Array.IndexOf(item.classes, looks.Class) < 0)
                || !SoldierLookRules.Carries(looks.Roll, i, item.oneIn))
            {
                continue;
            }

            Transform bone = animator.GetBoneTransform(item.bone);

            if (bone != null)
            {
                Transform piece = Add(item.prefab, bone);
                piece.SetLocalPositionAndRotation(item.position, Quaternion.Euler(item.euler));
                piece.localScale = Vector3.one * item.scale;
                piece.name = item.onPack ? OnPack : item.name;
            }
        }
    }

    public const string EliteName = "Elite";
    private const string OnPack = "On his back";

    private const string BeltPouches = "Belt pouches";

    private const string PlainName = "Plain ";

    // What has no texture, only plain colours: it gets its own enemy boost.
    public static bool IsEliteWear(Transform part, Transform soldier)
    {
        for (; part != null && part != soldier; part = part.parent)
        {
            if (part.name.StartsWith(EliteName) || part.name.StartsWith(PlainName)) return true;
        }

        return false;
    }

    // What an elite wears over it all (EliteRules), after FitMask. His pack comes off when
    // there is something else on his back.
    public const string BlendsIn = "Fire "; // his cloak and hood, by the names of the items

    public static void DressElite(GameObject soldier, Animator animator, Transform helmet, Team team, EliteKind kind, SoldierAnimationDriver driver)
    {
        SoldierKit kit = Load();
        Side side = kit != null ? kit.Get(team) : null;

        if (side == null || animator == null || !animator.isHuman)
        {
            return;
        }

        var off = new HashSet<string>();
        var blending = new List<Transform>();

        // The whole of him: the animator may sit deeper.
        WornMask mask = soldier.GetComponentInParent<WornMask>(true);

        if (mask != null)
        {
            soldier = mask.gameObject;
        }

        foreach (Item item in side.elites)
        {
            Transform bone = item.elite == kind && item.prefab != null ? animator.GetBoneTransform(item.bone) : null;

            if (item.place == Place.ForHelmet || item.place == Place.OnHelmet || item.place == Place.OnBrim)
            {
                bone = bone != null ? helmet : null;
            }

            if (bone == null || bone.Find(EliteName + item.name) != null)
            {
                continue;
            }

            if (item.hides != null)
            {
                off.UnionWith(item.hides);
            }

            if (item.place == Place.ForHelmet)
            {
                TakeOffHelmet(helmet);
            }

            if (item.onPack)
            {
                foreach (Transform old in soldier.GetComponentsInChildren<Transform>(true))
                {
                    if (old.name == OnPack) old.gameObject.SetActive(false);
                }

                if (driver != null) driver.PackDepth = item.depth > 0f ? item.depth : 0.17f;
            }

            Transform piece = Add(item.prefab, bone);
            piece.name = EliteName + item.name;
            piece.SetLocalPositionAndRotation(item.position, Quaternion.Euler(item.euler));
            piece.localScale = Vector3.one * item.scale;

            int hairs = side.brows != null ? side.brows.Length / 2 : 0;

            if (item.face >= 0 && hairs > 0 && item.face * hairs < side.faces.Length && animator.GetBoneTransform(HumanBodyBones.Head).Find(FaceName) is Transform own && own.TryGetComponent(out MeshFilter skin))
            {
                int now = System.Array.IndexOf(side.faces, skin.sharedMesh);
                if (now >= 0) skin.sharedMesh = side.faces[item.face * hairs + now % hairs];
            }

            if (piece.TryGetComponent(out WornCloak cloak))
            {
                cloak.Fit(animator);

                // His sword straighter down, inside it.
                if (driver != null) driver.StowTurn = Quaternion.AngleAxis(-SwordUnderCoat, cloak.upright * Vector3.right);
            }

            // Its own model off, this one comes and goes and moves with it.
            if (item.place == Place.ForMask && mask != null && mask.mask != null)
            {
                foreach (Renderer old in mask.mask.GetComponentsInChildren<Renderer>(true)) old.enabled = false;
                mask.PutInstead(piece);
            }

            if (item.name.StartsWith(BlendsIn)) blending.Add(piece);
            if (item.place == Place.OnBrim && mask != null) mask.visor = piece.gameObject;

            if ((item.place == Place.OverFace || item.place == Place.OverMouth) && mask != null)
            {
                mask.eyesFree = item.place == Place.OverMouth;
                mask.cloth = piece.gameObject;
            }
        }

        if (mask != null && mask.mask != null && side.gasMaskLow != null && side.gasMaskLow.Length > 0)
        {
            MeshFilter[] parts = mask.mask.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < Mathf.Min(parts.Length, side.gasMaskLow.Length); i++) parts[i].sharedMesh = side.gasMaskLow[i];
        }

        if (blending.Count > 0 && kit.octopus != null) OctopusCloak.PutOn(animator, driver, blending, kit.octopus);

        SoldierHitboxes boxes = animator.GetComponentInParent<SoldierHitboxes>(true);
        if (boxes != null) boxes.WearAll();

        if (off.Count == 0)
        {
            return;
        }

        foreach (Renderer part in soldier.GetComponentsInChildren<Renderer>(true))
        {
            // The uniform's own pouches are his model's; those hung on him are named.
            Transform at = part.transform;
            bool hidden = off.Contains(BeltPouches) && at.name.Contains("_Pouch_"), hung = false;

            for (; at != null && at != soldier.transform; at = at.parent)
            {
                hung |= at.name == "Pouch" || at.name == "Ammo pouches" || at.name.StartsWith(EliteName);

                if (off.Contains(at.name))
                {
                    part.enabled = false;
                }
            }

            if (hidden && !hung)
            {
                part.enabled = false;
            }
        }
    }

    // The packs' models switch themselves off at a distance, each at its own:
    // a rifle at 24 m, a helmet at 45, the man at 230, so far off he stood
    // there bare-headed and empty-handed. Everything on him now stays until
    // long after the fog has him.
    private const float VanishBelow = 0.002f;

    public static void KeepVisible(GameObject root)
    {
        foreach (LODGroup group in root.GetComponentsInChildren<LODGroup>(true))
        {
            LOD[] levels = group.GetLODs();

            if (levels.Length > 0 && levels[levels.Length - 1].screenRelativeTransitionHeight > VanishBelow)
            {
                levels[levels.Length - 1].screenRelativeTransitionHeight = VanishBelow;
                group.SetLODs(levels);
            }
        }
    }

    private static Transform Add(GameObject prefab, Transform parent)
    {
        GameObject piece = Instantiate(prefab, parent);
        piece.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        KeepVisible(piece);

        // The pack ships them solid; only the hitboxes may stop a bullet.
        foreach (Collider part in piece.GetComponentsInChildren<Collider>(true))
        {
            part.enabled = false;

            if (Application.isPlaying) Destroy(part); else DestroyImmediate(part);
        }

        return piece.transform;
    }

    private static void Muddy(GameObject soldier, Color tone)
    {
        foreach (Renderer part in soldier.GetComponentsInChildren<Renderer>(true))
        {
            if (part is ParticleSystemRenderer)
            {
                continue;
            }

            // His own copies (the editor preview must make them itself).
            Material[] materials = Application.isPlaying ? part.materials
                : System.Array.ConvertAll(part.sharedMaterials, material => material != null ? new Material(material) : null);

            foreach (Material material in materials)
            {
                if (material != null && material.HasProperty("_BaseColor"))
                {
                    Color colour = material.GetColor("_BaseColor") * tone;
                    colour.a = material.GetColor("_BaseColor").a;
                    material.SetColor("_BaseColor", colour);
                }
            }

            if (Application.isPlaying) part.materials = materials; else part.sharedMaterials = materials;
        }
    }
}
