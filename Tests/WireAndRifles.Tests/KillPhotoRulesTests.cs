using NUnit.Framework;

public class KillPhotoRulesTests
{
    [Test]
    public void AFarManIsDrawnNearer()
    {
        float before = 180f;

        for (float metres = 1f; metres < 300f; metres += 5f)
        {
            float fov = KillPhotoRules.EyeFov(metres);
            Assert.That(fov, Is.LessThanOrEqualTo(before).And.InRange(3.5f, 55f));
            before = fov;
        }

        Assert.That(KillPhotoRules.EyeFov(0f), Is.EqualTo(55f));
    }

    [TestCase(0.05f, true, false, false)] // too early for anything
    [TestCase(0.2f, true, true, false)]   // he is still in sight: wait
    [TestCase(0.2f, true, false, true)]   // he drops behind the parapet
    [TestCase(0.2f, false, false, false)] // never was in sight
    [TestCase(0.5f, false, false, true)]
    [TestCase(0.5f, true, true, true)]
    public void HalfASecondAfterOrAsHeDropsOutOfSight(float sinceHit, bool wasSeen, bool isSeen, bool shoot)
    {
        Assert.That(KillPhotoRules.TimeToShoot(sinceHit, KillPhotoRules.Shutter(false, false), wasSeen, isSeen), Is.EqualTo(shoot));
    }

    [Test]
    public void ASniperIsStillLookingThroughHisScope()
    {
        Assert.That(KillPhotoRules.TimeToShoot(0.05f, KillPhotoRules.Shutter(true, false), true, true), Is.False);
        Assert.That(KillPhotoRules.TimeToShoot(0.1f, KillPhotoRules.Shutter(true, false), true, true), Is.True);
        Assert.That(KillPhotoRules.ScopeFov(40f), Is.LessThan(KillPhotoRules.EyeFov(40f)));
    }

    [Test]
    public void HisOwnRifleIsInThePictureOnlyUpClose()
    {
        Assert.That(KillPhotoRules.NearClip(true, KillPhotoRules.EyeFov(10f)), Is.LessThan(0.1f));
        Assert.That(KillPhotoRules.NearClip(true, KillPhotoRules.EyeFov(100f)), Is.GreaterThan(1f));
        Assert.That(KillPhotoRules.NearClip(false, 40f), Is.GreaterThan(1f));
    }

    [Test]
    public void ABlastIsTakenWhileItGoesUp()
    {
        Assert.That(KillPhotoRules.Shutter(false, true), Is.EqualTo(0.2f).Within(0.001f));
        Assert.That(KillPhotoRules.Shutter(false, true), Is.EqualTo(KillPhotoRules.Shutter(true, false) * 2f).Within(0.001f));
        Assert.That(KillFilmRules.BlastFlash(0.15f), Is.EqualTo(0f), "the flash is over by then");
    }

    [Test]
    public void FogNeverHidesHim()
    {
        const float map = 0.0055f; // MapBuilder

        for (float metres = 1f; metres <= 300f; metres += 10f)
        {
            float density = KillPhotoRules.FogDensity(map, metres);
            Assert.That(density, Is.LessThanOrEqualTo(map));
            Assert.That(System.Math.Exp(-density * density * metres * metres), Is.GreaterThan(0.7));
        }

        Assert.That(KillPhotoRules.FogDensity(map, 20f), Is.EqualTo(map), "near ones as in the game");
    }

    [Test]
    public void CaptionNamesThePlayers()
    {
        Assert.That(KillPhotoRules.Name("Pte.", "Harry"), Is.EqualTo("Pte. Harry"));
        Assert.That(KillPhotoRules.Name(null, "Harry"), Is.EqualTo("Harry"));
        Assert.That(KillPhotoRules.Caption("Gefr. Karl"), Does.EndWith("by Gefr. Karl"));
        Assert.That(KillPhotoRules.Caption(null), Does.EndWith("from a bunker"));
    }
}
