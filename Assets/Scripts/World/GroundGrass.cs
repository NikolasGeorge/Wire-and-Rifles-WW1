using System.Collections.Generic;
using UnityEngine;

// The dead grass on the ground (planted by MapBuilder.Grass.cs as the terrain's
// details): gone where somebody digs, a shell bursts or something is built, back again
// with the ground in a new match. Only to look at, and too low to hide anyone.
[RequireComponent(typeof(Terrain))]
public class GroundGrass : MonoBehaviour
{
    [Tooltip("How much of it there is: 1 = as planted, 0 = none.")]
    [Range(0f, 1f)] public float amount = 1f;

    [Tooltip("Metres from the camera to where it thins out to nothing.")]
    public float distance = 65f;

    private Terrain terrain;
    private readonly Dictionary<Vector2Int, int[]> taken = new Dictionary<Vector2Int, int[]>();
    private readonly HashSet<FortificationStructure> built = new HashSet<FortificationStructure>();
    private int seen = -1;

    private void OnEnable()
    {
        terrain = GetComponent<Terrain>();
        terrain.detailObjectDensity = amount;
        terrain.detailObjectDistance = distance;
        enabled = !Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null;

        if (enabled)
        {
            TerrainDigManager.Dug += OnDug;
            TerrainDigManager.GroundReset += Back;
        }
    }

    private void OnDisable()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= Back;
    }

    private void Update()
    {
        // Options > Graphics > Grass.
        if (terrain.drawTreesAndFoliage != GameSettings.Grass)
        {
            terrain.drawTreesAndFoliage = GameSettings.Grass;
        }

        if (seen == FortificationStructure.Changes)
        {
            return;
        }

        seen = FortificationStructure.Changes;
        built.RemoveWhere(s => s == null);

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.complete && !FortificationManager.IsWire(structure.type) && built.Add(structure))
            {
                Bounds shape = structure.Shape;
                Vector3 middle = structure.transform.TransformPoint(new Vector3(shape.center.x, 0f, shape.center.z));
                Gone(middle, Mathf.Max(shape.extents.x, shape.extents.z) * 0.85f);
            }
        }
    }

    // A dig is told of with a metre more round it than it is wide.
    private void OnDug(Vector3 point, float radius)
    {
        Gone(point, radius - 0.8f);
    }

    private void Gone(Vector3 point, float radius)
    {
        TerrainData data = terrain.terrainData;
        int layers = data.detailPrototypes.Length, wide = data.detailWidth;

        if (layers == 0 || wide == 0)
        {
            return;
        }

        float cell = data.size.x / wide;
        Vector3 local = point - terrain.transform.position;
        int left = Mathf.Max(0, Mathf.FloorToInt((local.x - radius) / cell)), right = Mathf.Min(wide - 1, Mathf.FloorToInt((local.x + radius) / cell));
        int low = Mathf.Max(0, Mathf.FloorToInt((local.z - radius) / cell)), high = Mathf.Min(wide - 1, Mathf.FloorToInt((local.z + radius) / cell));

        if (right < left || high < low)
        {
            return;
        }

        for (int layer = 0; layer < layers; layer++)
        {
            int[,] there = data.GetDetailLayer(left, low, right - left + 1, high - low + 1, layer);
            bool any = false;

            for (int k = low; k <= high; k++)
            {
                for (int i = left; i <= right; i++)
                {
                    float dx = (i + 0.5f) * cell - local.x, dz = (k + 0.5f) * cell - local.z;
                    int count = there[k - low, i - left];

                    if (count == 0 || dx * dx + dz * dz > (radius + cell * 0.35f) * (radius + cell * 0.35f))
                    {
                        continue;
                    }

                    var at = new Vector2Int(i, k);
                    if (!taken.TryGetValue(at, out int[] were)) taken[at] = were = new int[layers];
                    were[layer] = count;
                    there[k - low, i - left] = 0;
                    any = true;
                }
            }

            if (any)
            {
                data.SetDetailLayer(left, low, layer, there);
            }
        }
    }

    private void Back()
    {
        TerrainData data = terrain.terrainData;
        var one = new int[1, 1];

        foreach (KeyValuePair<Vector2Int, int[]> spot in taken)
        {
            for (int layer = 0; layer < spot.Value.Length; layer++)
            {
                if (spot.Value[layer] == 0) continue;
                one[0, 0] = spot.Value[layer];
                data.SetDetailLayer(spot.Key.x, spot.Key.y, layer, one);
            }
        }

        taken.Clear();
        built.Clear();
        seen = -1;
    }
}
