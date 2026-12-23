using UnityEngine;

// A rat of the spawn trenches: now and then one scurries along the foot of the boards from
// one hole to another, stops to sniff, and runs for it when somebody comes near. Each
// screen has its own; nothing solid, no sound, never on the way men walk. The path is
// found by the map builder (MapBuilder.Rats.cs); for another map put this on an empty and
// fill it in: a point every half metre along a wall.
public class RatRun : MonoBehaviour
{
    [Tooltip("Along the ground, world metres.")]
    public Vector3[] path = new Vector3[0];
    [Tooltip("Which way the wall is from the path.")]
    public Vector3 wall = Vector3.forward;
    public Material fur;
    public float size = 1.4f;

    private const float SeenFrom = 24f, TooNear = 3.2f;     // metres from the player's eyes
    private const float Soonest = 45f, Latest = 180f;       // seconds between two runs

    private static Mesh ratMesh, holeMesh;

    private Transform rat;
    private readonly Renderer[] holes = new Renderer[2];
    private Terrain terrain;
    private float nextAt, along, length, burst, pause, phase;
    private int way = 1;
    private bool running, afraid, spoilt;

    private void Start()
    {
        terrain = Terrain.activeTerrain;

        if (FrontAmbience.Headless || path.Length < 4 || fur == null || terrain == null)
        {
            enabled = false;
            return;
        }

        for (int i = 1; i < path.Length; i++)
        {
            length += Vector3.Distance(path[i - 1], path[i]);
        }

        MakeMeshes();
        rat = Part("Rat", ratMesh).transform;
        rat.gameObject.SetActive(false);
        var dark = new MaterialPropertyBlock();
        dark.SetColor("_BaseColor", new Color(0.018f, 0.015f, 0.012f));

        for (int i = 0; i < 2; i++)
        {
            holes[i] = Part("Hole", holeMesh);
            holes[i].SetPropertyBlock(dark);
            holes[i].transform.SetPositionAndRotation(path[i == 0 ? 0 : path.Length - 1] + wall * 0.115f, Quaternion.LookRotation(-wall));
        }

        nextAt = Time.time + Random.Range(10f, Latest);
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnReset;
        Look();
    }

    private void OnDestroy()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnReset;
    }

    private Renderer Part(string called, Mesh mesh)
    {
        var part = new GameObject(called, typeof(MeshFilter), typeof(MeshRenderer));
        part.transform.SetParent(transform, false);
        part.GetComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer look = part.GetComponent<MeshRenderer>();
        look.sharedMaterial = fur;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return look;
    }

    private void OnDug(Vector3 point, float radius)
    {
        if ((point - path[path.Length / 2]).sqrMagnitude < (radius + length) * (radius + length))
        {
            Look();
        }
    }

    private void OnReset() => Look();

    // Dug away under it, or filled up: no rats here till the ground is as it was.
    private void Look()
    {
        spoilt = false;

        foreach (Vector3 point in path)
        {
            spoilt |= Mathf.Abs(Ground(point) - point.y) > 0.1f;
        }

        foreach (Renderer hole in holes)
        {
            hole.enabled = !spoilt;
        }
    }

    private float Ground(Vector3 at) => terrain.SampleHeight(at) + terrain.transform.position.y;

    private void Update()
    {
        if (running)
        {
            Run();
            return;
        }

        if (Time.time < nextAt)
        {
            return;
        }

        nextAt = Time.time + 2f;
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;

        if (spoilt || eyes == null)
        {
            return;
        }

        float near = float.MaxValue;

        foreach (Vector3 point in path)
        {
            near = Mathf.Min(near, (point - eyes.transform.position).magnitude);
        }

        if (near < TooNear + 1f || near > SeenFrom || Blocked())
        {
            return;
        }

        running = true;
        afraid = false;
        way = Random.value < 0.5f ? 1 : -1;
        along = way > 0 ? 0f : length;
        burst = Random.Range(0.5f, 1.3f);
        pause = 0f;
        Place();
        rat.gameObject.SetActive(true);
    }

    // Something has been built there, or somebody stands there.
    private bool Blocked()
    {
        for (int i = 0; i < path.Length; i += 2)
        {
            if (Physics.CheckSphere(path[i] + Vector3.up * 0.13f - wall * 0.03f, 0.07f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return true;
            }
        }

        return false;
    }

    private void Run()
    {
        float dt = Time.deltaTime;
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;

        if (!afraid && eyes != null)
        {
            Vector3 off = eyes.transform.position - rat.position;
            off.y *= 0.5f;

            if (off.sqrMagnitude < TooNear * TooNear)
            {
                // Away from him, to that hole.
                afraid = true;
                Vector3 ahead = path[path.Length - 1] - path[0];
                way = Vector3.Dot(ahead, off) > 0f ? -1 : 1;
            }
        }

        if (pause > 0f && !afraid)
        {
            pause -= dt;
            phase = 0f;
        }
        else
        {
            float step = (afraid ? 3.6f : 1.9f) * dt;
            along += step * way;
            burst -= step;
            phase += dt * (afraid ? 15f : 10f);

            if (burst <= 0f)
            {
                burst = Random.Range(0.5f, 1.6f);
                pause = Random.Range(0.25f, 1.1f);
            }
        }

        if (along <= 0f || along >= length)
        {
            running = false;
            rat.gameObject.SetActive(false);
            nextAt = Time.time + Random.Range(Soonest, Latest);
            return;
        }

        Place();
    }

    private void Place()
    {
        Vector3 at = At(along), next = At(along + 0.12f * way), ahead = next - at;

        // Out of the hole and into it: turned to the wall and gone in the dark.
        float end = Mathf.Min(along, length - along), into = 1f - Mathf.Clamp01(end / 0.16f);
        bool leaves = way > 0 ? along > length * 0.5f : along < length * 0.5f;
        ahead = Vector3.Lerp(ahead.normalized, leaves ? wall : -wall, into * 0.9f);
        at += wall * (0.13f * into);
        bool sniffs = pause > 0f && !afraid;
        at.y = Ground(at) + (sniffs ? 0f : Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * 0.012f);

        if (ahead.sqrMagnitude > 1e-6f)
        {
            float nod = sniffs ? -7f + Mathf.Sin(Time.time * 21f) * 4f : Mathf.Sin(phase * Mathf.PI * 2f) * 5f;
            rat.SetPositionAndRotation(at, Quaternion.LookRotation(ahead) * Quaternion.Euler(nod, sniffs ? 0f : Mathf.Sin(phase * Mathf.PI) * 7f, 0f));
        }

        rat.localScale = Vector3.one * (size * (1f - 0.35f * into));
    }

    private Vector3 At(float metres)
    {
        metres = Mathf.Clamp(metres, 0f, length);

        for (int i = 1; i < path.Length; i++)
        {
            float piece = Vector3.Distance(path[i - 1], path[i]);

            if (metres <= piece || i == path.Length - 1)
            {
                return Vector3.Lerp(path[i - 1], path[i], piece > 0f ? metres / piece : 0f);
            }

            metres -= piece;
        }

        return path[0];
    }

    // For the map builder's pictures.
    public void Preview(float share)
    {
        if (rat == null) Start();
        rat.gameObject.SetActive(true);
        along = length * share;
        Place();
    }

    // Nose to +z, a body of square rings, two ears and a tail; the hole a dark arch.
    private static void MakeMeshes()
    {
        if (ratMesh != null)
        {
            return;
        }

        (float z, float half, float foot, float top)[] rings =
            { (0.108f, 0.003f, 0.022f, 0.028f), (0.068f, 0.017f, 0.014f, 0.047f), (0.03f, 0.024f, 0.009f, 0.055f), (-0.035f, 0.034f, 0.006f, 0.07f), (-0.085f, 0.022f, 0.008f, 0.05f), (-0.105f, 0.005f, 0.016f, 0.026f), (-0.25f, 0.0015f, 0.004f, 0.007f) };
        var points = new System.Collections.Generic.List<Vector3>();
        var corners = new System.Collections.Generic.List<int>();

        void Tri(Vector3 a, Vector3 b, Vector3 c)
        {
            corners.Add(points.Count);
            corners.Add(points.Count + 1);
            corners.Add(points.Count + 2);
            points.Add(a);
            points.Add(b);
            points.Add(c);
        }

        // Round it: right, over the back, left, underneath.
        Vector3 On((float z, float half, float foot, float top) r, int i)
        {
            float middle = Mathf.Lerp(r.foot, r.top, 0.42f);
            return i == 0 ? new Vector3(r.half, middle, r.z) : i == 1 ? new Vector3(r.half * 0.45f, r.top, r.z) : i == 2 ? new Vector3(-r.half * 0.45f, r.top, r.z)
                : i == 3 ? new Vector3(-r.half, middle, r.z) : i == 4 ? new Vector3(-r.half * 0.5f, r.foot, r.z) : new Vector3(r.half * 0.5f, r.foot, r.z);
        }

        for (int n = 0; n + 1 < rings.Length; n++)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = On(rings[n], i), b = On(rings[n], (i + 1) % 6), c = On(rings[n + 1], (i + 1) % 6), d = On(rings[n + 1], i);
                Tri(a, c, b);
                Tri(a, d, c);
            }
        }

        foreach (float side in new[] { 1f, -1f })
        {
            Vector3 a = new Vector3(0.007f * side, 0.044f, 0.06f), b = new Vector3(0.019f * side, 0.04f, 0.054f), c = new Vector3(0.018f * side, 0.064f, 0.05f);
            Tri(a, b, c);
            Tri(a, c, b);
        }

        ratMesh = new Mesh { name = "Rat" };
        ratMesh.SetVertices(points);
        ratMesh.SetTriangles(corners, 0);
        ratMesh.RecalculateNormals();
        ratMesh.RecalculateBounds();

        points.Clear();
        corners.Clear();
        const int sides = 7;

        for (int i = 0; i < sides; i++)
        {
            float a = i * Mathf.PI / sides, b = (i + 1) * Mathf.PI / sides;
            Tri(new Vector3(0f, -0.02f, 0f), new Vector3(Mathf.Cos(a) * 0.072f, Mathf.Sin(a) * 0.1f - 0.02f, 0f), new Vector3(Mathf.Cos(b) * 0.072f, Mathf.Sin(b) * 0.1f - 0.02f, 0f));
        }

        holeMesh = new Mesh { name = "Rat Hole" };
        holeMesh.SetVertices(points);
        holeMesh.SetTriangles(corners, 0);
        holeMesh.RecalculateNormals();
        holeMesh.RecalculateBounds();
    }
}
