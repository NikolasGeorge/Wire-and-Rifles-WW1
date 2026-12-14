using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// Chat text is shown with rich text on every client, so the server's
    /// cleanup is what stops one player restyling everyone's screen.
    /// </summary>
    public class ChatRulesTests
    {
        [TestCase("hello", "hello")]
        [TestCase("  push   to   B  ", "push to B")]
        [TestCase("line\none\ttab", "line one tab")]
        [TestCase("<color=red>RED</color>", "color=redRED/color")]
        [TestCase("<size=200>big", "size=200big")]
        [TestCase("bell\u0007", "bell")]
        [TestCase("Grüße, ça va?", "Grüße, ça va?")]
        public void CleansText(string input, string expected)
        {
            Assert.That(ChatRules.Sanitize(input), Is.EqualTo(expected));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("<<>>")]
        public void NothingLeftMeansNothingToSend(string input)
        {
            Assert.That(ChatRules.Sanitize(input), Is.Empty);
        }

        [Test]
        public void LongMessagesAreCut()
        {
            string cleaned = ChatRules.Sanitize(new string('a', 500));

            Assert.That(cleaned.Length, Is.EqualTo(ChatRules.MaxLength));
        }

        [Test]
        public void CutNeverEndsOnASpace()
        {
            string input = new string('a', ChatRules.MaxLength - 1) + " b";

            Assert.That(ChatRules.Sanitize(input), Does.Not.EndWith(" "));
            Assert.That(ChatRules.Sanitize(input).Length, Is.LessThanOrEqualTo(ChatRules.MaxLength));
        }

        [Test]
        public void ABurstIsAllowedThenItSlowsDown()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(burst: 3, secondsPerMessage: 2f);

            Assert.That(limiter.TryConsume(0f), Is.True);
            Assert.That(limiter.TryConsume(0.1f), Is.True);
            Assert.That(limiter.TryConsume(0.2f), Is.True);
            Assert.That(limiter.TryConsume(0.3f), Is.False);

            // One message earned back every 2 seconds.
            Assert.That(limiter.TryConsume(2.4f), Is.True);
            Assert.That(limiter.TryConsume(2.5f), Is.False);
        }

        [Test]
        public void WaitingRefillsOnlyUpToTheBurst()
        {
            ChatRateLimiter limiter = new ChatRateLimiter(burst: 2, secondsPerMessage: 1f);

            Assert.That(limiter.TryConsume(0f), Is.True);
            Assert.That(limiter.TryConsume(1000f), Is.True);
            Assert.That(limiter.TryConsume(1000f), Is.True);
            Assert.That(limiter.TryConsume(1000f), Is.False);
        }
    }
}
