using System.Collections.Generic;
using UnityEngine;

// The iron that holds up a trench roof: two ribs bent along under the sheets, bars
// across, and poles at its corners, sunk into the walls it lies on, with a brace each. Only to look
// at: nothing of it is solid, men and bullets go through. Made anew when the roof is
// stretched, and when the ground or what stands under it has changed.
public class RoofSupports : MonoBehaviour
{
    // Metres from the end of the sheets to the poles where there is no wall to sink them into.
    private const float PoleFromEnd = 0.52f;
    private const float RibFromEnd = 0.3f;
    // The middle of a pole behind the face: let into a wall between the boards and the
    // bags, so that it comes out at the top; half in the side of loose bags.
    private const float SunkInWall = 0.075f;
    private const float SunkInBags = 0.03f;
    private const float PoleThick = 0.036f;
    private const float NoGround = 1.8f;        // as long as that where there is nothing under it (the build menu's picture)

    private static readonly float[] RibsAt = { 0.06f, 0.94f };     // at the edges: nothing in the way of a man under the middle
    private static readonly List<Vector3> points = new List<Vector3>();
    private static readonly List<Vector3> normals = new List<Vector3>();
    private static readonly List<int> corners = new List<int>();

    private Transform sheet;
    private Mesh mesh;
    private readonly List<Vector2> under = new List<Vector2>();     // z and y of the sheets' underside, in the model's own axes
    private float lowX, wideX;
    private bool changed;

    // roof: a structure as FortificationManager.BuildVisual makes it, the sheets its first child.
    public static void Under(GameObject roof)
    {
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null || roof.transform.childCount == 0)
        {
            return;
        }

        MeshFilter sheets = roof.transform.GetChild(0).GetComponentInChildren<MeshFilter>();
        FortificationVisuals visuals = FortificationVisuals.Load();

        if (sheets == null || sheets.sharedMesh == null || !sheets.sharedMesh.isReadable)
        {
            return;
        }

        var part = new GameObject("Supports", typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(roof.transform, false);
        part.GetComponent<MeshRenderer>().sharedMaterial = visuals != null && visuals.roofIron != null
            ? visuals.roofIron : sheets.GetComponent<MeshRenderer>().sharedMaterial;

        var supports = part.AddComponent<RoofSupports>();
        supports.sheet = roof.transform.GetChild(0);
        supports.mesh = new Mesh { name = "Roof Supports" };
        part.GetComponent<MeshFilter>().sharedMesh = supports.mesh;
        supports.Measure(sheets);
        supports.Fit();
    }

    // The blueprint has been moved or stretched.
    public static void Refit(GameObject roof)
    {
        RoofSupports supports = roof.GetComponentInChildren<RoofSupports>();

        if (supports != null)
        {
            supports.Fit();
        }
    }

    private void OnEnable()
    {
        TerrainDigManager.Dug += OnDug;
        FortificationStructure.Changed += OnBuilt;
        TerrainDigManager.GroundReset += OnReset;
    }

    private void OnDisable()
    {
        TerrainDigManager.Dug -= OnDug;
        FortificationStructure.Changed -= OnBuilt;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
        }
    }

    private void OnReset() => changed = true;

    // Only what is near: a wall it lies on, a step under a pole.
    private void OnBuilt(Vector3 point) => OnDug(point, 2f);

    private void OnDug(Vector3 point, float radius)
    {
        Vector3 off = point - transform.position;
        off.y = 0f;
        changed |= off.sqrMagnitude < (radius + BuildRules.RoofLongest + 1f) * (radius + BuildRules.RoofLongest + 1f);
    }

    private void Update()
    {
        if (changed)
        {
            Fit();
        }
    }

    private void Measure(MeshFilter sheets)
    {
        Matrix4x4 toModel = sheet.worldToLocalMatrix * sheets.transform.localToWorldMatrix;
        var lowest = new SortedDictionary<int, float>();
        float highX = float.MinValue;
        lowX = float.MaxValue;

        foreach (Vector3 vertex in sheets.sharedMesh.vertices)
        {
            Vector3 at = toModel.MultiplyPoint3x4(vertex);
            int row = Mathf.RoundToInt(at.z * 50f);
            lowest[row] = lowest.TryGetValue(row, out float low) ? Mathf.Min(low, at.y) : at.y;
            lowX = Mathf.Min(lowX, at.x);
            highX = Mathf.Max(highX, at.x);
        }

        wideX = highX - lowX;
        under.Clear();
        foreach (KeyValuePair<int, float> row in lowest) under.Add(new Vector2(row.Key / 50f, row.Value));
    }

    // Under the sheets, in the roof's own axes. across: 0 to 1; along: metres from the near end.
    private Vector3 Spot(float across, float along, float below)
    {
        float z = Mathf.Clamp(under[0].x + along / sheet.localScale.z, under[0].x, under[under.Count - 1].x), y = under[0].y;

        for (int i = 1; i < under.Count; i++)
        {
            if (z <= under[i].x)
            {
                y = Mathf.Lerp(under[i - 1].y, under[i].y, Mathf.InverseLerp(under[i - 1].x, under[i].x, z));
                break;
            }
        }

        Vector3 at = Vector3.Scale(sheet.localScale, new Vector3(lowX + wideX * across, y, z));
        return sheet.localPosition + sheet.localRotation * at + Vector3.down * below;
    }

    private void Fit()
    {
        changed = false;

        if (under.Count < 2)
        {
            return;
        }

        points.Clear();
        normals.Clear();
        corners.Clear();
        float length = (under[under.Count - 1].x - under[0].x) * sheet.localScale.z;
        const int pieces = 10;

        foreach (float across in RibsAt)
        {
            Vector3 last = Spot(across, RibFromEnd, 0.045f);

            for (int i = 1; i <= pieces; i++)
            {
                Vector3 next = Spot(across, Mathf.Lerp(RibFromEnd, length - RibFromEnd, i / (float)pieces), 0.045f);
                Bar(last, next, Vector3.up, 0.05f, 0.08f);
                last = next;
            }
        }

        // Across, from rib to rib: the first and the last from pole to pole.
        int bars = Mathf.Clamp(Mathf.RoundToInt((length - 1f) / 1.05f) + 1, 2, 6);
        var near = new Vector2(PoleAt(RibsAt[0], length, false), PoleAt(RibsAt[1], length, false));
        var far = new Vector2(PoleAt(RibsAt[0], length, true), PoleAt(RibsAt[1], length, true));

        for (int i = 0; i < bars; i++)
        {
            Vector2 along = Vector2.Lerp(near, far, i / (bars - 1f));
            Bar(Spot(RibsAt[0] - 0.03f, along.x, 0.11f), Spot(RibsAt[1] + 0.03f, along.y, 0.11f), Vector3.up, 0.045f, 0.045f);
        }

        for (int i = 0; i < 2; i++)
        {
            Pole(RibsAt[i], near[i], 1f);
            Pole(RibsAt[i], far[i], -1f);
        }

        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetNormals(normals);
        mesh.SetTriangles(corners, 0);
        mesh.RecalculateBounds();
    }

    // How far along a pole stands: just in the face of the wall or the bags that end of
    // the roof lies on, felt for from the middle, a hand below their top and further down.
    private float PoleAt(float across, float length, bool farEnd)
    {
        float reach = Mathf.Min(1.5f, length * 0.5f), from = farEnd ? length - reach : reach;
        Vector3 way = transform.TransformDirection(farEnd ? Vector3.forward : Vector3.back);
        Vector3 end = Spot(across, farEnd ? length : 0f, 0f), start = Spot(across, from, 0f);

        foreach (float below in Below)
        {
            if (FortificationManager.FirstSolid(transform.TransformPoint(new Vector3(start.x, end.y - below, start.z)), way, reach, out RaycastHit face)
                && FortificationManager.HoldsARoof(face.collider))
            {
                FortificationStructure piece = face.collider.GetComponentInParent<FortificationStructure>();
                bool wall = piece != null ? FortificationManager.IsTrenchWall(piece.type) : face.collider.GetComponentInParent<TrenchBoards>() != null;
                float off = Mathf.Min(face.distance + (wall ? SunkInWall : SunkInBags), reach - 0.1f);
                return farEnd ? from + off : from - off;
            }
        }

        float usual = Mathf.Min(PoleFromEnd, length * 0.4f);
        return farEnd ? length - usual : usual;
    }

    private static readonly float[] Below = { 0.45f, 0.7f, 1.1f };

    // Down to whatever is there before the wall: the floor, duckboards, a fire step.
    private void Pole(float across, float along, float inward)
    {
        Vector3 top = Spot(across, along, 0.08f), from = transform.TransformPoint(new Vector3(top.x, top.y, top.z + 0.2f * inward)) + Vector3.down * 0.05f;
        float tall = FortificationManager.FirstSolid(from, Vector3.down, 8f, out RaycastHit ground) ? from.y + 0.05f - ground.point.y : NoGround;

        // On the wall itself, or in the earth.
        if (tall < 0.35f)
        {
            return;
        }

        Vector3 foot = top + Vector3.down * tall;
        const int sides = 6;

        for (int i = 0; i < sides; i++)
        {
            Vector3 one = Quaternion.Euler(0f, i * 360f / sides, 0f) * Vector3.forward, other = Quaternion.Euler(0f, (i + 1) * 360f / sides, 0f) * Vector3.forward;
            Face(foot + other * PoleThick, foot + one * PoleThick, top + one * PoleThick, top + other * PoleThick, one + other);
        }

        Bar(foot + new Vector3(-0.1f, 0.012f, 0f), foot + new Vector3(0.1f, 0.012f, 0f), Vector3.up, 0.2f, 0.03f);
        Bar(top + new Vector3(-0.06f, -0.01f, 0f), top + new Vector3(0.06f, -0.01f, 0f), Vector3.up, 0.12f, 0.03f);

        if (tall > 1f)
        {
            Bar(top + Vector3.down * 0.5f, Spot(across, along + 0.42f * inward, 0.07f), Vector3.right, 0.035f, 0.035f);
        }
    }

    // A square bar from a to b. thick: along up; wide: across it.
    private static void Bar(Vector3 a, Vector3 b, Vector3 up, float wide, float thick)
    {
        Vector3 along = (b - a).normalized, side = Vector3.Cross(up, along).normalized * wide * 0.5f, over = Vector3.Cross(along, side).normalized * thick * 0.5f;
        Face(a - side + over, a + side + over, b + side + over, b - side + over, over);
        Face(a - side - over, a + side - over, b + side - over, b - side - over, -over);
        Face(a + side - over, a + side + over, b + side + over, b + side - over, side);
        Face(a - side - over, a - side + over, b - side + over, b - side - over, -side);
        Face(a - side - over, a + side - over, a + side + over, a - side + over, -along);
        Face(b - side - over, b + side - over, b + side + over, b - side + over, along);
    }

    // Four corners in order, seen from the side that outward points to.
    private static void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward)
    {
        int first = points.Count;
        Vector3 normal = outward.normalized;
        bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f;
        points.Add(a);
        points.Add(b);
        points.Add(c);
        points.Add(d);

        for (int i = 0; i < 4; i++)
        {
            normals.Add(normal);
        }

        corners.Add(first);
        corners.Add(first + (turned ? 2 : 1));
        corners.Add(first + (turned ? 1 : 2));
        corners.Add(first);
        corners.Add(first + (turned ? 3 : 2));
        corners.Add(first + (turned ? 2 : 3));
    }
}
