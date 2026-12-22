using UnityEngine;

// A few crows wheeling over a spot (dead woods, the orchard), silent.
// Each crow is a tiny body and two wings built here, flapping in
// spells and gliding between; a black speck against the sky is all a
// player sees at range. Cosmetic and local; off with the ambience root on
// headless builds.
public class CrowFlock : MonoBehaviour
{
    public Material crowMaterial;
    public int count = 6;
    public float radius = 18f;
    public float height = 16f;
    public float speed = 7f;
    public float size = 1.4f;

    private struct Crow
    {
        public Transform body;
        public Transform left;
        public Transform right;
        public float angle;
        public float direction;
        public float orbit;
        public float lift;
        public float phase;
        public float flapRate;
        public float switchAt;
        public bool gliding;
    }

    private static Mesh bodyMesh;
    private static Mesh wingMesh;

    private Crow[] crows;

    private void Awake()
    {
        if (FrontAmbience.Headless || crowMaterial == null)
        {
            enabled = false;
            return;
        }

        BuildMeshes();
        crows = new Crow[count];
        float turn = Random.value < 0.5f ? -1f : 1f;

        for (int i = 0; i < count; i++)
        {
            var body = new GameObject("Crow " + i).transform;
            body.SetParent(transform, false);
            body.localScale = Vector3.one * size * Random.Range(0.85f, 1.1f);
            AddPart(body, bodyMesh, "Body");
            Transform left = AddPart(body, wingMesh, "Left Wing");
            Transform right = AddPart(body, wingMesh, "Right Wing");
            left.localScale = new Vector3(-1f, 1f, 1f);

            crows[i] = new Crow
            {
                body = body,
                left = left,
                right = right,
                angle = Random.Range(0f, Mathf.PI * 2f),
                direction = Random.value < 0.85f ? turn : -turn,
                orbit = radius * Random.Range(0.55f, 1.1f),
                lift = height + Random.Range(-4f, 5f),
                phase = Random.Range(0f, 10f),
                flapRate = Random.Range(3.5f, 5f),
                switchAt = Time.time + Random.Range(0.5f, 3f),
                gliding = Random.value < 0.5f,
            };
        }

    }

    private void Update()
    {
        float now = Time.time;
        float dt = Time.deltaTime;

        for (int i = 0; i < crows.Length; i++)
        {
            ref Crow crow = ref crows[i];
            float orbit = crow.orbit * (1f + 0.25f * Mathf.Sin(now * 0.13f + crow.phase));
            crow.angle += crow.direction * speed / Mathf.Max(4f, orbit) * dt;

            Vector3 offset = new Vector3(Mathf.Cos(crow.angle) * orbit,
                crow.lift + 2.5f * Mathf.Sin(now * 0.4f + crow.phase),
                Mathf.Sin(crow.angle) * orbit);
            Vector3 tangent = new Vector3(-Mathf.Sin(crow.angle), 0f, Mathf.Cos(crow.angle)) * crow.direction;
            crow.body.position = transform.position + offset;
            crow.body.rotation = Quaternion.LookRotation(tangent, Vector3.up) * Quaternion.Euler(0f, 0f, -crow.direction * 18f);

            if (now >= crow.switchAt)
            {
                crow.gliding = !crow.gliding;
                crow.switchAt = now + (crow.gliding ? Random.Range(1f, 3f) : Random.Range(1.2f, 3f));
            }

            float wing = crow.gliding ? 6f : Mathf.Sin((now + crow.phase) * crow.flapRate * Mathf.PI * 2f) * 38f;
            crow.right.localRotation = Quaternion.Euler(0f, 0f, wing);
            crow.left.localRotation = Quaternion.Euler(0f, 0f, -wing);
        }
    }

    private Transform AddPart(Transform parent, Mesh mesh, string name)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = part.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = crowMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return part.transform;
    }

    // Body: a slim diamond with a fanned tail. Wing: a swept blade from the
    // shoulder out (the left wing is the right one mirrored).
    private static void BuildMeshes()
    {
        if (bodyMesh != null)
        {
            return;
        }

        bodyMesh = new Mesh { name = "CrowBody" };
        bodyMesh.vertices = new[]
        {
            new Vector3(0f, 0f, 0.26f), new Vector3(0.055f, 0f, 0.02f), new Vector3(0f, 0.05f, 0.03f),
            new Vector3(-0.055f, 0f, 0.02f), new Vector3(0f, -0.04f, 0.03f), new Vector3(0f, 0f, -0.2f),
            new Vector3(0.09f, 0f, -0.34f), new Vector3(-0.09f, 0f, -0.34f),
        };
        bodyMesh.triangles = new[]
        {
            0, 1, 2, 0, 2, 3, 0, 3, 4, 0, 4, 1,
            5, 2, 1, 5, 3, 2, 5, 4, 3, 5, 1, 4,
            5, 6, 7,
        };
        bodyMesh.RecalculateNormals();
        bodyMesh.RecalculateBounds();

        wingMesh = new Mesh { name = "CrowWing" };
        wingMesh.vertices = new[]
        {
            new Vector3(0.03f, 0f, 0.06f), new Vector3(0.03f, 0f, -0.1f), new Vector3(0.28f, 0.01f, 0.02f),
            new Vector3(0.48f, 0.02f, -0.08f), new Vector3(0.26f, 0.01f, -0.14f),
        };
        wingMesh.triangles = new[] { 0, 2, 1, 2, 4, 1, 2, 3, 4 };
        wingMesh.RecalculateNormals();
        wingMesh.RecalculateBounds();
    }
}
