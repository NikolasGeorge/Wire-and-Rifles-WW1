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

    // Aim error as a radius in metres at the target ("ok accuracy"): small
    // up close, growing with range and with how fast the target moves. The
    // first round at a new target is the worst, settling over the next two.
    // Wider: the user wanted a quarter fewer of their shots to hit; 1.18 times as wide does
    // that on average, for a man standing or running from 20 to 110 m.
    public const float Wider = 1.18f;

    // An elite rifleman's (the user: his gun's full damage, but less accurate, or one burst was enough): at 40 m
    // he and his mates are then a quarter quicker than an ordinary crew, not a third or more.
    public const float RaiderWider = 1.5f;

    // accuracyScale (Inspector) scales it all: 1 = as tuned, 2 = twice as
    // wide (worse).
    public static float AimSpreadMetres(GarrisonRole role, float distance, float targetSpeed, int shotsAtTarget,
        float accuracyScale, EliteKind elite = EliteKind.None)
    {
        distance = Math.Max(0f, distance);
        float spread = role == GarrisonRole.Lmg ? 0.18f + 0.016f * distance : 0.12f + 0.012f * distance;
        spread += Math.Min(Math.Max(0f, targetSpeed), 7f) * 0.09f;

        float settle = shotsAtTarget <= 0 ? 1.4f : shotsAtTarget == 1 ? 1.15f : 1f;
        if (role == GarrisonRole.Rifleman && elite != EliteKind.None) spread *= RaiderWider;
        return spread * Wider * settle * Math.Max(0.05f, accuracyScale);
    }

    // Seconds to the next round. Riflemen work the bolt and re-aim: 2 to
    // 3.2 s. The LMG fires bursts (burstShotsLeft > 0: the next round of the
    // burst) with a pause after each. roll is 0..1.
    // An elite rifleman's gun loads itself: short bursts, with a rifleman's pause after each.
    public static float NextShotDelay(GarrisonRole role, bool burstShotsLeft, float roll, EliteKind elite = EliteKind.None)
    {
        roll = Clamp01(roll);

        if (role == GarrisonRole.Rifleman)
        {
            return burstShotsLeft && elite != EliteKind.None ? RaiderRoundInterval : 2f + 1.2f * roll;
        }

        return burstShotsLeft ? LmgRoundInterval : 1.4f + 0.8f * roll;
    }

    public const float LmgRoundInterval = 0.12f;
    public const float RaiderRoundInterval = 0.12f; // as fast as his gun goes (500 a minute)

    // The gunner, and an elite rifleman (the user's wish: the same, with fewer rounds).
    public static bool FiresBursts(GarrisonRole role, EliteKind elite) => role == GarrisonRole.Lmg || elite != EliteKind.None;

    // ---- Loading ----

    // He never runs out, but he has to load like everybody (the user, 25 December 2026): a rifleman after a clip, the
    // gunner after the Lewis's pan (the MG 08/15 looks different and counts the same), an elite as his own gun holds and
    // as long as it takes a player.
    public const int RifleClip = 5;

    public static int Magazine(GarrisonRole role, EliteKind elite, Team team)
    {
        return role == GarrisonRole.Rifleman && elite == EliteKind.None ? RifleClip : Math.Max(1, Gun(role, elite, team).clipSize);
    }

    public static float ReloadSeconds(GarrisonRole role, EliteKind elite, Team team)
    {
        bool rifle = role == GarrisonRole.Rifleman && elite == EliteKind.None;
        // The rifle he is seen with, not the one whose rounds he shoots.
        WeaponProfile gun = rifle ? WeaponProfiles.Get(team == Team.CentralPowers ? WeaponId.BoltAction : WeaponId.LeeEnfield) : Gun(role, elite, team);
        int rounds = Magazine(role, elite, team);
        return Math.Max(1f, gun.battlefield != null ? gun.battlefield.ReloadSeconds(0, rounds, gun.reloadTime) : gun.reloadTime);
    }

    // The last case has to fly first, from a rifle with its bolt; and his gun has to come up again.
    public static float ReloadAfter(GarrisonRole role, EliteKind elite) => FiresBursts(role, elite) ? 0.35f : 1.05f;
    public const float UpAfterReload = 0.35f;

    // Nothing to shoot at for a while: he fills it up if half of it is gone.
    public const float QuietSeconds = 3f;

    public static bool TopsUp(int rounds, int magazine, float quietFor) => quietFor >= QuietSeconds && rounds * 2 <= magazine;

    // ---- Suppressed by return fire ----

    // Enemy rounds cracking past his head (within NearMissMetres, hits too)
    // and blasts nearby rattle a soldier: level 0..1, weighted by what the
    // round could have done (a rifle near miss is about 0.5, an LMG round
    // 0.2), fading over 4 s from full. Suppressed, his aim opens up to 3x and
    // he takes up to 1.75x as long between shots (bursts are not slowed,
    // the pause after them is), so players can fire back to pin a window.
    // His own side never suppresses him.
    // As far round his head as round a player's: they stand 2.4 m apart, so whoever wants two windows quiet has to fire
    // at both (the user; at 3 m one was enough for both).
    public const float NearMissMetres = SuppressionRules.HeadRadius;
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

    // Pinned: he pulls his gun in and steps back from the window, head down, and only comes up again to shoot, so that
    // whoever fires at him sees it (the user, 25 December 2026). To look at only: what it does to his fire is above. He
    // needs one near miss of a rifle for it, and a second or more of quiet to come out of it.
    public const float PinnedAt = 0.45f;
    public const float CalmAt = 0.25f;

    public static bool IsPinned(bool was, float level) => level >= (was ? CalmAt : PinnedAt);

    // Up at the window this long before each shot or burst, down again this long after.
    public const float ComesUpSeconds = 0.45f;
    public const float GoesDownSeconds = 0.4f;

    // While pinned he ducks at the rounds that go on passing him, this often at most.
    public const float DuckInterval = 0.7f;

    // What his rounds do to a player's nerves on top of their damage: as that player weapon's (the gunner pins like a
    // Support's machine gun).
    public static float Pins(WeaponProfile gun) => gun.suppressionMultiplier > 0f ? gun.suppressionMultiplier : 1f;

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

    // A friendly ammo box in reach: no counting rounds. A rifleman takes only
    // this share of the time between shots; the gunner keeps his pauses, the
    // attackers' time to move, but his bursts are longer (BurstLength): the
    // user, 25 December 2026. (A med box heals him as it does a player.)
    public const float SuppliedDelayScale = 0.65f;

    public static float SuppliedDelay(GarrisonRole role, float delay, bool supplied, EliteKind elite = EliteKind.None)
    {
        return supplied && !FiresBursts(role, elite) ? delay * SuppliedDelayScale : delay;
    }

    // What a burst has more than the usual one goes ever wider, half as much again with each round: it is to
    // pin more than to hit (15% more hits, and a man in the open at 60 m pinned twice as long). round: 0 = its first.
    public const int UsualBurst = 7, RaiderBurst = 3;

    public static float LongBurstSpread(int round, GarrisonRole role = GarrisonRole.Lmg)
    {
        return Math.Min(3f, 1f + 0.5f * Math.Max(0, round - (role == GarrisonRole.Lmg ? UsualBurst : RaiderBurst) + 1));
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

    // Rounds in an LMG burst, 4 to 7, beside an ammo box 8 to 12; in an elite rifleman's 2 or 3, 4 or 5. roll is 0..1.
    public static int BurstLength(float roll, bool supplied = false, GarrisonRole role = GarrisonRole.Lmg)
    {
        if (role != GarrisonRole.Lmg) return (supplied ? 4 : 2) + (Clamp01(roll) >= 0.5f ? 1 : 0);
        return supplied ? Math.Min(12, 8 + (int)(Clamp01(roll) * 5f)) : Math.Min(UsualBurst, 4 + (int)(Clamp01(roll) * 4f));
    }

    // The player weapon whose rounds a soldier fires: riflemen hit like the
    // semi-auto rifle (a bolt-action body hit from a bunker was too much),
    // the gunner like the LMG.
    public static WeaponId WeaponOf(GarrisonRole role)
    {
        return role == GarrisonRole.Lmg ? WeaponId.Lmg : WeaponId.SemiAutoRifle;
    }

    // The gun he shoots with, as he has it: an elite's own, his side's.
    public static WeaponProfile Gun(GarrisonRole role, EliteKind elite, Team team)
    {
        EliteKit kit = EliteRules.Get(elite);
        return elite != EliteKind.None && EliteRules.Gun(kit, team) is WeaponId own ? EliteRules.Arm(WeaponProfiles.Get(own), kit) : WeaponProfiles.Get(WeaponOf(role));
    }

    // Damage of one round at a distance, the same as that player weapon's to
    // the body (WeaponProfiles), wherever it strikes: no headshots.
    public static float Damage(GarrisonRole role, float distance)
    {
        return WeaponProfiles.DamageAt(WeaponProfiles.Get(WeaponOf(role)), distance);
    }

    public static float MuzzleVelocity(GarrisonRole role)
    {
        return WeaponProfiles.Get(WeaponOf(role)).muzzleVelocity;
    }

    // Team supplies to man an empty post again, or to make an elite of the man at it.
    public static int ManCost(GarrisonRole role, int rifleCost, int lmgCost)
    {
        return Math.Max(0, role == GarrisonRole.Lmg ? lmgCost : rifleCost);
    }

    // ---- With a friendly toolbox in reach: elites (the user, 25 December 2026) ----

    // As a player of that class would be: the elite's health, looks and gun (the user's wish), with its damage and speed;
    // he aims no better than before. Till he is dead or the round is over.
    public static EliteKind EliteOf(GarrisonRole role) => role == GarrisonRole.Lmg ? EliteKind.Sentry : EliteKind.TrenchRaider;

    public static float Heal(float health, float amount) => Math.Min(Health, health + Math.Max(0f, amount));

    public static bool CanUpgrade(bool manned, EliteKind has, bool toolbox, bool playerAlive, Team playerTeam, Team postTeam,
        float distance, int supplies, int cost)
    {
        return manned && has == EliteKind.None && toolbox && playerAlive && playerTeam == postTeam && playerTeam != Team.Neutral
            && distance <= ManReach && supplies >= cost;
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
    // this rate (a man behind him gets about 1.4 s more), fights from there,
    // and goes back to his window once nothing has shown for TurnBackSeconds.
    // One of them turns; the others stay at their windows, unless the flanker
    // is still there well after (the user: they turned "like bots", all at once).
    // pace: GarrisonSenses.Pace, nobody is as quick as the man beside him.
    public const float FlankNoticeSeconds = 0.75f;
    public const float MateTurnsSeconds = 1.5f;
    public const float FlankTurnDegreesPerSecond = 240f;
    public const float BackTurnDegreesPerSecond = 130f;    // nothing there: in his own time
    public const float TurnBackSeconds = 7f;

    public static bool FlankerNoticed(float seenSince, float now, float pace = 1f, bool mateTurns = false)
    {
        return now - seenSince >= FlankNoticeSeconds * pace + (mateTurns ? MateTurnsSeconds : 0f);
    }

    // His head goes first, then the rest of him, and over a wide turn his gun is down.
    public const float HeadFirstSeconds = 0.2f;
    public const float GunDownDegrees = 30f;

    // One step of a turn from current to goal (degrees, -180..180), the short way round: he gets going, and slows
    // down before he is there. speed: degrees a second, kept from step to step. most: the fastest he gets.
    private const float TurnPull = 650f;

    public static float Turn(float current, float goal, ref float speed, float most, float seconds)
    {
        float left = NormalizeAngle(goal - current);

        if (seconds <= 0f)
        {
            return NormalizeAngle(current);
        }

        // What he can still stop from in time.
        float wanted = Math.Sign(left) * Math.Min(most, (float)Math.Sqrt(1.5f * TurnPull * Math.Abs(left)));
        float change = TurnPull * seconds;
        speed += Math.Max(-change, Math.Min(change, wanted - speed));
        float step = speed * seconds;

        if (Math.Abs(left) <= Math.Max(0.2f, Math.Abs(step)) && (step == 0f || Math.Sign(step) == Math.Sign(left) || left == 0f))
        {
            speed = 0f;
            return NormalizeAngle(goal);
        }

        return NormalizeAngle(current + step);
    }

    private static float Clamp01(float value)
    {
        return value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
