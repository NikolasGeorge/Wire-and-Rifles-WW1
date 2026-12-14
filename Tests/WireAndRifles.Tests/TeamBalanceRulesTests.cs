using NUnit.Framework;

namespace WireAndRifles.Tests
{
    public class TeamBalanceRulesTests
    {
        [TestCase(0, 0, 2, true)]
        [TestCase(1, 0, 2, true)]
        [TestCase(2, 0, 2, false)]
        [TestCase(3, 2, 2, true)]
        [TestCase(4, 2, 2, false)]
        [TestCase(0, 5, 2, true)]
        [TestCase(1, 0, 0, false)]
        [TestCase(0, 0, 0, false)]
        public void JoiningMayNotPushTheGapPastTheLimit(int team, int other, int max, bool expected)
        {
            Assert.That(TeamBalanceRules.CanJoin(team, other, max), Is.EqualTo(expected));
        }

        [Test]
        public void NegativeLimitTurnsBalancingOff()
        {
            Assert.That(TeamBalanceRules.CanJoin(30, 0, -1), Is.True);
        }

        [Test]
        public void AtLeastOneTeamIsAlwaysOpen()
        {
            for (int allied = 0; allied <= 20; allied++)
            {
                for (int central = 0; central <= 20; central++)
                {
                    for (int max = 0; max <= 3; max++)
                    {
                        if (max == 0 && allied == central)
                        {
                            // With a zero gap allowed, any join unbalances; the server
                            // then keeps the player on the smaller (or their own) team.
                            continue;
                        }

                        Assert.That(TeamBalanceRules.CanJoin(allied, central, max) || TeamBalanceRules.CanJoin(central, allied, max),
                            Is.True, allied + " v " + central + ", max " + max);
                    }
                }
            }
        }
    }
}
