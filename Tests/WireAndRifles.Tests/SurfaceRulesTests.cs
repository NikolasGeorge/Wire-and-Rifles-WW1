using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SurfaceRulesTests
    {
        [TestCase("Prop_Fence_01_02", ImpactSurface.Wood)]
        [TestCase("Env_Tree_Dead_03", ImpactSurface.Wood)]
        [TestCase("Prop_Crate_01(Clone)", ImpactSurface.Wood)]
        [TestCase("Bld_Destroyed_House_Wood_01", ImpactSurface.Wood)]
        [TestCase("Prop_Trench_Bridge_01", ImpactSurface.Wood)]
        [TestCase("Prop_Sandbag_Wall_04(Clone)", ImpactSurface.Sandbag)]
        [TestCase("Fortification_TrenchWall_12", ImpactSurface.Wood)]
        [TestCase("Trench_Timber_01_LOD0", ImpactSurface.Wood)]
        [TestCase("Trench_Timber_Old_02_LOD0", ImpactSurface.Wood)]
        [TestCase("Fortification_OldTrenchWall_7", ImpactSurface.Wood)]
        [TestCase("Fortification_FireStep_3", ImpactSurface.Wood)]
        [TestCase("Fortification_Sandbags_3", ImpactSurface.Sandbag)]
        [TestCase("Fortification_HighWire_330", ImpactSurface.Metal)]
        [TestCase("Fortification_AmmoCrate_4", ImpactSurface.Metal)]
        [TestCase("Fortification_DuckBoards_2", ImpactSurface.Wood)]
        [TestCase("Bld_Bunker_01", ImpactSurface.Stone)]
        [TestCase("Bld_Bridge_02_LOD0", ImpactSurface.Stone)]
        [TestCase("Bld_House_Destroyed_Preset_03", ImpactSurface.Stone)]
        [TestCase("Env_Rock_02", ImpactSurface.Stone)]
        [TestCase("Veh_RollsRoyce-ArmoredCar_01", ImpactSurface.Metal)]
        [TestCase("Prop_Wire_01_01(Clone)", ImpactSurface.Metal)]
        [TestCase("Prop_Iron_Sheet_01", ImpactSurface.Metal)]
        [TestCase("Rail_Wagon_01", ImpactSurface.Metal)]
        [TestCase("AmmoBox", ImpactSurface.Metal)]
        [TestCase("Env_Mound_Dirt_01", ImpactSurface.Dirt)]
        public void PiecesAreWhatTheirNamesSay(string name, ImpactSurface expected)
        {
            Assert.That(SurfaceRules.TryFromName(name, out ImpactSurface surface), Is.True);
            Assert.That(surface, Is.EqualTo(expected));
        }

        [Test]
        public void AnUnknownNameLeavesItToTheParent()
        {
            Assert.That(SurfaceRules.TryFromName("LOD0", out _), Is.False);
            Assert.That(SurfaceRules.TryFromName("", out _), Is.False);
            Assert.That(SurfaceRules.TryFromName(null, out _), Is.False);
        }
    }

    public class FallRulesTests
    {
        // Clearances: ahead, behind, right, left of the way he faces.
        private static readonly float[] Open = { 5f, 5f, 5f, 5f };

        [Test]
        public void InTheOpenEverySeedFallsItsOwnWay()
        {
            for (int seed = 0; seed < 6; seed++)
            {
                Assert.That(DownedPoseRules.PickFall(seed, Open), Is.EqualTo(seed % 3));
                Assert.That(DownedPoseRules.FallYaw(seed % 3, Open), Is.EqualTo(0f));
            }

            Assert.That(DownedPoseRules.PickFall(-1, Open), Is.EqualTo(2), "a negative seed still counts round");
        }

        [Test]
        public void AWallAheadPutsHimOnHisBackAndOneBehindOnHisFace()
        {
            for (int seed = 0; seed < 3; seed++)
            {
                Assert.That(DownedPoseRules.PickFall(seed, new[] { 0.5f, 5f, 5f, 5f }), Is.EqualTo(1));
                Assert.That(DownedPoseRules.PickFall(seed, new[] { 5f, 0.5f, 5f, 5f }), Is.Not.EqualTo(1));
            }
        }

        [Test]
        public void HemmedInFrontAndBackHeTurnsToTheOpenSide()
        {
            float[] trench = { 0.8f, 0.8f, 5f, 5f };
            int fall = DownedPoseRules.PickFall(2, trench);
            Assert.That(fall, Is.EqualTo(0), "the one that needs least room");
            Assert.That(DownedPoseRules.FallYaw(fall, trench), Is.EqualTo(90f));

            // The backward fall is turned from its own heading.
            Assert.That(DownedPoseRules.FallYaw(1, new[] { 0.8f, 0.8f, 0.5f, 5f }), Is.EqualTo(90f));
        }
    }
}
