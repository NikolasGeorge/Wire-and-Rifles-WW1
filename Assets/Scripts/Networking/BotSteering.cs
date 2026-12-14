// Turning maths for BotClient, with no Unity dependency so the test project
// compiles this file directly.
public static class BotSteering
{
    // Signed shortest turn from one heading to another, in -180..180.
    public static float DeltaAngle(float fromDegrees, float toDegrees)
    {
        float delta = (toDegrees - fromDegrees) % 360f;

        if (delta > 180f)
        {
            delta -= 360f;
        }
        else if (delta < -180f)
        {
            delta += 360f;
        }

        return delta;
    }

    // Mouse movement that turns the view by angleDegrees, at most
    // maxDegrees this frame. PlayerController turns by delta * lookSpeed.
    public static float MouseDeltaForTurn(float angleDegrees, float lookSpeed, float maxDegrees)
    {
        if (lookSpeed <= 0f)
        {
            return 0f;
        }

        float limited = angleDegrees;

        if (limited > maxDegrees)
        {
            limited = maxDegrees;
        }
        else if (limited < -maxDegrees)
        {
            limited = -maxDegrees;
        }

        return limited / lookSpeed;
    }

    // Heading (degrees, 0 = +Z, clockwise) from a flat direction.
    public static float HeadingOf(float directionX, float directionZ)
    {
        return (float)(System.Math.Atan2(directionX, directionZ) * 180.0 / System.Math.PI);
    }
}
