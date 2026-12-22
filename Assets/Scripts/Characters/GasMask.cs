using UnityEngine;
using UnityEngine.UI;

// The gas mask every soldier has with him: a key puts it on or off (Q, Options
// > Keybinds). His hands are busy meanwhile (no shooting, no items), and with
// it on he sees the world through two round glasses. Added to every owned
// player; the others see the mask on his face (SoldierPoseRules.MaskBit), and
// the server takes the same bit for its word when there is gas (GasField).
[DefaultExecutionOrder(-50)]
public class GasMask : MonoBehaviour
{
    public static GasMask Local { get; private set; }

    // Putting it on or off: nothing else can be done with his hands.
    public static bool HandsBusy => Local != null && Local.changing;

    public bool Worn { get; private set; }

    // For bots: it should be on, or off, and is not.
    public bool WantsChange => !changing && Worn != GasField.At(transform.position) > 0.02f;

    private bool changing;
    private float changedAt;
    private PlayerNetworkHealth health;
    private PlayerItemSlots slots;
    private BoltActionRifle rifle;
    private RawImage glasses;
    private static Texture2D texture;
    private float gasSeenAt = -100f;

    private void Awake()
    {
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

        if (!Alive)
        {
            changing = false;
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
            }
        }
        else if (GameSettings.Pressed(GameAction.GasMask) && !PauseMenu.IsOpen && !FortificationBuilder.MenuOpen && !SpawnSwoop.IsPlaying)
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
            }
        }

        ShowGlasses();
    }

    // How far his weapon is down out of the way: FirstPersonView.
    public float Lowered
    {
        get
        {
            float t = (Time.time - changedAt) / GasRules.MaskSeconds;
            return changing ? Mathf.SmoothStep(0f, 1f, Mathf.Min(t, 1f - t) / 0.2f) : 0f;
        }
    }

    // ---- What he sees: under the HUD, over the world ----

    // The mask comes up from below over the second half of putting it on.
    private void ShowGlasses()
    {
        float t = changing ? Mathf.InverseLerp(0.35f, 0.8f, (Time.time - changedAt) / GasRules.MaskSeconds) : 1f;
        float on = Worn ? (changing ? 1f - t : 1f) : (changing ? t : 0f);
        bool show = on > 0f && health != null && health.State != PlayerLifeState.Dead;

        if (!show)
        {
            if (glasses != null)
            {
                glasses.enabled = false;
            }

            return;
        }

        if (glasses == null)
        {
            var canvas = new GameObject("GasMaskGlasses").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50;
            glasses = new GameObject("Glasses").AddComponent<RawImage>();
            glasses.transform.SetParent(canvas.transform, false);
            glasses.texture = Glasses();
            glasses.raycastTarget = false;
        }

        glasses.enabled = true;
        RectTransform rect = glasses.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(Mathf.Max(Screen.height * 2f, Screen.width), Screen.height) * 1.01f;
        rect.anchoredPosition = Vector2.down * (Screen.height * (1f - Mathf.SmoothStep(0f, 1f, on)));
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

        if (inGas && !Worn)
        {
            float beat = 0.7f + 0.3f * Mathf.Sin(Time.time * 7f);
            Line(changing ? "GAS!" : "GAS!   " + key + " PUT ON YOUR MASK", 26, new Color(0.95f, 0.9f, 0.3f, beat));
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
