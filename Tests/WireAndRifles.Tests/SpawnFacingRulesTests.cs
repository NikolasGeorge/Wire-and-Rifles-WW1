using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SpawnFacingRulesTests
    {
        private static FacingPoint At(float z, bool toTake, bool inside = false) => new FacingPoint { X = 45f, Z = z, ToTake = toTake, Inside = inside };

        [Test]
        public void LooksToTheNearestThereIsToTake()
        {
            // Allied trench (his), bridge (nobody's), Central trench (the enemy's).
            FacingPoint[] points = { At(144f, false), At(0f, true), At(-144f, true) };
            Assert.That(SpawnFacingRules.Pick(points, 45f, 238f), Is.EqualTo(1));
        }

        [Test]
        public void NotToTheOneHeStandsOn()
        {
            FacingPoint[] points = { At(144f, false), At(0f, false, true), At(-144f, true) };
            Assert.That(SpawnFacingRules.Pick(points, 45f, 5f), Is.EqualTo(2));
        }

        [Test]
        public void ToTheNearestIfAllAreHis()
        {
            FacingPoint[] points = { At(144f, false), At(0f, false), At(-144f, false) };
            Assert.That(SpawnFacingRules.Pick(points, 45f, 238f), Is.EqualTo(0));
            Assert.That(SpawnFacingRules.Pick(new FacingPoint[0], 0f, 0f), Is.EqualTo(-1));
        }

        [Test]
        public void TurnsAsUnityDoes()
        {
            Assert.That(SpawnFacingRules.Yaw(0f, 0f, 0f, 5f), Is.EqualTo(0f).Within(0.01f));
            Assert.That(SpawnFacingRules.Yaw(0f, 0f, 5f, 0f), Is.EqualTo(90f).Within(0.01f));
            Assert.That(System.Math.Abs(SpawnFacingRules.Yaw(0f, 10f, 0f, 0f)), Is.EqualTo(180f).Within(0.01f));
        }
    }
}
