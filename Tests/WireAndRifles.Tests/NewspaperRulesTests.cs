using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class NewspaperRulesTests
{
    private static NewsStory Story(MatchState result, RoundEndReason reason = RoundEndReason.Tickets, bool matchOver = false, int fallen = 12)
    {
        return NewspaperRules.Story(result, reason, matchOver, 2, 1, 1, true, fallen);
    }

    [Test]
    public void HeadlineGoesToTheWinner()
    {
        Assert.That(Story(MatchState.CentralWin).Headline, Is.EqualTo("GERMANY GAINING GROUND"));
        Assert.That(Story(MatchState.AlliedWin).Headline, Is.EqualTo("ENEMY LINE BROKEN"));
        Assert.That(Story(MatchState.CentralWin, matchOver: true).Headline, Is.EqualTo("GERMANY VICTORIOUS"));
        Assert.That(Story(MatchState.Draw).Headline, Is.EqualTo("NO GROUND GAINED"));
    }

    [TestCase(RoundEndReason.Tickets)]
    [TestCase(RoundEndReason.TimeLimit)]
    [TestCase(RoundEndReason.SectorsTaken)]
    [TestCase(RoundEndReason.AttackHeld)]
    [TestCase(RoundEndReason.TrenchTaken)]
    public void TheLineUnderItIsAboutTheLoser(RoundEndReason reason)
    {
        Assert.That(Story(MatchState.AlliedWin, reason).Deck, Does.Contain("German"));
        Assert.That(Story(MatchState.CentralWin, reason).Deck, Does.Contain("Allied"));
    }

    [Test]
    public void LeadCountsTheFallenAndTheRounds()
    {
        Assert.That(Story(MatchState.AlliedWin).Lead, Is.EqualTo("12 men fell in round 2. It stands Allied 1, Central 1."));
        Assert.That(Story(MatchState.AlliedWin, fallen: 1).Lead, Does.StartWith("One man fell in"));
        Assert.That(Story(MatchState.AlliedWin, fallen: 0).Lead, Does.StartWith("Not a man was lost in"));
    }

    [Test]
    public void WrapKeepsEveryWordAndEvensTheLines()
    {
        List<string> lines = NewspaperRules.Wrap("GERMANY GAINING GROUND", 16f, text => text.Length);
        Assert.That(lines, Is.EqualTo(new[] { "GERMANY", "GAINING GROUND" }));
        Assert.That(NewspaperRules.Wrap("GERMANY GAINING GROUND", 22f, text => text.Length), Has.Count.EqualTo(1));
        Assert.That(NewspaperRules.Wrap("UNSTOPPABLE ADVANCE", 5f, text => text.Length), Is.EqualTo(new[] { "UNSTOPPABLE", "ADVANCE" }));
        Assert.That(NewspaperRules.Wrap("", 10f, text => text.Length), Is.Empty);
    }

    [Test]
    public void LinesAreTypedOneAfterTheOther()
    {
        var starts = new List<float>();
        float end = NewspaperRules.Schedule(new[] { "ABC", "DEFG" }, 1, starts);
        float slow = NewspaperRules.HeadlineLetterSeconds, quick = NewspaperRules.SecondsPerLetter;
        Assert.That(starts[1], Is.EqualTo(3 * slow + NewspaperRules.ReturnSeconds).Within(0.0001f));
        Assert.That(end, Is.EqualTo(starts[1] + 4 * quick).Within(0.0001f));
        Assert.That(NewspaperRules.Typed("ABC", 0f, -0.1f, slow), Is.EqualTo(0));
        Assert.That(NewspaperRules.Typed("ABC", 0f, 9f, slow), Is.EqualTo(3));
        Assert.That(NewspaperRules.Typed("DEFG", starts[1], starts[1] - 0.01f, quick), Is.EqualTo(0));
    }

    [Test]
    public void LettersComeOneAtATimeAndAreAllDownByTheEndOfTheLine()
    {
        const string line = "Allied trench falls after bitter fighting";
        int before = 0;

        for (float time = 0f; time < line.Length; time += 0.05f)
        {
            int typed = NewspaperRules.Typed(line, 0f, time, 1f);
            Assert.That(typed, Is.EqualTo(before).Or.EqualTo(before + 1));
            before = typed;
        }

        Assert.That(before, Is.EqualTo(line.Length));
    }

    // The longest page must be gone with a few seconds of the 15 s pause left
    // for the scoreboard.
    [Test]
    public void EveryPageLeavesTimeForTheScoreboard()
    {
        foreach (MatchState result in new[] { MatchState.AlliedWin, MatchState.CentralWin, MatchState.Draw })
        foreach (RoundEndReason reason in Enum.GetValues(typeof(RoundEndReason)))
        foreach (bool matchOver in new[] { false, true })
        {
            NewsStory story = NewspaperRules.Story(result, reason, matchOver, 3, 2, 1, true, 240);
            List<string> headline = NewspaperRules.Wrap(story.Headline, 15f, text => text.Length);
            var lines = headline
                .Concat(NewspaperRules.Wrap(story.Deck, 48f, text => text.Length))
                .Concat(NewspaperRules.Wrap(story.Lead, 48f, text => text.Length)).ToList();
            Assert.That(NewspaperRules.WholeSeconds(NewspaperRules.Schedule(lines, headline.Count, new List<float>())), Is.InRange(5f, 10.8f));
        }
    }

    [Test]
    public void SmallPrintNeverRepeatsOnAPage()
    {
        for (int seed = -5; seed < 40; seed++)
        {
            Assert.That(Enumerable.Range(0, 4).Select(i => NewspaperRules.SmallPrint(seed, i)[0]).Distinct().Count(), Is.EqualTo(4));
        }
    }

    [Test]
    public void DatelineIsARealDay()
    {
        Assert.That(NewspaperRules.Dateline(0, 0), Is.EqualTo("THURSDAY, MARCH 1, 1917"));
        Assert.That(NewspaperRules.Dateline(9, -39), Does.EndWith(", 1917"));
    }
}
