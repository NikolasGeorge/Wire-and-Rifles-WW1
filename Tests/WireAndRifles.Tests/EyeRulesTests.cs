using System;
using NUnit.Framework;

public class EyeRulesTests
{
    [Test]
    public void What_counts_most_comes_first()
    {
        Assert.That(EyeRules.Mood(true, true, 0f, 0f, true), Is.EqualTo(EyeMood.Dead));
        Assert.That(EyeRules.Mood(false, true, 0.1f, 0f, true), Is.EqualTo(EyeMood.Hurt));
        Assert.That(EyeRules.Mood(false, true, 9f, 0f, true), Is.EqualTo(EyeMood.Downed));
        Assert.That(EyeRules.Mood(false, false, 9f, 0.2f, true), Is.EqualTo(EyeMood.Startled));
        Assert.That(EyeRules.Mood(false, false, 9f, 9f, true), Is.EqualTo(EyeMood.Aiming));
        Assert.That(EyeRules.Mood(false, false, 9f, 9f, false), Is.EqualTo(EyeMood.Calm));
    }

    [Test]
    public void A_fright_makes_them_tall_with_a_small_pupil()
    {
        EyeLook calm = EyeRules.Of(EyeMood.Calm), fright = EyeRules.Of(EyeMood.Startled);
        Assert.That(fright.height > calm.height * 1.3f && fright.height > fright.width, Is.True);
        Assert.That(fright.pupil < calm.pupil, Is.True);
        Assert.That(EyeRules.Of(EyeMood.Aiming).height < calm.height, Is.True);
    }

    [Test]
    public void They_open_at_once_and_calm_down_slowly()
    {
        EyeLook calm = EyeRules.Of(EyeMood.Calm), fright = EyeRules.Of(EyeMood.Startled);
        float opened = (EyeRules.Towards(calm, fright, 0.1f).height - calm.height) / (fright.height - calm.height);
        float back = (fright.height - EyeRules.Towards(fright, calm, 0.1f).height) / (fright.height - calm.height);
        Assert.That(opened > 0.85f, Is.True, opened.ToString());
        Assert.That(back < 0.5f, Is.True, back.ToString());
    }

    [TestCase(EyeMood.Calm)]
    [TestCase(EyeMood.Aiming)]
    [TestCase(EyeMood.Startled)]
    [TestCase(EyeMood.Downed)]
    public void The_pupil_stays_on_the_white(EyeMood mood)
    {
        const float White = 0.0079f, Pupil = 0.0053f;
        EyeLook look = EyeRules.Of(mood);
        float size = Pupil * MathF.Min(look.pupil, look.height);

        for (int i = 0; i < 16; i++)
        {
            (float x, float y) = EyeRules.Gaze(MathF.Cos(i * 0.3927f) * 3f, MathF.Sin(i * 0.3927f) * 3f, look, White, Pupil);
            Assert.That(MathF.Abs(x) + size <= White * look.width + 1e-5f, Is.True);
            Assert.That(MathF.Abs(y) + size <= MathF.Max(White * look.height, size) + 1e-5f, Is.True);
        }
    }

    [Test]
    public void The_brows_show_what_he_feels()
    {
        Assert.That(EyeRules.Of(EyeMood.Calm).tilt, Is.EqualTo(0f));
        Assert.That(EyeRules.Of(EyeMood.Aiming).tilt, Is.LessThan(0f));
        Assert.That(EyeRules.Of(EyeMood.Hurt).tilt, Is.LessThan(EyeRules.Of(EyeMood.Aiming).tilt));
        Assert.That(EyeRules.Of(EyeMood.Startled).tilt, Is.GreaterThan(0f));
        Assert.That(EyeRules.Of(EyeMood.Startled).brows, Is.GreaterThan(EyeRules.Of(EyeMood.Downed).brows));
        Assert.That(EyeRules.Of(EyeMood.Downed).tilt, Is.GreaterThan(0f));
    }

    [Test]
    public void After_a_fright_he_is_uneasy_then_calm()
    {
        float over = EyeRules.StartledSeconds + 0.1f;
        Assert.That(EyeRules.Mood(false, false, 9f, over, false), Is.EqualTo(EyeMood.Uneasy));
        Assert.That(EyeRules.Mood(false, false, 9f, over, true), Is.EqualTo(EyeMood.Aiming));
        Assert.That(EyeRules.Mood(false, false, 9f, over + EyeRules.UneasySeconds, false), Is.EqualTo(EyeMood.Calm));
        Assert.That(EyeRules.Mood(false, false, 9f, 99f, false, true), Is.EqualTo(EyeMood.Curious));
        Assert.That(EyeRules.Of(EyeMood.Curious).cocked, Is.GreaterThan(0f));
    }

    [Test]
    public void No_blink_without_a_reason()
    {
        Assert.That(EyeRules.Blinks(2f, 9f, EyeMood.Startled, 0f), Is.False);
        Assert.That(EyeRules.Blinks(2f, 0.3f, EyeMood.Calm, 0f), Is.False);
        Assert.That(EyeRules.Blinks(0f, 3f, EyeMood.Calm, 0.01f), Is.False);
        Assert.That(EyeRules.Blinks(1.5f, 3f, EyeMood.Calm, 0.5f), Is.True);
        Assert.That(EyeRules.Blinks(0f, 8f, EyeMood.Calm, 0.99f), Is.True);
    }

    [Test]
    public void On_field_glasses_they_are_round_but_for_the_hurt_and_the_dead()
    {
        Assert.That(EyeRules.LensOpen(EyeRules.Of(EyeMood.Aiming)), Is.EqualTo(1f).Within(0.001f));
        Assert.That(EyeRules.LensOpen(EyeRules.Of(EyeMood.Startled)), Is.EqualTo(1f));
        Assert.That(EyeRules.LensOpen(EyeRules.Of(EyeMood.Hurt)), Is.LessThan(0.85f));
        Assert.That(EyeRules.LensOpen(EyeRules.Of(EyeMood.Dead)), Is.EqualTo(EyeRules.Shut));
        Assert.That(EyeRules.LensPupil(EyeRules.Of(EyeMood.Startled)), Is.LessThan(EyeRules.LensPupil(EyeRules.Of(EyeMood.Calm))));
    }

    [Test]
    public void He_gets_used_to_bullets_but_not_to_shells()
    {
        Assert.That(EyeRules.Frightens(false, 2f), Is.False);
        Assert.That(EyeRules.Frightens(false, 20f), Is.True);
        Assert.That(EyeRules.Frightens(true, 0.5f), Is.True);
    }
}
