using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// Player names are typed by one player and drawn on everyone else's
    /// screen, so the server cleans them up first.
    /// </summary>
    public class PlayerNameRulesTests
    {
        [TestCase("Alex", "Alex")]
        [TestCase("  Alex  ", "Alex")]
        [TestCase("Big   Alex", "Big Alex")]
        [TestCase("Al\tex", "Al ex")]
        [TestCase("<b>Alex</b>", "bAlex/b")]
        [TestCase("Al\u0007ex", "Alex")]
        [TestCase("ABCDEFGHIJKLMNOPQRSTUVWXYZ", "ABCDEFGHIJKLMNOP")]
        [TestCase("ABCDEFGHIJKLMNO Z", "ABCDEFGHIJKLMNO")]
        public void CleansUpTypedNames(string raw, string expected)
        {
            Assert.That(PlayerNameRules.Sanitize(raw), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("    ")]
        [TestCase("<<>>")]
        public void NothingUsableFallsBackToSoldier(string raw)
        {
            Assert.Multiple(() =>
            {
                Assert.That(PlayerNameRules.Sanitize(raw), Is.Empty);
                Assert.That(PlayerNameRules.SanitizeOrFallback(raw), Is.EqualTo(PlayerNameRules.Fallback));
            });
        }

        [Test]
        public void SanitizedNamesNeverExceedTheMaximum()
        {
            string longName = new string('x', 200);

            Assert.That(PlayerNameRules.Sanitize(longName), Has.Length.EqualTo(PlayerNameRules.MaxLength));
        }

        [Test]
        public void AFreeNameIsKept()
        {
            Assert.That(PlayerNameRules.MakeUnique("Alex", new[] { "Sam" }), Is.EqualTo("Alex"));
        }

        [Test]
        public void DuplicatesGetANumberIgnoringCase()
        {
            Assert.Multiple(() =>
            {
                Assert.That(PlayerNameRules.MakeUnique("Alex", new[] { "alex" }), Is.EqualTo("Alex (2)"));
                Assert.That(PlayerNameRules.MakeUnique("Alex", new[] { "Alex", "Alex (2)" }), Is.EqualTo("Alex (3)"));
            });
        }

        [Test]
        public void NumberedDuplicatesStillFitTheMaximum()
        {
            string full = "ABCDEFGHIJKLMNOP";

            string unique = PlayerNameRules.MakeUnique(full, new[] { full });

            Assert.Multiple(() =>
            {
                Assert.That(unique, Has.Length.LessThanOrEqualTo(PlayerNameRules.MaxLength));
                Assert.That(unique, Does.EndWith(" (2)"));
            });
        }

        [Test]
        public void NoTakenListMeansTheNameIsFree()
        {
            Assert.That(PlayerNameRules.MakeUnique("Alex", null), Is.EqualTo("Alex"));
        }
    }
}
