using UnityEngine;

// What hangs in the sky over an Officer's flare strike: a flare under its
// parachute, with a trail of the strike's own coloured smoke (blue for his side
// and half as strong, red for the enemy), so that everyone can tell it from a
// flare pistol's. Prefabs/Effects/StrikeFlare, made by Tools > Wire and Warfare
// > Set Up Shelling; the burning end is its middle. FlareVisual moves it and has
// the light; burnt out it sinks to the ground by itself. Only a look.
public class StrikeFlare : MonoBehaviour
{
    public ParticleSystem friendlySmoke;
    public ParticleSystem enemySmoke;

    [Tooltip("What swings under the parachute, and the parachute.")]
    public Transform swing;

    [Tooltip("Degrees it swings to either side, and seconds there and back.")]
    public float swingDegrees = 7f;
    public float swingSeconds = 4.5f;

    [Tooltip("Metres a second it sinks once it has burnt out.")]
    public float sinkSpeed = 2.2f;

    private float phase;
    private float burntOutAt = -1f;
    private float landedAt = -1f;

    // The set-up tool's preview uses it too.
    public void Colour(bool enemy)
    {
        friendlySmoke.gameObject.SetActive(!enemy);
        enemySmoke.gameObject.SetActive(enemy);
        phase = Mathf.Repeat(transform.position.x * 0.37f + transform.position.z * 0.73f, 1f);
    }

    public void BurntOut()
    {
        transform.SetParent(null, true);
        burntOutAt = Time.time;
        friendlySmoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        enemySmoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
    }

    private void Update()
    {
        if (landedAt < 0f && swing != null)
        {
            float turn = (Time.time / swingSeconds + phase) * Mathf.PI * 2f;
            swing.localRotation = Quaternion.Euler(Mathf.Sin(turn) * swingDegrees, (Time.time * 12f + phase * 360f) % 360f, Mathf.Sin(turn * 0.71f) * swingDegrees * 0.6f);
        }

        if (burntOutAt < 0f)
        {
            return;
        }

        float step = sinkSpeed * Time.deltaTime;

        if (landedAt < 0f)
        {
            if (Time.time - burntOutAt > 20f || Physics.Raycast(transform.position, Vector3.down, step + 0.2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                landedAt = Time.time;
            }
        }

        // The silk comes down on top of it, and goes.
        transform.position += Vector3.down * (landedAt < 0f ? step : step * 0.6f);

        if (landedAt >= 0f && Time.time - landedAt > 3f)
        {
            Destroy(gameObject);
        }
    }
}
