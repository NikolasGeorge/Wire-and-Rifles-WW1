using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GarrisonRulesTests
    {
        private const Team Allied = Team.AlliedPowers;
        private const Team Central = Team.CentralPowers;

        [Test]
        public void ConquestMansEveryPostAttackAndSecureOnlyTheDefenders()
        {
            Assert.That(GarrisonRules.PostActive(Allied, false, Team.Neutral), Is.True);
            Assert.That(GarrisonRules.PostActive(Central, false, Team.Neutral), Is.True);
            Assert.That(GarrisonRules.PostActive(Allied, true, Allied), Is.False);
            Assert.That(GarrisonRules.PostActive(Central, true, Allied), Is.True);
            Assert.That(GarrisonRules.PostActive(Team.Neutral, false, Team.Neutral), Is.False);
        }

        [Test]
        public void FiresOnlyWhileTheRoundCountsOrInWarmup()
        {
            Assert.That(GarrisonRules.PhaseFires(RoundPhase.Live), Is.True);
            Assert.That(GarrisonRules.PhaseFires(RoundPhase.Warmup), Is.True);
            Assert.That(GarrisonRules.PhaseFires(RoundPhase.PreRound), Is.False);
            Assert.That(GarrisonRules.PhaseFires(RoundPhase.RoundOver), Is.False);
            Assert.That(GarrisonRules.PhaseFires(RoundPhase.MatchOver), Is.False);
        }

        [Test]
        public void AimGetsWorseWithRangeAndMovementAndSettlesOnTheTarget()
        {
            float near = GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 20f, 0f, 3, 1f);
            float far = GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 100f, 0f, 3, 1f);
            float running = GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 20f, 6f, 3, 1f);
            float firstShot = GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 20f, 0f, 0, 1f);

            Assert.That(far, Is.GreaterThan(near));
            Assert.That(running, Is.GreaterThan(near));
            Assert.That(firstShot, Is.GreaterThan(near));
            Assert.That(GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 20f, 0f, 3, 2f), Is.EqualTo(near * 2f).Within(1e-4));
        }

        [Test]
        public void OkAccuracyNotAimbot()
        {
            // A torso is ~0.25 m to either side: at 50 m the spread has to be
            // well past that, so most rounds miss a standing man.
            Assert.That(GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 50f, 0f, 3, 1f), Is.GreaterThan(0.5f));
            Assert.That(GarrisonRules.AimSpreadMetres(GarrisonRole.Lmg, 50f, 0f, 3, 1f), Is.GreaterThan(0.8f));
        }

        [Test]
        public void ReactionTakesLongerAtRange()
        {
            Assert.That(GarrisonRules.ReactionSeconds(GarrisonRole.Rifleman, 100f),
                Is.GreaterThan(GarrisonRules.ReactionSeconds(GarrisonRole.Rifleman, 10f)));
            Assert.That(GarrisonRules.ReactionSeconds(GarrisonRole.Rifleman, 0f), Is.GreaterThanOrEqualTo(0.5f));
        }

        [Test]
        public void RiflemenWorkTheBoltAndTheLmgFiresBursts()
        {
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, false, 0f), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, false, 1f), Is.EqualTo(3.2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Lmg, true, 0.5f), Is.EqualTo(GarrisonRules.LmgRoundInterval));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Lmg, false, 0f), Is.GreaterThanOrEqualTo(1.4f));

            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                Assert.That(GarrisonRules.BurstLength(roll), Is.InRange(4, 7));
            }
        }

        [Test]
        public void RiflemenHitLikeTheSemiAutoAndTheGunnerLikeTheLmg()
        {
            WeaponProfile rifle = WeaponProfiles.Get(WeaponId.SemiAutoRifle);
            WeaponProfile lmg = WeaponProfiles.Get(WeaponId.Lmg);

            Assert.That(GarrisonRules.Damage(GarrisonRole.Rifleman, 10f, false), Is.EqualTo(rifle.damageClose));
            Assert.That(GarrisonRules.Damage(GarrisonRole.Rifleman, 140f, false), Is.EqualTo(rifle.damageLong));
            Assert.That(GarrisonRules.Damage(GarrisonRole.Rifleman, 140f, true), Is.EqualTo(rifle.damageClose));
            Assert.That(GarrisonRules.Damage(GarrisonRole.Lmg, 75f, false), Is.EqualTo(lmg.damageMid));
        }

        [Test]
        public void ArcIsMeasuredEitherSideAndCapped()
        {
            Assert.That(GarrisonRules.InArc(-20f, 25f, 10f), Is.True);
            Assert.That(GarrisonRules.InArc(20f, 25f, 10f), Is.False);
            Assert.That(GarrisonRules.InArc(350f, 25f, 10f), Is.True);
            Assert.That(GarrisonRules.InArc(80f, 180f, 180f), Is.False);
            Assert.That(GarrisonRules.NormalizeAngle(190f), Is.EqualTo(-170f).Within(1e-4));
        }

        [Test]
        public void ManningNeedsYourOwnKilledPostReachAndSupplies()
        {
            Assert.That(GarrisonRules.CanMan(true, false, true, Allied, Allied, 1.5f, 100, 40), Is.True);
            Assert.That(GarrisonRules.CanMan(true, true, true, Allied, Allied, 1.5f, 100, 40), Is.False, "already manned");
            Assert.That(GarrisonRules.CanMan(false, false, true, Allied, Allied, 1.5f, 100, 40), Is.False, "not in play");
            Assert.That(GarrisonRules.CanMan(true, false, false, Allied, Allied, 1.5f, 100, 40), Is.False, "downed");
            Assert.That(GarrisonRules.CanMan(true, false, true, Central, Allied, 1.5f, 100, 40), Is.False, "enemy");
            Assert.That(GarrisonRules.CanMan(true, false, true, Allied, Allied, 4f, 100, 40), Is.False, "too far");
            Assert.That(GarrisonRules.CanMan(true, false, true, Allied, Allied, 1.5f, 30, 40), Is.False, "short of supplies");
            Assert.That(GarrisonRules.ManCost(GarrisonRole.Lmg, 40, 60), Is.EqualTo(60));
            Assert.That(GarrisonRules.ManCost(GarrisonRole.Rifleman, 40, 60), Is.EqualTo(40));
        }

        private const float Stand = GarrisonRules.PlayerStandEye;
        private const float Crouch = GarrisonRules.PlayerCrouchEye;

        [Test]
        public void StandsWhereAPlayerCouldSeeOutStanding()
        {
            Assert.That(GarrisonRules.ChooseCrouch(1.3f, 1.9f, Stand, Crouch), Is.False);
            Assert.That(GarrisonRules.EyeAt(false, Stand, Crouch, 1.3f, 1.9f), Is.EqualTo(Stand).Within(1e-4));
        }

        [Test]
        public void CrouchesRatherThanPokeHisHeadOverALowWindow()
        {
            // Standing, his eye (1.6) would be over the top of a 0.9-1.4 slit.
            Assert.That(GarrisonRules.ChooseCrouch(0.9f, 1.4f, Stand, Crouch), Is.True);
            Assert.That(GarrisonRules.EyeAt(true, Stand, Crouch, 0.9f, 1.4f), Is.EqualTo(Crouch).Within(1e-4));
        }

        [Test]
        public void BetweenTheTwoHeTakesTheNearerAndLeansIntoTheOpening()
        {
            // A slit at 1.2-1.45: crouched is 0.19 under it, standing 0.2 over.
            Assert.That(GarrisonRules.ChooseCrouch(1.2f, 1.45f, Stand, Crouch), Is.True);
            float eye = GarrisonRules.EyeAt(true, Stand, Crouch, 1.2f, 1.45f);
            Assert.That(eye, Is.InRange(1.2f, 1.45f));

            // Never above the top of the opening.
            Assert.That(GarrisonRules.EyeAt(false, Stand, Crouch, 0.8f, 1.3f), Is.LessThan(1.3f));
        }

        [Test]
        public void AFlankerHasToStayInSightBeforeHeTurns()
        {
            Assert.That(GarrisonRules.FlankerNoticed(10f, 10f + GarrisonRules.FlankNoticeSeconds - 0.1f), Is.False);
            Assert.That(GarrisonRules.FlankerNoticed(10f, 10f + GarrisonRules.FlankNoticeSeconds), Is.True);
        }

        [Test]
        public void TurnsAtHisRateTheShortWayRound()
        {
            // Never more than the step, and it lands on the goal exactly.
            Assert.That(GarrisonRules.StepTurn(0f, 90f, 40f), Is.EqualTo(40f).Within(1e-4));
            Assert.That(GarrisonRules.StepTurn(70f, 90f, 40f), Is.EqualTo(90f).Within(1e-4));

            // 170 to -170 is 20 degrees across the back, not 340 the long way.
            Assert.That(GarrisonRules.StepTurn(170f, -170f, 5f), Is.EqualTo(175f).Within(1e-4));
            Assert.That(GarrisonRules.StepTurn(178f, -170f, 5f), Is.EqualTo(-177f).Within(1e-4));

            // Quick, but never instant: flanking is a reward.
            Assert.That(GarrisonRules.FlankNoticeSeconds + 180f / GarrisonRules.FlankTurnDegreesPerSecond, Is.GreaterThan(1.5f));
        }

        [Test]
        public void ReturnFireSuppressesHimAndItWearsOff()
        {
            // Two rifle near misses pin him fully; one LMG round a little.
            float level = GarrisonRules.AddSuppression(0f, 100f);
            Assert.That(level, Is.EqualTo(0.5f).Within(1e-4));
            Assert.That(GarrisonRules.AddSuppression(level, 100f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(GarrisonRules.AddSuppression(1f, 100f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(GarrisonRules.AddSuppression(0f, 40f), Is.EqualTo(0.2f).Within(1e-4));

            // Fully pinned, he is clear again in 4 s.
            Assert.That(GarrisonRules.DecaySuppression(1f, 2f), Is.EqualTo(0.5f).Within(1e-4));
            Assert.That(GarrisonRules.DecaySuppression(1f, 4f), Is.EqualTo(0f).Within(1e-4));
            Assert.That(GarrisonRules.DecaySuppression(0.1f, 10f), Is.EqualTo(0f));

            // A blast next to him pins him at once; at the edge of its reach, not at all.
            Assert.That(GarrisonRules.AddBlastSuppression(0f, 1f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(GarrisonRules.AddBlastSuppression(0.3f, 0f), Is.EqualTo(0.3f).Within(1e-4));
        }

        [Test]
        public void SuppressedHeAimsWorseAndFiresSlower()
        {
            Assert.That(GarrisonRules.SuppressedSpread(1f, 0f), Is.EqualTo(1f).Within(1e-4));
            Assert.That(GarrisonRules.SuppressedSpread(1f, 1f), Is.EqualTo(3f).Within(1e-4));
            Assert.That(GarrisonRules.SuppressedSpread(1f, 5f), Is.EqualTo(3f).Within(1e-4));
            Assert.That(GarrisonRules.SuppressedDelay(2f, 0f), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.SuppressedDelay(2f, 1f), Is.EqualTo(3.5f).Within(1e-4));
        }

        [Test]
        public void AnAmmoBoxSpeedsHimUpAndAMedBoxHealsHimNoFurtherThanFull()
        {
            Assert.That(GarrisonRules.SuppliedDelay(2f, false), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.SuppliedDelay(2f, true), Is.EqualTo(1.3f).Within(1e-4));
            Assert.That(GarrisonRules.Heal(50f, 4f), Is.EqualTo(54f).Within(1e-4));
            Assert.That(GarrisonRules.Heal(98f, 4f), Is.EqualTo(GarrisonRules.Health));
            Assert.That(GarrisonRules.Heal(50f, -4f), Is.EqualTo(50f).Within(1e-4));
        }

        [Test]
        public void HeStandsBackAtEaseAndGoesRoundTheWindowToAimAside()
        {
            GarrisonRules.Stand(0f, 1f, out float right, out float forward);
            Assert.That(right, Is.EqualTo(0f).Within(1e-4));
            Assert.That(forward, Is.EqualTo(0f).Within(1e-4), "aiming straight out he is at his post");

            GarrisonRules.Stand(0f, 0f, out right, out forward);
            Assert.That(forward, Is.EqualTo(-GarrisonRules.AtEaseBack).Within(1e-4));
            Assert.That(right, Is.EqualTo(GarrisonRules.AtEaseRight).Within(1e-4));

            // Aiming right he moves left, and the other way about; the line
            // of his gun still meets the middle of the window.
            foreach (float yaw in new[] { -40f, -15f, 15f, 40f })
            {
                GarrisonRules.Stand(yaw, 1f, out right, out forward);
                Assert.That(System.Math.Sign(right), Is.EqualTo(-System.Math.Sign(yaw)));
                double radians = yaw * System.Math.PI / 180.0;
                Assert.That(right + GarrisonRules.WindowDistance * System.Math.Sin(radians), Is.EqualTo(0.0).Within(1e-4));
                Assert.That(forward + GarrisonRules.WindowDistance * System.Math.Cos(radians), Is.EqualTo(GarrisonRules.WindowDistance).Within(1e-4));
            }

            GarrisonRules.Stand(180f, 1f, out right, out forward);
            Assert.That(right, Is.EqualTo(0f).Within(1e-4));
            Assert.That(forward, Is.LessThan(-GarrisonRules.AtEaseBack), "turned round, he is clear of the wall");
        }

        [Test]
        public void HalfTheShotsThroughSmokeGoWide()
        {
            int wide = 0;

            for (int i = 0; i < 1000; i++)
            {
                float aside = GarrisonRules.SmokeAimOff((i + 0.5f) / 1000f, (i * 37 % 1000) / 1000f);

                if (aside != 0f)
                {
                    wide++;
                    Assert.That(System.Math.Abs(aside), Is.InRange(0.89f, 1.81f), "past him, not onto him");
                }
            }

            Assert.That(wide, Is.EqualTo(500));
        }

        [Test]
        public void SmokeCountsWhereverTheLineCrossesIt()
        {
            float r = SmokeRules.RadiusAt(5f);
            Assert.That(r, Is.EqualTo(SmokeRules.Radius).Within(1e-4));
            Assert.That(SmokeRules.Crosses(-50f, 0f, 0f, 50f, 0f, 0f, r), Is.True, "between them");
            Assert.That(SmokeRules.Crosses(-50f, 0f, r - 0.1f, 50f, 0f, r - 0.1f, r), Is.True, "clipping its edge");
            Assert.That(SmokeRules.Crosses(-50f, 0f, r + 0.1f, 50f, 0f, r + 0.1f, r), Is.False, "just past it");
            Assert.That(SmokeRules.Crosses(1f, 0f, 0f, 50f, 0f, 0f, r), Is.True, "he stands in it");
            Assert.That(SmokeRules.Crosses(10f, 0f, 0f, 50f, 0f, 0f, r), Is.False, "it is behind him");
            Assert.That(SmokeRules.Crosses(2f, 0f, 0f, 2f, 0f, 0f, r), Is.True, "no length at all");
            Assert.That(SmokeRules.RadiusAt(SmokeRules.Seconds), Is.EqualTo(0f), "gone");
            Assert.That(SmokeRules.Crosses(-1f, 0f, 0f, 1f, 0f, 0f, 0f), Is.False, "a cloud that is gone");
        }

        [Test]
        public void HisOwnSideNeverSuppressesHim()
        {
            Assert.That(GarrisonRules.Suppresses(Team.AlliedPowers, Team.AlliedPowers), Is.False);
            Assert.That(GarrisonRules.Suppresses(Team.CentralPowers, Team.AlliedPowers), Is.True);
            Assert.That(GarrisonRules.Suppresses(Team.AlliedPowers, Team.CentralPowers), Is.True);
        }

        [Test]
        public void KeepsItsTargetUnlessAnotherIsMuchNearer()
        {
            Assert.That(GarrisonRules.TargetScore(50f, true), Is.LessThan(GarrisonRules.TargetScore(40f, false)));
            Assert.That(GarrisonRules.TargetScore(50f, true), Is.GreaterThan(GarrisonRules.TargetScore(20f, false)));
        }
    }
}
