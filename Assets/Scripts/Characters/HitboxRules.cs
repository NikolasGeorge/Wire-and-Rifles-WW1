using System;
using Vec = System.Numerics.Vector3;

// Where a man is struck. None = ask the collider's own zone (his head). Head = what an elite wears on it.
public enum BodyPart : byte { None, Chest, Belly, Limb, Head }

// The arithmetic of a bullet and a limb (SoldierHitboxes). No Unity dependency, so
// the test project compiles this file directly.
public static class HitboxRules
{
    // Of what a bolt action's round does to the body; other guns: WeaponProfiles.LimbShare.
    public const float LimbDamage = 0.75f;

    // His trunk's hitbox, metres above its middle: the chest is the upper two fifths of it (as in
    // Battlefield 1), the belly the rest.
    public const float ChestFrom = 0.06f;

    // How far a ray (way: length 1) goes until it strikes a capsule from a to b; 0
    // when it starts inside.
    public static bool RayCapsule(Vec from, Vec way, Vec a, Vec b, float radius, out float distance)
    {
        distance = 0f;

        if (ToSegment(from, a, b, out _) <= radius)
        {
            return true;
        }

        // Reckoned from close by: at 700 m a float has no centimetres left.
        float ahead = Math.Max(0f, Vec.Dot(way, a - from) - (b - a).Length() - radius - 1f);
        from += way * ahead;

        Vec along = b - a, off = from - a;
        float length = Vec.Dot(along, along), slope = Vec.Dot(along, way), foot = Vec.Dot(along, off);
        float square = length - slope * slope;
        float best = float.MaxValue;

        if (square > 1e-6f * length)
        {
            float half = length * Vec.Dot(way, off) - foot * slope;
            float rest = length * Vec.Dot(off, off) - foot * foot - radius * radius * length;
            float root = half * half - square * rest;

            if (root < 0f)
            {
                return false;
            }

            float at = (-half - (float)Math.Sqrt(root)) / square;
            float share = foot + at * slope;

            if (at >= 0f && share >= 0f && share <= length)
            {
                best = at;
            }
        }

        best = Math.Min(best, Math.Min(Ball(from, way, a, radius), Ball(from, way, b, radius)));
        distance = ahead + best;
        return best < float.MaxValue;
    }

    // From either side.
    public static bool RayTriangle(Vec from, Vec way, Vec a, Vec b, Vec c, out float distance)
    {
        distance = 0f;
        Vec ab = b - a, ac = c - a, cross = Vec.Cross(way, ac);
        float flat = Vec.Dot(ab, cross);

        if (Math.Abs(flat) < 1e-12f)
        {
            return false;
        }

        Vec off = from - a;
        float u = Vec.Dot(off, cross) / flat;

        if (u < 0f || u > 1f)
        {
            return false;
        }

        Vec other = Vec.Cross(off, ab);
        float v = Vec.Dot(way, other) / flat;

        if (v < 0f || u + v > 1f)
        {
            return false;
        }

        distance = Vec.Dot(ac, other) / flat;
        return distance >= 0f;
    }

    private static float Ball(Vec from, Vec way, Vec middle, float radius)
    {
        Vec off = from - middle;
        float half = Vec.Dot(way, off);
        float root = half * half - Vec.Dot(off, off) + radius * radius;
        float at = root >= 0f ? -half - (float)Math.Sqrt(root) : -1f;
        return at >= 0f ? at : float.MaxValue;
    }

    // How far a point is from the line between a and b, and where on it is nearest.
    public static float ToSegment(Vec point, Vec a, Vec b, out Vec nearest)
    {
        Vec along = b - a;
        float length = Vec.Dot(along, along);
        float share = length > 1e-9f ? Math.Min(1f, Math.Max(0f, Vec.Dot(point - a, along) / length)) : 0f;
        nearest = a + along * share;
        return (point - nearest).Length();
    }
}
