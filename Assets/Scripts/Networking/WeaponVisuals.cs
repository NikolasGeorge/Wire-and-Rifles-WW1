using UnityEngine;

// Per-weapon first-person models. A weapon without an entry (or without a
// model) keeps the default rifle on the Player prefab (the Gewehr 98).
// Tools > Wire and Warfare > Set Up Weapon Models fills the list and
// measures each model (aim pose, muzzle, hip placement); a weapon that
// already has its model keeps the values tuned here. Tune the aim pose in
// game: hold Left Alt while aiming, then copy the readout into Aim Position.
public class WeaponVisuals : ScriptableObject
{
    [System.Serializable]
    public class PartMaterial
    {
        public string part;
        public Material material;
    }

    [System.Serializable]
    public class WeaponModel
    {
        public WeaponId weapon;
        public GameObject model;
        public float modelScale = 1f;

        [Tooltip("Model position under the weapon holder: lines it up with the default rifle at the hip.")]
        public Vector3 modelOffset;

        [Tooltip("Weapon holder local position while aiming: puts the sights on the screen centre.")]
        public Vector3 aimPosition;
        public Vector3 aimEuler;

        [Tooltip("Barrel tip in the model's own space; muzzle flash and tracers start here. Zero = the Player's MuzzlePoint.")]
        public Vector3 muzzle;

        [Tooltip("Child objects of the model to switch off, by name (rails, scope lenses, modern attachments).")]
        public string[] hiddenParts = new string[0];

        [Tooltip("Materials put on named parts and everything under them (a wooden stock, say).")]
        public PartMaterial[] partMaterials = new PartMaterial[0];

        [Tooltip("Fully aimed, hide the model and draw a scope view (ScopeView).")]
        public bool scopeOverlay;
    }

    public WeaponModel[] models = new WeaponModel[0];

    [Header("Shovel in hand (item slot 3), relative to the camera")]
    public GameObject shovel;
    public Vector3 shovelPosition = new Vector3(0.32f, -0.42f, 0.42f);
    public Vector3 shovelEuler = new Vector3(-40f, -12f, 90f);
    public float shovelScale = 1f;

    // Hidden parts off, part materials on.
    public static void Dress(GameObject model, WeaponModel entry)
    {
        foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
        {
            if (entry.hiddenParts != null && System.Array.IndexOf(entry.hiddenParts, part.name) >= 0)
            {
                part.gameObject.SetActive(false);
            }

            if (entry.partMaterials == null)
            {
                continue;
            }

            foreach (PartMaterial swap in entry.partMaterials)
            {
                if (swap == null || swap.material == null || swap.part != part.name)
                {
                    continue;
                }

                foreach (Renderer renderer in part.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] materials = renderer.sharedMaterials;

                    for (int i = 0; i < materials.Length; i++)
                    {
                        materials[i] = swap.material;
                    }

                    renderer.sharedMaterials = materials;
                }
            }
        }
    }

    private static WeaponVisuals cached;

    public static WeaponVisuals Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<WeaponVisuals>("WeaponVisuals");
        }

        return cached;
    }

    public WeaponModel Get(WeaponId weapon)
    {
        if (models == null)
        {
            return null;
        }

        foreach (WeaponModel entry in models)
        {
            if (entry != null && entry.weapon == weapon && entry.model != null)
            {
                return entry;
            }
        }

        return null;
    }

    public GameObject GetModel(WeaponId weapon)
    {
        WeaponModel entry = Get(weapon);
        return entry != null ? entry.model : null;
    }

    public float GetModelScale(WeaponId weapon)
    {
        WeaponModel entry = Get(weapon);
        return entry != null ? entry.modelScale : 1f;
    }

    public bool TryGetAimPose(WeaponId weapon, out Vector3 position, out Vector3 euler)
    {
        WeaponModel entry = Get(weapon);
        position = entry != null ? entry.aimPosition : Vector3.zero;
        euler = entry != null ? entry.aimEuler : Vector3.zero;
        return entry != null;
    }
}
