using System.Collections.Generic;
using UnityEngine;

// The Flame Trooper's fire, his own and other people's: low-poly tongues of flame that fly
// out of the lance and grow, with a light and the roar of it (WeaponSounds, Flamethrower:
// start, loop and end). Fed with every tick it burns (ten a second); left alone it goes
// out by itself. To look at only: what burns is the server's (BoltActionRifle).
public class FlameJet : MonoBehaviour
{
    private const float Keeps = 0.18f;  // seconds without being fed
    private const float Speed = 22f;

    // It opens out to FlameRules.EndRadius, in ever larger tongues (the user's wish): thin where
    // it leaves the lance, a cloud of fire at its end.
    private const float Opens = 6.4f; // degrees off its middle

    private static readonly Dictionary<Transform, FlameJet> lit = new Dictionary<Transform, FlameJet>();
    private static Material paint;

    private Transform gun;
    private Vector3 mouth, way; // in the gun's axes
    private float until;
    private bool goingOut;
    private ParticleSystem fire;
    private Light glow;
    private AudioSource roar;
    private WeaponSounds.Gun sounds;

    // onFilm: a stand-in's, without light or sound in the world of today. Returns it if it is new.
    public static FlameJet Feed(Transform gun, Vector3 muzzle, Vector3 direction, float reach, bool own, Team whose, bool onFilm = false)
    {
        if (gun == null || FrontAmbience.Headless || direction.sqrMagnitude < 0.0001f)
        {
            return null;
        }

        FlameJet made = null;

        if (!lit.TryGetValue(gun, out FlameJet jet) || jet == null || jet.goingOut)
        {
            made = jet = new GameObject("FlameJet").AddComponent<FlameJet>();
            jet.gun = gun;
            jet.Light(own, whose == Team.AlliedPowers, onFilm);
            lit[gun] = jet;
        }

        jet.mouth = gun.InverseTransformPoint(muzzle);
        jet.way = gun.InverseTransformDirection(direction.normalized);
        jet.until = Time.time + Keeps;
        ParticleSystem.MainModule main = jet.fire.main;
        float seconds = Mathf.Clamp(reach, 1.5f, WeaponProfiles.FlameRange) / Speed;
        main.startLifetime = new ParticleSystem.MinMaxCurve(seconds * 0.8f, seconds * 1.1f);
        jet.Follow();

        if (jet.core != null)
        {
            main = jet.core.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(seconds * 0.22f, seconds * 0.4f);
        }

        return made;
    }

    // The Allies': blue where it leaves the lance (FirePaint).
    private ParticleSystem core;

    private void Light(bool own, bool allied, bool onFilm)
    {
        if (paint == null)
        {
            paint = new Material(Shader.Find("Sprites/Default"));
        }

        fire = Stream(gameObject, allied ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.7f, 0.07f), new Color(1f, 0.93f, 0.42f)) : new ParticleSystem.MinMaxGradient(new Color(1f, 0.42f, 0.06f), new Color(1f, 0.74f, 0.16f)), 120f, 1f, allied);

        if (allied)
        {
            var blue = new GameObject("Blue");
            blue.transform.SetParent(transform, false);
            core = Stream(blue, new ParticleSystem.MinMaxGradient(FirePaint.Blue(0f), FirePaint.Blue(1f)), 16f, 0.46f, true);
        }

        if (!onFilm)
        {
            LightAndRoar(own, allied);
            return;
        }

        // Seen by the film's camera only, which does not draw every frame.
        foreach (ParticleSystem stream in GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = stream.main;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        }
    }

    private static ParticleSystem Stream(GameObject on, ParticleSystem.MinMaxGradient colours, float rate, float large, bool allied)
    {
        ParticleSystem fire = on.AddComponent<ParticleSystem>();
        fire.Stop();
        ParticleSystem.MainModule main = fire.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = new ParticleSystem.MinMaxCurve(Speed * 0.9f, Speed * 1.1f);
        main.startSize = new ParticleSystem.MinMaxCurve(1.05f * large, 2.1f * large);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = colours;
        main.gravityModifier = -0.12f;
        main.maxParticles = 220;
        ParticleSystem.EmissionModule emission = fire.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = fire.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = Opens;
        shape.radius = 0.02f;
        ParticleSystem.SizeOverLifetimeModule size = fire.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.06f), new Keyframe(0.25f, 0.28f), new Keyframe(0.6f, 0.68f), new Keyframe(0.9f, 1f), new Keyframe(1f, 0.85f)));
        ParticleSystem.ColorOverLifetimeModule colour = fire.colorOverLifetime;
        colour.enabled = true;
        var fade = new Gradient();
        // The Allies' stays yellow to its end.
        fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(allied ? new Color(1f, 0.95f, 0.8f) : new Color(1f, 0.8f, 0.7f), 0.7f), new GradientColorKey(allied ? new Color(0.5f, 0.42f, 0.3f) : new Color(0.35f, 0.25f, 0.22f), 1f) },
            new[] { new GradientAlphaKey(0.95f, 0f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) });
        colour.color = fade;
        ParticleSystem.RotationOverLifetimeModule turn = fire.rotationOverLifetime;
        turn.enabled = true;
        turn.z = new ParticleSystem.MinMaxCurve(-4f, 4f);
        ParticleSystemRenderer look = on.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.World;
        look.mesh = FireCreepFx.Tongue;
        look.sharedMaterial = paint;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        fire.Play();
        return fire;
    }

    private void LightAndRoar(bool own, bool allied)
    {
        glow = new GameObject("Glow").AddComponent<Light>();
        glow.transform.SetParent(transform, false);
        glow.transform.localPosition = Vector3.forward * 3f;
        glow.type = LightType.Point;
        glow.color = allied ? FirePaint.Light(true) : new Color(1f, 0.55f, 0.2f);
        glow.range = 11f;
        glow.shadows = LightShadows.None;

        WeaponSounds library = WeaponSounds.Load();
        sounds = library != null ? library.Get(WeaponId.Flamethrower) : null;

        if (sounds != null && sounds.fire.Length >= 3)
        {
            roar = gameObject.AddComponent<AudioSource>();
            roar.spatialBlend = own ? 0f : 1f;
            roar.minDistance = 4f;
            roar.maxDistance = 90f;
            FireNoise.DieAway(roar);
            roar.dopplerLevel = 0f;
            roar.loop = true;
            roar.clip = sounds.fire[1];
            roar.volume = Loudness;
            roar.Play();
            roar.PlayOneShot(sounds.fire[0]);
        }
    }

    private float Loudness => sounds.volume * GameSettings.Volume(SoundCategory.Weapons);

    private void Follow()
    {
        if (gun != null)
        {
            transform.SetPositionAndRotation(gun.TransformPoint(mouth), Quaternion.LookRotation(gun.TransformDirection(way)));
        }
    }

    private void LateUpdate()
    {
        if (goingOut)
        {
            return;
        }

        Follow();
        if (glow != null) glow.intensity = 5f + Mathf.PerlinNoise(Time.time * 14f, 0.3f) * 4f;

        if (gun != null && gun.gameObject.activeInHierarchy && Time.time < until)
        {
            return;
        }

        goingOut = true;
        fire.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        if (core != null) core.Stop(false, ParticleSystemStopBehavior.StopEmitting);
        if (glow != null) glow.enabled = false;

        if (roar != null)
        {
            roar.Stop();
            roar.PlayOneShot(sounds.fire[2]);
        }

        Destroy(gameObject, 2.5f);
    }

    private void OnDestroy()
    {
        // `gun` may be gone by now, its key is not.
        if (!ReferenceEquals(gun, null) && lit.TryGetValue(gun, out FlameJet jet) && ReferenceEquals(jet, this))
        {
            lit.Remove(gun);
        }
    }
}
