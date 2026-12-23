using NUnit.Framework;

public class KillFilmRulesTests
{
    [Test]
    public void RunsThreeSecondsBeforeTheHitOncePageLies()
    {
        Assert.That(KillFilmRules.StartsAt(-5f, 0.7f), Is.EqualTo(-3.7f).Within(0.001f));
        Assert.That(KillFilmRules.StartsAt(-5f, 0f), Is.EqualTo(-3f).Within(0.001f));
        Assert.That(KillFilmRules.StartsAt(-5f, -2f), Is.EqualTo(-3f).Within(0.001f), "the page lay there already");
        Assert.That(KillFilmRules.StartsAt(-1.4f, 0.7f), Is.EqualTo(-1.4f).Within(0.001f), "he had only just arrived");
    }

    [Test]
    public void RemembersEnoughForIt()
    {
        float needed = KillFilmRules.SecondsBefore + NewspaperRules.SpinSeconds + KillPhotoRules.GasShutterSeconds;
        Assert.That(KillFilmRules.KeepSeconds, Is.GreaterThan(needed + 0.2f));
    }

    [Test]
    public void TooLittleOfItIsNotShown()
    {
        Assert.That(KillFilmRules.WorthShowing(-0.5f), Is.False);
        Assert.That(KillFilmRules.WorthShowing(-1.5f), Is.True);
    }

    [Test]
    public void ClosesInOnHimBeforeTheShot()
    {
        Assert.That(KillFilmRules.Closeness(-3f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Closeness(-0.4f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.Closeness(0.3f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.Fov(6f, 0f), Is.EqualTo(KillFilmRules.WidestFov).Within(0.01f));
        Assert.That(KillFilmRules.Fov(6f, 1f), Is.EqualTo(6f).Within(0.01f));
        Assert.That(KillFilmRules.Fov(6f, 0.5f), Is.InRange(6f, KillFilmRules.WidestFov));
        Assert.That(KillFilmRules.Slack(6f, 1f, false), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Slack(55f, 0f, false), Is.EqualTo(180f));
        Assert.That(KillFilmRules.Slack(4f, 0f, true), Is.LessThan(2f), "in the scope from the start");
    }

    [Test]
    public void EndsWhereThePhotographWasTaken()
    {
        Assert.That(KillFilmRules.Settled(0.5f, 0.5f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.Settled(0f, 0.5f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Flash(0f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.Flash(KillFilmRules.FlashSeconds), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Flash(1e30f), Is.EqualTo(0f));
    }

    [Test]
    public void AShotKicksAndIsOver()
    {
        Assert.That(KillFilmRules.Kick(0f), Is.GreaterThan(0.03f));
        Assert.That(KillFilmRules.Kick(-1f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Kick(1f), Is.EqualTo(0f));
    }

    [Test]
    public void MenRoundTheTwoAreInIt()
    {
        Assert.That(KillFilmRules.InPicture(20f, 5f, 40f), Is.True);
        Assert.That(KillFilmRules.InPicture(-15f, 1f, 40f), Is.False, "behind his back");
        Assert.That(KillFilmRules.InPicture(10f, 30f, 40f), Is.False, "far to the side");
        Assert.That(KillFilmRules.InPicture(200f, 1f, 40f), Is.False);
    }

    [Test]
    public void KnowsWhatToFollow()
    {
        Assert.That(KillFilmRules.CauseOf("Frag grenade"), Is.EqualTo(KillCause.Grenade));
        Assert.That(KillFilmRules.CauseOf("Stick grenade"), Is.EqualTo(KillCause.Grenade));
        Assert.That(KillFilmRules.CauseOf("Incendiary"), Is.EqualTo(KillCause.Grenade));
        Assert.That(KillFilmRules.CauseOf(StrikeRules.Get(StrikeType.Howitzer).KillLabel), Is.EqualTo(KillCause.Shell));
        Assert.That(KillFilmRules.CauseOf(StrikeRules.Get(StrikeType.Mortar).KillLabel), Is.EqualTo(KillCause.Shell));
        Assert.That(KillFilmRules.CauseOf(StrikeRules.Get(StrikeType.Creeping).KillLabel), Is.EqualTo(KillCause.Shell));
        Assert.That(KillFilmRules.CauseOf("Gas"), Is.EqualTo(KillCause.Gas));
        Assert.That(KillFilmRules.CauseOf(StrikeRules.Get(StrikeType.Gas).KillLabel), Is.EqualTo(KillCause.Gas));
        Assert.That(KillFilmRules.CauseOf("LMG"), Is.EqualTo(KillCause.Shot));
        Assert.That(KillFilmRules.CauseOf(null), Is.EqualTo(KillCause.Shot));
    }

    [Test]
    public void PullsUpAsItComesDown()
    {
        Assert.That(KillFilmRules.Arrived(-1f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Arrived(0f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.Arrived(-0.9f, -1.5f), Is.EqualTo(1f)); // it lies there already
        Assert.That(KillFilmRules.Arrived(-1.5f, -1.5f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.Arrived(0f, -0.1f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.LeftTheHand(0f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.LeftTheHand(1f), Is.EqualTo(1f));
        Assert.That(KillFilmRules.BlastFlash(-0.1f), Is.EqualTo(0f));
        Assert.That(KillFilmRules.BlastFlash(0f), Is.GreaterThan(0.5f));
        Assert.That(KillFilmRules.BlastFlash(0.3f), Is.EqualTo(0f));
    }

    [Test]
    public void TheBlastAndTheManAreBothInThePicture()
    {
        Assert.That(KillFilmRules.BlastMetres(0f, false), Is.LessThan(KillFilmRules.BlastMetres(0f, true)));
        Assert.That(KillFilmRules.BlastMetres(100f, true), Is.LessThanOrEqualTo(18f));

        for (float spread = 0f; spread < 50f; spread += 5f)
        {
            // The picture is 1.79 times as wide as high.
            double half = System.Math.Tan(KillFilmRules.BlastFov(spread) * System.Math.PI / 360.0) * 1.79;
            Assert.That(2.0 * System.Math.Atan(half) * 180.0 / System.Math.PI, Is.GreaterThan(spread + 10f));
        }
    }
}
