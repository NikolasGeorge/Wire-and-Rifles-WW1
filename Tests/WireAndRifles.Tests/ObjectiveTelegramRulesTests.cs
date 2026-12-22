using System;
using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class ObjectiveTelegramRulesTests
    {
        private const Team Allied = Team.AlliedPowers;
        private const Team Central = Team.CentralPowers;
        private const Team None = Team.Neutral;

        private static TelegramLine Say(ObjectiveEventType type, Team related, Team owner, Team mine)
        {
            return ObjectiveTelegramRules.For(type, related, owner, mine, "B");
        }

        [Test]
        public void CapturingAPointSaysCapturedAndNothingThatSoundsStopped()
        {
            TelegramLine line = Say(ObjectiveEventType.Captured, Allied, Allied, Allied);

            Assert.That(line.Text, Is.EqualTo("OBJECTIVE B CAPTURED"));
            Assert.That(line.Tone, Is.EqualTo(TelegramTone.Friendly));
        }

        [Test]
        public void NoTelegramEndsInStop()
        {
            foreach (ObjectiveEventType type in Enum.GetValues(typeof(ObjectiveEventType)))
            {
                foreach (Team related in new[] { Allied, Central, None })
                {
                    foreach (Team owner in new[] { Allied, Central, None })
                    {
                        foreach (Team mine in new[] { Allied, Central, None })
                        {
                            string text = Say(type, related, owner, mine).Text;
                            Assert.That(text, Does.Not.Contain("STOP"), type + " " + related + " " + owner + " " + mine);
                        }
                    }
                }
            }
        }

        [Test]
        public void TheEnemyCapturingIsBadNews()
        {
            TelegramLine line = Say(ObjectiveEventType.Captured, Central, Central, Allied);

            Assert.That(line.Text, Is.EqualTo("ENEMY CAPTURED OBJECTIVE B"));
            Assert.That(line.Tone, Is.EqualTo(TelegramTone.Enemy));
        }

        [Test]
        public void TakingAPointOurselvesIsNotATelegram()
        {
            Assert.That(Say(ObjectiveEventType.CaptureStarted, Allied, None, Allied).IsEmpty, Is.True);
            Assert.That(Say(ObjectiveEventType.CaptureStarted, Allied, Central, Allied).IsEmpty, Is.True);
        }

        [Test]
        public void TheEnemyStartingOnOurPointIsAnAttackWarning()
        {
            TelegramLine line = Say(ObjectiveEventType.CaptureStarted, Central, Allied, Allied);

            Assert.That(line.Text, Is.EqualTo("OBJECTIVE B UNDER ATTACK"));
            Assert.That(line.Tone, Is.EqualTo(TelegramTone.Enemy));
            Assert.That(line.Warning, Is.True, "repeats are limited by the HUD");
        }

        [Test]
        public void TheEnemyFightingOurMenOnOurPointIsTheSameWarning()
        {
            TelegramLine line = Say(ObjectiveEventType.ContestedStarted, Central, Allied, Allied);

            Assert.That(line.Text, Is.EqualTo("OBJECTIVE B UNDER ATTACK"));
            Assert.That(line.Warning, Is.True);
        }

        [Test]
        public void TheEnemyTakingANeutralPointOrFightingElsewhereIsSilent()
        {
            Assert.That(Say(ObjectiveEventType.CaptureStarted, Central, None, Allied).IsEmpty, Is.True);
            Assert.That(Say(ObjectiveEventType.ContestedStarted, None, None, Allied).IsEmpty, Is.True);
            // Our men attacking their point: we know.
            Assert.That(Say(ObjectiveEventType.ContestedStarted, Allied, Central, Allied).IsEmpty, Is.True);
        }

        [Test]
        public void ContestsEndingAndPointsGoingNeutralAreSilent()
        {
            foreach (Team related in new[] { Allied, Central, None })
            {
                Assert.That(Say(ObjectiveEventType.ContestedEnded, related, Allied, Allied).IsEmpty, Is.True);
                Assert.That(Say(ObjectiveEventType.Neutralized, related, None, Allied).IsEmpty, Is.True);
            }
        }

        [Test]
        public void CapturesAreNeverWarnings()
        {
            Assert.That(Say(ObjectiveEventType.Captured, Allied, Allied, Allied).Warning, Is.False);
            Assert.That(Say(ObjectiveEventType.Captured, Central, Central, Allied).Warning, Is.False);
        }

        [Test]
        public void WithoutATeamOnlyCapturesAreReportedByTeamName()
        {
            Assert.That(Say(ObjectiveEventType.Captured, Central, Central, None).Text, Is.EqualTo("CENTRAL POWERS CAPTURED OBJECTIVE B"));
            Assert.That(Say(ObjectiveEventType.Captured, Allied, Allied, None).Tone, Is.EqualTo(TelegramTone.Neutral));
            Assert.That(Say(ObjectiveEventType.CaptureStarted, Allied, Central, None).IsEmpty, Is.True);
            Assert.That(Say(ObjectiveEventType.ContestedStarted, Allied, Central, None).IsEmpty, Is.True);
        }
    }
}
