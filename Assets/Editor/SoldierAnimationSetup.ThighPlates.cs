using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The Sentry's armour for his thighs (the user's wish): three plates on each, one under the
// other, over the front and the outside, held by two straps round the back. On the bone of
// the thigh, so that they go where it goes. Look only.
public static partial class SoldierAnimationSetup
{
    private static Facets ThighPlate(Figure b, Vector3 hip, Vector3 knee, int side, Color plate, Color edge, Color hide)
    {
        var f = new Facets();
        Vector3 down = (knee - hip).normalized;
        const float top = 0.3f, bottom = 0.93f, inner = -50f, outer = 104f;
        Vector3 Out(float turn) => Vector3.ProjectOnPlane(Way(side * turn), down).normalized;
        Vector3 Middle(float v) => Vector3.Lerp(hip, knee, Mathf.LerpUnclamped(top, bottom, v));
        float Felt(float turn, float v) => b.Feel(Middle(v) + Out(turn) * 0.2f, -Out(turn), 0.2f, out Vector3 at, out _) ? Mathf.Clamp(Vector3.Dot(at - Middle(v), Out(turn)), 0.06f, 0.14f) : 0.085f;
        System.Func<float, float, float> far = Even(18, 10, (u, v) => Felt(Mathf.Lerp(inner, outer, (u + 1f) * 0.5f), v), false, false, 3);

        (float from, float to)[] rows = { (0f, 0.4f), (0.33f, 0.72f), (0.65f, 1f) };

        for (int i = rows.Length - 1; i >= 0; i--)
        {
            (float from, float to) = rows[i];
            float off = 0.011f + (rows.Length - 1 - i) * 0.0045f;

            Vector3 At(float u, float t)
            {
                // Rounded off at the lower corners, drawn out into a blunt ridge in front, a little flared.
                float turn = Mathf.Lerp(inner, outer, (u + 1f) * 0.5f), v = Mathf.Lerp(from, to - 0.05f * Mathf.Pow(Mathf.Abs(u), 3f), t), ridge = Mathf.Max(0f, 1f - Mathf.Abs(turn - 14f) / 34f);
                return Middle(v) + Out(turn) * (far(u, v) + off + 0.0075f * ridge + 0.006f * t * t);
            }

            f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 16, 4, 0.0045f, Middle((from + to) * 0.5f));
            var rim = Enumerable.Range(0, 17).Select(k => At(-1f + k / 8f, 1f)).ToList();
            f.Sweep(edge, 6, 1f, down, false, rim.Select(p => (p, 0.0037f, 0.0037f)).ToArray());
            if (i == 0) f.Sweep(edge, 6, 1f, down, false, Enumerable.Range(0, 17).Select(k => (At(-1f + k / 8f, 0f), 0.0037f, 0.0037f)).ToArray());

            foreach (float u in new[] { -0.86f, 0.86f }) { Vector3 p = At(u, 0.55f); f.Rivet(edge, p, (p - Middle((from + to) * 0.5f)).normalized, 0.0062f); }
        }

        foreach (float v in new[] { 0.2f, 0.84f })
        {
            float lift = v < 0.5f ? 0.013f : 0.007f;
            var round = Enumerable.Range(0, 13).Select(i => { float turn = Mathf.Lerp(outer - 14f, 360f + inner + 14f, i / 12f); return (Middle(v) + Out(turn) * (Felt(turn, v) + (i == 0 || i == 12 ? lift + 0.004f : 0.001f)), Out(turn)); }).ToArray();
            f.Band(hide, 0.03f, 0.0038f, false, 0.003f, 1, round);
            Vector3 buckle = Vector3.Lerp(round[1].Item1, round[2].Item1, 0.5f), way = Out(outer + 6f);
            Quaternion flat = Quaternion.LookRotation(way, -down);
            f.Turned(Steel, buckle + way * 0.008f, new Vector3(0.024f, 0.038f, 0.004f), flat, 0.0012f);
            f.Turned(hide, buckle + way * 0.0095f, new Vector3(0.014f, 0.027f, 0.0035f), flat, 0.0008f);
        }

        return f;
    }
}
