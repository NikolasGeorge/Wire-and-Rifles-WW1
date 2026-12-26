using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class MortarRulesTests
    {
        // On level ground it comes down where it was laid for, whatever the distance.
        [Test]
        public void ItLandsAtTheRangeItIsLaidFor()
        {
            for (float range = MortarRules.MinRange; range <= MortarRules.MaxRange; range += 5f)
            {
                MortarRules.At(range, MortarRules.Flight(range), out float ahead, out float up);
                Assert.That(ahead, Is.EqualTo(range).Within(0.2f));
                Assert.That(up, Is.EqualTo(0f).Within(0.2f));
            }
        }

        // Time enough to hear it and get away.
        [Test]
        public void EveryBombIsLongInTheAirAndComesDownSteeply()
        {
            for (float range = MortarRules.MinRange; range <= MortarRules.MaxRange; range += 5f)
            {
                Assert.That(MortarRules.Flight(range), Is.InRange(6.3f, 9.1f), range + " m");
                Assert.That(MortarRules.Elevation(range), Is.InRange(44.9f, 84.3f), range + " m");
                Assert.That(MortarRules.RangeOf(MortarRules.Elevation(range)), Is.EqualTo(range).Within(0.1f));
            }
        }

        // Whoever lays what the table says is nearer than the bomb kills.
        [Test]
        public void EveryLineOfTheTableCanBeLaid()
        {
            for (float metres = MortarRules.TableFrom; metres <= MortarRules.MaxRange; metres += MortarRules.TableStep)
            {
                float up = MortarRules.OnTheDial(MortarRules.Elevation(metres), MortarRules.ElevationStep);
                Assert.That(up, Is.InRange(MortarRules.LeastElevation, MortarRules.MostElevation), metres + " m");
                Assert.That(MortarRules.RangeOf(up), Is.EqualTo(metres).Within(MortarRules.DirectHit), metres + " m");
            }
        }

        // A notch of either wheel is less than what a burst reaches, or he could never get it right.
        [Test]
        public void ANotchMovesItOnlyALittle()
        {
            for (float up = MortarRules.LeastElevation; up < MortarRules.MostElevation; up += MortarRules.ElevationStep)
            {
                Assert.That(Math.Abs(MortarRules.RangeOf(up) - MortarRules.RangeOf(up + MortarRules.ElevationStep)), Is.LessThan(2f), up + " degrees");
            }

            Assert.That(MortarRules.MaxRange * MortarRules.BearingStep * Math.PI / 180, Is.LessThan(2.0));
        }

        [Test]
        public void TheMarkStaysWithinWhatItReaches()
        {
            foreach (float right in new[] { -500f, -60f, 0f, 3f, 80f, 500f })
            foreach (float ahead in new[] { -200f, 0f, 1f, 50f, 199f, 900f })
            {
                float x = right, z = ahead;
                MortarRules.Hold(ref x, ref z);
                Assert.That(Math.Sqrt(x * x + z * z), Is.InRange(MortarRules.MinRange - 0.01, MortarRules.MaxRange + 0.01));
                Assert.That(Math.Abs(Math.Atan2(x, z)) * 180 / Math.PI, Is.LessThanOrEqualTo(MortarRules.Traverse + 0.01));
            }

            float inside = 10f, far = 60f;
            MortarRules.Hold(ref inside, ref far);
            Assert.That(inside, Is.EqualTo(10f).Within(0.01f));
            Assert.That(far, Is.EqualTo(60f).Within(0.01f));
        }

        [Test]
        public void OneBombAndTenSecondsTillTheNext()
        {
            Assert.That(MortarRules.Bombs, Is.EqualTo(1));
            Assert.That(MortarRules.RefillSeconds, Is.EqualTo(10f));
            Assert.That(MortarRules.RefillTime(true), Is.EqualTo(4.5f).Within(1e-4f), "55% less with a mate");
            Assert.That(MortarRules.BombsAt(0, 5f), Is.Zero);
            Assert.That(MortarRules.BombsAt(0, MortarRules.RefillSeconds - 0.1f), Is.Zero);
            Assert.That(MortarRules.BombsAt(0, MortarRules.RefillSeconds), Is.EqualTo(MortarRules.Bombs));
            Assert.That(MortarRules.BombsAt(-3, 1f), Is.Zero);
        }

        // The same every time, so that it can be corrected, and tighter than its burst.
        [Test]
        public void ItShootsTrueEnoughToBeCorrected()
        {
            Assert.That(MortarRules.Spread(MortarRules.MinRange), Is.InRange(1f, 2f));
            Assert.That(MortarRules.Spread(MortarRules.MaxRange), Is.InRange(2f, MortarRules.BlastRadius * 0.5f));
        }

        private static double Quirk(int seed, float right, float ahead, out float x, out float z)
        {
            MortarRules.Quirk(seed, right, ahead, out x, out z);
            return Math.Sqrt(x * x + z * z);
        }

        // Against calculators: who only trusts the table misses, most of the time by more than what kills.
        [Test]
        public void EveryMortarThrowsOffInAWayOfItsOwn()
        {
            int off = 0, all = 0;

            for (int seed = 1; seed <= 200; seed++)
            foreach (float right in new[] { -60f, 0f, 45f })
            foreach (float ahead in new[] { 50f, 100f, 144f, 185f })
            {
                double miss = Quirk(seed * 7919, right, ahead, out _, out _);
                Assert.That(miss, Is.LessThanOrEqualTo(MortarRules.QuirkMost + 0.01));
                off += miss > 2 * MortarRules.DirectHit ? 1 : 0;
                all++;
            }

            Assert.That(off / (double)all, Is.GreaterThan(0.75));
        }

        // What a page on the internet says of two spots on the map is wrong on its dials, by far more than its burst.
        [Test]
        public void EveryMortarHasDialsOfItsOwn()
        {
            var turns = new System.Collections.Generic.HashSet<float>();

            for (int seed = 1; seed <= 300; seed++)
            {
                MortarRules.Sights(seed * 7919, out float turn, out float tube);
                Assert.That(turn, Is.InRange(0f, 360f));
                Assert.That(turn, Is.EqualTo(MortarRules.OnTheDial(turn, MortarRules.BearingStep)).Within(1e-3f));
                Assert.That(tube, Is.EqualTo(MortarRules.OnTheDial(tube, MortarRules.ElevationStep)).Within(1e-3f));
                Assert.That(Math.Abs(tube), Is.InRange(MortarRules.TubeLeast, MortarRules.TubeMost));
                float right = MortarRules.Elevation(144f);
                Assert.That(Math.Abs(MortarRules.RangeOf(right - tube) - 144f), Is.GreaterThan(MortarRules.BlastRadius));
                turns.Add(turn);
            }

            Assert.That(turns.Count, Is.GreaterThan(150));
        }

        // Heavy alone; with a mate 55% less to load it, more than two mortars throw as they fire, and quicker to turn. Setting it down anew is no shortcut.
        [Test]
        public void AMateMakesItFaster()
        {
            Assert.That(MortarRules.LoadTime(true), Is.EqualTo(0.45f * MortarRules.LoadTime(false)).Within(1e-4f));
            Assert.That(1f / MortarRules.LoadTime(true), Is.GreaterThan(2f / MortarRules.LoadTime(false)));
            float Round(bool helped) => (MortarRules.Bombs - 1) * MortarRules.LoadTime(helped) + MortarRules.RefillTime(helped);
            Assert.That(1f / Round(true), Is.GreaterThan(2f / Round(false)));
            Assert.That(MortarRules.TurnSpeed(false), Is.LessThan(5f));
            Assert.That(MortarRules.TurnSpeed(true), Is.GreaterThan(2f * MortarRules.TurnSpeed(false)));
            Assert.That(MortarRules.SettleSeconds * MortarRules.TurnAlone, Is.GreaterThan(15f));
        }

        // The user's rule: one spotter 50% truer, two pin point.
        [Test]
        public void SpottersMakeItTruer()
        {
            Assert.That(MortarRules.SpotShare(0), Is.EqualTo(0f));
            Assert.That(MortarRules.SpotShare(1), Is.EqualTo(0.5f));
            Assert.That(MortarRules.SpotShare(2), Is.EqualTo(1f));
            Assert.That(MortarRules.SpotShare(5), Is.EqualTo(1f));
            Assert.That(MortarRules.SpotShare(1, MortarRules.SpotReach), Is.EqualTo(0.5f));
            Assert.That(MortarRules.SpotShare(1, 14f), Is.InRange(0.1f, 0.4f));
            Assert.That(MortarRules.SpotShare(2, MortarRules.SpotFades), Is.EqualTo(0f));
        }

        // And with them nobody has to reckon anything: one key lays it there, near enough to count as on it.
        [Test]
        public void ItIsLaidOnAMarkByItself()
        {
            foreach (float right in new[] { -40f, 0f, 25f })
            foreach (float ahead in new[] { 60f, 100f, 144f, 185f })
            {
                Assert.That(MortarRules.LayOn(right, ahead, out float turn, out float up), Is.Null);
                double metres = MortarRules.RangeOf(up), way = turn * Math.PI / 180.0;
                double x = Math.Sin(way) * metres - right, z = Math.Cos(way) * metres - ahead;
                Assert.That(Math.Sqrt(x * x + z * z), Is.LessThan(2.0));
            }

            Assert.That(MortarRules.LayOn(0f, 20f, out _, out _), Is.Not.Null);
            Assert.That(MortarRules.LayOn(0f, 230f, out _, out _), Is.Not.Null);
            Assert.That(MortarRules.LayOn(100f, 50f, out _, out _), Is.Not.Null);
        }

        // And at no cost to who watches: corrected by what the first one was off, the second is there.
        [Test]
        public void OneBombToCorrectByIsEnough()
        {
            int there = 0, all = 0;

            for (int seed = 1; seed <= 200; seed++)
            foreach (float right in new[] { -60f, 0f, 45f })
            foreach (float ahead in new[] { 50f, 100f, 144f, 185f })
            {
                Quirk(seed * 7919, right, ahead, out float x, out float z);
                Quirk(seed * 7919, right - x, ahead - z, out float thenX, out float thenZ);
                there += Math.Sqrt((thenX - x) * (thenX - x) + (thenZ - z) * (thenZ - z)) < 2.5 ? 1 : 0;
                all++;
            }

            Assert.That(there / (double)all, Is.GreaterThan(0.9));
        }

        // The man it killed sees where it stands, for a few seconds and then no more.
        [Test]
        public void OnlyAnEnemysMortarGivesItselfAwayWithAKill()
        {
            Assert.That(MortarRules.GivesItselfAway(MortarRules.KillLabel, Team.CentralPowers, Team.AlliedPowers), Is.True);
            Assert.That(MortarRules.GivesItselfAway(MortarRules.KillLabel, Team.AlliedPowers, Team.AlliedPowers), Is.False, "his own");
            Assert.That(MortarRules.GivesItselfAway(MortarRules.KillLabel, Team.Neutral, Team.AlliedPowers), Is.False, "nobody's any more");
            Assert.That(MortarRules.GivesItselfAway(StrikeRules.Get(StrikeType.Mortar).KillLabel, Team.CentralPowers, Team.AlliedPowers), Is.False, "the Officer's guns");
            Assert.That(MortarRules.GivesItselfAway(null, Team.CentralPowers, Team.AlliedPowers), Is.False);
            Assert.That(MortarRules.Mark(0f), Is.EqualTo(1f));
            Assert.That(MortarRules.Mark(MortarRules.MarkSeconds - MortarRules.MarkFades), Is.EqualTo(1f));
            Assert.That(MortarRules.Mark(MortarRules.MarkSeconds), Is.Zero);
        }

        // Weaker than the Officer's shells: it can be had by every Support.
        [Test]
        public void ItsBombsAreLessThanTheOfficersShells()
        {
            StrikeStats his = StrikeRules.Get(StrikeType.Mortar);
            Assert.That(MortarRules.MaxDamage, Is.LessThan(his.MaxDamage));
            Assert.That(MortarRules.BlastRadius, Is.LessThan(his.BlastRadius));
            Assert.That(MortarRules.DirectHit, Is.LessThan(his.DirectHit));
            Assert.That(MortarRules.KillLabel, Is.Not.EqualTo(his.KillLabel));
            Assert.That(KillFilmRules.CauseOf(MortarRules.KillLabel), Is.EqualTo(KillCause.Shell));
        }

        [Test]
        public void OnlyTheSupportMayPickItAndHasItOnlyIfHeDoes()
        {
            foreach (PlayerClass playerClass in Enum.GetValues(typeof(PlayerClass)))
            {
                Assert.That(LoadoutData.GetEquipmentPool(playerClass), playerClass == PlayerClass.Support ? Does.Contain(EquipmentType.Mortar) : Does.Not.Contain(EquipmentType.Mortar));
                Assert.That(LoadoutData.GetDefault(playerClass).equipment1, Is.Not.EqualTo(EquipmentType.Mortar));
                Assert.That(LoadoutData.GetDefault(playerClass).equipment2, Is.Not.EqualTo(EquipmentType.Mortar));
            }
        }
    }
}
