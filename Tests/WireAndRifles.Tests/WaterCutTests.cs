using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public class WaterCutTests
{
    private static float Area(List<float[]> p)
    {
        float a = 0f;
        for (int i = 0; i < p.Count; i++) { float[] f = p[i], t = p[(i + 1) % p.Count]; a += f[0] * t[1] - t[0] * f[1]; }
        return a / 2f;
    }

    private static List<float[]> Sheet() => new List<float[]> { new[] { 0f, 0f, 0f }, new[] { 10f, 0f, 10f }, new[] { 10f, 10f, 10f }, new[] { 0f, 10f, 0f } };

    [TestCase(false)]
    [TestCase(true)]
    public void AHoleInTheMiddleTakesJustThatMuch(bool otherWayRound)
    {
        float[][] hole = { new[] { 4f, 4f }, new[] { 6f, 4f }, new[] { 6f, 7f }, new[] { 4f, 7f } };
        if (otherWayRound) Array.Reverse(hole);
        var left = new List<List<float[]>>();
        List<float[]> gone = WaterCut.Outside(Sheet(), hole, left);
        Assert.That(Area(gone), Is.EqualTo(6f).Within(0.001f));
        Assert.That(left.Sum(Area), Is.EqualTo(94f).Within(0.001f));
        // What goes with a corner is carried along: here its x.
        Assert.That(left.SelectMany(p => p).All(c => Math.Abs(c[2] - c[0]) < 0.001f), Is.True);
    }

    [Test]
    public void BesideItNothingIsTaken()
    {
        float[][] hole = { new[] { 11f, 4f }, new[] { 13f, 4f }, new[] { 13f, 7f }, new[] { 11f, 7f } };
        var left = new List<List<float[]>>();
        Assert.That(WaterCut.Outside(Sheet(), hole, left), Is.Null);
        Assert.That(left.Sum(Area), Is.EqualTo(100f).Within(0.001f));
    }

    [Test]
    public void ATurnedHoleOverTheEdgeToo()
    {
        float[][] hole = { new[] { 0f, 3f }, new[] { 2f, 5f }, new[] { 0f, 7f }, new[] { -2f, 5f } };
        var left = new List<List<float[]>>();
        Assert.That(Area(WaterCut.Outside(Sheet(), hole, left)), Is.EqualTo(4f).Within(0.001f));
        Assert.That(left.Sum(Area), Is.EqualTo(96f).Within(0.001f));
    }
}
