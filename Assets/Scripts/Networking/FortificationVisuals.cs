using UnityEngine;

// Placeholder prop prefabs (from the Stylized WW1 pack) used as fortification
// visuals. Loaded from Resources so no scene or Inspector wiring is needed.
public class FortificationVisuals : ScriptableObject
{
    public GameObject sandbags;
    public GameObject lowWire;
    public GameObject highWire;
    public GameObject trenchWall;
    public GameObject ammoCrate;
    public GameObject medCrate;
    public GameObject toolbox;
    [Tooltip("The same boxes shut: carried and thrown.")]
    public GameObject ammoShut;
    public GameObject medShut;
    [Tooltip("The Support's trench mortar and its bomb in the air (SoldierAnimationSetup.FieldGear.cs)")]
    public GameObject mortar;
    public GameObject mortarBomb;

    [Header("Trench Furniture")]
    [Tooltip("Prop_Trench_Planks_02")]
    public GameObject duckBoards;
    [Tooltip("Trench_Roof_01 (Set Up Trench Kit)")]
    public GameObject corrugatedRoof;
    [Tooltip("The bars and poles that hold it up (RoofSupports)")]
    public Material roofIron;
    [Tooltip("What is solid of a trench wall, bottom to top, measured from the model by Set Up Trench Kit: the bags are round at the ends, so between two walls there is a gap to shoot through")]
    public Bounds[] trenchWallSolid;
    [Tooltip("The two halves of the sandbags, in the order of FortificationManager.HalfLook (Set Up Trench Kit)")]
    public HalfWall[] sandbagHalves = new HalfWall[0];

    [System.Serializable]
    public class HalfWall
    {
        public GameObject left, right;
        [Tooltip("What is solid of each, a little smaller than what is seen")]
        public Bounds[] leftSolid, rightSolid;

        public GameObject Model(bool ofLeft) => ofLeft ? left : right;
        public Bounds[] Solid(bool ofLeft) => ofLeft ? leftSolid : rightSolid;
    }
    [Tooltip("Prop_Ladder_01")]
    public GameObject ladder;
    [Tooltip("Prop_Trench_Bridge_01")]
    public GameObject makeshiftFloor;
    [Tooltip("Trench_Step_01 (Set Up Trench Kit)")]
    public GameObject fireStep;
    [Tooltip("Dugout_01 (Set Up Dugout)")]
    public GameObject dugout;
    [Tooltip("What is solid of it but the earth: walls, roof, floor, front (Set Up Dugout)")]
    public Bounds[] dugoutSolid = new Bounds[0];
    public Bounds[] rubbleSolid = new Bounds[0];        // what fills its doorway when it is blown up
    [Tooltip("Trench_Timber_Old_01 to 03 (Set Up Trench Kit)")]
    public GameObject[] oldTrenchWalls = new GameObject[0];

    private static FortificationVisuals cached;

    public static FortificationVisuals Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<FortificationVisuals>("FortificationVisuals");
        }

        return cached;
    }

    // at: where it stands; no two neighbours of the old walls look the same.
    public GameObject GetPrefab(FortificationType type, Vector3 at = default)
    {
        switch (type)
        {
            case FortificationType.OldTrenchWall:
                return oldTrenchWalls.Length == 0 ? trenchWall : oldTrenchWalls[Mathf.Abs(Mathf.RoundToInt(at.x / 3f)) % oldTrenchWalls.Length];
            case FortificationType.Sandbags: return sandbags;
            case FortificationType.LowWire: return lowWire;
            case FortificationType.HighWire: return highWire;
            case FortificationType.TrenchWall: return trenchWall;
            case FortificationType.AmmoCrate: return ammoCrate;
            case FortificationType.MedCrate: return medCrate;
            case FortificationType.Toolbox: return toolbox != null ? toolbox : ammoCrate;
            case FortificationType.DuckBoards: return duckBoards;
            case FortificationType.CorrugatedRoof: return corrugatedRoof;
            case FortificationType.Ladder: return ladder;
            case FortificationType.MakeshiftFloor: return makeshiftFloor;
            case FortificationType.FireStep: return fireStep;
            case FortificationType.Dugout: return dugout;
            case FortificationType.Mortar: return mortar;
            default: return null;
        }
    }
}
