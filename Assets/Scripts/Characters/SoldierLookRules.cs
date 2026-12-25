// What sets one soldier apart from the next: worked out from his seed (the
// one his name comes from), so everyone sees the same man and nothing is
// sent. What each class wears is in SoldierKit. Pure for unit tests.
public struct SoldierLooks
{
    public PlayerClass Class;
    public bool Cap;     // peaked cap for a helmet: officers
    public bool Net;     // a camouflage net over his helmet: the scout
    public bool Pack;    // pack on his back
    public float Mud;    // 0 clean .. 1 caked
    public uint Roll;    // for the odds and ends only some men carry
    public int Face;     // which of the faces is his (SoldierKit.Side.faces)
    public DigTool Tool; // what he digs with (his loadout, not his seed)
}

public static class SoldierLookRules
{
    public const int PackOneIn = 3;

    // packs: false for men who live in a bunker.
    public static SoldierLooks Get(PlayerClass playerClass, int seed, bool packs)
    {
        uint roll = Mix((uint)seed);
        bool officer = playerClass == PlayerClass.Officer;

        // The engineer's tools go on his back; some of the riflemen have a
        // pack as well. Medics and gunners have it all on the belt.
        bool sometimes = playerClass == PlayerClass.Assault || playerClass == PlayerClass.Scout;

        return new SoldierLooks
        {
            Class = playerClass,
            Cap = officer,
            Net = playerClass == PlayerClass.Scout,
            Pack = packs && (playerClass == PlayerClass.Engineer || (sometimes && (roll >> 8) % PackOneIn == 0)),
            Mud = ((roll >> 16) & 0xff) / 255f,
            Roll = roll,
            Face = (int)(Mix(roll + 0x51ED270Bu) % 10000u)
        };
    }

    // Whether this man is one of the "one in so many" with a certain thing;
    // each thing (by its place in the list) is its own draw.
    public static bool Carries(uint roll, int item, int oneIn)
    {
        return oneIn <= 1 || Mix(roll + (uint)item * 0x9E3779B9u) % (uint)oneIn == 0;
    }

    // Which of so many faces is his. They are in kinds of whiskers, each in every colour of hair; the
    // first kind is clean-shaven, and nobody has that by himself (only elites under a mask).
    public static int FaceAt(int face, int faces, int hairs) => hairs > 0 && faces > hairs ? hairs + face % (faces - hairs) : face % faces;

    private static uint Mix(uint x)
    {
        x ^= x >> 16;
        x *= 0x45d9f3bu;
        x ^= x >> 16;
        x *= 0x45d9f3bu;
        return x ^ (x >> 16);
    }
}
