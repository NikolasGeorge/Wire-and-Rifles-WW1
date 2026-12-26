using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class MoveRulesTests
    {
        private static float SecondsTo(float from, float to, float dt)
        {
            float x = from, z = 0f, t = 0f;

            while (x != to && t < 5f)
            {
                (x, z) = MoveRules.Toward(x, z, to, 0f, dt);
                t += dt;
            }

            return t;
        }

        [Test]
        public void HeIsAtAWalkInATenthOfASecondAndTurnsRoundInTwo()
        {
            Assert.That(SecondsTo(0f, 3.5f, 0.001f), Is.EqualTo(0.1f).Within(0.005f));
            Assert.That(SecondsTo(3.5f, 0f, 0.001f), Is.EqualTo(0.1f).Within(0.005f));
            Assert.That(SecondsTo(3.5f, -3.5f, 0.001f), Is.EqualTo(0.2f).Within(0.005f));
        }

        [Test]
        public void ItTakesAsLongAtAnyFrameRate()
        {
            Assert.That(SecondsTo(0f, 6f, 1f / 30f), Is.EqualTo(SecondsTo(0f, 6f, 1f / 240f)).Within(0.035f));
        }

        [Test]
        public void HeNeverGoesPastWhatHeWants()
        {
            Assert.That(MoveRules.Toward(0f, 0f, 2f, -1f, 1f), Is.EqualTo((2f, -1f)));
            Assert.That(MoveRules.Toward(2f, -1f, 2f, -1f, 0f), Is.EqualTo((2f, -1f)));
        }

        [TestCase(0.94f, 0.5f, true)]
        [TestCase(0.94f, 1.0f, true)]
        [TestCase(1.88f, 0.5f, false)]  // two high
        [TestCase(0.94f, 3.0f, false)]  // along the whole of them
        [TestCase(0.25f, 0.5f, false)]  // a step
        public void OnlyOneRowIsVaulted(float height, float thick, bool over)
        {
            Assert.That(MoveRules.Vaults(height, thick), Is.EqualTo(over));
        }

        [TestCase(0f)]
        [TestCase(3.5f)]
        [TestCase(6f)]
        public void HeIsUpBeforeHeRunsIntoThem(float speed)
        {
            float ahead = MoveRules.VaultReach(speed) - 0.55f, left = 1.08f, t = 0f, over = MoveRules.VaultSpeed(speed);
            const float dt = 1f / 60f;

            while (left > 0.06f && t < 1f)
            {
                ahead -= MoveRules.VaultAlong(over, ahead, left) * dt;
                left -= MoveRules.VaultUp(left) * dt;
                t += dt;
            }

            Assert.That(ahead, Is.GreaterThan(-0.05f));
            Assert.That(t, Is.LessThan(0.4f));
        }
    }
}
