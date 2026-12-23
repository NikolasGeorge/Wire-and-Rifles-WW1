using System.Collections.Generic;
using UnityEngine;

// What soldiers wear and carry, per side (Resources/SoldierKit, built by
// SoldierAnimationSetup.SetUpKit), and how one is dressed in it
// (SoldierLookRules says which man). Used on players' soldiers and the
// garrison. To look at only: nothing here stops a bullet or can be used.
public class SoldierKit : ScriptableObject
{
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

        [Tooltip("Only for the man who digs with it: 0 shovel, 1 pickaxe. -1 = whatever he digs with.")]
        public int digTool = -1;

        public HumanBodyBones bone = HumanBodyBones.Hips;
        public Vector3 position;
        public Vector3 euler;
        public float scale = 1f;
    }

    [System.Serializable]
    public class Side
    {
        public Team team;

        [Tooltip("Sits where the helmet sits: same pivot on the head.")]
        public GameObject cap;

        [Tooltip("The sniper's, for a helmet: on the head itself (it stays on), same pivot as the helmet.")]
        public GameObject hood;

        [Tooltip("The sniper's, under his hood: a woollen cap in his uniform's cloth. A headshot knocks it off like a helmet.")]
        public GameObject hat;

        [Tooltip("On his face when he has it on: same pivot as the helmet.")]
        public GameObject gasMask;

        [Tooltip("The same in his own two hands: without the strap round the back of the head, which would be in his eyes. Made by Set Up Soldier Kit.")]
        public Mesh gasMaskInHands;

        public GameObject pack;

        [Tooltip("The pack relative to the chest bone.")]
        public Vector3 packPosition;
        public Vector3 packEuler;

        [Tooltip("How much further back a slung rifle hangs over it (m).")]
        public float packDepth = 0.12f;

        public Item[] items = new Item[0];
    }

    public Side[] sides = new Side[0];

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
    // off the same way. A hood is tied on; the cap under it flies.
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

        bool hood = looks.Hood && side.hood != null;

        if (helmet != null && helmet.parent != null && (hood || (looks.Cap && side.cap != null)))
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

            if (hood)
            {
                Transform on = Add(side.hood, helmet.parent);
                on.SetLocalPositionAndRotation(helmet.localPosition, helmet.localRotation);
                on.localScale = helmet.localScale;

                if (side.hat != null)
                {
                    Add(side.hat, helmet);
                }
            }
            else
            {
                Add(side.cap, helmet);
            }
        }

        if (animator != null && animator.isHuman)
        {
            HangItems(animator, side, looks, driver);
        }

        Muddy(soldier, Color.Lerp(Color.white, kit.mud, looks.Mud));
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
            Add(side.pack, chest).SetLocalPositionAndRotation(side.packPosition, Quaternion.Euler(side.packEuler));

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
