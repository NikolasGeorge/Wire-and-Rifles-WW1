using UnityEngine;

// Scales IMGUI drawing to a 1080p-reference coordinate space so the
// prototype OnGUI screens render at the same proportions on every
// resolution. Call Begin() first in OnGUI, then lay out using Width/Height
// instead of Screen.width/Screen.height.
public static class GuiScale
{
    public const float ReferenceHeight = 1080f;

    public static float Factor => Mathf.Max(0.1f, Screen.height / ReferenceHeight);

    // Virtual screen size in reference coordinates.
    public static float Width => Screen.width / Factor;
    public static float Height => ReferenceHeight;

    public static void Begin()
    {
        GUI.matrix = Matrix4x4.Scale(new Vector3(Factor, Factor, 1f));
    }

    // A filled (or, with a border width, outlined) rounded rectangle.
    public static void RoundedBox(Rect rect, Color colour, float radius, float border = 0f)
    {
        if (rect.width <= 0f || rect.height <= 0f)
        {
            return;
        }

        radius = Mathf.Min(radius, rect.width * 0.5f, rect.height * 0.5f);
        GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, colour, border, radius);
    }
}
