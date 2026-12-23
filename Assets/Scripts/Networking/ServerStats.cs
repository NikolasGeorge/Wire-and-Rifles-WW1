using System;
using FishNet;
using FishNet.Managing;
using UnityEngine;
using UnityEngine.Profiling;

// Writes a performance line to the log every 30 seconds while this process is
// a server: player count, frame times, how many network ticks really ran,
// memory and bandwidth. For load tests (StartBots.bat): run the test, then read server.log.
//
// On by default on a dedicated server; a host turns it on with -stats.
public class ServerStats : MonoBehaviour
{
    private const float IntervalSeconds = 30f;

    private static ServerStats instance;

    private readonly FrameStats frames = new FrameStats();
    private NetworkManager manager;
    private TrafficCounter traffic;
    private bool trafficTried;
    private float windowStart;
    private int ticks;
    private int slowTold;
    private const float SlowSeconds = 0.1f;
    private const int SlowMost = 60;            // lines in a log
    private bool subscribed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (instance != null)
        {
            return;
        }

        // Read the command line here rather than DedicatedServerBoot.IsDedicated:
        // the two startup hooks run in no guaranteed order.
        string[] args = Environment.GetCommandLineArgs();
        bool wanted = ServerLaunchOptions.Parse(args).Dedicated
            || Array.Exists(args, arg => string.Equals(arg, "-stats", StringComparison.OrdinalIgnoreCase));

#if UNITY_SERVER
        wanted = true;
#endif

        if (!wanted)
        {
            return;
        }

        GameObject host = new GameObject("ServerStats");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<ServerStats>();
        FrameCosts.On = true;
    }

    private void Update()
    {
        if (manager == null)
        {
            manager = InstanceFinder.NetworkManager;
        }

        // With -stats a client tells its own frame times.
        bool server = manager != null && manager.IsServerStarted;

        if (manager == null || !server && !manager.IsClientStarted)
        {
            Unsubscribe();
            frames.Reset();
            windowStart = Time.realtimeSinceStartup;
            return;
        }

        if (server && !trafficTried)
        {
            trafficTried = true;
            traffic = TrafficCounter.Install(manager);

            if (traffic == null)
            {
                Debug.Log("[Stats] Bandwidth is not counted: the transport already has an intermediate layer.");
            }
        }

        if (!subscribed)
        {
            manager.TimeManager.OnTick += OnTick;
            subscribed = true;
            windowStart = Time.realtimeSinceStartup;
            ticks = 0;
            traffic?.TakeServerBytesOut();
            traffic?.TakeServerBytesIn();
        }

        frames.Add(Time.unscaledDeltaTime * 1000f);

        // Which moment it was: a number for half a minute does not say.
        if (Time.unscaledDeltaTime > SlowSeconds && slowTold < SlowMost)
        {
            slowTold++;
            TeamTicketManager round = TeamTicketManager.Instance;
            Debug.Log($"[Stats] Slow frame: {Time.unscaledDeltaTime * 1000f:0} ms, {(round != null && round.NetworkObject != null ? round.CurrentPhase.ToString() : "no round")}, {Time.realtimeSinceStartup:0.0} s after the start");
        }

        float elapsed = Time.realtimeSinceStartup - windowStart;

        if (elapsed < IntervalSeconds)
        {
            return;
        }

        int players = server ? manager.ServerManager.Clients.Count : manager.ClientManager.Clients.Count;
        string line = frames.Describe(players, elapsed, ticks, manager.TimeManager.TickRate, Profiler.GetTotalAllocatedMemoryLong());

        if (server && traffic != null)
        {
            line += " | " + FrameStats.DescribeTraffic(traffic.TakeServerBytesOut(), traffic.TakeServerBytesIn(), elapsed, players);
        }

        Debug.Log("[Stats] " + line);
        string costs = FrameCosts.Take();
        if (costs.Length > 0) Debug.Log("[Stats] Took: " + costs);

        frames.Reset();
        ticks = 0;
        windowStart = Time.realtimeSinceStartup;
    }

    private void OnTick()
    {
        ticks++;
    }

    private void Unsubscribe()
    {
        if (subscribed && manager != null && manager.TimeManager != null)
        {
            manager.TimeManager.OnTick -= OnTick;
        }

        subscribed = false;
    }

    private void OnDestroy()
    {
        Unsubscribe();
    }
}
