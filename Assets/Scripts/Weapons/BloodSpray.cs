using UnityEngine;

// Blood where a man is hit, alive or dead: a burst of small dark low-poly drops,
// most of them out of the far side the way the bullet went. One particle system
// for all of it, so a machine gun costs no more than a rifle. Look only.
public static class BloodSpray
{
    private static readonly Color Dark = new Color(0.26f, 0.015f, 0.015f), Bright = new Color(0.5f, 0.04f, 0.03f);
    private static ParticleSystem drops;

    // way: where the bullet was going. amount: 1 = a rifle bullet.
    public static void Show(Vector3 at, Vector3 way, float amount = 1f)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        if (drops == null)
        {
            Make();
        }

        way = way.sqrMagnitude > 0.0001f ? way.normalized : Vector3.up;

        // Into one who lies there: it splashes up off the ground.
        if (way.y < -0.1f)
        {
            way = new Vector3(way.x, -way.y * 0.8f, way.z).normalized;
        }

        int count = Mathf.RoundToInt(Mathf.Clamp(34f * amount, 6f, 50f));

        for (int i = 0; i < count; i++)
        {
            // Seven in ten go on with the bullet, the rest come back at him.
            bool on = Random.value < 0.7f;
            Vector3 speed = (on ? way : -way * 0.45f) * Random.Range(1.2f, 5.5f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(0.2f, 1.5f);

            drops.Emit(new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * 0.05f,
                velocity = speed,
                startSize = Random.value < 0.25f ? Random.Range(0.055f, 0.085f) : Random.Range(0.022f, 0.05f),
                startLifetime = Random.Range(0.45f, 0.95f),
                startColor = Color.Lerp(Dark, Bright, Random.value),
                rotation3D = new Vector3(Random.Range(0f, 360f), Random.Range(0f, 360f), Random.Range(0f, 360f)),
                angularVelocity3D = new Vector3(Random.Range(-400f, 400f), Random.Range(-400f, 400f), 0f)
            }, 1);
        }
    }

    private static void Make()
    {
        drops = new GameObject("Blood").AddComponent<ParticleSystem>();
        drops.Stop();
        ParticleSystem.MainModule main = drops.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = 800;
        main.startRotation3D = true;
        ParticleSystem.EmissionModule emission = drops.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = drops.shape;
        shape.enabled = false;

        // Drawn out along its way as it flies, gone small at the end.
        ParticleSystem.SizeOverLifetimeModule size = drops.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.7f, 0.9f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer look = drops.GetComponent<ParticleSystemRenderer>();
        look.renderMode = ParticleSystemRenderMode.Mesh;
        look.mesh = Drop();
        look.sharedMaterial = new Material(Resources.Load<Shader>("BloodDrop"));
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        drops.Play();
    }

    // Eight flat sides, longer one way; the lower ones darker.
    private static Mesh Drop()
    {
        Vector3[] tips = { Vector3.up * 0.8f, Vector3.right * 0.45f, Vector3.forward * 0.45f, Vector3.left * 0.45f, Vector3.back * 0.45f, Vector3.down * 0.5f };
        int[] sides = { 0, 2, 1, 0, 3, 2, 0, 4, 3, 0, 1, 4, 5, 1, 2, 5, 2, 3, 5, 3, 4, 5, 4, 1 };
        var points = new Vector3[sides.Length];
        var colours = new Color[sides.Length];
        var order = new int[sides.Length];

        for (int i = 0; i < sides.Length; i++)
        {
            points[i] = tips[sides[i]];
            colours[i] = Color.white * (i < 12 ? 1f - i / 3 * 0.08f : 0.6f);
            colours[i].a = 1f;
            order[i] = i;
        }

        var mesh = new Mesh { name = "Blood drop", vertices = points, colors = colours, triangles = order };
        mesh.RecalculateNormals();
        return mesh;
    }
}
