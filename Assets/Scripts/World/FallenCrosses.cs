using System.Collections.Generic;
using UnityEngine;

// A wooden cross with his helmet on it where each man fell in the rounds
// before this one (TeamTicketManager.Fallen). Look down at one close by to
// read who he was. Clients only, and only to look at: no colliders, never on
// a trench floor or in a doorway, by a spawn or before a garrison's window. A
// shell or a shovel that takes the ground takes the cross with it. Prefabs:
// Resources/Fallen (Tools > Wire and Warfare > Set Up Crosses).
public class FallenCrosses : MonoBehaviour
{
    public int maxCrosses = 40;

    private const float Spacing = 1.8f;
    private const float SpawnClearance = 7f;
    private const float PostClearance = 6f;
    private const float ReadDistance = 2.6f;
    private const float ReadAngle = 24f;
    private const float SettleSeconds = 1f;   // lets the ground be put back first

    // Where he lay, else the nearest fit ground: up out of the trench.
    private static readonly float[] SearchRings = { 0f, 2.5f, 4f, 6f };
    private static readonly RaycastHit[] hits = new RaycastHit[12];
    private static readonly Collider[] near = new Collider[16];

    private struct Cross
    {
        public GameObject instance;
        public FallenSoldier man;
    }

    private readonly List<Cross> crosses = new List<Cross>();
    private readonly List<Vector3> keepClear = new List<Vector3>();
    private readonly Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();
    private TeamTicketManager manager;
    private Transform holder;
    private int shownRound = -1;
    private float buildAt = -1f;
    private GUIStyle nameStyle;
    private GUIStyle lineStyle;
    private int reading = -1;
    private float readFade;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        manager = GetComponent<TeamTicketManager>();
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnGroundReset;
    }

    private void OnDestroy()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnGroundReset;
        Clear();
    }

    // Off the server: the next one may be in a round of the same number.
    private void OnDisable()
    {
        Clear();
        shownRound = -1;
        buildAt = -1f;
    }

    private void OnGroundReset()
    {
        if (crosses.Count > 0)
        {
            buildAt = Time.time + SettleSeconds;
        }
    }

    private void OnDug(Vector3 point, float radius)
    {
        for (int i = crosses.Count - 1; i >= 0; i--)
        {
            Vector3 flat = crosses[i].instance.transform.position - point;
            flat.y = 0f;

            if (flat.magnitude < radius)
            {
                Destroy(crosses[i].instance);
                crosses.RemoveAt(i);
                reading = -1;
            }
        }
    }

    private void Update()
    {
        if (manager == null)
        {
            return;
        }

        RoundPhase phase = manager.CurrentPhase;
        bool inMatch = manager.IsClientInitialized && phase != RoundPhase.Warmup;
        int round = inMatch ? manager.RoundNumber : 0;

        // The round before's men go up as the next one is made ready.
        if (round != shownRound && (!inMatch || !RoundRules.IsRoundDecided(phase)))
        {
            shownRound = round;
            Clear();
            buildAt = round > 1 ? Time.time + SettleSeconds : -1f;
        }

        if (buildAt >= 0f && Time.time >= buildAt)
        {
            buildAt = -1f;
            Build(shownRound);
        }

        UpdateReading();
    }

    private void Clear()
    {
        foreach (Cross cross in crosses)
        {
            if (cross.instance != null)
            {
                Destroy(cross.instance);
            }
        }

        crosses.Clear();
        reading = -1;
    }

    private void Build(int round)
    {
        Clear();
        CollectKeepClear();

        // The latest first, so the oldest are the ones left out.
        for (int i = manager.Fallen.Count - 1; i >= 0 && crosses.Count < maxCrosses; i--)
        {
            FallenSoldier man = manager.Fallen[i];

            if (man.Round < round && TryPlace(man, out Vector3 at, out Vector3 up))
            {
                Raise(man, at, up);
            }
        }
    }

    private void Raise(FallenSoldier man, Vector3 at, Vector3 up)
    {
        int look = man.Seed & 0x7fffffff;
        GameObject prefab = Prefab(man.Team + "_" + (look % 2 + 1));

        if (prefab == null)
        {
            return;
        }

        if (holder == null)
        {
            holder = new GameObject("Crosses").transform;
        }

        // Put up by hand, in a hurry: none quite straight.
        Quaternion lean = Quaternion.Euler(look / 7 % 13 - 6, look / 101 % 360, look / 13 % 13 - 6);
        Quaternion ground = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, up), 0.4f);
        crosses.Add(new Cross { instance = Instantiate(prefab, at, ground * lean, holder), man = man });
    }

    private GameObject Prefab(string name)
    {
        if (!prefabs.TryGetValue(name, out GameObject prefab))
        {
            prefab = Resources.Load<GameObject>("Fallen/Cross_" + name);
            prefabs[name] = prefab;
        }

        return prefab;
    }

    // ---- Where a cross may stand ----

    private void CollectKeepClear()
    {
        keepClear.Clear();

        foreach (TeamSpawnArea area in FindObjectsByType<TeamSpawnArea>())
        {
            foreach (Transform point in area.GetComponentsInChildren<Transform>())
            {
                keepClear.Add(point.position);
            }
        }

        foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>())
        {
            foreach (Transform[] points in new[] { zone.alliedSpawnPoints, zone.centralSpawnPoints })
            {
                if (points == null)
                {
                    continue;
                }

                foreach (Transform point in points)
                {
                    if (point != null)
                    {
                        keepClear.Add(point.position);
                    }
                }
            }
        }
    }

    private bool TryPlace(FallenSoldier man, out Vector3 at, out Vector3 up)
    {
        foreach (float ring in SearchRings)
        {
            int steps = ring > 0f ? 8 : 1;

            for (int i = 0; i < steps; i++)
            {
                Vector3 offset = Quaternion.Euler(0f, 45f * i + (man.Seed & 0xff), 0f) * Vector3.forward * ring;

                if (Fits(man.Position + offset, out at, out up))
                {
                    return true;
                }
            }
        }

        at = up = Vector3.zero;
        return false;
    }

    private bool Fits(Vector3 wanted, out Vector3 at, out Vector3 up)
    {
        at = wanted;
        up = Vector3.up;

        // Open ground: the first thing down from above is the terrain, not a
        // roof, a bridge or duckboards.
        int count = Physics.RaycastNonAlloc(wanted + Vector3.up * 4f, Vector3.down, hits, 12f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        int first = -1;

        for (int i = 0; i < count; i++)
        {
            if (!IsBody(hits[i].collider) && (first < 0 || hits[i].distance < hits[first].distance))
            {
                first = i;
            }
        }

        if (first < 0 || !(hits[first].collider is TerrainCollider) || hits[first].normal.y < 0.9f)
        {
            return false;
        }

        at = hits[first].point;
        up = hits[first].normal;
        Terrain terrain = hits[first].collider.GetComponent<Terrain>();

        // Down in a trench or a shell hole there is higher ground on two
        // sides or more.
        int higher = 0;

        for (int i = 0; i < 8; i++)
        {
            Vector3 beside = at + Quaternion.Euler(0f, 45f * i, 0f) * Vector3.forward * 2.6f;

            if (terrain != null && terrain.SampleHeight(beside) + terrain.transform.position.y > at.y + 0.35f)
            {
                higher++;
            }
        }

        if (higher >= 2)
        {
            return false;
        }

        foreach (Vector3 point in keepClear)
        {
            if (Flat(point, at) < SpawnClearance)
            {
                return false;
            }
        }

        foreach (GarrisonPost post in GarrisonPosts())
        {
            if (post != null && Flat(post.transform.position, at) < PostClearance)
            {
                return false;
            }
        }

        foreach (Cross cross in crosses)
        {
            if (Flat(cross.instance.transform.position, at) < Spacing)
            {
                return false;
            }
        }

        // Clear of walls, wire and wrecks.
        int beside2 = Physics.OverlapSphereNonAlloc(at + Vector3.up * 0.8f, 0.6f, near,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < beside2; i++)
        {
            if (!(near[i] is TerrainCollider) && !IsBody(near[i]))
            {
                return false;
            }
        }

        return true;
    }

    private GarrisonPost[] posts;

    private GarrisonPost[] GarrisonPosts() => posts ??= FindObjectsByType<GarrisonPost>();

    private static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    private static bool IsBody(Collider collider)
    {
        return collider == null || collider is CharacterController
            || collider.GetComponentInParent<PlayerNetworkHealth>() != null
            || collider.GetComponentInParent<GarrisonBody>() != null;
    }

    // ---- Reading one ----

    private void UpdateReading()
    {
        Camera eye = PlayerNetworkSetup.LocalPlayerCamera;
        int found = -1;

        if (crosses.Count > 0 && eye != null && eye.isActiveAndEnabled)
        {
            float best = ReadAngle;

            for (int i = 0; i < crosses.Count; i++)
            {
                Vector3 to = crosses[i].instance.transform.position + Vector3.up * 0.7f - eye.transform.position;

                if (to.sqrMagnitude > ReadDistance * ReadDistance)
                {
                    continue;
                }

                float angle = Vector3.Angle(eye.transform.forward, to);

                if (angle < best)
                {
                    best = angle;
                    found = i;
                }
            }
        }

        if (found >= 0)
        {
            reading = found;
        }

        readFade = Mathf.MoveTowards(readFade, found >= 0 ? 1f : 0f, Time.deltaTime * 4f);
    }

    private void OnGUI()
    {
        if (readFade <= 0.01f || reading < 0 || reading >= crosses.Count || Event.current.type != EventType.Repaint)
        {
            return;
        }

        GuiScale.Begin();

        if (nameStyle == null)
        {
            nameStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 21 });
            lineStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15 });
        }

        FallenSoldier man = crosses[reading].man;
        Soldier soldier = man.Soldier;
        float y = GuiScale.Height * 0.66f;
        Label(new Rect(0f, y, GuiScale.Width, 30f), soldier.FullLine, nameStyle, readFade);
        Label(new Rect(0f, y + 30f, GuiScale.Width, 24f), "Fell in round " + man.Round + ".", lineStyle, readFade * 0.9f);

        if (!string.IsNullOrEmpty(man.PlayerName))
        {
            Label(new Rect(0f, y + 54f, GuiScale.Width, 22f), "(" + man.PlayerName + ")", lineStyle, readFade * 0.6f);
        }
    }

    private static void Label(Rect rect, string text, GUIStyle style, float alpha)
    {
        style.normal.textColor = new Color(0f, 0f, 0f, 0.75f * alpha);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
        style.normal.textColor = new Color(0.93f, 0.89f, 0.8f, alpha);
        GUI.Label(rect, text, style);
    }
}
