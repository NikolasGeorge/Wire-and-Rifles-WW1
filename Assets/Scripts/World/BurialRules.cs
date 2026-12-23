using System;

// How the mud takes a dead man: a jerk down, a pause, and again, until he is
// gone and the mud over him settles the same way. Pure for unit tests.
public static class BurialRules
{
    public const int Steps = 5;
    public const float StepSeconds = 1.5f;  // from one to the next
    public const float MoveSeconds = 0.4f;  // of which he moves
    public const float StepMetres = 0.13f;

    // The mud heaped over him goes down again in fewer.
    public const int MudSteps = 3;

    public const float Seconds = Steps * StepSeconds;
    public const float AllSeconds = Seconds + MudSteps * StepSeconds;

    // Steps he has been pulled down so far, the last one perhaps only partly.
    public static float Taken(float seconds)
    {
        if (seconds <= 0f)
        {
            return 0f;
        }

        int step = (int)(seconds / StepSeconds);
        return step >= Steps ? Steps : step + HeldActionRules.Ease((seconds - step * StepSeconds) / MoveSeconds);
    }

    public static float Depth(float seconds) => Taken(seconds) * StepMetres;

    // 0 = no mud over him, 1 = all of it: it comes up as he goes down.
    public static float Mud(float seconds)
    {
        if (seconds < Seconds)
        {
            return Taken(seconds) / Steps;
        }

        float after = seconds - Seconds;
        int step = (int)(after / StepSeconds);
        return step >= MudSteps ? 0f : 1f - (step + HeldActionRules.Ease((after - step * StepSeconds) / MoveSeconds)) / MudSteps;
    }

    // Which step this is, for what flies up as it begins. 0 before the first.
    public static int Step(float seconds) => seconds < 0f ? 0 : Math.Min(Steps, 1 + (int)(seconds / StepSeconds));
}
