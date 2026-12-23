using System.Collections.Generic;
using UnityEngine;

// The dead stay where they fell for a while after their player has gone back
// to the deploy map (PlayerNetworkHealth.LeaveBody hands the soldier model
// over). Clients only, and only to look at: no hitboxes, so nobody is blocked
// and no bullet is stopped. After staySeconds, or when there are too many,
// the mud takes the oldest: down a bit at a time, with more mud over him each
// time (BurialRules). A new round starts clean.
public class FallenBodies : MonoBehaviour
{
    public float staySeconds = 90f;
    public int maxBodies = 24;

    private sealed class Body
    {
        public Transform model;
        public SoldierRagdoll limp;  // null = he fell with a clip
        public bool settled;
        public float leavesAt;

        public Vector3 At => limp != null ? limp.Hips.position : model.position;
        public float ground;      // terrain height under him, to follow a dig down
        public bool onGround;     // lies on the terrain, not on a bridge
        public float sunk;
        public float buriedFrom = -1f;
        public int step;
        public Transform mud;
        public Vector3 mudAt;
        public Material[] clothes;
        public Color[] clean;
    }

    private static FallenBodies instance;

    public static Transform Root => instance != null ? instance.transform : null;

    private readonly List<Body> bodies = new List<Body>();
    private Terrain terrain;
    private bool wasPreRound;

    // Takes the model out of the player just before he is destroyed.
    public static void Keep(Transform model)
    {
        if (model == null)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Fallen Bodies").AddComponent<FallenBodies>();
        }

        instance.Add(model);
    }

    private void Awake()
    {
        terrain = Terrain.activeTerrain;
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += Clear;
    }

    private void OnDestroy()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= Clear;
    }

    private void Add(Transform model)
    {
        model.SetParent(transform, true);

        // Nothing left running or solid on him. The helmet code stays: it
        // clears away a helmet that was knocked off.
        SoldierRagdoll limp = model.GetComponentInChildren<SoldierRagdoll>(true);

        foreach (Collider part in model.GetComponentsInChildren<Collider>(true))
        {
            // Still falling, maybe: those go when he lies still.
            if (limp == null || !limp.Owns(part))
            {
                Destroy(part);
            }
        }

        foreach (SoldierAnimationDriver driver in model.GetComponentsInChildren<SoldierAnimationDriver>(true))
        {
            Destroy(driver);
        }

        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
        {
            animator.enabled = false;
        }

        var added = new Body { model = model, limp = limp, leavesAt = Time.time + staySeconds };
        Settle(added);
        bodies.Add(added);

        // One too many: the oldest who is not already going goes now.
        int staying = 0;

        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            if (bodies[i].leavesAt > Time.time && ++staying > maxBodies)
            {
                bodies[i].leavesAt = Time.time;
            }
        }
    }

    // Where he has come to lie, and on what.
    private void Settle(Body body)
    {
        if (body.limp != null && body.limp.Moving)
        {
            return;
        }

        Vector3 at = body.At;
        body.settled = true;
        body.ground = Ground(at);
        body.onGround = Mathf.Abs(at.y - body.ground) < 1f;
    }

    private void Update()
    {
        TeamTicketManager manager = TeamTicketManager.Instance;
        bool preRound = manager != null && manager.CurrentPhase == RoundPhase.PreRound;

        if (preRound && !wasPreRound)
        {
            Clear();
            Invoke(nameof(FreeLeftovers), 1f);
        }

        wasPreRound = preRound;

        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            Body body = bodies[i];

            if (body.model == null)
            {
                bodies.RemoveAt(i);
                continue;
            }

            // Thrown or kicked about again: he may come to lie elsewhere.
            if (body.settled && body.limp != null && body.limp.Moving)
            {
                body.settled = false;
            }

            if (!body.settled)
            {
                Settle(body);
            }

            if (Time.time < body.leavesAt || !body.settled)
            {
                continue;
            }

            if (Bury(body))
            {
                Remove(body);
                bodies.RemoveAt(i);
            }
        }
    }

    private static void Remove(Body body)
    {
        if (body.model != null)
        {
            Destroy(body.model.gameObject);
        }

        if (body.mud != null)
        {
            Destroy(body.mud.gameObject);
        }
    }

    // ---- Taken by the mud ----

    private static readonly Color Caked = new Color(0.36f, 0.28f, 0.2f);
    private const float MudHigh = 0.24f;
    private static Material mudMaterial;
    private static Mesh heap, clod;
    private ParticleSystem clods;

    // True once there is nothing left to see of him.
    private bool Bury(Body body)
    {
        if (body.buriedFrom < 0f)
        {
            body.buriedFrom = Time.time;
            StartBurial(body);
        }

        float since = Time.time - body.buriedFrom;
        float down = BurialRules.Depth(since) - body.sunk;
        body.model.position += Vector3.down * down;
        body.sunk += down;
        int step = BurialRules.Step(since);

        if (step != body.step && since < BurialRules.Seconds)
        {
            body.step = step;
            Splash(body);

            for (int i = 0; i < body.clothes.Length; i++)
            {
                if (body.clothes[i] != null)
                {
                    body.clothes[i].SetColor("_BaseColor", Color.Lerp(body.clean[i], body.clean[i] * Caked, step / (float)BurialRules.Steps));
                }
            }
        }

        if (since >= BurialRules.Seconds && body.model.gameObject.activeSelf)
        {
            body.model.gameObject.SetActive(false);
        }

        if (body.mud != null)
        {
            body.mud.position = body.mudAt + Vector3.down * ((MudHigh + 0.06f) * (1f - BurialRules.Mud(since)));
        }

        return since >= (body.mud != null ? BurialRules.AllSeconds : BurialRules.Seconds);
    }

    private void StartBurial(Body body)
    {
        Vector3 at = body.At;

        if (body.limp != null)
        {
            body.limp.Bury();
        }

        var clothes = new List<Material>();
        var clean = new List<Color>();

        foreach (Renderer part in body.model.GetComponentsInChildren<Renderer>())
        {
            foreach (Material material in part.materials)
            {
                if (material != null && material.HasProperty("_BaseColor"))
                {
                    clothes.Add(material);
                    clean.Add(material.GetColor("_BaseColor"));
                }
            }
        }

        body.clothes = clothes.ToArray();
        body.clean = clean.ToArray();

        // Not on a bridge or a floor: there is no mud there.
        if (!body.onGround || terrain == null || !LoadMud())
        {
            return;
        }

        // Along him, from his hips to his head.
        Vector3 along = Vector3.forward;
        Animator animator = body.model.GetComponentInChildren<Animator>(true);
        Transform head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;

        if (head != null)
        {
            along = Vector3.ProjectOnPlane(head.position - at, Vector3.up);
            at += along * 0.25f;
        }

        Vector3 size = terrain.terrainData.size, from = at - terrain.transform.position;
        Vector3 up = terrain.terrainData.GetInterpolatedNormal(from.x / size.x, from.z / size.z);
        at.y = Ground(at);
        body.mudAt = at;
        body.mud = new GameObject("Mud").transform;
        body.mud.SetParent(transform, false);
        body.mud.SetPositionAndRotation(at + Vector3.down, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.LookRotation(along.sqrMagnitude > 0.01f ? along : Vector3.forward));
        body.mud.gameObject.AddComponent<MeshFilter>().sharedMesh = heap;
        body.mud.gameObject.AddComponent<MeshRenderer>().sharedMaterial = mudMaterial;
    }

    private bool LoadMud()
    {
        if (mudMaterial == null)
        {
            mudMaterial = Resources.Load<Material>("Fallen/Mud");
        }

        if (heap == null)
        {
            heap = Heap(1.05f, 0.66f, MudHigh);
            clod = Heap(0.05f, 0.04f, 0.05f);
        }

        return mudMaterial != null;
    }

    // A few clods thrown up round him.
    private void Splash(Body body)
    {
        if (body.mud == null)
        {
            return;
        }

        if (clods == null)
        {
            clods = new GameObject("Mud clods").AddComponent<ParticleSystem>();
            clods.transform.SetParent(transform, false);
            clods.Stop();
            ParticleSystem.MainModule main = clods.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.gravityModifier = 1f;
            main.maxParticles = 200;
            ParticleSystem.EmissionModule emission = clods.emission;
            emission.enabled = false;
            ParticleSystem.ShapeModule shape = clods.shape;
            shape.enabled = false;
            ParticleSystemRenderer drawn = clods.GetComponent<ParticleSystemRenderer>();
            drawn.renderMode = ParticleSystemRenderMode.Mesh;
            drawn.mesh = clod;
            drawn.sharedMaterial = mudMaterial;
            clods.Play();
        }

        for (int i = 0; i < 14; i++)
        {
            Vector2 way = Random.insideUnitCircle;
            Vector3 aside = body.mud.right * (way.x * 0.6f) + body.mud.forward * (way.y * 0.95f);
            clods.Emit(new ParticleSystem.EmitParams
            {
                position = body.mudAt + aside + Vector3.up * 0.08f,
                velocity = aside * 0.9f + Vector3.up * Random.Range(1.1f, 2.1f),
                startLifetime = 0.42f,
                startSize = Random.Range(0.6f, 1.5f),
                rotation3D = Random.insideUnitSphere * 180f
            }, 1);
        }
    }

    // A low, lumpy heap with flat faces, highest in the middle, its rim in the ground.
    private static Mesh Heap(float halfLong, float halfWide, float high)
    {
        const int round = 13, rings = 3;
        var random = new System.Random(7);
        float Roll(float least, float most) => least + (float)random.NextDouble() * (most - least);
        var points = new Vector3[1 + rings * round];
        points[0] = Vector3.up * high;

        for (int ring = 1; ring <= rings; ring++)
        {
            float out01 = ring / (float)rings;

            for (int i = 0; i < round; i++)
            {
                float angle = (i + (ring % 2) * 0.5f) * Mathf.PI * 2f / round;
                float wide = out01 * Roll(0.86f, 1.1f);
                float up = ring == rings ? -0.06f * high / 0.24f : high * Mathf.Cos(out01 * Mathf.PI * 0.5f) * Roll(0.7f, 1.15f);
                points[1 + (ring - 1) * round + i] = new Vector3(Mathf.Cos(angle) * halfWide * wide, up, Mathf.Sin(angle) * halfLong * wide);
            }
        }

        var corners = new List<Vector3>();

        void Face(int a, int b, int c)
        {
            bool up = Vector3.Cross(points[b] - points[a], points[c] - points[a]).y >= 0f;
            corners.Add(points[a]);
            corners.Add(points[up ? b : c]);
            corners.Add(points[up ? c : b]);
        }

        for (int i = 0; i < round; i++)
        {
            Face(0, 1 + i, 1 + (i + 1) % round);

            for (int ring = 1; ring < rings; ring++)
            {
                int inner = 1 + (ring - 1) * round, outer = inner + round, shift = ring % 2;
                Face(inner + i, inner + (i + 1) % round, outer + (i + shift) % round);
                Face(outer + (i + shift) % round, outer + (i + shift + 1) % round, inner + (i + 1) % round);
            }
        }

        var triangles = new int[corners.Count];
        for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
        var mesh = new Mesh { name = "Mud", vertices = corners.ToArray(), triangles = triangles };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Every soldier, crate and flare has materials of his own that outlive him:
    // it is all one scene, so nothing else ever frees them. Behind the deploy
    // screen the hitch does not show.
    private void FreeLeftovers()
    {
        Resources.UnloadUnusedAssets();
    }

    private void Clear()
    {
        foreach (Body body in bodies)
        {
            Remove(body);
        }

        bodies.Clear();
    }

    // Down with the ground when it is dug or blown out from under him.
    private void OnDug(Vector3 point, float radius)
    {
        foreach (Body body in bodies)
        {
            // Still falling: he finds the new ground himself.
            if (body.model == null || !body.settled || !body.onGround)
            {
                continue;
            }

            float now = Ground(body.At);

            if (now < body.ground - 0.01f)
            {
                body.model.position += Vector3.up * (now - body.ground);
                body.mudAt += Vector3.up * (now - body.ground);
                body.ground = now;
            }
        }
    }

    private float Ground(Vector3 at)
    {
        return FortificationManager.InADugout(at + Vector3.up * 0.3f, out float floor) ? floor : terrain != null ? terrain.SampleHeight(at) + terrain.transform.position.y : at.y;
    }
}
