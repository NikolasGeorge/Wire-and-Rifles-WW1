using System;

// What a garrison soldier carries.
public enum GarrisonRole : byte
{
    Rifleman = 0,
    Lmg = 1
}

// Rules for the garrison posts (GarrisonManager): stationary soldiers at
// bunker windows who defend their own side. No Unity dependency, so the
// test project compiles this file directly.
public static class GarrisonRules
{
    public const float Health = 100f;

    // Holding the interact key this long at an empty post mans it again.
    public const float ManHoldSeconds = 2.5f;

    // How close (feet to feet) a player has to stand to man a post.
    public const float ManReach = 2.6f;

    // A soldier only watches out of his own window: this far either side of
    // the way it faces at most, whatever the window allows.
    public const float MaxArcDegrees = 75f;

    // How far up or down he can aim.
    public const float MaxPitchUp = 25f;
    public const float MaxPitchDown = 35f;

    // Where on a standing target he aims: chest, or now and then the head.
    public const float ChestHeight = 1.2f;

    public static float Range(GarrisonRole role) => role == GarrisonRole.Lmg ? 120f : 150f;

    // How long a soldier watches a new target before the first round goes:
    // a moment to spot and settle, a little longer at range.
    public static float ReactionSeconds(GarrisonRole role, float distance)
    {
        float baseSeconds = role == GarrisonRole.Lmg ? 0.85f : 0.7f;
        return baseSeconds + Math.Max(0f, distance) * 0.004f;
    }

    // Aim error as a radius in metres at the target ("ok accuracy"): small
    // up close, growing with range and with how fast the target moves. The
    // first round at a new target is the worst, settling over the next two.
    // Wider: the user wanted a quarter fewer of their shots to hit; 1.18 times as wide does
    // that on average, for a man standing or running from 20 to 110 m.
    public const float Wider = 1.18f;

    // accuracyScale (Inspector) scales it all: 1 = as tuned, 2 = twice as
    // wide (worse).
    public static float AimSpreadMetres(GarrisonRole role, float distance, float targetSpeed, int shotsAtTarget,
        float accuracyScale)
    {
        distance = Math.Max(0f, distance);
        float spread = role == GarrisonRole.Lmg ? 0.18f + 0.016f * distance : 0.12f + 0.012f * distance;
        spread += Math.Min(Math.Max(0f, targetSpeed), 7f) * 0.09f;

        float settle = shotsAtTarget <= 0 ? 1.4f : shotsAtTarget == 1 ? 1.15f : 1f;
        return spread * Wider * settle * Math.Max(0.05f, accuracyScale);
    }

    // Seconds to the next round. Riflemen work the bolt and re-aim: 2 to
    // 3.2 s. The LMG fires bursts (burstShotsLeft > 0: the next round of the
    // burst) with a pause after each. roll is 0..1.
    public static float NextShotDelay(GarrisonRole role, bool burstShotsLeft, float roll)
    {
        roll = Clamp01(roll);

        if (role == GarrisonRole.Rifleman)
        {
            return 2f + 1.2f * roll;
        }

        return burstShotsLeft ? LmgRoundInterval : 1.4f + 0.8f * roll;
    }

    public const float LmgRoundInterval = 0.12f;

    // ---- Suppressed by return fire ----

    // Enemy rounds cracking past his head (within NearMissMetres, hits too)
    // and blasts nearby rattle a soldier: level 0..1, weighted by what the
    // round could have done (a rifle near miss is about 0.5, an LMG round
    // 0.2), fading over 4 s from full. Suppressed, his aim opens up to 3x and
    // he takes up to 1.75x as long between shots (bursts are not slowed,
    // the pause after them is), so players can fire back to pin a window.
    // His own side never suppresses him.
    public const float NearMissMetres = 3f;
    public const float SuppressionPerDamage = 0.005f;
    public const float SuppressionDecayPerSecond = 0.25f;
    public const float SuppressedSpreadScale = 2f;
    public const float SuppressedDelayScale = 0.75f;

    public static float AddSuppression(float level, float potentialDamage)
    {
        return Clamp01(level + Math.Max(0f, potentialDamage) * SuppressionPerDamage);
    }

    // A blast: strength 1 at the centre, 0 at the edge of its reach.
    public static float AddBlastSuppression(float level, float strength)
    {
        return Clamp01(level + Clamp01(strength));
    }

    public static float DecaySuppression(float level, float seconds)
    {
        return Math.Max(0f, level - Math.Max(0f, seconds) * SuppressionDecayPerSecond);
    }

    public static float SuppressedSpread(float spread, float level)
    {
        return spread * (1f + SuppressedSpreadScale * Clamp01(level));
    }

    public static float SuppressedDelay(float delay, float level)
    {
        return delay * (1f + SuppressedDelayScale * Clamp01(level));
    }

    // ---- Shooting through smoke ----

    // Half as accurate: of the shots whose line goes through a smoke cloud at
    // all (SmokeRules) this share is aimed as usual, the rest well to one
    // side. chance and side are 0..1 rolls; the answer is metres off to the
    // side at the target, 0 = aimed as usual.
    public const float SmokeAccuracy = 0.5f;

    public static float SmokeAimOff(float chance, float side)
    {
        if (chance < SmokeAccuracy)
        {
            return 0f;
        }

        float way = Clamp01(side) * 2f - 1f;
        return way < 0f ? -0.9f + 0.9f * way : 0.9f + 0.9f * way;
    }

    public static bool Suppresses(Team shooterTeam, Team postTeam)
    {
        return shooterTeam != postTeam;
    }

    // ---- Supply boxes ----

    // A friendly ammo box in reach: no counting rounds, so he takes only
    // this share of the time between shots or bursts. (A med box heals him
    // as it does a player.)
    public const float SuppliedDelayScale = 0.65f;

    public static float SuppliedDelay(float delay, bool supplied)
    {
        return supplied ? delay * SuppliedDelayScale : delay;
    }

    public static float Heal(float health, float amount)
    {
        return Math.Min(Health, health + Math.Max(0f, amount));
    }

    // ---- Where he stands, so his gun stays inside ----

    // Metres from his post to the middle of the window.
    public const float WindowDistance = 0.45f;

    // At ease he stands this far back and to the right of his post, or his
    // rifle, held across him to the left, sticks out through the wall
    // (measured at every kind of window: none does from here).
    public const float AtEaseBack = 0.45f;
    public const float AtEaseRight = 0.15f;

    // His body from his post, in the window's own directions. yaw: the way
    // he faces from the window's, degrees, right positive. aim: 0 at ease ..
    // 1 aiming. Aiming aside he goes round the window the other way, so the
    // barrel still runs out through the middle of it; turned right round to
    // a flanker he stands clear of the wall. To look at only (clients): the
    // server's man fires from his post.
    public static void Stand(float yaw, float aim, out float right, out float forward)
    {
        float turned = NormalizeAngle(yaw);
        aim = Clamp01(aim);

        // Out of the window .. well past what can be seen through it.
        float away = Clamp01((Math.Abs(turned) - 50f) / 30f);
        double radians = Math.Max(-60f, Math.Min(60f, turned)) * Math.PI / 180.0;
        float asideRight = -WindowDistance * (float)Math.Sin(radians);
        float asideForward = WindowDistance * (1f - (float)Math.Cos(radians));

        right = (asideRight * aim + AtEaseRight * (1f - aim)) * (1f - away);
        forward = (asideForward * aim - AtEaseBack * (1f - aim)) * (1f - away) - AtEaseBack * 1.1f * away;
    }

    // ---- At the window, as a player would be ----

    // A player's eye above the feet (Player prefab: camera 1.6 m, crouch
    // takes off 30% of the 1.8 m capsule). GarrisonManager reads the real
    // ones from the prefab; these are the fallback.
    public const float PlayerStandEye = 1.6f;
    public const float PlayerCrouchEye = 1.06f;

    private const float WindowMargin = 0.05f;

    // A player at that window stands if his eye is in the opening, crouches
    // if standing would put his head over it and crouching does not, and
    // otherwise takes whichever leaves his eye nearer the opening.
    public static bool ChooseCrouch(float windowLow, float windowHigh, float standEye, float crouchEye)
    {
        if (Fits(standEye, windowLow, windowHigh))
        {
            return false;
        }

        if (Fits(crouchEye, windowLow, windowHigh))
        {
            return true;
        }

        return OutBy(crouchEye, windowLow, windowHigh) < OutBy(standEye, windowLow, windowHigh);
    }

    // Where his shots leave from: his eye in that stance, brought into the
    // opening if it is just off it (he leans to see out), never above it.
    public static float EyeAt(bool crouch, float standEye, float crouchEye, float windowLow, float windowHigh)
    {
        float eye = crouch ? crouchEye : standEye;
        float low = windowLow + WindowMargin;
        float high = windowHigh - WindowMargin;
        return low <= high ? Math.Min(Math.Max(eye, low), high) : (windowLow + windowHigh) * 0.5f;
    }

    private static bool Fits(float eye, float windowLow, float windowHigh)
    {
        return eye >= windowLow + WindowMargin && eye <= windowHigh - WindowMargin;
    }

    private static float OutBy(float eye, float windowLow, float windowHigh)
    {
        return eye < windowLow + WindowMargin ? windowLow + WindowMargin - eye
            : eye > windowHigh - WindowMargin ? eye - (windowHigh - WindowMargin) : 0f;
    }

    // Rounds in an LMG burst, 4 to 7. roll is 0..1.
    public static int BurstLength(float roll)
    {
        return Math.Min(7, 4 + (int)(Clamp01(roll) * 4f));
    }

    // The player weapon whose rounds a soldier fires: riflemen hit like the
    // semi-auto rifle (a bolt-action body hit from a bunker was too much),
    // the gunner like the LMG.
    public static WeaponId WeaponOf(GarrisonRole role)
    {
        return role == GarrisonRole.Lmg ? WeaponId.Lmg : WeaponId.SemiAutoRifle;
    }

    // Damage of one round at a distance, the same as that player weapon's to
    // the body (WeaponProfiles), wherever it strikes: no headshots.
    public static float Damage(GarrisonRole role, float distance)
    {
        WeaponProfile profile = WeaponProfiles.Get(WeaponOf(role));

        if (distance <= profile.closeRangeEnd)
        {
            return profile.damageClose;
        }

        return distance <= profile.midRangeEnd ? profile.damageMid : profile.damageLong;
    }

    public static float MuzzleVelocity(GarrisonRole role)
    {
        return WeaponProfiles.Get(WeaponOf(role)).muzzleVelocity;
    }

    // Team supplies to man an empty post again.
    public static int ManCost(GarrisonRole role, int rifleCost, int lmgCost)
    {
        return Math.Max(0, role == GarrisonRole.Lmg ? lmgCost : rifleCost);
    }

    // Which posts are manned this round: every post in Conquest; in Attack
    // and Secure only the defenders' (the attackers' own rear is not where
    // the fight is, and posts there would only shoot at nothing).
    public static bool PostActive(Team postTeam, bool attackRound, Team attacker)
    {
        if (postTeam == Team.Neutral)
        {
            return false;
        }

        return !attackRound || postTeam != attacker;
    }

    // Garrisons only fight while the round counts (and in warmup's free
    // play), never over the deploy screen or the result banner.
    public static bool PhaseFires(RoundPhase phase)
    {
        return phase == RoundPhase.Live || phase == RoundPhase.Warmup;
    }

    // Whether a player may man this post now.
    public static bool CanMan(bool postActive, bool postManned, bool playerAlive, Team playerTeam, Team postTeam,
        float distance, int supplies, int cost)
    {
        return postActive && !postManned && playerAlive && playerTeam != Team.Neutral && playerTeam == postTeam
            && distance <= ManReach && supplies >= cost;
    }

    // Signed yaw in degrees, -180..180.
    public static float NormalizeAngle(float degrees)
    {
        degrees %= 360f;

        if (degrees > 180f)
        {
            degrees -= 360f;
        }
        else if (degrees < -180f)
        {
            degrees += 360f;
        }

        return degrees;
    }

    // Inside the window's arc: yaw relative to the post's facing (positive
    // to the right), the arc's limits to the left and right.
    public static bool InArc(float relativeYaw, float arcLeft, float arcRight)
    {
        float yaw = NormalizeAngle(relativeYaw);
        return yaw >= -Math.Min(arcLeft, MaxArcDegrees) && yaw <= Math.Min(arcRight, MaxArcDegrees);
    }

    public static bool InPitch(float pitchUp)
    {
        return pitchUp <= MaxPitchUp && pitchUp >= -MaxPitchDown;
    }

    // ---- Turning to a flanker ----

    // An enemy he can see who is outside the way he faces (beside or behind
    // the bunker, seen through another opening) must stay in sight this
    // long before he starts to turn: flanking is a reward. He then turns at
    // this rate (a man behind him gets about 0.9 s more), fights from there,
    // and goes back to his window once nothing has shown for TurnBackSeconds.
    public const float FlankNoticeSeconds = 0.75f;
    public const float FlankTurnDegreesPerSecond = 210f;
    public const float TurnBackSeconds = 8f;

    public static bool FlankerNoticed(float seenSince, float now)
    {
        return now - seenSince >= FlankNoticeSeconds;
    }

    // One step of a turn from current to goal (degrees, -180..180), at most
    // maxStep, the short way round.
    public static float StepTurn(float current, float goal, float maxStep)
    {
        float delta = NormalizeAngle(goal - current);

        if (Math.Abs(delta) <= Math.Max(0f, maxStep))
        {
            return NormalizeAngle(goal);
        }

        return NormalizeAngle(current + Math.Sign(delta) * maxStep);
    }

    // Lower is better: the nearest target, but a soldier keeps the man he is
    // already on unless another is much closer.
    public static float TargetScore(float distance, bool isCurrentTarget)
    {
        return distance * (isCurrentTarget ? 0.6f : 1f);
    }

    private static float Clamp01(float value)
    {
        return value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
