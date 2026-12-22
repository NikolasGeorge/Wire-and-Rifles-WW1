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
            float down = HeldActionRules.Evaluate(HeldAction.Swing, lands).pitch;

            for (float t = 0f; t <= 1f; t += 0.01f)
            {
                Assert.That(HeldActionRules.Evaluate(HeldAction.Swing, t).pitch, Is.LessThanOrEqualTo(down + 1e-3f), "lowest as it lands");
            }

            Assert.That(HeldActionRules.Evaluate(HeldAction.Swing, lands * 0.7f).pitch, Is.LessThan(-20f), "raised well before");
            Assert.That(HeldActionRules.SwingHitSeconds, Is.InRange(0.3f, 0.7f), "time to see it coming");
            Assert.That(HeldActionRules.SwingSeconds, Is.LessThan(1f), "over before the next one");
            Assert.That(HeldActionRules.SwingClipStart, Is.InRange(0.1f, 0.3f), "still winding up (furthest back at 0.4)");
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
