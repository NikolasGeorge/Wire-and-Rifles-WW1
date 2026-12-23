using UnityEngine;

// Bullet strikes by surface (Resources/ImpactEffects, filled by Tools > Wire
// and Warfare > Set Up Gun Sounds and Impacts). Players' weapons and the
// garrison both use it. Each client works the surface out from what stands
// at the strike, so nothing extra is sent.
public class ImpactEffects : ScriptableObject
{
    [System.Serializable]
    public class Effect
    {
        public ImpactSurface surface;
        public GameObject prefab;

        [Tooltip("Paint the particles this colour instead of the effect's own (keeps its fading).")]
        public bool recolour;
        public Color colour = Color.white;
    }

    public Effect[] effects = new Effect[0];

    private static ImpactEffects cached;
    private static readonly RaycastHit[] probeHits = new RaycastHit[12];
    private const int MaxParents = 8;

    public static ImpactEffects Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<ImpactEffects>("ImpactEffects");
        }

        return cached;
    }

    public Effect Get(ImpactSurface surface)
    {
        foreach (Effect effect in effects)
        {
            if (effect != null && effect.surface == surface && effect.prefab != null)
            {
                return effect;
            }
        }

        return null;
    }

    // struck: what was hit, when the caller knows; otherwise it is looked up
    // at the point. nothingThere: the surface when nothing is there any more
    // (a man who has moved on since the shot). fallback: used without a
    // set-up effect.
    public static void Play(Vector3 point, Vector3 normal, Collider struck, ImpactSurface nothingThere,
        GameObject fallback, float lifetime)
    {
        if (normal.sqrMagnitude < 0.001f)
        {
            normal = Vector3.up;
        }

        // An arm or a leg has no collider to find.
        bool limb = struck == null && SoldierHitboxes.At(point);

        if (struck == null && !limb)
        {
            struck = ColliderAt(point, normal);
        }

        ImpactEffects library = Load();
        ImpactSurface surface = limb ? ImpactSurface.Flesh : struck != null ? SurfaceOf(struck) : nothingThere;
        Effect effect = library != null ? library.Get(surface) : null;

        if (surface == ImpactSurface.Flesh)
        {
            BloodSpray.Show(point, -normal);
        }

        GameObject prefab = effect != null ? effect.prefab : fallback;

        if (prefab == null)
        {
            return;
        }

        GameObject impact = Instantiate(prefab, point + normal * 0.01f, Quaternion.LookRotation(normal));
        Paint(impact, effect);

        foreach (ParticleSystem particles in impact.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            particles.Clear();
            particles.Play();
        }

        Destroy(impact, lifetime);
    }

    public static void Paint(GameObject impact, Effect effect)
    {
        if (effect == null || !effect.recolour)
        {
            return;
        }

        foreach (ParticleSystem particles in impact.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = particles.main;
            Color colour = effect.colour;
            colour.a *= main.startColor.color.a;
            main.startColor = colour;
        }
    }

    public static ImpactSurface SurfaceOf(Collider collider)
    {
        if (collider is TerrainCollider)
        {
            return ImpactSurface.Dirt;
        }

        if (collider is CharacterController
            || collider.GetComponentInParent<PlayerNetworkHealth>() != null
            || collider.GetComponentInParent<GarrisonBody>() != null
            || collider.GetComponentInParent<HealthComponent>() != null)
        {
            return ImpactSurface.Flesh;
        }

        // The piece's own name, else what it is part of.
        Transform part = collider.transform;

        for (int i = 0; i < MaxParents && part != null; i++, part = part.parent)
        {
            if (SurfaceRules.TryFromName(part.name, out ImpactSurface surface))
            {
                return surface;
            }
        }

        return ImpactSurface.Stone;
    }

    // The nearest solid thing just under the strike.
    private static Collider ColliderAt(Vector3 point, Vector3 normal)
    {
        int count = Physics.RaycastNonAlloc(point + normal * 0.15f, -normal, probeHits, 0.4f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Collider nearest = null;
        float distance = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            if (probeHits[i].distance < distance)
            {
                distance = probeHits[i].distance;
                nearest = probeHits[i].collider;
            }
        }

        return nearest;
    }
}
