using System;
using System.Collections.Generic;
using FishNet;
using FishNet.Managing;
using FishNet.Managing.Transporting;
using FishNet.Transporting;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

// A computer-controlled player for load testing, so a 32-player test does
// not need 32 people. Launch a build with
//   -batchmode -nographics -bot -connect 127.0.0.1 -name Bot1 [-password X]
// (StartBots.bat in the build folder starts several at once.)
//
// The bot is a normal client: it joins through the same version and
// password check, asks ClassSpawnManager for a spawn like the deploy screen
// does, and plays through a virtual keyboard and mouse. The game's own input
// code (movement, firing, reloading) runs unchanged, so the server sees
// exactly the traffic a person would cause.
//
// What it does: heads for the nearest objective its team does not hold,
// wanders inside it, sprints when far away, jumps and turns when stuck,
// shoots at enemies it can see, and gives up when downed. It is meant to
// produce realistic load, not to play well.
public class BotClient : MonoBehaviour
{
    private const float EngageRange = 80f;
    private const float RetryConnectSeconds = 5f;
    private const float SpawnRequestSeconds = 3f;
    private const float MaxTurnDegreesPerFrame = 12f;

    private static readonly RaycastHit[] lineHits = new RaycastHit[16];

    // This process is a test bot, not a player.
    public static bool Running { get; private set; }

    private ServerLaunchOptions options;
    private NetworkManager manager;

    private const ushort BotFrameRate = 30;
    private Keyboard keyboard;
    private Mouse mouse;
    private System.Random random;

    private bool connecting;
    private float nextConnectTime;
    private float nextSpawnRequest;

    private PlayerNetworkSetup me;
    private PlayerController controller;
    private PlayerNetworkHealth health;
    private Camera view;
    private float nextFindPlayer;

    private ObjectiveCaptureZone objective;
    private Vector3 destination;
    private float nextObjectivePick;
    private float nextWanderPick;
    private float nextReport;
    private Vector3 cameInAt;
    private float furthest;

    private PlayerNetworkSetup enemy;
    private float nextEnemyScan;
    private float nextShotTime;
    private bool fireHeldLastFrame;
    private float nextReloadTime;
    private float nextGiveUpTime;

    private Vector3 lastStuckCheckPosition;
    private float nextStuckCheck;
    private float unstickUntil;
    private float unstickTurn;
    private float nextHopTime;

    private Vector2 aimNoise;
    private float nextAimNoise;

    private readonly List<Key> keys = new List<Key>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        ServerLaunchOptions launch = ServerLaunchOptions.Parse(Environment.GetCommandLineArgs());

        if (!launch.Bot || launch.Dedicated)
        {
            return;
        }

        GameObject host = new GameObject("BotClient");
        DontDestroyOnLoad(host);
        host.AddComponent<BotClient>().options = launch;
        Running = true;
    }

    private void Start()
    {
        manager = InstanceFinder.NetworkManager;

        if (manager == null)
        {
            Debug.LogError("[Bot] No NetworkManager in the scene.");
            enabled = false;
            return;
        }

        random = new System.Random(System.Diagnostics.Process.GetCurrentProcess().Id);

        foreach (string problem in options.Problems)
        {
            Debug.LogWarning("[Bot] Ignoring bad option: " + problem);
        }

        // Many bots share one PC: keep each one cheap and silent.
        Application.runInBackground = true;
        // -fast: as many as this machine draws, to measure with.
        bool fast = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-fast") >= 0;
        ushort frameRate = fast ? (ushort)500 : BotFrameRate;
        Application.targetFrameRate = frameRate;
        QualitySettings.vSyncCount = 0;
        AudioListener.volume = 0f;

        // In memory only: a bot must not overwrite the real player's saved name.
        string botName = string.IsNullOrEmpty(options.Name) ? "Bot " + random.Next(100, 1000) : options.Name;
        GameSettings.Load();
        GameSettings.PlayerName = PlayerNameRules.SanitizeOrFallback(botName);
        JoinAuthenticator.ClientPassword = options.Password ?? "";

        // A headless player has no window focus; without this the input
        // system would ignore the virtual devices.
        if (!Application.isEditor)
        {
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        }

        keyboard = InputSystem.AddDevice<Keyboard>("BotKeyboard");
        mouse = InputSystem.AddDevice<Mouse>("BotMouse");
        keyboard.MakeCurrent();
        mouse.MakeCurrent();

        // The real keyboard and mouse belong to whoever is using the PC;
        // typing in another window must not steer a bot.
        foreach (InputDevice device in InputSystem.devices)
        {
            DisableIfReal(device);
        }

        InputSystem.onDeviceChange += OnDeviceChange;
        manager.ClientManager.OnClientConnectionState += OnClientConnectionState;

        // Fish-Net raises the frame cap to 500 when the client connects;
        // keep bots at 30 so a dozen of them fit on one PC.
        manager.ClientManager.SetFrameRate(frameRate);
        ApplyBadConnection();

        ProcessPidFile.Write("bot-" + SafeFileName(GameSettings.PlayerName) + ".pid");
        Debug.Log("[Bot] " + GameSettings.PlayerName + " will join " + (options.Connect ?? "localhost") + ".");
    }

    // -lag / -loss: play over a bad connection, to check the server's
    // movement and hit checks do not punish laggy players. Fish-Net only
    // compiles its latency simulator into Development builds.
    private void ApplyBadConnection()
    {
        int lag = options.LagMs ?? 0;
        double loss = options.LossPercent ?? 0;

        if (lag <= 0 && loss <= 0)
        {
            return;
        }

        if (!Debug.isDebugBuild)
        {
            Debug.LogWarning("[Bot] -lag and -loss need a Development build; ignoring them.");
            return;
        }

        LatencySimulator simulator = manager.TransportManager.LatencySimulator;
        simulator.SetLatency(lag);
        simulator.SetPacketLoss(loss / 100.0);
        simulator.SetEnabled(true);
        Debug.Log("[Bot] Simulating a bad connection: +" + lag + " ms on everything sent, " + loss + "% unreliable packets lost.");
    }

    private void OnDeviceChange(InputDevice device, InputDeviceChange change)
    {
        if (change == InputDeviceChange.Added || change == InputDeviceChange.Reconnected)
        {
            DisableIfReal(device);
        }
    }

    private void DisableIfReal(InputDevice device)
    {
        if (device != keyboard && device != mouse && (device is Keyboard || device is Pointer) && device.enabled)
        {
            InputSystem.DisableDevice(device);
        }
    }

    private void OnDestroy()
    {
        InputSystem.onDeviceChange -= OnDeviceChange;

        if (manager != null)
        {
            manager.ClientManager.OnClientConnectionState -= OnClientConnectionState;
        }

        if (keyboard != null)
        {
            InputSystem.RemoveDevice(keyboard);
        }

        if (mouse != null)
        {
            InputSystem.RemoveDevice(mouse);
        }
    }

    private void OnClientConnectionState(ClientConnectionStateArgs args)
    {
        if (args.ConnectionState == LocalConnectionState.Started)
        {
            connecting = false;
            Debug.Log("[Bot] Connected.");
        }
        else if (args.ConnectionState == LocalConnectionState.Stopped)
        {
            connecting = false;
            me = null;
            Debug.Log("[Bot] Disconnected.");

            // Wrong version or password will not fix itself: stop instead of
            // knocking on the server forever.
            if (!string.IsNullOrEmpty(JoinAuthenticator.LastRejection))
            {
                Debug.LogError("[Bot] Refused: " + JoinAuthenticator.LastRejection);
                Application.Quit(2);
            }
        }
    }

    // ---- Main loop ----

    private void Update()
    {
        keys.Clear();
        Vector2 look = Vector2.zero;
        bool fire = false;

        if (!manager.ClientManager.Started)
        {
            TryConnect();
        }
        else
        {
            FindLocalPlayer();

            if (me == null)
            {
                RequestSpawn();
            }
            else if (health != null && health.State == PlayerLifeState.Downed)
            {
                GiveUpWhenAllowed();
            }
            else if (health == null || health.State == PlayerLifeState.Alive)
            {
                Play(ref look, ref fire);
            }
        }

        SendInput(look, fire);
    }

    private void TryConnect()
    {
        // One that draws looks at the menu first, as a player does.
        if (connecting || Time.unscaledTime < nextConnectTime || !Application.isBatchMode && WarmUp.Busy)
        {
            return;
        }

        nextConnectTime = Time.unscaledTime + RetryConnectSeconds;
        ushort defaultPort = manager.TransportManager.Transport.GetPort();
        string address = string.IsNullOrEmpty(options.Connect) ? "localhost" : options.Connect;

        if (!JoinAddress.TryParse(address, defaultPort, out string host, out ushort port))
        {
            Debug.LogError("[Bot] Bad -connect address: " + address);
            Application.Quit(2);
            return;
        }

        connecting = manager.ClientManager.StartConnection(host, port);
    }

    private void FindLocalPlayer()
    {
        if (me != null || Time.unscaledTime < nextFindPlayer)
        {
            return;
        }

        nextFindPlayer = Time.unscaledTime + 0.5f;

        foreach (PlayerNetworkSetup setup in FindObjectsByType<PlayerNetworkSetup>())
        {
            if (setup.IsOwner)
            {
                me = setup;
                controller = setup.GetComponent<PlayerController>();
                health = setup.GetComponent<PlayerNetworkHealth>();
                view = setup.GetComponentInChildren<Camera>(true);
                objective = null;
                enemy = null;
                nextObjectivePick = 0f;
                lastStuckCheckPosition = setup.transform.position;
                nextStuckCheck = Time.time + 1f;
                cameInAt = setup.transform.position;
                furthest = 0f;
                return;
            }
        }
    }

    // Same request the deploy screen sends. The server places the bot on a
    // team (balancing), checks the loadout and refuses while spawning is
    // closed, so asking every few seconds is enough.
    private void RequestSpawn()
    {
        // In a build, scene network objects have no NetworkObject reference
        // until the client has set them up; IsClientInitialized throws before.
        if (Time.unscaledTime < nextSpawnRequest || ClassSpawnManager.Instance == null
            || ClassSpawnManager.Instance.NetworkObject == null || !ClassSpawnManager.Instance.IsClientInitialized)
        {
            return;
        }

        nextSpawnRequest = Time.unscaledTime + SpawnRequestSeconds;

        PlayerClass[] classes = (PlayerClass[])Enum.GetValues(typeof(PlayerClass));
        PlayerClass playerClass = classes[random.Next(classes.Length)];

        // One that draws begins as an Engineer, for his build menu (LookAtMenu); one whose name
        // ends in 2 as an Assault, for the flare gun.
        if (!Application.isBatchMode && !hasBeenEngineer)
        {
            hasBeenEngineer = true;
            playerClass = GameSettings.PlayerName.EndsWith("2") ? PlayerClass.Assault : PlayerClass.Engineer;
        }

        ClassSpawnManager.Instance.RequestSpawn(Team.Neutral, playerClass, random.Next(PlayerClasses.Options(playerClass, Team.AlliedPowers).Length),
            GrenadeType.Frag, Application.isBatchMode ? EquipmentType.AmmoPouch : EquipmentType.FlareGun, EquipmentType.Bandages, DigTool.Sword, -1, -1); // the sword is for Officers only: the rest get the shovel
    }

    private void GiveUpWhenAllowed()
    {
        if (Time.unscaledTime >= nextGiveUpTime && health.DownedElapsed >= health.giveUpDelay)
        {
            nextGiveUpTime = Time.unscaledTime + 2f;
            keys.Add(GameSettings.GetKey(GameAction.Reload));
        }
    }

    // ---- Playing ----

    private void Play(ref Vector2 look, ref bool fire)
    {
        if (view == null || controller == null)
        {
            return;
        }

        float lookSpeed = controller.LookSpeed;
        ScanForEnemy();

        // Mask on in gas, off when it has cleared.
        if (GasMask.Local != null && GasMask.Local.WantsChange)
        {
            keys.Add(GameSettings.GetKey(GameAction.GasMask));
        }

        if (enemy != null)
        {
            Fight(lookSpeed, ref look, ref fire);
        }
        else
        {
            Travel(lookSpeed, ref look);
        }

        ThrowGrenade(ref fire);
        LookAtMenu(ref fire);
    }

    private bool hasBeenEngineer;

    // One that draws opens the build or fire support menu now and then and shuts it again.
    private void LookAtMenu(ref bool fire)
    {
        float at = Mathf.Repeat(Time.time, 40f);

        if (!Application.isBatchMode && ((at > 20f && at < 20.15f) || (at > 22f && at < 22.15f)))
        {
            keys.Add(Key.B);
        }

        fire &= !FortificationBuilder.MenuOpen;

        // What he carries in slot 4: a box is thrown, a flare fired.
        if (!Application.isBatchMode && at > 28f && at < 30.2f)
        {
            if (at < 28.15f) keys.Add(GameSettings.GetKey(GameAction.Slot4));
            if (at > 30f) keys.Add(GameSettings.GetKey(GameAction.Slot1));
            fire = at > 29f && at < 29.1f;
        }
    }

    // Now and then a grenade, wherever he looks: slot 2, hold, let go, weapon back in hand.
    private float grenadeAt = -1f;

    private void ThrowGrenade(ref bool fire)
    {
        float on = Time.time - grenadeAt;

        if (grenadeAt < 0f || on > 3.6f)
        {
            grenadeAt = Time.time + 8f + (float)random.NextDouble() * 15f;
            return;
        }

        if (on < 0f)
        {
            return;
        }

        fire = on > 1.2f && on < 1.9f;

        if (on < 0.15f)
        {
            keys.Add(GameSettings.GetKey(GameAction.Slot2));
        }
        else if (on > 2.6f && on < 2.75f)
        {
            keys.Add(GameSettings.GetKey(GameAction.Slot1));
        }
    }

    private void Fight(float lookSpeed, ref Vector2 look, ref bool fire)
    {
        if (Time.time >= nextAimNoise)
        {
            nextAimNoise = Time.time + 0.4f;
            aimNoise = new Vector2(RandomRange(-1.5f, 1.5f), RandomRange(-1f, 1f));
        }

        Vector3 aimPoint = enemy.transform.position + Vector3.up * 1.3f;
        Vector3 toTarget = aimPoint - view.transform.position;

        float yawError = BotSteering.DeltaAngle(me.transform.eulerAngles.y,
            BotSteering.HeadingOf(toTarget.x, toTarget.z) + aimNoise.x);

        float flatDistance = new Vector2(toTarget.x, toTarget.z).magnitude;
        float wantedPitch = -Mathf.Atan2(toTarget.y, Mathf.Max(0.01f, flatDistance)) * Mathf.Rad2Deg + aimNoise.y;
        float pitchError = BotSteering.DeltaAngle(SignedPitch(), wantedPitch);

        look.x = BotSteering.MouseDeltaForTurn(yawError, lookSpeed, MaxTurnDegreesPerFrame);
        look.y = -BotSteering.MouseDeltaForTurn(pitchError, lookSpeed, MaxTurnDegreesPerFrame);

        // A little side-stepping makes the server's movement traffic look
        // like a real firefight rather than a statue.
        if (Mathf.Repeat(Time.time + me.OwnerId, 4f) < 1.2f)
        {
            keys.Add(GameSettings.GetKey(Mathf.Repeat(Time.time, 8f) < 4f ? GameAction.MoveLeft : GameAction.MoveRight));
        }

        // The rifle fires on a fresh click: press on one frame, release on
        // the next.
        if (!fireHeldLastFrame && Mathf.Abs(yawError) < 4f && Mathf.Abs(pitchError) < 4f && Time.time >= nextShotTime)
        {
            fire = true;
            nextShotTime = Time.time + RandomRange(0.9f, 1.6f);
        }
    }

    private void Travel(float lookSpeed, ref Vector2 look)
    {
        PickDestination();

        Vector3 position = me.transform.position;
        furthest = Mathf.Max(furthest, Vector3.Distance(position, cameInAt));

        // So that a test shows whether they get anywhere.
        if (Time.time >= nextReport)
        {
            nextReport = Time.time + 20f;
            Debug.Log("[Bot] At " + position.ToString("0") + ", going to " + (objective != null ? objective.name : "nowhere") + ", furthest "
                + furthest.ToString("0") + " m from where he came in");
        }
        Vector3 toDestination = destination - position;
        toDestination.y = 0f;

        float wantedYaw = BotSteering.HeadingOf(toDestination.x, toDestination.z);

        if (Time.time < unstickUntil)
        {
            wantedYaw = me.transform.eulerAngles.y + unstickTurn;
            keys.Add(GameSettings.GetKey(GameAction.Jump));
        }

        float yawError = BotSteering.DeltaAngle(me.transform.eulerAngles.y, wantedYaw);
        look.x = BotSteering.MouseDeltaForTurn(yawError, lookSpeed, MaxTurnDegreesPerFrame * 0.5f);

        // Level the view while walking.
        look.y = -BotSteering.MouseDeltaForTurn(BotSteering.DeltaAngle(SignedPitch(), 5f), lookSpeed, 3f);

        bool forward = toDestination.magnitude > 1.5f && Mathf.Abs(yawError) < 60f;

        if (forward)
        {
            keys.Add(GameSettings.GetKey(GameAction.MoveForward));

            // Not while loading: that would break it off (BoltActionRifle.BreakOffReload).
            if (toDestination.magnitude > 20f && !(me.TryGetComponent(out BoltActionRifle gun) && gun.IsReloading))
            {
                keys.Add(GameSettings.GetKey(GameAction.Sprint));
            }

            // The odd hop on the way, so the server's jump and landing checks
            // get traffic too (most useful with -lag/-loss).
            if (Time.time >= nextHopTime)
            {
                nextHopTime = Time.time + RandomRange(4f, 12f);
                keys.Add(GameSettings.GetKey(GameAction.Jump));
            }
        }

        // Only what he does while walking counts: still turning back from the last
        // try, he would take himself for stuck again and spin on the spot for good.
        if (!forward || Time.time < unstickUntil)
        {
            nextStuckCheck = Time.time + 1f;
            lastStuckCheckPosition = position;
        }

        CheckStuck(position, forward);

        if (Time.time >= nextReloadTime)
        {
            nextReloadTime = Time.time + 8f;
            keys.Add(GameSettings.GetKey(GameAction.Reload));
        }
    }

    // Nearest objective the bot's team does not hold, then wandering points
    // inside it once there.
    private void PickDestination()
    {
        if (objective == null || Time.time >= nextObjectivePick)
        {
            nextObjectivePick = Time.time + 10f;
            objective = ChooseObjective();
            nextWanderPick = 0f;
        }

        if (objective == null)
        {
            if (Time.time >= nextWanderPick)
            {
                nextWanderPick = Time.time + 4f;
                destination = me.transform.position + RandomFlat(15f);
            }

            return;
        }

        Vector3 center = objective.transform.position;
        float distance = Vector3.Distance(me.transform.position, center);

        // Out of the spawn trench by the ramp in its middle: it is planked up.
        if (TeamSpawnArea.TryGetCentre(me.AssignedTeam, out Vector3 home) && Mathf.Abs(me.transform.position.z - home.z) < 9f
            && Mathf.Abs(me.transform.position.x - home.x) < 25f && distance > 30f)
        {
            bool atRamp = Mathf.Abs(me.transform.position.x - home.x) < 1.6f;
            destination = atRamp ? home + Vector3.forward * (Mathf.Sign(center.z - home.z) * 14f) : new Vector3(home.x, home.y, me.transform.position.z);
            return;
        }

        if (distance > 8f)
        {
            destination = center;
        }
        else if (Time.time >= nextWanderPick)
        {
            nextWanderPick = Time.time + 3f;
            destination = center + RandomFlat(5f);
        }
    }

    private ObjectiveCaptureZone ChooseObjective()
    {
        ObjectiveCaptureZone[] zones = FindObjectsByType<ObjectiveCaptureZone>();

        if (zones.Length == 0)
        {
            return null;
        }

        ObjectiveCaptureZone best = null;
        float bestDistance = float.MaxValue;
        Vector3 position = me.transform.position;

        List<ObjectiveCaptureZone> open = new List<ObjectiveCaptureZone>();

        foreach (ObjectiveCaptureZone zone in zones)
        {
            // Only the points being fought over can change hands.
            if (!zone.CanBeTakenBy(me.AssignedTeam))
            {
                continue;
            }

            open.Add(zone);

            if (zone.controllingTeam == me.AssignedTeam)
            {
                continue;
            }

            float distance = Vector3.Distance(position, zone.transform.position);

            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = zone;
            }
        }

        // Everything held: guard a random open one (defenders at the front).
        if (best != null)
        {
            return best;
        }

        if (open.Count > 0)
        {
            return open[random.Next(open.Count)];
        }

        // Everything locked (Front Line's start): wait on his own point.
        foreach (ObjectiveCaptureZone zone in zones)
        {
            if (zone.controllingTeam == me.AssignedTeam)
            {
                return zone;
            }
        }

        return zones[random.Next(zones.Length)];
    }

    private void CheckStuck(Vector3 position, bool wantsToMove)
    {
        if (Time.time < nextStuckCheck)
        {
            return;
        }

        nextStuckCheck = Time.time + 1f;
        float moved = Vector3.Distance(position, lastStuckCheckPosition);
        lastStuckCheckPosition = position;

        if (wantsToMove && moved < 0.4f && Time.time >= unstickUntil)
        {
            unstickUntil = Time.time + 1f;
            unstickTurn = RandomRange(60f, 120f) * (random.Next(2) == 0 ? -1f : 1f);
        }
    }

    private void ScanForEnemy()
    {
        if (Time.time < nextEnemyScan)
        {
            return;
        }

        nextEnemyScan = Time.time + 0.25f;
        enemy = null;
        float bestDistance = EngageRange;

        foreach (PlayerNetworkSetup other in FindObjectsByType<PlayerNetworkSetup>())
        {
            if (other == me || other.AssignedTeam == me.AssignedTeam || other.AssignedTeam == Team.Neutral)
            {
                continue;
            }

            PlayerNetworkHealth otherHealth = other.GetComponent<PlayerNetworkHealth>();

            if (otherHealth != null && otherHealth.State != PlayerLifeState.Alive)
            {
                continue;
            }

            float distance = Vector3.Distance(me.transform.position, other.transform.position);

            if (distance < bestDistance && CanSee(other))
            {
                bestDistance = distance;
                enemy = other;
            }
        }
    }

    // Line of sight from the bot's eyes to the target's chest, ignoring the
    // bot's own colliders and trigger volumes.
    private bool CanSee(PlayerNetworkSetup target)
    {
        Vector3 from = view.transform.position;
        Vector3 to = target.transform.position + Vector3.up * 1.3f;
        Vector3 direction = to - from;
        float distance = direction.magnitude;

        int count = Physics.RaycastNonAlloc(from, direction / distance, lineHits, distance,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        PlayerNetworkSetup nearestOwner = null;
        bool anyHit = false;

        for (int i = 0; i < count; i++)
        {
            PlayerNetworkSetup owner = lineHits[i].collider.GetComponentInParent<PlayerNetworkSetup>();

            if (owner == me)
            {
                continue;
            }

            if (lineHits[i].distance < nearest)
            {
                nearest = lineHits[i].distance;
                nearestOwner = owner;
                anyHit = true;
            }
        }

        return !anyHit || nearestOwner == target;
    }

    // ---- Input ----

    private void SendInput(Vector2 look, bool fire)
    {
        if (keyboard == null || mouse == null)
        {
            return;
        }

        keyboard.MakeCurrent();
        mouse.MakeCurrent();

        keys.RemoveAll(key => key == Key.None);
        InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys.ToArray()));

        MouseState mouseState = new MouseState { delta = look }.WithButton(MouseButton.Left, fire);
        InputSystem.QueueStateEvent(mouse, mouseState);

        fireHeldLastFrame = fire;
    }

    // ---- Helpers ----

    private float SignedPitch()
    {
        float pitch = view.transform.localEulerAngles.x;
        return pitch > 180f ? pitch - 360f : pitch;
    }

    private float RandomRange(float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private Vector3 RandomFlat(float radius)
    {
        float angle = RandomRange(0f, Mathf.PI * 2f);
        float length = RandomRange(0.3f, 1f) * radius;
        return new Vector3(Mathf.Sin(angle) * length, 0f, Mathf.Cos(angle) * length);
    }

    private static string SafeFileName(string text)
    {
        char[] chars = text.ToCharArray();

        for (int i = 0; i < chars.Length; i++)
        {
            if (!char.IsLetterOrDigit(chars[i]))
            {
                chars[i] = '_';
            }
        }

        return new string(chars);
    }
}
