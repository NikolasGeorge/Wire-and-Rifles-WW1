using System;

// Which soldiers a camera may see, so that the others need not be posed (SoldierAnimationDriver.
// Sight.cs). Generous: near ones always (their shadows, a blade), and well past the edge of the
// picture, for whoever turns round quickly.
public static class SightRules
{
    public const float Always = 20f;            // metres
    public const float PastTheEdge = 20f;       // degrees

    // The cosine of the widest angle from the middle of the view that still counts.
    public static float Cone(float fieldOfView, float aspect)
    {
        double up = Math.Tan(fieldOfView * Math.PI / 360.0);
        double corner = Math.Atan(up * Math.Sqrt(1.0 + aspect * aspect)) * 180.0 / Math.PI;
        return (float)Math.Cos(Math.Min(180.0, corner + PastTheEdge) * Math.PI / 180.0);
    }

    // From the eye to the man, and the way the eye looks (length 1).
    public static bool MaySee(float x, float y, float z, float lookX, float lookY, float lookZ, float cone)
    {
        float far = x * x + y * y + z * z;
        return far <= Always * Always || x * lookX + y * lookY + z * lookZ >= cone * (float)Math.Sqrt(far);
    }
}
