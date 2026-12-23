using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class HeldActionRulesTests
    {
        private static readonly HeldAction[] Actions = { HeldAction.Bolt, HeldAction.Reload, HeldAction.Swing };

        [Test]
        public void ActionsStartAndEndAtRest()
        {
            foreach (HeldAction action in Actions)
            {
                Assert.That(HeldActionRules.Evaluate(action, 0f, 3, true).IsRest, Is.True, action + " at 0");
                Assert.That(HeldActionRules.Evaluate(action, 1f, 3, true).IsRest, Is.True, action + " at 1");
                Assert.That(HeldActionRules.Evaluate(action, 0.5f, 3, true).IsRest, Is.False, action + " half way");
            }
        }

        [Test]
        public void DrawComesUpFromLowered()
        {
            HeldPose start = HeldActionRules.Evaluate(HeldAction.Draw, 0f);
            HeldPose half = HeldActionRules.Evaluate(HeldAction.Draw, 0.5f);

            Assert.That(start.y, Is.EqualTo(HeldActionRules.Lowered.y));
            Assert.That(half.y, Is.GreaterThan(start.y).And.LessThan(0f));
            Assert.That(HeldActionRules.Evaluate(HeldAction.Draw, 1f).IsRest, Is.True);
        }

        [Test]
        public void ThrowStartsWoundUpAndLetsGoAtTheRelease()
        {
            HeldPose start = HeldActionRules.Evaluate(HeldAction.Throw, 0f);

            Assert.That(start.z, Is.EqualTo(HeldActionRules.Cook.z));
            Assert.That(start.released, Is.False);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Throw, HeldActionRules.ThrowRelease - 0.01f).released, Is.False);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Throw, HeldActionRules.ThrowRelease + 0.01f).released, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Throw, 1f).y, Is.EqualTo(HeldActionRules.Lowered.y));
        }

        [Test]
        public void ThePumpGoesBackAndHomeBeforeTheNextShot()
        {
            Assert.That(HeldActionRules.Evaluate(HeldAction.Pump, 0f).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Pump, 1f).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Pump, HeldActionRules.PumpOpen).pump, Is.EqualTo(1f).Within(0.001f));
            Assert.That(HeldActionRules.PumpDelay + HeldActionRules.PumpSeconds, Is.LessThan(0.8f), "the shotgun's fireInterval");
        }

        [Test]
        public void TheShotKicksTheBreechBackAndItComesHome()
        {
            Assert.That(HeldActionRules.Kick(-1f), Is.EqualTo(0f));
            Assert.That(HeldActionRules.Kick(0.03f), Is.EqualTo(1f).Within(0.001f));
            Assert.That(HeldActionRules.Kick(HeldActionRules.KickSeconds), Is.EqualTo(0f));
            Assert.That(HeldActionRules.Evaluate(HeldAction.Reload, 0.5f, 1, false, true).open, Is.EqualTo(1f), "open while the magazine is out");
            Assert.That(HeldActionRules.Evaluate(HeldAction.Reload, 0.95f, 1, false, true).open, Is.EqualTo(0f), "home before he aims again");
        }

        [Test]
        public void AGrenadeIsNotWoundUpIntoHisFace()
        {
            Assert.That(HeldActionRules.Cook.z, Is.GreaterThanOrEqualTo(0f));
        }

        [Test]
        public void BoltHandGoesToTheBoltAndPullsItBack()
        {
            HeldPose mid = HeldActionRules.Evaluate(HeldAction.Bolt, 0.5f);

            Assert.That(mid.rightToBolt, Is.EqualTo(1f));
            Assert.That(mid.boltLift, Is.EqualTo(1f));
            Assert.That(mid.boltPull, Is.EqualTo(1f));
            Assert.That(HeldActionRules.Evaluate(HeldAction.Bolt, 0.1f).boltPull, Is.EqualTo(0f));
        }

        [Test]
        public void ReloadPushesOncePerStroke()
        {
            foreach (int strokes in new[] { 1, 3, 5 })
            {
                int pushes = 0;
                bool pressed = false;

                for (int i = 0; i <= 2000; i++)
                {
                    float push = HeldActionRules.Evaluate(HeldAction.Reload, i / 2000f, strokes).loadPush;

                    if (!pressed && push > 0.9f)
                    {
                        pushes++;
                    }

                    pressed = push > 0.9f ? true : push < 0.1f ? false : pressed;
                }

                Assert.That(pushes, Is.EqualTo(strokes), strokes + " strokes");
            }
        }

        [TestCase(HeldAction.Mask)]
        [TestCase(HeldAction.Unmask)]
        [TestCase(HeldAction.Bandage)]
        [TestCase(HeldAction.BandageMate)]
        [TestCase(HeldAction.Revive)]
        [TestCase(HeldAction.Build)]
        public void HandsAreThereUntilItIsDone(HeldAction action)
        {
            float Busy(HeldPose pose) => pose.leftToFace + pose.wrap + pose.reach;
            bool off = action == HeldAction.Unmask; // from his face into the pouch, and then done
            Assert.That(HeldActionRules.IsHands(action), Is.True);
            Assert.That(HeldActionRules.Evaluate(action, 0f).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(action, 1f).IsRest, Is.True);
            Assert.That(Busy(HeldActionRules.Evaluate(action, off ? 0.3f : HeldActionRules.HandsDone)), Is.EqualTo(1f).Within(1e-4f), "still at it as it takes");
            HeldPose last = default;
            int steps = System.Math.Max(2000, (int)(HeldActionRules.HandsSeconds(action) * 400f));

            for (int i = 0; i <= steps; i++)
            {
                HeldPose pose = HeldActionRules.Evaluate(action, i / (float)steps);
                Assert.That(System.Math.Abs(Busy(pose) - Busy(last)), Is.LessThan(0.02f), "jumps at " + i);
                last = pose;
            }
        }

        // Others see it in his hand only on the way between his pouch and his face.
        [TestCase(HeldAction.Mask)]
        [TestCase(HeldAction.Unmask)]
        public void TheMaskGoesFromPouchToFaceAndBack(HeldAction action)
        {
            bool on = action == HeldAction.Mask;

            for (float t = 0f; t <= 1f; t += 0.01f)
            {
                HeldPose pose = HeldActionRules.Evaluate(action, t);
                HeldActionRules.MaskIs(action, t, out bool onFace, out bool inHand);
                Assert.That(onFace && inHand, Is.False);
                if (inHand) Assert.That(pose.leftToFace + pose.leftToPouch, Is.GreaterThan(0.45f), "a hand is there at " + t);
                if (t < 0.2f) Assert.That(onFace, Is.EqualTo(!on));
                if (t > HeldActionRules.HandsDone) Assert.That(onFace, Is.EqualTo(on), "done, as the others are told");
            }
        }

        [TestCase(0.02f)]
        [TestCase(0.05f)]
        [TestCase(0.3f)]
        [TestCase(0.95f)]
        public void StoppingEarlyDoesNotMakeTheHandsJump(float t)
        {
            float before = HeldActionRules.Evaluate(HeldAction.Bandage, t).wrap;
            float after = HeldActionRules.Evaluate(HeldAction.Bandage, HeldActionRules.HandsStopAt(HeldAction.Bandage, t)).wrap;
            Assert.That(after, Is.EqualTo(before).Within(0.01f));
        }

        [Test]
        public void EachRoundGoesHomeJustBeforeItIsCounted()
        {
            foreach (int strokes in new[] { 1, 2, 5 })
            {
                for (int n = 0; n < strokes; n++)
                {
                    HeldPose home = HeldActionRules.Evaluate(HeldAction.Reload, (n + 0.83f) / strokes, strokes);
                    Assert.That(home.loadPush, Is.GreaterThan(0.95f), strokes + " rounds, number " + n);
                    Assert.That(home.leftToLoad, Is.EqualTo(1f));
                    Assert.That(home.holding, Is.True);
                    Assert.That(HeldActionRules.Evaluate(HeldAction.Reload, (n + 0.9f) / strokes, strokes).holding, Is.False, "it is in the gun now");
                }
            }
        }

        // Every way to reload: smooth, never holding something before the hand
        // has been to the belt (but for the old magazine), never both hands off.
        [TestCase(1, true, false)]
        [TestCase(1, false, true)]
        [TestCase(1, false, false)]
        [TestCase(5, false, false)]
        public void TheLeftHandGoesToTheBeltAndBack(int strokes, bool bolt, bool magazine)
        {
            // What shows of the way to the belt: the loading point comes on top.
            float Belt(HeldPose pose) => pose.leftToPouch * (1f - pose.leftToLoad);
            HeldPose last = default;
            float belt = 0f;
            bool full = false;

            for (int i = 0; i <= 4000; i++)
            {
                HeldPose pose = HeldActionRules.Evaluate(HeldAction.Reload, i / 4000f, strokes, bolt, magazine);
                Assert.That(System.Math.Abs(pose.leftToLoad - last.leftToLoad), Is.LessThan(0.03f), "load jumps at " + i);
                Assert.That(System.Math.Abs(Belt(pose) - Belt(last)), Is.LessThan(0.03f), "pouch jumps at " + i);
                Assert.That(System.Math.Abs(pose.cant - last.cant), Is.LessThan(0.03f), "gun jumps at " + i);
                Assert.That(pose.rightToBolt > 0.5f && System.Math.Max(pose.leftToLoad, pose.leftToPouch) > 0.5f, Is.False, "both hands off at " + i);
                belt = System.Math.Max(belt, pose.leftToPouch);

                if (pose.holding && !last.holding && !magazine)
                {
                    Assert.That(belt, Is.GreaterThan(0.95f), "nothing in his hand yet at " + i);
                }

                full |= pose.holding && pose.loadPush > 0.95f && belt > 0.95f;
                last = pose;
            }

            Assert.That(full, Is.True, "pushed home");
            Assert.That(last.IsRest, Is.True);
        }

        [Test]
        public void OnlyBoltActionReloadsWorkTheBolt()
        {
            float bolt = 0f, magazine = 0f;

            for (int i = 0; i <= 100; i++)
            {
                bolt = System.Math.Max(bolt, HeldActionRules.Evaluate(HeldAction.Reload, i / 100f, 1, true).rightToBolt);
                magazine = System.Math.Max(magazine, HeldActionRules.Evaluate(HeldAction.Reload, i / 100f, 1, false).rightToBolt);
            }

            Assert.That(bolt, Is.EqualTo(1f));
            Assert.That(magazine, Is.EqualTo(0f));
        }

        [Test]
        public void TimingsFollowTheWeapon()
        {
            Assert.That(HeldActionRules.ReloadSeconds(0.55f, 4, true), Is.EqualTo(2.2f).Within(1e-4));
            Assert.That(HeldActionRules.ReloadSeconds(3f, 4, false), Is.EqualTo(3f));
            Assert.That(HeldActionRules.ReloadStrokes(4, true), Is.EqualTo(4));
            Assert.That(HeldActionRules.ReloadStrokes(4, false), Is.EqualTo(1));
            Assert.That(HeldActionRules.BoltSeconds(1.5f), Is.EqualTo(0.9f));
            Assert.That(HeldActionRules.BoltSeconds(0.3f), Is.EqualTo(0.4f));
            Assert.That(HeldActionRules.BoltSeconds(1.2f), Is.LessThan(1.2f - HeldActionRules.BoltDelay));
        }

        // Others see the wind-up before the damage, and so does he.
        [Test]
        public void ASwingComesDownAsItLands()
        {
            float lands = HeldActionRules.SwingHitSeconds / HeldActionRules.SwingSeconds;
            HeldPose raised = HeldActionRules.Evaluate(HeldAction.Swing, lands * 0.7f);
            Assert.That(raised.swing, Is.EqualTo(1f), "both hands on it");
            Assert.That(raised.swingDown, Is.LessThan(0.02f), "still over the shoulder well before");
            Assert.That(HeldActionRules.Evaluate(HeldAction.Swing, lands).swingDown, Is.EqualTo(1f).Within(1e-4f), "down as it lands");
            Assert.That(HeldActionRules.SwingHitSeconds, Is.InRange(0.3f, 0.7f), "time to see it coming");
            Assert.That(HeldActionRules.SwingSeconds, Is.LessThan(1f), "over before the next one");

            HeldActionRules.SwingAt(lands, out float up, out float landed, out float back);
            Assert.That(up, Is.EqualTo(1f));
            Assert.That(landed, Is.EqualTo(1f).Within(1e-4f), "all the way down as it lands");
            Assert.That(back, Is.EqualTo(0f));
            HeldActionRules.SwingAt(lands - 0.1f, out _, out float before, out _);
            Assert.That(before, Is.LessThan(0.2f), "still up a tenth of a second before");
        }

        [Test]
        public void OutOfRangeTimesClampAndNaNIsRest()
        {
            Assert.That(HeldActionRules.Evaluate(HeldAction.Bolt, -1f).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Reload, 5f).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.Swing, float.NaN).IsRest, Is.True);
            Assert.That(HeldActionRules.Evaluate(HeldAction.None, 0.5f).IsRest, Is.True);
        }
    }
}
