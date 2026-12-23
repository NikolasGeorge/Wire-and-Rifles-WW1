using System;
using NUnit.Framework;

public class TurnStepsTests
{
    private const float Dt = 1f / 60f;

    private static TurnSteps Facing(float yaw)
    {
        var feet = new TurnSteps();
        feet.Plant(yaw);
        return feet;
    }

    [Test]
    public void ALittleTurnLeavesHisFeetWhereTheyStand()
    {
        TurnSteps feet = Facing(10f);
        for (int i = 1; i <= 15; i++) feet.Advance(10f + i * 2f, Dt);
        Assert.That(feet.LeftOff, Is.EqualTo(-30f).Within(0.01f));
        Assert.That(feet.RightOff, Is.EqualTo(-30f).Within(0.01f));
        Assert.That(feet.LeftUp + feet.RightUp, Is.EqualTo(0f));
    }

    [TestCase(1f)]
    [TestCase(-1f)]
    public void TheFootOnThatSideGoesFirstAndTheOtherFollows(float way)
    {
        TurnSteps feet = Facing(350f);
        bool leftWent = false, rightWent = false;

        for (int i = 1; i <= 120; i++)
        {
            feet.Advance(350f + way * Math.Min(60f, i * 1.5f), Dt);
            Assert.That(feet.LeftUp * feet.RightUp, Is.EqualTo(0f), "both feet off the ground");
            bool first = !leftWent && !rightWent;
            leftWent |= feet.LeftUp > 0f;
            rightWent |= feet.RightUp > 0f;
            if (first && (leftWent || rightWent)) Assert.That(rightWent, Is.EqualTo(way > 0f));
        }

        Assert.That(leftWent && rightWent, Is.True);
    }

    [TestCase(40f)]
    [TestCase(210f)]
    [TestCase(900f)]
    public void HoweverQuicklyHeTurnsNoLegIsTwistedOff(float degreesASecond)
    {
        TurnSteps feet = Facing(0f);

        for (int i = 1; i <= 600; i++)
        {
            feet.Advance(i * degreesASecond * Dt % 360f, Dt);
            Assert.That(Math.Abs(feet.LeftOff), Is.LessThanOrEqualTo(TurnSteps.Most + 0.01f));
            Assert.That(Math.Abs(feet.RightOff), Is.LessThanOrEqualTo(TurnSteps.Most + 0.01f));
        }
    }

    [TestCase(25f)]
    [TestCase(-38f)]
    [TestCase(170f)]
    public void StandingStillHisFeetComeUnderHimAgain(float turned)
    {
        TurnSteps feet = Facing(0f);
        for (int i = 0; i < 120; i++) feet.Advance(turned, Dt);
        Assert.That(Math.Abs(feet.LeftOff), Is.LessThanOrEqualTo(TurnSteps.CloseUp));
        Assert.That(Math.Abs(feet.RightOff), Is.LessThanOrEqualTo(TurnSteps.CloseUp));
        Assert.That(feet.LeftUp + feet.RightUp, Is.EqualTo(0f));
    }

    [Test]
    public void AFootNeverJumps()
    {
        TurnSteps feet = Facing(0f);
        float lastLeft = 0f, lastRight = 0f;

        for (int i = 1; i <= 300; i++)
        {
            float yaw = 210f * i * Dt;
            feet.Advance(yaw, Dt);
            float left = yaw + feet.LeftOff, right = yaw + feet.RightOff;
            Assert.That(Math.Abs(TurnSteps.Delta(lastLeft, left)), Is.LessThan(26f));
            Assert.That(Math.Abs(TurnSteps.Delta(lastRight, right)), Is.LessThan(26f));
            lastLeft = left;
            lastRight = right;
        }
    }
}
