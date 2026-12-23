using UnityEngine;

// The gas mask on a soldier's face, for the others to see: on when `worn` says
// so. Once whoever it asks is gone (his body is left behind) it stays as it is.
public class WornMask : MonoBehaviour
{
    public GameObject mask;
    public GameObject face;     // his nose would come through it
    public Object wearer;
    public System.Func<bool> worn;

    private Vector3 homePosition;
    private Quaternion homeRotation;
    private bool home;
    private int heldUntil = -1;

    // On his face, as SoldierKit has fitted it.
    public void Fitted()
    {
        homePosition = mask.transform.localPosition;
        homeRotation = mask.transform.localRotation;
        home = true;
    }

    public Vector3 FacePosition => mask.transform.parent.TransformPoint(homePosition);
    public Quaternion FaceRotation => mask.transform.parent.rotation * homeRotation;

    // While he puts it on or takes it off his animation says where it is, frame
    // by frame (SoldierAnimationDriver).
    public void Show(bool shown, Vector3 position, Quaternion rotation)
    {
        heldUntil = Time.frameCount + 1;

        if (mask.activeSelf != shown)
        {
            mask.SetActive(shown);
        }

        mask.transform.SetPositionAndRotation(position, rotation);
    }

    private void LateUpdate()
    {
        if (face != null && mask != null)
        {
            bool bare = !mask.activeSelf || (mask.transform.localPosition - homePosition).sqrMagnitude > 0.0004f;

            if (face.activeSelf != bare)
            {
                face.SetActive(bare);
            }
        }

        if (mask == null || wearer == null || worn == null || Time.frameCount <= heldUntil)
        {
            return;
        }

        if (home && heldUntil >= 0)
        {
            heldUntil = -1;
            mask.transform.SetLocalPositionAndRotation(homePosition, homeRotation);
        }

        bool on = worn();

        if (mask.activeSelf != on)
        {
            mask.SetActive(on);
        }
    }
}
