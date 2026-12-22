using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class FrontLineRulesTests
    {
        private const Team Allied = Team.AlliedPowers;
        private const Team Central = Team.CentralPowers;
        private const Team Nobody = Team.Neutral;

        private static FrontPoints Points(Team middle = Team.Neutral, bool target = false) =>
            new FrontPoints { MiddleOwner = middle, TargetTaken = target };

        [Test]
        public void TheMiddleOpensWhenThePreparingTimeIsOver()
        {
            Assert.That(FrontLineRules.ClockRuns(FrontStage.Prepare, Nobody, Nobody), Is.True);
            Assert.That(FrontLineRules.Next(FrontStage.Prepare, Nobody, Points(), false, false).Stage, Is.EqualTo(FrontStage.Prepare));
            Assert.That(FrontLineRules.Next(FrontStage.Prepare, Nobody, Points(), true, false).Stage, Is.EqualTo(FrontStage.Middle));
        }

        // Trenches 292 m apart, north to south, the line 8 m in front.
        [TestCase(45f, 146f, -8f)]
        [TestCase(45f, 238f, -100f)]
        [TestCase(45f, 138f, 0f)]
        [TestCase(-60f, 133f, 5f)]
        public void TheLineRunsInFrontOfHisOwnTrench(float x, float z, float past)
        {
            Assert.That(FrontLineRules.MetresPast(x, z, 45f, 146f, 45f, -146f, 8f), Is.EqualTo(past).Within(0.001f));
            Assert.That(FrontLineRules.MetresPast(x, -z, 45f, -146f, 45f, 146f, 8f), Is.EqualTo(past).Within(0.001f), "the other side");
        }

        [Test]
        public void WithoutTwoTrenchesThereIsNoLine()
        {
            Assert.That(FrontLineRules.MetresPast(10f, 10f, 45f, 146f, 45f, 146f, 8f), Is.LessThan(0f));
        }

        [Test]
        public void WhoeverTakesTheMiddleHoldsIt()
        {
            Assert.That(FrontLineRules.Next(FrontStage.Middle, Nobody, Points(), false, false).Stage, Is.EqualTo(FrontStage.Middle));
            FrontStep step = FrontLineRules.Next(FrontStage.Middle, Nobody, Points(middle: Central), false, false);
            Assert.That(step.Stage, Is.EqualTo(FrontStage.Hold));
            Assert.That(step.Team, Is.EqualTo(Central));
        }

        [Test]
        public void LosingTheMiddleGivesTheOtherSideItsOwnHold()
        {
            FrontStep step = FrontLineRules.Next(FrontStage.Hold, Allied, Points(middle: Central), true, false);
            Assert.That(step.Stage, Is.EqualTo(FrontStage.Hold));
            Assert.That(step.Team, Is.EqualTo(Central));

            // Knocked off it but not taken: still his to hold, clock stopped.
            step = FrontLineRules.Next(FrontStage.Hold, Allied, Points(), false, true);
            Assert.That(step.Team, Is.EqualTo(Allied));
            Assert.That(FrontLineRules.ClockRuns(FrontStage.Hold, Allied, Nobody), Is.False);
            Assert.That(FrontLineRules.ClockRuns(FrontStage.Hold, Allied, Allied), Is.True);
        }

        [Test]
        public void HoldingItLongEnoughLeadsToTheAttack()
        {
            FrontStep step = FrontLineRules.Next(FrontStage.Hold, Allied, Points(middle: Allied), true, true);
            Assert.That(step.Stage, Is.EqualTo(FrontStage.Hold));
            Assert.That(step.Overtime, Is.True);

            step = FrontLineRules.Next(FrontStage.Hold, Allied, Points(middle: Allied), true, false);
            Assert.That(step.Stage, Is.EqualTo(FrontStage.Assault));
            Assert.That(step.Team, Is.EqualTo(Allied));
            Assert.That(step.Overtime, Is.False);
        }

        [Test]
        public void AFailedAttackFallsBackToHoldingTheMiddle()
        {
            FrontStep step = FrontLineRules.Next(FrontStage.Assault, Allied, Points(), true, true);
            Assert.That(step.Overtime, Is.True);
            Assert.That(step.Team, Is.EqualTo(Allied));

            step = FrontLineRules.Next(FrontStage.Assault, Allied, Points(), true, false);
            Assert.That(step.Stage, Is.EqualTo(FrontStage.Hold), "the enemy attacks the middle, not the trench behind it");
            Assert.That(step.Team, Is.EqualTo(Allied));
            Assert.That(step.Winner, Is.EqualTo(Nobody));

            // Lost too: the enemy has to hold it before he may go for the trench.
            step = FrontLineRules.Next(step.Stage, step.Team, Points(middle: Central), false, true);
            Assert.That((step.Stage, step.Team), Is.EqualTo((FrontStage.Hold, Central)));
            step = FrontLineRules.Next(step.Stage, step.Team, Points(middle: Central), true, false);
            Assert.That((step.Stage, step.Team), Is.EqualTo((FrontStage.Assault, Central)));
        }

        [Test]
        public void TakingTheTrenchWinsTheRound()
        {
            Assert.That(FrontLineRules.Next(FrontStage.Assault, Central, Points(target: true), true, true).Winner, Is.EqualTo(Central));
        }

        [Test]
        public void TheEndsOfTheLineAreTheTrenches()
        {
            Assert.That(FrontLineRules.SidesOf(new[] { 90f, 240f, 380f }), Is.EqualTo(new[] { Allied, Nobody, Central }));
            Assert.That(FrontLineRules.SidesOf(new[] { 380f, 200f, 90f, 240f }), Is.EqualTo(new[] { Central, Nobody, Allied, Nobody }));
            Assert.That(FrontLineRules.SidesOf(new[] { 1f, 2f }), Is.Null);
            Assert.That(FrontLineRules.SidesOf(null), Is.Null);
        }

        [Test]
        public void EachSideCanOnlyTakeItsOwnTrenchAtTheStart()
        {
            FrontLineRules.PointState(FrontStage.Prepare, Nobody, Central, out Team owner, out bool locked, out Team only, out _);
            Assert.That((owner, locked, only), Is.EqualTo((Nobody, false, Central)));

            FrontLineRules.PointState(FrontStage.Prepare, Nobody, Nobody, out owner, out locked, out _, out _);
            Assert.That((owner, locked), Is.EqualTo((Nobody, true)));
        }

        [Test]
        public void OnlyThePointBeingFoughtOverIsOpen()
        {
            foreach (FrontStage stage in new[] { FrontStage.Middle, FrontStage.Hold, FrontStage.Assault })
            {
                foreach (Team side in new[] { Allied, Central, Nobody })
                {
                    FrontLineRules.PointState(stage, Allied, side, out Team owner, out bool locked, out Team only, out bool keep);
                    bool open = side == Nobody ? stage == FrontStage.Middle || stage == FrontStage.Hold : stage == FrontStage.Assault && side == Central;
                    Assert.That(locked, Is.EqualTo(!open), stage + " " + side);
                    Assert.That(only, Is.EqualTo(Nobody));
                    Assert.That(keep, Is.EqualTo(side == Nobody && stage == FrontStage.Hold));

                    if (side != Nobody)
                    {
                        Assert.That(owner, Is.EqualTo(side), "a trench stays its side's until it is taken");
                    }
                }
            }

            // The attackers have the middle to start from.
            FrontLineRules.PointState(FrontStage.Assault, Central, Nobody, out Team middle, out _, out _, out _);
            Assert.That(middle, Is.EqualTo(Central));
        }

        [Test]
        public void TheOrderFitsTheSide()
        {
            Assert.That(FrontLineRules.Order(FrontStage.Prepare, Nobody, Allied, "B", false), Is.EqualTo("TAKE YOUR TRENCH"));
            Assert.That(FrontLineRules.Order(FrontStage.Prepare, Nobody, Allied, "B", true), Is.EqualTo("DIG IN AND BUILD"));
            Assert.That(FrontLineRules.Order(FrontStage.Hold, Allied, Allied, "B", true), Is.EqualTo("HOLD OBJECTIVE B"));
            Assert.That(FrontLineRules.Order(FrontStage.Hold, Allied, Central, "B", true), Is.EqualTo("TAKE OBJECTIVE B"));
            Assert.That(FrontLineRules.Order(FrontStage.Assault, Allied, Allied, "C", true), Is.EqualTo("ATTACK OBJECTIVE C"));
            Assert.That(FrontLineRules.Order(FrontStage.Assault, Allied, Central, "C", true), Is.EqualTo("DEFEND OBJECTIVE C"));
            Assert.That(FrontLineRules.Order(FrontStage.Assault, Allied, Nobody, "C", true), Is.EqualTo("ALLIED POWERS ATTACK C"));
        }
    }
}
