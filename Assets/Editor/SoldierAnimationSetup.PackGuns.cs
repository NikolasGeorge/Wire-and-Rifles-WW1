using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Everybody's guns, grenades and tools in the finish of the elites' (the user: "make the other weapons
// nicer like the other ones now"). The packs' own shapes, painted anew (Repaint in EliteGuns.cs, the
// picture of GunPaint.cs), shaded round where they are, with small parts put on them. Names, places and
// sizes of all parts stay as they were, so that hands, sights, reloads and what moves need no fitting.
// What is put on them is felt out on the gun itself (Surface), never typed in across it. The shotguns
// lose their rails for good, and the pump gun has a trench gun's ringed wooden pump (the user's wish).
// Batch PackGunsFromCommandLine makes all of them anew, over the old ones, puts them in the place of the
// packs' everywhere and renders pack-guns.png, -right, -far. It takes nothing else on: no fitting.
public static partial class SoldierAnimationSetup
{
    private const string GunsFolder = EquipmentFolder + "/Guns", V4 = "Assets/Low Poly Weapon Series V 4/Prefabs/Low Poly Series V 4 New/", Pack4 = "Assets/Low Poly Weapon Pack 4_WWII_1/Prefabs/";

    private static bool IsGrain(Color c) => c == Walnut || c == WalnutDark || c == Ebony;

    // One of them as the pack sells it.
    private sealed class Finish
    {
        public string name, source;
        public System.Func<string, Color, Vector3, Color> paint;
        public System.Action<Facets, Surface> parts;
        public string[] without = new string[0], leave = new string[0];
        public System.Func<string, Vector3, bool> cutAway;
        public float edge = 0.0026f, round = 0.66f;
        public bool stands;
        public bool another;    // a second gun out of the same one of the packs': takes nobody's place
        public string Path => GunsFolder + "/" + name + ".prefab";
    }

    // ---- Where its surface is ----

    private sealed class Surface
    {
        private readonly List<(Vector3 a, Vector3 b, Vector3 c, string part)> skin = new List<(Vector3 a, Vector3 b, Vector3 c, string part)>();
        private readonly Dictionary<string, (Vector3 a, Vector3 b, Vector3 c, Vector3 middle, float reach)[]> byPart = new Dictionary<string, (Vector3 a, Vector3 b, Vector3 c, Vector3 middle, float reach)[]>();
        public readonly List<string> missed = new List<string>();

        public Surface(GameObject gun, System.Func<string, bool> counts)
        {
            foreach (MeshFilter part in gun.GetComponentsInChildren<MeshFilter>(true))
            {
                if (part.sharedMesh == null || part.name.Contains("_LOD") && !part.name.EndsWith("_LOD0") || !counts(part.name)) continue;
                Vector3[] at = part.sharedMesh.vertices.Select(v => gun.transform.InverseTransformPoint(part.transform.TransformPoint(v))).ToArray();
                int[] all = part.sharedMesh.triangles;
                for (int i = 0; i < all.Length; i += 3) skin.Add((at[all[i]], at[all[i + 1]], at[all[i + 2]], part.name.Replace("_LOD0", "")));
            }
        }

        private (Vector3 a, Vector3 b, Vector3 c, Vector3 middle, float reach)[] On(string only)
        {
            if (byPart.TryGetValue(only ?? "", out var those)) return those;
            return byPart[only ?? ""] = skin.Where(t => only == null || t.part.EndsWith(only)).Select(t =>
            {
                Vector3 middle = (t.a + t.b + t.c) / 3f;
                float reach = Mathf.Max((t.a - middle).sqrMagnitude, Mathf.Max((t.b - middle).sqrMagnitude, (t.c - middle).sqrMagnitude));
                return (t.a, t.b, t.c, middle, reach * 1.01f + 1e-9f);
            }).ToArray();
        }

        // The first of it on this line; only: on parts whose name ends so (_LOD0 left out).
        public bool Hit(Vector3 from, Vector3 way, out Vector3 at, out Vector3 outward, string only = null)
        {
            float nearest = float.MaxValue;
            (at, outward) = (from, -way);

            way = way.normalized;

            foreach ((Vector3 a, Vector3 b, Vector3 c, Vector3 middle, float reach) in On(only))
            {
                if (Vector3.Cross(middle - from, way).sqrMagnitude > reach) continue;
                Vector3 p = (b - a) * 100f, q = (c - a) * 100f, cross = Vector3.Cross(way, q);
                float det = Vector3.Dot(p, cross);
                if (Mathf.Abs(det) < 1e-7f) continue;
                Vector3 s = (from - a) * 100f;
                float u = Vector3.Dot(s, cross) / det;
                if (u < -0.0001f || u > 1.0001f) continue;
                Vector3 r = Vector3.Cross(s, p);
                float v = Vector3.Dot(way, r) / det;
                if (v < -0.0001f || u + v > 1.0001f) continue;
                float far = Vector3.Dot(q, r) / det * 0.01f;
                if (far <= 0f || far >= nearest) continue;
                nearest = far;
                at = from + way * far;
                Vector3 flat = Vector3.Cross(p, q).normalized;
                outward = Vector3.Dot(flat, way) > 0f ? -flat : flat;
            }

            if (nearest == float.MaxValue) missed.Add(from.ToString("F3") + (only != null ? " on " + only : ""));
            return nearest < float.MaxValue;
        }

        public bool Side(int side, float z, float y, out Vector3 at, out Vector3 outward, string only = null) => Hit(new Vector3(side * 0.5f, y, z), Vector3.left * side, out at, out outward, only);
        public bool Below(float z, out Vector3 at, out Vector3 outward, string only = null) => Hit(new Vector3(0.0003f, -0.6f, z), Vector3.up, out at, out outward, only);
        public bool Above(float z, out Vector3 at, out Vector3 outward, string only = null, float x = 0.0003f) => Hit(new Vector3(x, 0.6f, z), Vector3.down, out at, out outward, only);
        public bool Behind(float y, out Vector3 at, out Vector3 outward) => Hit(new Vector3(0.0003f, y, -1.5f), Vector3.forward, out at, out outward);

        // Its end that way: the middle of the last few millimetres.
        public Vector3 End(string only, Vector3 way, float deep)
        {
            Vector3[] on = On(only).SelectMany(t => new[] { t.a, t.b, t.c }).ToArray();
            float most = on.Max(p => Vector3.Dot(p, way));
            Vector3[] last = on.Where(p => Vector3.Dot(p, way) > most - deep).ToArray();
            var size = new Bounds(last[0], Vector3.zero);
            foreach (Vector3 p in last) size.Encapsulate(p);
            return size.center;
        }
    }

    // Shaded round over the edges that are not sharp, large faces more than small ones: a flat stays
    // flat and its chamfer becomes a curve. Wood and steel never into each other. By corner of `all`.
    private static Vector3[] Eased(Vector3[] place, int[] all, Vector3[] flat, bool[] wooden, float sharp, System.Func<Vector3, Vector3> back)
    {
        var round = new Vector3[all.Length];

        foreach (var corner in Enumerable.Range(0, all.Length).GroupBy(i => (Vector3Int.RoundToInt(place[all[i]] * 20000f), wooden[i / 3])))
        {
            Vector3[] here = corner.Select(i => flat[i / 3]).Distinct().ToArray();

            foreach (int i in corner)
            {
                Vector3 own = flat[i / 3], sum = Vector3.zero;
                foreach (Vector3 other in here) if (Vector3.Dot(own.normalized, other.normalized) > sharp) sum += other;
                round[i] = back(sum == Vector3.zero ? Vector3.up : sum.normalized);
            }
        }

        return round;
    }

    private sealed partial class Facets
    {
        // Chequering that lies on whatever is under it; `on` gives the place for u and v (0 to 1).
        public void ChequeredOver(Color colour, System.Func<float, float, (Vector3 at, Vector3 outward)?> on, int across, int down, float high)
        {
            var grid = new (Vector3 at, Vector3 outward)?[across + 1, down + 1];
            for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) grid[i, j] = on(i / (float)across, j / (float)down);

            for (int i = 0; i < across; i++)
            for (int j = 0; j < down; j++)
            {
                float u = (i + 0.5f) / across * 2f - 1f, v = (j + 0.5f) / down * 2f - 1f;
                if (Mathf.Abs(u) + Mathf.Abs(v) > 1.62f) continue; // its corners taken off
                var c = new[] { grid[i, j], grid[i + 1, j], grid[i + 1, j + 1], grid[i, j + 1] };
                if (c.Any(p => p == null)) continue;
                Vector3 outward = (c[0].Value.outward + c[1].Value.outward + c[2].Value.outward + c[3].Value.outward).normalized;
                Vector3[] low = c.Select(p => p.Value.at + outward * 0.0002f).ToArray();
                Vector3 middle = (low[0] + low[1] + low[2] + low[3]) * 0.25f, top = middle + outward * high;
                for (int k = 0; k < 4; k++) Face(k == 0 || k == 3 ? Rubbed(colour) : colour, (low[k] + low[(k + 1) % 4]) * 0.5f - middle + outward * high, low[k], low[(k + 1) % 4], top, top);
            }
        }

        // A line cut into a surface.
        public void Stroke(Color colour, (Vector3 at, Vector3 outward) a, (Vector3 at, Vector3 outward) b, float thick)
        {
            Vector3 up = (a.outward + b.outward).normalized, along = (b.at - a.at).normalized, side = Vector3.Cross(up, along) * thick * 0.5f, off = up * 0.00035f;
            Face(colour, up, a.at - side + off - along * thick * 0.3f, a.at + side + off - along * thick * 0.3f, b.at + side + off + along * thick * 0.3f, b.at - side + off + along * thick * 0.3f);
        }
    }

    // ---- Small parts, wherever the surface is ----

    private static void Screws(Facets f, Surface on, float radius, params (float z, float y)[] at) { foreach (int side in Sides) ScrewsAt(f, on, side, radius, null, at); }

    private static void ScrewsAt(Facets f, Surface on, int side, float radius, string only, params (float z, float y)[] at)
    {
        foreach ((float z, float y) in at) if (on.Side(side, z, y, out Vector3 p, out Vector3 outward, only)) f.Screw(Worn, p, outward, radius, z * 700f + y * 900f);
    }

    // A round of steel or brass let into the wood, over the packs' six-sided one.
    private static void Medal(Facets f, Surface on, Color colour, float z, float y, float radius, bool hollow = false)
    {
        foreach (int side in Sides)
        {
            if (!on.Side(side, z, y, out Vector3 p, out _)) continue;
            Vector3 way = Vector3.right * side;
            f.Lathe(colour, p - way * 0.004f, way, 22, (0f, radius), (0.0046f, radius), (0.0056f, radius * 0.9f));
            if (hollow) { f.Lathe(Dark, p + way * 0.0011f, way, 16, (0f, radius * 0.46f), (0.0007f, radius * 0.46f)); f.Ring(Worn, p + way * 0.0017f, way, radius * 0.48f, 0.0009f, 18, 6); }
            else f.Screw(Worn, p + way * 0.0014f, way, radius * 0.3f, 35f);
        }
    }

    // Two screws in the butt, and the little door for the oil bottle between them.
    private static void Butt(Facets f, Surface on, float low, float high, bool door = true)
    {
        foreach (float y in new[] { low, high }) if (on.Behind(y, out Vector3 p, out Vector3 outward)) f.Screw(Worn, p, outward, 0.0048f, y * 900f);
        if (!door || !on.Behind(Mathf.Lerp(low, high, 0.62f), out Vector3 at, out Vector3 back)) return;
        Quaternion turn = Quaternion.LookRotation(back, Vector3.up);
        f.Turned(Iron, at, new Vector3(0.0165f, 0.03f, 0.0024f), turn, 0.0008f);
        f.Lathe(Dark, at + back * 0.0008f + turn * new Vector3(0f, 0.008f, 0f), back, 12, (0f, 0.0032f), (0.0008f, 0.0032f));
    }

    private static void SlingUnder(Facets f, Surface on, float z, float size = 0.011f) { if (on.Below(z, out Vector3 at, out _)) SlingLoop(f, at + Vector3.up * 0.001f, size); }

    // The crown of a barrel and the dark in it.
    private static void Muzzle(Facets f, float y, float z, float radius, float bore, Color? colour = null)
    {
        f.Lathe(colour ?? Worn, new Vector3(0f, y, z - 0.003f), Vector3.forward, 20, (0f, radius), (0.0038f, radius), (0.0052f, radius * 0.86f));
        f.Lathe(Dark, new Vector3(0f, y, z + 0.0016f), Vector3.forward, 14, (0f, bore), (0.0009f, bore));
    }

    // The knob of a bolt, round.
    private static void Knob(Facets f, Surface on, string part, Vector3 way, float radius)
    {
        Vector3 end = on.End(part, way.normalized, 0.004f);
        f.Part("on " + part).Ball(Worn, end - way.normalized * radius * 0.5f, radius, 16, 10);
    }

    // On both sides of a grip or a fore-end: its corners in turn, seen from the side (length, height).
    private static void Chequers(Facets f, Surface on, Color wood, int across, int down, float high, string only, params (float z, float y)[] corners)
    {
        Vector2 C(int i) => new Vector2(corners[i].z, corners[i].y);

        foreach (int side in Sides)
        {
            f.ChequeredOver(wood, (u, v) =>
            {
                Vector2 p = Vector2.Lerp(Vector2.Lerp(C(0), C(1), u), Vector2.Lerp(C(3), C(2), u), v);
                return on.Side(side, p.x, p.y, out Vector3 at, out Vector3 outward, only) ? (at, outward) : ((Vector3, Vector3)?)null;
            }, across, down, high);
        }
    }

    // Lines on its side through these (length, height), as it goes up and down there.
    private static void Line(Facets f, Surface on, int side, Color colour, float thick, int steps, string only, params (float z, float y)[] through)
    {
        List<Vector3> rough = steps > 1 && through.Length > 2 ? Facets.Curve(through.Select(p => new Vector3(0f, p.y, p.z)).ToArray(), steps) : through.Select(p => new Vector3(0f, p.y, p.z)).ToList();
        (Vector3 at, Vector3 outward)? last = null;

        // In short pieces: it lies on what is round, not through it.
        var way = new List<Vector3> { rough[0] };
        for (int i = 1; i < rough.Count; i++) { int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(rough[i - 1], rough[i]) / 0.002f)); for (int k = 1; k <= n; k++) way.Add(Vector3.Lerp(rough[i - 1], rough[i], k / (float)n)); }

        foreach (Vector3 p in way)
        {
            if (!on.Side(side, p.z, p.y, out Vector3 at, out Vector3 outward, only)) { last = null; continue; }
            if (last != null && Mathf.Abs(at.x - last.Value.at.x) < 0.006f) f.Stroke(colour, last.Value, (at, outward), thick);
            last = (at, outward);
        }
    }

    // Figures struck into the steel: a number, a year.
    private static readonly Dictionary<char, (float x, float y)[]> figures = new Dictionary<char, (float x, float y)[]>
    {
        ['0'] = new[] { (0f, 0.2f), (0.25f, 0f), (0.75f, 0f), (1f, 0.2f), (1f, 0.8f), (0.75f, 1f), (0.25f, 1f), (0f, 0.8f), (0f, 0.2f) },
        ['1'] = new[] { (0.2f, 0.75f), (0.6f, 1f), (0.6f, 0f) },
        ['2'] = new[] { (0f, 0.8f), (0.25f, 1f), (0.75f, 1f), (1f, 0.8f), (1f, 0.6f), (0f, 0f), (1f, 0f) },
        ['3'] = new[] { (0f, 1f), (1f, 1f), (0.45f, 0.58f), (1f, 0.4f), (1f, 0.15f), (0.7f, 0f), (0.2f, 0f), (0f, 0.15f) },
        ['4'] = new[] { (0.75f, 0f), (0.75f, 1f), (0f, 0.3f), (1f, 0.3f) },
        ['5'] = new[] { (1f, 1f), (0.1f, 1f), (0.05f, 0.55f), (0.7f, 0.6f), (1f, 0.4f), (1f, 0.2f), (0.7f, 0f), (0.2f, 0f), (0f, 0.12f) },
        ['6'] = new[] { (0.9f, 1f), (0.3f, 0.8f), (0f, 0.4f), (0f, 0.2f), (0.25f, 0f), (0.75f, 0f), (1f, 0.2f), (1f, 0.4f), (0.75f, 0.55f), (0.05f, 0.45f) },
        ['7'] = new[] { (0f, 1f), (1f, 1f), (0.35f, 0f) },
        ['8'] = new[] { (0.5f, 0.53f), (0.1f, 0.75f), (0.3f, 1f), (0.7f, 1f), (0.9f, 0.75f), (0.5f, 0.53f), (0f, 0.25f), (0.25f, 0f), (0.75f, 0f), (1f, 0.25f), (0.5f, 0.53f) },
        ['9'] = new[] { (0.1f, 0f), (0.7f, 0.2f), (1f, 0.6f), (1f, 0.8f), (0.75f, 1f), (0.25f, 1f), (0f, 0.8f), (0f, 0.6f), (0.25f, 0.45f), (0.95f, 0.55f) }
    };

    private static void Struck(Facets f, Surface on, int side, float z, float y, string number, float high, string only = null)
    {
        float wide = high * 0.58f, step = high * 0.86f, start = -(number.Length * step - (step - wide)) * 0.5f;

        for (int n = 0; n < number.Length; n++)
        {
            if (!figures.TryGetValue(number[n], out (float x, float y)[] lines)) continue;
            Line(f, on, side, Dark, high * 0.15f, 1, only, lines.Select(p => (z + side * (start + n * step + p.x * wide), y + (p.y - 0.5f) * high)).ToArray());
        }
    }

    // Grooves for the thumb: so many upright lines.
    private static void Grooves(Facets f, Surface on, float from, float to, float low, float high, int lines, string only = null, float leans = 0f)
    {
        foreach (int side in Sides)
        for (int i = 0; i < lines; i++)
        {
            float z = Mathf.Lerp(from, to, i / (lines - 1f));
            Line(f, on, side, Dark, 0.0009f, 1, only, (z, low), (z + leans * 0.5f, (low + high) * 0.5f), (z + leans, high));
        }
    }

    // ---- The guns ----

    private static bool Brown(Color seen) => IsWood(seen) && seen.r < 0.5f;
    private static Color ByPart(string part, Color otherwise, params (string end, Color of)[] ends)
    {
        part = part.Replace("_LOD0", "").Replace("_LOD2", "");
        foreach ((string end, Color of) in ends) if (part.EndsWith(end)) return of;
        return otherwise;
    }

    private static Finish[] Finishes
    {
        get
        {
            const string gun = Ww1 + "Weapons/";
            Color Gewehr(string part, Color seen, Vector3 at) =>
                part.Contains("Shutter") ? Worn : part.Contains("Trigger") ? Worn : Brown(seen) ? WalnutDark : at.z < -0.59f ? Iron : at.z > 0.43f && at.z < 0.49f || at.z > 0.235f && at.z < 0.255f || at.y > 0.022f && at.z > -0.05f && at.z < 0.07f ? Iron : at.z > 0.48f && at.y < -0.008f ? Worn : Steel;
            return new[]
            {
                // The Allies' in walnut and brass, the Germans' darker, all steel.
                new Finish { name = "LeeEnfield", source = gun + "Wep_Rifle_LeeEnfield_01.prefab", parts = LeeEnfieldParts, paint = (part, seen, at) =>
                    part.Contains("Shutter") ? Worn : part.Contains("Trigger") ? Worn : Brown(seen) ? Walnut : at.z < -0.53f ? Brass : at.z > 0.52f || at.z > 0.25f && at.z < 0.275f || at.y < -0.032f && at.z > -0.25f && at.z < -0.19f ? Iron : at.y > 0.03f && at.z > 0f ? Iron : Steel },
                new Finish { name = "Gewehr98", source = gun + "Wep_Rifle_Gewehr_98_01.prefab", parts = Gewehr98Parts, paint = Gewehr },
                // The German Scout's (the bolt actions belong to their side, the user's wish).
                new Finish { name = "ScopedGewehr98", source = gun + "Wep_Rifle_Gewehr_98_01.prefab", parts = ScopedGewehr98Parts, paint = Gewehr, another = true },
                new Finish { name = "K98k", source = Pack4 + "Weapons/WWII_Recon_A.prefab", parts = K98kParts, paint = (part, seen, at) =>
                    Brown(seen) ? WalnutDark : ByPart(part, at.z < -0.39f || at.z > 0.6f && at.y > 0.02f && at.z < 0.8f ? Iron : Steel, ("_Bolt", Worn), ("_Bolt_Part", Worn), ("_Trigger", Worn), ("_Sight", Iron)) },
                new Finish { name = "Springfield", source = V4 + "Weapons/WWII_Recon_B.prefab", parts = SpringfieldParts, leave = new[] { "_Lens" }, paint = (part, seen, at) =>
                    part.EndsWith("_Receiver") && seen.grayscale < 0.05f && at.z > -0.385f && at.z < 0.83f ? Walnut : ByPart(part, at.z < -0.375f || at.z > 0.5f && at.z < 0.86f ? Iron : Steel, ("_Bolt", Worn), ("_Bolt_Part", Worn), ("_Trigger", Worn), ("_Rail", Iron), ("_Optic", seen.grayscale < 0.05f ? Dark : Steel)) },
                new Finish { name = "Carbine", source = V4 + "Weapons/WWII_Rifle_A.prefab", parts = CarbineParts, edge = 0.0018f, paint = (part, seen, at) =>
                    Brown(seen) ? Walnut : ByPart(part, at.z < -0.41f ? Iron : Steel, ("_Bolt", Worn), ("Part", Worn), ("_Trigger", Worn), ("_Sight", Iron), ("_Mag", Iron)) },
                new Finish { name = "Garand", source = V4 + "Weapons/WWII_Rifle_B.prefab", parts = GarandParts, edge = 0.0018f, paint = (part, seen, at) =>
                    seen.grayscale < 0.05f && at.z < 0.737f && (part.EndsWith("_Receiver") || part.EndsWith("_Barrel") && new Vector2(at.x, at.y - 0.0645f).magnitude > 0.0115f && at.y > 0.05f) ? at.z < -0.375f ? Iron : Walnut : ByPart(part, at.z < -0.375f ? Iron : Steel, ("_Bolt", Worn), ("Part", Worn), ("_Trigger", Worn)) },
                new Finish { name = "Bar", source = V4 + "Weapons/WWII_LMG_B.prefab", parts = BarParts, edge = 0.0018f, paint = (part, seen, at) =>
                    part.EndsWith("_Stock") ? seen.grayscale < 0.3f && seen.grayscale > 0.2f && at.z > -0.3f ? Walnut : Iron
                    : part.EndsWith("_BarrelGuard") ? seen.grayscale > 0.3f ? Iron : Walnut
                    : part.EndsWith("_CarryGuard") ? seen.grayscale < 0.05f ? Walnut : Worn
                    : ByPart(part, seen.grayscale > 0.45f ? Worn : Steel, ("_Bolt", Worn), ("_Trigger", Worn), ("_Sight", Iron), ("_Sight_Part", Worn), ("_Mag", Iron), ("_Bipod", Iron), ("_Left", Iron), ("_Right", Iron)) },
                // No rail on either; the pump gun's own pump goes, ours hangs on what is left of it.
                new Finish { name = "PumpGun", source = "Assets/Low Poly ShotGun Weapon Pack 1/Prefabs/Weapons/ShotGun_B.prefab", parts = PumpGunParts, without = new[] { "_Rail" }, cutAway = (part, at) => part.EndsWith("_BarrelGuard"), paint = (part, seen, at) =>
                    part.EndsWith("_Stock") && at.z > -0.341f + (0.011f - at.y) * 0.116f ? Walnut : ByPart(part, Steel, ("_Stock", Leather), ("_Trigger", Worn), ("_Sight_Back", Iron), ("_Sight_Forward", Iron), ("_Mag", Steel), ("_Receiver", Iron)) },
                new Finish { name = "HuntingGun", source = "Assets/Low Poly ShotGun Weapon Pack 1/Prefabs/Weapons/ShotGun_E.prefab", parts = HuntingGunParts, without = new[] { "_Rail" }, paint = (part, seen, at) =>
                    part.EndsWith("_Bolt") || part.EndsWith("_Trigger") ? Brass : Brown(seen) ? Walnut : part.EndsWith("_Receiver") ? at.z < -0.37f ? Leather : Worn : ByPart(part, Steel, ("_BarrelGuard", Worn)) },
                new Finish { name = "Lewis", source = LewisPath, parts = LewisParts, paint = (part, seen, at) =>
                    part.Contains("Bipod") ? Iron : part.Contains("Trigger") ? Worn : part.Contains("Magazine") ? Iron : Brown(seen) ? Walnut : at.z < -0.635f ? Iron : at.z > 0.375f && at.z < 0.41f || at.z > 0.44f && at.z < 0.46f || at.z > 0.62f || at.z > -0.03f && at.z < 0.045f ? Iron : at.z < -0.24f && at.y > 0.035f ? Iron : Steel },
                new Finish { name = "Maxim", source = gun + "Wep_MG_MG_08_01.prefab", parts = MaximParts, paint = (part, seen, at) =>
                    part.Contains("Magazine") ? seen.r > 0.5f ? Brass : IsWood(seen) ? Leather : Iron : part.Contains("Bipod") ? Iron : part.Contains("Trigger") ? Worn : Brown(seen) ? WalnutDark : at.z > 0.51f && at.y < 0.08f ? Iron : at.z < 0.04f ? Iron : Steel },
                new Finish { name = "Mg42", source = Pack4 + "Weapons/WWII_LMG_A.prefab", parts = Mg42Parts, edge = 0.0018f, paint = (part, seen, at) =>
                    Brown(seen) && (part.EndsWith("_Stock") || part.EndsWith("_Receiver") && at.y < 0.03f) ? WalnutDark : ByPart(part, Steel, ("_Bolt", Worn), ("_Trigger", Worn), ("_Muzzle", Iron), ("_Cover", Iron), ("_Sight", Iron), ("_Bipod", Iron), ("_Left", Iron), ("_Right", Iron)) },
                new Finish { name = "Mp18", source = Mp18Path, parts = Mp18Parts, paint = (part, seen, at) =>
                    part.Contains("Slider") || part.Contains("Trigger") ? Worn : part.Contains("Magazine") ? Iron : Brown(seen) ? WalnutDark : at.z < -0.405f || at.y < -0.028f ? Iron : at.y > 0.045f && at.z < 0.1f || at.z > 0.4f ? Iron : Steel },
                new Finish { name = "Mp40", source = Pack4 + "Weapons/WWII_SMG_A.prefab", parts = Mp40Parts, edge = 0.0018f, paint = (part, seen, at) =>
                    Brown(seen) ? Ebony : ByPart(part, Steel, ("_Bolt", Worn), ("_Trigger", Worn), ("_Sight", Iron), ("_Stock", Iron), ("_Receiver", Iron)) },
                new Finish { name = "Thompson", source = V4 + "Weapons/WWII_SMG_B.prefab", parts = ThompsonParts, edge = 0.0018f, paint = (part, seen, at) =>
                    seen.grayscale > 0.5f ? Worn : seen.grayscale < 0.05f && (part.EndsWith("_Stock") && at.z > -0.468f || part.EndsWith("_Grip")) || part.EndsWith("_BarrelGuard") ? Walnut : ByPart(part, Steel, ("_Bolt", Worn), ("_Trigger", Worn), ("_Sight", Iron), ("_Stock", Iron), ("_Mag", Iron)) },
                // Paler wood and plain grips: the elite's has the dark ones.
                new Finish { name = "Stg44", source = Pack4 + "Weapons/WWII_AR_A.prefab", parts = Stg44Parts, edge = 0.0017f, paint = (part, seen, at) => Brown(seen) ? Walnut : SturmgewehrSteel(part, at) == Worn ? Worn : SturmgewehrSteel(part, at) == Iron ? Steel : Iron },
                new Finish { name = "Luger", source = Pack4 + "Weapons/WWII_Pistol_A.prefab", parts = LugerParts, edge = 0.0013f, paint = (part, seen, at) =>
                    Brown(seen) ? WalnutDark : ByPart(part, Steel, ("_Trigger", Worn), ("_Bolt", Iron), ("_Bolt_Part", Worn), ("_Bolt_Part_2", Iron), ("_Mag", Worn)) },
                new Finish { name = "M1911", source = M1911Path, parts = M1911Parts, edge = 0.0013f, paint = (part, seen, at) =>
                    part.Contains("Magazine") ? seen.r > 0.42f && IsWood(seen) ? Brass : Worn : part.Contains("Hammer") || part.Contains("Trigger") ? Worn : Brown(seen) ? Walnut : part.Contains("Slider") ? Steel : Iron },
                new Finish { name = "C96", source = C96Path, parts = C96Parts, edge = 0.0013f, paint = (part, seen, at) =>
                    part.Contains("Slider") || part.Contains("Trigger") ? Worn : Brown(seen) ? WalnutDark : at.y > 0.062f && at.z > 0.1f && at.z < 0.225f ? Steel : at.y > 0.07f ? Iron : Steel },

                // Along y: their grain goes up.
                new Finish { name = "Mills", source = gun + "Wep_Grenade_Mills_01.prefab", parts = MillsParts, stands = true, edge = 0.0022f, round = 0.8f, paint = (part, seen, at) =>
                    part.Contains("Clip") || part.Contains("Trigger") ? Worn : IsWood(seen) ? Brass : seen.grayscale > 0.35f && at.y > 0.103f ? Worn : at.y < 0.0065f ? Brass : Iron },
                new Finish { name = "StickGrenade", source = gun + "Wep_Grenade_Stielhandgranate_01.prefab", parts = StickParts, stands = true, round = 0.6f, paint = (part, seen, at) => IsWood(seen) ? Walnut : at.y < 0.03f ? Worn : Iron },
                new Finish { name = "Pickaxe", source = gun + "Wep_Melee_Pickaxe_01.prefab", parts = PickaxeParts, stands = true, round = 0.6f, paint = (part, seen, at) => IsWood(seen) ? Walnut : Mathf.Abs(at.z) > 0.165f ? Worn : Iron },
                new Finish { name = "Club", source = gun + "Wep_Melee_Baton_02.prefab", parts = ClubParts, stands = true, round = 0.6f, paint = (part, seen, at) => IsWood(seen) ? Walnut : new Vector2(at.x, at.z).magnitude > 0.029f || at.y > 0.388f ? Worn : Iron },
                new Finish { name = "BayonetAllied", source = gun + "Wep_Melee_Dacksword_01.prefab", stands = true, edge = 0.0035f, round = 0.94f, paint = (part, seen, at) => IsWood(seen) ? Walnut : at.y > 0.07f ? Worn : Brass },
                new Finish { name = "BayonetCentral", source = gun + "Wep_Melee_Knife_03.prefab", stands = true, edge = 0.0035f, round = 0.94f, paint = (part, seen, at) => IsWood(seen) ? WalnutDark : at.y > 0.078f ? Worn : Iron },
                new Finish { name = "Shovel", source = V4 + "Close Combat/Shovel_A.prefab", parts = ShovelParts, round = 0.7f, paint = (part, seen, at) => at.z < 0.325f && seen.grayscale < 0.05f ? Walnut : at.z > 0.385f && seen.grayscale < 0.5f ? Iron : seen.grayscale > 0.5f ? Worn : Steel }
            };
        }
    }

    private static void LeeEnfieldParts(Facets f, Surface on)
    {
        Medal(f, on, Brass, -0.503f, -0.094f, 0.0125f);
        Butt(f, on, -0.128f, -0.055f);
        Screws(f, on, 0.005f, (0.181f, 0.0035f));
        Screws(f, on, 0.0042f, (-0.232f, -0.013f), (0.2635f, 0.004f), (0.5445f, -0.002f));
        SlingUnder(f, on, 0.2635f);
        SlingUnder(f, on, -0.455f);
        Knob(f, on, "Shutter_01", new Vector3(1f, -0.35f, 0f), 0.0082f);
        Muzzle(f, on.End("LeeEnfield_01", Vector3.forward, 0.002f).y, 0.568f, 0.0088f, 0.0042f);
        ScrewsAt(f, on, -1, 0.0036f, "LeeEnfield_01", (-0.118f, 0.018f), (-0.205f, 0.012f));
        Struck(f, on, 1, -0.236f, 0.006f, "1916", 0.0056f);
        Struck(f, on, -1, -0.156f, -0.05f, "4482", 0.0062f, "LeeEnfield_01");
    }

    private static void Gewehr98Parts(Facets f, Surface on)
    {
        Medal(f, on, Iron, -0.475f, -0.072f, 0.0128f);
        Butt(f, on, -0.135f, -0.055f, false);
        Screws(f, on, 0.0058f, (-0.105f, -0.014f));
        Screws(f, on, 0.004f, (0.246f, -0.004f), (0.4635f, 0.002f));
        SlingUnder(f, on, 0.246f, 0.012f);
        SlingUnder(f, on, -0.46f, 0.012f);
        Muzzle(f, 0.0108f, 0.63f, 0.0086f, 0.0042f);
        ScrewsAt(f, on, -1, 0.0036f, "Gewehr_98_01", (-0.222f, 0.012f));
        Struck(f, on, -1, -0.1165f, 0.0125f, "1917", 0.0062f, "Gewehr_98_01");
        Struck(f, on, 1, -0.1165f, 0.0125f, "7106", 0.005f, "Gewehr_98_01");
        // How far, on the hump of the sight.
        for (int i = 0; i < 6; i++) if (on.Above(-0.012f - i * 0.0052f, out Vector3 p, out Vector3 up)) f.Stroke(Worn, (p - Vector3.right * 0.004f, up), (p + Vector3.right * 0.004f, up), 0.0008f);
    }

    public const string ScopedGewehrPath = GunsFolder + "/ScopedGewehr98.prefab", LeeEnfieldPath = GunsFolder + "/LeeEnfield.prefab";

    // The same with a telescope of its time, on two mounts over the bolt.
    private static void ScopedGewehr98Parts(Facets f, Surface on)
    {
        Gewehr98Parts(f, on);
        float Low(float z) => on.Above(z, out Vector3 p, out _) ? p.y - 0.004f : 0.026f;
        Telescope(f, new Vector3(0f, 0.067f, -0.14f), 0.86f, (-0.252f, Low(-0.252f)), (-0.113f, Low(-0.113f)));
    }

    private static void K98kParts(Facets f, Surface on)
    {
        Medal(f, on, Iron, -0.252f, -0.031f, 0.0205f, true);
        Butt(f, on, -0.115f, -0.02f, false);
        Screws(f, on, 0.0088f, (0.228f, 0.0425f));
        Screws(f, on, 0.0048f, (0.805f, 0.0595f), (0.666f, 0.063f));
        SlingUnder(f, on, 0.666f, 0.012f);
        Muzzle(f, 0.0765f, 1.005f, 0.0102f, 0.0048f);
        Knob(f, on, "_Bolt_Part", new Vector3(1f, -0.6f, 0f), 0.0098f);
        Struck(f, on, -1, 0.236f, 0.0825f, "1918", 0.0068f, "_Receiver");
        Struck(f, on, 1, 0.236f, 0.0825f, "3350", 0.0056f, "_Receiver");
    }

    private static void SpringfieldParts(Facets f, Surface on)
    {
        Butt(f, on, -0.095f, 0.005f);
        Screws(f, on, 0.0062f, (0.2235f, 0.0455f), (0.0705f, 0.034f));
        Screws(f, on, 0.0042f, (0.8565f, 0.0615f), (0.5355f, 0.055f));
        Medal(f, on, Iron, -0.3f, -0.035f, 0.0105f);
        Muzzle(f, 0.074f, 0.962f, 0.0106f, 0.0046f);
        Knob(f, on, "_Bolt_Part", new Vector3(1f, -0.6f, 0f), 0.0094f);
        Chequers(f, on, Walnut, 15, 9, 0.0011f, "_Receiver", (-0.03f, 0.028f), (-0.088f, 0.012f), (-0.084f, -0.018f), (-0.022f, 0.0f));
        // Round the telescope: ribs to turn it by, the ends of its tube.
        Vector3 axis = new Vector3(-0.002f, 0.1245f, 0f);
        for (int i = 0; i < 7; i++) f.Ring(i % 2 == 0 ? Worn : Iron, axis + Vector3.forward * (0.012f + i * 0.0042f), Vector3.forward, 0.0128f, 0.0014f, 20, 5);
        f.Ring(Worn, axis + Vector3.forward * 0.3525f, Vector3.forward, 0.0122f, 0.0014f, 22, 6);
        f.Ring(Worn, axis + Vector3.forward * -0.0235f, Vector3.forward, 0.0142f, 0.0016f, 22, 6);
        Struck(f, on, -1, 0.255f, 0.078f, "1903", 0.0066f, "_Receiver");
        Struck(f, on, -1, 0.16f, 0.125f, "2671", 0.0056f, "_Optic");
    }

    private static void CarbineParts(Facets f, Surface on)
    {
        Butt(f, on, -0.105f, -0.03f, false);
        Screws(f, on, 0.0046f, (0.503f, 0.018f));
        ScrewsAt(f, on, -1, 0.0034f, null, (0.1005f, -0.0115f), (0.0165f, -0.006f));
        ScrewsAt(f, on, 1, 0.0034f, null, (0.1005f, -0.0115f), (0.0165f, -0.006f));
        foreach (float z in new[] { 0.2295f, 0.2415f }) ScrewsAt(f, on, -1, 0.0022f, null, (z, 0.082f));
        Muzzle(f, 0.0645f, 0.785f, 0.0098f, 0.0044f);
        Chequers(f, on, Walnut, 13, 9, 0.001f, "_Receiver", (-0.05f, 0.036f), (-0.1f, 0.01f), (-0.106f, -0.03f), (-0.062f, -0.012f));
        Struck(f, on, -1, 0.15f, -0.055f, "15", 0.007f, "_Mag");
        Struck(f, on, 1, 0.045f, 0.068f, "5120", 0.0052f, "_Receiver");
    }

    private static void GarandParts(Facets f, Surface on)
    {
        Butt(f, on, -0.095f, -0.005f);
        foreach (int side in Sides)
        {
            if (!on.Side(side, 0.046f, 0.0945f, out Vector3 p, out _)) continue;
            f.Lathe(Iron, p - Vector3.right * side * 0.003f, Vector3.right * side, 22, (0f, 0.0088f), (0.0052f, 0.0088f), (0.0062f, 0.0078f));
            f.Ring(Worn, p + Vector3.right * side * 0.0014f, Vector3.right * side, 0.0088f, 0.0009f, 22, 4);
            f.Screw(Worn, p + Vector3.right * side * 0.0034f, Vector3.right * side, 0.0048f, 20f);
        }
        Screws(f, on, 0.0042f, (0.527f, 0.052f), (0.06f, -0.006f));
        Muzzle(f, 0.0845f, 0.926f, 0.0098f, 0.0046f);
        Chequers(f, on, Walnut, 15, 9, 0.001f, "_Receiver", (-0.028f, 0.042f), (-0.076f, 0.018f), (-0.082f, -0.026f), (-0.03f, -0.004f));
        Struck(f, on, -1, 0.09f, 0.082f, "30", 0.0066f, "_Receiver");
        Struck(f, on, 1, 0.02f, 0.076f, "1936", 0.0056f, "_Receiver");
    }

    private static void BarParts(Facets f, Surface on)
    {
        Screws(f, on, 0.0052f, (-0.045f, 0.022f));
        ScrewsAt(f, on, -1, 0.0052f, "_Receiver", (0.2875f, 0.0165f), (0.1575f, 0.0165f), (0.056f, 0.0195f));
        ScrewsAt(f, on, 1, 0.0052f, "_Receiver", (0.2875f, 0.0165f), (0.1575f, 0.0165f), (0.056f, 0.0195f), (0.23f, 0.075f));
        Muzzle(f, 0.0705f, 1.038f, 0.0126f, 0.0052f);
        // The fore-end of the first ones was chequered.
        Chequers(f, on, Walnut, 26, 8, 0.0011f, "_BarrelGuard", (0.505f, 0.046f), (0.322f, 0.046f), (0.322f, 0.008f), (0.5f, 0.012f));
        SlingUnder(f, on, -0.19f);
        Struck(f, on, -1, 0.236f, 0.077f, "1918", 0.0072f, "_Receiver");
        Struck(f, on, -1, 0.22f, -0.045f, "20", 0.0088f, "_Mag");
        Struck(f, on, 1, 0.1f, 0.066f, "60713", 0.0062f, "_Receiver");
    }

    private static void PumpGunParts(Facets f, Surface on)
    {
        // Ringed like a cob of maize, round the tube, steel at either end.
        const float y = 0.0088f, from = 0.3335f, to = 0.5085f;
        const int rings = 13;
        Facets pump = f.Part("on ShotGun_B_BarrelGuard");
        var cuts = new List<(float z, float y, float wide, float high)> { (from, y, 0.0182f, 0.0178f) };

        for (int i = 0; i < rings; i++)
        {
            float a = Mathf.Lerp(from, to, i / (float)rings), each = (to - from) / rings;
            cuts.Add((a + each * 0.12f, y, 0.0196f, 0.0192f));
            cuts.Add((a + each * 0.3f, y, 0.0212f, 0.0208f));
            cuts.Add((a + each * 0.7f, y, 0.0212f, 0.0208f));
            cuts.Add((a + each * 0.88f, y, 0.0196f, 0.0192f));
        }

        cuts.Add((to, y, 0.0182f, 0.0178f));
        pump.Stock(Walnut, 18, 0.9f, cuts.ToArray());
        foreach (float z in new[] { from - 0.0055f, to - 0.0005f }) pump.Lathe(Iron, new Vector3(0f, y, z), Vector3.forward, 20, (0f, 0.0184f), (0.001f, 0.0192f), (0.0055f, 0.0192f), (0.0065f, 0.0184f));
        foreach (int side in Sides) pump.Turned(Iron, new Vector3(side * 0.0122f, y, 0.272f), new Vector3(0.0024f, 0.0088f, 0.12f), Quaternion.identity, 0.0008f);

        Butt(f, on, -0.115f, -0.03f, false);
        Screws(f, on, 0.0052f, (0.0797f, 0.012f), (0.0252f, 0.012f), (0.187f, 0.043f));
        Screws(f, on, 0.0038f, (0.1f, -0.0065f));
        SlingUnder(f, on, -0.285f);
        Chequers(f, on, Walnut, 15, 10, 0.0011f, "_Stock", (-0.03f, 0.03f), (-0.088f, 0.006f), (-0.092f, -0.044f), (-0.046f, -0.014f));
        Muzzle(f, 0.0425f, 0.715f, 0.0136f, 0.0088f);
        f.Lathe(Worn, new Vector3(0f, 0.0105f, 0.697f), Vector3.forward, 18, (0f, 0.0112f), (0.004f, 0.0112f), (0.0056f, 0.0096f));
        // Holes to cool it by, along the top of the barrel's guard: a trench gun's.
        for (int i = 0; i < 7; i++) if (on.Above(0.405f + i * 0.03f, out Vector3 p, out Vector3 up, "_Barrel")) f.Lathe(Dark, p - up * 0.0012f, up, 12, (0f, 0.0036f), (0.0014f, 0.0036f));
        Struck(f, on, -1, 0.15f, 0.028f, "12", 0.0086f, "_Receiver");
        Struck(f, on, 1, 0.05f, 0.03f, "1897", 0.0064f, "_Receiver");
    }

    private static void HuntingGunParts(Facets f, Surface on)
    {
        Screws(f, on, 0.0046f, (0.137f, 0.0145f), (0.095f, 0.017f));
        Chequers(f, on, Walnut, 16, 10, 0.001f, "_Receiver", (-0.028f, 0.026f), (-0.082f, 0.004f), (-0.088f, -0.04f), (-0.034f, -0.004f));
        Chequers(f, on, Walnut, 30, 9, 0.001f, "_BarrelGuard", (0.4f, 0.044f), (0.2f, 0.044f), (0.2f, 0.01f), (0.4f, 0.01f));
        foreach (float y in new[] { 0.0355f, 0.0615f }) f.Lathe(Dark, new Vector3(0f, y, 0.8335f), Vector3.forward, 14, (0f, 0.0072f), (0.0012f, 0.0072f));
        f.Ball(Brass, new Vector3(0f, on.Above(0.812f, out Vector3 bead, out _) ? bead.y + 0.001f : 0.079f, 0.812f), 0.0026f, 12, 8);

        // A tendril with its leaves along either side plate, between two lines. (Two scrolls side by side
        // looked like a pair of eyes.)
        foreach (int side in Sides)
        {
            (float z, float y) Vine(float t) => (Mathf.Lerp(0.14f, 0.088f, t), 0.034f + Mathf.Sin(t * Mathf.PI * 3f) * 0.0042f);
            Line(f, on, side, Dark, 0.0008f, 1, null, Enumerable.Range(0, 25).Select(i => Vine(i / 24f)).ToArray());

            for (int i = 0; i < 6; i++)
            {
                (float z, float y) root = Vine((i + 0.55f) / 6f);
                float up = i % 2 == 0 ? 1f : -1f;
                Line(f, on, side, Dark, 0.0008f, 1, null, root, (root.z - 0.0026f, root.y + up * 0.0022f), (root.z - 0.006f, root.y + up * 0.0026f), (root.z - 0.0048f, root.y + up * 0.0003f), root);
            }

            Line(f, on, side, Dark, 0.0008f, 5, null, (0.141f, 0.0225f), (0.128f, 0.0195f), (0.112f, 0.0215f), (0.096f, 0.0245f), (0.086f, 0.021f));
            Line(f, on, side, Dark, 0.0008f, 5, null, (0.141f, 0.0455f), (0.13f, 0.044f), (0.118f, 0.0465f), (0.1f, 0.0475f), (0.088f, 0.0465f));
        }
    }

    private static void LewisParts(Facets f, Surface on)
    {
        Butt(f, on, -0.12f, -0.045f, false);
        Screws(f, on, 0.0046f, (-0.41f, -0.012f), (-0.375f, 0.014f), (-0.375f, -0.036f), (-0.215f, -0.036f));
        Screws(f, on, 0.0048f, (-0.3f, -0.075f), (-0.312f, -0.12f));
        SlingUnder(f, on, -0.56f);
        SlingUnder(f, on, 0.03f);
        Chequers(f, on, Walnut, 9, 11, 0.0011f, null, (-0.283f, -0.076f), (-0.312f, -0.076f), (-0.326f, -0.127f), (-0.3f, -0.134f));

        // The pan: the ring its rounds lie under, rivets, the catch in the middle.
        Facets pan = f.Part("on " + LewisMagazine);
        Vector3 middle = new Vector3(0f, 0.046f, -0.1455f);
        if (on.Above(-0.1455f, out Vector3 hub, out _, LewisMagazine, 0.02f)) middle.y = hub.y;
        pan.Lathe(Worn, middle, Vector3.up, 24, (0f, 0.0165f), (0.0028f, 0.0165f), (0.004f, 0.015f), (0.0042f, 0.0085f), (0.0068f, 0.008f), (0.0078f, 0.0068f));
        pan.Screw(Worn, middle + Vector3.up * 0.0076f, Vector3.up, 0.0046f, 40f);

        for (int i = 0; i < 16; i++)
        {
            float a = i * Mathf.PI / 8f + 0.2f;
            Vector3 at = middle + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.082f;
            if (on.Above(at.z, out Vector3 p, out Vector3 up, LewisMagazine, at.x)) pan.Rivet(Worn, p, up, 0.0034f);
        }

        Struck(f, on, -1, -0.335f, 0.008f, "1915", 0.0078f, "Lewis_01");
        Struck(f, on, 1, -0.335f, 0.008f, "27116", 0.0068f, "Lewis_01");
        // Rings of screws on the jacket's bands.
        foreach (float z in new[] { 0.0285f, -0.0265f }) Screws(f, on, 0.0036f, (z, 0.012f), (z, -0.018f));
    }

    private static void MaximParts(Facets f, Surface on)
    {
        Butt(f, on, -0.045f, 0.05f, false);
        Screws(f, on, 0.0052f, (-0.33f, 0.028f), (-0.33f, -0.012f), (-0.265f, -0.027f), (-0.108f, -0.027f), (-0.17f, -0.03f), (-0.06f, -0.03f));
        Screws(f, on, 0.0042f, (-0.172f, -0.118f), (-0.16f, -0.062f));
        ScrewsAt(f, on, -1, 0.0036f, null, (-0.071f, 0.075f), (-0.071f, 0.053f), (-0.071f, -0.01f), (-0.071f, -0.032f));
        SlingUnder(f, on, -0.42f, 0.013f);
        Medal(f, on, Iron, -0.43f, 0.03f, 0.0118f);
        // Hoops on the water jacket, and the screw that lets the water out.
        foreach (float z in new[] { 0.32f, 0.16f }) if (on.Above(z, out Vector3 top, out _) && on.Below(z, out Vector3 low, out _))
            f.Lathe(Iron, new Vector3(0f, (top.y + low.y) * 0.5f, z - 0.006f), Vector3.forward, 28, (0f, (top.y - low.y) * 0.5f), (0.001f, (top.y - low.y) * 0.5f + 0.0016f), (0.011f, (top.y - low.y) * 0.5f + 0.0016f), (0.012f, (top.y - low.y) * 0.5f));
        if (on.Below(0.47f, out Vector3 drain, out _)) { f.Lathe(Brass, drain + Vector3.up * 0.002f, Vector3.down, 6, (0f, 0.0088f), (0.0072f, 0.0088f), (0.0082f, 0.0078f)); f.Lathe(Worn, drain - Vector3.up * 0.006f, Vector3.down, 14, (0f, 0.0052f), (0.005f, 0.0052f), (0.006f, 0.0044f)); }
        if (on.Below(0.63f, out Vector3 flash, out _) && on.Above(0.63f, out Vector3 over, out _)) f.Ring(Worn, new Vector3(0f, (flash.y + over.y) * 0.5f, 0.6515f), Vector3.forward, (over.y - flash.y) * 0.5f + 0.0012f, 0.0013f, 22, 6);
        Struck(f, on, -1, -0.225f, 0.066f, "1917", 0.0092f, "MG_08_01");
        Struck(f, on, 1, -0.225f, 0.066f, "8815", 0.0086f, "MG_08_01");
        Chequers(f, on, WalnutDark, 7, 11, 0.0011f, null, (-0.163f, -0.066f), (-0.183f, -0.066f), (-0.189f, -0.108f), (-0.168f, -0.11f));
    }

    private static void Mg42Parts(Facets f, Surface on)
    {
        Screws(f, on, 0.0062f, (0.0192f, 0.068f), (-0.0943f, 0.068f), (-0.2098f, 0.0662f));
        Screws(f, on, 0.0054f, (-0.0512f, -0.0212f), (-0.0965f, -0.0988f));
        Screws(f, on, 0.0046f, (-0.345f, 0.068f), (-0.112f, 0.0075f), (-0.162f, 0.0105f));
        Medal(f, on, Iron, -0.43f, 0.03f, 0.0125f);
        Chequers(f, on, WalnutDark, 10, 11, 0.0012f, "_Receiver", (-0.03f, 0.004f), (-0.062f, 0.004f), (-0.1f, -0.084f), (-0.077f, -0.092f));
        f.Ring(Worn, new Vector3(0f, 0.0694f, 1.0555f), Vector3.forward, 0.0235f, 0.0016f, 24, 6);
        f.Lathe(Dark, new Vector3(0f, 0.0694f, 1.035f), Vector3.forward, 16, (0f, 0.0125f), (0.0012f, 0.0125f));
        Struck(f, on, -1, 0.092f, 0.0545f, "1942", 0.0086f, "_Receiver");
        Struck(f, on, -1, -0.03f, 0.054f, "7755", 0.0076f, "_Receiver");
        Struck(f, on, 1, -0.05f, 0.054f, "4482", 0.0086f, "_Receiver");
        // Welded seams along its sheet steel, struck in one piece.
        foreach (int side in Sides) Line(f, on, side, Dark, 0.0009f, 1, "_Receiver", (0.2f, 0.0425f), (0.1f, 0.0425f), (0f, 0.0425f), (-0.1f, 0.0425f), (-0.2f, 0.0445f), (-0.3f, 0.0455f));
    }

    private static void Mp18Parts(Facets f, Surface on)
    {
        Medal(f, on, Iron, -0.315f, -0.058f, 0.0125f);
        Butt(f, on, -0.125f, -0.055f, false);
        Screws(f, on, 0.0046f, (-0.08f, 0.0f), (0.128f, -0.012f), (-0.1f, 0.018f));
        SlingUnder(f, on, -0.3f);
        SlingUnder(f, on, 0.138f, 0.01f);
        Muzzle(f, 0.0285f, 0.414f, 0.0108f, 0.0056f);
        Chequers(f, on, WalnutDark, 13, 9, 0.0011f, "MP_18_01", (-0.118f, 0.006f), (-0.166f, -0.016f), (-0.17f, -0.056f), (-0.128f, -0.034f));
        Struck(f, on, -1, 0.18f, 0.037f, "1918", 0.0068f, "MP_18_01");
        Struck(f, on, 1, -0.02f, 0.05f, "3090", 0.0058f, "MP_18_01");
        // On the drum: the crank it is wound with, rivets round it.
        Grooves(f, on, -0.082f, -0.098f, 0.03f, 0.044f, 5, "MP_18_01");
    }

    private static void Mp40Parts(Facets f, Surface on)
    {
        Screws(f, on, 0.0054f, (0.2325f, 0.031f), (-0.0004f, 0.037f));
        Screws(f, on, 0.0104f, (0.2815f, 0.028f));
        Screws(f, on, 0.0056f, (-0.052f, -0.0555f));
        Screws(f, on, 0.0066f, (0.6464f, 0.092f));
        Muzzle(f, 0.0725f, 0.681f, 0.0128f, 0.0054f);
        Struck(f, on, -1, 0.05f, 0.086f, "40", 0.0088f, "_Barrel");
        Struck(f, on, -1, 0.185f, 0.086f, "5517", 0.0068f, "_Barrel");
        Struck(f, on, 1, 0.05f, 0.086f, "7118", 0.0068f, "_Barrel");
        Facets mag = f.Part("on WWII_SMG_A_Mag");
        for (int i = 0; i < 2; i++) if (on.Side(-1, 0.312f, -0.075f - i * 0.075f, out Vector3 p, out _, "_Mag")) mag.Lathe(Dark, p + Vector3.right * 0.001f, Vector3.left, 12, (0f, 0.0028f), (0.0013f, 0.0028f));
    }

    private static void ThompsonParts(Facets f, Surface on)
    {
        // The two levers over the trigger, each on its pin.
        foreach ((float z, float y, float leans) in new[] { (-0.0073f, 0.0477f, 4f), (-0.0569f, 0.0527f, -6f) })
        {
            if (!on.Side(-1, z, y, out Vector3 p, out _)) continue;
            f.Lathe(Worn, p + Vector3.right * 0.002f, Vector3.left, 18, (0f, 0.0072f), (0.0046f, 0.0072f), (0.0056f, 0.0062f));
            f.Turned(Worn, p + new Vector3(-0.0042f, 0.0008f, 0.0125f), new Vector3(0.0028f, 0.0052f, 0.02f), Quaternion.Euler(leans, 0f, 0f), 0.0009f);
            f.Screw(Worn, p + Vector3.left * 0.0036f, Vector3.left, 0.0036f, 60f);
        }

        ScrewsAt(f, on, -1, 0.0088f, "_Stock", (-0.1666f, 0.0366f));
        ScrewsAt(f, on, 1, 0.0088f, "_Stock", (-0.1666f, 0.0366f));
        Screws(f, on, 0.0042f, (0.0317f, 0.0525f), (-0.0265f, 0.0525f));
        Butt(f, on, -0.118f, -0.032f);
        Chequers(f, on, Walnut, 8, 10, 0.0011f, "_Grip", (-0.046f, 0.01f), (-0.072f, 0.01f), (-0.086f, -0.046f), (-0.058f, -0.062f));

        Facets mag = f.Part("on WWII_SMG_B_Mag");
        foreach (int side in Sides)
        foreach (float y in new[] { 0.0502f, 0.0118f, -0.0267f, -0.0651f, -0.1035f, -0.1414f })
        {
            if (!on.Side(side, 0.0808f, y, out Vector3 p, out _, "_Mag")) continue;
            mag.Lathe(Dark, p - Vector3.right * side * 0.001f, Vector3.right * side, 14, (0f, 0.0034f), (0.0014f, 0.0034f));
            mag.Ring(Worn, p + Vector3.right * side * 0.0003f, Vector3.right * side, 0.0037f, 0.0006f, 14, 4);
        }

        // Fins behind the wooden fore-end, slots in the brake at the muzzle.
        for (int i = 0; i < 9; i++) f.Ring(i % 2 == 0 ? Worn : Iron, new Vector3(0f, 0.0875f, 0.1755f + i * 0.0058f), Vector3.forward, 0.0128f, 0.0014f, 20, 4);
        for (int i = 0; i < 3; i++) if (on.Above(0.418f + i * 0.0072f, out Vector3 p, out Vector3 up, "_Barrel")) f.Turned(Dark, p, new Vector3(0.0105f, 0.0014f, 0.0026f), Quaternion.identity, 0f);
        Muzzle(f, 0.0875f, 0.455f, 0.0102f, 0.0058f);
        Struck(f, on, -1, -0.075f, 0.0885f, "1921", 0.0078f, "_Receiver");
        Struck(f, on, -1, -0.15f, 0.0885f, "60713", 0.0062f, "_Receiver");
        Struck(f, on, 1, -0.12f, 0.0885f, "45", 0.0092f, "_Receiver");
    }

    private static void Stg44Parts(Facets f, Surface on)
    {
        Screws(f, on, 0.0046f, (-0.1f, 0.045f), (-0.033f, 0.0405f), (0.1065f, -0.006f), (0.038f, 0.04f), (0.211f, 0.056f));
        Screws(f, on, 0.0042f, (-0.352f, 0.032f), (-0.352f, -0.022f), (-0.066f, -0.0465f));
        SlingUnder(f, on, -0.33f);
        Muzzle(f, 0.0795f, 0.7225f, 0.0098f, 0.0048f);
        f.Lathe(Worn, new Vector3(-0.0205f, 0.0145f, -0.0055f), Vector3.left, 16, (0f, 0.0062f), (0.0026f, 0.0062f), (0.0036f, 0.005f));
        f.Turned(Worn, new Vector3(-0.0236f, 0.0115f, -0.0195f), new Vector3(0.0026f, 0.0058f, 0.027f), Quaternion.Euler(-11f, 0f, 0f), 0.001f);
        Struck(f, on, -1, 0.175f, 0.035f, "44", 0.0082f, "_Receiver");
        Struck(f, on, -1, 0.02f, 0.066f, "1944", 0.0066f, "_Receiver");
    }

    private static void LugerParts(Facets f, Surface on)
    {
        Chequers(f, on, WalnutDark, 15, 22, 0.0009f, "_Receiver", (-0.022f, -0.013f), (-0.066f, -0.01f), (-0.112f, -0.098f), (-0.0815f, -0.112f));
        Screws(f, on, 0.0036f, (-0.0068f, -0.0215f));
        Screws(f, on, 0.0032f, (0.0445f, 0.0065f));
        Muzzle(f, 0.0318f, 0.178f, 0.0078f, 0.0043f);
        Struck(f, on, -1, 0.031f, 0.0285f, "9917", 0.0042f, "_Barrel");
        Struck(f, on, 1, 0.031f, 0.0285f, "1908", 0.0042f, "_Barrel");
        foreach (int side in Sides) Line(f, on, side, Dark, 0.0007f, 4, "_Receiver", (0.036f, 0.0085f), (0.006f, 0.0095f), (-0.022f, 0.0085f));
    }

    private static void M1911Parts(Facets f, Surface on)
    {
        Chequers(f, on, Walnut, 12, 22, 0.0009f, "M1911_01", (0.0305f, 0.0365f), (0.0065f, 0.0415f), (-0.0235f, -0.038f), (0.003f, -0.044f));
        foreach (int side in Sides)
        foreach ((float z, float y) in new[] { (0.0185f, 0.035f), (-0.007f, -0.038f) })
        {
            if (!on.Side(side, z, y, out Vector3 p, out Vector3 outward, "M1911_01")) continue;
            f.Lathe(Walnut, p - outward * 0.001f, outward, 14, (0f, 0.0052f), (0.002f, 0.0052f), (0.0026f, 0.0044f));
            f.Screw(Worn, p + outward * 0.0012f, outward, 0.0034f, 25f);
        }

        Facets slide = f.Part("on Wep_Pistol_M1911_Slider_01");
        Grooves(slide, on, 0.0015f, 0.0185f, 0.056f, 0.0725f, 9, "M1911_Slider_01", 0.0016f);
        Struck(slide, on, -1, 0.112f, 0.068f, "1911", 0.0058f, "M1911_Slider_01");
        Struck(slide, on, 1, 0.105f, 0.066f, "45", 0.0058f, "M1911_Slider_01");
        Struck(f, on, 1, 0.075f, 0.047f, "137482", 0.0036f, "M1911_01");
        foreach (int side in Sides) f.Lathe(Worn, new Vector3(side * 0.0085f, 0.0505f, 0.0555f), Vector3.right * side, 12, (0f, 0.003f), (0.0035f, 0.003f), (0.0043f, 0.0022f));
        slide.Lathe(Worn, new Vector3(0f, 0.0645f, 0.174f), Vector3.forward, 18, (0f, 0.0078f), (0.0024f, 0.0078f), (0.0034f, 0.0066f));
        slide.Lathe(Dark, new Vector3(0f, 0.0645f, 0.1772f), Vector3.forward, 14, (0f, 0.0052f), (0.0009f, 0.0052f));
    }

    private static void C96Parts(Facets f, Surface on)
    {
        // Its grip like a broom's handle: lines all round it.
        foreach (int side in Sides)
        for (int i = 0; i < 15; i++)
        {
            float t = i / 14f, y = Mathf.Lerp(-0.006f, -0.066f, t), z = Mathf.Lerp(-0.0305f, -0.0535f, t), half = Mathf.Lerp(0.0105f, 0.0155f, t);
            if (Mathf.Abs(y + 0.035f) < 0.006f) { Line(f, on, side, Dark, 0.0011f, 1, "C96_01", (z + half, y - 0.004f), (z + half * 0.45f, y - 0.0018f)); Line(f, on, side, Dark, 0.0011f, 1, "C96_01", (z - half * 0.45f, y + 0.0018f), (z - half, y + 0.004f)); continue; }
            Line(f, on, side, Dark, 0.0011f, 1, "C96_01", (z + half, y - 0.004f), (z + half * 0.5f, y - 0.002f), (z, y), (z - half * 0.5f, y + 0.002f), (z - half, y + 0.004f));
        }

        Screws(f, on, 0.0046f, (-0.0486f, -0.035f));
        Muzzle(f, on.End("C96_01", Vector3.forward, 0.002f).y, 0.232f, 0.0062f, 0.0036f);
        Struck(f, on, -1, 0.062f, 0.014f, "7763", 0.0052f, "C96_01");
        Struck(f, on, 1, 0.062f, 0.014f, "1916", 0.0052f, "C96_01");
        foreach (int side in Sides) f.Lathe(Worn, new Vector3(side * 0.004f, 0.079f, -0.0555f), Vector3.right * side, 14, (0f, 0.0052f), (0.0022f, 0.0052f), (0.003f, 0.0044f));
        // How far, on the leaf of its sight.
        for (int i = 0; i < 7; i++) if (on.Above(0.062f + i * 0.0046f, out Vector3 p, out Vector3 up, "C96_01")) f.Stroke(Worn, (p - Vector3.right * 0.0028f, up), (p + Vector3.right * 0.0028f, up), 0.0006f);
    }

    // ---- Grenades and tools: drawn lying, the length along z, and stood up ----

    private static readonly Quaternion Upright = Quaternion.Euler(-90f, 0f, 0f);

    private static void MillsParts(Facets f, Surface on)
    {
        // The plug in its foot, with the two holes for the key; the filler screw; the pin's split ends.
        f.Lathe(Brass, new Vector3(0f, 0.0025f, 0f), Vector3.down, 26, (0f, 0.0185f), (0.0022f, 0.0185f), (0.0034f, 0.017f));
        foreach (int side in Sides) f.Lathe(Dark, new Vector3(0f, -0.0008f, side * 0.0098f), Vector3.down, 10, (0f, 0.0026f), (0.0005f, 0.0026f));
        if (on.Side(-1, 0f, 0.0935f, out Vector3 p, out Vector3 outward)) f.Screw(Brass, p, outward, 0.0072f, 10f);
        // A red band under its neck: filled.
        f.Lathe(Worn, new Vector3(0f, 0.108f, 0f), Vector3.up, 16, (0f, 0.0072f), (0.002f, 0.0072f), (0.0028f, 0.0064f));
    }

    private static void StickParts(Facets f, Surface on)
    {
        // Seams of the tin, the hook for the belt, the cap with its rim, a number burnt into the handle.
        foreach (float y in new[] { 0.2535f, 0.3435f }) f.Lathe(Worn, new Vector3(0f, y - 0.0012f, 0f), Vector3.up, 28, (0f, y < 0.3f ? 0.0402f : 0.0376f), (0.0006f, y < 0.3f ? 0.0412f : 0.0386f), (0.0022f, y < 0.3f ? 0.0412f : 0.0386f), (0.0028f, y < 0.3f ? 0.0402f : 0.0376f));
        f.Sweep(Iron, 8, 0.5f, Vector3.right, false, new[] { (0.331f, 0.034f), (0.333f, 0.0395f), (0.333f, 0.0425f), (0.328f, 0.0455f), (0.29f, 0.0462f), (0.27f, 0.0458f), (0.2645f, 0.049f) }.Select(p => (new Vector3(0f, p.Item1, p.Item2), 0.0011f, 0.0062f)).ToArray());
        foreach (int side in Sides) f.Rivet(Worn, new Vector3(side * 0.0035f, 0.327f, 0.0462f), Vector3.forward, 0.0018f);
        f.Lathe(Worn, new Vector3(0f, 0.0015f, 0f), Vector3.down, 24, (0f, 0.0185f), (0.0016f, 0.0185f), (0.0026f, 0.017f));
        for (int i = 0; i < 20; i++) { float a = i * Mathf.PI / 10f; f.Turned(Iron, new Vector3(Mathf.Cos(a) * 0.0212f, 0.0085f, Mathf.Sin(a) * 0.0212f), new Vector3(0.0016f, 0.011f, 0.0022f), Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f), 0.0004f); }

        // Read along the handle.
        const string number = "1917";
        for (int n = 0; n < number.Length; n++) Line(f, on, -1, Dark, 0.0014f, 1, null, figures[number[n]].Select(p => ((0.5f - p.y) * 0.0092f, 0.165f - n * 0.008f - p.x * 0.0054f)).ToArray());
    }

    private static void PickaxeParts(Facets f, Surface on)
    {
        // A wedge in the head, the collar under it, an old band of iron where the handle has split.
        if (on.Above(0f, out Vector3 top, out _)) { f.Turned(Worn, top, new Vector3(0.0045f, 0.004f, 0.026f), Quaternion.Euler(0f, 14f, 0f), 0.0006f); }
        foreach (int side in Sides) if (on.Side(side, 0f, 0.592f, out Vector3 p, out Vector3 outward)) f.Rivet(Worn, p, outward, 0.0062f);
        if (on.Side(1, 0f, 0.36f, out Vector3 at, out _)) for (int i = 0; i < 2; i++) f.Lathe(Iron, new Vector3(0f, 0.345f + i * 0.028f, 0f), Vector3.up, 16, (0f, at.x + 0.0012f), (0.0008f, at.x + 0.0024f), (0.0142f, at.x + 0.0024f), (0.015f, at.x + 0.0012f));
        if (on.Side(1, 0f, -0.18f, out Vector3 end, out _)) f.Lathe(Iron, new Vector3(0f, -0.193f, 0f), Vector3.up, 16, (0f, end.x + 0.001f), (0.0012f, end.x + 0.0026f), (0.017f, end.x + 0.0026f), (0.0182f, end.x + 0.001f));
    }

    private static void ClubParts(Facets f, Surface on)
    {
        // Leather wound round where he holds it, nails above it, a thong through its foot.
        for (int i = 0; i < 15; i++)
        {
            float y = -0.078f + i * 0.0092f;
            if (!on.Side(1, 0f, y, out Vector3 p, out _)) continue;
            Quaternion lean = Quaternion.Euler(0f, 0f, 5f);
            f.Lathe(Leather, new Vector3(0f, y - 0.0044f, 0f), lean * Vector3.up, 16, (0f, p.x + 0.0008f), (0.0016f, p.x + 0.0028f), (0.0068f, p.x + 0.0028f), (0.0086f, p.x + 0.0008f));
        }

        for (int row = 0; row < 3; row++)
        for (int i = 0; i < 6; i++)
        {
            float a = (i + row * 0.5f) * Mathf.PI / 3f;
            Vector3 way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            if (on.Hit(new Vector3(0f, 0.225f + row * 0.032f, 0f) + way * 0.2f, -way, out Vector3 p, out Vector3 outward)) f.Rivet(Worn, p, outward, 0.0042f);
        }

        f.Hose(Leather, 0.0019f, 6, 8, new Vector3(0.012f, -0.1f, 0f), new Vector3(0.03f, -0.13f, 0.004f), new Vector3(0.018f, -0.172f, 0.002f), new Vector3(-0.012f, -0.17f, -0.004f), new Vector3(-0.024f, -0.13f, -0.002f), new Vector3(-0.011f, -0.1f, 0f));
    }

    private static void ShovelParts(Facets f, Surface on)
    {
        // Ground bright along its edges, rivets, a ferrule on the wood.
        foreach (int up in Sides)
        foreach (int side in Sides)
        {
            (Vector3 at, Vector3 outward)? last = null;

            foreach ((float z, float y) in new[] { (0.41f, 0.0935f), (0.46f, 0.0938f), (0.52f, 0.0936f), (0.558f, 0.093f), (0.578f, 0.0855f), (0.606f, 0.0555f), (0.628f, 0.0265f), (0.6415f, 0.0035f) })
            {
                if (!on.Side(side, z, up * y, out Vector3 at, out Vector3 outward)) { last = null; continue; }
                if (last != null) f.Stroke(Worn, last.Value, (at, outward), 0.0055f);
                last = (at, outward);
            }
        }

        if (on.Side(1, 0.316f, 0f, out Vector3 neck, out _)) f.Lathe(Iron, new Vector3(0f, 0f, 0.29f), Vector3.forward, 20, (0f, neck.x + 0.001f), (0.001f, neck.x + 0.0026f), (0.031f, neck.x + 0.0026f), (0.032f, neck.x + 0.001f));
        ScrewsAt(f, on, 1, 0.0038f, null, (0.306f, 0f));
        ScrewsAt(f, on, -1, 0.0038f, null, (0.306f, 0f));
        if (on.Side(1, -0.222f, 0f, out Vector3 end, out _)) f.Lathe(Iron, new Vector3(0f, 0f, -0.2335f), Vector3.forward, 20, (0f, end.x), (0.0014f, end.x + 0.0022f), (0.014f, end.x + 0.0022f), (0.015f, end.x + 0.0006f));
    }

    // A tin of smoke in the paint of the rest of the equipment: as large as the pack's was, its lever on the same side.
    private static Facets SmokeTin()
    {
        var f = new Facets { kit = true };
        const float r = 0.0318f;
        f.Lathe(KitOlive, new Vector3(0f, -0.054f, 0f), Vector3.up, 30, (0f, r), (0.104f, r));
        foreach ((float y, float wide, Color of) in new[] { (-0.024f, 0.0135f, KitStencil), (0.008f, 0.0032f, KitStencil) }) f.Lathe(of, new Vector3(0f, y, 0f), Vector3.up, 30, (0f, r + 0.0001f), (0.0002f, r + 0.0005f), (wide - 0.0002f, r + 0.0005f), (wide, r + 0.0001f));
        // The seams of the tin, rolled over; its lid and its foot sunk in.
        foreach (float y in new[] { -0.056f, 0.0468f }) f.Lathe(KitOlive, new Vector3(0f, y, 0f), Vector3.up, 30, (0f, r + 0.0004f), (0.0008f, r + 0.002f), (0.0036f, r + 0.002f), (0.0046f, r + 0.0004f), (0.0046f, r - 0.0014f));
        f.Lathe(KitOlive, new Vector3(0f, 0.0486f, 0f), Vector3.up, 26, (0f, r - 0.0014f), (0.0016f, r - 0.0016f), (0.003f, 0.0175f), (0.0042f, 0.0165f));
        for (int i = 0; i < 4; i++) { float a = i * Mathf.PI * 0.5f + 0.785f; f.Lathe(Dark, new Vector3(Mathf.Cos(a) * 0.0225f, 0.0505f, Mathf.Sin(a) * 0.0225f), Vector3.up, 10, (0f, 0.0029f), (0.0006f, 0.0029f)); }
        // Neck, igniter and its cap.
        f.Lathe(Worn, new Vector3(0f, 0.051f, 0f), Vector3.up, 20, (0f, 0.0136f), (0.0062f, 0.0136f), (0.0072f, 0.0126f));
        f.Turned(Iron, new Vector3(0f, 0.0705f, 0f), new Vector3(0.0235f, 0.0245f, 0.0235f), Quaternion.identity, 0.0024f);
        f.Lathe(Worn, new Vector3(0f, 0.0815f, 0f), Vector3.up, 18, (0f, 0.0088f), (0.003f, 0.0088f), (0.0042f, 0.0074f));
        // The lever down its side.
        f.Sweep(Worn, 10, 0.5f, Vector3.forward, false, new[] { (0.0125f, 0.0848f), (-0.004f, 0.086f), (-0.0165f, 0.0835f), (-0.026f, 0.0735f), (-0.0335f, 0.058f), (-0.0372f, 0.04f), (-0.0378f, 0.004f), (-0.0372f, -0.03f), (-0.0392f, -0.0375f) }.Select((p, i) => (new Vector3(p.Item1, p.Item2, 0f), 0.0011f, i < 3 ? 0.0105f : 0.0088f)).ToArray());
        // The pin and its ring.
        f.Tube(Worn, new Vector3(-0.0195f, 0.0745f, -0.017f), new Vector3(-0.0195f, 0.0745f, 0.0195f), 0.0013f, 0.0013f, 8);
        f.Ring(Worn, new Vector3(-0.0205f, 0.0595f, 0.0255f), new Vector3(0.35f, 0.4f, 1f), 0.0148f, 0.0012f, 24, 6);
        return f.Onto(new Vector3(0.05f, 0.11f, 0.02f));
    }

    // ---- In the place of the packs' ----

    // Ours of this one of the packs', if it has been made; else the packs' own.
    public static GameObject OrFinished(string path)
    {
        Finish own = System.Array.Find(Finishes, f => f.source == path);
        GameObject made = own != null ? AssetDatabase.LoadAssetAtPath<GameObject>(own.Path) : path == SmokeSource ? AssetDatabase.LoadAssetAtPath<GameObject>(SmokePath) : null;
        return made != null ? made : AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private const string SmokeSource = "Assets/Low Poly Weapon Series V 4/Prefabs/Previous/Grenades/Smoke Grenade_A.prefab", SmokePath = GunsFolder + "/SmokeGrenade.prefab";

    public static bool IsFinished(GameObject model) => model != null && AssetDatabase.GetAssetPath(model).StartsWith(GunsFolder + "/");

    // The packs' own of one of ours: what the elites' are cut from.
    private static GameObject AsBought(GameObject model)
    {
        Finish own = System.Array.Find(Finishes, f => f.Path == AssetDatabase.GetAssetPath(model));
        return own != null ? AssetDatabase.LoadAssetAtPath<GameObject>(own.source) : model;
    }

    // ONLY=Mp18,Luger: only these are made anew.
    public static void PackGunsFromCommandLine()
    {
        var log = new StringBuilder("[Pack guns]\n");
        string asked = System.Environment.GetEnvironmentVariable("ONLY");
        string[] only = string.IsNullOrEmpty(asked) ? null : asked.Split(',');
        if (only == null) Facets.PaintGuns();
        EnsureFolder(GunsFolder);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        var pictures = new Dictionary<Texture, Texture2D>();
        var ours = new Dictionary<GameObject, GameObject>();

        foreach (Finish how in Finishes)
        {
            GameObject bought = AssetDatabase.LoadAssetAtPath<GameObject>(how.source);
            if (bought == null) { log.AppendFormat("  {0}: MISSING {1}\n", how.name, how.source); continue; }

            if (only != null && !only.Contains(how.name))
            {
                GameObject there = AssetDatabase.LoadAssetAtPath<GameObject>(how.Path);
                if (there != null && !how.another) ours[bought] = there;
                continue;
            }

            GameObject feel = Object.Instantiate(bought, Vector3.zero, Quaternion.identity);
            feel.transform.localScale = Vector3.one;
            var felt = new Surface(feel, part => !how.without.Any(end => part.EndsWith(end)) && (how.cutAway == null || !how.cutAway(part, Vector3.zero)));
            Object.DestroyImmediate(feel);
            GameObject made = Assemble(new Hybrid
            {
                name = how.name, folder = "Guns", paint = how.paint, without = how.without, leave = how.leave, cutAway = how.cutAway, edge = how.edge, round = how.round, stands = how.stands, afar = true,
                add = f => { how.parts?.Invoke(f, felt); if (f.Empty) f.Turned(Iron, Vector3.zero, Vector3.one * 0.0004f, Quaternion.identity, 0f); }
            }, bought, pictures, log);
            if (felt.missed.Count > 0) log.AppendFormat("  {0}: {1} felt for and nothing there: {2}\n", how.name, felt.missed.Count, string.Join("; ", felt.missed.Distinct().Take(6)));
            if (!how.another) ours[bought] = made;
        }

        if (only == null || only.Contains("SmokeGrenade")) SaveForAfar("SmokeGrenade", SmokePath, SmokeTin(), Matrix4x4.identity);
        if (only == null) OursInPaint();
        GameObject smoke = AssetDatabase.LoadAssetAtPath<GameObject>(SmokePath), bag = AssetDatabase.LoadAssetAtPath<GameObject>(SmokeSource);
        if (smoke != null && bag != null) ours[bag] = smoke;

        // Everywhere one of the packs' is in hand, on a belt or flying.
        int swapped = 0;
        GameObject Ours(GameObject was) { if (was == null || !ours.TryGetValue(was, out GameObject own)) return was; swapped++; return own; }
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);

        foreach (WeaponVisuals.WeaponModel entry in visuals.models)
        {
            entry.model = Ours(entry.model);
            if (IsFinished(entry.model)) (entry.hiddenParts, entry.partMaterials) = (new string[0], new WeaponVisuals.PartMaterial[0]);
        }

        foreach (WeaponVisuals.WorldWeapon entry in visuals.worldWeapons) entry.model = Ours(entry.model);
        foreach (WeaponVisuals.WorldItem entry in visuals.worldItems) entry.model = Ours(entry.model);
        (visuals.shovel, visuals.alliedBayonet, visuals.centralBayonet) = (Ours(visuals.shovel), Ours(visuals.alliedBayonet), Ours(visuals.centralBayonet));
        EditorUtility.SetDirty(visuals);
        GrenadeVisuals grenades = AssetDatabase.LoadAssetAtPath<GrenadeVisuals>(GrenadesPath);
        (grenades.fragGrenade, grenades.stickGrenade, grenades.smokeGrenade) = (Ours(grenades.fragGrenade), Ours(grenades.stickGrenade), Ours(grenades.smokeGrenade));
        EditorUtility.SetDirty(grenades);
        AssetDatabase.SaveAssets();
        log.AppendFormat("  {0} put in the place of the packs'\n", swapped);
        DefaultRifle(log);
        PackGunPictures(only, log);
        Debug.Log(log.ToString());
        Finished();
    }

    // Pictures only: some of them in his own hands and in other men's, and being loaded.
    public static void PackGunsHeldFromCommandLine()
    {
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        var log = new StringBuilder("[Pack guns held]\n");
        WeaponId[] some = { WeaponId.BoltAction, WeaponId.Shotgun, WeaponId.Mp18, WeaponId.Lmg, WeaponId.SemiAutoRifle, WeaponId.Pistol };
        ReloadPreviews(visuals, AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<BoltActionRifle>(), log, false, some);
        HoldPreviews(visuals, some);
        Debug.Log(log.ToString());
    }

    // Those that were ours already, from the time before the paint.
    private static void OursInPaint()
    {
        EliteThingsAnew("TankGewehr", "Flamethrower", "SawnOff", "TankRound");
        foreach (bool allied in new[] { true, false }) foreach (bool sheath in new[] { false, true }) SwordThing(allied, sheath, true);
        Gadget("FlareGrenade", true);
    }

    // The rifle on the Player prefab, which is there when no other is picked: painted where it is.
    private static void DefaultRifle(StringBuilder log)
    {
        GameObject like = AssetDatabase.LoadAssetAtPath<GameObject>(GunsFolder + "/Gewehr98.prefab"), parts = AssetDatabase.LoadAssetAtPath<GameObject>(GunsFolder + "/Gewehr98_Parts.prefab");
        if (like == null || parts == null) return;
        GameObject player = PrefabUtility.LoadPrefabContents(PlayerPrefab);
        Transform holder = player.GetComponent<BoltActionRifle>().weaponHolder;
        int changed = 0;

        foreach (MeshFilter part in holder.GetComponentsInChildren<MeshFilter>(true))
        {
            MeshFilter own = like.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(m => m.name == part.name);
            if (own == null) continue;
            part.sharedMesh = own.sharedMesh;
            part.GetComponent<Renderer>().sharedMaterials = own.GetComponent<Renderer>().sharedMaterials;
            changed++;
        }

        Transform root = holder.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith("Gewehr_98_01_LOD0")).parent, old = root.Find("Gewehr98_Parts");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var added = (GameObject)PrefabUtility.InstantiatePrefab(parts, root);
        added.name = "Gewehr98_Parts";
        added.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        foreach (Transform one in added.GetComponentsInChildren<Transform>(true)) one.gameObject.layer = root.gameObject.layer;
        PrefabUtility.SaveAsPrefabAsset(player, PlayerPrefab);
        PrefabUtility.UnloadPrefabContents(player);
        log.AppendFormat("  the rifle on the Player prefab: {0} parts painted\n", changed);
    }

    private static void PackGunPictures(string[] only, StringBuilder log)
    {
        const int wide = 1000, high = 460;
        var lens = new GameObject("Lens").AddComponent<Camera>();
        lens.clearFlags = CameraClearFlags.SolidColor;
        lens.backgroundColor = sheetBack;
        lens.fieldOfView = 18f;
        lens.nearClipPlane = 0.05f;
        var target = new RenderTexture(wide, high, 24) { antiAliasing = 8 };
        lens.targetTexture = target;
        string[] all = Finishes.Select(h => h.Path).Append(SmokePath).Concat(new[] { "TankGewehr", "Flamethrower", "SawnOff", "Sword_Eng", "Sword_Ger", "FlareGrenade" }.Select(n => EquipmentFolder + "/" + n + ".prefab")).Where(p => only == null || only.Contains(Path.GetFileNameWithoutExtension(p))).ToArray();
        int columns = only == null ? 3 : Mathf.Min(2, all.Length), rows = Mathf.CeilToInt(all.Length / (float)columns);
        var sheet = new Texture2D(wide * columns, high * rows, TextureFormat.RGB24, false);
        Directory.CreateDirectory("Builds/soldier-shots");

        foreach ((string sheetName, int side, int level) in new[] { ("", -1, 0), ("-right", 1, 0), ("-far", -1, 1) })
        {
            for (int i = 0; i < all.Length; i++)
            {
                GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(all[i]);
                GameObject shown = Object.Instantiate(model, Vector3.zero, Quaternion.identity);
                Bounds size = BoundsOf(shown);
                if (size.size.y > size.size.z * 1.3f && size.size.y > 0.3f) { shown.transform.rotation = Quaternion.Euler(90f, 0f, 0f); size = BoundsOf(shown); }
                LODGroup levels = shown.GetComponentInChildren<LODGroup>();
                if (levels != null) levels.ForceLOD(Mathf.Min(level, levels.lodCount - 1));
                if (levels != null && sheetName != "-right") log.AppendFormat("  {0}{1}: {2} triangles\n", model.name, sheetName, levels.GetLODs()[Mathf.Min(level, levels.lodCount - 1)].renderers.Where(r => r != null).Distinct().Sum(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3));
                float far = Mathf.Max(size.size.z * high / wide, size.size.y * 1.12f) * 0.56f / Mathf.Tan(9f * Mathf.Deg2Rad);
                foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(35f, side < 0 ? 125f : 235f, 0f);
                lens.transform.position = size.center + new Vector3(side, 0.2f, 0.22f).normalized * far;
                lens.transform.LookAt(size.center);
                lens.Render();
                lens.Render();
                RenderTexture.active = target;
                sheet.ReadPixels(new Rect(0, 0, wide, high), i % columns * wide, (rows - 1 - i / columns) * high);
                Object.DestroyImmediate(shown);
            }

            sheet.Apply();
            File.WriteAllBytes("Builds/soldier-shots/pack-guns" + sheetName + ".png", sheet.EncodeToPNG());
        }
    }
}
