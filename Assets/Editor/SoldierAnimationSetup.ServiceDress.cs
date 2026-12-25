using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// The British elite Officer, prim and proper (the user's wish, after a photograph of an
// officer of that war): shirt and tie between open lapels, a Sam Browne belt polished like
// his cap's strap, brass buttons and badges, his rank on his cuffs. No cape, no gauntlets,
// no scar. Only he: the German keeps his own. "Needs to feel like a powerful english gentleman
// officer": the round spectacles he had first did not. GentlemanLooks are the takes on that,
// officers.png shows them by number (batch OfficersFromCommandLine); GentlemanLook = the one in the game.
public static partial class SoldierAnimationSetup
{
    private static readonly Color Chestnut = new Color(0.29f, 0.142f, 0.075f), ChestnutDark = new Color(0.2f, 0.096f, 0.052f), Gilt = new Color(0.6f, 0.475f, 0.225f),
        ShirtCloth = new Color(0.475f, 0.425f, 0.315f), TieCloth = new Color(0.215f, 0.172f, 0.112f), Braid = new Color(0.56f, 0.505f, 0.375f);

    // Collar, lapels, tie, buttons and pockets, on the front of his tunic.
    private static Facets ServiceTunic(Figure b, Color cloth, Color fold)
    {
        var f = new Facets();
        Cloths.UnionWith(new[] { ShirtCloth, TieCloth, Braid });
        Color flap = Color.Lerp(cloth, fold, 0.25f);
        float low = b.beltY - 0.02f, high = b.neckY + 0.03f;
        const float half = 0.17f;
        System.Func<float, float, float> felt = Even(34, 34, (u, v) => { float z = b.Front(u * half, Mathf.Lerp(low, high, v)).at.z; return z < b.middleZ - 0.05f ? b.middleZ : z; }, true, false, 2);
        Vector3 On(float x, float y, float off) => new Vector3(x, y, felt(x / half, Mathf.InverseLerp(low, high, y)) + off);
        Vector3 Behind(float y) => new Vector3(0f, y, b.middleZ - 0.1f);
        float point = Mathf.Lerp(b.beltY, b.shoulderY, 0.6f), neck = b.neckY - 0.008f;
        Vector2 whole = new Vector2(0f, 1f), all = new Vector2(-1f, 1f);

        // ---- Shirt and tie ----
        f.Sheet(ShirtCloth, (u, v) => On(u * Mathf.Lerp(0.004f, 0.056f, v), Mathf.Lerp(point, neck + 0.012f, v), 0.004f), all, whole, 8, 10, 0.003f, Behind(point));
        foreach (int side in Sides)
        {
            // The points of his collar, over the knot.
            Vector2 a = new Vector2(0.007f, neck + 0.014f), c = new Vector2(0.05f, neck + 0.022f), d = new Vector2(0.047f, neck - 0.012f), e = new Vector2(0.021f, neck - 0.024f);
            Vector3 Point(float u, float v) { Vector2 p = Vector2.Lerp(Vector2.Lerp(e, d, u), Vector2.Lerp(a, c, u), v); return On(side * p.x, p.y, 0.0125f); }
            f.Sheet(Color.Lerp(ShirtCloth, Color.white, 0.12f), Point, whole, whole, 4, 4, 0.0035f, Behind(neck));
        }

        Vector3 knot = On(0f, neck - 0.004f, 0.0115f);
        f.Sweep(TieCloth, 10, 0.75f, Vector3.forward, false, (knot + Vector3.up * 0.011f, 0.0125f, 0.0045f), (knot + Vector3.up * 0.008f, 0.0138f, 0.0066f), (knot - Vector3.up * 0.006f, 0.0108f, 0.0068f), (knot - Vector3.up * 0.011f, 0.0078f, 0.0052f));
        f.Sweep(TieCloth, 10, 0.7f, Vector3.forward, false, Enumerable.Range(0, 10).Select(i => { float t = i / 9f; return (On(0f, Mathf.Lerp(neck - 0.013f, point - 0.004f, t), 0.0085f), Mathf.Lerp(0.0078f, 0.0165f, Mathf.Sqrt(t)), 0.0036f); }).ToArray());
        f.Sweep(Color.Lerp(TieCloth, Color.black, 0.25f), 6, 0.8f, Vector3.forward, false, Enumerable.Range(0, 6).Select(i => { float t = i / 5f; return (On(0f, Mathf.Lerp(neck - 0.018f, neck - 0.05f, t), 0.0118f), 0.0011f, 0.0007f); }).ToArray());

        // ---- Lapels: a roll of cloth from the first button up, notched below the collar ----
        foreach (int side in Sides)
        {
            float over = side > 0 ? 0.0012f : 0f; // the one lies on the other
            Vector3 Lapel(float u, float v)
            {
                float inner = Mathf.Lerp(0.002f, 0.047f, v), outer = Mathf.Lerp(0.004f, 0.1f, Mathf.Pow(v, 0.8f));
                float y = Mathf.Lerp(point - 0.012f, neck - 0.022f - 0.012f * u, v);
                return On(side * Mathf.Lerp(inner, outer, u), y, 0.0125f + over + 0.0035f * Mathf.Sin(u * Mathf.PI) * v);
            }

            f.Sheet(flap, Lapel, whole, whole, 6, 12, 0.0042f, Behind(point));
            f.Sweep(fold, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 13).Select(i => (Lapel(1f, i / 12f) + Vector3.forward * 0.0004f, 0.0017f, 0.0017f)).Concat(Enumerable.Range(1, 6).Select(i => (Lapel(1f - i / 6f, 1f) + Vector3.forward * 0.0004f, 0.0017f, 0.0017f))).ToArray());

            // The collar above the notch, up beside his neck.
            Vector2 a = new Vector2(0.048f, neck - 0.0195f), c = new Vector2(0.09f, neck - 0.024f), d = new Vector2(0.1f, neck + 0.002f), e = new Vector2(0.056f, neck + 0.026f);
            Vector3 Collar(float u, float v) { Vector2 p = Vector2.Lerp(Vector2.Lerp(a, c, u), Vector2.Lerp(e, d, u), v); return On(side * p.x, p.y, 0.0135f); }
            f.Sheet(flap, Collar, whole, whole, 5, 5, 0.0042f, Behind(neck));
            f.Sweep(fold, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 6).Select(i => (Collar(i / 5f, 0f), 0.0017f, 0.0017f)).Concat(Enumerable.Range(1, 5).Select(i => (Collar(1f, i / 5f), 0.0017f, 0.0017f))).ToArray());

            // A small bursting grenade on it.
            Vector3 mark = Collar(0.52f, 0.42f) + Vector3.forward * 0.0012f;
            f.Ball(Gilt, mark, 0.0046f, 9, 5);
            foreach (float lean in new[] { -24f, 0f, 24f }) f.Turned(Gilt, mark + Quaternion.Euler(0f, 0f, lean) * Vector3.up * 0.0078f, new Vector3(0.0026f, 0.0082f, 0.0024f), Quaternion.Euler(0f, 0f, lean), 0.0007f);
        }

        // ---- The front edge and its buttons, over the uniform's own ----
        f.Sheet(cloth, (u, v) => On(Mathf.Lerp(-0.036f, 0.026f, u), Mathf.Lerp(point - 0.006f, b.beltY + 0.012f, v), 0.0028f), whole, whole, 6, 10, 0.003f, Behind(point));
        f.Sweep(fold, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 9).Select(i => (On(-0.036f, Mathf.Lerp(point - 0.006f, b.beltY + 0.012f, i / 8f), 0.0026f), 0.0015f, 0.0015f)).ToArray());
        // One of brass over the uniform's own; the lower one is on the belt, which moves with
        // that part of him.
        CoverButton(f, OwnButton(b, Mathf.Lerp(b.beltY, point, 0.6f), point - 0.01f));

        // ---- Breast pockets: a pleat, a flap in three points, a button ----
        foreach (int side in Sides)
        {
            float x = side * 0.112f, top = point + 0.082f;
            f.Sheet(cloth, (u, v) => On(x + u * 0.036f, top - 0.01f - v * 0.078f, 0.0035f), all, whole, 6, 6, 0.003f, Behind(top));
            f.Sweep(flap, 6, 0.7f, Vector3.forward, false, Enumerable.Range(0, 6).Select(i => (On(x, top - 0.034f - i * 0.0104f, 0.0045f), 0.0062f, 0.0016f)).ToArray());
            float Foot(float u) => 0.026f + 0.0085f * Mathf.Pow(1f - Mathf.Abs(u), 1.6f) - 0.004f * Mathf.Sin(Mathf.Abs(u) * Mathf.PI);
            Vector3 Lid(float u, float v) => On(x + u * 0.04f, top - v * Foot(u), 0.0075f);
            f.Sheet(flap, Lid, all, whole, 12, 3, 0.0034f, Behind(top));
            f.Sweep(fold, 5, 1f, Vector3.forward, false, Enumerable.Range(0, 13).Select(i => (Lid(-1f + i / 6f, 1f), 0.0014f, 0.0014f)).ToArray());
            Button(f, Lid(0f, 0.76f) + Vector3.forward * 0.0005f, 0.0066f);
        }

        // His ribbons, over the left one.
        Color[] ribbon = { new Color(0.44f, 0.12f, 0.11f), new Color(0.16f, 0.2f, 0.36f), new Color(0.55f, 0.52f, 0.46f), new Color(0.44f, 0.12f, 0.11f), new Color(0.3f, 0.16f, 0.3f), new Color(0.55f, 0.52f, 0.46f), new Color(0.3f, 0.16f, 0.3f) };
        Cloths.UnionWith(ribbon);
        for (int i = 0; i < ribbon.Length; i++) f.Turned(ribbon[i], On(-0.108f + (i - 3) * 0.0062f, point + 0.0935f, 0.0045f), new Vector3(0.0062f, 0.0105f, 0.0042f), Quaternion.identity, 0.0006f);
        return f;
    }

    // Where the uniform's own button is, down the middle of him: what stands proud there.
    private static Vector3 OwnButton(Figure b, float low, float high)
    {
        float Raw(float x, float y) => b.Front(x, y).at.z;
        float Proud(float x, float y) => Raw(x, y) - 0.25f * (Raw(x - 0.017f, y) + Raw(x + 0.017f, y) + Raw(x, y - 0.017f) + Raw(x, y + 0.017f));
        float most = 0.0015f;
        Vector2 peak = new Vector2(-0.013f, (low + high) * 0.5f);
        for (float x = -0.03f; x <= 0.03f; x += 0.002f) for (float y = low; y < high; y += 0.002f) if (Proud(x, y) > most) { most = Proud(x, y); peak = new Vector2(x, y); }

        Vector3 sum = Vector3.zero;
        int count = 0;
        for (float x = -0.014f; x <= 0.014f; x += 0.002f) for (float y = -0.014f; y <= 0.014f; y += 0.002f) if (Proud(peak.x + x, peak.y + y) > most * 0.55f) { sum += new Vector3(peak.x + x, peak.y + y, Raw(peak.x + x, peak.y + y)); count++; }
        return count > 0 ? sum / count : new Vector3(peak.x, peak.y, Raw(peak.x, peak.y));
    }

    private static void CoverButton(Facets f, Vector3 own) =>
        f.Lathe(Gilt, own - Vector3.forward * 0.005f, Vector3.forward, 14, (0f, 0.0118f), (0.0062f, 0.0118f), (0.0074f, 0.0104f), (0.0078f, 0.0076f), (0.0088f, 0.0036f), (0.009f, 0f));

    private static void Button(Facets f, Vector3 at, float radius) =>
        f.Lathe(Gilt, at, Vector3.forward, 12, (0f, radius), (radius * 0.22f, radius), (radius * 0.34f, radius * 0.8f), (radius * 0.5f, radius * 0.6f), (radius * 0.6f, radius * 0.28f), (radius * 0.62f, 0f));

    // Over his right shoulder and down to the left hip, where the sword hangs.
    private static Facets CrossStrap(Figure b)
    {
        var f = new Facets();
        float high = b.shoulderY + 0.01f, low = b.beltY + 0.02f;
        var round = new List<(Vector3 at, Vector3 outward)>();
        (Vector3 at, Vector3 outward) Eased((Vector3 at, Vector3 outward) p, Vector3 way) => (p.at, (p.outward * 0.4f + way).normalized);
        for (int i = 0; i <= 9; i++) { float t = i / 9f, x = Mathf.Lerp(0.098f, -0.15f, t); round.Add(Eased(b.Front(x, Mathf.Lerp(high, low, t)), new Vector3(x * 4f, 0.1f, 1f))); }
        round.Add(Eased(b.Beside(-1, low - 0.014f, b.middleZ), Vector3.left));
        for (int i = 0; i <= 5; i++) { float t = i / 5f, x = Mathf.Lerp(-0.15f, 0.095f, t); round.Add(Eased(b.Back(x, Mathf.Lerp(low, high, t)), new Vector3(x * 4f, 0.1f, -1f))); }
        round.Add((b.Over(0.098f, b.middleZ).at, Vector3.up));
        f.Band(Chestnut, 0.027f, 0.0038f, true, 0.003f, 3, round.ToArray());
        foreach (int edge in Sides)
            f.Band(ChestnutDark, 0.0022f, 0.0044f, true, 0.003f, 3, round.Select((p, i) => { Vector3 along = (round[(i + 1) % round.Count].at - round[(i + round.Count - 1) % round.Count].at).normalized; return (p.at + Vector3.Cross(p.outward, along).normalized * edge * 0.0112f, p.outward); }).ToArray());
        PolishedBuckle(f, round[3], round[4], 0.0085f, 0.032f);
        return f;
    }

    private static void PolishedBuckle(Facets f, (Vector3 at, Vector3 outward) from, (Vector3 at, Vector3 outward) to, float off, float wide)
    {
        Quaternion turn = Quaternion.LookRotation(to.at - from.at, from.outward);
        Vector3 middle = Vector3.Lerp(from.at, to.at, 0.5f) + (from.outward + to.outward).normalized * off;

        foreach (int end in Sides)
        {
            f.Turned(Gilt, middle + turn * Vector3.right * end * wide * 0.5f, new Vector3(0.0038f, 0.0042f, 0.026f), turn, 0.0012f);
            f.Turned(Gilt, middle + turn * Vector3.forward * end * 0.0112f, new Vector3(wide + 0.0038f, 0.0042f, 0.0038f), turn, 0.0012f);
        }

        f.Turned(Gilt, middle + turn * new Vector3(0f, 0.0018f, 0.002f), new Vector3(0.0026f, 0.0024f, 0.024f), turn, 0.0006f);
        f.Turned(Chestnut, middle + turn * new Vector3(0f, -0.0006f, 0.031f), new Vector3(wide * 0.98f, 0.0046f, 0.0092f), turn, 0.0012f);
    }

    // The belt round his waist: broad, two rows of stitches, a brass buckle with two tongues,
    // a small leather case at the left.
    private static Facets WaistBelt(Figure b, Vector3 lowestButton)
    {
        var f = new Facets();
        var axis = new Vector3(0f, b.beltY - 0.004f, b.middleZ);
        System.Func<float, float, float> far = Even(40, 2, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(-0.022f, 0.022f, v), Way(u * 180f), 0.09f, 0.26f), true, true, 3);
        (Vector3, Vector3)[] Row(float up, float more) => Enumerable.Range(0, 40).Select(i => { float u = -1f + i / 20f; return (axis + Vector3.up * up + Way(u * 180f) * (far(u, 0.5f) + 0.004f + more), Way(u * 180f)); }).ToArray();
        f.Band(Chestnut, 0.05f, 0.0052f, true, 0f, 1, Row(0f, 0f));
        foreach (int edge in Sides) f.Band(ChestnutDark, 0.0024f, 0.0008f, true, 0.005f, 1, Row(edge * 0.0205f, 0f));

        Vector3 front = axis + Vector3.forward * (far(0f, 0.5f) + 0.0108f);
        foreach (int side in Sides)
        {
            f.Turned(Gilt, front + Vector3.right * side * 0.024f, new Vector3(0.0062f, 0.06f, 0.0055f), Quaternion.Euler(0f, side * 7f, 0f), 0.0018f);
            f.Turned(Gilt, front + Vector3.up * side * 0.0272f, new Vector3(0.05f, 0.0058f, 0.0055f), Quaternion.identity, 0.0018f);
            f.Turned(Gilt, front + new Vector3(-0.003f, side * 0.0125f, 0.001f), new Vector3(0.043f, 0.0042f, 0.0042f), Quaternion.identity, 0.0012f);
            foreach (float turn in new[] { 24f, 31f }) { float u = -turn / 180f; f.Rivet(Gilt, axis + Vector3.up * side * 0.011f + Way(-turn) * (far(u, 0.5f) + 0.0095f), Way(-turn), 0.0032f); }
        }

        CoverButton(f, lowestButton);

        // The keeper, and the case.
        Vector3 At(float turn, float off) => axis + Way(turn) * (far(turn / 180f, 0.5f) + off);
        f.Turned(Chestnut, At(17f, 0.0095f), new Vector3(0.012f, 0.056f, 0.006f), Quaternion.LookRotation(Way(17f)), 0.0018f);
        Quaternion facing = Quaternion.LookRotation(Way(-44f));
        Vector3 box = At(-44f, 0.024f);
        f.Turned(Chestnut, box + Vector3.down * 0.004f, new Vector3(0.062f, 0.066f, 0.03f), facing, 0.005f);
        f.Turned(ChestnutDark, box + facing * new Vector3(0f, 0.0165f, 0.0025f), new Vector3(0.066f, 0.03f, 0.033f), facing, 0.005f);
        f.Turned(ChestnutDark, box + facing * new Vector3(0f, -0.004f, 0.0175f), new Vector3(0.0125f, 0.026f, 0.003f), facing, 0.001f);
        f.Rivet(Gilt, box + facing * new Vector3(0f, -0.0105f, 0.019f), Way(-44f), 0.0038f);
        return f;
    }

    // His rank: a flap in braid round the cuff, three stars on it.
    private static Facets RankCuff(Figure b, int side, Color cloth, Color fold)
    {
        var f = new Facets();
        Vector3 elbow = b.lower[side].position, wrist = b.hand[side].position, along = (wrist - elbow).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along);
        float arm = Vector3.Distance(elbow, wrist);
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        const float from = 0.58f, to = 0.985f;
        System.Func<float, float, float> far = Even(16, 6, (u, v) => b.Reach(elbow + along * Mathf.Lerp(from, to, v) * arm, Out(u * 180f), 0.026f, 0.07f), false, true, 2);
        Vector3 At(float u, float v, float off = 0.0055f) => elbow + along * Mathf.Lerp(from, to, v) * arm + Out(u * 180f) * (far(u, v) + off);
        Vector3 middle = elbow + along * 0.78f * arm;
        f.Sheet(cloth, (u, v) => At(u, v), new Vector2(-1f, 1f), new Vector2(0.3f, 1f), 20, 5, 0.0036f, middle);
        f.Band(Braid, 0.0062f, 0.0014f, true, 0f, 1, Enumerable.Range(0, 20).Select(i => (At(-1f + i / 10f, 0.32f), Out(-180f + i * 18f))).ToArray());
        f.Sweep(fold, 6, 1f, along, true, Enumerable.Range(0, 20).Select(i => (At(-1f + i / 10f, 1f), 0.0028f, 0.0028f)).ToArray());

        // The flap, pointed towards the elbow, on the outside of his arm.
        Vector3 Flap(float u, float v) => At(u * 0.2f, Mathf.Lerp(0.98f, 0.1f + 0.1f * Mathf.Abs(Mathf.Cos(u * Mathf.PI)) * (Mathf.Abs(u) < 0.5f ? 0f : 1f) + 0.09f * Mathf.Abs(u), v), 0.0085f);
        f.Sheet(Color.Lerp(cloth, fold, 0.3f), Flap, new Vector2(-1f, 1f), new Vector2(0f, 1f), 10, 6, 0.0032f, middle);
        var edge = Enumerable.Range(0, 7).Select(i => Flap(-0.94f, i / 6f)).Concat(Enumerable.Range(1, 11).Select(i => Flap(-0.94f + i * 1.88f / 11f, 0.98f))).Concat(Enumerable.Range(1, 6).Select(i => Flap(0.94f, 1f - i / 6f))).ToArray();
        f.Sweep(Braid, 6, 0.8f, up, false, edge.Select(p => (p + up * 0.0006f, 0.0026f, 0.0017f)).ToArray());

        for (int i = 0; i < 3; i++)
        {
            // Stars of the Bath: a square on its corner, a round one on it.
            Vector3 star = Flap(0f, 0.2f + i * 0.27f), way = Vector3.Slerp(up, (star - (elbow + along * Vector3.Dot(star - elbow, along))).normalized, 1f);
            Quaternion turn = Quaternion.LookRotation(way, along) * Quaternion.Euler(0f, 0f, 45f);
            f.Turned(Gilt, star + way * 0.0014f, new Vector3(0.0118f, 0.0118f, 0.0024f), turn, 0.0008f);
            f.Lathe(Braid, star + way * 0.0024f, way, 10, (0f, 0.0036f), (0.0011f, 0.0032f), (0.0014f, 0f));
        }

        return f;
    }

    // On the cap he has: the regiment's badge in brass, the strap over its peak polished.
    // gold: oak leaves along the peak, for the high and mighty.
    private static Facets CapBadge(Figure b, SoldierKit.Side known, bool gold)
    {
        var f = new Facets();
        GameObject cap = Object.Instantiate(known.cap, b.helmet);
        cap.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        var skins = new List<MeshCollider>();

        foreach (MeshFilter shape in cap.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0") || cap.GetComponentsInChildren<MeshFilter>().Length == 1))
        {
            MeshCollider skin = shape.gameObject.AddComponent<MeshCollider>();
            skin.sharedMesh = shape.sharedMesh;
            skins.Add(skin);
        }

        Physics.SyncTransforms();
        var middle = new Vector3(0f, 0f, b.headZ);

        float Far(float turn, float y)
        {
            Vector3 way = Way(turn);
            var ray = new Ray(middle + Vector3.up * y + way * 0.5f, -way);
            float near = 0.5f;
            foreach (MeshCollider skin in skins) if (skin.Raycast(ray, out RaycastHit hit, near)) near = hit.distance;
            return 0.5f - near;
        }

        // The band is where it is narrowest, between the crown and the peak.
        var log = new System.Text.StringBuilder("[Cap]");
        float foot = 0f, least = 1f;
        for (float y = b.eyeY + 0.16f; y > b.eyeY + 0.03f; y -= 0.004f) { float r = Far(0f, y); log.AppendFormat(" {0:0.000}:{1:0.000}", y - b.eyeY, r); }
        for (float y = b.eyeY + 0.115f; y > b.eyeY + 0.06f; y -= 0.002f) least = Mathf.Min(least, Far(0f, y));
        for (float y = b.eyeY + 0.115f; y > b.eyeY + 0.045f && Far(0f, y) <= least + 0.0095f; y -= 0.002f) foot = y;
        Debug.Log(log.Append(" band foot ").Append((foot - b.eyeY).ToString("0.000")).ToString());

        // The strap, from button to button over the peak.
        (Vector3, Vector3)[] strap = Enumerable.Range(0, 21).Select(i => { float turn = Mathf.Lerp(-82f, 82f, i / 20f), y = foot + 0.006f + 0.006f * Mathf.Pow(Mathf.Abs(turn) / 82f, 2f); return (middle + Vector3.up * y + Way(turn) * (Far(turn, y) + 0.001f), Way(turn)); }).ToArray();
        f.Band(Chestnut, 0.0115f, 0.0032f, false, 0f, 1, strap);
        f.Band(ChestnutDark, 0.0135f, 0.0042f, false, 0f, 1, strap.Skip(12).Take(2).ToArray());
        foreach (int end in new[] { 0, 20 }) f.Lathe(Gilt, strap[end].Item1 + strap[end].Item2 * 0.002f, strap[end].Item2, 12, (0f, 0.0078f), (0.002f, 0.0076f), (0.0038f, 0.005f), (0.0044f, 0f));

        // The badge: a crown over a gun's wheel, the barrel across it, a scroll below.
        Vector3 On(float x, float y) { float turn = Mathf.Atan2(x, 0.1f) * Mathf.Rad2Deg; return middle + Vector3.up * y + Way(turn) * (Far(turn, y) + 0.003f); }
        float centre = foot + 0.029f;
        Vector3 hub = On(0f, centre) + Vector3.forward * 0.0015f;
        Vector3 Flat(float x, float y, float off = 0f) => hub + new Vector3(x, y, off - Mathf.Abs(x) * 0.12f);
        f.Lathe(Gilt, hub - Vector3.forward * 0.003f, Vector3.forward, 16, (0f, 0.0062f), (0.0026f, 0.006f), (0.003f, 0f));
        f.Ring(Gilt, hub, Vector3.forward, 0.0104f, 0.0016f, 18, 6);
        for (int i = 0; i < 4; i++) f.Turned(Gilt, hub, new Vector3(0.0018f, 0.0205f, 0.0022f), Quaternion.Euler(0f, 0f, i * 45f), 0.0004f);
        f.Lathe(Gilt, hub, Vector3.forward, 10, (0f, 0.0034f), (0.0026f, 0.0028f), (0.0032f, 0f));
        f.Sweep(Gilt, 8, 1f, Vector3.up, false, (Flat(-0.0245f, -0.0012f, 0.001f), 0.0016f, 0.0016f), (Flat(-0.006f, 0.0016f, 0.0032f), 0.0021f, 0.0021f), (Flat(0.01f, 0.004f, 0.0032f), 0.0026f, 0.0026f), (Flat(0.0165f, 0.005f, 0.002f), 0.0022f, 0.0022f));
        f.Sweep(Gilt, 8, 0.7f, Vector3.forward, false, Enumerable.Range(0, 11).Select(i => { float t = -1f + i / 5f; return (Flat(t * 0.023f, -0.0175f + 0.0062f * t * t, 0.0004f), 0.0034f, 0.0014f); }).ToArray());
        f.Sweep(Gilt, 8, 0.7f, Vector3.forward, false, Enumerable.Range(0, 7).Select(i => { float t = -1f + i / 3f; return (Flat(t * 0.0088f, 0.0138f, 0.0006f), 0.0019f, 0.0019f); }).ToArray());
        foreach (float x in new[] { -0.0066f, 0f, 0.0066f }) f.Ball(Gilt, Flat(x, 0.0182f, 0.0006f), x == 0f ? 0.0036f : 0.003f, 8, 5);
        f.Ball(Red, Flat(0f, 0.0168f, 0f), 0.0046f, 8, 5);
        f.Turned(Gilt, Flat(0f, 0.0238f, 0.0006f), new Vector3(0.0056f, 0.0018f, 0.0018f), Quaternion.identity, 0.0004f);
        f.Turned(Gilt, Flat(0f, 0.0238f, 0.0006f), new Vector3(0.0018f, 0.006f, 0.0018f), Quaternion.identity, 0.0004f);

        if (gold)
        {
            // Down each line from the band until the peak ends.
            Vector3 Peak(float turn, float back)
            {
                float edge = foot, last = Far(turn, foot);
                for (float y = foot; y > b.eyeY - 0.02f; y -= 0.001f) { float r = Far(turn, y); if (r < last - 0.004f) break; last = r; edge = y; }
                float high = Mathf.Lerp(edge + 0.0012f, foot, back);
                return middle + Vector3.up * high + Way(turn) * Far(turn, high);
            }

            f.Sweep(Gilt, 6, 0.8f, Vector3.up, false, Enumerable.Range(0, 25).Select(i => (Peak(-48f + i * 4f, 0.06f) + Vector3.up * 0.0012f, 0.0018f, 0.0018f)).ToArray());

            for (int i = -5; i <= 5; i++)
            {
                if (i == 0) { f.Ball(Gilt, Peak(0f, 0.38f) + new Vector3(0f, 0.0012f, 0.001f), 0.0032f, 8, 5); continue; }
                Vector3 leaf = Peak(i * 8f, 0.36f), next = Peak(i * 8f + 2f, 0.36f), up = (Peak(i * 8f, 0.6f) - Peak(i * 8f, 0.2f)).normalized, along = (next - leaf).normalized, out1 = Vector3.Cross(up, along).normalized;
                if (out1.y < 0f) out1 = -out1;
                leaf += out1 * 0.0009f;
                foreach (int lean in Sides) f.Turned(Gilt, leaf + up * lean * 0.0024f + along * lean * 0.001f, new Vector3(0.0104f, 0.0034f, 0.0016f), Quaternion.LookRotation(out1, up) * Quaternion.Euler(0f, 0f, lean * 24f * Mathf.Sign(i)), 0.0012f);
            }
        }

        Object.DestroyImmediate(cap);
        return f;
    }
}
