using UnityEngine;

// Per-weapon first-person models. A weapon without an entry (or without a
// model) keeps the default rifle on the Player prefab (the Gewehr 98).
// Tools > Wire and Warfare > Set Up Weapon Models fills the list and
// measures each model (aim pose, muzzle, hip placement); a weapon that
// already has its model keeps the values tuned here. Tune the aim pose in
// game: hold Left Alt while aiming, then copy the readout into Aim Position.
public class WeaponVisuals : ScriptableObject
{
    [System.Serializable]
    public class PartMaterial
    {
        public string part;
        public Material material;
    }

    [System.Serializable]
    public class WeaponModel
    {
        public WeaponId weapon;
        public GameObject model;
        public float modelScale = 1f;

        [Tooltip("Model position under the weapon holder: lines it up with the default rifle at the hip.")]
        public Vector3 modelOffset;

        [Tooltip("Weapon holder local position while aiming: puts the sights on the screen centre.")]
        public Vector3 aimPosition;
        public Vector3 aimEuler;

        [Tooltip("Barrel tip in the model's own space; muzzle flash and tracers start here. Zero = the Player's MuzzlePoint.")]
        public Vector3 muzzle;

        [Tooltip("Child objects of the model to switch off, by name (rails, scope lenses, modern attachments).")]
        public string[] hiddenParts = new string[0];

        [Tooltip("Materials put on named parts and everything under them (a wooden stock, say).")]
        public PartMaterial[] partMaterials = new PartMaterial[0];

        [Tooltip("Fully aimed, hide the model and draw a scope view (ScopeView).")]
        public bool scopeOverlay;

        [Tooltip("Where the first-person hands go on this model (Set Up Soldier Animations).")]
        public HandGrips grips = new HandGrips();
    }

    // Where the hands go on something held, in the model's own space so the
    // same grips fit the model at any size: grip points in model units, the
    // hand bone's offset from its grip in metres along the model's axes, hand
    // rotations relative to the model. Filled by Set Up Soldier Animations
    // from the soldier's own aim pose, for the first-person models and the
    // third-person ones alike.
    [System.Serializable]
    public class MovingPart
    {
        [Tooltip("The part's whole name (without _LOD0).")]
        public string name = "";
        public PartMove move;

        [Tooltip("How far back it goes, in the model's own units.")]
        public float back;

        [Tooltip("How far it turns.")]
        public float degrees;

        [Tooltip("A bipod's leg: how far out to its side it goes as it comes down.")]
        public float splay;

        [Tooltip("Hinge, in model space. A pistol's toggle: where it is fixed at the back, its knee, and the breech block.")]
        public Vector3 pivot;
        public Vector3 knee;
        public Vector3 block;
    }

    public enum PartMove : byte
    {
        Trigger,    // pulled for every shot
        Slide,      // back and home with every shot, held back while a magazine is out
        ToggleKnob, // the three parts of a pistol's toggle, the same
        ToggleLink,
        ToggleBlock,
        Cover,      // up while the gun is loaded
        Leg         // down while a machine gun is aimed
    }

    [System.Serializable]
    public class HandGrips
    {
        public bool valid;

        [Tooltip("Along the barrel (or where the item points) and up, in model space.")]
        public Vector3 forward = Vector3.forward;
        public Vector3 up = Vector3.up;

        [Tooltip("Middle of the closed right hand, the hand bone from there, the hand bone's rotation.")]
        public Vector3 rightGrip;
        public Vector3 rightOffset;
        public Vector3 rightEuler;

        [Tooltip("Long guns: the left hand on the fore-end.")]
        public bool leftHand;
        public Vector3 leftGrip;
        public Vector3 leftOffset;
        public Vector3 leftEuler;
        [Tooltip("A machine gun carried by a handle on top of it: held low, never at the shoulder, no sights.")]
        public bool fromAbove;

        [Tooltip("Bolt actions: the bolt handle (the right hand works it).")]
        public bool bolt;
        public Vector3 boltPoint;

        [Tooltip("Where rounds go in: the left hand while reloading, pressing along loadPush.")]
        public bool load;
        public Vector3 loadPoint;
        public Vector3 loadOffset;
        public Vector3 loadEuler;
        public Vector3 loadPush = Vector3.down;

        [Tooltip("How the gun is moved (m) and turned (pitch up, yaw, roll to the right, degrees) about the right hand while it is loaded.")]
        public Vector3 cantMove = new Vector3(-0.05f, -0.035f, -0.03f);
        public Vector3 cantTurn = new Vector3(12f, 0f, -24f);

        [Tooltip("Parts of the model that move: how their names begin, empty = none. A gun whose magazine comes out is reloaded that way.")]
        // The muzzle end, under the barrel, where the bayonet's guard sits (Bayonet).
        public bool bayonet;
        public Vector3 bayonetPoint;
        [Tooltip("Its own, in metres, guard at the middle and point along +z. None = his side's.")]
        public GameObject bayonetModel;

        public string boltPart = "";
        public string magPart = "";
        [Tooltip("How far the bolt comes back and how far what is loaded is pushed home (m). 0 = as with every other gun.")]
        public float boltTravel, loadTravel;
        [Tooltip("A magazine that turns with every shot (the Lewis gun's): how far, and a point on the line it turns about.")]
        public float magTurn;
        public Vector3 magAxis;
        [Tooltip("A pump shotgun's: the left hand holds it and works it after every shot.")]
        public string pumpPart = "";
        public Vector3 boltAxis; // a point on the line the bolt turns about

        [Tooltip("What the left hand brings up (clip, shell): from the loading point in the gun's own frame, in metres.")]
        public GameObject round;
        public Vector3 roundOffset;
        public Vector3 roundEuler;
        public float roundScale = 1f;

        public HeldPose Canted(HeldPose pose)
        {
            pose.x += cantMove.x * pose.cant;
            pose.y += cantMove.y * pose.cant;
            pose.z += cantMove.z * pose.cant;
            pose.pitch += cantTurn.x * pose.cant;
            pose.yaw += cantTurn.y * pose.cant;
            pose.roll += cantTurn.z * pose.cant;
            return pose;
        }

        [Tooltip("What else moves by itself: with every shot, while it is loaded, or as it is set up.")]
        public MovingPart[] moving = new MovingPart[0];

        public HandGrips Copy() => (HandGrips)MemberwiseClone();

        public bool HasMagazine => !string.IsNullOrEmpty(magPart);
        public bool HasPump => !string.IsNullOrEmpty(pumpPart);
        public bool HasLegs => moving != null && System.Array.Exists(moving, part => part.move == PartMove.Leg);

        // How far the pump and the hand on it have come back, in the world.
        public Vector3 PumpShift(HeldPose pose, Quaternion modelRotation)
        {
            return HasPump && pose.pump > 0f ? Frame(modelRotation) * (Vector3.back * (PumpTravel * pose.pump)) : Vector3.zero;
        }

        private const float PumpTravel = 0.085f;

        // The held thing's own frame (x right, y up, z forward) in the world,
        // for a model at this pose.
        public Quaternion Frame(Quaternion modelRotation)
        {
            Vector3 f = forward.sqrMagnitude > 1e-6f ? forward : Vector3.forward;
            Vector3 u = up.sqrMagnitude > 1e-6f ? up : Vector3.up;
            return modelRotation * Quaternion.LookRotation(f, u);
        }

        // Where the spent case comes out: at the bolt handle, else just ahead
        // of and above the trigger hand.
        public void Breech(Transform model, out Vector3 position, out Quaternion frame)
        {
            frame = Frame(model.rotation);
            position = bolt ? model.TransformPoint(boltPoint)
                : model.TransformPoint(rightGrip) + frame * new Vector3(0.015f, 0.07f, 0.06f);
        }

        // A hand bone's pose for a grip at a model pose (uniform scale).
        public static void Hand(Vector3 point, Vector3 offset, Vector3 euler,
            Vector3 modelPosition, Quaternion modelRotation, float modelScale,
            out Vector3 position, out Quaternion rotation)
        {
            rotation = modelRotation * Quaternion.Euler(euler);
            position = modelPosition + modelRotation * (point * modelScale + offset);
        }
    }

    public WeaponModel[] models = new WeaponModel[0];

    [Header("Shovel in hand (item slot 3), relative to the camera")]
    public GameObject shovel;
    public Vector3 shovelPosition = new Vector3(0.32f, -0.42f, 0.42f);
    public Vector3 shovelEuler = new Vector3(-40f, -12f, 90f);
    public float shovelScale = 1f;

    [Header("First person: the Player prefab's own rifle, and the arms")]
    [Tooltip("Hand grips on the default rifle (weapons without a model of their own), in the weapon holder's space.")]
    public HandGrips defaultGrips = new HandGrips();

    [Tooltip("Arms-only soldier rigs per team (Set Up Soldier Animations builds them).")]
    public GameObject alliedArms;
    public GameObject centralArms;

    [Tooltip("Where the arms rig sits relative to the camera.")]
    public Vector3 armsPosition = new Vector3(0f, -1.62f, -0.12f);

    [Tooltip("The right hand holding a grenade or crate, relative to the camera.")]
    public Vector3 itemHandPosition = new Vector3(0.2f, -0.24f, 0.38f);
    public Vector3 itemHandEuler;

    [Tooltip("Third person: share of the throw clip at full wind-up (held while cooking) and at release.")]
    [Range(0f, 1f)] public float throwWindup = 0.35f;
    [Range(0f, 1f)] public float throwRelease = 0.5f;

    // What other players see in a soldier's hands, and how it is held. All
    // fitted to the soldier's animations by Tools > Wire and Warfare > Set Up
    // Soldier Animations (SoldierAnimationSetup).
    public enum HeldStance : byte
    {
        Rifle,   // two hands, left hand pinned to the fore-end
        Pistol,
        Tool,    // shovel, axe
        Grenade,
        Kit      // a crate carried by its handle
    }

    [System.Serializable]
    public class WorldWeapon
    {
        public WeaponId weapon;

        [Tooltip("Neutral = either team.")]
        public Team team = Team.Neutral;

        public GameObject model;
        public HeldStance stance;

        [Tooltip("Relative to the soldier's right hand bone.")]
        public Vector3 gripPosition;
        public Vector3 gripEuler;
        public float gripScale = 1f;

        [Tooltip("Bolt, loading point and frame for the shared actions (bolt, reload).")]
        public HandGrips grips = new HandGrips();

        [Tooltip("Where the left hand bone goes, in the model's own space. Off when leftHand is false.")]
        public bool leftHand;
        public Vector3 leftHandPosition;
        public Vector3 leftHandEuler;

        [Tooltip("Pistols: only while aiming (two-handed aim).")]
        public bool leftHandOnlyAiming;

        [Tooltip("Long guns: how far he holds it further out than his animation does, so that the butt is against him and not in him (m): out from his chest at the hip, along the barrel when aimed. Measured by SoldierAnimationSetup.ShouldersFromCommandLine.")]
        public Vector2 shoulder;

        [Tooltip("Carried when another item is in hand: rifle on the back, pistol in the holster.")]
        public bool stow;
        public HumanBodyBones stowBone = HumanBodyBones.Chest;
        public Vector3 stowPosition;
        public Vector3 stowEuler;
        public float stowScale = 1f;

        // With grips of its own.
        public WorldWeapon Copy()
        {
            var copy = (WorldWeapon)MemberwiseClone();
            copy.grips = grips?.Copy();
            return copy;
        }
    }

    [System.Serializable]
    public class WorldItem
    {
        // Strikes with the edge, not the flat.
        public bool Edged => id == "Axe" || id == "Pickaxe" || OneHanded;
        public bool OneHanded => id == AlliedSword || id == CentralSword;

        [Tooltip("Shovel, Pickaxe, Axe, FlareGun, AmmoCrate, MedicalKit, Toolbox, Bandages(.Medic), Binoculars.<side>, Sword.<side>, or Grenade.<type>.")]
        public string id;
        public GameObject model;
        public HeldStance stance;

        [Tooltip("Relative to the soldier's right hand bone.")]
        public Vector3 gripPosition;
        public Vector3 gripEuler;
        public float gripScale = 1f;

        [Tooltip("Where the first-person right hand closes on it.")]
        public HandGrips grips = new HandGrips();

        [Tooltip("First person: relative to the camera when the arms hold it (scale 0 = not fitted).")]
        public Vector3 fpPosition;
        public Vector3 fpEuler;
        public float fpScale;

        [Tooltip("The sword: on his belt while it is not in his hand, and what it hangs in there (the same place, always seen).")]
        public GameObject sheath;
        public Vector3 stowPosition; // relative to the hips
        public Vector3 stowEuler;
        public float stowScale = 1f;

        [Tooltip("Binoculars, periscope: lifted to the eyes with both hands while aiming (third person).")]
        public bool toEyes;

        [Tooltip("Between the two eyepieces, in the model's own space.")]
        public Vector3 eyePoint;

        [Tooltip("Where the left hand bone goes meanwhile, in the model's own space.")]
        public Vector3 leftHandPosition;
        public Vector3 leftHandEuler;
    }

    [Header("On every rifle, shotgun and submachine gun")]
    public GameObject alliedBayonet;
    public GameObject centralBayonet;

    [Header("Weapons and items in other players' hands (third person)")]
    public WorldWeapon[] worldWeapons = new WorldWeapon[0];
    public WorldItem[] worldItems = new WorldItem[0];

    public WorldItem GetItem(string id)
    {
        if (worldItems == null)
        {
            return null;
        }

        foreach (WorldItem item in worldItems)
        {
            if (item != null && item.model != null && item.id == id)
            {
                return item;
            }
        }

        return null;
    }

    public const string Periscope = "Periscope", AlliedPouch = "AmmoPouch.Allied", CentralPouch = "AmmoPouch.Central";
    public const string AlliedSword = "Sword.Allied", CentralSword = "Sword.Central";

    // Slot 3 as held in the hand: each side has its own sword.
    public static string ToolItemId(DigTool tool, Team team) =>
        tool == DigTool.Sword ? team == Team.CentralPowers ? CentralSword : AlliedSword : LoadoutData.GetDigToolName(tool);

    // Slot 4 and 5 equipment as held in the hand. Each side has its own
    // binoculars and ammo pouch, and the medic's dressing has the red cross on it.
    public const string Satchel = "GrenadeSatchel";

    public static string EquipmentItemId(EquipmentType equipment, Team team, PlayerClass playerClass)
    {
        switch (equipment)
        {
            case EquipmentType.Binoculars: return team == Team.CentralPowers ? "Binoculars.Central" : "Binoculars.Allied";
            case EquipmentType.Bandages when playerClass == PlayerClass.Medic: return "Bandages.Medic";
            case EquipmentType.Axe: return "Axe";
            case EquipmentType.FlareGun: return "FlareGun";
            case EquipmentType.CommandWhistle: return "Whistle";
            case EquipmentType.Morphine: return "Morphine";
            case EquipmentType.Periscope: return Periscope;
            case EquipmentType.MedicalKit: return "MedicalKit";
            case EquipmentType.Bandages: return "Bandages";
            case EquipmentType.GrenadeSatchel: return Satchel;
            case EquipmentType.AmmoCrate: return "AmmoCrate";
            case EquipmentType.Mortar: return "Mortar";
            case EquipmentType.AmmoPouch: return team == Team.CentralPowers ? CentralPouch : AlliedPouch;
            case EquipmentType.FragGrenade:
            case EquipmentType.SmokeGrenade:
            case EquipmentType.StickGrenade:
            case EquipmentType.IncendiaryGrenade: return GrenadeItemId(LoadoutData.GrenadeOf(equipment).Value);
            default: return "Toolbox";
        }
    }

    public static string GrenadeItemId(GrenadeType grenade) => "Grenade." + grenade;

    // This team's entry for the weapon, else one for either team, else the
    // team's plain rifle.
    public WorldWeapon GetWorld(WeaponId weapon, Team team)
    {
        WorldWeapon found = FindWorld(weapon, team);
        return found ?? (weapon != WeaponId.BoltAction ? FindWorld(WeaponId.BoltAction, team) : null);
    }

    // One that is carried low by the handle on top of it (the Sentry's), held like any other machine gun: for a man at a
    // bunker window. The left hand is where it was before it had the handle, under the fore-end: as on the gun it is
    // held like, so much further on (SoldierAnimationSetup.EliteGuns.cs: from, reach).
    public WorldWeapon AtTheShoulder(WorldWeapon gun)
    {
        if (gun == null || gun.grips == null || !gun.grips.fromAbove)
        {
            return gun;
        }

        bool huot = gun.weapon == WeaponId.Huot;
        WorldWeapon like = FindWorld(huot ? WeaponId.Mp18 : WeaponId.Mg42, gun.team);
        Vector3 reach = huot ? new Vector3(0f, 0.0165f, 0.1f) : new Vector3(0f, 0.012f, 0f);
        WorldWeapon held = gun.Copy(); // this one is everybody's
        held.grips.fromAbove = false;
        held.shoulder.x = Mathf.Max(held.shoulder.x, 0.08f); // clear of his shoulder plates, at ease

        if (like != null && like.grips != null)
        {
            held.grips.leftGrip = like.grips.leftGrip + reach;
            held.grips.leftOffset = like.grips.leftOffset;
            held.grips.leftEuler = like.grips.leftEuler;
            held.leftHandPosition = like.leftHandPosition + reach;
            held.leftHandEuler = like.leftHandEuler;
        }

        return held;
    }

    private WorldWeapon FindWorld(WeaponId weapon, Team team)
    {
        WorldWeapon anyTeam = null;

        if (worldWeapons == null)
        {
            return null;
        }

        foreach (WorldWeapon entry in worldWeapons)
        {
            if (entry == null || entry.model == null || entry.weapon != weapon)
            {
                continue;
            }

            if (entry.team == team)
            {
                return entry;
            }

            if (entry.team == Team.Neutral && anyTeam == null)
            {
                anyTeam = entry;
            }
        }

        return anyTeam;
    }

    // Hidden parts off, part materials on.
    public static void Dress(GameObject model, WeaponModel entry)
    {
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
        {
            if (entry.hiddenParts != null && System.Array.IndexOf(entry.hiddenParts, part.name) >= 0)
            {
                part.gameObject.SetActive(false);
            }

            if (entry.partMaterials == null)
            {
                continue;
            }

            foreach (PartMaterial swap in entry.partMaterials)
            {
                if (swap == null || swap.material == null || swap.part != part.name)
                {
                    continue;
                }

                foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = renderer.sharedMaterials;

                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = swap.material;
                    }

                    renderer.sharedMaterials = materials;
                }
            }
        }
    }

    private static WeaponVisuals cached;

    public static WeaponVisuals Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<WeaponVisuals>("WeaponVisuals");
        }

        return cached;
    }

    public WeaponModel Get(WeaponId weapon)
    {
        if (models == null)
        {
            return null;
        }

        foreach (WeaponModel entry in models)
        {
            if (entry != null && entry.weapon == weapon && entry.model != null)
            {
                return entry;
            }
        }

        return null;
    }

    public GameObject GetModel(WeaponId weapon)
    {
        WeaponModel entry = Get(weapon);
        return entry != null ? entry.model : null;
    }

    public float GetModelScale(WeaponId weapon)
    {
        WeaponModel entry = Get(weapon);
        return entry != null ? entry.modelScale : 1f;
    }

    public bool TryGetAimPose(WeaponId weapon, out Vector3 position, out Vector3 euler)
    {
        WeaponModel entry = Get(weapon);
        position = entry != null ? entry.aimPosition : Vector3.zero;
        euler = entry != null ? entry.aimEuler : Vector3.zero;
        return entry != null;
    }
}
