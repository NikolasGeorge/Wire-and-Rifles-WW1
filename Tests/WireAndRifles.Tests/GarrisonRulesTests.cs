using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class GarrisonRulesTests
    {
        // Our own numbers; Battlefield 1's are in Bf1GunsTests.
        [SetUp] public void Ours() => Bf1Guns.On = false;
        [TearDown] public void Theirs() => Bf1Guns.On = true;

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
        public void RiflemenWorkTheBoltAndTheLmgFiresBursts()
        {
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, false, 0f), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, false, 1f), Is.EqualTo(3.2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Lmg, true, 0.5f), Is.EqualTo(GarrisonRules.LmgRoundInterval));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Lmg, false, 0f), Is.GreaterThanOrEqualTo(1.4f));

            for (float roll = 0f; roll <= 1f; roll += 0.05f)
            {
                Assert.That(GarrisonRules.BurstLength(roll), Is.InRange(4, 7));
                Assert.That(GarrisonRules.BurstLength(roll, true), Is.InRange(8, 12));
            }
        }

        [Test]
        public void RiflemenHitLikeTheSemiAutoAndTheGunnerLikeTheLmg()
        {
            WeaponProfile rifle = WeaponProfiles.Get(WeaponId.SemiAutoRifle);
            WeaponProfile lmg = WeaponProfiles.Get(WeaponId.Lmg);

            Assert.That(GarrisonRules.Damage(GarrisonRole.Rifleman, 10f), Is.EqualTo(rifle.damageClose));
            Assert.That(GarrisonRules.Damage(GarrisonRole.Rifleman, 140f), Is.EqualTo(rifle.damageLong));
            Assert.That(GarrisonRules.Damage(GarrisonRole.Lmg, 75f), Is.EqualTo(lmg.damageMid));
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

            // One of them turns, the others only if he is still there well after.
            Assert.That(GarrisonRules.FlankerNoticed(10f, 11.5f, 1f, true), Is.False);
            Assert.That(GarrisonRules.FlankerNoticed(10f, 12.5f, 1f, true), Is.True);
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
            Assert.That(GarrisonRules.SuppliedDelay(GarrisonRole.Rifleman, 2f, false), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.SuppliedDelay(GarrisonRole.Rifleman, 2f, true), Is.EqualTo(1.3f).Within(1e-4));
            Assert.That(GarrisonRules.SuppliedDelay(GarrisonRole.Lmg, 2f, true), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.LongBurstSpread(GarrisonRules.UsualBurst - 1), Is.EqualTo(1f)); // a usual burst is as ever
            Assert.That(GarrisonRules.LongBurstSpread(GarrisonRules.UsualBurst), Is.EqualTo(1.5f).Within(1e-4));
            Assert.That(GarrisonRules.LongBurstSpread(11), Is.EqualTo(3f).Within(1e-4));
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
        public void HisOwnSideNeverSuppressesHim()
        {
            Assert.That(GarrisonRules.Suppresses(Team.AlliedPowers, Team.AlliedPowers), Is.False);
            Assert.That(GarrisonRules.Suppresses(Team.CentralPowers, Team.AlliedPowers), Is.True);
            Assert.That(GarrisonRules.Suppresses(Team.AlliedPowers, Team.CentralPowers), Is.True);
        }

        [Test]
        public void OneRifleRoundPinsHimAndASecondOrSoOfQuietLetsHimUp()
        {
            float level = GarrisonRules.AddSuppression(0f, 100f);
            Assert.That(GarrisonRules.IsPinned(false, level), Is.True);
            Assert.That(GarrisonRules.IsPinned(true, GarrisonRules.DecaySuppression(level, 0.8f)), Is.True);
            Assert.That(GarrisonRules.IsPinned(true, GarrisonRules.DecaySuppression(level, 1.5f)), Is.False);
            Assert.That(GarrisonRules.IsPinned(false, 0.3f), Is.False);
        }

        [Test]
        public void TheGunnerPinsPlayersAsASupportDoesAndOneWindowIsNotTheNext()
        {
            Assert.That(GarrisonRules.Pins(GarrisonRules.Gun(GarrisonRole.Lmg, EliteKind.None, Team.AlliedPowers)), Is.EqualTo(WeaponProfiles.Get(WeaponId.Lmg).suppressionMultiplier));
            Assert.That(GarrisonRules.Pins(GarrisonRules.Gun(GarrisonRole.Rifleman, EliteKind.None, Team.AlliedPowers)), Is.InRange(1f, 1.5f));
            Assert.That(GarrisonRules.NearMissMetres, Is.LessThan(2.4f)); // how far apart they stand
        }

        [Test]
        public void AnEliteShootsHisSidesOwnGun()
        {
            Assert.That(GarrisonRules.Gun(GarrisonRole.Lmg, EliteKind.Sentry, Team.AlliedPowers).displayName, Is.EqualTo(WeaponProfiles.Get(WeaponId.Huot).displayName));
            Assert.That(GarrisonRules.Gun(GarrisonRole.Lmg, EliteKind.Sentry, Team.CentralPowers).damageClose, Is.EqualTo(WeaponProfiles.Get(WeaponId.Mg15).damageClose));
            Assert.That(GarrisonRules.Pins(GarrisonRules.Gun(GarrisonRole.Lmg, EliteKind.Sentry, Team.CentralPowers)), Is.EqualTo(3f));
            Bf1Guns.On = true; // as in the game
            Assert.That(GarrisonRules.Gun(GarrisonRole.Rifleman, EliteKind.TrenchRaider, Team.AlliedPowers).damageClose, Is.EqualTo(42f));
            Bf1Guns.On = false;
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, false, 0f, EliteKind.TrenchRaider), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Rifleman, true, 0f, EliteKind.TrenchRaider), Is.EqualTo(GarrisonRules.RaiderRoundInterval));
            Assert.That(GarrisonRules.FiresBursts(GarrisonRole.Rifleman, EliteKind.None), Is.False);
            Assert.That(GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 40f, 0f, 3, 1f, EliteKind.TrenchRaider),
                Is.EqualTo(GarrisonRules.AimSpreadMetres(GarrisonRole.Rifleman, 40f, 0f, 3, 1f) * GarrisonRules.RaiderWider).Within(1e-4));
            Assert.That(GarrisonRules.AimSpreadMetres(GarrisonRole.Lmg, 40f, 0f, 3, 1f, EliteKind.Sentry), Is.EqualTo(GarrisonRules.AimSpreadMetres(GarrisonRole.Lmg, 40f, 0f, 3, 1f)));
            Assert.That(GarrisonRules.FiresBursts(GarrisonRole.Rifleman, EliteKind.TrenchRaider), Is.True);
            Assert.That(GarrisonRules.BurstLength(0f, false, GarrisonRole.Rifleman), Is.EqualTo(2));
            Assert.That(GarrisonRules.BurstLength(1f, false, GarrisonRole.Rifleman), Is.EqualTo(GarrisonRules.RaiderBurst));
            Assert.That(GarrisonRules.BurstLength(1f, true, GarrisonRole.Rifleman), Is.EqualTo(5));
            Assert.That(GarrisonRules.LongBurstSpread(2, GarrisonRole.Rifleman), Is.EqualTo(1f));
            Assert.That(GarrisonRules.LongBurstSpread(3, GarrisonRole.Rifleman), Is.EqualTo(1.5f).Within(1e-4));
            Assert.That(GarrisonRules.SuppliedDelay(GarrisonRole.Rifleman, 2f, true, EliteKind.TrenchRaider), Is.EqualTo(2f).Within(1e-4));
            Assert.That(GarrisonRules.NextShotDelay(GarrisonRole.Lmg, true, 0f, EliteKind.Sentry), Is.EqualTo(GarrisonRules.LmgRoundInterval));
        }

        [Test]
        public void AToolboxMakesAnEliteOfHimOnce()
        {
            Assert.That(GarrisonRules.EliteOf(GarrisonRole.Lmg), Is.EqualTo(EliteKind.Sentry));
            Assert.That(GarrisonRules.EliteOf(GarrisonRole.Rifleman), Is.EqualTo(EliteKind.TrenchRaider));

            bool Can(bool manned = true, EliteKind has = EliteKind.None, bool toolbox = true, Team mine = Team.AlliedPowers, int supplies = 60)
                => GarrisonRules.CanUpgrade(manned, has, toolbox, true, mine, Team.AlliedPowers, 1.5f, supplies, 60);

            Assert.That(Can(), Is.True);
            Assert.That(Can(manned: false), Is.False, "a dead one");
            Assert.That(Can(has: EliteKind.TrenchRaider), Is.False, "is one already");
            Assert.That(Can(toolbox: false), Is.False);
            Assert.That(Can(mine: Team.CentralPowers), Is.False);
            Assert.That(Can(supplies: 59), Is.False);
        }
    }
}
