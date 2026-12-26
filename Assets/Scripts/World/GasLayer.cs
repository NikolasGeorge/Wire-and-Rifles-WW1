using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draws the gas (GasCloud's puffs, Shaders/GasPuff) for every camera there is, while there is any: first
// into a picture of its own, half as wide and high as the screen, soft as it is, then in one go over the
// view (Shaders/GasLayer). Installs itself; not on headless servers.
public static class GasLayer
{
    // The screen's width and height divided by this.
    public const int Smaller = 2;

    private static readonly int Gas = Shader.PropertyToID("_WW_Gas"), Far = Shader.PropertyToID("_WW_GasFar"), Opacity = Shader.PropertyToID("_WW_GasOpacity"),
        Size = Shader.PropertyToID("_WW_GasSize"), Screen = Shader.PropertyToID("_WW_GasScreen");

    private static GasPass pass;
    private static MeshRenderer over;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Start()
    {
        if (!FrontAmbience.Headless)
        {
            Install();
        }
    }

    // The set-up tool's pictures call it themselves.
    public static void Install()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;
        RenderPipelineManager.beginCameraRendering += BeforeCamera;
    }

    private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        Material layer = GasCloud.Layer;
        bool shown = layer != null && !camera.orthographic && camera.cameraType != CameraType.Preview && camera.cameraType != CameraType.Reflection;

        if (over != null)
        {
            over.enabled = shown;
        }

        if (!shown)
        {
            return;
        }

        if (over == null)
        {
            // Three corners that cover the screen wherever it looks.
            var mesh = new Mesh { name = "Gas layer", vertices = new Vector3[3], triangles = new[] { 0, 1, 2 }, bounds = new Bounds(Vector3.zero, Vector3.one * 100000f), hideFlags = HideFlags.DontSave };
            var go = new GameObject("Gas Cloud Layer") { hideFlags = HideFlags.DontSave }; // "Cloud": it stays in the kill film
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            over = go.AddComponent<MeshRenderer>();
            over.shadowCastingMode = ShadowCastingMode.Off;
            over.receiveShadows = false;
            over.lightProbeUsage = LightProbeUsage.Off;
            over.reflectionProbeUsage = ReflectionProbeUsage.Off;
            over.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        over.sharedMaterial = layer;
        pass ??= new GasPass { renderPassEvent = RenderPassEvent.BeforeRenderingTransparents };
        pass.opacity = GasCloud.Opacity;
        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    private sealed class GasPass : ScriptableRenderPass
    {
        private static readonly ShaderTagId Puffs = new ShaderTagId("GasPuff");
        public float opacity;

        private sealed class Data
        {
            public RendererListHandle puffs;
            public Vector4 size, screen;
            public float opacity;
        }

        public GasPass()
        {
            ConfigureInput(ScriptableRenderPassInput.Depth);
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData targets = frame.Get<UniversalResourceData>();
            UniversalCameraData camera = frame.Get<UniversalCameraData>();
            UniversalRenderingData rendering = frame.Get<UniversalRenderingData>();
            RenderTextureDescriptor desc = camera.cameraTargetDescriptor;
            Vector4 screen = new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height);
            desc.width = Mathf.Max(1, desc.width / Smaller);
            desc.height = Mathf.Max(1, desc.height / Smaller);
            desc.msaaSamples = 1;
            desc.depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.None;
            desc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16B16A16_SFloat;
            TextureHandle gas = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "_WW_Gas", true);
            desc.graphicsFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.R16G16_SFloat;
            TextureHandle far = UniversalRenderer.CreateRenderGraphTexture(graph, desc, "_WW_GasFar", true);

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Gas", out Data data))
            {
                var sorting = new SortingSettings(camera.camera) { criteria = SortingCriteria.CommonTransparent };
                var drawing = new DrawingSettings(Puffs, sorting) { perObjectData = PerObjectData.None };
                var filter = new FilteringSettings(RenderQueueRange.all);
                data.puffs = graph.CreateRendererList(new RendererListParams(rendering.cullResults, drawing, filter));
                data.size = new Vector4(1f / desc.width, 1f / desc.height, desc.width, desc.height);
                data.screen = screen;
                data.opacity = opacity;
                builder.UseRendererList(data.puffs);
                builder.UseTexture(targets.cameraDepthTexture);
                builder.SetRenderAttachment(gas, 0);
                builder.SetRenderAttachment(far, 1);
                builder.AllowPassCulling(false);
                builder.AllowGlobalStateModification(true);
                builder.SetGlobalTextureAfterPass(gas, Gas);
                builder.SetGlobalTextureAfterPass(far, Far);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) =>
                {
                    context.cmd.SetGlobalVector(Size, d.size);
                    context.cmd.SetGlobalVector(Screen, d.screen);
                    context.cmd.SetGlobalFloat(Opacity, d.opacity);
                    context.cmd.DrawRendererList(d.puffs);
                });
            }
        }
    }
}
