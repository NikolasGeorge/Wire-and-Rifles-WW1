using UnityEngine;

// Clods of earth where somebody digs: up out of the ground for a scoop, down onto it for a
// filling. Who digs sees his own the moment the tool comes down, everybody else as the ground
// moves. One particle system for all of it, in the mud's own material. Look only, no sound.
public static class EarthSpray
{
    private const float SeenWithin = 60f;
    private const int Clods = 18;

    private static ParticleSystem clods;
    private static Vector3 ownAt;
    private static float ownUntil = -1f;

    // His own, asked for this moment: when the server's word of it comes it is not shown again.
    public static void ShowOwn(Vector3 at, bool fill)
    {
        using FrameCosts.Taken told = FrameCosts.Of("own scoop");
        ownAt = at;
        ownUntil = Time.time + 2f;
        Show(at, fill);
    }

    public static void ShowTheirs(Vector3 at, bool fill)
    {
        if (Time.time < ownUntil && (at - ownAt).sqrMagnitude < 0.0001f)
        {
            ownUntil = -1f;
            return;
        }

        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;

        if (eyes != null && (eyes.transform.position - at).sqrMagnitude < SeenWithin * SeenWithin)
        {
            Show(at, fill);
        }
    }

    // A shell goes into the ground there without going off yet: a spout of it, back the way it came. way: level, its own.
    public static void Struck(Vector3 at, Vector3 way)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        if (clods == null)
        {
            Make();
        }

        for (int i = 0; i < 34; i++)
        {
            Vector2 aside = Random.insideUnitCircle;

            clods.Emit(new ParticleSystem.EmitParams
            {
                position = at + new Vector3(aside.x, 0f, aside.y) * 0.35f + Vector3.up * 0.05f,
                velocity = new Vector3(aside.x, 0f, aside.y) * 2.4f - way * Random.Range(0.3f, 2f) + Vector3.up * Random.Range(2.5f, 6.5f),
                startSize = Random.value < 0.3f ? Random.Range(0.2f, 0.34f) : Random.Range(0.08f, 0.17f),
                startLifetime = Random.Range(0.7f, 1.2f),
                startColor = Color.white,
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                angularVelocity3D = new Vector3(Random.Range(-300f, 300f), Random.Range(-300f, 300f), 0f)
            }, 1);
        }
    }

    private static void Show(Vector3 at, bool fill)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        if (clods == null)
        {
            Make();
        }

        for (int i = 0; i < Clods; i++)
        {
            Vector2 aside = Random.insideUnitCircle;
            var flat = new Vector3(aside.x, 0f, aside.y);

            clods.Emit(new ParticleSystem.EmitParams
            {
                position = at + flat * (fill ? 0.5f : 0.3f) + Vector3.up * (fill ? Random.Range(0.6f, 1f) : 0.05f),
                velocity = fill ? flat * 0.4f : flat * 1.5f + Vector3.up * Random.Range(1.4f, 3.2f),
                startSize = Random.value < 0.25f ? Random.Range(0.15f, 0.22f) : Random.Range(0.06f, 0.13f),
                startLifetime = fill ? Random.Range(0.4f, 0.55f) : Random.Range(0.5f, 0.8f),
                startColor = Color.white,
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                angularVelocity3D = new Vector3(Random.Range(-300f, 300f), Random.Range(-300f, 300f), 0f)
            }, 1);
        }
    }

    private static void Make()
    {
        clods = new GameObject("Dug earth").AddComponent<ParticleSystem>();
        clods.Stop();
        ParticleSystem.MainModule main = clods.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = 400;
        main.startRotation3D = true;
        ParticleSystem.EmissionModule emission = clods.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = clods.shape;
        shape.enabled = false;
        ParticleSystem.SizeOverLifetimeModule size = clods.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.8f, 1f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer look = clods.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.mesh = Clod();
        look.sharedMaterial = Resources.Load<Material>("Fallen/Mud");
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        clods.Play();
    }

    // A lump with eight flat sides, none alike.
    private static Mesh Clod()
    {
        Vector3[] tips = { new Vector3(0.05f, 0.4f, 0f), new Vector3(0.5f, 0.05f, 0.1f), new Vector3(0f, -0.05f, 0.42f), new Vector3(-0.44f, 0.08f, 0f), new Vector3(0.06f, 0f, -0.5f), new Vector3(-0.05f, -0.36f, 0.05f) };
        int[] sides = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
        var points = new Vector3[sides.Length];
        var order = new int[sides.Length];

        for (int i = 0; i < sides.Length; i++)
        {
            points[i] = tips[sides[i]];
            order[i] = i;
        }

        var mesh = new Mesh { name = "Clod", vertices = points, triangles = order };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
