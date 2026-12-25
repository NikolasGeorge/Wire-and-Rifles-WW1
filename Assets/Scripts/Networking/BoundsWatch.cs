using UnityEngine;

// Leaving the battlefield (MapBounds). The owner sees a warning with a
// countdown; the server keeps its own count from where it has the player
// and kills them if they are still outside when it runs out (plus a little
// grace for lag). Back inside, the count starts over; it is held while
// downed. Falling out of the world kills at once.
//
// Added to every player by PlayerNetworkSetup (the server needs it on all
// of them, the owner for the warning).
public class BoundsWatch : MonoBehaviour
{
    [Tooltip("Extra seconds the server allows past the countdown, for the time a player's position takes to reach it.")]
    public float serverGraceSeconds = 0.5f;

    private PlayerNetworkHealth health;
    private float outsideFor;
    private GUIStyle titleStyle;
    private GUIStyle countStyle;
    private GUIStyle hintStyle;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        health = GetComponent<PlayerNetworkHealth>();
    }

    private void Update()
    {
        MapBounds bounds = MapBounds.Current;

        // NetworkObject is null in a build until the network has set it up.
        if (health == null || bounds == null || health.NetworkObject == null || TestRange.On)
        {
            outsideFor = 0f;
            return;
        }

        bool server = health.IsServerInitialized;

        if (!server && !health.IsOwner)
        {
            return;
        }

        if (health.IsDead)
        {
            outsideFor = 0f;
            return;
        }

        Vector3 position = transform.position;

        if (server && bounds.FellOut(position))
        {
            outsideFor = 0f;
            health.ServerKillOutOfBounds("Fell out of the world");
            return;
        }

        bool alive = health.State == PlayerLifeState.Alive;
        outsideFor = BoundsRules.OutsideFor(outsideFor, !bounds.Inside(position), alive, Time.deltaTime);

        if (server && BoundsRules.TimeUp(outsideFor, bounds.secondsAllowed, serverGraceSeconds))
        {
            outsideFor = 0f;
            health.ServerKillOutOfBounds("Left the battlefield");
        }
    }

    private void OnGUI()
    {
        MapBounds bounds = MapBounds.Current;

        if (outsideFor <= 0f || bounds == null || health == null || health.NetworkObject == null || !health.IsOwner
            || health.State != PlayerLifeState.Alive)
        {
            return;
        }

        GuiScale.Begin();
        EnsureStyles();

        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 6f);
        int seconds = BoundsRules.SecondsShown(outsideFor, bounds.secondsAllowed);

        // Red round the edges of the view, stronger as time runs out.
        float urgency = Mathf.Clamp01(outsideFor / Mathf.Max(0.1f, bounds.secondsAllowed));
        GUI.color = new Color(0.6f, 0.04f, 0.02f, Mathf.Lerp(0.35f, 0.75f, urgency) * (0.75f + 0.25f * pulse));
        GUI.DrawTexture(new Rect(0f, 0f, GuiScale.Width, GuiScale.Height), PlayerNetworkHealth.VignetteTexture());
        GUI.color = Color.white;

        const float width = 560f;
        const float height = 150f;
        var panel = new Rect((GuiScale.Width - width) * 0.5f, GuiScale.Height * 0.26f, width, height);
        GuiScale.RoundedBox(panel, new Color(0.07f, 0.05f, 0.04f, 0.82f), 8f);
        GuiScale.RoundedBox(new Rect(panel.x, panel.y, 8f, panel.height), new Color(0.75f, 0.12f, 0.08f, 0.95f), 4f);

        GUI.Label(new Rect(panel.x, panel.y + 12f, panel.width, 40f), "RETURN TO THE LINES", titleStyle);
        countStyle.normal.textColor = Color.Lerp(new Color(0.95f, 0.86f, 0.72f), new Color(1f, 0.3f, 0.2f), urgency * pulse);
        GUI.Label(new Rect(panel.x, panel.y + 50f, panel.width, 64f), seconds.ToString(), countStyle);
        GUI.Label(new Rect(panel.x, panel.y + 112f, panel.width, 26f), "or be shot for desertion", hintStyle);
    }

    private void EnsureStyles()
    {
        if (titleStyle != null)
        {
            return;
        }

        titleStyle = GuiFonts.Heading(new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 30,
            fontStyle = FontStyle.Bold,
        });
        titleStyle.normal.textColor = new Color(0.95f, 0.86f, 0.72f);

        countStyle = new GUIStyle(titleStyle) { fontSize = 56 };

        hintStyle = GuiFonts.Typed(new GUIStyle(titleStyle) { fontSize = 18, fontStyle = FontStyle.Italic });
        hintStyle.normal.textColor = new Color(0.8f, 0.72f, 0.62f);
    }
}
