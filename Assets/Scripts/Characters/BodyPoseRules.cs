using System;

// One moment of a falling body as it goes over the network (BodySync): where
// his hips are and how each limb is turned, 61 bytes, 71 with his gun. Pure for
// unit tests: places are three floats, turns four.
public static class BodyPoseRules
{
    public const int Limbs = 11;

    // Two a frame are too many and five a second would show.
    public const float SendsPerSecond = 15f;

    // How far behind the newest one the others play it, so the next has come by
    // the time it is needed.
    public const float PlayBehind = 0.1f;

    // No word for this long: whoever led the body is gone, and it falls on by itself.
    public const float GivenUpAfter = 0.8f;

    // After something here has thrown him about, what is still on its way from
    // before that is not listened to.
    public const float DeafAfterThrow = 0.3f;

    // Hips, limbs, and the gun last.
    public sealed class Pose
    {
        public float SentAt;
        public bool Last;    // he lies still: this is how
        public bool HasGun;
        public readonly float[] At = new float[3];
        public readonly float[] GunAt = new float[3];
        public readonly float[] Turns = new float[(Limbs + 1) * 4];
    }

    public const int LeastBytes = 1 + 4 + 12 + Limbs * 4;
    public const int MostBytes = LeastBytes + 6 + 4;

    public static byte[] Write(Pose pose)
    {
        var bytes = new byte[pose.HasGun ? MostBytes : LeastBytes];
        int at = 0;
        bytes[at++] = (byte)((pose.Last ? 1 : 0) | (pose.HasGun ? 2 : 0));
        Put(bytes, ref at, BitConverter.GetBytes(pose.SentAt));

        for (int i = 0; i < 3; i++)
        {
            Put(bytes, ref at, BitConverter.GetBytes(pose.At[i]));
        }

        for (int i = 0; i < Limbs; i++)
        {
            Put(bytes, ref at, BitConverter.GetBytes(PackTurn(pose.Turns, i * 4)));
        }

        if (pose.HasGun)
        {
            // In centimetres from his hips.
            for (int i = 0; i < 3; i++)
            {
                double off = Math.Round((pose.GunAt[i] - pose.At[i]) * 100.0);
                Put(bytes, ref at, BitConverter.GetBytes((short)Math.Max(short.MinValue, Math.Min(short.MaxValue, off))));
            }

            Put(bytes, ref at, BitConverter.GetBytes(PackTurn(pose.Turns, Limbs * 4)));
        }

        return bytes;
    }

    // False = nonsense: it comes from another player's machine.
    public static bool TryRead(byte[] bytes, out Pose pose)
    {
        pose = null;

        if (bytes == null || bytes.Length != LeastBytes && bytes.Length != MostBytes
            || (bytes[0] & 2) != 0 != (bytes.Length == MostBytes))
        {
            return false;
        }

        var read = new Pose { Last = (bytes[0] & 1) != 0, HasGun = (bytes[0] & 2) != 0, SentAt = BitConverter.ToSingle(bytes, 1) };
        int at = 5;

        if (!Fine(read.SentAt))
        {
            return false;
        }

        for (int i = 0; i < 3; i++, at += 4)
        {
            read.At[i] = BitConverter.ToSingle(bytes, at);

            if (!Fine(read.At[i]))
            {
                return false;
            }
        }

        for (int i = 0; i < Limbs; i++, at += 4)
        {
            UnpackTurn(BitConverter.ToUInt32(bytes, at), read.Turns, i * 4);
        }

        if (read.HasGun)
        {
            for (int i = 0; i < 3; i++, at += 2)
            {
                read.GunAt[i] = read.At[i] + BitConverter.ToInt16(bytes, at) * 0.01f;
            }

            UnpackTurn(BitConverter.ToUInt32(bytes, at), read.Turns, Limbs * 4);
        }

        pose = read;
        return true;
    }

    private static bool Fine(float value) => !float.IsNaN(value) && Math.Abs(value) < 100000f;

    private static void Put(byte[] into, ref int at, byte[] what)
    {
        Buffer.BlockCopy(what, 0, into, at, what.Length);
        at += what.Length;
    }

    // A turn in 32 bits: the largest of its four numbers is left out (they make
    // one together) and the others have ten bits each, within 0.2 degrees.
    private const float Most = 0.70710678f;

    public static uint PackTurn(float[] from, int at)
    {
        int largest = 0;

        for (int i = 1; i < 4; i++)
        {
            if (Math.Abs(from[at + i]) > Math.Abs(from[at + largest]))
            {
                largest = i;
            }
        }

        float sign = from[at + largest] < 0f ? -1f : 1f;
        uint packed = (uint)largest;

        for (int i = 0; i < 4; i++)
        {
            if (i != largest)
            {
                float share = Math.Max(0f, Math.Min(1f, (from[at + i] * sign / Most + 1f) * 0.5f));
                packed = (packed << 10) | (uint)Math.Round(share * 1023f);
            }
        }

        return packed;
    }

    public static void UnpackTurn(uint packed, float[] into, int at)
    {
        int largest = (int)(packed >> 30);
        float rest = 1f;
        int shift = 20;

        for (int i = 0; i < 4; i++)
        {
            if (i == largest)
            {
                continue;
            }

            float value = (((packed >> shift) & 1023u) / 1023f * 2f - 1f) * Most;
            into[at + i] = value;
            rest -= value * value;
            shift -= 10;
        }

        into[at + largest] = (float)Math.Sqrt(Math.Max(0f, rest));
    }

    // From where this screen has him to where the one that leads has him: the
    // further, the longer it takes, so he only seems to fly a little slower.
    public static float EaseSeconds(float metres) => Math.Max(0.25f, Math.Min(0.9f, metres / 3f));
}
