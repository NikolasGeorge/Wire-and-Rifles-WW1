using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class StrikeRulesTests
    {
        [TestCase(StrikeType.Howitzer)]
        [TestCase(StrikeType.Mortar)]
        public void ShellsComeDownNoseFirstOntoTheirSpot(StrikeType type)
        {
            StrikeFlight landing = StrikeRules.Flight(type, 0f);
            Assert.That(landing.Back, Is.Zero);
            Assert.That(landing.Up, Is.Zero);

            for (float left = 0.1f; left <= StrikeRules.FlightSeconds; left += 0.1f)
            {
                StrikeFlight before = StrikeRules.Flight(type, left);
                StrikeFlight after = StrikeRules.Flight(type, left - 0.01f);
                Assert.That(before.Up, Is.GreaterThan(after.Up), "always coming down");
                Assert.That(before.Back, Is.GreaterThan(after.Back), "always coming closer");
                Assert.That((before.Up - after.Up) / 0.01f, Is.EqualTo(before.Down).Within(0.2f), "the nose points where it goes");
                Assert.That((before.Back - after.Back) / 0.01f, Is.EqualTo(before.Forward).Within(0.2f));
            }
        }

        // The user: "what if shells hit the ground first and then exploded", for the howitzers alone.
        [Test]
        public void AHowitzersShellLiesThereForAMomentTheOthersDoNot()
        {
            foreach (StrikeType type in (StrikeType[])Enum.GetValues(typeof(StrikeType)))
            {
                bool howitzer = type == StrikeType.Howitzer || type == StrikeType.Creeping;
                Assert.That(StrikeRules.Get(type).Fuse, Is.EqualTo(howitzer ? 0.5f : 0f), type.ToString());
            }

            // Whoever runs at once is out of the ring that kills if he was near its edge, not if it came down beside him.
            Assert.That(StrikeRules.Get(StrikeType.Howitzer).DirectHit, Is.GreaterThan(6f * 0.5f));
            Assert.That(StrikeRules.FallsOnHim, Is.LessThan(StrikeRules.Get(StrikeType.Howitzer).DirectHit));
        }

        private static float Out(StrikeShell shell) => (float)Math.Sqrt(shell.X * shell.X + shell.Z * shell.Z);

        [Test]
        public void ValuesAreStableAndFitTheMenu()
        {
            Assert.That((byte)StrikeType.Howitzer, Is.EqualTo(0));
            Assert.That((byte)StrikeType.Mortar, Is.EqualTo(1));
            Assert.That((byte)StrikeType.Creeping, Is.EqualTo(5));
            Assert.That(StrikeRules.Count, Is.EqualTo(Enum.GetValues(typeof(StrikeType)).Length).And.LessThanOrEqualTo(StrikeRules.MenuSlots));
            Assert.That(StrikeRules.Exists((StrikeType)StrikeRules.Count), Is.False, "whatever a client sends");
        }

        [TestCase(StrikeType.Howitzer, 5f)]
        [TestCase(StrikeType.Mortar, 2.5f)]
        public void TheFurtherAwayTheLongerItTakes(StrikeType type, float least)
        {
            Assert.That(StrikeRules.Delay(type, 0f), Is.EqualTo(least));
            Assert.That(StrikeRules.Delay(type, float.NaN), Is.EqualTo(least));
            Assert.That(StrikeRules.Delay(type, 100f), Is.GreaterThan(least));
            Assert.That(StrikeRules.Delay(type, 300f), Is.GreaterThan(StrikeRules.Delay(type, 100f)));
        }

        // Rough, but shut: two clouds next to each other meet over a man's head.
        [Test]
        public void TheSmokeBarrageIsARoughClosedRingWithSomeInside()
        {
            StrikeStats stats = StrikeRules.Get(StrikeType.Smoke);
            var inside = new System.Collections.Generic.List<int>();

            for (int seed = 1; seed <= 200; seed++)
            {
                StrikeShell[] all = StrikeRules.Plan(StrikeType.Smoke, seed);
                StrikeShell[] shells = all.Where(shell => Out(shell) > stats.Radius * 0.7f).ToArray();
                Assert.That(shells.Length, Is.EqualTo(stats.Shells));
                inside.Add(all.Length - shells.Length);
                Assert.That(shells.Max(Out) - shells.Min(Out), Is.GreaterThan(2f), "no perfect circle");
                Array.Sort(shells, (a, b) => Math.Atan2(a.Z, a.X).CompareTo(Math.Atan2(b.Z, b.X)));

                for (int i = 0; i < shells.Length; i++)
                {
                    StrikeShell next = shells[(i + 1) % shells.Length];
                    double apart = Math.Sqrt(Math.Pow(next.X - shells[i].X, 2) + Math.Pow(next.Z - shells[i].Z, 2));
                    double meetsAt = Math.Sqrt(Math.Max(0, Math.Pow(SmokeRules.Shell.Radius, 2) - apart * apart / 4));
                    Assert.That(meetsAt, Is.GreaterThan(2.5), "seed " + seed);
                }
            }

            Assert.That(inside.Distinct().OrderBy(n => n), Is.EqualTo(Enumerable.Range(stats.InsideLeast, stats.InsideMost - stats.InsideLeast + 1)));
        }

        // Smoke, gas and flares are not there to kill: at most a man the shell itself lands on.
        [TestCase(StrikeType.Smoke)]
        [TestCase(StrikeType.Gas)]
        [TestCase(StrikeType.Flare)]
        public void HurtsOnlyWhomItLandsOn(StrikeType type)
        {
            StrikeStats stats = StrikeRules.Get(type);
            Assert.That(stats.MaxDamage, Is.EqualTo(0f));
            Assert.That(stats.StructureDamage, Is.EqualTo(0f));
            Assert.That(stats.DirectHit, Is.LessThanOrEqualTo(1.5f));
        }

        [TestCase(StrikeType.Howitzer, 16)]
        [TestCase(StrikeType.Mortar, 4)]
        [TestCase(StrikeType.Smoke, 0)] // a few more or less every time
        [TestCase(StrikeType.Gas, 30)]
        [TestCase(StrikeType.Flare, 5)]
        [TestCase(StrikeType.Creeping, 20)]
        public void EveryShellLandsInsideThePatternInOrder(StrikeType type, int count)
        {
            StrikeStats stats = StrikeRules.Get(type);

            for (int seed = 1; seed <= 200; seed++)
            {
                StrikeShell[] shells = StrikeRules.Plan(type, seed);
                Assert.That(shells.Length, count > 0 ? Is.EqualTo(count) : Is.InRange(stats.Shells + stats.InsideLeast, stats.Shells + stats.InsideMost));
                Assert.That(shells[0].Time, Is.EqualTo(0f));

                for (int i = 0; i < shells.Length; i++)
                {
                    Assert.That(StrikeRules.DistanceTo(type, shells[i].X, shells[i].Z), Is.LessThan(stats.Lie == StrikeLie.Ring ? 8f : 0.001f));
                    Assert.That(shells[i].Time, Is.LessThanOrEqualTo(stats.Lasts));
                    Assert.That(shells[i].Look, Is.InRange(0f, 1f));
                    if (i > 0) Assert.That(shells[i].Time, Is.GreaterThan(shells[i - 1].Time));
                }
            }
        }

        [Test]
        public void TheMortarAlwaysHitsTheMarkAndTheRestAreSpread()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                StrikeShell[] shells = StrikeRules.Plan(StrikeType.Mortar, seed);
                Assert.That(shells.Count(shell => Out(shell) < 0.001f), Is.EqualTo(1));
            }
        }

        [Test]
        public void TheBarrageCoversTheWholeCircle()
        {
            float radius = StrikeRules.Get(StrikeType.Howitzer).Radius;

            for (int seed = 1; seed <= 200; seed++)
            {
                StrikeShell[] shells = StrikeRules.Plan(StrikeType.Howitzer, seed);
                Assert.That(shells.Count(shell => Out(shell) > radius * 0.5f), Is.InRange(9, 14), "most of the ground is further out");

                for (int side = 0; side < 4; side++)
                {
                    int here = shells.Count(shell => (shell.X >= 0f) == (side % 2 == 0) && (shell.Z >= 0f) == (side < 2));
                    Assert.That(here, Is.InRange(2, 7), "seed " + seed);
                }
            }
        }

        [Test]
        public void TheSameSeedIsTheSameStrikeForEveryone()
        {
            StrikeShell[] once = StrikeRules.Plan(StrikeType.Howitzer, 1916);
            Assert.That(StrikeRules.Plan(StrikeType.Howitzer, 1916), Is.EqualTo(once));
            Assert.That(StrikeRules.Plan(StrikeType.Howitzer, 1917), Is.Not.EqualTo(once));
        }

        [Test]
        public void TheLightOnesDoNotWarnTheEnemy()
        {
            foreach (StrikeType type in Enum.GetValues(typeof(StrikeType)))
            {
                Assert.That(StrikeRules.Get(type).WarnsEnemy, Is.EqualTo(type != StrikeType.Mortar && type != StrikeType.Flare), type.ToString());
            }
        }

        [Test]
        public void EveryShellThatReachesTheGroundKillsWhoItHits()
        {
            foreach (StrikeType type in Enum.GetValues(typeof(StrikeType)))
            {
                StrikeStats stats = StrikeRules.Get(type);
                Assert.That(stats.DirectHit, stats.Effect == StrikeEffect.Flare ? Is.Zero : Is.GreaterThanOrEqualTo(1f), type.ToString());
                Assert.That(stats.DirectHit, Is.LessThan(5f), "near, not only on him");
            }
        }

        [Test]
        public void CooldownsAreInTheOrderAskedFor()
        {
            float Wait(StrikeType type) => StrikeRules.Get(type).Cooldown;
            Assert.That(Wait(StrikeType.Smoke), Is.LessThan(Wait(StrikeType.Howitzer)));
            Assert.That(Wait(StrikeType.Flare), Is.LessThan(Wait(StrikeType.Mortar)));
            Assert.That(Wait(StrikeType.Creeping), Is.EqualTo(Wait(StrikeType.Howitzer)));
            Assert.That(Enum.GetValues(typeof(StrikeType)).Cast<StrikeType>().Max(Wait), Is.EqualTo(Wait(StrikeType.Gas)), "gas is the longest");
        }

        [Test]
        public void TheCreepingBarrageWalksUpToTheMark()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                StrikeShell[] shells = StrikeRules.Plan(StrikeType.Creeping, seed);
                Assert.That(shells[0].Z, Is.LessThan(-94f), "starts at the near end");
                Assert.That(shells[shells.Length - 1].Z, Is.InRange(-5f, 0f), "ends at the mark");
                Assert.That(shells.Count(shell => shell.X > 0f), Is.InRange(7, 13), "both sides of the way");

                for (int i = 1; i < shells.Length; i++)
                {
                    Assert.That(shells[i].Z, Is.GreaterThan(shells[i - 1].Z), "never back over ground it has left");
                    Assert.That(shells[i].Z - shells[i - 1].Z, Is.LessThan(12f), "no gap to sit it out in");
                }
            }
        }

        [Test]
        public void GasComesDownAlongTheWholeLine()
        {
            for (int seed = 1; seed <= 200; seed++)
            {
                float[] across = StrikeRules.Plan(StrikeType.Gas, seed).Select(shell => shell.X).OrderBy(x => x).ToArray();
                Assert.That(across[0], Is.LessThan(-110f));
                Assert.That(across[across.Length - 1], Is.GreaterThan(110f));
                Assert.That(across.Zip(across.Skip(1), (a, b) => b - a).Max(), Is.LessThan(20f));
            }
        }

        [Test]
        public void DistanceIsToTheNearestGroundCovered()
        {
            Assert.That(StrikeRules.DistanceTo(StrikeType.Howitzer, 0f, 60f), Is.EqualTo(15f).Within(0.001f));
            Assert.That(StrikeRules.DistanceTo(StrikeType.Howitzer, 20f, 20f), Is.Zero);
            Assert.That(StrikeRules.DistanceTo(StrikeType.Gas, 119f, 0f), Is.Zero);
            Assert.That(StrikeRules.DistanceTo(StrikeType.Gas, 0f, 50f), Is.EqualTo(24f).Within(0.001f));
            Assert.That(StrikeRules.DistanceTo(StrikeType.Creeping, 0f, -50f), Is.Zero);
            Assert.That(StrikeRules.DistanceTo(StrikeType.Creeping, 28f, 4f), Is.EqualTo(5f).Within(0.001f));
            Assert.That(StrikeRules.DistanceTo(StrikeType.Creeping, 0f, -110f), Is.EqualTo(10f).Within(0.001f));
        }

        // The first one waits as ever; from the second on everybody half as long again for each.
        [TestCase(0, 240f)]
        [TestCase(1, 240f)]
        [TestCase(2, 360f)]
        [TestCase(3, 480f)]
        [TestCase(5, 720f)]
        public void MoreOfficersWaitLonger(int officers, float seconds)
        {
            Assert.That(StrikeRules.Cooldown(StrikeType.Howitzer, officers), Is.EqualTo(seconds).Within(0.001f));
        }

        [Test]
        public void TheMarkerRunsRoundTheEdge()
        {
            foreach (StrikeType type in Enum.GetValues(typeof(StrikeType)))
            {
                StrikeRules.Edge(type, 0f, out float lastX, out float lastZ);

                for (int i = 1; i <= 400; i++)
                {
                    StrikeRules.Edge(type, i / 400f, out float x, out float z);
                    Assert.That(StrikeRules.DistanceTo(type, x, z), Is.LessThan(0.01f));
                    Assert.That(StrikeRules.DistanceTo(type, x * 1.02f, z), Is.GreaterThan(0f).Or.EqualTo(0f));
                    Assert.That(Math.Abs(x - lastX) + Math.Abs(z - lastZ), Is.LessThan(2.5f), "no jumps");
                    lastX = x;
                    lastZ = z;
                }

                StrikeRules.Edge(type, 0f, out float startX, out float startZ);
                Assert.That(Math.Abs(startX - lastX) + Math.Abs(startZ - lastZ), Is.LessThan(0.01f), "and closes");
            }
        }
    }
}
