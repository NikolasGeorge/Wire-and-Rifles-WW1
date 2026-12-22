using System.Collections.Generic;
using UnityEngine;

// The dead stay where they fell for a while after their player has gone back
// to the deploy map (PlayerNetworkHealth.LeaveBody hands the soldier model
// over). Clients only, and only to look at: no hitboxes, so nobody is blocked
// and no bullet is stopped. After staySeconds, or when there are too many,
// the oldest sinks away; a new round starts clean.
public class FallenBodies : MonoBehaviour
{
    public float staySeconds = 90f;
    public int maxBodies = 24;

    private const float SinkSeconds = 4f;
    private const float SinkDepth = 0.6f;

    private sealed class Body
    {
        public Transform model;
        public float leavesAt;
        public float ground;      // terrain height under him, to follow a dig down
        public bool onGround;     // lies on the terrain, not on a bridge
        public float sunk;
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
        foreach (Collider part in model.GetComponentsInChildren<Collider>(true))
        {
            Destroy(part);
        }

        foreach (SoldierAnimationDriver driver in model.GetComponentsInChildren<SoldierAnimationDriver>(true))
        {
            Destroy(driver);
        }

        foreach (Animator animator in model.GetComponentsInChildren<Animator>(true))
        {
            animator.enabled = false;
        }

        Vector3 at = model.position;
        float ground = Ground(at);
        bodies.Add(new Body
        {
            model = model,
            leavesAt = Time.time + staySeconds,
            ground = ground,
            onGround = Mathf.Abs(at.y - ground) < 1f
        });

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

    private void Update()
    {
        TeamTicketManager manager = TeamTicketManager.Instance;
        bool preRound = manager != null && manager.CurrentPhase == RoundPhase.PreRound;

        if (preRound && !wasPreRound)
        {
            Clear();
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

            if (Time.time < body.leavesAt)
            {
                continue;
            }

            float step = SinkDepth / SinkSeconds * Time.deltaTime;
            body.model.position += Vector3.down * step;
            body.sunk += step;

            if (body.sunk >= SinkDepth)
            {
                Destroy(body.model.gameObject);
                bodies.RemoveAt(i);
            }
        }
    }

    private void Clear()
    {
        foreach (Body body in bodies)
        {
            if (body.model != null)
            {
                Destroy(body.model.gameObject);
            }
        }

        bodies.Clear();
    }

    // Down with the ground when it is dug or blown out from under him.
    private void OnDug(Vector3 point, float radius)
    {
        foreach (Body body in bodies)
        {
            if (body.model == null || !body.onGround)
            {
                continue;
            }

            float now = Ground(body.model.position);

            if (now < body.ground - 0.01f)
            {
                body.model.position += Vector3.up * (now - body.ground);
                body.ground = now;
            }
        }
    }

    private float Ground(Vector3 at)
    {
        return terrain != null ? terrain.SampleHeight(at) + terrain.transform.position.y : at.y;
    }
}
