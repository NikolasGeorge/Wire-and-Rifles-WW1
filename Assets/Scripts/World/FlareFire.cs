using UnityEngine;

// What burns in a flare out of a pistol, a grenade or an Officer's strike (the user: not just an
// orange sphere): a white-hot heart with coloured tongues round it and sharp rays that come and go,
// sparks, a thin trail of smoke, and the tin it burns in (GrenadeVisuals.flareCandle; a strike's
// hangs under its parachute already). His own side's is orange and half as strong, the enemy's red
// and in full. FlareVisual moves it. One small mesh, bent anew every frame.
public class FlareFire : MonoBehaviour
{
    private const int Tongues = 9, Hearts = 5, Rays = 7;
    private const float NearEnough = 16f, Largest = 4.5f; // seen from further off it is drawn larger

    private Transform tin;
    private Mesh mesh, blaze;
    private Vector3[] points, own;
    private Color32[] colours, ownColours;
    private ParticleSystem sparks, smoke;
    private bool enemy, hangs;
    private float beat;

    public static FlareFire Light(Transform on, bool enemy, bool hangs)
    {
        FlareFire fire = new GameObject("Flare fire").AddComponent<FlareFire>();
        fire.transform.SetParent(on, false);
        fire.enemy = enemy;
        fire.hangs = hangs;
        fire.beat = Mathf.Repeat(on.position.x * 3.7f + on.position.z * 7.3f, 50f);
        fire.blaze = FireNoise.Blaze;
        fire.own = fire.blaze.vertices;
        fire.ownColours = fire.blaze.colors32;
        int many = Tongues + Hearts + Rays, each = fire.own.Length;
        int[] order = fire.blaze.triangles, all = new int[order.Length * many];
        fire.points = new Vector3[each * many];
        fire.colours = new Color32[each * many];

        for (int i = 0; i < many; i++)
        for (int k = 0; k < order.Length; k++) all[i * order.Length + k] = order[k] + i * each;

        fire.mesh = new Mesh { name = "Flare fire", vertices = fire.points, colors32 = fire.colours, triangles = all, bounds = new Bounds(Vector3.zero, Vector3.one * 6f) };
        fire.mesh.MarkDynamic();
        fire.gameObject.AddComponent<MeshFilter>().sharedMesh = fire.mesh;
        MeshRenderer look = fire.gameObject.AddComponent<MeshRenderer>();
        look.sharedMaterial = FireNoise.Paint;
        look.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

        GrenadeVisuals visuals = GrenadeVisuals.Load();

        if (!hangs && visuals != null && visuals.flareCandle != null)
        {
            fire.tin = Instantiate(visuals.flareCandle, fire.transform).transform;
        }

        float strong = enemy ? 1f : 0.5f;
        fire.sparks = FireNoise.Drawer(fire.transform, "Sparks", FireCreepFx.Tongue, 60, 0.05f);
        ParticleSystem.MainModule main = fire.sparks.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.9f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.6f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        main.startColor = new ParticleSystem.MinMaxGradient(Of(new Color(1f, 0.5f, 0.2f), strong), Of(new Color(1f, 0.92f, 0.7f), strong));
        main.gravityModifier = 0.7f;
        ParticleSystem.EmissionModule emission = fire.sparks.emission;
        emission.rateOverTime = 32f;

        // A strike's has a trail of its own colours.
        if (!hangs)
        {
            fire.smoke = FireNoise.Drawer(fire.transform, "Smoke Cloud", FireNoise.Puff, 60, 0.03f);
            main = fire.smoke.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.4f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startRotation3D = true;
            main.startRotationX = main.startRotationY = main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Of(enemy ? new Color(0.62f, 0.4f, 0.36f) : new Color(0.7f, 0.64f, 0.56f), 0.5f * strong), Of(new Color(0.74f, 0.71f, 0.67f), 0.4f * strong));
            main.gravityModifier = -0.05f;
            FireNoise.Thins(fire.smoke, 0.5f, 2.2f);
            emission = fire.smoke.emission;
            emission.rateOverTime = 6f;
            emission.rateOverDistance = 1.6f;
            fire.smoke.Play();
        }

        fire.sparks.Play();
        return fire;
    }

    private static Color Of(Color colour, float strong) => new Color(colour.r, colour.g, colour.b, strong);

    private void OnDestroy()
    {
        if (mesh == null) return;
        if (Application.isPlaying) Destroy(mesh); else DestroyImmediate(mesh);
    }

    // fade: 1 burning, 0 out. The set-up tool draws it with this too.
    public void Burn(float time, Vector3 velocity, float fade, Vector3 eye)
    {
        time += beat;
        bool flies = velocity.sqrMagnitude > 0.5f;
        Vector3 to = hangs ? Vector3.down : flies ? -velocity.normalized : Vector3.up;
        float far = Mathf.Clamp(Vector3.Distance(eye, transform.position) / NearEnough, 1f, Largest);
        float size = far * (hangs ? 1.7f : 1f) * Mathf.Lerp(0.3f, 1f, fade), alpha = enemy ? 1f : 0.5f;
        transform.rotation = Quaternion.identity;
        Quaternion along = Quaternion.FromToRotation(Vector3.up, to);
        int each = own.Length, n = 0;

        void Tongue(Vector3 way, float from, float wide, float tall, float turn, Color colour)
        {
            Quaternion lie = Quaternion.FromToRotation(Vector3.up, way) * Quaternion.Euler(0f, turn, 0f);
            Vector3 foot = way * from * size;
            float w = wide * size, h = tall * size;

            for (int i = 0; i < each; i++)
            {
                Vector3 p = own[i];
                points[n * each + i] = foot + lie * new Vector3(p.x * w, p.y * h, p.z * w);
                Color c = ownColours[i];
                colours[n * each + i] = new Color(colour.r * c.r, colour.g * c.g, colour.b * c.b, colour.a * c.a);
            }

            n++;
        }

        // Thrown about by the wind of its flight, or straight up; under a parachute all round below.
        float open = hangs ? 82f : flies ? 34f : 46f;

        for (int i = 0; i < Tongues; i++)
        {
            float run = Mathf.Repeat(time * (2.1f + 0.3f * (i % 3)) + i * 0.37f, 1f), swell = Mathf.Sin(Mathf.PI * run), roll = Mathf.Repeat(i * 0.618f, 1f);
            Vector3 way = along * Quaternion.Euler(0f, i * 137.5f + Mathf.Sin(time * 3.1f + i) * 25f, 0f) * Quaternion.Euler(open * (0.25f + 0.75f * roll), 0f, 0f) * Vector3.up;
            if (!hangs && !flies) way = (way + Vector3.up * 0.4f).normalized;
            Color colour = enemy ? new Color(1f, Mathf.Lerp(0.09f, 0.24f, roll), 0.045f, 0.92f) : new Color(1f, Mathf.Lerp(0.4f, 0.6f, roll), 0.12f, 0.92f);
            colour.a *= alpha * Mathf.Clamp01(swell * 3f);
            Tongue(way, -0.03f, 0.2f + 0.1f * swell, (hangs ? 0.26f : flies ? 0.5f : 0.38f) * (0.45f + 0.75f * swell), time * 90f + i * 40f, colour);
        }

        // Sharp rays that come and go, as magnesium burns.
        for (int i = 0; i < Rays; i++)
        {
            float run = Mathf.Repeat(time * 3.3f + i * 0.43f, 1f), swell = Mathf.Sin(Mathf.PI * run);
            int turn = Mathf.FloorToInt(time * 3.3f + i * 0.43f);
            Vector3 way = Quaternion.Euler(turn * 71f + i * 137.5f, turn * 113f + i * 51f, 0f) * Vector3.up;
            Color colour = enemy ? new Color(1f, 0.5f, 0.36f, 0.85f) : new Color(1f, 0.8f, 0.45f, 0.85f);
            colour.a *= alpha * swell;
            Tongue(way, 0.02f, 0.045f, 0.24f + 0.26f * swell, 0f, colour);
        }

        // The heart: five blunt ones, white.
        for (int i = 0; i < Hearts; i++)
        {
            float shake = 0.85f + 0.3f * Mathf.PerlinNoise(time * 9f, i * 5.3f);
            Vector3 way = i == 0 ? to : along * Quaternion.Euler(0f, i * 90f + time * 40f, 0f) * Quaternion.Euler(104f, 0f, 0f) * Vector3.up;
            Color colour = enemy ? new Color(1f, 0.9f, 0.82f, 0.98f) : new Color(1f, 0.96f, 0.84f, 0.98f);
            colour.a *= alpha;
            Tongue(way, i == 0 ? -0.05f : -0.045f, 0.2f * shake, (i == 0 ? 0.24f : 0.13f) * shake, i * 30f, colour);
        }

        mesh.vertices = points;
        mesh.colors32 = colours;

        if (tin != null)
        {
            // Its burning end is its middle: behind it as it flies, up a little as it lies there.
            Vector3 aside = Quaternion.Euler(0f, beat * 40f, 0f) * Vector3.forward;
            tin.rotation = Quaternion.LookRotation(flies ? velocity.normalized : (aside * 0.9f + Vector3.down * 0.42f).normalized, Vector3.up) * Quaternion.Euler(0f, 0f, flies ? time * 400f : 0f);
            tin.position = transform.position;
        }

        ParticleSystem.EmissionModule emission = sparks.emission;
        emission.rateOverTime = 32f * fade;
        if (smoke == null) return;
        emission = smoke.emission;
        emission.rateOverTime = 6f * fade;
    }
}
