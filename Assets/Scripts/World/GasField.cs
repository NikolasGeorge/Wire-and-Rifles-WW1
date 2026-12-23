using System.Collections.Generic;
using UnityEngine;

// The gas of one gas barrage: where it has spread to (CloudFlow) and how thick
// it is there by now (GasRules). Kept by the server for the damage and by every client for the
// warning and the masks; a host has it once.
public sealed class GasField
{
    private static readonly List<GasField> fields = new List<GasField>();

    public readonly int Seed;
    public readonly StrikeType Type;
    public readonly Vector3 Mark;
    public readonly Vector3 Ahead;
    public readonly float Start;
    public readonly CloudFlow Flow;

    private GasField(StrikeType type, Vector3 mark, Vector3 ahead, int seed, float start)
    {
        Type = type;
        Mark = mark;
        Ahead = ahead;
        Seed = seed;
        Start = start;
        Flow = new CloudFlow(CloudGround.Here, GasRules.Flow, seed);

        foreach (StrikeShell shell in StrikeRules.Plan(type, seed))
        {
            Vector3 at = FortificationManager.StrikeSpot(mark, ahead, shell.X, shell.Z);
            Flow.Let(at.x, ShellBarrage.SurfaceY(at), at.z, shell.Time);
        }

        CloudGround.Run(Flow);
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
        if (Time.time < Start || !Flow.TryReach(feet.x, feet.y, feet.z, out FlowCell cell) || feet.y > cell.Floor + GasRules.Height)
        {
            return 0f;
        }

        return GasRules.Thickness(Time.time - Start, cell.At, cell.Share);
    }

    // Whether a shot from one spot to the other goes into it, out of it or through it.
    public static bool Crosses(Vector3 from, Vector3 to)
    {
        foreach (GasField field in fields)
        {
            float since = Time.time - field.Start;

            if (since < GasRules.Seconds - GasRules.ThinSeconds * 0.5f && field.Flow.Crosses(from.x, from.y, from.z, to.x, to.y, to.z, since))
            {
                return true;
            }
        }

        return false;
    }

    // Lying so near to there, or about to: time for a mask.
    public static bool Near(Vector3 at, float metres)
    {
        foreach (GasField field in fields)
        {
            float since = Time.time - field.Start;

            if (since < GasRules.Seconds && field.Flow.Near(at.x, at.z, metres, since + GasRules.WarnSeconds))
            {
                return true;
            }
        }

        return false;
    }

    // Those still lying there (or about to), for a player who joins now.
    public static IEnumerable<GasField> Lying()
    {
        foreach (GasField field in fields)
        {
            if (Time.time < field.Start + GasRules.Seconds)
            {
                yield return field;
            }
        }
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
