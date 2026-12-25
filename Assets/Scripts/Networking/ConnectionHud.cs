using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using FishNet;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.Networking;

// Host / join panel, top-left.
//
// Name: required before Host or Join, remembered between launches, sent to
// the host by JoinAuthenticator and shown over the player's head to
// teammates.
//
// Join: type the host's address (81.2.3.4, 81.2.3.4:7771 or a host name).
// It is remembered between launches; empty means this PC (localhost), which
// is what Multiplayer Play Mode needs. Connecting shows progress, and a
// failure says what to check instead of silently going back to the buttons.
//
// Host: always listens on the scene's Tugboat port (7770) and connects its
// own client to localhost, even if this game joined someone else earlier.
// While the cursor is free (deploy screen, pause menu) it shows the address
// friends should type. The public IP is fetched from api.ipify.org only when
// the host presses SHOW or COPY, and stays hidden otherwise so it does not
// end up in a stream or a screenshot. The host also gets round controls
// there: start the match without waiting, skip a countdown, restart a round
// or the whole match, and the player list with a Kick button.
//
// Password: optional and remembered. When hosting, friends must type the
// same one; when joining, it is sent to the host.
public class ConnectionHud : MonoBehaviour
{
    private const string AddressPrefKey = "net_join_address";
    private const string PublicIpUrl = "https://api.ipify.org";
    private const string AddressControlName = "JoinAddressField";
    private const string PasswordPrefKey = "net_password";
    private const float KickConfirmSeconds = 3f;

    private string nameInput = "";
    private string passwordInput = "";
    private bool showPassword;

    private Vector2 playerListScroll;
    private int kickConfirmClientId = -1;
    private float kickConfirmUntil;

    private enum JoinStatus
    {
        Idle,
        Connecting,
        Failed
    }

    private NetworkManager subscribedManager;
    private ushort defaultPort = 7770;
    private bool defaultPortCaptured;

    private string joinAddress = "";
    private JoinStatus joinStatus;
    private string joinTarget = "";
    private ushort joinPort;
    private string statusMessage = "";
    private string connectedTo = "";
    private bool wasConnected;
    private bool userDisconnected;

    private string publicIp;
    private bool publicIpLookupRunning;
    private bool publicIpLookupFailed;
    private bool showPublicIp;
    private bool copyWhenLookedUp;
    private float copiedMessageUntil;
    private string localAddresses;

    private GUIStyle statusStyle;
    private GUIStyle infoStyle;

    private void Awake()
    {
        joinAddress = PlayerPrefs.GetString(AddressPrefKey, "");
        passwordInput = PlayerPrefs.GetString(PasswordPrefKey, "");

        GameSettings.Load();
        nameInput = GameSettings.PlayerName;
    }

    private void Update()
    {
        EnsureSubscribed();
    }

    // The NetworkManager can come up after this object, so subscribe lazily.
    // The scene's port is read before anything changes it.
    private void EnsureSubscribed()
    {
        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager == null || networkManager == subscribedManager)
        {
            return;
        }

        Unsubscribe();

        subscribedManager = networkManager;
        subscribedManager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        subscribedManager.ServerManager.OnServerConnectionState += OnServerConnectionState;

        if (!defaultPortCaptured && networkManager.TransportManager.Transport != null)
        {
            defaultPort = networkManager.TransportManager.Transport.GetPort();
            defaultPortCaptured = true;
        }
    }

    private void Unsubscribe()
    {
        if (subscribedManager != null)
        {
            subscribedManager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
            subscribedManager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
            subscribedManager = null;
        }
    }

    // Explicitly stop connections when play mode tears down. If the editor
    // destroys the NetworkManager while Tugboat is still serving, the socket
    // thread can orphan and keep the port bound until the editor restarts.
    private void OnDestroy()
    {
        Unsubscribe();

        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager == null)
        {
            return;
        }

        if (networkManager.ClientManager.Started)
        {
            networkManager.ClientManager.StopConnection();
        }

        if (networkManager.ServerManager.Started)
        {
            networkManager.ServerManager.StopConnection(true);
        }
    }

    // HOST was pressed: his own client joins once the server is up. If it does
    // not come up, joining would only lead to whatever else has the port.
    private bool hosting;

    private void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        if (!hosting || subscribedManager == null)
        {
            return;
        }

        if (args.ConnectionState == LocalConnectionState.Started)
        {
            hosting = false;
            subscribedManager.ClientManager.StartConnection("localhost", defaultPort);
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            hosting = false;
            TestRange.End();
            joinStatus = JoinStatus.Failed;
            statusMessage = "Couldn't host: UDP port " + defaultPort + " is in use on this PC. Another copy of the game " +
                "or a server is probably running. Close it, or join it with the address localhost.";
        }
    }

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            if (joinStatus == JoinStatus.Connecting)
            {
                connectedTo = joinTarget;
            }

            joinStatus = JoinStatus.Idle;
            statusMessage = "";
            wasConnected = true;
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            if (!string.IsNullOrEmpty(JoinAuthenticator.LastRejection))
            {
                joinStatus = JoinStatus.Failed;
                statusMessage = JoinAuthenticator.LastRejection;
            }
            else if (joinStatus == JoinStatus.Connecting)
            {
                joinStatus = JoinStatus.Failed;
                statusMessage = "Couldn't reach " + joinTarget + ". Check the address, and that the host has " +
                    "forwarded UDP " + joinPort + " to their PC and allowed the game through Windows Firewall.";
            }
            else if (wasConnected && !userDisconnected && !string.IsNullOrEmpty(connectedTo))
            {
                joinStatus = JoinStatus.Failed;
                statusMessage = "Lost connection to " + connectedTo + ".";
            }

            wasConnected = false;
            userDisconnected = false;
            connectedTo = "";
        }
    }

    // ---- Actions ----

    private void SavePassword()
    {
        string password = JoinRules.CleanPassword(passwordInput);
        PlayerPrefs.SetString(PasswordPrefKey, password);
        PlayerPrefs.Save();
        JoinAuthenticator.ClientPassword = password;
    }

    // range: the test range, for him alone (TestRange).
    private void Host(NetworkManager networkManager, bool range = false)
    {
        GameSettings.SetPlayerName(nameInput);
        SavePassword();
        JoinAuthenticator.ServerPassword = passwordInput;
        TestRange.End();

        if (range)
        {
            // Nobody else knows it, and it is not kept.
            JoinAuthenticator.ServerPassword = System.Guid.NewGuid().ToString("N");
            JoinAuthenticator.ClientPassword = JoinAuthenticator.ServerPassword;
            TestRange.Begin();
        }

        joinStatus = JoinStatus.Idle;
        statusMessage = "";
        connectedTo = "";

        // A previous Join may have changed Tugboat's port and address.
        networkManager.TransportManager.Transport.SetPort(defaultPort);
        hosting = true;
        networkManager.ServerManager.StartConnection();

        localAddresses = GetLocalAddresses();
    }

    private void Join(NetworkManager networkManager)
    {
        TestRange.End();
        GameSettings.SetPlayerName(nameInput);
        SavePassword();

        string input = string.IsNullOrWhiteSpace(joinAddress) ? "localhost" : joinAddress;

        if (!JoinAddress.TryParse(input, defaultPort, out string host, out ushort port))
        {
            joinStatus = JoinStatus.Failed;
            statusMessage = "That address doesn't look right. Type the host's IP, e.g. 81.2.3.4 or 81.2.3.4:" + defaultPort + ".";
            return;
        }

        PlayerPrefs.SetString(AddressPrefKey, joinAddress.Trim());
        PlayerPrefs.Save();

        joinTarget = port == defaultPort ? host : host + ":" + port;
        joinPort = port;
        joinStatus = JoinStatus.Connecting;
        statusMessage = "";

        if (!networkManager.ClientManager.StartConnection(host, port))
        {
            joinStatus = JoinStatus.Failed;
            statusMessage = "Couldn't start connecting to " + joinTarget + ".";
        }
    }

    private void Disconnect(NetworkManager networkManager)
    {
        userDisconnected = true;
        joinStatus = JoinStatus.Idle;
        statusMessage = "";
        showPublicIp = false;

        networkManager.ClientManager.StopConnection();

        if (networkManager.ServerManager.Started)
        {
            networkManager.ServerManager.StopConnection(true);
        }
    }

    private void RequestPublicIp(bool copy)
    {
        if (publicIp != null)
        {
            if (copy)
            {
                CopyInvite();
            }

            return;
        }

        copyWhenLookedUp |= copy;

        if (!publicIpLookupRunning)
        {
            StartCoroutine(LookUpPublicIp());
        }
    }

    private IEnumerator LookUpPublicIp()
    {
        publicIpLookupRunning = true;
        publicIpLookupFailed = false;

        using (UnityWebRequest request = UnityWebRequest.Get(PublicIpUrl))
        {
            request.timeout = 6;
            yield return request.SendWebRequest();

            string text = request.result == UnityWebRequest.Result.Success ? request.downloadHandler.text.Trim() : null;

            if (text != null && IPAddress.TryParse(text, out _))
            {
                publicIp = text;
            }
            else
            {
                publicIpLookupFailed = true;
            }
        }

        publicIpLookupRunning = false;

        if (copyWhenLookedUp && publicIp != null)
        {
            CopyInvite();
        }

        copyWhenLookedUp = false;
    }

    // Friends use the same build, so the default port is implied.
    private void CopyInvite()
    {
        GUIUtility.systemCopyBuffer = publicIp;
        copiedMessageUntil = Time.unscaledTime + 2f;
    }

    // IPv4 addresses of this PC's adapters: the home network one for players
    // in the same house, plus any virtual-LAN adapter (Radmin, ZeroTier...).
    private static string GetLocalAddresses()
    {
        List<string> found = new List<string>();

        try
        {
            foreach (IPAddress address in Dns.GetHostAddresses(Dns.GetHostName()))
            {
                if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                {
                    found.Add(address.ToString());
                }
            }
        }
        catch (SocketException)
        {
        }

        return found.Count > 0 ? string.Join("   ", found) : "unknown";
    }

    // ---- GUI ----

    private void OnGUI()
    {
        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager == null)
        {
            return;
        }

        bool serverStarted = networkManager.ServerManager.Started;
        bool clientStarted = networkManager.ClientManager.Started;

        GuiScale.Begin();
        EnsureStyles();

        // Below the deploy screen's top bar.
        GUILayout.BeginArea(new Rect(10f, 54f, 380f, 720f));

        if (joinStatus == JoinStatus.Connecting && !clientStarted)
        {
            DrawConnecting(networkManager);
        }
        else if (!serverStarted && !clientStarted)
        {
            DrawHostJoin(networkManager);
        }
        else
        {
            if (GUILayout.Button("Disconnect", GUILayout.Height(35f), GUILayout.Width(160f)))
            {
                Disconnect(networkManager);
                GUIUtility.ExitGUI();
            }

            // Details only while the cursor is free, never over gameplay.
            if (Cursor.visible || PauseMenu.IsOpen)
            {
                if (TestRange.On)
                {
                    DrawRangeInfo(networkManager);
                }
                else if (serverStarted)
                {
                    DrawHostInfo();
                }
                else if (!string.IsNullOrEmpty(connectedTo))
                {
                    GUILayout.Label("Connected to " + connectedTo, infoStyle);
                }
            }
        }

        GUILayout.EndArea();
    }

    private void EnsureStyles()
    {
        if (statusStyle != null)
        {
            return;
        }

        statusStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13 };
        statusStyle.normal.textColor = new Color(1f, 0.55f, 0.45f);

        infoStyle = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 13 };
        infoStyle.normal.textColor = Color.white;
    }

    private void DrawHostJoin(NetworkManager networkManager)
    {
        GUILayout.BeginVertical(GUI.skin.box);

        // Read before the text field so the hint below cannot appear or
        // vanish halfway through a frame (IMGUI needs the same controls in
        // every event of a frame).
        bool hasName = PlayerNameRules.Sanitize(nameInput).Length > 0;

        GUILayout.Label("Your name", infoStyle);
        nameInput = GUILayout.TextField(nameInput, PlayerNameRules.MaxLength, GUILayout.Height(26f));

        if (!hasName)
        {
            GUILayout.Label("Type a name to play.", statusStyle);
        }

        GUILayout.Space(4f);
        GUILayout.Label("Password (optional)", infoStyle);
        GUILayout.BeginHorizontal();

        passwordInput = showPassword
            ? GUILayout.TextField(passwordInput, JoinRules.MaxPasswordLength, GUILayout.Height(26f))
            : GUILayout.PasswordField(passwordInput, '*', JoinRules.MaxPasswordLength, GUILayout.Height(26f));

        if (GUILayout.Button(showPassword ? "Hide" : "Show", GUILayout.Width(60f), GUILayout.Height(26f)))
        {
            showPassword = !showPassword;
        }

        GUILayout.EndHorizontal();

        GUILayout.Space(6f);

        bool previousEnabled = GUI.enabled;
        GUI.enabled = previousEnabled && hasName;

        if (GUILayout.Button("Host", GUILayout.Height(35f)))
        {
            Host(networkManager);
            GUIUtility.ExitGUI();
        }

        if (GUILayout.Button("Test range (just you: try the elites and every gun)", GUILayout.Height(28f)))
        {
            Host(networkManager, true);
            GUIUtility.ExitGUI();
        }

        GUI.enabled = previousEnabled;

        GUILayout.Space(8f);
        GUILayout.Label("Host's address (empty = this PC)", infoStyle);

        // Enter in the box joins.
        Event current = Event.current;
        bool enterPressed = current.type == EventType.KeyDown
            && (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter)
            && GUI.GetNameOfFocusedControl() == AddressControlName;

        GUILayout.BeginHorizontal();
        GUI.SetNextControlName(AddressControlName);
        joinAddress = GUILayout.TextField(joinAddress, 80, GUILayout.Height(26f));

        if (GUILayout.Button("Paste", GUILayout.Width(60f), GUILayout.Height(26f)))
        {
            joinAddress = (GUIUtility.systemCopyBuffer ?? "").Trim();
        }

        GUILayout.EndHorizontal();

        GUI.enabled = previousEnabled && hasName;

        if (GUILayout.Button("Join", GUILayout.Height(35f)) || (enterPressed && hasName))
        {
            if (enterPressed)
            {
                current.Use();
            }

            Join(networkManager);
            GUIUtility.ExitGUI();
        }

        GUI.enabled = previousEnabled;

        if (joinStatus == JoinStatus.Failed && statusMessage.Length > 0)
        {
            GUILayout.Label(statusMessage, statusStyle);
        }

        GUILayout.EndVertical();
    }

    private void DrawConnecting(NetworkManager networkManager)
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("Connecting to " + joinTarget + "...", infoStyle);

        if (GUILayout.Button("Cancel", GUILayout.Height(30f)))
        {
            joinStatus = JoinStatus.Idle;
            userDisconnected = true;
            networkManager.ClientManager.StopConnection();
            GUIUtility.ExitGUI();
        }

        GUILayout.EndVertical();
    }

    private void DrawRangeInfo(NetworkManager networkManager)
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("TEST RANGE: only you are here. Pick any class and gun and deploy. The elites of both sides stand in two rows: " +
            "walk up to one and press " + GameSettings.DisplayName(GameAction.Interact) + " to be him. Ammunition fills up by itself.", infoStyle);

        if (networkManager.ClientManager.Connection.FirstObject != null && GUILayout.Button("Another class or gun", GUILayout.Height(35f)))
        {
            TestRange.ToDeployScreen();
            GUIUtility.ExitGUI();
        }

        GUILayout.EndVertical();
    }

    private void DrawHostInfo()
    {
        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label("HOSTING on UDP port " + defaultPort, infoStyle);

        GUILayout.BeginHorizontal();

        string shown;

        if (publicIp == null)
        {
            shown = publicIpLookupRunning ? "looking up..." : publicIpLookupFailed ? "lookup failed" : "hidden";
        }
        else
        {
            shown = showPublicIp ? publicIp : "hidden";
        }

        GUILayout.Label("Friends type:  " + shown, infoStyle);

        if (GUILayout.Button(showPublicIp ? "Hide" : "Show", GUILayout.Width(52f)))
        {
            showPublicIp = !showPublicIp;

            if (showPublicIp)
            {
                RequestPublicIp(false);
            }
        }

        if (GUILayout.Button(Time.unscaledTime < copiedMessageUntil ? "Copied" : "Copy", GUILayout.Width(62f)))
        {
            RequestPublicIp(true);
        }

        GUILayout.EndHorizontal();

        if (publicIpLookupFailed)
        {
            GUILayout.Label("Couldn't look up your public IP. Search \"what is my IP\" in a browser instead.", statusStyle);
        }

        GUILayout.Label("Same house or VPN:  " + (localAddresses ?? "unknown"), infoStyle);
        GUILayout.Label("Friends need UDP " + defaultPort + " forwarded on your router to this PC, and the game " +
            "allowed through Windows Firewall.", infoStyle);

        GUILayout.Label(JoinRules.HasPassword(JoinAuthenticator.ServerPassword)
            ? "Password on: friends type the same password to join."
            : "No password: anyone with your address can join.", infoStyle);

        DrawRoundControls();
        DrawPlayerList();

        GUILayout.EndVertical();
    }

    // Everyone connected, with a Kick button (click twice to confirm). A
    // kicked player's address is refused for ten minutes (JoinRules).
    private void DrawPlayerList()
    {
        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager == null || !networkManager.ServerManager.Started)
        {
            return;
        }

        List<FishNet.Connection.NetworkConnection> players = new List<FishNet.Connection.NetworkConnection>();

        foreach (FishNet.Connection.NetworkConnection connection in networkManager.ServerManager.Clients.Values)
        {
            if (connection != null && connection.IsAuthenticated)
            {
                players.Add(connection);
            }
        }

        players.Sort((a, b) => a.ClientId.CompareTo(b.ClientId));

        GUILayout.Space(6f);
        GUILayout.Label("PLAYERS (" + players.Count + ")", infoStyle);

        float height = Mathf.Min(players.Count * 28f + 4f, 170f);
        playerListScroll = GUILayout.BeginScrollView(playerListScroll, GUILayout.Height(height));

        foreach (FishNet.Connection.NetworkConnection connection in players)
        {
            GUILayout.BeginHorizontal();

            string label = JoinAuthenticator.GetPlayerName(connection);
            Team team = TeamTicketManager.Instance != null ? TeamTicketManager.Instance.ServerGetTeam(connection.ClientId) : Team.Neutral;

            if (team != Team.Neutral)
            {
                label += team == Team.AlliedPowers ? "  (Allied)" : "  (Central)";
            }

            GUILayout.Label(label, infoStyle);

            if (connection.IsLocalClient)
            {
                GUILayout.Label("you", infoStyle, GUILayout.Width(70f));
            }
            else
            {
                bool confirming = kickConfirmClientId == connection.ClientId && Time.unscaledTime < kickConfirmUntil;

                if (GUILayout.Button(confirming ? "Sure?" : "Kick", GUILayout.Width(70f), GUILayout.Height(24f)))
                {
                    if (confirming)
                    {
                        kickConfirmClientId = -1;
                        JoinAuthenticator.ServerKick(connection);
                    }
                    else
                    {
                        kickConfirmClientId = connection.ClientId;
                        kickConfirmUntil = Time.unscaledTime + KickConfirmSeconds;
                    }

                    GUIUtility.ExitGUI();
                }
            }

            GUILayout.EndHorizontal();
        }

        GUILayout.EndScrollView();
    }

    // Host-only shortcuts for the round flow (see TeamTicketManager.Rounds).
    private void DrawRoundControls()
    {
        TeamTicketManager rounds = TeamTicketManager.Instance;

        if (rounds == null)
        {
            return;
        }

        string advance = rounds.ServerAdvanceLabel;

        if (advance == null && !rounds.ServerCanRestartRound && !rounds.ServerCanRestartMatch)
        {
            return;
        }

        GUILayout.Space(6f);
        GUILayout.Label("GAME MODE", infoStyle);
        GUILayout.BeginHorizontal();

        foreach (GameMode mode in new[] { GameMode.FrontLine, GameMode.Conquest, GameMode.AttackAndSecure })
        {
            bool current = rounds.gameMode == mode;
            GUI.enabled = !current;

            // Switching outside warmup restarts the match in the new mode.
            if (GUILayout.Button((current ? "> " : "") + AttackSecureRules.DisplayName(mode), GUILayout.Height(28f)))
            {
                GUI.enabled = true;
                rounds.ServerSetGameMode(mode);
                GUIUtility.ExitGUI();
            }

            GUI.enabled = true;
        }

        GUILayout.EndHorizontal();

        if (rounds.CurrentPhase != RoundPhase.Warmup)
        {
            GUILayout.Label("Switching mode restarts the match.", infoStyle);
        }

        GUILayout.Space(6f);
        GUILayout.Label("ROUND CONTROLS", infoStyle);
        GUILayout.BeginHorizontal();

        // Each action changes which buttons exist, so stop drawing this
        // frame right after it.
        if (advance != null && GUILayout.Button(advance, GUILayout.Height(28f)))
        {
            rounds.ServerAdvanceNow();
            GUIUtility.ExitGUI();
        }

        if (rounds.ServerCanRestartRound && GUILayout.Button("Restart round", GUILayout.Height(28f)))
        {
            rounds.ServerRestartRound();
            GUIUtility.ExitGUI();
        }

        if (rounds.ServerCanRestartMatch && GUILayout.Button("Restart match", GUILayout.Height(28f)))
        {
            rounds.ServerRestartMatch();
            GUIUtility.ExitGUI();
        }

        GUILayout.EndHorizontal();
    }
}
