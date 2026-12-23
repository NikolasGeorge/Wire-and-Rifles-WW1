public enum BodyStance : byte { Standing, Crouched, Down }

// What a blast can see of a man is what it hurts (the user's rule). His outline in points as
// seen from the burst, each with its share of him: only his head over the edge of a hole is an
// eighth of the damage, head and shoulders a third. Pure, so it is unit-tested in Tests/.
public static class BodyExposure
{
    public readonly struct Point
    {
        public readonly float side, height, share;  // metres, standing

        public Point(float side, float height, float share)
        {
            this.side = side;
            this.height = height;
            this.share = share;
        }
    }

    public static readonly Point[] Points =
    {
        new Point(0f, 1.66f, 0.12f),                                    // head
        new Point(-0.2f, 1.42f, 0.1f), new Point(0.2f, 1.42f, 0.1f),    // shoulders
        new Point(0f, 1.25f, 0.18f), new Point(0f, 1.02f, 0.18f),       // chest, belly
        new Point(-0.15f, 0.86f, 0.06f), new Point(0.15f, 0.86f, 0.06f),
        new Point(-0.13f, 0.5f, 0.06f), new Point(0.13f, 0.5f, 0.06f),
        new Point(-0.13f, 0.15f, 0.04f), new Point(0.13f, 0.15f, 0.04f)
    };

    // Where a point of him is in this stance. Crouched he is 30% lower, as PlayerController
    // has it; down he lies flat, and wider.
    public static (float side, float height) At(Point point, BodyStance stance)
    {
        switch (stance)
        {
            case BodyStance.Crouched: return (point.side, point.height * 0.7f);
            case BodyStance.Down: return (point.side * 2.5f, 0.12f + point.height * 0.1f);
            default: return (point.side, point.height);
        }
    }
}
