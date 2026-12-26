using UnityEngine;

// The flag over an objective (the user, after Battlefield 1; FlagRules), to be seen from far off. On any
// map: put Prefabs/Map/Objective_Flag beside the point and give it the point (none = the nearest one).
// Look only, on each screen by itself; not on servers. It shows the wind: a mortar's crew goes by it.
public class ObjectiveFlag : MonoBehaviour
{
    public ObjectiveCaptureZone zone;
    public Material alliedCloth, centralCloth;

    [Tooltip("Of the cloth, metres")]
    public Vector2 size = new Vector2(4.2f, 2.6f);
    [Tooltip("How high its upper edge is over the foot of the pole: all the way up, and just before it is gone")]
    public float highest = 11.3f, lowest = 3.3f;
    [Tooltip("Half the thickness of the pole up there")]
    public float fromPole = 0.06f;

    private const int Across = 20, Down = 8;

    private Transform cloth;
    private MeshRenderer seen;
    private Mesh mesh;
    private Vector3[] points, normals;
    private Eased eased;
    private Vector2? wind; // null = the map's own way, for pictures

    private void Start()
    {
        if (FrontAmbience.Headless)
        {
            enabled = false;
            return;
        }

        if (zone == null)
        {
            foreach (ObjectiveCaptureZone any in FindObjectsByType<ObjectiveCaptureZone>())
            {
                if (zone == null || (any.transform.position - transform.position).sqrMagnitude < (zone.transform.position - transform.position).sqrMagnitude)
                {
                    zone = any;
                }
            }
        }
    }

    private void Update()
    {
        if (FortificationManager.Instance != null)
        {
            Vector2 now = FortificationManager.Instance.Wind;
            wind = now == Vector2.zero ? null : wind.HasValue ? Vector2.MoveTowards(wind.Value, now, 0.3f * Time.deltaTime) : now;
        }

        if (zone != null)
        {
            Show(eased.Step(zone.ControlPercent, Time.time), Time.time);
        }
    }

    private void OnDestroy()
    {
        if (mesh != null)
        {
            DestroyImmediate(mesh);
        }
    }

    public void Preview(Vector2 blows) => wind = blows;

    // Also for the editor's pictures.
    public void Show(float control, float time)
    {
        bool flies = FlagRules.Flies(control, out Team whose, out float up);

        if (cloth == null)
        {
            if (!flies) return;
            Make();
        }

        if (seen.enabled != flies)
        {
            seen.enabled = flies;
        }

        if (!flies)
        {
            return;
        }

        Material its = whose == Team.AlliedPowers ? alliedCloth : centralCloth;

        if (seen.sharedMaterial != its)
        {
            seen.sharedMaterial = its;
        }

        if (wind.HasValue)
        {
            cloth.rotation = Quaternion.Euler(0f, -Mathf.Atan2(wind.Value.y, wind.Value.x) * Mathf.Rad2Deg, 0f);
        }

        cloth.localPosition = Vector3.up * Mathf.Lerp(lowest, highest, up) + cloth.localRotation * Vector3.right * fromPole;

        if (seen.isVisible || !Application.isPlaying)
        {
            Blow(time);
        }
    }

    // Both sides of it, or the back would be as light as the front.
    private void Make()
    {
        cloth = new GameObject("Cloth").transform;
        cloth.SetParent(transform, false);
        int row = Across + 1, one = row * (Down + 1);
        points = new Vector3[one * 2];
        normals = new Vector3[one * 2];
        var on = new Vector2[one * 2];
        var faces = new int[Across * Down * 12];
        int f = 0;

        for (int i = 0; i < one; i++)
        {
            on[i] = on[i + one] = new Vector2(i % row / (float)Across, 1f - i / row / (float)Down);
        }

        for (int y = 0; y < Down; y++)
        {
            for (int x = 0; x < Across; x++)
            {
                int a = y * row + x, b = a + 1, c = a + row, d = c + 1;
                foreach (int corner in new[] { a, b, c, b, d, c, a + one, c + one, b + one, b + one, c + one, d + one }) faces[f++] = corner;
            }
        }

        mesh = new Mesh { name = "Flag", hideFlags = HideFlags.DontSave };
        mesh.MarkDynamic();
        mesh.vertices = points;
        mesh.uv = on;
        mesh.triangles = faces;
        mesh.bounds = new Bounds(new Vector3(size.x * 0.5f, -(size.y + size.x) * 0.5f, 0f), new Vector3(size.x + 0.4f, size.y + size.x + 1f, 1.2f));
        cloth.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        seen = cloth.gameObject.AddComponent<MeshRenderer>();
    }

    private void Blow(float time)
    {
        int row = Across + 1, one = row * (Down + 1);
        float hard = wind.HasValue ? wind.Value.magnitude : 1f, droop = wind.HasValue ? FlagRules.Droop(hard) * Mathf.Deg2Rad : 0f;
        float level = Mathf.Cos(droop), falls = Mathf.Sin(droop), flaps = 0.4f + 0.6f * Mathf.Clamp01(hard);

        for (int i = 0; i < one; i++)
        {
            float along = i % row / (float)Across * size.x, down = i / row / (float)Down * size.y;
            float slope = (FlagRules.Wave(along + 0.05f, down, time) - FlagRules.Wave(along - 0.05f, down, time)) / 0.1f * flaps;

            // The cloth is no longer for being in folds.
            points[i] = points[i + one] = new Vector3(along * 0.965f * level, -down - along * falls - FlagRules.Hangs(along, time), FlagRules.Wave(along, down, time) * flaps);
            normals[i] = new Vector3(slope, 0f, -1f).normalized;
            normals[i + one] = -normals[i];
        }

        mesh.vertices = points;
        mesh.normals = normals;
    }
}
