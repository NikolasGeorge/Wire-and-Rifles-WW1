using UnityEngine;

// Small markers over the objectives in the world: the letter in a team-coloured
// disc and how far off it is. A point the local team can take or lose now is
// bright, and stays on the edge of the view when it is off to the side or
// behind; the others are faint and only show where they are. Faded near the
// middle of the view (never over what is being aimed at) and gone while he
// stands on the point.
//
// Installs itself; owner's view only (not on headless servers or bots).
public class ObjectiveMarkers : MonoBehaviour
{
    // In 1080p-reference pixels (GuiScale).
    private const float DiscSize = 20f;
    private const float EdgeMargin = 34f;
    private const float TopLimit = 190f;      // below the objective row and clock
    private const float BottomLimit = 880f;   // above the bottom HUD
    private const float AimClearRadius = 90f;

    private const float HeightAbovePoint = 4.5f;
    private const float OpenOpacity = 0.85f;
    private const float LockedOpacity = 0.35f;

    private static readonly Color Friendly = new Color(0.16f, 0.47f, 0.95f);
    private static readonly Color Enemy = new Color(0.9f, 0.18f, 0.12f);
    private static readonly Color Nobody = new Color(0.5f, 0.5f, 0.5f);

    private static ObjectiveMarkers instance;

    private ObjectiveCaptureZone[] zones = new ObjectiveCaptureZone[0];
    private Collider[] areas = new Collider[0];
    private float nextSearch;

    private Camera viewer;
    private PlayerTeam viewerTeam;
    private PlayerNetworkHealth viewerHealth;

    private GUIStyle letterStyle;
    private GUIStyle distanceStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null || Application.isBatchMode)
        {
            return;
        }

        GameObject host = new GameObject("ObjectiveMarkers");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<ObjectiveMarkers>();
    }

    private void Update()
    {
        Camera current = PlayerNetworkSetup.LocalPlayerCamera;

        if (current != viewer)
        {
            viewer = current;
            viewerTeam = viewer != null ? viewer.GetComponentInParent<PlayerTeam>() : null;
            viewerHealth = viewer != null ? viewer.GetComponentInParent<PlayerNetworkHealth>() : null;
        }

        if (viewer == null || Time.unscaledTime < nextSearch || (zones.Length > 0 && zones[0] != null))
        {
            return;
        }

        nextSearch = Time.unscaledTime + 2f;
        zones = FindObjectsByType<ObjectiveCaptureZone>();
        System.Array.Sort(zones, (a, b) => string.CompareOrdinal(a.objectiveLetter, b.objectiveLetter));
        areas = System.Array.ConvertAll(zones, zone => zone.GetComponent<Collider>());
    }

    private void OnGUI()
    {
        // Behind the rest of the HUD and the menus. First of all: it counts
        // in the layout event, not when it is drawn.
        GUI.depth = 10;

        if (Event.current.type != EventType.Repaint || TestRange.On || viewer == null || !viewer.isActiveAndEnabled || viewerTeam == null
            || viewerHealth == null || viewerHealth.NetworkObject == null || viewerHealth.IsDead)
        {
            return;
        }

        GuiScale.Begin();
        EnsureStyles();
        Vector3 eye = viewer.transform.position;
        int onLeft = 0, onRight = 0;

        for (int i = 0; i < zones.Length; i++)
        {
            if (zones[i] == null || (areas[i] != null && areas[i].bounds.Contains(eye)))
            {
                continue;
            }

            Vector3 point = zones[i].transform.position + Vector3.up * HeightAbovePoint;
            bool open = zones[i].CanBeTakenBy(viewerTeam.team);
            Vector3 screen = viewer.WorldToScreenPoint(point);
            float x = screen.x / GuiScale.Factor;
            float y = Mathf.Clamp((Screen.height - screen.y) / GuiScale.Factor, TopLimit, BottomLimit);
            bool inView = screen.z > 0f && x >= EdgeMargin && x <= GuiScale.Width - EdgeMargin;

            if (!inView)
            {
                if (!open)
                {
                    continue;
                }

                // To the side he has to turn to, one under the other.
                bool right = viewer.transform.InverseTransformPoint(point).x >= 0f;
                x = right ? GuiScale.Width - EdgeMargin : EdgeMargin;
                y = GuiScale.Height * 0.42f + 44f * (right ? onRight++ : onLeft++);
            }

            float opacity = open ? OpenOpacity : LockedOpacity;
            float fromAim = Vector2.Distance(new Vector2(x, y), new Vector2(GuiScale.Width, GuiScale.Height) * 0.5f);
            opacity *= Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(AimClearRadius * 0.5f, AimClearRadius, fromAim));

            Vector3 way = zones[i].transform.position - eye;
            way.y = 0f;
            Draw(x, y, zones[i].objectiveLetter, Mathf.RoundToInt(way.magnitude) + " m", ColourOf(zones[i].controllingTeam), opacity);
        }

        DrawEliteKits(eye);
    }

    // The elites' boxes while there is something in them: only in view, and not for
    // somebody who is one already.
    private const float EliteKitsSeenFrom = 90f;
    private static readonly Color Gold = new Color(0.85f, 0.62f, 0.18f);
    private PlayerNetworkSetup viewerSetup;

    private void DrawEliteKits(Vector3 eye)
    {
        if (viewerSetup == null || viewerSetup.gameObject != viewerHealth.gameObject)
        {
            viewerSetup = viewerHealth.GetComponent<PlayerNetworkSetup>();
        }

        if (viewerSetup == null || viewerSetup.Elite != EliteKind.None)
        {
            return;
        }

        foreach (EliteCrate crate in EliteCrate.All)
        {
            Vector3 point = crate.transform.position + Vector3.up * 1.7f;
            Vector3 screen = viewer.WorldToScreenPoint(point);
            float far = Vector3.Distance(eye, point);

            if (screen.z <= 0f || far > EliteKitsSeenFrom || far < 3f || !crate.There)
            {
                continue;
            }

            var at = new Vector2(screen.x / GuiScale.Factor, (Screen.height - screen.y) / GuiScale.Factor);
            float fromAim = Vector2.Distance(at, new Vector2(GuiScale.Width, GuiScale.Height) * 0.5f);
            Draw(at.x, at.y, "E", Mathf.RoundToInt(far) + " m", Gold, 0.75f * Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(AimClearRadius * 0.5f, AimClearRadius, fromAim)));
        }
    }

    private void Draw(float x, float y, string letter, string distance, Color colour, float opacity)
    {
        const float rim = DiscSize + 3f;
        GuiScale.RoundedBox(new Rect(x - rim * 0.5f, y - rim * 0.5f, rim, rim), new Color(0f, 0f, 0f, 0.55f * opacity), rim);
        colour.a = opacity;
        var disc = new Rect(x - DiscSize * 0.5f, y - DiscSize * 0.5f, DiscSize, DiscSize);
        GuiScale.RoundedBox(disc, colour, DiscSize);
        letterStyle.normal.textColor = new Color(1f, 1f, 1f, opacity);
        GUI.Label(disc, letter, letterStyle);

        var under = new Rect(x - 40f, y + DiscSize * 0.5f + 1f, 80f, 16f);
        distanceStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f * opacity);
        GUI.Label(new Rect(under.x + 1f, under.y + 1f, under.width, under.height), distance, distanceStyle);
        distanceStyle.normal.textColor = new Color(1f, 1f, 1f, opacity);
        GUI.Label(under, distance, distanceStyle);
    }

    private Color ColourOf(Team owner)
    {
        return owner == Team.Neutral ? Nobody : owner == viewerTeam.team ? Friendly : Enemy;
    }

    private void EnsureStyles()
    {
        if (letterStyle != null)
        {
            return;
        }

        letterStyle = GuiFonts.Heading(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 14,
            padding = new RectOffset(0, 0, 0, 0),
            clipping = TextClipping.Overflow
        });
        distanceStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontSize = 11, padding = new RectOffset(0, 0, 0, 0) };
    }
}
