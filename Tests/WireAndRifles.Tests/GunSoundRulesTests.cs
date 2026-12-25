using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GunSoundRulesTests
    {
        [Test]
        public void OtherPeoplesShotsCarryAcrossTheFront()
        {
            Assert.That(GunSoundRules.Loudness(0f, 20f), Is.EqualTo(1f));
            Assert.That(GunSoundRules.Loudness(20f, 20f), Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(GunSoundRules.Loudness(100f, 20f), Is.InRange(0.1f, 0.25f), "0.01 before");
            Assert.That(GunSoundRules.Loudness(300f, 20f), Is.InRange(0.03f, 0.1f));

            for (float metres = 0f; metres < 700f; metres += 10f)
            {
                Assert.That(GunSoundRules.Loudness(metres + 10f, 20f), Is.LessThan(GunSoundRules.Loudness(metres, 20f)));
                Assert.That(GunSoundRules.Cutoff(metres + 10f), Is.LessThan(GunSoundRules.Cutoff(metres)));
            }

            Assert.That(GunSoundRules.Cutoff(700f), Is.GreaterThan(1000f), "dull, not gone");
        }

        // What is heard falls on what is seen (HeldActionRules).
        [Test]
        public void TheClicksOfAClipFallOnTheHands()
        {
            var heard = GunSoundRules.Reload(2.5f, 0, true, false);
            Assert.That(heard.Select(m => m.Sound), Is.EqualTo(new[] { GunSound.BoltOpen, GunSound.ClipIn, GunSound.BoltShut }));
            HeldPose At(int i) => HeldActionRules.Evaluate(HeldAction.Reload, heard[i].At / 2.5f, 1, true);
            Assert.That(At(0).boltPull, Is.EqualTo(1f).Within(0.01f));
            Assert.That(At(1).loadPush, Is.EqualTo(1f).Within(0.01f));
            Assert.That(At(2).boltPull, Is.EqualTo(0f).Within(0.01f));
        }

        [Test]
        public void TheClicksOfAMagazineFallOnTheHands()
        {
            var heard = GunSoundRules.Reload(5f, 0, false, true);
            Assert.That(heard.Select(m => m.Sound), Is.EqualTo(new[] { GunSound.MagazineOut, GunSound.MagazineIn, GunSound.BreechShut }));
            HeldPose At(int i) => HeldActionRules.Evaluate(HeldAction.Reload, heard[i].At / 5f, 1, false, true);
            Assert.That(At(0).loadPush, Is.InRange(0.1f, 0.9f), "on its way out");
            Assert.That(At(1).loadPush, Is.EqualTo(1f).Within(0.01f));
            Assert.That(At(2).open, Is.EqualTo(0f).Within(0.01f));
        }

        [TestCase(1)]
        [TestCase(3)]
        [TestCase(5)]
        public void EveryShellIsHeardGoingIn(int shells)
        {
            float seconds = HeldActionRules.ReloadSeconds(0.55f, shells, true);
            var heard = GunSoundRules.Reload(seconds, shells, false, false);
            Assert.That(heard.Count, Is.EqualTo(shells));

            for (int i = 0; i < shells; i++)
            {
                Assert.That(heard[i].Sound, Is.EqualTo(GunSound.Round));
                Assert.That(HeldActionRules.Evaluate(HeldAction.Reload, heard[i].At / seconds, shells).loadPush, Is.EqualTo(1f).Within(0.01f));
                Assert.That(heard[i].At, Is.LessThan((i + 1) * 0.55f), "before it is counted");
            }
        }

        [Test]
        public void InOrderAndInTime([Values] bool boltAction, [Values] bool magazine, [Values(0, 4)] int rounds)
        {
            var heard = GunSoundRules.Reload(2f, rounds, boltAction, magazine);
            Assert.That(heard, Is.Not.Empty);
            Assert.That(heard.Select(m => m.At), Is.Ordered);
            Assert.That(heard[0].At, Is.GreaterThan(0f));
            Assert.That(heard[heard.Count - 1].At, Is.LessThan(2f));
        }
    }
}
