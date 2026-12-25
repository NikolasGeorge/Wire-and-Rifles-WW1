using System.Collections.Generic;
using UnityEngine;

// The flamethrower's charged shot (FlameRules), his own and other people's: a ball of flame that
// flies with a tail behind it and bursts where it lands. To look at and to hear only; the server
// says whom it hits and lays the fire that stays.
public class FlameBolt : MonoBehaviour
{
    private Vector3 from, to;
    private float began, seconds, burstAt = -1f;
    private bool lands;
    private ParticleSystem ball, tail, burst;
    private Light glow;

    // lands: on something or somebody, else it burns out at the end of its way.
    public static void Fly(Vector3 from, Vector3 to, float seconds, bool lands, Team whose, bool own)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        FlameBolt bolt = new GameObject("FlameBolt").AddComponent<FlameBolt>();
        bolt.transform.SetPositionAndRotation(from, Quaternion.LookRotation((to - from).sqrMagnitude > 0.001f ? to - from : Vector3.forward));
        bolt.from = from;
        bolt.to = to;
        bolt.seconds = Mathf.Max(0.05f, seconds);
        bolt.lands = lands;
        bolt.began = Time.time;
        bolt.Make(whose == Team.AlliedPowers, own);
    }

    private void Make(bool allied, bool own)
    {
        ball = Tongues("Ball", transform, allied, 0.35f, 0.62f, 0.12f, 0.2f, false);
        Rate(ball, 90f, 0f);
        Shape(ball, 0.09f);
        ball.Play();

        tail = Tongues("Tail", transform, allied, 0.22f, 0.5f, 0.22f, 0.42f, true);
        Rate(tail, 0f, 3.5f);
        Shape(tail, 0.07f);
        tail.Play();

        burst = Tongues("Burst", transform, allied, 0.45f, 1.05f, 0.25f, 0.6f, true);
        ParticleSystem.MainModule main = burst.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 6f);
        main.gravityModifier = -0.15f;
        Rate(burst, 0f, 0f);
        Shape(burst, 0.2f);

        // What leaves the lance with it.
        ParticleSystem mouth = Tongues("Mouth", null, allied, 0.18f, 0.5f, 0.1f, 0.22f, true);
        mouth.transform.SetPositionAndRotation(from, transform.rotation);
        main = mouth.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 13f);
        ParticleSystem.ShapeModule cone = mouth.shape;
        cone.shapeType = ParticleSystemShapeType.Cone;
        cone.angle = 9f;
        cone.radius = 0.03f;
        Rate(mouth, 0f, 0f);
        mouth.Emit(16);
        Destroy(mouth.gameObject, 1f);

        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.type = LightType.Point;
        glow.color = FirePaint.Light(allied);
        glow.range = 9f;
        glow.intensity = 6f;
        glow.shadows = LightShadows.None;
        Sound(from, own, 1.15f, 1f);
    }

    // Recordings: the flamethrower's own start, sharper as it leaves and deeper where it lands.
    private static void Sound(Vector3 at, bool own, float pitch, float loud)
    {
        WeaponSounds library = WeaponSounds.Load();
        WeaponSounds.Gun sounds = library != null ? library.Get(WeaponId.Flamethrower) : null;

        if (sounds == null || sounds.fire.Length == 0 || sounds.fire[0] == null)
        {
            return;
        }

        var made = new GameObject("Flame shot");
        made.transform.position = at;
        AudioSource voice = made.AddComponent<AudioSource>();
        voice.spatialBlend = own ? 0f : 1f;
        voice.minDistance = 5f;
        voice.maxDistance = 120f;
        FireNoise.DieAway(voice);
        voice.dopplerLevel = 0f;
        voice.pitch = pitch;
        voice.clip = sounds.fire[0];
        voice.volume = Mathf.Clamp01(sounds.volume * loud * GameSettings.Volume(SoundCategory.Weapons));
        voice.Play();
        Destroy(made, sounds.fire[0].length / pitch + 0.2f);
    }

    private void Update()
    {
        if (burstAt >= 0f)
        {
            glow.intensity = Mathf.Lerp(lands ? 9f : 3f, 0f, (Time.time - burstAt) / 0.4f);
            return;
        }

        float t = (Time.time - began) / seconds;
        transform.position = Vector3.Lerp(from, to, t);

        if (t < 1f)
        {
            return;
        }

        burstAt = Time.time;
        ball.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        tail.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        burst.Emit(lands ? 26 : 8);
        if (lands) Sound(to, false, 0.75f, 0.8f);
        Destroy(gameObject, 1.2f);
    }

    public static ParticleSystem Tongues(string name, Transform under, bool allied, float small, float large, float shortest, float longest, bool stays)
    {
        var part = new GameObject(name);
        if (under != null) part.transform.SetParent(under, false);
        ParticleSystem system = part.AddComponent<ParticleSystem>();
        system.Stop();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = stays ? ParticleSystemSimulationSpace.World : ParticleSystemSimulationSpace.Local;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(small, large);
        main.startLifetime = new ParticleSystem.MinMaxCurve(shortest, longest);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(FirePaint.Outer(allied, 0.4f), FirePaint.Inner(allied, 0.8f));
        main.maxParticles = 160;
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0.1f)));
        ParticleSystemRenderer look = part.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.World;
        look.mesh = FireCreepFx.Tongue;
        look.sharedMaterial = FireNoise.Paint;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return system;
    }

    public static void Rate(ParticleSystem system, float perSecond, float perMetre)
    {
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = perSecond;
        emission.rateOverDistance = perMetre;
    }

    private static void Shape(ParticleSystem system, float radius)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
    }
}

// The flame that swells at the mouth of the lance while the shot is being charged: a small one at
// first, then a ball that spits sparks: ready. Fed every frame; left alone it is gone.
public class FlameCharge : MonoBehaviour
{
    private static readonly Dictionary<Transform, FlameCharge> lit = new Dictionary<Transform, FlameCharge>();

    private Transform gun;
    private ParticleSystem flame, sparks;
    private Light glow;
    private AudioSource hiss;
    private float share, fedAt, volume;
    private bool full;

    public static FlameCharge Feed(Transform gun, Vector3 mouth, float share, bool own, Team whose)
    {
        if (gun == null || FrontAmbience.Headless)
        {
            return null;
        }

        if (!lit.TryGetValue(gun, out FlameCharge charge) || charge == null)
        {
            charge = new GameObject("FlameCharge").AddComponent<FlameCharge>();
            charge.gun = gun;
            charge.Make(own, whose == Team.AlliedPowers);
            lit[gun] = charge;
        }

        charge.transform.position = mouth;
        charge.share = share;
        charge.fedAt = Time.time;
        charge.Show();
        return charge;
    }

    private void Make(bool own, bool allied)
    {
        flame = FlameBolt.Tongues("Flame", transform, allied, 0.05f, 0.09f, 0.1f, 0.2f, false);
        FlameBolt.Rate(flame, 60f, 0f);
        ParticleSystem.ShapeModule shape = flame.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.02f;
        flame.Play();

        sparks = FlameBolt.Tongues("Sparks", transform, allied, 0.012f, 0.03f, 0.15f, 0.35f, true);
        ParticleSystem.MainModule main = sparks.main;
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f);
        FlameBolt.Rate(sparks, 0f, 0f);
        shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.04f;
        sparks.Play();

        glow = gameObject.AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = FirePaint.Light(allied);
        glow.range = 4f;
        glow.shadows = LightShadows.None;

        WeaponSounds library = WeaponSounds.Load();
        WeaponSounds.Gun sounds = library != null ? library.Get(WeaponId.Flamethrower) : null;

        if (sounds != null && sounds.fire.Length >= 2 && sounds.fire[1] != null)
        {
            hiss = gameObject.AddComponent<AudioSource>();
            hiss.spatialBlend = own ? 0f : 1f;
            hiss.minDistance = 2f;
            hiss.maxDistance = 45f;
            FireNoise.DieAway(hiss);
            hiss.dopplerLevel = 0f;
            hiss.loop = true;
            hiss.clip = sounds.fire[1];
            volume = sounds.volume;
            hiss.volume = 0f;
            hiss.Play();
        }
    }

    private void Show()
    {
        ParticleSystem.MainModule main = flame.main;
        float large = Mathf.Lerp(0.04f, 0.13f, share);
        main.startSize = new ParticleSystem.MinMaxCurve(large * 0.7f, large * 1.3f);
        glow.intensity = Mathf.Lerp(0.4f, 3.2f, share) * (0.8f + 0.4f * Mathf.PerlinNoise(Time.time * 15f, 0.7f));

        if (hiss != null)
        {
            hiss.pitch = Mathf.Lerp(0.6f, 1.5f, share);
            hiss.volume = volume * Mathf.Lerp(0.12f, 0.4f, share) * GameSettings.Volume(SoundCategory.Weapons);
        }

        // Ready: seen and heard.
        if (share >= 1f != full)
        {
            full = share >= 1f;
            FlameBolt.Rate(sparks, full ? 45f : 0f, 0f);
            if (full) sparks.Emit(14);
        }
    }

    private void LateUpdate()
    {
        if (gun == null || Time.time > fedAt + 0.06f + Time.deltaTime)
        {
            Destroy(gameObject);
        }
    }

    private void OnDestroy()
    {
        if (!ReferenceEquals(gun, null) && lit.TryGetValue(gun, out FlameCharge charge) && ReferenceEquals(charge, this))
        {
            lit.Remove(gun);
        }
    }
}
