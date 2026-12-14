using System;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

// Starts a server with no local player when the game is launched with
// -server (or is a Dedicated Server build). See ServerLaunchOptions for the
// command line, and StartServer.bat / StopServer.bat in every build folder.
//
// Rounds run on their own: warmup until enough players join, then the
// normal round cycle. There is no host panel on a dedicated server.
public static class DedicatedServerBoot
{
    // The server simulates and sends at the network tick rate; rendering
    // faster than that only burns CPU on a machine nobody is looking at.
    private const ushort ServerFrameRate = 60;

    public static bool IsDedicated { get; private set; }

    // Written next to the .exe while a batch-mode server runs, so
    // StopServer.bat can stop that process and nothing else.
    public const string PidFileName = "server.pid";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        ServerLaunchOptions options = ServerLaunchOptions.Parse(Environment.GetCommandLineArgs());

#if UNITY_SERVER
        options.Dedicated = true;
#endif

        if (!options.Dedicated || IsDedicated)
        {
            return;
        }

        NetworkManager manager = InstanceFinder.NetworkManager;

        if (manager == null)
        {
            Debug.LogError("[Server] No NetworkManager in the scene; cannot start a dedicated server.");
            return;
        }

        IsDedicated = true;

        foreach (string problem in options.Problems)
        {
            Debug.LogWarning("[Server] Ignoring bad option: " + problem);
        }

        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = ServerFrameRate;

        // Fish-Net sets the frame cap again when the server starts (500 by
        // default; it only lowers that for Unity's Dedicated Server build
        // type, which this normal build is not). Without this the server
        // spins at hundreds of frames a second and burns a CPU core.
        manager.ServerManager.SetFrameRate(ServerFrameRate);
        AudioListener.volume = 0f;

        Transport transport = manager.TransportManager.Transport;

        if (options.Port.HasValue)
        {
            transport.SetPort(options.Port.Value);
        }

        if (options.MaxPlayers.HasValue)
        {
            transport.SetMaximumClients(options.MaxPlayers.Value);
        }

        if (!string.IsNullOrEmpty(options.Password))
        {
            JoinAuthenticator.ServerPassword = options.Password;
        }

        if (options.Mode.HasValue)
        {
            TeamTicketManager.PendingGameMode = options.Mode.Value;
        }

        if (options.MinPlayers.HasValue && TeamTicketManager.Instance != null)
        {
            TeamTicketManager.Instance.minPlayersToStart = options.MinPlayers.Value;
        }

        manager.ServerManager.OnServerConnectionState += OnServerConnectionState;
        manager.ServerManager.OnRemoteConnectionState += (connection, args) =>
            Debug.Log("[Server] Client " + connection.ClientId + " " + args.ConnectionState.ToString().ToLower()
                + ". Connected: " + manager.ServerManager.Clients.Count + ".");

        Debug.Log("[Server] Starting dedicated server " + Application.version + " on UDP port " + transport.GetPort()
            + (options.MaxPlayers.HasValue ? ", up to " + options.MaxPlayers.Value + " players" : "")
            + (TeamTicketManager.Instance != null ? ", " + TeamTicketManager.Instance.minPlayersToStart + " to start" : "")
            + (JoinRules.HasPassword(JoinAuthenticator.ServerPassword) ? ", password required" : ", no password")
            + (options.Mode.HasValue ? ", " + AttackSecureRules.DisplayName(options.Mode.Value) : "")
            + ".");

        if (!manager.ServerManager.StartConnection())
        {
            Debug.LogError("[Server] Could not start the server. Is something else using UDP port " + transport.GetPort() + "?");
            return;
        }

        ProcessPidFile.Write(PidFileName);
    }

    private static void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        Debug.Log("[Server] Server " + args.ConnectionState.ToString().ToLower() + ".");

        // Batch mode has no window to close: quit when the server stops
        // (port in use, fatal transport error) so a restart script can start
        // it again rather than leave a dead process.
        if (args.ConnectionState == LocalConnectionState.Stopped && Application.isBatchMode)
        {
            Application.Quit(1);
        }
    }
}
