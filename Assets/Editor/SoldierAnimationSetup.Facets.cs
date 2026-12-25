using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

// What the models made in code are put together with (SoldierAnimationSetup.Models.cs):
// turned, swept, cut out and bent pieces, flat-shaded with their edges taken off like the
// packs' own, in the packs' muted colours. One mesh with a material per colour; what moves
// is a part of its own (Part).
public static partial class SoldierAnimationSetup
{
    private sealed partial class Facets
    {
        private readonly List<Vector3> points = new List<Vector3>();
        private readonly Dictionary<Color, List<int>> faces = new Dictionary<Color, List<int>>();
        private readonly List<(string name, Facets shape)> parts = new List<(string name, Facets shape)>();

        public int Triangles => faces.Values.Sum(f => f.Count) / 3 + parts.Sum(p => p.shape.Triangles);

        // A piece that moves by itself; found by the end of its name ("_Bolt").
        public Facets Part(string name)
        {
            var part = new Facets { fine = fine, kit = kit };
            parts.Add((name, part));
            return part;
        }

        public void Part(string name, Facets shape) => parts.Add((name, shape));

        private void Quad(Color colour, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            if (plain && (a == b || b == c || a == c) && (a == c || c == d || a == d)) return;
            if (!faces.TryGetValue(colour, out List<int> list)) faces[colour] = list = new List<int>();
            int at = points.Count;
            points.AddRange(new[] { a, b, c, d });
            if (a != b && b != c && a != c) list.AddRange(new[] { at, at + 1, at + 2 });
            if (a != c && c != d && a != d) list.AddRange(new[] { at, at + 2, at + 3 });
        }

        // Turned so that it is seen from `outward`.
        // One flat spot, seen from outside only.
        public void Spot(Color colour, Vector3 outward, Vector3[] round)
        {
            for (int i = 1; i + 2 < round.Length; i += 2) Face(colour, outward, round[0], round[i], round[i + 1], round[i + 2]);
        }

        public void Face(Color colour, Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 way = Vector3.Cross(b - a, c - a) + Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(way, outward) >= 0f) Quad(colour, a, b, c, d); else Quad(colour, d, c, b, a);
        }

        // ---- Blocks ----

        public void Box(Color colour, Vector3 centre, Vector3 size, float tilt = 0f) => Turned(colour, centre, size, Quaternion.Euler(tilt, 0f, 0f));

        // With its edges taken off, as everything has them that a hand has made.
        public void Turned(Color colour, Vector3 centre, Vector3 size, Quaternion turn, float bevel = -1f)
        {
            if (!plain) FarTurned(colour, centre, size, turn);
            Vector3 h = size * 0.5f;
            float least = Mathf.Min(h.x, Mathf.Min(h.y, h.z));
            float b = Mathf.Min(bevel >= 0f ? bevel : 0.0045f, least * 0.45f);
            Vector3 P(float x, float y, float z) => centre + turn * new Vector3(x, y, z);
            void Out(Vector3 p, Vector3 q, Vector3 r, Vector3 s) => Face(colour, (p + q + r + s) * 0.25f - centre, p, q, r, s);
            void Rub(Vector3 p, Vector3 q, Vector3 r, Vector3 s) => Face(Rubbed(colour), (p + q + r + s) * 0.25f - centre, p, q, r, s);

            for (int side = -1; side <= 1; side += 2)
            {
                Out(P(side * h.x, -h.y + b, -h.z + b), P(side * h.x, h.y - b, -h.z + b), P(side * h.x, h.y - b, h.z - b), P(side * h.x, -h.y + b, h.z - b));
                Out(P(-h.x + b, side * h.y, -h.z + b), P(h.x - b, side * h.y, -h.z + b), P(h.x - b, side * h.y, h.z - b), P(-h.x + b, side * h.y, h.z - b));
                Out(P(-h.x + b, -h.y + b, side * h.z), P(h.x - b, -h.y + b, side * h.z), P(h.x - b, h.y - b, side * h.z), P(-h.x + b, h.y - b, side * h.z));

                for (int other = -1; other <= 1; other += 2)
                {
                    Rub(P(side * h.x, other * (h.y - b), -h.z + b), P(side * h.x, other * (h.y - b), h.z - b), P(side * (h.x - b), other * h.y, h.z - b), P(side * (h.x - b), other * h.y, -h.z + b));
                    Rub(P(side * h.x, -h.y + b, other * (h.z - b)), P(side * h.x, h.y - b, other * (h.z - b)), P(side * (h.x - b), h.y - b, other * h.z), P(side * (h.x - b), -h.y + b, other * h.z));
                    Rub(P(-h.x + b, side * h.y, other * (h.z - b)), P(h.x - b, side * h.y, other * (h.z - b)), P(h.x - b, side * (h.y - b), other * h.z), P(-h.x + b, side * (h.y - b), other * h.z));

                    for (int last = -1; last <= 1; last += 2)
                    {
                        Vector3 p = P(side * h.x, other * (h.y - b), last * (h.z - b)), q = P(side * (h.x - b), other * h.y, last * (h.z - b)), r = P(side * (h.x - b), other * (h.y - b), last * h.z);
                        Rub(p, q, r, r);
                    }
                }
            }
        }

        // ---- Round things ----

        // Turned on a lathe: the radius at each length along the axis. It may turn back
        // into itself (the inside of a muzzle).
        public void Lathe(Color colour, Vector3 from, Vector3 axis, int sides, params (float along, float radius)[] cuts)
        {
            if (!plain) FarLathe(colour, from, axis, sides, cuts);
            Quaternion turn = Quaternion.LookRotation(axis, Mathf.Abs(axis.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            Vector3 At(int cut, int side) => from + turn * (Round(side, sides) * cuts[cut].radius + Vector3.forward * cuts[cut].along);

            for (int s = 0; s < sides; s++)
            {
                for (int c = 0; c + 1 < cuts.Length; c++) Quad(IsEdge(cuts[c], cuts[c + 1]) ? Rubbed(colour) : colour, At(c, s), At(c, s + 1), At(c + 1, s + 1), At(c + 1, s));
                if (cuts[0].radius > 0f) Quad(colour, At(0, s + 1), At(0, s), from + turn * Vector3.forward * cuts[0].along, from + turn * Vector3.forward * cuts[0].along);
                int end = cuts.Length - 1;
                Vector3 middle = from + turn * Vector3.forward * cuts[end].along;
                if (cuts[end].radius > 0f) Quad(colour, At(end, s), At(end, s + 1), middle, middle);
            }
        }

        public void Tube(Color colour, Vector3 from, Vector3 to, float fromRadius, float toRadius, int sides)
        {
            float far = Vector3.Distance(from, to), edge = Mathf.Min(far * 0.2f, Mathf.Min(fromRadius, toRadius) * 0.14f);
            Lathe(colour, from, to - from, sides, (0f, fromRadius - edge), (edge, fromRadius), (far - edge, toRadius), (far, Mathf.Max(0f, toRadius - edge)));
        }

        public void Ball(Color colour, Vector3 centre, float radius, int sides, int rows = 6, float flat = 1f)
        {
            var cuts = new (float along, float radius)[rows + 1];
            for (int i = 0; i <= rows; i++) cuts[i] = (-Mathf.Cos(i * Mathf.PI / rows) * radius * flat, i == 0 || i == rows ? 0f : Mathf.Sin(i * Mathf.PI / rows) * radius);
            Lathe(colour, centre, Vector3.up, sides, cuts);
        }

        // A round head with a slot in it, and a plain one.
        public void Screw(Color colour, Vector3 at, Vector3 outward, float radius, float slot = 30f)
        {
            Lathe(colour, at - outward.normalized * radius * 0.3f, outward, fine && radius < 0.004f ? 8 : 10, (0f, radius), (radius * 0.55f, radius), (radius * 0.75f, radius * 0.8f));
            Quaternion turn = Quaternion.LookRotation(outward, Mathf.Abs(outward.normalized.y) > 0.9f ? Vector3.forward : Vector3.up) * Quaternion.Euler(0f, 0f, slot);
            Turned(Dark, at + outward.normalized * radius * 0.45f, new Vector3(radius * 1.5f, radius * 0.26f, radius * 0.12f), turn, 0f);
        }

        public void Rivet(Color colour, Vector3 at, Vector3 outward, float radius) =>
            Lathe(colour, at - outward.normalized * radius * 0.2f, outward, fine ? 6 : 8, (0f, radius), (radius * 0.35f, radius * 0.9f), (radius * 0.7f, radius * 0.5f), (radius * 0.8f, 0f));

        // ---- Along a line ----

        // From point to point, so wide and so high at each: stocks, grips, hoses, slings.
        // square: 1 = round, 0.5 = a box with rounded corners. hint: which way "high" is.
        public void Sweep(Color colour, int sides, float square, Vector3 hint, bool closed, params (Vector3 at, float wide, float high)[] cuts)
        {
            if (!plain) FarSweep(colour, sides, square, hint, closed, cuts);
            int count = cuts.Length;
            var rings = new Vector3[count][];
            Vector3 up = hint;

            for (int i = 0; i < count; i++)
            {
                Vector3 before = cuts[closed ? (i + count - 1) % count : Mathf.Max(0, i - 1)].at, after = cuts[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)].at;
                Vector3 ahead = (after - before).normalized;
                up = (up - ahead * Vector3.Dot(up, ahead)).normalized;
                Vector3 right = Vector3.Cross(up, ahead);
                rings[i] = new Vector3[sides];

                for (int s = 0; s < sides; s++)
                {
                    float angle = (s + 0.5f) * Mathf.PI * 2f / sides, x = Mathf.Cos(angle), y = Mathf.Sin(angle);
                    x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), square);
                    y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), square);
                    rings[i][s] = cuts[i].at + right * (x * cuts[i].wide) + up * (y * cuts[i].high);
                }
            }

            for (int i = 0; i + 1 < count || (closed && i < count); i++)
            for (int s = 0; s < sides; s++) Quad(colour, rings[i][s], rings[i][(s + 1) % sides], rings[(i + 1) % count][(s + 1) % sides], rings[(i + 1) % count][s]);

            for (int s = 0; !closed && s < sides; s++)
            {
                Quad(colour, rings[0][(s + 1) % sides], rings[0][s], cuts[0].at, cuts[0].at);
                Quad(colour, rings[count - 1][s], rings[count - 1][(s + 1) % sides], cuts[count - 1].at, cuts[count - 1].at);
            }
        }

        // Along z: length, height of its middle, half its width, half its height.
        public void Stock(Color colour, int sides, float square, params (float z, float y, float wide, float high)[] cuts) =>
            Sweep(colour, sides, square, Vector3.up, false, cuts.Select(c => (new Vector3(0f, c.y, c.z), c.wide, c.high)).ToArray());

        public void Hose(Color colour, float radius, int sides, int steps, params Vector3[] through) =>
            Sweep(colour, sides, 1f, Mathf.Abs((through[1] - through[0]).normalized.y) > 0.9f ? Vector3.forward : Vector3.up, false, Curve(through, steps).Select(p => (p, radius, radius)).ToArray());

        // Cord wound round a hose along the same line: turn by turn so far apart.
        public void Coil(Color colour, float radius, float thick, float apart, params Vector3[] through)
        {
            List<Vector3> line = Curve(through, 12);
            float gone = apart;

            for (int i = 1; i < line.Count; i++)
            {
                Vector3 way = (line[i] - line[i - 1]).normalized;
                float step = Vector3.Distance(line[i], line[i - 1]);
                for (; gone < step; gone += apart) Ring(colour, line[i - 1] + way * gone, way, radius, thick, 12, 4);
                gone -= step;
            }
        }

        // A flat band bent in the plane of the gun (height, length), `wide` across it: a
        // trigger guard, a lever, a strap.
        public void Strap(Color colour, float x, float wide, float thick, int steps, params (float y, float z)[] through) =>
            Sweep(colour, 8, 0.45f, Vector3.right, false, Curve(through.Select(p => new Vector3(x, p.y, p.z)).ToArray(), steps).Select(p => (p, thick * 0.5f, wide * 0.5f)).ToArray());

        public void Ring(Color colour, Vector3 centre, Vector3 axis, float radius, float thick, int around, int sides = 6)
        {
            Quaternion turn = Quaternion.LookRotation(axis, Mathf.Abs(axis.normalized.y) > 0.9f ? Vector3.forward : Vector3.up);
            Sweep(colour, sides, 1f, turn * Vector3.forward, true, Enumerable.Range(0, around).Select(i => (centre + turn * Round(i, around) * radius, thick, thick)).ToArray());
        }

        // Points on a smooth line through all of these.
        public static List<Vector3> Curve(Vector3[] p, int steps)
        {
            var line = new List<Vector3>();

            for (int i = 0; i + 1 < p.Length; i++)
            {
                Vector3 a = i > 0 ? p[i - 1] : p[0] * 2f - p[1], b = p[i], c = p[i + 1], d = i + 2 < p.Length ? p[i + 2] : c * 2f - b;

                for (int s = 0; s < steps; s++)
                {
                    float t = s / (float)steps;
                    line.Add(0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t));
                }
            }

            line.Add(p[p.Length - 1]);
            return line;
        }

        // ---- Cut out of a plate ----

        // An outline (length, height) as thick as from x to x, its edges taken off.
        public void Cut(Color colour, float fromX, float toX, float bevel, params (float z, float y)[] outline)
        {
            if (!plain) FarCut(colour, fromX, toX, outline);
            Vector2[] edge = outline.Select(p => new Vector2(p.z, p.y)).ToArray();
            float area = 0f;
            for (int i = 0; i < edge.Length; i++) area += edge[i].x * edge[(i + 1) % edge.Length].y - edge[(i + 1) % edge.Length].x * edge[i].y;
            if (area < 0f) System.Array.Reverse(edge);
            int n = edge.Length;
            Vector2 Away(int i) { Vector2 d = (edge[(i + 1) % n] - edge[i]).normalized; return new Vector2(d.y, -d.x); }
            Vector2[] inner = Enumerable.Range(0, n).Select(i =>
            {
                Vector2 a = Away((i + n - 1) % n), b = Away(i), mid = (a + b).normalized;
                return edge[i] - mid * Mathf.Min(bevel / Mathf.Max(0.35f, Vector2.Dot(mid, b)), bevel * 2f);
            }).ToArray();
            Vector3 P(float x, Vector2 p) => new Vector3(x, p.y, p.x);
            List<int> flat = Clip(inner);

            foreach (int side in new[] { -1, 1 })
            {
                float outer = side < 0 ? fromX : toX, shoulder = outer - side * bevel;
                for (int t = 0; t < flat.Count; t += 3) Face(colour, Vector3.right * side, P(outer, inner[flat[t]]), P(outer, inner[flat[t + 1]]), P(outer, inner[flat[t + 2]]), P(outer, inner[flat[t + 2]]));

                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    Vector3 away = new Vector3(side * 0.7f, Away(i).y, Away(i).x);
                    Face(Rubbed(colour), away, P(outer, inner[i]), P(outer, inner[next]), P(shoulder, edge[next]), P(shoulder, edge[i]));
                }
            }

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                Face(colour, new Vector3(0f, Away(i).y, Away(i).x), P(fromX + bevel, edge[i]), P(fromX + bevel, edge[next]), P(toX - bevel, edge[next]), P(toX - bevel, edge[i]));
            }
        }

        // Ear by ear: an outline may have hollows.
        private static List<int> Clip(Vector2[] p)
        {
            var left = Enumerable.Range(0, p.Length).ToList();
            var triangles = new List<int>();
            float Side(Vector2 a, Vector2 b, Vector2 c) => (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);

            while (left.Count > 3)
            {
                int ear = -1;

                for (int i = 0; i < left.Count && ear < 0; i++)
                {
                    int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                    if (Side(p[a], p[b], p[c]) <= 0f) continue;
                    if (left.All(o => o == a || o == b || o == c || Side(p[a], p[b], p[o]) < 0f || Side(p[b], p[c], p[o]) < 0f || Side(p[c], p[a], p[o]) < 0f)) ear = i;
                }

                if (ear < 0) ear = 0;
                triangles.AddRange(new[] { left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count] });
                left.RemoveAt(ear);
            }

            triangles.AddRange(left);
            return triangles;
        }

        // ---- On a surface ----

        // A strap lying on something: where it touches and which way is out, smoothed
        // between (steps), so far off it. closed: all the way round.
        public void Band(Color colour, float wide, float thick, bool closed, float off, int steps, params (Vector3 at, Vector3 outward)[] on)
        {
            int n = on.Length;
            var line = new List<(Vector3 at, Vector3 outward)>();
            (Vector3 at, Vector3 outward) On(int i) => closed ? on[(i + n) % n] : on[Mathf.Clamp(i, 0, n - 1)];
            static Vector3 Between(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t) => 0.5f * (2f * b + (c - a) * t + (2f * a - 5f * b + 4f * c - d) * t * t + (3f * b - a - 3f * c + d) * t * t * t);
            for (int i = 0; i < (closed ? n : n - 1); i++) for (int s = 0; s < steps; s++) { float t = s / (float)steps; line.Add((Between(On(i - 1).at, On(i).at, On(i + 1).at, On(i + 2).at, t), Vector3.Slerp(On(i).outward, On(i + 1).outward, t).normalized)); }
            if (!closed) line.Add(on[n - 1]);
            if (!plain) FarBand(colour, wide, thick, closed, off, line);
            int count = line.Count;
            var rings = new Vector3[count][];
            float half = wide * 0.5f, edge = Mathf.Min(thick * 0.45f, half * 0.4f);

            for (int i = 0; i < count; i++)
            {
                Vector3 ahead = (line[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)].at - line[closed ? (i + count - 1) % count : Mathf.Max(0, i - 1)].at).normalized;
                Vector3 up = Vector3.ProjectOnPlane(line[i].outward, ahead).normalized, right = Vector3.Cross(up, ahead);
                Vector3 P(float x, float y) => line[i].at + up * (off + y) + right * x;
                rings[i] = new[] { P(half, 0f), P(half, thick - edge), P(half - edge, thick), P(-half + edge, thick), P(-half, thick - edge), P(-half, 0f) };
            }

            for (int i = 0; i + 1 < count || (closed && i < count); i++)
            {
                Vector3[] a = rings[i], b = rings[(i + 1) % count];
                Vector3 middle = (a[0] + a[4] + b[0] + b[4]) * 0.25f;
                for (int s = 0; s < 6; s++) { int t = (s + 1) % 6; Face(colour, (a[s] + a[t] + b[s] + b[t]) * 0.25f - middle, a[s], a[t], b[t], b[s]); }
            }

            for (int end = 0; end < 2 && !closed; end++)
            {
                Vector3[] r = rings[end == 0 ? 0 : count - 1];
                Vector3 outward = end == 0 ? line[0].at - line[1].at : line[count - 1].at - line[count - 2].at;
                Face(colour, outward, r[0], r[1], r[4], r[5]);
                Face(colour, outward, r[1], r[2], r[3], r[4]);
            }
        }

        // ---- Beaten sheet ----

        // A bent surface over u and v, so thick, its outside away from `behind`.
        public void Sheet(Color colour, System.Func<float, float, Vector3> at, Vector2 u, Vector2 v, int across, int down, float thick, Vector3 behind, float lift = 0f, Color? inside = null)
        {
            Vector3 On(int i, int j) => at(Mathf.Lerp(u.x, u.y, i / (float)across), Mathf.Lerp(v.x, v.y, j / (float)down));

            Vector3 Way(int i, int j)
            {
                // Made large first: Unity calls the product of two very short lines nothing.
                Vector3 way = Vector3.Cross((On(Mathf.Min(i + 1, across), j) - On(Mathf.Max(i - 1, 0), j)) * 1000f, (On(i, Mathf.Min(j + 1, down)) - On(i, Mathf.Max(j - 1, 0))) * 1000f).normalized;
                return Vector3.Dot(way, On(i, j) - behind) < 0f ? -way : way;
            }

            Vector3 Outer(int i, int j) => On(i, j) + Way(i, j) * lift;
            Vector3 Inner(int i, int j) => On(i, j) + Way(i, j) * (lift - thick);
            Vector3 middle = On(across / 2, down / 2);
            // What lies on something else a little higher over it: both are rougher from afar.
            if (!plain) FarSheet(colour, inside ?? colour, across, down, (i, j) => On(i, j) + Way(i, j) * (lift > 0.003f ? lift + 0.006f : lift), Way);

            for (int i = 0; i < across; i++)
            for (int j = 0; j < down; j++)
            {
                Face(colour, Way(i, j), Outer(i, j), Outer(i + 1, j), Outer(i + 1, j + 1), Outer(i, j + 1));
                Face(inside ?? colour, -Way(i, j), Inner(i, j), Inner(i + 1, j), Inner(i + 1, j + 1), Inner(i, j + 1));
            }

            void Rim(int i, int j, int i2, int j2) => Face(colour, (On(i, j) + On(i2, j2)) * 0.5f - middle, Outer(i, j), Outer(i2, j2), Inner(i2, j2), Inner(i, j));
            for (int i = 0; i < across; i++) { Rim(i, 0, i + 1, 0); Rim(i, down, i + 1, down); }
            for (int j = 0; j < down; j++) { Rim(0, j, 0, j + 1); Rim(across, j, across, j + 1); }
        }

        private static Vector3 Round(int i, int sides)
        {
            float angle = i * 2f * Mathf.PI / sides;
            return new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
        }

        // ---- Done ----

        // Where on the paint it is, from where it is: the grain runs along +z.
        private Matrix4x4 laid = Matrix4x4.identity;

        // Drawn lying, along the grain, and stood up; `shift` keeps its faces off the folds of the paint.
        public Facets Stood(Quaternion up, Vector3 shift)
        {
            Facets stood = In(Matrix4x4.Rotate(up));
            stood.laid = Matrix4x4.TRS(shift, Quaternion.Inverse(up), Vector3.one);
            return stood;
        }

        // The same in other axes (a bone's own).
        public Facets In(Matrix4x4 axes)
        {
            var moved = new Facets { fine = fine, laid = laid };
            moved.points.AddRange(points.Select(p => axes.MultiplyPoint3x4(p)));
            foreach (KeyValuePair<Color, List<int>> face in faces) moved.faces[face.Key] = face.Value;
            moved.plain = plain;
            moved.smooth = smooth;
            foreach (KeyValuePair<int, Vector2> spot in pictured) moved.pictured[spot.Key] = spot.Value;
            if (afar != null) moved.afar = afar.In(axes);
            foreach ((string part, Facets shape) in parts) moved.parts.Add((part, shape.In(axes)));
            return moved;
        }

        // The other's faces become this one's.
        public void Join(Facets other)
        {
            if (!plain && other.afar != null) Afar.Join(other.afar);
            int from = points.Count;
            points.AddRange(other.points);
            foreach (KeyValuePair<int, Vector2> spot in other.pictured) pictured[spot.Key + from] = spot.Value;

            foreach (KeyValuePair<Color, List<int>> face in other.faces)
            {
                if (!faces.TryGetValue(face.Key, out List<int> list)) faces[face.Key] = list = new List<int>();
                list.AddRange(face.Value.Select(i => i + from));
            }
        }

        // To be felt from both sides.
        public Mesh Solid()
        {
            var mesh = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(points);
            mesh.SetTriangles(faces.Values.SelectMany(f => f).ToArray(), 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private Mesh Mesh(out Material[] paints)
        {
            if (fine) return Painted(out paints);
            var mesh = new Mesh { indexFormat = points.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16, subMeshCount = faces.Count };
            mesh.SetVertices(points);
            int part = 0;
            foreach (List<int> list in faces.Values) mesh.SetTriangles(list, part++);
            mesh.RecalculateNormals();
            if (plain) Rounded(mesh, 0.7f); else if (smooth) Rounded(mesh, 0.86f);
            Pictured(mesh);
            mesh.RecalculateBounds();
            paints = faces.Keys.Select(Paint).ToArray();
            return mesh;
        }

        public GameObject Show(string name)
        {
            var root = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            Mesh mesh = Mesh(out Material[] paints);
            mesh.name = name;
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            root.GetComponent<MeshRenderer>().sharedMaterials = paints;
            foreach ((string part, Facets shape) in parts) shape.Show(name + "_" + part).transform.SetParent(root.transform, false);
            return root;
        }

        // The prefab is written over, not made anew: what refers to it goes on doing so.
        public GameObject Save(string name, string path)
        {
            GameObject root = Show(name);
            string meshPath = Path.ChangeExtension(path, ".asset");
            var known = AssetDatabase.LoadAllAssetsAtPath(meshPath).OfType<Mesh>().ToList();

            // The meshes too: one deleted and made again leaves the prefab without any.
            foreach (MeshFilter shape in root.GetComponentsInChildren<MeshFilter>())
            {
                Mesh made1 = shape.sharedMesh, old = known.Find(m => m.name == made1.name) ?? (shape.gameObject == root ? AssetDatabase.LoadMainAssetAtPath(meshPath) as Mesh : null);

                if (old != null)
                {
                    // By hand: CopySerialized leaves the old one on the screen till the next start.
                    old.Clear();
                    old.indexFormat = made1.indexFormat;
                    old.vertices = made1.vertices;
                    old.normals = made1.normals;
                    if (made1.uv.Length > 0) old.uv = made1.uv;
                    old.subMeshCount = made1.subMeshCount;
                    for (int part = 0; part < made1.subMeshCount; part++) old.SetTriangles(made1.GetTriangles(part), part);
                    old.RecalculateBounds();
                    old.name = made1.name;
                    shape.sharedMesh = old;
                    known.Remove(old);
                    EditorUtility.SetDirty(old);
                    Object.DestroyImmediate(made1);
                }
                else if (AssetDatabase.LoadMainAssetAtPath(meshPath) == null) AssetDatabase.CreateAsset(made1, meshPath);
                else AssetDatabase.AddObjectToAsset(made1, meshPath);
            }

            foreach (Mesh gone in known) Object.DestroyImmediate(gone, true);
            AssetDatabase.SaveAssets();
            GameObject made = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return made;
        }

        public static Material PaintOf(Color colour) => Paint(colour);

        // One material per colour, shared by all of them; as dull as the packs' own.
        private static Material Paint(Color colour)
        {
            // To be seen through.
            if (colour == ClearGlass) return GreenGlass();
            if (colour == ClearRed) return RedGlass();
            if (colour == ClearVial) return SeeThrough("Vial", new Color(0.62f, 0.68f, 0.68f, 0.2f));
            if (colour == ClearDose) return SeeThrough("Dose", new Color(0.5f, 0.36f, 0.15f, 0.42f));
            if (colour.r < 0f) return PicturePaint(pictures[Mathf.RoundToInt(-colour.r) - 1]);
            const string folder = "Assets/Data/Weapons/Gadgets";
            EnsureFolder(folder);
            string path = folder + "/" + ColorUtility.ToHtmlStringRGB(colour) + ".mat";
            Material paint = AssetDatabase.LoadAssetAtPath<Material>(path);
            // Cloth does not shine.
            bool polished = colour == Chestnut || colour == ChestnutDark; // leather: shinier, and it flashes white in the sun
            bool dull = colour == Canvas || colour == CanvasDark || colour == Linen || colour == LinenDark || Cloths.Contains(colour);

            if (paint != null)
            {
                if (dull && paint.GetFloat("_Smoothness") > 0.2f) { paint.SetFloat("_Smoothness", 0.15f); EditorUtility.SetDirty(paint); }
                if (polished && paint.GetFloat("_Smoothness") > 0.5f) { paint.SetFloat("_Smoothness", 0.42f); EditorUtility.SetDirty(paint); }
                return paint;
            }

            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = colour };
            paint.SetFloat("_Metallic", 0f);
            paint.SetFloat("_Smoothness", colour == Lens || colour == RedLens || colour == GreenLens ? 0.9f : colour == Bright || colour == OldBrass || colour == Gilt || colour == SpikeSteel ? 0.7f : polished ? 0.42f : colour == Glass ? 0.75f : dull ? 0.15f : 0.5f);

            AssetDatabase.CreateAsset(paint, path);
            return paint;
        }
    }
}
