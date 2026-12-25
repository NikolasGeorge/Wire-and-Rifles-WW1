using System;
using System.Collections.Generic;

// Takes a four-cornered piece out of a sheet of water, one flat piece of it at a time. A corner
// is x, z and whatever else goes with it (height, texture): all of it is carried over the cuts.
public static class WaterCut
{
    // piece and hole seen from above, both convex. left = what stays; the return value is what
    // lay in the hole, null if nothing did.
    public static List<float[]> Outside(List<float[]> piece, float[][] hole, List<List<float[]>> left)
    {
        float area = 0f;

        for (int i = 0; i < hole.Length; i++)
        {
            float[] a = hole[i], b = hole[(i + 1) % hole.Length];
            area += a[0] * b[1] - b[0] * a[1];
        }

        for (int i = 0; i < hole.Length; i++)
        {
            float[] a = hole[i], b = hole[(i + 1) % hole.Length];
            float turn = Math.Sign(area);
            float Inside(float[] p) => turn * ((b[0] - a[0]) * (p[1] - a[1]) - (b[1] - a[1]) * (p[0] - a[0]));
            List<float[]> beyond = Clip(piece, p => -Inside(p));

            if (beyond.Count >= 3)
            {
                left.Add(beyond);
            }

            piece = Clip(piece, Inside);

            if (piece.Count < 3)
            {
                return null;
            }
        }

        return piece;
    }

    private static List<float[]> Clip(List<float[]> piece, Func<float[], float> side)
    {
        var kept = new List<float[]>();

        for (int i = 0; i < piece.Count; i++)
        {
            float[] from = piece[i], to = piece[(i + 1) % piece.Count];
            float here = side(from), there = side(to);

            if (here >= 0f)
            {
                kept.Add(from);
            }

            if ((here > 0f && there < 0f) || (here < 0f && there > 0f))
            {
                float along = here / (here - there);
                var cut = new float[from.Length];

                for (int n = 0; n < cut.Length; n++)
                {
                    cut[n] = from[n] + (to[n] - from[n]) * along;
                }

                kept.Add(cut);
            }
        }

        return kept;
    }
}
