using UnityEngine;

// Whom he has just brought down, in one line under the crosshair (KillTextRules). Told by the server
// (PlayerNetworkSetup.TargetTookDown), players only; draws nothing, and costs nothing, in between.
public class KillText : MonoBehaviour
{
    private static KillText instance;
    private static GUIStyle style;

    private string line, shadow;
    private int points;
    private float shownAt = -99f, medalAt = -99f;
    private Medal medal;
    private static readonly Texture2D[] medals = new Texture2D[3]; // Resources/Medals, drawn by tools/Badges/medals.js
    private static GUIStyle under;

    public static void Show(string name, bool dead, bool head, Medal medal)
    {
        Put(KillTextRules.Word(dead, head), name, KillTextRules.Points(head, medal));

        if (medal != Medal.None && instance != null)
        {
            instance.medal = medal;
            instance.medalAt = Time.unscaledTime;
        }
    }

    // Somebody else got him while he was pinned by this player. Never told before: it would give away who is where.
    public static void ShowPinned(string name) => Put("SUPPRESSED", name, KillTextRules.ForPinning);

    // A mortar got him on this player's mark.
    public static void ShowSpotted(string name) => Put("SPOTTED", name, KillTextRules.ForSpotting);

    private static void Put(string word, string name, int points)
    {
        if (Application.isBatchMode)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Kill Text").AddComponent<KillText>();
            instance.useGUILayout = false;
        }

        instance.points = KillTextRules.Together(instance.points, Time.unscaledTime - instance.shownAt, points);
        string who = (name ?? PlayerNameRules.Fallback).ToUpperInvariant();
        instance.line = word + "  <color=#FF6B59>" + who + "</color>  +" + instance.points;
        instance.shadow = word + "  " + who + "  +" + instance.points;
        instance.shownAt = Time.unscaledTime;
        instance.enabled = true;
    }

    private void DrawMedal(Rect below)
    {
        float since = Time.unscaledTime - medalAt, opacity = KillTextRules.Opacity(since);
        int which = (int)medal;

        if (opacity <= 0f || which <= 0 || which >= medals.Length)
        {
            return;
        }

        if (medals[which] == null)
        {
            medals[which] = Resources.Load<Texture2D>("Medals/" + medal);
        }

        under ??= GuiFonts.Heading(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, wordWrap = false });
        under.normal.textColor = Color.white;
        const float size = 104f;
        float now = size * KillTextRules.MedalSize(since);
        var middle = new Vector2(below.center.x, below.yMax + 8f + size * 0.5f);
        GUI.color = new Color(1f, 1f, 1f, opacity);
        if (medals[which] != null) GUI.DrawTexture(new Rect(middle.x - now * 0.5f, middle.y - now * 0.5f, now, now), medals[which]);
        var name = new Rect(middle.x - 150f, middle.y + size * 0.5f + 2f, 300f, 22f);
        GUI.color = new Color(0f, 0f, 0f, 0.75f * opacity);
        GUI.Label(new Rect(name.x + 1.5f, name.y + 1.5f, name.width, name.height), KillTextRules.Name(medal), under);
        GUI.color = new Color(0.95f, 0.85f, 0.62f, opacity);
        GUI.Label(name, KillTextRules.Name(medal), under);
    }

    private void OnGUI()
    {
        float since = Time.unscaledTime - shownAt, opacity = KillTextRules.Opacity(since);

        if (since >= KillTextRules.Seconds)
        {
            enabled = false;
            return;
        }

        if (Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (style == null)
        {
            style = GuiFonts.Heading(new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 21, richText = true, wordWrap = false });
            style.normal.textColor = Color.white;
        }

        Matrix4x4 matrix = GUI.matrix;
        Color colour = GUI.color;
        GuiScale.Begin();
        var place = new Rect(GuiScale.Width * 0.5f - 450f, GuiScale.Height * 0.565f, 900f, 30f);
        GUI.color = new Color(0f, 0f, 0f, 0.75f * opacity);
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), shadow, style);
        GUI.color = new Color(1f, 1f, 1f, 0.95f * opacity);
        GUI.Label(place, line, style);
        DrawMedal(place);
        GUI.color = colour;
        GUI.matrix = matrix;
    }
}
