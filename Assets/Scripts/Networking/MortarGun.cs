using System.Collections.Generic;
using UnityEngine;

// The trench mortar as it stands there, on every screen: turns and tips to where it is laid, jumps
// with the shot, and the next bomb is lifted on to it (MortarRules). Where its crew's hands go comes
// from here too (SoldierAnimationDriver.Mortar.cs). Added by FortificationManager to the structure.
public class MortarGun : MonoBehaviour
{
    private static readonly List<MortarGun> all = new List<MortarGun>();

    // Where the muzzle is over its foot, whatever way it points: the path starts there.
    public const float MuzzleHeight = 0.34f;

    // How far behind its middle he crouches.
    public const float CrewBehind = 0.5f;

    public FortificationStructure Structure { get; private set; }

    // The client of the mate who helps at it, or -1; and whether somebody serves it (SoldierAnimationDriver.Mortar.cs).
    public int Helper { get; set; } = -1;
    public float MannedAt { get; set; } = -9f;
    public bool Helped => Helper >= 0;
    public bool Manned => Time.time - MannedAt < 0.6f;
    public const float HelpReach = 1.8f;

    public static MortarGun HelpedBy(int client) => client < 0 ? null : all.Find(gun => gun != null && gun.Helper == client);

    // A little further than from where it is offered.
    public static bool InReach(MortarGun gun, Vector3 feet) => gun != null && Vector3.Distance(gun.transform.position, feet) < HelpReach + 0.3f;

    private Transform model, tube, bomb;
    private Quaternion tubeTurn;
    private Vector3 bombHome, modelHome;
    private Quaternion bombTurn;
    private float yaw, range = 100f, toYaw, toRange = 100f;
    private float firedAt = -99f, nextIn;

    // The one of the player at this screen, or null.
    public static MortarGun Own
    {
        get
        {
            for (int i = all.Count - 1; i >= 0; i--)
            {
                if (all[i] != null && all[i].Structure != null && all[i].Structure.placedHere) return all[i];
            }

            return null;
        }
    }

    public float Yaw => toYaw;
    public float Turned => yaw; // as far as it has come round by now
    public float Range => toRange;
    public Vector3 Muzzle => transform.position + Vector3.up * MuzzleHeight;
    public Vector3 Way => Quaternion.Euler(0f, transform.eulerAngles.y + toYaw, 0f) * Vector3.forward;

    private void Awake() => Ready();

    private void Ready()
    {
        Structure = GetComponent<FortificationStructure>();
        tube = Find(transform, "Tube");
        bomb = tube != null ? Find(tube, "Bomb") : null;
        model = tube != null ? tube.parent : null;
        if (model != null) modelHome = model.localPosition;

        if (bomb != null)
        {
            bombHome = bomb.localPosition;
            bombTurn = bomb.localRotation;
        }

        Pose(0f);
    }

    private void OnEnable() => all.Add(this);
    private void OnDisable() => all.Remove(this);

    private static Transform Find(Transform under, string name)
    {
        foreach (Transform part in under.GetComponentsInChildren<Transform>(true))
        {
            if (part.name == name) return part;
        }

        return null;
    }

    // The one a man at this place serves, or null.
    public static MortarGun Near(Vector3 feet, float within = 1.3f)
    {
        MortarGun best = null;
        float nearest = within * within;

        foreach (MortarGun gun in all)
        {
            Vector3 off = gun.transform.position - feet;
            off.y *= 0.5f;

            if (off.sqrMagnitude < nearest)
            {
                nearest = off.sqrMagnitude;
                best = gun;
            }
        }

        return best;
    }

    // yaw: from the way it was set down; metres it is laid for.
    public void Lay(float turned, float metres)
    {
        toYaw = turned;
        toRange = metres;
    }

    // next: seconds till another bomb is on it.
    public void Fire(float turned, float metres, float next)
    {
        Lay(turned, metres);
        yaw = toYaw;
        range = toRange;
        firedAt = Time.time;
        nextIn = next;
        Pose(0f);
        MortarSmoke.Puff(Muzzle, tube != null ? tube.forward : Vector3.up);
    }

    // Editor pictures: so many seconds after a shot, laid like that.
    public void Preview(float turned, float metres, float since)
    {
        if (model == null) Ready();
        if (!all.Contains(this)) all.Add(this);
        Lay(turned, metres);
        yaw = toYaw;
        range = toRange;
        nextIn = MortarRules.LoadSeconds;
        preview = since;
        Pose(since);
    }

    private float? preview;
    private float Since => preview ?? Time.time - firedAt;

    private void LateUpdate()
    {
        // After the notches of the wheel, without jerks.
        yaw = Mathf.MoveTowards(yaw, toYaw, Mathf.Max(2f, Mathf.Abs(toYaw - yaw) * 9f) * Time.deltaTime);
        range = Mathf.MoveTowards(range, toRange, 150f * Time.deltaTime);
        Pose(Since);
    }

    // ---- The next bomb: up from his side, over the rod, down on to it ----

    private const float Lifted = 0.45f, Over = 1.2f, Home = 1.75f;

    // The next one is lifted on to it so that it is home as it may be fired: at the end of a long wait, or, if the wait is
    // shorter than that takes, in less time.
    private float Loaded(float since)
    {
        if (preview != null) return since; // a picture of the loading itself
        float wait = MortarRules.Bombs > 1 ? nextIn : MortarRules.RefillTime(Helped); // a mate may come in the middle of it
        return wait > MortarRules.LoadSeconds ? since - (wait - MortarRules.LoadSeconds) : since * MortarRules.LoadSeconds / Mathf.Max(0.1f, wait);
    }

    private void Pose(float since)
    {
        if (model == null)
        {
            return;
        }

        float jump = since < 0f || since > 0.4f ? 0f : Mathf.Sin(Mathf.Sqrt(since / 0.4f) * Mathf.PI) * (1f - since / 0.4f);
        model.localRotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-2.5f * jump, 0f, 0f);
        model.localPosition = modelHome + Vector3.down * (0.012f * jump);
        tube.localRotation = Quaternion.Euler(-MortarRules.Elevation(range) - 3f * jump, 0f, 0f);

        if (bomb == null)
        {
            return;
        }

        since = Loaded(since);
        bool there = since >= Lifted;

        if (bomb.gameObject.activeSelf != there)
        {
            bomb.gameObject.SetActive(there);
        }

        if (!there)
        {
            return;
        }

        if (since >= Home)
        {
            bomb.localPosition = bombHome;
            bomb.localRotation = bombTurn;
            return;
        }

        // From beside his right knee, in the frame of the whole thing.
        Vector3 aside = model.TransformPoint(new Vector3(0.33f, 0.14f, -0.24f)), over = tube.TransformPoint(bombHome + Vector3.forward * 0.13f);
        Quaternion upright = model.rotation * Quaternion.Euler(-80f, 0f, 0f), along = tube.rotation * bombTurn;
        float up = HeldActionRules.Ease((since - Lifted) / (Over - Lifted)), down = HeldActionRules.Ease((since - Over) / (Home - Over));
        Vector3 at = Vector3.Lerp(aside, over, up) + Vector3.up * (Mathf.Sin(up * Mathf.PI) * 0.1f);
        bomb.SetPositionAndRotation(Vector3.Lerp(at, tube.TransformPoint(bombHome), down), Quaternion.Slerp(upright, along, up));
    }

    // Where his hands are: the left on the bar at the arc, the right at the lanyard or round the bomb.
    public void Hands(out Vector3 left, out Vector3 right, out bool lifts)
    {
        float since = Loaded(Since);
        left = model != null ? model.TransformPoint(new Vector3(-0.09f, 0.24f, -0.03f)) : transform.position;
        Vector3 lanyard = model != null ? model.TransformPoint(new Vector3(0.055f, 0.18f, -0.12f)) : transform.position;
        right = lanyard;
        lifts = bomb != null && since > 0.12f && since < MortarRules.LoadSeconds;

        if (!lifts)
        {
            return;
        }

        Vector3 held = model.TransformPoint(new Vector3(0.33f, 0.14f, -0.24f));

        if (since < Lifted)
        {
            right = Vector3.Lerp(lanyard, held, HeldActionRules.Ease((since - 0.12f) / (Lifted - 0.12f)));
            return;
        }

        held = bomb.TransformPoint(0f, 0f, 0.17f);
        right = since < Home ? held : Vector3.Lerp(held, lanyard, HeldActionRules.Ease((since - Home) / (MortarRules.LoadSeconds - Home)));
    }

    // ---- Where a bomb comes down ----

    private const float Step = 0.09f, LongestFlight = 15f;

    // Along its path till it meets something solid; people do not count. points: the way there, if
    // asked for. False = nothing under it.
    public static bool Trace(Vector3 muzzle, float worldYaw, float metres, out Vector3 at, out float seconds, Vector2 wind = default, List<Vector3> points = null)
    {
        Vector3 way = Quaternion.Euler(0f, worldYaw, 0f) * Vector3.forward, from = muzzle;
        points?.Clear();
        points?.Add(muzzle);
        at = muzzle;

        for (seconds = 0f; seconds < LongestFlight;)
        {
            float next = seconds + Step;
            Vector3 to = PathAt(muzzle, way, metres, next, wind);
            Vector3 leg = to - from;

            if (FortificationManager.FirstSolid(from, leg.normalized, leg.magnitude, out RaycastHit hit))
            {
                at = hit.point;
                seconds += Step * hit.distance / Mathf.Max(0.001f, leg.magnitude);
                points?.Add(at);
                return true;
            }

            seconds = next;
            from = to;
            points?.Add(to);
        }

        return false;
    }

    public static Vector3 PathAt(Vector3 muzzle, Vector3 way, float metres, float seconds, Vector2 wind = default)
    {
        MortarRules.At(metres, seconds, out float ahead, out float up);
        return muzzle + way * ahead + Vector3.up * up + new Vector3(wind.x, 0f, wind.y) * WindRules.Drift(seconds);
    }
}

// The grey puff at its mouth: low-poly, like the rest of the smoke. Gives away where it stands.
public static class MortarSmoke
{
    private static ParticleSystem puffs;

    public static void Puff(Vector3 muzzle, Vector3 way)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        if (puffs == null)
        {
            // "Cloud": it stays in the film of the last kill.
            puffs = FireNoise.Drawer(null, "Mortar Smoke Cloud", FireNoise.Puff, 60, 0.05f);
            ParticleSystem.MainModule main = puffs.main;
            main.loop = true;
            main.startRotation3D = true;
            main.gravityModifier = -0.02f;
            FireNoise.Thins(puffs, 0.4f, 1.6f);
            ParticleSystem.LimitVelocityOverLifetimeModule slows = puffs.limitVelocityOverLifetime;
            slows.enabled = true;
            slows.limit = 0.35f;
            slows.dampen = 0.16f;
            puffs.Play();
        }

        // Off with the wind: he can see which way.
        Vector2 wind = FortificationManager.Instance != null ? FortificationManager.Instance.Wind : Vector2.zero;
        ParticleSystem.VelocityOverLifetimeModule blown = puffs.velocityOverLifetime;
        blown.enabled = true;
        blown.space = ParticleSystemSimulationSpace.World;
        blown.x = wind.x * 1.8f;
        blown.y = 0f;
        blown.z = wind.y * 1.8f;

        for (int i = 0; i < 9; i++)
        {
            float grey = Random.Range(0.42f, 0.6f);

            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = muzzle + Random.insideUnitSphere * 0.06f,
                velocity = way * Random.Range(1.2f, 4.5f) + Random.insideUnitSphere * 0.7f,
                startSize = Random.Range(0.22f, 0.5f),
                startLifetime = Random.Range(0.9f, 1.9f),
                startColor = new Color(grey, grey * 0.98f, grey * 0.93f, 0.6f),
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f))
            }, 1);
        }
    }
}
