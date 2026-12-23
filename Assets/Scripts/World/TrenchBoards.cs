using System.Collections.Generic;
using UnityEngine;

// The boards of a trench that belong to a map's scenery. Put on any piece that
// stands for one, whatever its name, its size or the map: a player's trench wall
// goes in its place, ladders and fire steps lock on to it, and the ground it
// stands in is not dug away. Its pivot is its foot; it needs a collider.
public class TrenchBoards : MonoBehaviour
{
    public static readonly List<TrenchBoards> All = new List<TrenchBoards>();

    private Bounds shape;
    private bool measured;

    // Its size in metres, as it stands, in its own axes.
    private Bounds Shape
    {
        get
        {
            if (!measured)
            {
                measured = true;
                shape = FortificationManager.SizeOf(transform);
            }

            return shape;
        }
    }

    private bool LongInZ => Shape.size.z > Shape.size.x;

    // The middle of its foot.
    public Vector3 Foot => transform.position + Quaternion.Euler(0f, transform.eulerAngles.y, 0f) * new Vector3(Shape.center.x, Shape.min.y, Shape.center.z);

    // Turned so that x runs along it.
    public float Yaw => transform.eulerAngles.y + (LongInZ ? 90f : 0f);

    // Half its length, height and thickness.
    public Vector3 Half => LongInZ ? new Vector3(Shape.extents.z, Shape.extents.y, Shape.extents.x) : Shape.extents;

    private void OnEnable() => All.Add(this);

    private void OnDisable() => All.Remove(this);

    // Metres over the ground from a spot to the nearest bit of it.
    public float DistanceTo(Vector3 spot)
    {
        Vector3 local = Quaternion.Euler(0f, -Yaw, 0f) * (spot - Foot), half = Half;
        return BuildRules.DistanceToBox(local.x, 0f, local.z, -half.x, 0f, -half.z, half.x, 0f, half.z);
    }

    // Whether the ground here carries boards.
    public static bool StandAt(float x, float z, float within)
    {
        var spot = new Vector3(x, 0f, z);

        foreach (TrenchBoards boards in All)
        {
            if (Mathf.Abs(boards.transform.position.x - x) < 6f && Mathf.Abs(boards.transform.position.z - z) < 6f && boards.DistanceTo(spot) < within)
            {
                return true;
            }
        }

        return false;
    }
}
