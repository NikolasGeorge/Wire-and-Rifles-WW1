using UnityEngine;

// A shovel, pickaxe or axe as something to strike with: which way it runs from
// the hand to the head, and how the blade lies. Measured once from the size of
// its meshes. First person and the soldier others see swing it alike.
public sealed class ToolShape
{
    public Vector3 shaft, broad, grip; // in the model's own space
    public float left;                 // the other hand, along the shaft from the grip (m)
    private bool edged;
    private float edge;                // which side the blade is on; 0 = both
    private bool flip;

    // From: hand to the head at the top and at the bottom of the blow.
    private static readonly Vector3 UpShaft = new Vector3(0.12f, 0.62f, -0.78f).normalized;

    public static ToolShape Of(Transform tool, WeaponVisuals.HandGrips grips, Vector3 hand, bool edged, bool sword = false)
    {
        // Ours: the grip at 0, the blade along +z, its edge at -y.
        if (sword)
        {
            return new ToolShape { shaft = Vector3.forward, broad = Vector3.up, grip = Vector3.zero, left = -0.17f, edged = true, edge = -1f };
        }

        var box = new Bounds();
        bool any = false;

        foreach (MeshFilter part in tool.GetComponentsInChildren<MeshFilter>(true))
        {
            if (part.sharedMesh == null)
            {
                continue;
            }

            Bounds b = part.sharedMesh.bounds;

            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                corner = tool.InverseTransformPoint(part.transform.TransformPoint(corner));

                if (any)
                {
                    box.Encapsulate(corner);
                }
                else
                {
                    box = new Bounds(corner, Vector3.zero);
                }

                any = true;
            }
        }

        Vector3 size = box.size;
        int along = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
        int a = (along + 1) % 3, c = (along + 2) % 3;
        int across = size[a] > size[c] ? a : c;
        bool fitted = grips != null && grips.valid;
        Vector3 grip = fitted ? grips.rightGrip : box.center;

        if (!fitted)
        {
            grip[along] = tool.InverseTransformPoint(hand)[along];
        }

        float ahead = box.max[along] - grip[along], behind = grip[along] - box.min[along];
        Vector3 shaft = Vector3.zero, broad = Vector3.zero;
        shaft[along] = ahead >= behind ? 1f : -1f;
        broad[across] = 1f;
        float lean = (box.center - grip)[across];

        return new ToolShape
        {
            shaft = shaft,
            broad = broad,
            grip = grip,
            left = Mathf.Min(ahead, behind) * Mathf.Abs(tool.lossyScale.x) > 0.2f ? -0.17f : 0.17f,
            edged = edged,
            edge = edged && Mathf.Abs(lean) > 0.12f * size[across] ? Mathf.Sign(lean) : 0f
        };
    }

    // Hands (from the neck or the eye) and shaft, down = 0 over the shoulder to
    // 1 landed, by way of over.
    public static void Arc(Vector3 up, Vector3 over, Vector3 landed, Vector3 landedShaft, float down, out Vector3 hands, out Vector3 shaft)
    {
        hands = Vector3.Lerp(Vector3.Lerp(up, over, down), Vector3.Lerp(over, landed, down), down);
        shaft = Vector3.Slerp(UpShaft, landedShaft.normalized, down);
    }

    // The tool turned so that it runs along the shaft: the flat of a shovel
    // leads, a pick or an axe comes down edge first. start: as the swing begins,
    // to pick the nearer way round for one that is the same on both sides.
    public Quaternion Turn(Vector3 along, Vector3 right, Quaternion now, bool start)
    {
        Vector3 leads = Vector3.Cross(right, along).normalized;
        Vector3 face = edged ? leads * (edge == 0f ? 1f : edge) : Vector3.ProjectOnPlane(right, along).normalized;
        Quaternion wanted = Quaternion.LookRotation(along, face) * Quaternion.Inverse(Quaternion.LookRotation(shaft, broad));

        if (edge != 0f)
        {
            return wanted;
        }

        Quaternion other = Quaternion.AngleAxis(180f, along) * wanted;

        if (start)
        {
            flip = Quaternion.Angle(other, now) < Quaternion.Angle(wanted, now);
        }

        return flip ? other : wanted;
    }

    // The left hand on the shaft behind (or ahead of) the right one, thumb
    // towards the head.
    public void LeftHand(Transform tool, Vector3 right, Vector3 forward, out Vector3 position, out Quaternion rotation)
    {
        Vector3 along = tool.rotation * shaft;
        Vector3 palm = Vector3.ProjectOnPlane(right + forward * 0.3f, along).normalized;
        rotation = Quaternion.LookRotation(palm, Vector3.Cross(palm, along));
        position = tool.position + tool.rotation * (grip * tool.lossyScale.x) + along * left - rotation * GunParts.LeftHold;
    }
}
