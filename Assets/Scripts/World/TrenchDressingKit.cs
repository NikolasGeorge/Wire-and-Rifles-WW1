using UnityEngine;

// The small scenes for finished trenches (TrenchDressing), made by Tools > Wire
// and Warfare > Set Up Trench Kit. Each stands with its back to a wall: the pivot
// at the wall's foot, x along it, z out from it.
[CreateAssetMenu(menuName = "Wire and Warfare/Trench Dressing")]
public class TrenchDressingKit : ScriptableObject
{
    [System.Serializable]
    public struct Scene
    {
        public GameObject prefab;
        [Tooltip("How far it stands out from the wall, metres.")]
        public float deep;
    }

    public Scene[] scenes = new Scene[0];

    public static TrenchDressingKit Load() => Resources.Load<TrenchDressingKit>("TrenchDressing");
}
