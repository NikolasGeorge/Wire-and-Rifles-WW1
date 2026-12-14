using System;
using System.IO;
using FishNet;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.InputSystem;

// F8 during a playtest: "something just went wrong, remember this moment."
//
// Saves a screenshot next to Player.log and writes a clearly marked block into
// the log with the time and the game's state, so whoever reads the log can
// jump straight to the right moment instead of guessing from a description.
// Esc > OPEN LOG FOLDER shows both files.
//
// Creates itself when a scene loads; nothing to place in the scene.
public class BugMarker : MonoBehaviour
{
    private const float ToastSeconds = 4f;

    private static BugMarker instance;

    private int markCount;
    private int toastFromFrame = int.MaxValue;
    private float toastUntil;
    private string toastText = "";
    private GUIStyle toastStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
        {
            return;
        }

        GameObject host = new GameObject("BugMarker");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<BugMarker>();
    }

    private void Update()
    {
        if (Keyboard.current == null || ChatBox.BlocksInput || !Keyboard.current.f8Key.wasPressedThisFrame)
        {
            return;
        }

        Mark();
    }

    private void Mark()
    {
        markCount++;

        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
        string fileName = "bug-" + stamp + "-" + markCount + ".png";
        string folder = Application.persistentDataPath;
        string screenshotPath = Path.Combine(folder, fileName);

        try
        {
            Directory.CreateDirectory(folder);
            ScreenCapture.CaptureScreenshot(screenshotPath);
        }
        catch (Exception exception)
        {
            screenshotPath = "(screenshot failed: " + exception.Message + ")";
        }

        Debug.Log("==================== BUG MARKER #" + markCount + " ====================\n"
            + DescribeState(screenshotPath)
            + "\n=========================================================");

        // From the next frame, so the screenshot taken at the end of this
        // one does not include the message about it.
        toastFromFrame = Time.frameCount + 1;
        toastUntil = Time.unscaledTime + ToastSeconds;
        toastText = "BUG MARKED (#" + markCount + "): screenshot saved.\nSend it with Player.log (Esc > OPEN LOG FOLDER).";
    }

    private static string DescribeState(string screenshotPath)
    {
        string text = "Time: " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
            + "\nVersion: " + Application.version
            + "\nScreenshot: " + screenshotPath
            + "\nFPS: " + PerformanceOverlay.CurrentFps;

        NetworkManager manager = InstanceFinder.NetworkManager;

        if (manager == null || (!manager.IsClientStarted && !manager.IsServerStarted))
        {
            return text + "\nNetwork: offline";
        }

        text += "\nNetwork: " + (manager.IsServerStarted ? (manager.IsClientStarted ? "host" : "server") : "client")
            + (manager.IsClientStarted && !manager.IsServerStarted ? ", ping " + manager.TimeManager.RoundTripTime + " ms" : "")
            + (manager.IsServerStarted ? ", " + manager.ServerManager.Clients.Count + " connected" : "");

        TeamTicketManager tickets = TeamTicketManager.Instance;

        if (tickets != null)
        {
            text += "\nRound: " + tickets.RoundNumber + " " + tickets.CurrentPhase
                + ", " + RoundRules.FormatClock(tickets.PhaseSecondsRemaining) + " left"
                + ", tickets Allied " + tickets.GetTickets(Team.AlliedPowers)
                + " / Central " + tickets.GetTickets(Team.CentralPowers);
        }

        PlayerNetworkSetup player = FindLocalPlayer();

        if (player == null)
        {
            return text + "\nPlayer: not spawned";
        }

        PlayerNetworkHealth health = player.GetComponent<PlayerNetworkHealth>();
        Vector3 position = player.transform.position;

        text += "\nPlayer: " + player.PlayerName + ", " + player.AssignedTeam + ", " + player.AssignedClass
            + "\nPosition: " + position.x.ToString("0.0") + ", " + position.y.ToString("0.0") + ", " + position.z.ToString("0.0")
            + ", facing " + player.transform.eulerAngles.y.ToString("0");

        if (health != null)
        {
            text += "\nState: " + health.State;
        }

        return text;
    }

    private static PlayerNetworkSetup FindLocalPlayer()
    {
        foreach (PlayerNetworkSetup setup in FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None))
        {
            if (setup.IsOwner)
            {
                return setup;
            }
        }

        return null;
    }

    private void OnGUI()
    {
        if (Time.frameCount < toastFromFrame || Time.unscaledTime > toastUntil)
        {
            return;
        }

        GuiScale.Begin();
        GUI.depth = -20;

        if (toastStyle == null)
        {
            toastStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15,
                fontStyle = FontStyle.Bold
            };
        }

        Rect rect = new Rect((GuiScale.Width - 560f) * 0.5f, 96f, 560f, 48f);

        Color previous = GUI.color;
        GUI.color = new Color(0f, 0f, 0f, 0.7f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.85f, 0.45f);
        GUI.Label(rect, toastText, toastStyle);
        GUI.color = previous;
    }
}
