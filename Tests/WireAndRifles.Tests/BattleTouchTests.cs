using NUnit.Framework;

namespace WireAndRifles.Tests
{
    // Bullets heard going past, the line for a man brought down, the flags over the objectives.
    public class BattleTouchTests
    {
        // Fired along x from the origin, 200 m far; his ear beside its way.
        [TestCase(100f, 2f, true)]
        [TestCase(100f, 6.9f, true)]
        [TestCase(100f, 8f, false)]   // too far off
        [TestCase(-20f, 1f, false)]   // behind the gun
        [TestCase(2f, 1f, false)]     // beside the gun
        [TestCase(230f, 1f, false)]   // it struck before it came to him
        [TestCase(200.5f, 1f, true)]  // it struck right before him
        public void ARoundIsHeardAsItGoesPast(float ahead, float aside, bool heard)
        {
            Assert.That(PassRules.Passes(ahead, aside, 0f, 1f, 0f, 0f, 200f, out float along, out float off), Is.EqualTo(heard));
            Assert.That(along, Is.EqualTo(ahead).Within(0.001f));
            Assert.That(off, Is.EqualTo(aside).Within(0.01f));
        }

        [Test]
        public void TheNearerTheLouder()
        {
            Assert.That(PassRules.Loudness(0.5f), Is.GreaterThan(PassRules.Loudness(3f)));
            Assert.That(PassRules.Loudness(3f), Is.GreaterThan(0.15f));
            Assert.That(PassRules.Loudness(PassRules.Reach), Is.EqualTo(0f));
            Assert.That(PassRules.Cracks(800f) && !PassRules.Cracks(300f));
        }

        [Test]
        public void TwoInARowCountTogether()
        {
            Assert.That(KillTextRules.Points(false), Is.EqualTo(100));
            Assert.That(KillTextRules.Points(true), Is.EqualTo(125));
            Assert.That(KillTextRules.Together(100, 1f, 125), Is.EqualTo(225));
            Assert.That(KillTextRules.Together(100, 5f, 125), Is.EqualTo(125));
            Assert.That(KillTextRules.Word(false, false), Is.EqualTo("DOWNED"));
        }

        [Test]
        public void MedalsForOverkillAndForFinishing()
        {
            WeaponProfile trench = WeaponProfiles.Get(WeaponId.Shotgun);
            Assert.That(KillTextRules.MedalFor(trench.damageClose * trench.pelletsPerShot, true), Is.EqualTo(Medal.Overkill), "all of a shot in him");
            Assert.That(KillTextRules.MedalFor(200f, true), Is.EqualTo(Medal.Overkill), "a bolt action to the head");
            Assert.That(KillTextRules.MedalFor(149f, true), Is.EqualTo(Medal.None));
            Assert.That(KillTextRules.MedalFor(200f, false), Is.EqualTo(Medal.None), "he lives");
            Assert.That(KillTextRules.MedalForFinishing(0.3f), Is.EqualTo(Medal.None), "the same burst");
            Assert.That(KillTextRules.MedalForFinishing(2f), Is.EqualTo(Medal.Executed));
            Assert.That(KillTextRules.Points(true, Medal.Overkill), Is.EqualTo(175));
            Assert.That(KillTextRules.Points(false, Medal.Executed), Is.EqualTo(50), "he has counted already");
            Assert.That(KillTextRules.MedalSize(0f), Is.EqualTo(1.5f));
            Assert.That(KillTextRules.MedalSize(1f), Is.EqualTo(1f));
        }

        [Test]
        public void TheLineComesAndGoes()
        {
            Assert.That(KillTextRules.Opacity(0f), Is.EqualTo(0f));
            Assert.That(KillTextRules.Opacity(1f), Is.EqualTo(1f));
            Assert.That(KillTextRules.Opacity(KillTextRules.Seconds), Is.EqualTo(0f));
        }

        [TestCase(100f, Team.AlliedPowers, 1f)]
        [TestCase(40f, Team.AlliedPowers, 0.4f)]
        [TestCase(-70f, Team.CentralPowers, 0.7f)]
        public void TheOwnersFlagFliesAsHighAsHeHoldsIt(float control, Team whose, float up)
        {
            Assert.That(FlagRules.Flies(control, out Team flag, out float height));
            Assert.That(flag, Is.EqualTo(whose));
            Assert.That(height, Is.EqualTo(up).Within(0.001f));
        }

        [Test]
        public void NobodysPointHasNoFlag()
        {
            Assert.That(FlagRules.Flies(0f, out _, out _), Is.False);
        }

        [Test]
        public void TheClothStaysAtThePole()
        {
            Assert.That(FlagRules.Wave(0f, 1f, 3f), Is.EqualTo(0f));
            Assert.That(FlagRules.Hangs(0f, 3f), Is.EqualTo(0f));
        }
    }
}
