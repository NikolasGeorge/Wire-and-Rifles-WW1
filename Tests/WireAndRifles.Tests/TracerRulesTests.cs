using NUnit.Framework;

public class TracerRulesTests
{
    [Test]
    public void AsWideOnTheScreenThroughAScopeAsWithout()
    {
        float bare = TracerRules.Width(400f, 80f), scoped = TracerRules.Width(400f, 12f);
        float zoom = (float)(System.Math.Tan(6 * System.Math.PI / 180) / System.Math.Tan(40 * System.Math.PI / 180));
        Assert.That(scoped, Is.EqualTo(bare * zoom).Within(0.001f));
        Assert.That(TracerRules.Width(1f, 80f), Is.EqualTo(TracerRules.Thick));
    }

    [Test]
    public void FliesWithTheBulletAndEndsWhereItStrikes()
    {
        Assert.That(TracerRules.Span(200f, 700f, 0f, 7f, 0f, out float from, out float to), Is.True);
        Assert.That(from, Is.EqualTo(0f));
        Assert.That(to, Is.EqualTo(7f));
        TracerRules.Span(200f, 700f, 0.1f, 7f, 0f, out from, out to);
        Assert.That(from, Is.EqualTo(70f).Within(0.01f));
        TracerRules.Span(200f, 700f, 0.28f, 7f, 0f, out from, out to);
        Assert.That(to, Is.EqualTo(200f));
        Assert.That(TracerRules.Span(200f, 700f, 0.29f, 7f, 0f, out _, out _), Is.False);
    }

    [Test]
    public void AShortWayIsSeenForAFrameAndHisOwnNotAtHisEye()
    {
        Assert.That(TracerRules.Span(5f, 700f, 0f, 7f, TracerRules.OwnFrom, out float from, out float to), Is.True);
        Assert.That(from, Is.EqualTo(TracerRules.OwnFrom));
        Assert.That(to, Is.EqualTo(5f));
        Assert.That(TracerRules.Span(2f, 700f, 0f, 7f, TracerRules.OwnFrom, out _, out _), Is.False);
    }
}
