using System.Linq;
using NUnit.Framework;

public class BodyExposureTests
{
    private static float Over(float edge, BodyStance stance)
        => BodyExposure.Points.Where(p => BodyExposure.At(p, stance).height > edge).Sum(p => p.share);

    [Test]
    public void All_of_him_is_one() => Assert.That(Over(0f, BodyStance.Standing), Is.EqualTo(1f).Within(0.001f));

    [Test]
    public void The_less_shows_the_less_it_hurts()
    {
        Assert.That(Over(1.5f, BodyStance.Standing), Is.EqualTo(0.12f).Within(0.001f), "his head");
        Assert.That(Over(1.35f, BodyStance.Standing), Is.EqualTo(0.32f).Within(0.001f), "head and shoulders");
        Assert.That(Over(0.95f, BodyStance.Standing), Is.EqualTo(0.68f).Within(0.001f), "from the belly up");
    }

    [Test]
    public void Crouched_he_is_behind_what_only_half_covers_him_standing()
    {
        Assert.That(Over(1.2f, BodyStance.Standing), Is.GreaterThan(0.4f));
        Assert.That(Over(1.2f, BodyStance.Crouched), Is.EqualTo(0f));
    }

    [Test]
    public void Down_he_is_behind_anything()
    {
        Assert.That(Over(0.35f, BodyStance.Down), Is.EqualTo(0f));
        Assert.That(Over(0.05f, BodyStance.Down), Is.EqualTo(1f).Within(0.001f));
    }
}
