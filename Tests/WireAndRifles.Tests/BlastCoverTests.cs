using NUnit.Framework;

public class BlastCoverTests
{
    private const float HalfLong = 1.5f, HalfThick = 0.37f;

    private static bool At(float manAlong, float manAcross, float burstAlong, float burstAcross, float top = 2f)
        => BlastCover.Shelters(manAlong, manAcross, burstAlong, burstAcross, HalfLong, HalfThick, top);

    [Test]
    public void It_covers_him_from_what_bursts_behind_it_or_on_it()
    {
        Assert.That(At(0f, 1f, 0f, -3f), Is.True);
        Assert.That(At(0f, 1f, 0.5f, 0f), Is.True);
        Assert.That(At(0f, -1f, 0f, 3f), Is.True, "the same from the other side");
    }

    [Test]
    public void Not_from_what_bursts_in_the_trench_with_him()
    {
        Assert.That(At(0f, 1f, 0f, 2f), Is.False);
        Assert.That(At(0f, 1f, 3f, 0.6f), Is.False);
        Assert.That(At(0f, -1f, 1f, -0.5f), Is.False);
    }

    [Test]
    public void Only_near_it()
    {
        Assert.That(At(0f, HalfThick + 2.4f, 0f, -3f), Is.True);
        Assert.That(At(0f, HalfThick + 2.6f, 0f, -3f), Is.False);
    }

    [Test]
    public void Not_past_its_end()
    {
        Assert.That(At(1.4f, 2.4f, 6f, -0.5f), Is.False);
        Assert.That(At(1.4f, 0.8f, 1.4f, -3f), Is.True);
        Assert.That(At(3f, 1f, 3f, -3f), Is.False);
    }

    [Test]
    public void Not_when_it_is_too_low_or_he_stands_on_it()
    {
        Assert.That(At(0f, 1f, 0f, -3f, 0.9f), Is.True, "a front trench not dug deeper");
        Assert.That(At(0f, 1f, 0f, -3f, 0.3f), Is.False, "up on the bank");
        Assert.That(At(0f, 0.1f, 0f, -3f), Is.False);
    }

    [Test]
    public void A_wall_is_worth_more_than_the_old_boards()
    {
        Assert.That(BlastCover.TrenchWall, Is.EqualTo(0.5f));
        Assert.That(BlastCover.OldBoards, Is.EqualTo(0.8f));
    }
}
