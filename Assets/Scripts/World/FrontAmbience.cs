using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// The battle going on round the map, for this client's eyes only: guns
// along the front past both ends of the map and behind the lines (a glow
// low in the sky that way, now and then a shell burst on the skyline), a
// short barrage on the enemy line when a round goes live, and ash drifting
// round the camera. It makes no sound.
//
// Built by Tools > Wire and Warfare > Set Up Ambience as the root of
// "Ambience (generated)". Nothing here is networked; on a headless server or
// bot the whole root switches itself off.
public class FrontAmbience : MonoBehaviour
{
    [Header("Distant guns")]
    public Vector2 gunInterval = new Vector2(1.2f, 6f);
    [Range(0f, 1f)] public float salvoChance = 0.25f;
    [Tooltip("Share of guns that are kilometres off (only a glow that way); the rest land on the skyline.")]
    [Range(0f, 1f)] public float farGunShare = 0.75f;
    [Tooltip("How far off the far guns are, in metres.")]
    public Vector2 farGunDistance = new Vector2(900f, 3000f);
    public ParticleSystem horizonBursts;
    [Range(0f, 2f)] public float skyFlashStrength = 0.7f;

    [Header("Round start")]
    [Tooltip("When a round goes live: a short barrage on the enemy wire and front trench (seen only, harmless). Not in " +
        "Front Line, which has its own shelling before the middle opens (ShellBarrage).")]
    public bool roundStartMoments = true;
    public int barrageShells = 14;
    public float barrageSeconds = 9f;

    [Header("Ash round the camera")]
    public ParticleSystem ash;
    public float ashHeight = 3f;

    private static readonly int FlashDirId = Shader.PropertyToID("_WW_FlashDir");
    private static readonly int FlashId = Shader.PropertyToID("_WW_Flash");

    private readonly List<(float time, Vector3 at, float plume)> pendingGuns = new List<(float, Vector3, float)>();
    private RoundPhase lastPhase;
    private bool phaseKnown;
    private Terrain terrain;
    private AudioListener listener;
    private float nextListenerLookup;
    private float nextGun;
    private float flash;
    private Vector3 flashDirection = Vector3.forward;

    // No graphics (dedicated server, headless bots): no ambience at all.
    public static bool Headless => SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null;

    private void Awake()
    {
        if (Headless)
        {
            gameObject.SetActive(false);
            return;
        }

        terrain = Terrain.activeTerrain != null ? Terrain.activeTerrain : FindAnyObjectByType<Terrain>();
        nextGun = Time.time + Random.Range(0.5f, 2f);
    }

    private void OnDisable()
    {
        Shader.SetGlobalFloat(FlashId, 0f);
    }

    private void Update()
    {
        float now = Time.time;
        Vector3 eye = Eye();

        if (ash != null)
        {
            ash.transform.position = eye + Vector3.up * ashHeight;
        }

        if (now >= nextGun)
        {
            nextGun = now + Random.Range(gunInterval.x, gunInterval.y);
            Vector3 at = HorizonPoint(out bool front);
            bool far = Random.value < farGunShare;
            float plume = front && !far ? 0.7f : 0f;

            if (far)
            {
                at = FarPoint(at, eye, farGunDistance);
            }

            FireGun(at, eye, plume);

            if (Random.value < salvoChance)
            {
                int more = Random.Range(1, 4);
                float when = now;
                float scatter = far ? 80f : 25f;

                for (int i = 0; i < more; i++)
                {
                    when += Random.Range(0.25f, 0.9f);
                    Vector3 offset = new Vector3(Random.Range(-scatter, scatter), 0f, Random.Range(-scatter, scatter));
                    pendingGuns.Add((when, far ? at + offset : Ground(at + offset), plume));
                }
            }
        }

        for (int i = pendingGuns.Count - 1; i >= 0; i--)
        {
            if (now >= pendingGuns[i].time)
            {
                FireGun(pendingGuns[i].at, eye, pendingGuns[i].plume);
                pendingGuns.RemoveAt(i);
            }
        }

        RoundPhase phase = TeamTicketManager.Phase;

        if (phaseKnown && roundStartMoments && phase == RoundPhase.Live && lastPhase == RoundPhase.PreRound)
        {
            RoundStart();
        }

        lastPhase = phase;
        phaseKnown = true;

        flash = Mathf.MoveTowards(flash, 0f, Time.deltaTime * 3.5f);
        Shader.SetGlobalFloat(FlashId, flash * skyFlashStrength);
        Shader.SetGlobalVector(FlashDirId, flashDirection);
    }

    // ---- Events ----

    // The round goes live: the guns open on the enemy wire and front trench
    // for a few seconds (the local player's enemy; both lines if no team
    // yet). Only this client sees it; nothing is hit.
    private void RoundStart()
    {
        if (TeamTicketManager.Instance != null && TeamTicketManager.Instance.IsFrontRound)
        {
            return;
        }

        Team mine = ClassSelectHud.LastKnownTeam;
        float start = Time.time + Random.Range(1.6f, 2.4f);

        for (int i = 0; i < barrageShells; i++)
        {
            float enemySide = mine == Team.AlliedPowers ? -1f : mine == Team.CentralPowers ? 1f : (i % 2 == 0 ? 1f : -1f);
            float x = AmbienceRules.MapCentreX + Random.Range(-48f, 48f);
            float z = enemySide * Random.Range(AmbienceRules.FrontLineZ - 16f, AmbienceRules.FrontLineZ + 4f);
            float when = start + barrageSeconds * Mathf.Pow(Random.value, 0.8f);
            pendingGuns.Add((when, Ground(new Vector3(x, 0f, z)), 1f));
        }

        Debug.Log("[Ambience] Round start: " + barrageShells + " shells on the " + (mine == Team.AlliedPowers ? "Central" : mine == Team.CentralPowers ? "Allied" : "either") + " line");
    }

    // A gun or shell: the glow that way, and `plume` = the chance it lands
    // where it can be seen (a burst of smoke and earth there).
    private void FireGun(Vector3 at, Vector3 eye, float plume)
    {
        Vector3 toward = at - eye;
        toward.y = 0f;

        if (toward.sqrMagnitude > 1f)
        {
            flashDirection = toward.normalized;
            flash = Mathf.Max(flash, Random.Range(0.5f, 1f) * AmbienceRules.DistantStrength(Vector3.Distance(at, eye), 400f, 0.3f));
        }

        if (plume > 0f && horizonBursts != null && Random.value < plume)
        {
            var burst = new ParticleSystem.EmitParams { applyShapeToPosition = false };

            for (int i = 0; i < 6; i++)
            {
                burst.position = at + new Vector3(Random.Range(-6f, 6f), Random.Range(0f, 8f), Random.Range(-6f, 6f));
                horizonBursts.Emit(burst, 1);
            }
        }
    }

    // ---- Where things are ----

    private Vector3 HorizonPoint(out bool front)
    {
        (float x, float z, bool isFront) = AmbienceRules.HorizonPoint(Random.value, Random.value, Random.value);
        front = isFront;
        return Ground(new Vector3(x, 0f, z));
    }

    // The same way as `toward` from the eye, but this far off (metres,
    // between range.x and range.y): well past the map and the fog.
    private static Vector3 FarPoint(Vector3 toward, Vector3 eye, Vector2 range)
    {
        Vector3 direction = toward - eye;
        direction.y = 0f;
        direction = direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.forward;
        return eye + direction * Random.Range(range.x, range.y);
    }

    private Vector3 Ground(Vector3 point)
    {
        point.y = terrain != null ? terrain.SampleHeight(point) + terrain.transform.position.y : 1f;
        return point;
    }

    // Where the player is looking from: the enabled AudioListener sits on
    // the camera in use (the local player's, else the scene camera).
    private Vector3 Eye()
    {
        if ((listener == null || !listener.isActiveAndEnabled) && Time.time >= nextListenerLookup)
        {
            nextListenerLookup = Time.time + 1f;
            listener = null;

            foreach (AudioListener candidate in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
            {
                if (candidate.isActiveAndEnabled)
                {
                    listener = candidate;
                    break;
                }
            }
        }

        if (listener != null)
        {
            return listener.transform.position;
        }

        Camera main = Camera.main;
        return main != null ? main.transform.position : transform.position;
    }
}
