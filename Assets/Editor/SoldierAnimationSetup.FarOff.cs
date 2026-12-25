using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using HeldStance = WeaponVisuals.HeldStance;

// What the elites wear, seen from afar: past FarFrom metres (as near as that through a scope it
// is the good one again) a plain copy with a fraction of the triangles and few colours. It is
// made by itself: whatever Facets draws, it draws once more for afar with fewer sides and
// without what is too small to be seen from there. The spikes stay, and stouter, or they would
// be thinner than a pixel (the user's wish). far-off.png shows both (batch
// FarOffFromCommandLine, which also counts).
public static partial class SoldierAnimationSetup
{
    private const float FarFrom = 15f;

    // The share of the screen's height something so large has at FarFrom (80 degrees, LOD Bias 3).
    private static float FarShare(float size) => Mathf.Clamp(size * 3f / (2f * Mathf.Tan(40f * Mathf.Deg2Rad) * FarFrom), 0.003f, 0.9f);

    private sealed partial class Facets
    {
        private const float Unseen = 0.016f, TooThin = 0.0055f, Astray = 0.007f;

        private Facets afar;
        private bool plain; // it is the one for afar itself: draws what it is told

        private Facets Afar => afar ??= new Facets { plain = true, fine = fine, kit = kit };

        // Something of its own for afar in place of what has been drawn so far.
        public void FarAs(System.Action<Facets> draw)
        {
            afar = null;
            draw(Afar);
        }

        // Besides what is drawn: in place of something too fine for afar.
        public void OnlyAfar(System.Action<Facets> draw)
        {
            if (!plain) draw(Afar);
        }

        // What afar has already been given in another way.
        public void OnlyNear(System.Action draw)
        {
            bool was = plain;
            plain = true;
            draw();
            plain = was;
        }

        public void JoinAfar(Facets other) => Afar.Join(other.Afar);

        // Its few large faces shaded as round as the many small ones were: one of them by itself
        // would flash in the sun. Edges sharper than 45 degrees stay.
        private void Rounded(Mesh mesh, float sharp)
        {
            Vector3[] at = mesh.vertices, flat = mesh.normals, round = new Vector3[at.Length];
            float grain = Mathf.Max(1e-9f, Size * 0.0005f);
            foreach (IGrouping<Vector3Int, int> corner in Enumerable.Range(0, at.Length).GroupBy(i => Vector3Int.RoundToInt(at[i] / grain)))
            {
                int[] here = corner.ToArray();

                foreach (int i in here)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (int k in here) if (Vector3.Dot(flat[i], flat[k]) > sharp) sum += flat[k];
                    round[i] = sum == Vector3.zero ? flat[i] : sum.normalized;
                }
            }

            mesh.normals = round;
        }

        // Which of them are needed for the line to stay where it was.
        private static List<int> Needed(int count, System.Func<int, int, int, float> astray, float allowed)
        {
            var keep = new SortedSet<int> { 0, count - 1 };
            var open = new Stack<(int, int)>();
            open.Push((0, count - 1));

            while (open.Count > 0)
            {
                (int a, int b) = open.Pop();
                int worst = -1;
                float most = allowed;
                for (int i = a + 1; i < b; i++) { float off = astray(i, a, b); if (off > most) { most = off; worst = i; } }
                if (worst < 0) continue;
                keep.Add(worst);
                open.Push((a, worst));
                open.Push((worst, b));
            }

            return keep.ToList();
        }

        private static float OffLine(Vector3 p, Vector3 a, Vector3 b, out float along)
        {
            Vector3 way = b - a;
            along = way.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, way) / way.sqrMagnitude);
            return Vector3.Distance(p, a + way * along);
        }

        private void FarTurned(Color colour, Vector3 centre, Vector3 size, Quaternion turn)
        {
            float[] sides = new[] { size.x, size.y, size.z }.OrderByDescending(s => s).ToArray();
            if (sides[0] >= Unseen && sides[1] >= TooThin) Afar.Turned(colour, centre, size, turn, 0f);
        }

        private void FarLathe(Color colour, Vector3 from, Vector3 axis, int sides, (float along, float radius)[] cuts)
        {
            float wide = cuts.Max(c => c.radius) * 2f, tall = cuts.Max(c => c.along) - cuts.Min(c => c.along);
            if (Mathf.Max(wide, tall) < Unseen || wide < TooThin) return;
            Vector3 P(int i) => new Vector3(cuts[i].along, cuts[i].radius, 0f);
            var kept = Needed(cuts.Length, (i, a, b) => OffLine(P(i), P(a), P(b), out _), Mathf.Min(Astray, wide * 0.12f)).Select(i => cuts[i]).ToArray();
            Afar.Lathe(colour, from, axis, Mathf.Min(sides, wide > 0.14f ? 12 : wide > 0.06f ? 8 : wide > 0.024f ? 6 : 4), kept);
        }

        private void FarSweep(Color colour, int sides, float square, Vector3 hint, bool closed, (Vector3 at, float wide, float high)[] cuts)
        {
            float thick = cuts.Max(c => Mathf.Max(c.wide, c.high)) * 2f, length = 0f;
            for (int i = 1; i < cuts.Length; i++) length += Vector3.Distance(cuts[i].at, cuts[i - 1].at);
            if (Mathf.Max(length, thick) < Unseen || thick < TooThin) return;
            int n = cuts.Length;
            var line = closed ? cuts.Append(cuts[0]).ToArray() : cuts;
            var kept = Needed(line.Length, (i, a, b) =>
            {
                float off = OffLine(line[i].at, line[a].at, line[b].at, out float t);
                return off + Mathf.Abs(line[i].wide - Mathf.Lerp(line[a].wide, line[b].wide, t)) + Mathf.Abs(line[i].high - Mathf.Lerp(line[a].high, line[b].high, t));
            }, Mathf.Min(Astray, thick * 0.5f + 0.001f));
            if (closed) kept.RemoveAt(kept.Count - 1);
            if (closed && kept.Count < 3) kept = new List<int> { 0, n / 3, n * 2 / 3 }.Distinct().ToList();
            Afar.Sweep(colour, Mathf.Min(sides, thick > 0.09f ? 8 : thick > 0.03f ? 6 : thick > 0.012f ? 4 : 3), square, hint, closed, kept.Select(i => cuts[i]).ToArray());
        }

        private void FarCut(Color colour, float fromX, float toX, (float z, float y)[] outline)
        {
            float wide = outline.Max(p => p.z) - outline.Min(p => p.z), high = outline.Max(p => p.y) - outline.Min(p => p.y);
            if (Mathf.Max(wide, high) < Unseen) return;
            var line = outline.Append(outline[0]).ToArray();
            Vector3 P(int i) => new Vector3(line[i].z, line[i].y, 0f);
            var kept = Needed(line.Length, (i, a, b) => OffLine(P(i), P(a), P(b), out _), 0.003f);
            kept.RemoveAt(kept.Count - 1);
            if (kept.Count >= 3) Afar.Cut(colour, fromX, toX, 0f, kept.Select(i => outline[i]).ToArray());
        }

        // Its top and two slopes; `line` as the band itself has it.
        private void FarBand(Color colour, float wide, float thick, bool closed, float off, List<(Vector3 at, Vector3 outward)> line)
        {
            if (wide < TooThin) return;
            if (closed) line = line.Append(line[0]).ToList();
            var kept = Needed(line.Count, (i, a, b) => OffLine(line[i].at, line[a].at, line[b].at, out _), Astray);
            float half = wide * 0.5f, high = off + thick + 0.0015f;

            Vector3[] Ring(int k)
            {
                bool first = k == 0, last = k == kept.Count - 1;
                Vector3 before = line[first ? closed ? kept[kept.Count - 2] : kept[0] : kept[k - 1]].at, after = line[last ? closed ? kept[1] : kept[k] : kept[k + 1]].at;
                Vector3 ahead = (after - before).normalized, up = Vector3.ProjectOnPlane(line[kept[k]].outward, ahead).normalized, right = Vector3.Cross(up, ahead), at = line[kept[k]].at;
                return new[] { at + right * half, at + right * half * 0.85f + up * high, at - right * half * 0.85f + up * high, at - right * half };
            }

            for (int k = 0; k + 1 < kept.Count; k++)
            {
                Vector3[] a = Ring(k), b = Ring(k + 1);
                Vector3 inside = (a[0] + a[3] + b[0] + b[3]) * 0.25f - (line[kept[k]].outward + line[kept[k + 1]].outward) * 0.01f;
                for (int s = 0; s < 3; s++) Afar.Face(colour, (a[s] + a[s + 1] + b[s] + b[s + 1]) * 0.25f - inside, a[s], a[s + 1], b[s + 1], b[s]);
            }
        }

        // The rows and columns it can do without left out; no thickness, but seen from both sides.
        private void FarSheet(Color colour, Color inside, int across, int down, System.Func<int, int, Vector3> outer, System.Func<int, int, Vector3> way)
        {
            var at = new Vector3[across + 1, down + 1];
            var size = new Bounds(outer(0, 0), Vector3.zero);
            for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) size.Encapsulate(at[i, j] = outer(i, j));
            if (Mathf.Max(size.size.x, Mathf.Max(size.size.y, size.size.z)) < Unseen) return;
            float allowed = Mathf.Min(Astray * 0.75f, size.size.magnitude * 0.06f);
            List<int> columns = Needed(across + 1, (i, a, b) => { float most = 0f; for (int j = 0; j <= down; j++) most = Mathf.Max(most, OffLine(at[i, j], at[a, j], at[b, j], out _)); return most; }, allowed);
            List<int> rows = Needed(down + 1, (j, a, b) => { float most = 0f; for (int i = 0; i <= across; i++) most = Mathf.Max(most, OffLine(at[i, j], at[i, a], at[i, b], out _)); return most; }, allowed);

            for (int c = 0; c + 1 < columns.Count; c++)
            for (int r = 0; r + 1 < rows.Count; r++)
            {
                int i = columns[c], i2 = columns[c + 1], j = rows[r], j2 = rows[r + 1];
                Vector3 outward = way(i, j) + way(i2, j) + way(i, j2) + way(i2, j2);
                Afar.Face(colour, outward, at[i, j], at[i2, j], at[i2, j2], at[i, j2]);
                Afar.Face(inside, -outward, at[i, j], at[i2, j], at[i2, j2], at[i, j2]);
            }
        }

        // The one for afar, by itself and in few colours: those most is seen of, the others in
        // the one most like them. Glass is not looked through from there.
        public Facets FromAfar(int colours = 4)
        {
            var all = new Facets { plain = true, fine = fine };
            if (afar != null) all.Join(afar);
            foreach ((string _, Facets shape) in parts) if (shape.afar != null) all.Join(shape.afar);
            static Color Solid(Color c) => c == ClearGlass ? GreenLens : c == ClearRed ? RedLens : c;
            var seen = new Dictionary<Color, float>();

            foreach (KeyValuePair<Color, List<int>> face in all.faces)
            {
                float area = 0f;
                for (int i = 0; i < face.Value.Count; i += 3) area += Vector3.Cross(all.points[face.Value[i + 1]] - all.points[face.Value[i]], all.points[face.Value[i + 2]] - all.points[face.Value[i]]).magnitude;
                seen[Solid(face.Key)] = seen.GetValueOrDefault(Solid(face.Key)) + area;
            }

            float whole = seen.Values.Sum();
            // Whose he is known by stays, however little there is of it: lenses, piping, the eagle.
            var telling = new HashSet<Color> { GreenLens, RedLens, Piping(true), Piping(false), CapSilver, PaintWhite, PaintPale, PaintBlack };
            telling.UnionWith(seen.Keys.Where(c => c.r < 0f)); // a painted picture
            Color[] kept = seen.Where(s => !telling.Contains(s.Key)).OrderByDescending(s => s.Value).Where((s, i) => i == 0 || s.Value > whole * 0.025f).Take(colours).Select(s => s.Key).ToArray();
            if (kept.Length == 0) kept = seen.Keys.ToArray();
            static float Unlike(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b);
            var few = new Facets { plain = true, fine = fine, laid = laid };
            few.points.AddRange(all.points);
            foreach (KeyValuePair<int, Vector2> spot in all.pictured) few.pictured[spot.Key] = spot.Value;

            foreach (KeyValuePair<Color, List<int>> face in all.faces)
            {
                Color own = Solid(face.Key), colour = kept.Contains(own) || telling.Contains(own) ? own : kept.OrderBy(k => Unlike(k, own)).First();
                if (!few.faces.TryGetValue(colour, out List<int> list)) few.faces[colour] = list = new List<int>();
                list.AddRange(face.Value);
            }

            return few;
        }

        public float Size
        {
            get
            {
                if (points.Count == 0) return 0f;
                var size = new Bounds(points[0], Vector3.zero);
                foreach (Vector3 p in points) size.Encapsulate(p);
                return Mathf.Max(size.size.x, Mathf.Max(size.size.y, size.size.z));
            }
        }

        public bool Empty => faces.Values.All(f => f.Count == 0);
    }

    // The cosine of 90 degrees comes out a hair below nothing, and no power of that is a number:
    // peaks lost their corners and domes had a pinhole on top.
    private static float Power(float of, float to) => Mathf.Pow(Mathf.Max(0f, of), to);

    // shape: in the world, as he wears it; axes: into those of what it hangs on.
    private static GameObject SaveForAfar(string name, string path, Facets shape, Matrix4x4 axes)
    {
        Facets there = shape.In(axes), afar = there.FromAfar();
        return SaveNearAndFar(name, path, there, afar, FarShare(shape.Size));
    }

    // Only their two guns, over the old ones: the good copy stays as it was fitted to their hands.
    // Renders far-off-guns.png: both from either side, under each what stands for it from afar.
    public static void GunsFarOffFromCommandLine()
    {
        string[] guns = { "TankGewehr", "Flamethrower" };
        EliteThingsAnew(guns);
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        var log = new StringBuilder("[Far off]\n");
        var shots = new List<(System.Action pose, System.Func<(Vector3 position, Vector3 target)> view)>();

        for (int far = 0; far < 2; far++)
        foreach (string name in guns)
        for (int side = -1; side <= 1; side += 2)
        {
            var gun = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(EquipmentFolder + "/" + name + ".prefab"));
            Vector3 at = new Vector3(0f, 0f, shots.Count * 30f);
            gun.transform.position = at;
            LODGroup levels = gun.GetComponent<LODGroup>();
            levels.ForceLOD(far);
            if (side < 0) log.AppendFormat("  {0}, {1}: {2} triangles, changes at {3:0.0} m\n", name, far == 0 ? "close by" : "from afar", levels.GetLODs()[far].renderers.Sum(r => { Mesh m = r.GetComponent<MeshFilter>().sharedMesh; return Enumerable.Range(0, m.subMeshCount).Sum(k => (int)m.GetIndexCount(k)) / 3; }), levels.size * 3f / (2f * Mathf.Tan(40f * Mathf.Deg2Rad) * levels.GetLODs()[0].screenRelativeTransitionHeight));
            Vector3 middle = at + levels.localReferencePoint, from = middle + new Vector3(side * 2.3f, 0.5f, 0.55f);
            shots.Add((() => { }, () => (from, middle)));
        }

        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        Sheet("Builds/soldier-shots", "far-off-guns", 4, shots.ToArray());
        Debug.Log(log.ToString());
        Finished();
    }

    // far-off.png: every elite as he is close by and, under it, what stands for him from afar,
    // seen just as close (rows: Allied, the same from afar, Central, from afar); -back from
    // behind. The log counts, and tells at how many metres each piece changes.
    public static void FarOffFromCommandLine()
    {
        var log = new StringBuilder("[Far off] triangles and materials of what he wears as an elite: close by, from afar\n");
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        foreach (Light sun in Object.FindObjectsByType<Light>()) sun.transform.rotation = Quaternion.Euler(38f, 205f, 0f);
        WeaponVisuals visuals = AssetDatabase.LoadAssetAtPath<WeaponVisuals>(VisualsPath);
        Avatar avatar = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefab).GetComponent<PlayerNetworkSetup>().soldierAvatar;
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        System.IO.Directory.CreateDirectory("Builds/soldier-shots");
        var men = new List<(Soldier man, Vector3 at, HeldStance stance)>();

        for (int row = 0; row < 4; row++)
        for (int i = 0; i < 6; i++)
        {
            var who = (PlayerClass)i;
            bool allied = row < 2, far = row % 2 == 1;
            Team team = allied ? Team.AlliedPowers : Team.CentralPowers;
            EliteKind kind = EliteRules.For(who);
            EliteKit theirs = EliteRules.Get(kind);
            Soldier man = Soldier.Spawn(allied ? AlliedSoldier : CentralSoldier, controller, avatar, log);
            Transform helmet = man.root.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            SoldierKit.Dress(man.root, man.animator, helmet, team, SoldierLookRules.Get(who, 11 + i * 5, true), man.driver);
            SoldierKit.FitMask(man.root, helmet, team, man.root, () => theirs.GasProof);
            SoldierKit.DressElite(man.root, man.animator, helmet, team, kind, man.driver);
            WornMask face = man.root.GetComponent<WornMask>();
            face.mask.SetActive(theirs.GasProof);
            face.Settle();
            WeaponId gun = EliteRules.Gun(theirs, team) ?? PlayerClasses.Options(who, team)[0];
            man.driver.SetPrimary(visuals.GetWorld(gun, team));
            foreach (SkinnedMeshRenderer skin in man.root.GetComponentsInChildren<SkinnedMeshRenderer>()) skin.forceMatrixRecalculationPerRender = true;
            static int Triangles(Renderer r) { Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null; int n = 0; for (int k = 0; m != null && k < m.subMeshCount; k++) n += (int)m.GetIndexCount(k) / 3; return n; }
            int near = 0, there = 0, nearPaints = 0, therePaints = 0, alone = 0;
            float first = 1000f, last = 0f;
            string most = "";
            int mostOf = 0;

            foreach (Renderer part in man.root.GetComponentsInChildren<Renderer>().Where(r => r.enabled && SoldierKit.IsEliteWear(r.transform, man.root.transform)))
            {
                LODGroup of = part.GetComponentInParent<LODGroup>();
                LOD[] levels = of != null ? of.GetLODs() : null;
                bool only = levels == null, close = only || levels[0].renderers.Contains(part), afar = only || levels[levels.Length - 1].renderers.Contains(part);
                int many = Triangles(part);
                if (close) { near += many; nearPaints += part.sharedMaterials.Length; }
                if (afar) { there += many; therePaints += part.sharedMaterials.Length; if (many > mostOf) { mostOf = many; most = part.name; } }
                if (only) alone += many;
                if (only || !close) continue;
                float metres = of.size * Mathf.Max(of.transform.lossyScale.x, Mathf.Max(of.transform.lossyScale.y, of.transform.lossyScale.z)) * 3f / (2f * Mathf.Tan(40f * Mathf.Deg2Rad) * levels[0].screenRelativeTransitionHeight);
                first = Mathf.Min(first, metres);
                last = Mathf.Max(last, metres);
            }

            if (far)
            {
                log.AppendFormat("  {0} {1}: {2} and {3}, {4} and {5}; changes at {6:0.0} to {7:0.0} m; most of it {8} ({9}); without a plain one {10}\n", team, who, near, nearPaints, there, therePaints, first, last, most, mostOf, alone);
                foreach (LODGroup of in man.root.GetComponentsInChildren<LODGroup>().Where(g => g.GetLODs().Last().renderers.Any(r => r != null && r.name.EndsWith("_Far")))) of.ForceLOD(of.lodCount - 1);
            }

            men.Add((man, new Vector3(i * 40f + row * 9f, 0f, row * 60f + i * 7f), WeaponProfiles.IsPistol(gun) ? HeldStance.Pistol : HeldStance.Rifle));
        }

        foreach (bool behind in new[] { false, true })
        {
            Vector3 from = behind ? new Vector3(-0.75f, 1.6f, -2.3f) : new Vector3(0.75f, 1.6f, 2.3f);
            var shots = men.Select(m => ((System.Action)(() => { m.man.Pose(Vector2.zero, false, 0f, -4f, null, 0f, m.stance, 1); m.man.root.transform.position = m.at; }), (System.Func<(Vector3 position, Vector3 target)>)(() => (m.at + from, m.at + Vector3.up * 1.1f)))).ToArray();
            Sheet("Builds/soldier-shots", behind ? "far-off-back" : "far-off", 6, shots);
            Sheet("Builds/soldier-shots", behind ? "far-off-back" : "far-off", 6, shots);
        }

        Debug.Log(log.ToString());
        Finished();
    }
}
