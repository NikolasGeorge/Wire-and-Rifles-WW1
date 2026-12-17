using UnityEngine;

// Scope picture for weapons whose WeaponVisuals entry has Scope Overlay on.
// Once the camera has zoomed most of the way in, the rifle model is hidden
// and a round scope view with a post-and-crosshair reticle is drawn over
// the screen. Added to the player by PlayerNetworkSetup; only the owner
// ever aims, so other players' copies never show it.
public class ScopeView : MonoBehaviour
{
    public BoltActionRifle rifle;

    [Tooltip("Show the scope once the field of view is within this factor of the aim field of view.")]
    public float showBelowAimFovFactor = 1.4f;

    [Tooltip("Scope circle diameter as a share of the screen height.")]
    public float circleScreenHeight = 0.82f;

    private bool showing;
    private static Texture2D ring;

    private void LateUpdate()
    {
        bool show = ShouldShow();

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
    }

    private void OnDisable()
    {
        if (showing)
        {
            showing = false;
            SetModelActive(true);
        }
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

    private void OnGUI()
    {
        if (!showing || Event.current.type != EventType.Repaint)
        {
            return;
        }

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
