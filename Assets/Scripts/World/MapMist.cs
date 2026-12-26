using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// The mist over the map (the user's pick, number 1: a thin haze): Mirza Beig's AERO, Resources/Mist.mat, reckoned
// into a picture a third as wide and high as the screen, then laid over ground, buildings and men in one go
// (Resources/MistLayer.shader), before water, smoke, gas and sparks. As bright in the sun as the map's own fog and
// of its colour, whatever sun and fog are; thinner wherever that fog is made thinner (deploy map, kill pictures).
// Installs itself; not on headless servers. AERO may not be in the public repository: without it there is none,
// and the old patches of mist (Ambience, "Ground Mist") stay.
public static class MapMist
{
    // The screen's width and height divided by this: an odd number, or a point of it would lie between two of the screen's.
    public const int Smaller = 3;

    // The map's own fog as it is set (LightingSetup.FogDensity).
    private const float MapFog = 0.0055f;

    // Metres up at which it begins to thin out, and is gone: it is only reckoned near the camera, which would show from the air.
    private const float ThinsFrom = 14f, GoneFrom = 40f;

    // Metres round the player with none at all (his wish: everything close by looked pale). The set-up tool's pictures of the other looks change it.
    public const float ClearFor = 35f;
    public static float NoneWithin = ClearFor;

    private static readonly int Density = Shader.PropertyToID("_Density"), Colour = Shader.PropertyToID("_Colour"), Ambient = Shader.PropertyToID("_AmbientLighting"),
        Behind = Shader.PropertyToID("_BlitTexture"), ScaleBias = Shader.PropertyToID("_BlitScaleBias"), Reach = Shader.PropertyToID("_Max_Distance"),
        Mist = Shader.PropertyToID("_WW_Mist"), Size = Shader.PropertyToID("_WW_MistSize"), Screen = Shader.PropertyToID("_WW_MistScreen"), Own = Shader.PropertyToID("_WW_MistOwn");

    private static MistPass pass;

    public static bool On => pass != null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Start()
    {
        pass = null;
        NoneWithin = ClearFor;

        if (FrontAmbience.Headless || !Install(Resources.Load<Material>("Mist")))
        {
            return;
        }

        FrontAmbience front = Object.FindAnyObjectByType<FrontAmbience>();
        Transform patches = front != null ? front.transform.Find("Ground Mist") : null;

        if (patches != null)
        {
            patches.gameObject.SetActive(false);
        }
    }

    // The set-up tool's pictures call it themselves. null = none.
    public static bool Install(Material mist)
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        pass = null;
        Shader layer = Resources.Load<Shader>("MistLayer");

        // A material whose shader is not there would fill the screen with pink.
        if (mist == null || layer == null || mist.shader == null || !mist.shader.isSupported || mist.shader.FindPropertyIndex("_Max_Distance") < 0)
        {
            return false;
        }

        pass = new MistPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents, mist = mist, over = new Material(layer) { hideFlags = HideFlags.DontSave } };
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
        return true;
    }

    private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (pass == null || !RenderSettings.fog || camera.orthographic || camera.cameraType != CameraType.Game)
        {
            return;
        }

        float share = RenderSettings.fogDensity / MapFog * Mathf.InverseLerp(GoneFrom, ThinsFrom, camera.transform.position.y);

        if (share > 0.01f)
        {
            pass.share = share;
            camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
        }
    }

    private sealed class MistPass : ScriptableRenderPass
    {
        public Material mist, over;
        public float share;
        private readonly MaterialPropertyBlock with = new MaterialPropertyBlock(), laid = new MaterialPropertyBlock();

        private sealed class Data
        {
            public Material material;
            public MaterialPropertyBlock with;
            public TextureHandle mist;
        }

        public MistPass()
        {
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData targets = frame.Get<UniversalResourceData>();
            UniversalLightData lights = frame.Get<UniversalLightData>();

            if (lights.mainLightIndex < 0 || !targets.cameraDepthTexture.IsValid())
            {
                return;
            }

            // Full sun x this = the map's fog. Its shadows are as dark as the material's ambient scale says.
            Color own = RenderSettings.fogColor.linear, sun = lights.visibleLights[lights.mainLightIndex].finalColor;
            with.SetColor(Colour, new Color(own.r / Mathf.Max(0.01f, sun.r), own.g / Mathf.Max(0.01f, sun.g), own.b / Mathf.Max(0.01f, sun.b), 1f).gamma);
            with.SetVector(Ambient, new Vector4(sun.r, sun.g, sun.b, 0f));
            with.SetFloat(Density, mist.GetFloat(Density) * share);
            // Red behind it: what is left of the red tells how much one sees through it (MistLayer).
            with.SetTexture(Behind, Texture2D.redTexture);
            with.SetVector(ScaleBias, new Vector4(1f, 1f, 0f, 0f));

            RenderTextureDescriptor desc = frame.Get<UniversalCameraData>().cameraTargetDescriptor;
            Vector4 screen = new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height);
            desc.width = Mathf.Max(1, desc.width / Smaller);
            desc.height = Mathf.Max(1, desc.height / Smaller);
            desc.msaaSamples = 1;
            desc.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
            desc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
            TextureHandle small = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "_WW_Mist", false);
            laid.SetVector(Size, new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height));
            laid.SetVector(Screen, screen);
            laid.SetVector(Own, new Vector4(own.r / Mathf.Max(0.001f, own.g), mist.GetFloat(Reach), NoneWithin, 0f));

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mist", out Data data))
            {
                data.material = mist;
                data.with = with;
                builder.UseTexture(targets.cameraDepthTexture);
                if (targets.mainShadowsTexture.IsValid()) builder.UseTexture(targets.mainShadowsTexture);
                builder.SetRenderAttachment(small, 0);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) => context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, d.with));
            }

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Mist over the view", out Data data))
            {
                data.material = over;
                data.with = laid;
                data.mist = small;
                builder.UseTexture(small);
                builder.UseTexture(targets.cameraDepthTexture);
                builder.SetRenderAttachment(targets.activeColorTexture, 0);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    d.with.SetTexture(Mist, d.mist);
                    context.cmd.DrawProcedural(Matrix4x4.identity, d.material, 0, MeshTopology.Triangles, 3, 1, d.with);
                });
            }
        }
    }
}
