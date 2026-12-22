using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Better-looking light without changing the map's colours or shades: the sun,
// fill light, sky, ambient and grading stay as they are. This only raises the
// quality: shadows out to 120 m (were cut off at 50) at 4096 with high-quality
// soft edges and tighter cascades, fuller ambient occlusion in corners and
// under things, and 4x MSAA on edges. The fog is the map's own.
//
// Tools > Wire and Warfare > Set Up Lighting, or batch:
//   -executeMethod LightingSetup.RunFromCommandLine
// which also renders Builds/lighting-shots/before-*.png and after-*.png.
// The map builder calls Apply on every rebuild.
public static class LightingSetup
{
    private const string ScenePath = "Assets/Test Area.unity";
    private const string RendererPath = "Assets/Settings/PC_Renderer.asset";

    // The map's fog (unchanged from the original builder values).
    private static readonly Color FogColour = new Color(0.6f, 0.6f, 0.57f);
    private const float FogDensity = 0.0055f;

    // Shadows.
    private const float ShadowDistance = 120f;
    private const int ShadowResolution = 4096;
    private static readonly Vector3 CascadeSplits = new Vector3(0.067f, 0.2f, 0.467f); // 8, 24, 56 m
    private const float CascadeBorder = 0.15f;
    private const int SoftShadowHigh = 3; // SoftShadowQuality.High

    // Ambient occlusion (SSAO renderer feature).
    private const float AoIntensity = 0.5f;
    private const float AoRadius = 0.4f;
    private const int AoSamplesHigh = 0; // AOSampleOption.High

    private const int Msaa = 4;

    [MenuItem("Tools/Wire and Warfare/Set Up Lighting")]
    public static void SetUpFromMenu()
    {
        var report = new StringBuilder("Lighting\n");
        Apply(report);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log(report.ToString());
    }

    public static void RunFromCommandLine()
    {
        var report = new StringBuilder("Lighting\n");
        var scene = EditorSceneManager.OpenScene(ScenePath);
        Shots("before");
        Apply(report);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Shots("after");
        Debug.Log(report.ToString());
    }

    public static void Apply(StringBuilder report)
    {
        report ??= new StringBuilder();

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = FogDensity;
        RenderSettings.fogColor = FogColour;

        SetSunShadows(report);
        SetPipeline(report);
        SetAmbientOcclusion(report);
    }

    // Only the shadow filtering of shadow-casting directional lights: colour,
    // intensity, angle and strength are left alone.
    private static void SetSunShadows(StringBuilder report)
    {
        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (light.type != LightType.Directional || light.shadows == LightShadows.None)
            {
                continue;
            }

            light.shadows = LightShadows.Soft;
            UniversalAdditionalLightData data = light.GetUniversalAdditionalLightData();
            var serialized = new SerializedObject(data);
            SerializedProperty quality = serialized.FindProperty("m_SoftShadowQuality");

            if (quality != null)
            {
                quality.intValue = SoftShadowHigh;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            EditorUtility.SetDirty(light);
            EditorUtility.SetDirty(data);
            report.Append("  soft shadows high on ").Append(light.name).Append('\n');
        }
    }

    private static void SetPipeline(StringBuilder report)
    {
        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;

        if (pipeline == null)
        {
            report.Append("  no URP asset\n");
            return;
        }

        pipeline.shadowDistance = ShadowDistance;
        pipeline.shadowCascadeCount = 4;
        pipeline.cascade4Split = CascadeSplits;
        pipeline.cascadeBorder = CascadeBorder;
        pipeline.mainLightShadowmapResolution = ShadowResolution;
        pipeline.msaaSampleCount = Msaa;
        EditorUtility.SetDirty(pipeline);
        report.Append("  shadows ").Append(ShadowDistance).Append(" m at ").Append(ShadowResolution)
            .Append(", MSAA ").Append(Msaa).Append("x on ").Append(AssetDatabase.GetAssetPath(pipeline)).Append('\n');
    }

    private static void SetAmbientOcclusion(StringBuilder report)
    {
        Object ao = AssetDatabase.LoadAllAssetsAtPath(RendererPath).FirstOrDefault(a => a != null && a.GetType().Name == "ScreenSpaceAmbientOcclusion");

        if (ao == null)
        {
            report.Append("  no ambient occlusion feature on ").Append(RendererPath).Append('\n');
            return;
        }

        var serialized = new SerializedObject(ao);
        serialized.FindProperty("m_Active").boolValue = true;
        serialized.FindProperty("m_Settings.Intensity").floatValue = AoIntensity;
        serialized.FindProperty("m_Settings.Radius").floatValue = AoRadius;
        serialized.FindProperty("m_Settings.Samples").intValue = AoSamplesHigh;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(ao);
        report.Append("  ambient occlusion ").Append(AoIntensity).Append(", radius ").Append(AoRadius).Append(", high samples\n");
    }

    // ---------------------------------------------------------------- pictures

    private static void Shots(string prefix)
    {
        Terrain terrain = Object.FindAnyObjectByType<Terrain>();

        if (terrain == null)
        {
            return;
        }

        string folder = Path.GetFullPath("Builds/lighting-shots");
        Directory.CreateDirectory(folder);

        Vector3 Eye(float x, float z) => new Vector3(x, terrain.SampleHeight(new Vector3(x, 0f, z)) + terrain.transform.position.y + 1.65f, z);

        Shoot(folder, prefix + "-1-front-trench", Eye(25.5f, 144f), Quaternion.Euler(2f, 180f, 0f));
        Shoot(folder, prefix + "-2-main-bridge", Eye(46f, 24f), Quaternion.Euler(3f, 182f, 0f));
        Shoot(folder, prefix + "-3-quay-street", Eye(20f, 22f), Quaternion.Euler(3f, 90f, 0f));
        Shoot(folder, prefix + "-4-no-mans-land", Eye(45f, 172f) + Vector3.up * 2f, Quaternion.Euler(8f, 180f, 0f));
    }

    private static void Shoot(string folder, string name, Vector3 position, Quaternion rotation)
    {
        var go = new GameObject("LightingShotCamera");
        Camera cam = go.AddComponent<Camera>();
        UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        go.transform.SetPositionAndRotation(position, rotation);
        cam.fieldOfView = 70f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 2000f;

        var pipeline = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
        var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        rt.antiAliasing = pipeline != null ? Mathf.Max(1, pipeline.msaaSampleCount) : 1;
        cam.targetTexture = rt;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(folder, name + ".png"), tex.EncodeToPNG());

        RenderTexture.active = null;
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(go);
    }
}
