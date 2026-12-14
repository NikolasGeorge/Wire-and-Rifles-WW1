using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class JoinRulesTests
    {
        [Test]
        public void SameVersionAndNoPasswordIsAccepted()
        {
            Assert.That(JoinRules.Decide("0.2.1", "0.2.1", "", "", false), Is.EqualTo(JoinDecision.Accepted));
        }

        [Test]
        public void VersionIsCheckedBeforeEverythingElse()
        {
            Assert.That(JoinRules.Decide("0.2.1", "0.2.0", "secret", "wrong", true),
                Is.EqualTo(JoinDecision.VersionMismatch));
        }

        [Test]
        public void KickedPlayersStayOutEvenWithThePassword()
        {
            Assert.That(JoinRules.Decide("1", "1", "secret", "secret", true), Is.EqualTo(JoinDecision.Kicked));
        }

        [TestCase("secret", "secret", JoinDecision.Accepted)]
        [TestCase("secret", " secret ", JoinDecision.Accepted)]
        [TestCase("secret", "Secret", JoinDecision.WrongPassword)]
        [TestCase("secret", "", JoinDecision.WrongPassword)]
        [TestCase("secret", null, JoinDecision.WrongPassword)]
        [TestCase("", "anything", JoinDecision.Accepted)]
        [TestCase("   ", "", JoinDecision.Accepted)]
        public void PasswordRules(string server, string client, JoinDecision expected)
        {
            Assert.That(JoinRules.Decide("1", "1", server, client, false), Is.EqualTo(expected));
        }

        [Test]
        public void LongPasswordsAreCutTheSameWayOnBothSides()
        {
            string longPassword = new string('a', 50);

            Assert.That(JoinRules.CleanPassword(longPassword).Length, Is.EqualTo(JoinRules.MaxPasswordLength));
            Assert.That(JoinRules.Decide("1", "1", longPassword, longPassword + "zzz", false), Is.EqualTo(JoinDecision.Accepted));
        }

        [Test]
        public void MessagesSayWhatToDo()
        {
            Assert.That(JoinRules.RefusalMessage(JoinDecision.VersionMismatch, "0.2.0", "0.2.1", ""),
                Does.Contain("you have 0.2.0").And.Contain("the host has 0.2.1"));
            Assert.That(JoinRules.RefusalMessage(JoinDecision.WrongPassword, "1", "1", ""), Does.Contain("has a password"));
            Assert.That(JoinRules.RefusalMessage(JoinDecision.WrongPassword, "1", "1", "guess"), Does.StartWith("Wrong password"));
            Assert.That(JoinRules.RefusalMessage(JoinDecision.Kicked, "1", "1", ""), Does.Contain("kicked"));
            Assert.That(JoinRules.RefusalMessage(JoinDecision.Accepted, "1", "1", ""), Is.Null);
        }

        [Test]
        public void WireValuesArePinned()
        {
            Assert.That((byte)JoinDecision.Accepted, Is.EqualTo(0));
            Assert.That((byte)JoinDecision.VersionMismatch, Is.EqualTo(1));
            Assert.That((byte)JoinDecision.WrongPassword, Is.EqualTo(2));
            Assert.That((byte)JoinDecision.Kicked, Is.EqualTo(3));
        }

        [TestCase("81.2.3.4", true)]
        [TestCase("192.168.1.20", true)]
        [TestCase("2001:db8::5", true)]
        [TestCase("127.0.0.1", false)]
        [TestCase("127.0.0.2", false)]
        [TestCase("::1", false)]
        [TestCase("::ffff:127.0.0.1", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void KicksDoNotBanLoopback(string address, bool banned)
        {
            Assert.That(JoinRules.ShouldBanAddress(address), Is.EqualTo(banned));
        }
    }
}
