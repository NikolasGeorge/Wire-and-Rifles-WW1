using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Dead grass, thistles and stubble on what is left of the fields: small flat blades
// in the ground's own colours, thick in the back country, thin in no man's land, none
// on roads, in trenches and under roofs. Terrain details, so that thousands cost next
// to nothing; GroundGrass (on the terrain) takes them away where the ground is dug.
// Own dice, last of all: nothing else moves. Batch: GrassFromCommandLine plants only
// this, without building the map again.
public static partial class MapBuilder
{
    private const int GrassCells = 1024;

    public static void GrassFromCommandLine()
    {
        UnityEngine.SceneManagement.Scene scene = EditorSceneManager.OpenScene(ScenePath);
        if (!BeginPlan()) return;
        footprints.Clear();
        PlanLayout();
        report.Clear();
        PlantGrass();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log("[MapBuilder] " + report);
        GrassShots();
    }

    private static void GrassShots()
    {
        string folder = Path.GetFullPath("Builds/map-shots");
        Shoot(folder, "grass-1-behind-the-front", Eye(49f, 204f), Quaternion.Euler(9f, 200f, 0f), 0f);
        Shoot(folder, "grass-2-no-mans-land", Eye(34f, 104f), Quaternion.Euler(9f, 190f, 0f), 0f);
        Shoot(folder, "grass-3-west", Eye(-22f, 72f), Quaternion.Euler(8f, 150f, 0f), 0f);
        Shoot(folder, "grass-4-crouched", Eye(12f, 90f) - Vector3.up * 0.55f, Quaternion.Euler(3f, 175f, 0f), 0f);
        Shoot(folder, "grass-5-trench", Eye(45f, SpawnZ - 6f), Quaternion.Euler(8f, 0f, 0f), 0f);
        Shoot(folder, "grass-6-above", new Vector3(20f, 46f, 40f), Quaternion.Euler(38f, 10f, 0f), 0f);
    }

    private static void PlantGrass()
    {
        TerrainData data = terrain.terrainData;
        data.SetDetailResolution(GrassCells, 32);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);

        data.detailPrototypes = NatureSetup.OnTheGround.Select((name, n) =>
        {
            bool grass = name.StartsWith("Grass_"), upright = name == "Reeds" || name == "Thistle";
            return new DetailPrototype
            {
                prototype = NatureSetup.OnGround(name), usePrototypeMesh = true, useInstancing = true, renderMode = DetailRenderMode.VertexLit,
                minWidth = 0.8f, maxWidth = 1.35f, minHeight = grass ? 0.75f : 0.8f, maxHeight = grass ? 1.3f : name == "Reeds" ? 1.25f : 1.1f, noiseSpread = 0.4f, noiseSeed = 3 + n * 9,
                alignToGround = grass ? 0.7f : upright ? 0.1f : 1f, positionJitter = 1f
            };
        }).ToArray();

        float cell = data.size.x / GrassCells;
        Vector3 origin = terrain.transform.position;
        float[,,] paint = data.GetAlphamaps(0, 0, data.alphamapWidth, data.alphamapHeight);
        var dice = new System.Random(1930);
        var layers = new int[NatureSetup.OnTheGround.Length][,];
        for (int i = 0; i < layers.Length; i++) layers[i] = new int[GrassCells, GrassCells];
        Physics.SyncTransforms();
        int planted = 0, under = 0;

        for (int k = 0; k < GrassCells; k++)
        {
            for (int i = 0; i < GrassCells; i++)
            {
                double throwOne = dice.NextDouble(), throwTwo = dice.NextDouble();
                var p = new Vector2(origin.x + (i + 0.5f) * cell, origin.z + (k + 0.5f) * cell);
                if (p.x < PlayArea.xMin - 90f || p.x > PlayArea.xMax + 90f || p.y < PlayArea.yMin - 60f || p.y > PlayArea.yMax + 60f) continue;

                int ax = Mathf.Clamp((int)((i + 0.5f) / GrassCells * data.alphamapWidth), 0, data.alphamapWidth - 1);
                int az = Mathf.Clamp((int)((k + 0.5f) / GrassCells * data.alphamapHeight), 0, data.alphamapHeight - 1);
                float grass = paint[az, ax, 0], mud = paint[az, ax, 1] + paint[az, ax, 3] * 0.4f;

                // In clumps, as it grows.
                float clump = Mathf.PerlinNoise(p.x * 0.085f + 31f, p.y * 0.085f + 7f) * 0.65f + Mathf.PerlinNoise(p.x * 0.31f + 3f, p.y * 0.31f + 53f) * 0.35f;
                float share = (grass + mud * 0.28f) * Mathf.InverseLerp(0.46f, 0.7f, clump);
                if (share < 0.06f || data.GetSteepness((i + 0.5f) / GrassCells, (k + 0.5f) / GrassCells) > 32f) continue;

                bool back = Mathf.Abs(p.y) > FrontZ + 8f;       // it lives on there
                float many = share * (back ? 9.5f : 7f);
                int count = Mathf.Min(back ? 9 : 7, (int)many + (throwOne < many - (int)many ? 1 : 0));
                if (count == 0) continue;
                if (NearTrench(p, 0.5f) || LaneDistance(p) < 2.2f) continue;

                // Under a roof, a bridge or a wreck, or where a house stands.
                float ground = GroundAt(p.x, p.y);

                if (Physics.Raycast(new Vector3(p.x, ground + 12f, p.y), Vector3.down, out RaycastHit hit, 11.9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && !(hit.collider is TerrainCollider))
                {
                    under++;
                    continue;
                }

                // Straw where it is thick, dark stubble in the mud.
                int kind = throwTwo < clump * 0.45 ? 1 : throwTwo > 0.92 - mud * 0.6 ? 2 : 0;
                layers[kind][k, i] = count;
                planted += count;
            }
        }

        PlantUndergrowth(data, paint, layers);
        for (int i = 0; i < layers.Length; i++) data.SetDetailLayer(0, 0, i, layers[i]);
        GroundGrass grown = terrain.GetComponent<GroundGrass>();
        if (grown == null) grown = terrain.gameObject.AddComponent<GroundGrass>();
        terrain.drawTreesAndFoliage = true;
        terrain.detailObjectDensity = grown.amount;
        terrain.detailObjectDistance = grown.distance;
        EditorUtility.SetDirty(data);
        report.AppendLine("Grass: " + planted + " tufts, " + under + " spots under something left bare");
    }
}
