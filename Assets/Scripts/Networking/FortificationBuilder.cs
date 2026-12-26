using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// Owner-side fortification controls, added to every owned player:
// - Placement (class-gated): number keys select a buildable and show a ghost
//   preview at the aimed ground point. Scroll rotates it (yaw only), F
//   confirms, X cancels. Free-form placement, upright always.
// - Building/repair (everyone): hold F near a friendly blueprint or damaged
//   structure to work on it with the shovel. Engineers work at 2x.
public class FortificationBuilder : MonoBehaviour
{
    public Camera playerCamera;
    [Tooltip("Metres from him to the nearest bit of a structure he can work on (the server allows a little more).")]
    public float buildInteractRange = 3f;

    private PlayerNetworkHealth health;
    private PlayerNetworkSetup setup;

    private GameObject ghost;
    private FortificationType ghostType;
    private float ghostYaw;
    private bool ghostValid;
    private string ghostInvalidReason = "";

    private int buildingStructureId = -1;
    private float structureScanTimer;
    private FortificationStructure nearestWorkable;
    private bool workLatched; // tap-to-build latch (see GameSettings.TapToBuild)
    private float workSoundTimer;
    private float sayBuildingAt;

    public float deconstructHoldTime = 2f;
    private float deconstructTimer;
    private FortificationStructure deconstructTarget;
    private bool occupied;

    private void Start()
    {
        // MenuOpen is static so every system (look, cursor, firing) can gate
        // on one shared flag. That means it MUST be force-cleared the moment
        // a fresh local player comes online — a stale true left over from a
        // previous life (or a Play session with domain reload disabled)
        // would otherwise freeze look/cursor/firing on next spawn with no
        // menu visibly open to explain why.
        CloseBuildMenu();

        health = GetComponent<PlayerNetworkHealth>();
        setup = GetComponent<PlayerNetworkSetup>();

        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }
    }

    private void OnDestroy()
    {
        // MenuOpen is static and players are despawned on death: without
        // this the flag survives the body and every later life spawns with
        // look disabled and a loose cursor.
        CloseBuildMenu();
        ClearGhost();
        StopBuilding();
    }

    private static void CloseBuildMenu()
    {
        if (!buildMenuOpen)
        {
            return;
        }

        buildMenuOpen = false;
        SetMenuCursor(false);
    }

    // Placement options for this player's class.
    private List<(FortificationType type, Vector2 span)> GetPlaceableTypes()
    {
        var types = new List<(FortificationType, Vector2)>();

        if (setup == null)
        {
            return types;
        }

        // Crates are no longer placed via ghost — Support/Medic THROW them
        // from their gadget slot instead.
        if (PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier > 1f)
        {
            types.Add((FortificationType.Sandbags, default));
            types.Add((FortificationType.Sandbags, Half));
            types.Add((FortificationType.LowWire, default));
            types.Add((FortificationType.HighWire, default));
            types.Add((FortificationType.TrenchWall, default));
            types.Add((FortificationType.FireStep, default));
            types.Add((FortificationType.DuckBoards, default));
            types.Add((FortificationType.MakeshiftFloor, default));
            types.Add((FortificationType.Ladder, default));
            types.Add((FortificationType.CorrugatedRoof, default));
            types.Add((FortificationType.Dugout, default));
        }

        return types;
    }

    // Sandbags by the half: the left one, high on the left. Turned about it is the other way round.
    private static readonly Vector2 Half = new Vector2(-1f, 0f);

    // ---- Build menu ----
    // Too many buildables to keep hanging off number keys, so B opens a
    // list, whatever is in hand.
    // Static like PauseMenu.IsOpen, and for the same reason: movement,
    // looking, firing and slot switching all have to stand down while it is
    // up, and only the local player ever has a builder.
    // The Officer's fire support menu counts too (StrikeCaller).
    public static bool MenuOpen => buildMenuOpen || StrikeCaller.MenuOpen;

    private static bool buildMenuOpen;

    private PlayerItemSlots slots;

    // Class is the only gate — the menu opens whatever you are holding.
    private bool CanOpenBuildMenu()
    {
        return setup != null && PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier > 1f;
    }

    private void HandleBuildMenu()
    {
        bool wasOpen = buildMenuOpen;

        if (Keyboard.current.bKey.wasPressedThisFrame && (buildMenuOpen || CanOpenBuildMenu()))
        {
            buildMenuOpen = !buildMenuOpen;
        }

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            CloseMenuForEscape();
            wasOpen = buildMenuOpen;
        }

        if (buildMenuOpen && !CanOpenBuildMenu())
        {
            buildMenuOpen = false;
        }

        if (buildMenuOpen != wasOpen)
        {
            SetMenuCursor(buildMenuOpen);
        }
    }

    // Escape shuts this menu and nothing else, whichever script reads the key
    // first in that frame. True when it was open.
    public static bool CloseMenuForEscape()
    {
        if (!buildMenuOpen)
        {
            return EscapeTaken;
        }

        escapeFrame = Time.frameCount;
        CloseBuildMenu();
        return true;
    }

    public static bool EscapeTaken => escapeFrame == Time.frameCount;

    private static int escapeFrame = -1;

    // The grid is clicked, so the cursor has to come back while it is up.
    internal static void SetMenuCursor(bool open)
    {
        Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = open;
    }

    private void SelectBuildable(FortificationType type, Vector2 span)
    {
        StartGhost(type, span);
        buildMenuOpen = false;
        SetMenuCursor(false);
    }

    [Header("Build Menu")]
    public int buildMenuColumns = 5;
    public float buildMenuTileSize = 104f;

    private void DrawBuildMenu()
    {
        if (!buildMenuOpen || FortificationManager.Instance == null)
        {
            return;
        }

        List<(FortificationType type, Vector2 span)> types = GetPlaceableTypes();

        if (types.Count == 0)
        {
            return;
        }

        const float pad = 8f;
        const float headerHeight = 40f;
        float labelHeight = 20f;
        float cell = buildMenuTileSize;
        int columns = Mathf.Max(1, buildMenuColumns);
        int rows = Mathf.CeilToInt(types.Count / (float)columns);

        float width = columns * cell + pad * 2f;
        float height = headerHeight + rows * (cell + labelHeight) + pad * 2f;
        float x = (GuiScale.Width - width) * 0.5f;
        float y = (GuiScale.Height - height) * 0.5f;

        // Panel.
        GUI.color = new Color(0.06f, 0.05f, 0.04f, 0.88f);
        GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
        GUI.color = new Color(0.55f, 0.48f, 0.36f, 0.9f);
        DrawFrame(new Rect(x, y, width, height), 2f);
        GUI.color = Color.white;

        // Header: what you have, and what you are earning.
        int supplies = setup != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        float perMinute = FortificationManager.Instance.SuppliesPerMinute;

        GUIStyle headerStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label)
        {
            fontSize = 18,
            fontStyle = FontStyle.BoldAndItalic,
            alignment = TextAnchor.MiddleCenter
        });
        headerStyle.normal.textColor = new Color(0.95f, 0.92f, 0.82f);

        GUI.Label(new Rect(x, y + 8f, width, 26f),
            supplies + " Build Point(s)   +" + Mathf.RoundToInt(perMinute) + " per Minute", headerStyle);

        GUI.color = new Color(0.55f, 0.48f, 0.36f, 0.5f);
        GUI.DrawTexture(new Rect(x + pad, y + headerHeight - 2f, width - pad * 2f, 1f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        for (int i = 0; i < types.Count; i++)
        {
            int column = i % columns;
            int row = i / columns;

            Rect tile = new Rect(
                x + pad + column * cell,
                y + headerHeight + pad + row * (cell + labelHeight),
                cell - 4f,
                cell - 4f);

            DrawBuildTile(tile, types[i].type, types[i].span, supplies, labelHeight);
        }
    }

    private void DrawBuildTile(Rect tile, FortificationType type, Vector2 span, int supplies, float labelHeight)
    {
        int cost = FortificationManager.GetCost(type, span);
        bool affordable = supplies >= cost;
        bool hovered = tile.Contains(Event.current.mousePosition);

        // Tile background, brightened under the cursor.
        GUI.color = hovered
            ? new Color(0.28f, 0.25f, 0.19f, 1f)
            : new Color(0.16f, 0.15f, 0.12f, 1f);
        GUI.DrawTexture(tile, Texture2D.whiteTexture);

        GUI.color = new Color(0.45f, 0.4f, 0.3f, 0.8f);
        DrawFrame(tile, 1f);
        GUI.color = Color.white;

        // Rendered prop thumbnail; falls back to the name if it could not be
        // built (missing prefab and no primitive fallback).
        Texture icon = StructureIcons.Get(type, span);

        if (icon != null)
        {
            GUI.DrawTexture(new Rect(tile.x + 3f, tile.y + 3f, tile.width - 6f, tile.height - 6f),
                icon, ScaleMode.ScaleToFit);
        }

        GUIStyle nameStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 10,
            alignment = TextAnchor.LowerCenter,
            wordWrap = true
        };
        nameStyle.normal.textColor = new Color(0.92f, 0.9f, 0.82f, 0.95f);

        GUI.Label(new Rect(tile.x, tile.y + tile.height - 30f, tile.width, 28f),
            (FortificationManager.IsHalf(type, span) ? "Half " : "") + FortificationManager.GetDisplayName(type), nameStyle);

        GUIStyle costStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        costStyle.normal.textColor = affordable
            ? new Color(0.85f, 0.82f, 0.72f)
            : new Color(1f, 0.42f, 0.36f);

        GUI.Label(new Rect(tile.x, tile.y + tile.height + 1f, tile.width, labelHeight),
            cost + " BP", costStyle);

        // Invisible button over the whole tile so the art is the control.
        if (GUI.Button(tile, GUIContent.none, GUIStyle.none) && affordable)
        {
            SelectBuildable(type, span);
        }
    }

    private static void DrawFrame(Rect rect, float thickness)
    {
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, thickness, rect.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), Texture2D.whiteTexture);
    }

    private void Update()
    {
        StructureIcons.MakeNext();

        if (Keyboard.current == null)
        {
            return;
        }

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            CloseBuildMenu();
            ClearGhost();
            StopBuilding();
            return;
        }

        if (PauseMenu.IsOpen || ChatBox.BlocksInput)
        {
            StopBuilding();
            return;
        }

        HandleBuildMenu();

        // While the menu is up its number keys pick structures, so nothing
        // else should read input this frame.
        if (MenuOpen)
        {
            StopBuilding();
            return;
        }

        // Both hands are on the mask.
        if (GasMask.HandsBusy)
        {
            workLatched = false;
            deconstructTimer = 0f;
            deconstructTarget = null;
            StopBuilding();
            return;
        }

        HandlePlacementSelection();

        if (ghost != null)
        {
            // A raised ghost owns the Interact key; drop any build latch so
            // it does not resume once the ghost is cleared.
            workLatched = false;
            UpdateGhost();
        }
        else
        {
            HandleBuildInteraction();
            HandleDeconstruct();
        }
    }

    // Digging is universal (slot 3, the Shovel — see PlayerItemSlots): a
    // swing that lands on open ground calls this once with fill=false;
    // holding RMB calls it with fill=true. PlayerItemSlots keeps the second
    // between swings and scoops; the server does too and enforces every rule.
    // True when a scoop was asked for.
    private string digBlockedReason = "";
    private float digReasonTime = -999f;

    public bool TryDigScoop(bool fill)
    {
        if (TerrainDigManager.Instance == null || !TerrainDigManager.Instance.DiggingAvailable
            || playerCamera == null)
        {
            return false;
        }

        TerrainDigManager digManager = TerrainDigManager.Instance;

        if (!Physics.Raycast(playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f)),
            out RaycastHit hit, digManager.maxDigDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            SetDigBlockedReason("AIM AT NEARBY GROUND TO DIG");
            return false;
        }

        if (hit.collider.GetComponent<TerrainCollider>() == null)
        {
            SetDigBlockedReason("CAN ONLY DIG NATURAL GROUND");
            return false;
        }

        if (!digManager.MovesEarth(hit.point, fill))
        {
            SetDigBlockedReason(fill ? "NOTHING TO FILL IN HERE" : "AS DEEP AS IT GOES HERE");
            return false;
        }

        // Earth flies at once; the ground itself is the server's and follows.
        EarthSpray.ShowOwn(hit.point, fill);
        digManager.RequestDig(hit.point, fill);
        return true;
    }

    private void SetDigBlockedReason(string reason)
    {
        digBlockedReason = reason;
        digReasonTime = Time.time;
    }

    // Engineer: hold G near any friendly structure to tear it down (partial
    // supply refund handled server-side).
    private void HandleDeconstruct()
    {
        bool isEngineer = setup != null && PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier > 1f;

        if (!isEngineer || !GameSettings.Held(GameAction.Deconstruct) || FortificationManager.Instance == null)
        {
            deconstructTimer = 0f;
            deconstructTarget = null;
            return;
        }

        // Thrown boxes cannot be torn down (the server refuses).
        FortificationStructure target = FindTarget(structure => !FortificationManager.IsDeployableCrate(structure.type));

        if (target == null)
        {
            deconstructTimer = 0f;
            deconstructTarget = null;
            return;
        }

        if (target != deconstructTarget)
        {
            deconstructTarget = target;
            deconstructTimer = 0f;
        }

        deconstructTimer += Time.deltaTime;

        // Nobody pulls it down on anyone, himself neither (the server refuses).
        occupied = target.type == FortificationType.Dugout && target.complete && FortificationManager.AnyoneDownThere(target.transform.position, target.transform.eulerAngles.y);

        if (occupied)
        {
            deconstructTimer = 0.01f;
            return;
        }

        if (deconstructTimer >= deconstructHoldTime)
        {
            deconstructTimer = 0f;
            deconstructTarget = null;
            FortificationManager.Instance.RequestDeconstruct(target.id);
        }
    }

    // The friendly piece he looks at, else the nearest one: whatever stands
    // closer behind his back must not take its place.
    private FortificationStructure FindTarget(System.Predicate<FortificationStructure> wanted)
    {
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        Vector3 belt = transform.position + Vector3.up * FortificationManager.WorkHeight;
        Ray view = playerCamera != null ? new Ray(playerCamera.transform.position, playerCamera.transform.forward) : new Ray(belt, transform.forward);
        FortificationStructure looked = null, nearest = null;
        float lookedAt = float.MaxValue, nearestAt = float.MaxValue;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            // Off by more than any piece is long: nothing to measure.
            if (structure.team != myTeam || (structure.transform.position - belt).sqrMagnitude > 64f || !wanted(structure))
            {
                continue;
            }

            float distance = structure.DistanceTo(belt);

            if (distance > buildInteractRange)
            {
                continue;
            }

            if (structure.IsOn(view, out float along) && along < lookedAt)
            {
                lookedAt = along;
                looked = structure;
            }

            if (distance < nearestAt)
            {
                nearestAt = distance;
                nearest = structure;
            }
        }

        return looked != null ? looked : nearest;
    }

    // Structures are chosen from the B menu now; this only handles cancelling
    // a raised ghost, and taking back a blueprint that stands there.
    private void HandlePlacementSelection()
    {
        if (ghost == null)
        {
            HandleBlueprintRemoval();
            return;
        }

        if (!Keyboard.current.xKey.wasPressedThisFrame)
        {
            return;
        }

        cancelledAt = Time.time;

        // Of a roof first only its far end.
        if (roofBegun)
        {
            roofBegun = false;
        }
        else
        {
            ClearGhost();
        }
    }

    private float cancelledAt = -999f;
    private FortificationStructure removable;       // the blueprint he looks at and may take away

    // X at a blueprint he looks at takes it away at once, all its supplies back.
    // Engineers any of their side's, others what they put there themselves.
    private void HandleBlueprintRemoval()
    {
        removable = null;

        if (FortificationManager.Instance == null || playerCamera == null || StrikeCaller.MenuOpen)
        {
            return;
        }

        bool engineer = CanOpenBuildMenu();
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        var view = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        Vector3 belt = transform.position + Vector3.up * FortificationManager.WorkHeight;
        float nearest = float.MaxValue;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (!structure.complete && structure.team == myTeam && (engineer || structure.placedHere)
                && (structure.transform.position - belt).sqrMagnitude < 256f && structure.IsOn(view, out float along) && along < nearest
                && structure.DistanceTo(belt) <= FortificationManager.Instance.maxPlaceDistance)
            {
                nearest = along;
                removable = structure;
            }
        }

        // Not with the same press that put the last one of a line away.
        if (removable != null && Keyboard.current.xKey.wasPressedThisFrame && Time.time - cancelledAt > 0.4f)
        {
            FortificationManager.Instance.RequestDeconstruct(removable.id);
            removable = null;
        }
    }

    private void StartGhost(FortificationType type, Vector2 span)
    {
        ClearGhost();
        StopBuilding();

        ghostType = type;
        ghostSpan = span;
        wantsHalf = FortificationManager.IsHalf(type, span);
        roofBegun = false;
        removable = null;
        turnedByHand = false;
        placedAt = -1f;

        // A fire step's tread is to the man who puts it down.
        ghostYaw = Mathf.Round((transform.eulerAngles.y + (type == FortificationType.FireStep ? 180f : 0f)) / 5f) * 5f;
        MakeGhost();
    }

    private void MakeGhost()
    {
        if (ghost != null)
        {
            Destroy(ghost);
        }

        ghost = FortificationManager.BuildVisual(ghostType, transform.position, Quaternion.Euler(0f, ghostYaw, 0f), ghostSpan);
        ghost.name = "PlacementGhost";
        ghostHalf = ghostSpan.x;

        // Ghost is preview-only: transparent hologram, nothing collides.
        foreach (Collider collider in ghost.GetComponentsInChildren<Collider>(true))
        {
            Destroy(collider);
        }

        ghostParts = ghost.GetComponentsInChildren<Renderer>(true);
        ghostTinted = null;
    }

    [Header("Ghost Colors")]
    public Color ghostValidColor = new Color(0.4f, 0.9f, 1f, 0.2f);
    public Color ghostInvalidColor = new Color(1f, 0.25f, 0.2f, 0.28f);

    private bool wantsHalf;         // sandbags by the half, chosen in the menu
    private float ghostHalf;        // which half of the sandbags the blueprint shows, 0 the whole
    private Renderer[] ghostParts;
    private Material ghostTinted;

    // Red over an illegal spot before he ever presses the key.
    private void ApplyGhostTint(bool valid)
    {
        Material tint = FortificationManager.Hologram(valid ? ghostValidColor : ghostInvalidColor);

        if (tint == ghostTinted)
        {
            return;
        }

        ghostTinted = tint;

        foreach (Renderer part in ghostParts)
        {
            FortificationManager.Dress(part, tint);
        }
    }

    private void ClearGhost()
    {
        if (ghost != null)
        {
            Destroy(ghost);
            ghost = null;
        }
    }

    private void UpdateGhost()
    {
        // Rotate in 5-degree steps (yaw only): scroll wheel, or R /
        // Shift+R as a reliable fallback.
        if (Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;

            if (Mathf.Abs(scroll) > 0.01f)
            {
                TurnGhost(Mathf.Sign(scroll) * 5f);
            }
        }

        if (Keyboard.current.leftBracketKey.wasPressedThisFrame)
        {
            TurnGhost(-5f);
        }

        if (Keyboard.current.rightBracketKey.wasPressedThisFrame)
        {
            TurnGhost(5f);
        }

        // Kept down after placing: on with the work itself.
        if (placedAt >= 0f && !GameSettings.TapToBuild && GameSettings.Held(GameAction.Interact))
        {
            if (Time.time - placedAt > HoldToBuildSeconds)
            {
                ClearGhost();
                return;
            }
        }
        else
        {
            placedAt = -1f;
        }

        FortificationManager manager = FortificationManager.Instance;

        if (manager == null || playerCamera == null)
        {
            return;
        }

        var view = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        ghostReplaces = false;
        ghostStep = 0;
        bool aimed = FortificationManager.FirstSolid(view.origin, view.direction, manager.maxPlaceDistance + 4f, out RaycastHit hit);
        Vector3 at;

        // Floors and roofs lock on to their neighbours, so that a walkway or a
        // roofed stretch comes out flush.
        if (roofBegun)
        {
            at = RoofTo(aimed, hit, view, manager.maxPlaceDistance);
            aimed = true;
        }
        else if (ghostType == FortificationType.Dugout)
        {
            at = DugoutAt(aimed, hit, view);
        }
        else if (FortificationManager.KeepsPlacedHeight(ghostType)
            && SnapToNeighbour(view, aimed ? hit.distance + 1f : float.MaxValue, manager.maxPlaceDistance, out Vector3 beside, out float yaw)
            && (!FortificationManager.Stretches(ghostType) || manager.TryPlace(ghostType, beside, yaw, ghostSpan, transform.position, 0f, out _, out _)))
        {
            at = beside;
            ghostYaw = yaw;
            aimed = true;
        }
        else if (FortificationManager.Stretches(ghostType))
        {
            at = RoofFrom(aimed, hit, view);
        }
        else if (FortificationManager.ComesInHalves(ghostType) && MissingHalf(view, aimed ? hit.distance : float.MaxValue, aimed, hit, out Vector3 gap, out yaw, out ghostSpan))
        {
            at = gap;
            ghostYaw = yaw;
            aimed = true;
        }
        else if (aimed)
        {
            at = FootOf(hit);

            if (ghostType == FortificationType.FireStep && BackOnWall(at, out Vector3 before, out yaw)
                || ghostType == FortificationType.Ladder && LadderOnWall(hit.point, out before, out yaw)
                || ghostType == FortificationType.Sandbags && OnTopOfWall(hit.point, out before, out yaw)
                || ghostType == FortificationType.TrenchWall && OverOldWall(hit.point, false, out before, out yaw))
            {
                at = before;
                ghostYaw = yaw;
                ghostReplaces = ghostType == FortificationType.TrenchWall;
            }
            else if (ghostType == FortificationType.TrenchWall && OverOldWall(hit.point, true, out before, out yaw))
            {
                // On along the row from the last one, but not straight on at a bend.
                ghostReplaces = true;

                if (JoinTheLine(at, out Vector3 on) && Mathf.Abs(Mathf.DeltaAngle(ghostYaw * 2f, yaw * 2f)) < 10f)
                {
                    at = on;
                }
                else
                {
                    at = before;
                    ghostYaw = yaw;
                }
            }
            else if (FortificationManager.GoesInLine(ghostType) && JoinTheLine(at, out Vector3 next))
            {
                at = next;
            }
            else if (ghostType == FortificationType.TrenchWall)
            {
                // Its face where he points, the rest of it in the bank: a trench
                // keeps its width with a wall on either side.
                Vector3 back = Quaternion.Euler(0f, ghostYaw, 0f) * Vector3.forward;
                if (Vector3.Dot(back, at - transform.position) < 0f) back = -back;
                at = OnTheGround(at + back * FortificationManager.TrenchWallHalfThick);
            }
        }
        else
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            at = transform.position + forward.normalized * 3f;
        }

        if (FortificationManager.ComesInHalves(ghostType) && ghostSpan.x != ghostHalf)
        {
            MakeGhost();
        }

        // The server goes through the very same rules with the same point.
        ghostValid = manager.TryPlace(ghostType, at, ghostYaw, ghostSpan, transform.position, 0f, out Vector3 stands, out ghostInvalidReason,
            setup != null ? setup.AssignedTeam : Team.Neutral);
        ghost.transform.SetPositionAndRotation(stands, Quaternion.Euler(0f, ghostYaw, 0f));

        if (ghostType == FortificationType.Dugout && setup != null
            && FortificationStructure.All.Exists(s => s.type == FortificationType.Dugout && s.placedHere && s.team == setup.AssignedTeam))
        {
            ghostValid = false;
            ghostInvalidReason = "YOU ALREADY HAVE A DUGOUT (TEAR IT DOWN FIRST)";
        }

        if (FortificationManager.IsHalf(ghostType, ghostSpan))
        {
            FortificationManager.ShowHalf(ghost, FortificationManager.LookOf(stands, ghostYaw, ghostSpan));
        }

        if (FortificationManager.Stretches(ghostType))
        {
            FortificationManager.StretchVisual(ghost, ghostType, ghostSpan);
            RoofSupports.Refit(ghost);
        }

        // The first end of a roof: good if there is something to lay it on.
        if (ghostStep == 1)
        {
            ghostValid = roofStart.found;
            ghostInvalidReason = "AIM AT A TRENCH WALL OR SANDBAGS";
        }
        else if (!aimed)
        {
            ghostValid = false;
            ghostInvalidReason = "TOO FAR";
        }

        int supplies = setup != null ? manager.GetSupplies(setup.AssignedTeam) : int.MaxValue, cost = FortificationManager.GetCost(ghostType, ghostSpan);

        if (ghostValid && ghostStep != 1 && supplies < cost)
        {
            ghostValid = false;
            ghostInvalidReason = "NOT ENOUGH SUPPLIES (" + supplies + "/" + cost + ")";
        }

        ApplyGhostTint(ghostValid);

        // Confirm.
        if (ghostValid && GameSettings.Pressed(GameAction.Interact))
        {
            if (ghostStep == 1)
            {
                roofBegun = true;
                roofFrom = roofStart;
                return;
            }

            // It stays there to be seen till the server's own is up (the host has that at once).
            if (!manager.IsServerInitialized)
            {
                PlacedGhost.Leave(ghost, ghostType);
            }

            manager.RequestPlace(ghostType, at, ghostYaw, ghostSpan);
            roofBegun = false;

            // A line goes on: the next one is in hand at once. So does a roofed stretch.
            if (StaysInHand(ghostType))
            {
                placedAt = Time.time;
            }
            else
            {
                ClearGhost();
            }
        }
    }

    // A dugout: its door in the place of the trench wall he aims at, or in the bare side
    // of a trench, or on open ground. It always faces the same way, its door to the
    // enemy: the one piece nobody turns.
    private Vector3 DugoutAt(bool aimed, RaycastHit hit, Ray view)
    {
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        ghostYaw = FortificationManager.TryWayToEnemy(myTeam, out float toEnemy) ? Mathf.Repeat(toEnemy + 180f, 360f) : transform.eulerAngles.y;

        if (!aimed)
        {
            return view.GetPoint(4f);
        }

        Vector3 wanted = hit.point;

        if (TrenchWallAt(hit.point, 0.4f, structure => structure.team == myTeam || structure.type == FortificationType.OldTrenchWall, out WallSeen wall, false))
        {
            wanted = wall.foot;
        }

        // Not on every frame, and it does not jump about while he holds still.
        if (Time.time >= lookAgainAt || Time.time >= lookAgainAt - 0.3f && (wanted - lookedAt).sqrMagnitude > 0.01f)
        {
            lookAgainAt = Time.time + 0.4f;
            lookedAt = wanted;
            foundAt = FortificationManager.Instance.NearestDugout(wanted, ghostYaw, transform.position, myTeam);
        }

        ghostReplaces = wall.foot != Vector3.zero && FortificationManager.HorizontalDistance(foundAt, wall.foot) < 0.75f;
        return foundAt;
    }

    private Vector3 lookedAt, foundAt;
    private float lookAgainAt;

    private static bool StaysInHand(FortificationType type)
    {
        return FortificationManager.GoesInLine(type) || FortificationManager.Stretches(type);
    }

    // ---- Roofs: from here (F) to there (F) ----

    // What an end of a roof lies on: a spot along its middle, on top of it.
    private struct RoofEnd
    {
        public bool found;
        public Vector3 at, off;     // off: straight across it
        public bool door;           // on a dugout: over its door and nowhere else
    }

    private Vector2 ghostSpan;
    private int ghostStep;          // 1: the first end of a roof is being chosen, 2: the second
    private bool roofBegun;
    private RoofEnd roofStart, roofFrom;

    // The first end. Nothing is placed yet: a short piece shows where it will begin.
    private Vector3 RoofFrom(bool aimed, RaycastHit hit, Ray view)
    {
        ghostStep = 1;
        ghostSpan = new Vector2(BuildRules.RoofShortest, 0f);
        roofStart = aimed ? RoofEndAt(hit) : default;

        if (!roofStart.found)
        {
            Vector3 ahead = transform.forward;
            ghostYaw = Mathf.Round(transform.eulerAngles.y / 5f) * 5f;
            return RoofCorner(aimed ? hit.point : view.GetPoint(4f), ahead);
        }

        // Over to the side he looks to.
        Vector3 off = Vector3.Dot(roofStart.off, transform.position - roofStart.at) < 0f ? -roofStart.off : roofStart.off;

        if (Mathf.Abs(Vector3.Dot(transform.position - roofStart.at, off)) < 0.6f && Vector3.Dot(off, view.direction) < 0f)
        {
            off = -off;
        }

        ghostYaw = Quaternion.LookRotation(off).eulerAngles.y;
        return RoofCorner(roofStart.at - off * BuildRules.RoofRest, off);
    }

    // On to the second: the wall or the sandbags he aims at, else only as far as he looks.
    private Vector3 RoofTo(bool aimed, RaycastHit hit, Ray view, float reach)
    {
        ghostStep = 2;
        RoofEnd to = aimed ? RoofEndAt(hit) : default;
        Vector3 there = to.found ? to.at : aimed ? hit.point : view.GetPoint(reach), off = to.found ? to.off : roofFrom.off;

        Vector3 start = roofFrom.at;

        // Over to a dugout: along the wall he began on until it is opposite the door.
        if (to.door && Mathf.Abs(Vector3.Dot(roofFrom.off, off)) > 0.96f)
        {
            Vector3 along = Vector3.Cross(Vector3.up, off);
            start += along * Mathf.Clamp(Vector3.Dot(to.at - start, along), -2f, 2f);
        }

        BuildRules.RoofAcross(start.x, start.z, roofFrom.off.x, roofFrom.off.z, there.x, there.z, off.x, off.z,
            out float wayX, out float wayZ, out float x, out float z, out float length);
        var way = new Vector3(wayX, 0f, wayZ);
        ghostYaw = Quaternion.LookRotation(way).eulerAngles.y;

        // Too long shows a little longer than it may be, and in red.
        ghostSpan = new Vector2(to.found ? Mathf.Max(0.6f, Mathf.Min(length, BuildRules.RoofLongest + 0.6f)) : Mathf.Clamp(length, 0.6f, BuildRules.RoofLongest),
            to.found ? to.at.y - roofFrom.at.y : 0f);
        return RoofCorner(new Vector3(x, roofFrom.at.y, z), way);
    }

    // It is placed by its corner.
    private static Vector3 RoofCorner(Vector3 middle, Vector3 way)
    {
        way.y = 0f;
        Vector3 right = Vector3.Cross(Vector3.up, way.normalized);
        return middle - right * FortificationManager.ShapeOf(FortificationType.CorrugatedRoof).extents.x;
    }

    private RoofEnd RoofEndAt(RaycastHit hit)
    {
        WallSeen on;

        if (FortificationManager.TryTopOfDoor(hit.point, out Vector3 door, out Vector3 into))
        {
            return new RoofEnd { found = true, at = door, off = into, door = true };
        }

        // The map's own sandbags are scenery: by the thing itself.
        if (hit.collider.GetComponentInParent<FortificationStructure>() == null && hit.collider.GetComponentInParent<TrenchBoards>() == null
            && FortificationManager.HoldsARoof(hit.collider))
        {
            LODGroup group = hit.collider.GetComponentInParent<LODGroup>();
            Transform bags = group != null ? group.transform : hit.collider.transform;
            Bounds size = FortificationManager.SizeOf(bags);
            Quaternion turn = Quaternion.Euler(0f, bags.eulerAngles.y, 0f);
            bool lengthways = size.size.z > size.size.x;
            on = new WallSeen
            {
                foot = bags.position + turn * new Vector3(size.center.x, size.min.y, size.center.z), top = bags.position.y + size.max.y,
                along = turn * (lengthways ? Vector3.forward : Vector3.right), off = turn * (lengthways ? Vector3.right : Vector3.forward),
                halfLong = Mathf.Max(size.extents.x, size.extents.z)
            };
        }
        else if (!TrenchWallAt(hit.point, 0.3f, structure => structure.complete, out on, true, true))
        {
            return default;
        }

        Vector3 at = on.foot + on.along * Mathf.Clamp(Vector3.Dot(hit.point - on.foot, on.along), -on.halfLong, on.halfLong);
        at.y = on.top;

        // On top of whatever lies on it: more bags.
        if (FortificationManager.FirstSolid(at + Vector3.up * 1.6f, Vector3.down, 1.7f, out RaycastHit upper) && FortificationManager.HoldsARoof(upper.collider))
        {
            at.y = Mathf.Max(at.y, upper.point.y);
        }

        at.y -= 0.05f;
        return new RoofEnd { found = true, at = at, off = on.off };
    }

    private const float HoldToBuildSeconds = 0.35f;
    private float placedAt = -1f;
    private bool turnedByHand;
    private bool ghostReplaces;     // it goes in the place of old boards

    private void TurnGhost(float degrees)
    {
        ghostYaw = Mathf.Round((ghostYaw + degrees) / 5f) * 5f;
        turnedByHand = true;
    }

    // On the end of a piece of its kind, if he aims about where that would put
    // it. In a straight line with it until he turns the piece himself.
    private bool JoinTheLine(Vector3 aim, out Vector3 at)
    {
        Vector3 half = FortificationManager.HalfLine(ghostType);
        float own = half.magnitude * (wantsHalf ? 0.5f : 1f);
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        float nearest = float.MaxValue, turnTo = ghostYaw;
        at = aim;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            // Trench walls also go on from either side of a dugout's front, against the earth.
            bool beside = ghostType == FortificationType.TrenchWall && structure.type == FortificationType.Dugout;

            if (structure.type != ghostType && !beside || structure.team != myTeam
                || Mathf.Abs(structure.transform.position.y - aim.y) > 3f || (structure.transform.position - aim).sqrMagnitude > 64f)
            {
                continue;
            }

            float yaw = turnedByHand && !beside ? ghostYaw : structure.transform.eulerAngles.y;
            Vector3 way = Quaternion.Euler(0f, yaw, 0f) * half.normalized;

            for (int end = -1; end <= 1; end += 2)
            {
                // Of half a wall of sandbags only the end that was the whole one's.
                if (structure.span.x * end < 0f && FortificationManager.IsHalf(structure.type, structure.span))
                {
                    continue;
                }

                Vector3 joint = structure.transform.TransformPoint(beside ? half.normalized * (end * DugoutRules.FrontHalf) : FortificationManager.IsHalf(structure.type, structure.span) ? half * (end * 0.5f) : half * end);

                if (BuildRules.JoinEnd(aim.x, aim.z, joint.x, joint.z, way.x, way.z, own, out float x, out float z, out float off,
                        wantsHalf ? BuildRules.HalfSnap : BuildRules.SnapReach)
                    && off < nearest && !StandsAt(x, z, aim.y))
                {
                    nearest = off;
                    at = new Vector3(x, aim.y, z);
                    turnTo = yaw;

                    // Half a wall: its high end to what stands there.
                    if (wantsHalf)
                    {
                        ghostSpan = (x - joint.x) * way.x + (z - joint.z) * way.z > 0f ? Half : -Half;
                    }
                }
            }
        }

        if (nearest == float.MaxValue)
        {
            return false;
        }

        ghostYaw = turnTo;
        at = OnTheGround(at);
        return true;
    }

    // Sandbags of his side of which one half is gone: the blueprint is that half, where
    // it was, if he looks at the gap; or on top of the half that is left, as long as it.
    private bool MissingHalf(Ray view, float upTo, bool aimed, RaycastHit hit, out Vector3 at, out float yaw, out Vector2 span)
    {
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        float nearest = float.MaxValue;
        at = default;
        yaw = ghostYaw;
        span = wantsHalf ? Half : Vector2.zero;

        foreach (FortificationStructure left in FortificationStructure.All)
        {
            if (left.team != myTeam || !FortificationManager.IsHalf(left.type, left.span) || (left.transform.position - view.origin).sqrMagnitude > 100f)
            {
                continue;
            }

            float turned = left.transform.eulerAngles.y;
            Vector3 other = FortificationManager.OtherHalf(left.transform.position, turned, left.span);

            if (HalfAt(other))
            {
                continue;
            }

            // On the one that is left.
            if (aimed && hit.normal.y > 0.7f && hit.collider.GetComponentInParent<FortificationStructure>() == left)
            {
                nearest = 0f;
                at = left.transform.position + Vector3.up * (left.Shape.max.y - 0.02f);
                yaw = turned;
                span = left.span;
                continue;
            }

            // By the half it may be meant for right beside or behind: only on the spot itself.
            if (wantsHalf && aimed && Mathf.Abs(hit.point.y - other.y) < 0.4f)
            {
                Vector3 from = Quaternion.Euler(0f, -turned, 0f) * (hit.point - other);

                if (!BuildRules.InTheGap(from.x, from.z))
                {
                    continue;
                }
            }

            var wanted = new Vector2(-left.span.x, 0f);
            Bounds shape = FortificationManager.ShapeOf(left.type, wanted);
            shape.Expand(wantsHalf ? new Vector3(-0.3f, 0f, 0.1f) : new Vector3(-0.1f, 0.1f, 0.3f));
            Quaternion back = Quaternion.Euler(0f, -turned, 0f);
            var local = new Ray(back * (view.origin - other), back * view.direction);

            if (shape.IntersectRay(local, out float along) && along >= 0f && along < upTo + 0.3f && along < nearest)
            {
                nearest = along;
                at = other;
                yaw = turned;
                span = wanted;
            }
        }

        return nearest < float.MaxValue;
    }

    // Sandbags, half or whole, at this height already.
    private static bool HalfAt(Vector3 spot)
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (FortificationManager.ComesInHalves(structure.type) && Mathf.Abs(structure.transform.position.y - spot.y) < 0.6f
                && (new Vector2(structure.transform.position.x - spot.x, structure.transform.position.z - spot.z)).sqrMagnitude
                    < (structure.span.x == 0f ? 1.44f : BuildRules.HalfReach * BuildRules.HalfReach))
            {
                return true;
            }
        }

        return false;
    }

    // One of its kind is there already: the other end, or nowhere.
    private bool StandsAt(float x, float z, float height)
    {
        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            Vector3 there = structure.transform.position;

            if (structure.type == ghostType && Mathf.Abs(there.y - height) < 3f && (there.x - x) * (there.x - x) + (there.z - z) * (there.z - z) < 1f)
            {
                return true;
            }
        }

        return false;
    }

    // A trench wall, a player's or the map's old boards. foot: its middle; off: out
    // of it, to his side.
    private struct WallSeen
    {
        public Vector3 foot, along, off;
        public float halfLong, halfThick, top;
        public FortificationStructure built;
    }

    // The one he aims at, or in front of by no more than reach.
    private bool TrenchWallAt(Vector3 aim, float reach, System.Predicate<FortificationStructure> wanted, out WallSeen seen, bool scenery = true, bool bags = false)
    {
        WallSeen best = default;
        float nearest = float.MaxValue;

        void Look(Vector3 foot, float turned, Vector3 half, FortificationStructure built)
        {
            Quaternion turn = Quaternion.Euler(0f, turned, 0f), back = Quaternion.Inverse(turn);
            Vector3 local = back * (aim - foot), self = back * (transform.position - foot);

            // Its own middle a little too: two beside each other both end where he looks.
            float off = Mathf.Max(0f, Mathf.Abs(local.z) - half.z) + 0.01f * Mathf.Abs(local.x);

            if (off >= nearest || Mathf.Abs(local.y) > 4f || !BuildRules.BacksOn(local.x, local.z, half.x, half.z + reach))
            {
                return;
            }

            nearest = off;
            best = new WallSeen
            {
                foot = foot, along = turn * Vector3.right, off = turn * (self.z < 0f ? Vector3.back : Vector3.forward),
                halfLong = half.x, halfThick = half.z, top = foot.y + half.y * 2f, built = built
            };
        }

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if ((FortificationManager.IsTrenchWall(structure.type) || bags && structure.type == FortificationType.Sandbags) && (wanted == null || wanted(structure)) && (structure.transform.position - aim).sqrMagnitude < 25f)
            {
                Vector3 half = structure.Shape.extents;
                bool lengthways = half.z > half.x;
                Look(structure.transform.position, structure.transform.eulerAngles.y + (lengthways ? 90f : 0f), lengthways ? new Vector3(half.z, half.y, half.x) : half, structure);
            }
        }

        if (scenery && FortificationManager.OldBoardsAt(aim, out TrenchBoards boards, reach + 0.3f))
        {
            Look(boards.Foot, boards.Yaw, boards.Half, null);
        }

        seen = best;
        return nearest < float.MaxValue;
    }

    // A fire step: against the trench wall he aims at or in front of, as long as it is.
    private bool BackOnWall(Vector3 aim, out Vector3 at, out float yaw)
    {
        Bounds step = FortificationManager.ShapeOf(FortificationType.FireStep);
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        at = aim;
        yaw = ghostYaw;

        if (!TrenchWallAt(aim, step.size.z + 0.4f, structure => structure.team == myTeam, out WallSeen wall))
        {
            return false;
        }

        at = wall.foot + wall.off * (wall.halfThick - step.min.z);
        at.y = aim.y;
        yaw = Quaternion.LookRotation(wall.off).eulerAngles.y;
        at = OnTheGround(at);
        return true;
    }

    // Sandbags: on top of the trench wall he aims at, as long as it is.
    private bool OnTopOfWall(Vector3 aim, out Vector3 at, out float yaw)
    {
        at = aim;
        yaw = ghostYaw;

        if (!TrenchWallAt(aim, 0.1f, structure => structure.complete && structure.type == FortificationType.TrenchWall, out WallSeen wall, false))
        {
            return false;
        }

        at = new Vector3(wall.foot.x, wall.top, wall.foot.z);
        yaw = wall.built.transform.eulerAngles.y;

        // By the half: where he aims along the wall, or flush with its end close to that.
        if (wantsHalf)
        {
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
            float along = Vector3.Dot(aim - at, right);
            ghostSpan = along < 0f ? Half : -Half;
            at += right * (Mathf.Abs(along) > FortificationManager.HalfStep - BuildRules.HalfSnap ? ghostSpan.x * FortificationManager.HalfStep : along);
        }

        // Or on the ones that lie there.
        if (FortificationManager.FirstSolid(at + Vector3.up * 1.5f, Vector3.down, 1.8f, out RaycastHit upper))
        {
            at.y = upper.point.y;
        }

        return true;
    }

    // A ladder: square to the trench wall he aims at or stands before, between two
    // of its three posts. A fire step or anything else before the wall does not
    // come between: it stands on that.
    private bool LadderOnWall(Vector3 aim, out Vector3 at, out float yaw)
    {
        at = aim;
        yaw = ghostYaw;

        if (!TrenchWallAt(aim, FortificationManager.ShapeOf(FortificationType.FireStep).size.z + 0.5f, structure => structure.complete, out WallSeen wall))
        {
            return false;
        }

        float bay = wall.halfLong * 0.47f;
        Vector3 face = wall.foot + wall.along * (Vector3.Dot(aim - wall.foot, wall.along) < 0f ? -bay : bay) + wall.off * wall.halfThick;
        face.y = Mathf.Max(aim.y, transform.position.y + 0.3f);
        yaw = Quaternion.LookRotation(-wall.off).eulerAngles.y;
        at = LadderFoot(face, wall.off);
        return true;
    }

    // A new trench wall goes in the place of an old one of the map's: a hand before
    // its boards, the rest in the bank.
    private bool OverOldWall(Vector3 aim, bool scenery, out Vector3 at, out float yaw)
    {
        const float before = 0.05f;
        at = aim;
        yaw = ghostYaw;

        if (!TrenchWallAt(aim, 0.5f, structure => structure.type == FortificationType.OldTrenchWall, out WallSeen wall) || scenery != (wall.built == null))
        {
            return false;
        }

        at = wall.foot - wall.off * (FortificationManager.TrenchWallHalfThick - wall.halfThick - before);
        yaw = Quaternion.LookRotation(wall.off).eulerAngles.y;

        if (scenery)
        {
            // Anywhere along them, but not out past the end of the row.
            at += wall.along * Vector3.Dot(aim - at, wall.along);
            Vector3 end = wall.along * (FortificationManager.TrenchWallHalfLength - 0.1f);

            for (int i = 0; i < 14; i++)
            {
                bool one = BoardsAlong(at + end, yaw), other = BoardsAlong(at - end, yaw);
                if (one == other) break;
                at += wall.along * (one ? 0.1f : -0.1f);
            }
        }

        at.y = aim.y;
        at = OnTheGround(at);
        return true;
    }

    private static bool BoardsAlong(Vector3 spot, float yaw)
    {
        spot.y += 1f;
        return FortificationManager.OldBoardsAt(spot, out TrenchBoards boards, 0.15f) && Mathf.Abs(Mathf.DeltaAngle(boards.Yaw * 2f, yaw * 2f)) < 10f;
    }

    // Down (or up) to what is under it there. A trench wall stands in the ground
    // whatever lies on it.
    private Vector3 OnTheGround(Vector3 at)
    {
        Terrain terrain = Terrain.activeTerrain;
        float ground = terrain != null ? terrain.SampleHeight(at) + terrain.transform.position.y : at.y;

        if (FortificationManager.LockedToDigLimit(ghostType)
            || !FortificationManager.FirstSolid(new Vector3(at.x, Mathf.Max(at.y, ground) + 0.6f, at.z), Vector3.down, 4f, out RaycastHit under,
                FortificationManager.RunsInto(ghostType)))
        {
            return new Vector3(at.x, ground, at.z);
        }

        return under.point;
    }

    // Where a piece goes that is aimed at this: there, if it is level; on top of
    // a structure whose side is looked at; at the foot of any other wall. A
    // ladder turns to what it is put against and leans on it.
    private Vector3 FootOf(RaycastHit hit)
    {
        if (hit.normal.y > 0.7f || FortificationManager.KeepsPlacedHeight(ghostType))
        {
            return hit.point;
        }

        Vector3 off = hit.normal;
        off.y = 0f;
        off = off.sqrMagnitude > 0.001f ? off.normalized : -transform.forward;

        if (ghostType == FortificationType.Ladder)
        {
            ghostYaw = Quaternion.LookRotation(-off).eulerAngles.y;
            return LadderFoot(hit.point, off);
        }

        // A steep bank: there, and TryPlace says no if it is too steep.
        if (hit.collider is TerrainCollider)
        {
            return hit.point;
        }

        FortificationStructure side = hit.collider.GetComponentInParent<FortificationStructure>();

        if (side != null)
        {
            float top = side.transform.position.y + side.Shape.max.y;
            Vector3 over = hit.point - off * Mathf.Min(0.15f, Mathf.Min(side.Shape.extents.x, side.Shape.extents.z));
            over.y = top + 0.1f;
            return FortificationManager.FirstSolid(over, Vector3.down, 1f, out RaycastHit upper) ? upper.point : hit.point;
        }

        float thick = FortificationManager.ShapeOf(ghostType).extents.z;
        return FortificationManager.FirstSolid(hit.point + off * (thick + 0.05f) + Vector3.up * 0.1f, Vector3.down, 10f, out RaycastHit foot) ? foot.point : hit.point;
    }

    // Down to the foot of the wall or bank, and out from it as far as the lean
    // needs for the top to rest on its edge.
    private static Vector3 LadderFoot(Vector3 wall, Vector3 off)
    {
        Vector3 foot = wall + off * 0.1f;

        for (int i = 0; i < 16 && FortificationManager.FirstSolid(foot + Vector3.up * 0.4f, Vector3.down, 10f, out RaycastHit ground); i++)
        {
            foot = ground.point;

            // Still on the slope of a bank: on down it.
            if (ground.normal.y > 0.85f)
            {
                break;
            }

            foot += off * 0.15f;
        }

        float lean = Mathf.Tan(FortificationManager.LadderLean * Mathf.Deg2Rad), needed = 0f;
        float length = FortificationManager.ShapeOf(FortificationType.Ladder).max.y;

        for (float up = 0.3f; up < length; up += 0.2f)
        {
            // How far the wall is at that height, from a metre out.
            if (FortificationManager.FirstSolid(foot + off + Vector3.up * up, -off, 2f, out RaycastHit there))
            {
                needed = Mathf.Max(needed, up * lean - (there.distance - 1f) + 0.06f);
            }
        }

        foot += off * Mathf.Clamp(needed, 0f, 1f);
        return FortificationManager.FirstSolid(foot + Vector3.up * 0.5f, Vector3.down, 3f, out RaycastHit floor) ? floor.point : foot;
    }

    // The place beside the piece of the same kind he looks at or just past the
    // edge of, on the side he looks at: same height, same angle, edge to edge.
    // Judged where his view passes the height of that piece, so a roof can be
    // carried on into thin air.
    private bool SnapToNeighbour(Ray view, float solidAt, float reach, out Vector3 beside, out float yaw)
    {
        Team myTeam = setup != null ? setup.AssignedTeam : Team.Neutral;
        float nearest = BuildRules.SnapReach;
        beside = Vector3.zero;
        yaw = 0f;
        bool found = false;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.type != ghostType || structure.team != myTeam || (structure.transform.position - transform.position).sqrMagnitude > 144f)
            {
                continue;
            }

            // Beside a roof goes one that is just as long.
            Bounds shape = structure.Shape;
            Transform anchor = structure.transform;
            float height = anchor.position.y + shape.center.y - view.origin.y;
            float along = Mathf.Abs(view.direction.y) > 0.02f ? height / view.direction.y : -1f;

            if (along <= 0f || along > solidAt || along > reach + 3f)
            {
                // Level with it, or seen against something nearer.
                if (!structure.IsOn(view, out along) || along > solidAt)
                {
                    continue;
                }
            }

            Vector3 at = anchor.InverseTransformPoint(view.GetPoint(along));
            float away = BuildRules.DistanceToBox(at.x, 0f, at.z, shape.min.x, 0f, shape.min.z, shape.max.x, 0f, shape.max.z);

            if (away >= nearest)
            {
                continue;
            }

            BuildRules.Snap(at.x, at.z, shape.min.x, shape.max.x, shape.min.z, shape.max.z,
                ghostType == FortificationType.CorrugatedRoof ? BuildRules.SheetOverlap : 0f, out float x, out float z);
            nearest = away;
            beside = anchor.TransformPoint(new Vector3(x, 0f, z));
            ghostSpan = structure.span;
            yaw = anchor.eulerAngles.y;
            found = true;
        }

        return found;
    }

    // ---- Shovel work: build blueprints, repair damaged structures ----

    // A blueprint in his hands has the Interact key before anything else.
    public bool Placing => ghost != null;

    private void HandleBuildInteraction()
    {
        // An elite's box has it before work does, and a mate who has something for him: one
        // press, one thing.
        if (setup != null && (setup.AtEliteCrate || setup.CanTakeNow || MortarHelper.AtOne || MortarCrew.Local != null && MortarCrew.Local.AtOwn))
        {
            workLatched = false;
            nearestWorkable = null;
            structureScanTimer = 0f;
            StopBuilding();
            return;
        }

        structureScanTimer -= Time.deltaTime;

        if (structureScanTimer <= 0f)
        {
            structureScanTimer = 0.25f;
            nearestWorkable = FindTarget(structure => !structure.complete || structure.health < structure.maxHealth - 1f);
        }

        bool interactActive;

        if (GameSettings.TapToBuild)
        {
            // Tap Interact to latch build/repair; tap again (or walk away /
            // finish the structure) to stop.
            if (nearestWorkable == null)
            {
                workLatched = false;
            }
            else if (GameSettings.Pressed(GameAction.Interact))
            {
                workLatched = !workLatched;
            }

            interactActive = workLatched;
        }
        else
        {
            workLatched = false;
            interactActive = GameSettings.Held(GameAction.Interact);
        }

        bool wantsToWork = interactActive && nearestWorkable != null;
        int targetId = wantsToWork ? nearestWorkable.id : -1;

        // Rhythmic work sound while actually building or repairing. Local
        // only — it is feedback for the person swinging, not a world event.
        if (wantsToWork)
        {
            workSoundTimer -= Time.deltaTime;

            if (workSoundTimer <= 0f)
            {
                workSoundTimer = HeldActionRules.WorkBeatSeconds;
                ProceduralAudio.PlayAt(ProceduralAudio.BuildTick, nearestWorkable.transform.position, 0.5f);
            }
        }
        else
        {
            workSoundTimer = 0f;
        }

        // Said again now and then: the server lets go of him when he was a step
        // too far off for a moment.
        if (targetId != buildingStructureId || (targetId != -1 && Time.time >= sayBuildingAt))
        {
            buildingStructureId = targetId;
            sayBuildingAt = Time.time + 1f;
            ShowWork(targetId != -1);

            if (FortificationManager.Instance != null)
            {
                FortificationManager.Instance.SetBuilding(buildingStructureId);
            }
        }
    }

    // "HOLD F TO BUILD " / "TAP F TO BUILD ", using the current Interact
    // bind and the tap-vs-hold gameplay setting.
    private static string BuildPromptPrefix(string verb)
    {
        string key = GameSettings.DisplayName(GameAction.Interact);
        return (GameSettings.TapToBuild ? "TAP " : "HOLD ") + key + " TO " + verb + " ";
    }

    private void StopBuilding()
    {
        if (buildingStructureId != -1)
        {
            buildingStructureId = -1;
            ShowWork(false);

            if (FortificationManager.Instance != null)
            {
                FortificationManager.Instance.SetBuilding(-1);
            }
        }
    }

    private bool showsWork;
    private FirstPersonView view;

    // His hand at it, in his own view and for everyone else.
    private void ShowWork(bool works)
    {
        if (works == showsWork || setup == null)
        {
            return;
        }

        showsWork = works;
        HeldAction task = works ? HeldAction.Build : HeldAction.None;
        view = view != null ? view : GetComponentInChildren<FirstPersonView>();

        if (view != null)
        {
            view.PlayHands(task);
        }

        setup.ShowHands(task);
        SoldierTracks.NoteHands(setup, task);
    }

    // ---- HUD ----

    private void OnGUI()
    {
        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        GuiScale.Begin();

        if (FortificationManager.Instance == null)
        {
            GUIStyle warning = new GUIStyle(GUI.skin.label)
            {
                fontSize = 14,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerCenter
            };
            warning.normal.textColor = Color.red;
            GUI.Label(new Rect(0f, GuiScale.Height - 90f, GuiScale.Width, 24f),
                "FORTIFICATION MANAGER MISSING — add the FortificationManager component to the ClassSpawnManager object",
                warning);
            return;
        }

        DrawPlacementHud();
        DrawWorkableBar();
        DrawDeconstructBar();
        DrawRemovable();
    }

    private void DrawRemovable()
    {
        if (removable == null || ghost != null || MenuOpen)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter };
        style.normal.textColor = new Color(1f, 1f, 1f, 0.8f);
        GUI.Label(new Rect(0f, GuiScale.Height * 0.62f + 18f, GuiScale.Width, 18f),
            "X = REMOVE THIS BLUEPRINT (" + FortificationManager.GetCost(removable.type, removable.span) + " supplies back)", style);
    }

    private void DrawDeconstructBar()
    {
        if (deconstructTarget == null || deconstructTimer <= 0f)
        {
            return;
        }

        float barWidth = 220f;
        float barHeight = 10f;
        float x = (GuiScale.Width - barWidth) * 0.5f;
        float y = GuiScale.Height * 0.68f;

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = new Color(1f, 0.6f, 0.4f);

        GUI.Label(new Rect(0f, y - 20f, GuiScale.Width, 18f),
            occupied ? "SOMEBODY IS STILL DOWN THERE" : "DECONSTRUCTING " + deconstructTarget.displayName.ToUpper(), labelStyle);

        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, barWidth + 4f, barHeight + 4f), Texture2D.whiteTexture);
        GUI.color = new Color(1f, 0.55f, 0.3f, 0.9f);
        GUI.DrawTexture(new Rect(x, y, barWidth * Mathf.Clamp01(deconstructTimer / deconstructHoldTime), barHeight), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawPlacementHud()
    {
        DrawBuildMenu();
        DrawDigHint();

        List<(FortificationType type, Vector2 span)> types = GetPlaceableTypes();

        if (types.Count == 0)
        {
            return;
        }

        GUIStyle style = hintStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.LowerLeft };
        style.normal.textColor = new Color(1f, 1f, 1f, 0.75f);

        int supplies = setup != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        string text = "SUPPLIES: " + supplies + "    [B] BUILD MENU";

        if (ghost != null)
        {
            style.normal.textColor = ghostValid ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.45f, 0.35f);
            text = ghostValid
                ? GameSettings.DisplayName(GameAction.Interact) + (ghostStep == 1 ? " = START THE ROOF HERE, THEN AIM AT THE OTHER SIDE"
                    : (ghostReplaces ? ghostType == FortificationType.Dugout ? " = REPLACE THE WALL WITH A " : " = REPLACE THE OLD WALL WITH " : FortificationManager.IsHalf(ghostType, ghostSpan) ? " = PLACE HALF THE " : " = PLACE ") + FortificationManager.GetDisplayName(ghostType).ToUpper()
                    + (FortificationManager.Stretches(ghostType) && ghostSpan.x > 0f ? " " + ghostSpan.x.ToString("0.0") + " M" : "")
                    + " (" + FortificationManager.GetCost(ghostType, ghostSpan) + " supplies)" + (FortificationManager.Stretches(ghostType) || ghostType == FortificationType.Dugout ? "" : "   scroll or [ ] = rotate (5°)"))
                    + "   X = " + (roofBegun ? "other start" : StaysInHand(ghostType) ? "done" : "cancel")
                : ghostInvalidReason + "   X = " + (roofBegun ? "other start" : StaysInHand(ghostType) ? "done" : "cancel");
        }

        // Just above the health panel (PlayerNetworkHealth.DrawHealthBar).
        float bottom = GuiScale.Height - PlayerNetworkHealth.HealthPanelTop - 6f;
        GUI.Label(new Rect(28f, bottom - 22f, GuiScale.Width - 56f, 22f), text, style);
    }

    private static GUIStyle hintStyle;
    private Eased workShown;

    // Red hint when the player is trying to dig but the dig is blocked.
    private void DrawDigHint()
    {
        if (string.IsNullOrEmpty(digBlockedReason) || Time.time - digReasonTime > 1.2f)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        style.normal.textColor = new Color(1f, 0.45f, 0.35f);

        GUI.Label(new Rect(0f, GuiScale.Height * 0.6f, GuiScale.Width, 20f), digBlockedReason, style);
    }

    // Work on it stands still while the objective is not theirs, while they cannot pay for
    // its repair, and at the very end while somebody stands where its room will be.
    private static string WhyDugoutWaits(FortificationStructure dugout)
    {
        if (dugout.type != FortificationType.Dugout)
        {
            return "";
        }

        ObjectiveCaptureZone point = FortificationManager.PointOf(dugout.transform.position, dugout.transform.eulerAngles.y);
        return point == null || point.controllingTeam != dugout.team ? "   THE OBJECTIVE MUST BE YOURS"
            : dugout.BlownUp ? WhatRepairTakes(dugout)
            : dugout.progress >= 0.985f ? "   NOBODY MAY STAND WHERE THE STAIRS WILL BE" : "";
    }

    // Paid by whoever begins (nothing is done yet then), out of the side's supplies.
    private static string WhatRepairTakes(FortificationStructure dugout)
    {
        int there = FortificationManager.Instance != null ? FortificationManager.Instance.GetSupplies(dugout.team) : 0;
        return dugout.health > 0f ? "" : there < DugoutRules.Cost ? "   NOT ENOUGH SUPPLIES (" + there + "/" + DugoutRules.Cost + ")" : "   COSTS " + DugoutRules.Cost + " SUPPLIES";
    }

    // Progress/health bar for the nearest structure needing work, with the
    // 25/50/75 checkpoint ticks.
    private void DrawWorkableBar()
    {
        if (ghost != null || nearestWorkable == null)
        {
            return;
        }

        float barWidth = 260f;
        float barHeight = 14f;
        float x = (GuiScale.Width - barWidth) * 0.5f;
        float y = GuiScale.Height * 0.62f;

        string label;
        float fill;
        Color fillColor;

        if (!nearestWorkable.complete)
        {
            fill = workShown.Step(nearestWorkable.progress, Time.unscaledTime, 0.3f, nearestWorkable.id);
            fillColor = new Color(0.4f, 0.75f, 1f, 0.9f);
            label = (buildingStructureId == nearestWorkable.id ? "BUILDING " : BuildPromptPrefix("BUILD"))
                + nearestWorkable.displayName.ToUpper() + "  " + Mathf.RoundToInt(fill * 100f) + "%" + WhyDugoutWaits(nearestWorkable);
        }
        else
        {
            fill = nearestWorkable.maxHealth <= 0f ? 0f : nearestWorkable.health / nearestWorkable.maxHealth;
            fillColor = new Color(1f, 0.75f, 0.3f, 0.9f);
            label = (buildingStructureId == nearestWorkable.id ? "REPAIRING " : BuildPromptPrefix("REPAIR"))
                + nearestWorkable.displayName.ToUpper() + "  " + Mathf.RoundToInt(fill * 100f) + "%" + WhyDugoutWaits(nearestWorkable);
        }

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 13,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(0f, y - 22f, GuiScale.Width, 20f), label, labelStyle);

        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, barWidth + 4f, barHeight + 4f), Texture2D.whiteTexture);

        GUI.color = fillColor;
        GUI.DrawTexture(new Rect(x, y, barWidth * Mathf.Clamp01(fill), barHeight), Texture2D.whiteTexture);

        // Checkpoint ticks at 25/50/75. While building, a passed checkpoint
        // is banked — progress can never fall back below it — so reached
        // ticks are drawn bright and unreached ones stay dark.
        for (int i = 1; i <= 3; i++)
        {
            bool banked = !nearestWorkable.complete && fill >= i * 0.25f;

            GUI.color = banked
                ? new Color(1f, 1f, 1f, 0.95f)
                : new Color(0f, 0f, 0f, 0.8f);

            float tickWidth = banked ? 3f : 2f;
            GUI.DrawTexture(new Rect(x + barWidth * 0.25f * i - tickWidth * 0.5f, y, tickWidth, barHeight),
                Texture2D.whiteTexture);
        }

        GUI.color = Color.white;
    }
}
