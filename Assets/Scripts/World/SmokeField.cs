using System.Collections.Generic;
using UnityEngine;

// The smoke of one grenade or shell: where it has got to by now (CloudFlow).
// Kept by the server, whose garrison shoots badly through it, and by every
// client, who draws it (SmokeCloud); a host has it once.
public sealed class SmokeField
{
    private static readonly List<SmokeField> fields = new List<SmokeField>();

    public readonly Vector3 Centre;
    public readonly SmokeSize Size;
    public readonly float Start;
    public readonly CloudFlow Flow;
    public readonly int Seed;

    private SmokeField(Vector3 centre, SmokeSize size)
    {
        Centre = centre;
        Size = size;
        Start = Time.time;

        // From where it lies, to the centimetre: the same for everyone.
        Seed = Mathf.RoundToInt(centre.x * 100f) * 73856093 ^ Mathf.RoundToInt(centre.z * 100f) * 19349663;
        Flow = new CloudFlow(CloudGround.Here, size.Flow, Seed);
        Flow.Let(centre.x, centre.y, centre.z, 0f);
        Flow.Finish();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void ClearAll()
    {
        fields.Clear();
    }

    public static SmokeField Add(Vector3 centre, SmokeSize size)
    {
        fields.RemoveAll(old => Time.time >= old.Start + old.Size.Seconds);

        // The server's and the client's of a host are the same.
        SmokeField field = fields.Find(old => old.Size == size && Time.time - old.Start < 1f && (old.Centre - centre).sqrMagnitude < 0.01f);

        if (field == null)
        {
            field = new SmokeField(centre, size);
            fields.Add(field);
        }

        return field;
    }

    public static bool Crosses(Vector3 from, Vector3 to)
    {
        foreach (SmokeField field in fields)
        {
            float age = Time.time - field.Start;

            if (age < field.Size.Seconds && field.Flow.Crosses(from.x, from.y, from.z, to.x, to.y, to.z, age))
            {
                return true;
            }
        }

        return false;
    }
}
