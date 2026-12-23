using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class TrenchDressingRulesTests
    {
        private static readonly float[] Deep = { 0.93f, 0.65f, 0.64f, 0.7f, 0.66f, 0.25f };

        [Test]
        public void NothingStandsOnTheDuckboards()
        {
            for (int seed = 0; seed < 500; seed++)
            {
                foreach (float free in new[] { 0f, 0.2f, 0.3f, 0.5f, 0.7f, 1.2f })
                {
                    int which = TrenchDressingRules.Pick(seed, free, Deep);
                    Assert.That(which < 0 || Deep[which] <= free);
                }
            }
        }

        [Test]
        public void AboutSixStretchesInTenGetSomethingAndNotAllTheSame()
        {
            int some = 0;
            var seen = new System.Collections.Generic.HashSet<int>();

            for (int i = 0; i < 400; i++)
            {
                int which = TrenchDressingRules.Pick(TrenchDressingRules.Seed(i * 2.845f, 144f), 1.2f, Deep);
                if (which >= 0) { some++; seen.Add(which); }
            }

            Assert.That(some, Is.InRange(190, 290));
            Assert.That(seen, Has.Count.EqualTo(5), "all but the shelf, which is for narrow trenches");
        }

        [Test]
        public void TheSameWallAlwaysLooksTheSame()
        {
            Assert.That(TrenchDressingRules.Seed(25.5f, 142.35f), Is.EqualTo(TrenchDressingRules.Seed(25.51f, 142.34f)), "not for a rounding error's sake different");
        }
    }
}
