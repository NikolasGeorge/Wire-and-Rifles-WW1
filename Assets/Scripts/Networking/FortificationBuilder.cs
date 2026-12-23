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
    private List<FortificationType> GetPlaceableTypes()
    {
        List<FortificationType> types = new List<FortificationType>();

        if (setup == null)
        {
            return types;
        }

        // Crates are no longer placed via ghost — Support/Medic THROW them
        // from their gadget slot instead.
        if (PlayerClasses.Get(setup.AssignedClass).buildDigMultiplier > 1f)
        {
            types.Add(FortificationType.Sandbags);
            types.Add(FortificationType.LowWire);
            types.Add(FortificationType.HighWire);
            types.Add(FortificationType.TrenchWall);
            types.Add(FortificationType.DuckBoards);
            types.Add(FortificationType.MakeshiftFloor);
            types.Add(FortificationType.Ladder);
            types.Add(FortificationType.CorrugatedRoof);
        }

        return types;
    }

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

    private void SelectBuildable(FortificationType type)
    {
        StartGhost(type);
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

        List<FortificationType> types = GetPlaceableTypes();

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

            DrawBuildTile(tile, types[i], supplies, labelHeight);
        }
    }

    private void DrawBuildTile(Rect tile, FortificationType type, int supplies, float labelHeight)
    {
        int cost = FortificationManager.GetCost(type);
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
        Texture icon = StructureIcons.Get(type);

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
            FortificationManager.GetDisplayName(type), nameStyle);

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
            SelectBuildable(type);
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
    // a raised ghost.
    private void HandlePlacementSelection()
    {
        if (ghost != null && Keyboard.current.xKey.wasPressedThisFrame)
        {
            ClearGhost();
        }
    }

    private void StartGhost(FortificationType type)
    {
        ClearGhost();
        StopBuilding();

        ghostType = type;
        ghostYaw = transform.eulerAngles.y;
        ghost = FortificationManager.BuildVisual(type, transform.position, Quaternion.Euler(0f, ghostYaw, 0f));
        ghost.name = "PlacementGhost";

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
                ghostYaw += Mathf.Sign(scroll) * 5f;
            }
        }

        if (Keyboard.current.leftBracketKey.wasPressedThisFrame)
        {
            ghostYaw -= 5f;
        }

        if (Keyboard.current.rightBracketKey.wasPressedThisFrame)
        {
            ghostYaw += 5f;
        }

        ghostYaw = Mathf.Round(ghostYaw / 5f) * 5f;

        FortificationManager manager = FortificationManager.Instance;

        if (manager == null || playerCamera == null)
        {
            return;
        }

        var view = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        bool aimed = FortificationManager.FirstSolid(view.origin, view.direction, manager.maxPlaceDistance + 4f, out RaycastHit hit);
        Vector3 at;

        // Floors and roofs lock on to their neighbours, so that a walkway or a
        // roofed stretch comes out flush.
        if (FortificationManager.KeepsPlacedHeight(ghostType)
            && SnapToNeighbour(view, aimed ? hit.distance + 1f : float.MaxValue, manager.maxPlaceDistance, out Vector3 beside, out float yaw))
        {
            at = beside;
            ghostYaw = yaw;
            aimed = true;
        }
        else if (aimed)
        {
            at = FootOf(hit);
        }
        else
        {
            Vector3 forward = transform.forward;
            forward.y = 0f;
            at = transform.position + forward.normalized * 3f;
        }

        // The server goes through the very same rules with the same point.
        ghostValid = manager.TryPlace(ghostType, at, ghostYaw, transform.position, 0f, out Vector3 stands, out ghostInvalidReason);
        ghost.transform.SetPositionAndRotation(stands, Quaternion.Euler(0f, ghostYaw, 0f));

        if (!aimed)
        {
            ghostValid = false;
            ghostInvalidReason = "TOO FAR";
        }

        int supplies = setup != null ? manager.GetSupplies(setup.AssignedTeam) : int.MaxValue, cost = FortificationManager.GetCost(ghostType);

        if (ghostValid && supplies < cost)
        {
            ghostValid = false;
            ghostInvalidReason = "NOT ENOUGH SUPPLIES (" + supplies + "/" + cost + ")";
        }

        ApplyGhostTint(ghostValid);

        // Confirm.
        if (ghostValid && GameSettings.Pressed(GameAction.Interact))
        {
            manager.RequestPlace(ghostType, at, ghostYaw);
            ClearGhost();
        }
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
        Bounds shape = FortificationManager.ShapeOf(ghostType);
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
            yaw = anchor.eulerAngles.y;
            found = true;
        }

        return found;
    }

    // ---- Shovel work: build blueprints, repair damaged structures ----

    private void HandleBuildInteraction()
    {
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
                workSoundTimer = 0.55f;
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

            if (FortificationManager.Instance != null)
            {
                FortificationManager.Instance.SetBuilding(-1);
            }
        }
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
            "DECONSTRUCTING " + deconstructTarget.displayName.ToUpper(), labelStyle);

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

        List<FortificationType> types = GetPlaceableTypes();

        if (types.Count == 0)
        {
            return;
        }

        GUIStyle style = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            alignment = TextAnchor.LowerLeft
        };
        style.normal.textColor = new Color(1f, 1f, 1f, 0.75f);

        int supplies = setup != null ? FortificationManager.Instance.GetSupplies(setup.AssignedTeam) : 0;
        string text = "SUPPLIES: " + supplies + "    [B] BUILD MENU";

        if (ghost != null)
        {
            style.normal.textColor = ghostValid ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.45f, 0.35f);
            text = ghostValid
                ? GameSettings.DisplayName(GameAction.Interact) + " = PLACE " + FortificationManager.GetDisplayName(ghostType).ToUpper()
                    + " (" + FortificationManager.GetCost(ghostType) + " supplies)   scroll or [ ] = rotate (5°)   X = cancel"
                : ghostInvalidReason + "   X = cancel";
        }

        // Just above the health panel (PlayerNetworkHealth.DrawHealthBar).
        float bottom = GuiScale.Height - PlayerNetworkHealth.HealthPanelTop - 6f;
        GUI.Label(new Rect(28f, bottom - 22f, GuiScale.Width - 56f, 22f), text, style);
    }

    // Red hint when the player is trying to dig but the dig is blocked.
    private void DrawDigHint()
    {
        if (string.IsNullOrEmpty(digBlockedReason) || Time.time - digReasonTime > 0.25f)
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
            fill = nearestWorkable.progress;
            fillColor = new Color(0.4f, 0.75f, 1f, 0.9f);
            label = (buildingStructureId == nearestWorkable.id ? "BUILDING " : BuildPromptPrefix("BUILD"))
                + nearestWorkable.displayName.ToUpper() + "  " + Mathf.RoundToInt(fill * 100f) + "%";
        }
        else
        {
            fill = nearestWorkable.maxHealth <= 0f ? 0f : nearestWorkable.health / nearestWorkable.maxHealth;
            fillColor = new Color(1f, 0.75f, 0.3f, 0.9f);
            label = (buildingStructureId == nearestWorkable.id ? "REPAIRING " : BuildPromptPrefix("REPAIR"))
                + nearestWorkable.displayName.ToUpper() + "  " + Mathf.RoundToInt(fill * 100f) + "%";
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
