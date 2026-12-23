using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// The way to the front: in each spawn trench a painted board beside the mouth of every
// communication trench, its point to the opening, with the name the men gave it. Flat
// on the planks, no collider, nothing in anybody's way. Planned last, no dice.
public static partial class MapBuilder
{
    private const string SignPath = "Assets/Prefabs/Trench/Trench_Sign_01.prefab";
    private const float SignHalf = 0.46f;

    // In the order of CommsX.
    private static readonly string[] AlliedWays = { "OLD KENT RD", "PICCADILLY", "THE STRAND", "MILE END" };
    private static readonly string[] CentralWays = { "WALDWEG", "LINDENSTR.", "BERGSTR.", "GARTENWEG" };

    private static void PlaceTrenchSigns(Transform root)
    {
        GameObject board = MakeSign();
        Transform group = new GameObject("Trench Signs").transform;
        group.SetParent(root, false);
        Physics.SyncTransforms();
        int up = 0;

        foreach (int side in new[] { 1, -1 })
        {
            for (int c = 0; c < Junctions.Length; c++)
            {
                float mouth = Junctions[c].mouth;

                if (!FindSignSpot(mouth, side, out Vector3 at, out Vector3 into))
                {
                    report.AppendLine("Trench sign: no planks for one near x " + mouth.ToString("0") + (side > 0 ? " (Allied)" : " (Central)"));
                    continue;
                }

                var sign = (GameObject)PrefabUtility.InstantiatePrefab(board, group);
                Quaternion turn = Quaternion.LookRotation(into, Vector3.up);
                bool left = Vector3.Dot(new Vector3(mouth, at.y, at.z) - at, turn * Vector3.right) < 0f;
                sign.transform.SetPositionAndRotation(at, turn * Quaternion.Euler(0f, 0f, c % 2 == 0 ? 1.6f : -2.2f));
                sign.transform.Find("Board").localRotation = Quaternion.Euler(0f, 0f, left ? 180f : 0f);
                TextMeshPro paint = sign.GetComponentInChildren<TextMeshPro>();
                paint.text = side > 0 ? AlliedWays[c] + "\n<size=62%>TO THE FRONT</size>" : CentralWays[c] + "\n<size=62%>ZUR FRONT</size>";
                // Not moved: a moved text would count as a hand edit (MapHandEdits).
                paint.margin = left ? new Vector4(0.1f, 0f, 0f, 0f) : new Vector4(0f, 0f, 0.1f, 0f);
                paint.ForceMeshUpdate();
                up++;
            }
        }

        report.AppendLine("Trench signs: " + up + " of " + Junctions.Length * 2);
    }

    // Only to look at them: puts them up in the open scene, takes pictures, saves nothing of it.
    public static void SignsFromCommandLine()
    {
        EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        Transform root = GameObject.Find("Map (generated)").transform;
        Transform old = root.Find("Trench Signs");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        PlaceTrenchSigns(root);
        Debug.Log(report.ToString());
        int i = 0;

        foreach (Transform sign in root.Find("Trench Signs"))
        {
            Vector3 eye = sign.position - sign.forward * 2.3f + Vector3.up * 0.15f;
            Shoot(Path.GetFullPath("Builds/map-shots"), "sign-" + ++i, eye, Quaternion.LookRotation(Vector3.ProjectOnPlane(sign.forward, Vector3.up)), 0f);
        }
    }

    // On the front wall, as near the opening as the planks are straight for its length.
    private static bool FindSignSpot(float mouth, int side, out Vector3 at, out Vector3 into)
    {
        var ahead = new Vector3(0f, 0f, -side);
        into = ahead;
        at = default;
        float[] alongs = { -SignHalf, -0.2f, 0f, 0.2f, SignHalf };
        var deep = new float[alongs.Length];

        for (float off = 2.4f; off < 7f; off += 0.2f)
        {
            foreach (int hand in new[] { 1, -1 })
            {
                float x = mouth + off * hand, z = (SpawnZ + SpawnLineRear(x)) * side;
                float floor = GroundAt(x, z);
                int planks = 0;

                for (int i = 0; i < alongs.Length; i++)
                {
                    float along = alongs[i];
                    float here = float.MaxValue;

                    // Not through the gap between two planks.
                    for (float up = 1.38f; up < 1.63f; up += 0.04f)
                    {
                        if (Physics.Raycast(new Vector3(x + along, floor + up, z), ahead, out RaycastHit hit, 3.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                            && hit.collider.GetComponentInParent<TrenchBoards>() != null)
                        {
                            here = Mathf.Min(here, hit.distance);
                        }
                    }

                    planks += here < 9f ? 1 : 0;
                    deep[i] = here;
                }

                if (planks < alongs.Length)
                {
                    continue;
                }

                // The wall may run a little askew: the board lies flat on it all the same.
                float slope = (deep[4] + deep[3] - deep[1] - deep[0]) / (2f * (SignHalf + 0.2f)), near = float.MaxValue, far = float.MinValue;

                for (int i = 0; i < alongs.Length; i++)
                {
                    near = Mathf.Min(near, deep[i] - slope * alongs[i]);
                    far = Mathf.Max(far, deep[i] - slope * alongs[i]);
                }

                if (far - near < 0.09f && Mathf.Abs(slope) < 0.8f)
                {
                    at = new Vector3(x, floor + 1.5f, z) + ahead * (near - 0.002f);
                    into = Vector3.Cross(new Vector3(1f, 0f, ahead.z * slope).normalized, Vector3.up);
                    into *= Mathf.Sign(Vector3.Dot(into, ahead));
                    return true;
                }
            }
        }

        return false;
    }

    // An arrow of old plank, painted. Its colour is in Trench Sign.mat.
    private static GameObject MakeSign()
    {
        GameObject made = AssetDatabase.LoadAssetAtPath<GameObject>(SignPath);
        if (made != null) return made;

        const string paintPath = "Assets/Prefabs/Trench/Trench Sign.mat";
        Material paint = AssetDatabase.LoadAssetAtPath<Material>(paintPath);

        if (paint == null)
        {
            paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color(0.5f, 0.46f, 0.37f) };
            paint.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(paint, paintPath);
        }

        // Outline, clockwise as he sees it; the point to the right, worn at the corners.
        Vector2[] edge =
        {
            new Vector2(-0.45f, 0.112f), new Vector2(0.31f, 0.118f), new Vector2(SignHalf, 0.004f), new Vector2(0.31f, -0.116f),
            new Vector2(-0.44f, -0.12f), new Vector2(-0.46f, -0.05f), new Vector2(-0.432f, -0.01f), new Vector2(-0.457f, 0.05f)
        };
        const float thick = 0.026f;
        var points = new List<Vector3>();
        var corners = new List<int>();

        void Face(Vector3 a, Vector3 b, Vector3 c)
        {
            corners.AddRange(new[] { points.Count, points.Count + 1, points.Count + 2 });
            points.AddRange(new[] { a, b, c });
        }

        for (int i = 0; i < edge.Length; i++)
        {
            Vector3 a = edge[i], b = edge[(i + 1) % edge.Length], back = Vector3.forward * 0f, front = Vector3.back * thick;
            Face(front, a + front, b + front);
            Face(a + front, a + back, b + front);
            Face(b + front, a + back, b + back);
        }

        var mesh = new Mesh { name = "Trench_Sign_01" };
        mesh.SetVertices(points);
        mesh.SetTriangles(corners, 0);
        mesh.SetUVs(0, points.ConvertAll(p => new Vector2(p.x, p.y)));
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        AssetDatabase.CreateAsset(mesh, "Assets/Prefabs/Trench/Trench_Sign_01.asset");

        var root = new GameObject("Trench_Sign_01");
        var board = new GameObject("Board");
        board.transform.SetParent(root.transform, false);
        board.AddComponent<MeshFilter>().sharedMesh = mesh;
        board.AddComponent<MeshRenderer>().sharedMaterial = paint;

        TextMeshPro text = new GameObject("Text").AddComponent<TextMeshPro>();
        text.transform.SetParent(root.transform, false);
        text.transform.localPosition = new Vector3(0f, 0f, -thick - 0.003f);
        text.rectTransform.sizeDelta = new Vector2(0.74f, 0.22f);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontSize = 0.92f;
        text.lineSpacing = -22f;
        text.color = new Color(0.09f, 0.075f, 0.06f);
        GuiFonts.Heading(text);
        text.text = "PICCADILLY";

        LODGroup near = root.AddComponent<LODGroup>();
        near.SetLODs(new[] { new LOD(0.012f, root.GetComponentsInChildren<Renderer>()) });
        near.RecalculateBounds();
        made = PrefabUtility.SaveAsPrefabAsset(root, SignPath);
        Object.DestroyImmediate(root);
        return made;
    }
}
