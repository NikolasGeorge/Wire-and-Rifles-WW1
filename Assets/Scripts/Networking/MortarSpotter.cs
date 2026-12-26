using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The user: "Press m1 with binoculars or periscope will make a 3d world marker that doesnt track. And mortars
// can see it on the map". Who looks through one marks the spot in the middle with the left mouse. His whole side
// sees it there in the world, for as long as it stands, wherever the men that he saw there go; the gunner of a
// mortar has it on his map (MortarCrew). The rest: FortificationManager.Spotters.cs. On the owner's player.
public class MortarSpotter : MonoBehaviour
{
    private PlayerNetworkSetup setup;
    private StrikeCaller strikes;
    private float markedAt = -9f, missedAt = -9f;
    private static GUIStyle style;
    private readonly List<(Vector3 at, int spotters, float left)> marks = new List<(Vector3 at, int spotters, float left)>();

    private static readonly Color Amber = new Color(1f, 0.8f, 0.3f);

    private void Start()
    {
        setup = GetComponent<PlayerNetworkSetup>();
        strikes = GetComponent<StrikeCaller>();
        enabled = !FrontAmbience.Headless;
    }

    private bool Sees => setup != null && setup.IsAliveNow() && FortificationManager.Instance != null && !PauseMenu.IsOpen && !SpawnSwoop.IsPlaying;

    // Not while the Officer picks a spot for his guns with the same glasses and the same button.
    private bool Looks => BinocularView.IsShowing && Sees && !FortificationBuilder.MenuOpen && !(strikes != null && strikes.Marking) && FortificationManager.MaySpot(setup);

    private void Update()
    {
        // GUI.depth only counts with the layout pass, and that is garbage every frame: over the black round the glasses alone.
        useGUILayout = BinocularView.IsShowing;

        if (!Looks || ChatBox.BlocksInput || Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame || Time.time - markedAt < 1f)
        {
            return;
        }

        Camera view = PlayerNetworkSetup.LocalPlayerCamera;

        if (view != null && FortificationManager.FirstSolid(view.transform.position, view.transform.forward, MortarRules.SpotFar, out RaycastHit hit))
        {
            markedAt = Time.time;
            FortificationManager.Instance.RequestSpotMark(hit.point);
        }
        else
        {
            missedAt = Time.time;
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || !Sees)
        {
            return;
        }

        bool looks = Looks;
        FortificationManager.Instance.Marked(setup.AssignedTeam, marks);
        Camera view = PlayerNetworkSetup.LocalPlayerCamera;

        if (view == null || (marks.Count == 0 && !looks))
        {
            return;
        }

        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        GUI.depth = -6;
        bool pinned = false;

        foreach ((Vector3 at, int spotters, float left) in marks)
        {
            Vector3 screen = view.WorldToScreenPoint(at);
            pinned |= spotters > 1;

            if (screen.z > 0f)
            {
                var spot = new Vector2(screen.x, Screen.height - screen.y) / GuiScale.Factor;
                var colour = new Color(Amber.r, Amber.g, Amber.b, Mathf.Clamp01(left / 2f) * (looks ? 1f : 0.8f));
                Pin(spot, spotters > 1, colour);
                Words(new Rect(spot.x - 100f, spot.y - 60f, 200f, 20f), Mathf.RoundToInt(Vector3.Distance(view.transform.position, at)) + " M", 14, colour);
                if (looks) Words(new Rect(spot.x - 100f, spot.y + 4f, 200f, 20f), (spotters > 1 ? "PIN POINT" : "1 OF 2") + "   " + Mathf.CeilToInt(left) + " S", 13, colour);
            }
        }

        if (looks)
        {
            string says = Time.time - missedAt < 1.5f ? "AIM AT THE GROUND"
                : Time.time - markedAt < 3f ? (pinned ? "MARKED BY TWO: MORTARS HIT IT PIN POINT" : "MARKED: A SECOND ONE HERE MAKES MORTARS PIN POINT")
                : "LEFT MOUSE: MARK IT FOR THE MORTARS";
            Words(new Rect(0f, GuiScale.Height * 0.8f, GuiScale.Width, 26f), says, 17, new Color(1f, 1f, 1f, 0.9f));
        }

        GUI.matrix = before;
    }

    // Its point is on the spot, the rest above it: what is marked stays to be seen. Filled = by two.
    private static void Pin(Vector2 at, bool full, Color colour)
    {
        Matrix4x4 upright = GUI.matrix;
        Color was = GUI.color;
        var dark = new Color(0f, 0f, 0f, 0.7f * colour.a);
        GUI.color = dark;
        GUI.DrawTexture(new Rect(at.x - 2f, at.y - 16f, 4f, 17f), Texture2D.whiteTexture);
        GUI.color = colour;
        GUI.DrawTexture(new Rect(at.x - 1f, at.y - 16f, 2f, 16f), Texture2D.whiteTexture);
        var middle = new Vector2(at.x, at.y - 26f);
        GUI.matrix = upright * Matrix4x4.TRS(middle, Quaternion.Euler(0f, 0f, 45f), Vector3.one);
        Square(8.5f, dark);
        Square(7f, colour);
        if (!full) Square(4.2f, new Color(0.08f, 0.07f, 0.05f, 0.9f * colour.a));
        GUI.matrix = upright;
        GUI.color = was;
    }

    private static void Square(float half, Color colour)
    {
        GUI.color = colour;
        GUI.DrawTexture(new Rect(-half, -half, half * 2f, half * 2f), Texture2D.whiteTexture);
    }

    private static void Words(Rect at, string text, int size, Color colour)
    {
        style ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        style.fontSize = size;
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f * colour.a);
        GUI.Label(new Rect(at.x + 1.5f, at.y + 1.5f, at.width, at.height), text, style);
        style.normal.textColor = colour;
        GUI.Label(at, text, style);
    }
}
