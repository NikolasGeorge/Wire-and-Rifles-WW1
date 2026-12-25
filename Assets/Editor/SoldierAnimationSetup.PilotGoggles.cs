using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// The elite medics' goggles (the user's wish): a pilot's of the time, so that they are not
// the Raider's round ones: wide glasses that go round the temples, each of two panes, in
// brass, on a leather cup with fur along the skin and a woven strap. Lenses by side (LensOf).
public static partial class SoldierAnimationSetup
{
    private static readonly Color GoggleFur = new Color(0.47f, 0.385f, 0.272f), GoggleStrap = new Color(0.205f, 0.186f, 0.158f), GoggleHide = new Color(0.272f, 0.168f, 0.106f);

    // What the medic's face looks like: over his eyes with the cloth up he was too
    // intimidating for one who comes to help (the user: "more of a friendly look for medic"). medic-faces.png shows them by
    // number. The worn cross is from a photograph he sent, the short visor over his eyes from another (Cruise's).
    private const int MedicFace = 6;

    private static readonly string[] MedicFaces = { "Goggles up, open face", "Clear goggles, open face", "Goggles round neck", "Goggles up, cloth up", "Visor pushed up", "Visor pushed up, worn cross", "Cruise visor" };

    // hat: what the goggles are pushed up on; null = the helmet he has.
    private static List<(string name, Facets shape, SoldierKit.Place place)> MedicFaceWear(Figure b, int number, Color cloth, Color fold, bool allied, Facets hat)
    {
        var all = new List<(string, Facets, SoldierKit.Place)>();
        int before = b.Layers;
        var goggles = new Facets();

        if (number > 3)
        {
            all.Add(("Medic Scarf", FaceCloth(b, cloth, fold, false), SoldierKit.Place.OnBone));
            // Every elite but the Officer has his face covered (the user), the Medic with a surgeon's mask.
            if (number == 6) all.Add(("Surgical Mask", SurgicalMask(b), SoldierKit.Place.OverMouth));
            if (hat != null) b.PutOn(hat); else b.PutOnHelmet();
            all.Add(("Pierced Visor", number == 6 ? CruiseVisor(b, allied) : PiercedVisor(b, allied, number == 5), number == 6 ? SoldierKit.Place.OnBrim : SoldierKit.Place.OnHelmet));
            b.Undress(before);
            return all;
        }

        if (number == 3) all.Add(("Mouth Cloth", FaceCloth(b, cloth, fold, false, true), SoldierKit.Place.OverMouth));
        else all.Add(("Medic Scarf", FaceCloth(b, cloth, fold, false), SoldierKit.Place.OnBone));

        if (number == 1) PilotGoggles(goggles, b, allied ? ClearGlass : ClearRed, b.eyeY + 0.0015f, false);
        else if (number == 2)
        {
            b.PutOn(all[0].Item2);
            PilotGoggles(goggles, b, LensOf(allied), b.eyeY - 0.139f, true);
        }
        else
        {
            // On the hat he wears, not on the steel helmet that is hidden for it.
            if (hat != null) b.PutOn(hat); else b.PutOnHelmet();
            // On the bowler smaller (they looked too big there), and down on the brim, leaning back against the crown, the
            // strap round its foot: after a photograph of his own helmet and goggles (the user).
            if (allied) PilotGoggles(goggles, b, LensOf(true), b.eyeY + 0.0728f, true, 0.75f, 34f, b.eyeY + 0.0668f);
            else PilotGoggles(goggles, b, LensOf(false), b.eyeY + 0.083f, true);
        }

        b.Undress(before);
        all.Add(("Pilot Goggles", goggles, number == 1 ? SoldierKit.Place.OverMouth : number == 2 ? SoldierKit.Place.OnBone : SoldierKit.Place.OnHelmet));
        return all;
    }

    // A plate full of holes strapped before the rim of his helmet, after a photograph of a German one (the user's wish): solid
    // at its top and sides, held by a strap. Pushed up on his helmet, his face free: over it he looked anything but friendly (the
    // user wants the medic friendly). b has his helmet on. cross: a worn one painted on the helmet, as in the photograph.
    private static Facets PiercedVisor(Figure b, bool allied, bool cross)
    {
        var whole = new Facets();
        var f = new Facets();
        Color iron = allied ? new Color(0.232f, 0.205f, 0.17f) : new Color(0.198f, 0.193f, 0.182f), rim = allied ? new Color(0.315f, 0.285f, 0.24f) : new Color(0.285f, 0.284f, 0.272f);
        const float half = 47f, solid = 11f;
        var middle = new Vector3(0f, b.eyeY, b.headZ);

        // Where the rim is: how high and how far out in front.
        float edge = 0f, high = 0f;
        for (float up = 0.02f; up < 0.09f; up += 0.002f) { float r = b.Reach(middle + Vector3.up * up, Vector3.forward, 0.06f, 0.2f); if (r > edge + 0.0005f) { edge = r; high = up; } }
        System.Func<float, float, float> brim = Even(16, 1, (u, v) => Enumerable.Range(-5, 11).Max(i => b.Reach(middle + Vector3.up * (high + i * 0.003f), Way(u * half), 0.06f, 0.2f)), true, false, 2);
        System.Func<float, float> size = HeadSize(b, 0.024f);
        // Half as long as the one in the photograph (the user's wish).
        const float chin = -0.072f;
        float top = high + 0.026f, foot = Mathf.Lerp(high, chin, 0.5f);

        // It leans in from the rim to his chin.
        Vector3 At(float turn, float up)
        {
            float t = Mathf.InverseLerp(high, chin, up), at = brim(turn / half, 0f) - 0.0045f;
            return middle + Vector3.up * up + Way(turn) * (Mathf.Lerp(at, Mathf.Min(at, size(0f) + 0.012f), Mathf.Pow(t, 1.25f)) - 0.006f * Mathf.InverseLerp(high, top, up));
        }

        // Holes in rows, a strip left at the sides, the top and the foot.
        var turns = new List<float> { -half };
        const int across = 17, down = 5;
        float cell = 2f * (half - solid) / (across * 1.72f - 0.72f), row = 0.0092f, gate = foot + 0.0065f;
        for (int i = 0; i < across; i++) { float a = -(half - solid) + i * cell * 1.72f; turns.Add(a); turns.Add(a + cell); }
        turns.Add(half);
        var ups = new List<float> { top, high + 0.004f };
        for (int i = down - 1; i >= 0; i--) { ups.Add(gate + i * row + 0.0052f); ups.Add(gate + i * row); }
        ups.Add(foot);
        float Foot(float turn) => 0.012f * Mathf.Pow(Mathf.Abs(turn) / half, 3f);
        f.Pierce(iron, turns.Count - 1, ups.Count - 1, (i, j) => At(turns[i], ups[j] + Foot(turns[i]) * Mathf.InverseLerp(high, foot, ups[j])), (i, j) => i > 0 && i < turns.Count - 2 && i % 2 == 1 && j > 1 && j < ups.Count - 2 && j % 2 == 0, 0.0034f, middle);

        var line = new List<Vector3>();
        for (int i = 0; i <= 18; i++) line.Add(At(-half + i * half / 9f, top));
        for (int i = 1; i < 6; i++) line.Add(At(half, Mathf.Lerp(top, foot + 0.012f, i / 6f)));
        for (int i = 18; i >= 0; i--) { float turn = -half + i * half / 9f; line.Add(At(turn, foot + Foot(turn))); }
        for (int i = 1; i < 6; i++) line.Add(At(-half, Mathf.Lerp(foot + 0.012f, top, i / 6f)));
        f.Sweep(rim, 6, 1f, Vector3.forward, true, line.Select(p => (p, 0.0026f, 0.0026f)).ToArray());

        System.Func<float, float, Vector3> face = At;
        foreach ((float turn, float up, float wide, float tall) in new[] { (-41f, 0.02f, 3.6f, 0.011f), (8f, high + 0.016f, 9f, 0.005f), (-24f, high + 0.013f, 6f, 0.004f), (41.5f, 0.012f, 3f, 0.009f) }) Blot(f, Rust, face, turn, up, wide, tall, middle);
        foreach (int side in Sides)
        {
            foreach (float up in new[] { top - 0.0075f, high - 0.012f, foot + 0.013f }) f.Rivet(rim, At(side * (half - 4.5f), up), Way(side * half), 0.0042f);

            // Two hooks at its upper edge.
            f.Band(rim, 0.0105f, 0.003f, false, 0f, 1, new[] { (At(side * 20f, high - 0.004f), Way(side * 20f)), (At(side * 20f, high + 0.008f), Way(side * 20f)), (At(side * 20f, top + 0.0015f), Way(side * 20f)), (At(side * 20f, top + 0.0015f) - Way(side * 20f) * 0.007f, Vector3.up) });
        }

        // Up over the rim, leaning back against the crown.
        Vector3 hinge = middle + new Vector3(0f, high + 0.0145f, brim(0.9f, 0f) * Mathf.Cos(half * Mathf.Deg2Rad) + 0.004f);
        whole.Join(f.In(Matrix4x4.TRS(hinge + new Vector3(0f, 0.001f, allied ? 0.004f : 0.012f), Quaternion.Euler(allied ? -121f : -114f, 0f, 0f), Vector3.one) * Matrix4x4.Translate(-hinge)));
        f = whole;
        Vector3 Pin(int side) => hinge + Vector3.right * side * brim(0.9f, 0f) * Mathf.Sin(half * Mathf.Deg2Rad) * 0.985f + new Vector3(0f, 0.002f, allied ? 0.004f : 0.01f);

        // The strap from side to side round his helmet, a buckle at the left, its loose end.
        var strap = new List<(Vector3, Vector3)>();
        for (int i = 0; i <= 30; i++)
        {
            float turn = half - 4f + i * (360f - 2f * (half - 4f)) / 30f, back = Mathf.Sin(i / 30f * Mathf.PI), up = high + (allied ? 0.0175f + 0.012f * Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)) : Mathf.Lerp(0.016f, 0.004f, back)), end = Mathf.Min(i, 30 - i);
            Vector3 way = Way(turn), axis = middle + Vector3.up * up;
            float lies = b.Reach(axis, way, 0.06f, 0.2f) + 0.0015f;
            strap.Add((Vector3.Lerp(Pin(i < 15 ? 1 : -1), axis + way * lies, Mathf.SmoothStep(0f, 1f, end / 3f)), way));
        }

        f.Band(Leather, 0.0185f, 0.0036f, false, 0f, 1, strap.ToArray());
        foreach (int side in Sides) f.Lathe(rim, Pin(side) - Vector3.right * side * 0.002f, Vector3.right * side, 12, (0f, 0.0088f), (0.0052f, 0.0088f), (0.0068f, 0.0068f), (0.0082f, 0.004f));
        (Vector3 on, Vector3 out1) = strap[24];
        Vector3 along = (strap[25].Item1 - strap[23].Item1).normalized;
        f.Turned(OldBrass, on + out1 * 0.0045f, new Vector3(0.0045f, 0.0245f, 0.0185f), Quaternion.LookRotation(along, Vector3.Cross(along, out1)), 0.0014f);

        if (cross) WornCross(f, b, allied);
        return f;
    }

    // A red cross on a white round at either side of his helmet, small and worn.
    private static void WornCross(Facets f, Figure b, bool allied)
    {
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        foreach (Color paint in new[] { Linen, Dried }) Cloths.Add(paint);
        float at = allied ? 0.098f : 0.074f, round = allied ? 0.0225f : 0.0275f;
        foreach (int side in Sides)
        {
            Vector3 On(float x, float y)
            {
                Vector3 from = middle + Vector3.up * (at + y), way = Way(side * (84f + x / 0.1f * Mathf.Rad2Deg));
                return from + way * (b.Reach(from, way, 0.03f, 0.2f) + 0.0008f);
            }

            f.Sheet(LinenDark, (a, r) => On(Mathf.Sin(a) * r * round * (1f + 0.03f * Mathf.Sin(a * 5f)), Mathf.Cos(a) * r * round), new Vector2(0f, Mathf.PI * 2f), new Vector2(0.03f, 1f), 24, 3, 0.001f, middle + Vector3.up * at);
            foreach ((float wide, float tall) in new[] { (0.25f, 0.78f), (0.78f, 0.25f) }) f.Sheet(Dried, (u, v) => On(u * wide * round, v * tall * round), new Vector2(-1f, 1f), new Vector2(-1f, 1f), 4, 4, 0.001f, middle + Vector3.up * at, wide > tall ? 0.0011f : 0.0009f);
        }
    }

    private static readonly Color Gauze = new Color(0.66f, 0.645f, 0.595f), GauzeSeam = new Color(0.535f, 0.515f, 0.46f), GauzeTape = new Color(0.6f, 0.58f, 0.525f);

    // A surgeon's mask of the time: gauze in three pleats from the bridge of his nose to under his chin, a sewn edge, and
    // a thin loop round each ear.
    private static Facets SurgicalMask(Figure b)
    {
        var f = new Facets();
        const float half = 57f, pleats = 3f;
        System.Func<float, float, Vector3> skin = FaceOf(b, 70f, -0.13f, 0f, 0f, 3);
        var inside = new Vector3(0f, b.eyeY - 0.06f, b.headZ);
        float C(float turn) => Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad));
        float Top(float turn) => -0.0195f - 0.0165f * Mathf.Pow(Mathf.Abs(turn) / half, 1.3f);
        float Low(float turn) => -0.107f + 0.024f * Mathf.Pow(Mathf.Abs(turn) / half, 1.6f);

        // v: 0 = its foot, 1 = its top. Each pleat falls over the next.
        Vector3 At(float turn, float v)
        {
            float up = Mathf.Lerp(Low(turn), Top(turn), v), fold = Mathf.Repeat((1f - v) * (pleats + 0.6f) - 0.3f, 1f), edge = Mathf.InverseLerp(0f, 0.1f, v) * Mathf.InverseLerp(1f, 0.9f, v);
            float nose = 0.0165f * Mathf.Pow(C(turn), 6f) * Mathf.InverseLerp(0.15f, 0.7f, v) + 0.006f * Mathf.Pow(C(turn), 2f);
            return skin(turn, up) + Way(turn) * (0.0055f + nose + 0.0046f * Mathf.Pow(fold, 1.4f) * edge * Mathf.Lerp(0.55f, 1f, C(turn * 1.4f)));
        }

        f.Sheet(Gauze, (u, v) => At(u * half, v), new Vector2(-1f, 1f), new Vector2(0f, 1f), 22, 22, 0.0022f, inside);
        // The shade under each pleat.
        for (int i = 0; i < 3; i++) { float v = 1f - (1.3f + i) / (pleats + 0.6f); f.Sweep(GauzeSeam, 4, 0.8f, Vector3.forward, false, Enumerable.Range(-9, 19).Select(n => (At(n / 9f * (half - 2f), v - 0.012f) + Way(n / 9f * half) * 0.0004f, 0.0011f, 0.0011f)).ToArray()); }

        var hem = new List<Vector3>();
        for (int i = -11; i <= 11; i++) hem.Add(At(i * half / 11f, 1f));
        for (int i = 1; i < 6; i++) hem.Add(At(half, 1f - i / 6f));
        for (int i = 11; i >= -11; i--) hem.Add(At(i * half / 11f, 0f));
        for (int i = 1; i < 6; i++) hem.Add(At(-half, i / 6f));
        f.Sweep(GauzeSeam, 6, 1f, Vector3.forward, true, hem.Select(p => (p, 0.0019f, 0.0019f)).ToArray());

        // From its upper corner over the ear, down behind it and back to the lower corner (the user, after a photograph).
        (float turn, float up)[] ear = { (93f, 0.031f), (98f, 0.039f), (104f, 0.0375f), (110f, 0.028f), (115f, 0.013f), (117f, -0.002f), (115f, -0.015f), (111f, -0.027f), (105.5f, -0.037f), (99f, -0.042f), (92f, -0.0465f) };
        foreach (int side in Sides)
        {
            Vector3 On(float turn, float up) { Vector3 way = Way(side * turn), middle = new Vector3(0f, b.eyeY + up, b.headZ); return middle + way * (b.Reach(middle, way, 0.05f, 0.1f) + 0.0026f); }
            Vector3 high = At(side * (half - 1f), 0.96f), low = At(side * (half - 1f), 0.04f);
            var cord = new List<Vector3> { high };
            for (int i = 1; i < 6; i++) cord.Add(On(Mathf.Lerp(half, ear[0].turn, i / 6f), Mathf.Lerp(high.y - b.eyeY, ear[0].up, i / 6f)));
            cord.AddRange(ear.Select(e => On(e.turn, e.up)));
            for (int i = 1; i < 6; i++) cord.Add(On(Mathf.Lerp(ear[ear.Length - 1].turn, half, i / 6f), Mathf.Lerp(ear[ear.Length - 1].up, low.y - b.eyeY, i / 6f)));
            cord.Add(low);
            f.Sweep(Gauze, 6, 1f, Vector3.up, false, cord.Select(p => (p, 0.0036f, 0.0036f)).ToArray());
            foreach (Vector3 end in new[] { high, low }) f.Ball(GauzeSeam, end, 0.0031f, 7, 5, 0.8f);
        }

        return f;
    }

    // Captain Cruise's visor, after a photograph of one (the user's wish): two panes of steel full of holes under the rim of
    // his helmet, no longer than his eyes, a bridge riveted between them, hung in two clips. His mouth and chin stay free. b
    // has his helmet on.
    private static Facets CruiseVisor(Figure b, bool allied)
    {
        var f = new Facets();
        Color iron = allied ? new Color(0.262f, 0.226f, 0.18f) : new Color(0.212f, 0.206f, 0.194f), rim = allied ? new Color(0.35f, 0.312f, 0.258f) : new Color(0.3f, 0.298f, 0.284f), canvas = new Color(0.425f, 0.372f, 0.272f);
        float half = allied ? 63f : 52f;
        var middle = new Vector3(0f, b.eyeY, b.headZ);
        float edge = 0f, high = 0f;
        for (float up = 0.02f; up < 0.09f; up += 0.002f) { float r = b.Reach(middle + Vector3.up * up, Vector3.forward, 0.06f, 0.2f); if (r > edge + 0.0005f) { edge = r; high = up; } }
        System.Func<float, float, float> brim = Even(20, 1, (u, v) => Enumerable.Range(-5, 12).Max(i => b.Reach(middle + Vector3.up * (high + i * 0.003f), Way(u * 80f), 0.06f, 0.2f)), true, false, 2);
        const float low = -0.0175f;
        System.Func<float, float, float> face = Even(20, 1, (u, v) => b.Reach(middle + Vector3.up * low, Way(u * 80f), 0.05f, 0.16f), true, false, 2);

        float Top(float turn) => high - 0.002f + (allied ? 0.0062f * Mathf.Pow(Mathf.Sin(turn * Mathf.Deg2Rad), 2f) : 0f);
        float Foot(float turn) => Mathf.Lerp(low, Top(turn) - 0.017f, Mathf.Pow(Mathf.Abs(turn) / half, 3.4f));

        // From under the rim in towards his cheeks; v from the top (0) to the foot (1).
        Vector3 At(float turn, float v, float off = 0f)
        {
            float over = brim(turn / 80f, 0f) - 0.0085f, under = Mathf.Min(over, face(turn / 80f, 0f) + 0.0125f);
            return middle + Vector3.up * Mathf.Lerp(Top(turn), Foot(turn), v) + Way(turn) * (Mathf.Lerp(over, under, 0.62f * Mathf.Pow(v, 1.3f)) + off);
        }

        // Each pane's holes stay inside a round window.
        const float from = 6.5f;
        float till = half - 8f;
        const int across = 13, down = 7;
        const float share = 1.62f;
        float cell = (till - from) / (across * share - (share - 1f)), row = 0.8f / (down * share - (share - 1f));
        var turns = new List<float> { -half };
        for (int i = across - 1; i >= 0; i--) { float a = from + i * cell * share; turns.Add(-(a + cell)); turns.Add(-a); }
        turns.Add(0f);
        for (int i = 0; i < across; i++) { float a = from + i * cell * share; turns.Add(a); turns.Add(a + cell); }
        turns.Add(half);
        var ups = new List<float> { 0f };
        for (int i = 0; i < down; i++) { float a = 0.09f + i * row * share; ups.Add(a); ups.Add(a + row); }
        ups.Add(1f);

        bool Hole(int i, int j)
        {
            if (i < 1 || j < 1 || i >= turns.Count - 2 || j >= ups.Count - 2 || j % 2 == 0) return false;
            float turn = (turns[i] + turns[i + 1]) * 0.5f, v = (ups[j] + ups[j + 1]) * 0.5f;
            if (turns[i + 1] - turns[i] > cell * 1.01f || turns[i + 1] - turns[i] < cell * 0.99f || turn > 0f == (i % 2 == 1)) return false;
            float x = (Mathf.Abs(turn) - (from + till) * 0.5f) / ((till - from) * 0.5f), y = (v - 0.49f) / 0.43f;
            return Mathf.Pow(Mathf.Abs(x), 3.2f) + Mathf.Pow(Mathf.Abs(y), 3.2f) < 1.12f;
        }

        f.Pierce(iron, turns.Count - 1, ups.Count - 1, (i, j) => At(turns[i], ups[j]), Hole, 0.0026f, middle);

        // Its edge rolled over, and a strip along the foot, soldered on in places.
        var line = new List<Vector3>();
        for (int i = 0; i <= 24; i++) line.Add(At(-half + i * half / 12f, 0f));
        for (int i = 1; i < 4; i++) line.Add(At(half, i / 4f));
        for (int i = 24; i >= 0; i--) line.Add(At(-half + i * half / 12f, 1f));
        for (int i = 3; i > 0; i--) line.Add(At(-half, i / 4f));
        f.Sweep(rim, 7, 1f, Vector3.up, true, line.Select(p => (p, 0.0027f, 0.0027f)).ToArray());
        f.Sheet(rim, (u, v) => At(u * (half - 1f), Mathf.Lerp(0.885f, 0.99f, v), 0.0014f), new Vector2(-1f, 1f), new Vector2(0f, 1f), 28, 1, 0.0024f, middle);
        foreach (float turn in new[] { -43f, -34f, -25f, -16f, 17f, 27f, 36f, 45f }) if (Mathf.Abs(turn) < half - 6f) Blot(f, turn % 2 == 0 ? iron : OldBrass, (a, up) => At(a, up, 0.0026f), turn, 0.935f, 1.7f, 0.036f, middle);
        foreach ((float turn, float v, float wide, float tall) in new[] { (-half + 4.5f, 0.45f, 2.6f, 0.2f), (half - 4f, 0.3f, 2.4f, 0.16f), (13f, 0.045f, 7f, 0.035f), (-29f, 0.045f, 5f, 0.03f) }) Blot(f, Rust, (a, up) => At(a, up), turn, v, wide, tall, middle);

        // The bridge over his nose: a strip from the rim down, on it a plate with a lip, three rivets.
        Vector3 Ahead(float v) => Vector3.Cross(At(0f, Mathf.Min(1f, v + 0.1f)) - At(0f, Mathf.Max(0f, v - 0.1f)), Vector3.right).normalized is Vector3 n && n.z < 0f ? -n : Vector3.Cross(At(0f, Mathf.Min(1f, v + 0.1f)) - At(0f, Mathf.Max(0f, v - 0.1f)), Vector3.right).normalized;
        f.Band(rim, 0.0125f, 0.0028f, false, 0f, 1, new[] { 0.01f, 0.3f, 0.6f }.Select(v => (At(0f, v, 0.0022f), Ahead(v))).ToArray());
        f.Band(rim, 0.0215f, 0.0034f, false, 0f, 1, new[] { 0.52f, 0.76f, 1f }.Select(v => (At(0f, v, 0.0048f), Ahead(v))).ToArray());
        f.Band(iron, 0.0155f, 0.003f, false, 0f, 1, new[] { 0.47f, 0.66f }.Select(v => (At(0f, v, 0.0072f), Ahead(v))).ToArray());
        f.Turned(rim, At(0f, 1.02f, 0.0078f), new Vector3(0.0305f, 0.0078f, 0.0105f), Quaternion.LookRotation(Ahead(1f)), 0.0018f);
        foreach ((float x, float v) in new[] { (0f, 0.565f), (-0.0062f, 0.83f), (0.0062f, 0.83f) }) f.Rivet(OldBrass, At(0f, v, x == 0f ? 0.0088f : 0.0066f) + Vector3.right * x, Ahead(v), 0.0036f);

        // The clips it hangs in, over the edge of the brim.
        foreach (int side in Sides)
        {
            float turn = side * (half - 3f), out1 = brim(turn / 80f, 0f);
            Vector3 way = Way(turn), hang = middle + way * (out1 - 0.004f) + Vector3.up * (Top(turn) + (allied ? 0.004f : 0f));
            Quaternion facing = Quaternion.LookRotation(way);
            if (allied)
            {
                f.Turned(iron, hang + Vector3.up * 0.0035f, new Vector3(0.0165f, 0.0125f, 0.0175f), facing, 0.0024f);
                f.Turned(rim, hang + Vector3.up * 0.0108f - way * 0.004f, new Vector3(0.0125f, 0.0034f, 0.019f), facing, 0.0012f);
            }

            f.Lathe(rim, hang + Vector3.down * 0.0075f - way * 0.002f, way, 12, (0f, 0.0056f), (0.0075f, 0.0056f), (0.0088f, 0.0044f), (0.0092f, 0.002f));

            // Canvas under his chin; the Germans' helmet has its own.
            if (!allied) continue;
            var strap = new List<(Vector3, Vector3)>();
            for (int i = 0; i <= 12; i++)
            {
                float t = i / 12f, a = side * Mathf.Lerp(80f, 0f, Mathf.Pow(t, 0.8f)), up = Mathf.Lerp(0.03f, -0.1f, Mathf.Sin(t * Mathf.PI * 0.5f));
                Vector3 axis = middle + Vector3.up * up;
                strap.Add((axis + Way(a) * (b.Reach(axis, Way(a), 0.03f, 0.16f) + 0.0022f), Way(a)));
            }
            f.Band(canvas, 0.0145f, 0.0026f, false, 0f, 1, strap.ToArray());
            if (side < 0) f.Turned(Iron, strap[5].Item1 + strap[5].Item2 * 0.003f, new Vector3(0.0038f, 0.0195f, 0.0145f), Quaternion.LookRotation((strap[6].Item1 - strap[4].Item1).normalized, Vector3.Cross(strap[6].Item1 - strap[4].Item1, strap[5].Item2)), 0.0012f);
        }

        WornCross(f, b, allied);
        return f;
    }

    // level: how high they sit; fitted: laid on what is there, not hollow before his eyes. lean: only their upper edge
    // touches the crown and the lower one stands out so many degrees; strapAt: how high the strap lies then.
    private static void PilotGoggles(Facets f, Figure b, Color lens, float level, bool fitted, float size = 1f, float lean = 0f, float strapAt = 0f)
    {
        float cos = Mathf.Cos(lean * Mathf.Deg2Rad), sin = Mathf.Sin(lean * Mathf.Deg2Rad), top = 0.026f * size;
        foreach (Color cloth in new[] { GoggleFur, GoggleStrap }) Cloths.Add(cloth);
        const float wide = 80f;
        float half = (fitted ? 17.5f : 21f) * size, inner = (fitted ? 4.6f : 5.5f) * size;
        var axis = new Vector3(0f, 0f, b.headZ);
        System.Func<float, float, float> far = Even(20, 6, (u, v) => b.Reach(axis + Vector3.up * (level + (lean > 0f ? top * Mathf.Lerp(0.5f, 0.85f, v) : fitted ? Mathf.Lerp(-0.028f, 0.028f, v) * size : Mathf.Lerp(-0.012f, 0.022f, v))), Way(u * wide), 0.06f, fitted ? 0.17f : 0.13f), true, false, 3);
        float Round(float turn, float up = 0f) => lean > 0f ? far(Mathf.Clamp(turn / wide, -1f, 1f), 1f) + 0.0125f * size * cos + (top - up) * sin : far(Mathf.Clamp(turn / wide, -1f, 1f), fitted ? Mathf.InverseLerp(-0.028f, 0.028f, up / size) : 0.5f) + 0.0125f * size;

        // Round him, up along the glass, off it.
        Vector3 Set(float turn, float up, float off) => axis + Way(turn) * (Round(turn, up) + off * size * cos) + Vector3.up * (level + up * cos + off * size * sin);

        foreach (int side in Sides)
        {
            // By angle round the glass (0 = out at the temple, 90 = up), part of the way out, metres off.
            Vector3 At(float a, float part, float off)
            {
                float x = Mathf.Cos(a), y = Mathf.Sin(a);
                x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.74f);
                y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 0.78f);
                float tall = size * (y > 0f ? 0.0205f - 0.002f * x : 0.0205f + 0.003f * x), turn = side * (inner + half + x * part * half);
                return Set(turn, y * tall * part, off);
            }

            Vector3 middle = axis + Way(side * (inner + half)) * 0.05f + Vector3.up * level;
            const float round = Mathf.PI * 2f;
            f.Sheet(GoggleHide, (u, v) => At(u * round, Mathf.Lerp(1.24f, 0.97f, v), Mathf.Lerp(-0.0115f, 0.0015f, Mathf.Pow(v, 0.6f))), new Vector2(0f, 1f), new Vector2(0f, 1f), 30, 4, 0.0025f, middle);
            f.Sweep(GoggleFur, 6, 1f, Way(side * (inner + half)), true, Enumerable.Range(0, 44).Select(i => (At(i / 44f * round, 1.27f + 0.03f * Mathf.Sin(i * 2.6f), -0.0085f), size * (0.0042f + 0.0011f * Mathf.Sin(i * 1.9f)), size * (0.0046f + 0.0012f * Mathf.Cos(i * 2.3f)))).ToArray());
            f.Sweep(OldBrass, 7, 1f, Way(side * (inner + half)), true, Enumerable.Range(0, 32).Select(i => (At(i / 32f * round, 0.98f, 0.0028f), 0.0028f * size, 0.0036f * size)).ToArray());
            f.Sheet(lens, (u, v) => At(u * round, v, 0.0034f + 0.0026f * (1f - v * v)), new Vector2(0f, 1f), new Vector2(0.01f, 0.96f), 28, 5, 0.0012f, middle);

            // Where the two panes meet, and the screws that hold them.
            Vector3 Seam(float t) => At(Mathf.Lerp(52f, -52f, t) * Mathf.Deg2Rad, Mathf.Lerp(0.97f, 0.62f, Mathf.Sin(t * Mathf.PI)), 0.0058f);
            f.Sweep(OldBrass, 5, 1f, Way(side * 38f), false, Enumerable.Range(0, 6).Select(i => (Seam(i / 5f), 0.0013f * size, 0.0016f * size)).ToArray());
            foreach (float a in new[] { 90f, -90f, 180f }) { Vector3 p = At(a * Mathf.Deg2Rad, 0.98f, 0.0052f); f.Rivet(OldBrass, p, Way(side * (inner + half)), 0.0026f * size); }

            // The strap's buckle at the temple.
            float outer = side * (inner + half * 2f + 6f * size);
            f.Turned(OldBrass, Set(outer, 0.001f, -0.0045f), new Vector3(0.011f, 0.0235f, 0.0045f) * size, Quaternion.LookRotation(Way(outer) * cos + Vector3.up * sin), 0.0014f);
        }

        // Over the nose: leather, and a hinge of brass.
        Vector3 Nose(float t, float up, float off) { float turn = Mathf.Lerp(-inner - 2.5f * size, inner + 2.5f * size, t); return Set(turn, up * size, off); }
        f.Sheet(GoggleHide, (u, v) => Nose(u, Mathf.Lerp(-0.003f, 0.0135f, v), -0.003f), new Vector2(0f, 1f), new Vector2(0f, 1f), 6, 2, 0.004f, axis + Vector3.up * level);
        foreach (float up in new[] { 0.0015f, 0.0095f }) f.Sweep(OldBrass, 6, 1f, Vector3.forward, false, Enumerable.Range(0, 5).Select(i => (Nose(i / 4f, up, 0.0022f), 0.0018f * size, 0.0018f * size)).ToArray());
        f.Lathe(OldBrass, Nose(0.5f, -0.0015f, 0.0032f), Vector3.up, 10, (0f, 0.0026f * size), (0.0008f * size, 0.003f * size), (0.0132f * size, 0.003f * size), (0.014f * size, 0.0026f * size));

        // Woven, up a little behind his head.
        float from = inner + half * 2f + 7f * size;

        if (lean > 0f)
        {
            // From the buckle in to the foot of the crown, and round it.
            f.Band(GoggleStrap, 0.0215f * size, 0.003f, false, 0.0045f, 1, Enumerable.Range(0, 61).Select(i =>
            {
                float turn = from + i * (360f - 2f * from) / 60f, t = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 26f, Mathf.Min(turn - from, 360f - from - turn)));
                Vector3 way = Way(turn), at = axis + Vector3.up * strapAt;
                return (Vector3.Lerp(Set(turn > 180f ? turn - 360f : turn, 0f, -0.0095f), at + way * b.Reach(at, way, 0.05f, 0.17f), t), (way + Vector3.up * sin * 0.8f * (1f - t)).normalized);
            }).ToArray());
            return;
        }

        f.Band(GoggleStrap, 0.0215f * size, 0.003f, false, fitted ? 0.0045f : 0.0075f, 1, Enumerable.Range(0, 33).Select(i => { float turn = from + i * (360f - 2f * from) / 32f; Vector3 way = Way(turn), at = axis + Vector3.up * (level + (fitted ? level > b.eyeY ? -0.014f : 0.03f : 0.016f) * Mathf.InverseLerp(50f, 180f, 180f - Mathf.Abs(180f - turn))); return (at + way * b.Reach(at, way, 0.05f, fitted ? 0.17f : 0.15f), way); }).ToArray());
    }

    // medic-faces.png: MedicFaces by number, both sides, close and whole.
    public static void MedicFacesFromCommandLine()
    {
        var log = new System.Text.StringBuilder("[Medic's faces]\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        var shots = new (System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)[MedicFaces.Length * 4];

        for (int s = 0; s < 2; s++)
        {
            bool allied = s == 0;
            string body = allied ? AlliedSoldier : CentralSoldier;
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            SoldierKit.Item[] before = kit.sides[s].elites, own = before.Where(e => e.elite == EliteKind.FieldSurgeon && e.name != "Mouth Cloth" && e.name != "Medic Scarf" && e.name != "Pilot Goggles" && e.name != "Pierced Visor").ToArray();
            Object.DestroyImmediate(Soldier.Spawn(body, controller, avatar, log).root);
            GameObject rest = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(body));
            rest.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            Transform rig = rest.GetComponentsInChildren<SkinnedMeshRenderer>().First(k => k.name.Contains("LOD0")).rootBone;
            while (rig.parent != null && rig.parent != rest.transform) rig = rig.parent;
            Animator animator = rest.GetComponentInChildren<Animator>(true) ?? rig.gameObject.AddComponent<Animator>();
            animator.avatar = avatar;
            var b = new Figure(rest, animator, kit.sides[s], rest.GetComponentsInChildren<Renderer>().First(r => r.name.Contains("Pouch") && r.name.Contains("LOD0")).bounds.center.y);
            (Color cloth, Color fold) = MedicCloth(allied);
            Facets hat = MedicHat(b, allied);
            var looks = MedicFaces.Select((name, n) => own.Concat(MedicFaceWear(b, n, cloth, fold, allied, hat).Select(piece =>
            {
                GameObject shown = piece.shape.In((OnHat(piece.place) ? b.helmet : b.head).worldToLocalMatrix).Show(piece.name);
                shown.transform.position = Vector3.down * 500f;
                return new SoldierKit.Item { name = piece.name, prefab = shown, elite = EliteKind.FieldSurgeon, bone = HumanBodyBones.Head, place = piece.place, face = FaceUnder(piece.place, piece.name) };
            })).ToArray()).ToArray();
            b.Undress(0);
            Object.DestroyImmediate(rest);

            for (int view = 0; view < 2; view++)
            for (int n = 0; n < looks.Length; n++)
            {
                kit.sides[s].elites = looks[n];
                Soldier man = Soldier.Spawn(body, controller, avatar, log);
                Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
                SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(PlayerClass.Medic, 11, true), man.driver);
                SoldierKit.FitMask(man.root, helmet, team, man.root, () => false);
                SoldierKit.DressElite(man.root, man.animator, helmet, team, EliteKind.FieldSurgeon, man.driver);
                WornMask face = man.root.GetComponent<WornMask>();
                face.mask.SetActive(false);
                face.Settle();
                foreach (SkinnedMeshRenderer part in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) part.forceMatrixRecalculationPerRender = true;
                Vector3 at = new Vector3(n * 40f + view * 11f, 0f, s * 200f + view * 90f + n * 9f), from = view == 0 ? new Vector3(0.36f, 1.7f, 0.95f) : new Vector3(0.9f, 1.5f, 2.9f), aim = Vector3.up * (view == 0 ? 1.62f : 0.97f);
                shots[(s + view * 2) * looks.Length + n] = (() => { man.Pose(Vector2.zero, false, 0f, 0f, null, 0f, HeldStance.Pistol, 1); man.root.transform.position = at; }, () => (at + from, at + aim));
            }

            kit.sides[s].elites = before;
        }

        Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "medic-faces", MedicFaces.Length, shots);
        Sheet("Builds/soldier-shots", "medic-faces", MedicFaces.Length, shots);
        Debug.Log(log.ToString());
        Finished();
    }
}
