#if DEVELOPMENT_BUILD
using System;
using System.Collections.Generic;
using System.Linq;
using FishNet;
using Unity.Profiling;
using Unity.Profiling.LowLevel.Unsafe;
using UnityEngine;

// What a frame goes on, for a development build started with -probe: from half a minute into
// a server or a match it adds up every script's and the engine's own markers for 30 seconds
// and writes the dearest to the log, "[Probe]". Not in a build that is handed out.
public class FrameProbe : MonoBehaviour
{
    private const float After = 35f, For = 30f;
    private const int Lines = 45;

    private static readonly string[] engine =
    {
        "PlayerLoop", "Instantiate", "Instantiate.Produce", "Instantiate.Awake", "Instantiate.Copy", "GameObject.Activate", "GameObject.Deactivate", "GarbageCollectAssetsProfile",
        "Loading.UpdatePreloading", "Shader.CreateGPUProgram", "Mesh.CreateMesh", "Camera.Render", "UniversalRenderPipeline.Render", "ScriptableRenderContext.Submit", "Destroy", "Object.Destroy",
        "MeshSkinning.Update", "Physics.UpdateBodies", "Physics.FetchResults", "Animator.Initialize", "Animators.Rebind", "PostLateUpdate.UpdateAllRenderers", "BehaviourUpdate", "LateBehaviourUpdate", "FixedBehaviourUpdate", "CoroutinesDelayedCalls", "GUI.Repaint", "GUI.ProcessEvents",
        "UGUI.Rendering.UpdateBatches", "Physics.Processing", "Physics.Simulate", "Physics.SyncTransforms", "Animators.Update", "Animators.IKAndRotation",
        "ParticleSystem.Update", "Inl_UniversalRenderPipeline.RenderSingleCameraInternal", "RenderPipelineManager.DoRenderLoop_Internal()", "Culling", "GC.Collect",
        "Gfx.WaitForPresentOnGfxThread", "Gfx.WaitForGfxCommandsFromMainThread", "WaitForTargetFPS", "Terrain.Heightmap.Update", "AudioManager.Update"
    };

    private readonly List<(string name, ProfilerRecorder time, double[] sum)> marks = new List<(string, ProfilerRecorder, double[])>();
    private readonly List<(string name, ProfilerRecorder count, double[] sum)> counts = new List<(string, ProfilerRecorder, double[])>();
    private float startedAt = -1f;
    private int frames;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (!Array.Exists(Environment.GetCommandLineArgs(), a => string.Equals(a, "-probe", StringComparison.OrdinalIgnoreCase))) return;
        var host = new GameObject("FrameProbe");
        DontDestroyOnLoad(host);
        host.AddComponent<FrameProbe>();
    }

    private void Update()
    {
        var net = InstanceFinder.NetworkManager;
        if (net == null || !net.IsServerStarted && !net.IsClientStarted) return;
        if (startedAt < 0f) startedAt = Time.realtimeSinceStartup;
        float on = Time.realtimeSinceStartup - startedAt;
        if (on < After) return;

        if (marks.Count == 0)
        {
            var all = new List<ProfilerRecorderHandle>();
            ProfilerRecorderHandle.GetAvailable(all);

            foreach (ProfilerRecorderHandle handle in all)
            {
                ProfilerRecorderDescription what = ProfilerRecorderHandle.GetDescription(handle);

                if (what.UnitType == ProfilerMarkerDataUnit.TimeNanoseconds && (what.Name.EndsWith("[Invoke]") || engine.Contains(what.Name)))
                {
                    var time = new ProfilerRecorder(handle, 1, ProfilerRecorderOptions.SumAllSamplesInFrame | ProfilerRecorderOptions.WrapAroundWhenCapacityReached);
                    time.Start();
                    marks.Add((what.Name, time, new double[2]));
                }
                else if (what.Name == "GC Allocated In Frame" || what.Name == "Draw Calls Count" || what.Name == "SetPass Calls Count" || what.Name == "Triangles Count" || what.Name == "Shadow Casters Count" || what.Name == "Batches Count")
                {
                    var count = new ProfilerRecorder(handle, 1);
                    count.Start();
                    counts.Add((what.Name, count, new double[2]));
                }
            }

            return;
        }

        frames++;

        // A long one by itself: what was dear in it.
        if (Time.unscaledDeltaTime > 0.045f)
        {
            Debug.Log("[Probe] Long frame " + (Time.unscaledDeltaTime * 1000f).ToString("0") + " ms at " + Time.realtimeSinceStartup.ToString("0.0") + ": "
                + string.Join(", ", marks.Select(m => (m.name, ms: m.time.LastValue / 1e6)).Where(m => m.ms > 1.5).OrderByDescending(m => m.ms).Take(14).Select(m => m.name + " " + m.ms.ToString("0.0"))));
        }

        Add(marks);
        Add(counts);
        if (on < After + For) return;

        string text = "[Probe] " + frames + " frames, ms a frame on average (longest)\n";
        foreach (var mark in marks.OrderByDescending(m => m.sum[0]).Take(Lines)) text += $"[Probe] {mark.sum[0] / frames / 1e6:0.000} ({mark.sum[1] / 1e6:0.0}) {mark.name}\n";
        foreach (var count in counts) text += $"[Probe] {count.name}: {count.sum[0] / frames:0} (most {count.sum[1]:0})\n";
        Debug.Log(text);
        foreach (var mark in marks) mark.time.Dispose();
        foreach (var count in counts) count.count.Dispose();
        Destroy(gameObject);
    }

    private static void Add(List<(string, ProfilerRecorder, double[])> all)
    {
        foreach ((string _, ProfilerRecorder recorder, double[] sum) in all)
        {
            long value = recorder.LastValue;
            sum[0] += value;
            if (value > sum[1]) sum[1] = value;
        }
    }
}
#endif
