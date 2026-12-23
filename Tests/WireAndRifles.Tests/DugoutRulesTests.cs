using NUnit.Framework;

public class DugoutRulesTests
{
    [Test]
    public void OpenOnlyWhenNothingSpeaksAgainstIt()
    {
        Assert.That(DugoutRules.StateOf(true, false, true, false, false, 0), Is.EqualTo(DugoutState.Open));
        Assert.That(DugoutRules.StateOf(true, false, true, false, false, DugoutRules.MostInside - 1), Is.EqualTo(DugoutState.Open));
        Assert.That(DugoutRules.StateOf(true, false, true, false, false, DugoutRules.MostInside), Is.EqualTo(DugoutState.Full));
        Assert.That(DugoutRules.StateOf(false, false, true, false, false, 0), Is.EqualTo(DugoutState.BeingBuilt));
        Assert.That(DugoutRules.StateOf(true, false, false, true, true, 9), Is.EqualTo(DugoutState.PointLost));
        Assert.That(DugoutRules.StateOf(true, false, true, true, true, 9), Is.EqualTo(DugoutState.EnemyClose));
        Assert.That(DugoutRules.StateOf(true, false, true, false, true, 9), Is.EqualTo(DugoutState.GasOrFire));
    }

    [Test]
    public void AnEnemyBesideItClosesItButNotOneOnTheBridgeOverIt()
    {
        Assert.That(DugoutRules.IsClose(5f, 1f, 5f), Is.True);
        Assert.That(DugoutRules.IsClose(8f, 0f, 8f), Is.False);
        Assert.That(DugoutRules.IsClose(1f, 5f, 1f), Is.False);
    }

    [Test]
    public void EveryManHasASpotOfHisOwnInside()
    {
        for (int i = 0; i < DugoutRules.MostInside; i++)
        {
            DugoutRules.Spot(i, out float x, out float z);
            Assert.That(DugoutRules.IsInside(x, DugoutRules.Floor(z) + 0.1f, z), Is.True);
            Assert.That(System.Math.Abs(x) + 0.4f, Is.LessThan(DugoutRules.RoomHalf));
            Assert.That(z - 0.4f, Is.GreaterThan(DugoutRules.RoomFrom));
            Assert.That(z + 0.4f, Is.LessThan(DugoutRules.RoomTo));

            for (int k = 0; k < i; k++)
            {
                DugoutRules.Spot(k, out float ox, out float oz);
                Assert.That(System.Math.Sqrt((x - ox) * (x - ox) + (z - oz) * (z - oz)), Is.GreaterThan(1.2));
            }
        }
    }

    [Test]
    public void IntoTheSideOfATrenchItsFloorIsTheTrenchs()
    {
        Assert.That(DugoutRules.TryFloor(10f, 8f, 1.4f, out float floor, out bool ramp), Is.True);
        Assert.That(floor, Is.EqualTo(8f).Within(0.001f));
        Assert.That(ramp, Is.False);
    }

    [Test]
    public void OnOpenGroundItGetsAWayDownNoSteeperThanAManWalks()
    {
        Assert.That(DugoutRules.TryFloor(10f, 10f, 1.4f, out float floor, out bool ramp), Is.True);
        Assert.That(floor, Is.EqualTo(8.6f).Within(0.001f));
        Assert.That(ramp, Is.True);
        float last = floor;

        for (float z = 0f; z > -8f; z -= 0.1f)
        {
            float height = DugoutRules.Dug(0f, z, floor, true, 10f);
            Assert.That(height - last, Is.LessThanOrEqualTo(0.1f * DigRules.WalkSlope + 0.001f));
            last = height;
        }

        Assert.That(last, Is.EqualTo(10f).Within(0.001f));
        Assert.That(DugoutRules.RampLong(10f, floor), Is.LessThan(4f));
    }

    [Test]
    public void ShallowTrenchesGetARampAndRockyGroundNone()
    {
        Assert.That(DugoutRules.TryFloor(10f, 9.2f, 1.4f, out float floor, out bool ramp), Is.True);
        Assert.That(floor, Is.EqualTo(8.6f).Within(0.001f));
        Assert.That(ramp, Is.True);
        Assert.That(DugoutRules.TryFloor(10f, 10f, 0.5f, out _, out _), Is.False);
        Assert.That(DugoutRules.TryFloor(10f, 6f, 1.4f, out _, out _), Is.False);      // over a drop
    }

    [Test]
    public void OnlyItsFrontIsCutIntoTheGroundAndTheRoomIsCovered()
    {
        Assert.That(DugoutRules.Dug(0f, 0.5f, 8f, false, 10f), Is.EqualTo(8f).Within(0.001f));
        Assert.That(DugoutRules.Dug(0f, 0.5f, 8f, false, 7f), Is.EqualTo(7f).Within(0.001f));
        Assert.That(DugoutRules.Dug(0f, 4f, 8f, false, 10f), Is.EqualTo(10f).Within(0.001f));
        Assert.That(DugoutRules.Dug(0f, 4f, 8f, false, 8.2f), Is.EqualTo(8f + DugoutRules.EarthOver).Within(0.001f));
        Assert.That(DugoutRules.Dug(4f, 1f, 8f, true, 10f), Is.EqualTo(10f).Within(0.001f));
        Assert.That(DugoutRules.Dug(0f, -3f, 8f, false, 10f), Is.EqualTo(10f).Within(0.001f));      // the far side of a trench stays
        Assert.That(DugoutRules.EarthOver, Is.GreaterThan(DugoutRules.Ceiling(4f) + 0.3f));
    }

    [Test]
    public void AManHasRoomAllTheWayDownAndTheStairsAreNotTooSteep()
    {
        Assert.That(System.Math.Atan(DugoutRules.StairSlope) * 180.0 / System.Math.PI, Is.LessThan(40.0));
        Assert.That(DugoutRules.Down / DugoutRules.Steps, Is.LessThan(0.21f));

        for (float z = 0f; z < DugoutRules.RoomTo; z += 0.05f)
        {
            Assert.That(DugoutRules.Ceiling(z) - DugoutRules.Floor(z), Is.GreaterThan(1.99f), z.ToString());
            Assert.That(DugoutRules.IsInside(0f, DugoutRules.Floor(z) + 0.1f, z + 0.01f), Is.True, z.ToString());
        }

        Assert.That(DugoutRules.Floor(5f), Is.EqualTo(-DugoutRules.Down).Within(0.001f));
        Assert.That(DugoutRules.IsInside(0f, 1.5f, 4f), Is.False);     // on the ground over it
        Assert.That(DugoutRules.IsInside(1.2f, 0f, 1f), Is.False);     // beside the stairs
    }

    // Eyes at 1.6 m in the room, the cloth ends at 0.5 m: a man right outside the door is
    // seen up to the knee, not his face, and he sees nothing of the one below.
    [Test]
    public void FromTheRoomOneSeesTheLegsOfWhoeverWaitsOutside()
    {
        for (int i = 0; i < DugoutRules.MostInside; i++)
        {
            DugoutRules.Spot(i, out _, out float z);
            float eye = DugoutRules.Floor(z) + 1.6f, up = (DugoutRules.ClothFrom - eye) / z, along = (0.05f - eye) / (z - DugoutRules.StairFrom);
            float most = eye + up * (z + 1f), least = eye + along * (z + 1f);
            Assert.That(most, Is.InRange(0.5f, 0.9f));
            Assert.That(least, Is.LessThan(0.3f));

            // The roof of the room does not hide the gap.
            float atRoom = eye + up * (z - DugoutRules.RoomFrom);
            Assert.That(atRoom, Is.LessThan(DugoutRules.Ceiling(DugoutRules.RoomFrom)));
        }
    }

    [Test]
    public void TheHeapCoversEveryHoleInTheGround()
    {
        for (float over = DugoutRules.Shallowest; over <= DugoutRules.BankMost; over += 0.1f)
        {
            Assert.That(DugoutRules.IsHole(0f, 1f, 0f), Is.True);
            Assert.That(DugoutRules.IsHole(0f, 4f, over), Is.False);

            for (float z = 0.4f; z < 4f; z += 0.05f)
            {
                if (!DugoutRules.IsHole(0f, z, over)) continue;

                // The ground is only open or shut for 0.62 m at a time.
                for (float on = 0f; on < 0.88f; on += 0.1f) Assert.That(DugoutRules.HeapTop(z + on), Is.GreaterThan(over - 0.001f), over + " at " + (z + on));
            }
        }
    }

    [Test]
    public void WhatIsLeftCanBeWalkedOutOf()
    {
        for (float x = -6f; x <= 6f; x += 0.3f)
        {
            for (float z = 0f; z <= 7f; z += 0.3f)
            {
                float here = DugoutRules.Ruin(x, z, 8f, 10f), on = DugoutRules.Ruin(x + 0.3f, z, 8f, 10f), back = DugoutRules.Ruin(x, z + 0.3f, 8f, 10f);
                Assert.That(System.Math.Abs(here - on), Is.LessThanOrEqualTo(0.3f * DigRules.WalkSlope));
                Assert.That(System.Math.Abs(here - back), Is.LessThanOrEqualTo(0.3f * DigRules.WalkSlope));
                Assert.That(here, Is.LessThanOrEqualTo(10f));
            }
        }

        // The trench before it and one beside it stay as they are.
        Assert.That(DugoutRules.Ruin(0f, -1f, 8f, 9f), Is.EqualTo(9f).Within(0.001f));
        Assert.That(DugoutRules.Ruin(4f, 1.4f, 8f, 8.6f), Is.EqualTo(8.6f).Within(0.001f));
        Assert.That(DugoutRules.Ruin(DugoutRules.RuinReach, 1.4f, 8f, 10f), Is.EqualTo(10f).Within(0.001f));
    }

    [Test]
    public void ItsDoorLooksToTheEnemy()
    {
        // The enemy is to the south (180): the room goes in to the north.
        Assert.That(DugoutRules.FacesEnemy(0f, 180f), Is.True);
        Assert.That(DugoutRules.FacesEnemy(360f, 180f), Is.True);
        Assert.That(DugoutRules.FacesEnemy(-1f, 180f), Is.True);
        Assert.That(DugoutRules.FacesEnemy(359f, 180f), Is.True);
        Assert.That(DugoutRules.FacesEnemy(180f, 180f), Is.False);
        Assert.That(DugoutRules.FacesEnemy(90f, 180f), Is.False);
        Assert.That(DugoutRules.FacesEnemy(20f, 180f), Is.False);
        Assert.That(DugoutRules.FacesEnemy(180f, 0f), Is.True);         // and for the other side
        Assert.That(DugoutRules.FacesEnemy(175f, -5f), Is.True);
        Assert.That(DugoutRules.FacesEnemy(0f, 0f), Is.False);
    }

    [Test]
    public void TheGroundBeforeItsDoorIsMadeEven()
    {
        Assert.That(DugoutRules.Dug(0f, -0.5f, 8f, false, 8.3f), Is.EqualTo(8f).Within(0.001f));        // a hump
        Assert.That(DugoutRules.Dug(0f, -0.5f, 8f, false, 7.5f), Is.EqualTo(7.9f).Within(0.001f));      // a hollow
        Assert.That(DugoutRules.Dug(0f, -1.5f, 8f, true, 8.05f), Is.EqualTo(8.05f).Within(0.001f));     // as good as level
        float last = DugoutRules.Dug(0f, -0.4f, 8f, false, 7.5f);

        for (float z = -0.5f; z > -4f; z -= 0.1f)
        {
            float height = DugoutRules.Dug(0f, z, 8f, false, 7.5f);
            Assert.That(last - height, Is.LessThanOrEqualTo(0.1f * DigRules.WalkSlope + 0.001f));
            last = height;
        }

        Assert.That(last, Is.EqualTo(7.5f).Within(0.001f));
    }

    [Test]
    public void TheEarthCoversTheStairsAndRunsOutIntoTheGround()
    {
        for (float x = -0.85f; x <= 0.85f; x += 0.1f)
        {
            for (float z = 0.3f; z <= 3.3f; z += 0.1f)
            {
                Assert.That(DugoutRules.HeapAt(x, z), Is.GreaterThan(DugoutRules.Ceiling(z) + 0.2f), x + ", " + z);
            }
        }

        foreach (float z in new[] { 1.2f, 2f, 3.5f })
        {
            Assert.That(DugoutRules.HeapAt(DugoutRules.HeapHalf, z), Is.LessThan(0f));
            Assert.That(DugoutRules.HeapAt(-DugoutRules.HeapHalf, z), Is.LessThan(0f));

            // Nowhere a step in it.
            for (float x = -6.4f; x < 6.4f; x += 0.02f)
            {
                Assert.That(System.Math.Abs(DugoutRules.HeapAt(x + 0.02f, z) - DugoutRules.HeapAt(x, z)), Is.LessThan(0.03f), x + ", " + z);
            }
        }
    }

    [Test]
    public void TheHeapHasNoEdges()
    {
        // From one half metre to the next it never bends much, but in front beside the bags.
        for (float z = 1.4f; z < 3.4f; z += 0.2f)
        {
            for (float x = 1.6f; x < 5.8f; x += 0.1f)      // further out it is under any ground
            {
                float slope = (DugoutRules.HeapAt(x + 0.1f, z) - DugoutRules.HeapAt(x - 0.1f, z)) / 0.2f;
                float next = (DugoutRules.HeapAt(x + 0.6f, z) - DugoutRules.HeapAt(x + 0.4f, z)) / 0.2f;
                Assert.That(System.Math.Abs(slope), Is.LessThan(1f), x + ", " + z);
                Assert.That(System.Math.Abs(next - slope), Is.LessThan(0.42f), x + ", " + z);
            }
        }
    }

    [Test]
    public void TheHeapSwellsOutOfTheGround()
    {
        Assert.That(DugoutRules.Swelling(2f, 0f, 0.8f), Is.EqualTo(2f).Within(0.001f));
        Assert.That(DugoutRules.Swelling(0f, 2f, 0.8f), Is.EqualTo(2f).Within(0.001f));
        Assert.That(DugoutRules.Swelling(1f, 1f, 0.8f), Is.EqualTo(1.2f).Within(0.001f));
    }

    [Test]
    public void ARoofOverTheDoorLeavesRoomForAMan()
    {
        Assert.That(DugoutRules.RoofClears(2.4f, 0f), Is.True);
        Assert.That(DugoutRules.RoofClears(2f, -0.8f), Is.True);
        Assert.That(DugoutRules.RoofClears(1.7f, -0.5f), Is.False);
        Assert.That(DugoutRules.RoofClears(1.2f, -3f), Is.True);        // over there it is the trench's business
        Assert.That(DugoutRules.RoofClears(2f, 1.5f), Is.False);        // through the earth
    }

    [Test]
    public void ItHasANameOverTheDoor()
    {
        Assert.That(DugoutRules.Name("B", false), Is.EqualTo("B COY. H.Q."));
        Assert.That(DugoutRules.Name("B", true), Is.EqualTo("B-KOMPANIE"));
        Assert.That(DugoutRules.Name(null, true), Is.EqualTo("UNTERSTAND"));
    }

    [Test]
    public void BlownUpItIsShutUntilItIsRepaired()
    {
        Assert.That(DugoutRules.StateOf(true, true, true, false, false, 0), Is.EqualTo(DugoutState.BlownUp));
        Assert.That(DugoutRules.StateOf(true, true, false, true, true, 9), Is.EqualTo(DugoutState.BlownUp));
        Assert.That(DugoutRules.StateOf(false, true, true, false, false, 0), Is.EqualTo(DugoutState.BeingBuilt));
        Assert.That(DugoutRules.Words(DugoutState.BlownUp), Is.EqualTo("BLOWN UP"));

        // Everybody in it, the ones in the doorway too; not who stands before it or on top.
        for (int i = 0; i < DugoutRules.MostInside; i++)
        {
            DugoutRules.Spot(i, out float x, out float z);
            Assert.That(DugoutRules.IsBuried(x, 0.1f - DugoutRules.Down, z), Is.True);
        }

        Assert.That(DugoutRules.IsBuried(0f, 0.05f, 0.2f), Is.True);
        Assert.That(DugoutRules.IsBuried(0f, DugoutRules.Floor(1.2f), 1.2f), Is.True);
        Assert.That(DugoutRules.IsBuried(0f, 0.05f, -0.4f), Is.False);
        Assert.That(DugoutRules.IsBuried(0f, 1.3f, 4.5f), Is.False);
    }

    [Test]
    public void OnlyAGrenadeInsideBlowsItUp()
    {
        foreach (GrenadeType grenade in new[] { GrenadeType.Frag, GrenadeType.Stick, GrenadeType.Incendiary })
        {
            Assert.That(DugoutRules.IsBlownUpBy(grenade, 0.5f, -DugoutRules.Down + 0.05f, 4.5f), Is.True);      // in the room
            // On the stairs: the lower half counts, step by step, and the upper one does not.
            for (int step = 0; step < DugoutRules.Steps; step++)
            {
                float z = DugoutRules.StairFrom + (step + 0.5f) * (DugoutRules.StairTo - DugoutRules.StairFrom) / DugoutRules.Steps;

                foreach (float x in new[] { -0.6f, 0f, 0.6f })
                {
                    Assert.That(DugoutRules.IsBlownUpBy(grenade, x, DugoutRules.Floor(z) + 0.08f, z), Is.EqualTo(step >= 4), "step " + step);
                }
            }

            Assert.That(DugoutRules.IsBlownUpBy(grenade, 0f, 0.05f, -0.5f), Is.False);                           // before the door
            Assert.That(DugoutRules.IsBlownUpBy(grenade, 0f, 0.05f, 0.1f), Is.False);                            // on its sill
            Assert.That(DugoutRules.IsBlownUpBy(grenade, 0f, 1.6f, 4.5f), Is.False);                             // on the ground over it
            Assert.That(DugoutRules.IsBlownUpBy(grenade, 2.5f, -1f, 4.5f), Is.False);                            // beside it
        }

        Assert.That(DugoutRules.IsBlownUpBy(GrenadeType.Smoke, 0f, -DugoutRules.Down, 4.5f), Is.False);
        Assert.That(DugoutRules.IsBlownUpBy(GrenadeType.Flare, 0f, -DugoutRules.Down, 4.5f), Is.False);
    }
}
