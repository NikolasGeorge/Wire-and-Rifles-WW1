using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class BotSteeringTests
    {
        [TestCase(0f, 90f, 90f)]
        [TestCase(90f, 0f, -90f)]
        [TestCase(350f, 10f, 20f)]
        [TestCase(10f, 350f, -20f)]
        [TestCase(0f, 180f, 180f)]
        [TestCase(-170f, 170f, -20f)]
        [TestCase(720f, 30f, 30f)]
        public void TurnsTheShortWay(float from, float to, float expected)
        {
            Assert.That(BotSteering.DeltaAngle(from, to), Is.EqualTo(expected).Within(0.001f));
        }

        [Test]
        public void MouseDeltaTimesLookSpeedGivesTheTurn()
        {
            float lookSpeed = 0.12f;
            float delta = BotSteering.MouseDeltaForTurn(6f, lookSpeed, 12f);

            Assert.That(delta * lookSpeed, Is.EqualTo(6f).Within(0.001f));
        }

        [Test]
        public void TurnIsLimitedPerFrame()
        {
            float lookSpeed = 0.5f;

            Assert.That(BotSteering.MouseDeltaForTurn(170f, lookSpeed, 12f) * lookSpeed, Is.EqualTo(12f).Within(0.001f));
            Assert.That(BotSteering.MouseDeltaForTurn(-170f, lookSpeed, 12f) * lookSpeed, Is.EqualTo(-12f).Within(0.001f));
        }

        [Test]
        public void ZeroLookSpeedDoesNotDivideByZero()
        {
            Assert.That(BotSteering.MouseDeltaForTurn(30f, 0f, 12f), Is.EqualTo(0f));
        }

        [TestCase(0f, 1f, 0f)]
        [TestCase(1f, 0f, 90f)]
        [TestCase(0f, -1f, 180f)]
        [TestCase(-1f, 0f, -90f)]
        public void HeadingMatchesUnityYaw(float x, float z, float expected)
        {
            Assert.That(System.Math.Abs(BotSteering.DeltaAngle(BotSteering.HeadingOf(x, z), expected)), Is.LessThan(0.001f));
        }
    }
}
