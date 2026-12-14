using System.Collections.Generic;
using System.Text;
using FishNet;
using FishNet.Broadcast;
using FishNet.Connection;
using FishNet.Managing;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;

// Client -> server: something the player typed.
public struct ChatRequestBroadcast : IBroadcast
{
    public string Text;
    public bool TeamOnly;
}

// Server -> clients: a line to show. System lines (joins, leaves, warnings)
// have no sender.
public struct ChatMessageBroadcast : IBroadcast
{
    public string Sender;
    public Team SenderTeam;
    public string Text;
    public bool TeamOnly;
    public bool IsSystem;
}

// Text chat. T or Enter talks to everyone, Y to your team only; Enter sends
// and Esc cancels. Gameplay keys are ignored while typing (BlocksInput).
//
// Runs on Fish-Net broadcasts rather than RPCs, so it needs no NetworkObject
// and nothing placed in the scene: it adds itself to the NetworkManager at
// startup, like JoinAuthenticator. The server cleans every message
// (ChatRules), limits how fast each player can send, picks the recipients,
// and announces players joining and leaving.
public class ChatBox : MonoBehaviour
{
    // True while the chat line is open for typing.
    public static bool IsTyping { get; private set; }

    // Also true for the rest of the frame the chat line closed in, so the
    // Esc or Enter that closed it does not open the pause menu as well.
    public static bool BlocksInput => IsTyping || closedFrame == Time.frameCount;

    private static int closedFrame = -1;

    private const int VisibleLines = 8;
    private const int KeptLines = 40;
    private const float LineSeconds = 12f;
    private const float BackspaceRepeatDelay = 0.4f;
    private const float BackspaceRepeatInterval = 0.04f;

    private struct ChatLine
    {
        public ChatMessageBroadcast Message;
        public float ShownAt;
    }

    private NetworkManager manager;
    private Keyboard subscribedKeyboard;

    private readonly List<ChatLine> lines = new List<ChatLine>();
    private readonly StringBuilder input = new StringBuilder();
    private bool typingTeam;
    private float backspaceHeldSince;
    private float nextBackspaceRepeat;

    // Server side.
    private readonly Dictionary<int, ChatRateLimiter> limiters = new Dictionary<int, ChatRateLimiter>();
    private readonly Dictionary<int, string> joinedNames = new Dictionary<int, string>();

    private GUIStyle lineStyle;
    private GUIStyle inputStyle;

    private static readonly Color SystemColor = new Color(1f, 0.85f, 0.45f);
    private static readonly Color TeamTagColor = new Color(0.5f, 1f, 0.55f);
    private static readonly Color FriendlyColor = new Color(0.45f, 0.68f, 1f);
    private static readonly Color EnemyColor = new Color(1f, 0.42f, 0.35f);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        NetworkManager networkManager = InstanceFinder.NetworkManager;

        if (networkManager != null && networkManager.GetComponent<ChatBox>() == null)
        {
            networkManager.gameObject.AddComponent<ChatBox>();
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

        manager.ClientManager.RegisterBroadcast<ChatMessageBroadcast>(OnChatMessage);
        manager.ClientManager.OnClientConnectionState += OnClientConnectionState;
        manager.ServerManager.RegisterBroadcast<ChatRequestBroadcast>(OnChatRequest);
        manager.ServerManager.OnAuthenticationResult += OnAuthenticationResult;
        manager.ServerManager.OnRemoteConnectionState += OnRemoteConnectionState;
        manager.ServerManager.OnServerConnectionState += OnServerConnectionState;
    }

    private void OnDestroy()
    {
        IsTyping = false;
        SubscribeKeyboard(null);

        if (manager == null)
        {
            return;
        }

        manager.ClientManager.UnregisterBroadcast<ChatMessageBroadcast>(OnChatMessage);
        manager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
        manager.ServerManager.UnregisterBroadcast<ChatRequestBroadcast>(OnChatRequest);
        manager.ServerManager.OnAuthenticationResult -= OnAuthenticationResult;
        manager.ServerManager.OnRemoteConnectionState -= OnRemoteConnectionState;
        manager.ServerManager.OnServerConnectionState -= OnServerConnectionState;
    }

    // ---- Typing ----

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        SubscribeKeyboard(keyboard);

        if (keyboard == null || manager == null || !manager.ClientManager.Started)
        {
            if (IsTyping)
            {
                Close();
            }

            return;
        }

        if (!IsTyping)
        {
            if (PauseMenu.IsOpen || FortificationBuilder.MenuOpen)
            {
                return;
            }

            if (keyboard.tKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame
                || keyboard.numpadEnterKey.wasPressedThisFrame)
            {
                Open(false);
            }
            else if (keyboard.yKey.wasPressedThisFrame)
            {
                Open(true);
            }

            return;
        }

        if (keyboard.escapeKey.wasPressedThisFrame)
        {
            Close();
            return;
        }

        if (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)
        {
            Send();
            Close();
            return;
        }

        TickBackspace(keyboard);
    }

    private void Open(bool teamOnly)
    {
        IsTyping = true;
        typingTeam = teamOnly;
        input.Clear();
        backspaceHeldSince = -1f;
    }

    private void Close()
    {
        IsTyping = false;
        closedFrame = Time.frameCount;
        input.Clear();
    }

    // Typed characters arrive through the keyboard's text event, which
    // handles shift, keyboard layouts and key repeat for us.
    private void SubscribeKeyboard(Keyboard keyboard)
    {
        if (keyboard == subscribedKeyboard)
        {
            return;
        }

        if (subscribedKeyboard != null)
        {
            subscribedKeyboard.onTextInput -= OnTextInput;
        }

        subscribedKeyboard = keyboard;

        if (subscribedKeyboard != null)
        {
            subscribedKeyboard.onTextInput += OnTextInput;
        }
    }

    private void OnTextInput(char c)
    {
        // Control characters (backspace, Enter, Esc) are handled as keys.
        if (!IsTyping || char.IsControl(c) || input.Length >= ChatRules.MaxLength)
        {
            return;
        }

        input.Append(c);
    }

    private void TickBackspace(Keyboard keyboard)
    {
        if (!keyboard.backspaceKey.isPressed)
        {
            backspaceHeldSince = -1f;
            return;
        }

        float now = Time.unscaledTime;

        if (keyboard.backspaceKey.wasPressedThisFrame || backspaceHeldSince < 0f)
        {
            backspaceHeldSince = now;
            nextBackspaceRepeat = now + BackspaceRepeatDelay;
            DeleteLastCharacter();
            return;
        }

        if (now >= nextBackspaceRepeat)
        {
            nextBackspaceRepeat = now + BackspaceRepeatInterval;
            DeleteLastCharacter();
        }
    }

    private void DeleteLastCharacter()
    {
        if (input.Length > 0)
        {
            input.Length--;
        }
    }

    private void Send()
    {
        string text = ChatRules.Sanitize(input.ToString());

        if (text.Length > 0)
        {
            manager.ClientManager.Broadcast(new ChatRequestBroadcast { Text = text, TeamOnly = typingTeam });
        }
    }

    // ---- Client ----

    private void OnChatMessage(ChatMessageBroadcast message, Channel channel)
    {
        lines.Add(new ChatLine { Message = message, ShownAt = Time.unscaledTime });

        if (lines.Count > KeptLines)
        {
            lines.RemoveAt(0);
        }
    }

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            lines.Clear();

            if (IsTyping)
            {
                Close();
            }
        }
    }

    // ---- Server ----

    private void OnChatRequest(NetworkConnection sender, ChatRequestBroadcast request, Channel channel)
    {
        if (sender == null || !sender.IsAuthenticated)
        {
            return;
        }

        if (!limiters.TryGetValue(sender.ClientId, out ChatRateLimiter limiter))
        {
            limiter = new ChatRateLimiter();
            limiters[sender.ClientId] = limiter;
        }

        if (!limiter.TryConsume(Time.unscaledTime))
        {
            manager.ServerManager.Broadcast(sender, SystemLine("You are sending messages too fast."));
            return;
        }

        string text = ChatRules.Sanitize(request.Text);

        if (text.Length == 0)
        {
            return;
        }

        Team team = ServerTeamOf(sender);
        bool teamOnly = request.TeamOnly && team != Team.Neutral;

        ChatMessageBroadcast message = new ChatMessageBroadcast
        {
            Sender = JoinAuthenticator.GetPlayerName(sender),
            SenderTeam = team,
            Text = text,
            TeamOnly = teamOnly
        };

        // Kept in the server log, which matters most on a dedicated server
        // nobody is watching.
        Debug.Log("[Chat]" + (teamOnly ? "[" + team + "] " : " ") + message.Sender + ": " + text);

        foreach (NetworkConnection connection in manager.ServerManager.Clients.Values)
        {
            if (connection == null || !connection.IsAuthenticated)
            {
                continue;
            }

            if (teamOnly && ServerTeamOf(connection) != team)
            {
                continue;
            }

            manager.ServerManager.Broadcast(connection, message);
        }
    }

    private void OnAuthenticationResult(NetworkConnection connection, bool accepted)
    {
        if (!accepted || connection == null)
        {
            return;
        }

        string playerName = JoinAuthenticator.GetPlayerName(connection);
        joinedNames[connection.ClientId] = playerName;
        ServerBroadcastSystem(playerName + " joined.");
    }

    private void OnRemoteConnectionState(NetworkConnection connection, RemoteConnectionStateArgs args)
    {
        if (args.ConnectionState != RemoteConnectionState.Stopped)
        {
            return;
        }

        limiters.Remove(connection.ClientId);

        if (joinedNames.TryGetValue(connection.ClientId, out string playerName))
        {
            joinedNames.Remove(connection.ClientId);
            ServerBroadcastSystem(playerName + " left.");
        }
    }

    private void OnServerConnectionState(ServerConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            limiters.Clear();
            joinedNames.Clear();
        }
    }

    private void ServerBroadcastSystem(string text)
    {
        Debug.Log("[Chat] " + text);
        manager.ServerManager.Broadcast(SystemLine(text));
    }

    private static ChatMessageBroadcast SystemLine(string text)
    {
        return new ChatMessageBroadcast { Text = ChatRules.Sanitize(text), IsSystem = true };
    }

    // The scoreboard remembers a player's team while they are dead and
    // between spawns; a body, if there is one, is the fallback.
    private static Team ServerTeamOf(NetworkConnection connection)
    {
        if (TeamTicketManager.Instance != null)
        {
            Team team = TeamTicketManager.Instance.ServerGetTeam(connection.ClientId);

            if (team != Team.Neutral)
            {
                return team;
            }
        }

        if (connection.FirstObject != null)
        {
            PlayerNetworkSetup setup = connection.FirstObject.GetComponent<PlayerNetworkSetup>();

            if (setup != null)
            {
                return setup.AssignedTeam;
            }
        }

        return Team.Neutral;
    }

    // ---- HUD ----

    private void OnGUI()
    {
        if (manager == null || !manager.ClientManager.Started || (lines.Count == 0 && !IsTyping))
        {
            return;
        }

        GuiScale.Begin();
        GUI.depth = -5;
        EnsureStyles();

        const float x = 16f;
        const float width = 560f;
        const float lineHeight = 20f;
        float inputY = GuiScale.Height - 250f;
        float now = Time.unscaledTime;

        if (IsTyping)
        {
            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.6f);
            GUI.DrawTexture(new Rect(x - 4f, inputY - 2f, width + 8f, lineHeight + 6f), Texture2D.whiteTexture);
            GUI.color = previous;

            string tag = typingTeam ? Colored("[TEAM] ", TeamTagColor) : "[ALL] ";
            string caret = Mathf.Repeat(now, 1f) < 0.5f ? "_" : " ";
            GUI.Label(new Rect(x, inputY, width, lineHeight + 2f), tag + EscapeRichText(input.ToString()) + caret, inputStyle);
        }

        float y = inputY - lineHeight - 4f;
        int shown = 0;

        for (int i = lines.Count - 1; i >= 0 && shown < VisibleLines; i--)
        {
            float age = now - lines[i].ShownAt;

            if (!IsTyping && age > LineSeconds)
            {
                break;
            }

            float alpha = IsTyping ? 1f : Mathf.Clamp01(LineSeconds - age);
            string text = Describe(lines[i].Message);

            Color previous = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.75f * alpha);
            GUI.Label(new Rect(x + 1f, y + 1f, width, lineHeight), StripRichText(text), lineStyle);
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.Label(new Rect(x, y, width, lineHeight), text, lineStyle);
            GUI.color = previous;

            y -= lineHeight;
            shown++;
        }
    }

    private void EnsureStyles()
    {
        if (lineStyle != null)
        {
            return;
        }

        lineStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, clipping = TextClipping.Clip };
        inputStyle = new GUIStyle(lineStyle) { fontStyle = FontStyle.Bold };
    }

    private static string Describe(ChatMessageBroadcast message)
    {
        if (message.IsSystem)
        {
            return Colored(message.Text, SystemColor);
        }

        string tag = message.TeamOnly ? Colored("[TEAM] ", TeamTagColor) : "";
        return tag + Colored(message.Sender ?? PlayerNameRules.Fallback, ColorForTeam(message.SenderTeam)) + ": " + message.Text;
    }

    private static Color ColorForTeam(Team team)
    {
        Team mine = ClassSelectHud.LastKnownTeam;

        if (team == Team.Neutral)
        {
            return Color.white;
        }

        if (mine == Team.Neutral)
        {
            return team == Team.AlliedPowers ? FriendlyColor : EnemyColor;
        }

        return team == mine ? FriendlyColor : EnemyColor;
    }

    private static string Colored(string text, Color color)
    {
        return "<color=#" + ColorUtility.ToHtmlStringRGB(color) + ">" + text + "</color>";
    }

    // The player's own unsent text can still hold '<' and '>' (the server
    // strips them); make sure they show as typed rather than as tags.
    private static string EscapeRichText(string text)
    {
        return text.Replace("<", "<​");
    }

    private static string StripRichText(string text)
    {
        return System.Text.RegularExpressions.Regex.Replace(text, "<[^>]*>", "");
    }
}
