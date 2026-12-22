using NUnit.Framework;

namespace WireAndRifles.Tests
{
    // The map: Allied base z 238, trench A 144, bridge B 0, trench C -144,
    // Central base -238.
    public class DeployMapRulesTests
    {
        private const int HQ = DeployMapRules.Headquarters;
        private const int A = 0, B = 1, C = 2;

        private static DeployPoint At(float z, bool ours, bool inPlay) =>
            new DeployPoint { X = 45f, Z = z, Spawnable = ours, InPlay = inPlay };

        private static int Allied(DeployPoint a, DeployPoint b, DeployPoint c) =>
            DeployMapRules.ClosestToTheFight(new[] { a, b, c }, 45f, 238f, 45f, -238f);

        private static int Central(DeployPoint a, DeployPoint b, DeployPoint c) =>
            DeployMapRules.ClosestToTheFight(new[] { a, b, c }, 45f, -238f, 45f, 238f);

        [Test]
        public void FrontLineFollowsTheFight()
        {
            Assert.That(Allied(At(144, false, true), At(0, false, false), At(-144, false, false)), Is.EqualTo(HQ), "his trench not taken yet");
            Assert.That(Allied(At(144, true, false), At(0, false, true), At(-144, false, false)), Is.EqualTo(A), "the middle is open");
            Assert.That(Allied(At(144, true, false), At(0, true, true), At(-144, false, false)), Is.EqualTo(B), "holding the middle");
            Assert.That(Allied(At(144, true, false), At(0, true, false), At(-144, false, true)), Is.EqualTo(B), "attacking the trench");
            Assert.That(Allied(At(144, true, true), At(0, false, false), At(-144, false, false)), Is.EqualTo(A), "his trench attacked");
            Assert.That(Allied(At(144, false, true), At(0, false, false), At(-144, false, false)), Is.EqualTo(HQ), "enemy in his trench");
        }

        [Test]
        public void TheOtherSideSeesItsOwn()
        {
            Assert.That(Central(At(144, false, false), At(0, false, true), At(-144, true, false)), Is.EqualTo(C));
            Assert.That(Central(At(144, false, true), At(0, true, false), At(-144, true, false)), Is.EqualTo(B));
        }

        [Test]
        public void ConquestGoesForwardThroughWhatWeHold()
        {
            Assert.That(Allied(At(144, false, true), At(0, false, true), At(-144, false, true)), Is.EqualTo(HQ), "nothing held");
            Assert.That(Allied(At(144, true, true), At(0, true, true), At(-144, false, true)), Is.EqualTo(B));
            Assert.That(Allied(At(144, true, true), At(0, false, true), At(-144, true, true)), Is.EqualTo(C), "both as close: the forward one");
            Assert.That(Allied(At(144, true, true), At(0, true, true), At(-144, true, true)), Is.EqualTo(C), "all held");
        }

        [Test]
        public void WithNothingInPlayTheOneNearestTheEnemy()
        {
            Assert.That(Allied(At(144, true, false), At(0, false, false), At(-144, false, false)), Is.EqualTo(A));
            Assert.That(DeployMapRules.ClosestToTheFight(new DeployPoint[0], 0f, 0f, 0f, 100f), Is.EqualTo(HQ));
        }
    }
}
