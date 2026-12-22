using TMPro;
using UnityEngine;

// Period type for the HUD, two free Google Fonts in Resources/Fonts:
// Stardos Stencil Bold (OFL) for headings, like the markings on a crate, and
// Special Elite (Apache 2.0), a worn typewriter face, for telegrams and field
// notes. IMGUI styles take the Font; TMP text takes the SDF asset that
// Tools > Wire and Warfare > Set Up Fonts makes beside it. A missing font
// leaves the text as it was. The newspaper is set in Roman, the Times every
// Windows has.
public static class GuiFonts
{
    private static bool loaded;
    private static Font stencil;
    private static Font typewriter;
    private static Font roman;
    private static TMP_FontAsset stencilAsset;
    private static TMP_FontAsset typewriterAsset;

    public static Font Stencil { get { Load(); return stencil; } }
    public static Font Typewriter { get { Load(); return typewriter; } }
    public static Font Roman { get { Load(); return roman; } }

    // A heading in the stencil face. It is a bold cut already, so the style's
    // bold is dropped rather than faked on top.
    public static GUIStyle Heading(GUIStyle style)
    {
        return Apply(style, Stencil);
    }

    // Typed text. The typewriter face has no bold or italic cut either.
    public static GUIStyle Typed(GUIStyle style)
    {
        return Apply(style, Typewriter);
    }

    public static void Heading(TMP_Text text)
    {
        Load();
        Apply(text, stencilAsset);
    }

    public static void Typed(TMP_Text text)
    {
        Load();
        Apply(text, typewriterAsset);
    }

    private static GUIStyle Apply(GUIStyle style, Font font)
    {
        if (style != null && font != null)
        {
            style.font = font;
            style.fontStyle = FontStyle.Normal;
        }

        return style;
    }

    private static void Apply(TMP_Text text, TMP_FontAsset font)
    {
        if (text != null && font != null && text.font != font)
        {
            text.font = font;
            text.fontStyle &= ~(FontStyles.Bold | FontStyles.Italic);
        }
    }

    private static void Load()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        stencil = Resources.Load<Font>("Fonts/StardosStencil-Bold");
        typewriter = Resources.Load<Font>("Fonts/SpecialElite-Regular");
        roman = Font.CreateDynamicFontFromOSFont(new[] { "Times New Roman", "Georgia", "Liberation Serif" }, 32);
        stencilAsset = Resources.Load<TMP_FontAsset>("Fonts/StardosStencil-Bold SDF");
        typewriterAsset = Resources.Load<TMP_FontAsset>("Fonts/SpecialElite-Regular SDF");
    }
}
