using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Authenticating;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

// Sent by every client (the host's own included) as soon as it connects.
public struct JoinRequestBroadcast : IBroadcast
{
    public string Version;
    public string PlayerName;
}

// The host's answer, sent before a refused client is disconnected.
public struct JoinResultBroadcast : IBroadcast
{
    public bool Accepted;
    public string ServerVersion;
}

// Checks each joining client before it can do anything on the server:
//   - Same build: Application.version (Project Settings > Player > Version)
//     must match the host's, otherwise the client is turned away with a
//     message naming both versions. Bump the version for every build you
//     hand out, or old and new builds will still be let in together.
//   - Name: the player's chosen name is cleaned up, made unique, and kept for
//     the connection; PlayerNetworkSetup copies it onto each spawned body.
//
// Installs itself on the NetworkManager at startup, so no scene setup is
// needed. If an authenticator is already assigned in the scene, that one is
// left alone.
public class JoinAuthenticator : Authenticator
{
    public override event Action<NetworkConnection, bool> OnAuthenticationResult;

    // Client side: why the host refused this client, or null. ConnectionHud
    // shows it instead of a generic connection error.
    public static string LastRejection { get; private set; }

    // Server side: accepted players' names by connection.
    private static readonly Dictionary<int, string> namesByClient = new Dictionary<int, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        NetworkManager manager = InstanceFinder.NetworkManager;

        if (manager == null || manager.ServerManager.GetAuthenticator() != null)
        {
            return;
        }

        JoinAuthenticator authenticator = manager.gameObject.AddComponent<JoinAuthenticator>();
        manager.ServerManager.SetAuthenticator(authenticator);
    }

    public static string GetPlayerName(NetworkConnection connection)
    {
        if (connection != null && namesByClient.TryGetValue(connection.ClientId, out string name))
        {
            return name;
        }

        return PlayerNameRules.Fallback;
    }

    public override void InitializeOnce(NetworkManager networkManager)
    {
        base.InitializeOnce(networkManager);

        networkManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        networkManager.ClientManager.RegisterBroadcast<JoinResultBroadcast>(OnJoinResult);

        // requireAuthentication false: the request arrives before the client is authenticated.
        networkManager.ServerManager.RegisterBroadcast<JoinRequestBroadcast>(OnJoinRequest, false);
        networkManager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        networkManager.ServerManager.OnServerConnectionState += OnServerConnectionState;
    }

    private void OnDestroy()
    {
        if (NetworkManager == null)
        {
            return;
        }

        NetworkManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
        NetworkManager.ClientManager.UnregisterBroadcast<JoinResultBroadcast>(OnJoinResult);
        NetworkManager.ServerManager.UnregisterBroadcast<JoinRequestBroadcast>(OnJoinRequest);
        NetworkManager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        NetworkManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
    }

    // ---- Client ----

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Starting)
        {
            LastRejection = null;
            return;
        }

        if (args.ConnectionState != LocalConnectionState.Started)
        {
            return;
        }

        NetworkManager.ClientManager.Broadcast(new JoinRequestBroadcast
        {
            Version = Application.version,
            PlayerName = GameSettings.PlayerName
        });
    }

    private void OnJoinResult(JoinResultBroadcast result, Channel channel)
    {
        if (result.Accepted)
        {
            LastRejection = null;
            return;
        }

        LastRejection = "Version mismatch: you have " + Application.version + ", the host has "
            + result.ServerVersion + ". Get the same build as the host.";
    }

    // ---- Server ----

    private void OnJoinRequest(NetworkConnection connection, JoinRequestBroadcast request, Channel channel)
    {
        // Already let in; a repeat request changes nothing.
        if (connection.IsAuthenticated)
        {
            return;
        }

        bool accepted = string.Equals(request.Version, Application.version, StringComparison.Ordinal);

        if (accepted)
        {
            string name = PlayerNameRules.SanitizeOrFallback(request.PlayerName);
            namesByClient.Remove(connection.ClientId);
            namesByClient[connection.ClientId] = PlayerNameRules.MakeUnique(name, namesByClient.Values);
        }
        else
        {
            Debug.Log("Refused a client on version " + request.Version + "; this host is on " + Application.version + ".");
        }

        // Send the answer first so it reaches the client before a refusal
        // disconnects it.
        NetworkManager.ServerManager.Broadcast(connection,
            new JoinResultBroadcast { Accepted = accepted, ServerVersion = Application.version }, false);

        OnAuthenticationResult?.Invoke(connection, accepted);
    }

    private static void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
        {
            namesByClient.Remove(connection.ClientId);
        }
    }

    private static void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            namesByClient.Clear();
        }
    }
}
