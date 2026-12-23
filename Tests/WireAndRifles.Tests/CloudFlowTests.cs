using System;
using System.Linq;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class CloudFlowTests
    {
        // Level ground with a trench 1.5 m deep and 3 m wide along x (if any),
        // and a wall along z at x = 5 with a door in it (if any).
        private sealed class Ground : ICloudGround
        {
            public bool Trench, Wall, Hill;
            public float Door = float.NaN;
            public float Roof = float.MaxValue;
            public float Deck = 0f;  // it stands on one so high, 5 m wide

            private float Height(float x, float z) => Trench && Math.Abs(z) < 1.5f ? -1.5f : Hill && x > 3f ? (x - 3f) * 1.5f : Math.Abs(z) < 2.5f ? Deck : 0f;

            public float Headroom(float x, float y, float z, float tall, out bool solid)
            {
                solid = Wall;
                return Math.Min(tall, Roof);
            }

            public bool Way(float x, float y, float z, float tall, bool solid, ref float toX, ref float toZ, out float floor)
            {
                floor = Height(toX, toZ);
                bool through = Wall && x < 5f != toX < 5f;
                return !(through && !(Math.Abs(toZ - Door) < 1f && Math.Abs(z - Door) < 1f)) && floor - y < tall;
            }

            public float Hollow(float x, float y, float z) => Trench && Math.Abs(z) < 1.5f ? 1.2f : 0f;

            public bool Open(float ax, float ay, float az, float bx, float by, float bz)
                => !(Wall && ax < 5f != bx < 5f) || Math.Abs(az - Door) < 1f && Math.Abs(bz - Door) < 1f;
        }

        private static CloudFlow Flow(Ground ground, FlowStyle style, int seed = 5)
        {
            var flow = new CloudFlow(ground, style, seed);
            flow.Let(0f, 0f, 0f, 0f);
            flow.Finish();
            return flow;
        }

        [Test]
        public void OnOpenGroundItIsTheDomeOfItsRules([Values(true, false)] bool shell)
        {
            SmokeSize size = shell ? SmokeRules.Shell : SmokeRules.Grenade;

            for (int seed = 1; seed <= 20; seed++)
            {
                CloudFlow flow = Flow(new Ground(), size.Flow, seed);
                double wide = Math.Sqrt(flow.Cells.Count * size.Flow.Cell * size.Flow.Cell / Math.PI);
                Assert.That(wide, Is.EqualTo(size.Radius).Within(size.Radius * 0.15), "as wide as they say");
                Assert.That(flow.Cells.Max(cell => cell.At), Is.LessThan(size.GrowSeconds + 1.5f));
                Assert.That(flow.Cells[0].Tall, Is.GreaterThan(size.Radius * 0.9f));
            }
        }

        [Test]
        public void ItRunsAlongATrenchAndIsMissingOutside()
        {
            CloudFlow open = Flow(new Ground(), SmokeRules.Shell.Flow), trench = Flow(new Ground { Trench = true }, SmokeRules.Shell.Flow);
            Assert.That(trench.Cells.Max(cell => Math.Abs(cell.X)), Is.InRange(17f, 36f));
            Assert.That(trench.Cells.Where(cell => Math.Abs(cell.X) > 13f).All(cell => cell.Floor < -1f), Is.True, "only down in it");
            Assert.That(trench.Cells.Count(cell => cell.Floor > -1f), Is.LessThan(open.Cells.Count));
        }

        [Test]
        public void ItDoesNotLikeToClimb()
        {
            CloudFlow flow = Flow(new Ground { Hill = true }, SmokeRules.Shell.Flow);
            Assert.That(flow.Cells.Max(cell => cell.X), Is.LessThan(7f));
            Assert.That(flow.Cells.Min(cell => cell.X), Is.LessThan(-6f));
        }

        [Test]
        public void NothingGetsThroughAWallButByTheDoor()
        {
            CloudFlow shut = Flow(new Ground { Wall = true }, SmokeRules.Shell.Flow);
            Assert.That(shut.Cells.Any(cell => cell.X > 5f), Is.False);
            Assert.That(shut.Crosses(6f, 1.5f, 0f, 20f, 1.5f, 0f, 20f), Is.False, "he sees clearly behind it");
            Assert.That(shut.Crosses(-20f, 1.5f, 0f, 4f, 1.5f, 0f, 20f), Is.True);

            CloudFlow door = Flow(new Ground { Wall = true, Door = 3f }, SmokeRules.Shell.Flow);
            FlowCell[] behind = door.Cells.Where(cell => cell.X > 5f).ToArray();
            Assert.That(behind, Is.Not.Empty);
            Assert.That(behind.OrderBy(cell => cell.At).First().Z, Is.EqualTo(3f).Within(1.5f), "by the door first");
        }

        [Test]
        public void ItComesFromTheCellBeforeLaterAndLater()
        {
            foreach (FlowStyle style in new[] { SmokeRules.Shell.Flow, SmokeRules.Grenade.Flow, GasRules.Flow })
            {
                CloudFlow flow = Flow(new Ground { Trench = true }, style);

                foreach (FlowCell cell in flow.Cells)
                {
                    Assert.That(cell.Share, Is.InRange(0f, 1f));
                    if (cell.From < 0) continue;
                    Assert.That(cell.At, Is.GreaterThanOrEqualTo(flow.Cells[cell.From].At));
                    Assert.That(cell.Run, Is.GreaterThan(flow.Cells[cell.From].Run));
                }
            }
        }

        [Test]
        public void AManByTheWallIsReachedFromHisOwnSideOnly()
        {
            foreach (FlowStyle style in new[] { SmokeRules.Shell.Flow, SmokeRules.Grenade.Flow, GasRules.Flow, FireRules.Flow(8f) })
            {
                CloudFlow flow = Flow(new Ground { Wall = true }, style);
                Assert.That(flow.TryReach(4.95f, 0f, 0.3f, out FlowCell cell), Is.True, "right up against it");
                Assert.That(cell.X, Is.LessThan(5f));
                Assert.That(flow.TryReach(5.05f, 0f, 0.3f, out _), Is.False, "behind it");
            }
        }

        [Test]
        public void NoBiggerInARoomOrUnderABridge()
        {
            CloudFlow open = Flow(new Ground(), FireRules.Flow(4.47f)), room = Flow(new Ground { Roof = 2.8f }, FireRules.Flow(4.47f));
            Assert.That(open.Cells.Max(cell => cell.X), Is.InRange(3.5f, 6f));
            Assert.That(room.Cells.Count, Is.EqualTo(open.Cells.Count));
        }

        [Test]
        public void FireDoesNotPourOffABridgeSmokeDoes()
        {
            CloudFlow On(FlowStyle style)
            {
                var flow = new CloudFlow(new Ground { Deck = 3f }, style, 5);
                flow.Let(0f, 3f, 0f, 0f);
                flow.Finish();
                return flow;
            }

            Assert.That(On(FireRules.Flow(4.47f)).Cells.All(cell => cell.Floor == 3f), Is.True);
            Assert.That(On(SmokeRules.Shell.Flow).Cells.Any(cell => cell.Floor == 0f), Is.True);
        }

        [Test]
        public void GasIsSeenComing()
        {
            CloudFlow flow = Flow(new Ground(), GasRules.Flow);
            Assert.That(flow.Near(0f, 0f, 15f, -1f), Is.False, "not landed yet");
            Assert.That(flow.Near(24f, 0f, 15f, 10f), Is.True);
            Assert.That(flow.Near(60f, 0f, 15f, 10f), Is.False);
        }

        [TestCase("Prop_Crate_03_01", false)]
        [TestCase("Prop_Table_01 (2)", false)]
        [TestCase("Prop_Wire_03_01", false)]
        [TestCase("Prop_Fence_01_02", false)]
        [TestCase("Env_Tree_Dead_07", false)]
        [TestCase("Prop_Sandbag_Wall_04", true)]
        [TestCase("Prop_Barricade_01", true)]
        [TestCase("Bld_Bunker_01_LOD0", true)]
        [TestCase("Env_Rock_02", true)]
        [TestCase("Veh_A7V_Destroyed_01", true)]
        public void FurnitureIsNoCoverFromItWallsAre(string name, bool stops)
        {
            Assert.That(CloudRules.StopsByName(name), Is.EqualTo(stops));
        }

        [Test]
        public void OtherThingsGoByTheirSize()
        {
            Assert.That(CloudRules.StopsByName("Cube"), Is.Null);
        }

        [Test]
        public void AlwaysTheSameCloud()
        {
            CloudFlow one = Flow(new Ground { Trench = true }, GasRules.Flow), slowly = new CloudFlow(new Ground { Trench = true }, GasRules.Flow, 5);
            slowly.Let(0f, 0f, 0f, 0f);
            while (!slowly.Done) slowly.Step(3);
            Assert.That(slowly.Cells, Is.EqualTo(one.Cells));
        }

        [Test]
        public void ALineOfFireGoesThroughItOnceItIsThere()
        {
            CloudFlow flow = Flow(new Ground(), SmokeRules.Shell.Flow);
            Assert.That(flow.Crosses(-300f, 1.5f, 0f, 300f, 1.5f, 0f, 10f), Is.True, "right across the map");
            Assert.That(flow.Crosses(-300f, 1.5f, 5f, 300f, 1.5f, 5f, 0.2f), Is.False, "not so far out yet");
            Assert.That(flow.Crosses(-300f, 1.5f, 14f, 300f, 1.5f, 14f, 10f), Is.False, "past it");
            Assert.That(flow.Crosses(-300f, 11f, 0f, 300f, 11f, 0f, 10f), Is.False, "over it");
            Assert.That(flow.Crosses(-300f, 1.5f, 0f, -20f, 1.5f, 0f, 10f), Is.False, "short of it");
            Assert.That(flow.Crosses(1f, 1.5f, 0f, 50f, 1.5f, 0f, 10f), Is.True, "he stands in it");
            Assert.That(flow.Crosses(2f, 1.5f, 0f, 2f, 1.5f, 0f, 10f), Is.True, "no length at all");
        }

        [Test]
        public void GasLiesWhereAManStandsButNotOverHim()
        {
            CloudFlow flow = Flow(new Ground { Trench = true }, GasRules.Flow);
            Assert.That(flow.TryFind(0f, -1.5f, 0f, out FlowCell cell), Is.True);
            Assert.That(cell.Floor, Is.EqualTo(-1.5f).Or.EqualTo(0f));
            Assert.That(flow.TryFind(0f, -6f, 8f, out _), Is.False, "that lies on the roof over him");
            Assert.That(flow.TryFind(200f, 0f, 0f, out _), Is.False);
        }
    }
}
