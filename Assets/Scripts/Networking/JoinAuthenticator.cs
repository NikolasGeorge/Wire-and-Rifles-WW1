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

// Sent by the client just before its JoinRequestBroadcast. Kept separate so
// the request itself stays the same shape as older builds: a player on an
// old build still gets the version-mismatch message.
public struct JoinPasswordBroadcast : IBroadcast
{
    public string Password;
}

// Why the host refused or removed this client, when it is not the version
// (wrong password, kicked). Arrives before the disconnect.
public struct JoinRefusedBroadcast : IBroadcast
{
    public string Reason;
}

// Checks each joining client before it can do anything on the server:
//   - Same build: Application.version (Project Settings > Player > Version)
//     must match the host's, otherwise the client is turned away with a
//     message naming both versions. Bump the version for every build you
//     hand out, or old and new builds will still be let in together.
//   - Name: the player's chosen name is cleaned up, made unique, and kept for
//     the connection; PlayerNetworkSetup copies it onto each spawned body.
//   - Password: optional, set by the host (ConnectionHud) or the dedicated
//     server's -password option. See JoinRules.
//   - Kicked: the host can remove a player (ServerKick); that address is then
//     refused for JoinRules.KickBanSeconds (not loopback addresses).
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

    // Server side: the game password ("" for none), passwords received from
    // clients that have not sent their join request yet, and the addresses
    // of kicked players.
    private static string serverPassword = "";
    private static readonly Dictionary<int, string> pendingPasswords = new Dictionary<int, string>();
    // Kicked address -> realtimeSinceStartup when the refusal ends.
    private static readonly Dictionary<string, float> kickedAddresses = new Dictionary<string, float>();

    public static string ServerPassword
    {
        get => serverPassword;
        set => serverPassword = JoinRules.CleanPassword(value);
    }

    // Client side: the password this client sends when it connects.
    public static string ClientPassword { get; set; } = "";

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

        // Without a word from the other side for so long he is gone. Fish-Net's
        // own limits are half an hour for a player whose host has crashed and a
        // minute for a soldier whose player has. A game that only hangs is not
        // cut off: the connection answers from a thread of its own.
        manager.TransportManager.Transport.SetTimeout(HostLostSeconds, false);
        manager.TransportManager.Transport.SetTimeout(PlayerLostSeconds, true);
    }

    private const float HostLostSeconds = 20f;
    private const float PlayerLostSeconds = 30f;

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
        networkManager.ClientManager.RegisterBroadcast<JoinRefusedBroadcast>(OnJoinRefused);

        // requireAuthentication false: the request arrives before the client is authenticated.
        networkManager.ServerManager.RegisterBroadcast<JoinRequestBroadcast>(OnJoinRequest, false);
        networkManager.ServerManager.RegisterBroadcast<JoinPasswordBroadcast>(OnJoinPassword, false);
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
        NetworkManager.ClientManager.UnregisterBroadcast<JoinRefusedBroadcast>(OnJoinRefused);
        NetworkManager.ServerManager.UnregisterBroadcast<JoinRequestBroadcast>(OnJoinRequest);
        NetworkManager.ServerManager.UnregisterBroadcast<JoinPasswordBroadcast>(OnJoinPassword);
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

        NetworkManager.ClientManager.Broadcast(new JoinPasswordBroadcast { Password = ClientPassword });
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

        // A refusal for another reason arrived first and already says why.
        if (string.IsNullOrEmpty(LastRejection))
        {
            LastRejection = JoinRules.RefusalMessage(JoinDecision.VersionMismatch,
                Application.version, result.ServerVersion, ClientPassword);
        }
    }

    private void OnJoinRefused(JoinRefusedBroadcast refused, Channel channel)
    {
        LastRejection = string.IsNullOrEmpty(refused.Reason) ? "The host refused the connection." : refused.Reason;
    }

    // ---- Server ----

    private void OnJoinRequest(NetworkConnection connection, JoinRequestBroadcast request, Channel channel)
    {
        // Already let in; a repeat request changes nothing.
        if (connection.IsAuthenticated)
        {
            return;
        }

        pendingPasswords.TryGetValue(connection.ClientId, out string password);
        pendingPasswords.Remove(connection.ClientId);

        string address = connection.GetAddress();
        bool kickedEarlier = !string.IsNullOrEmpty(address) && kickedAddresses.TryGetValue(address, out float bannedUntil)
            && Time.realtimeSinceStartup < bannedUntil;

        JoinDecision decision = JoinRules.Decide(Application.version, request.Version, serverPassword, password, kickedEarlier);
        bool accepted = decision == JoinDecision.Accepted;

        if (accepted)
        {
            string name = PlayerNameRules.SanitizeOrFallback(request.PlayerName);
            namesByClient.Remove(connection.ClientId);
            namesByClient[connection.ClientId] = PlayerNameRules.MakeUnique(name, namesByClient.Values);
        }
        else if (decision == JoinDecision.VersionMismatch)
        {
            Debug.Log("Refused a client on version " + request.Version + "; this host is on " + Application.version + ".");
        }
        else
        {
            Debug.Log("Refused client " + connection.ClientId + ": " + decision + ".");

            NetworkManager.ServerManager.Broadcast(connection, new JoinRefusedBroadcast
            {
                Reason = JoinRules.RefusalMessage(decision, request.Version, Application.version, password)
            }, false);
        }

        // Send the answer first so it reaches the client before a refusal
        // disconnects it.
        NetworkManager.ServerManager.Broadcast(connection,
            new JoinResultBroadcast { Accepted = accepted, ServerVersion = Application.version }, false);

        OnAuthenticationResult?.Invoke(connection, accepted);
    }

    private void OnJoinPassword(NetworkConnection connection, JoinPasswordBroadcast message, Channel channel)
    {
        if (!connection.IsAuthenticated)
        {
            pendingPasswords[connection.ClientId] = JoinRules.CleanPassword(message.Password);
        }
    }

    // Host action: removes a player and refuses their address for a while
    // (see JoinRules.ShouldBanAddress). The host's own client cannot be kicked.
    public static bool ServerKick(NetworkConnection connection)
    {
        NetworkManager manager = InstanceFinder.NetworkManager;

        if (manager == null || !manager.ServerManager.Started || connection == null || !connection.IsActive
            || connection.IsLocalClient || connection.Disconnecting)
        {
            return false;
        }

        string address = connection.GetAddress();

        if (JoinRules.ShouldBanAddress(address))
        {
            kickedAddresses[address] = Time.realtimeSinceStartup + JoinRules.KickBanSeconds;
        }

        Debug.Log("Kicked " + GetPlayerName(connection) + " (client " + connection.ClientId + ").");

        manager.ServerManager.Broadcast(connection, new JoinRefusedBroadcast { Reason = "You were kicked by the host." }, false);

        // Not immediately, so the reason above goes out first.
        connection.Disconnect(false);
        return true;
    }

    private static void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
        {
            namesByClient.Remove(connection.ClientId);
            pendingPasswords.Remove(connection.ClientId);
        }
    }

    private static void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            namesByClient.Clear();
            pendingPasswords.Clear();
            kickedAddresses.Clear();
        }
    }
}
