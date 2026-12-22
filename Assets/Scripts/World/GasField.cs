using System.Collections.Generic;
using UnityEngine;

// The gas of one gas barrage: where it lies and how thick it is by now
// (GasRules). Kept by the server for the damage and by every client for the
// warning and the masks; a host has it once.
public sealed class GasField
{
    private static readonly List<GasField> fields = new List<GasField>();

    public readonly int Seed;
    public readonly StrikeType Type;
    public readonly Vector3 Mark;
    public readonly Vector3 Ahead;
    public readonly float Start;

    private GasField(StrikeType type, Vector3 mark, Vector3 ahead, int seed, float start)
    {
        Type = type;
        Mark = mark;
        Ahead = ahead;
        Seed = seed;
        Start = start;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearAll()
    {
        fields.Clear();
    }

    public static GasField Add(StrikeType type, Vector3 mark, Vector3 ahead, int seed, float start)
    {
        fields.RemoveAll(old => Time.time > old.Start + GasRules.Seconds);
        GasField field = fields.Find(old => old.Seed == seed);

        if (field == null)
        {
            field = new GasField(type, mark, ahead, seed, start);
            fields.Add(field);
        }

        return field;
    }

    // 0 (none) to 1 for a man standing there.
    public float ThicknessAt(Vector3 feet)
    {
        Vector3 off = feet - Mark;

        if (Time.time < Start || Mathf.Abs(off.y) > GasRules.Height)
        {
            return 0f;
        }

        Vector3 right = new Vector3(Ahead.z, 0f, -Ahead.x);
        return GasRules.Thickness(Time.time - Start, StrikeRules.DistanceTo(Type, Vector3.Dot(off, right), Vector3.Dot(off, Ahead)));
    }

    public static float At(Vector3 feet)
    {
        float most = 0f;

        foreach (GasField field in fields)
        {
            most = Mathf.Max(most, field.ThicknessAt(feet));
        }

        return most;
    }
}
