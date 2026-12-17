using System;

// What other players see a soldier doing beyond where it is: crouching,
// aiming, sprinting, which item slot is in its hands (1-4), whether it is
// winding up a grenade, and how far it looks up or down. Packed into one ushort (flags and slot in the low byte,
// look pitch in 3 degree steps in the high byte)
// that the owner sends when it changes and the server syncs. Pure, so it is
// unit-tested in Tests/.
public static class SoldierPoseRules
{
    public const ushort CrouchBit = 1;
    public const ushort AimBit = 2;
    public const ushort SprintBit = 4;
    public const int SlotShift = 3;
    public const ushort SlotMask = 3 << SlotShift; // slot 1-4 stored as 0-3
    public const ushort CookBit = 32;               // grenade pin out, arm wound up
    public const ushort FlagMask = CrouchBit | AimBit | SprintBit | SlotMask | CookBit;

    public const float PitchStep = 3f;
    public const int MaxPitchSteps = 28; // 84 degrees, past the camera's 80

    // Camera pitch convention: positive looks down.
    public static ushort Pack(bool crouch, bool aim, bool sprint, float pitch, int heldSlot = 1, bool cooking = false)
    {
        int slot = Math.Max(1, Math.Min(4, heldSlot)) - 1;
        int flags = (crouch ? CrouchBit : 0) | (aim ? AimBit : 0) | (sprint ? SprintBit : 0) | (slot << SlotShift)
            | (cooking ? CookBit : 0);
        return (ushort)(flags | ((PitchSteps(pitch) & 0xFF) << 8));
    }

    public static int PitchSteps(float pitch)
    {
        if (float.IsNaN(pitch))
        {
            return 0;
        }

        double steps = Math.Round(pitch / PitchStep);
        return (int)Math.Max(-MaxPitchSteps, Math.Min(MaxPitchSteps, steps));
    }

    public static bool IsCrouching(ushort pose) => (pose & CrouchBit) != 0;
    public static bool IsAiming(ushort pose) => (pose & AimBit) != 0;
    public static bool IsSprinting(ushort pose) => (pose & SprintBit) != 0;
    public static bool IsCooking(ushort pose) => (pose & CookBit) != 0;
    public static int HeldSlot(ushort pose) => ((pose & SlotMask) >> SlotShift) + 1;

    public static float Pitch(ushort pose) => unchecked((sbyte)(pose >> 8)) * PitchStep;

    // Whatever a client sends: unknown flags dropped, pitch clamped.
    public static ushort Sanitize(ushort pose)
    {
        int steps = Math.Max(-MaxPitchSteps, Math.Min(MaxPitchSteps, (int)unchecked((sbyte)(pose >> 8))));
        return (ushort)((pose & FlagMask) | ((steps & 0xFF) << 8));
    }

    // A crouch/aim/sprint/slot/cook change goes out after flagInterval (crouch
    // moves the hitboxes, so it has to show quickly); a pitch-only change waits for
    // pitchInterval so looking around does not flood the server.
    public static bool ShouldSend(ushort sent, ushort current, float secondsSinceSend, float flagInterval, float pitchInterval)
    {
        if (sent == current)
        {
            return false;
        }

        bool flagsChanged = (sent & FlagMask) != (current & FlagMask);
        return secondsSinceSend >= (flagsChanged ? flagInterval : pitchInterval);
    }
}
