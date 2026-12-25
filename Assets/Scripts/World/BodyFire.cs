using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// What burns is to be feared (the user's wish): flames that climb all over a man, the roar of
// them, sparks and black smoke over him, and he burns on where he falls until he is black.
// To look at and to hear only; the damage is the server's (BurnRules).

// Whose fire it is can be seen (the user's wish): the Allies' is yellow with blue at its foot,
// the Central Powers' orange and red.
public static class FirePaint
{
    public static Color Outer(bool allied, float roll) => allied
        ? new Color(1f, Mathf.Lerp(0.78f, 0.92f, roll), Mathf.Lerp(0.05f, 0.16f, roll), 0.85f) : new Color(1f, Mathf.Lerp(0.24f, 0.44f, roll), 0.04f, 0.85f);
    public static Color Inner(bool allied, float roll) => allied
        ? new Color(1f, Mathf.Lerp(0.9f, 0.97f, roll), Mathf.Lerp(0.36f, 0.6f, roll), 0.9f) : new Color(1f, Mathf.Lerp(0.62f, 0.78f, roll), 0.12f, 0.9f);
    // Grey in it, and only here and there (the user's wish).
    public static Color Blue(float roll) => new Color(Mathf.Lerp(0.34f, 0.47f, roll), Mathf.Lerp(0.43f, 0.56f, roll), Mathf.Lerp(0.6f, 0.7f, roll), 0.72f);
    public static Color Light(bool allied) => allied ? new Color(1f, 0.83f, 0.46f) : new Color(1f, 0.5f, 0.17f);
}

// The noise, the light, the sparks and the smoke of a fire: a man's or the ground's.
public class FireNoise : MonoBehaviour
{
    public float Strength { get; set; }

    private static Material paint;
    private static Mesh puff, blaze;
    private Light glow;
    private AudioSource roar;
    private ParticleSystem sparks, smoke;
    private float bright, loud, sparksAt, smokeAt, beat;

    public static Material Paint => paint != null ? paint : paint = new Material(Shader.Find("Sprites/Default"));

    // A flame: twisted, bright at its foot, burnt out and nearly gone at its tip.
    public static Mesh Blaze => blaze != null ? blaze : blaze = BlazeMesh();

    private static Mesh BlazeMesh()
    {
        const int sides = 6;
        (float up, float wide, float aside, Color colour)[] rings =
        {
            (0f, 0.2f, 0f, new Color(1f, 1f, 1f, 0.75f)), (0.13f, 0.36f, 0.01f, new Color(1f, 1f, 1f, 1f)), (0.32f, 0.38f, 0.05f, new Color(1f, 0.92f, 0.9f, 0.95f)),
            (0.54f, 0.26f, 0.08f, new Color(1f, 0.8f, 0.7f, 0.86f)), (0.76f, 0.13f, 0.03f, new Color(0.92f, 0.58f, 0.5f, 0.66f)), (1f, 0.004f, 0.1f, new Color(0.7f, 0.3f, 0.3f, 0.2f))
        };
        var points = new System.Collections.Generic.List<Vector3>();
        var colours = new System.Collections.Generic.List<Color>();
        var order = new System.Collections.Generic.List<int>();

        for (int r = 0; r < rings.Length; r++)
        for (int i = 0; i < sides; i++)
        {
            float angle = (i + r * 0.5f) * Mathf.PI * 2f / sides;
            points.Add(new Vector3(Mathf.Cos(angle) * rings[r].wide + rings[r].aside, rings[r].up, Mathf.Sin(angle) * rings[r].wide));
            colours.Add(rings[r].colour);
        }

        for (int r = 0; r < rings.Length - 1; r++)
        for (int i = 0; i < sides; i++)
        {
            int a = r * sides + i, b = r * sides + (i + 1) % sides, c = a + sides, d = b + sides;
            order.AddRange(new[] { a, c, b, b, c, d });
        }

        return new Mesh { name = "Blaze", vertices = points.ToArray(), colors32 = System.Array.ConvertAll(colours.ToArray(), c => (Color32)c), triangles = order.ToArray() };
    }

    // heard: metres; 0 = by himself alone, everywhere.
    public static FireNoise At(Transform on, Vector3 offset, float lit, float brightness, float loudness, float heard, bool allied)
    {
        var made = new GameObject("Fire noise").AddComponent<FireNoise>();
        made.transform.SetParent(on, false);
        made.transform.localPosition = offset;
        made.bright = brightness;
        made.loud = loudness;
        made.beat = Random.value * 50f;

        if (lit > 0f)
        {
            made.glow = made.gameObject.AddComponent<Light>();
            made.glow.type = LightType.Point;
            made.glow.range = lit;
            made.glow.intensity = 0f;
            made.glow.shadows = LightShadows.None;
        }

        // Recordings: the start and the loop of the flamethrower.
        WeaponSounds library = WeaponSounds.Load();
        WeaponSounds.Gun sounds = library != null ? library.Get(WeaponId.Flamethrower) : null;

        if (sounds != null && sounds.fire.Length >= 2 && sounds.fire[1] != null)
        {
            made.roar = made.gameObject.AddComponent<AudioSource>();
            made.roar.spatialBlend = heard > 0f ? 1f : 0f;
            made.roar.minDistance = 2.5f;
            made.roar.maxDistance = Mathf.Max(3f, heard);
            DieAway(made.roar);
            made.roar.dopplerLevel = 0f;
            made.roar.loop = true;
            made.roar.clip = sounds.fire[1];
            made.roar.pitch = 0.78f;
            made.roar.volume = 0f;
            made.roar.time = Random.value * sounds.fire[1].length * 0.9f;
            made.roar.Play();
            if (sounds.fire[0] != null) made.roar.PlayOneShot(sounds.fire[0], 1f);
        }

        made.Of(allied);
        return made;
    }

    // Gone at maxDistance. Unity's own curve only stops falling there: every fire was heard
    // all over the map, faintly.
    public static void DieAway(AudioSource source)
    {
        float near = source.minDistance, far = source.maxDistance, left = near / far;
        float[] times = { 1f, 1.5f, 2.2f, 3.5f, 6f, 11f };
        var keys = new List<Keyframe>();

        foreach (float d in times)
        {
            if (near * d < far * 0.95f) keys.Add(Key(near * d));
        }

        keys.Add(Key(far));
        source.rolloffMode = AudioRolloffMode.Custom;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, new AnimationCurve(keys.ToArray()));

        Keyframe Key(float metres)
        {
            float falls = -near * far / (metres * metres) / (1f - left);
            return new Keyframe(metres / far, (near / metres - left) / (1f - left), metres <= near ? 0f : falls, falls);
        }
    }

    // Whose it is.
    public void Of(bool allied)
    {
        ofAllies = allied;
        if (glow != null) glow.color = FirePaint.Light(allied);
        if (sparks == null) return;
        ParticleSystem.MainModule main = sparks.main;
        main.startColor = allied ? new ParticleSystem.MinMaxGradient(new Color(1f, 0.74f, 0.2f), new Color(1f, 0.96f, 0.6f)) : new ParticleSystem.MinMaxGradient(new Color(1f, 0.45f, 0.08f), new Color(1f, 0.85f, 0.35f));
    }

    private bool ofAllies;

    public void Sparks(float perSecond, float radius)
    {
        sparksAt = perSecond;
        sparks = Drawer("Sparks", FireCreepFx.Tongue, 120, radius);
        ParticleSystem.MainModule main = sparks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
        Of(ofAllies);
        main.gravityModifier = -0.22f;
        ParticleSystem.NoiseModule drift = sparks.noise;
        drift.enabled = true;
        drift.strength = 0.9f;
        drift.frequency = 0.8f;
        sparks.Play();
    }

    public static Mesh Puff => puff != null ? puff : puff = PuffMesh();

    public void Smoke(float perSecond, float radius, float size)
    {
        smokeAt = perSecond;
        smoke = Drawer("Smoke Cloud", Puff, 60, radius);
        ParticleSystem.MainModule main = smoke.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.3f, 2.2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(size * 0.7f, size * 1.25f);
        main.startRotation3D = true;
        main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.05f, 0.045f, 0.04f, 0.72f), new Color(0.12f, 0.11f, 0.1f, 0.5f));
        main.gravityModifier = -0.14f;
        Thins(smoke, 0.35f, 1.5f);
        smoke.Play();
    }

    // Grows from so many times its size to so many, and is gone.
    public static void Thins(ParticleSystem smoke, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule grow = smoke.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, from), new Keyframe(1f, to)));
        ParticleSystem.ColorOverLifetimeModule fade = smoke.colorOverLifetime;
        fade.enabled = true;
        var thin = new Gradient();
        thin.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        fade.color = thin;
    }

    private ParticleSystem Drawer(string name, Mesh mesh, int most, float radius) => Drawer(transform, name, mesh, most, radius);

    public static ParticleSystem Drawer(Transform on, string name, Mesh mesh, int most, float radius)
    {
        var part = new GameObject(name);
        part.transform.SetParent(on, false);
        part.transform.rotation = Quaternion.identity;
        ParticleSystem system = part.AddComponent<ParticleSystem>();
        system.Stop();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = most;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        shape.scale = new Vector3(1f, 0.25f, 1f);
        ParticleSystemRenderer look = part.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.World;
        look.mesh = mesh;
        look.sharedMaterial = Paint;
        look.shadowCastingMode = ShadowCastingMode.Off;
        return system;
    }

    // Twenty flat faces, lit from above by their own colours.
    private static Mesh PuffMesh()
    {
        const float g = 1.618f;
        Vector3[] corner = { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
        int[] face = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
        var points = new Vector3[face.Length];
        var colours = new Color[face.Length];
        var order = new int[face.Length];

        for (int i = 0; i < face.Length; i++)
        {
            points[i] = corner[face[i]].normalized * 0.5f;
            order[i] = i;
        }

        for (int i = 0; i < face.Length; i += 3)
        {
            float up = (points[i] + points[i + 1] + points[i + 2]).normalized.y;
            colours[i] = colours[i + 1] = colours[i + 2] = Color.white * Mathf.Lerp(0.55f, 1f, up * 0.5f + 0.5f) + new Color(0f, 0f, 0f, 1f);
        }

        return new Mesh { name = "Smoke puff", vertices = points, colors32 = System.Array.ConvertAll(colours, c => (Color32)c), triangles = order };
    }

    private void Update()
    {
        float strength = Mathf.Clamp01(Strength);

        if (glow != null)
        {
            glow.intensity = bright * strength * (0.65f + 0.5f * Mathf.PerlinNoise(Time.time * 11f, beat));
        }

        if (roar != null)
        {
            roar.volume = loud * strength * (0.8f + 0.25f * Mathf.PerlinNoise(Time.time * 5f, beat + 9f)) * GameSettings.Volume(SoundCategory.Effects);
        }

        if (sparks != null)
        {
            ParticleSystem.EmissionModule emission = sparks.emission;
            emission.rateOverTime = sparksAt * strength;
        }

        if (smoke != null)
        {
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.rateOverTime = smokeAt * strength;
        }
    }
}

// Flames on a man the fire has caught: players and the men at the bunker windows. Lit again =
// burns longer, not twice.
[DefaultExecutionOrder(400)]
public class BodyFireFx : MonoBehaviour
{
    private struct Lick
    {
        public Transform bone, to;
        public float along, out_, round, size, beat;
        public bool inner, blue;
    }

    private static readonly Dictionary<Transform, BodyFireFx> burning = new Dictionary<Transform, BodyFireFx>();

    private readonly List<Lick> licks = new List<Lick>();
    private readonly List<(Renderer part, Material[] own)> skin = new List<(Renderer, Material[])>();
    private Transform man, hips;
    private System.Func<bool> standing;
    private float since, until, fellAt = -1f, charred;
    private bool allied;
    private Vector3 was, drift;
    private ParticleSystem fire;
    private ParticleSystem.Particle[] drawn;
    private FireNoise noise;

    // standing: false once he is down or dead, he then burns on where he lies.
    // whose: who lit him. onFilm: a stand-in's, without light or sound in the world of today.
    // Returns the flames if they are new.
    public static Renderer Attach(Transform man, float seconds, Team whose, System.Func<bool> standing, bool onFilm = false)
    {
        if (man == null || seconds <= 0f || FrontAmbience.Headless)
        {
            return null;
        }

        if (burning.TryGetValue(man, out BodyFireFx old) && old != null)
        {
            if (old.fellAt < 0f)
            {
                old.until = Mathf.Max(old.until, Time.time + seconds);
                old.allied = whose == Team.AlliedPowers;
                if (old.noise != null) old.noise.Of(old.allied);
            }

            return null; // the dead burn no longer than they do
        }

        SoldierAnimationDriver driver = man.GetComponentInChildren<SoldierAnimationDriver>(true);

        if (driver == null || driver.animator == null || !driver.animator.isHuman || driver.animator.GetBoneTransform(HumanBodyBones.Hips) == null)
        {
            return null;
        }

        BodyFireFx fx = new GameObject("BodyFireFx").AddComponent<BodyFireFx>();
        fx.man = man;
        fx.standing = standing;
        fx.allied = whose == Team.AlliedPowers;
        fx.since = Time.time;
        fx.until = Time.time + seconds;
        burning[man] = fx;
        fx.Light(driver.animator, onFilm);
        return fx.fire.GetComponent<Renderer>();
    }

    private void Light(Animator animator, bool onFilm)
    {
        Transform Bone(HumanBodyBones bone) => animator.GetBoneTransform(bone);
        hips = Bone(HumanBodyBones.Hips);
        was = hips.position;

        // Root of all of him: what he wears hangs on his bones.
        Transform whole = animator.transform;
        while (whole.parent != null && whole.parent != man && whole.parent.GetComponentInChildren<SkinnedMeshRenderer>(true) != null && whole.parent.GetComponent<PlayerNetworkSetup>() == null && whole.name != "SoldierModelRig") whole = whole.parent;

        foreach (Renderer part in whole.GetComponentsInChildren<Renderer>(true))
        {
            if (!(part is ParticleSystemRenderer)) skin.Add((part, part.sharedMaterials));
        }

        // Where it burns, how many flames and how large.
        (HumanBodyBones from, HumanBodyBones to, int many, float off, float size)[] places =
        {
            (HumanBodyBones.Hips, HumanBodyBones.Chest, 7, 0.17f, 0.4f), (HumanBodyBones.Chest, HumanBodyBones.Head, 9, 0.2f, 0.46f), (HumanBodyBones.Neck, HumanBodyBones.Head, 5, 0.11f, 0.36f),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 3, 0.05f, 0.36f), (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 3, 0.05f, 0.36f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 2, 0.04f, 0.3f), (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 2, 0.04f, 0.3f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 4, 0.08f, 0.42f), (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 4, 0.08f, 0.42f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 3, 0.06f, 0.34f), (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 3, 0.06f, 0.34f)
        };

        foreach (var place in places)
        for (int i = 0; i < place.many; i++)
        {
            if (Bone(place.from) == null || Bone(place.to) == null) continue;
            var lick = new Lick { bone = Bone(place.from), to = Bone(place.to), along = (i + Random.value) / place.many, out_ = place.off, round = i * 137.5f + Random.value * 40f, size = place.size * Random.Range(0.75f, 1.2f), beat = Random.value * 9f };
            licks.Add(lick);
            lick.inner = true;
            lick.size *= 0.56f;
            lick.out_ *= 1.12f;
            lick.beat += 2.4f;
            licks.Add(lick);

            // A small one low about the foot of a few, only of the Allies' fire.
            if (licks.Count % 5 != 0) continue;
            lick.inner = false;
            lick.blue = true;
            lick.size *= 0.9f;
            lick.out_ *= 1.1f;
            lick.round += 24f;
            lick.beat += 1.7f;
            licks.Add(lick);
        }

        drawn = new ParticleSystem.Particle[licks.Count];
        var part2 = new GameObject("Flames");
        part2.transform.SetParent(transform, false);
        fire = part2.AddComponent<ParticleSystem>();
        fire.Stop();
        ParticleSystem.MainModule main = fire.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = licks.Count + 1;
        ParticleSystem.EmissionModule emission = fire.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = fire.shape;
        shape.enabled = false;
        ParticleSystemRenderer look = part2.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.World;
        look.mesh = FireNoise.Blaze;
        look.sharedMaterial = FireNoise.Paint;
        look.shadowCastingMode = ShadowCastingMode.Off;

        transform.position = hips.position;

        if (onFilm)
        {
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
        }
        else
        {
            noise = FireNoise.At(transform, Vector3.up * 0.35f, 7f, 4.5f, 0.85f, 45f, allied);
            noise.Sparks(34f, 0.35f);
            noise.Smoke(13f, 0.28f, 0.55f);
            noise.transform.localPosition = Vector3.up * 0.55f;
        }

        LateUpdate();
    }

    private void LateUpdate()
    {
        if (hips == null)
        {
            Destroy(gameObject);
            return;
        }

        bool up = man != null && (standing == null || standing());

        // Burnt out: the living are their own colour again. Who lies there stays black, till he is
        // brought round or another man takes the post in his body.
        if (Time.time >= until && fellAt < 0f)
        {
            Char(0f);
            Destroy(gameObject);
            return;
        }

        if (!up && fellAt < 0f)
        {
            fellAt = Time.time;
            until = Time.time + BurnRules.BodySeconds;
        }
        else if (up && fellAt >= 0f)
        {
            // Got up again: it is out, and he is his own colour.
            Char(0f);
            Destroy(gameObject);
            return;
        }

        if (Time.time >= until)
        {
            if (fire.gameObject.activeSelf)
            {
                Char(1f);
                fire.gameObject.SetActive(false);
                if (noise != null) noise.gameObject.SetActive(false);
            }

            return;
        }

        bool shown = hips.gameObject.activeInHierarchy;
        transform.position = hips.position;
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        drift = Vector3.Lerp(drift, Vector3.ClampMagnitude((hips.position - was) / dt, 8f), 1f - Mathf.Exp(-6f * dt));
        was = hips.position;

        // It takes hold of him, climbs, and dies down at the end.
        float grown = Mathf.Clamp01((Time.time - since) / 0.5f) * Mathf.Lerp(0.75f, 1.2f, (Time.time - since) / BurnRules.WorstAfter);
        float fade = Mathf.Clamp01((until - Time.time) / (fellAt >= 0f ? 3f : 0.9f));
        if (noise != null) noise.Strength = shown ? fade : 0f;

        if (fellAt >= 0f)
        {
            Char(Mathf.Lerp(0.6f, 1f, (Time.time - fellAt) / BurnRules.CharSeconds));
        }
        else
        {
            // Darker already while he stands in it.
            Char(0.6f * Mathf.Clamp01((Time.time - since) / BurnRules.WorstAfter) * fade);
        }

        int count = 0;

        for (int i = 0; shown && i < licks.Count; i++)
        {
            Lick lick = licks[i];
            if (lick.bone == null || lick.to == null || (lick.blue && !allied)) continue;
            Vector3 limb = lick.to.position - lick.bone.position;
            Vector3 off = Vector3.ProjectOnPlane(Quaternion.Euler(0f, lick.round, 0f) * Vector3.forward, limb.sqrMagnitude > 0.0001f ? limb.normalized : Vector3.up);
            float time = Time.time + lick.beat;

            // Each runs up a little way, dies and begins again.
            float run = Mathf.Repeat(time * 1.7f, 1f), swell = Mathf.Sin(Mathf.PI * run);
            Vector3 at = lick.bone.position + limb * lick.along + off.normalized * lick.out_ + Vector3.up * (lick.blue ? run * 0.06f - 0.13f : run * 0.2f - 0.1f);
            Vector3 lean = (Vector3.up - drift * 0.16f + off * 0.12f + new Vector3(Mathf.Sin(time * 5.3f), 0f, Mathf.Cos(time * 4.1f)) * 0.14f).normalized;
            float size = lick.size * grown * (0.45f + 0.75f * swell) * Mathf.Lerp(0.35f, 1f, fade);
            float roll = 0.5f + 0.5f * Mathf.Sin(lick.beat * 7f);
            Color colour = lick.blue ? FirePaint.Blue(roll) : lick.inner ? FirePaint.Inner(allied, roll) : FirePaint.Outer(allied, roll);
            // Those before him let him be seen in it.
            colour.a *= Mathf.Clamp01(swell * 2.5f) * Mathf.Clamp01(fade * 2f) * 0.88f;

            drawn[count++] = new ParticleSystem.Particle
            {
                position = at,
                startSize3D = new Vector3(size * 0.5f, size * (lick.blue ? 1.2f : 1.7f), size * 0.5f),
                rotation3D = (Quaternion.FromToRotation(Vector3.up, lean) * Quaternion.Euler(0f, lick.round + time * 60f, 0f)).eulerAngles,
                startColor = colour,
                startLifetime = 10f,
                remainingLifetime = 10f
            };
        }

        fire.SetParticles(drawn, count);
    }

    // Black, all he wears too. Over his own colours, which stay what they are.
    private void Char(float share)
    {
        share = Mathf.Clamp01(share);
        if (Mathf.Abs(share - charred) < (share <= 0f || share >= 1f ? 0.0001f : 0.04f)) return;
        charred = share;
        var block = new MaterialPropertyBlock();

        foreach ((Renderer part, Material[] own) in skin)
        {
            if (part == null) continue;
            Material[] now = part.sharedMaterials;

            for (int i = 0; i < now.Length; i++)
            {
                if (now[i] == null || !now[i].HasProperty(BaseColour)) continue;

                if (share <= 0f)
                {
                    part.SetPropertyBlock(null, i);
                    continue;
                }

                Color colour = now[i].GetColor(BaseColour);
                Color black = Color.Lerp(Color.white, new Color(0.13f, 0.105f, 0.09f), share);
                block.SetColor(BaseColour, new Color(colour.r * black.r, colour.g * black.g, colour.b * black.b, colour.a));
                part.SetPropertyBlock(block, i);
            }
        }
    }

    private static readonly int BaseColour = Shader.PropertyToID("_BaseColor");

    private void OnDestroy()
    {
        if (!ReferenceEquals(man, null) && burning.TryGetValue(man, out BodyFireFx mine) && ReferenceEquals(mine, this))
        {
            burning.Remove(man);
        }
    }
}

// The same, as he sees it himself: flames up from the edges of his view, the middle left
// free, his head jerking about, and the roar in his ears.
[DefaultExecutionOrder(400)]
public class BurnView : MonoBehaviour
{
    // 0 to 1, for the glow at the edges (PlayerNetworkHealth.DrawHud).
    public static float Heat => current != null ? current.heat : 0f;
    public static Color Glow => current != null && current.allied ? new Color(1f, 0.66f, 0.12f) : new Color(1f, 0.3f, 0.04f);

    private const int Count = 38;
    private const float Away = 0.24f; // metres before his eyes; the lens begins at 0.1

    private static BurnView current;
    private PlayerNetworkHealth man;
    private PlayerSuppression head;
    private Camera eyes;
    private float until, since, heat;
    private bool allied;
    private ParticleSystem fire;
    private FireNoise noise;
    private readonly ParticleSystem.Particle[] drawn = new ParticleSystem.Particle[Count * 3];
    private readonly Vector4[] places = new Vector4[Count]; // x, y (-1 to 1), height, beat

    public static void Feed(PlayerNetworkHealth man, float seconds, Team whose)
    {
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;

        if (man == null || eyes == null || FrontAmbience.Headless)
        {
            return;
        }

        if (current != null && current.man != man)
        {
            Destroy(current.gameObject);
            current = null;
        }

        if (current == null)
        {
            current = new GameObject("BurnView").AddComponent<BurnView>();
            current.man = man;
            current.eyes = eyes;
            current.Light();
        }

        current.until = Time.time + seconds;
        current.allied = whose == Team.AlliedPowers;
        current.noise.Of(current.allied);
    }

    private void Light()
    {
        since = Time.time;
        head = man.GetComponent<PlayerSuppression>();
        transform.SetParent(eyes.transform, false);
        gameObject.layer = KillPhotos.NotInPhotos;

        for (int i = 0; i < Count; i++)
        {
            float beat = Random.value * 9f;
            // Up from below him, low in the middle, over his head at the sides.
            float x = Mathf.Lerp(-1.14f, 1.14f, (i + Random.value) / Count);
            places[i] = new Vector4(x, -1.16f, Mathf.Lerp(0.42f, 2f, Mathf.Pow(Mathf.Abs(x), 2.6f)) * Random.Range(0.72f, 1.15f), beat);
        }

        fire = gameObject.AddComponent<ParticleSystem>();
        fire.Stop();
        ParticleSystem.MainModule main = fire.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.maxParticles = drawn.Length + 1;
        ParticleSystem.EmissionModule emission = fire.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = fire.shape;
        shape.enabled = false;
        ParticleSystemRenderer look = GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.Local;
        look.mesh = FireNoise.Blaze;
        look.sharedMaterial = FireNoise.Paint;
        look.shadowCastingMode = ShadowCastingMode.Off;
        noise = FireNoise.At(transform, Vector3.zero, 5f, 2.5f, 0.75f, 0f, allied);
    }

    private void LateUpdate()
    {
        if (man == null || eyes == null || Time.time >= until || man.State != PlayerLifeState.Alive || !eyes.isActiveAndEnabled)
        {
            Destroy(gameObject);
            return;
        }

        float burnt = Time.time - since;
        heat = Mathf.Clamp01(burnt / 0.3f) * Mathf.Lerp(0.7f, 1f, burnt / BurnRules.WorstAfter) * Mathf.Clamp01((until - Time.time) / 1.2f);
        noise.Strength = heat;
        if (head != null) head.ApplyBlastShake(0.3f * heat);

        float high = Away * Mathf.Tan(eyes.fieldOfView * 0.5f * Mathf.Deg2Rad), wide = high * eyes.aspect;
        int count = 0;

        for (int i = 0; i < Count; i++)
        for (int layer = 0; layer < (allied && i % 4 == 0 ? 3 : 2); layer++)
        {
            Vector4 place = places[i];
            float time = Time.time + place.w + layer * 1.3f, run = Mathf.Repeat(time * 1.9f, 1f), swell = Mathf.Sin(Mathf.PI * run);
            float tall = place.z * heat * (0.4f + 0.8f * swell) * (layer == 0 ? 1f : layer == 1 ? 0.55f : 0.34f);
            float roll = 0.5f + 0.5f * Mathf.Sin(place.w * 7f);
            Color colour = layer == 0 ? FirePaint.Outer(allied, roll) : layer == 1 ? FirePaint.Inner(allied, roll) : FirePaint.Blue(roll);
            colour.a *= 0.78f;
            colour.a *= Mathf.Clamp01(swell * 2.2f) * Mathf.Clamp01(heat * 2f);
            float lean = place.x * 9f + Mathf.Sin(time * 5f) * 11f;

            drawn[count++] = new ParticleSystem.Particle
            {
                position = new Vector3(place.x * wide, (place.y + run * 0.1f) * high, Away - layer * 0.012f),
                startSize3D = new Vector3(Mathf.Min(tall * 0.55f, 0.5f) * high, tall * high, 0.02f),
                rotation3D = new Vector3(0f, 0f, lean),
                startColor = colour,
                startLifetime = 10f,
                remainingLifetime = 10f
            };
        }

        fire.SetParticles(drawn, count);
    }

    private void OnDestroy()
    {
        if (ReferenceEquals(current, this)) current = null;
    }
}
