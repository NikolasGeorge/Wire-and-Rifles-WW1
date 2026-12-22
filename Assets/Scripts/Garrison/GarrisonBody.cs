using UnityEngine;

// On a garrison soldier's rig (GarrisonSoldierView): tells a weapon that
// struck one of its hitboxes which post it hit. The soldiers are plain local
// objects, not NetworkObjects; hits go to GarrisonManager by post index.
public class GarrisonBody : MonoBehaviour
{
    public int PostIndex { get; set; } = -1;
}
