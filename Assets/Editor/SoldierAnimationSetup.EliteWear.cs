using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// What the elites wear, each made round the soldier's own body by feeling its surface
// (the rest pose, facing +z, his right +x): plates, shoulder pieces, helmets, goggles
// and neck cloths, bandolier, holster, gauntlets, the flame trooper's cape. After what was
// really worn (the Sappenpanzer, raiders' skull caps) and the elites of Battlefield 1.
// Prefabs/Equipment/Elites/<piece>_<tag>, written over each time (batch
// SetUpEliteWearFromCommandLine). Look only: no colliders.
public static partial class SoldierAnimationSetup
{
    private const string EliteFolder = EquipmentFolder + "/Elites";

    // His surface, felt from outside.
    private sealed class Figure
    {
        public Transform helmet, head, chest, spine;
        public Transform[] upper, lower, hand; // left, right
        public Vector3[] eyes;
        public float neckY, shoulderY, eyeY, beltY, middleZ, headZ, headTop;
        private readonly List<MeshCollider> surfaces = new List<MeshCollider>();

        public Figure(GameObject man, Animator animator, SoldierKit.Side known, float belt)
        {
            foreach (SkinnedMeshRenderer skin in man.GetComponentsInChildren<SkinnedMeshRenderer>().Where(s => s.name.Contains("LOD0")))
            {
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                Add(baked, skin.transform.position, skin.transform.rotation, skin.transform.lossyScale);
            }

            Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
            helmet = man.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("Chr_Attach") && t.name.Contains("Helmet"));
            head = Bone(HumanBodyBones.Head);
            chest = Bone(HumanBodyBones.Chest);
            spine = Bone(HumanBodyBones.Spine);
            upper = new[] { Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.RightUpperArm) };
            lower = new[] { Bone(HumanBodyBones.LeftLowerArm), Bone(HumanBodyBones.RightLowerArm) };
            hand = new[] { Bone(HumanBodyBones.LeftHand), Bone(HumanBodyBones.RightHand) };
            eyes = known != null && known.eyeAt.Length == 2 ? new[] { head.TransformPoint(known.eyeAt[1].position), head.TransformPoint(known.eyeAt[0].position) }
                : new[] { head.position + new Vector3(-0.027f, 0.052f, 0.084f), head.position + new Vector3(0.027f, 0.052f, 0.084f) };
            neckY = Bone(HumanBodyBones.Neck).position.y;
            shoulderY = upper[0].position.y;
            eyeY = eyes[0].y;
            beltY = belt;
            float breast = Mathf.Lerp(beltY, shoulderY, 0.6f);
            middleZ = (Front(0f, breast).at.z + Back(0f, breast).at.z) * 0.5f;
            headZ = (Front(0f, eyeY + 0.03f).at.z + Back(0f, eyeY + 0.03f).at.z) * 0.5f;
            headTop = Feel(new Vector3(0f, eyeY + 1f, headZ), Vector3.down, 1.5f, out Vector3 top, out _) ? top.y : eyeY + 0.12f;
        }

        private void Add(Mesh mesh, Vector3 at, Quaternion turn, Vector3 scale)
        {
            MeshCollider surface = new GameObject("Surface").AddComponent<MeshCollider>();
            surface.transform.SetPositionAndRotation(at, turn);
            surface.transform.localScale = scale;
            surface.sharedMesh = mesh;
            surfaces.Add(surface);
            Physics.SyncTransforms();
        }

        // His brows, nose and cheeks too: they stand out from the blank face of the packs' man.
        public void PutOnFace(SoldierKit.Side known) { if (known != null && known.faces.Length > 0) Add(known.faces[0], head.position, head.rotation, head.lossyScale); }

        // And his own steel helmet.
        public void PutOnHelmet() { foreach (MeshFilter shell in helmet.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0"))) Add(shell.sharedMesh, shell.transform.position, shell.transform.rotation, shell.transform.lossyScale); }

        // Something made as a prefab, in the helmet's axes.
        public void PutOnHead(GameObject thing) { foreach (MeshFilter part in thing.GetComponentsInChildren<MeshFilter>()) Add(part.sharedMesh, helmet.position, helmet.rotation, helmet.lossyScale); }

        // What is made next goes over this too.
        public void PutOn(Facets piece) => Add(piece.Solid(), Vector3.zero, Quaternion.identity, Vector3.one);

        // Off with all of it again.
        public void Undress(int keep) { while (surfaces.Count > keep) { Object.DestroyImmediate(surfaces[surfaces.Count - 1].gameObject); surfaces.RemoveAt(surfaces.Count - 1); } }
        public int Layers => surfaces.Count;

        public bool Feel(Vector3 from, Vector3 way, float far, out Vector3 at, out Vector3 normal)
        {
            float nearest = far;
            at = from + way * far;
            normal = -way;

            foreach (MeshCollider surface in surfaces)
            {
                if (surface.Raycast(new Ray(from, way), out RaycastHit hit, nearest)) { nearest = hit.distance; at = hit.point; normal = hit.normal; }
            }

            return nearest < far;
        }

        private (Vector3 at, Vector3 outward) Line(Vector3 from, Vector3 way) => Feel(from, way, 2f, out Vector3 at, out Vector3 normal) ? (at, normal) : (from + way, -way);
        public (Vector3 at, Vector3 outward) Front(float x, float y) => Line(new Vector3(x, y, 1f), Vector3.back);
        public (Vector3 at, Vector3 outward) Back(float x, float y) => Line(new Vector3(x, y, -1f), Vector3.forward);
        public (Vector3 at, Vector3 outward) Over(float x, float z) => Line(new Vector3(x, shoulderY + 0.2f, z), Vector3.down);
        public (Vector3 at, Vector3 outward) Beside(int side, float y, float z) => Line(new Vector3(side, y, z), Vector3.left * side);

        // How far he reaches from an axis this way.
        public float Reach(Vector3 middle, Vector3 way, float least, float most) =>
            Feel(middle + way * 0.6f, -way, 0.6f, out Vector3 at, out _) ? Mathf.Clamp(Vector3.Dot(at - middle, way), least, most) : least;
    }

    private static (Color plate, Color edge) RaiderSteel(bool allied) => allied ? (new Color(0.29f, 0.268f, 0.222f), new Color(0.43f, 0.402f, 0.342f)) : (new Color(0.212f, 0.24f, 0.242f), new Color(0.332f, 0.365f, 0.362f));

    // The British one's has a tad of brown in it (his wish: "just a tad").
    private static (Color plate, Color edge) SentrySteel(bool allied) => allied ? (new Color(0.186f, 0.166f, 0.143f), new Color(0.277f, 0.252f, 0.218f)) : (new Color(0.146f, 0.163f, 0.168f), new Color(0.226f, 0.25f, 0.254f));

    private static Vector3 Way(float degrees) => Quaternion.Euler(0f, degrees, 0f) * Vector3.forward;

    // Felt all over a grid, the folds of the cloth evened out: a sheet lies on the highest
    // of them. `mirror`: the same on both his sides.
    private static System.Func<float, float, float> Even(int across, int down, System.Func<float, float, float> felt, bool mirror, bool round, int soften = 2)
    {
        var r = new float[across + 1, down + 1];
        for (int i = 0; i <= across; i++) for (int j = 0; j <= down; j++) r[i, j] = felt(-1f + 2f * i / across, j / (float)down);
        int Beside(int i) => round ? (i + across) % across : Mathf.Clamp(i, 0, across);

        for (int pass = 0; pass <= soften; pass++)
        {
            var was = (float[,])r.Clone();

            for (int i = 0; i <= across; i++)
            for (int j = 0; j <= down; j++)
            {
                float a = was[Beside(i - 1), j], b = was[Beside(i + 1), j], c = was[i, Mathf.Max(0, j - 1)], d = was[i, Mathf.Min(down, j + 1)];
                r[i, j] = pass == 0 ? Mathf.Max(was[i, j], Mathf.Max((a + b) * 0.5f, (c + d) * 0.5f)) : was[i, j] * 0.4f + (a + b + c + d) * 0.15f;
            }
        }

        if (mirror) for (int i = 0; i <= across / 2; i++) for (int j = 0; j <= down; j++) r[i, j] = r[across - i, j] = Mathf.Max(r[i, j], r[across - i, j]);

        return (u, v) =>
        {
            float x = Mathf.Clamp01((u + 1f) * 0.5f) * across, y = Mathf.Clamp01(v) * down;
            int i = Mathf.Min((int)x, across - 1), j = Mathf.Min((int)y, down - 1);
            return Mathf.Lerp(Mathf.Lerp(r[i, j], r[i + 1, j], x - i), Mathf.Lerp(r[i, j + 1], r[i + 1, j + 1], x - i), y - j);
        };
    }

    // ---- Plates ----

    // The breastplate: from low to high (above the belt), scooped out at the neck, cut away
    // for the arms; hooks over the shoulders. lames: the plates hung below it.
    private static Facets BreastPlate(Figure b, Color plate, Color edge, float low, bool rolled, bool used, System.Action<Facets, System.Func<float, float, Vector3>, Vector3> more = null)
    {
        var f = new Facets();
        var axis = new Vector3(0f, 0f, b.middleZ);
        float bottom = b.beltY + low, top = b.shoulderY + 0.035f;
        float Half(float v) => Mathf.Lerp(76f, 43f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 0.95f, v)));
        float Up(float u, float v) => Mathf.Lerp(bottom - 0.012f * (1f - u * u), top - 0.062f * Mathf.Pow(1f - Mathf.Clamp01(Mathf.Abs(u) * 1.12f), 0.8f), v);
        System.Func<float, float, float> far = Even(24, 12, (u, v) => b.Reach(axis + Vector3.up * Up(u, v), Way(u * Half(v)), 0.08f, 0.24f), true, false, 3);
        Vector3 At(float u, float v) => axis + Vector3.up * Up(u, v) + Way(u * Half(v)) * (far(u, v) + 0.011f + 0.012f * Mathf.Sin(Mathf.Clamp01(v * 0.85f + 0.1f) * Mathf.PI));
        Vector3 behind = axis + Vector3.up * Mathf.Lerp(bottom, top, 0.4f);
        Vector2 all = new Vector2(-1f, 1f), whole = new Vector2(0f, 1f);
        f.Sheet(plate, At, all, whole, 24, 12, 0.005f, behind);

        var rim = new List<Vector3>();
        for (int i = 0; i < 24; i++) rim.Add(At(-1f + i / 12f, 1f));
        for (int i = 12; i > 0; i--) rim.Add(At(1f, i / 12f));
        for (int i = 24; i > 0; i--) rim.Add(At(-1f + i / 12f, 0f));
        for (int i = 0; i < 12; i++) rim.Add(At(-1f, i / 12f));
        f.Sweep(rolled ? edge : plate, 7, 1f, Vector3.forward, true, rim.Select(p => (p, rolled ? 0.0052f : 0.0036f, rolled ? 0.0052f : 0.0036f)).ToArray());

        Vector3 Out(Vector3 p) => new Vector3(p.x, 0f, p.z - b.middleZ).normalized;
        foreach (int side in Sides)
        {
            foreach (float v in new[] { 0.12f, 0.4f }) { Vector3 p = At(side * 0.88f, v); f.Rivet(edge, p, Out(p), 0.0062f); }
            if (rolled) foreach (float u in new[] { 0.25f, 0.55f }) { Vector3 p = At(side * u, 0.06f); f.Rivet(edge, p, Out(p), 0.0055f); }

            // Over the shoulder and down the back, with a buckle.
            float x = side * 0.112f;
            var hook = new List<(Vector3 at, Vector3 outward)> { b.Front(x, top - 0.06f), b.Front(x, top - 0.03f) };
            hook[0] = (At(side * 0.74f, 0.84f), new Vector3(0f, 0.2f, 1f).normalized);
            hook[1] = (At(side * 0.8f, 0.97f) + Vector3.up * 0.004f, new Vector3(0f, 0.6f, 0.8f).normalized);
            foreach (float z in new[] { 0.045f, 0f, -0.045f }) { (Vector3 at, Vector3 outward) = b.Over(x, b.middleZ + z); hook.Add((at, Vector3.up)); }
            f.Band(rolled ? Leather : plate, rolled ? 0.044f : 0.062f, 0.004f, false, 0.006f, 3, hook.ToArray());
            (Vector3 at, Vector3 outward) back = b.Back(x, b.shoulderY - 0.05f), lower = b.Back(x * 0.8f, b.shoulderY - 0.16f);
            f.Band(Leather, 0.034f, 0.0034f, false, 0.007f, 3, (hook[4].at, new Vector3(0f, 0.8f, -0.6f).normalized), (back.at, Vector3.back), (lower.at, Vector3.back), b.Back(side * 0.13f, bottom + 0.03f));
            Quaternion flat = Quaternion.LookRotation(Vector3.up, Vector3.back);
            foreach (int end in Sides)
            {
                f.Turned(Brass, back.at + Vector3.back * 0.011f + Vector3.right * end * 0.021f, new Vector3(0.005f, 0.005f, 0.034f), flat, 0.0015f);
                f.Turned(Brass, back.at + Vector3.back * 0.011f + Vector3.up * end * 0.0155f, new Vector3(0.045f, 0.005f, 0.005f), flat, 0.0015f);
            }
        }

        // Round his back at the waist, from side to side.
        var round = new List<(Vector3 at, Vector3 outward)>();
        for (int i = 0; i <= 8; i++) { Vector3 way = Way(80f + i * 25f); round.Add((axis + Vector3.up * (bottom + 0.035f) + way * b.Reach(axis + Vector3.up * (bottom + 0.035f), way, 0.1f, 0.24f), way)); }
        f.Band(Leather, 0.034f, 0.0034f, false, 0.006f, 2, round.ToArray());

        // Paint knocked off, and rust where it has been off for longer.
        if (used) foreach ((float u, float v, float wide, float tall, bool bare) in new[] { (-0.5f, 0.62f, 0.06f, 0.05f, true), (0.28f, 0.28f, 0.05f, 0.075f, true), (0.62f, 0.5f, 0.055f, 0.045f, false), (-0.16f, 0.12f, 0.075f, 0.04f, false), (0.1f, 0.74f, 0.045f, 0.035f, true), (-0.68f, 0.24f, 0.04f, 0.06f, false) }) Blot(f, bare ? Worn : Rust, At, u, v, wide, tall, behind);
        more?.Invoke(f, At, behind);
        return f;
    }

    // Three plates over the belly, each a little narrower and hung under the last; the
    // lowest ends in a tongue.
    private static Facets Lames(Figure b, Color plate, Color edge, float from)
    {
        var f = new Facets();
        float[] tops = { from + 0.03f, from - 0.052f, from - 0.128f }, lows = { from - 0.07f, from - 0.146f, from - 0.262f }, halves = { 60f, 55f, 47f };
        var axis = new Vector3(0f, 0f, b.middleZ);
        System.Func<float, float, float> far = Even(20, 12, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(lows[2], tops[0], v), Way(u * 62f), 0.09f, 0.3f), true, false, 3);

        for (int row = 2; row >= 0; row--)
        {
            int at = row;
            Vector3 At(float u, float v)
            {
                float y = Mathf.Lerp(at == 2 ? Mathf.Lerp(tops[2] - 0.045f, lows[2], Mathf.Sqrt(Mathf.Max(0f, 1f - u * u))) : lows[at] - 0.008f * (1f - u * u), tops[at], v);
                float turn = u * halves[at];
                return axis + Vector3.up * y + Way(turn) * (far(turn / 62f, Mathf.InverseLerp(lows[2], tops[0], y)) + 0.019f - at * 0.0035f + (1f - v) * (at == 2 ? 0.034f : 0.006f));
            }

            Vector3 behind = axis + Vector3.up * (tops[at] + lows[at]) * 0.5f;
            f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), at == 2 ? 22 : 18, 5, 0.0045f, behind);
            f.Sweep(edge, 6, 1f, Vector3.forward, false, Enumerable.Range(0, 23).Select(i => (At(-1f + i / 11f, 0f), 0.0034f, 0.0034f)).ToArray());
            foreach (float u in new[] { -0.72f, 0.72f }) { Vector3 p = At(u, at == 2 ? 0.86f : 0.7f); f.Rivet(edge, p, new Vector3(p.x, 0f, p.z - b.middleZ).normalized, 0.006f); }
        }

        return f;
    }

    // Three plates over a shoulder, the uppermost a cap. side: 0 left, 1 right.
    private static Facets Shoulder(Figure b, int side, Color plate, Color edge, bool cross, bool badged = false)
    {
        var f = new Facets();
        Vector3 joint = b.upper[side].position, along = (b.lower[side].position - joint).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along) * (side == 0 ? -1f : 1f);
        if (ahead.z < 0f) ahead = -ahead;
        float arm = Vector3.Distance(joint, b.lower[side].position);
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        const float from = -0.2f, to = 0.72f;
        System.Func<float, float, float> far = Even(14, 12, (u, v) => b.Reach(joint + along * Mathf.Lerp(from, to, v) * arm, Out(u * 100f), 0.045f, 0.088f), false, false, 3);
        (float start, float end, float half)[] rows = { (-0.17f, 0.27f, 98f), (0.2f, 0.47f, 88f), (0.41f, 0.67f, 80f) };

        for (int row = 2; row >= 0; row--)
        {
            (float start, float end, float half) = rows[row];
            int at = row;
            Vector3 At(float u, float v)
            {
                float t = Mathf.Lerp(start, end - (at == 2 ? 0.05f * u * u : 0f), v), dome = at == 0 ? 0.011f * Mathf.Sin(Mathf.Clamp01(v * 0.8f + 0.2f) * Mathf.PI) - 0.02f * Mathf.Pow(1f - v, 3f) : 0f;
                return joint + along * t * arm + Out(u * half) * (far(u * half / 100f, Mathf.InverseLerp(from, to, t)) + 0.016f - at * 0.0035f + v * 0.004f + dome);
            }

            Vector3 behind = joint + along * (start + end) * 0.5f * arm;
            f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 14, at == 0 ? 7 : 4, 0.0045f, behind);
            f.Sweep(edge, 6, 1f, up, false, Enumerable.Range(0, 15).Select(i => (At(-1f + i / 7f, 1f), 0.0036f, 0.0036f)).ToArray());
            // Room for a badge on the cap.
            foreach (float u in badged && at == 0 ? new[] { -0.62f, 0.62f } : new[] { -0.62f, 0f, 0.62f }) f.Rivet(edge, At(u, 0.72f), Out(u * half), 0.0052f);

            if (cross && at == 0)
            {
                f.Sheet(Red, At, new Vector2(-0.3f, 0.3f), new Vector2(0.42f, 0.6f), 5, 2, 0.002f, behind, 0.003f);
                f.Sheet(Red, At, new Vector2(-0.1f, 0.1f), new Vector2(0.24f, 0.78f), 2, 5, 0.002f, behind, 0.0033f);
            }
        }

        f.Band(Leather, 0.022f, 0.003f, true, 0.005f, 1, Enumerable.Range(0, 12).Select(i => { Vector3 way = Out(i * 30f), middle = joint + along * 0.42f * arm; return (middle + way * b.Reach(middle, way, 0.035f, 0.075f), way); }).ToArray());
        return f;
    }

    // ---- On his head ----

    // How wide his head is at this turn (0 = ahead), a little loose.
    private static System.Func<float, float> HeadSize(Figure b, float loose)
    {
        var middle = new Vector3(0f, b.eyeY + 0.035f, b.headZ);
        float wide = Mathf.Max(b.Reach(middle, Vector3.right, 0.06f, 0.11f), b.Reach(middle, Vector3.left, 0.06f, 0.11f)) + loose;
        float deep = Mathf.Max(b.Reach(middle, Vector3.forward, 0.07f, 0.125f), b.Reach(middle, Vector3.back, 0.07f, 0.125f)) + loose;
        return turn => { float s = Mathf.Sin(turn * Mathf.Deg2Rad) / wide, c = Mathf.Cos(turn * Mathf.Deg2Rad) / deep; return 1f / Mathf.Sqrt(s * s + c * c); };
    }

    private static void Skull(Facets f, Figure b, Color plate, Color edge, System.Func<float, float> size, System.Func<float, float> brim, float brow, float loose, float from = 0.004f)
    {
        var middle = new Vector3(0f, 0f, b.headZ);
        float high = b.headTop + 0.013f - brow;
        Vector3 At(float u, float v)
        {
            float turn = u * 180f;
            if (v < 0.75f) { float rise = Mathf.Lerp(90f, 0f, v / 0.75f) * Mathf.Deg2Rad; return middle + Way(turn) * (size(turn) * Power(Mathf.Cos(rise), 0.78f)) + Vector3.up * (brow + high * Power(Mathf.Sin(rise), 0.92f)); }
            return middle + Way(turn) * (size(turn) + 0.004f * (v - 0.75f)) + Vector3.up * Mathf.Lerp(brow, brim(turn), (v - 0.75f) * 4f);
        }

        f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(from, 1f), 28, from > 0.5f ? 4 : 12, 0.004f, middle + Vector3.up * brow);
        f.Sweep(edge, 7, 1f, Vector3.up, true, Enumerable.Range(0, 28).Select(i => (At(-1f + i / 14f, 1f), 0.0042f, 0.0042f)).ToArray());
    }

    // What tells the sides apart from afar (the user's wish): the flat brim of the British helmet
    // all round, or the German one's peak in front, flared low over ears and neck, with its lugs.
    private static void Brim(Facets f, Figure b, Color plate, Color edge, System.Func<float, float> size, float y, bool allied)
    {
        var middle = new Vector3(0f, 0f, b.headZ);
        Vector3 At(float u, float v)
        {
            float turn = u * 180f, side = Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad));
            if (allied) return middle + Way(turn) * (size(turn) + Mathf.Lerp(-0.003f, 0.043f, v)) + Vector3.up * (y - (0.006f + 0.008f * side) * v * v);
            float back = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(48f, 92f, Mathf.Abs(turn)));
            return middle + Way(turn) * (size(turn) + Mathf.Lerp(-0.003f, 0.0195f, Mathf.Pow(v, Mathf.Lerp(1f, 1.5f, back))) + v * v * 0.012f * Mathf.InverseLerp(110f, 180f, Mathf.Abs(turn))) + Vector3.up * (y - Mathf.Lerp(0.009f, 0.058f, back) * v);
        }

        f.Sheet(plate, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 36, allied ? 4 : 6, 0.004f, middle + Vector3.up * (y + (allied ? -0.4f : 0f)));
        f.Sweep(edge, 7, 1f, Vector3.up, true, Enumerable.Range(0, 36).Select(i => (At(-1f + i / 18f, 1f), 0.0036f, 0.0036f)).ToArray());
        if (allied) return;
        foreach (int s in Sides) { Vector3 out1 = Way(s * 80f); f.Lathe(edge, middle + out1 * (size(s * 80f) - 0.004f) + Vector3.up * (y + 0.026f), out1, 12, (0f, 0.0105f), (0.006f, 0.0105f), (0.0075f, 0.0072f), (0.017f, 0.0072f), (0.0185f, 0.0055f)); }
    }

    // The British ones' have something of a bowler hat (the user's wish; Raider, Sentry and
    // Surgeon): a high round crown and a brim with only a slight curve up at the sides: curled
    // up high it is a hat made of metal and not a helmet with that nickname (his word). Half a
    // doughboy's helmet as well (his wish): shallower, the dome runs out into a wider brim. Gives back
    // its crown by turn, rise (degrees) and metres off it.
    private static System.Func<float, float, float, Vector3> Bowler(Facets f, Figure b, Color plate, Color edge, System.Func<float, float> size, float y)
    {
        var middle = new Vector3(0f, 0f, b.headZ);
        float high = b.headTop + 0.0195f - y;
        Vector3 Crown(float turn, float rise, float off)
        {
            float r = rise * Mathf.Deg2Rad;
            return middle + Way(turn) * ((size(turn) + 0.002f) * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(r)), 0.655f) + 0.003f * Mathf.Sin(2f * r) + off * Mathf.Cos(r)) + Vector3.up * (y - 0.003f + high * Power(Mathf.Sin(r), 0.87f) + off * Mathf.Sin(r));
        }

        // By metres over the brim.
        Vector3 Side(float turn, float up, float off) => Crown(turn, Mathf.Asin(Mathf.Pow(Mathf.Clamp01(up / high), 1f / 0.87f)) * Mathf.Rad2Deg, off);
        Vector3 inside = middle + Vector3.up * (y + 0.03f);
        f.Sheet(plate, (u, v) => Crown(u * 180f, Mathf.Lerp(89.999f, 0f, v), 0f), new Vector2(-1f, 1f), new Vector2(0f, 1f), 36, 14, 0.004f, inside);

        Vector3 Curl(float u, float v)
        {
            float turn = u * 180f, side = Mathf.Pow(Mathf.Sin(turn * Mathf.Deg2Rad), 2f);
            return middle + Way(turn) * (size(turn) + Mathf.Lerp(0.0015f, Mathf.Lerp(0.0375f, 0.034f, side), v)) + Vector3.up * (y + 0.0065f * Mathf.Pow(1f - v, 2.6f) - 0.0075f * v + 0.0125f * side * v * v * v);
        }

        f.Sheet(plate, Curl, new Vector2(-1f, 1f), new Vector2(0f, 1f), 40, 8, 0.004f, middle + Vector3.up * (y - 0.4f));
        f.Sweep(edge, 8, 1f, Vector3.up, true, Enumerable.Range(0, 40).Select(i => (Curl(-1f + i / 20f, 1f), 0.004f, 0.004f)).ToArray());

        // The band and the rivets.
        const float band = 0.0225f;
        f.Sheet(edge, (u, v) => Side(u * 180f, Mathf.Lerp(0.006f, band, v), 0.0032f), new Vector2(-1f, 1f), new Vector2(0f, 1f), 36, 2, 0.003f, inside);
        foreach (float up in new[] { 0.0085f, band }) f.Sweep(plate, 6, 1f, Vector3.up, true, Enumerable.Range(0, 36).Select(i => (Side(i * 10f, up, 0.0034f), 0.0024f, 0.0024f)).ToArray());
        for (int i = 0; i < 16; i++) { Vector3 p = Side(11.25f + i * 22.5f, band + 0.0095f, 0f); f.Rivet(edge, p, Way(11.25f + i * 22.5f), 0.0046f); }
        return Crown;
    }

    // The Sentry's: closed all round, a thick visor with a slit for each eye on two pivots.
    private static Facets ClosedHelmet(Figure b, Color plate, Color edge, bool allied)
    {
        var f = new Facets();
        float loose = allied ? 0.019f : 0.027f, brow = b.eyeY + 0.036f;
        System.Func<float, float> size = HeadSize(b, loose);
        Skull(f, b, plate, edge, size, turn => Mathf.Abs(turn) < 62f ? brow - 0.012f : Mathf.Lerp(b.eyeY - 0.085f, b.eyeY - 0.105f, Mathf.InverseLerp(80f, 180f, Mathf.Abs(turn))), brow, loose, allied ? 0.6f : 0.004f);
        if (allied) Bowler(f, b, plate, edge, turn => size(turn) - 0.001f, b.eyeY + 0.058f);
        else Brim(f, b, plate, edge, turn => size(turn) - 0.001f, b.eyeY + 0.058f, false);
        var middle = new Vector3(0f, 0f, b.headZ);
        const float half = 82f;
        float low = b.eyeY - 0.128f;

        // Over the face: high = metres over his eyes.
        Vector3 Visor(float turn, float high) => middle + Way(turn) * (size(turn) + 0.0085f + 0.02f * Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad * 1.05f)), 2f) * Mathf.Clamp01(-high * 9f + 0.35f)) + Vector3.up * (b.eyeY + high);
        void Piece(float fromTurn, float toTurn, System.Func<float, float> bottom, float top, int across, int down) =>
            f.Sheet(plate, (u, v) => { float turn = Mathf.Lerp(fromTurn, toTurn, u); return Visor(turn, Mathf.Lerp(bottom(turn), top, v)); }, new Vector2(0f, 1f), new Vector2(0f, 1f), across, down, 0.006f, middle + Vector3.up * b.eyeY);
        float Chin(float turn) => low - b.eyeY + 0.062f * Mathf.Pow(Mathf.Abs(turn) / half, 2f);
        const float slitTop = 0.0125f, slitLow = -0.0085f;
        Piece(-half, half, turn => slitTop, 0.05f, 20, 3);
        Piece(-half, half, Chin, slitLow, 20, 8);
        foreach (int side in Sides) Piece(side < 0 ? -half : 39f, side < 0 ? -39f : half, turn => slitLow - 0.001f, slitTop + 0.001f, 6, 1);
        Piece(-6.5f, 6.5f, turn => slitLow - 0.001f, slitTop + 0.001f, 2, 1);

        // Its edge, a ridge over the slits, holes to breathe through, the pivots.
        var rim = new List<Vector3>();
        for (int i = 0; i <= 20; i++) rim.Add(Visor(-half + i * half * 0.1f, 0.05f));
        for (int i = 20; i >= 0; i--) rim.Add(Visor(-half + i * half * 0.1f, Chin(-half + i * half * 0.1f)));
        f.Sweep(edge, 7, 1f, Vector3.forward, true, rim.Select(p => (p, 0.0042f, 0.0042f)).ToArray());
        foreach (float y in new[] { slitTop, slitLow }) f.Sweep(edge, 6, 1f, Vector3.up, false, Enumerable.Range(0, 13).Select(i => (Visor(-42f + i * 7f, y) + Way(-42f + i * 7f) * 0.002f, 0.0034f, 0.003f)).ToArray());
        foreach (int side in Sides)
        {
            for (int row = 0; row < 3; row++) for (int i = 0; i < 3; i++) { float turn = side * (17f + i * 7f + row % 2 * 3.5f); f.Lathe(Dark, Visor(turn, -0.05f - row * 0.013f) - Way(turn) * 0.001f, Way(turn), 8, (0f, 0.0032f), (0.0016f, 0.0032f)); }
            Vector3 pin = Visor(side * 76f, 0.028f), out1 = Way(side * 80f);
            f.Lathe(edge, pin - out1 * 0.002f, out1, 14, (0f, 0.0125f), (0.005f, 0.0125f), (0.007f, 0.011f), (0.0095f, 0.0062f));
            f.Screw(plate, pin + out1 * 0.0068f, out1, 0.0058f, 25f);
        }
        for (int i = 0; i < 9; i++) { float turn = 100f + i * 20f; f.Rivet(edge, middle + Way(turn) * (size(turn) + 0.001f) + Vector3.up * brow, Way(turn), 0.0052f); }
        return f;
    }

    // The British surgeon's: painted as his armour is, the paint chipped. No plate on the front (the user's wish).
    private static Facets SurgeonBowler(Figure b, Color paint)
    {
        var f = new Facets();
        System.Func<float, float, float, Vector3> crown = Bowler(f, b, paint, Iron, HeadSize(b, 0.0125f), b.eyeY + 0.052f);
        Vector3 inside = new Vector3(0f, b.eyeY + 0.08f, b.headZ);
        Vector3 Round(float u, float v) => crown(u * 180f, Mathf.Lerp(16f, 74f, v), 0f);
        foreach ((float u, float v, bool bare) in new[] { (-0.62f, 0.45f, true), (0.55f, 0.3f, false), (0.86f, 0.6f, true), (-0.9f, 0.2f, false) }) Blot(f, bare ? Worn : Rust, Round, u, v, 0.034f, 0.075f, inside);
        return f;
    }

    // The raider's: his side's helmet, two strips riveted over it like an X (his wish), a badge painted between
    // them in front.
    private static Facets SkullCap(Figure b, Color plate, Color edge, bool allied, string badge = null)
    {
        var f = new Facets();
        badge ??= BadgeOf(allied);
        float loose = allied ? 0.0125f : 0.02f, brow = b.eyeY + 0.052f;
        System.Func<float, float> size = HeadSize(b, loose);

        if (allied)
        {
            System.Func<float, float, float, Vector3> crown = Bowler(f, b, plate, edge, size, brow - 0.003f);

            foreach (float turn in new[] { 45f, -45f })
            {
                var strip = Enumerable.Range(0, 15).Select(i => { float rise = Mathf.Lerp(13f, 167f, i / 14f); bool over = rise > 90f; Vector3 on = crown(over ? turn + 180f : turn, Mathf.Min(89.99f, over ? 180f - rise : rise), 0f); Vector3 outward = (on - new Vector3(0f, brow, b.headZ)).normalized; return (at: on + outward * (turn < 0f && i > 5 && i < 9 ? 0.003f : 0f), outward); }).ToArray();
                f.Band(edge, 0.024f, 0.003f, false, 0.0005f, 1, strip);
                foreach (int i in new[] { 1, 4, 10, 13 }) f.Rivet(plate, strip[i].at + strip[i].outward * 0.004f, strip[i].outward, 0.0055f);
            }

            HelmetBadge(f, b, badge, brow + 0.024f);
            return f;
        }

        Skull(f, b, plate, edge, size, turn => brow - 0.007f, brow, loose);
        Brim(f, b, plate, edge, size, brow - 0.003f, false);
        var middle = new Vector3(0f, 0f, b.headZ);
        float high = b.headTop + 0.013f - brow;
        int own = b.Layers;
        b.PutOn(f);

        foreach (float turn in new[] { 45f, -45f })
        {
            var strip = new List<(Vector3 at, Vector3 outward)>();

            for (int i = 0; i <= 14; i++)
            {
                float rise = Mathf.Lerp(4f, 176f, i / 14f) * Mathf.Deg2Rad, flat = Mathf.Cos(rise);
                float way = flat >= 0f ? turn : turn + 180f;
                Vector3 on = middle + Way(way) * (size(way) * Mathf.Pow(Mathf.Abs(flat), 0.78f)) + Vector3.up * (brow + high * Power(Mathf.Sin(rise), 0.92f));
                Vector3 outward = (on - middle - Vector3.up * brow).normalized;
                // Close on the shell; one over the other only at the crown, under the foot of the spike.
                if (i > 0 && i < 14 && i != 7 && b.Feel(on + outward * 0.1f, -outward, 0.16f, out Vector3 shell, out Vector3 flush)) (on, outward) = (shell + flush * 0.0006f, flush);
                strip.Add((on + outward * (turn < 0f && i > 5 && i < 9 ? 0.003f : 0f), outward));
            }

            f.Band(edge, 0.026f, 0.003f, false, 0.0005f, 1, strip.ToArray());
            foreach (int i in new[] { 1, 3, 11, 13 }) f.Rivet(plate, strip[i].at + strip[i].outward * 0.004f, strip[i].outward, 0.0055f);
        }

        b.Undress(own);
        f.Band(edge, 0.02f, 0.003f, true, 0.0022f, 1, Enumerable.Range(0, 24).Select(i => (middle + Way(i * 15f) * size(i * 15f) + Vector3.up * (brow + 0.011f), Way(i * 15f))).ToArray());
        HelmetBadge(f, b, badge, brow + 0.022f);
        return f;
    }

    // Two round glasses in steel on a strap, and a cloth over nose and mouth, tucked into
    // his collar and tied behind. glasses off = only the cloth, up to his chin (the Sentry).
    private static Facets FaceCloth(Figure b, Color cloth, Color fold, bool glasses, bool high = false, Color? lens = null)
    {
        var f = new Facets();
        float neckZ = b.headZ - 0.006f, bottom = b.neckY - 0.022f;
        float Top(float turn) => Mathf.Lerp(glasses || high ? b.eyeY - 0.021f : b.eyeY - 0.098f, b.neckY + 0.058f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(18f, 120f, Mathf.Abs(turn))));
        var axis = new Vector3(0f, 0f, neckZ);
        System.Func<float, float, float> far = Even(24, 8, (u, v) => b.Reach(axis + Vector3.up * Mathf.Lerp(bottom, Top(u * 180f), v), Way(u * 180f), 0.05f, 0.135f), true, true, 2);
        Vector3 At(float u, float v)
        {
            float turn = u * 180f, front = Mathf.Pow(Mathf.Max(0f, Mathf.Cos(turn * Mathf.Deg2Rad)), 3f) * Mathf.Clamp01(v * 2f), folds = 0.0045f * Mathf.Sin(v * 17f + 2.2f * Mathf.Sin(turn * Mathf.Deg2Rad * 2f) + turn * 0.03f) * Mathf.Clamp01(1.4f - v);
            return axis + Vector3.up * Mathf.Lerp(bottom, Top(turn), v) + Way(turn) * (far(u, v) + 0.011f + (high ? 0.0155f : 0.011f) * front + folds * (1f - front * 0.6f) + 0.012f * Mathf.Pow(1f - v, 3f));
        }
        f.Sheet(cloth, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 24, 10, 0.004f, axis + Vector3.up * (bottom + 0.05f));
        f.Sweep(fold, 6, 1f, Vector3.up, true, Enumerable.Range(0, 24).Select(i => (At(-1f + i / 12f, 1f), 0.0048f, 0.0058f)).ToArray());
        f.Sweep(fold, 6, 1f, Vector3.up, true, Enumerable.Range(0, 24).Select(i => (At(-1f + i / 12f, 0.2f) + Way(i * 15f - 180f) * 0.001f + Vector3.up * 0.006f * Mathf.Sin(i * 0.9f), 0.008f, 0.0095f)).ToArray());

        // The knot and its two ends.
        Vector3 knot = At(1f, 0.55f) + Vector3.back * 0.008f;
        f.Ball(fold, knot, 0.017f, 9, 6, 0.8f);
        foreach (int side in Sides) f.Sweep(side < 0 ? cloth : fold, 8, 0.6f, Vector3.back, false, (knot, 0.008f, 0.005f), (knot + new Vector3(side * 0.02f, -0.02f, -0.012f), 0.015f, 0.004f), (knot + new Vector3(side * 0.034f, -0.062f, -0.012f), 0.021f, 0.003f), (knot + new Vector3(side * 0.04f, -0.095f, -0.004f), 0.012f, 0.002f));
        if (!glasses) return f;

        Goggles(f, b, 0.004f, 30f, lens ?? Lens);
        return f;
    }

    // ahead: how far before his eyes; from: the strap begins at this turn.
    private static void Goggles(Facets f, Figure b, float ahead, float from, Color lens)
    {
        float apart = Mathf.Abs(b.eyes[1].x - b.eyes[0].x), round = Mathf.Min(0.0268f, apart * 0.47f);
        foreach (int side in Sides)
        {
            Vector3 way = Way(side * 9f), eye = b.eyes[side < 0 ? 0 : 1] + way * ahead;
            f.Lathe(Leather, eye - way * 0.012f, way, 18, (0f, round * 1.12f), (0.014f, round * 1.08f), (0.017f, round * 0.98f));
            f.Lathe(Worn, eye + way * 0.004f, way, 18, (0f, round * 0.98f), (0.003f, round * 1.04f), (0.0135f, round * 1.04f), (0.0165f, round * 0.98f), (0.0165f, round * 0.82f), (0.012f, round * 0.8f));
            f.Lathe(lens, eye + way * 0.0155f, way, 18, (0f, round * 0.82f), (0.0022f, round * 0.6f), (0.0032f, round * 0.3f), (0.0034f, 0f));
            for (int i = 0; i < 4; i++) { Vector3 spoke = Quaternion.AngleAxis(45f + i * 90f, way) * Vector3.up; f.Rivet(Steel, eye + way * 0.0125f + spoke * round * 1.04f, spoke, 0.0028f); }
            f.Turned(Worn, eye + way * 0.01f + Vector3.Cross(Vector3.up, way) * side * round * 1.12f, new Vector3(0.01f, 0.015f, 0.006f), Quaternion.LookRotation(way), 0.0015f);
        }
        f.Turned(Worn, (b.eyes[0] + b.eyes[1]) * 0.5f + Vector3.forward * (ahead + 0.01f), new Vector3(Mathf.Max(0.006f, apart - round * 1.9f), 0.007f, 0.006f), Quaternion.identity, 0.0015f);
        var strapAt = new Vector3(0f, b.eyeY, b.headZ);
        f.Band(Leather, 0.02f, 0.003f, false, Mathf.Max(0.0085f, ahead), 1, Enumerable.Range(0, 37).Select(i => { float turn = from + i * (360f - 2f * from) / 36f; Vector3 way = Way(turn), middle = strapAt + Vector3.up * 0.018f * Mathf.InverseLerp(40f, 180f, 180f - Mathf.Abs(180f - turn)); return (middle + way * b.Reach(middle, way, 0.07f, 0.15f), way); }).ToArray());
    }

    private static readonly Color Lens = new Color(0.085f, 0.11f, 0.115f), Hide = new Color(0.33f, 0.2f, 0.128f), Apron = new Color(0.165f, 0.142f, 0.12f);

    // ---- Straps ----

    // From his left shoulder across breast and back to his right hip.
    private static List<(Vector3 at, Vector3 outward)> Sash(Figure b)
    {
        float high = b.shoulderY + 0.01f, low = b.beltY + 0.045f;
        var round = new List<(Vector3 at, Vector3 outward)>();
        (Vector3 at, Vector3 outward) Even1((Vector3 at, Vector3 outward) p, Vector3 way) => (p.at, (p.outward * 0.4f + way).normalized);
        for (int i = 0; i <= 6; i++) { float t = i / 6f, x = Mathf.Lerp(-0.098f, 0.155f, t); round.Add(Even1(b.Front(x, Mathf.Lerp(high, low, t)), new Vector3(x * 4f, 0.1f, 1f))); }
        round.Add(Even1(b.Beside(1, low - 0.018f, b.middleZ), Vector3.right));
        for (int i = 0; i <= 5; i++) { float t = i / 5f, x = Mathf.Lerp(0.15f, -0.095f, t); round.Add(Even1(b.Back(x, Mathf.Lerp(low, high, t)), new Vector3(x * 4f, 0.1f, -1f))); }
        round.Add((b.Over(-0.098f, b.middleZ).at, Vector3.up));
        return round;
    }

    private static Facets Holster(Figure b)
    {
        var f = new Facets();
        List<(Vector3 at, Vector3 outward)> round = Sash(b);
        f.Band(Hide, 0.036f, 0.004f, true, 0.007f, 3, round.ToArray());

        // Slung across his breast, the butt up to his right hand.
        Vector3 On(float x, float y, float off) { (Vector3 at, _) = b.Front(x, y); return at + Vector3.forward * off; }
        float mid = Mathf.Lerp(b.beltY, b.shoulderY, 0.57f);
        Vector3 butt = On(0.055f, mid + 0.055f, 0.031f), bend = On(-0.005f, mid + 0.02f, 0.031f), tip = On(-0.115f, mid - 0.058f, 0.028f), toe = On(-0.135f, mid - 0.073f, 0.026f);
        f.Sweep(Hide, 14, 0.7f, Vector3.forward, false, (butt, 0.03f, 0.016f), (Vector3.Lerp(butt, bend, 0.12f), 0.038f, 0.0205f), (Vector3.Lerp(butt, bend, 0.7f), 0.043f, 0.0215f), (bend, 0.041f, 0.021f), (Vector3.Lerp(bend, tip, 0.3f), 0.032f, 0.0185f), (Vector3.Lerp(bend, tip, 0.75f), 0.024f, 0.0165f), (tip, 0.021f, 0.0155f), (toe, 0.016f, 0.0115f));
        Vector3 along = (bend - butt).normalized, over = Vector3.Cross(along, Vector3.forward).normalized;
        f.Sweep(Leather, 10, 0.55f, Vector3.forward, false, (butt - along * 0.004f + Vector3.forward * 0.004f, 0.034f, 0.02f), (Vector3.Lerp(butt, bend, 0.35f) + Vector3.forward * 0.0045f, 0.0445f, 0.0215f), (Vector3.Lerp(butt, bend, 0.72f) + Vector3.forward * 0.0045f, 0.036f, 0.0208f), (Vector3.Lerp(butt, bend, 0.95f) + Vector3.forward * 0.004f, 0.012f, 0.0195f));
        f.Rivet(Brass, Vector3.Lerp(butt, bend, 0.86f) + Vector3.forward * 0.0255f, Vector3.forward, 0.0068f);
        foreach (float t in new[] { 0.35f, 0.62f }) { Vector3 p = Vector3.Lerp(bend, tip, t); f.Rivet(Brass, p + Vector3.forward * Mathf.Lerp(0.019f, 0.0165f, t), Vector3.forward, 0.0036f); }
        Buckle(f, round[1], round[2], 0.014f, 0.042f);
        return f;
    }

    private static void Buckle(Facets f, (Vector3 at, Vector3 outward) from, (Vector3 at, Vector3 outward) to, float off, float wide)
    {
        Quaternion turn = Quaternion.LookRotation(to.at - from.at, from.outward);
        Vector3 middle = Vector3.Lerp(from.at, to.at, 0.5f) + (from.outward + to.outward).normalized * off;
        foreach (int end in Sides)
        {
            f.Turned(Brass, middle + turn * Vector3.right * end * wide * 0.5f, new Vector3(0.0055f, 0.005f, 0.036f), turn, 0.0015f);
            f.Turned(Brass, middle + turn * Vector3.forward * end * 0.0155f, new Vector3(wide + 0.005f, 0.005f, 0.0055f), turn, 0.0015f);
        }
    }

    // The Tank Hunter's: his long rounds in leather boxes across his breast.
    private static Facets Bandolier(Figure b)
    {
        var f = new Facets();
        List<(Vector3 at, Vector3 outward)> round = Sash(b);
        f.Band(Hide, 0.05f, 0.004f, true, 0.007f, 3, round.ToArray());

        for (int i = 0; i < 5; i++)
        {
            float t = 0.75f + i * 0.98f;
            int at = Mathf.Min((int)t, 5);
            Vector3 middle = Vector3.Lerp(round[at].at, round[at + 1].at, t - at), out1 = Vector3.Slerp(round[at].outward, round[at + 1].outward, t - at), along = (round[at + 1].at - round[at].at).normalized;
            Quaternion turn = Quaternion.LookRotation(Vector3.ProjectOnPlane(along, out1), out1);
            Vector3 P(float x, float y, float z) => middle + turn * new Vector3(x, y, z);
            f.Turned(Hide, P(0f, 0.028f, 0f), new Vector3(0.066f, 0.034f, 0.043f), turn, 0.006f);
            f.Turned(Leather, P(-0.008f, 0.0345f, 0f), new Vector3(0.058f, 0.028f, 0.046f), turn, 0.006f);
            f.Turned(Hide, P(0.012f, 0.049f, 0f), new Vector3(0.044f, 0.004f, 0.013f), turn, 0.0012f);
            f.Rivet(Brass, P(0.028f, 0.0512f, 0f), out1, 0.0052f);
        }

        return f;
    }

    // Leather to the middle of the forearm, flared, with a strap and three ribs.
    private static Facets Gauntlet(Figure b, int side, Color hide)
    {
        var f = new Facets();
        Vector3 elbow = b.lower[side].position, wrist = b.hand[side].position, along = (wrist - elbow).normalized, up = Vector3.ProjectOnPlane(Vector3.up, along).normalized, ahead = Vector3.Cross(up, along);
        float arm = Vector3.Distance(elbow, wrist);
        Vector3 Out(float turn) => up * Mathf.Cos(turn * Mathf.Deg2Rad) + ahead * Mathf.Sin(turn * Mathf.Deg2Rad);
        const float from = 0.36f, to = 1.02f;
        System.Func<float, float, float> far = Even(14, 8, (u, v) => b.Reach(elbow + along * Mathf.Lerp(from, to, v) * arm, Out(u * 180f), 0.026f, 0.062f), false, true, 2);
        Vector3 At(float u, float v) => elbow + along * Mathf.Lerp(from, to, v) * arm + Out(u * 180f) * (far(u, v) + 0.0065f + 0.017f * Mathf.Pow(1f - v, 2.2f));
        f.Sheet(hide, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 16, 8, 0.0035f, elbow + along * (from + to) * 0.5f * arm);
        f.Sweep(Leather, 7, 1f, along, true, Enumerable.Range(0, 16).Select(i => (At(-1f + i / 8f, 0f), 0.0042f, 0.0042f)).ToArray());
        f.Sweep(Leather, 7, 1f, along, true, Enumerable.Range(0, 16).Select(i => (At(-1f + i / 8f, 1f), 0.003f, 0.003f)).ToArray());
        f.Band(Leather, 0.018f, 0.003f, true, 0.0015f, 1, Enumerable.Range(0, 16).Select(i => (At(-1f + i / 8f, 0.74f), Out(-180f + i * 22.5f))).ToArray());
        foreach (float turn in new[] { -26f, 0f, 26f }) f.Sweep(hide, 6, 1f, Out(turn), false, Enumerable.Range(0, 6).Select(i => (At(turn / 180f, 0.06f + i * 0.115f) + Out(turn) * 0.001f, 0.0032f, 0.0036f)).ToArray());
        f.Rivet(Brass, At(0.18f, 0.74f) + Out(32f) * 0.0045f, Out(32f), 0.005f);
        return f;
    }

    // Over neck and shoulders, fastened in front. longer: hangs lower before and behind him (0 to 1).
    private static Facets CapeOf(Figure b, Color cape, Color hem, float longer)
    {
        var f = new Facets();
        var middle = new Vector3(0f, b.shoulderY - 0.13f, b.middleZ);
        // Low before and behind him, off his arms.
        float Low(float turn) => Mathf.Lerp(4f - 26f * longer, 40f - 9f * longer, Mathf.Pow(Mathf.Abs(Mathf.Sin(turn * Mathf.Deg2Rad)), 1.4f)) + 2.5f * Mathf.Sin(turn * 0.11f);
        Vector3 To(float u, float v) { float turn = u * 180f; return Way(turn) * Mathf.Cos(Mathf.Lerp(66f, Low(turn), v) * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(Mathf.Lerp(66f, Low(turn), v) * Mathf.Deg2Rad); }
        System.Func<float, float, float> far = Even(28, 10, (u, v) => b.Reach(middle, To(u, v), 0.1f, 0.265f), true, true, 3);
        float collarY = b.neckY - 0.012f;
        var neck = new Vector3(0f, collarY, b.headZ - 0.012f);
        System.Func<float, float, float> round = Even(24, 1, (u, v) => b.Reach(neck, Way(u * 180f), 0.055f, 0.086f), true, true, 3);
        Vector3 Neck(float u) => neck + Way(u * 180f) * (round(u, 0f) + 0.013f);
        Vector3 At(float u, float v) => Vector3.Lerp(Neck(u), middle + To(u, v) * (far(u, v) + 0.012f + 0.009f * v * (0.6f + 0.4f * Mathf.Sin(u * 180f * 0.19f))), Mathf.SmoothStep(0f, 1f, v * 4f));
        f.Sheet(cape, At, new Vector2(-1f, 1f), new Vector2(0f, 1f), 28, 9, 0.0045f, middle);
        f.Sweep(hem, 6, 1f, Vector3.up, true, Enumerable.Range(0, 28).Select(i => (At(-1f + i / 14f, 1f), 0.0036f, 0.0036f)).ToArray());

        // The collar, standing up round the neck; the seam and its buttons in front.
        Vector3 Collar(float u, float v) => Neck(u) + Vector3.up * (v * 0.036f - 0.004f) + Way(u * 180f) * (0.001f + v * 0.007f);
        f.Sheet(cape, Collar, new Vector2(-1f, 1f), new Vector2(0f, 1f), 24, 3, 0.006f, middle + Vector3.up * 0.2f);
        f.Sweep(hem, 7, 1f, Vector3.up, true, Enumerable.Range(0, 24).Select(i => (Collar(-1f + i / 12f, 1f), 0.0044f, 0.0044f)).ToArray());
        f.Band(hem, 0.03f, 0.003f, false, 0.001f, 1, Enumerable.Range(0, 9).Select(i => (At(0f, 0.03f + i * 0.118f), (To(0f, i * 0.12f) + Vector3.forward).normalized)).ToArray());
        foreach (float v in new[] { 0.2f, 0.45f, 0.7f, 0.93f }) f.Rivet(Brass, At(0f, v) + To(0f, v) * 0.004f, (To(0f, v) + Vector3.forward).normalized, 0.0072f);
        return f;
    }

    // ---- All of it ----

    private static List<SoldierKit.Item> EliteWear(Team team, string tag, GameObject man, Animator animator, float belt)
    {
        EnsureFolder(EliteFolder);
        SoldierKit kit = AssetDatabase.LoadAssetAtPath<SoldierKit>(KitPath);
        var b = new Figure(man, animator, kit != null ? kit.Get(team) : null, belt);
        var items = new List<SoldierKit.Item>();
        int bare = b.Layers;
        var log = new System.Text.StringBuilder("[Elites] " + team + ": neck " + b.neckY.ToString("0.00") + ", shoulders " + b.shoulderY.ToString("0.00") + ", eyes " + b.eyeY.ToString("0.00") + ", belt " + belt.ToString("0.00") + ", head up to " + b.headTop.ToString("0.00") + "\n");
        bool allied = team == Team.AlliedPowers;
        (Color cloth, Color fold) = MedicCloth(allied);
        Cloths.UnionWith(new[] { cloth, fold });
        // Each side its own steel, leather and piping, or nobody could tell whose he is.
        Color trim = Piping(allied), hide = allied ? Hide : new Color(0.165f, 0.152f, 0.143f);
        (Color steel, Color worn) = RaiderSteel(allied);
        (Color dark, Color darkEdge) = SentrySteel(allied);

        void Wear(string name, Facets shape, Transform to, HumanBodyBones bone, SoldierKit.Place place, params EliteKind[] who)
        {
            if (who.Length == 0) return;
            string path = EliteFolder + "/" + name + "_" + tag;
            GameObject made = SaveForAfar(name + "_" + tag, path + ".prefab", shape, to.worldToLocalMatrix);
            log.AppendFormat("  {0}: {1} triangles, {2} from afar\n", name, shape.Triangles, shape.FromAfar().Triangles);
            foreach (EliteKind kind in who) items.Add(new SoldierKit.Item { name = name, prefab = made, elite = kind, bone = bone, place = place, face = FaceUnder(place, name), classes = new PlayerClass[0], hides = Hidden(name) });
        }

        void Two(string name, System.Func<int, Facets> shape, HumanBodyBones left, HumanBodyBones right, Transform[] bones, params EliteKind[] who)
        {
            Wear(name + " L", shape(0), bones[0], left, SoldierKit.Place.OnBone, who);
            Wear(name + " R", shape(1), bones[1], right, SoldierKit.Place.OnBone, who);
        }

        // Plates first; a holster lies on top of them. The Sentry's are dark grey, closed helmet
        // and all (the user's wish; the painted ones he had for a while are the medic's now).
        Facets sentry = BreastPlate(b, dark, darkEdge, 0.115f, false, false);
        Wear("Breastplate", sentry, b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.Sentry);
        Wear("Lames", Lames(b, dark, darkEdge, belt + 0.115f), b.spine, HumanBodyBones.Spine, SoldierKit.Place.OnBone, EliteKind.Sentry);
        b.PutOn(sentry);
        Wear("Holster", Holster(b), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.Sentry);
        b.Undress(bare);
        Facets raider = BreastPlate(b, steel, worn, 0.055f, true, true);
        Wear("Cuirass", raider, b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.TrenchRaider);
        b.PutOn(raider);
        Wear("Grenade Rack", GrenadeRack(b, allied ? CanvasDark : hide, allied), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.TrenchRaider);
        // No pack over it, and his slung gun clear of the cups.
        items[items.Count - 1].onPack = true;
        items[items.Count - 1].depth = 0.1f;
        Wear("Low Belts", LowBelts(b, allied, allied ? CanvasDark : hide), animator.GetBoneTransform(HumanBodyBones.Hips), HumanBodyBones.Hips, SoldierKit.Place.OnBone, EliteKind.TrenchRaider);
        b.Undress(bare);

        if (allied)
        {
            // The British Infiltrator is all polish (ServiceDress.cs).
            foreach ((string name, Facets shape, Transform to, HumanBodyBones bone, SoldierKit.Place place) in GentlemanWear(b, kit != null ? kit.Get(team) : null, GentlemanLook, cloth, fold, trim))
                Wear(name, shape, to, bone, place, EliteKind.Infiltrator);
            foreach (SoldierKit.Item item in items.Where(i => i.name == "Service Tunic" || i.name == "Monocle")) item.face = GentlemanLooks[GentlemanLook].face;
        }
        else
        {
            Facets browne = Holster(b);
            Wear("Holster Light", browne, b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.Infiltrator);
            b.PutOn(browne);
            Wear("Officer Cape", OfficerCape(b, cloth, trim), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.Infiltrator);
            b.Undress(bare);
        }

        Two("Shoulder", side => ShoulderBadge(Shoulder(b, side, dark, darkEdge, false, true), b, side, allied), HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, b.upper, EliteKind.Sentry);
        Transform[] thighs = { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) }, knees = { animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) };
        Two("Thigh Plate", side => ThighPlate(b, thighs[side].position, knees[side].position, side == 0 ? -1 : 1, dark, darkEdge, hide), HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, thighs, EliteKind.Sentry);
        Two("Raider Shoulder", side => Shoulder(b, side, steel, worn, false), HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, b.upper, EliteKind.TrenchRaider);
        Two("Gauntlet", side => Gauntlet(b, side, hide), HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm, b.lower, allied ? new[] { EliteKind.TankHunter, EliteKind.FlameTrooper } : new[] { EliteKind.TankHunter, EliteKind.Infiltrator, EliteKind.FlameTrooper });
        Wear("Bandolier", Bandolier(b), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.TankHunter);

        Two("Net Sleeve", side => NetSleeve(b, side, allied), HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm, b.upper, EliteKind.TankHunter);
        Two("Net Thigh", side => NetThigh(b, thighs[side].position, knees[side].position, side == 0 ? -1 : 1, allied), HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg, thighs, EliteKind.TankHunter);

        // The Flame Trooper's cloak is cut with his arms hanging, and holds on by itself.
        System.Action up = ArmsDown(animator);
        var hanging = new Figure(man, animator, kit != null ? kit.Get(team) : null, belt);
        (Facets cloak, Facets hood) = FireClothes(hanging, FireLook, allied);
        GameObject worn1 = CloakPrefab(cloak, "Fire Cloak_" + tag, EliteFolder + "/Fire Cloak_" + tag + ".prefab", hanging, animator, FireLooks[FireLook].hem);
        log.AppendFormat("  Fire Cloak: {0} triangles, {1} from afar\n", cloak.Triangles, cloak.FromAfar().Triangles);
        items.Add(new SoldierKit.Item { name = "Fire Cloak", prefab = worn1, elite = EliteKind.FlameTrooper, bone = HumanBodyBones.Hips, place = SoldierKit.Place.OnBone, classes = new PlayerClass[0], hides = Hidden("Fire Cloak") });
        hanging.Undress(0);

        // And the Scout's net over his shoulders (ScoutNet.cs); the rest of it lies on arms, legs and hood.
        hanging = new Figure(man, animator, kit != null ? kit.Get(team) : null, belt);
        Wear("Net Cape", NetCape(hanging, allied), b.chest, HumanBodyBones.Chest, SoldierKit.Place.OnBone, EliteKind.TankHunter);
        hanging.Undress(0);

        // So is the British Officer's coat.
        if (allied && GentlemanLooks[GentlemanLook].coat)
        {
            hanging = new Figure(man, animator, kit != null ? kit.Get(team) : null, belt);
            Facets coat = GreatCoat(hanging, cloth, fold);
            items.Add(new SoldierKit.Item { name = "Great Coat", prefab = CloakPrefab(coat, "Great Coat_" + tag, EliteFolder + "/Great Coat_" + tag + ".prefab", hanging, animator, CoatHem), elite = EliteKind.Infiltrator, bone = HumanBodyBones.Hips, place = SoldierKit.Place.OnBone, classes = new PlayerClass[0], hides = Hidden("Great Coat") });
            log.AppendFormat("  Great Coat: {0} triangles\n", coat.Triangles);
            hanging.Undress(0);
        }

        up();

        // Heads. The British Infiltrator has a slouch hat (SlouchHat.cs); the German has a Pickelhaube over a
        // beanie, a patch over one eye with a scar and the Kaiser's moustache (the user's wishes).
        if (!allied)
        {
            b.PutOnFace(kit != null ? kit.Get(team) : null);
            Facets look = EyePatch(b);
            Scar(look, b);
            b.Undress(bare);
            Wear("Eye Patch", look, b.head, HumanBodyBones.Head, SoldierKit.Place.OverMouth, EliteKind.Infiltrator);
            items.First(i => i.name == "Eye Patch").face = KaiserKind;
            Wear("Officer Helmet", OfficerHelmet(b, OfficerHelmetLook), b.helmet, HumanBodyBones.Head, SoldierKit.Place.ForHelmet, EliteKind.Infiltrator);
        }

        bool masked = !allied || AlliedSentryMask >= 0;
        Facets closed = masked ? SentryHat(b, dark, darkEdge, allied) : ClosedHelmet(b, dark, darkEdge, allied), skull = SkullCap(b, steel, worn, allied);
        Wear("Closed Helmet", closed, b.helmet, HumanBodyBones.Head, SoldierKit.Place.ForHelmet, EliteKind.Sentry);

        // The knight's face of the Sentry (TrenchMasks.cs).
        if (masked)
        {
            int own = b.Layers;
            b.PutOnFace(kit != null ? kit.Get(team) : null);
            Facets face = TrenchMask(b, dark, darkEdge, allied, allied ? AlliedSentryMask : GermanGlare);
            b.Undress(own);
            Wear("Trench Mask", face, b.head, HumanBodyBones.Head, SoldierKit.Place.OverFace, EliteKind.Sentry);
            if (kit != null && kit.Get(team) is SoldierKit.Side known2 && known2.hat != null) items.Add(SentryCap(b, known2.hat));
        }

        Wear("Skull Cap", skull, b.helmet, HumanBodyBones.Head, SoldierKit.Place.ForHelmet, EliteKind.TrenchRaider);
        Wear("Face Cloth", FaceCloth(b, cloth, fold, true, false, LensOf(allied)), b.head, HumanBodyBones.Head, SoldierKit.Place.OverFace, EliteKind.TrenchRaider);
        Wear("Neck Cloth", FaceCloth(b, cloth, fold, false), b.head, HumanBodyBones.Head, SoldierKit.Place.OnBone, EliteKind.Sentry);
        Wear("Sniper Mask", SniperMask(b, allied), b.head, HumanBodyBones.Head, SoldierKit.Place.OverFace, EliteKind.TankHunter);

        // The hood is his alone (the user: the other Scouts have a net on their helmet), a woollen cap under it.
        if (kit != null && kit.Get(team) is SoldierKit.Side scouts && scouts.hood != null && scouts.hat != null)
        {
            items.Add(new SoldierKit.Item { name = "Sniper Cap", prefab = scouts.hat, elite = EliteKind.TankHunter, bone = HumanBodyBones.Head, place = SoldierKit.Place.ForHelmet, classes = new PlayerClass[0], hides = new string[0] });
            items.Add(OnHead(b, "Sniper Hood", scouts.hood, EliteKind.TankHunter));
            int under = b.Layers;
            b.PutOnHead(scouts.hood);
            Wear("Net Hood", NetHood(b, allied), b.head, HumanBodyBones.Head, SoldierKit.Place.OnBone, EliteKind.TankHunter);
            b.Undress(under);
        }
        Wear("Burner Mask", BurnerMask(b, allied), b.head, HumanBodyBones.Head, SoldierKit.Place.ForMask, EliteKind.FlameTrooper);
        Wear("Fire Hood", hood, b.helmet, HumanBodyBones.Head, SoldierKit.Place.ForHelmet, EliteKind.FlameTrooper);

        // Hun spikes (Spikes.cs); the hooded two have theirs up through the cloth.
        if (!allied)
        {
            void Spiked(string name, (Vector3 at, Vector3 up) crown, bool hooded, EliteKind who) =>
                Wear(name, Spike(crown.at, crown.up, hooded, SpikeSizes[who]), who == EliteKind.TankHunter ? b.head : b.helmet, HumanBodyBones.Head, who == EliteKind.TankHunter ? SoldierKit.Place.OnBone : SoldierKit.Place.OnHelmet, who);

            Spiked("Spike Raider", CrownOf(b, skull), false, EliteKind.TrenchRaider);
            Spiked("Spike Sentry", CrownOf(b, closed), false, EliteKind.Sentry);
            Spiked("Spike Medic", CrownOf(b, b.helmet.GetComponentsInChildren<MeshFilter>().Where(m => m.name.Contains("LOD0"))), false, EliteKind.FieldSurgeon);
            Spiked("Spike Flame", CrownOf(b, hood), true, EliteKind.FlameTrooper);

            if (kit != null && kit.Get(team) is SoldierKit.Side known && known.hood != null)
            {
                GameObject sacking = Object.Instantiate(known.hood, b.helmet.parent);
                sacking.transform.SetLocalPositionAndRotation(b.helmet.localPosition, b.helmet.localRotation);
                sacking.transform.localScale = b.helmet.localScale;
                Spiked("Spike Hunter", CrownOf(b, sacking.GetComponentsInChildren<MeshFilter>()), true, EliteKind.TankHunter);
                Object.DestroyImmediate(sacking);
            }
        }

        foreach ((string name, Facets shape, HumanBodyBones bone, SoldierKit.Place place) in MedicWear(b, man, MedicLook, cloth, fold, allied))
            Wear(name, shape, OnHat(place) ? b.helmet : animator.GetBoneTransform(bone), bone, place, EliteKind.FieldSurgeon);
        b.Undress(0);
        Debug.Log(log.ToString());
        return items;
    }

    // Clean-shaven under a cloth or a mask, or his beard would be seen through it.
    private static bool OnHat(SoldierKit.Place place) => place is SoldierKit.Place.ForHelmet or SoldierKit.Place.OnHelmet or SoldierKit.Place.OnBrim;

    private static int FaceUnder(SoldierKit.Place place, string name = null) => name != "Pilot Goggles" && (place == SoldierKit.Place.OverMouth || place == SoldierKit.Place.OverFace) ? 0 : -1;

    // What comes off him under it (SoldierKit.Item.hides).
    private static string[] Hidden(string name)
    {
        switch (name)
        {
            case "Lames": case "Medic Lames": case "Apron Skirt": return new[] { "Belt pouches" };
            case "Breastplate": case "Cuirass": case "Medic Cuirass": case "Apron": case "Holster Light": case "Bandolier": return new[] { "Upper pouches", "Field glasses" };
            case "Service Tunic": return new[] { "Upper pouches", "Field glasses" };
            case "Waist Belt": return new[] { "Belt pouches", "Pouch", "Water bottle" };
            case "Great Coat": return new[] { "Satchel", "Water bottle" };
            case "Haversacks": return new[] { "First aid kit", "Water bottle" };
            case "Grenade Rack": return new[] { "Grenade" };
            case "Tool Roll": return new[] { "Belt pouches" };
            default: return new string[0];
        }
    }
}
