using System.Collections.Generic;
using UnityEngine;

// What a gas barrage looks like: low, heavy puffs (Prefabs/Effects/GasCloud,
// made by Tools > Wire and Warfare > Set Up Shelling) that well out from where
// each shell lands until they cover the whole box, down into the trenches too.
// Only a look, the same on every screen; GasField does the rest.
public class GasCloud : MonoBehaviour
{
    public ParticleSystem puffs;

    [Tooltip("Metres between two puffs.")]
    public float spacing = 5.5f;

    [Tooltip("Metres across, the least and the most. Half as high.")]
    public Vector2 size = new Vector2(7f, 9f);

    [Tooltip("Metres a second it spreads from a shell.")]
    public float spreadSpeed = 5f;

    private static readonly List<GasCloud> clouds = new List<GasCloud>();

    private struct Puff
    {
        public float at;
        public Vector3 where;
        public float size;
        public float turn;
    }

    private readonly List<Puff> coming = new List<Puff>();
    private float start;

    public static GasCloud Show(GasCloud prefab, GasField field)
    {
        if (prefab == null)
        {
            return null;
        }

        GasCloud cloud = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        cloud.start = field.Start;
        cloud.Plan(field);
        clouds.Add(cloud);
        return cloud;
    }

    public static void ClearAll()
    {
        foreach (GasCloud cloud in clouds)
        {
            if (cloud != null)
            {
                Destroy(cloud.gameObject);
            }
        }

        clouds.Clear();
    }

    private void OnDestroy()
    {
        clouds.Remove(this);
    }

    private void Plan(GasField field)
    {
        StrikeStats stats = StrikeRules.Get(field.Type);
        StrikeShell[] shells = StrikeRules.Plan(field.Type, field.Seed);
        var random = new System.Random(field.Seed);
        float Roll(float min, float max) => min + (float)random.NextDouble() * (max - min);
        Vector3 right = new Vector3(field.Ahead.z, 0f, -field.Ahead.x);
        Terrain terrain = Terrain.activeTerrain;
        int across = Mathf.Max(1, Mathf.RoundToInt(stats.HalfWidth * 2f / spacing));
        int along = Mathf.Max(1, Mathf.RoundToInt((stats.Behind + stats.Beyond) / spacing));

        for (int i = 0; i < across; i++)
        {
            for (int j = 0; j < along; j++)
            {
                float x = -stats.HalfWidth + (i + Roll(0.1f, 0.9f)) / across * stats.HalfWidth * 2f;
                float z = -stats.Behind + (j + Roll(0.1f, 0.9f)) / along * (stats.Behind + stats.Beyond);
                float first = float.MaxValue;

                foreach (StrikeShell shell in shells)
                {
                    float away = Mathf.Sqrt((shell.X - x) * (shell.X - x) + (shell.Z - z) * (shell.Z - z));
                    first = Mathf.Min(first, shell.Time + away / spreadSpeed);
                }

                float wide = Roll(size.x, size.y);
                Vector3 where = field.Mark + right * x + field.Ahead * z;

                if (terrain != null)
                {
                    where.y = terrain.SampleHeight(where) + terrain.transform.position.y;
                }

                coming.Add(new Puff { at = first, where = where + Vector3.up * wide * 0.12f, size = wide, turn = Roll(0f, 360f) });
            }
        }

        coming.Sort((a, b) => a.at.CompareTo(b.at));
    }

    private void Update()
    {
        StepTo(Time.time - start);
    }

    // since: seconds since the first shell landed (the set-up tool's preview
    // steps it by hand).
    public void StepTo(float since)
    {
        int due = 0;

        while (due < coming.Count && coming[due].at <= since)
        {
            Puff puff = coming[due++];

            // All gone when the gas is, some a little before.
            float life = GasRules.Seconds - puff.at - (puff.turn % 10f) * 0.4f;
            Vector3 drift = Quaternion.Euler(0f, puff.turn * 7f, 0f) * Vector3.forward * 0.1f;
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = puff.where,
                velocity = drift,
                startLifetime = life,
                startSize3D = new Vector3(puff.size, puff.size * 0.5f, puff.size),
                rotation3D = new Vector3(0f, puff.turn, 0f)
            }, 1);
        }

        coming.RemoveRange(0, due);

        if (since > GasRules.Seconds + 1f && Application.isPlaying)
        {
            Destroy(gameObject);
        }
    }
}
