using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GarrisonSensesTests
    {
        private static float Notice(float distance, float speed = 0f, bool crouched = false, bool shot = false, bool smoke = false)
            => GarrisonSenses.NoticeSeconds(distance, speed, crouched, shot, smoke);

        [Test]
        public void WhoHidesIsNoticedLater()
        {
            Assert.That(Notice(80f, 6f), Is.LessThan(Notice(80f, 3f)), "a man running");
            Assert.That(Notice(80f, 3f), Is.LessThan(Notice(80f)), "walking");
            Assert.That(Notice(80f), Is.LessThan(Notice(80f, crouched: true)), "standing still");
            Assert.That(Notice(80f, crouched: true, shot: true), Is.LessThan(Notice(80f, 6f)), "his own shot gives him away");
            Assert.That(Notice(30f, 3f, smoke: true), Is.GreaterThan(Notice(30f, 3f) * 2f));
        }

        [Test]
        public void NearNobodyHidesAndNobodyIsSafeForEver()
        {
            Assert.That(Notice(8f, crouched: true) + GarrisonSenses.AimSeconds(GarrisonRole.Rifleman, false), Is.LessThan(1f));
            Assert.That(Notice(150f, crouched: true, smoke: true), Is.EqualTo(GarrisonSenses.LongestSeconds));
            Assert.That(GarrisonSenses.LongestSeconds + GarrisonSenses.AimSeconds(GarrisonRole.Rifleman, false), Is.LessThanOrEqualTo(3f));
        }

        [Test]
        public void HeIsReadyWhereTheManWentAndNotElsewhere()
        {
            Assert.That(GarrisonSenses.Expected(1f, 5f), Is.True);
            Assert.That(GarrisonSenses.Expected(4f, 1f), Is.True, "far off, the gun hardly moves");
            Assert.That(GarrisonSenses.Expected(4f, 6f), Is.False);

            // Time for a man's reaction, all the same.
            float again = GarrisonSenses.ExpectedSeconds + GarrisonSenses.AimSeconds(GarrisonRole.Rifleman, true);
            Assert.That(again, Is.InRange(0.45f, 0.6f));
            Assert.That(again, Is.LessThan(Notice(20f) + GarrisonSenses.AimSeconds(GarrisonRole.Rifleman, false)));
        }

        [Test]
        public void EachTakesAnotherManButTheNearDangerFirst()
        {
            float Score(float metres, bool his = false, bool mates = false, int around = 0, GarrisonRole role = GarrisonRole.Rifleman)
                => GarrisonSenses.TargetScore(role, metres, his, mates, around);

            Assert.That(Score(50f, his: true), Is.LessThan(Score(40f)));
            Assert.That(Score(50f, his: true), Is.GreaterThan(Score(20f)));

            // Two at the same distance: the second man at the windows leaves the first one's alone, and then stays with his.
            Assert.That(Score(40f, mates: true), Is.GreaterThan(Score(45f)));
            Assert.That(Score(45f, his: true), Is.LessThan(Score(40f, mates: true)));
            Assert.That(Score(20f, mates: true), Is.LessThan(Score(60f)), "one right before them");

            Assert.That(Score(50f, around: 3, role: GarrisonRole.Lmg), Is.LessThan(Score(40f, role: GarrisonRole.Lmg)));
            Assert.That(Score(50f, around: 3), Is.EqualTo(Score(50f)), "only the gunner");
        }

        [Test]
        public void NobodyIsAsQuickAsTheManBesideHim()
        {
            for (int post = 0; post < 54; post++)
            {
                Assert.That(GarrisonSenses.Pace(post), Is.InRange(0.85f, 1.2f));
                Assert.That(GarrisonSenses.Pace(post), Is.Not.EqualTo(GarrisonSenses.Pace(post + 1)));
                Assert.That(GarrisonSenses.Pace(post), Is.Not.EqualTo(GarrisonSenses.Pace(post + 2)));
            }
        }

        [Test]
        public void EveryGunIsLoadedAsItIs()
        {
            int Rounds(GarrisonRole role, EliteKind elite, Team team) => GarrisonRules.Magazine(role, elite, team);
            float Takes(GarrisonRole role, EliteKind elite, Team team) => GarrisonRules.ReloadSeconds(role, elite, team);

            foreach (Team team in new[] { Team.AlliedPowers, Team.CentralPowers })
            {
                Assert.That(Rounds(GarrisonRole.Rifleman, EliteKind.None, team), Is.EqualTo(5));
                Assert.That(Rounds(GarrisonRole.Lmg, EliteKind.None, team), Is.EqualTo(47));
                Assert.That(Rounds(GarrisonRole.Rifleman, EliteKind.TrenchRaider, team), Is.EqualTo(20));
                Assert.That(Takes(GarrisonRole.Rifleman, EliteKind.None, team), Is.InRange(3f, 4f));
                Assert.That(Takes(GarrisonRole.Lmg, EliteKind.None, team), Is.EqualTo(4.2f).Within(0.01f));
                Assert.That(Takes(GarrisonRole.Rifleman, EliteKind.TrenchRaider, team), Is.EqualTo(3.8f).Within(0.01f));
            }

            Assert.That(Rounds(GarrisonRole.Lmg, EliteKind.Sentry, Team.AlliedPowers), Is.EqualTo(100), "Huot, like the MG 15");
            Assert.That(Rounds(GarrisonRole.Lmg, EliteKind.Sentry, Team.CentralPowers), Is.EqualTo(100), "MG 15");
        }

        [Test]
        public void HeFillsItUpWhenItIsQuiet()
        {
            Assert.That(GarrisonRules.TopsUp(2, 5, 4f), Is.True);
            Assert.That(GarrisonRules.TopsUp(3, 5, 4f), Is.False, "not for a round or two");
            Assert.That(GarrisonRules.TopsUp(2, 5, 1f), Is.False, "they are still there");
        }

        [Test]
        public void HeTurnsLikeAMan([Values(20, 60, 144)] int frames)
        {
            float most = GarrisonRules.FlankTurnDegreesPerSecond, dt = 1f / frames, at = 0f, speed = 0f, before = 0f, seconds = 0f, fastest = 0f;

            while (at != 180f && seconds < 5f)
            {
                at = GarrisonRules.Turn(at, 180f, ref speed, most, dt);
                seconds += dt;
                fastest = Math.Max(fastest, speed);
                Assert.That(speed - before, Is.LessThanOrEqualTo(650f * dt + 0.01f), "no jerk");
                before = speed;
            }

            Assert.That(at, Is.EqualTo(180f));
            Assert.That(fastest, Is.LessThanOrEqualTo(most));
            Assert.That(seconds, Is.InRange(1f, 1.3f), "quick, but flanking is a reward");
        }

        [Test]
        public void HeTurnsTheShortWayRound()
        {
            float speed = 0f, at = 170f;
            at = GarrisonRules.Turn(at, -170f, ref speed, 240f, 0.05f);
            Assert.That(at, Is.GreaterThan(170f));
            for (int i = 0; i < 60; i++) at = GarrisonRules.Turn(at, -170f, ref speed, 240f, 0.02f);
            Assert.That(at, Is.EqualTo(-170f));
            Assert.That(speed, Is.EqualTo(0f));
        }
    }
}
