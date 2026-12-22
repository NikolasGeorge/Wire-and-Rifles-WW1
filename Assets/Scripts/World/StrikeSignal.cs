using System.Collections.Generic;
using UnityEngine;

// The signal on an Officer's mark: a flare burning on the ground and a thin
// column of coloured smoke over it, blue for his own side and red for the
// enemy. To be seen, not to hide in (that is the smoke grenade). Only a look,
// on each player's own screen. Resources/StrikeSignal.prefab, made by Tools >
// Wire and Warfare > Set Up Shelling.
public class StrikeSignal : MonoBehaviour
{
    public ParticleSystem smoke;
    public ParticleSystem flare;
    public Light glow;
    public Color friendlyColour = new Color(0.12f, 0.38f, 1f);
    public Color enemyColour = new Color(1f, 0.1f, 0.06f);
    [Tooltip("Size of the smoke without a flare (a mortar strike, seen by his own side only).")]
    public float smallScale = 0.55f;

    private static readonly List<StrikeSignal> burning = new List<StrikeSignal>();

    private float outAt;
    private float glowIntensity;
    private bool lit;

    public static void Show(Vector3 at, bool friendly, bool withFlare, float seconds)
    {
        if (Application.isBatchMode || FrontAmbience.Headless)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>("StrikeSignal");

        if (prefab == null)
        {
            return;
        }

        StrikeSignal signal = Instantiate(prefab, at, Quaternion.identity).GetComponent<StrikeSignal>();
        signal.Colour(friendly, withFlare);
        signal.outAt = Time.time + seconds;
        burning.Add(signal);
    }

    public static void ClearAll()
    {
        foreach (StrikeSignal signal in burning)
        {
            if (signal != null)
            {
                Destroy(signal.gameObject);
            }
        }

        burning.Clear();
    }

    // The set-up tool's preview uses it too.
    public void Colour(bool friendly, bool withFlare)
    {
        Color colour = friendly ? friendlyColour : enemyColour;
        ParticleSystem.MainModule main = smoke.main;
        Color pale = Color.Lerp(colour, Color.white, 0.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(colour.r, colour.g, colour.b, 0.9f), new Color(pale.r, pale.g, pale.b, 0.75f));

        if (!withFlare)
        {
            smoke.transform.localScale = Vector3.one * smallScale;
        }

        main = flare.main;
        main.startColor = Color.Lerp(colour, Color.white, 0.35f);
        flare.gameObject.SetActive(withFlare);
        glow.color = colour;
        glow.enabled = withFlare;
        glowIntensity = glow.intensity;
        lit = withFlare;
    }

    private void Update()
    {
        if (Time.time < outAt)
        {
            if (lit)
            {
                glow.intensity = glowIntensity * (0.75f + 0.25f * Mathf.PerlinNoise(Time.time * 11f, 0f));
            }

            return;
        }

        // Burnt out: what smoke there is drifts off.
        if (smoke.isEmitting)
        {
            smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            flare.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            glow.enabled = false;
        }
        else if (!smoke.IsAlive(false))
        {
            burning.Remove(this);
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        burning.Remove(this);
    }
}
