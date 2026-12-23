using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// The red marks over enemies shown up by a flare. Drawn with the picture itself
// and not on top of it: through walls and ground, but behind every soldier in
// sight (and the player's own hands and gun), so that a mark never hides a man,
// and under all of the HUD. Installs itself; not on headless servers.
public static class SpotMarks
{
    // Asked right before the player's camera draws; answer with Show.
    public static event System.Action Gather;

    private static readonly List<Vector3> feet = new List<Vector3>();
    private static readonly List<Renderer> men = new List<Renderer>();
    private static float menFoundAt = -10f;
    private static Material material;
    private static Font font;
    private static Mesh mesh;
    private static MarkPass pass;

    // Laid down before the picture is turned into screen colours.
    private static readonly Color Red = new Color(1f, 0.12f, 0.08f, 1f).linear;
    private static readonly Color Edge = new Color(0f, 0f, 0f, 0.55f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeCamera;

        if (!FrontAmbience.Headless)
        {
            RenderPipelineManager.beginCameraRendering += BeforeCamera;
        }
    }

    public static void Show(Vector3 at)
    {
        feet.Add(at);
    }

    private static void BeforeCamera(ScriptableRenderContext context, Camera camera)
    {
        if (Gather == null || camera != PlayerNetworkSetup.LocalPlayerCamera)
        {
            return;
        }

        feet.Clear();
        Gather();

        if (feet.Count > 0)
        {
            Draw(camera);
        }
    }

    private static void Draw(Camera camera)
    {
        if (material == null)
        {
            material = new Material(Resources.Load<Shader>("SpotMark"));
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            mesh = new Mesh { name = "Spot marks" };
            mesh.MarkDynamic();
            pass = new MarkPass { renderPassEvent = RenderPassEvent.AfterRenderingTransparents };
        }

        // Everybody there is, now and then: men come, die and lie about.
        if (Mathf.Abs(Time.unscaledTime - menFoundAt) > 0.5f)
        {
            menFoundAt = Time.unscaledTime;
            men.Clear();

            foreach (SoldierAnimationDriver man in Object.FindObjectsByType<SoldierAnimationDriver>())
            {
                men.AddRange(man.GetComponentsInChildren<Renderer>());
            }

            foreach (Renderer own in camera.GetComponentsInChildren<Renderer>())
            {
                if (!men.Contains(own))
                {
                    men.Add(own);
                }
            }
        }

        Build(camera);
        pass.Set(material, mesh, men);
        camera.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass);
    }

    // ---- The marks: a small arrow, and how far off he is ----

    private static readonly List<Vector3> points = new List<Vector3>();
    private static readonly List<Vector3> uvs = new List<Vector3>();
    private static readonly List<Color> colours = new List<Color>();
    private static readonly List<int> order = new List<int>();

    private static void Build(Camera camera)
    {
        points.Clear();
        uvs.Clear();
        colours.Clear();
        order.Clear();
        const int fontSize = 32;
        font.RequestCharactersInTexture("0123456789m", fontSize, FontStyle.Bold);

        Transform eye = camera.transform;
        // All on a plane a metre off; how near makes no difference to them.
        float unit = 2f * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / GuiScale.ReferenceHeight;

        foreach (Vector3 man in feet)
        {
            Vector3 way = man + Vector3.up * 2.2f - eye.position;
            float ahead = Vector3.Dot(way, eye.forward);

            if (ahead <= 0.1f)
            {
                continue;
            }

            Vector3 at = eye.position + way / ahead, right = eye.right * unit, up = eye.up * unit;
            Arrow(at - up * 1f, right, up, 10.5f, Edge);
            Arrow(at, right, up, 8f, Red);

            string text = Mathf.RoundToInt(Vector3.Distance(eye.position, man)) + "m";
            const float scale = 13f / fontSize;
            float width = 0f;

            foreach (char letter in text)
            {
                font.GetCharacterInfo(letter, out CharacterInfo info, fontSize, FontStyle.Bold);
                width += info.advance * scale;
            }

            float x = -width * 0.5f;

            foreach (char letter in text)
            {
                font.GetCharacterInfo(letter, out CharacterInfo info, fontSize, FontStyle.Bold);
                Letter(at + right * (x + 1f) - up * 21f, right, up, info, scale, Edge);
                Letter(at + right * x - up * 20f, right, up, info, scale, Red);
                x += info.advance * scale;
            }
        }

        mesh.Clear();
        mesh.SetVertices(points);
        mesh.SetUVs(0, uvs);
        mesh.SetColors(colours);
        mesh.SetTriangles(order, 0);
        material.SetTexture("_FontTex", font.material.mainTexture);
    }

    private static void Arrow(Vector3 at, Vector3 right, Vector3 up, float size, Color colour)
    {
        int first = points.Count;
        points.Add(at - right * size + up * size * 0.75f);
        points.Add(at + right * size + up * size * 0.75f);
        points.Add(at - up * size * 0.75f);

        for (int i = 0; i < 3; i++)
        {
            uvs.Add(Vector3.zero);
            colours.Add(colour);
            order.Add(first + i);
        }
    }

    private static void Letter(Vector3 at, Vector3 right, Vector3 up, CharacterInfo info, float scale, Color colour)
    {
        int first = points.Count;
        points.Add(at + right * (info.minX * scale) + up * (info.minY * scale));
        points.Add(at + right * (info.minX * scale) + up * (info.maxY * scale));
        points.Add(at + right * (info.maxX * scale) + up * (info.maxY * scale));
        points.Add(at + right * (info.maxX * scale) + up * (info.minY * scale));

        foreach (Vector2 uv in new[] { info.uvBottomLeft, info.uvTopLeft, info.uvTopRight, info.uvBottomRight })
        {
            uvs.Add(new Vector3(uv.x, uv.y, 1f));
            colours.Add(colour);
        }

        foreach (int corner in new[] { 0, 1, 2, 0, 2, 3 })
        {
            order.Add(first + corner);
        }
    }

    private sealed class MarkPass : ScriptableRenderPass
    {
        private sealed class Data
        {
            public Material material;
            public Mesh mesh;
            public List<Renderer> men;
        }

        private Material material;
        private Mesh mesh;
        private List<Renderer> men;

        public void Set(Material with, Mesh marks, List<Renderer> soldiers)
        {
            material = with;
            mesh = marks;
            men = soldiers;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            UniversalResourceData targets = frame.Get<UniversalResourceData>();

            using (IRasterRenderGraphBuilder builder = graph.AddRasterRenderPass("Spot marks", out Data data))
            {
                data.material = material;
                data.mesh = mesh;
                data.men = men;
                builder.SetRenderAttachment(targets.activeColorTexture, 0);
                builder.SetRenderAttachmentDepth(targets.activeDepthTexture, AccessFlags.ReadWrite);
                builder.AllowPassCulling(false);
                builder.SetRenderFunc(static (Data d, RasterGraphContext context) => Render(d, context.cmd));
            }
        }

        private static void Render(Data data, RasterCommandBuffer cmd)
        {
            foreach (Renderer man in data.men)
            {
                if (man == null || !man.enabled || !man.isVisible || man.forceRenderingOff || !man.gameObject.activeInHierarchy
                    || man is ParticleSystemRenderer)
                {
                    continue;
                }

                Mesh shape = man is SkinnedMeshRenderer skin ? skin.sharedMesh : man.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;

                for (int i = 0; shape != null && i < shape.subMeshCount; i++)
                {
                    cmd.DrawRenderer(man, data.material, i, 0);
                }
            }

            cmd.DrawMesh(data.mesh, Matrix4x4.identity, data.material, 0, 1);
        }
    }
}
