using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SoldierLookRulesTests
    {
        private static SoldierLooks[] Many(PlayerClass playerClass, bool packs = true)
        {
            return Enumerable.Range(1, 3000).Select(seed => SoldierLookRules.Get(playerClass, seed, packs)).ToArray();
        }

        [Test]
        public void TheSameManLooksTheSameToEveryone()
        {
            Assert.That(SoldierLookRules.Get(PlayerClass.Assault, 77, true), Is.EqualTo(SoldierLookRules.Get(PlayerClass.Assault, 77, true)));
        }

        [Test]
        public void OnlyOfficersWearTheCapAndTheyCarryNoPack()
        {
            Assert.That(Many(PlayerClass.Officer).All(man => man.Cap && !man.Pack));
            Assert.That(Many(PlayerClass.Assault).Any(man => man.Cap), Is.False);
            Assert.That(Many(PlayerClass.Scout).All(man => man.Net && !man.Cap), "the scout has a net over his own helmet");
            Assert.That(Many(PlayerClass.Assault).Any(man => man.Net), Is.False);
        }

        [Test]
        public void SomeCarryPacks()
        {
            SoldierLooks[] men = Many(PlayerClass.Assault);

            Assert.That(men.Count(man => man.Pack) / 3000.0, Is.EqualTo(1.0 / SoldierLookRules.PackOneIn).Within(0.05));
            Assert.That(Many(PlayerClass.Engineer).All(man => man.Pack));
            Assert.That(Many(PlayerClass.Medic).Any(man => man.Pack), Is.False);
            Assert.That(Many(PlayerClass.Support).Any(man => man.Pack), Is.False);
            Assert.That(Many(PlayerClass.Engineer, packs: false).Any(man => man.Pack), Is.False, "nobody packs up inside a bunker");
        }

        [Test]
        public void OddsAndEndsAreDrawnOneByOne()
        {
            SoldierLooks[] men = Many(PlayerClass.Engineer);
            Assert.That(men.All(man => SoldierLookRules.Carries(man.Roll, 4, 1)));
            Assert.That(men.Count(man => SoldierLookRules.Carries(man.Roll, 4, 3)) / 3000.0, Is.EqualTo(1 / 3.0).Within(0.05));

            // Having one thing says nothing about having the next.
            int both = men.Count(man => SoldierLookRules.Carries(man.Roll, 4, 3) && SoldierLookRules.Carries(man.Roll, 5, 3));
            Assert.That(both / 3000.0, Is.EqualTo(1 / 9.0).Within(0.04));
        }

        [Test]
        public void NobodyIsCleanShaven()
        {
            // Eight kinds of whiskers in four colours of hair, the first kind clean-shaven.
            int[] faces = Many(PlayerClass.Assault).Select(man => SoldierLookRules.FaceAt(man.Face, 32, 4)).ToArray();
            Assert.That(faces.Min(), Is.EqualTo(4));
            Assert.That(faces.Max(), Is.EqualTo(31));
            Assert.That(faces.Distinct().Count(), Is.EqualTo(28), "every other face is somebody's");
            Assert.That(SoldierLookRules.FaceAt(9, 4, 4), Is.EqualTo(1), "one kind only: that one");
            Assert.That(SoldierLookRules.FaceAt(9, 5, 0), Is.EqualTo(4), "no colours known: any of them");
        }

        [Test]
        public void MudRunsFromCleanToCaked()
        {
            SoldierLooks[] men = Many(PlayerClass.Scout);
            Assert.That(men.Min(man => man.Mud), Is.InRange(0f, 0.05f));
            Assert.That(men.Max(man => man.Mud), Is.InRange(0.95f, 1f));
            Assert.That(men.Average(man => man.Mud), Is.EqualTo(0.5).Within(0.05));
        }
    }
}
