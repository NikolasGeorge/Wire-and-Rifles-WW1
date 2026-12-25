using UnityEngine;

// A sign for each class, in one colour (white; tint it with GUI.color): a chevron, three
// cartridges, a cross, a telescopic sight, a wrench and a star (after the user's pictures). On
// the class cards and over spotted men. Drawn from distances, so sharp at any size. Batch SoldierAnimationSetup.PicturesFromCommandLine
// puts all six in Builds/soldier-shots/class-icons.png.
public static class ClassIcons
{
    private const int Size = 128;
    private static readonly Texture2D[] made = new Texture2D[6];

    public static Texture2D Get(PlayerClass playerClass)
    {
        int index = Mathf.Clamp((int)playerClass, 0, made.Length - 1);
        return made[index] != null ? made[index] : made[index] = Make(playerClass);
    }

    private static Texture2D Make(PlayerClass playerClass)
    {
        var picture = new Texture2D(Size, Size, TextureFormat.RGBA32, true) { name = "ClassIcon_" + playerClass, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
        var pixels = new Color32[Size * Size];

        for (int y = 0; y < Size; y++)
        for (int x = 0; x < Size; x++)
        {
            var p = new Vector2((x + 0.5f) / Size * 2f - 1f, (y + 0.5f) / Size * 2f - 1f) * 1.04f;
            float cover = Mathf.Clamp01(0.5f - Shape(playerClass, p) * Size * 0.5f);
            pixels[y * Size + x] = new Color32(255, 255, 255, (byte)(cover * 255f));
        }

        picture.SetPixels32(pixels);
        picture.Apply(true, true);
        return picture;
    }

    // ---- For the marks over spotted men (SpotMarks) ----

    // All six side by side, each cell its half width times Room to have space for an outline;
    // alpha = how deep inside the shape, EdgeAt(0) at its edge.
    public const int Count = 6;
    public const float Room = 1.3f;
    private const int Cell = 96;
    private const float Steep = 1.1f;
    private static Texture2D distances;

    // So far outside its edge.
    public static float EdgeAt(float outside) => 0.5f - outside * Steep;

    public static Texture2D Distances()
    {
        if (distances != null) return distances;
        distances = new Texture2D(Cell * Count, Cell, TextureFormat.RGBA32, false) { name = "ClassIcons", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[Cell * Count * Cell];

        for (int one = 0; one < Count; one++)
        for (int y = 0; y < Cell; y++)
        for (int x = 0; x < Cell; x++)
        {
            var p = new Vector2((x + 0.5f) / Cell * 2f - 1f, (y + 0.5f) / Cell * 2f - 1f) * Room;
            pixels[y * Cell * Count + one * Cell + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(EdgeAt(Shape((PlayerClass)one, p))) * 255f));
        }

        distances.SetPixels32(pixels);
        distances.Apply(false, true);
        return distances;
    }

    // How far from its edge, less than 0 inside. After pictures the user sent; the star is
    // his wish too.
    private static float Shape(PlayerClass playerClass, Vector2 p)
    {
        switch (playerClass)
        {
            case PlayerClass.Assault: return Outline(p, Chevron);
            case PlayerClass.Support: return Mathf.Min(Cartridge(p - new Vector2(0f, -0.95f)), Cartridge(new Vector2(Mathf.Abs(p.x) - 0.56f, p.y + 0.95f)));
            case PlayerClass.Medic: return Mathf.Min(Box(p, 0.29f, 0.92f), Box(p, 0.92f, 0.29f));
            case PlayerClass.Scout: return Scope(p);
            case PlayerClass.Engineer: return Wrench(Turn(p, -45f));
            default: return Outline(p, Star);
        }
    }

    private static readonly Vector2[] Chevron =
    {
        new Vector2(0f, 0.98f), new Vector2(0.98f, -0.92f), new Vector2(0.4f, -0.79f), new Vector2(0f, 0f), new Vector2(-0.4f, -0.79f), new Vector2(-0.98f, -0.92f)
    };

    private static readonly Vector2[] Star = Pointed();

    private static Vector2[] Pointed()
    {
        var corners = new Vector2[10];

        for (int i = 0; i < corners.Length; i++)
        {
            float a = i * Mathf.PI / 5f, r = i % 2 == 0 ? 1.03f : 0.44f;
            corners[i] = new Vector2(Mathf.Sin(a) * r, Mathf.Cos(a) * r - 0.07f);
        }

        return corners;
    }

    private static readonly Vector2[] Round =
    {
        new Vector2(-0.21f, 0f), new Vector2(-0.21f, 1.08f), new Vector2(-0.135f, 1.2f), new Vector2(-0.125f, 1.56f), new Vector2(-0.075f, 1.76f), new Vector2(0f, 1.92f),
        new Vector2(0.075f, 1.76f), new Vector2(0.125f, 1.56f), new Vector2(0.135f, 1.2f), new Vector2(0.21f, 1.08f), new Vector2(0.21f, 0f)
    };

    private static float Cartridge(Vector2 p) => Outline(p, Round);

    // A ring, a bar across it and a thin post up to the middle.
    private static float Scope(Vector2 p)
    {
        float ring = Mathf.Abs(p.magnitude - 0.83f) - 0.13f;
        return Mathf.Min(ring, Mathf.Min(Box(p, 0.8f, 0.085f), Box(p - new Vector2(0f, -0.4f), 0.055f, 0.4f)));
    }

    // Upright, its jaw on top; turned so that it lies across.
    private static readonly Vector2[] Jaw =
    {
        new Vector2(-0.235f, 1.6f), new Vector2(-0.235f, 0.5f), new Vector2(0f, 0.33f), new Vector2(0.235f, 0.5f), new Vector2(0.235f, 1.6f)
    };

    private static float Wrench(Vector2 p)
    {
        Vector2 head = p - new Vector2(0f, 0.52f);
        float whole = Blend(head.magnitude - 0.62f, Box(p - new Vector2(0f, -0.56f), 0.25f, 0.62f), 0.16f);
        return Mathf.Max(whole, -Outline(p, Jaw));
    }

    // Two shapes that run into each other in a curve.
    private static float Blend(float a, float b, float soft)
    {
        float h = Mathf.Max(soft - Mathf.Abs(a - b), 0f) / soft;
        return Mathf.Min(a, b) - h * h * soft * 0.25f;
    }

    // ---- Distances ----

    private static Vector2 Turn(Vector2 p, float degrees)
    {
        float s = Mathf.Sin(degrees * Mathf.Deg2Rad), c = Mathf.Cos(degrees * Mathf.Deg2Rad);
        return new Vector2(c * p.x - s * p.y, s * p.x + c * p.y);
    }

    private static float Line(Vector2 p, Vector2 a, Vector2 b, float thickA, float thickB)
    {
        float along = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        return (p - Vector2.Lerp(a, b, along)).magnitude - Mathf.Lerp(thickA, thickB, along);
    }

    private static float Box(Vector2 p, float halfWide, float halfHigh)
    {
        float x = Mathf.Abs(p.x) - halfWide, y = Mathf.Abs(p.y) - halfHigh;
        return new Vector2(Mathf.Max(x, 0f), Mathf.Max(y, 0f)).magnitude + Mathf.Min(Mathf.Max(x, y), 0f);
    }

    private static float Outline(Vector2 p, Vector2[] corners)
    {
        float nearest = float.MaxValue;
        bool inside = false;

        for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
        {
            nearest = Mathf.Min(nearest, Line(p, corners[i], corners[j], 0f, 0f));

            if (corners[i].y > p.y != corners[j].y > p.y
                && p.x < (corners[j].x - corners[i].x) * (p.y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
            {
                inside = !inside;
            }
        }

        return inside ? -nearest : nearest;
    }
}
