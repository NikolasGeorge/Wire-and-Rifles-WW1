using UnityEngine;

// His eyelids (SoldierKit.Side.lids): he blinks now and then, and once he is dead his eyes
// fall shut and stay so. Only to look at, from as near as his face is seen at all.
public class Eyelids : MonoBehaviour
{
    private const float Shut = 0.11f;               // seconds a blink takes
    private const float Soonest = 1.8f, Latest = 6f;

    public MeshRenderer lids;
    public Animator animator;

    private bool dead;
    private float next;

    private void OnEnable()
    {
        next = Time.time + Random.Range(0.3f, Latest);
    }

    private void Update()
    {
        if (Time.time < next || lids == null)
        {
            return;
        }

        if (lids.enabled && !dead)
        {
            lids.enabled = false;
            next = Time.time + Random.Range(Soonest, Latest);
            return;
        }

        // Limp: dead, and still so when the mud has taken what held his body together. A
        // bunker's man may stand up again as the next one.
        bool limp = animator != null && animator.TryGetComponent(out SoldierRagdoll _);
        dead = limp || dead && animator != null && !animator.enabled;
        lids.enabled = true;
        next = Time.time + (dead ? 1f : Shut);
    }
}
