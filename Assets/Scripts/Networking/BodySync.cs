using System.Collections.Generic;
using FishNet;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;

// Client -> server: this one has a screen and sees every body fall.
public struct BodyKeeperOfferBroadcast : IBroadcast { }

// Server -> client: you lead the bodies from now on, or no longer.
public struct BodyKeeperBroadcast : IBroadcast
{
    public bool You;
}

// The leading client -> server -> the others: BodyPoseRules.
public struct BodyPoseBroadcast : IBroadcast
{
    public ushort Body;
    public byte[] Pose;
}

// The dead fall the same way for everyone. Physics never does that by itself,
// so one screen leads: it sends how each body falls and how it comes to lie, and
// the others ease their own over to that (SoldierRagdoll.Lead). Every body goes
// limp at once on every screen, without waiting for word from the one that leads.
//
// Who leads: a player who hosts, else (dedicated server: it draws no soldiers)
// the client with the best connection. If he leaves, another one takes over.
//
// The server numbers each death (NextBody); the number comes with the message
// of it. Broadcasts, so nothing has to be placed in the scene (see ChatBox).
public class BodySync : MonoBehaviour
{
    private static BodySync instance;
    private static ushort lastBody;

    private NetworkManager manager;
    private readonly Dictionary<ushort, SoldierRagdoll> bodies = new Dictionary<ushort, SoldierRagdoll>();
    private readonly HashSet<ushort> falling = new HashSet<ushort>();      // led from here
    private readonly Dictionary<ushort, BodyPoseRules.Pose> lying = new Dictionary<ushort, BodyPoseRules.Pose>();
    private readonly List<ushort> gone = new List<ushort>();
    private bool chosen;
    private float nextSend;

    // Server side.
    private readonly List<NetworkConnection> offers = new List<NetworkConnection>();
    private NetworkConnection keeper;
    private float nextChoice;

    // This screen's bodies are the ones that count.
    public static bool Leads => instance != null && (instance.chosen || instance.HostLeads);

    private bool HostLeads => manager.ServerManager.Started && manager.ClientManager.Started && !FrontAmbience.Headless;

    public static ushort NextBody()
    {
        lastBody = lastBody == ushort.MaxValue ? (ushort)1 : (ushort)(lastBody + 1);
        return lastBody;
    }

    // body: 0 = he was dead before this client came, nobody's to share.
    public static void Track(SoldierRagdoll ragdoll, ushort body)
    {
        if (instance == null || ragdoll == null || body == 0)
        {
            return;
        }

        instance.bodies[body] = ragdoll;
        ragdoll.Number = body;

        // Shown only now (his own body, hidden from him): it has long come to rest.
        if (!Leads && instance.lying.TryGetValue(body, out BodyPoseRules.Pose pose))
        {
            ragdoll.Lead(pose, Time.time);
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager != null && networkManager.GetComponent<BodySync>() == null)
        {
            networkManager.gameObject.AddComponent<BodySync>();
        }
    }

    private void Start()
    {
        manager = GetComponent<NetworkManager>();

        if (manager == null)
        {
            enabled = false;
            return;
        }

        instance = this;
        manager.ClientManager.RegisterBroadcast<BodyKeeperBroadcast>(OnChosen);
        manager.ClientManager.RegisterBroadcast<BodyPoseBroadcast>(OnPose);
        manager.ClientManager.OnAuthenticated += Offer;
        manager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        manager.ServerManager.RegisterBroadcast<BodyKeeperOfferBroadcast>(OnOffer);
        manager.ServerManager.RegisterBroadcast<BodyPoseBroadcast>(OnPoseFromKeeper);
        manager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        manager.ServerManager.OnServerConnectionState += OnServerConnectionState;
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }

        if (manager == null)
        {
            return;
        }

        manager.ClientManager.UnregisterBroadcast<BodyKeeperBroadcast>(OnChosen);
        manager.ClientManager.UnregisterBroadcast<BodyPoseBroadcast>(OnPose);
        manager.ClientManager.OnAuthenticated -= Offer;
        manager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
        manager.ServerManager.UnregisterBroadcast<BodyKeeperOfferBroadcast>(OnOffer);
        manager.ServerManager.UnregisterBroadcast<BodyPoseBroadcast>(OnPoseFromKeeper);
        manager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        manager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
    }

    // ---- Leading, or following ----

    private void LateUpdate()
    {
        if (manager == null)
        {
            return;
        }

        if (manager.ServerManager.Started && !HostLeads && Time.unscaledTime >= nextChoice)
        {
            ServerChoose();
        }

        bool leads = Leads;
        bool due = Time.time >= nextSend;

        if (leads && due)
        {
            nextSend = Time.time + 1f / BodyPoseRules.SendsPerSecond;
        }

        gone.Clear();

        foreach (KeyValuePair<ushort, SoldierRagdoll> entry in bodies)
        {
            SoldierRagdoll body = entry.Value;

            if (body == null)
            {
                gone.Add(entry.Key);
                continue;
            }

            if (!leads)
            {
                body.Follow(Time.time);
                continue;
            }

            // One he was following himself until just now.
            body.LetGo();

            if (body.Moving && due)
            {
                falling.Add(entry.Key);
                Send(entry.Key, body, false);
            }
            else if (!body.Moving && falling.Remove(entry.Key))
            {
                Send(entry.Key, body, true);
            }
        }

        foreach (ushort body in gone)
        {
            bodies.Remove(body);
            falling.Remove(body);
        }
    }

    private void Send(ushort number, SoldierRagdoll body, bool last)
    {
        BodyPoseRules.Pose pose = body.PoseNow();

        if (pose == null)
        {
            return;
        }

        pose.SentAt = Time.time;
        pose.Last = last;
        var message = new BodyPoseBroadcast { Body = number, Pose = BodyPoseRules.Write(pose) };

        // One of many on the way may get lost; how he comes to lie may not.
        Channel channel = last ? Channel.Reliable : Channel.Unreliable;

        if (manager.ServerManager.Started)
        {
            Relay(message, channel, manager.ClientManager.Connection);
        }
        else
        {
            manager.ClientManager.Broadcast(message, channel);
        }
    }

    private void OnPose(BodyPoseBroadcast message, Channel channel)
    {
        if (Leads || !BodyPoseRules.TryRead(message.Pose, out BodyPoseRules.Pose pose))
        {
            return;
        }

        if (pose.Last)
        {
            if (lying.Count > 300)
            {
                lying.Clear();
            }

            lying[message.Body] = pose;
        }

        if (bodies.TryGetValue(message.Body, out SoldierRagdoll body) && body != null)
        {
            body.Lead(pose, Time.time);
        }
    }

    private void Offer()
    {
        if (!FrontAmbience.Headless)
        {
            manager.ClientManager.Broadcast(new BodyKeeperOfferBroadcast());
        }
    }

    private void OnChosen(BodyKeeperBroadcast message, Channel channel)
    {
        chosen = message.You;
    }

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            chosen = false;
            bodies.Clear();
            falling.Clear();
            lying.Clear();
        }
    }

    // ---- Server ----

    private void OnOffer(NetworkConnection sender, BodyKeeperOfferBroadcast message, Channel channel)
    {
        if (sender != null && sender.IsAuthenticated && !offers.Contains(sender))
        {
            offers.Add(sender);

            if (keeper == null)
            {
                nextChoice = 0f;
            }
        }
    }

    // Only a much better connection takes it away from the one who has it.
    private void ServerChoose()
    {
        nextChoice = Time.unscaledTime + 5f;
        NetworkConnection best = keeper;
        int bestPing = keeper != null ? Ping(keeper) - 40 : int.MaxValue;

        foreach (NetworkConnection offer in offers)
        {
            int ping = Ping(offer);

            if (best == null || ping < bestPing)
            {
                best = offer;
                bestPing = ping;
            }
        }

        if (best == keeper)
        {
            return;
        }

        if (keeper != null)
        {
            manager.ServerManager.Broadcast(keeper, new BodyKeeperBroadcast { You = false });
        }

        keeper = best;
        manager.ServerManager.Broadcast(keeper, new BodyKeeperBroadcast { You = true });
        Debug.Log("[Bodies] Client " + keeper.ClientId + " leads the bodies now.");
    }

    private static int Ping(NetworkConnection connection)
    {
        TeamTicketManager tickets = TeamTicketManager.Instance;
        int ping = tickets != null ? tickets.ServerGetPing(connection.ClientId) : 0;
        return ping > 0 ? ping : 500; // not heard of yet
    }

    private void OnPoseFromKeeper(NetworkConnection sender, BodyPoseBroadcast message, Channel channel)
    {
        if (sender != null && sender == keeper && BodyPoseRules.TryRead(message.Pose, out _))
        {
            Relay(message, channel, sender);
        }
    }

    private void Relay(BodyPoseBroadcast message, Channel channel, NetworkConnection except)
    {
        foreach (NetworkConnection connection in manager.ServerManager.Clients.Values)
        {
            if (connection != null && connection.IsAuthenticated && connection != except)
            {
                manager.ServerManager.Broadcast(connection, message, true, channel);
            }
        }
    }

    private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState == RemoteConnectionState.Stopped)
        {
            offers.Remove(connection);

            if (keeper == connection)
            {
                keeper = null;
                nextChoice = 0f;
            }
        }
    }

    private void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            offers.Clear();
            keeper = null;
        }
    }
}
