using System.Collections.Generic;
using UnityEngine;

// A ladder that can be climbed: one that was built (on its model, which leans),
// or one of the map's own. In its own axes it runs up along y, is wide along x
// and leans towards +z, so a man is on it from the -z side. The climbing itself
// is PlayerController's (PlayerController.Ladder.cs), which asks here instead of
// waiting for trigger messages; so does the server's check on flying.
public class LadderClimbZone : MonoBehaviour
{
    private static readonly List<LadderClimbZone> all = new List<LadderClimbZone>();

    private Bounds shape = new Bounds(new Vector3(0f, 1.25f, 0f), new Vector3(0.7f, 2.5f, 0.1f));
    private FortificationStructure structure;
    private Collider[] solids;

    public float Length => shape.max.y;

    // Level, from the climber to the ladder.
    public Vector3 Ahead
    {
        get
        {
            Vector3 way = transform.forward;
            way.y = 0f;
            return way.normalized;
        }
    }

    public bool Usable => structure == null || structure.complete;

    public Collider[] Solids => solids ??= GetComponentsInChildren<Collider>(true);

    public void Measured(Bounds model)
    {
        shape = model;
    }

    private void OnEnable()
    {
        structure = GetComponentInParent<FortificationStructure>();
        all.Add(this);
    }

    private void OnDisable()
    {
        all.Remove(this);
    }

    // Feet in the ladder's axes: across, along, off it.
    public Vector3 Local(Vector3 feet) => transform.InverseTransformPoint(feet);

    private bool Reaches(Vector3 feet, float more, out float off)
    {
        Vector3 at = Local(feet);
        off = Mathf.Abs(at.z) + Mathf.Abs(at.x - shape.center.x);
        return Usable && at.y > -0.5f - more && at.y < Length + 0.2f + more
            && Mathf.Abs(at.x - shape.center.x) < shape.extents.x + BuildRules.LadderReachAcross + more
            && Mathf.Abs(at.z) < BuildRules.LadderReachOff + more;
    }

    // The one his feet are at, if any.
    public static LadderClimbZone At(Vector3 feet)
    {
        LadderClimbZone best = null;
        float nearest = float.MaxValue;

        foreach (LadderClimbZone ladder in all)
        {
            if ((ladder.transform.position - feet).sqrMagnitude < 25f && ladder.Reaches(feet, 0f, out float off) && off < nearest)
            {
                nearest = off;
                best = ladder;
            }
        }

        return best;
    }

    // Near enough one to be on it, as far as the server can tell with the lag.
    public static bool Near(Vector3 feet)
    {
        foreach (LadderClimbZone ladder in all)
        {
            if ((ladder.transform.position - feet).sqrMagnitude < 36f && ladder.Reaches(feet, 0.6f, out _))
            {
                return true;
            }
        }

        return false;
    }

    // The ladders that lean in the map's trenches.
    public static void AddToTheMapsOwn()
    {
        foreach (LODGroup prop in FindObjectsByType<LODGroup>())
        {
            if (prop.name.StartsWith("Prop_Ladder") && prop.transform.up.y > 0.7f && prop.GetComponentInParent<LadderClimbZone>() == null
                && prop.GetComponentInParent<FortificationStructure>() == null)
            {
                prop.gameObject.AddComponent<LadderClimbZone>();
            }
        }
    }
}
