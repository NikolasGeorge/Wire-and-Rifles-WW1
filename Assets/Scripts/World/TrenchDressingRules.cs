using System;

// What lies about in a finished trench: which of the small scenes goes against a
// stretch of its rear wall. No Unity types, so the test project compiles it.
public static class TrenchDressingRules
{
    // Of ten stretches this many get something: men lived there, it is no shop.
    public const int OfTen = 6;

    // The floor is at least this far below the top of the wall.
    public const float Deep = 1.5f;

    // The same for everybody and every time: from where the wall stands.
    public static int Seed(float x, float z)
    {
        unchecked
        {
            int h = (int)Math.Round(x * 4f) * 73856093 ^ (int)Math.Round(z * 4f) * 19349663;
            h ^= h >> 13;
            h *= 1274126177;
            return (h ^ (h >> 16)) & 0x7fffffff;
        }
    }

    // The scene for it, or -1. free: metres of floor between the wall and the
    // duckboards, where nobody walks; deep: how far each scene stands out from
    // the wall. Where there is room for a table no shelf is hung up.
    public static int Pick(int seed, float free, float[] deep)
    {
        if (seed % 10 >= OfTen)
        {
            return -1;
        }

        float most = 0f;

        foreach (float d in deep)
        {
            if (d <= free) most = Math.Max(most, d);
        }

        int fit = 0;

        foreach (float d in deep)
        {
            if (d <= free && d >= most * 0.55f) fit++;
        }

        if (fit == 0)
        {
            return -1;
        }

        int which = seed / 10 % fit;

        for (int i = 0; i < deep.Length; i++)
        {
            if (deep[i] <= free && deep[i] >= most * 0.55f && which-- == 0)
            {
                return i;
            }
        }

        return -1;
    }
}
