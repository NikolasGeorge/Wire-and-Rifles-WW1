using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// The Sentry: a knight of the first modern war (the user's words). The German one has the Farina helmet as
// Battlefield 1 has it (his wish): a brow plate with a window cut out for the eyes, a plate before the lower face. For the
// British one, whose bowler is the old kettle hat, six by number: sentry-masks.png (batch SentryMasksFromCommandLine);
// AlliedSentryMask = the one in the game, -1 = the visor he had before.
public static partial class SoldierAnimationSetup
{
    private const int AlliedSentryMask = 1;

    private static readonly string[] TrenchMasks = { "Kettle hat and mail", "English visor", "Tank crew mask", "Hinged visor", "Farina under his bowler", "Sniper's plate" };

    // The German's openings: black, no eyes in them (the user: what frightens is the mask and the helmet), the brow plate's
    // foot all but level, only a slight dip towards his nose (steeper was "trying too hard to be pointed down"). Six takes,
    // sentry-masks.png; GermanGlare = the one in the game, number 5, his choice.
    private const int GermanGlare = 4;

    private static readonly string[] Glares = { "Slight dip", "Less", "More", "Slight dip, narrower", "Slight dip, sharp ridge", "Slight dip, grille" };

    private static readonly Color Night = new Color(0.022f, 0.022f, 0.024f);

    // The foot of the brow plate and the top of the plate below it, by turn: the opening between them.
    private static (float brow, float face) Glare(int look, float turn)
    {
        float away = Mathf.Abs(turn), rise = Mathf.Pow(Mathf.InverseLerp(4f, 25f, away), 0.9f);
        float dip = look switch { 1 => 0.002f, 2 => 0.0068f, _ => 0.0042f }, tall = look == 3 ? 0.0125f : 0.0165f, foot = -0.0122f;
        float brow = foot + tall + dip * (rise - 0.6f), face = foot + 0.0012f * rise;

        // To a point at the outer end, and from there down to his cheek and up under the brow plate.
        float shut = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(24f, 31f, away));
        brow = Mathf.Lerp(brow, face + 0.0004f, shut);
        if (away > 31f) brow = Mathf.Lerp(brow, -0.0255f, Mathf.Pow(Mathf.InverseLerp(31f, 40f, away), 0.6f)) + 0.006f * Mathf.InverseLerp(60f, 97f, away);
        face = Mathf.Lerp(face, 0.004f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(30f, 39f, away)));
        return (brow, Mathf.Lerp(face, brow + 0.006f, Mathf.Exp(-away * away / 17f)));
    }

    private static readonly Color MailSteel = new Color(0.262f, 0.27f, 0.272f), MailShade = new Color(0.094f, 0.096f, 0.098f), CrewHide = new Color(0.262f, 0.166f, 0.106f), CrewHideDark = new Color(0.176f, 0.112f, 0.074f);

    // His helmet alone: the mask comes off by itself when he puts his gas mask on.
    private static Facets SentryHat(Figure b, Color plate, Color edge, bool allied, int look = GermanGlare)
    {
        var f = new Facets();
        float loose = allied ? 0.019f : 0.027f, brow = b.eyeY + 0.036f;
        System.Func<float, float> size = HeadSize(b, loose);
        if (allied)
        {
            Bowler(f, b, plate, edge, turn => size(turn) - 0.001f, b.eyeY + 0.058f);
            HatBadges(f, b, true);
            return f;
        }

        // A round skull, a short peak over his neck.
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        float high = b.headTop + 0.013f - brow;
        // Darker than the plate on its brow, which stands off it with a heavy rim (the user: it blended in too well).
        Color shell = plate * 0.8f, front = Color.Lerp(plate, edge, 0.42f);
        shell.a = 1f;
        // Bent in to the shell at its upper edge.
        float Upper(float turn) => Mathf.Lerp(0.096f, 0.03f, Mathf.InverseLerp(48f, 97f, Mathf.Abs(turn)));
        float Off(float turn, float up) => Mathf.Lerp(0.0135f, 0.0092f, Mathf.InverseLerp(Upper(turn) - 0.011f, Upper(turn), up));
        Skull(f, b, shell, edge, size, turn => b.eyeY + Mathf.Lerp(0.024f, -0.026f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(66f, 92f, Mathf.Abs(turn)))), brow, loose);
        Vector3 Dome(float turn, float up, float off)
        {
            float sin = Mathf.Pow(Mathf.Clamp01((up - 0.036f) / high), 1f / 0.92f), cos = Mathf.Sqrt(1f - sin * sin);
            return middle + Way(turn) * (size(turn) * Power(cos, 0.78f) + off * Mathf.Max(0.35f, cos)) + Vector3.up * (up + off * sin * 0.8f);
        }

        Vector3 Flare(float u, float v) { float turn = 180f + u * 74f; return middle + Way(turn) * (size(turn) + 0.001f + 0.027f * v * (1f - 0.75f * Mathf.Pow(Mathf.Abs(u), 3f))) + Vector3.up * Mathf.Lerp(-0.006f, -0.044f + 0.014f * u * u, v); }
        f.Sheet(shell, Flare, new Vector2(-1f, 1f), new Vector2(0f, 1f), 18, 4, 0.004f, middle + Vector3.up * 0.05f);
        f.Sweep(edge, 6, 1f, Vector3.up, false, Enumerable.Range(0, 19).Select(i => (Flare(-1f + i / 9f, 1f), 0.0034f, 0.0034f)).ToArray());

        // A ridge down its middle.
        float Ridge(float turn) => (look == 4 ? 0.0085f : 0.003f) * Mathf.Exp(-Mathf.Abs(turn) / 5.5f);
        WindowPlate(f, front, edge, 97f, Upper, (turn, up) => Dome(turn, up, Off(turn, up) + 0.0095f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 2f) * Mathf.InverseLerp(0.075f, 0f, up) + Ridge(turn) * Mathf.InverseLerp(0.092f, 0.03f, up)), middle, turn => Glare(look, turn).brow);
        foreach (int side in Sides)
        {
            // The lug at his ear, rivets at the corners.
            Vector3 out1 = Way(side * 90f), lug = Dome(side * 90f, 0.006f, 0.0127f);
            f.Lathe(edge, lug, out1, 14, (0f, 0.0112f), (0.0045f, 0.0112f), (0.0062f, 0.0078f), (0.0145f, 0.0072f), (0.016f, 0.0052f));
            foreach ((float turn, float up) in new[] { (12f, 0.08f), (30f, 0.08f), (47f, 0.077f), (62f, 0.06f), (77f, 0.041f), (66f, -0.013f) }) f.Rivet(Worn, Dome(side * turn, up, Off(turn, up) + 0.0007f + (up < 0f ? 0.0035f : 0f)), (Way(side * turn) + Vector3.up * Mathf.Max(0f, up) * 7f).normalized, 0.0054f);
        }

        HatBadges(f, b, false);
        return f;
    }

    // Over his brow and down to his cheeks, a window cut up into it before his eyes, its edge worn bright.
    private static void WindowPlate(Facets f, Color plate, Color edge, float half, System.Func<float, float> top, System.Func<float, float, Vector3> at, Vector3 middle, System.Func<float, float> foot = null)
    {
        const float window = 33f, open = 0.0122f, cheek = -0.0255f;
        float[] right = foot != null ? new[] { 0f, 1.5f, 3f, 5f, 8f, 11f, 14f, 17f, 20f, 23f, 25f, 27f, 29f, 31f, 32f, 33.5f, 36f, 40f, 48f, 56f, 65f, 74f, 83f, 90f, half } : new[] { 0f, 8f, 16f, 24f, 29f, 31.5f, 33f, 34f, 35.2f, 37.5f, 41f, 48f, 56f, 65f, 74f, 83f, 90f, half };
        float[] turns = right.Skip(1).Reverse().Select(t => -t).Concat(right).ToArray();
        float Low(float turn)
        {
            if (foot != null) return foot(turn);
            float t = Mathf.Abs(turn);
            if (t <= window) return open - 0.0045f * Mathf.Pow(Mathf.InverseLerp(28f, window, t), 2f);
            return Mathf.Lerp(open - 0.0045f, cheek, Mathf.Pow(Mathf.InverseLerp(window, 41f, t), 0.5f)) + 0.006f * Mathf.InverseLerp(60f, half, t);
        }

        Vector3 On(float u, float v) { float turn = turns[Mathf.RoundToInt(u)]; return at(turn, Mathf.Lerp(Low(turn), Mathf.Max(top(turn), Low(turn) + 0.004f), v)); }
        int last = turns.Length - 1;
        f.Sheet(plate, On, new Vector2(0f, last), new Vector2(0f, 1f), last, foot != null ? 10 : 6, foot != null ? 0.0085f : 0.0058f, middle);
        // Shut at either end of the window, or the sky is seen through it from the side.
        if (foot != null) foreach (int side in Sides) f.Sheet(Night, (u, v) => { float turn = side * Mathf.Lerp(33f, 30f, u); return at(turn, Mathf.Lerp(-0.011f, 0.02f, v)) - Way(turn) * Mathf.Lerp(0.021f, 0.046f, u); }, new Vector2(0f, 1f), new Vector2(0f, 1f), 1, 1, 0.0012f, middle);
        else foreach (int side in Sides) f.Sheet(Dark, (u, v) => { float turn = Mathf.Lerp(21f, 44f, u); return at(side * turn, Mathf.Lerp(-0.022f, 0.02f, v)) - Way(side * turn) * Mathf.Lerp(0.0065f, 0.0016f, Mathf.Clamp01(u * 1.6f)); }, new Vector2(0f, 1f), new Vector2(0f, 1f), 4, 1, 0.0012f, middle);
        if (foot == null) foreach (int side in Sides) f.Sheet(Dark, (u, v) => { float turn = Mathf.Lerp(21f, 27f, u); return at(side * turn, Mathf.Lerp(-0.022f, 0.02f, v)) - Way(side * turn) * Mathf.Lerp(0.0012f, 0.036f, u); }, new Vector2(0f, 1f), new Vector2(0f, 1f), 1, 1, 0.0012f, middle);
        f.Sweep(Color.Lerp(edge, Worn, 0.55f), 6, 1f, Vector3.forward, false, Enumerable.Range(0, last + 1).Select(i => (On(i, 0f), 0.0027f, 0.0027f)).ToArray());
        f.Sweep(edge, 6, 1f, Vector3.up, false, Enumerable.Range(0, 4).Select(i => On(0f, i / 4f)).Concat(Enumerable.Range(0, last + 1).Select(i => On(i, 1f))).Concat(Enumerable.Range(0, 4).Select(i => On(last, 0.75f - i / 4f))).Select(p => (p, foot != null ? 0.0046f : 0.0026f, foot != null ? 0.0046f : 0.0026f)).ToArray());
    }

    // The woollen cap under it, a little lower than the Scouts wear it: it came through the crown.
    private static SoldierKit.Item SentryCap(Figure b, GameObject cap)
    {
        SoldierKit.Item on = OnHead(b, "Sentry Cap", cap, EliteKind.Sentry);
        on.position += b.head.InverseTransformVector(Vector3.down * 0.014f);
        return on;
    }

    private static Facets TrenchMask(Figure b, Color plate, Color edge, bool allied, int look)
    {
        var f = new Facets();
        System.Func<float, float> size = HeadSize(b, allied ? 0.019f : 0.026f);
        const float felt = 104f, feltLow = -0.056f, feltHigh = 0.062f;
        System.Func<float, float, Vector3> skin = FaceOf(b, felt, feltLow, feltHigh, 0f, 4);
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        Vector3 inside = middle + Vector3.down * 0.03f;
        float eyeTurn = Mathf.Atan2(Mathf.Abs(b.eyes[1].x), b.eyes[1].z - b.headZ) * Mathf.Rad2Deg;

        // Over his face, evened out; under his chin it hangs straight down.
        Vector3 Face(float turn, float up, float off) { Vector3 p = skin(turn, Mathf.Clamp(up, feltLow, feltHigh)); p.y = b.eyeY + up; return p + Way(turn) * off; }
        // Bent round before it, as from one piece.
        Vector3 Drum(float turn, float up, float off) => middle + Vector3.up * up + Way(turn) * (size(turn) + off);
        // Not up through his helmet.
        float Under(float turn, float up)
        {
            if (allied) return Mathf.Min(up, 0.053f);
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 92f, Mathf.Abs(turn)));
            return Mathf.Min(up, 0.05f - 0.036f * back);
        }

        if (!allied) FarinaScowl();
        else switch (look)
        {
            case 0: KettleAndMail(); break;
            case 1: EnglishVisor(); break;
            case 2: CrewMask(); break;
            case 3: HingedVisor(); break;
            case 4: Farina(); break;
            default: SniperPlate(); break;
        }

        // Nothing but darkness behind the openings, no eyes (the user: what frightens is the mask and the helmet).
        f.Sheet(Night, (u, v) => Face(u * 58f, Mathf.Lerp(-0.045f, 0.04f, v), allied ? 0.0085f : 0.0095f), new Vector2(-1f, 1f), new Vector2(0f, 1f), 24, 8, 0.0006f, inside);
        return f;

        // ---- Tools ----

        // A plate with a hole for each eye, exactly as round or as square as it should be (square: 2 = an
        // oval, more = a slot): from the hole out to the edge of its half.
        void EyePlate(Color colour, System.Func<float, float, Vector3> at, float half, System.Func<float, float> top, System.Func<float, float> low, float up, float wide, float high, float square, float thick, Color rim, float rimmed)
        {
            foreach (int side in Sides)
            {
                bool In(float x, float y) => x >= -0.001f && x <= half + 0.001f && y <= top(side * x) + 0.00001f && y >= low(side * x) - 0.00001f;
                Vector2 To(float a) => new Vector2(Mathf.Cos(a) * 30f, Mathf.Sin(a) * 0.05f);
                float Hole(Vector2 way) => Mathf.Pow(Mathf.Pow(Mathf.Abs(way.x) / wide, square) + Mathf.Pow(Mathf.Abs(way.y) / high, square), -1f / square);
                float Edge(Vector2 way)
                {
                    float near = Hole(way), far = near;
                    while (far < 12f && In(eyeTurn + way.x * (far + 0.04f), up + way.y * (far + 0.04f))) far += 0.04f;
                    float over = far + 0.04f;
                    for (int i = 0; i < 12; i++) { float t = (far + over) * 0.5f; if (In(eyeTurn + way.x * t, up + way.y * t)) far = t; else over = t; }
                    return far;
                }

                var angles = Enumerable.Range(0, 44).Select(i => i * Mathf.PI * 2f / 44f).ToList();
                foreach ((float x, float y) in new[] { (0f, top(0f)), (0f, low(0f)), (half, top(side * half)), (half, low(side * half)) }) { float a = Mathf.Atan2((y - up) / 0.05f, (x - eyeTurn) / 30f); angles.Add(a < 0f ? a + Mathf.PI * 2f : a); }
                angles.Sort();
                angles.Add(angles[0] + Mathf.PI * 2f);
                float[] holes = angles.Select(a => Hole(To(a))).ToArray(), edges = angles.Select(a => Edge(To(a))).ToArray();
                Vector3 On(int i, float v) { Vector2 way = To(angles[i]); float far = Mathf.Lerp(holes[i], edges[i], v); return at(side * Mathf.Clamp(eyeTurn + way.x * far, 0f, half), up + way.y * far); }
                f.Sheet(colour, (u, v) => On(Mathf.RoundToInt(u), v), new Vector2(0f, angles.Count - 1), new Vector2(0f, 1f), angles.Count - 1, 6, thick, inside);
                f.Sweep(rim, 6, 1f, Vector3.forward, true, Enumerable.Range(0, angles.Count - 1).Select(i => (On(i, 0f), rimmed, rimmed)).ToArray());
            }
        }

        // Its edge all the way round.
        void Rim(Color colour, System.Func<float, float, Vector3> at, float half, System.Func<float, float> top, System.Func<float, float> low, float thick)
        {
            var line = new List<Vector3>();
            for (int i = -14; i <= 14; i++) line.Add(at(half * i / 14f, top(half * i / 14f)));
            float right = low(half), left = low(-half);
            for (int i = 1; i < 5; i++) line.Add(at(half, Mathf.Lerp(top(half), right, i / 5f)));
            for (int i = 28; i >= -28; i--) line.Add(at(half * i / 28f, low(half * i / 28f)));
            for (int i = 1; i < 5; i++) line.Add(at(-half, Mathf.Lerp(left, top(-half), i / 5f)));
            f.Sweep(colour, 7, 1f, Vector3.forward, true, line.Select(p => (p, thick, thick)).ToArray());
        }

        // Rings linked into each other: a dark ground, on it row over row leaning one way and the other.
        void Mail(System.Func<float, float, Vector3> at, float half, System.Func<float, float> top, System.Func<float, float> low, float large = 1f)
        {
            f.Sheet(MailShade, (u, v) => at(u * half, Mathf.Lerp(low(u * half) + 0.004f, top(u * half), v)), new Vector2(-1f, 1f), new Vector2(0f, 1f), half > 170f ? 40 : 26, 7, 0.002f, inside);
            float row = 0.0074f * large, link = 0.0043f * large, across = half > 170f ? 360f / Mathf.Round(360f / (4.1f * large)) : 4.1f * large;
            float highest = Enumerable.Range(-20, 41).Max(i => top(half * i / 20f));
            for (int r = 0; r < 40; r++)
            for (int i = 0; i * across < half * 2f; i++)
            {
                float turn = -half + (i + (r % 2) * 0.5f) * across, y = highest - r * row;
                if (turn > half || y > top(turn) || y < low(turn) + 0.003f * Mathf.Sin(i * 2.3f + r)) continue;
                Vector3 p = at(turn, y), along = (at(turn + 1f, y) - at(turn - 1f, y)).normalized, out1 = Way(turn);
                Vector3 lean = (along * (r % 2 == 0 ? 0.72f : -0.72f) + Vector3.up * 0.7f).normalized * link;
                f.Sweep(MailSteel, 4, 1f, out1, false, (p - lean + out1 * 0.0016f, 0.0013f, 0.0014f), (p + lean + out1 * 0.0026f, 0.0013f, 0.0014f));
            }
        }

        // Round the back of his head, over the cap.
        void Strap(Color colour, float from, float up, float wide)
        {
            var line = new List<(Vector3, Vector3)>();
            for (int i = 0; i <= 24; i++)
            {
                float turn = from + i * (360f - 2f * from) / 24f;
                Vector3 way = Way(turn), axis = middle + Vector3.up * (up + 0.012f * Mathf.Sin(i / 24f * Mathf.PI));
                line.Add((axis + way * b.Reach(axis, way, 0.06f, 0.14f), way));
            }

            f.Band(colour, wide, 0.003f, false, 0.0115f, 1, line.ToArray());
        }

        void Bolt(Vector3 at, Vector3 out1, float radius) => f.Rivet(edge, at, out1, radius);

        // ---- The tank crews': leather over steel, slats before the eyes, mail from the cheeks down ----

        void CrewMask()
        {
            Color hide = allied ? CrewHide : plate, dark = allied ? CrewHideDark : edge;
            const float half = 66f;
            float Nose(float turn, float up) => 0.021f * Mathf.Exp(-turn * turn / 95f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.03f, -0.034f, up));
            float Brow(float turn, float up) => 0.004f * Mathf.Exp(-Mathf.Pow((up - 0.026f) / 0.009f, 2f));
            Vector3 At(float turn, float up) => Face(turn, up, 0.0135f + Nose(turn, up) + Brow(turn, up));
            float Top(float turn) => Under(turn, 0.046f - 0.012f * Mathf.Pow(Mathf.Abs(turn) / half, 2f));
            float Low(float turn) => Mathf.Lerp(-0.057f, -0.024f, Mathf.SmoothStep(0f, 1f, Mathf.Abs(turn) / 30f)) + 0.012f * Mathf.InverseLerp(36f, half, Mathf.Abs(turn));
            EyePlate(hide, At, half, Top, Low, 0.001f, 11.4f, 0.0158f, 2.3f, 0.0045f, dark, 0.0032f);
            Rim(dark, At, half, Top, Low, 0.0034f);

            // The slats: slanting on the British one.
            foreach (int side in Sides)
            for (int k = -2; k <= 2; k++)
            {
                float y = 0.001f + k * 0.0056f, room = 11.4f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(k * 0.0056f / 0.0165f, 2f))), slant = allied ? 0.0038f : 0f;
                f.Sweep(Worn, 4, 0.7f, Vector3.up, false, Enumerable.Range(0, 5).Select(i => { float t = i / 2f - 1f, turn = side * (eyeTurn + t * room); return (At(turn, y + slant * t * -1f) - Way(turn) * 0.0024f, 0.0024f, 0.00125f); }).ToArray());
            }

            // Sewn (or riveted) round the edge, the mail hung from its foot.
            for (int i = -9; i <= 9; i++)
            {
                float turn = i * half / 9.6f;
                if (allied) { Vector3 p = At(turn, Top(turn) - 0.0075f); f.Sweep(Cord, 3, 1f, Way(turn), false, (p - Vector3.up * 0.0022f + Way(turn) * 0.0004f, 0.0009f, 0.0009f), (p + Vector3.up * 0.0022f + Way(turn) * 0.0004f, 0.0009f, 0.0009f)); }
                else if (i % 3 == 0) Bolt(At(turn, Top(turn) - 0.0085f), Way(turn), 0.0036f);
            }

            float Hem(float turn) => (allied ? -0.142f : -0.13f) + 0.026f * Mathf.Pow(Mathf.Abs(turn) / half, 2f) + (allied ? 0f : 0.012f * Mathf.Exp(-turn * turn / 200f) * -1f);
            Mail((turn, up) => Face(turn, up, 0.0115f + 0.014f * Mathf.Exp(-turn * turn / 170f) * Mathf.InverseLerp(-0.145f, -0.05f, up) + 0.0022f * Mathf.Sin(turn * 0.21f) * Mathf.InverseLerp(-0.05f, -0.13f, up)), half - 4f, turn => Low(turn) + 0.003f, Hem);
            Strap(allied ? Canvas : Leather, half - 3f, 0.014f, 0.02f);
            foreach (int side in Sides) f.Ring(Worn, At(side * (half - 1.5f), 0.01f) + Way(side * half) * 0.003f, Way(side * half), 0.0085f, 0.0016f, 12, 5);
        }

        // ---- The sniper's: thick, smooth, his right cheek free for the rifle ----

        void SniperPlate()
        {
            const float half = 74f;
            float Off(float turn, float up) => 0.0045f + 0.013f * Mathf.InverseLerp(0.03f, -0.15f, up) + (allied ? 0.013f * Mathf.Exp(-turn * turn / 60f) * Mathf.InverseLerp(0.03f, -0.03f, up) : 0f);
            Vector3 At(float turn, float up) => Drum(turn, up, Off(turn, up));
            float Top(float turn) => Under(turn, 0.052f);
            float Low(float turn)
            {
                float foot = -0.152f + 0.06f * Mathf.Pow(Mathf.InverseLerp(18f, half, Mathf.Abs(turn)), 2.4f);
                return turn > 0f ? Mathf.Lerp(foot, -0.052f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 27f, turn))) : foot;
            }

            if (allied) EyePlate(plate, At, half, Top, Low, 0f, 7.8f, 0.0062f, 5f, 0.0075f, edge, 0.0026f);
            else EyePlate(plate, At, half, Top, Low, 0f, 4.7f, 0.0078f, 2.2f, 0.0075f, edge, 0.0026f);
            Rim(edge, At, half, Top, Low, 0.0046f);

            foreach (int side in Sides)
            {
                foreach (float up in new[] { 0.026f, -0.034f }) Bolt(At(side * 46f, up), Way(side * 46f), 0.0056f);
                Bolt(At(side * 63f, 0.004f), Way(side * 63f), 0.0056f);
            }

            foreach (float up in new[] { -0.075f, -0.125f }) Bolt(At(-34f, up), Way(-34f), 0.0056f);
            foreach ((float turn, float up, float wide, float tall, bool bare) in new[] { (-20f, -0.085f, 9f, 0.013f, true), (32f, 0.02f, 6f, 0.008f, false), (-52f, -0.02f, 6f, 0.014f, false), (-3f, 0.03f, 7f, 0.006f, true) }) Blot(f, bare ? Worn : Rust, At, turn, up, wide, tall, inside);
            Strap(Leather, half - 3f, 0.004f, 0.022f);
        }

        // ---- A bowl of steel on two pivots, to be pushed up ----

        void HingedVisor()
        {
            const float half = 86f;
            float Off(float turn, float up)
            {
                float t = Mathf.InverseLerp(0.05f, -0.094f, up), ahead = Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad * 0.96f));
                return 0.004f + (allied ? 0.026f : 0.032f) * Power(Mathf.Sin(Mathf.PI * Mathf.Lerp(0.12f, 0.9f, t)), 0.8f) * ahead;
            }

            Vector3 At(float turn, float up) => Drum(turn, up, Off(turn, up));
            float Top(float turn) => Under(turn, 0.05f) - 0.012f * Mathf.InverseLerp(60f, half, Mathf.Abs(turn));
            float Low(float turn) => -0.094f + 0.092f * Mathf.Pow(Mathf.Abs(turn) / half, 2.6f);
            EyePlate(plate, At, half, Top, Low, 0f, allied ? 8.6f : 10.4f, allied ? 0.0036f : 0.0054f, 6f, 0.0055f, edge, 0.0024f);
            Rim(edge, At, half, Top, Low, 0.0044f);

            // The British one: two more slits under each, as the French had them. The German one: a rib over the eyes.
            foreach (int side in Sides)
            {
                if (allied) foreach (int k in new[] { -1, 1 }) f.Sheet(Dark, (u, v) => At(side * eyeTurn + u * 8.6f, k * 0.0138f + v * 0.0033f), new Vector2(-1f, 1f), new Vector2(-1f, 1f), 5, 1, 0.001f, inside, 0.0009f);
                Vector3 out1 = Way(side * (half - 7f)), pin = At(side * (half - 7f), 0.016f);
                f.Lathe(edge, pin - out1 * 0.002f, out1, 16, (0f, 0.0145f), (0.0045f, 0.0145f), (0.0062f, 0.0125f), (0.0066f, 0.008f), (0.0105f, 0.0072f), (0.0115f, 0.0055f));
                f.Screw(plate, pin + out1 * 0.0095f, out1, 0.0052f, 40f);
                foreach (float up in new[] { -0.03f, -0.052f }) Bolt(At(side * 58f, up), Way(side * 58f), 0.0045f);
            }

            if (!allied) f.Sweep(plate, 7, 1f, Vector3.up, false, Enumerable.Range(0, 21).Select(i => { float turn = -64f + i * 6.4f; return (At(turn, 0.0185f), 0.0046f, 0.0036f); }).ToArray());
            f.Band(edge, 0.013f, 0.0032f, false, 0f, 1, Enumerable.Range(0, 7).Select(i => (At(0f, Mathf.Lerp(-0.03f, -0.092f, i / 6f)), Vector3.forward)).ToArray());
            for (int row = 0; row < 3; row++) for (int i = 0; i < 3; i++) foreach (int side in Sides) { float turn = side * (15f + i * 6.4f + row % 2 * 3.2f), up = -0.044f - row * 0.0115f; f.Lathe(Dark, At(turn, up) - Way(turn) * 0.001f, Way(turn), 8, (0f, 0.0027f), (0.0015f, 0.0027f)); }
        }

        // ---- Battlefield 1's: under the window of the brow plate a plate down to his chin, narrower to its foot ----

        void Farina()
        {
            const float half = 80f;
            float C2(float turn) => Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 2f);
            Vector3 At(float turn, float up)
            {
                float t = Mathf.InverseLerp(0f, -0.122f, up);
                return Drum(turn, up, 0.0008f + 0.0055f * C2(turn) - 0.0165f * Mathf.Pow(t, 1.3f) * (1f - 0.55f * C2(turn)) + 0.0085f * Mathf.Exp(-Mathf.Abs(turn) / 12f) * Mathf.InverseLerp(-0.012f, -0.06f, up));
            }

            float Top(float turn) => Mathf.Lerp(-0.0118f + 0.0035f * Mathf.Exp(-turn * turn / 30f), 0.004f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(33f, 42f, Mathf.Abs(turn))));
            float Low(float turn) => -0.122f + 0.066f * Mathf.Pow(Mathf.Abs(turn) / half, 2.1f);
            f.Sheet(plate, (u, v) => { float turn = u * half; return At(turn, Mathf.Lerp(Low(turn), Top(turn), v)); }, new Vector2(-1f, 1f), new Vector2(0f, 1f), 28, 8, 0.0045f, inside);
            Rim(edge, At, half, Top, Low, 0.0033f);

            foreach (int side in Sides)
            {
                for (int row = 0; row < 4; row++) for (int i = 0; i < 2 + row % 2; i++) { float turn = side * (12f + i * 7.4f - row % 2 * 3.7f + row * 0.6f), up = -0.036f - row * 0.0128f; f.Lathe(Dark, At(turn, up) - Way(turn) * 0.001f, Way(turn), 8, (0f, 0.003f), (0.0016f, 0.003f)); }
                foreach ((float turn, float up) in new[] { (56f, -0.038f), (50f, -0.074f) }) Bolt(At(side * turn, up), Way(side * turn), 0.0044f);
            }

            Bolt(At(0f, -0.108f), Vector3.forward, 0.0042f);
            foreach ((float turn, float up, float wide, float tall, bool bare) in new[] { (-34f, -0.052f, 6f, 0.011f, true), (27f, -0.092f, 7f, 0.006f, false) }) Blot(f, bare ? Worn : Rust, At, turn, up, wide, tall, inside);
            if (!allied) return;
            WindowPlate(f, plate, edge, 88f, turn => Under(turn, 0.053f), (turn, up) => Drum(turn, up, 0.0085f + 0.0095f * C2(turn) * Mathf.InverseLerp(0.053f, 0f, up)), middle);
            foreach (int side in Sides) foreach (float turn in new[] { 50f, 74f }) Bolt(Drum(side * turn, -0.012f, 0.0095f + 0.0085f * C2(turn)), Way(side * turn), 0.0046f);
        }

        // The German's: a ridge up between his eyes under the brow plate, its top edge slanting with that one's.
        void FarinaScowl()
        {
            const float half = 80f;
            float C2(float turn) => Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 2f);
            float sharp = look == 4 ? 0.0165f : 0.0095f;
            Vector3 At(float turn, float up)
            {
                float t = Mathf.InverseLerp(0f, -0.122f, up);
                return Drum(turn, up, 0.0008f + 0.0055f * C2(turn) - 0.0165f * Mathf.Pow(t, 1.3f) * (1f - 0.55f * C2(turn)) + sharp * Mathf.Exp(-Mathf.Abs(turn) / 10f) * Mathf.InverseLerp(0.004f, -0.055f, up));
            }

            float Top(float turn) => Glare(look, turn).face;
            float Low(float turn) => -0.122f + 0.066f * Mathf.Pow(Mathf.Abs(turn) / half, sharp > 0.01f ? 1.5f : 2.1f);
            // Closer together before his nose.
            const int fine = 26;
            float[] turns = Enumerable.Range(-fine, fine * 2 + 1).Select(i => half * Mathf.Sign(i) * Mathf.Pow(Mathf.Abs(i) / (float)fine, 1.5f)).ToArray();
            f.Sheet(plate, (u, v) => { float turn = turns[Mathf.RoundToInt(u)]; return At(turn, Mathf.Lerp(Low(turn), Top(turn), v)); }, new Vector2(0f, fine * 2), new Vector2(0f, 1f), fine * 2, 9, 0.0045f, inside);
            var line = turns.Select(turn => At(turn, Top(turn))).ToList();
            for (int i = 1; i < 5; i++) line.Add(At(half, Mathf.Lerp(Top(half), Low(half), i / 5f)));
            line.AddRange(turns.Reverse().Select(turn => At(turn, Low(turn))));
            for (int i = 1; i < 5; i++) line.Add(At(-half, Mathf.Lerp(Low(-half), Top(-half), i / 5f)));
            f.Sweep(edge, 7, 1f, Vector3.forward, true, line.Select(p => (p, 0.003f, 0.003f)).ToArray());

            foreach (int side in Sides)
            {
                if (look != 5) for (int row = 0; row < 4; row++) for (int i = 0; i < 2 + row % 2; i++) { float turn = side * (14f + i * 7.4f - row % 2 * 3.7f + row * 0.6f), up = -0.04f - row * 0.0128f; f.Lathe(Dark, At(turn, up) - Way(turn) * 0.001f, Way(turn), 8, (0f, 0.003f), (0.0016f, 0.003f)); }
                foreach ((float turn, float up) in new[] { (56f, -0.038f), (50f, -0.074f) }) Bolt(At(side * turn, up), Way(side * turn), 0.0044f);
            }

            // Upright slots before his mouth, like bared teeth.
            if (look == 5) for (int i = 0; i < 8; i++)
            {
                float turn = (i - 3.5f) * 7.2f, foot = -0.092f + 0.0002f * turn * turn / 10f, head = -0.05f;
                f.Sheet(Night, (u, v) => At(turn + u, Mathf.Lerp(foot, head, v)) + Way(turn) * 0.0008f, new Vector2(-1.25f, 1.25f), new Vector2(0f, 1f), 1, 4, 0.001f, inside);
                f.Sweep(edge, 5, 1f, Vector3.forward, true, new[] { (-1.4f, foot), (-1.4f, Mathf.Lerp(foot, head, 0.33f)), (-1.4f, Mathf.Lerp(foot, head, 0.66f)), (-1.4f, head), (1.4f, head), (1.4f, Mathf.Lerp(foot, head, 0.66f)), (1.4f, Mathf.Lerp(foot, head, 0.33f)), (1.4f, foot) }.Select(c => (At(turn + c.Item1, c.Item2), 0.0012f, 0.0012f)).ToArray());
            }

            foreach ((float turn, float up, float wide, float tall, bool bare) in new[] { (-36f, -0.052f, 6f, 0.011f, true), (29f, -0.092f, 7f, 0.006f, false) }) Blot(f, bare ? Worn : Rust, At, turn, up, wide, tall, inside);
        }

        // ---- The kettle hat and mail of the old foot soldier: brow plate, a bar before his nose, mail all round ----

        void KettleAndMail()
        {
            Vector3 Brow(float turn, float up) => Drum(turn, up, 0.0085f + 0.0095f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 2f) * Mathf.InverseLerp(0.053f, 0f, up));
            MailCollar(turn => Mathf.Lerp(-0.0105f, 0.002f, Mathf.InverseLerp(33f, 42f, Mathf.Abs(turn))), -0.146f);
            WindowPlate(f, plate, edge, 97f, turn => Under(turn, 0.053f), Brow, middle);
            f.Band(edge, 0.0145f, 0.0062f, false, 0f, 1, Enumerable.Range(0, 8).Select(i => { float up = Mathf.Lerp(0.046f, -0.044f, i / 7f); return (up > 0.008f ? Brow(0f, up) : Brow(0f, 0.008f) + Vector3.up * (up - 0.008f) + Vector3.forward * 0.004f * Mathf.InverseLerp(0.008f, -0.044f, up), Vector3.forward); }).ToArray());
            f.Turned(edge, Brow(0f, 0.008f) + new Vector3(0f, -0.047f, 0.0065f), new Vector3(0.0225f, 0.0135f, 0.0062f), Quaternion.identity, 0.002f);
            foreach (float up in new[] { 0.037f, 0.021f }) Bolt(Brow(0f, up) + Vector3.forward * 0.006f, Vector3.forward, 0.0038f);
            foreach (int side in Sides) foreach (float turn in new[] { 47f, 66f, 86f }) Bolt(Brow(side * turn, -0.0125f), Way(side * turn), 0.0042f);
        }

        // Mail from his helmet round cheeks, chin and neck.
        void MailCollar(System.Func<float, float> top, float foot) =>
            Mail((turn, up) => Drum(turn, up, (Mathf.Abs(turn) < 90f ? 0.0015f : -0.004f) + 0.0125f * Mathf.InverseLerp(-0.06f, -0.15f, up) + 0.003f * Mathf.Sin(turn * 0.17f + 1f) * Mathf.InverseLerp(-0.03f, -0.12f, up)), 180f, top, turn => foot + 0.022f * Mathf.InverseLerp(60f, 180f, Mathf.Abs(turn)), 1.3f);

        // ---- The English helm of the user's drawing as a visor under the bowler: plain slit, a bar down the middle ----

        void EnglishVisor()
        {
            const float half = 80f;
            Vector3 At(float turn, float up) => Drum(turn, up, 0.0075f + 0.021f * Mathf.Pow(1f - Mathf.Min(1f, Mathf.Abs(turn) / 78f), 1.25f) * Mathf.Pow(Mathf.InverseLerp(0.053f, -0.09f, up), 0.7f));
            float Top(float turn) => Under(turn, 0.053f);
            float Low(float turn) => Mathf.Lerp(-0.122f, -0.036f, Mathf.Pow(Mathf.Abs(turn) / half, 1.1f));
            EyePlate(plate, At, half, Top, Low, 0f, 11.5f, 0.0058f, 6f, 0.0055f, edge, 0.0022f);
            Rim(edge, At, half, Top, Low, 0.004f);
            // Dark inside from the plate to his face, beside his eyes and between them, or the sky is seen through the slits.
            foreach (int side in Sides) f.Sheet(Dark, (u, v) => { float turn = side * Mathf.Lerp(37f, 43f, u); return At(turn, Mathf.Lerp(-0.032f, 0.032f, v)) - Way(turn) * Mathf.Lerp(0.0062f, 0.052f, u); }, new Vector2(0f, 1f), new Vector2(0f, 1f), 1, 1, 0.0012f, middle);
            f.Sheet(Dark, (u, v) => At(0f, Mathf.Lerp(-0.032f, 0.032f, v)) - Vector3.forward * Mathf.Lerp(0.0062f, 0.055f, u), new Vector2(0f, 1f), new Vector2(0f, 1f), 1, 1, 0.0012f, middle + Vector3.right * 0.1f);
            f.Band(edge, 0.0125f, 0.0066f, false, 0f, 1, Enumerable.Range(0, 13).Select(i => (At(0f, Mathf.Lerp(0.032f, -0.12f, i / 12f)), Vector3.forward)).ToArray());
            f.Lathe(edge, At(0f, 0.032f) - Vector3.forward * 0.002f, Vector3.forward, 14, (0f, 0.0084f), (0.0075f, 0.0084f), (0.0095f, 0.0066f));
            Bolt(At(0f, 0.032f) + Vector3.forward * 0.0075f, Vector3.forward, 0.0042f);

            foreach (int side in Sides)
            {
                Vector3 out1 = Way(side * (half - 7f)), pin = At(side * (half - 7f), 0.022f);
                f.Lathe(edge, pin - out1 * 0.002f, out1, 14, (0f, 0.0125f), (0.005f, 0.0125f), (0.007f, 0.011f), (0.0095f, 0.0062f));
                f.Screw(plate, pin + out1 * 0.0068f, out1, 0.0058f, 25f);
                for (int row = 0; row < 5; row++) for (int i = 0; i < 3 - Mathf.Abs(row - 2) / 2; i++) { float turn = side * (24f + (i - (2 - Mathf.Abs(row - 2) / 2) * 0.5f) * 7f + row % 2 * 3.5f), up = -0.026f - row * 0.0118f; f.Lathe(Dark, At(turn, up) - Way(turn) * 0.001f, Way(turn), 8, (0f, 0.0028f), (0.0016f, 0.0028f)); }
            }
        }
    }

    private sealed partial class Facets
    {
        // A sheet of so many cells with some of them cut out: where its corners are, which are open.
        public void Pierce(Color colour, int across, int down, System.Func<int, int, Vector3> at, System.Func<int, int, bool> open, float thick, Vector3 behind)
        {
            var on = new Vector3[across + 1, down + 1];
            for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) on[i, j] = at(i, j);
            Vector3 Out(int i, int j)
            {
                Vector3 way = Vector3.Cross((on[Mathf.Min(i + 1, across), j] - on[Mathf.Max(i - 1, 0), j]) * 1000f, (on[i, Mathf.Min(j + 2, down)] - on[i, Mathf.Max(j - 2, 0)]) * 1000f).normalized;
                return Vector3.Dot(way, on[i, j] - behind) < 0f ? -way : way;
            }

            Vector3 In(int i, int j) => on[i, j] - Out(i, j) * thick;
            if (!plain) FarSheet(colour, colour, across, down, (i, j) => on[i, j], Out);

            for (int i = 0; i < across; i++)
            for (int j = 0; j < down; j++)
            {
                Vector3 a = on[i, j], b = on[i + 1, j], c = on[i + 1, j + 1], d = on[i, j + 1], out1 = Out(i, j), centre = (a + b + c + d) * 0.25f;
                if ((a - d).sqrMagnitude < 1e-9f && (b - c).sqrMagnitude < 1e-9f) continue;

                if (open(i, j))
                {
                    // From afar a dark spot; the sides of the hole.
                    if (!plain) Afar.Face(Dark, out1, a + out1 * 0.0025f, b + out1 * 0.0025f, c + out1 * 0.0025f, d + out1 * 0.0025f);
                    if (!open(i - 1, j)) Face(Rubbed(colour), centre - (a + d) * 0.5f, a, d, In(i, j + 1), In(i, j));
                    if (!open(i + 1, j)) Face(Rubbed(colour), centre - (b + c) * 0.5f, b, c, In(i + 1, j + 1), In(i + 1, j));
                    if (!open(i, j - 1)) Face(colour, centre - (a + b) * 0.5f, a, b, In(i + 1, j), In(i, j));
                    if (!open(i, j + 1)) Face(Rubbed(colour), centre - (c + d) * 0.5f, d, c, In(i + 1, j + 1), In(i, j + 1));
                    continue;
                }

                Face(colour, out1, a, b, c, d);
                Face(colour, -out1, In(i, j), In(i + 1, j), In(i + 1, j + 1), In(i, j + 1));
            }
        }
    }

    // sentry-masks.png: the German's six by number across (straight ahead, from half ahead, from the side, whole); with SIDE=Allied
    // the British ones.
    public static void SentryMasksFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Sentry's masks]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(34f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        (Vector3 from, Vector3 at)[] views = { (new Vector3(0f, 1.6f, 0.82f), new Vector3(0f, 1.63f, 0.05f)), (new Vector3(0.36f, 1.64f, 0.76f), new Vector3(0.02f, 1.6f, 0.05f)), (new Vector3(0.98f, 1.66f, 0.2f), new Vector3(0f, 1.61f, 0.13f)), (new Vector3(1.1f, 1.5f, 3.1f), Vector3.up) };
        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[TrenchMasks.Length * views.Length];

        foreach (int s in new[] { System.Environment.GetEnvironmentVariable("SIDE") == "Allied" ? 0 : 1 })
        {
            bool allied = s == 0;
            string body = allied ? AlliedSoldier : CentralSoldier;
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            SoldierKit.Item[] before = kit.sides[s].elites, own = before.Where(e => e.elite == EliteKind.Sentry && e.name != "Closed Helmet" && e.name != "Trench Mask" && e.name != "Sentry Cap" && e.name != "Spike Sentry").ToArray();
            Object.DestroyImmediate(Soldier.Spawn(body, controller, avatar, log).root);
            GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(body));
            rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(k => k.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            var b = new Figure(rest, animator, kit.sides[s], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);
            (Color dark, Color darkEdge) = SentrySteel(allied);

            Facets hat = SentryHat(b, dark, darkEdge, allied);
            int bare = b.Layers;

            SoldierKit.Item Shown(string name, Facets piece, Transform on, SoldierKit.Place place)
            {
                GameObject shown = piece.In(on.worldToLocalMatrix).Show(name);
                shown.transform.position = Vector3.down * 500f;
                return new SoldierKit.Item { name = name, prefab = shown, elite = EliteKind.Sentry, bone = HumanBodyBones.Head, place = place };
            }

            Facets Spiked(Facets on) { (Vector3 at, Vector3 up) = CrownOf(b, on); return Spike(at, up, false, SpikeSizes[EliteKind.Sentry]); }

            var looks = (allied ? TrenchMasks : Glares).Select((name, n) =>
            {
                if (!allied) { b.Undress(bare); hat = SentryHat(b, dark, darkEdge, false, n); }
                b.PutOnFace(kit.sides[s]);
                Facets shape = TrenchMask(b, dark, darkEdge, allied, n);
                b.Undress(bare);
                log.AppendFormat("  {0} {1} {2}: {3} triangles, afar {4}\n", allied ? "Allied" : "Central", n + 1, name, shape.Triangles, shape.FromAfar().Triangles);
                return own.Concat(new[] { Shown("Closed Helmet", hat, b.helmet, SoldierKit.Place.ForHelmet), Shown("Trench Mask", shape, b.head, SoldierKit.Place.OverFace), SentryCap(b, kit.sides[s].hat) }).Concat(allied ? new SoldierKit.Item[0] : new[] { Shown("Spike Sentry", Spiked(hat), b.helmet, SoldierKit.Place.OnHelmet) }).ToArray();
            }).ToArray();
            b.Undress(0);
            Object.DestroyImmediate(rest);

            for (int view = 0; view < views.Length; view++)
            for (int n = 0; n < TrenchMasks.Length; n++)
            {
                kit.sides[s].elites = looks[n];
                Soldier man = Soldier.Spawn(body, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Support, 11, true), man.driver);
                SoldierKit.FitMask(man.root, helmet, team, man.root, () => false);
                SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.Sentry, man.driver);
                foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
                Vector3 at = new Vector3(n * 40f + view * 11f, 0f, s * 600f + view * 200f + n * 30f), from = views[view].from, aim = views[view].at;
                shots[view * TrenchMasks.Length + n] = (() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, WeaponVisuals.HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + aim));
            }

            kit.sides[s].elites = before;
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "sentry-masks", TrenchMasks.Length, shots);
        Sheet("Builds/soldier-shots", "sentry-masks", TrenchMasks.Length, shots);
        Debug.Log(log.ToString());
        Finished();
    }
}
