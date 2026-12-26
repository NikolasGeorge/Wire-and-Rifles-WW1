using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// What a gas barrage or a gas grenade looks like: low, heavy puffs (Prefabs/Effects/GasCloud,
// made by Tools > Wire and Warfare > Set Up Shelling) that creep over the ground
// from where each shell lands to wherever its GasField goes, and fill the
// trenches and holes on the way. GasLayer draws them, all as one soft cloud (Shaders/GasPuff). Only a look, the same on every screen; GasField
// does the rest.
public class GasCloud : MonoBehaviour
{
    public ParticleSystem puffs;

    [Tooltip("Shaders/GasLayer: lays it over the view.")]
    public Material layer;

    [Tooltip("Metres between two puffs.")]
    public float spacing = 4.3f;

    [Tooltip("Metres across, the least and the most. Half as high (a grenade's higher).")]
    public Vector2 size = new Vector2(7f, 9f);

    [Tooltip("The same down in trenches and holes: small enough to fill them.")]
    public float lowSpacing = 2.5f;
    public Vector2 lowSize = new Vector2(4.2f, 5.6f);

    [Tooltip("The least between walls.")]
    public float tightSpacing = 1.3f;

    [Header("A grenade's, against a barrage's")]
    public float grenadeScale = 0.45f;
    public float grenadeLowScale = 0.62f;
    public float grenadeHigh = 0.78f;

    private static readonly List<GasCloud> clouds = new List<GasCloud>();

    // What GasLayer draws with; null: there is no gas anywhere.
    public static Material Layer => clouds.Count > 0 ? clouds[0].layer : null;
    public static float Opacity => clouds.Count > 0 ? clouds[0].opacity : 0f;
    private float opacity;

    private struct Puff
    {
        public float at;
        public Vector3 from;
        public Vector3 where;
        public float high;
        public float size;
        public float turn;
    }

    private readonly List<Puff> coming = new List<Puff>();
    private float start;
    private IEnumerator planning;
    private CloudFlow flow;
    private GasSize lasts;

    public static GasCloud Show(GasCloud prefab, GasField field)
    {
        if (prefab == null)
        {
            return null;
        }

        GasCloud cloud = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        cloud.start = field.Start;
        cloud.flow = field.Flow;
        cloud.lasts = field.Size;
        cloud.planning = cloud.Plan(field);
        cloud.opacity = cloud.puffs.GetComponent<ParticleSystemRenderer>().sharedMaterial.GetFloat("_Opacity");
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

    // The set-up tool's pictures: nothing tells it there.
    public void Forget()
    {
        clouds.Remove(this);
        DestroyImmediate(gameObject);
    }

    // Once it is known how far it will go (CloudGround takes a few frames), and
    // itself a little every frame: there are thousands of places to look at.
    private IEnumerator Plan(GasField field)
    {
        bool small = field.FromGrenade;
        float scale = small ? grenadeScale : 1f, lowScale = small ? grenadeLowScale : 1f, spacing = this.spacing * scale, tightSpacing = small ? 0.85f : this.tightSpacing;
        Vector2 size = this.size * scale, lowSize = this.lowSize * lowScale;
        float lowSpacing = this.lowSpacing * lowScale;
        var random = new System.Random(field.Seed);
        float Roll(float min, float max) => min + (float)random.NextDouble() * (max - min);
        List<FlowCell> cells = field.Flow.Cells;
        var order = new int[cells.Count];
        for (int i = 0; i < order.Length; i++) order[i] = i;

        for (int i = order.Length - 1; i > 0; i--)
        {
            int other = random.Next(i + 1);
            (order[i], order[other]) = (order[other], order[i]);
        }

        var taken = new Dictionary<(int, int), List<Vector3>>();

        bool Free(Vector3 at, float apart)
        {
            int x = Mathf.FloorToInt(at.x / spacing), z = Mathf.FloorToInt(at.z / spacing);

            for (int n = 0; n < 9; n++)
            {
                if (taken.TryGetValue((x + n % 3 - 1, z + n / 3 - 1), out List<Vector3> near) && near.Exists(other => (other - at).sqrMagnitude < apart * apart))
                {
                    return false;
                }
            }

            return true;
        }

        // The low ground first, and close together.
        foreach (bool low in new[] { true, false })
        {
            foreach (int i in order)
            {
                FlowCell cell = cells[i];

                if (cell.Low > 0.4f != low || cell.Share > 0.93f)
                {
                    continue;
                }

                yield return null;
                float wide = low ? Roll(lowSize.x, lowSize.y) : Roll(size.x, size.y) * Mathf.Lerp(1f, 0.7f, cell.Share);
                float high = low ? Mathf.Max(wide * 0.6f, (cell.Low + 1f) * 1.25f) : wide * (small ? grenadeHigh : 0.6f);
                float apart = (low ? lowSpacing : spacing) * 0.87f;
                float shake = cell.Solid ? 0f : field.Flow.Style.Cell * (low ? 0.25f : 0.5f);
                var where = new Vector3(cell.X + Roll(-shake, shake), cell.Floor + (low ? high * 0.32f : wide * 0.06f), cell.Z + Roll(-shake, shake));

                // Not through the walls round it: smaller ones there, and more.
                if (cell.Solid && Free(where, tightSpacing))
                {
                    Vector3 fitted = where;
                    fitted.y = cell.Floor + Mathf.Min(1.2f, cell.Tall * 0.5f);
                    float fits = CloudGround.Fit(ref fitted, wide, cell.Floor);

                    if (fits < wide)
                    {
                        apart = Mathf.Max(tightSpacing, apart * fits / wide);
                        high = Mathf.Min(high, Mathf.Min(fits * 1.2f, cell.Tall * 1.1f));
                        wide = fits;
                        where = fitted;
                    }
                }

                if (!Free(where, apart))
                {
                    continue;
                }

                (int, int) at = (Mathf.FloorToInt(where.x / spacing), Mathf.FloorToInt(where.z / spacing));
                if (!taken.TryGetValue(at, out List<Vector3> here)) taken[at] = here = new List<Vector3>();
                here.Add(where);
                Vector3 from = SmokeCloud.Back(cells, i, small ? 3f : 6f, where);
                coming.Add(new Puff { at = Mathf.Max(0f, cell.At - (small ? 0.4f : 1f)), from = from, where = where, size = wide, high = high, turn = Roll(0f, 360f) });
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
        if (planning != null)
        {
            if (!flow.Done)
            {
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();

            while (planning.MoveNext())
            {
                if (Application.isPlaying && watch.Elapsed.TotalMilliseconds > 1.0)
                {
                    return;
                }
            }

            planning = null;
        }

        int due = 0;

        while (due < coming.Count && coming[due].at <= since)
        {
            Puff puff = coming[due++];

            // All gone when the gas is, some a little before.
            float life = Mathf.Max(0.5f, lasts.Seconds - since - (puff.turn % 10f) * (0.4f / GasRules.Barrage.Seconds * lasts.Seconds));
            puffs.Emit(new ParticleSystem.EmitParams
            {
                position = puff.from,
                velocity = SmokeCloud.Speed(puff.from, puff.where, life),
                startLifetime = life,
                startSize3D = new Vector3(puff.size, puff.high, puff.size),
                rotation3D = new Vector3(0f, puff.turn, 0f)
            }, 1);
        }

        coming.RemoveRange(0, due);

        if (since > lasts.Seconds + 1f && Application.isPlaying)
        {
            Destroy(gameObject);
        }
    }
}
