using NUnit.Framework;

public class EasedTests
{
    [Test]
    public void MovesEvenlyBetweenTwoThatComeIn()
    {
        var eased = new Eased();
        Assert.That(eased.Step(10f, 0f), Is.EqualTo(10f));
        float before = 10f;

        for (int i = 1; i <= 10; i++)
        {
            float shown = eased.Step(12f, i * 0.01f);
            Assert.That(shown - before, Is.EqualTo(2f / Eased.Over * 0.01f).Within(0.01f));
            before = shown;
        }

        Assert.That(eased.Step(12f, 0.2f), Is.EqualTo(12f));
    }

    [Test]
    public void ANewRoundOrAnotherThingIsThereAtOnce()
    {
        var eased = new Eased();
        eased.Step(100f, 0f);
        Assert.That(eased.Step(0f, 0.01f), Is.EqualTo(0f));
        Assert.That(eased.Step(5f, 0.02f, 30f, 7), Is.EqualTo(5f));
    }

    [Test]
    public void NeverGoesPastIt()
    {
        var eased = new Eased();
        eased.Step(0f, 0f);
        Assert.That(eased.Step(-3f, 5f), Is.EqualTo(-3f));
        Assert.That(eased.Step(-3f, 9f), Is.EqualTo(-3f));
    }
}
