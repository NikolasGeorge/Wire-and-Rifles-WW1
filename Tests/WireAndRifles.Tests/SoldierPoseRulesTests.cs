using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class SoldierPoseRulesTests
    {
        [Test]
        public void TheGasMaskRidesAlong()
        {
            ushort pose = SoldierPoseRules.Pack(true, false, false, -84f, 5, true, true);
            Assert.That(SoldierPoseRules.IsMasked(SoldierPoseRules.Sanitize(pose)), Is.True);
            Assert.That(SoldierPoseRules.Pitch(pose), Is.EqualTo(-84f));
            Assert.That(SoldierPoseRules.HeldSlot(pose), Is.EqualTo(5));
            Assert.That(SoldierPoseRules.IsMasked(SoldierPoseRules.Pack(true, true, true, 84f, 5, true)), Is.False);
        }

        [Test]
        public void PackRoundTripsFlagsAndPitch()
        {
            ushort pose = SoldierPoseRules.Pack(true, false, true, -31f);

            Assert.That(SoldierPoseRules.IsCrouching(pose), Is.True);
            Assert.That(SoldierPoseRules.IsAiming(pose), Is.False);
            Assert.That(SoldierPoseRules.IsSprinting(pose), Is.True);
            Assert.That(SoldierPoseRules.Pitch(pose), Is.EqualTo(-30f));
        }

        [Test]
        public void HeldSlotRoundTripsAndIsClamped()
        {
            for (int slot = 1; slot <= SoldierPoseRules.MaxSlot; slot++)
            {
                ushort pose = SoldierPoseRules.Pack(true, true, false, 45f, slot);
                Assert.That(SoldierPoseRules.HeldSlot(pose), Is.EqualTo(slot));
                Assert.That(SoldierPoseRules.IsCrouching(pose), Is.True);
                Assert.That(SoldierPoseRules.Pitch(pose), Is.EqualTo(45f));
            }

            Assert.That(SoldierPoseRules.HeldSlot(SoldierPoseRules.Pack(false, false, false, 0f, 9)), Is.EqualTo(SoldierPoseRules.MaxSlot));
            Assert.That(SoldierPoseRules.HeldSlot(SoldierPoseRules.Pack(false, false, false, 0f, 0)), Is.EqualTo(1));
        }

        [Test]
        public void SlotChangeSendsLikeAFlag()
        {
            ushort rifle = SoldierPoseRules.Pack(false, false, false, 0f, 1);
            ushort shovel = SoldierPoseRules.Pack(false, false, false, 0f, 3);

            Assert.That(SoldierPoseRules.ShouldSend(rifle, shovel, 0.06f, 0.05f, 0.2f), Is.True);
        }

        [Test]
        public void StandingLevelIsZero()
        {
            Assert.That(SoldierPoseRules.Pack(false, false, false, 1f), Is.EqualTo((ushort)0));
        }

        [Test]
        public void PitchIsClampedAndNaNIsLevel()
        {
            Assert.That(SoldierPoseRules.Pitch(SoldierPoseRules.Pack(false, false, false, 400f)), Is.EqualTo(84f));
            Assert.That(SoldierPoseRules.Pitch(SoldierPoseRules.Pack(false, false, false, -400f)), Is.EqualTo(-84f));
            Assert.That(SoldierPoseRules.Pitch(SoldierPoseRules.Pack(false, false, false, float.NaN)), Is.EqualTo(0f));
        }

        [Test]
        public void SanitizeKeepsTheFlagsAndClampsPitch()
        {
            ushort forged = (ushort)(SoldierPoseRules.CookBit | (2 << SoldierPoseRules.SlotShift) | (100 << 8) | SoldierPoseRules.AimBit);
            ushort clean = SoldierPoseRules.Sanitize(forged);

            Assert.That(clean & 0xFF, Is.EqualTo(SoldierPoseRules.AimBit | SoldierPoseRules.CookBit | (2 << SoldierPoseRules.SlotShift)));
            Assert.That(SoldierPoseRules.HeldSlot(clean), Is.EqualTo(3));
            Assert.That(SoldierPoseRules.Pitch(clean), Is.EqualTo(84f));
        }

        [Test]
        public void ForgedSlotBitsPastTheLastSlotReadAsTheLastSlot()
        {
            ushort forged = SoldierPoseRules.Sanitize((ushort)SoldierPoseRules.SlotMask);

            Assert.That(SoldierPoseRules.HeldSlot(forged), Is.EqualTo(SoldierPoseRules.MaxSlot));
            Assert.That(SoldierPoseRules.IsCooking(forged), Is.False);
        }

        [Test]
        public void CookingRoundTripsAndSendsLikeAFlag()
        {
            ushort holding = SoldierPoseRules.Pack(false, false, false, 10f, 2);
            ushort cooking = SoldierPoseRules.Pack(false, false, false, 10f, 2, true);

            Assert.That(SoldierPoseRules.IsCooking(holding), Is.False);
            Assert.That(SoldierPoseRules.IsCooking(cooking), Is.True);
            Assert.That(SoldierPoseRules.HeldSlot(cooking), Is.EqualTo(2));
            Assert.That(SoldierPoseRules.Pitch(cooking), Is.EqualTo(9f));
            Assert.That(SoldierPoseRules.ShouldSend(holding, cooking, 0.06f, 0.05f, 0.2f), Is.True);
        }

        [Test]
        public void FlagChangesSendSoonerThanPitchChanges()
        {
            ushort standing = SoldierPoseRules.Pack(false, false, false, 0f);
            ushort crouched = SoldierPoseRules.Pack(true, false, false, 0f);
            ushort lookingDown = SoldierPoseRules.Pack(false, false, false, 30f);

            Assert.That(SoldierPoseRules.ShouldSend(standing, standing, 10f, 0.05f, 0.2f), Is.False);
            Assert.That(SoldierPoseRules.ShouldSend(standing, crouched, 0.06f, 0.05f, 0.2f), Is.True);
            Assert.That(SoldierPoseRules.ShouldSend(standing, lookingDown, 0.06f, 0.05f, 0.2f), Is.False);
            Assert.That(SoldierPoseRules.ShouldSend(standing, lookingDown, 0.25f, 0.05f, 0.2f), Is.True);
        }
    }
}
