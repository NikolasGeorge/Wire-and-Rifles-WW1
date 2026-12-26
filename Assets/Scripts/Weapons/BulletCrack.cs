using UnityEngine;

// The snap of an enemy round that goes past close by (the user, after Battlefield 1; PassRules), from the
// side it passes on, as it passes. Every gun, the garrison's too; his own side's are not heard, so that a
// crack always means that somebody shoots at him.
public class BulletCrack : MonoBehaviour
{
    private const int AtOnce = 8;
    private const float Apart = 0.035f;

    private static BulletCrack instance;
    private readonly AudioSource[] sources = new AudioSource[AtOnce];
    private int next;
    private float lastAt;

    public static void Pass(Vector3 from, Vector3 to, float travelTime, Team by)
    {
        float distance = Vector3.Distance(from, to);

        if (FrontAmbience.Headless || by == ClassSelectHud.LastKnownTeam || distance < 1f || PlayerNetworkSetup.LocalPlayerCamera == null || !Ear.TryGet(out Vector3 ear))
        {
            return;
        }

        Vector3 way = (to - from) / distance, there = ear - from;

        if (!PassRules.Passes(there.x, there.y, there.z, way.x, way.y, way.z, distance, out float along, out float off))
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Bullet Cracks").AddComponent<BulletCrack>();
        }

        float speed = distance / Mathf.Max(0.01f, travelTime);
        instance.Play(ear, way * along - there, off, along / speed, PassRules.Cracks(speed));
    }

    private void Play(Vector3 ear, Vector3 aside, float off, float wait, bool cracks)
    {
        // Several at the same moment sound like one.
        float at = Time.time + wait;

        if (Mathf.Abs(at - lastAt) < Apart)
        {
            return;
        }

        lastAt = at;
        next = (next + 1) % AtOnce;
        AudioSource source = sources[next];

        if (source == null)
        {
            source = sources[next] = new GameObject("Crack").AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.rolloffMode = AudioRolloffMode.Linear;   // how loud is reckoned here
            source.minDistance = 30f;
            source.maxDistance = 60f;
        }

        source.transform.position = ear + aside.normalized * Mathf.Clamp(off, 1f, 3f);
        source.clip = cracks ? ProceduralAudio.BulletCrack(Random.Range(0, 3)) : ProceduralAudio.BulletWhistle;
        source.pitch = Random.Range(0.9f, 1.12f);
        source.volume = PassRules.Loudness(off) * (cracks ? 1f : 0.7f) * GameSettings.Volume(SoundCategory.Weapons);
        source.PlayDelayed(wait);
    }
}
