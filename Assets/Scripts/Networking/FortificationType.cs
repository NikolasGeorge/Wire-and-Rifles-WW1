// Whatever can be built or set down. New ones: DamageRules.MadeOf wants to know what they are of.
public enum FortificationType : byte
{
    Sandbags = 0,
    LowWire = 1,
    HighWire = 2,
    TrenchWall = 3,
    AmmoCrate = 4,
    MedCrate = 5,
    Toolbox = 6,

    // Trench furniture: walkable and climbable pieces rather than cover.
    DuckBoards = 7,
    CorrugatedRoof = 8,
    Ladder = 9,
    MakeshiftFloor = 10,
    FireStep = 11,

    // The map's own trench walls, rotten: a player's goes in their place.
    OldTrenchWall = 12,

    // A room in the ground his side can come in through (DugoutRules).
    Dugout = 13,

    // The Support's trench mortar (MortarRules): set down like a box, one a man.
    Mortar = 14
}
