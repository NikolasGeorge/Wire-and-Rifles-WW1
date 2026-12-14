using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class DownedPoseRulesTests
    {
        [Test]
        public void NaturalFallWhenThereIsRoom()
        {
            Assert.That(DownedPoseRules.PickDirection(new[] { 5f, 5f, 5f, 5f }, 1.7f), Is.EqualTo(0));
        }

        [Test]
        public void TurnsAwayFromAWallBehind()
        {
            Assert.That(DownedPoseRules.PickDirection(new[] { 0.6f, 4f, 4f, 4f }, 1.7f), Is.EqualTo(1));
            Assert.That(DownedPoseRules.PickDirection(new[] { 0.6f, 0.5f, 2f, 4f }, 1.7f), Is.EqualTo(2));
        }

        [Test]
        public void MostRoomWhenNothingFits()
        {
            Assert.That(DownedPoseRules.PickDirection(new[] { 0.6f, 0.5f, 1.2f, 0.9f }, 1.7f), Is.EqualTo(2));
            Assert.That(DownedPoseRules.PickDirection(new[] { 0.4f, 0.4f, 0.4f, 0.4f }, 1.7f), Is.EqualTo(0), "ties keep the natural fall");
        }

        [Test]
        public void NoCandidates()
        {
            Assert.That(DownedPoseRules.PickDirection(new float[0], 1.7f), Is.EqualTo(-1));
            Assert.That(DownedPoseRules.PickDirection(null, 1.7f), Is.EqualTo(-1));
        }

        [Test]
        public void CandidatesStartWithTheNaturalFall()
        {
            Assert.That(DownedPoseRules.YawCandidates[0], Is.EqualTo(0f));
            Assert.That(DownedPoseRules.YawCandidates, Has.Length.EqualTo(4));
        }

        [Test]
        public void SlopePitch()
        {
            Assert.That(DownedPoseRules.SlopePitchDegrees(0f, 1.5f, 25f), Is.EqualTo(0f));
            Assert.That(DownedPoseRules.SlopePitchDegrees(1.5f, 1.5f, 60f), Is.EqualTo(45f).Within(1e-4f));
            Assert.That(DownedPoseRules.SlopePitchDegrees(-1.5f, 1.5f, 60f), Is.EqualTo(-45f).Within(1e-4f));
        }

        [Test]
        public void SlopePitchIsClamped()
        {
            Assert.That(DownedPoseRules.SlopePitchDegrees(3f, 1.5f, 25f), Is.EqualTo(25f));
            Assert.That(DownedPoseRules.SlopePitchDegrees(-3f, 1.5f, 25f), Is.EqualTo(-25f));
        }

        [Test]
        public void SlopePitchIgnoresBadInput()
        {
            Assert.That(DownedPoseRules.SlopePitchDegrees(1f, 0f, 25f), Is.EqualTo(0f));
            Assert.That(DownedPoseRules.SlopePitchDegrees(float.NaN, 1.5f, 25f), Is.EqualTo(0f));
        }
    }
}
