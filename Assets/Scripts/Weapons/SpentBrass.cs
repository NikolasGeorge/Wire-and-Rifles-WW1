using System.Collections.Generic;
using UnityEngine;

// Spent cases: thrown out to the right of the gun, one bounce, then they lie
// where they fell for a while. Which case and what it sounds like is per gun
// (WeaponSounds). A few lines of arc instead of rigidbodies: an LMG throws
// ten a second. Clients only, no colliders.
public class SpentBrass : MonoBehaviour
{
    private const int MaxCases = 90;
    private const float LieSeconds = 25f;
    private const float SeenWithin = 30f;
    private const float HeardWithin = 9f;
    private const float SoftGroundVolume = 0.3f;

    private sealed class Case
    {
        public Transform transform;
        public GameObject prefab;
        public Vector3 velocity;
        public Vector3 spin;
        public float volume;
        public AudioClip sound;
        public int bounces;
        public bool flying;
        public float goneAt;
    }

    private static SpentBrass instance;
    private static readonly RaycastHit[] hits = new RaycastHit[8];

    private readonly List<Case> cases = new List<Case>();

    // from: the breech; frame: the gun's own (x right, y up, z forward).
    public static void Eject(WeaponId weapon, Vector3 from, Quaternion frame, float baseVolume)
    {
        WeaponSounds library = WeaponSounds.Load();
        WeaponSounds.Gun gun = library != null ? library.Get(weapon) : null;
        Camera viewer = PlayerNetworkSetup.LocalPlayerCamera;

        if (gun == null || gun.brass == null || FrontAmbience.Headless
            || viewer == null || (viewer.transform.position - from).sqrMagnitude > SeenWithin * SeenWithin)
        {
            return;
        }

        if (instance == null)
        {
            instance = new GameObject("Spent Brass").AddComponent<SpentBrass>();
        }

        instance.Throw(gun, from, frame, baseVolume);
    }

    private void Awake() => TerrainDigManager.Dug += OnDug;

    private void OnDestroy() => TerrainDigManager.Dug -= OnDug;

    private void Throw(WeaponSounds.Gun gun, Vector3 from, Quaternion frame, float baseVolume)
    {
        Case shell = Take(gun.brass);
        shell.transform.SetPositionAndRotation(from, frame * Quaternion.Euler(0f, 90f, 0f));
        shell.velocity = frame * new Vector3(Random.Range(1.3f, 2.1f), Random.Range(1.2f, 1.9f), Random.Range(-0.6f, 0.1f));
        shell.spin = new Vector3(Random.Range(-500f, 500f), Random.Range(-900f, 900f), Random.Range(-500f, 500f));
        shell.volume = baseVolume * gun.brassVolume;
        shell.sound = gun.brassLands != null && gun.brassLands.Length > 0 ? gun.brassLands[Random.Range(0, gun.brassLands.Length)] : null;
        shell.bounces = 0;
        shell.flying = true;
        shell.goneAt = Time.time + LieSeconds;
        shell.transform.gameObject.SetActive(true);
    }

    // A case of this kind that is done with, a new one while there is room,
    // else the one that has lain longest.
    private Case Take(GameObject prefab)
    {
        Case oldest = null;

        foreach (Case shell in cases)
        {
            if (shell.prefab != prefab)
            {
                continue;
            }

            if (!shell.transform.gameObject.activeSelf)
            {
                return shell;
            }

            if (oldest == null || shell.goneAt < oldest.goneAt)
            {
                oldest = shell;
            }
        }

        if (oldest != null && cases.Count >= MaxCases)
        {
            return oldest;
        }

        var made = new Case { prefab = prefab, transform = Instantiate(prefab, transform).transform };
        cases.Add(made);
        return made;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        foreach (Case shell in cases)
        {
            if (!shell.transform.gameObject.activeSelf)
            {
                continue;
            }

            if (Time.time >= shell.goneAt)
            {
                shell.transform.gameObject.SetActive(false);
            }
            else if (shell.flying)
            {
                Fly(shell, dt);
            }
        }
    }

    private void Fly(Case shell, float dt)
    {
        shell.velocity += Physics.gravity * dt;
        Vector3 from = shell.transform.position;
        Vector3 step = shell.velocity * dt;

        if (!Strikes(from, step, out RaycastHit hit))
        {
            shell.transform.position = from + step;
            shell.transform.Rotate(shell.spin * dt, Space.Self);
            return;
        }

        shell.transform.position = hit.point + hit.normal * 0.006f;

        if (shell.bounces++ == 0)
        {
            Sound(shell, hit);
        }

        bool floor = hit.normal.y > 0.5f;

        if (floor && (shell.bounces > 1 || shell.velocity.magnitude < 1.2f))
        {
            // At rest: flat on whatever it lies on, pointing any way.
            shell.flying = false;
            Vector3 along = Vector3.ProjectOnPlane(shell.transform.forward, hit.normal);
            shell.transform.rotation = Quaternion.LookRotation(along.sqrMagnitude > 0.001f ? along : Vector3.Cross(hit.normal, Vector3.right), hit.normal);
            return;
        }

        Vector3 bounced = Vector3.Reflect(shell.velocity, hit.normal);
        shell.velocity = Vector3.ProjectOnPlane(bounced, hit.normal) * 0.45f + hit.normal * Mathf.Max(0f, Vector3.Dot(bounced, hit.normal)) * 0.28f;
        shell.spin *= 0.6f;
    }

    private static bool Strikes(Vector3 from, Vector3 step, out RaycastHit nearest)
    {
        nearest = default;
        float distance = step.magnitude;

        if (distance < 0.0001f)
        {
            return false;
        }

        int count = Physics.RaycastNonAlloc(from, step / distance, hits, distance + 0.01f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            if (hits[i].distance < best && !FallPlacement.IsBody(hits[i].collider))
            {
                best = hits[i].distance;
                nearest = hits[i];
            }
        }

        return best < float.MaxValue;
    }

    // It rings on stone, wood and metal; mud swallows most of it.
    private static void Sound(Case shell, RaycastHit hit)
    {
        Camera viewer = PlayerNetworkSetup.LocalPlayerCamera;

        if (shell.sound == null || viewer == null
            || (viewer.transform.position - hit.point).sqrMagnitude > HeardWithin * HeardWithin)
        {
            return;
        }

        ImpactSurface surface = ImpactEffects.SurfaceOf(hit.collider);
        bool soft = surface == ImpactSurface.Dirt || surface == ImpactSurface.Sandbag;
        AudioSource.PlayClipAtPoint(shell.sound, hit.point,
            Mathf.Clamp01(shell.volume * (soft ? SoftGroundVolume : 1f)) * GameSettings.Volume(SoundCategory.Weapons));
    }

    private void OnDug(Vector3 point, float radius)
    {
        foreach (Case shell in cases)
        {
            Vector3 flat = shell.transform.position - point;
            flat.y = 0f;

            if (!shell.flying && flat.sqrMagnitude < radius * radius)
            {
                shell.transform.gameObject.SetActive(false);
            }
        }
    }
}
