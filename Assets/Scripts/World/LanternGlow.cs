using UnityEngine;

// A lantern's flame: the light breathes a little and now and then gutters.
// Visual only (nothing on a headless server or bot).
[RequireComponent(typeof(Light))]
public class LanternGlow : MonoBehaviour
{
    [Range(0f, 0.5f)] public float flicker = 0.12f;
    public float speed = 2.2f;

    private Light flame;
    private float baseIntensity;
    private float seed;

    private void Awake()
    {
        flame = GetComponent<Light>();
        baseIntensity = flame.intensity;
        seed = Random.Range(0f, 100f);

        if (FrontAmbience.Headless)
        {
            flame.enabled = false;
            enabled = false;
        }
    }

    private void Update()
    {
        float t = Time.time * speed + seed;
        float breathe = Mathf.PerlinNoise(t, seed) - 0.5f;
        float gutter = Mathf.PerlinNoise(t * 4.3f, seed + 17f) > 0.82f ? -0.5f : 0f;
        flame.intensity = baseIntensity * (1f + flicker * (2f * breathe + gutter));
    }
}
