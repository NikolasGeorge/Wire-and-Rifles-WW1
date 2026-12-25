using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// The Scouts' camouflage net (the user's wish, after a photograph, in place of the hood they
// had): a string net over their own steel helmet, tied under its rim, strips of sacking drawn
// through it, green and brown, frayed at the ends. Felt out on each side's helmet, so it fits
// both. SoldierKit.Side.net, Prefabs/Equipment/HelmetNet_<tag>, written over each time (Side()
// makes it: SetUpEliteWearFromCommandLine or the whole kit). From afar only strips and hem.
public static partial class SoldierAnimationSetup
{
    private const float NetCell = 0.03f, NetOff = 0.0026f;
    private const int NetTurns = 72;

    private static readonly Color[] AlliedNet = { new Color(0.216f, 0.205f, 0.139f), new Color(0.198f, 0.246f, 0.148f), new Color(0.306f, 0.312f, 0.194f), new Color(0.336f, 0.212f, 0.126f) },
        CentralNet = { new Color(0.188f, 0.2f, 0.166f), new Color(0.164f, 0.213f, 0.156f), new Color(0.266f, 0.294f, 0.224f), new Color(0.268f, 0.184f, 0.127f) };

    // A helmet from its top down to the rim: by the way round him, and how far down along it.
    private sealed class Dome
    {
        public Vector3 centre;
        private readonly Vector3[][] lines = new Vector3[NetTurns][];
        private readonly float[] lengths = new float[NetTurns];

        public Dome(Transform helmet, float below, System.Text.StringBuilder log)
        {
            var shells = new List<MeshCollider>();

            foreach (MeshFilter part in helmet.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0")))
            {
                MeshCollider shell = new GameObject("Shell").AddComponent<MeshCollider>();
                shell.transform.SetPositionAndRotation(part.transform.position, part.transform.rotation);
                shell.transform.localScale = part.transform.lossyScale;
                shell.sharedMesh = part.sharedMesh;
                shells.Add(shell);
            }

            Physics.SyncTransforms();
            Bounds size = shells.Select(s => s.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            centre = new Vector3(0f, size.max.y - below, size.center.z);

            float Far(float turn, float up)
            {
                Vector3 way = Way(turn) * Mathf.Cos(up * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(up * Mathf.Deg2Rad);
                float nearest = 0.5f;
                bool any = false;
                foreach (MeshCollider shell in shells) if (shell.Raycast(new Ray(centre + way * 0.5f, -way), out RaycastHit hit, nearest)) { nearest = hit.distance; any = true; }
                return any ? 0.5f - nearest : 0f;
            }

            for (int c = 0; c < NetTurns; c++)
            {
                float turn = c * 360f / NetTurns, last = Far(turn, 89f), at = 89f;
                var line = new List<Vector3>();
                Vector3 On(float up, float far) => centre + (Way(turn) * Mathf.Cos(up * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(up * Mathf.Deg2Rad)) * far;
                line.Add(centre + Vector3.up * Far(0f, 90f));

                // Down until there is no more of it, or only the strap under his chin.
                for (float up = 86f, step = 3f; step > 0.1f;)
                {
                    float far = Far(turn, up);
                    if (far < last - 0.012f || up < -40f) { step *= 0.5f; up = at - step; continue; }
                    line.Add(On(up, far));
                    last = far;
                    at = up;
                    up -= step;
                }

                // Drawn tight: it does not go all the way into the hollow above a brim.
                for (int pass = 0; pass < 14; pass++)
                for (int i = 1; i + 1 < line.Count; i++)
                {
                    Vector3 between = Vector3.Lerp(line[i - 1], line[i + 1], (line[i] - line[i - 1]).magnitude / Mathf.Max(1e-5f, (line[i] - line[i - 1]).magnitude + (line[i + 1] - line[i]).magnitude));
                    if (Vector3.Dot(between - line[i], line[i] - centre) > 0f) line[i] = Vector3.Lerp(line[i], between, 0.5f);
                }

                lines[c] = line.ToArray();
                for (int i = 1; i < line.Count; i++) lengths[c] += (line[i] - line[i - 1]).magnitude;
            }

            foreach (MeshCollider shell in shells) Object.DestroyImmediate(shell.gameObject);
            log.AppendFormat("  net: helmet {0:0.000} x {1:0.000} x {2:0.000} m, top to rim {3:0.000} before, {4:0.000} beside, {5:0.000} behind\n", size.size.x, size.size.y, size.size.z, lengths[0], lengths[NetTurns / 4], lengths[NetTurns / 2]);
        }

        public float Length(float turn)
        {
            float c = Mathf.Repeat(turn, 360f) / 360f * NetTurns;
            int a = Mathf.FloorToInt(c) % NetTurns;
            return Mathf.Lerp(lengths[a], lengths[(a + 1) % NetTurns], c - Mathf.Floor(c));
        }

        private Vector3 Along(int c, float share)
        {
            Vector3[] line = lines[c];
            float left = share * lengths[c];

            for (int i = 1; i < line.Length; i++)
            {
                float piece = (line[i] - line[i - 1]).magnitude;
                if (left <= piece || i == line.Length - 1) return Vector3.Lerp(line[i - 1], line[i], piece > 0f ? left / piece : 0f);
                left -= piece;
            }

            return line[line.Length - 1];
        }

        // Laid flat, a place on the net is so far from its middle; past the rim it hangs.
        public Vector3 At(Vector2 flat, float off = 0f)
        {
            float turn = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg, far = flat.magnitude, whole = Length(turn), c = Mathf.Repeat(turn, 360f) / 360f * NetTurns;
            int a = Mathf.FloorToInt(c) % NetTurns;
            Vector3 on = Vector3.Lerp(Along(a, Mathf.Min(1f, far / whole)), Along((a + 1) % NetTurns, Mathf.Min(1f, far / whole)), c - Mathf.Floor(c));
            return on + (Vector3.down * 0.95f + Way(turn) * 0.16f) * Mathf.Max(0f, far - whole) + (off != 0f ? Outward(flat) * off : Vector3.zero);
        }

        public Vector3 Outward(Vector2 flat)
        {
            const float d = 0.008f;
            Vector3 way = Vector3.Cross((At(flat + Vector2.right * d) - At(flat - Vector2.right * d)) * 1000f, (At(flat + Vector2.up * d) - At(flat - Vector2.up * d)) * 1000f).normalized;
            Vector3 from = (At(flat) - centre).normalized;
            if (Vector3.Dot(way, from) < 0f) way = -way;
            return (way + from * 0.35f).normalized;
        }
    }

    private struct Scrim
    {
        public Vector2 middle, way;
        public float length, wide, sway, wave, loose, twist;
        public int colour, seed;
    }

    private static GameObject HelmetNet(Team team, string tag, GameObject man)
    {
        var log = new System.Text.StringBuilder("[Kit] helmet net " + tag + "\n");
        bool allied = team == Team.AlliedPowers;
        Transform helmet = man.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
        var dome = new Dome(helmet, allied ? 0.15f : 0.155f, log);
        Color[] colours = allied ? AlliedNet : CentralNet;
        foreach (Color cloth in colours) Cloths.Add(cloth);
        var random = new System.Random(allied ? 1916 : 1917);
        float Rand(float from, float to) => from + (float)random.NextDouble() * (to - from);

        // Drawn through the net: a few on top, more round the sides, some over the rim.
        var strips = new List<Scrim>();

        for (int i = 0; i < 25; i++)
        {
            float turn = i * 137.5f + Rand(-14f, 14f), whole = dome.Length(turn), front = Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad));
            float share = i < 5 ? Rand(0.12f, 0.36f) : i < 14 ? Rand(0.45f, 0.66f) : Rand(0.76f, 0.9f);
            float length = Rand(0.07f, 0.112f), aslant = Rand(-38f, 38f) + (i % 4 == 3 ? 62f : 0f);
            float down = Mathf.Abs(Mathf.Cos(aslant * Mathf.Deg2Rad));
            // Not before his eyes.
            float most = whole + Mathf.Lerp(0.034f, -0.014f, front) - length * 0.5f * down;
            float so = Mathf.Min(whole * share, most), a = turn * Mathf.Deg2Rad, b = (turn + aslant) * Mathf.Deg2Rad;
            strips.Add(new Scrim
            {
                middle = new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * so, way = new Vector2(Mathf.Sin(b), Mathf.Cos(b)), length = length, wide = Rand(0.0225f, 0.033f), sway = Rand(-0.009f, 0.009f),
                wave = Rand(0f, 3f), loose = i % 3 == 0 ? Rand(0.012f, 0.024f) : Rand(0.002f, 0.008f), twist = Rand(-0.5f, 0.5f), colour = 1 + (i % 3 == 1 ? 2 : i % 2), seed = random.Next(10000),
            });
        }

        static float Chance(int seed, int n) => Mathf.Repeat(Mathf.Sin(seed * 12.9898f + n * 78.233f) * 43758.547f, 1f);
        float Hem(float turn) => (0.006f + 0.0025f * Mathf.Sin(turn * 0.31f) + 0.0015f * Mathf.Sin(turn * 0.19f + 1f)) * (1f - 0.75f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 2f));

        Facets Made(bool near)
        {
            var f = new Facets();

            if (near)
            {
                // Two sets of strings across each other, knotted where they meet.
                Vector2 Knot(int i, int j)
                {
                    var flat = new Vector2(i - j, i + j) * (NetCell * 0.7071f);
                    return flat + new Vector2(Chance(i * 31 + j, 1) - 0.5f, Chance(i * 31 + j, 2) - 0.5f) * 0.006f;
                }

                float Over(Vector2 flat) { float turn = Mathf.Atan2(flat.x, flat.y) * Mathf.Rad2Deg; return flat.magnitude - dome.Length(turn) - Hem(turn); }

                for (int set = 0; set < 2; set++)
                for (int i = -16; i <= 16; i++)
                {
                    var line = new List<Vector2>();

                    for (int j = -16; j < 16; j++)
                    {
                        Vector2 a = set == 0 ? Knot(i, j) : Knot(j, i), b = set == 0 ? Knot(i, j + 1) : Knot(j + 1, i);
                        bool inA = Over(a) < 0f, inB = Over(b) < 0f;
                        if (!inA && !inB) continue;
                        Vector2 Edge(Vector2 inside, Vector2 outside) { for (int n = 0; n < 12; n++) { Vector2 half = (inside + outside) * 0.5f; if (Over(half) < 0f) inside = half; else outside = half; } return inside; }
                        if (!inA) line.Add(Edge(b, a));
                        else if (line.Count == 0) line.Add(a);
                        line.Add(inB ? b : Edge(a, b));
                    }

                    if (line.Count < 2) continue;
                    f.Sweep(colours[0], 3, 1f, dome.Outward(line[0]), false, line.Select(p => (dome.At(p, NetOff), 0.00125f, 0.00125f)).ToArray());
                }
            }

            int round = near ? 48 : 24;
            f.Sweep(colours[0], near ? 4 : 3, 1f, Vector3.up, true, Enumerable.Range(0, round).Select(i =>
            {
                float turn = i * 360f / round, a = turn * Mathf.Deg2Rad;
                return (dome.At(new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * (dome.Length(turn) + Hem(turn)), NetOff), 0.0023f, 0.0023f);
            }).ToArray());

            foreach (Scrim s in strips)
            {
                var aside = new Vector2(s.way.y, -s.way.x);
                Vector2 Flat(float v) => s.middle + s.way * ((v - 0.5f) * s.length) + aside * (s.sway * Mathf.Sin(v * 4f + s.wave));
                float Lift(float v) => 0.0042f + 0.0052f * Mathf.Pow(Mathf.Sin(v * 6.2f + s.wave), 2f) + s.loose * Mathf.Pow(Mathf.InverseLerp(0.55f, 1f, v), 2f) + 0.35f * s.loose * Mathf.Pow(Mathf.InverseLerp(0.3f, 0f, v), 2f);

                Vector3 On(float u, float v)
                {
                    Vector2 flat = Flat(v);
                    Vector3 outward = dome.Outward(flat), along = (dome.At(Flat(v + 0.06f)) - dome.At(Flat(v - 0.06f))).normalized, across = Vector3.Cross(outward, along).normalized;
                    across = Quaternion.AngleAxis(s.twist * 40f * v * v, along) * across;
                    return dome.At(flat) + outward * Lift(v) + across * (u * s.wide * 0.5f * (0.94f + 0.12f * Chance(s.seed, Mathf.RoundToInt(v * 8f))));
                }

                // Torn off, not cut.
                Vector3 Torn(float u, float v)
                {
                    if (!near || (v > 0.001f && v < 0.999f)) return On(u, v);
                    float tooth = 0.13f * Chance(s.seed, Mathf.RoundToInt(u * 7f) + (v > 0.5f ? 40 : 20));
                    return On(u, v > 0.5f ? 1f - tooth : tooth);
                }

                f.Sheet(colours[s.colour], Torn, new Vector2(-1f, 1f), new Vector2(0f, 1f), near ? 3 : 1, near ? 4 : 3, 0.0011f, dome.centre);

                for (int n = 0; near && n < 2; n++)
                {
                    bool end = n < 1;
                    float u = Mathf.Lerp(-0.85f, 0.85f, Chance(s.seed, 60 + n)), longer = 0.05f + 0.06f * Chance(s.seed, 70 + n), bent = Chance(s.seed, 80 + n) - 0.5f;
                    float V(float t) => end ? Mathf.Lerp(0.85f, 1f + longer, t) : Mathf.Lerp(0.15f, -longer, t);
                    f.Sweep(colours[s.colour], 3, 1f, dome.Outward(Flat(V(0f))), false, Enumerable.Range(0, 2).Select(k => (On(u + bent * k * 0.6f, V(k)), 0.0013f, 0.0013f)).ToArray());
                }
            }

            return f;
        }

        Facets close = Made(true), afar = Made(false);
        log.AppendFormat("  {0} triangles, {1} from afar\n", close.Triangles, afar.Triangles);
        Debug.Log(log.ToString());
        return SaveNearAndFar("HelmetNet_" + tag, EquipmentFolder + "/HelmetNet_" + tag + ".prefab", close.In(helmet.worldToLocalMatrix), afar.In(helmet.worldToLocalMatrix));
    }

    // Something many men wear: past 15 m or so the plain one.
    private static GameObject SaveNearAndFar(string name, string path, Facets both, Facets afar, float share = 0.036f)
    {
        // Too small to be seen from there: nothing.
        if (!afar.Empty) both.Part("Far", afar);
        both.Save(name, path);
        GameObject open = PrefabUtility.LoadPrefabContents(path);
        LODGroup levels = open.AddComponent<LODGroup>();
        Renderer[] looks = open.GetComponentsInChildren<Renderer>();
        levels.SetLODs(new[] { new LOD(share, looks.Where(r => r.name != name + "_Far").ToArray()), new LOD(0.002f, looks.Where(r => r.name == name + "_Far").ToArray()) });
        levels.RecalculateBounds();
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(open, path);
        PrefabUtility.UnloadPrefabContents(open);
        return saved;
    }
}
