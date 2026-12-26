using NUnit.Framework;

namespace WireAndRifles.Tests
{
    /// <summary>
    /// These enums are byte-backed on purpose: FishNet serialises them by
    /// their numeric value and sends them between client and server. The
    /// numbers are therefore part of the network protocol, not an
    /// implementation detail.
    ///
    /// Reordering a member or inserting one in the middle renumbers everything
    /// after it. Nothing fails to compile, and a client on the old build keeps
    /// connecting to a server on the new one — it just starts reading the
    /// wrong weapon, the wrong class, or the wrong team. These tests pin the
    /// values so that change is a failing build instead of a bug report.
    /// </summary>
    public class WireProtocolTests
    {
        [Test]
        public void PlayerClassValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)PlayerClass.Assault, Is.EqualTo(0));
                Assert.That((byte)PlayerClass.Medic, Is.EqualTo(1));
                Assert.That((byte)PlayerClass.Support, Is.EqualTo(2));
                Assert.That((byte)PlayerClass.Scout, Is.EqualTo(3));
                Assert.That((byte)PlayerClass.Engineer, Is.EqualTo(4));
                Assert.That((byte)PlayerClass.Officer, Is.EqualTo(5));
            });
        }

        [Test]
        public void WeaponIdValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)WeaponId.BoltAction, Is.EqualTo(0));
                Assert.That((byte)WeaponId.ScopedBoltAction, Is.EqualTo(1));
                Assert.That((byte)WeaponId.SemiAutoRifle, Is.EqualTo(2));
                Assert.That((byte)WeaponId.Shotgun, Is.EqualTo(3));
                Assert.That((byte)WeaponId.Lmg, Is.EqualTo(4));
                Assert.That((byte)WeaponId.Pistol, Is.EqualTo(5));
                Assert.That((byte)WeaponId.Mg08, Is.EqualTo(6));
                Assert.That((byte)WeaponId.Mg42, Is.EqualTo(7));
                Assert.That((byte)WeaponId.M1911, Is.EqualTo(8));
                Assert.That((byte)WeaponId.C96, Is.EqualTo(9));
                Assert.That((byte)WeaponId.K98k, Is.EqualTo(10));
                Assert.That((byte)WeaponId.HuntingShotgun, Is.EqualTo(17));
                Assert.That((byte)WeaponId.Howell, Is.EqualTo(21));
                Assert.That((byte)WeaponId.Sturmgewehr, Is.EqualTo(22));
                Assert.That((byte)WeaponId.SteyrAuto, Is.EqualTo(28));
                Assert.That((byte)WeaponId.LeeEnfield, Is.EqualTo(29));
                Assert.That((byte)WeaponId.ScopedGewehr, Is.EqualTo(30));
                Assert.That((byte)WeaponId.Mondragon, Is.EqualTo(31));
            });
        }

        [Test]
        public void DamageTypeValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)DamageType.Bullet, Is.EqualTo(0));
                Assert.That((byte)DamageType.Explosive, Is.EqualTo(1));
                Assert.That((byte)DamageType.Axe, Is.EqualTo(2));
                Assert.That((byte)DamageType.Shovel, Is.EqualTo(3));
                Assert.That((byte)DamageType.Fire, Is.EqualTo(4));
            });
        }

        [Test]
        public void DigToolValuesAreStable()
        {
            // Shovel must stay 0: it is what everyone has.
            Assert.That((byte)DigTool.Shovel, Is.EqualTo(0));
            Assert.That((byte)DigTool.Pickaxe, Is.EqualTo(1));
            Assert.That((byte)DigTool.Club, Is.EqualTo(2));
            Assert.That((byte)DigTool.Sword, Is.EqualTo(3));
        }

        [Test]
        public void EquipmentTypeValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)EquipmentType.AmmoPouch, Is.EqualTo(0));
                Assert.That((byte)EquipmentType.Bandages, Is.EqualTo(1));
                Assert.That((byte)EquipmentType.MedicalKit, Is.EqualTo(2));
                Assert.That((byte)EquipmentType.AmmoCrate, Is.EqualTo(3));
                Assert.That((byte)EquipmentType.FlareGun, Is.EqualTo(5));
                Assert.That((byte)EquipmentType.Binoculars, Is.EqualTo(6));
                Assert.That((byte)EquipmentType.Wirecutters, Is.EqualTo(7));
                Assert.That((byte)EquipmentType.CommandWhistle, Is.EqualTo(9));
                Assert.That((byte)EquipmentType.Axe, Is.EqualTo(11));
                Assert.That((byte)EquipmentType.FragGrenade, Is.EqualTo(13));
                Assert.That((byte)EquipmentType.SmokeGrenade, Is.EqualTo(14));
                Assert.That((byte)EquipmentType.StickGrenade, Is.EqualTo(15));
                Assert.That((byte)EquipmentType.IncendiaryGrenade, Is.EqualTo(16));
                Assert.That((byte)EquipmentType.Toolbox, Is.EqualTo(12));
                Assert.That((byte)EquipmentType.Mortar, Is.EqualTo(20));
            });
        }

        [Test]
        public void WeaponFireModeValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)WeaponFireMode.BoltAction, Is.EqualTo(0));
                Assert.That((byte)WeaponFireMode.SemiAuto, Is.EqualTo(1));
                Assert.That((byte)WeaponFireMode.Automatic, Is.EqualTo(2));
            });
        }

        [Test]
        public void TeamValuesAreStable()
        {
            // Neutral must stay 0: it is the value an uninitialised Team
            // field holds, and an unassigned player has to read as Neutral
            // rather than as a live combatant.
            Assert.Multiple(() =>
            {
                Assert.That((int)Team.Neutral, Is.EqualTo(0));
                Assert.That((int)Team.AlliedPowers, Is.EqualTo(1));
                Assert.That((int)Team.CentralPowers, Is.EqualTo(2));
            });
        }

        [Test]
        public void MatchStateValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)MatchState.InProgress, Is.EqualTo(0));
                Assert.That((byte)MatchState.AlliedWin, Is.EqualTo(1));
                Assert.That((byte)MatchState.CentralWin, Is.EqualTo(2));
                Assert.That((byte)MatchState.Draw, Is.EqualTo(3));
            });
        }

        [Test]
        public void RoundPhaseValuesAreStable()
        {
            // Live must stay 0: a client that has not received the first
            // sync, and an offline game, both read the default value and
            // must behave like a normal live round.
            Assert.Multiple(() =>
            {
                Assert.That((byte)RoundPhase.Live, Is.EqualTo(0));
                Assert.That((byte)RoundPhase.Warmup, Is.EqualTo(1));
                Assert.That((byte)RoundPhase.PreRound, Is.EqualTo(2));
                Assert.That((byte)RoundPhase.RoundOver, Is.EqualTo(3));
                Assert.That((byte)RoundPhase.MatchOver, Is.EqualTo(4));
            });
        }

        [Test]
        public void RoundEndReasonValuesAreStable()
        {
            Assert.Multiple(() =>
            {
                Assert.That((byte)RoundEndReason.None, Is.EqualTo(0));
                Assert.That((byte)RoundEndReason.Tickets, Is.EqualTo(1));
                Assert.That((byte)RoundEndReason.TimeLimit, Is.EqualTo(2));
                Assert.That((byte)RoundEndReason.SectorsTaken, Is.EqualTo(3));
                Assert.That((byte)RoundEndReason.AttackHeld, Is.EqualTo(4));
                Assert.That((byte)RoundEndReason.TrenchTaken, Is.EqualTo(5));
            });
        }

        [Test]
        public void GameModeValuesAreStable()
        {
            // Conquest must stay 0 so an unsynced client plays the old mode.
            Assert.Multiple(() =>
            {
                Assert.That((byte)GameMode.Conquest, Is.EqualTo(0));
                Assert.That((byte)GameMode.AttackAndSecure, Is.EqualTo(1));
                Assert.That((byte)GameMode.FrontLine, Is.EqualTo(2));
            });
        }

        [Test]
        public void FrontStageValuesAreStable()
        {
            // None must stay 0: an unsynced client is in no Front Line round.
            Assert.Multiple(() =>
            {
                Assert.That((byte)FrontStage.None, Is.EqualTo(0));
                Assert.That((byte)FrontStage.Prepare, Is.EqualTo(1));
                Assert.That((byte)FrontStage.Middle, Is.EqualTo(2));
                Assert.That((byte)FrontStage.Hold, Is.EqualTo(3));
                Assert.That((byte)FrontStage.Assault, Is.EqualTo(4));
            });
        }
    }
}
