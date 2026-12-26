using System;

// What being pinned does to a man, and who gets the credit for it, as in Battlefield 1 (the user's rules, 25 December
// 2026; numbers from sym.gg/legacy, "weapon mechanics"): bullets close to his head build it up, under 54% it is only
// to be seen and heard, from there to 100% his gun shoots worse and his aim sways slowly, never in a jerk. The middle
// of his screen stays clear. Out of the gunner's sight it is over in half a second. Pure, unit-tested.
public static class SuppressionRules
{
    // ---- What builds it up ----

    // Metres round his head. How much, by how close: all of it at the head, half at the edge (ours; there it is only
    // known to be less further off). How much a round is worth at all: its damage at that range, times what the gun
    // makes of it (WeaponProfiles.suppressionMultiplier).
    public const float HeadRadius = 2.2f, AtTheEdge = 0.5f;

    public static float Nearness(float off) => off > HeadRadius ? 0f : 1f - (1f - AtTheEdge) * Math.Max(0f, off) / HeadRadius;

    // All that is fired at him is one pressure, 1 at the most: it wears off by so much a second for everybody together,
    // not for each of them. One rifle or submachine gun is gone again before the next round counts; two or three
    // pile up past the threshold (the user's wish). all: what everybody has built up, the one asked about too.
    public static float Added(float his, float all, float more) => his + Math.Min(Math.Max(0f, more), Math.Max(0f, 1f - all));

    public static float WornOff(float his, float all, float by) => all <= 0f ? 0f : Math.Max(0f, his - by * his / all);

    // His head over his feet.
    public static float HeadHeight(bool crouched) => crouched ? GarrisonRules.PlayerCrouchEye : GarrisonRules.PlayerStandEye;

    // ---- What it does to his gun ----

    // Nothing under this; from there evenly up to all of it.
    public const float Threshold = 0.54f;

    public static float Share(float level) => Clamp01((level - Threshold) / (1f - Threshold));

    // Degrees on top of the least and the widest spread; the rest are shares on top (1 = twice as much): spread with
    // every round, how fast that goes again, the kick up, aside, and of the first round of a burst. default = none.
    public struct Penalty
    {
        public float MinSpread, MaxSpread, PerShot, Close, Up, Aside, First;
    }

    // Battlefield 1's, by the kind of gun. Sym names no self-loading rifles: they have the pistols'. The flamethrower
    // has none: it hits what it reaches.
    public static Penalty On(WeaponId gun, float share)
    {
        share = Clamp01(share);
        Penalty most = default;

        switch (WeaponProfiles.KindOf(gun))
        {
            case WeaponId.BoltAction:
            case WeaponId.ScopedBoltAction:
            case WeaponId.TankGewehr: most = new Penalty { MinSpread = 0.5f, Up = 0.5f, Aside = 1f }; break;
            case WeaponId.Lmg: most = new Penalty { PerShot = 1f, Close = 1f, Up = 0.2f, Aside = 1f, First = 0.25f }; break;
            case WeaponId.Shotgun:
            case WeaponId.SawnOff: most = new Penalty { MaxSpread = 2f, PerShot = 1f, Close = 1f, Up = 0.5f, Aside = 1f }; break;
            case WeaponId.Mp18: most = new Penalty { PerShot = 1f, Close = 1f, Up = 0.5f, Aside = 1f, First = 0.25f }; break;
            case WeaponId.Pistol:
            case WeaponId.SemiAutoRifle: most = new Penalty { PerShot = 1f, Close = 1f, Up = 0.5f, Aside = 1f }; break;
        }

        return new Penalty
        {
            MinSpread = most.MinSpread * share, MaxSpread = most.MaxSpread * share, PerShot = most.PerShot * share, Close = most.Close * share,
            Up = most.Up * share, Aside = most.Aside * share, First = most.First * share
        };
    }

    // ---- What he sees ----

    // Degrees his aim wanders to either side at the very most: half a metre at 45 m. From the hip next to nothing.
    public const float SwayDegrees = 0.65f, HipShare = 0.3f;

    // zoom: LookRules.ZoomScale (1 = none). Through a telescope less in degrees, but more of what he sees.
    public static float Sway(float share, float aim, float zoom)
    {
        return SwayDegrees * Clamp01(share) * (HipShare + (1f - HipShare) * Clamp01(aim)) * (float)Math.Pow(Math.Max(0.001f, Math.Min(1f, zoom)), 0.3);
    }

    // It swells and dies down over these seconds, whatever the fire, his sights and his cover do: no jerk. There is no
    // tremble with it: that one was what shook his view about, nine times as quick as this.
    public const float SwayIn = 0.5f, SwayOut = 0.4f;

    // Where it has wandered to at that moment, -1 to 1 each way: a round of four seconds or so, never the same twice.
    public static void Wander(float seconds, out float up, out float aside)
    {
        double t = seconds * 2.0 * Math.PI;
        up = (float)(0.65 * Math.Sin(t * 0.23) + 0.35 * Math.Sin(t * 0.41 + 1.3));
        aside = (float)(0.65 * Math.Sin(t * 0.19 + 0.7) + 0.35 * Math.Sin(t * 0.37 + 2.1));
    }

    // The dark round the edges: strength and softness of the vignette, from the first round on: he sees it coming. The
    // middle third stays as it was.
    public const float EdgesDark = 0.5f, EdgesSoft = 0.4f;

    public static float Edges(float level) => EdgesDark * Clamp01(level);

    // ---- Out of the gunner's sight ----

    public const float HiddenDrain = 4f;      // so many times quicker it wears off
    public const float HiddenShare = 0.25f;   // of what goes on passing over him
    public const float HiddenEase = 0.17f;    // seconds, in place of 0.9 in the open

    // Who has not fired at him for so long (dead, gone, looking elsewhere) no longer keeps him in the open.
    public const float GunnerForgotten = 2f;

    // What stands within this of the gun is the gunner's cover, not his.
    public const float GunnersOwn = 1.2f;

    // ---- Credit: he kept him down while somebody else got him ----

    public const int AssistPoints = 50;
    public const int AssistRounds = 4;           // steady fire; no single lucky shot
    public const float AssistLevel = 0.9f, AssistSeconds = 3f;

    // One man's fire at another, as the server counts it.
    public struct Spell
    {
        private float amount, last, pinnedAt;
        private int rounds;
        private bool pinned;

        // weight: as in PlayerSuppression, the round's damage times what the gun makes of it.
        public void Add(float weight, float now, float perDamage, float decayPerSecond)
        {
            amount = Math.Max(0f, amount - Math.Max(0f, now - last) * decayPerSecond);
            if (amount <= 0f) rounds = 0;
            amount = Math.Min(1f, amount + Math.Max(0f, weight) * perDamage);
            last = now;
            rounds++;

            if (rounds >= AssistRounds && amount >= AssistLevel)
            {
                pinned = true;
                pinnedAt = now;
            }
        }

        public bool Counts(float now) => pinned && now - pinnedAt <= AssistSeconds;
    }

    private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}
