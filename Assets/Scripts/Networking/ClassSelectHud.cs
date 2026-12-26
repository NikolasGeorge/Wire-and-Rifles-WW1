using System.Collections.Generic;
using FishNet;
using FishNet.Object;
using UnityEngine;
using UnityEngine.Rendering;

// Battlefield-style deploy screen shown whenever this client has no live
// player:
//   - Top-down map camera over the battlefield.
//   - Objectives and the team base drawn as clickable spawn markers on the
//     map itself.
//   - Class strip and loadout bar along the bottom, DEPLOY bottom-right.
// First join shows a team pick; after that the team is remembered (CHANGE
// TEAM bottom-left). Loadout choices persist per class (LoadoutData).
public partial class ClassSelectHud : MonoBehaviour
{
    private static readonly PlayerClass[] ClassOrder =
    {
        PlayerClass.Assault,
        PlayerClass.Support,
        PlayerClass.Medic,
        PlayerClass.Scout,
        PlayerClass.Engineer,
        PlayerClass.Officer
    };

    public static Team LastKnownTeam { get; set; } = Team.Neutral;

    // Whose colours the HUD goes by: the spawned player's, and while he is dead
    // or on the deploy screen those of the team he has picked or last fought for.
    public static Team HudTeam(PlayerTeam player)
    {
        if (player != null && player.team != Team.Neutral)
        {
            return player.team;
        }

        return pickedTeam != Team.Neutral ? pickedTeam : LastKnownTeam;
    }

    private static Team pickedTeam = Team.Neutral;

    [Header("Map Camera")]
    public float minCameraHeight = 60f;
    public float maxCameraHeight = 400f;

    // Metres of ground shown past the outermost spawn, and at least this far
    // to either side of the line between the bases.
    private const float MapMargin = 22f;
    private const float MapHalfWidth = 95f;

    // Pieces of the map drop out of sight with height (their LODs): from up
    // there the bridges and ruins were gone and the men under them in plain
    // view. The map camera draws everything as if it were only this high.
    private const float MapDetailHeight = 50f;

    private float ownLodBias = -1f;

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += BeforeMapCamera;
        RenderPipelineManager.endCameraRendering += AfterMapCamera;
    }

    private void BeforeMapCamera(ScriptableRenderContext context, Camera view)
    {
        if (view == fallbackCamera && ownLodBias < 0f)
        {
            ownLodBias = QualitySettings.lodBias;
            QualitySettings.lodBias = ownLodBias * Mathf.Max(1f, view.transform.position.y / MapDetailHeight);
        }
    }

    private void AfterMapCamera(ScriptableRenderContext context, Camera view)
    {
        if (view == fallbackCamera)
        {
            RestoreLodBias();
        }
    }

    private void RestoreLodBias()
    {
        if (ownLodBias >= 0f)
        {
            QualitySettings.lodBias = ownLodBias;
            ownLodBias = -1f;
        }
    }

    [Tooltip("Fog while the overhead deploy map shows, as a share of the map's own fog density (0.5 = half). The map's fog comes back when you deploy.")]
    [Range(0f, 1f)] public float deployMapFogScale = 0.5f;

    private float baseFogDensity = -1f;

    [Tooltip("Seconds the camera takes to fly from the deploy map down into the soldier's eyes on spawning (a click skips it). 0 = cut straight to him.")]
    [Range(0f, 3f)] public float spawnSwoopSeconds = 1.1f;

    // How long the map waits for the new player's camera to be ready.
    private const float SwoopWaitSeconds = 0.5f;

    private SpawnSwoop swoop;
    private AudioListener mapListener;
    private float playerSeenAt = -1f;

    // share: 1 = the deploy map's thinner fog, 0 = the map's own.
    private void SetDeployMapFog(float share)
    {
        if (share > 0f)
        {
            if (baseFogDensity < 0f)
            {
                baseFogDensity = RenderSettings.fogDensity;
            }

            RenderSettings.fogDensity = baseFogDensity * Mathf.Lerp(1f, deployMapFogScale, share);
        }
        else if (baseFogDensity >= 0f)
        {
            RenderSettings.fogDensity = baseFogDensity;
            baseFogDensity = -1f;
        }
    }

    // The player has just spawned with the map still up: fly down to him.
    // True while the map camera should stay (waiting for his camera, or on
    // the way).
    private bool TrySwoop()
    {
        if (spawnSwoopSeconds <= 0f || !SpawnSwoop.CanPlay
            || fallbackCamera == null || !fallbackCamera.isActiveAndEnabled)
        {
            return false;
        }

        NetworkObject player = InstanceFinder.ClientManager.Connection.FirstObject;
        Camera eyes = PlayerNetworkSetup.LocalPlayerCamera;

        // His own ears from here on.
        mapListener.enabled = false;

        // On the host he exists a moment before his client side starts.
        if (eyes == null || !eyes.transform.IsChildOf(player.transform))
        {
            if (playerSeenAt < 0f)
            {
                playerSeenAt = Time.unscaledTime;
            }

            return Time.unscaledTime - playerSeenAt < SwoopWaitSeconds;
        }

        swoop.Begin(eyes, player.GetComponent<PlayerNetworkSetup>(), spawnSwoopSeconds);
        cameraFramed = false;
        return SpawnSwoop.IsPlaying;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeforeMapCamera;
        RenderPipelineManager.endCameraRendering -= AfterMapCamera;
        RestoreLodBias();
        SetDeployMapFog(0f);
    }

    private PlayerClass selectedClass = PlayerClass.Assault;
    private LoadoutSelection loadout;
    private bool loadoutLoaded;

    // The marker he clicked: an index into the zones by letter, or
    // DeployMapRules.Headquarters. Until he clicks one it is the spawn closest
    // to the fight, wherever that is by now; every deploy screen starts so.
    private const int ClosestSpawn = -2;
    private int selectedSpawnIndex = ClosestSpawn;
    private Team selectedTeam = Team.Neutral;
    private bool teamConfirmed;
    private Team appliedKnownTeam = Team.Neutral;

    private Camera fallbackCamera;
    private bool cameraFramed;
    private static Texture2D discTexture;

    // Which loadout dropdown is open: 0 none, 1 weapon, 2 grenade,
    // 3 equipment slot 1, 4 equipment slot 2, 5 digging tool.
    private int openDropdown;

    // DEPLOY pressed during the pre-round countdown: this client spawns
    // itself, with whatever is selected at that moment, when the round goes
    // live.
    private bool deployWhenRoundStarts;

    private bool ShouldShow()
    {
        if (!InstanceFinder.IsClientStarted)
        {
            return false;
        }

        if (InstanceFinder.ClientManager.Connection.FirstObject != null)
        {
            return false;
        }

        return ClassSpawnManager.Instance != null && ClassSpawnManager.Instance.gameObject.activeInHierarchy;
    }

    private void Update()
    {
        // A dedicated server has no screen: no deploy menu, no map camera.
        if (DedicatedServerBoot.IsDedicated)
        {
            return;
        }

        // Off the server: the side he had there means nothing on the next one.
        if (!InstanceFinder.IsClientStarted)
        {
            LastKnownTeam = Team.Neutral;
            pickedTeam = Team.Neutral;
            selectedTeam = Team.Neutral;
            pickedDugout = -1;
            teamConfirmed = false;
        }

        if (ShouldShow())
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            TickReadyDeploy();
        }
        else
        {
            deployWhenRoundStarts = false;
            openDropdown = 0;

            // In the field: the next deploy screen starts from the team he
            // really has (a refused swap leaves him on his old one).
            appliedKnownTeam = Team.Neutral;
            selectedSpawnIndex = ClosestSpawn;
        }

        bool needFallbackCamera = !InstanceFinder.IsClientStarted
            || InstanceFinder.ClientManager.Connection.FirstObject == null;

        if (needFallbackCamera)
        {
            playerSeenAt = -1f;

            if (swoop != null)
            {
                swoop.Cancel();
            }
        }
        else if (SpawnSwoop.IsPlaying || TrySwoop())
        {
            SetDeployMapFog(SpawnSwoop.IsPlaying ? swoop.MapFogShare : 1f);
            return;
        }

        EnsureFallbackCamera(needFallbackCamera);
    }

    // Straight-down map view of the whole front: the line from base to base lies
    // across the screen, Allied on the left as in the HUD, with every objective
    // and both bases (each a marker to click) in view.
    private void EnsureFallbackCamera(bool active)
    {
        SetDeployMapFog(active ? 1f : 0f);

        if (!active)
        {
            if (fallbackCamera != null)
            {
                fallbackCamera.gameObject.SetActive(false);
            }

            cameraFramed = false;
            return;
        }

        if (fallbackCamera == null)
        {
            GameObject cameraObject = new GameObject("DeployMapCamera");
            fallbackCamera = cameraObject.AddComponent<Camera>();
            mapListener = cameraObject.AddComponent<AudioListener>();
            swoop = cameraObject.AddComponent<SpawnSwoop>();

            // A tight near plane at map height avoids depth-fighting flicker
            // on overlapping ground geometry seen from straight above.
            fallbackCamera.nearClipPlane = SpawnSwoopRules.MapNearClip;
            fallbackCamera.farClipPlane = 2000f;

            // Over the player's own camera until the flight down is done.
            fallbackCamera.depth = 10f;
        }

        fallbackCamera.gameObject.SetActive(true);
        fallbackCamera.enabled = true;
        mapListener.enabled = true;

        // Frame the battlefield ONCE per activation; recomputing every frame
        // caused visible shaking.
        if (cameraFramed)
        {
            return;
        }

        cameraFramed = true;

        Vector3 along = TeamSpawnArea.TryGetCentre(Team.AlliedPowers, out Vector3 allied)
            && TeamSpawnArea.TryGetCentre(Team.CentralPowers, out Vector3 central) ? central - allied : Vector3.right;
        // Square with the map.
        Quaternion turn = Quaternion.Euler(0f, Mathf.Round(Mathf.Atan2(-along.z, along.x) * Mathf.Rad2Deg / 90f) * 90f, 0f);
        Vector3 low = Vector3.positiveInfinity;
        Vector3 high = Vector3.negativeInfinity;

        foreach (Vector3 point in GetFramingPoints())
        {
            Vector3 onScreen = Quaternion.Inverse(turn) * point;
            low = Vector3.Min(low, onScreen);
            high = Vector3.Max(high, onScreen);
        }

        if (low.x > high.x)
        {
            low = high = Vector3.zero;
        }

        Vector3 half = (high - low) * 0.5f;
        float slope = Mathf.Tan(fallbackCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float height = Mathf.Max((half.x + MapMargin) / (slope * Mathf.Max(0.1f, fallbackCamera.aspect)),
            Mathf.Max(half.z + MapMargin, MapHalfWidth) / slope);

        fallbackCamera.transform.position = turn * ((low + high) * 0.5f) + Vector3.up * Mathf.Clamp(height, minCameraHeight, maxCameraHeight);
        fallbackCamera.transform.rotation = turn * Quaternion.Euler(90f, 0f, 0f);
    }

    private IEnumerable<Vector3> GetFramingPoints()
    {
        foreach (ObjectiveCaptureZone zone in FindObjectsByType<ObjectiveCaptureZone>(FindObjectsInactive.Include))
        {
            yield return zone.transform.position;
        }

        if (TeamSpawnArea.TryGetCentre(Team.AlliedPowers, out Vector3 allied))
        {
            yield return allied;
        }

        if (TeamSpawnArea.TryGetCentre(Team.CentralPowers, out Vector3 central))
        {
            yield return central;
        }
    }

    private void EnsureLoadout()
    {
        if (!loadoutLoaded)
        {
            loadoutLoaded = true;
            loadout = LoadoutData.Get(selectedClass);
        }
    }

    private void SelectClass(PlayerClass playerClass)
    {
        if (selectedClass == playerClass)
        {
            return;
        }

        LoadoutData.Set(selectedClass, loadout);
        selectedClass = playerClass;
        loadout = LoadoutData.Get(playerClass);
    }

    private static Texture2D DiscTexture()
    {
        if (discTexture != null)
        {
            return discTexture;
        }

        const int size = 64;
        discTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - size * 0.5f + 0.5f;
                float dy = y - size * 0.5f + 0.5f;
                float distance = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                float alpha = Mathf.Clamp01((1f - distance) * 8f);
                discTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        discTexture.Apply();

        return discTexture;
    }

    private void OnGUI()
    {
        if (!ShouldShow())
        {
            return;
        }

        GuiScale.Begin();
        EnsureLoadout();
        pickedTeam = selectedTeam;

        // The server has the final say on team (balancing can refuse a pick),
        // so once a spawn reports the team actually assigned, show that one.
        if (LastKnownTeam != Team.Neutral && LastKnownTeam != appliedKnownTeam)
        {
            appliedKnownTeam = LastKnownTeam;
            selectedTeam = LastKnownTeam;
            teamConfirmed = true;
            selectedSpawnIndex = ClosestSpawn;
        }

        // First join, or CHANGE TEAM was pressed: stays up until he picks.
        if (!teamConfirmed)
        {
            DrawTeamScreen();
            return;
        }

        // While a dropdown is open, everything except that dropdown is inert
        // so its option list (drawn last, on top) gets the clicks.
        GUI.enabled = openDropdown == 0;

        DrawTopBar();
        DrawMapSpawnMarkers();
        DrawBottomPanel();
        DrawDeployButton();
        DrawChangeTeamButton();

        GUI.enabled = true;
        DrawOpenDropdownList();
    }

    // ---- Team sizes ----

    // Team sizes as the scoreboard knows them, not counting this player, so
    // switching sides is judged the same way the server judges it.
    private static void GetTeamSizes(out int allied, out int central)
    {
        allied = 0;
        central = 0;

        TeamTicketManager manager = TeamTicketManager.Instance;

        if (manager == null || !manager.IsClientInitialized)
        {
            return;
        }

        int me = manager.ClientManager.Connection.ClientId;
        allied = manager.CountTeam(Team.AlliedPowers, me);
        central = manager.CountTeam(Team.CentralPowers, me);
    }

    // Objectives and the team base as clickable markers projected onto the
    // map view.
    // ---- Dugouts ----

    // Picked by hand only, never what the map offers by itself. The structure's id.
    private int pickedDugout = -1;
    private const int NowhereElse = -9;
    private static string dugoutShut = "";
    private static float dugoutShutAt = -99f;

    // The server would not let him in: somebody else was quicker, or an enemy came.
    public static void DugoutShut(int id, DugoutState state)
    {
        dugoutShut = "THE DUGOUT IS SHUT: " + DugoutRules.Words(state);
        dugoutShutAt = Time.unscaledTime;
    }

    // Full lasts a moment only: he keeps his pick. Shut for anything else it goes back
    // to what the map offers.
    private int DugoutChoice()
    {
        if (pickedDugout < 0)
        {
            return -1;
        }

        DugoutState state = FortificationManager.DugoutStateOf(pickedDugout);

        if (state != DugoutState.Open && state != DugoutState.Full || !HisDugouts().Exists(d => d.id == pickedDugout))
        {
            pickedDugout = -1;
        }

        return pickedDugout;
    }

    private List<FortificationStructure> HisDugouts()
    {
        return FortificationStructure.All.FindAll(s => s.type == FortificationType.Dugout && s.team == selectedTeam && s.complete);
    }

    private void DrawDugouts(List<ObjectiveCaptureZone> zones, int picked)
    {
        const float away = 46f;

        foreach (FortificationStructure dugout in HisDugouts())
        {
            DugoutState state = FortificationManager.DugoutStateOf(dugout.id);
            Vector3 screen = fallbackCamera.WorldToScreenPoint(dugout.transform.position);

            if (screen.z <= 0f)
            {
                continue;
            }

            var at = new Vector2(screen.x, Screen.height - screen.y) / GuiScale.Factor;

            // Beside the objective's own marker, not on it.
            foreach (ObjectiveCaptureZone zone in zones)
            {
                Vector3 its = fallbackCamera.WorldToScreenPoint(zone.transform.position);
                Vector2 off = at - new Vector2(its.x, Screen.height - its.y) / GuiScale.Factor;

                if (off.magnitude < away)
                {
                    at += (off.magnitude > 2f ? off.normalized : Vector2.down) * (away - off.magnitude);
                }
            }

            if (DrawDugout(at, state, dugout.id == picked))
            {
                pickedDugout = dugout.id;
            }
        }

        if (Time.unscaledTime - dugoutShutAt < 3f)
        {
            GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = new Color(1f, 0.6f, 0.45f);
            GUI.Label(new Rect(0f, GuiScale.Height * 0.62f, GuiScale.Width, 24f), dugoutShut, style);
        }
    }

    // A smaller disc with a doorway in it, and in words what it is or why it is shut.
    private bool DrawDugout(Vector2 at, DugoutState state, bool picked)
    {
        const float wide = 34f;
        bool open = state == DugoutState.Open, usable = open || state == DugoutState.Full;
        var rect = new Rect(at.x - wide * 0.5f, at.y - wide * 0.5f, wide, wide);

        if (picked)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(rect.x - 4f, rect.y - 4f, wide + 8f, wide + 8f), DiscTexture());
        }

        GUI.color = open ? new Color(0.25f, 0.5f, 0.95f) : usable ? new Color(0.25f, 0.4f, 0.65f) : new Color(0.4f, 0.4f, 0.42f);
        GUI.DrawTexture(rect, DiscTexture());
        GUI.color = open ? Color.white : new Color(1f, 1f, 1f, 0.7f);
        GUI.DrawTexture(new Rect(at.x - 9f, at.y - 8f, 18f, 4f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(at.x - 7f, at.y - 4f, 4f, 12f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(at.x + 3f, at.y - 4f, 4f, 12f), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 11, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = usable ? Color.white : new Color(1f, 0.75f, 0.6f);
        GUI.Label(new Rect(at.x - 70f, rect.yMax + 2f, 140f, 16f), picked && open ? "DEPLOY HERE" : DugoutRules.Words(state), style);
        Event current = Event.current;
        return usable && openDropdown == 0 && current.type == EventType.MouseDown && current.button == 0 && rect.Contains(current.mousePosition) && ClickConsumed(current);
    }

    private void DrawMapSpawnMarkers()
    {
        if (fallbackCamera == null || !fallbackCamera.isActiveAndEnabled)
        {
            return;
        }

        List<ObjectiveCaptureZone> zones = ClassSpawnManager.GetZonesSortedByLetter();
        bool hasBase = TeamSpawnArea.TryGetCentre(selectedTeam, out Vector3 baseCentre);
        int dugout = DugoutChoice(), spawnAt = dugout >= 0 ? NowhereElse : SpawnChoice(zones);

        for (int i = 0; i < zones.Count; i++)
        {
            bool owned = zones[i].controllingTeam == selectedTeam;

            // Same rule the server applies: a friendly point that is
            // contested or not fully held cannot be spawned on.
            bool spawnable = zones[i].IsSpawnableFor(selectedTeam);

            Color markerColor;

            if (zones[i].controllingTeam == Team.Neutral)
            {
                markerColor = new Color(0.55f, 0.55f, 0.55f);
            }
            else if (owned)
            {
                markerColor = spawnable ? new Color(0.25f, 0.5f, 0.95f) : new Color(0.25f, 0.4f, 0.65f);
            }
            else
            {
                markerColor = new Color(0.85f, 0.25f, 0.2f);
            }

            // Attack and Secure: points away from the front are locked.
            if (zones[i].IsLocked)
            {
                markerColor.a *= 0.55f;
            }

            if (DrawMapMarker(zones[i].transform.position, zones[i].objectiveLetter, markerColor,
                spawnAt == i, spawnable))
            {
                selectedSpawnIndex = i;
                pickedDugout = -1;
            }
        }

        if (hasBase)
        {
            if (DrawMapMarker(baseCentre, "HQ", new Color(0.25f, 0.5f, 0.95f),
                spawnAt == DeployMapRules.Headquarters, true))
            {
                selectedSpawnIndex = DeployMapRules.Headquarters;
                pickedDugout = -1;
            }
        }

        DrawDugouts(zones, dugout);
        DrawMortarThatKilledHim();
    }

    // For a few seconds, right where it was fired from; nothing to click on.
    private void DrawMortarThatKilledHim()
    {
        if (Event.current.type != EventType.Repaint || FortificationManager.Instance == null
            || !FortificationManager.Instance.MortarSeen(out Vector3 stood, out float shows))
        {
            return;
        }

        Vector3 screen = fallbackCamera.WorldToScreenPoint(stood);

        if (screen.z <= 0f)
        {
            return;
        }

        const float wide = 30f;
        Vector2 at = new Vector2(screen.x, Screen.height - screen.y) / GuiScale.Factor;
        Rect Round(float across) => new Rect(at.x - across * 0.5f, at.y - across * 0.5f, across, across);

        // A ring that runs out from it, over and over, to be found at once.
        float beat = Mathf.Repeat(Time.unscaledTime, 1.2f) / 1.2f;
        GUI.color = new Color(0.95f, 0.2f, 0.12f, 0.45f * (1f - beat) * shows);
        GUI.DrawTexture(Round(wide * (1f + 1.6f * beat)), DiscTexture());
        GUI.color = new Color(1f, 1f, 1f, shows);
        GUI.DrawTexture(Round(wide + 5f), DiscTexture());
        GUI.color = new Color(0.78f, 0.14f, 0.1f, shows);
        GUI.DrawTexture(Round(wide), DiscTexture());

        // A plate, a tube that leans, a bomb over it.
        GUI.color = new Color(1f, 1f, 1f, shows);
        GUI.DrawTexture(new Rect(at.x - 9f, at.y + 6f, 15f, 3f), Texture2D.whiteTexture);
        Matrix4x4 straight = GUI.matrix;
        Vector3 foot = new Vector3(at.x - 3f, at.y + 6f, 0f);
        GUI.matrix = straight * Matrix4x4.TRS(foot, Quaternion.Euler(0f, 0f, 35f), Vector3.one);
        GUI.DrawTexture(new Rect(-2.5f, -11f, 5f, 11f), Texture2D.whiteTexture);
        GUI.matrix = straight;
        GUI.DrawTexture(new Rect(at.x + 4f, at.y - 11f, 6f, 6f), DiscTexture());
        GUI.color = Color.white;

        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        var words = new Rect(at.x - 110f, at.y + wide * 0.5f + 4f, 220f, 18f);
        style.normal.textColor = new Color(0f, 0f, 0f, 0.8f * shows);
        GUI.Label(new Rect(words.x + 1f, words.y + 1f, words.width, words.height), "THIS MORTAR KILLED YOU", style);
        style.normal.textColor = new Color(1f, 0.75f, 0.68f, shows);
        GUI.Label(words, "THIS MORTAR KILLED YOU", style);
    }

    // Where DEPLOY puts him right now: an index into zones, or
    // DeployMapRules.Headquarters. A point he clicked that can no longer be
    // spawned on goes back to the closest.
    private int SpawnChoice(List<ObjectiveCaptureZone> zones)
    {
        if (selectedSpawnIndex >= 0
            && (selectedSpawnIndex >= zones.Count || !zones[selectedSpawnIndex].IsSpawnableFor(selectedTeam)))
        {
            selectedSpawnIndex = ClosestSpawn;
        }

        if (selectedSpawnIndex != ClosestSpawn)
        {
            return selectedSpawnIndex;
        }

        TeamSpawnArea.TryGetCentre(selectedTeam, out Vector3 baseCentre);
        TeamSpawnArea.TryGetCentre(selectedTeam == Team.AlliedPowers ? Team.CentralPowers : Team.AlliedPowers, out Vector3 enemyBase);

        DeployPoint[] points = new DeployPoint[zones.Count];

        for (int i = 0; i < points.Length; i++)
        {
            Vector3 at = zones[i].transform.position;
            points[i] = new DeployPoint
            {
                X = at.x,
                Z = at.z,
                Spawnable = zones[i].IsSpawnableFor(selectedTeam),
                InPlay = zones[i].CanBeTakenBy(selectedTeam)
            };
        }

        return DeployMapRules.ClosestToTheFight(points, baseCentre.x, baseCentre.z, enemyBase.x, enemyBase.z);
    }

    // Returns true when clicked. Selectable markers get a white selection
    // ring; unselectable ones are dimmed.
    private bool DrawMapMarker(Vector3 worldPosition, string label, Color color, bool selected, bool selectable)
    {
        Vector3 screenPoint = fallbackCamera.WorldToScreenPoint(worldPosition);

        if (screenPoint.z <= 0f)
        {
            return false;
        }

        float x = screenPoint.x / GuiScale.Factor;
        float y = (Screen.height - screenPoint.y) / GuiScale.Factor;

        const float diameter = 46f;
        Rect rect = new Rect(x - diameter * 0.5f, y - diameter * 0.5f, diameter, diameter);

        if (selected)
        {
            GUI.color = Color.white;
            float ring = diameter + 10f;
            GUI.DrawTexture(new Rect(x - ring * 0.5f, y - ring * 0.5f, ring, ring), DiscTexture());
        }

        GUI.color = selectable ? color : color * 0.65f;
        GUI.DrawTexture(rect, DiscTexture());
        GUI.color = Color.white;

        GUIStyle letterStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = label.Length > 1 ? 15 : 20,
            fontStyle = FontStyle.Bold
        };
        letterStyle.normal.textColor = Color.white;
        GUI.Label(rect, label, letterStyle);

        if (selected)
        {
            GUIStyle deployHereStyle = new GUIStyle(letterStyle) { fontSize = 11 };
            GUI.Label(new Rect(x - 60f, y + diameter * 0.5f + 2f, 120f, 16f), "DEPLOY HERE", deployHereStyle);
        }

        if (!selectable || openDropdown != 0)
        {
            return false;
        }

        Event current = Event.current;

        return current.type == EventType.MouseDown && current.button == 0
            && rect.Contains(current.mousePosition) && ClickConsumed(current);
    }

    private static bool ClickConsumed(Event current)
    {
        current.Use();
        return true;
    }

    // ---- Loadout (drawn in ClassSelectHud.Panel) ----

    private void ApplyDropdownChoice(int id, int optionIndex)
    {
        switch (id)
        {
            case 1:
                loadout.weaponIndex = optionIndex;
                break;

            case 2:
                loadout.grenade = LoadoutData.GetGrenadePool(selectedClass)[optionIndex];
                break;

            case 3:
                loadout.equipment1 = EquipmentChoices(id)[optionIndex];
                break;

            case 4:
                loadout.equipment2 = EquipmentChoices(id)[optionIndex];
                break;

            case 5:
                loadout.digTool = LoadoutData.GetDigToolPool(selectedClass)[optionIndex];
                break;
        }

        LoadoutData.Set(selectedClass, loadout);
    }

    // What slot 4 (dropdown 3) or 5 (dropdown 4) can take: not what the other
    // one has, except grenades.
    private List<EquipmentType> EquipmentChoices(int id)
    {
        EquipmentType other = id == 3 ? loadout.equipment2 : loadout.equipment1;
        var choices = new List<EquipmentType>();

        foreach (EquipmentType equipment in EquipmentPool())
        {
            if (equipment != other || LoadoutData.GrenadeOf(equipment) != null)
            {
                choices.Add(equipment);
            }
        }

        return choices;
    }

    private EquipmentType[] EquipmentPool() => LoadoutData.GetEquipmentPool(selectedClass);

    // ---- Deploy ----

    private void SendDeploy()
    {
        LoadoutData.Set(selectedClass, loadout);

        ClassSpawnManager.Instance.RequestSpawn(selectedTeam, selectedClass, loadout.weaponIndex,
            loadout.grenade, loadout.equipment1, loadout.equipment2, loadout.digTool,
            SpawnChoice(ClassSpawnManager.GetZonesSortedByLetter()), DugoutChoice());
    }

    // Fires the readied deploy once the countdown ends. Leaving PreRound any
    // other way (the round was decided, the host restarted) just un-readies.
    private void TickReadyDeploy()
    {
        if (!deployWhenRoundStarts || TeamTicketManager.Phase == RoundPhase.PreRound)
        {
            return;
        }

        deployWhenRoundStarts = false;

        if (TeamTicketManager.SpawnAllowed && teamConfirmed && ClassSpawnManager.Instance != null)
        {
            SendDeploy();
        }
    }
}
