using System.Collections.Generic;
using UnityEngine;

// The fire of one incendiary, or what a flamethrower leaves on the ground (FlameRules): where it has crept to by now (CloudFlow): over the
// floor and round corners, not through walls. Kept by the server, who burns
// whoever stands in it, and by every client, who draws it (FireCreepFx); a host
// has it once.
public sealed class FireField
{
    private static readonly List<FireField> fields = new List<FireField>();

    public readonly Vector3 Centre;
    public readonly float Start;
    public readonly CloudFlow Flow;
    public readonly int Seed;
    public readonly float Seconds; // it burns
    public readonly Team Whose;

    private FireField(Vector3 centre, float radius, float seconds, Team whose)
    {
        Centre = centre;
        Start = Time.time;
        Seconds = seconds;
        Whose = whose;
        Seed = Mathf.RoundToInt(centre.x * 100f) * 73856093 ^ Mathf.RoundToInt(centre.z * 100f) * 19349663;
        Flow = new CloudFlow(CloudGround.Here, FireRules.Flow(radius), Seed);

        // Burst in the air it comes down first.
        Flow.Let(centre.x, CloudGround.FloorUnder(centre + Vector3.up * 0.3f), centre.z, 0f);
        Flow.Finish();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearAll()
    {
        fields.Clear();
    }

    public static FireField Add(Vector3 centre, float radius, float seconds, Team whose)
    {
        fields.RemoveAll(old => Time.time > old.Start + 60f);
        FireField field = fields.Find(old => Time.time - old.Start < 1f && (old.Centre - centre).sqrMagnitude < 0.01f);

        if (field == null)
        {
            field = new FireField(centre, radius, seconds, whose);
            fields.Add(field);
        }

        return field;
    }

    // Whether any of them burns there now.
    public static bool At(Vector3 feet, float maxHeight)
    {
        foreach (FireField field in fields)
        {
            if (Time.time - field.Start < field.Seconds && field.Burns(feet, maxHeight))
            {
                return true;
            }
        }

        return false;
    }

    // Metres to the middle of the nearest of that side's that goes on for so long yet.
    public static float NearestFresh(Vector3 at, float left, Team whose)
    {
        float nearest = float.MaxValue;

        foreach (FireField field in fields)
        {
            if (field.Whose == whose && field.Start + field.Seconds - Time.time > left)
            {
                nearest = Mathf.Min(nearest, Vector3.Distance(field.Centre, at));
            }
        }

        return nearest;
    }

    // Whether a man with his feet there stands in it.
    public bool Burns(Vector3 feet, float maxHeight)
    {
        return Flow.TryReach(feet.x, feet.y, feet.z, out FlowCell cell) && Time.time - Start >= cell.At && Mathf.Abs(feet.y - cell.Floor) <= maxHeight;
    }
}
