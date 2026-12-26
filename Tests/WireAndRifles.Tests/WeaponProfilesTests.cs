using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// Weapon stat blocks. These numbers drive server-side damage and fire-rate
    /// validation, so a malformed profile is not just a balance problem — a
    /// zero fireInterval or a negative clip size changes what the server will
    /// accept from a client.
    /// </summary>
    public class WeaponProfilesTests
    {
        // Our own numbers; Battlefield 1's are in Bf1GunsTests.
        [SetUp] public void Ours() => Bf1Guns.On = false;
        [TearDown] public void Theirs() => Bf1Guns.On = true;

        private static WeaponId[] AllWeapons => (WeaponId[])Enum.GetValues(typeof(WeaponId));

        [Test]
        public void EveryWeaponResolvesToANamedProfile()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).displayName, Is.Not.Null.And.Not.Empty,
                    $"{id} has no profile");
            }
        }

        [Test]
        public void EveryWeaponHasADistinctName()
        {
            var names = Array.ConvertAll(AllWeapons, id => WeaponProfiles.Get(id).displayName);
            Assert.That(new System.Collections.Generic.HashSet<string>(names),
                Has.Count.EqualTo(names.Length));
        }

        [Test]
        public void AnUnknownWeaponFallsBackToTheBoltAction()
        {
            // BoltAction is the default arm of the switch, so an unrecognised
            // id yields the standard rifle rather than a zeroed struct. A
            // zeroed struct would mean no damage, no clip, and a zero fire
            // interval the server reads as "unlimited rate of fire".
            var fallback = WeaponProfiles.Get((WeaponId)200);
            Assert.That(fallback.displayName,
                Is.EqualTo(WeaponProfiles.Get(WeaponId.BoltAction).displayName));
            Assert.That(fallback.clipSize, Is.GreaterThan(0));
        }

        [Test]
        public void DamageNeverIncreasesWithDistance()
        {
            // Falloff, not falloff-in-reverse. A mid higher than close means a
            // weapon that rewards backing away.
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                Assert.Multiple(() =>
                {
                    Assert.That(p.damageClose, Is.GreaterThanOrEqualTo(p.damageMid),
                        $"{id}: close < mid");
                    Assert.That(p.damageMid, Is.GreaterThanOrEqualTo(p.damageLong),
                        $"{id}: mid < long");
                });
            }
        }

        [Test]
        public void RangeBandsAreOrdered()
        {
            // close is 0..closeRangeEnd, mid runs to midRangeEnd, long is the
            // rest. Bands out of order make the mid band unreachable.
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                Assert.Multiple(() =>
                {
                    Assert.That(p.closeRangeEnd, Is.GreaterThan(0f), $"{id}: close band");
                    Assert.That(p.midRangeEnd, Is.GreaterThan(p.closeRangeEnd),
                        $"{id}: mid band does not extend past close");
                    Assert.That(p.range, Is.GreaterThanOrEqualTo(p.midRangeEnd),
                        $"{id}: max range falls inside the mid band");
                });
            }
        }

        [Test]
        public void BulletsReachTheOtherSideOfTheMap()
        {
            foreach (var id in AllWeapons.Where(id => !WeaponProfiles.IsShotgun(id) && id != WeaponId.Flamethrower))
            {
                Assert.That(WeaponProfiles.Get(id).range, Is.GreaterThan(550f), id.ToString());
            }

            Assert.That(WeaponProfiles.Get(WeaponId.Flamethrower).range, Is.EqualTo(WeaponProfiles.FlameRange), "fire does not fly like a bullet");
        }

        [Test]
        public void EveryWeaponDealsDamage()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).damageLong, Is.GreaterThan(0f),
                    $"{id} deals no damage at range");
            }
        }

        [Test]
        public void AmmoAndTimingValuesArePositive()
        {
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                Assert.Multiple(() =>
                {
                    Assert.That(p.clipSize, Is.GreaterThan(0), $"{id} clip");
                    Assert.That(p.reserveAmmo, Is.GreaterThan(0), $"{id} reserve");
                    Assert.That(p.fireInterval, Is.GreaterThan(0f), $"{id} fire interval");
                    Assert.That(p.reloadTime, Is.GreaterThan(0f), $"{id} reload");
                    Assert.That(p.muzzleVelocity, Is.GreaterThan(0f), $"{id} muzzle velocity");
                });
            }
        }

        [Test]
        public void EveryWeaponFiresAtLeastOneProjectile()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).pelletsPerShot, Is.GreaterThanOrEqualTo(1),
                    $"{id} fires nothing");
            }
        }

        [Test]
        public void OnlyShotgunsAndFireSpread()
        {
            foreach (var id in AllWeapons)
            {
                var pellets = WeaponProfiles.Get(id).pelletsPerShot;
                if (WeaponProfiles.IsShotgun(id) || id == WeaponId.Flamethrower)
                    Assert.That(pellets, Is.GreaterThan(1));
                else
                    Assert.That(pellets, Is.EqualTo(1), $"{id} should be single-projectile");
            }
        }

        [Test]
        public void AimingIsMoreAccurateThanFiringFromTheHip()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).aimingInaccuracyMultiplier,
                    Is.LessThan(1f).And.GreaterThan(0f),
                    $"{id}: aiming does not improve accuracy");
            }
        }

        [Test]
        public void ABoltActionIsToBeAimed()
        {
            foreach (var id in new[] { WeaponId.BoltAction, WeaponId.LeeEnfield, WeaponId.ScopedBoltAction, WeaponId.ScopedGewehr })
            {
                var gun = WeaponProfiles.Get(id);
                Assert.That(gun.baseInaccuracyAngle + gun.movingInaccuracyPenalty + gun.hipInaccuracyPenalty, Is.EqualTo(2.5f).Within(0.001f), id.ToString());
                Assert.That(gun.damageClose, Is.EqualTo(100f), id + ": aimed at his body, one is enough");
                Assert.That(WeaponProfiles.LimbShare(id), Is.EqualTo(0.75f));
                Assert.That(WeaponProfiles.HeadTimes(id, 2f), Is.EqualTo(2f));
            }
        }

        // One round downs whoever it hits: from the hip it is wilder than any other rifle, and as true as ever once aimed.
        [Test]
        public void TheTankgewehrIsToBeAimed()
        {
            var gun = WeaponProfiles.Get(WeaponId.TankGewehr);
            Assert.That(gun.baseInaccuracyAngle + gun.hipInaccuracyPenalty, Is.EqualTo(6f).Within(0.001f));
            Assert.That(gun.baseInaccuracyAngle * gun.aimingInaccuracyMultiplier, Is.LessThan(0.05f));
        }

        // The user: 200 was overkill. Down (100), not dead at once (150), an arm or a leg too; the head kills.
        [Test]
        public void TheTankgewehrDownsAndDoesNotKillOutright()
        {
            var gun = WeaponProfiles.Get(WeaponId.TankGewehr);

            foreach (float metres in new[] { 5f, 100f, 200f, 400f })
            {
                Assert.That(WeaponProfiles.DamageAt(gun, metres), Is.InRange(100f, 149f), metres + " m");
            }

            Assert.That(WeaponProfiles.DamageAt(gun, 100f) * WeaponProfiles.LimbShare(WeaponId.TankGewehr), Is.GreaterThanOrEqualTo(100f));
            Assert.That(gun.damageClose * WeaponProfiles.HeadTimes(WeaponId.TankGewehr, 2f), Is.GreaterThanOrEqualTo(150f));
        }

        [Test]
        public void OnlyBoltActionsLoseMuchOnLimbsAndBuckshotNothing()
        {
            foreach (var id in new[] { WeaponId.Mp18, WeaponId.Lmg, WeaponId.Mondragon, WeaponId.C96 })
            {
                Assert.That(WeaponProfiles.LimbShare(id), Is.EqualTo(0.9f), id.ToString());
                Assert.That(WeaponProfiles.HeadTimes(id, 2f), Is.EqualTo(2f), id.ToString());
                Assert.That(WeaponProfiles.Get(id).hipInaccuracyPenalty, Is.EqualTo(0f), id.ToString());
            }

            foreach (var id in new[] { WeaponId.Shotgun, WeaponId.HuntingShotgun, WeaponId.SawnOff })
            {
                Assert.That(WeaponProfiles.LimbShare(id), Is.EqualTo(1f), id.ToString());
                Assert.That(WeaponProfiles.HeadTimes(id, 2f), Is.EqualTo(2.5f), id.ToString());
            }
        }

        [Test]
        public void AimingZoomsIn()
        {
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                Assert.That(p.aimFieldOfView, Is.LessThan(p.hipFieldOfView),
                    $"{id}: aiming widens the view instead of narrowing it");
            }
        }

        [Test]
        public void TheScopedRifleIsTheMostZoomed()
        {
            var scoped = WeaponProfiles.Get(WeaponId.ScopedBoltAction).aimFieldOfView;
            foreach (var id in AllWeapons)
            {
                // The Tank Hunter's and the scoped Gewehr have the same glass.
                if (id == WeaponId.ScopedBoltAction || id == WeaponId.ScopedGewehr || id == WeaponId.TankGewehr) continue;
                Assert.That(scoped, Is.LessThan(WeaponProfiles.Get(id).aimFieldOfView),
                    $"{id} zooms in further than the 6x scope");
            }
        }

        [Test]
        public void AimingReducesRecoil()
        {
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                Assert.That(p.aimRecoilMultiplier, Is.LessThanOrEqualTo(p.hipRecoilMultiplier),
                    $"{id}: aiming increases recoil");
            }
        }

        [Test]
        public void AimingSlowsMovement()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).aimMoveSpeedMultiplier,
                    Is.LessThan(1f).And.GreaterThan(0f),
                    $"{id}: aiming does not slow the player");
            }
        }

        [TestCase(WeaponId.Pistol, 2.5f)]
        [TestCase(WeaponId.Shotgun, 2.3f)]
        [TestCase(WeaponId.SawnOff, 2.3f)]
        [TestCase(WeaponId.Mp18, 2.3f)]
        [TestCase(WeaponId.BoltAction, 2f)]
        [TestCase(WeaponId.LeeEnfield, 2f)]
        [TestCase(WeaponId.Mondragon, 2f)]
        [TestCase(WeaponId.ScopedGewehr, 1.8f)]
        [TestCase(WeaponId.Lmg, 1.6f)]
        [TestCase(WeaponId.Mg08, 1.6f)]
        [TestCase(WeaponId.TankGewehr, 1.6f)]
        public void HeavierGunsAreWalkedWithMoreSlowlyWhileAiming(WeaponId id, float metresPerSecond)
        {
            Assert.That(WeaponProfiles.Get(id).aimMoveSpeedMultiplier * WeaponProfiles.Walk, Is.EqualTo(metresPerSecond).Within(0.01f));
        }

        [Test]
        public void TheShotgunReloadsShellByShell()
        {
            Assert.That(WeaponProfiles.Get(WeaponId.Shotgun).shellByShellReload, Is.True);
        }

        [Test]
        public void OnlyTheLmgsAreDeployed()
        {
            foreach (var id in AllWeapons)
            {
                var p = WeaponProfiles.Get(id);
                if (WeaponProfiles.IsLmg(id))
                {
                    Assert.That(p.requiresDeploySetup, Is.True);
                    Assert.That(p.deploySetupTime, Is.GreaterThan(0f),
                        "a deployed weapon with no setup time deploys instantly");
                }
                else
                {
                    Assert.That(p.requiresDeploySetup, Is.False, $"{id} should not deploy");
                }
            }
        }

        [Test]
        public void FireModesMatchTheWeapon()
        {
            Assert.Multiple(() =>
            {
                Assert.That(WeaponProfiles.Get(WeaponId.BoltAction).fireMode,
                    Is.EqualTo(WeaponFireMode.BoltAction));
                Assert.That(WeaponProfiles.Get(WeaponId.ScopedBoltAction).fireMode,
                    Is.EqualTo(WeaponFireMode.BoltAction));
                Assert.That(WeaponProfiles.Get(WeaponId.SemiAutoRifle).fireMode,
                    Is.EqualTo(WeaponFireMode.SemiAuto));
                Assert.That(WeaponProfiles.Get(WeaponId.Lmg).fireMode,
                    Is.EqualTo(WeaponFireMode.Automatic));
            });
        }

        [Test]
        public void GunsOfAKindShootAlikeUnderTheirOwnNames()
        {
            foreach (var id in AllWeapons)
            {
                var kind = WeaponProfiles.KindOf(id);
                Assert.That(WeaponProfiles.KindOf(kind), Is.EqualTo(kind), id.ToString());
                if (kind == id) continue;
                var gun = WeaponProfiles.Get(id);
                Assert.That(gun.displayName, Is.Not.EqualTo(WeaponProfiles.Get(kind).displayName));
                gun.displayName = WeaponProfiles.Get(kind).displayName;
                Assert.That(gun, Is.EqualTo(WeaponProfiles.Get(kind)), id.ToString());
            }

            Assert.That(AllWeapons.Select(id => WeaponProfiles.Get(id).displayName), Is.Unique);
        }

        [Test]
        public void BayonetsOnEverythingButPistolsAndTheSupportsGuns()
        {
            foreach (var id in PlayerClasses.Get(PlayerClass.Support).weaponOptions) Assert.That(WeaponProfiles.HasBayonet(id), Is.False, id.ToString());
            foreach (var id in PlayerClasses.Get(PlayerClass.Medic).weaponOptions) Assert.That(PlayerClasses.HasBayonet(PlayerClass.Medic, id), Is.False, id.ToString());
            foreach (var id in PlayerClasses.Get(PlayerClass.Assault).weaponOptions) Assert.That(PlayerClasses.HasBayonet(PlayerClass.Assault, id), Is.EqualTo(id != WeaponId.SawnOff), id.ToString());
            Assert.That(WeaponProfiles.HasBayonet(WeaponId.ScopedBoltAction), Is.True);
        }

        [Test]
        public void OnlySubmachineGunsFireFasterThanTheLmg()
        {
            var lmg = WeaponProfiles.Get(WeaponId.Lmg).fireInterval;
            foreach (var id in AllWeapons)
            {
                // The flamethrower fires no rounds: its interval is how often it burns.
                if (WeaponProfiles.IsLmg(id) || WeaponProfiles.IsSmg(id) || id == WeaponId.Flamethrower) continue;
                Assert.That(lmg, Is.LessThan(WeaponProfiles.Get(id).fireInterval),
                    $"{id} fires faster than the automatic weapon");
            }
        }

        [Test]
        public void AnAutomaticGunFiresAsFastOnEveryComputer()
        {
            foreach (var id in new[] { WeaponId.Mp18, WeaponId.Lmg })
            foreach (int frames in new[] { 25, 30, 60, 90, 144, 240 })
            {
                float interval = WeaponProfiles.Get(id).fireInterval, due = 0f, first = -1f, last = 0f, soonest = 1f;
                int shots = 0;

                for (int i = 0; i < frames * 30; i++)
                {
                    float now = 5f + i / (float)frames;
                    if (now < due) continue;
                    if (first < 0f) first = now; else soonest = Math.Min(soonest, now - last);
                    last = now;
                    shots++;
                    due = WeaponProfiles.NextShotAt(due, now, 1f / frames, interval);
                }

                Assert.That((last - first) / (shots - 1), Is.EqualTo(interval).Within(interval * 0.02f), id + " at " + frames);
                Assert.That(soonest, Is.GreaterThanOrEqualTo(interval * 0.5f), "never two at once, not after a hitch either");
            }
        }

        // How far a second of fire takes the muzzle up, aimed and from the hip.
        [Test]
        public void ASubmachineGunClimbsALittleLessThanAnLmgThatIsNotSetUp()
        {
            var smg = WeaponProfiles.Get(WeaponId.Mp18);
            var lmg = WeaponProfiles.Get(WeaponId.Lmg);
            Assert.That(smg.fireInterval, Is.LessThan(lmg.fireInterval));
            float aimed = smg.cameraPitchKick * smg.aimRecoilMultiplier / smg.fireInterval / (lmg.cameraPitchKick * lmg.aimRecoilMultiplier / lmg.fireInterval);
            float hip = smg.cameraPitchKick * smg.hipRecoilMultiplier / smg.fireInterval / (lmg.cameraPitchKick * lmg.hipRecoilMultiplier / lmg.fireInterval);
            Assert.That(aimed, Is.InRange(0.8f, 0.95f));
            Assert.That(hip, Is.InRange(0.8f, 0.95f));
        }

        // Seconds from the first hit to the one that downs him, close by.
        [Test]
        public void EveryGunHasItsOwnDistance()
        {
            float Down(WeaponId id) => ((float)Math.Ceiling(100f / WeaponProfiles.Get(id).damageClose) - 1f) * WeaponProfiles.Get(id).fireInterval;
            var rifle = WeaponProfiles.Get(WeaponId.SemiAutoRifle);
            Assert.That(Down(WeaponId.Mp18), Is.LessThan(Down(WeaponId.Lmg)), "in a trench the submachine gun is the quicker one");
            Assert.That(Down(WeaponId.Mp18), Is.LessThan(Down(WeaponId.SemiAutoRifle)));
            Assert.That(rifle.damageClose * 2f, Is.InRange(100f, 149f), "two hits down him, but do not kill him outright");
            Assert.That(rifle.damageMid * 2f, Is.GreaterThanOrEqualTo(100f));
        }

        [Test]
        public void GetIsDeterministic()
        {
            foreach (var id in AllWeapons)
            {
                Assert.That(WeaponProfiles.Get(id).damageClose,
                    Is.EqualTo(WeaponProfiles.Get(id).damageClose));
            }
        }
    }
}
