using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// What tells the elites apart from afar (the user: the sniper has a full mask, the Sentry must not look like a knight, the medic not like the
// raider): masks, brow plate, cartridge belt, the medic's cloth-covered vest.
public static partial class SoldierAnimationSetup
{
    // The uniforms' own colours, for what is made of cloth.
    private static readonly HashSet<Color> Cloths = new HashSet<Color>();

    private static readonly Color Rust = new Color(0.33f, 0.2f, 0.125f), Copper = new Color(0.46f, 0.27f, 0.17f);

    // An uneven spot on a surface: paint off, a stain, a patch.
    private static void Blot(Facets f, Color colour, System.Func<float, float, Vector3> at, float u, float v, float wide, float high, Vector3 behind, float lift = 0.0016f)
    {
        f.Sheet(colour, (a, r) => at(u + Mathf.Sin(a) * r * wide * (1f + 0.35f * Mathf.Sin(a * 3f + u * 9f)), v + Mathf.Cos(a) * r * high * (1f + 0.3f * Mathf.Sin(a * 4f + v * 7f))), new Vector2(0f, Mathf.PI * 2f), new Vector2(0.05f, 1f), 12, 2, 0.001f, behind, lift);
    }

    // The front of his head, evened out: turn in degrees, metres over his eyes.
    private static System.Func<float, float, Vector3> FaceOf(Figure b, float half, float low, float high, float off, int soften)
    {
        var axis = new Vector3(0f, b.eyeY, b.headZ);
        System.Func<float, float, float> far = Even(28, 16, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(low, high, v), Way(u * half), 0.055f, 0.14f), true, false, soften);
        return (turn, up) => axis + Vector3.up * up + Way(turn) * (far(turn / half, Mathf.InverseLerp(low, high, up)) + off);
    }

    // The sniper's: sacking over all of his face, painted in patches, stitched down the
    // middle, his glasses over it. Front only: hat and hood have the rest.
    private static Facets SniperMask(Figure b, bool allied)
    {
        var f = new Facets();
        Color sack = allied ? new Color(0.335f, 0.3f, 0.21f) : new Color(0.285f, 0.29f, 0.235f), earth = new Color(0.205f, 0.165f, 0.118f), moss = new Color(0.2f, 0.22f, 0.145f), thread = new Color(0.5f, 0.455f, 0.345f);
        float low = b.neckY - 0.02f - b.eyeY;
        const float half = 128f, high = 0.066f;
        System.Func<float, float, Vector3> face = FaceOf(b, half, low, high, 0.0085f, 3);
        float High(float turn) => Mathf.Lerp(high, -0.04f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(66f, half, Mathf.Abs(turn))));
        Vector3 At(float u, float v)
        {
            float turn = u * half, loose = 0.0035f * Mathf.Sin(v * 19f + turn * 0.05f) * Mathf.Clamp01(1.1f - v * 1.6f) + 0.013f * Mathf.Pow(1f - v, 3f);
            return face(turn, Mathf.Lerp(low, High(turn), v)) + Way(turn) * loose;
        }
        Vector3 behind = new Vector3(0f, b.eyeY - 0.03f, b.headZ);
        f.Sheet(sack, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 30, 18, 0.004f, behind);
        foreach (float v in new[] { 0f, 1f }) f.Sweep(earth, 6, 1f, Vector3.up, false, Enumerable.Range(0, 25).Select(i => (At(-1f + i / 12f, v), 0.0044f, 0.0052f)).ToArray());

        foreach ((float u, float v, float wide, float tall, bool green) in new[] { (0.3f, 0.5f, 0.15f, 0.12f, false), (-0.34f, 0.36f, 0.17f, 0.1f, true), (-0.12f, 0.9f, 0.2f, 0.055f, false), (0.22f, 0.2f, 0.16f, 0.09f, true), (-0.52f, 0.66f, 0.12f, 0.1f, false), (0.6f, 0.68f, 0.13f, 0.11f, true), (-0.08f, 0.24f, 0.09f, 0.06f, false) })
            Blot(f, green ? moss : earth, At, u, v, wide, tall, behind);

        // The seam: a raised fold and its stitches across.
        f.Sweep(sack, 6, 0.8f, Vector3.forward, false, Enumerable.Range(0, 13).Select(i => (At(0f, 0.12f + i * 0.0385f) + Vector3.forward * 0.0012f, 0.003f, 0.0036f)).ToArray());
        for (int i = 0; i < 12; i++) f.Turned(thread, At(0f, 0.14f + i * 0.0385f) + Vector3.forward * 0.0042f, new Vector3(0.0165f, 0.0026f, 0.0024f), Quaternion.Euler(0f, 0f, i % 2 == 0 ? 11f : -9f), 0f);

        NetFace(f, b, At, allied);
        float turnOf = Mathf.Atan2(Mathf.Abs(b.eyes[1].x), b.eyes[1].z - b.headZ) * Mathf.Rad2Deg;
        Goggles(f, b, Mathf.Max(0.004f, Vector3.Distance(new Vector3(0f, b.eyeY, b.headZ), face(turnOf, 0f)) - Vector3.Distance(new Vector3(0f, b.eyeY, b.headZ), b.eyes[1]) - 0.002f), 70f, LensOf(allied));
        return f;
    }

    // ---- The Sentry ----

    // The surface of the helmet he has: at a height, how far out it is this way.
    private static System.Func<float, float, float> Shell(Figure b, out float high, out Vector3 axis)
    {
        Vector3[] shell = b.helmet.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0")).SelectMany(m => m.sharedMesh.vertices.Select(v => m.transform.TransformPoint(v))).ToArray();
        float top = shell.Max(p => p.y);
        var middle = new Vector3(0f, 0f, shell.Where(p => p.y > top - 0.05f).Average(p => p.z));
        high = top;
        axis = middle;
        return (turn, y) => { Vector3 way = Way(turn); Vector3[] near = shell.Where(p => Mathf.Abs(p.y - y) < 0.016f && Vector3.Dot(new Vector3(p.x, 0f, p.z - middle.z).normalized, way) > 0.92f).ToArray(); return near.Length == 0 ? 0.1f : near.Max(p => Vector3.Dot(p - middle, way)); };
    }

    // The slab of steel hung before the helmet of whoever had to keep his head up (the
    // German brow plate), on two lugs and a strap.
    private static Facets BrowPlate(Figure b, Color paint, bool cross = false)
    {
        var f = new Facets();
        System.Func<float, float, float> shell = Shell(b, out float high, out Vector3 axis);
        float from = high - 0.118f, to = high - 0.026f;
        const float half = 64f;
        // One curve all the way down: it stands before the shell, it does not follow it.
        System.Func<float, float, float> far = Even(16, 1, (u, v) => new[] { 0.2f, 0.5f, 0.8f }.Max(t => shell(u * half, Mathf.Lerp(from, to, t))), true, false, 3);
        Vector3 At(float u, float v)
        {
            float top = to - 0.03f * u * u, low = from + 0.026f * Mathf.Pow(Mathf.Abs(u), 3f);
            return axis + Vector3.up * Mathf.Lerp(low, top, v) + Way(u * half) * (far(u, 0f) + 0.007f - 0.012f * v * v);
        }
        Vector3 behind = axis + Vector3.up * (from + to) * 0.5f;
        f.Sheet(paint, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 18, 6, 0.0085f, behind);
        var rim = new List<Vector3>();
        for (int i = 0; i < 18; i++) rim.Add(At(-1f + i / 9f, 1f));
        for (int i = 18; i > 0; i--) rim.Add(At(-1f + i / 9f, 0f));
        f.Sweep(Iron, 6, 1f, Vector3.forward, true, rim.Select(p => (p, 0.0052f, 0.0052f)).ToArray());
        foreach ((float u, float v, float wide, float tall, bool bare) in new[] { (-0.42f, 0.6f, 0.08f, 0.13f, true), (0.16f, 0.3f, 0.055f, 0.1f, true), (0.55f, 0.72f, 0.07f, 0.1f, false), (-0.1f, 0.84f, 0.06f, 0.06f, false) }) Blot(f, bare ? Worn : Rust, At, u, v, wide, tall, behind);

        if (cross) Badge(f, At(0f, 0.5f) + Vector3.forward * 0.009f, (Vector3.forward + Vector3.up * 0.1f).normalized, Vector3.up, 0.03f);

        foreach (int side in Sides)
        {
            Vector3 way = Way(side * half * 0.9f), lug = At(side * 0.9f, 0.62f);
            f.Lathe(Iron, lug - way * 0.004f, way, 14, (0f, 0.0125f), (0.007f, 0.0125f), (0.009f, 0.0105f), (0.0155f, 0.0085f), (0.0165f, 0.006f));
        }

        var strap = new List<(Vector3 at, Vector3 outward)>();
        for (int i = 0; i <= 12; i++) { float turn = 58f + i * 244f / 12f, y = Mathf.Lerp(from, to, 0.6f); strap.Add((axis + Vector3.up * y + Way(turn) * shell(turn > 180f ? turn - 360f : turn, y), Way(turn))); }
        f.Band(Leather, 0.024f, 0.004f, false, 0.004f, 1, strap.ToArray());
        return f;
    }

    // The British one's flat brim has no room for it (a plate standing on it looked like a
    // conductor's cap): a second skin riveted on, close to the crown. He keeps his flat
    // helmet: by it one knows the sides apart.
    private static Facets CrownPlate(Figure b, Color paint, bool cross = false)
    {
        var f = new Facets();
        MeshFilter shell = b.helmet.GetComponentsInChildren<MeshFilter>().First(m => m.name.Contains("LOD0"));
        MeshCollider solid = new GameObject("Helmet").AddComponent<MeshCollider>();
        solid.transform.SetPositionAndRotation(shell.transform.position, shell.transform.rotation);
        solid.transform.localScale = shell.transform.lossyScale;
        solid.sharedMesh = shell.sharedMesh;
        Physics.SyncTransforms();
        Bounds size = solid.bounds;
        var middle = new Vector3(0f, size.max.y - 0.085f, size.center.z);
        float Far(Vector3 way) => solid.Raycast(new Ray(middle + way * 0.6f, -way), out RaycastHit hit, 0.6f) ? Vector3.Distance(hit.point, middle) : 0.1f;
        Vector3 To(float turn, float rise) => Way(turn) * Mathf.Cos(rise * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(rise * Mathf.Deg2Rad);
        // Up from where the brim begins.
        float crown = Far(To(0f, 38f)), foot = 38f;
        while (foot > 0f && Far(To(0f, foot - 2f)) < crown * 1.16f) foot -= 2f;
        const float half = 66f;
        float Rise(float u, float v) => Mathf.Lerp(foot + 3f + 5f * u * u, 66f - 15f * u * u, v);
        System.Func<float, float, float> far = Even(18, 8, (u, v) => Far(To(u * half, Rise(u, v))), true, false, 1);
        Vector3 At(float u, float v) => middle + To(u * half, Rise(u, v)) * (far(u, v) + 0.0055f);
        f.Sheet(paint, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 18, 8, 0.0065f, middle);
        var rim = new List<Vector3>();
        for (int i = 0; i < 18; i++) rim.Add(At(-1f + i / 9f, 1f));
        for (int i = 0; i < 8; i++) rim.Add(At(1f, 1f - i / 8f));
        for (int i = 18; i > 0; i--) rim.Add(At(-1f + i / 9f, 0f));
        for (int i = 0; i < 8; i++) rim.Add(At(-1f, i / 8f));
        f.Sweep(Iron, 6, 1f, Vector3.forward, true, rim.Select(p => (p, 0.0042f, 0.0042f)).ToArray());
        foreach (float u in new[] { -0.86f, -0.3f, 0.3f, 0.86f }) foreach (float v in new[] { 0.14f, 0.86f }) f.Rivet(Iron, At(u, v) + To(u * half, Rise(u, v)) * 0.0065f, To(u * half, Rise(u, v)), 0.0058f);
        foreach ((float u, float v, float wide, float tall, bool bare) in new[] { (-0.5f, 0.5f, 0.09f, 0.12f, true), (0.1f, 0.42f, 0.06f, 0.1f, true), (0.55f, 0.55f, 0.08f, 0.1f, false) }) Blot(f, bare ? Worn : Rust, At, u, v, wide, tall, middle);
        if (cross) { Vector3 out1 = To(0f, Rise(0f, 0.42f)); Badge(f, At(0f, 0.42f) + out1 * 0.0075f, out1, Vector3.up, 0.029f); }
        Object.DestroyImmediate(solid.gameObject);
        return f;
    }

    // A plain bent plate strapped to the outside of his arm, bolts at the corners.
    private static Facets ArmPlate(Figure b, int side, Color paint, bool cross = false)
    {
        var f = new Facets();
        Vector3 joint = b.upper[side].position, along = (b.lower[side].position - joint).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along);
        float arm = Vector3.Distance(joint, b.lower[side].position);
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        const float from = 0.17f, to = 0.8f, half = 62f;
        System.Func<float, float, float> far = Even(12, 8, (u, v) => b.Reach(joint + along * Mathf.Lerp(from, to, v) * arm, Out(u * half), 0.045f, 0.09f), false, false, 4);
        // Bent once, not beaten round: nearly flat across.
        Vector3 At(float u, float v) => joint + along * Mathf.Lerp(from, to, v) * arm + Out(u * half) * ((far(0f, v) + 0.014f) * Mathf.Lerp(1f, 1f / Mathf.Max(0.62f, Mathf.Cos(u * half * Mathf.Deg2Rad)), 0.42f));
        Vector3 behind = joint + along * 0.37f * arm;
        f.Sheet(paint, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 12, 7, 0.006f, behind);
        var rim = new List<Vector3>();
        for (int i = 0; i < 12; i++) rim.Add(At(-1f + i / 6f, 0f));
        for (int i = 0; i < 7; i++) rim.Add(At(1f, i / 7f));
        for (int i = 12; i > 0; i--) rim.Add(At(-1f + i / 6f, 1f));
        for (int i = 7; i > 0; i--) rim.Add(At(-1f, i / 7f));
        f.Sweep(Iron, 6, 1f, up, true, rim.Select(p => (p, 0.004f, 0.004f)).ToArray());
        foreach (float u in new[] { -0.78f, 0.78f }) foreach (float v in new[] { 0.14f, 0.86f }) f.Rivet(Iron, At(u, v) + Out(u * half) * 0.006f, Out(u * half), 0.0055f);
        foreach ((float u, float v, float wide, float tall, bool bare) in new[] { (0.3f, 0.3f, 0.13f, 0.09f, true), (-0.4f, 0.62f, 0.14f, 0.08f, false) }) Blot(f, bare ? Worn : Rust, At, u, v, wide, tall, behind);
        if (cross) Badge(f, At(0f, 0.5f) + up * 0.0072f, up, -along, 0.032f);
        foreach (float v in new[] { 0.36f, 0.66f }) f.Band(Leather, 0.02f, 0.003f, true, 0.004f, 1, Enumerable.Range(0, 12).Select(i => { Vector3 way = Out(i * 30f), at = joint + along * v * arm; return (at + way * b.Reach(at, way, 0.035f, 0.08f), way); }).ToArray());
        return f;
    }

    // ---- The Officer ----

    // His cape: open in front, thrown back over his shoulders, down to the belt behind, held
    // by a cord between two buttons.
    private static Facets OfficerCape(Figure b, Color cloth, Color lining)
    {
        var f = new Facets();
        var middle = new Vector3(0f, b.shoulderY - 0.13f, b.middleZ);
        const float open = 40f;
        float Turn(float u) => 180f + u * (180f - open);
        // From behind (0) round to its edge in front (1).
        float Low(float u) => Mathf.Lerp(-47f, 39f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.16f, 0.52f, Mathf.Abs(u)))) - 30f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 1f, Mathf.Abs(u)));
        Vector3 To(float u, float v) { float rise = Mathf.Lerp(66f, Low(u), v) * Mathf.Deg2Rad; return Way(Turn(u)) * Mathf.Cos(rise) + Vector3.up * Mathf.Sin(rise); }
        System.Func<float, float, float> far = Even(28, 12, (u, v) => b.Reach(middle, To(u, v), 0.1f, 0.265f), true, false, 3);
        // Room for his shoulders, which come up as his arms go down.
        float Loose(float u) => 0.013f + 0.033f * Mathf.Exp(-Mathf.Pow((Mathf.Abs(u) - 0.62f) / 0.2f, 2f));
        var neck = new Vector3(0f, b.neckY - 0.016f, b.headZ - 0.012f);
        System.Func<float, float, float> round = Even(24, 1, (u, v) => b.Reach(neck, Way(Turn(u)), 0.055f, 0.086f), true, false, 3);
        Vector3 Neck(float u) => neck + Way(Turn(u)) * (round(u, 0f) + 0.013f);
        // Folds that open downwards.
        Vector3 At(float u, float v) => Vector3.Lerp(Neck(u), middle + To(u, v) * (far(u, v) + Loose(u) * Mathf.Clamp01(v * 2.5f) + v * v * (0.012f + 0.0085f * Mathf.Sin(u * 23f))), Mathf.SmoothStep(0f, 1f, v * 4f));
        f.Sheet(cloth, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 36, 12, 0.005f, middle);
        var rim = new List<Vector3>();
        for (int i = 0; i <= 10; i++) rim.Add(At(-1f, i / 10f));
        for (int i = 1; i <= 36; i++) rim.Add(At(-1f + i / 18f, 1f));
        for (int i = 9; i >= 0; i--) rim.Add(At(1f, i / 10f));
        f.Sweep(lining, 6, 1f, Vector3.up, false, rim.Select(p => (p, 0.0036f, 0.0036f)).ToArray());

        // The collar, turned down.
        Vector3 Collar(float u, float v) => Neck(u) + Vector3.up * (0.034f - v * 0.05f) + Way(Turn(u)) * (0.004f + v * 0.03f);
        f.Sheet(cloth, Collar, new Vector2(-1f, 1f), new Vector2(0f, 1f), 24, 3, 0.005f, middle + Vector3.up * 0.2f);
        f.Sweep(lining, 6, 1f, Vector3.up, false, Enumerable.Range(0, 25).Select(i => (Collar(-1f + i / 12f, 1f), 0.003f, 0.003f)).ToArray());

        Vector3[] ends = Sides.Select(side => At(side, 0.36f)).ToArray();
        foreach (Vector3 end in ends)
        {
            Vector3 way = new Vector3(end.x * 2.2f, 0.15f, 1f).normalized;
            f.Lathe(Brass, end + way * 0.003f, way, 16, (0f, 0.0165f), (0.003f, 0.0165f), (0.0055f, 0.013f), (0.006f, 0.008f), (0.0085f, 0.005f));
        }
        foreach (float sag in new[] { 0.012f, 0.026f })
            f.Sweep(Brass, 6, 1f, Vector3.up, false, Enumerable.Range(0, 11).Select(i => { float t = i / 10f; Vector3 p = Vector3.Lerp(ends[0], ends[1], t) + Vector3.down * sag * Mathf.Sin(t * Mathf.PI); p.z = Mathf.Max(p.z, b.Front(p.x, p.y).at.z + 0.007f); return (p, 0.0028f, 0.0028f); }).ToArray());
        return f;
    }

    // A belt of cartridges for his gun, over the right shoulder to the left hip.
    private static Facets CartridgeBelt(Figure b)
    {
        var f = new Facets();
        List<(Vector3 at, Vector3 outward)> round = Sash(b).Select(p => (new Vector3(-p.at.x, p.at.y, p.at.z), new Vector3(-p.outward.x, p.outward.y, p.outward.z))).ToList();
        f.Band(Canvas, 0.052f, 0.004f, true, 0.007f, 3, round.ToArray());
        float next = 0.012f, gone = 0f;

        // In front and over the shoulder, one beside the other.
        for (int i = 0; i < 7; i++)
        {
            Vector3 a = round[i].at, to = round[i + 1].at;
            float length = Vector3.Distance(a, to);

            for (; next < gone + length; next += 0.0162f)
            {
                float t = (next - gone) / length;
                Vector3 outward = Vector3.Slerp(round[i].outward, round[i + 1].outward, t).normalized, along = Vector3.ProjectOnPlane(to - a, outward).normalized, across = Vector3.Cross(outward, along);
                if (across.y < 0f) across = -across;
                Vector3 at = Vector3.Lerp(a, to, t) + outward * 0.0155f - across * 0.041f;
                f.Lathe(Brass, at, across, 8, (0f, 0.0052f), (0.0014f, 0.0064f), (0.003f, 0.0064f), (0.0042f, 0.0052f), (0.0055f, 0.0061f), (0.05f, 0.0057f), (0.057f, 0.0036f), (0.064f, 0.0036f));
                f.Lathe(Copper, at + across * 0.062f, across, 7, (0f, 0.0034f), (0.009f, 0.003f), (0.017f, 0.0008f));
            }

            gone += length;
        }

        return f;
    }

    // ---- The medic ----

    // A white cloth tied over the crossing of his straps, with the big cross on it.
    private static Facets BreastCross(Figure b)
    {
        var f = new Facets();
        float middle = Mathf.Lerp(b.beltY, b.shoulderY, 0.56f);
        const float high = 0.066f, wide = 0.074f;
        System.Func<float, float, float> far = Even(10, 8, (u, v) => { float z = -1f; foreach (float x in new[] { -0.016f, 0f, 0.016f }) foreach (float y in new[] { -0.016f, 0f, 0.016f }) z = Mathf.Max(z, b.Front(u * wide + x, middle + Mathf.Lerp(-high, high, v) + y).at.z); return z; }, true, false, 2);
        Vector3 At(float u, float v) => new Vector3(u * wide, middle + Mathf.Lerp(-high, high, v), far(u, v) + 0.006f);
        Vector3 behind = new Vector3(0f, middle, 0f);
        f.Sheet(Linen, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 10, 8, 0.003f, behind);
        var rim = new List<Vector3>();
        for (int i = 0; i < 10; i++) rim.Add(At(-1f + i / 5f, 1f));
        for (int i = 8; i > 0; i--) rim.Add(At(1f, i / 8f));
        for (int i = 10; i > 0; i--) rim.Add(At(-1f + i / 5f, 0f));
        for (int i = 0; i < 8; i++) rim.Add(At(-1f, i / 8f));
        f.Sweep(LinenDark, 6, 1f, Vector3.forward, true, rim.Select(p => (p, 0.0028f, 0.0028f)).ToArray());
        const float arm = 0.72f, thick = 0.22f;
        f.Sheet(Red, At, new Vector2(-thick, thick), new Vector2(0.5f - arm * 0.5f, 0.5f + arm * 0.5f), 3, 8, 0.0015f, behind, 0.0032f);
        foreach (int side in Sides) f.Sheet(Red, At, side < 0 ? new Vector2(-arm * 0.9f, -thick) : new Vector2(thick, arm * 0.9f), new Vector2(0.5f - thick * 0.56f, 0.5f + thick * 0.56f), 4, 3, 0.0015f, behind, 0.0032f);
        return f;
    }

    // Plates sewn into khaki cloth (the body shields officers bought themselves), quilted.
    private static Facets BodyShield(Figure b)
    {
        Facets f = BreastPlate(b, Canvas, CanvasDark, 0.03f, true, false, Quilt);
        return f;

        void Quilt(Facets on, System.Func<float, float, Vector3> at, Vector3 behind)
        {
            foreach (float v in new[] { 0.24f, 0.46f }) on.Sweep(CanvasDark, 5, 0.7f, Vector3.up, false, Enumerable.Range(0, 21).Select(i => (at(-0.97f + i * 0.097f, v), 0.0022f, 0.003f)).ToArray());
            foreach (float u in new[] { -0.52f, 0.52f }) on.Sweep(CanvasDark, 5, 0.7f, Vector3.forward, false, Enumerable.Range(0, 9).Select(i => (at(u, 0.02f + i * 0.054f), 0.0022f, 0.003f)).ToArray());
        }
    }
}
