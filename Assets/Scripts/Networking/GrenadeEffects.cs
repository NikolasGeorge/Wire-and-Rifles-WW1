using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Deterministic grenade ballistics shared by the server (authoritative
// explosion position) and every client (visual grenade). Same math, same
// result — no physics engine involved.
public static class GrenadeArc
{
    public const float Gravity = -20f;
    public const float FuseSeconds = 3f;

    // Advances one step; returns true once the projectile has come to rest.
    // Grenades get one damped bounce; supply boxes (allowBounce false) stay
    // where they come down.
    public static bool Step(ref Vector3 position, ref Vector3 velocity, float deltaTime, bool allowBounce = true)
    {
        velocity.y += Gravity * deltaTime;
        Vector3 nextPosition = position + velocity * deltaTime;

        Vector3 travel = nextPosition - position;
        float distance = travel.magnitude;

        // A box is heavy: off a wall it drops at its foot, and it never hangs
        // on a man. Only what it can stand on stops it.
        if (!allowBounce)
        {
            if (distance > 0.0001f && FortificationManager.FirstSolid(position, travel / distance, distance + 0.1f, out RaycastHit met))
            {
                if (met.normal.y > 0.6f)
                {
                    position = met.point;
                    velocity = Vector3.zero;
                    return true;
                }

                position = met.point + met.normal * 0.3f;
                Vector3 off = Vector3.Reflect(velocity, met.normal) * 0.15f;
                velocity = new Vector3(off.x, Mathf.Min(0f, velocity.y), off.z);
                return false;
            }

            position = nextPosition;
            return false;
        }

        if (distance > 0.0001f
            && Physics.Raycast(position, travel / distance, out RaycastHit hit, distance + 0.1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            position = hit.point + hit.normal * 0.08f;

            if (allowBounce && velocity.magnitude > 4f)
            {
                velocity = Vector3.Reflect(velocity, hit.normal) * 0.3f;
                return false;
            }

            velocity = Vector3.zero;
            return true;
        }

        position = nextPosition;
        return false;
    }
}

// Flare ballistics: fired steeply, then a parachute catches at the top of
// the arc and it drifts down slowly, lighting the ground the whole way.
// Deterministic and shared by server and clients, exactly like GrenadeArc.
public static class FlareArc
{
    // Much weaker than the grenade's -20: a light flare cartridge keeps
    // climbing for a long time before it turns over, which is what gives it
    // the height and the air time. Lighter still than the first pass, so the
    // shot out of the barrel reads as flat rather than lobbed.
    public const float Gravity = -3.5f;

    // Once it starts dropping it never falls faster than this — the whole
    // point of a flare is the long hang time.
    public const float DescentSpeed = 0.9f;

    // Advances one step; returns true once it has settled on the ground.
    public static bool Step(ref Vector3 position, ref Vector3 velocity, float deltaTime)
    {
        velocity.y += Gravity * deltaTime;

        // Parachute: caps descent without affecting the climb.
        if (velocity.y < -DescentSpeed)
        {
            velocity.y = -DescentSpeed;
        }

        // Light air drag. Gentle enough that the flare still carries to
        // where it was aimed before it settles into a hover.
        velocity.x = Mathf.Lerp(velocity.x, 0f, deltaTime * 0.35f);
        velocity.z = Mathf.Lerp(velocity.z, 0f, deltaTime * 0.35f);

        Vector3 nextPosition = position + velocity * deltaTime;
        Vector3 travel = nextPosition - position;
        float distance = travel.magnitude;

        if (distance > 0.0001f
            && Physics.Raycast(position, travel / distance, out RaycastHit hit, distance + 0.1f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            // Burns where it lands rather than stopping dead.
            position = hit.point + hit.normal * 0.1f;
            velocity = Vector3.zero;
            return true;
        }

        position = nextPosition;
        return false;
    }
}

// Client-side flare: a burning light drifting down the same arc the server
// is spotting from, so what players see is where enemies are being revealed.
// His own side's burns at half strength; the enemy's, the one to get out from
// under, in full and redder. One of an Officer's flare strike hangs from a
// parachute and trails his coloured smoke (StrikeFlare).
public class FlareVisual : MonoBehaviour
{
    private Vector3 velocity;
    private float lifeRemaining;
    private bool resting;
    private Light flareLight;
    private float baseIntensity;
    private StrikeFlare chute;
    private FlareFire fire;

    // The one who fires it, in a joined game, sees it at once (as GrenadeVisual). Without the
    // server's word of it, it goes out again: nobody is shown up by it.
    private const float Unconfirmed = 1.5f;
    private static readonly List<FlareVisual> waiting = new List<FlareVisual>();
    private Vector3 from;
    private float outAt = float.PositiveInfinity;

    public static void SpawnOwn(Vector3 origin, Vector3 velocity, float burnSeconds)
    {
        using FrameCosts.Taken told = FrameCosts.Of("own flare");
        FlareVisual own = Spawn(origin, velocity, burnSeconds, false);
        own.from = origin;
        own.outAt = Time.time + Unconfirmed;
        waiting.Add(own);
    }

    public static bool Confirm(Vector3 origin)
    {
        foreach (FlareVisual own in waiting)
        {
            if (own != null && (own.from - origin).sqrMagnitude < 0.0001f)
            {
                using FrameCosts.Taken told = FrameCosts.Of("own flare confirmed");
                own.outAt = float.PositiveInfinity;
                waiting.Remove(own);
                return true;
            }
        }

        return false;
    }

    private void OnDestroy() => waiting.Remove(this);

    public static FlareVisual Spawn(Vector3 origin, Vector3 velocity, float burnSeconds, bool enemy, bool fromStrike = false)
    {
        var visual = new GameObject("FlareVisual");
        visual.transform.position = origin;

        Light light = visual.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = enemy ? new Color(1f, 0.24f, 0.07f) : new Color(1f, 0.5f, 0.2f);
        light.intensity = enemy ? 6f : 3f;
        light.range = 45f;

        FlareVisual flare = visual.AddComponent<FlareVisual>();
        flare.velocity = velocity;
        flare.lifeRemaining = burnSeconds;
        flare.flareLight = light;
        flare.baseIntensity = light.intensity;
        flare.chute = fromStrike ? ShellBarrage.HangFlare(visual.transform, enemy) : null;
        flare.fire = FlareFire.Light(visual.transform, enemy, flare.chute != null);
        flare.Update();
        return flare;
    }

    private void Update()
    {
        lifeRemaining -= Time.deltaTime;

        if (lifeRemaining <= 0f || Time.time > outAt)
        {
            if (chute != null)
            {
                chute.BurntOut();
            }

            Destroy(gameObject);
            return;
        }

        if (!resting)
        {
            Vector3 position = transform.position;
            resting = FlareArc.Step(ref position, ref velocity, Time.deltaTime);
            transform.position = position;
        }

        if (chute != null)
        {
            chute.transform.position = transform.position;
        }

        // Guttering flicker, plus a fade over the last two seconds so it dies
        // out instead of vanishing.
        float flicker = 0.85f + 0.15f * Mathf.PerlinNoise(Time.time * 9f, 0f);
        float fade = Mathf.Clamp01(lifeRemaining / 2f);

        if (flareLight != null)
        {
            flareLight.intensity = baseIntensity * flicker * fade;
        }

        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;
        fire.Burn(Time.time, resting ? Vector3.zero : velocity, fade, eyes != null ? eyes.transform.position : transform.position);
    }
}

// Client-side visual grenade: a small dark sphere flying the same arc the
// server simulates. Destroys itself at fuse time (the explosion FX arrives
// via its own RPC).
public class GrenadeVisual : MonoBehaviour
{
    private Vector3 velocity;
    private float lifeRemaining = GrenadeArc.FuseSeconds;
    private bool resting;
    private bool isBox;
    private FlightTrack track; // for the film of the last kill

    // The thrower's own, in a joined game: he sees it leave his hand at once, not a ping later.
    // When the server's word of the same grenade comes (Confirm), it takes on that fuse, so
    // that it lies there until the blast is seen; without its word it goes a little after.
    private const float Unconfirmed = 1f;
    private static readonly List<GrenadeVisual> waiting = new List<GrenadeVisual>();
    private Vector3 from;

    public static void SpawnOwn(Vector3 origin, Vector3 velocity, GrenadeType grenadeType, float fuseSeconds)
    {
        using FrameCosts.Taken told = FrameCosts.Of("own grenade");
        GrenadeVisual own = Spawn(origin, velocity, false, grenadeType, Mathf.Max(0f, fuseSeconds) + Unconfirmed);
        own.from = origin;
        waiting.Add(own);
    }

    // A supply box too. It comes down before the real one does, by as much as the way to the
    // server and back takes, and lies there till then.
    private float handOver = 0.3f;

    public static void SpawnOwnBox(Vector3 origin, Vector3 velocity, FortificationType crateType, float pingSeconds)
    {
        using FrameCosts.Taken told = FrameCosts.Of("own box");
        GrenadeVisual own = Spawn(origin, velocity, true, crateType: crateType);
        own.from = origin;
        own.handOver += Mathf.Clamp(pingSeconds, 0f, 1f);
        own.lifeRemaining += own.handOver;
        waiting.Add(own);
    }

    public static bool ConfirmBox(Vector3 origin)
    {
        foreach (GrenadeVisual own in waiting)
        {
            if (own != null && own.isBox && (own.from - origin).sqrMagnitude < 0.0001f)
            {
                using FrameCosts.Taken told = FrameCosts.Of("own box confirmed");
                waiting.Remove(own);
                return true;
            }
        }

        return false;
    }

    // True: the player at this screen threw it and has it in the air already.
    public static bool Confirm(Vector3 origin, float fuseSeconds)
    {
        for (int i = 0; i < waiting.Count; i++)
        {
            if (waiting[i] != null && !waiting[i].isBox && (waiting[i].from - origin).sqrMagnitude < 0.0001f)
            {
                using FrameCosts.Taken told = FrameCosts.Of("own grenade confirmed");
                waiting[i].lifeRemaining = fuseSeconds;
                waiting.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    private void OnDestroy()
    {
        waiting.Remove(this);
    }

    // fuseSeconds below zero means "a full fuse" — cooked grenades pass the
    // shortened time the server worked out.
    public static GrenadeVisual Spawn(Vector3 origin, Vector3 velocity, bool box = false,
        GrenadeType grenadeType = GrenadeType.Frag, float fuseSeconds = -1f,
        FortificationType crateType = FortificationType.AmmoCrate)
    {
        GameObject visual = null;

        // A thrown supply box flies as the box that lands, but shut.
        if (box)
        {
            FortificationVisuals forts = FortificationVisuals.Load();
            GameObject shut = forts == null ? null : crateType == FortificationType.AmmoCrate ? forts.ammoShut : crateType == FortificationType.MedCrate ? forts.medShut : null;
            GameObject model = shut != null ? shut : forts != null ? forts.GetPrefab(crateType) : null;

            if (model != null)
            {
                visual = Object.Instantiate(model, origin, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
                visual.name = "SupplyCrateVisual";

                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                {
                    Object.Destroy(collider);
                }

                foreach (Rigidbody body in visual.GetComponentsInChildren<Rigidbody>(true))
                {
                    Object.Destroy(body);
                }
            }
        }

        // Real grenade model when available (Mills bomb / stick grenade).
        if (!box)
        {
            GrenadeVisuals visuals = GrenadeVisuals.Load();
            GameObject model = visuals != null ? visuals.GetGrenadeModel(grenadeType) : null;

            if (model != null)
            {
                visual = Object.Instantiate(model, origin, Random.rotation);
                visual.name = "GrenadeVisual";

                foreach (Collider collider in visual.GetComponentsInChildren<Collider>(true))
                {
                    Object.Destroy(collider);
                }
            }
        }

        if (visual == null)
        {
            visual = GameObject.CreatePrimitive(box ? PrimitiveType.Cube : PrimitiveType.Sphere);
            visual.name = box ? "SupplyCrateVisual" : "GrenadeVisual";
            visual.transform.position = origin;
            visual.transform.localScale = box ? Vector3.one * 0.35f : Vector3.one * 0.22f;
            Object.Destroy(visual.GetComponent<Collider>());

            visual.GetComponent<Renderer>().material = new Material(Shader.Find("Sprites/Default"))
            {
                color = box ? new Color(0.45f, 0.35f, 0.22f) : new Color(0.16f, 0.2f, 0.14f)
            };
        }

        GrenadeVisual grenade = visual.AddComponent<GrenadeVisual>();
        grenade.velocity = velocity;
        grenade.isBox = box;
        grenade.track = box ? null : SoldierTracks.StartGrenade(grenadeType, origin);

        if (box)
        {
            grenade.lifeRemaining = 4f;
        }
        else if (fuseSeconds >= 0f)
        {
            grenade.lifeRemaining = fuseSeconds;
        }

        return grenade;
    }

    private void Update()
    {
        lifeRemaining -= Time.deltaTime;

        if (lifeRemaining <= 0f)
        {
            track?.Burst();
            Destroy(gameObject);
            return;
        }

        if (!resting)
        {
            Vector3 position = transform.position;
            resting = GrenadeArc.Step(ref position, ref velocity, Time.deltaTime, !isBox);
            transform.position = position;
            track?.Add(position);

            // A landed supply box hands off to the real crate structure that
            // the server spawns at the same spot.
            if (resting && isBox)
            {
                lifeRemaining = Mathf.Min(lifeRemaining, handOver);
            }
        }
    }
}

// Burning ground patch left by an incendiary grenade or a flamethrower: a flat translucent
// orange disc with flickering flame blobs. Visual only — damage is
// server-side.
public class FireCreepFx : MonoBehaviour
{
    private struct Flame
    {
        public Vector3 at;
        public float from, size, tall, turn, beat;
        public bool glow;
        public Color colour;
    }

    private static Mesh flameMesh, glowMesh;
    private static Material material;
    private float duration;
    private float age;
    private readonly List<Flame> flames = new List<Flame>();
    private ParticleSystem fire, glow;
    private ParticleSystem.Particle[] drawn;
    private FireNoise noise;
    private bool allied;

    public static void Spawn(Vector3 position, float radius, float duration, Team whose)
    {
        GameObject root = new GameObject("FireCreepFx");
        root.transform.position = position;

        FireCreepFx fx = root.AddComponent<FireCreepFx>();
        fx.duration = duration;
        fx.allied = whose == Team.AlliedPowers;
        fx.Plan(FireField.Add(position, radius, duration, whose));
    }

    // A flamethrower leaves many close together: one light and one voice for all within so far.
    private const float SmallerThan = 3.5f, OneVoice = 3.2f;
    private static readonly List<FireCreepFx> small = new List<FireCreepFx>();

    private bool Silent(float reach)
    {
        if (reach >= SmallerThan)
        {
            return false;
        }

        small.RemoveAll(other => other == null);

        if (small.Exists(other => other.duration - other.age > 1.5f && Vector3.Distance(other.transform.position, transform.position) < OneVoice))
        {
            return true;
        }

        small.Add(this);
        return false;
    }

    // Flames on every bit of floor it gets to (FireField), so that what burns is
    // what is seen to: the same on every screen.
    private void Plan(FireField field)
    {
        var random = new System.Random(field.Seed);
        float Roll(float min, float max) => min + (float)random.NextDouble() * (max - min);
        float cell = field.Flow.Style.Cell;

        foreach (FlowCell spot in field.Flow.Cells)
        {
            float shake = spot.Solid ? cell * 0.1f : cell * 0.35f;
            var at = new Vector3(spot.X + Roll(-shake, shake), spot.Floor, spot.Z + Roll(-shake, shake));
            float big = Mathf.Lerp(0.62f, 0.4f, spot.Share) * Roll(0.75f, 1.25f);
            flames.Add(new Flame { at = at + Vector3.up * 0.04f, from = spot.At, size = cell * (spot.Solid ? 1.1f : 1.5f), turn = Roll(0f, 360f), beat = Roll(0f, 9f), glow = true, colour = !allied ? new Color(1f, 0.4f, 0.1f, 0.2f) : random.NextDouble() < 0.05 ? new Color(0.4f, 0.5f, 0.64f, 0.16f) : new Color(1f, 0.78f, 0.22f, 0.17f) });
            flames.Add(new Flame { at = at, from = spot.At, size = big, tall = Mathf.Lerp(2.6f, 1.6f, spot.Share), turn = Roll(0f, 360f), beat = Roll(0f, 9f), colour = FirePaint.Outer(allied, Roll(0f, 1f)) });

            if (random.NextDouble() < 0.6)
            {
                Vector3 aside = new Vector3(Roll(-0.16f, 0.16f), 0f, Roll(-0.16f, 0.16f));
                flames.Add(new Flame { at = at + aside, from = spot.At + 0.1f, size = big * 0.6f, tall = Mathf.Lerp(2.4f, 1.5f, spot.Share), turn = Roll(0f, 360f), beat = Roll(0f, 9f), colour = FirePaint.Inner(allied, Roll(0f, 1f)) });
            }

            // Blue about the feet of a few.
            if (allied && random.NextDouble() < 0.22)
            {
                Vector3 aside = new Vector3(Roll(-0.24f, 0.24f), 0f, Roll(-0.24f, 0.24f));
                flames.Add(new Flame { at = at + aside, from = spot.At + 0.05f, size = big * Roll(0.4f, 0.62f), tall = Roll(1f, 1.4f), turn = Roll(0f, 360f), beat = Roll(0f, 9f), colour = FirePaint.Blue(Roll(0f, 1f)) });
            }
        }

        if (material == null)
        {
            material = new Material(Shader.Find("Sprites/Default"));
            flameMesh = FlameMesh();
            glowMesh = GlowMesh();
        }

        drawn = new ParticleSystem.Particle[flames.Count];
        glow = Drawer("Glow", glowMesh);
        fire = Drawer("Flames", FireNoise.Blaze);
        float reach = field.Flow.Style.Reach;

        if (!Silent(reach))
        {
            float strong = reach < SmallerThan ? 0.6f : 1f;
            noise = FireNoise.At(transform, Vector3.up * 1.1f, 9f * strong, 6f * strong, 0.7f * strong, 60f * strong, allied);
            noise.Sparks(flames.Count * 0.5f, reach * 0.55f);
            noise.Smoke(7f * strong, reach * 0.4f, 0.55f);
        }

        Draw();
    }

    private ParticleSystem Drawer(string name, Mesh mesh)
    {
        var part = new GameObject(name);
        part.transform.SetParent(transform, false);
        ParticleSystem system = part.AddComponent<ParticleSystem>();
        system.Stop();
        ParticleSystem.MainModule main = system.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = flames.Count + 1;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;
        ParticleSystemRenderer look = part.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.alignment = ParticleSystemRenderSpace.World;
        look.mesh = mesh;
        look.sharedMaterial = material;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return system;
    }

    // Each licks up and down by itself; all of it dies down in the last 2 seconds.
    private void Draw()
    {
        float fade = Mathf.Clamp01((duration - age) / 2f);
        if (noise != null) noise.Strength = fade * Mathf.Clamp01(age / 0.6f);

        foreach (ParticleSystem system in new[] { glow, fire })
        {
            int count = 0;

            foreach (Flame flame in flames)
            {
                float up = Mathf.Clamp01((age - flame.from) / 0.35f);

                if (flame.glow != (system == glow) || up <= 0f)
                {
                    continue;
                }

                float lick = 0.85f + 0.2f * Mathf.Sin(age * (6f + flame.beat * 0.6f) + flame.beat * 3f) + 0.1f * Mathf.Sin(age * 17f + flame.beat);
                float wide = flame.size * up * (flame.glow ? 1f : 0.7f + 0.3f * fade);
                Color colour = flame.colour;
                colour.a *= flame.glow ? fade : Mathf.Clamp01(fade * 3f);
                drawn[count++] = new ParticleSystem.Particle
                {
                    position = flame.at,
                    startSize3D = flame.glow ? new Vector3(wide, 1f, wide) : new Vector3(wide, wide * flame.tall * lick * fade, wide),
                    rotation3D = new Vector3(0f, flame.turn + (flame.glow ? 0f : Mathf.Sin(age * 3f + flame.beat) * 25f), 0f),
                    startColor = colour,
                    startLifetime = 10f,
                    remainingLifetime = 10f
                };
            }

            system.SetParticles(drawn, count);
        }
    }

    // A tongue of flame with flat sides, 1 wide and 1 high, its tip off to one side.
    public static Mesh Tongue => flameMesh != null ? flameMesh : flameMesh = FlameMesh();

    private static Mesh FlameMesh()
    {
        const int sides = 5;
        var points = new Vector3[2 * sides + 2];
        points[2 * sides] = Vector3.zero;
        points[2 * sides + 1] = new Vector3(0.12f, 1f, 0.05f);

        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides, next = angle + Mathf.PI / sides;
            points[i] = new Vector3(Mathf.Cos(angle) * 0.36f, 0.06f, Mathf.Sin(angle) * 0.36f);
            points[sides + i] = new Vector3(Mathf.Cos(next) * 0.42f, 0.34f, Mathf.Sin(next) * 0.42f);
        }

        var triangles = new List<int>();

        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            triangles.AddRange(new[] { i, sides + i, j, j, sides + i, sides + j, sides + i, 2 * sides + 1, sides + j });
        }

        return new Mesh { name = "Flame", vertices = points, triangles = triangles.ToArray() };
    }

    private static Mesh GlowMesh()
    {
        const int sides = 7;
        var points = new Vector3[sides + 1];
        var triangles = new int[sides * 3];

        for (int i = 0; i < sides; i++)
        {
            float angle = i * Mathf.PI * 2f / sides;
            points[i + 1] = new Vector3(Mathf.Cos(angle) * 0.5f, 0f, Mathf.Sin(angle) * 0.5f);
            triangles[i * 3 + 1] = 1 + (i + 1) % sides;
            triangles[i * 3 + 2] = 1 + i;
        }

        return new Mesh { name = "Glow", vertices = points, triangles = triangles };
    }

    private void Update()
    {
        age += Time.deltaTime;

        if (age >= duration)
        {
            Destroy(gameObject);
            return;
        }

        Draw();
    }

    // The set-up tool's pictures.
    public void ShowAt(float seconds)
    {
        age = seconds;
        Draw();
    }
}

// Explosion / smoke visual: an expanding transparent sphere plus a short
// synthesized boom. Self-contained so it outlives the player that threw it.
public class ExplosionFx : MonoBehaviour
{
    public static void Spawn(Vector3 position, bool smoke)
    {
        // War FX particle prefabs when available; primitive spheres otherwise.
        GrenadeVisuals visuals = GrenadeVisuals.Load();
        GameObject fxPrefab = visuals != null ? (smoke ? visuals.smokeFx : visuals.explosionFx) : null;

        if (fxPrefab != null)
        {
            // The smoke cloud is the same for everyone, cover for one being
            // cover for all: only turned about, by where it lies.
            Quaternion turn = smoke ? Quaternion.Euler(0f, Mathf.Repeat(position.x * 37f + position.z * 91f, 360f), 0f) : Quaternion.identity;
            GameObject particles = Object.Instantiate(fxPrefab, position, turn);
            Object.Destroy(particles, smoke ? 16f : 6f);

            if (!smoke)
            {
                PlayBoom(position);
            }

            return;
        }

        GameObject fx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        fx.name = smoke ? "SmokeFx" : "ExplosionFx";
        fx.transform.position = position;
        Object.Destroy(fx.GetComponent<Collider>());

        Renderer fxRenderer = fx.GetComponent<Renderer>();
        fxRenderer.material = new Material(Shader.Find("Sprites/Default"));

        ExplosionFx effect = fx.AddComponent<ExplosionFx>();
        effect.smoke = smoke;

        if (!smoke)
        {
            PlayBoom(position);
        }
    }

    private bool smoke;
    private float age;

    private void Update()
    {
        age += Time.deltaTime;

        Renderer fxRenderer = GetComponent<Renderer>();

        if (smoke)
        {
            // Puff up fast, linger, fade out. SmokeRules, because the server
            // goes by the same cloud.
            const float duration = SmokeRules.Seconds;
            transform.localScale = Vector3.one * (2f * SmokeRules.RadiusAt(age));

            float alpha = age < duration - 2f ? 0.82f : Mathf.Lerp(0.82f, 0f, (age - (duration - 2f)) / 2f);
            fxRenderer.material.color = new Color(0.75f, 0.75f, 0.72f, alpha);

            if (age >= duration)
            {
                Destroy(gameObject);
            }

            return;
        }

        const float blastDuration = 0.45f;
        float t = Mathf.Clamp01(age / blastDuration);
        transform.localScale = Vector3.one * Mathf.Lerp(0.5f, 8f, Mathf.Sqrt(t));
        fxRenderer.material.color = new Color(1f, 0.55f, 0.15f, Mathf.Lerp(0.9f, 0f, t));

        if (age >= blastDuration)
        {
            Destroy(gameObject);
        }
    }

    // Short synthesized low boom (same technique as the footstep audio):
    // filtered noise burst with exponential decay.
    private static AudioClip boom;

    public static void PlayBoom(Vector3 position)
    {
        if (boom == null)
        {
            boom = MakeBoom();
        }

        AudioSource.PlayClipAtPoint(boom, position, 0.8f * GameSettings.Volume(SoundCategory.Weapons));
    }

    private static AudioClip MakeBoom()
    {
        const int sampleRate = 44100;
        const float duration = 0.5f;
        int sampleCount = (int)(sampleRate * duration);

        AudioClip clip = AudioClip.Create("Boom", sampleCount, 1, sampleRate, false);
        float[] samples = new float[sampleCount];

        System.Random random = new System.Random(12345);
        float filtered = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float noise = (float)(random.NextDouble() * 2.0 - 1.0);
            filtered = Mathf.Lerp(filtered, noise, 0.08f);

            float envelope = Mathf.Exp(-6f * i / (float)sampleCount);
            samples[i] = filtered * envelope;
        }

        clip.SetData(samples, 0);
        return clip;
    }
}
