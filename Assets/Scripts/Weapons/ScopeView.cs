using UnityEngine;

// Scope picture for weapons whose WeaponVisuals entry has Scope Overlay on.
// Once the camera has zoomed most of the way in, the rifle model is hidden
// and a round scope view with a post-and-crosshair reticle is drawn over
// the screen. Added to the player by PlayerNetworkSetup; only the owner
// ever aims, so other players' copies never show it.
//
// While it shows, the camera renders only the square behind the scope
// circle (renderOnlyScope): the black round it is never drawn, so a zoomed
// view costs a fraction of a full frame (post effects and SSAO included).
// The projection is cut down to match, so the picture is exactly the middle
// of the full view; Camera.fieldOfView is left alone for the zoom code.
// Runs late so it sees this frame's zoom.
[DefaultExecutionOrder(1000)]
public class ScopeView : MonoBehaviour
{
    public BoltActionRifle rifle;

    [Tooltip("Show the scope once the field of view is within this factor of the aim field of view.")]
    public float showBelowAimFovFactor = 1.4f;

    [Tooltip("Scope circle diameter as a share of the screen height.")]
    public float circleScreenHeight = 0.82f;

    [Tooltip("While scoped, render only the square behind the scope circle instead of the whole screen.")]
    public bool renderOnlyScope = true;

    private bool showing;
    private float dark; // between the open view and the one through the scope
    private Camera cropped;
    private static Texture2D ring;

    private void LateUpdate()
    {
        bool show = ShouldShow();

        bool closing = !show && rifle != null && rifle.isAiming && rifle.AimTime > FeelRules.ScopeDarkFrom;
        dark = show != showing ? (show ? 1f : 0.7f)
            : Mathf.MoveTowards(dark, closing ? 1f : 0f, Time.deltaTime / (closing ? FeelRules.ScopeDarkens : FeelRules.ScopeClears));

        if (show != showing)
        {
            showing = show;
            SetModelActive(!show);
        }
        else if (showing)
        {
            // The model is rebuilt when the weapon is re-applied; keep it hidden.
            SetModelActive(false);
        }

        UpdateCrop();
    }

    private void OnDisable()
    {
        if (showing)
        {
            showing = false;
            SetModelActive(true);
        }

        dark = 0f;
        RestoreCamera();
    }

    private void OnDestroy()
    {
        RestoreCamera();
    }

    // Viewport = the circle's square (plus a pixel of spare), projection =
    // that square's slice of the full view.
    private void UpdateCrop()
    {
        Camera view = rifle != null ? rifle.playerCamera : null;

        if (!showing || !renderOnlyScope || view == null || Screen.width <= Screen.height)
        {
            RestoreCamera();
            return;
        }

        if (cropped != view)
        {
            RestoreCamera();
            cropped = view;
        }

        float side = Mathf.Min(1f, circleScreenHeight + 4f / Screen.height);
        float width = side * Screen.height / Screen.width;
        view.rect = new Rect((1f - width) * 0.5f, (1f - side) * 0.5f, width, side);

        float halfHeight = Mathf.Tan(view.fieldOfView * 0.5f * Mathf.Deg2Rad) * side;
        view.projectionMatrix = Matrix4x4.Perspective(2f * Mathf.Atan(halfHeight) * Mathf.Rad2Deg, 1f,
            view.nearClipPlane, view.farClipPlane);
    }

    private void RestoreCamera()
    {
        if (cropped == null)
        {
            return;
        }

        cropped.rect = new Rect(0f, 0f, 1f, 1f);
        cropped.ResetProjectionMatrix();
        cropped = null;
    }

    private bool ShouldShow()
    {
        return rifle != null && rifle.isAiming && rifle.playerCamera != null
            && rifle.playerCamera.fieldOfView <= rifle.aimFieldOfView * showBelowAimFovFactor;
    }

    private void SetModelActive(bool active)
    {
        if (rifle == null || rifle.weaponHolder == null)
        {
            return;
        }

        Transform model = rifle.weaponHolder.Find("WeaponViewModel");

        if (model != null && model.gameObject.activeSelf != active)
        {
            model.gameObject.SetActive(active);
        }
    }

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (showing)
        {
            DrawScope();
        }

        if (dark > 0f)
        {
            Color before = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, HeldActionRules.Ease(dark));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = before;
        }
    }

    private void DrawScope()
    {

        float size = Screen.height * circleScreenHeight;
        var circle = new Rect((Screen.width - size) * 0.5f, (Screen.height - size) * 0.5f, size, size);
        Color previous = GUI.color;
        GUI.color = Color.black;

        // Black round the circle, then the ring texture over its square.
        GUI.DrawTexture(new Rect(0f, 0f, circle.xMin + 1f, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(circle.xMax - 1f, 0f, Screen.width - circle.xMax + 1f, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(circle.xMin, 0f, size, circle.yMin + 1f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(circle.xMin, circle.yMax - 1f, size, Screen.height - circle.yMax + 1f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(circle, Ring());

        // Reticle: a thin crosshair and a thick post up from the bottom to
        // the centre (its tip is the aim point).
        GUI.color = new Color(0f, 0f, 0f, 0.9f);
        float cx = Screen.width * 0.5f;
        float cy = Screen.height * 0.5f;
        float thin = Mathf.Max(1f, Screen.height / 540f);
        float post = thin * 5f;
        GUI.DrawTexture(new Rect(circle.xMin, cy - thin * 0.5f, size * 0.5f - post * 2f, thin), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx + post * 2f, cy - thin * 0.5f, size * 0.5f - post * 2f, thin), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - thin * 0.5f, circle.yMin, thin, size * 0.5f - post * 2f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(cx - post * 0.5f, cy, post, size * 0.5f), Texture2D.whiteTexture);
        GUI.color = previous;
    }

    // Transparent inside a circle, black outside it, darkening towards the edge.
    private static Texture2D Ring()
    {
        if (ring != null)
        {
            return ring;
        }

        const int size = 512;
        ring = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        float half = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float alpha = Mathf.Max(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.97f, 1f, d)),
                    0.45f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.7f, 0.97f, d)));
                pixels[y * size + x] = new Color32(0, 0, 0, (byte)(alpha * 255f));
            }
        }

        ring.SetPixels32(pixels);
        ring.Apply();
        return ring;
    }
}
