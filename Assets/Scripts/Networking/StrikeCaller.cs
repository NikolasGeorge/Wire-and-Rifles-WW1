using UnityEngine;
using UnityEngine.InputSystem;

// The Officer's side of the fire support, added to every owned player: B opens
// the menu (click or 1-6), a choice takes out the binoculars, and left mouse
// calls it down on the spot in the crosshair, looking through them or not. X,
// or putting them away, calls it off. A line on the ground, seen by him alone,
// shows where it will fall. FortificationManager.Strikes has the server's
// side, StrikeRules the numbers.
public class StrikeCaller : MonoBehaviour
{
    public Camera playerCamera;

    private const float AimDistance = 800f;
    private const int RingPoints = 160;

    // Like the build menu: whoever reads the mouse or the number keys asks
    // FortificationBuilder.MenuOpen, which includes this one. True for the rest
    // of the frame it closes in, so the key that picked does not also switch slot.
    public static bool MenuOpen => open || Time.frameCount == closedFrame;

    private static bool open;
    private static int closedFrame = -1;

    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private PlayerItemSlots slots;

    private StrikeType? marking;
    private Vector3 target;
    private float distance;
    private string refusal;
    private LineRenderer ring;

    private bool IsOfficer => setup != null && setup.AssignedClass == PlayerClass.Officer;

    private void Start()
    {
        // Static, so a leftover from an earlier life must not survive.
        open = false;
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        slots = GetComponent<PlayerItemSlots>();
    }

    private void OnDestroy()
    {
        Close();
        StopMarking();
    }

    private void Update()
    {
        if (Keyboard.current == null || Mouse.current == null)
        {
            return;
        }

        if (!IsOfficer || FortificationManager.Instance == null || (health != null && health.State != PlayerLifeState.Alive))
        {
            Close();
            StopMarking();
            return;
        }

        if (PauseMenu.IsOpen)
        {
            open = false; // the cursor is the pause menu's now
            return;
        }

        if (ChatBox.BlocksInput)
        {
            return;
        }

        if (Keyboard.current.bKey.wasPressedThisFrame)
        {
            if (open)
            {
                Close();
            }
            else if (!SpawnSwoop.IsPlaying && slots != null && !slots.Cooking)
            {
                StopMarking();
                open = true;
                FortificationBuilder.SetMenuCursor(true);
            }

            return;
        }

        if (open)
        {
            for (int i = 0; i < StrikeRules.MenuSlots; i++)
            {
                if (Keyboard.current[Key.Digit1 + i].wasPressedThisFrame)
                {
                    Choose(i);
                }
            }

            return;
        }

        if (marking != null)
        {
            UpdateMarking(marking.Value);
        }
    }

    private static void Close()
    {
        if (open)
        {
            open = false;
            closedFrame = Time.frameCount;
            FortificationBuilder.SetMenuCursor(false);
        }
    }

    private void Choose(int slot)
    {
        if (slot >= StrikeRules.Count || FortificationManager.Instance.StrikeCooldownLeft((StrikeType)slot) > 0f)
        {
            return;
        }

        Close();

        if (slots != null && slots.TakeOut(EquipmentType.Binoculars))
        {
            marking = (StrikeType)slot;
        }
    }

    // ---- Marking ----

    private void UpdateMarking(StrikeType type)
    {
        if (Keyboard.current.xKey.wasPressedThisFrame || slots == null || !slots.HasOut(EquipmentType.Binoculars))
        {
            StopMarking();
            return;
        }

        bool hit = playerCamera != null && Physics.Raycast(playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)),
            out RaycastHit ground, AimDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && Mark(ground.point);
        refusal = hit ? FortificationManager.Instance.StrikeRefusal(type, setup.AssignedTeam, transform.position, target) : "AIM AT THE GROUND";
        DrawRing(hit, type);

        if (refusal == null && slots.BinocularsReady && Mouse.current.leftButton.wasPressedThisFrame)
        {
            FortificationManager.Instance.RequestStrike(type, target);
            StopMarking();
        }
    }

    private bool Mark(Vector3 point)
    {
        target = point;
        distance = Vector3.Distance(transform.position, point);
        return true;
    }

    private void StopMarking()
    {
        marking = null;

        if (ring != null)
        {
            Destroy(ring.gameObject);
            ring = null;
        }
    }

    // Lies on the ground round where it will fall, about as thick on the screen whatever
    // the distance and the zoom.
    private static Material ringMaterial;

    private void DrawRing(bool show, StrikeType type)
    {
        if (ring == null)
        {
            ring = new GameObject("StrikeRing") { layer = KillPhotos.NotInPhotos }.AddComponent<LineRenderer>();
            ring.sharedMaterial = ringMaterial != null ? ringMaterial : ringMaterial = new Material(Shader.Find("Sprites/Default"));
            ring.loop = true;
            ring.positionCount = RingPoints;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.receiveShadows = false;
        }

        ring.enabled = show;

        if (!show)
        {
            return;
        }

        Terrain terrain = Terrain.activeTerrain;
        Vector3 mark = target;
        FortificationManager.LayStrike(type, setup.AssignedTeam, transform.position, ref mark, out Vector3 ahead);

        for (int i = 0; i < RingPoints; i++)
        {
            StrikeRules.Edge(type, i / (float)RingPoints, out float x, out float z);
            Vector3 point = FortificationManager.StrikeSpot(mark, ahead, x, z);

            if (terrain != null)
            {
                point.y = terrain.SampleHeight(point) + terrain.transform.position.y;
            }

            ring.SetPosition(i, point + Vector3.up * 0.4f);
        }

        ring.widthMultiplier = Mathf.Max(0.05f, distance * 2f * Mathf.Tan(playerCamera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.004f);
        Color colour = refusal == null ? new Color(1f, 0.86f, 0.4f, 0.9f) : new Color(1f, 0.25f, 0.2f, 0.9f);
        ring.startColor = ring.endColor = colour;
    }

    // ---- HUD ----

    private static readonly Color Cream = new Color(0.95f, 0.92f, 0.82f);
    private static readonly Color Red = new Color(1f, 0.45f, 0.35f);

    private void OnGUI()
    {
        if (!IsOfficer || FortificationManager.Instance == null || (health != null && health.State != PlayerLifeState.Alive))
        {
            return;
        }

        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        GUI.depth = -5; // over the binoculars' black surround
        DrawHint();

        if (open)
        {
            DrawMenu();
        }
        else if (marking != null)
        {
            DrawMarking(marking.Value);
        }
        else
        {
            DrawMessage();
        }

        GUI.matrix = before;
    }

    // Where the Engineer has his build menu hint.
    private static void DrawHint()
    {
        GUIStyle style = Style(16, TextAnchor.LowerLeft, new Color(1f, 1f, 1f, 0.75f));
        GUI.Label(new Rect(28f, GuiScale.Height - PlayerNetworkHealth.HealthPanelTop - 32f, 600f, 26f), "[B] FIRE SUPPORT", style);
    }

    private void DrawMarking(StrikeType type)
    {
        float y = GuiScale.Height * 0.64f;
        string name = StrikeRules.Get(type).Name.ToUpper();
        bool ok = refusal == null;
        string line = ok ? name + "   " + Mathf.RoundToInt(distance) + " M   LANDS IN " + StrikeRules.Delay(type, distance).ToString("0") + " S" : refusal;
        Shadowed(new Rect(0f, y, GuiScale.Width, 30f), line, Style(21, TextAnchor.MiddleCenter, ok ? Cream : Red, true));
        Shadowed(new Rect(0f, y + 30f, GuiScale.Width, 24f), "LEFT MOUSE = CALL IT IN     RIGHT MOUSE = LOOK THROUGH     X = CANCEL",
            Style(15, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.8f)));
    }

    // After the call: how long until they land, or why not.
    private static void DrawMessage()
    {
        FortificationManager manager = FortificationManager.Instance;

        if (Time.time >= manager.StrikeMessageUntil)
        {
            return;
        }

        float left = manager.StrikeLandsAt - Time.time;
        string line = manager.StrikeLandsAt <= 0f ? manager.StrikeMessage
            : left > 0f ? manager.StrikeMessage + " IN " + Mathf.CeilToInt(left) : manager.StrikeMessage;
        Shadowed(new Rect(0f, GuiScale.Height * 0.64f, GuiScale.Width, 30f), line,
            Style(21, TextAnchor.MiddleCenter, manager.StrikeLandsAt > 0f ? Cream : Red, true));
    }

    private void DrawMenu()
    {
        const float tileWidth = 210f, tileHeight = 190f, gap = 8f, pad = 14f, title = 50f;
        int officers = setup != null ? FortificationManager.Instance.OfficersOn(setup.AssignedTeam) : 1;
        float header = officers > 1 ? title + 22f : title;
        const int columns = 3;
        int rows = Mathf.CeilToInt(StrikeRules.MenuSlots / (float)columns);
        float width = columns * tileWidth + (columns - 1) * gap + pad * 2f;
        float height = header + rows * tileHeight + (rows - 1) * gap + pad;
        Rect panel = new Rect((GuiScale.Width - width) * 0.5f, (GuiScale.Height - height) * 0.5f, width, height);
        GuiScale.RoundedBox(panel, new Color(0.06f, 0.05f, 0.04f, 0.9f), 6f);
        GuiScale.RoundedBox(panel, new Color(0.55f, 0.48f, 0.36f, 0.9f), 6f, 2f);
        GUI.Label(new Rect(panel.x, panel.y + 6f, width, title - 8f), "FIRE SUPPORT", GuiFonts.Heading(Style(26, TextAnchor.MiddleCenter, Cream)));

        if (officers > 1)
        {
            GUI.Label(new Rect(panel.x, panel.y + title - 4f, width, 20f), officers + " OFFICERS ON YOUR SIDE: YOUR COOLDOWNS +"
                + Mathf.RoundToInt((StrikeRules.CooldownFactor(officers) - 1f) * 100f) + "%", Style(14, TextAnchor.MiddleCenter, Cream));
        }

        for (int i = 0; i < StrikeRules.MenuSlots; i++)
        {
            DrawTile(i, new Rect(panel.x + pad + i % columns * (tileWidth + gap), panel.y + header + i / columns * (tileHeight + gap), tileWidth, tileHeight));
        }
    }

    private void DrawTile(int slot, Rect tile)
    {
        bool exists = slot < StrikeRules.Count;
        float wait = exists ? FortificationManager.Instance.StrikeCooldownLeft((StrikeType)slot) : 0f;
        bool ready = exists && wait <= 0f;
        bool over = ready && tile.Contains(Event.current.mousePosition);
        GuiScale.RoundedBox(tile, over ? new Color(0.28f, 0.25f, 0.19f, 1f) : new Color(0.16f, 0.15f, 0.12f, exists ? 1f : 0.5f), 4f);
        GuiScale.RoundedBox(tile, new Color(0.45f, 0.4f, 0.3f, exists ? 0.8f : 0.3f), 4f, 1f);

        Rect key = new Rect(tile.x + 8f, tile.y + 8f, 22f, 22f);
        GuiScale.RoundedBox(key, ready ? new Color(1f, 0.78f, 0.3f, 0.95f) : new Color(1f, 1f, 1f, 0.15f), 4f);
        GUI.Label(key, (slot + 1).ToString(), Style(13, TextAnchor.MiddleCenter, ready ? new Color(0.1f, 0.08f, 0.05f) : new Color(1f, 1f, 1f, 0.6f), true));

        if (!exists)
        {
            GUI.Label(tile, "NOT YET AVAILABLE", Style(13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.3f)));
            return;
        }

        StrikeStats stats = StrikeRules.Get((StrikeType)slot);
        DrawPattern((StrikeType)slot, new Vector2(tile.center.x, tile.y + 68f), ready ? 1f : 0.35f);
        Color text = ready ? Cream : new Color(1f, 1f, 1f, 0.45f);
        GUI.Label(new Rect(tile.x, tile.y + 124f, tile.width, 22f), stats.Name.ToUpper(), Style(15, TextAnchor.MiddleCenter, text, true));
        GUI.Label(new Rect(tile.x, tile.y + 144f, tile.width, 20f), stats.Pattern,
            Style(13, TextAnchor.MiddleCenter, text));
        GUI.Label(new Rect(tile.x, tile.y + 163f, tile.width, 20f), ready ? "READY" : "READY IN " + Mathf.CeilToInt(wait) + " S",
            Style(13, TextAnchor.MiddleCenter, ready ? new Color(0.6f, 0.9f, 0.55f) : Red));

        if (GUI.Button(tile, GUIContent.none, GUIStyle.none))
        {
            Choose(slot);
        }
    }

    // How it falls: its edge and the shells in it, all to the same scale where
    // they fit. The first of a creeping one are faint.
    private static readonly StrikeShell[][] patterns = new StrikeShell[StrikeRules.MenuSlots][];

    private static void DrawPattern(StrikeType type, Vector2 centre, float alpha)
    {
        StrikeStats stats = StrikeRules.Get(type);
        bool round = stats.IsCircle;
        float wide = round ? stats.Radius : stats.HalfWidth;
        float deep = round ? stats.Radius : (stats.Behind + stats.Beyond) * 0.5f;
        float pixelsPerMetre = Mathf.Min(1.15f, 92f / wide, 52f / deep);
        StrikeShell[] shells = patterns[(int)type] ?? (patterns[(int)type] = StrikeRules.Plan(type, 5));
        wide = wide * pixelsPerMetre + 3f;
        deep = deep * pixelsPerMetre + 3f;
        Color colour = stats.WarnsEnemy ? new Color(0.9f, 0.3f, 0.22f, alpha) : new Color(0.35f, 0.78f, 0.4f, alpha);
        GuiScale.RoundedBox(new Rect(centre.x - wide, centre.y - deep, wide * 2f, deep * 2f), colour, round ? wide : 3f, 2f);
        float middle = round ? 0f : (stats.Beyond - stats.Behind) * 0.5f;

        for (int i = 0; i < shells.Length; i++)
        {
            colour.a = alpha * (stats.Creeps ? Mathf.Lerp(0.25f, 1f, i / (shells.Length - 1f)) : 1f);
            GuiScale.RoundedBox(new Rect(centre.x + shells[i].X * pixelsPerMetre - 2.5f, centre.y - (shells[i].Z - middle) * pixelsPerMetre - 2.5f, 5f, 5f), colour, 2.5f);
        }
    }

    private static GUIStyle Style(int size, TextAnchor anchor, Color colour, bool bold = false)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = anchor, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal };
        style.normal.textColor = style.hover.textColor = colour;
        return style;
    }

    private static void Shadowed(Rect rect, string text, GUIStyle style)
    {
        Color colour = style.normal.textColor;
        style.normal.textColor = style.hover.textColor = new Color(0f, 0f, 0f, 0.75f * colour.a);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
        style.normal.textColor = style.hover.textColor = colour;
        GUI.Label(rect, text, style);
    }
}
