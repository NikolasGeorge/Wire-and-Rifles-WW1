using System.Collections.Generic;
using FishNet.Object;
using UnityEngine;
using UnityEngine.InputSystem;

// Owner-side item slots for a uniform FPS feel:
//   1 — primary weapon (rifle)
//   2 — grenade (LMB throws)
//   3 — Shovel (or the Engineer's Pickaxe, setup.AssignedDigTool): universal
//       melee/dig tool, EVERY class gets one regardless of loadout. LMB
//       swings (melee hit + digs if it lands on open ground); RMB holds to
//       fill dirt back in.
//   4 — class equipment (setup.AssignedEquipment1): Medic's Medical Kit,
//       Support's Ammo Crate, Engineer's Toolbox...
//   5 — second equipment (setup.AssignedEquipment2). Nobody has a third (the user's
//       rule): everything there is competes for these two (LoadoutData.GetEquipmentPool).
// Bandages, the ammo pouch and the grenade satchel: LMB on yourself, RMB on the
// teammate you look at (HandleFieldKit). What teammates take from him by
// themselves: PlayerNetworkSetup.Share.cs.
// Switching takes a short raise time during which nothing can be used. The
// rifle only fires, aims, and reloads while slot 1 is active; other slots
// show a simple held placeholder in hand.
public class PlayerItemSlots : MonoBehaviour
{
    public float switchTime = 0.35f;

    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private BoltActionRifle rifle;
    private FortificationBuilder builder;
    private Camera playerCamera;

    private int activeSlot = 1;
    private float switchRemaining;
    private GameObject heldPlaceholder;

    public int ActiveSlot => activeSlot;
    public bool RifleActive => activeSlot == 1 && switchRemaining <= 0f;
    public bool IsCooking => cooking;

    // The model in hand for slots 2-5 (first person) and its WorldItem id.
    public GameObject HeldItem => heldPlaceholder;
    public string HeldItemId { get; private set; }

    // Binoculars in hand and ready to look through (BinocularView).
    private BinocularView binoculars;
    public bool BinocularsReady => BinocularsInHand && switchRemaining <= 0f && (health == null || health.State == PlayerLifeState.Alive);
    public bool PeriscopeReady => EquipmentInHand == EquipmentType.Periscope && switchRemaining <= 0f && (health == null || health.State == PlayerLifeState.Alive);
    public bool BinocularsRaised => binoculars != null && binoculars.Raised;
    private bool BinocularsInHand => EquipmentInHand == EquipmentType.Binoculars;

    // The equipment in hand (slots 4 and 5), or null.
    private EquipmentType? EquipmentInHand => activeSlot >= 4 && setup != null ? EquipmentIn(activeSlot) : (EquipmentType?)null;
    private bool FieldKitInHand => EquipmentInHand == EquipmentType.Bandages || EquipmentInHand == EquipmentType.AmmoPouch
        || EquipmentInHand == EquipmentType.Morphine || EquipmentInHand == EquipmentType.GrenadeSatchel;

    public bool Cooking => cooking;
    public bool HasOut(EquipmentType equipment) => EquipmentInHand == equipment;

    // Puts a piece of equipment in his hands. False if he has none, or a pin
    // is out.
    public bool TakeOut(EquipmentType equipment)
    {
        if (setup == null || cooking || !setup.Carries(equipment))
        {
            return false;
        }

        SwitchToEquipment(EquipmentIn(4) == equipment ? 4 : 5);
        return true;
    }

    public void BackToGun() => SwitchTo(1);

    // The grenade in hand (slot 2, or 4 and 5 for an Assault with more of them), or null.
    private GrenadeType? GrenadeInHand => setup != null ? setup.GrenadeIn(activeSlot)
        : activeSlot == SoldierPoseRules.GrenadeSlot ? GrenadeType.Frag : (GrenadeType?)null;

    private FirstPersonView view;
    private FirstPersonView View => view != null ? view : view = GetComponent<FirstPersonView>();

    private void Start()
    {
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        builder = GetComponent<FortificationBuilder>();
        rifle = GetComponentInChildren<BoltActionRifle>(true);
        playerCamera = GetComponentInChildren<Camera>(true);
        binoculars = gameObject.AddComponent<BinocularView>();
    }

    private void OnDestroy()
    {
        if (heldPlaceholder != null)
        {
            Destroy(heldPlaceholder);
        }
    }

    private void Update()
    {
        UpdateSwing(); // one under way lands, whatever is on the screen

        // Before anything on the screen may stand in the way: he can fall with
        // the menu or the chat open.
        if (health != null && health.State != PlayerLifeState.Alive)
        {
            // Dying mid-cook has to clear the latch, or the next life would
            // start believing a pin was already pulled.
            cooking = false;
            StopKit();

            if (activeSlot != 1)
            {
                SwitchTo(1);
                switchRemaining = 0f;
            }

            // SwitchTo(1) re-enables the rifle; a downed or dead player must
            // not have a live weapon. Reviving re-enables it.
            if (rifle != null && rifle.enabled)
            {
                rifle.BreakOffReload();
                rifle.ForceStopAiming();
                rifle.enabled = false;
            }

            return;
        }

        // The blow is over: what he had in hand before it.
        if (meleeBackTo != 0 && Time.time >= meleeBackAt)
        {
            SwitchTo(meleeBackTo);
        }

        if (Keyboard.current == null || Mouse.current == null)
        {
            StopKit();
            return;
        }

        // The fuse burns whatever is open, so letting go always throws.
        if (cooking)
        {
            UpdateCooking();
        }

        if (PauseMenu.IsOpen || ChatBox.BlocksInput)
        {
            StopKit();
            return;
        }

        if (switchRemaining > 0f)
        {
            switchRemaining -= Time.deltaTime;
        }

        // Clicks belong to the build menu while it is up, and a grenade whose
        // pin is already out cannot be stowed.
        if (FortificationBuilder.MenuOpen)
        {
            StopKit();
            return;
        }

        if (!cooking && !BayonetCharge.Busy)
        {
            if (GameSettings.Pressed(GameAction.Slot1)) SwitchTo(1);
            if (GameSettings.Pressed(GameAction.Slot2)) SwitchTo(2);
            if (GameSettings.Pressed(GameAction.Slot3)) SwitchTo(3);
            if (GameSettings.Pressed(GameAction.Slot4)) SwitchToEquipment(4);
            if (GameSettings.Pressed(GameAction.Slot5)) SwitchToEquipment(5);
        }

        // Nothing is used blind on the way down from the deploy map.
        if (SpawnSwoop.IsPlaying)
        {
            return;
        }

        // Nor with both hands at his gas mask.
        if (GasMask.HandsBusy)
        {
            StopKit();
            return;
        }

        if (switchRemaining <= 0f && GrenadeInHand != null)
        {
            HandleGrenadeInput();
        }
        else if (FieldKitInHand)
        {
            HandleFieldKit(EquipmentInHand.Value);
        }
        else if (switchRemaining <= 0f && Mouse.current.leftButton.wasPressedThisFrame)
        {
            UseActiveItem();
        }

        // Shovel (slot 3): RMB holds to fill dirt back in. LMB's swing+dig
        // is handled by UseActiveItem() above, on press rather than hold, so
        // it reads as an attack rather than a continuous hose-down.
        if (switchRemaining <= 0f && activeSlot == 3 && builder != null && Mouse.current.rightButton.isPressed
            && Time.time >= nextSwingAt && builder.TryDigScoop(true))
        {
            nextSwingAt = Time.time + TerrainDigManager.Instance.scoopInterval;
        }
    }

    // Swings and scoops share one cooldown, whatever the tool, so switching
    // between them is no faster (the server keeps its own).
    private float nextSwingAt;

    // A grenade may be carried in another slot than its own (with others of
    // its kind): the key brings that one out.
    private void SwitchToEquipment(int slot)
    {
        SwitchTo(setup != null ? setup.CarriedIn(slot) : slot);
    }

    private void SwitchTo(int slot)
    {
        meleeBackTo = 0;

        if (slot == activeSlot)
        {
            return;
        }

        StopKit();
        activeSlot = slot;
        switchRemaining = switchTime;

        // Leaving the rifle: cleanly drop ADS, then disable the weapon
        // (its OnDisable resets the move-speed penalty too).
        if (rifle != null)
        {
            bool rifleSlot = slot == 1;

            if (!rifleSlot)
            {
                rifle.BreakOffReload();
                rifle.ForceStopAiming();
            }

            rifle.enabled = rifleSlot;

            // Only the weapon model — scanning from the player root would
            // hide the soldier body too.
            if (rifle.weaponHolder != null)
            {
                foreach (Renderer weaponRenderer in rifle.weaponHolder.GetComponentsInChildren<Renderer>(true))
                {
                    weaponRenderer.enabled = rifleSlot;
                }

                // Re-hide the default rifle if a swapped view model (LMG,
                // pistol) is in use.
                if (rifleSlot && setup != null)
                {
                    setup.RefreshWeaponViewModel();
                }
            }
        }

        UpdateHeldPlaceholder();


        if (View != null)
        {
            View.PlayDraw();
        }
    }

    // What is in the hand for slots 2-5, under the first-person motion root
    // (FirstPersonView) so it bobs and moves with the hands: the shovel where
    // WeaponVisuals puts it, grenades and equipment as the arms hold them
    // (WorldItem.fpPosition, fitted by Set Up Soldier Animations), else a
    // simple stand-in.
    private void UpdateHeldPlaceholder()
    {
        if (heldPlaceholder != null)
        {
            Destroy(heldPlaceholder);
            heldPlaceholder = null;
        }

        HeldItemId = null;

        if (activeSlot == 1 || playerCamera == null)
        {
            return;
        }

        bool grenade = GrenadeInHand != null;
        GrenadeType grenadeType = GrenadeInHand ?? GrenadeType.Frag;
        FirstPersonView firstPerson = View;
        Transform parent = firstPerson != null && firstPerson.MotionRoot != null ? firstPerson.MotionRoot : playerCamera.transform;
        WeaponVisuals weaponVisuals = WeaponVisuals.Load();

        if (setup != null)
        {
            HeldItemId = grenade ? WeaponVisuals.GrenadeItemId(grenadeType)
                : activeSlot == 3 ? WeaponVisuals.ToolItemId(setup.AssignedDigTool, setup.AssignedTeam)
                : WeaponVisuals.EquipmentItemId(EquipmentIn(activeSlot), setup.AssignedTeam, setup.AssignedClass);
        }

        // The shovel model in hand (WeaponVisuals in Resources).
        if (activeSlot == 3 && (setup == null || setup.AssignedDigTool == DigTool.Shovel) && weaponVisuals != null && weaponVisuals.shovel != null)
        {
            heldPlaceholder = HeldModel(weaponVisuals.shovel, parent, weaponVisuals.shovelPosition, weaponVisuals.shovelEuler, weaponVisuals.shovelScale);
            return;
        }

        WeaponVisuals.WorldItem item = weaponVisuals != null ? weaponVisuals.GetItem(HeldItemId) : null;

        if (item != null && item.model != null && item.fpScale > 0f)
        {
            heldPlaceholder = HeldModel(item.model, parent, item.fpPosition, item.fpEuler, item.fpScale);
            return;
        }

        // Real grenade model in hand when available.
        if (grenade && setup != null)
        {
            GrenadeVisuals visuals = GrenadeVisuals.Load();
            GameObject model = visuals != null ? visuals.GetGrenadeModel(grenadeType) : null;

            if (model != null)
            {
                heldPlaceholder = HeldModel(model, parent, new Vector3(0.28f, -0.24f, 0.55f), new Vector3(-15f, 30f, 0f), 1f);
                return;
            }
        }

        heldPlaceholder = GameObject.CreatePrimitive(grenade ? PrimitiveType.Sphere : PrimitiveType.Cube);
        heldPlaceholder.name = "HeldItemPlaceholder";
        Destroy(heldPlaceholder.GetComponent<Collider>());

        heldPlaceholder.transform.SetParent(parent, false);
        heldPlaceholder.transform.localPosition = new Vector3(0.28f, -0.24f, 0.55f);
        heldPlaceholder.transform.localScale = grenade
            ? Vector3.one * 0.14f
            : new Vector3(0.16f, 0.12f, 0.1f);

        heldPlaceholder.GetComponent<Renderer>().material.color = grenade
            ? new Color(0.16f, 0.2f, 0.14f)
            : new Color(0.45f, 0.35f, 0.22f);
    }

    private static GameObject HeldModel(GameObject model, Transform parent, Vector3 position, Vector3 euler, float scale)
    {
        GameObject held = Instantiate(model, parent);
        held.name = "HeldItemPlaceholder";
        held.transform.SetLocalPositionAndRotation(position, Quaternion.Euler(euler));
        held.transform.localScale = Vector3.one * scale;

        foreach (Collider heldCollider in held.GetComponentsInChildren<Collider>(true))
        {
            heldCollider.enabled = false;
            Destroy(heldCollider);
        }

        foreach (Rigidbody heldBody in held.GetComponentsInChildren<Rigidbody>(true))
        {
            Destroy(heldBody);
        }

        return held;
    }

    private void UseActiveItem()
    {
        if (setup == null)
        {
            return;
        }

        switch (activeSlot)
        {
            case 3:
                PerformMeleeSwing(DamageType.Shovel);
                break;

            case 4:
            case 5:
            {
                EquipmentType equipment = EquipmentIn(activeSlot);

                if (equipment == EquipmentType.Axe)
                {
                    PerformMeleeSwing(DamageType.Axe);
                }
                else if (equipment == EquipmentType.Periscope)
                {
                    ShowKitMessage("RIGHT MOUSE: LOOK OVER THE TOP");
                }
                else
                {
                    UseEquipment(equipment);
                }

                break;
            }
        }
    }

    // Slot 4 carries the first equipment, slot 5 the second.
    private EquipmentType EquipmentIn(int slot) => slot == 5 ? setup.AssignedEquipment2 : setup.AssignedEquipment1;

    // ---- Grenades: hold to pull the pin, release to throw ----
    // One hold does two jobs at once — it winds up the throw AND burns the
    // fuse. Holding longer throws further but leaves less fuse, and holding
    // too long kills you, which is the whole tension of cooking one.

    [Header("Grenade Throw")]
    [Tooltip("Seconds of hold to reach a full-power throw. The fuse keeps burning well past this.")]
    public float grenadeChargeTime = 0.9f;

    public float minThrowSpeed = 9f;
    public float maxThrowSpeed = 24f;
    public float minThrowLift = 2f;
    public float maxThrowLift = 4.5f;

    private bool cooking;
    private float cookStartTime;
    private int cookSlot;

    private float CookedSeconds => cooking ? Time.time - cookStartTime : 0f;
    private float Charge01 => Mathf.Clamp01(CookedSeconds / Mathf.Max(0.05f, grenadeChargeTime));

    private void HandleGrenadeInput()
    {
        if (setup == null || cooking)
        {
            return;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame && setup.GrenadesIn(activeSlot) > 0)
        {
            cooking = true;
            cookStartTime = Time.time;
            cookSlot = activeSlot;
            setup.RequestBeginCook(activeSlot);

            // The pin is the player's only cue the fuse has started.
            ProceduralAudio.PlayAt(ProceduralAudio.PinPull, playerCamera != null
                ? playerCamera.transform.position
                : transform.position, 0.7f);
        }
    }

    private void UpdateCooking()
    {
        // The server owns the fuse and will have detonated it in-hand by now;
        // just stop tracking locally.
        if (CookedSeconds >= GrenadeArc.FuseSeconds)
        {
            cooking = false;
            return;
        }

        // Not "released this frame": that one frame may have been missed.
        if (!Mouse.current.leftButton.isPressed)
        {
            ThrowGrenade(Charge01);
            cooking = false;

            if (View != null)
            {
                View.PlayThrow();
            }
        }
    }

    private void ThrowGrenade(float charge01)
    {
        if (playerCamera == null)
        {
            return;
        }

        Transform view = playerCamera.transform;
        Vector3 origin = view.position + view.forward * 0.4f;
        Vector3 velocity = view.forward * Mathf.Lerp(minThrowSpeed, maxThrowSpeed, charge01)
            + Vector3.up * Mathf.Lerp(minThrowLift, maxThrowLift, charge01);

        // The same the server will make of it.
        GrenadeType thrown = setup.GrenadeIn(cookSlot) ?? setup.AssignedGrenade;
        velocity = Vector3.ClampMagnitude(velocity * BundleRules.Fastest(thrown, 1f), BundleRules.Fastest(thrown, PlayerNetworkSetup.FastestThrow));
        setup.RequestThrowGrenade(origin, velocity);

        // In the air at once on his own screen (the host has the server's right away).
        if (!setup.IsServerInitialized && setup.GrenadesIn(cookSlot) > 0)
        {
            GrenadeVisual.SpawnOwn(origin, velocity, thrown, GrenadeArc.FuseSeconds - CookedSeconds);
        }
    }

    private float nextCrateThrow;

    private void UseEquipment(EquipmentType equipment)
    {
        // The flare gun: fires a flare that arcs up and drifts down,
        // revealing enemies underneath it the whole way.
        if (equipment == EquipmentType.FlareGun)
        {
            setup.TryFireFlare();
            return;
        }

        if (equipment == EquipmentType.CommandWhistle)
        {
            string refusal = setup.BlowWhistle();

            if (refusal == null)
            {
                ShowHands(HeldAction.Whistle);
            }
            else
            {
                ShowKitMessage(refusal);
            }

            return;
        }

        if (equipment == EquipmentType.Mortar)
        {
            if (MortarCrew.Local != null) MortarCrew.Local.SetDown();
            return;
        }

        // Deployables (ammo box, med kit, toolbox) are thrown like grenades
        // and land as active AOE boxes; other equipment is passive for now.
        FortificationType? crateType = PlayerNetworkSetup.CrateForEquipment(equipment);

        if (crateType != null && playerCamera != null)
        {
            // The server's own wait, and a little for the way there.
            if (Time.time < nextCrateThrow)
            {
                ShowKitMessage("NEXT BOX IN " + Mathf.CeilToInt(nextCrateThrow - Time.time) + "s");
                return;
            }

            nextCrateThrow = Time.time + PlayerNetworkSetup.CrateThrowSeconds + 0.2f;
            Vector3 origin = playerCamera.transform.position + playerCamera.transform.forward * 0.4f;
            Vector3 velocity = playerCamera.transform.forward * 12f + Vector3.up * 2.5f;
            setup.RequestThrowSupplyCrate(origin, velocity, crateType.Value);

            if (!setup.IsServerInitialized)
            {
                GrenadeVisual.SpawnOwnBox(origin, velocity, crateType.Value, setup.TimeManager.RoundTripTime / 1000f);
            }

            if (View != null)
            {
                View.PlayThrow();
            }
        }
    }

    // ---- Bandages and the ammo pouch ----
    // Bandages (FieldKitRules): hold LMB for yourself,
    // hold RMB for the teammate you look at, who is done quicker. The ammo
    // pouch (one clip, fills again in a second per round) and the grenade satchel:
    // LMB for yourself, RMB hands it to him. Checked here first, so what would do nothing says
    // why instead of spending one; the server checks and times it again
    // (FieldKitRules).
    private float nextKitUse;
    private string kitMessage;
    private float kitMessageUntil;

    private bool kitHeld;               // a bandage is going on, or morphine
    private bool kitMorphine;
    private float KitSeconds(bool onMate) => kitMorphine ? BoostRules.InjectSeconds(onMate) : FieldKitRules.BandageSeconds(onMate);
    private bool kitOnMate;
    private float kitStarted;
    private PlayerNetworkSetup kitMate; // whom it is for
    private PlayerNetworkSetup mateInReach;
    private static readonly RaycastHit[] mateHits = new RaycastHit[24];

    private void StopKit()
    {
        if (kitHeld)
        {
            ShowHands(HeldAction.None);
        }

        kitHeld = false;
        kitMate = null;
        mateInReach = null;
    }

    private void HandleFieldKit(EquipmentType equipment)
    {
        if (switchRemaining > 0f)
        {
            return;
        }

        mateInReach = FindMateInReach();
        var self = Mouse.current.leftButton;
        var other = Mouse.current.rightButton;

        if (kitHeld)
        {
            bool stillOn = kitOnMate ? other.isPressed && kitMate != null && mateInReach == kitMate : self.isPressed;

            if (!stillOn)
            {
                StopKit();
            }
            else if (Time.time - kitStarted >= KitSeconds(kitOnMate))
            {
                if (kitMorphine) setup.RequestUseMorphine(kitOnMate); else setup.RequestUseBandage(kitOnMate);

                KitUsed();
                StopKit();
            }

            return;
        }

        bool onMate = other.wasPressedThisFrame;

        if ((!self.wasPressedThisFrame && !onMate) || Time.time < nextKitUse)
        {
            return;
        }

        PlayerNetworkSetup mate = onMate ? mateInReach : null;
        string refusal = onMate && mate == null ? "NO TEAMMATE IN REACH" : KitRefusal(equipment, mate);

        if (refusal != null)
        {
            ShowKitMessage(refusal);
            return;
        }

        if (equipment == EquipmentType.Bandages || equipment == EquipmentType.Morphine)
        {
            kitMorphine = equipment == EquipmentType.Morphine;
            kitHeld = true;
            kitOnMate = onMate;
            kitMate = mate;
            kitStarted = Time.time;
            ShowHands(kitMorphine ? onMate ? HeldAction.InjectMate : HeldAction.Inject : onMate ? HeldAction.BandageMate : HeldAction.Bandage);
            setup.RequestBeginBandage(mate != null ? mate.NetworkObject : null);
        }
        else
        {
            // The server answers with what came of it.
            if (equipment == EquipmentType.GrenadeSatchel) setup.RequestUseSatchel(mate != null ? mate.NetworkObject : null);
            else setup.RequestUseAmmoPouch(mate != null ? mate.NetworkObject : null);
            KitUsed();
        }
    }

    private void ShowHands(HeldAction task)
    {
        if (View != null)
        {
            View.PlayHands(task);
        }

        setup.ShowHands(task);
        SoldierTracks.NoteHands(setup, task);
    }

    private void KitUsed()
    {
        nextKitUse = Time.time + FieldKitRules.UseCooldownSeconds;

        if (View != null)
        {
            View.PlayDraw();
        }
    }

    // Why it would do nothing, or null. mate null = for himself.
    private string KitRefusal(EquipmentType equipment, PlayerNetworkSetup mate)
    {
        if (equipment == EquipmentType.Bandages)
        {
            PlayerNetworkHealth patient = mate != null ? mate.GetComponent<PlayerNetworkHealth>() : health;

            if (setup.BandagesLeft <= 0) return "NO BANDAGES LEFT";
            if (patient == null || !patient.IsWhole) return null;
            return mate != null ? mate.PlayerName.ToUpperInvariant() + " IS NOT HURT" : "HEALTH FULL";
        }

        if (equipment == EquipmentType.Morphine)
        {
            // How much a mate has had yet only the server knows.
            if (setup.MorphinesLeft <= 0) return "NO MORPHINE LEFT";
            return mate == null && setup.BoostLeft(BoostKind.Morphine) >= BoostRules.TopUpBelow ? "STILL WORKING" : null;
        }

        if (equipment == EquipmentType.GrenadeSatchel)
        {
            return mate == null ? setup.TakeRefusal(EquipmentType.GrenadeSatchel) : null;
        }

        if (setup.AmmoPouchesLeft <= 0) return "POUCH REFILLING  " + Mathf.CeilToInt(setup.AmmoPouchRechargeLeft) + "s";
        return mate == null && rifle != null && rifle.ReserveAmmo >= rifle.ReserveCap ? "AMMO FULL" : null;
    }

    // The living teammate he is looking at, close by.
    public PlayerNetworkSetup FindMateInReach()
    {
        if (playerCamera == null)
        {
            return null;
        }

        Transform eye = playerCamera.transform;
        int count = Physics.SphereCastNonAlloc(eye.position, 0.25f, eye.forward, mateHits, FieldKitRules.MateReach,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        PlayerNetworkSetup best = null;
        float nearest = float.MaxValue;

        for (int i = 0; i < count; i++)
        {
            PlayerNetworkSetup hit = mateHits[i].collider.GetComponentInParent<PlayerNetworkSetup>();

            if (hit == null || hit == setup || hit.AssignedTeam != setup.AssignedTeam || mateHits[i].distance >= nearest
                || !hit.TryGetComponent(out PlayerNetworkHealth mateHealth) || mateHealth.State != PlayerLifeState.Alive
                || !ServerValidation.CanTouch(eye.position, mateHits[i]))
            {
                continue;
            }

            nearest = mateHits[i].distance;
            best = hit;
        }

        return best;
    }

    public void ShowKitMessage(string message, float seconds = 1.6f)
    {
        kitMessage = message;
        kitMessageUntil = Time.time + seconds;
    }

    // Everything he carries is another now (an elite's kit): his weapon in his hands.
    public void KitChanged(int inHand)
    {
        StopKit();
        activeSlot = 0;
        SwitchTo(inHand);
    }

    // Under the crosshair: whom RMB would help, and how far the bandage is.
    private void DrawKitPrompt()
    {
        if (!FieldKitInHand || (!kitHeld && mateInReach == null))
        {
            return;
        }

        bool bandages = EquipmentInHand == EquipmentType.Bandages, morphine = EquipmentInHand == EquipmentType.Morphine;
        PlayerNetworkSetup mate = kitHeld ? kitMate : mateInReach;
        string name = mate != null ? mate.PlayerName.ToUpperInvariant() : "";
        string text = kitHeld ? (kitMorphine ? "INJECTING " : "BANDAGING ") + (kitOnMate ? name : "")
            : morphine ? "HOLD RIGHT MOUSE: MORPHINE FOR " + name
            : bandages ? "HOLD RIGHT MOUSE: BANDAGE " + name
            : EquipmentInHand == EquipmentType.GrenadeSatchel ? "RIGHT MOUSE: " + (mate != null ? mate.GrenadesToTake : "2 GRENADES") + " FOR " + name : "RIGHT MOUSE: GIVE AMMO TO " + name;

        Matrix4x4 previousMatrix = GUI.matrix;
        GuiScale.Begin();
        float centre = GuiScale.Width * 0.5f;
        float y = GuiScale.Height * 0.6f;
        GUIStyle style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 15, fontStyle = FontStyle.Bold };
        style.normal.textColor = new Color(0f, 0f, 0f, 0.7f);
        GUI.Label(new Rect(centre - 299f, y + 1f, 600f, 24f), text, style);
        style.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
        GUI.Label(new Rect(centre - 300f, y, 600f, 24f), text, style);

        if (kitHeld)
        {
            float done = Mathf.Clamp01((Time.time - kitStarted) / KitSeconds(kitOnMate));
            GuiScale.RoundedBox(new Rect(centre - 102f, y + 28f, 204f, 12f), new Color(0f, 0f, 0f, 0.55f), 5f);
            GuiScale.RoundedBox(new Rect(centre - 100f, y + 30f, 200f * done, 8f), new Color(0.45f, 0.85f, 0.45f, 0.95f), 4f);
        }

        GUI.matrix = previousMatrix;
    }

    // ---- Swings: the wind-up at the click, the blow SwingHitSeconds later ----

    private const float WhooshLead = 0.16f; // the sound peaks as the tool comes down

    private DamageType swingTool;
    private int swingSlot;
    private float swingLandsAt = -1f;
    private bool swingHeard, swingQuick;

    // ---- The melee key: a blow with his tool from whatever is in his hands ----

    private const float QuickMeleeHolds = 0.2f; // after it lands, till the gun comes up again
    private int meleeBackTo;
    private float meleeBackAt;

    // Lands as late as any other swing: the others see the same wind-up. It never digs.
    public void QuickMelee()
    {
        if (setup == null || playerCamera == null || cooking || Time.time < nextSwingAt || (health != null && health.State != PlayerLifeState.Alive)
            || PauseMenu.IsOpen || FortificationBuilder.MenuOpen || SpawnSwoop.IsPlaying || GasMask.HandsBusy
            || (TryGetComponent(out PlayerController legs) && (legs.IsOnLadder || legs.IsClambering || legs.IsVaulting)))
        {
            return;
        }

        bool axe = HasOut(EquipmentType.Axe);
        int before = activeSlot;

        if (!axe && before != 3)
        {
            SwitchTo(3);
            switchRemaining = 0f;
            meleeBackTo = before;
            meleeBackAt = Time.time + HeldActionRules.SwingHitSeconds + QuickMeleeHolds;
        }

        PerformMeleeSwing(axe ? DamageType.Axe : DamageType.Shovel, true);
    }

    private void PerformMeleeSwing(DamageType damageType, bool quick = false)
    {
        if (setup == null || playerCamera == null || Time.time < nextSwingAt)
        {
            return;
        }

        nextSwingAt = Time.time + (damageType == DamageType.Axe ? setup.axeSwingCooldown : setup.shovelSwingCooldown);

        swingTool = damageType;
        swingSlot = activeSlot;
        swingLandsAt = Time.time + HeldActionRules.SwingHitSeconds;
        swingHeard = false;
        swingQuick = quick;

        if (View != null)
        {
            View.PlaySwing(meleeBackTo != 0);
        }

        // The others see the wind-up from here on.
        setup.RequestSwing(damageType);
    }

    private void UpdateSwing()
    {
        if (swingLandsAt < 0f)
        {
            return;
        }

        // Dropped, killed, or the tool put away before it came down.
        if (setup == null || playerCamera == null || activeSlot != swingSlot
            || (health != null && health.State != PlayerLifeState.Alive))
        {
            swingLandsAt = -1f;
            return;
        }

        if (!swingHeard && Time.time >= swingLandsAt - WhooshLead)
        {
            swingHeard = true;
            ProceduralAudio.PlayAt(ProceduralAudio.Swing, playerCamera.transform.position, 0.45f);
        }

        if (Time.time >= swingLandsAt)
        {
            swingLandsAt = -1f;
            LandSwing(swingTool);
        }
    }

    // Local raycast for the blow, along where he looks as it comes down:
    // resolves whether it lands on a player, a structure, or open ground, then
    // hands the result to the server for validation. A shovel landing on bare
    // terrain also triggers one dig scoop (TryDigScoop validates for itself, so
    // this never double-digs or digs through a structure).
    private void LandSwing(DamageType damageType)
    {
        float range = damageType == DamageType.Axe ? setup.axeMeleeRange : setup.shovelMeleeRange;
        Vector3 origin = playerCamera.transform.position;
        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 hitPoint = origin + ray.direction * range;

        NetworkObject targetObject = null;
        int structureId = -1;

        // The sounds are played off the client's own raycast so the blow lands
        // on the ear at the same instant it lands on screen; waiting for the
        // server to confirm would make every hit feel late.
        bool struck = SoldierHitboxes.Raycast(ray, out RaycastHit hit, range, out _);
        FortificationStructure wire = WireStruck(ray, struck ? hit.distance : range, out float wireAt);

        if (wire != null)
        {
            hitPoint = ray.GetPoint(wireAt);
            structureId = wire.id;
            ProceduralAudio.PlayAt(ProceduralAudio.MeleeHard, hitPoint, 0.7f);
        }
        else if (struck)
        {
            hitPoint = hit.point;

            FortificationStructure structure = hit.collider.GetComponentInParent<FortificationStructure>();

            GarrisonBody garrisonBody = hit.collider.GetComponentInParent<GarrisonBody>();

            if (structure != null)
            {
                structureId = structure.id;
                ProceduralAudio.PlayAt(ProceduralAudio.MeleeHard, hitPoint, 0.7f);
            }
            else if (garrisonBody != null && garrisonBody.PostIndex >= 0)
            {
                // Sent in the structure slot as -2 - post (see RequestMeleeAttack).
                structureId = -2 - garrisonBody.PostIndex;
                ProceduralAudio.PlayAt(ProceduralAudio.MeleeFlesh, hitPoint, 0.8f);
            }
            else if (IsPracticeDummy(hit.collider, out HealthComponent dummy))
            {
                HitPracticeDummy(dummy, damageType);
                ProceduralAudio.PlayAt(ProceduralAudio.MeleeFlesh, hitPoint, 0.8f);
            }
            else
            {
                // Same resolution convention as the rifle's hitscan: hitbox
                // colliders sit somewhere under the player's NetworkObject.
                NetworkObject hitNetworkObject = hit.collider.GetComponentInParent<NetworkObject>();

                if (hitNetworkObject != null && hitNetworkObject != setup.NetworkObject)
                {
                    targetObject = hitNetworkObject;
                    ProceduralAudio.PlayAt(ProceduralAudio.MeleeFlesh, hitPoint, 0.8f);
                }
                else if (damageType == DamageType.Shovel && builder != null && !swingQuick
                    && hit.collider.GetComponent<TerrainCollider>() != null)
                {
                    builder.TryDigScoop(false);
                }
                else
                {
                    ProceduralAudio.PlayAt(ProceduralAudio.MeleeHard, hitPoint, 0.5f);
                }
            }
        }

        if (targetObject != null || structureId != -1)
        {
            setup.RequestMeleeAttack(origin, hitPoint, targetObject, structureId, damageType);
        }
    }

    // Between the strands there is nothing solid, but a blade that wide catches
    // on them: enemy wire counts as a whole.
    private FortificationStructure WireStruck(Ray view, float range, out float at)
    {
        FortificationStructure struck = null;
        at = range;

        foreach (FortificationStructure structure in FortificationStructure.All)
        {
            if (structure.complete && (FortificationManager.IsWire(structure.type) || structure.type == FortificationType.Mortar) && structure.team != setup.AssignedTeam
                && (structure.transform.position - view.origin).sqrMagnitude < 25f
                && structure.IsOn(view, out float distance) && distance < at)
            {
                struck = structure;
                at = distance;
            }
        }

        return struck;
    }

    // Practice dummies run the older HealthComponent rather than the
    // networked one, so the server's melee path never sees them (WAR-21).
    // Like the rifle, the swing is applied to this client's own copy.
    private static bool IsPracticeDummy(Collider collider, out HealthComponent dummy)
    {
        dummy = collider.GetComponentInParent<HealthComponent>();

        return dummy != null && dummy.GetComponentInParent<PlayerNetworkSetup>() == null;
    }

    private void HitPracticeDummy(HealthComponent dummy, DamageType damageType)
    {
        if (dummy.IsDead)
        {
            return;
        }

        if (rifle != null && rifle.IsFriendlyFireBlocked(dummy.GetComponentInParent<PlayerTeam>()))
        {
            return;
        }

        float damage = damageType == DamageType.Axe ? setup.axePlayerDamage : setup.shovelPlayerDamage;
        bool killed = dummy.TakeDamage(damage);

        if (rifle != null && rifle.hitMarkerUI != null)
        {
            rifle.hitMarkerUI.ShowHitMarker(damage, killed, false);
        }
    }

    // Throw power plus what is left of the fuse. The fuse bar runs red as it
    // empties — cooking blind would just be a coin flip.
    private void DrawGrenadeChargeBar()
    {
        if (!cooking)
        {
            return;
        }

        Matrix4x4 previousMatrix = GUI.matrix;
        GuiScale.Begin();

        float barWidth = 220f;
        float barHeight = 10f;
        float x = (GuiScale.Width - barWidth) * 0.5f;
        float y = GuiScale.Height * 0.66f;

        float fuseLeft01 = Mathf.Clamp01(1f - CookedSeconds / GrenadeArc.FuseSeconds);

        GUIStyle labelStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 12,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter
        };
        labelStyle.normal.textColor = Color.white;

        GUI.Label(new Rect(0f, y - 20f, GuiScale.Width, 18f),
            "THROW POWER   —   FUSE " + (GrenadeArc.FuseSeconds - CookedSeconds).ToString("0.0") + "s", labelStyle);

        // Power.
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(x - 2f, y - 2f, barWidth + 4f, barHeight + 4f), Texture2D.whiteTexture);
        GUI.color = new Color(0.55f, 0.85f, 1f, 0.9f);
        GUI.DrawTexture(new Rect(x, y, barWidth * Charge01, barHeight), Texture2D.whiteTexture);

        // Fuse, directly beneath, draining the other way.
        float fuseY = y + barHeight + 5f;
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(new Rect(x - 2f, fuseY - 2f, barWidth + 4f, barHeight + 4f), Texture2D.whiteTexture);
        GUI.color = Color.Lerp(new Color(1f, 0.2f, 0.15f, 0.95f), new Color(1f, 0.85f, 0.3f, 0.9f), fuseLeft01);
        GUI.DrawTexture(new Rect(x, fuseY, barWidth * fuseLeft01, barHeight), Texture2D.whiteTexture);

        GUI.color = Color.white;
        GUI.matrix = previousMatrix;
    }

    // ---- HUD: slot list bottom-right, stacked above the ammo counter ----

    private AmmoUI ammoUI;
    private float ammoLookupTime = -10f;
    private readonly Vector3[] ammoCorners = new Vector3[4];

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
    }

    private static readonly GameAction[] SlotKeys =
    {
        GameAction.Slot1, GameAction.Slot2, GameAction.Slot3, GameAction.Slot4, GameAction.Slot5
    };

    private void OnGUI()
    {
        if (setup == null || (health != null && health.State != PlayerLifeState.Alive))
        {
            return;
        }

        DrawGrenadeChargeBar();
        DrawKitPrompt();

        // Read anew ten times a second and on every switch, not every frame: it was most of
        // the garbage of a whole match.
        if (Time.time >= nextLabels || labelledSlot != activeSlot)
        {
            nextLabels = Time.time + 0.1f;
            labelledSlot = activeSlot;
            ReadLabels();
        }

        DrawSlots();
    }

    private readonly List<string> labels = new List<string>(), keyNames = new List<string>();
    private readonly List<int> slots = new List<int>();
    private float nextLabels;
    private int labelledSlot = -1;
    private static GUIStyle slotLabelStyle, slotKeyStyle;

    private void ReadLabels()
    {
        labels.Clear();
        labels.Add(rifle != null && rifle.weaponData != null ? rifle.weaponData.weaponName.ToUpper() : "RIFLE");
        labels.Add(GrenadeLabel(SoldierPoseRules.GrenadeSlot));
        labels.Add(LoadoutData.GetDigToolName(setup.AssignedDigTool).ToUpper());
        slots.Clear();
        slots.Add(1);
        slots.Add(2);
        slots.Add(3);

        // A grenade carried in another slot counts there and has no row here.
        for (int slot = 4; slot <= 5; slot++)
        {
            if (setup.CarriedIn(slot) == slot)
            {
                labels.Add(setup.GrenadeIn(slot) != null ? GrenadeLabel(slot) : EquipmentLabel(EquipmentIn(slot)));
                slots.Add(slot);
            }
        }

        keyNames.Clear();
        foreach (int slot in slots) keyNames.Add(GameSettings.ShortName(SlotKeys[slot - 1]));
    }

    private void DrawSlots()
    {
        Matrix4x4 previousMatrix = GUI.matrix;
        GuiScale.Begin();

        const float rowHeight = 26f;
        const float panelWidth = 270f;
        const float keySize = 20f;
        float right = GuiScale.Width - 28f;
        float bottom = AmmoTopInGuiUnits() - 12f;
        float top = bottom - labels.Count * rowHeight;
        float left = right - panelWidth;

        GUIStyle labelStyle = slotLabelStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleRight, fontSize = 14, wordWrap = false };
        GUIStyle keyStyle = slotKeyStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12, fontStyle = FontStyle.Bold };

        for (int i = 0; i < labels.Count; i++)
        {
            bool isActive = activeSlot == slots[i];
            Rect row = new Rect(left, top + i * rowHeight, panelWidth, rowHeight);

            if (isActive)
            {
                GuiScale.RoundedBox(new Rect(row.x, row.y + 1f, row.width, row.height - 2f), new Color(1f, 1f, 1f, 0.12f), 5f);
            }

            string keyName = keyNames[i];
            float keyWidth = keySize + Mathf.Max(0, keyName.Length - 2) * 8f;
            Rect key = new Rect(row.xMax - 12f - keyWidth, row.y + (rowHeight - keySize) * 0.5f, keyWidth, keySize);
            GuiScale.RoundedBox(key, isActive ? new Color(1f, 0.78f, 0.3f, 0.95f) : new Color(1f, 1f, 1f, 0.18f), 4f);
            keyStyle.normal.textColor = isActive ? new Color(0.1f, 0.08f, 0.05f) : new Color(1f, 1f, 1f, 0.7f);
            GUI.Label(key, keyName, keyStyle);

            labelStyle.fontStyle = isActive ? FontStyle.Bold : FontStyle.Normal;
            labelStyle.fontSize = isActive ? 16 : 14;
            labelStyle.normal.textColor = isActive ? Color.white : new Color(1f, 1f, 1f, 0.55f);
            string text = isActive && switchRemaining > 0f ? labels[i] + "  ..." : labels[i];
            GUI.Label(new Rect(row.x, row.y, key.x - 10f - row.x, row.height), text, labelStyle);
        }

        // What the last bandage / pouch did (or why it did nothing).
        if (!string.IsNullOrEmpty(kitMessage) && Time.time < kitMessageUntil)
        {
            labelStyle.fontStyle = FontStyle.Bold;
            labelStyle.fontSize = 15;
            labelStyle.normal.textColor = new Color(1f, 0.85f, 0.45f, Mathf.Clamp01((kitMessageUntil - Time.time) / 0.4f));
            const float messageWidth = 720f; // an elite's is a whole sentence
            GUI.Label(new Rect(right - 12f - messageWidth, top - rowHeight - 4f, messageWidth, rowHeight), kitMessage, labelStyle);
        }

        GUI.matrix = previousMatrix;
    }

    private string GrenadeLabel(int slot)
    {
        return LoadoutData.GetGrenadeName(setup.GrenadeIn(slot) ?? GrenadeType.Frag).ToUpper() + "  x" + setup.GrenadesIn(slot);
    }

    private string EquipmentLabel(EquipmentType equipment)
    {
        string name = LoadoutData.GetEquipmentName(equipment).ToUpper();

        switch (equipment)
        {
            case EquipmentType.Bandages: return name + "  x" + setup.BandagesLeft;
            case EquipmentType.Morphine: return name + "  x" + setup.MorphinesLeft;
            case EquipmentType.CommandWhistle:
                float wait = FortificationManager.Instance != null ? FortificationManager.Instance.WhistleWaitLeft : 0f;
                return wait > 0f ? name + "  " + Mathf.CeilToInt(wait) + "s" : name;
            case EquipmentType.AmmoPouch:
                return setup.AmmoPouchesLeft > 0 ? name + "  x" + setup.AmmoPouchesLeft
                    : name + "  " + Mathf.CeilToInt(setup.AmmoPouchRechargeLeft) + "s";
            case EquipmentType.GrenadeSatchel:
                float next = setup.TakeWait(EquipmentType.GrenadeSatchel);
                return next > 0f ? name + "  " + Mathf.CeilToInt(next) + "s" : name;
            case EquipmentType.Mortar when FortificationManager.Instance != null:
                int bombs = FortificationManager.Instance.MortarBombs;
                return bombs > 0 ? name + "  x" + bombs : name + "  " + Mathf.CeilToInt(FortificationManager.Instance.MortarRefillLeft) + "s";
            case EquipmentType.FlareGun:
                return setup.FlareReady ? name : name + "  " + Mathf.CeilToInt(setup.FlareRechargeLeft) + "s";
            default: return name;
        }
    }

    // Top of the ammo counter's text (AmmoUI, a canvas text in the bottom
    // right) in GuiScale units from the top of the screen, so the list
    // never overlaps it; the bottom margin if there is none.
    private float AmmoTopInGuiUnits()
    {
        float fallback = GuiScale.Height - 28f;

        if (ammoUI == null && Time.unscaledTime - ammoLookupTime > 2f)
        {
            ammoLookupTime = Time.unscaledTime;
            ammoUI = FindAnyObjectByType<AmmoUI>();
        }

        if (ammoUI == null || ammoUI.ammoText == null || !ammoUI.ammoText.isActiveAndEnabled)
        {
            return fallback;
        }

        RectTransform rect = ammoUI.ammoText.rectTransform;
        Canvas canvas = ammoUI.ammoText.canvas;
        Camera canvasCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Bounds text = ammoUI.ammoText.textBounds;
        Vector3 topWorld;

        if (text.size.y > 0.01f)
        {
            topWorld = rect.TransformPoint(new Vector3(text.center.x, text.max.y, 0f));
        }
        else
        {
            rect.GetWorldCorners(ammoCorners);
            topWorld = ammoCorners[1];
        }

        float screenTop = RectTransformUtility.WorldToScreenPoint(canvasCamera, topWorld).y;
        return Mathf.Min(fallback, (Screen.height - screenTop) / GuiScale.Factor);
    }
}
