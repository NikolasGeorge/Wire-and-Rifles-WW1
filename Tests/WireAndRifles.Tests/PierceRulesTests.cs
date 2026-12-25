using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class PierceRulesTests
    {
        [Test]
        public void OnlyTheAntiTankRifleGoesThroughCover()
        {
            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
            {
                Assert.That(PierceRules.DepthOf(id) > 0f, Is.EqualTo(id == WeaponId.TankGewehr), id.ToString());
            }

            // A trench wall (0.74 m), not two of them.
            Assert.That(PierceRules.TankGewehr, Is.InRange(0.75f, 1.48f));
        }

        [TestCase("Bld_Bunker_01_LOD0", true)]
        [TestCase("Env_Rock_03", true)]
        [TestCase("Bld_Bridge_02", true)]
        [TestCase("Trench_Wall_01", false)]
        [TestCase("Prop_Sandbag_Wall_04", false)]
        [TestCase("Bld_House_02", false)]
        [TestCase(null, false)]
        public void NothingGoesThroughConcreteOrRock(string name, bool stops)
        {
            Assert.That(PierceRules.Stops(name), Is.EqualTo(stops));
        }

        [Test]
        public void OnlyTheEliteOfficersPistolsAreSilenced()
        {
            foreach (WeaponId id in Enum.GetValues(typeof(WeaponId)))
            {
                Assert.That(WeaponProfiles.IsSilenced(id), Is.EqualTo(id == WeaponId.Mars || id == WeaponId.SteyrAuto), id.ToString());
            }
        }
    }
}
