using System.Collections.Generic;
using UnityEngine;

// Cartoon eyes on a soldier's face (SoldierKit.Side.eyes): white with a dark rim, pupils that
// go where he looks, brows. What they show is in EyeRules. Each screen by itself, no network
// traffic, and nothing is reckoned while his face is not on it.
public class SoldierEyes : MonoBehaviour
{
    private const float LooksAtMen = 7f;        // metres
    private static readonly List<SoldierEyes> all = new List<SoldierEyes>();

    public Transform[] eyes, pupils;            // his right one first
    public Transform[] brows = new Transform[0];
    public Pose[] browAt;
    public Vector3 browsUp;                     // in the head's own axes
    public float white, pupil;                  // their radius
    public float top = 1f, corner;              // the usual shape, see EyeRules
    public MeshFilter[] shapes;
    public Mesh[] usual, wide;                  // a fright opens them round
    public Renderer seen;
    public Animator animator;
    public SoldierAnimationDriver driver;

    private EyeLook now = EyeRules.Of(EyeMood.Calm);
    private Vector2 gaze, gazeTo;
    private float nextGaze, blinkedAt, blinkEnds, startledAt = -99f, hurtSeen = -99f, curiousTill;
    private Vector3 burstAt;
    private Transform watched;                  // whom he looks at: his eyes go with him
    private EyeMood mood;
    private int cocks;                          // which brow he lifts
    private bool dead;

    private void OnEnable()
    {
        all.Add(this);
        blinkedAt = Time.time - Random.Range(0f, 6f);
        cocks = Random.Range(0, 2);
    }

    private void OnDisable() => all.Remove(this);

    public EyeLook Look => now;
    public bool Blinking => Time.time < blinkEnds;

    public static SoldierEyes Of(SoldierAnimationDriver man) => all.Find(e => e.driver == man);

    // A shell or a grenade went off.
    public static void Blast(Vector3 at, float radius)
    {
        foreach (SoldierEyes man in all)
        {
            if ((man.transform.position - at).sqrMagnitude < radius * radius * 6.25f) man.Startle(at);
        }
    }

    // A bullet went by; not his own.
    public static void Shot(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from;
        float length = way.magnitude;
        if (length < 0.1f) return;
        way /= length;

        foreach (SoldierEyes man in all)
        {
            if (!EyeRules.Frightens(false, Time.time - man.startledAt)) continue;
            float along = Mathf.Min(Vector3.Dot(man.transform.position - from, way), length);
            if (along < 2f) continue;
            if ((from + way * along - man.transform.position).sqrMagnitude < EyeRules.NearMiss * EyeRules.NearMiss) man.Startle(from);
        }
    }

    private void Startle(Vector3 by)
    {
        startledAt = Time.time;
        burstAt = by;
        nextGaze = 0f;
    }

    private void Update()
    {
        // Also while nobody looks: the mud takes the ragdoll off him, and he is to be dead still
        // for one who only then comes by.
        // Limp: dead. A bunker's man may stand up again as the next one.
        bool limp = animator != null && animator.TryGetComponent(out SoldierRagdoll _);
        dead = limp || dead && animator != null && !animator.enabled;
        if (seen == null || !seen.isVisible) return;
        if (driver != null && driver.HitAt > hurtSeen) hurtSeen = driver.HitAt;
        EyeMood before = mood;
        mood = EyeRules.Mood(dead, driver != null && driver.Fallen, Time.time - hurtSeen, Time.time - startledAt, driver != null && driver.Aiming, Time.time < curiousTill);
        now = EyeRules.Towards(now, EyeRules.Of(mood), Time.deltaTime);

        // Where it burst; then at a mate; then a long look at nothing much. He holds each.
        if (Time.time > nextGaze || mood != before)
        {
            Vector2 from = gazeTo;
            watched = null;
            nextGaze = Time.time + Random.Range(1.4f, 4.5f);

            if (mood == EyeMood.Aiming) gazeTo = Vector2.zero;
            else if (mood == EyeMood.Startled) gazeTo = Way(burstAt - transform.position);
            else if ((watched = Nearest()) != null)
            {
                gazeTo = Way(watched.position - transform.position);
                if (mood == EyeMood.Calm && Random.value < 0.25f) curiousTill = Time.time + Random.Range(1f, 1.8f);
            }
            else gazeTo = Random.value < 0.5f ? Vector2.zero : new Vector2(Random.Range(-0.8f, 0.8f), Random.Range(-0.35f, 0.35f));

            if (EyeRules.Blinks((gazeTo - from).magnitude, Time.time - blinkedAt, mood, Random.value))
            {
                blinkedAt = Time.time;
                blinkEnds = Time.time + 0.11f;
            }
        }

        if (watched != null) gazeTo = Way(watched.position - transform.position);
        gaze = Vector2.MoveTowards(gaze, gazeTo, 14f * Time.deltaTime);

        Show(now, gaze, Time.time < blinkEnds);
    }

    // The nearest man before him: he looks him in the face.
    private Transform Nearest()
    {
        Transform who = null;
        float nearest = LooksAtMen * LooksAtMen;

        foreach (SoldierEyes other in all)
        {
            if (other == this) continue;
            Vector3 to = other.transform.position - transform.position;
            float far = to.sqrMagnitude;
            if (far > nearest || far < 0.01f) continue;
            if (Vector3.Dot(Ahead, to) < 0.4f * Mathf.Sqrt(far)) continue;
            nearest = far;
            who = other.transform;
        }

        // The player at this screen: his own soldier is switched off, so he is not among them.
        Camera his = PlayerNetworkSetup.LocalPlayerCamera;

        if (his != null && his.isActiveAndEnabled)
        {
            Vector3 to = his.transform.position - transform.position;
            if (to.sqrMagnitude < nearest && to.sqrMagnitude > 0.01f && Vector3.Dot(Ahead, to) > 0.4f * to.magnitude) who = his.transform;
        }

        return who;
    }

    private Vector3 Ahead => (eyes[0].forward + eyes[1].forward).normalized;

    // What lies behind him he looks for out of the corner of his eye.
    private Vector2 Way(Vector3 to)
    {
        Vector3 own = Quaternion.Inverse(Quaternion.LookRotation(Ahead, eyes[0].up)) * to.normalized;
        var way = new Vector2(own.x, own.y);
        return own.z < 0f ? way.normalized : Vector2.ClampMagnitude(way * 1.4f, 1f);
    }

    public void Show(EyeLook look, Vector2 towards, bool blinks)
    {
        if (blinks) look.height = EyeRules.Shut;
        bool open = look.height > 0.22f && look.pupil > 0.05f;
        if (!open) (towards, look.width) = (Vector2.zero, 1f);
        bool round = look.height > EyeRules.Wide && wide.Length == eyes.Length;
        float free = round ? 1f : top;
        (float x, float y) = EyeRules.Gaze(towards.x, towards.y, look, white, pupil, open ? free : 1f, round ? 0f : corner);
        float size = EyeRules.PupilSize(look, free);

        for (int i = 0; i < eyes.Length; i++)
        {
            // Shut: no white, and the pupil drawn out to a dark line.
            if (eyes[i].gameObject.activeSelf != open) eyes[i].gameObject.SetActive(open);
            Mesh shape = round ? wide[i] : usual[i];
            if (shapes[i].sharedMesh != shape) shapes[i].sharedMesh = shape;
            eyes[i].localScale = new Vector3(look.width, look.height, 1f);
            pupils[i].localScale = open ? new Vector3(size, size, 1f) : new Vector3(white / pupil * 1.1f, 0.16f, 1f);
            pupils[i].localPosition = eyes[i].localPosition + eyes[i].localRotation * new Vector3(x, y, 0f);
        }

        for (int i = 0; i < brows.Length; i++)
        {
            // The one he lifts comes up level, the other keeps its frown.
            float up = i == cocks ? look.cocked : 0f, tilt = look.tilt * (1f - Mathf.Clamp01(up / 0.013f));
            brows[i].localPosition = browAt[i].position + browsUp * (look.brows + up);
            brows[i].localRotation = browAt[i].rotation * Quaternion.Euler(0f, 0f, i == 0 ? -tilt : tilt);
        }
    }
}
