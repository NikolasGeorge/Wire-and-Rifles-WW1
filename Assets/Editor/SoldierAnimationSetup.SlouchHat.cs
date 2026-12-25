using System.Linq;
using UnityEngine;

// The British elite Officer's hat (the user's wish): the Australians' slouch hat of felt, its
// left side pinned up under a gold rising sun, a folded cloth band round the crown.
public static partial class SoldierAnimationSetup
{
    private static readonly Color Felt = new Color(0.352f, 0.298f, 0.21f), FeltEdge = new Color(0.262f, 0.216f, 0.147f), Puggaree = new Color(0.452f, 0.396f, 0.287f), PuggareeFold = new Color(0.36f, 0.308f, 0.214f);

    private static Facets SlouchHat(Figure b)
    {
        var f = new Facets();
        foreach (Color cloth in new[] { Felt, FeltEdge, Puggaree, PuggareeFold }) Cloths.Add(cloth);
        System.Func<float, float> size = HeadSize(b, 0.009f);
        var middle = new Vector3(0f, 0f, b.headZ);
        float y = b.eyeY + 0.056f, high = b.headTop + 0.033f - y; // (wider and higher it was too big for him: the user)
        const float left = -90f, brim = 0.057f, pinnedUp = 0.052f;

        // Up the sides, narrower to the top, over a soft edge; a crease from front to back
        // and a pinch on either side of its front.
        Vector3 Crown(float turn, float v)
        {
            const float edge = 0.58f;
            float up, r = size(turn) + 0.002f;
            if (v < edge) { float t = v / edge; up = high * 0.8f * t; r *= 1f - 0.115f * t * t; }
            else { float a = (v - edge) / (1f - edge) * 90f * Mathf.Deg2Rad; up = high * (0.8f + 0.2f * Power(Mathf.Sin(a), 0.8f)); r *= 0.885f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(a)), 0.7f); }
            float over = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 0.86f, v)), front = Mathf.Cos(turn * Mathf.Deg2Rad);
            r -= 0.0135f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(turn) - 40f) / 17f, 2f)) * Mathf.Exp(-Mathf.Pow((up / high - 0.82f) / 0.24f, 2f));
            Vector3 at = middle + Way(turn) * r + Vector3.up * (y + up);
            at.y -= 0.0175f * over * Mathf.Exp(-Mathf.Pow(at.x / 0.026f, 2f)) + 0.005f * over * Mathf.Max(0f, front) * (r / size(turn));
            return at;
        }

        Vector3 inside = middle + Vector3.up * (y + 0.05f);
        f.Sheet(Felt, (u, v) => Crown(u * 180f, v), new Vector2(-1f, 1f), new Vector2(0f, 0.9995f), 40, 18, 0.004f, inside);

        // The brim: wide, dipping before and behind; on his left straight up against the crown.
        Vector3 Brim(float u, float v)
        {
            float turn = u * 180f, away = Mathf.Abs(Mathf.DeltaAngle(turn, left)), side = Mathf.Pow(Mathf.Sin(turn * Mathf.Deg2Rad), 2f);
            float pinned = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(74f, 30f, away)), wide = Mathf.Lerp(brim, pinnedUp, side);
            float lean = Mathf.Lerp(Mathf.Lerp(-7f, 5f, side), 83f, pinned) * Mathf.Deg2Rad * Mathf.Lerp(1f, Mathf.Clamp01(v * 5f), pinned);
            float sag = (1f - pinned) * v * v * Mathf.Lerp(-0.005f, 0.003f, side);
            return middle + Way(turn) * (size(turn) + 0.001f + 0.0115f * pinned * Mathf.Clamp01(v * 4f) + wide * v * Mathf.Cos(lean)) + Vector3.up * (y + wide * v * Mathf.Sin(lean) + sag);
        }

        f.Sheet(Felt, Brim, new Vector2(-1f, 1f), new Vector2(0f, 1f), 56, 9, 0.0034f, middle + Way(left) * 0.6f + Vector3.up * (y - 0.4f));
        f.Sweep(FeltEdge, 6, 1f, Vector3.up, true, Enumerable.Range(0, 56).Select(i => (Brim(-1f + i / 28f, 1f), 0.0027f, 0.0027f)).ToArray());

        // Four folds, a little aslant, one over the other (six were too many for the user).
        for (int fold = 0; fold < 4; fold++)
        {
            float at = 0.055f + fold * 0.052f, slant = fold % 2 == 0 ? 0.012f : -0.008f, start = fold * 47f;
            f.Sweep(fold % 3 == 2 ? PuggareeFold : Puggaree, 6, 1f, Vector3.up, true, Enumerable.Range(0, 36).Select(i => { float turn = i * 10f; Vector3 p = Crown(Mathf.DeltaAngle(0f, turn), at + slant * Mathf.Sin((turn + start) * Mathf.Deg2Rad)); return (p + Way(turn) * 0.0016f, 0.0028f, 0.0041f); }).ToArray());
        }

        // The rising sun on what is pinned up: rays, a scroll under them, a crown in the middle.
        Vector3 On(float x, float up, float off)
        {
            x *= 0.8f;
            up *= 0.8f;
            float v = 0.55f + up / pinnedUp, u = (left - x / 0.1f * Mathf.Rad2Deg) / 180f;
            Vector3 p = Brim(u, v), out1 = Vector3.Cross((Brim(u, v + 0.05f) - p).normalized, (Brim(u + 0.01f, v) - p).normalized).normalized;
            return p + (Vector3.Dot(out1, Way(left)) < 0f ? -out1 : out1) * (off + 0.0012f);
        }

        for (int i = 0; i < 11; i++)
        {
            float a = Mathf.Lerp(-84f, 84f, i / 10f) * Mathf.Deg2Rad, reach = i % 2 == 0 ? 0.0235f : 0.0195f;
            f.Sweep(Gilt, 5, 0.8f, Way(left), false, (On(Mathf.Sin(a) * 0.004f, Mathf.Cos(a) * 0.004f, 0.0028f), 0.0014f, 0.0016f), (On(Mathf.Sin(a) * reach * 0.6f, Mathf.Cos(a) * reach * 0.6f, 0.0028f), 0.0026f, 0.0016f), (On(Mathf.Sin(a) * reach, Mathf.Cos(a) * reach, 0.0024f), 0.0007f, 0.0008f));
        }

        f.Sweep(Gilt, 6, 0.8f, Way(left), false, Enumerable.Range(0, 9).Select(i => { float t = -1f + i / 4f; return (On(t * 0.0205f, -0.006f + 0.0045f * t * t, 0.0034f), Mathf.Abs(t) > 0.95f ? 0.0018f : 0.003f, 0.0014f); }).ToArray());
        f.Lathe(Gilt, On(0f, 0.0015f, 0.002f), Way(left), 12, (0f, 0.0068f), (0.0024f, 0.0064f), (0.0034f, 0.0046f), (0.0034f, 0f));
        f.Ball(Oxblood, On(0f, 0.0015f, 0.0052f), 0.0032f, 8, 5);
        foreach (int s in new[] { -1, 0, 1 }) f.Ball(Gilt, On(s * 0.0034f, 0.0072f, 0.0042f), 0.0019f, 6, 4);

        // Vents in the crown, one before and one behind on either side.
        foreach (float turn in new[] { 62f, 118f, -118f, -62f }) { Vector3 p = Crown(turn, 0.46f); f.Ring(FeltEdge, p + Way(turn) * 0.0006f, Way(turn), 0.0034f, 0.0011f, 10, 5); }
        return f;
    }
}
