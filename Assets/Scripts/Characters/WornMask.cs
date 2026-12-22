using UnityEngine;

// The gas mask on a soldier's face, for the others to see: on when `worn` says
// so. Once whoever it asks is gone (his body is left behind) it stays as it is.
public class WornMask : MonoBehaviour
{
    public GameObject mask;
    public Object wearer;
    public System.Func<bool> worn;

    private void LateUpdate()
    {
        if (mask == null || wearer == null || worn == null)
        {
            return;
        }

        bool on = worn();

        if (mask.activeSelf != on)
        {
            mask.SetActive(on);
        }
    }
}
