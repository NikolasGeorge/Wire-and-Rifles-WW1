using UnityEngine;
using UnityEngine.UI;

// The gas mask every soldier has with him: a key puts it on or off (Q, Options
// > Keybinds). His hands are busy meanwhile (no shooting, no items): he brings
// it up to his face in both (FirstPersonView), shuts his eyes as it goes over
// them, and sees the world through two round glasses when he opens them
// (GasRules.MaskAt). As in Battlefield 1 (the user's wish) he cannot aim through sights, field glasses or periscope
// with it on, and everything sounds dull. Not every elite has one he can put on (MaskUse). Added to every
// owned player; the others see the mask on his face (SoldierPoseRules.MaskBit),
// and the server takes the same bit for its word when there is gas (GasField).
[DefaultExecutionOrder(-50)]
public class GasMask : MonoBehaviour
{
    public static GasMask Local { get; private set; }

    // Putting it on or off: nothing else can be done with his hands.
    public static bool HandsBusy => OnOrOff || BayonetCharge.Busy || MortarCrew.Busy || MortarHelper.Busy;
    public static bool OnOrOff => Local != null && Local.changing; // he is putting it on or taking it off

    public bool Worn { get; private set; }
    public static bool On => Local != null && Local.Worn;

    // Asked when he wants to look through something: he is told why he cannot.
    public static bool BlocksSights()
    {
        if (!On)
        {
            return false;
        }

        Local.triedAt = Time.time;
        return true;
    }

    private MaskUse Use => setup != null || TryGetComponent(out setup) ? EliteRules.MaskOf(setup.Elite) : MaskUse.Own;
    private bool Sealed => Worn || Use == MaskUse.Always;
    private PlayerNetworkSetup setup;
    private AudioLowPassFilter dull;
    private float triedAt = -9f;
    private bool wasAlive;

    // For bots: it should be on, or off, and is not.
    public bool WantsChange => !changing && Use == MaskUse.Own && Worn != GasField.At(transform.position) > 0.02f;

    private bool changing;
    private float changedAt;
    private PlayerNetworkHealth health;
    private PlayerItemSlots slots;
    private BoltActionRifle rifle;
    private RawImage glasses, upperLid, lowerLid;
    private static Texture2D texture, lidTexture;
    private float gasSeenAt = -100f;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        Local = this;
        health = GetComponent<PlayerNetworkHealth>();
        rifle = GetComponentInChildren<BoltActionRifle>(true);
    }

    private void OnDestroy()
    {
        if (Local == this)
        {
            Local = null;
        }

        if (glasses != null)
        {
            Destroy(glasses.canvas.gameObject);
        }
    }

    private bool Alive => health == null || health.State == PlayerLifeState.Alive;

    private void Update()
    {
        if (GasField.At(transform.position) > 0f)
        {
            gasSeenAt = Time.time;
        }

        // Back on his feet in the middle of it, or come in there: he has it on.
        bool rises = Alive && !wasAlive;
        wasAlive = Alive;

        if (rises && !Worn && !changing && Use == MaskUse.Own && GasField.At(transform.position) > 0.02f)
        {
            Worn = true;
        }

        if (!Alive)
        {
            if (changing)
            {
                changing = false;
                ShowHands(HeldAction.None);
            }
        }
        else if (changing)
        {
            if (rifle != null && rifle.isAiming)
            {
                rifle.ForceStopAiming();
            }

            if (Time.time - changedAt >= GasRules.MaskSeconds)
            {
                changing = false;
                Worn = !Worn;
                ShowHands(HeldAction.None);
            }
        }
        else if (GameSettings.Pressed(GameAction.GasMask) && Use == MaskUse.Own && !PauseMenu.IsOpen && !FortificationBuilder.MenuOpen && !SpawnSwoop.IsPlaying && !BayonetCharge.Busy && !MortarCrew.Busy)
        {
            if (slots == null)
            {
                slots = GetComponent<PlayerItemSlots>();
            }

            // Not with a pin out.
            if (slots == null || !slots.Cooking)
            {
                changing = true;
                changedAt = Time.time;
                ShowHands(Worn ? HeldAction.Unmask : HeldAction.Mask);
            }
        }

        ShowGlasses();
        Dull();
    }

    // Over his ears too: the listener on his camera.
    private void Dull()
    {
        bool on = Sealed && Alive && !SpawnSwoop.IsPlaying;

        if (dull == null)
        {
            AudioListener ears = on ? GetComponentInChildren<AudioListener>() : null;

            if (ears == null)
            {
                return;
            }

            dull = ears.gameObject.AddComponent<AudioLowPassFilter>();
            dull.cutoffFrequency = GasRules.MaskHears;
        }

        if (dull.enabled != on)
        {
            dull.enabled = on;
        }
    }

    public void TakeOff()
    {
        if (changing) ShowHands(HeldAction.None);
        changing = false;
        Worn = false;
    }

    // What his hands and eyes are doing while he puts it on or takes it off.
    public bool Changing => changing;
    public MaskMoment Moment => GasRules.MaskAt(Time.time - changedAt, !Worn);

    // For the others, and for the film of the kill.
    private void ShowHands(HeldAction task)
    {
        if (setup != null || TryGetComponent(out setup))
        {
            setup.ShowHands(task);
            SoldierTracks.NoteHands(setup, task);
        }
    }

    // How far his weapon is down out of the way: FirstPersonView.
    public float Lowered
    {
        get
        {
            float t = (Time.time - changedAt) / GasRules.MaskSeconds;
            return changing ? Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / 0.16f) : 0f;
        }
    }

    // ---- What he sees: under the HUD, over the world ----

    // On or off at once, while his eyes are shut.
    private void ShowGlasses()
    {
        bool sees = health == null || health.State != PlayerLifeState.Dead;
        MaskMoment moment = changing ? Moment : new MaskMoment { Glasses = Sealed && !SpawnSwoop.IsPlaying };
        bool blinks = sees && moment.Shut > 0f;

        if (glasses == null)
        {
            if (!sees || (!moment.Glasses && !blinks))
            {
                return;
            }

            var canvas = new GameObject("GasMaskGlasses").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50;
            glasses = Picture("Glasses", canvas, Glasses());
            upperLid = Picture("UpperLid", canvas, Lid());
            lowerLid = Picture("LowerLid", canvas, Lid());
        }

        glasses.enabled = sees && moment.Glasses;
        glasses.rectTransform.sizeDelta = new Vector2(Mathf.Max(Screen.height * 2f, Screen.width), Screen.height) * 1.01f;
        PlaceLid(upperLid, blinks, moment.Shut, 1f);
        PlaceLid(lowerLid, blinks, moment.Shut, -1f);
    }

    private static RawImage Picture(string name, Canvas canvas, Texture2D picture)
    {
        RawImage image = new GameObject(name).AddComponent<RawImage>();
        image.transform.SetParent(canvas.transform, false);
        image.texture = picture;
        image.raycastTarget = false;
        image.rectTransform.anchorMin = image.rectTransform.anchorMax = image.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        return image;
    }

    // From out of sight to well past the middle, where the two overlap and
    // nothing is left between them.
    private static void PlaceLid(RawImage lid, bool show, float shut, float side)
    {
        lid.enabled = show;

        if (show)
        {
            float high = Screen.height * 1.1f;
            lid.rectTransform.sizeDelta = new Vector2(Screen.width * 1.02f, high);
            lid.rectTransform.localScale = new Vector3(1f, side, 1f);
            lid.rectTransform.anchoredPosition = Vector2.up * (side * (high * 0.5f + Screen.height * Mathf.Lerp(0.52f, -0.3f, shut)));
        }
    }

    // The upper eyelid (upside down, the lower one): black, its soft edge arched
    // like that of an eye closing.
    private static Texture2D Lid()
    {
        if (lidTexture != null)
        {
            return lidTexture;
        }

        const int width = 64, height = 128;
        lidTexture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float aside = (x + 0.5f) / width * 2f - 1f;
                float edge = 0.2f * (1f - aside * aside);
                float alpha = Mathf.SmoothStep(0f, 1f, ((y + 0.5f) / height - edge) / 0.07f);
                pixels[y * width + x] = new Color32(4, 3, 3, (byte)(alpha * 255f));
            }
        }

        lidTexture.SetPixels32(pixels);
        lidTexture.Apply();
        return lidTexture;
    }

    // Two big round glasses that run into each other in the middle: clear,
    // a little dim towards their rims, near black round them.
    private static Texture2D Glasses()
    {
        if (texture != null)
        {
            return texture;
        }

        const int width = 1024, height = 512;
        const float radius = 0.61f, aside = 0.45f; // of the height
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float px = Mathf.Abs((x + 0.5f - width * 0.5f) / height);
                float py = (y + 0.5f - height * 0.5f) / height;
                float d = Mathf.Sqrt((px - aside) * (px - aside) + py * py) / radius;
                float rim = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.965f, 1f, d));
                float dim = 0.5f * Mathf.Pow(Mathf.InverseLerp(0.6f, 0.97f, d), 2f);
                float alpha = Mathf.Max(rim * 0.985f, 0.05f + dim);
                byte tone = (byte)Mathf.Lerp(18f, 11f, rim);
                pixels[y * width + x] = new Color32(tone, tone, (byte)(tone - 3), (byte)(alpha * 255f));
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    // ---- HUD ----

    private void OnGUI()
    {
        if (!Alive || Event.current.type != EventType.Repaint || SpawnSwoop.IsPlaying)
        {
            return;
        }

        bool inGas = GasField.At(transform.position) > 0f;
        string key = "[" + GameSettings.DisplayName(GameAction.GasMask) + "]";

        if (inGas && setup != null && GasField.Hurts(transform.position, setup.AssignedTeam, setup.OwnerId) && !EliteRules.Masked(setup != null ? setup.Elite : EliteKind.None, Worn))
        {
            float beat = 0.7f + 0.3f * Mathf.Sin(Time.time * 7f);
            Line(changing ? "GAS!" : Use == MaskUse.None ? "GAS!   YOU HAVE NO MASK, GET OUT" : "GAS!   " + key + " PUT ON YOUR MASK", 26, new Color(0.95f, 0.9f, 0.3f, beat));
        }
        else if (Worn && !changing && Time.time - triedAt < 1.2f)
        {
            Line("NO AIMING WITH THE MASK ON   " + key + " TAKE IT OFF", 15, new Color(1f, 0.86f, 0.5f, 0.9f));
        }
        else if (Worn && !changing && !inGas && Time.time - gasSeenAt > 1f)
        {
            Line("AIR IS CLEAR   " + key + " TAKE OFF YOUR MASK", 15, new Color(1f, 1f, 1f, 0.7f));
        }
    }

    private static void Line(string text, int size, Color colour)
    {
        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = size, fontStyle = FontStyle.Bold };
        var place = new Rect(0f, GuiScale.Height * 0.72f, GuiScale.Width, 36f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f * colour.a);
        GUI.Label(new Rect(place.x + 1.5f, place.y + 1.5f, place.width, place.height), text, style);
        style.normal.textColor = colour;
        GUI.Label(place, text, style);
        GUI.matrix = before;
    }
}
