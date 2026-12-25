using UnityEngine;

// The gas mask on a soldier's face, for the others to see: on when `worn` says
// so. Once whoever it asks is gone (his body is left behind) it stays as it is.
public class WornMask : MonoBehaviour
{
    public GameObject mask;
    public GameObject face;     // his nose would come through it
    public GameObject cloth;    // an elite's, with his goggles: in the mask's way
    public GameObject visor;    // hangs from his helmet before his eyes, the same
    public bool eyesFree;       // it leaves his eyes to be seen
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

    // Another one in its place, which stands on his face now.
    public void PutInstead(Transform other)
    {
        Transform old = mask.transform;
        Vector3 at = old.localPosition;
        Quaternion turn = old.localRotation;
        old.SetLocalPositionAndRotation(homePosition, homeRotation);
        other.SetParent(old, true);
        old.SetLocalPositionAndRotation(at, turn);
    }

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

    // What is under it, or in its way, goes and comes back with it.
    public void Settle()
    {
        if (mask == null)
        {
            return;
        }

        bool bare = !mask.activeSelf || (mask.transform.localPosition - homePosition).sqrMagnitude > 0.0004f;

        if (cloth != null && cloth.activeSelf != bare)
        {
            cloth.SetActive(bare);
        }

        if (visor != null && visor.activeSelf != bare)
        {
            visor.SetActive(bare);
        }

        bool seen = bare && (cloth == null || eyesFree);

        if (face != null && face.activeSelf != seen)
        {
            face.SetActive(seen);
        }
    }

    private void LateUpdate()
    {
        Settle();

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
