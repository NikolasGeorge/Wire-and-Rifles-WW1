using System.Collections.Generic;
using TMPro;
using UnityEngine;

// What a dugout gets once it is finished, on the screens only: its lantern is lit, the
// company's name is painted over the door, steps are laid on the way down to it where it
// has one, clods lie where its earth runs out into the ground, and the cloth in the door
// goes aside for whoever walks through.
public class DugoutFittings : MonoBehaviour
{
    private const float Near = 1.1f;        // metres from the cloth
    private const int MostSteps = 9;

    private FortificationStructure dugout;
    private Transform[] cloth;
    private GameObject step, clod, clods;
    private Mesh strewn, earth;
    private readonly List<MeshFilter> heaps = new List<MeshFilter>();
    private readonly List<MeshRenderer> rubble = new List<MeshRenderer>();
    private static Material soil;       // for all of them: there is one ground
    private readonly List<GameObject> steps = new List<GameObject>();
    private float open, wanted, lookAgain;
    private bool layAgain, dark;
    private readonly List<GameObject> flames = new List<GameObject>();
    private int pieces;

    public const string EarthShader = "Wire and Warfare/Earth On Ground";

    public static void Fit(FortificationStructure finished)
    {
        if (!FrontAmbience.Headless)
        {
            finished.gameObject.AddComponent<DugoutFittings>().Begin(finished);
        }
    }

    private void Begin(FortificationStructure finished)
    {
        dugout = finished;

        foreach (LanternGlow flame in GetComponentsInChildren<LanternGlow>(true))
        {
            flame.gameObject.SetActive(true);
            flames.Add(flame.gameObject);
        }

        var halves = new List<Transform>();

        foreach (Transform part in GetComponentsInChildren<Transform>(true))
        {
            if (part.name.StartsWith("Cloth ")) halves.Add(part);
            if (part.name == "Step") step = part.gameObject;
            if (part.name == "Clod") clod = part.gameObject;
            else if (part.parent != null && part.parent.name == FortificationStructure.RubbleName) { if (part.TryGetComponent(out MeshRenderer fallen) && fallen.sharedMaterial.shader.name == EarthShader) rubble.Add(fallen); }
            else if (part.TryGetComponent(out MeshRenderer skin) && skin.sharedMaterial != null && skin.sharedMaterial.shader.name == EarthShader) heaps.Add(part.GetComponent<MeshFilter>());
        }

        cloth = halves.ToArray();
        ObjectiveCaptureZone point = FortificationManager.PointOf(transform.position, transform.eulerAngles.y);
        var paint = new GameObject("Name").AddComponent<TextMeshPro>();
        paint.transform.SetParent(transform, false);

        // On the board over the door (DugoutSetup), just before its face.
        paint.transform.localPosition = new Vector3(0f, DugoutRules.DoorTall + 0.055f, -0.29f);
        paint.rectTransform.sizeDelta = new Vector2(1.8f, 0.2f);
        paint.alignment = TextAlignmentOptions.Center;
        paint.textWrappingMode = TextWrappingModes.NoWrap;
        paint.fontSize = 1.05f;
        paint.color = new Color(0.72f, 0.67f, 0.55f);
        GuiFonts.Heading(paint);
        paint.text = DugoutRules.Name(point != null ? point.objectiveLetter : "", dugout.team == Team.CentralPowers);
        LaySteps();
        ShapeEarth();
        StrewClods();
        GoDark();
        DugoutWater.Board(transform, step, DugoutWater.Add(transform));
    }

    // Blown up: rubble where the cloth hung, and no light down there. Until it is repaired.
    public void GoDark()
    {
        dark = dugout.BlownUp;

        foreach (Transform half in cloth)
        {
            half.gameObject.SetActive(!dark);
        }

        foreach (GameObject flame in flames)
        {
            flame.SetActive(!dark);
        }
    }

    // Its earth is drawn over into the ground it stands on, and painted as that is there.
    public void ShapeEarth()
    {
        Terrain terrain = Terrain.activeTerrain;

        if (terrain == null || heaps.Count == 0)
        {
            return;
        }

        if (soil == null)
        {
            soil = new Material(heaps[0].GetComponent<MeshRenderer>().sharedMaterial);
        }

        TerrainData data = terrain.terrainData;
        TerrainLayer[] layers = data.terrainLayers;
        var tiles = new Vector4(5f, 5f, 5f, 5f);

        for (int i = 0; i < 4 && i < layers.Length; i++)
        {
            soil.SetTexture("_Layer" + i, layers[i].diffuseTexture);
            soil.SetTexture("_Relief" + i, layers[i].normalMapTexture);
            tiles[i] = layers[i].tileSize.x;
        }

        soil.SetVector("_Tiles", tiles);
        soil.SetVector("_Frame", new Vector4(terrain.transform.position.x, terrain.transform.position.z, data.size.x, data.size.z));
        soil.SetFloat("_Grounded", data.alphamapTextureCount > 0 ? 1f : 0f);
        soil.SetTexture("_Control", data.alphamapTextureCount > 0 ? data.GetAlphamapTexture(0) : null);
        soil.SetTexture("_GroundNormal", terrain.normalmapTexture);
        soil.SetFloat("_HasNormals", terrain.normalmapTexture != null ? 1f : 0f);

        if (earth == null)
        {
            earth = new Mesh { name = "Earth" };
        }

        DugoutEarth.Fill(earth, Ground);

        foreach (MeshFilter heap in heaps)
        {
            heap.sharedMesh = earth;
            heap.GetComponent<MeshRenderer>().sharedMaterial = soil;
        }

        foreach (MeshRenderer fallen in rubble)
        {
            fallen.sharedMaterial = soil;
        }
    }

    // Over the sill, at a spot in its own axes.
    private float Ground(float x, float z)
    {
        Terrain terrain = Terrain.activeTerrain;
        return terrain.SampleHeight(transform.TransformPoint(new Vector3(x, 0f, z))) + terrain.transform.position.y - transform.position.y;
    }

    private void OnEnable()
    {
        TerrainDigManager.Dug += OnDug;
        TerrainDigManager.GroundReset += OnGroundReset;
    }

    private void OnDisable()
    {
        TerrainDigManager.Dug -= OnDug;
        TerrainDigManager.GroundReset -= OnGroundReset;
    }

    private void OnDestroy()
    {
        DugoutWater.Remove(transform);

        foreach (Mesh made in new[] { strewn, earth })
        {
            if (made != null)
            {
                if (Application.isPlaying) Destroy(made); else DestroyImmediate(made);
            }
        }
    }

    // Where the heap and the ground meet, and at the foot of the cut beside the front. In
    // one mesh; not before trench walls.
    public void StrewClods()
    {
        Terrain terrain = Terrain.activeTerrain;
        Mesh lump = clod != null ? clod.GetComponent<MeshFilter>().sharedMesh : null;

        if (terrain == null || lump == null || !lump.isReadable)
        {
            return;
        }

        var random = new System.Random(Mathf.RoundToInt(transform.position.x * 10f) * 397 ^ Mathf.RoundToInt(transform.position.z * 10f));
        float Any(float from, float to) => from + (to - from) * (float)random.NextDouble();
        var walls = new List<Vector3>();
        var lumps = new List<CombineInstance>();

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (FortificationManager.IsTrenchWall(structure.type) && (structure.transform.position - transform.position).sqrMagnitude < 100f)
            {
                walls.Add(transform.InverseTransformPoint(structure.transform.position));
            }
        }

        void Lay(float x, float z)
        {
            if (lumps.Count < MostClods && !walls.Exists(wall => Mathf.Abs(wall.x - x) < 1.6f && Mathf.Abs(wall.z - z) < 1f))
            {
                float size = Any(0.05f, 0.12f) + (lumps.Count % 5 == 0 ? Any(0.05f, 0.11f) : 0f);
                lumps.Add(new CombineInstance
                {
                    mesh = lump,
                    transform = Matrix4x4.TRS(new Vector3(x, DugoutRules.Swelling(DugoutRules.HeapAt(x, z), Ground(x, z), DugoutRules.Swell) + size * 0.05f, z), Quaternion.Euler(Any(-25f, 25f), Any(0f, 360f), Any(-25f, 25f)), new Vector3(size, size, size * Any(0.7f, 1.2f)))
                });
            }
        }

        for (float x = 1.7f; x < DugoutRules.HeapHalf; x += 0.17f)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                float z = Any(-0.6f, 0.1f);

                if (Any(0f, 1f) < 0.3f && DugoutRules.HeapAt(side * x, 1f) > Ground(side * x, z) + 0.2f)
                {
                    Lay(side * x, z);
                }
            }
        }

        const float every = 0.3f;

        for (float x = -DugoutRules.HeapHalf; x < DugoutRules.HeapHalf; x += every)
        {
            for (float z = 0.7f; z < DugoutRules.HeapBack; z += every)
            {
                bool over = DugoutRules.HeapAt(x, z) > Ground(x, z);

                if (over != DugoutRules.HeapAt(x + every, z) > Ground(x + every, z) || over != DugoutRules.HeapAt(x, z + every) > Ground(x, z + every))
                {
                    if (Any(0f, 1f) < 0.35f) Lay(x + Any(-0.25f, 0.5f), z + Any(-0.25f, 0.5f));
                }
            }
        }

        if (clods == null)
        {
            clods = Instantiate(clod, transform);
            clods.name = "Clods";
            clods.GetComponent<MeshRenderer>().sharedMaterial = soil != null ? soil : clods.GetComponent<MeshRenderer>().sharedMaterial;
            clods.SetActive(true);
            strewn = new Mesh { name = "Clods" };
            clods.GetComponent<MeshFilter>().sharedMesh = strewn;
        }

        strewn.Clear();
        strewn.CombineMeshes(lumps.ToArray(), true, true);
    }

    private const int MostClods = 40;

    private void OnDug(Vector3 at, float radius)
    {
        layAgain |= (at - transform.position).magnitude < radius + 6f;
    }

    private void OnGroundReset() => layAgain = true;

    // Up from the door, one for every 20 cm the ground rises, till it is level again.
    public void LaySteps()
    {
        layAgain = false;
        pieces = FortificationStructure.Changes;
        Terrain terrain = Terrain.activeTerrain;
        int laid = 0;

        if (terrain != null && step != null)
        {
            float level = 0.2f, last = 0f, before = -0.6f;

            for (float z = -0.62f; z > -7f && laid < MostSteps; z -= 0.05f)
            {
                Vector3 at = transform.TransformPoint(new Vector3(0f, 0f, z));
                float up = terrain.SampleHeight(at) + terrain.transform.position.y - transform.position.y;

                // Level ground, or down again: that was the way.
                if (up < last - 0.1f || z < -2.5f && up < last + 0.1f && level > up + 0.15f && laid == 0)
                {
                    break;
                }

                if (up >= level - 0.1f)
                {
                    // Nearly level: none is needed any more.
                    if (laid > 0 && before - z > 0.7f)
                    {
                        break;
                    }

                    before = z;

                    if (laid == steps.Count)
                    {
                        steps.Add(Instantiate(step, transform));
                    }

                    steps[laid].SetActive(true);
                    steps[laid].transform.localPosition = new Vector3(0f, level, z + 0.14f);
                    laid++;
                    level += 0.2f;
                }

                last = Mathf.Max(last, up);
            }
        }

        for (int i = laid; i < steps.Count; i++)
        {
            steps[i].SetActive(false);
        }
    }

    private void Update()
    {
        if (layAgain)
        {
            LaySteps();
            ShapeEarth();
            StrewClods();
        }

        if (dugout != null && dark != dugout.BlownUp)
        {
            GoDark();
        }

        if (cloth == null || cloth.Length == 0)
        {
            return;
        }

        if (Time.time >= lookAgain)
        {
            layAgain |= pieces != FortificationStructure.Changes;
            Camera eye = Camera.main;
            bool seen = eye != null && (eye.transform.position - transform.position).sqrMagnitude < 60f * 60f;
            lookAgain = Time.time + (seen ? 0.05f : 0.5f);
            wanted = 0f;

            // Too small to be seen from further off.
            if (clods != null && clods.activeSelf != seen)
            {
                clods.SetActive(seen);
            }

            foreach (PlayerNetworkSetup man in seen ? FindObjectsByType<PlayerNetworkSetup>() : new PlayerNetworkSetup[0])
            {
                Vector3 at = transform.InverseTransformPoint(man.transform.position);

                if (Mathf.Abs(at.x) < 0.9f && Mathf.Abs(at.y) < 1.2f)
                {
                    wanted = Mathf.Max(wanted, Mathf.Clamp01((Near - Mathf.Abs(at.z)) / 0.5f));
                }
            }
        }

        open = Mathf.MoveTowards(open, wanted, Time.deltaTime * (wanted > open ? 5f : 1.8f));
        float aside = Mathf.SmoothStep(0f, 1f, open), stir = Mathf.Sin(Time.time * 0.9f + transform.position.x) * 1.6f + Mathf.Sin(Time.time * 2.3f) * 0.6f;

        foreach (Transform half in cloth)
        {
            half.localScale = new Vector3(Mathf.Lerp(1f, 0.2f, aside), 1f, Mathf.Lerp(1f, 2.2f, aside));
            half.localRotation = Quaternion.Euler(stir * (1f - aside * 0.5f), 0f, 0f);
        }
    }
}
