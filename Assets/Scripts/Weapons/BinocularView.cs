using UnityEngine;
using UnityEngine.InputSystem;

// Looking through the binoculars (Officer, Scout): with them in hand, the aim
// button (held or toggled, as the player has it set) brings them up and the
// mouse wheel zooms, 25% to 75% of the sniper scope (LookRules). Zooms the
// player's own camera and draws the two round fields over the screen, with a
// ranging cross in the middle (for the Officer's artillery). Added by
// PlayerItemSlots, so only on the owner; others see the soldier lift them
// (SoldierPoseRules.AimBit -> SoldierAnimationDriver.RaiseToEyes). Look speed
// follows the zoom by itself (PlayerController.LookSpeed). They only show
// what is there: they do not mark anyone.
// The Scout's trench periscope is looked through the same way (LookRules.Periscope...): it
// lifts his view over his own head, so that he sees over the edge and stays under it.
// Runs after the item slots, so a switch lowers them in the same frame.
[DefaultExecutionOrder(500)]
public class BinocularView : MonoBehaviour
{
    public float zoomSpeed = 14f;

    [Tooltip("Walking speed while looking through them.")]
    public float moveSpeedMultiplier = 0.5f;

    [Tooltip("Diameter of each round field as a share of the screen height.")]
    public float circleScreenHeight = 0.86f;

    public bool Raised { get; private set; }

    // The local player has his eyes to them (hides the crosshair).
    public static bool IsShowing { get; private set; }

    // Between the two centres, as a share of the diameter.
    private const float Spacing = 0.55f;

    private PlayerItemSlots slots;
    private BoltActionRifle rifle;
    private PlayerController controller;
    private bool toggled;
    private float share = LookRules.BinocularMinShare; // kept between looks
    private float scopeFov;
    private bool showing;
    private bool zoomed;
    private static Texture2D fields;

    // The periscope: how far his eye has gone from its own place (0) to the upper mirror (1).
    // Dark half way, where the picture changes.
    private const float MirrorSeconds = 0.22f, MirrorShape = 1.32f, MirrorScreenHeight = 0.7f, LiftSpeed = 4f;
    private bool periscope;
    private float mirrors;
    private float times = 2f; // kept between looks
    private static Texture2D window;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        slots = GetComponent<PlayerItemSlots>();
        rifle = GetComponentInChildren<BoltActionRifle>(true);
        controller = GetComponent<PlayerController>();
        scopeFov = WeaponProfiles.Get(WeaponId.ScopedBoltAction).aimFieldOfView;
    }

    private void OnDisable()
    {
        mirrors = 0f;
        if (controller != null) controller.CameraLift = 0f;
        SetRaised(false);
        SetShowing(false);
        ZoomOut(true);
    }

    private void Update()
    {
        if (!Raised && mirrors <= 0f)
        {
            periscope = slots != null && slots.PeriscopeReady;
        }

        bool inHand = slots != null && (periscope ? slots.PeriscopeReady : slots.BinocularsReady);
        SetRaised(inHand && WantsUp() && !GasMask.BlocksSights());

        Camera view = rifle != null ? rifle.playerCamera : null;

        if (view == null)
        {
            return;
        }

        if (periscope)
        {
            LookThroughMirrors(view, inHand);
            return;
        }

        if (Raised)
        {
            zoomed = true;
            share = LookRules.StepBinocularShare(share, Mouse.current.scroll.ReadValue().y);
            view.fieldOfView = Mathf.Lerp(view.fieldOfView, LookRules.FieldOfViewAtShare(scopeFov, share), 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime));
        }
        else
        {
            ZoomOut(!inHand);
        }

        SetShowing(Raised && view.fieldOfView < LookRules.FieldOfViewAtShare(scopeFov, LookRules.BinocularMinShare) * 1.6f);
    }

    private void LookThroughMirrors(Camera view, bool inHand)
    {
        // Put away, or he has fallen: his own eyes at once.
        mirrors = inHand ? Mathf.MoveTowards(mirrors, Raised ? 1f : 0f, Time.deltaTime / MirrorSeconds) : 0f;
        bool up = mirrors > 0.5f;

        if (up)
        {
            zoomed = true;
            if (Raised) times = LookRules.StepPeriscope(times, Mouse.current.scroll.ReadValue().y);
            view.fieldOfView = Mathf.Lerp(showing ? view.fieldOfView : LookRules.FieldOfViewAt(rifle.HipFieldOfView, times),
                LookRules.FieldOfViewAt(rifle.HipFieldOfView, times), 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime));
        }
        else
        {
            ZoomOut(true);
        }

        if (controller != null)
        {
            float lift = up ? LookRules.PeriscopeLift(AirOver(view.transform.position - Vector3.up * controller.CameraLift)) : 0f;
            controller.CameraLift = up && showing ? Mathf.MoveTowards(controller.CameraLift, lift, LiftSpeed * Time.deltaTime) : lift;
        }

        SetShowing(up);
    }

    private static float AirOver(Vector3 eyes) => Physics.SphereCast(eyes, 0.06f, Vector3.up, out RaycastHit roof, LookRules.PeriscopeUp + 0.1f,
        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? roof.distance : LookRules.PeriscopeUp + 0.1f;

    private bool WantsUp()
    {
        bool sprinting = controller != null && controller.IsSprinting;

        if (Mouse.current == null || sprinting)
        {
            toggled = false;
            return false;
        }

        bool free = !PauseMenu.IsOpen && !ChatBox.BlocksInput && !FortificationBuilder.MenuOpen && !SpawnSwoop.IsPlaying;

        if (GasMask.HandsBusy)
        {
            toggled = false;
            return false;
        }

        if (GameSettings.ToggleAds)
        {
            if (free && Mouse.current.rightButton.wasPressedThisFrame)
            {
                toggled = !toggled;
            }

            return toggled;
        }

        toggled = false;
        return free && Mouse.current.rightButton.isPressed;
    }

    private void SetRaised(bool raised)
    {
        if (!raised)
        {
            toggled = false;
        }

        if (raised == Raised)
        {
            return;
        }

        Raised = raised;

        if (controller != null)
        {
            controller.SetWeaponMoveSpeedMultiplier(raised ? moveSpeedMultiplier : 1f);
        }
    }

    // Back to the player's own field of view; from then on the camera is the
    // weapon's again.
    private void ZoomOut(bool atOnce)
    {
        if (!zoomed || rifle == null || rifle.playerCamera == null)
        {
            return;
        }

        float hip = rifle.HipFieldOfView;
        Camera view = rifle.playerCamera;
        view.fieldOfView = Mathf.Lerp(view.fieldOfView, hip, 1f - Mathf.Exp(-zoomSpeed * Time.deltaTime));

        if (atOnce || Mathf.Abs(view.fieldOfView - hip) < 0.2f)
        {
            view.fieldOfView = hip;
            zoomed = false;
        }
    }

    // The model in hand (and with it the arms) is out of the way meanwhile.
    private void SetShowing(bool show)
    {
        if (show == showing)
        {
            return;
        }

        showing = show;
        IsShowing = show;

        if (slots != null && slots.HeldItem != null)
        {
            slots.HeldItem.SetActive(!show);
        }
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (periscope)
        {
            if (mirrors > 0f) DrawMirror();
            return;
        }

        if (!showing)
        {
            return;
        }

        float height = Screen.height * circleScreenHeight;
        float width = height * (1f + Spacing);
        var picture = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);
        Color previous = GUI.color;
        GUI.color = Color.black;
        GUI.DrawTexture(new Rect(0f, 0f, picture.xMin + 1f, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(picture.xMax - 1f, 0f, Screen.width - picture.xMax + 1f, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(picture.xMin, 0f, width, picture.yMin + 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(picture.xMin, picture.yMax - 1f, width, Screen.height - picture.yMax + 1f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(picture, Fields());
        DrawReticle(height);
        GUI.color = previous;
    }

    // What the lower mirror shows him: one window, no marks to range by.
    private void DrawMirror()
    {
        Color previous = GUI.color;

        if (showing)
        {
            float high = Screen.height * MirrorScreenHeight, wide = high * MirrorShape;
            var picture = new Rect((Screen.width - wide) * 0.5f, (Screen.height - high) * 0.5f, wide, high);
            GUI.color = new Color(0.025f, 0.025f, 0.022f, 1f);
            GUI.DrawTexture(new Rect(0f, 0f, picture.xMin + 1f, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(picture.xMax - 1f, 0f, Screen.width - picture.xMax + 1f, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(picture.xMin, 0f, wide, picture.yMin + 1f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(picture.xMin, picture.yMax - 1f, wide, Screen.height - picture.yMax + 1f), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.DrawTexture(picture, Window());
        }

        float dark = 1f - Mathf.Abs(mirrors * 2f - 1f);

        if (dark > 0f)
        {
            GUI.color = new Color(0.025f, 0.025f, 0.022f, Mathf.Clamp01(dark * 1.6f));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        GUI.color = previous;
    }

    // Rounded corners, the tube's walls dark round it, the glass a little dull towards its edge.
    private static Texture2D Window()
    {
        if (window != null)
        {
            return window;
        }

        const int height = 512;
        int width = Mathf.RoundToInt(height * MirrorShape);
        window = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[width * height];
        const float corner = 46f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                // Pixels inside its edge.
                float across = Mathf.Abs(x + 0.5f - width * 0.5f) - (width * 0.5f - corner), down = Mathf.Abs(y + 0.5f - height * 0.5f) - (height * 0.5f - corner);
                float inside = corner - new Vector2(Mathf.Max(across, 0f), Mathf.Max(down, 0f)).magnitude - Mathf.Min(Mathf.Max(across, down), 0f);
                float rim = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(2f, 9f, inside));
                float dull = 0.42f * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(9f, 105f, inside)));
                pixels[y * width + x] = new Color32(6, 6, 5, (byte)(Mathf.Max(rim, dull) * 255f));
            }
        }

        window.SetPixels32(pixels);
        window.Apply();
        return window;
    }

    // A thin cross with marks to range by, open in the middle, on the exact
    // centre of the screen: where he looks. Dark lines with a pale edge, so it
    // reads against mud and sky alike.
    private static void DrawReticle(float diameter)
    {
        Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        float step = diameter * 0.03f;
        float line = Mathf.Max(1f, Mathf.Round(Screen.height / 720f));

        for (int pass = 0; pass < 2; pass++)
        {
            float edge = pass == 0 ? Mathf.Max(1f, line * 0.5f) : 0f;
            GUI.color = pass == 0 ? new Color(1f, 1f, 0.92f, 0.22f) : new Color(0.03f, 0.03f, 0.03f, 0.9f);

            foreach (int side in new[] { -1, 1 })
            {
                Bar(centre + new Vector2(side * step * 4.75f, 0f), step * 8.5f, line, edge);
                Bar(centre + new Vector2(0f, side * step * 2.75f), line, step * 4.5f, edge);

                for (int mark = 1; mark <= 8; mark++)
                {
                    float tall = mark % 2 == 0 ? step * 0.8f : step * 0.4f;
                    Bar(centre + new Vector2(side * step * mark, -tall * 0.5f), line, tall, edge);

                    if (mark <= 4)
                    {
                        Bar(centre + new Vector2(0f, side * step * mark), mark % 2 == 0 ? step * 0.8f : step * 0.4f, line, edge);
                    }
                }
            }

            Bar(centre, line * 2f, line * 2f, edge);
        }
    }

    private static void Bar(Vector2 centre, float width, float height, float edge)
    {
        GUI.DrawTexture(new Rect(Mathf.Round(centre.x - width * 0.5f) - edge, Mathf.Round(centre.y - height * 0.5f) - edge,
            width + edge * 2f, height + edge * 2f), Texture2D.whiteTexture);
    }

    // Clear inside either circle, black outside both, darkening to the rim.
    private static Texture2D Fields()
    {
        if (fields != null)
        {
            return fields;
        }

        const int height = 512;
        int width = Mathf.RoundToInt(height * (1f + Spacing));
        fields = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[width * height];
        float radius = height * 0.5f;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var at = new Vector2(x + 0.5f, y + 0.5f);
                float d = Mathf.Min(Vector2.Distance(at, new Vector2(radius, radius)),
                    Vector2.Distance(at, new Vector2(width - radius, radius))) / radius;
                float alpha = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.96f, 1f, d)),
                    0.4f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.96f, d)));
                pixels[y * width + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }
        }

        fields.SetPixels32(pixels);
        fields.Apply();
        return fields;
    }
}
