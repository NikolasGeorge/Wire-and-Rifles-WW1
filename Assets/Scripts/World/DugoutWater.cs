using System.Collections.Generic;
using UnityEngine;

// The canal's and the brook's water is a sheet that runs on under the banks, so it went right
// through a dugout in there: it floated over his stairs. It is cut out where a dugout stands,
// and a board in the door holds back what is before it. Look only, each screen by itself.
public static class DugoutWater
{
    private const float CutFrom = 0f, Wider = 0.15f;      // from the board in the door to behind the walls

    private static readonly List<Transform> dugouts = new List<Transform>();
    private static readonly Dictionary<MeshFilter, Mesh> whole = new Dictionary<MeshFilter, Mesh>();
    private static readonly Dictionary<MeshFilter, Mesh> cut = new Dictionary<MeshFilter, Mesh>();

    // How high the water stands over the sill; 0 or less = nothing to hold back.
    public static float Add(Transform dugout)
    {
        dugouts.Add(dugout);
        return Refresh(dugout);
    }

    public static void Remove(Transform dugout)
    {
        if (dugouts.Remove(dugout))
        {
            Refresh(null);
        }
    }

    private static void FindWater()
    {
        foreach (MeshFilter filter in whole.Keys)
        {
            if (filter != null)
            {
                return;
            }
        }

        whole.Clear();
        cut.Clear();

        foreach (MeshFilter filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (filter.name.Contains(" Water") && filter.GetComponentInParent<ShellHoleWater>() == null
                && filter.sharedMesh != null && filter.sharedMesh.isReadable)
            {
                whole[filter] = filter.sharedMesh;
            }
        }
    }

    private static float Refresh(Transform asked)
    {
        float stands = 0f;
        dugouts.RemoveAll(dugout => dugout == null);
        FindWater();

        foreach (KeyValuePair<MeshFilter, Mesh> water in whole)
        {
            if (water.Key == null)
            {
                continue;
            }

            Mesh now = Cut(water.Key.transform, water.Value, asked, ref stands);

            if (cut.TryGetValue(water.Key, out Mesh before) && before != null)
            {
                if (Application.isPlaying) Object.Destroy(before); else Object.DestroyImmediate(before);
            }

            cut[water.Key] = now;
            water.Key.sharedMesh = now != null ? now : water.Value;
        }

        return stands;
    }

    // Null: no dugout in it.
    private static Mesh Cut(Transform water, Mesh mesh, Transform asked, ref float stands)
    {
        var pieces = new List<List<float[]>>();
        bool any = false;

        foreach (Transform dugout in dugouts)
        {
            Bounds sheet = water.GetComponent<MeshRenderer>().bounds;
            sheet.Expand(new Vector3(0f, 6f, 0f));
            any |= sheet.Contains(dugout.position) || sheet.Contains(dugout.TransformPoint(0f, 0f, DugoutRules.RoomTo));
        }

        if (!any)
        {
            return null;
        }

        Vector3[] corners = mesh.vertices, normals = mesh.normals;
        Vector2[] uv = mesh.uv;
        int[] triangles = mesh.triangles;

        for (int i = 0; i < triangles.Length; i += 3)
        {
            var piece = new List<float[]>();

            for (int n = 0; n < 3; n++)
            {
                int at = triangles[i + n];
                Vector3 up = normals.Length > at ? normals[at] : Vector3.up;
                Vector2 paint = uv.Length > at ? uv[at] : Vector2.zero;
                piece.Add(new[] { corners[at].x, corners[at].z, corners[at].y, up.x, up.y, up.z, paint.x, paint.y });
            }

            pieces.Add(piece);
        }

        any = false;

        foreach (Transform dugout in dugouts)
        {
            const float half = DugoutRules.RoomHalf + Wider, back = DugoutRules.RoomTo + Wider;
            var hole = new float[4][];

            for (int n = 0; n < 4; n++)
            {
                Vector3 corner = water.InverseTransformPoint(dugout.TransformPoint(n is 0 or 3 ? -half : half, 0f, n < 2 ? CutFrom : back));
                hole[n] = new[] { corner.x, corner.z };
            }

            var left = new List<List<float[]>>();

            foreach (List<float[]> piece in pieces)
            {
                int before = left.Count;
                List<float[]> gone = WaterCut.Outside(piece, hole, left);

                if (gone == null)
                {
                    // Not in it: as it was, not in needless strips.
                    left.RemoveRange(before, left.Count - before);
                    left.Add(piece);
                    continue;
                }

                float over = water.TransformPoint(gone[0][0], gone[0][2], gone[0][1]).y - dugout.position.y;

                if (over < -DugoutRules.Down || over > DugoutRules.DoorTall)
                {
                    left.RemoveRange(before, left.Count - before);
                    left.Add(piece);
                    continue;
                }

                any = true;

                if (dugout == asked)
                {
                    stands = Mathf.Max(stands, over);
                }
            }

            pieces = left;
        }

        return any ? Sheet(mesh.name, pieces) : null;
    }

    private static Mesh Sheet(string name, List<List<float[]>> pieces)
    {
        var corners = new List<Vector3>();
        var normals = new List<Vector3>();
        var uv = new List<Vector2>();
        var triangles = new List<int>();

        foreach (List<float[]> piece in pieces)
        {
            int first = corners.Count;

            foreach (float[] c in piece)
            {
                corners.Add(new Vector3(c[0], c[2], c[1]));
                normals.Add(new Vector3(c[3], c[4], c[5]));
                uv.Add(new Vector2(c[6], c[7]));
            }

            for (int n = 2; n < piece.Count; n++)
            {
                triangles.Add(first);
                triangles.Add(first + n - 1);
                triangles.Add(first + n);
            }
        }

        var sheet = new Mesh { name = name + " (cut)", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        sheet.SetVertices(corners);
        sheet.SetNormals(normals);
        sheet.SetUVs(0, uv);
        sheet.SetTriangles(triangles, 0);
        sheet.RecalculateBounds();
        return sheet;
    }

    // One of his own steps on its edge across the door, a little higher than the water. One
    // walks through it as through the cloth: no collider.
    public static GameObject Board(Transform dugout, GameObject step, float stands)
    {
        if (step == null || stands <= 0.01f || !step.TryGetComponent(out MeshFilter shape))
        {
            return null;
        }

        var stand = new GameObject("Water Board");
        stand.transform.SetParent(dugout, false);
        GameObject board = Object.Instantiate(step, stand.transform);
        board.SetActive(true);

        foreach (Collider solid in board.GetComponentsInChildren<Collider>(true))
        {
            solid.enabled = false;
        }

        // Its longest side across, its thinnest along the way in.
        Bounds size = shape.sharedMesh.bounds;
        float high = Mathf.Min(0.7f, stands + 0.06f) + 0.1f;
        board.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        board.transform.localScale = new Vector3(DugoutRules.DoorHalf * 2f / size.size.x, 1f, high / size.size.z);
        board.transform.localPosition = -(board.transform.localRotation * Vector3.Scale(size.center, board.transform.localScale));
        stand.transform.localPosition = new Vector3(0f, high * 0.5f - 0.1f, CutFrom);
        return board;
    }
}
