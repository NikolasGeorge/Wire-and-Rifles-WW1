using UnityEngine;

// "The Funny" (Options > Gameplay; the user's idea): cartoon eyes on the front of the field
// glasses in a soldier's hand. They blink and take fright with his own (SoldierEyes) and look
// about, now and then at the player at this screen. Each screen by itself, look only, and gone
// with the good copy of the glasses at 15 m, so that they give nobody away.
public class LensEyes : MonoBehaviour
{
    public Transform[] whites, pupils;
    public float room;                          // how far a pupil gets from the middle
    public float bulge;                         // of the whites: the pupils lie on top of it
    public Renderer glasses;

    private SoldierAnimationDriver man;
    private SoldierEyes own;
    private Vector2 gaze, gazeTo;
    private float nextGaze;

    // Off till somebody has them in his hand: the pair on his chest does not stare.
    public void HeldBy(SoldierAnimationDriver who)
    {
        man = who;
        enabled = true;
    }

    private void Update()
    {
        bool on = man != null && GameSettings.Funny;
        if (whites[0].gameObject.activeSelf != on) foreach (Transform white in whites) white.gameObject.SetActive(on);

        if (!on)
        {
            foreach (Transform dot in pupils) if (dot.gameObject.activeSelf) dot.gameObject.SetActive(false);
            return;
        }

        if (!glasses.isVisible) return;
        if (own == null) own = SoldierEyes.Of(man);

        if (Time.time > nextGaze)
        {
            nextGaze = Time.time + Random.Range(0.6f, 2.4f);
            Camera his = PlayerNetworkSetup.LocalPlayerCamera;
            Vector3 to = his != null ? transform.InverseTransformPoint(his.transform.position).normalized : Vector3.back;
            gazeTo = to.z > 0.4f && Random.value < 0.5f ? Vector2.ClampMagnitude(new Vector2(to.x, to.y) * 1.4f, 1f) : Random.insideUnitCircle;
        }

        gaze = Vector2.MoveTowards(gaze, gazeTo, 11f * Time.deltaTime);
        EyeLook look = own != null ? own.Look : EyeRules.Of(EyeMood.Calm);
        Show(gaze, own != null && own.Blinking ? EyeRules.Shut : EyeRules.LensOpen(look), EyeRules.LensPupil(look));
    }

    public void Show(Vector2 towards, float open, float pupil)
    {
        bool shut = open < 0.25f;

        for (int i = 0; i < whites.Length; i++)
        {
            whites[i].gameObject.SetActive(true);
            whites[i].localScale = new Vector3(1f, open, 1f);
            if (pupils[i].gameObject.activeSelf == shut) pupils[i].gameObject.SetActive(!shut);
            pupils[i].localScale = new Vector3(pupil, Mathf.Min(pupil, open), 1f);
            pupils[i].localPosition = whites[i].localPosition + new Vector3(towards.x * room, towards.y * room * open, bulge * 0.93f);
        }
    }
}
