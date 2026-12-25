using System;
using System.Collections.Generic;

// How a gun is heard, with no Unity dependency so the test project compiles
// this file directly: other people's shots by distance, and at which moment of
// a reload what is heard (the moments of HeldActionRules, so ear and eye agree).

// Saved in Resources/WeaponSounds by number: new ones go last.
public enum GunSound : byte
{
    BoltOpen,
    ClipIn,
    BoltShut,
    MagazineOut,
    MagazineIn,
    BreechShut,
    Round, // one shell pushed in
    Pump   // back and forth
}

public struct GunSoundMoment
{
    public GunSound Sound;
    public float At; // seconds from the start
}

public static class GunSoundRules
{
    // From here on the recording made from far off is played.
    public const float FarFrom = 60f;

    // From here on the air takes the sharpness out of it.
    public const float MuffledFrom = 30f;

    // Of other people's shots as many are heard at once; a new one takes the place of the
    // faintest (a machine gun's own echoes would use up every voice there is).
    public const int MostAtOnce = 24;

    // How loud somebody else's shot is against one's own: half at halfAt metres, a third at
    // twice that, and so on. (It used to be one over the metres: 0.01 at 100 m.)
    public static float Loudness(float metres, float halfAt)
    {
        return 1f / (1f + Math.Max(0f, metres) / Math.Max(0.1f, halfAt));
    }

    // Highest pitch that still comes through, in hertz.
    public static float Cutoff(float metres)
    {
        return 22000f / (1f + Math.Max(0f, metres) / 40f);
    }

    // Everything heard during a reload, in order. rounds: loaded one by one, that many;
    // 0 = a clip (bolt actions), a magazine, or all of it from the top at once.
    public static List<GunSoundMoment> Reload(float seconds, int rounds, bool boltAction, bool magazine)
    {
        var moments = new List<GunSoundMoment>();
        void Add(GunSound sound, float share) => moments.Add(new GunSoundMoment { Sound = sound, At = share * seconds });

        if (rounds > 0)
        {
            for (int i = 0; i < rounds; i++)
            {
                Add(GunSound.Round, (i + HeldActionRules.RoundHome) / rounds);
            }
        }
        else if (boltAction)
        {
            Add(GunSound.BoltOpen, HeldActionRules.ClipBoltOpen);
            Add(GunSound.ClipIn, HeldActionRules.ClipHome);
            Add(GunSound.BoltShut, HeldActionRules.ClipBoltShut);
        }
        else if (magazine)
        {
            Add(GunSound.MagazineOut, HeldActionRules.MagazineOut);
            Add(GunSound.MagazineIn, HeldActionRules.MagazineHome);
            Add(GunSound.BreechShut, HeldActionRules.MagazineBreechShut);
        }
        else
        {
            Add(GunSound.MagazineOut, 0.1f);
            Add(GunSound.ClipIn, HeldActionRules.RoundHome);
            Add(GunSound.BreechShut, 0.93f);
        }

        return moments;
    }
}
