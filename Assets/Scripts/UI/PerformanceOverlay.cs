using FishNet;
using FishNet.Managing;
using UnityEngine;

// Small top-right readout for playtests: build version, frame rate and ping.
// Lets a tester's screenshot answer "which build, how smooth, how laggy"
// on its own.
//
// Creates itself when a scene loads, so there is nothing to place in the
// scene. FPS and ping can be hidden in Options > Gameplay; the version
// always shows, because bug reports need it.
public class PerformanceOverlay : MonoBehaviour
{
    private const float SampleSeconds = 0.5f;

    private static PerformanceOverlay instance;

    // Frames per second over the last half second (also used by BugMarker).
    public static int CurrentFps => instance != null ? instance.shownFps : 0;

    private int framesThisSample;
    private float sampleTime;
    private int shownFps;

    private GUIStyle style;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
        {
            return;
        }

        GameObject host = new GameObject("PerformanceOverlay");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<PerformanceOverlay>();
    }

    private void Awake()
    {
        GameSettings.Load();
    }

    private void Update()
    {
        framesThisSample++;
        sampleTime += Time.unscaledDeltaTime;

        if (sampleTime >= SampleSeconds)
        {
            shownFps = Mathf.RoundToInt(framesThisSample / sampleTime);
            framesThisSample = 0;
            sampleTime = 0f;
        }
    }

    private void OnGUI()
    {
        GuiScale.Begin();
        GUI.depth = -20;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.UpperRight,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                richText = true
            };
        }

        string text = "v" + Application.version;

        if (GameSettings.ShowPerformance)
        {
            text += "   " + Colored(shownFps + " FPS", FpsColor(shownFps));

            if (TryGetPing(out long ping, out bool isHost))
            {
                text += "   " + (isHost ? "HOST" : Colored(ping + " ms", PingColor(ping)));
            }
        }

        Rect rect = new Rect(0f, 4f, GuiScale.Width - 8f, 18f);

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), StripColor(text), style);
        GUI.color = new Color(1f, 1f, 1f, 0.8f);
        GUI.Label(rect, text, style);
        GUI.color = previous;
    }

    // Round trip to the server. The host plays on the server itself, so it
    // has no ping to show.
    private static bool TryGetPing(out long ping, out bool isHost)
    {
        ping = 0;
        isHost = false;

        NetworkManager manager = InstanceFinder.NetworkManager;

        if (manager == null || !manager.IsClientStarted)
        {
            return false;
        }

        if (manager.IsServerStarted)
        {
            isHost = true;
            return true;
        }

        ping = manager.TimeManager.RoundTripTime;
        return true;
    }

    public static Color PingColor(long ping)
    {
        if (ping < 80)
        {
            return new Color(0.55f, 1f, 0.55f);
        }

        return ping < 150 ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.45f, 0.4f);
    }

    private static Color FpsColor(int fps)
    {
        if (fps >= 55)
        {
            return new Color(0.55f, 1f, 0.55f);
        }

        return fps >= 30 ? new Color(1f, 0.85f, 0.4f) : new Color(1f, 0.45f, 0.4f);
    }

    private static string Colored(string text, Color color)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }

    private static string StripColor(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "");
    }
}
