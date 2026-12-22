using UnityEngine;

// An observation balloon far behind the lines, riding its cable: a slow bob,
// a little sway and turn in the wind. Cosmetic and local.
public class BalloonDrift : MonoBehaviour
{
    public float bob = 1.2f;
    public float sway = 4f;
    public float turn = 10f;
    public float period = 18f;

    private Vector3 basePosition;
    private Quaternion baseRotation;
    private float phase;

    private void Awake()
    {
        if (FrontAmbience.Headless)
        {
            enabled = false;
            return;
        }

        basePosition = transform.position;
        baseRotation = transform.rotation;
        phase = Random.Range(0f, 100f);
    }

    private void Update()
    {
        float t = (Time.time + phase) * Mathf.PI * 2f / period;
        transform.position = basePosition + Vector3.up * (Mathf.Sin(t) * bob);
        transform.rotation = baseRotation
            * Quaternion.Euler(Mathf.Sin(t * 0.7f) * sway * 0.5f, Mathf.Sin(t * 0.37f) * turn, Mathf.Sin(t * 1.3f) * sway);
    }
}
