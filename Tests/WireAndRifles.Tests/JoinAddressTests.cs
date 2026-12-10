using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// What players type or paste into the join box. A parse mistake here
    /// shows up as "can't connect" with nothing pointing at the cause.
    /// </summary>
    public class JoinAddressTests
    {
        private const ushort DefaultPort = 7770;

        [TestCase("81.2.3.4", "81.2.3.4", 7770)]
        [TestCase("  81.2.3.4  ", "81.2.3.4", 7770)]
        [TestCase("81.2.3.4:7771", "81.2.3.4", 7771)]
        [TestCase("localhost", "localhost", 7770)]
        [TestCase("myhost.ddns.net:9000", "myhost.ddns.net", 9000)]
        [TestCase("[2001:db8::1]:7771", "2001:db8::1", 7771)]
        [TestCase("[2001:db8::1]", "2001:db8::1", 7770)]
        [TestCase("2001:db8::1", "2001:db8::1", 7770)]
        public void AcceptsAddressesWithOrWithoutAPort(string input, string expectedHost, int expectedPort)
        {
            bool ok = JoinAddress.TryParse(input, DefaultPort, out string host, out ushort port);

            Assert.Multiple(() =>
            {
                Assert.That(ok, Is.True);
                Assert.That(host, Is.EqualTo(expectedHost));
                Assert.That(port, Is.EqualTo(expectedPort));
            });
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("81.2.3.4:")]
        [TestCase("81.2.3.4:0")]
        [TestCase("81.2.3.4:70000")]
        [TestCase("81.2.3.4:port")]
        [TestCase(":7770")]
        [TestCase("81.2.3.4 7770")]
        [TestCase("[2001:db8::1]7771")]
        [TestCase("[]:7770")]
        public void RejectsInputThatIsNotAnAddress(string input)
        {
            Assert.That(JoinAddress.TryParse(input, DefaultPort, out _, out _), Is.False);
        }
    }
}
