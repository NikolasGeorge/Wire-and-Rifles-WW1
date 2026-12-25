using NUnit.Framework;

public class SightRulesTests
{
    private static readonly float Hip = SightRules.Cone(80f, 16f / 9f), Scope = SightRules.Cone(10f, 16f / 9f);

    [TestCase(0f, 100f, true)]          // straight ahead
    [TestCase(100f, 100f, true)]        // at the edge of the picture and a little past it
    [TestCase(0f, -100f, false)]        // behind him
    [TestCase(-100f, -20f, false)]
    [TestCase(0f, -15f, true)]          // behind him, but near: his shadow
    public void WhoIsPosed(float right, float ahead, bool posed)
    {
        Assert.That(SightRules.MaySee(right, 0f, ahead, 0f, 0f, 1f, Hip), Is.EqualTo(posed));
    }

    [Test]
    public void ThroughAScopeFewer()
    {
        Assert.That(SightRules.MaySee(100f, 0f, 100f, 0f, 0f, 1f, Scope), Is.False);
        Assert.That(SightRules.MaySee(10f, 0f, 100f, 0f, 0f, 1f, Scope), Is.True);
    }

    [Test]
    public void NoCornerOfTheScreenIsMissed()
    {
        foreach (float view in new[] { 5f, 40f, 80f, 100f })
        {
            double up = System.Math.Tan(view * System.Math.PI / 360.0), side = up * 21.0 / 9.0;
            Assert.That(SightRules.MaySee((float)(side * 200), (float)(up * 200), 200f, 0f, 0f, 1f, SightRules.Cone(view, 21f / 9f)), Is.True);
        }
    }
}
