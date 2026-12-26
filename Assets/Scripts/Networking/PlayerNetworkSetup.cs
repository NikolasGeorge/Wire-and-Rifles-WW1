using System.Collections;
using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

public partial class PlayerNetworkSetup : NetworkBehaviour
{
    [Header("Team Assignment")]
    public Color alliedBodyColor = new Color(0.25f, 0.4f, 0.85f);
    public Color centralBodyColor = new Color(0.8f, 0.25f, 0.2f);

    [Header("Soldier Model")]
    [Tooltip("Clone the soldier rig (with hitboxes) from a scene dummy of the matching team instead of showing the capsule.")]
    public bool useSoldierModelFromDummies = true;

    [Tooltip("Idle/Run controller applied to the cloned rig's Animator.")]
    public RuntimeAnimatorController soldierAnimatorController;

    [Tooltip("Humanoid avatar of the soldier rig (Characters.fbx). Used when the cloned rig has no Animator of its own.")]
    public Avatar soldierAvatar;

    [Header("Enemy Visibility")]
    [Tooltip("Boosts saturation/brightness on enemy uniforms (relative to the LOCAL viewer's team) so they pop against the terrain — no outline, just more vivid color. Always on.")]
    public bool boostEnemyContrast = true;
    public float enemyContrastSaturationMultiplier = 1.4f;
    public float enemyContrastSaturationAdd = 0.15f;
    public float enemyContrastValueMultiplier = 1.15f;
    public float enemyContrastValueAdd = 0.1f;

    private bool soldierModelCreated;
    private HelmetPopOff soldierModelHelmet;

    // Server-assigned team, alternated per spawned player.
    private readonly SyncVar<Team> syncTeam = new SyncVar<Team>();

    // Server-assigned class, chosen on the class selection screen.
    private readonly SyncVar<PlayerClass> syncClass = new SyncVar<PlayerClass>();

    // Chosen primary weapon (only Assault has more than one option).
    private readonly SyncVar<WeaponId> syncWeapon = new SyncVar<WeaponId>();

    // The owner's name from the connection panel, checked and made unique by
    // JoinAuthenticator when they joined.
    private readonly SyncVar<string> syncPlayerName = new SyncVar<string>();

    [Header("Name Tags")]
    [Tooltip("Teammates' names are drawn over their heads within this many meters.")]
    public float nameTagRange = 60f;

    private static GUIStyle nameTagStyle;

    [Header("Scout Flare Spotting")]
    public float flareCooldown = 10f;
    public float spotRadius = 20f;
    public float spotDuration = 8f;

    [Tooltip("How long a fired flare burns and keeps revealing enemies beneath it.")]
    public float flareBurnSeconds = 24f;

    [Tooltip("Muzzle velocity along the crosshair. The flare goes exactly where it is aimed — aim high to get height.")]
    public float flareLaunchSpeed = 25.5f;

    // Spot replication: the server bumps the pulse and sets the spotting team;
    // every client restarts its local countdown on the pulse change.
    private readonly SyncVar<int> syncSpotPulse = new SyncVar<int>();
    private readonly SyncVar<Team> syncSpottedByTeam = new SyncVar<Team>();

    private float spottedRemaining;
    private float lastFlareTime = -999f;
    private float serverLastFlareTime = -999f;

    // The local player's first-person camera, for projecting spot markers.
    // At his trench mortar, the one over his shoulder.
    private static Camera ownCamera;
    public static Camera LocalPlayerCamera => MortarCrew.Local != null && MortarCrew.Local.View is Camera over ? over : ownCamera;

    private static int serverTeamAssignCounter;

    // Set by ClassSpawnManager on the server instance just before Spawn().
    [HideInInspector] public Team pendingTeam = Team.Neutral;
    [HideInInspector] public PlayerClass pendingClass = PlayerClass.Assault;
    [HideInInspector] public WeaponId pendingWeapon = WeaponId.BoltAction;
    [HideInInspector] public GrenadeType pendingGrenade = GrenadeType.Frag;
    [HideInInspector] public EquipmentType pendingEquipment1 = EquipmentType.AmmoPouch;
    [HideInInspector] public EquipmentType pendingEquipment2 = EquipmentType.Bandages;
    [HideInInspector] public DigTool pendingDigTool = DigTool.Shovel;
    [System.NonSerialized] public string pendingName; // of a soldier nobody plays

    // Replicated loadout (grenade/equipment systems read these when built).
    private readonly SyncVar<GrenadeType> syncGrenade = new SyncVar<GrenadeType>();
    private readonly SyncVar<EquipmentType> syncEquipment1 = new SyncVar<EquipmentType>();
    private readonly SyncVar<EquipmentType> syncEquipment2 = new SyncVar<EquipmentType>();
    private readonly SyncVar<DigTool> syncDigTool = new SyncVar<DigTool>();

    public WeaponId AssignedWeapon => syncWeapon.Value;
    public bool HasBayonet => PlayerClasses.HasBayonet(syncClass.Value, syncWeapon.Value);
    public GrenadeType AssignedGrenade => syncGrenade.Value;
    public EquipmentType AssignedEquipment1 => syncEquipment1.Value;
    public EquipmentType AssignedEquipment2 => syncEquipment2.Value;
    public DigTool AssignedDigTool => syncDigTool.Value;

    // Grenades left, by slot: 2, and 4 and 5 for an Assault who took grenades
    // for equipment (LoadoutData.CarriedIn has what goes where).
    private readonly SyncVar<int> syncGrenadesLeft = new SyncVar<int>(new SyncTypeSettings(PlayerNetworkHealth.AtOnce));
    private readonly SyncVar<int> syncGrenadesLeft4 = new SyncVar<int>(new SyncTypeSettings(PlayerNetworkHealth.AtOnce));
    private readonly SyncVar<int> syncGrenadesLeft5 = new SyncVar<int>(new SyncTypeSettings(PlayerNetworkHealth.AtOnce));
    private static readonly int[] GrenadeSlots = { 2, 4, 5 };

    private LoadoutSelection Kit => new LoadoutSelection { grenade = AssignedGrenade, equipment1 = AssignedEquipment1, equipment2 = AssignedEquipment2 };
    private SyncVar<int> GrenadeCount(int slot) => slot == 4 ? syncGrenadesLeft4 : slot == 5 ? syncGrenadesLeft5 : syncGrenadesLeft;

    public int CarriedIn(int slot) => LoadoutData.CarriedIn(slot, Kit);
    public GrenadeType? GrenadeIn(int slot) => LoadoutData.GrenadeIn(slot, Kit);
    public int GrenadesIn(int slot) => GrenadeIn(slot) != null ? GrenadeCount(slot).Value : 0;

    // What other players see this soldier doing: crouch, aim, sprint and
    // look pitch (SoldierPoseRules). The owner sends it when it changes; the
    // owner never shows its own soldier, so it is not sent back.
    private readonly SyncVar<ushort> syncPose = new SyncVar<ushort>(new SyncTypeSettings(WritePermission.ServerOnly, ReadPermission.ExcludeOwner, PlayerNetworkHealth.AtOnce, FishNet.Transporting.Channel.Reliable));
    // His own is not sent back to him; his soldier needs it for a photograph.
    public ushort PoseBits => IsOwner ? sentPose : syncPose.Value;

    [Header("Pose Sync")]
    [Tooltip("Soonest a crouch/aim/sprint change is sent again (s).")]
    public float poseFlagInterval = 0.05f;
    [Tooltip("Soonest a look up/down change is sent again (s).")]
    public float posePitchInterval = 0.2f;

    private ushort sentPose;
    private float lastPoseSendTime = -999f;
    private PlayerController poseController;
    private BoltActionRifle poseRifle;
    private PlayerItemSlots poseSlots;
    private SoldierAnimationDriver soldierDriver;

    // Ammo crates restock grenades one at a time up to the per-life cap, one in
    // FieldKitRules.GrenadeRestockSeconds.
    private float serverNextRestock, serverNextBundle;

    public void ServerRestockGrenade(bool atOnce = false)
    {
        if (!atOnce && Time.time < serverNextRestock)
        {
            return;
        }

        foreach (int slot in GrenadeSlots)
        {
            bool bundle = GrenadeIn(slot) == GrenadeType.Bundle;

            if (GrenadesIn(slot) < LoadoutData.MaxGrenades(slot, Kit, grenadesPerLife) && (atOnce || !bundle || Time.time >= serverNextBundle))
            {
                if (bundle) serverNextBundle = Time.time + BundleRules.RestockSeconds;
                GrenadeCount(slot).Value++;
                serverNextRestock = Time.time + FieldKitRules.GrenadeRestockSeconds;
                return;
            }
        }
    }

    [Header("Grenades")]
    public int grenadesPerLife = 2;
    public float grenadeDamageRadius = 14f;
    public float grenadeMaxDamage = 90f;
    public float grenadeFlareSpotRadius = 15f;

    // ---- Melee tools (Shovel is universal; Axe is Engineer/Assault only) ----
    [Header("Melee Tools")]
    public float shovelMeleeRange = 2.2f;
    public float axeMeleeRange = 2.2f;
    public float shovelPlayerDamage = 70f;
    public float axePlayerDamage = 80f;
    public float shovelStructureDamage = 75f;
    public float shovelSwingCooldown = 1f;
    public float axeSwingCooldown = 1f;

    [Tooltip("The axe's anti-structure bonus over the shovel. Derived rather than a separate field so the two can never drift apart; per-structure resistances apply on top.")]
    public float axeStructureBonus = 16f;

    public float AxeStructureDamage => shovelStructureDamage * axeStructureBonus;

    // One schedule shared by shovel and axe, so alternating tools cannot
    // double the swing rate. See BoltActionRifle for why it is a schedule.
    private float serverNextMeleeDueTime = float.NegativeInfinity;
    private const float ServerMeleeJitterAllowance = 0.03f;

    // How far the target's body may sit from the reported hit point: the
    // swing reach plus the distance a target moves during latency.
    private const float ServerMeleeTargetTolerance = 1.5f;

    // The swing under way: which tool, and when it lands. A blow is only taken
    // for one of these, once, and never before its wind-up is over.
    private DamageType? serverSwing;
    private float serverSwingLandsAt;
    private const float ServerSwingLateSeconds = 1f;

    // Called by PlayerItemSlots at the click: everyone sees the wind-up.
    [ServerRpc]
    public void RequestSwing(DamageType damageType)
    {
        if (damageType != DamageType.Shovel && damageType != DamageType.Axe)
        {
            return;
        }

        // Downed and dead players cannot swing.
        PlayerNetworkHealth ownHealth = GetComponent<PlayerNetworkHealth>();

        if (ownHealth != null && ownHealth.State != PlayerLifeState.Alive)
        {
            return;
        }

        bool isAxe = damageType == DamageType.Axe;

        if (isAxe && AssignedEquipment1 != EquipmentType.Axe && AssignedEquipment2 != EquipmentType.Axe)
        {
            return;
        }

        float jitterSlack = (float)TimeManager.TickDelta + ServerMeleeJitterAllowance;

        if (Time.time < serverNextMeleeDueTime - jitterSlack)
        {
            return;
        }

        serverNextMeleeDueTime = Mathf.Max(serverNextMeleeDueTime, Time.time - jitterSlack)
            + (isAxe ? axeSwingCooldown : shovelSwingCooldown);
        serverSwing = damageType;
        serverSwingLandsAt = Time.time + HeldActionRules.SwingHitSeconds;
        ObserversPlaySwing();

        if (ownHealth != null)
        {
            ownHealth.ServerCancelSpawnProtection();
        }
    }

    // Called by PlayerItemSlots as the tool comes down, after its own local
    // raycast resolves what it hit (a player, a structure or a garrison post).
    [ServerRpc]
    public void RequestMeleeAttack(Vector3 origin, Vector3 hitPoint, NetworkObject targetObject, int structureId, DamageType damageType)
    {
        if (serverSwing != damageType || !ServerValidation.IsFinite(origin) || !ServerValidation.IsFinite(hitPoint))
        {
            return;
        }

        serverSwing = null;
        float early = serverSwingLandsAt - Time.time;

        if (early < -ServerSwingLateSeconds)
        {
            return;
        }

        // The two messages can arrive closer together than they were sent; the
        // blow still waits for the end of the wind-up the others see.
        if (early > 0.02f)
        {
            StartCoroutine(ServerLandSwingAfter(early, origin, hitPoint, targetObject, structureId, damageType));
        }
        else
        {
            ServerLandSwing(origin, hitPoint, targetObject, structureId, damageType);
        }
    }

    private System.Collections.IEnumerator ServerLandSwingAfter(float seconds, Vector3 origin, Vector3 hitPoint,
        NetworkObject targetObject, int structureId, DamageType damageType)
    {
        yield return new WaitForSeconds(seconds);
        ServerLandSwing(origin, hitPoint, targetObject, structureId, damageType);
    }

    private void ServerLandSwing(Vector3 origin, Vector3 hitPoint, NetworkObject targetObject, int structureId, DamageType damageType)
    {
        // Dropped during the wind-up: it never lands.
        PlayerNetworkHealth ownHealth = GetComponent<PlayerNetworkHealth>();

        if (ownHealth != null && ownHealth.State != PlayerLifeState.Alive)
        {
            return;
        }

        bool isAxe = damageType == DamageType.Axe;
        float range = isAxe ? axeMeleeRange : shovelMeleeRange;

        // Sanity checks against a spoofed origin/hit point, matching the
        // rifle's shot-origin/range tolerance conventions.
        Vector3 approximateEyePosition = transform.position + Vector3.up * 1.6f;

        if (Vector3.Distance(approximateEyePosition, origin) > 2f
            || Vector3.Distance(origin, hitPoint) > range + 1f)
        {
            return;
        }

        float structureDamage = isAxe ? AxeStructureDamage : shovelStructureDamage;
        float playerDamage = isAxe ? axePlayerDamage : AssignedDigTool == DigTool.Club ? EliteRules.ClubDamage
            : AssignedDigTool == DigTool.Sword ? DigRules.SwordDamage : shovelPlayerDamage;

        if (structureId >= 0)
        {
            // The struck structure has to actually be where the swing landed.
            if (FortificationManager.Instance != null
                && FortificationManager.Instance.ServerIsPointNearStructure(structureId, hitPoint, 1f))
            {
                FortificationManager.Instance.ServerDamageStructureDirect(structureId, structureDamage, damageType, AssignedTeam, this);
            }

            return;
        }

        // A garrison soldier comes as -2 - post (PlayerItemSlots).
        ServerStrikeMan(origin, hitPoint, targetObject, structureId <= -2 ? -2 - structureId : -1, range, playerDamage,
            isAxe ? "Axe" : LoadoutData.GetDigToolName(AssignedDigTool), 1f, damageType);
    }

    // A charge does more than there is to take; nobody needs to see "1000".
    private const float MostShown = 100f;

    // A tool or a bayonet meets a player or a garrison man (post, else -1). True = he is dead.
    private bool ServerStrikeMan(Vector3 origin, Vector3 hitPoint, NetworkObject targetObject, int post, float range, float damage, string method, float push, DamageType by)
    {
        if (post >= 0)
        {
            GarrisonManager garrison = GarrisonManager.Instance;
            bool garrisonKilled = false;

            if (garrison != null && garrison.ServerIsHitNearPost(post, hitPoint, 1.2f)
                && ServerValidation.HasLineOfSight(origin, hitPoint)
                && garrison.ServerDamagePost(post, damage, AssignedTeam, out garrisonKilled, by, transform.position,
                    SoldierRagdoll.PushFor(RagdollCause.Blow, garrison.PostPosition(post) - transform.position, push)))
            {
                ServerReportHit(Mathf.Min(garrison.ServerLanded, MostShown), garrisonKilled, false);
            }

            return garrisonKilled;
        }

        if (targetObject == null || targetObject == NetworkObject)
        {
            return false;
        }

        // The victim has to be within reach of the swing on the server, not
        // just wherever the client says it is.
        // Where the victim is now, or where the swinger saw them during their
        // latency.
        float impactDistance = Mathf.Min(ServerValidation.DistanceToBody(targetObject.transform, hitPoint),
            ServerValidation.DistanceToRecentBody(targetObject, hitPoint, Owner, out _));

        if (impactDistance > ServerMeleeTargetTolerance
            || ServerValidation.DistanceToBody(targetObject.transform, origin) > range + ServerMeleeTargetTolerance)
        {
            return false;
        }

        // No swinging through a wall or a sandbag at someone on the far side.
        if (!ServerValidation.HasLineOfSight(origin, hitPoint))
        {
            return false;
        }

        PlayerNetworkHealth targetHealth = targetObject.GetComponent<PlayerNetworkHealth>();

        if (targetHealth == null || !targetHealth.ServerCanTakeDamage)
        {
            return false;
        }

        PlayerTeam targetTeam = targetObject.GetComponentInChildren<PlayerTeam>(true);

        // Same friendly-fire rule as the rifle, so the server setting covers
        // every weapon rather than melee always ignoring it.
        BoltActionRifle rifle = GetComponent<BoltActionRifle>();
        bool friendlyBlocked = rifle != null
            ? rifle.IsFriendlyFireBlocked(targetTeam)
            : targetTeam != null && targetTeam.team != Team.Neutral && targetTeam.team == AssignedTeam;

        if (friendlyBlocked)
        {
            return false;
        }

        targetHealth.ServerNotePush(SoldierRagdoll.PushFor(RagdollCause.Blow, targetObject.transform.position - transform.position, push), false);
        bool killed = targetHealth.ServerTakeDamage(damage, transform.position, this, method, by);
        ServerReportHit(Mathf.Min(targetHealth.ServerLanded, MostShown), killed, false);
        return killed;
    }

    // ---- Suppression relay ----
    // The server decides a bullet passed close to this player; only the
    // owner needs to know, since every suppression effect is local.
    // Throttled PER ATTACKER, never globally — a global throttle would drop
    // a second shooter's fire entirely.
    //
    // Rounds arriving inside a throttle window are SUMMED rather than
    // discarded, so an automatic weapon's rate advantage survives the
    // throttle: the client receives the same total damage-weight either way.
    private readonly System.Collections.Generic.Dictionary<int, float> pendingSuppression =
        new System.Collections.Generic.Dictionary<int, float>();
    private readonly System.Collections.Generic.Dictionary<int, float> suppressionFlushTimes =
        new System.Collections.Generic.Dictionary<int, float>();

    // Where each one's last round came from (his cover is judged by it), and who has him pinned.
    private readonly System.Collections.Generic.Dictionary<int, Vector3> suppressedFrom = new System.Collections.Generic.Dictionary<int, Vector3>();
    private readonly System.Collections.Generic.Dictionary<int, SuppressionRules.Spell> serverSpells = new System.Collections.Generic.Dictionary<int, SuppressionRules.Spell>();

    public bool ServerWasPinnedBy(int clientId) => serverSpells.TryGetValue(clientId, out SuppressionRules.Spell spell) && spell.Counts(Time.time);
    public void ServerForgetWhoPinned() => serverSpells.Clear();

    public void ServerNotifySuppression(int attackerClientId, float potentialDamage, Vector3 from = default)
    {
        if (!IsServerInitialized || potentialDamage <= 0f)
        {
            return;
        }

        ServerPauseRegenFor(potentialDamage);
        PlayerSuppression.ServerCount(serverSpells, attackerClientId, potentialDamage, pauseSuppression);

        if (Owner == null)
        {
            return;
        }

        suppressedFrom[attackerClientId] = from;

        pendingSuppression.TryGetValue(attackerClientId, out float pending);
        pending += potentialDamage;

        if (suppressionFlushTimes.TryGetValue(attackerClientId, out float nextFlush) && Time.time < nextFlush)
        {
            pendingSuppression[attackerClientId] = pending;
            return;
        }

        suppressionFlushTimes[attackerClientId] = Time.time + 0.15f;
        pendingSuppression[attackerClientId] = 0f;

        TargetSuppression(Owner, attackerClientId, pending, from);
    }

    // Rounds that arrived inside a throttle window used to wait for that
    // attacker's NEXT shot to be sent — so the end of a burst (or a lone
    // follow-up shot) was delivered late or never. Flush them once their
    // window closes.
    private System.Collections.Generic.List<int> suppressionFlushScratch;

    private void ServerFlushPendingSuppression()
    {
        if (pendingSuppression.Count == 0 || Owner == null || !Owner.IsActive)
        {
            return;
        }

        foreach (System.Collections.Generic.KeyValuePair<int, float> entry in pendingSuppression)
        {
            if (entry.Value > 0f && suppressionFlushTimes.TryGetValue(entry.Key, out float due) && Time.time >= due)
            {
                (suppressionFlushScratch ??= new System.Collections.Generic.List<int>()).Add(entry.Key);
            }
        }

        if (suppressionFlushScratch == null || suppressionFlushScratch.Count == 0)
        {
            return;
        }

        foreach (int attackerClientId in suppressionFlushScratch)
        {
            float pending = pendingSuppression[attackerClientId];
            pendingSuppression[attackerClientId] = 0f;
            suppressionFlushTimes[attackerClientId] = Time.time + 0.15f;
            suppressedFrom.TryGetValue(attackerClientId, out Vector3 from);
            TargetSuppression(Owner, attackerClientId, pending, from);
        }

        suppressionFlushScratch.Clear();
    }

    // Everyone near a blast gets rattled, friend or foe: the shake is concussion.
    // Only an enemy blast counts as suppression.
    public static void ServerApplyBlastShake(Vector3 position, float radius, Team throwerTeam)
    {
        if (radius <= 0f)
        {
            return;
        }

        foreach (PlayerNetworkSetup player in FindObjectsByType<PlayerNetworkSetup>())
        {
            float distance = Vector3.Distance(player.transform.position, position);

            if (distance <= radius)
            {
                // Friend or foe it shakes; only the enemy's blast suppresses
                // (stops regen): teams never suppress each other.
                player.ServerNotifyBlastShake(1f - distance / radius, player.AssignedTeam != throwerTeam);
            }
        }
    }

    public void ServerNotifyBlastShake(float strength, bool suppresses)
    {
        if (!IsServerInitialized || strength <= 0f)
        {
            return;
        }

        // An enemy blast close by rattles you like fire does: regen stops too.
        if (suppresses && (pauseHealth != null || TryGetComponent(out pauseHealth)))
        {
            pauseHealth.ServerPauseRegen(Mathf.Clamp01(strength));
        }

        if (Owner != null)
        {
            TargetBlastShake(Owner, strength);
        }
    }

    // Suppression stops passive regen during it and for a few seconds after
    // (FieldKitRules), measured with this player's own suppression settings.
    private PlayerNetworkHealth pauseHealth;
    private PlayerSuppression pauseSuppression;

    private void ServerPauseRegenFor(float potentialDamage)
    {
        if (pauseHealth == null && !TryGetComponent(out pauseHealth))
        {
            return;
        }

        if (pauseSuppression == null)
        {
            TryGetComponent(out pauseSuppression);
        }

        float seconds = pauseSuppression != null
            ? FieldKitRules.SuppressionSeconds(potentialDamage, pauseSuppression.suppressionPerDamage,
                1f, pauseSuppression.suppressorDecayPerSecond)
            : 0f;
        pauseHealth.ServerPauseRegen(seconds);
    }

    // ---- Field kit: bandages and the ammo pouch (slot 4/5) ----

    private readonly SyncVar<int> syncBandagesLeft = new SyncVar<int>();
    private readonly SyncVar<int> syncAmmoPouchesLeft = new SyncVar<int>();
    public int BandagesLeft => syncBandagesLeft.Value;
    public int AmmoPouchesLeft => syncAmmoPouchesLeft.Value;
    private float serverNextKitUse;

    public bool Carries(EquipmentType equipment) => AssignedEquipment1 == equipment || AssignedEquipment2 == equipment;

    // A bandage is held: begin, then use once the hold is done. The server
    // times it. mate null = on himself.
    private float serverBandageStart = -1f;
    private PlayerNetworkSetup serverBandageMate;

    [ServerRpc]
    public void RequestBeginBandage(NetworkObject mate)
    {
        serverBandageStart = Time.time;
        serverBandageMate = mate != null ? mate.GetComponent<PlayerNetworkSetup>() : null;

        // A forged or lost target must not turn into a bandage on himself.
        if (mate != null && serverBandageMate == null)
        {
            serverBandageStart = -1f;
        }
    }

    [ServerRpc]
    public void RequestUseBandage(bool onMate)
    {
        float held = serverBandageStart >= 0f ? Time.time - serverBandageStart : -1f;
        PlayerNetworkSetup mate = serverBandageMate;
        serverBandageStart = -1f;
        serverBandageMate = null;

        if (!FieldKitRules.BandageHeldLongEnough(held, onMate) || !Carries(EquipmentType.Bandages) || Time.time < serverNextKitUse
            || !IsAliveNow() || (onMate && !ServerMateInReach(mate)))
        {
            return;
        }

        PlayerNetworkSetup patient = onMate ? mate : this;
        PlayerNetworkHealth health = patient.GetComponent<PlayerNetworkHealth>();

        if (health == null || !FieldKitRules.CanBandage(health.State == PlayerLifeState.Alive, syncBandagesLeft.Value, !health.IsWhole))
        {
            return;
        }

        if (health.ServerBandageStillWorks)
        {
            ServerKitMessage(onMate ? patient.PlayerName.ToUpperInvariant() + " HAS ONE ON" : "THE LAST ONE STILL WORKS");
            return;
        }

        serverNextKitUse = Time.time + FieldKitRules.UseCooldownSeconds;
        if (!eliteStats.EndlessBandages) syncBandagesLeft.Value--;
        health.ServerBandage();
        if (!onMate) ServerKitMessage("BANDAGED" + FieldKitRules.BandageWords);

        if (onMate)
        {
            string healed = FieldKitRules.BandageWords;
            ServerKitMessage("BANDAGED " + patient.PlayerName.ToUpperInvariant() + healed);
            patient.ServerKitMessage("BANDAGED BY " + PlayerName.ToUpperInvariant() + healed);
        }
    }

    // One clip of the class weapon into the reserve, up to its usual cap.
    // With a mate: into his, a clip of his weapon.
    [ServerRpc]
    public void RequestUseAmmoPouch(NetworkObject mateObject)
    {
        PlayerNetworkSetup mate = mateObject != null ? mateObject.GetComponent<PlayerNetworkSetup>() : null;

        if (!Carries(EquipmentType.AmmoPouch) || Time.time < serverNextKitUse || !IsAliveNow()
            || (mateObject != null && !ServerMateInReach(mate)))
        {
            return;
        }

        PlayerNetworkSetup receiver = mate != null ? mate : this;
        BoltActionRifle weapon = receiver.GetComponentInChildren<BoltActionRifle>(true);

        if (weapon == null || !FieldKitRules.CanUseAmmoPouch(true, syncAmmoPouchesLeft.Value, weapon.ServerReserveAmmo, weapon.ReserveCap))
        {
            // Only the server knows what another man carries.
            if (mate != null && weapon != null && syncAmmoPouchesLeft.Value > 0)
            {
                ServerKitMessage(mate.PlayerName.ToUpperInvariant() + " HAS FULL AMMO");
            }

            return;
        }

        float refill = FieldKitRules.AmmoPouchRechargeSeconds(weapon.ClipSize);
        serverNextKitUse = Time.time + FieldKitRules.UseCooldownSeconds;
        syncPouchRefillSeconds.Value = refill;
        syncAmmoPouchesLeft.Value--;
        serverPouchReadyAt = Time.time + refill;
        weapon.ServerGrantReserveAmmo(FieldKitRules.AmmoPouchRounds(weapon.ClipSize));

        if (mate != null)
        {
            ServerKitMessage("GAVE " + mate.PlayerName.ToUpperInvariant() + " A CLIP");
            mate.ServerKitMessage("AMMO FROM " + PlayerName.ToUpperInvariant());
        }
        else
        {
            ServerKitMessage("+1 CLIP");
        }
    }

    public bool IsAliveNow()
    {
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();
        return health != null && health.State == PlayerLifeState.Alive;
    }

    private bool ServerMateInReach(PlayerNetworkSetup mate)
    {
        return mate != null && mate != this && mate.AssignedTeam == AssignedTeam && mate.IsAliveNow()
            && Vector3.Distance(mate.transform.position, transform.position) <= FieldKitRules.MateReach + FieldKitRules.MateReachSlack;
    }

    private void ServerKitMessage(string message)
    {
        if (Owner != null && Owner.IsValid)
        {
            TargetKitMessage(Owner, message);
        }
    }

    [TargetRpc]
    private void TargetKitMessage(NetworkConnection connection, string message)
    {
        if (TryGetComponent(out PlayerItemSlots slots))
        {
            slots.ShowKitMessage(message);
        }
    }

    // The pouch fills again one second per round of the clip after use.
    private float serverPouchReadyAt;
    private readonly SyncVar<float> syncPouchRefillSeconds = new SyncVar<float>();
    private float clientPouchSpentAt;

    private void ServerRechargeAmmoPouch()
    {
        if (FieldKitRules.AmmoPouchRecharged(syncAmmoPouchesLeft.Value, Time.time, serverPouchReadyAt))
        {
            syncAmmoPouchesLeft.Value = FieldKitRules.AmmoPouchCharges;
        }
    }

    private void OnAmmoPouchesChanged(int previous, int next, bool asServer)
    {
        if (!asServer && next < previous)
        {
            clientPouchSpentAt = Time.time;
        }
    }

    // Seconds until a used pouch is full again (this client's estimate).
    public float AmmoPouchRechargeLeft => syncAmmoPouchesLeft.Value > 0 ? 0f : Mathf.Max(0f, clientPouchSpentAt + syncPouchRefillSeconds.Value - Time.time);

    [TargetRpc]
    private void TargetBlastShake(NetworkConnection connection, float strength)
    {
        PlayerSuppression suppression = GetComponent<PlayerSuppression>();

        if (suppression != null)
        {
            suppression.ApplyBlastShake(strength);
        }
    }

    // Headshot death effect: a fixed burst of full suppression, sent whole
    // rather than through the damage-accumulating relay above.
    public void ServerNotifyDeathShock(float seconds)
    {
        if (!IsServerInitialized || Owner == null || seconds <= 0f)
        {
            return;
        }

        TargetDeathShock(Owner, seconds);
    }

    [TargetRpc]
    private void TargetDeathShock(NetworkConnection connection, float seconds)
    {
        PlayerSuppression suppression = GetComponent<PlayerSuppression>();

        if (suppression != null)
        {
            suppression.ApplyDeathShock(seconds);
        }
    }

    // Headshot kill visual: pops the victim's helmet off the soldier model
    // for everyone watching. The owner's own remoteBody is disabled (first
    // person has no visible body), so they are excluded.
    public void ServerNotifyHelmetPop(Vector3 attackDirection)
    {
        if (!IsServerInitialized)
        {
            return;
        }

        ObserversPopHelmet(attackDirection);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPopHelmet(Vector3 attackDirection)
    {
        if (soldierModelHelmet != null && !soldierModelHelmet.IsOff)
        {
            soldierModelHelmet.PopOff(attackDirection);
            SoldierTracks.NoteHelmet(this, attackDirection);
        }
    }

    // Revived: the helmet goes back on (PlayerNetworkHealth.OnStateChanged).
    public void RestoreHelmet()
    {
        if (soldierModelHelmet != null)
        {
            soldierModelHelmet.PutBack();
        }
    }

    // A headshot that takes him out (downs or kills) knocks the helmet off.
    public static bool HelmetComesOff(bool headshot, bool wasAlive, bool killed, PlayerLifeState stateAfter)
    {
        return headshot && (killed || (wasAlive && stateAfter != PlayerLifeState.Alive));
    }

    [TargetRpc]
    private void TargetSuppression(NetworkConnection connection, int attackerClientId, float potentialDamage, Vector3 from)
    {
        PlayerSuppression suppression = GetComponent<PlayerSuppression>();

        if (suppression != null)
        {
            suppression.RegisterNearMiss(attackerClientId, potentialDamage, from);
        }
    }

    // ---- Hit feedback (hit marker + damage number) ----
    // Every source of player-dealt damage routes through here so melee,
    // grenades, fire and structure hits all get the same feedback the rifle
    // already had. Server-only; the marker is drawn on the attacker's client.
    [System.NonSerialized] public HitMarkerUI hitMarkerUI;

    public void ServerReportHit(float damage, bool killed, bool isHeadshot)
    {
        // `this == null` catches a despawned thrower: grenade and fire damage
        // can land after the player who caused it has already been destroyed.
        if (this == null || !IsServerInitialized || damage <= 0f || Owner == null)
        {
            return;
        }

        TargetHitFeedback(Owner, damage, killed, isHeadshot);
    }

    // The body a player has now: a shell or grenade may land when the one that sent it is gone. Null = none.
    public static PlayerNetworkSetup ServerBodyOf(PlayerNetworkSetup sender)
    {
        if (ReferenceEquals(sender, null) || sender != null)
        {
            return sender;
        }

        if (sender.ServerClientId >= 0)
        {
            foreach (PlayerNetworkSetup player in PlayerSuppression.Players)
            {
                if (player != null && player.OwnerId == sender.ServerClientId)
                {
                    return player;
                }
            }
        }

        return null;
    }

    public void ServerTellTakedown(string name, bool dead, bool head, Medal medal)
    {
        if (this != null && IsServerInitialized && Owner != null && Owner.IsActive)
        {
            TargetTookDown(Owner, name, dead, head, medal);
        }
    }

    // Somebody else got the man he kept down.
    public void ServerTellPinned(string name)
    {
        if (this != null && IsServerInitialized && Owner != null && Owner.IsActive)
        {
            TargetPinned(Owner, name);
        }
    }

    // A mortar got the man on his mark.
    public void ServerTellSpotted(string name)
    {
        if (this != null && IsServerInitialized && Owner != null && Owner.IsActive)
        {
            TargetSpottedFor(Owner, name);
        }
    }

    [TargetRpc]
    private void TargetSpottedFor(NetworkConnection connection, string name) => KillText.ShowSpotted(name);

    [TargetRpc]
    private void TargetPinned(NetworkConnection connection, string name) => KillText.ShowPinned(name);

    [TargetRpc]
    private void TargetTookDown(NetworkConnection connection, string name, bool dead, bool head, Medal medal) => KillText.Show(name, dead, head, medal);

    [TargetRpc]
    private void TargetHitFeedback(NetworkConnection connection, float damage, bool killed, bool isHeadshot)
    {
        if (hitMarkerUI == null)
        {
            hitMarkerUI = FindAnyObjectByType<HitMarkerUI>(FindObjectsInactive.Include);
        }

        if (hitMarkerUI != null)
        {
            hitMarkerUI.ShowHitMarker(damage, killed, isHeadshot);
        }
    }

    private bool classApplied;

    // Who he is this life (SoldierNames): a new man every spawn.
    private readonly SyncVar<int> syncSoldierSeed = new SyncVar<int>();
    public int SoldierSeed => syncSoldierSeed.Value;
    public Soldier Soldier => SoldierNames.Get(AssignedTeam, AssignedClass, syncSoldierSeed.Value);

    public Team AssignedTeam => syncTeam.Value;
    public PlayerClass AssignedClass => syncClass.Value;
    public string PlayerName => string.IsNullOrEmpty(syncPlayerName.Value) ? PlayerNameRules.Fallback : syncPlayerName.Value;

    [Header("Owner Only")]
    [Tooltip("First-person camera root. Also holds the AudioListener and weapon view-model. Disabled on non-owned players.")]
    public GameObject cameraRoot;

    [Tooltip("Components that read local input. Disabled on non-owned players.")]
    public Behaviour[] ownerOnlyBehaviours;

    [Header("Remote Only")]
    [Tooltip("Visible body other players see. Hidden on the owned player so it never blocks the first-person view.")]
    public GameObject remoteBody;

    private void Awake()
    {
        useGUILayout = false; // fixed rects only: the layout pass would be garbage every frame
        // Needed on every instance: the server scans shot lines against all
        // of them, and the owner runs the local effects.
        if (GetComponent<PlayerSuppression>() == null)
        {
            gameObject.AddComponent<PlayerSuppression>();
        }

        // Out of bounds: the server counts for every player, the owner
        // shows the warning.
        if (GetComponent<BoundsWatch>() == null)
        {
            gameObject.AddComponent<BoundsWatch>();
        }

        syncSpotPulse.OnChange += OnSpotPulseChanged;
        syncAmmoPouchesLeft.OnChange += OnAmmoPouchesChanged;
    }

    // The owner's own soldier is hidden from himself, except on the way down
    // from the deploy map (SpawnSwoop). Its hitboxes stay off meanwhile: they
    // would push his own controller and stop his own shots.
    private readonly System.Collections.Generic.List<Collider> ownBodyColliders = new System.Collections.Generic.List<Collider>();

    public void ShowOwnBody(bool show)
    {
        if (!IsOwner || remoteBody == null || remoteBody.activeSelf == show || (show && !soldierModelCreated))
        {
            return;
        }

        if (show)
        {
            foreach (Collider part in remoteBody.GetComponentsInChildren<Collider>(true))
            {
                if (part.enabled)
                {
                    part.enabled = false;
                    ownBodyColliders.Add(part);
                }
            }

            remoteBody.SetActive(true);
            return;
        }

        remoteBody.SetActive(false);

        foreach (Collider part in ownBodyColliders)
        {
            if (part != null)
            {
                part.enabled = true;
            }
        }

        ownBodyColliders.Clear();
    }

    private int spotPulseAtStart;

    private void OnSpotPulseChanged(int previous, int next, bool asServer)
    {
        // One he was spotted with before this client ever saw him is long over.
        if (next > spotPulseAtStart)
        {
            spottedRemaining = spotDuration;
        }
    }

    private void Update()
    {
        if (bodyWaits && MayBuildNow())
        {
            EnsureBody();
        }

        PutOnElite();

        if (spottedRemaining > 0f)
        {
            spottedRemaining -= Time.deltaTime;
        }

        if (IsServerInitialized)
        {
            ServerFlushPendingSuppression();
            ServerRechargeAmmoPouch();
        }

        if (!IsOwner)
        {
            return;
        }

        SendPoseIfChanged();
        TickEliteCrate();
        TickTaking();
    }

    private GasMask poseMask;

    // His gas mask is on, as far as this machine knows (the server's word when
    // there is gas).
    // Of the elites two are always safe from it and two never (MaskUse).
    public bool Masked => EliteRules.Masked(appliedElite, SoldierPoseRules.IsMasked(PoseBits));

    // A gas mask is to be seen on his face.
    private bool MaskShows => EliteRules.MaskSeen(appliedElite, SoldierPoseRules.IsMasked(PoseBits));

    private void SendPoseIfChanged()
    {
        if (poseController == null)
        {
            poseController = GetComponent<PlayerController>();
            poseRifle = GetComponent<BoltActionRifle>();
            poseSlots = GetComponent<PlayerItemSlots>();
            poseMask = GetComponent<GasMask>();

            if (poseController == null)
            {
                return;
            }
        }

        ushort pose = SoldierPoseRules.Pack(
            poseController.IsCrouching,
            (poseRifle != null && poseRifle.isAiming) || (poseSlots != null && poseSlots.BinocularsRaised),
            poseController.IsSprinting,
            poseController.Pitch,
            poseSlots != null ? poseSlots.ActiveSlot : 1,
            poseSlots != null && poseSlots.IsCooking,
            poseMask != null && poseMask.Worn);

        if (!SoldierPoseRules.ShouldSend(sentPose, pose, Time.unscaledTime - lastPoseSendTime, poseFlagInterval, posePitchInterval))
        {
            return;
        }

        sentPose = pose;
        lastPoseSendTime = Time.unscaledTime;
        ServerSetPose(pose);
    }

#if DEVELOPMENT_BUILD
    public void ServerStandInPose(ushort pose) => syncPose.Value = SoldierPoseRules.Sanitize(pose);
#endif

    [ServerRpc]
    private void ServerSetPose(ushort pose)
    {
        syncPose.Value = SoldierPoseRules.Sanitize(pose);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlayThrow()
    {
        if (soldierDriver != null)
        {
            soldierDriver.PlayThrow();
        }

        SoldierTracks.NoteThrow(this);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversPlaySwing()
    {
        if (soldierDriver != null)
        {
            soldierDriver.PlaySwing();
        }

        SoldierTracks.NoteSwing(this);
    }

    // Owner: what his hands are busy with (HeldActionRules.IsHands), None when
    // he stops. Only for the others to see: what it does is asked for elsewhere.
    private HeldAction shownHands;

    public void ShowHands(HeldAction task)
    {
        // One thing at a time: mask, bandage, a mate, a blueprint all take the hands off the gun.
        if (HeldActionRules.IsHands(task) && TryGetComponent(out BoltActionRifle rifle))
        {
            rifle.BreakOffReload();
        }

        // A start always goes out: the last one may have ended with him down.
        if ((task != HeldAction.None || shownHands != HeldAction.None) && IsSpawned)
        {
            shownHands = task;
            ServerShowHands((byte)task);
        }
    }

    // On his own soldier too, when he sees that one from outside.
    public void ShowOwnHands(HeldAction task)
    {
        if (soldierDriver != null)
        {
            soldierDriver.PlayHands(task);
        }
    }

    [ServerRpc]
    private void ServerShowHands(byte task)
    {
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (task != (byte)HeldAction.None && (!HeldActionRules.IsHands((HeldAction)task)
            || (health != null && health.State != PlayerLifeState.Alive)))
        {
            return;
        }

        ObserversShowHands(task);
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversShowHands(byte task)
    {
        if (soldierDriver != null)
        {
            soldierDriver.PlayHands((HeldAction)task);
        }

        SoldierTracks.NoteHands(this, (HeldAction)task);
    }

    // Fired from the Flare Gun equipment slot (see PlayerItemSlots), not a
    // bare keypress — the Scout has to actually bring the gun up.
    public float FlareRechargeLeft => Mathf.Max(0f, flareCooldown - (Time.time - lastFlareTime));
    public bool FlareReady => FlareRechargeLeft <= 0f;

    public void TryFireFlare()
    {
        if (!Carries(EquipmentType.FlareGun) || !FlareReady)
        {
            return;
        }

        Camera aimCamera = cameraRoot != null ? cameraRoot.GetComponent<Camera>() : null;

        if (aimCamera == null)
        {
            return;
        }

        lastFlareTime = Time.time;

        Ray aimRay = aimCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 origin = aimRay.origin + aimRay.direction * 0.4f;
        RequestFlare(origin, aimRay.direction);

        // In the air at once on his own screen.
        if (!IsServerInitialized)
        {
            FlareVisual.SpawnOwn(origin, aimRay.direction.normalized * flareLaunchSpeed, flareBurnSeconds);
        }
    }

    [ServerRpc]
    private void RequestFlare(Vector3 origin, Vector3 direction)
    {
        if (!Carries(EquipmentType.FlareGun))
        {
            return;
        }

        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        // The flare leaves the gun at the shooter's eye; a NaN or zero
        // direction would otherwise launch a NaN flare that every client
        // tries to render.
        if (!ServerValidation.IsFinite(origin) || !ServerValidation.IsFinite(direction)
            || direction.sqrMagnitude < 0.0001f
            || Vector3.Distance(origin, transform.position + Vector3.up * 1.6f) > 3f)
        {
            return;
        }

        if (Time.time - serverLastFlareTime < flareCooldown * 0.9f)
        {
            return;
        }

        serverLastFlareTime = Time.time;

        // Fired straight down the crosshair — no forced upward bias. Where
        // the flare goes is entirely the player's aim, so lofting one over a
        // ridge is a skill rather than something the gun does for you.
        Vector3 velocity = direction.normalized * flareLaunchSpeed;

        if (FortificationManager.Instance != null)
        {
            FortificationManager.Instance.ServerRunFlare(origin, velocity, AssignedTeam,
                flareBurnSeconds, spotRadius);
        }
    }

    // ---- Grenades (slot 2, and 4 and 5 for some) ----
    // The owner throws; the server validates, simulates the same
    // deterministic arc every client renders, then explodes: damage +
    // terrain crater for frag-likes, smoke cloud for smoke, area spot for
    // flare.

    // Cooking is tracked on the SERVER, not the client. The client only says
    // "pin pulled" and later "thrown"; the server owns the clock, so nobody
    // can cook a grenade to zero and claim a full fuse — or hold one forever.
    private bool serverCooking;
    private float serverCookStartTime;
    private int serverCookSlot = SoldierPoseRules.GrenadeSlot;

    [ServerRpc]
    public void RequestBeginCook(int slot)
    {
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        // None in a slot that holds no grenades, whatever a client sends.
        if (serverCooking || GrenadesIn(slot) <= 0)
        {
            return;
        }

        serverCookSlot = slot;
        serverCooking = true;
        serverCookStartTime = Time.time;
        StartCoroutine(ServerWatchCook());
    }

    // Hold it past the fuse and it goes off in your hand.
    private System.Collections.IEnumerator ServerWatchCook()
    {
        while (serverCooking)
        {
            PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

            // Killed mid-cook: the grenade dies with them rather than
            // rewarding a corpse with a free explosion.
            if (health != null && health.State != PlayerLifeState.Alive)
            {
                serverCooking = false;
                yield break;
            }

            if (Time.time - serverCookStartTime >= GrenadeArc.FuseSeconds)
            {
                serverCooking = false;

                if (GrenadesIn(serverCookSlot) > 0)
                {
                    GrenadeCount(serverCookSlot).Value--;
                    ServerExplode(transform.position + Vector3.up * 1.1f, GrenadeIn(serverCookSlot) ?? AssignedGrenade, AssignedTeam);
                }

                yield break;
            }

            yield return null;
        }
    }

    public const float FastestThrow = 26f;

    [ServerRpc]
    public void RequestThrowGrenade(Vector3 origin, Vector3 velocity)
    {
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        // The pin has to have been pulled first — this is also what stops a
        // client throwing without ever paying the cook time.
        if (!serverCooking || GrenadesIn(serverCookSlot) <= 0)
        {
            return;
        }

        // NaN fails every comparison, so without the finite check a NaN
        // origin slipped past the distance test below.
        if (!ServerValidation.IsFinite(origin) || !ServerValidation.IsFinite(velocity)
            || Vector3.Distance(origin, transform.position) > 4f)
        {
            return;
        }

        // Whatever is left of the fuse after however long they held it. The
        // floor keeps a last-instant throw visibly leaving the hand.
        float remainingFuse = Mathf.Max(0.15f, GrenadeArc.FuseSeconds - (Time.time - serverCookStartTime));

        serverCooking = false;
        GrenadeType thrown = GrenadeIn(serverCookSlot) ?? AssignedGrenade;
        velocity = Vector3.ClampMagnitude(velocity, BundleRules.Fastest(thrown, FastestThrow));
        if (thrown == GrenadeType.Bundle) serverNextBundle = Time.time + BundleRules.RestockSeconds;
        GrenadeCount(serverCookSlot).Value--;
        ObserversPlayThrow();

        // Handed to the fortification manager rather than run here: this
        // player may be dead and despawned before the fuse ends.
        FortificationManager manager = FortificationManager.Instance;

        if (manager == null)
        {
            return;
        }

        manager.ObserversWorldGrenadeVisual(origin, velocity, thrown, remainingFuse);
        manager.RunPersistentEffect(
            ServerGrenadeFuse(origin, velocity, thrown, AssignedTeam, remainingFuse));
    }

    // Real frame time for BOTH stepping and the fuse clock, matching the
    // client visual exactly — a fixed 0.02 step per frame ran the fuse at
    // several times real speed on fast machines, detonating mid-flight.
    private System.Collections.IEnumerator ServerGrenadeFuse(Vector3 position, Vector3 velocity,
        GrenadeType grenadeType, Team throwerTeam, float fuseSeconds)
    {
        float elapsed = 0f;
        bool resting = false;
        bool harmless = grenadeType == GrenadeType.Smoke || grenadeType == GrenadeType.Flare || grenadeType == GrenadeType.Gas, seen = harmless; // (against gas they put their masks on)

        while (elapsed < fuseSeconds)
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);

            if (!resting)
            {
                resting = GrenadeArc.Step(ref position, ref velocity, deltaTime);
            }

            // The men in a bunker see it lie there.
            if (!seen && (resting || fuseSeconds - elapsed < 0.8f))
            {
                seen = true;
                if (GarrisonManager.Instance != null) GarrisonManager.Instance.ServerGrenadeNear(position, fuseSeconds - elapsed, throwerTeam);
            }

            elapsed += deltaTime;
            yield return null;
        }

        ServerExplode(position, grenadeType, throwerTeam);
    }

    // How much of him the blast can see, 0 to 1: that much of it hurts him
    // (BodyExposure: his outline in points, as he stands, crouches or lies).
    private static readonly RaycastHit[] blastHits = new RaycastHit[16];

    public static float BlastExposure(Vector3 blast, Vector3 feet, BodyStance stance)
    {
        // A grenade lies on the ground: the first clod is no cover.
        Vector3 raised = blast + Vector3.up * 0.15f;
        if (!BlastBlocked(blast, raised)) blast = raised;

        Vector3 way = feet - blast;
        way.y = 0f;
        Vector3 aside = way.sqrMagnitude > 0.001f ? Vector3.Cross(Vector3.up, way.normalized) : Vector3.right;
        float seen = 0f;

        foreach (BodyExposure.Point point in BodyExposure.Points)
        {
            (float side, float height) = BodyExposure.At(point, stance);
            if (!BlastBlocked(blast, feet + aside * side + Vector3.up * height)) seen += point.share;
        }

        return Mathf.Min(seen, 1f);
    }

    private static bool BlastBlocked(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 0.05f) return false;
        int hitCount = Physics.RaycastNonAlloc(from, delta / distance, blastHits, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int h = 0; h < hitCount; h++)
        {
            // Bodies are not cover: a teammate standing in the way must not
            // shield you from a blast.
            Collider met = blastHits[h].collider;

            if (met.GetComponentInParent<PlayerNetworkSetup>() == null && met.GetComponentInParent<HealthComponent>() == null && met.GetComponentInParent<GarrisonBody>() == null)
            {
                return true;
            }
        }

        return false;
    }

    // The user's number: more than anyone has, health and downed health together. Only an
    // elite Sentry on morphine is not dead at once but goes down.
    private const float DirectHitDamage = 575f;

    // What a blast does to a man standing there. Within directHit metres of any
    // part of him he is dead whatever is left of him, unless there is something
    // solid between. (A shell that comes down on him goes off at his head: by
    // the distance to his feet alone that would only have wounded him.)
    private static float BlastDamage(Vector3 position, float radius, float maxDamage, Vector3 feet, float directHit, BodyStance stance)
    {
        const float height = 1.8f;
        float distance = Vector3.Distance(feet, position);

        if (distance > radius + height)
        {
            return 0f;
        }

        Vector3 nearest = feet + Vector3.up * Mathf.Clamp(position.y - feet.y, 0f, height);
        float exposure = BlastExposure(position, feet, stance);

        if (exposure > 0f && Vector3.Distance(nearest, position) <= directHit)
        {
            return DirectHitDamage;
        }

        float damage = maxDamage * Mathf.Max(0f, 1f - distance / radius) * exposure;
        return damage > 0f ? damage * FortificationManager.BlastThroughWalls(position, feet) : 0f;
    }

    // May run after this player has been despawned (see the manager's
    // persistent-effect note), so every visual goes out through the manager
    // and anything that talks back to the thrower is null-guarded.
    // What the kill feed calls a grenade death.
    private static string GrenadeKillLabel(GrenadeType grenadeType)
    {
        switch (grenadeType)
        {
            case GrenadeType.Stick: return "Stick grenade";
            case GrenadeType.Incendiary: return "Incendiary";
            default: return grenadeType + " grenade";
        }
    }

    // What a grenade or a shell does to people: the thrower's side is spared
    // but not himself. thrower may be gone by now (null or despawned).
    public static void ServerBlast(Vector3 position, float radius, float maxDamage, Team throwerTeam, PlayerNetworkSetup thrower, string killLabel, float directHit = 0f)
    {
        Vector3 BlastPush(Vector3 feet) => SoldierRagdoll.PushFor(RagdollCause.Blast, feet - position,
            RagdollRules.BlastStrength(Vector3.Distance(feet, position), radius, directHit > 0f));

        foreach (PlayerNetworkHealth target in FindObjectsByType<PlayerNetworkHealth>())
        {
            PlayerNetworkSetup targetSetup = target.GetComponent<PlayerNetworkSetup>();

            if (targetSetup == null || (targetSetup.AssignedTeam == throwerTeam && targetSetup != thrower))
            {
                continue;
            }

            BodyStance stance = target.IsDowned ? BodyStance.Down : SoldierPoseRules.IsCrouching(targetSetup.PoseBits) ? BodyStance.Crouched : BodyStance.Standing;
            float damage = BlastDamage(position, radius, maxDamage, target.transform.position, directHit, stance);

            if (damage <= 0f)
            {
                continue;
            }

            bool landed = target.ServerCanTakeDamage;
            target.ServerNotePush(BlastPush(target.transform.position), false);
            bool killed = target.ServerTakeDamage(damage, position, thrower, killLabel, DamageType.Explosive);

            // Self-damage is real, but it should not read as "you hit
            // someone" on your own screen. A spawn-protected target took
            // nothing, so it gets no marker either.
            if (landed && thrower != null && targetSetup != thrower)
            {
                thrower.ServerReportHit(target.ServerLanded, killed, false);
            }
        }

        // Practice dummies run the older HealthComponent rather than the
        // networked one, so without this a grenade landing among them does
        // nothing at all — and gives the thrower no damage numbers.
        foreach (HealthComponent dummy in FindObjectsByType<HealthComponent>())
        {
            if (dummy.GetComponentInParent<PlayerNetworkSetup>() != null || dummy.IsDead)
            {
                continue;
            }

            PlayerTeam dummyTeam = dummy.GetComponentInParent<PlayerTeam>();

            if (dummyTeam != null && dummyTeam.team == throwerTeam)
            {
                continue;
            }

            float dummyDamage = BlastDamage(position, radius, maxDamage, dummy.transform.position, directHit, BodyStance.Standing);

            if (dummyDamage <= 0f)
            {
                continue;
            }

            bool dummyKilled = dummy.TakeDamage(dummyDamage);

            if (thrower != null)
            {
                thrower.ServerReportHit(dummyDamage, dummyKilled, false);
            }
        }

        // Garrison soldiers at the bunker windows: a grenade through the
        // window is the way to clear one.
        if (GarrisonManager.Instance != null)
        {
            GarrisonManager.Instance.ServerBlast(position, radius, throwerTeam, (feet, stance) => BlastDamage(position, radius, maxDamage, feet, directHit, stance), BlastPush, (garrisonDamage, garrisonKilled) =>
            {
                if (thrower != null)
                {
                    thrower.ServerReportHit(garrisonDamage, garrisonKilled, false);
                }
            });
        }

        // The jolt carries well past the lethal radius — you feel a shell
        // land near you long before it could have hurt you.
        ServerApplyBlastShake(position, radius * 1.6f, throwerTeam);
    }

    private void ServerExplode(Vector3 position, GrenadeType grenadeType, Team throwerTeam)
    {
        FortificationManager manager = FortificationManager.Instance;
        bool smoke = grenadeType == GrenadeType.Smoke;

        // No burst at all: the can opens and lets it out.
        if (grenadeType == GrenadeType.Gas)
        {
            if (manager != null) manager.ServerReleaseGas(position, throwerTeam, this);
            return;
        }

        if (manager != null)
        {
            // The dead who lie there are thrown about by what bursts.
            bool bursts = grenadeType == GrenadeType.Frag || grenadeType == GrenadeType.Stick || grenadeType == GrenadeType.Bundle;
            manager.ObserversWorldExplosionFx(position, smoke, bursts ? grenadeDamageRadius : 0f, grenadeType == GrenadeType.Bundle);
        }

        if (smoke)
        {
            // The garrison shoots badly through it.
            SmokeField.Add(position, SmokeRules.Grenade);
            return;
        }

        if (grenadeType == GrenadeType.Flare)
        {
            // No damage — it pops and burns where it landed, revealing anyone
            // who walks through for as long as it lasts. A small upward kick
            // so it sits above the dirt rather than inside it.
            if (manager != null)
            {
                manager.ServerRunFlare(position + Vector3.up * 0.5f, Vector3.up * 3f, throwerTeam,
                    flareBurnSeconds, grenadeFlareSpotRadius);
            }

            return;
        }

        // Frag / Stick / Incendiary: radial damage with linear falloff.
        // Teammates are spared — but the thrower is NOT: your own grenade at
        // your feet hurts you. Stick trades power for coverage: double the
        // area (radius x1.41) at reduced damage.
        float radius = grenadeDamageRadius;
        float maxDamage = grenadeMaxDamage;

        if (grenadeType == GrenadeType.Stick)
        {
            radius *= 1.41f;
            maxDamage *= 0.6f;
        }

        // The bundle: nearly a mortar shell, and hard on what is built.
        bool bundle = grenadeType == GrenadeType.Bundle;

        if (bundle)
        {
            radius = BundleRules.BlastRadius;
            maxDamage = BundleRules.MaxDamage;
        }

        // Incendiary's threat is the lingering fire, not the blast.
        if (grenadeType == GrenadeType.Incendiary)
        {
            maxDamage *= 0.2f;
        }

        ServerBlast(position, radius, maxDamage, throwerTeam, this, GrenadeKillLabel(grenadeType), bundle ? BundleRules.DirectHit : 0f);

        // Down in a dugout the ground over it stays; the enemy's falls in, and buries the fire.
        bool below = FortificationManager.InADugout(position, out _);

        if (TerrainDigManager.Instance != null && !below)
        {
            if (bundle) TerrainDigManager.Instance.ServerAddCrater(position, BundleRules.CraterScale); else TerrainDigManager.Instance.ServerAddCrater(position);
        }

        if (manager != null)
        {
            manager.ServerDamageStructuresInRadius(position, bundle ? BundleRules.StructureRadius : radius, bundle ? BundleRules.StructureDamage : maxDamage, DamageType.Explosive, throwerTeam, this);

            if (manager.ServerBlowUpDugout(position, grenadeType, throwerTeam, this))
            {
                return;
            }
        }

        // Incendiary leaves a burning patch: contact damage plus a burn
        // debuff that halves all healing.
        if (grenadeType == GrenadeType.Incendiary && manager != null)
        {
            manager.RunPersistentEffect(ServerFireCreep(position, throwerTeam, fireCreepRadius, fireCreepDuration, 0f));
            manager.ObserversWorldFireFx(position, fireCreepRadius, fireCreepDuration, throwerTeam);
        }
    }

    // What his flamethrower leaves on the ground: a fire grenade's fire, a smaller one (FlameRules).
    public void ServerLayFlames(Vector3 position)
    {
        FortificationManager manager = FortificationManager.Instance;

        if (IsServerInitialized && manager != null)
        {
            manager.RunPersistentEffect(ServerFireCreep(position, AssignedTeam, FlameRules.PoolRadius, FlameRules.PoolSeconds, FlameRules.InThePool));
            manager.ObserversWorldFireFx(position, FlameRules.PoolRadius, FlameRules.PoolSeconds, AssignedTeam);
        }
    }

    [Header("Incendiary Fire Creep")]
    public float fireCreepRadius = 4.47f;
    public float fireCreepDuration = 10f;
    public float fireCreepDamagePerSecond = 10f;
    public float burnDebuffDuration = 5f;

    [Tooltip("Vertical distance between a player's feet and the fire beyond which it cannot ignite them.")]
    public float fireCreepMaxHeight = 2f;

    // pins: how badly whoever stands in it is suppressed, twice a second.
    private System.Collections.IEnumerator ServerFireCreep(Vector3 position, Team throwerTeam, float radius, float seconds, float pins)
    {
        int litBy = OwnerId; // he may be gone before it is out
        float elapsed = 0f;
        const float tick = 0.5f;
        float tickTimer = 0f;
        FireField fire = FireField.Add(position, radius, seconds, throwerTeam);

        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            tickTimer += Time.deltaTime;

            if (tickTimer >= tick)
            {
                tickTimer = 0f;

                foreach (PlayerNetworkHealth target in FindObjectsByType<PlayerNetworkHealth>())
                {
                    PlayerNetworkSetup targetSetup = target.GetComponent<PlayerNetworkSetup>();

                    if (targetSetup == null || (targetSetup.AssignedTeam == throwerTeam && targetSetup != this))
                    {
                        continue;
                    }

                    // Touching the fire ignites you: the DOT (and halved
                    // healing) lingers for the full burn duration after you
                    // leave, refreshed while you stay inside. Fire lies on
                    // the ground, so a player a floor above or below it is
                    // out of reach, and so is one behind a wall.
                    if (fire.Burns(target.transform.position, fireCreepMaxHeight))
                    {
                        // Attributed to this player so the burn DOT's damage
                        // still shows hit markers back on their screen.
                        target.ServerIgnite(fireCreepDamagePerSecond, burnDebuffDuration,
                            targetSetup == this ? null : this);

                        if (pins > 0f && target.State == PlayerLifeState.Alive && targetSetup != this)
                        {
                            targetSetup.ServerNotifySuppression(PlayerSuppression.FireOf(litBy), pins);
                        }
                    }
                }

                // The men at the bunker windows burn by the same rule.
                if (GarrisonManager.Instance != null)
                {
                    GarrisonManager.Instance.ServerIgniteNear(fire, fireCreepMaxHeight,
                        fireCreepDamagePerSecond, burnDebuffDuration, throwerTeam,
                        (burn, killed) => ServerReportHit(burn, killed, false));
                }

                if (FortificationManager.Instance != null)
                {
                    FortificationManager.Instance.ServerDamageStructuresInRadius(
                        position, radius, DamageRules.GroundFireOnStructures * tick, DamageType.Fire, throwerTeam, this);
                }
            }

            yield return null;
        }
    }

    // Explosion, fire and crate visuals deliberately live on
    // FortificationManager instead of here — an RPC on this object cannot
    // fire once the player has despawned, which is exactly when a grenade
    // thrown just before dying needs to go off.

    // ---- Throwable supply crates (gadget slots) ----
    // Support's ammo crate and Medic's med kit are thrown like a grenade;
    // where the box lands, a completed AOE crate structure appears (replacing
    // that player's previous one).

    public const float CrateThrowSeconds = 5f; // from one supply box to the next
    private float serverNextCrateThrowTime;

    [ServerRpc]
    public void RequestThrowSupplyCrate(Vector3 origin, Vector3 velocity, FortificationType crateType)
    {
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (health != null && health.State != PlayerLifeState.Alive)
        {
            return;
        }

        if (!FortificationManager.IsDeployableCrate(crateType) || crateType == FortificationType.Mortar)
        {
            return;
        }

        // Only a player actually carrying that equipment can throw it.
        EquipmentType required = EquipmentForCrate(crateType);

        if (AssignedEquipment1 != required && AssignedEquipment2 != required)
        {
            return;
        }

        if (!ServerValidation.IsFinite(origin) || !ServerValidation.IsFinite(velocity))
        {
            return;
        }

        if (Time.time < serverNextCrateThrowTime || Vector3.Distance(origin, transform.position) > 4f)
        {
            return;
        }

        serverNextCrateThrowTime = Time.time + CrateThrowSeconds;
        velocity = Vector3.ClampMagnitude(velocity, 16f);

        // Hosted on the manager: a crate whose thrower despawns mid-flight
        // would otherwise never finalise, leaving a registered, invisible
        // crate dispensing supplies forever at its last airborne position.
        FortificationManager manager = FortificationManager.Instance;

        if (manager == null)
        {
            return;
        }

        manager.ObserversWorldCrateVisual(origin, velocity, crateType);
        manager.RunPersistentEffect(ServerCrateLanding(origin, velocity, crateType));
    }

    // Which carried equipment lets you throw a given deployable.
    public static EquipmentType EquipmentForCrate(FortificationType crateType)
    {
        switch (crateType)
        {
            case FortificationType.AmmoCrate: return EquipmentType.AmmoCrate;
            case FortificationType.Toolbox: return EquipmentType.Toolbox;
            default: return EquipmentType.MedicalKit;
        }
    }

    // Which deployable a piece of equipment throws, if any.
    public static FortificationType? CrateForEquipment(EquipmentType equipment)
    {
        switch (equipment)
        {
            case EquipmentType.AmmoCrate: return FortificationType.AmmoCrate;
            case EquipmentType.MedicalKit: return FortificationType.MedCrate;
            case EquipmentType.Toolbox: return FortificationType.Toolbox;
            default: return null;
        }
    }


    private System.Collections.IEnumerator ServerCrateLanding(Vector3 position, Vector3 velocity, FortificationType crateType)
    {
        FortificationManager manager = FortificationManager.Instance;

        if (manager == null)
        {
            yield break;
        }

        // The crate starts dispensing the moment it leaves your hand; its
        // AOE follows the flying box.
        int crateId = manager.ServerCreateThrownCrate(crateType, position, AssignedTeam, OwnerId);

        if (crateId < 0)
        {
            yield break;
        }

        float elapsed = 0f;
        bool resting = false;

        while (!resting && elapsed < 4f)
        {
            float deltaTime = Mathf.Min(Time.deltaTime, 0.05f);
            resting = GrenadeArc.Step(ref position, ref velocity, deltaTime, false);
            elapsed += deltaTime;
            manager.ServerMoveThrownCrate(crateId, position);
            yield return null;
        }

        manager.ServerFinalizeThrownCrate(crateId, position);
    }

    // Server: mark this player as spotted for the given team.
    public void ServerApplySpotted(Team spottingTeam)
    {
        syncSpottedByTeam.Value = spottingTeam;
        syncSpotPulse.Value = syncSpotPulse.Value + 1;
        spottedRemaining = spotDuration;
    }

    // The flare's own light and arc live in FlareVisual, spawned by the
    // fortification manager so it outlives whoever fired it.

    // Teammate's name over their head, so friends can tell who is who.
    // Teammates only, and only in range: enemies never get a tag. From OwnerHud.
    public void DrawTeammateNameTag()
    {
        if (IsOwner || AssignedTeam == Team.Neutral || AssignedTeam != ClassSelectHud.LastKnownTeam || TestRange.On)
        {
            return;
        }

        PlayerNetworkHealth targetHealth = GetComponent<PlayerNetworkHealth>();

        if (targetHealth != null && targetHealth.IsDead)
        {
            return;
        }

        Camera viewer = LocalPlayerCamera;

        if (viewer == null || !viewer.isActiveAndEnabled)
        {
            return;
        }

        if (Vector3.Distance(viewer.transform.position, transform.position) > nameTagRange)
        {
            return;
        }

        Vector3 screenPoint = viewer.WorldToScreenPoint(transform.position + Vector3.up * 2.05f);

        if (screenPoint.z <= 0f)
        {
            return;
        }

        if (nameTagStyle == null)
        {
            nameTagStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
        }

        Matrix4x4 previousMatrix = GUI.matrix;
        GuiScale.Begin();

        float x = screenPoint.x / GuiScale.Factor;
        float y = (Screen.height - screenPoint.y) / GuiScale.Factor;
        Rect rect = new Rect(x - 90f, y - 12f, 180f, 22f);
        string label = PlayerName;

        nameTagStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), label, nameTagStyle);

        nameTagStyle.normal.textColor = new Color(0.55f, 0.75f, 1f);
        GUI.Label(rect, label, nameTagStyle);
        GUI.matrix = previousMatrix;
    }

    // Red mark over this player for enemies of the spotting team, through
    // walls (SpotMarks asks for it).
    private void ShowSpotMark()
    {
        if (spottedRemaining <= 0f || IsOwner)
        {
            return;
        }

        if (ClassSelectHud.LastKnownTeam != syncSpottedByTeam.Value)
        {
            return;
        }

        PlayerNetworkHealth targetHealth = GetComponent<PlayerNetworkHealth>();

        if (targetHealth != null && targetHealth.IsDead)
        {
            return;
        }

        SpotMarks.Show(transform.position, AssignedClass);
    }

    // Who he is, for what he threw or called down to be credited to when his body
    // is gone already. Plain fields: a synced one is empty by then.
    private NetworkConnection serverOwner;
    public int ServerClientId { get; private set; } = -1;
    public string ServerName { get; private set; } = "";
    public string ServerPhotoName { get; private set; } = "";
    public Team ServerSide { get; private set; } = Team.Neutral;

    // Still in the game (alive, dead or on the deploy screen).
    public bool ServerStillPlays => serverOwner != null && serverOwner.IsActive;

    public override void OnStartServer()
    {
        base.OnStartServer();

        Team team = pendingTeam;

        if (team == Team.Neutral)
        {
            // Fallback for spawns that bypassed ClassSpawnManager.
            team = serverTeamAssignCounter % 2 == 0 ? Team.AlliedPowers : Team.CentralPowers;
            serverTeamAssignCounter++;
        }

        syncTeam.Value = team;
        syncClass.Value = pendingClass;
        syncWeapon.Value = pendingWeapon;
        syncGrenade.Value = pendingGrenade;
        syncEquipment1.Value = pendingEquipment1;
        syncEquipment2.Value = pendingEquipment2;
        syncDigTool.Value = pendingDigTool;

        foreach (int slot in GrenadeSlots)
        {
            GrenadeCount(slot).Value = LoadoutData.MaxGrenades(slot, Kit, grenadesPerLife);
        }

        syncBandagesLeft.Value = FieldKitRules.BandagesPerLife;
        syncAmmoPouchesLeft.Value = FieldKitRules.AmmoPouchCharges;
        syncMorphinesLeft.Value = Carries(EquipmentType.Morphine) ? BoostRules.MorphinesPerLife : 0;
        syncPlayerName.Value = pendingName ?? JoinAuthenticator.GetPlayerName(Owner);
        syncSoldierSeed.Value = Random.Range(1, int.MaxValue);

        if (TeamTicketManager.Instance != null && Owner != null && Owner.IsValid)
        {
            TeamTicketManager.Instance.ServerTrackPlayer(Owner.ClientId, syncPlayerName.Value, team);
        }

        ApplyTeam(team);
        ApplyClass();

        serverOwner = Owner;
        ServerClientId = Owner != null && Owner.IsValid ? Owner.ClientId : -1;

        if (ServerClientId >= 0 && FortificationManager.Instance != null)
        {
            FortificationManager.Instance.ServerNoteClass(ServerClientId, team, AssignedClass == PlayerClass.Officer);
            FortificationManager.Instance.ServerMortarOwnerIn(this);
        }

        ServerName = syncPlayerName.Value;
        ServerPhotoName = KillPhotoRules.Name(Soldier.Rank, ServerName);
        ServerSide = team;
    }

    public override void OnStopClient()
    {
        base.OnStopClient();
        OnThisScreen.Remove(this);
        SpotMarks.Gather -= ShowSpotMark;
    }

    // Every player there is here, the own one too.
    public static readonly System.Collections.Generic.List<PlayerNetworkSetup> OnThisScreen = new System.Collections.Generic.List<PlayerNetworkSetup>();

    public override void OnStartClient()
    {
        base.OnStartClient();
        if (!OnThisScreen.Contains(this)) OnThisScreen.Add(this);
        SpotMarks.Gather += ShowSpotMark;

        if (!IsServerInitialized)
        {
            spotPulseAtStart = syncSpotPulse.Value;
            spottedRemaining = 0f;
        }

        ApplyTeam(syncTeam.Value);
        ApplyClass();

        // Footsteps for everyone, driven from replicated movement.
        if (!FrontAmbience.Headless && GetComponent<FootstepAudio>() == null)
        {
            gameObject.AddComponent<FootstepAudio>();
        }

        if (IsOwner)
        {
            // Remember the team so the spawn selector on the next death knows
            // which objectives are friendly.
            ClassSelectHud.LastKnownTeam = syncTeam.Value;

            if (remoteBody != null)
            {
                remoteBody.SetActive(false);
            }

            WireLocalPlayerUI();

            // Hands and weapon motion in first person (not on headless
            // servers or bots, which never draw).
            if (!Application.isBatchMode && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null
                && GetComponent<FirstPersonView>() == null)
            {
                gameObject.AddComponent<FirstPersonView>();
            }

            // The viewer's team is now known (and may differ from last life):
            // every player already in the world re-checks its enemy boost.
            RefreshAllEnemyContrast();
            return;
        }

        if (cameraRoot != null)
        {
            cameraRoot.SetActive(false);
        }

        foreach (Behaviour behaviour in ownerOnlyBehaviours)
        {
            if (behaviour != null)
            {
                behaviour.enabled = false;
            }
        }
    }

    private void ApplyTeam(Team team)
    {
        PlayerTeam localTeam = GetComponent<PlayerTeam>();

        if (localTeam != null)
        {
            localTeam.team = team;
        }

        if (remoteBody == null)
        {
            return;
        }

        if (useSoldierModelFromDummies && !soldierModelCreated && !(NetworkObject != null && IsOwner) && !MayBuildNow())
        {
            bodyWaits = true;
            ShowCapsule(false);
            return;
        }

        BuildBody(team);
    }

    // Soldiers are dressed two a frame, 5 ms each: whoever joined a match of 64, or saw them all
    // come up as the round began, had them all in one, a third of a second. Meanwhile there is
    // nothing to see of the others. Whoever needs a man's body at once calls EnsureBody.
    private const int BuiltAtOnce = 2;
    private static int builtOn = -1, builtNow;
    private bool bodyWaits;

    private static bool MayBuildNow()
    {
        if (builtOn != Time.frameCount)
        {
            builtOn = Time.frameCount;
            builtNow = 0;
        }

        return builtNow++ < BuiltAtOnce;
    }

    public void EnsureBody()
    {
        if (bodyWaits)
        {
            bodyWaits = false;
            ShowCapsule(true);
            BuildBody(syncTeam.Value);
        }
    }

    private void ShowCapsule(bool show)
    {
        if (remoteBody != null && remoteBody.TryGetComponent(out MeshRenderer capsule))
        {
            capsule.enabled = show;
        }
    }

    private void BuildBody(Team team)
    {
        bodyWaits = false;

        if (useSoldierModelFromDummies)
        {
            EnsureSoldierModel(team);
        }

        if (!soldierModelCreated)
        {
            // Capsule fallback: tint only the capsule's own renderer, never a
            // cloned soldier model.
            Renderer bodyRenderer = remoteBody.GetComponent<Renderer>();

            if (bodyRenderer != null)
            {
                bodyRenderer.material.color = team == Team.AlliedPowers ? alliedBodyColor : centralBodyColor;

                if (boostEnemyContrast)
                {
                    RegisterEnemyContrast(bodyRenderer.gameObject, team);
                }
            }
        }
    }

    // Enemy contrast: boosts saturation/brightness on the target's renderers
    // when — from THIS viewer's perspective — the target is an enemy. Purely
    // a local visual tweak; never touches shared materials or replicated
    // state.
    //
    // It is re-evaluated, not applied once: the viewer's team is only known
    // once their own player spawns (spawn order is not guaranteed, and they
    // may sit on the deploy screen for a while), and it can change on any
    // respawn via CHANGE TEAM. Every time the local player spawns, all
    // existing players re-check, applying or reverting the boost.
    private GameObject contrastRoot;
    private Team contrastTeam;
    private bool contrastApplied;
    private readonly System.Collections.Generic.List<Material> contrastMaterials = new System.Collections.Generic.List<Material>();
    private readonly System.Collections.Generic.List<string> contrastProperties = new System.Collections.Generic.List<string>();
    private readonly System.Collections.Generic.List<Color> contrastOriginals = new System.Collections.Generic.List<Color>();

    private void RegisterEnemyContrast(GameObject visualRoot, Team targetTeam)
    {
        if (contrastApplied)
        {
            RevertRendererContrast();
        }

        contrastRoot = visualRoot;
        contrastTeam = targetTeam;
        RefreshEnemyContrast();
    }

    private void RefreshEnemyContrast()
    {
        if (!boostEnemyContrast || contrastRoot == null || IsOwner)
        {
            return;
        }

        Team? viewerTeam = FindLocalViewerTeam();

        bool shouldBoost = viewerTeam.HasValue
            && viewerTeam.Value != Team.Neutral
            && contrastTeam != Team.Neutral
            && viewerTeam.Value != contrastTeam;

        if (shouldBoost == contrastApplied)
        {
            return;
        }

        if (shouldBoost)
        {
            BoostRendererContrast(contrastRoot);
        }
        else
        {
            RevertRendererContrast();
        }
    }

    // His own colours again, for the body he leaves (FallenBodies): the boost
    // marks living enemies.
    public void DropEnemyContrast()
    {
        if (contrastApplied)
        {
            RevertRendererContrast();
        }

        contrastRoot = null;
    }

    private static void RefreshAllEnemyContrast()
    {
        foreach (PlayerNetworkSetup setup in FindObjectsByType<PlayerNetworkSetup>())
        {
            setup.RefreshEnemyContrast();
        }
    }

    private void RevertRendererContrast()
    {
        for (int i = 0; i < contrastMaterials.Count; i++)
        {
            if (contrastMaterials[i] != null)
            {
                contrastMaterials[i].SetColor(contrastProperties[i], contrastOriginals[i]);
            }
        }

        contrastMaterials.Clear();
        contrastProperties.Clear();
        contrastOriginals.Clear();
        contrastApplied = false;
    }

    // The local player's team, or null before they have spawned.
    public static Team? LocalViewerTeam()
    {
        return FindLocalViewerTeam();
    }

    // An enemy's colour with this prefab's contrast boost.
    public Color BoostedEnemyColour(Color original)
    {
        Color.RGBToHSV(original, out float hue, out float saturation, out float value);
        saturation = Mathf.Clamp01(saturation * enemyContrastSaturationMultiplier + enemyContrastSaturationAdd);
        value = Mathf.Clamp01(value * enemyContrastValueMultiplier + enemyContrastValueAdd);
        Color boosted = Color.HSVToRGB(hue, saturation, value);
        boosted.a = original.a;
        return boosted;
    }

    // What an elite wears has no texture, only plain colours, and those are how his side is
    // known: brighter, but of the same hue (the full boost made grey cloth mint green).
    public static Color BoostedEliteColour(Color original)
    {
        Color.RGBToHSV(original, out float hue, out float saturation, out float value);
        Color boosted = Color.HSVToRGB(hue, saturation, Mathf.Clamp01(value * 1.3f + 0.03f));
        boosted.a = original.a;
        return boosted;
    }

    private static Team? FindLocalViewerTeam()
    {
        foreach (PlayerNetworkSetup setup in FindObjectsByType<PlayerNetworkSetup>())
        {
            if (setup.IsOwner)
            {
                return setup.AssignedTeam;
            }
        }

        return null;
    }

    private void BoostRendererContrast(GameObject visualRoot)
    {
        foreach (Renderer renderer in visualRoot.GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = renderer.materials; // instantiates per-renderer copies
            bool elite = SoldierKit.IsEliteWear(renderer.transform, visualRoot.transform);

            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];

                string colorProperty = material.HasProperty("_BaseColor") ? "_BaseColor"
                    : material.HasProperty("_Color") ? "_Color" : null;

                if (colorProperty == null)
                {
                    continue;
                }

                Color original = material.GetColor(colorProperty);
                material.SetColor(colorProperty, elite ? BoostedEliteColour(original) : BoostedEnemyColour(original));

                contrastMaterials.Add(material);
                contrastProperties.Add(colorProperty);
                contrastOriginals.Add(original);
            }

            renderer.materials = materials;
        }

        contrastApplied = true;
    }

    // The scene dummies already carry fully set up soldier rigs from the WW1
    // asset pack, including bone-attached hitboxes. Clone the rig of a dummy
    // on the matching team under RemoteBody so remote players show the right
    // uniform and take hitbox-multiplied damage.
    private void EnsureSoldierModel(Team team)
    {
        if (soldierModelCreated)
        {
            return;
        }

        HealthComponent dummySource = FindDummySource(team);

        if (dummySource == null)
        {
            return;
        }

        // The non-uniform capsule scale compensation below has to live on a
        // wrapper that never rotates. Rotating the same transform that also
        // carries a non-uniform scale (the downed pose does exactly this)
        // shears the model — reported as bodies going short and wide when
        // downed. The rig itself gets its own scale of (1,1,1) and is what
        // rotates for the downed pose.
        GameObject scaleAnchor = new GameObject("SoldierModel");
        scaleAnchor.transform.SetParent(remoteBody.transform, false);

        // Clone the WHOLE dummy so the skinned meshes keep their bone
        // references (skeleton and LOD meshes are separate siblings; cloning
        // only one of them leaves the copy skinned to the original dummy).
        using FrameCosts.Taken whole = FrameCosts.Of("soldier");
        FrameCosts.Taken part = FrameCosts.Of("  his rig copied");
        // Switched off meanwhile, so that none of the dummy's scripts wakes up in the copy:
        // its health script looked through every collider of every player.
        scaleAnchor.SetActive(false);
        GameObject clone = Instantiate(dummySource.gameObject, scaleAnchor.transform);
        clone.name = "SoldierModelRig";
        clone.SetActive(true);

        // Strip the dummy's gameplay from the copy — the player's networked
        // components own all of that.
        DestroyImmediate(clone.GetComponent<HealthComponent>());

        PlayerTeam cloneTeam = clone.GetComponent<PlayerTeam>();

        if (cloneTeam != null)
        {
            DestroyImmediate(cloneTeam);
        }

        foreach (DownedWorldMarker marker in clone.GetComponentsInChildren<DownedWorldMarker>(true))
        {
            DestroyImmediate(marker.gameObject);
        }

        // One of the dummies has a reviving script on it from before there
        // were players: it would hide the medic's prompt.
        foreach (ReviveInteractor leftOver in clone.GetComponentsInChildren<ReviveInteractor>(true))
        {
            DestroyImmediate(leftOver);
        }

        soldierModelHelmet = clone.GetComponentInChildren<HelmetPopOff>(true);

        // Knocked off by a headshot, it lies where it fell until he is
        // revived (RestoreHelmet) or his body goes.
        if (soldierModelHelmet != null)
        {
            soldierModelHelmet.autoReset = false;
        }

        // Any OTHER rigidbodies in the copy would fall or fight the player's
        // movement, so the hitbox colliders join RemoteBody's kinematic
        // rigidbody as a compound. The helmet keeps its own rigidbody —
        // HelmetPopOff holds it kinematic while attached and only frees it
        // for the pop-off launch, so it never fights player movement.
        foreach (Rigidbody body in clone.GetComponentsInChildren<Rigidbody>(true))
        {
            if (soldierModelHelmet != null && soldierModelHelmet.helmet != null
                && body.transform == soldierModelHelmet.helmet)
            {
                continue;
            }

            DestroyImmediate(body);
        }

        scaleAnchor.SetActive(true);
        part.Dispose();

        // RemoteBody is scaled and offset for the capsule; counteract both so
        // the soldier stands at the player's feet with its authored scale.
        // The compensation goes on the non-rotating anchor, not the rig.
        Transform cloneTransform = clone.transform;
        Vector3 parentScale = remoteBody.transform.lossyScale;
        Vector3 sourceScale = dummySource.transform.lossyScale;
        scaleAnchor.transform.localScale = new Vector3(
            parentScale.x == 0f ? 1f : sourceScale.x / parentScale.x,
            parentScale.y == 0f ? 1f : sourceScale.y / parentScale.y,
            parentScale.z == 0f ? 1f : sourceScale.z / parentScale.z);
        cloneTransform.localScale = Vector3.one;
        cloneTransform.rotation = transform.rotation;
        cloneTransform.position = transform.position;

        // The dummy's pivot is not at its feet; measure the renderers and
        // raise the clone so its lowest point sits at the player's feet.
        Bounds modelBounds = new Bounds(cloneTransform.position, Vector3.zero);
        bool hasBounds = false;

        foreach (Renderer modelRenderer in clone.GetComponentsInChildren<Renderer>(false))
        {
            if (!hasBounds)
            {
                modelBounds = modelRenderer.bounds;
                hasBounds = true;
            }
            else
            {
                modelBounds.Encapsulate(modelRenderer.bounds);
            }
        }

        if (hasBounds)
        {
            float sink = transform.position.y - modelBounds.min.y;
            cloneTransform.position += Vector3.up * sink;
        }

        // Animate the rig: assign the idle/run controller and a driver that
        // reads the player's actual movement.
        Animator rigAnimator = clone.GetComponentInChildren<Animator>(true);

        if (rigAnimator == null)
        {
            // The dummy rig ships without an Animator; add one on the rig
            // root (the subtree that owns the bones) with the soldier avatar.
            SkinnedMeshRenderer rigMesh = clone.GetComponentInChildren<SkinnedMeshRenderer>(true);

            if (rigMesh != null && soldierAvatar != null)
            {
                Transform rigRoot = rigMesh.rootBone != null ? rigMesh.rootBone : rigMesh.transform;

                while (rigRoot.parent != null && rigRoot.parent != clone.transform)
                {
                    rigRoot = rigRoot.parent;
                }

                rigAnimator = rigRoot.gameObject.AddComponent<Animator>();
                rigAnimator.avatar = soldierAvatar;
            }
        }

        // Always the soldier's own avatar: the scene dummies' Animator is
        // switched off and holds the animation pack's mannequin avatar
        // (HumanM_ModelAvatar). That one is human too but does not fit this
        // skeleton, so nothing binds: T-pose, no hand bone for the weapon.
        if (rigAnimator != null && soldierAvatar != null)
        {
            rigAnimator.avatar = soldierAvatar;
        }

        part = FrameCosts.Of("  his animator");

        if (rigAnimator != null && soldierAnimatorController != null)
        {
            rigAnimator.runtimeAnimatorController = soldierAnimatorController;
            rigAnimator.enabled = true;
            rigAnimator.Rebind();
            rigAnimator.applyRootMotion = false;
            rigAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // On the Animator's own object: the crouch IK needs OnAnimatorIK.
            soldierDriver = rigAnimator.gameObject.AddComponent<SoldierAnimationDriver>();
            soldierDriver.animator = rigAnimator;
            soldierDriver.movementRoot = transform;

            // The capsule rests on its skin, that far above the ground: the
            // soles go on the ground, not on the capsule's bottom.
            CharacterController capsule = GetComponent<CharacterController>();
            soldierDriver.groundOffset = capsule != null ? -capsule.skinWidth : 0f;
            soldierDriver.CacheRig();
            SoldierHitboxes.Fit(clone, rigAnimator);
        }
        else
        {
            Debug.LogWarning("[PlayerNetworkSetup] Soldier animation not applied. Animator: "
                + (rigAnimator != null) + ", controller: " + (soldierAnimatorController != null)
                + ", avatar: " + (soldierAvatar != null));
        }

        // The rig's hitboxes take over bullet, revive, and zone-trigger
        // duties; hide and disable the capsule.
        MeshRenderer capsuleRenderer = remoteBody.GetComponent<MeshRenderer>();

        if (capsuleRenderer != null)
        {
            capsuleRenderer.enabled = false;
        }

        CapsuleCollider capsuleCollider = remoteBody.GetComponent<CapsuleCollider>();

        if (capsuleCollider != null)
        {
            capsuleCollider.enabled = false;
        }

        // His own look: cap, kit, mud.
        part.Dispose();
        part = FrameCosts.Of("  his kit");

        if (!FrontAmbience.Headless)
        {
            SoldierLooks looks = SoldierLookRules.Get(syncClass.Value, syncSoldierSeed.Value, true);
            looks.Tool = AssignedDigTool;
            SoldierKit.Dress(clone, rigAnimator, soldierModelHelmet != null ? soldierModelHelmet.helmet : null, team, looks, soldierDriver);
            SoldierKit.FitMask(clone, soldierModelHelmet != null ? soldierModelHelmet.helmet : null, team, this, () => MaskShows);
        }

        part.Dispose();
        soldierModelCreated = true;
        part = FrameCosts.Of("  his weapon");
        ApplyWorldWeapon();
        DressAsElite();
        part.Dispose();
        part = FrameCosts.Of("  his colours");

        if (boostEnemyContrast)
        {
            RegisterEnemyContrast(clone, team);
        }

        part.Dispose();
    }

    // What everyone else sees this soldier carry (WeaponVisuals.worldWeapons
    // and worldItems): the class weapon (the team's own rifle for the plain
    // bolt-action), the grenades, the shovel and the slot 4 and 5 equipment. The
    // driver shows whichever the synced slot says is in hand.
    private void ApplyWorldWeapon()
    {
        WeaponVisuals visuals = WeaponVisuals.Load();

        if (soldierDriver == null || visuals == null)
        {
            return;
        }

        WeaponVisuals.WorldWeapon world = visuals.GetWorld(syncWeapon.Value, syncTeam.Value);
        GameObject model = soldierDriver.SetPrimary(world);

        if (model != null)
        {
            WeaponVisuals.WeaponModel firstPerson = visuals.Get(world.weapon);

            if (firstPerson != null && firstPerson.model == world.model)
            {
                WeaponVisuals.Dress(model, firstPerson);
            }

            if (HasBayonet) Bayonet.Fix(model.transform, world.grips, syncTeam.Value);
        }

        soldierDriver.SetItem(2, visuals.GetItem(WeaponVisuals.GrenadeItemId(AssignedGrenade)));
        soldierDriver.SetItem(3, visuals.GetItem(WeaponVisuals.ToolItemId(AssignedDigTool, syncTeam.Value)));
        soldierDriver.SetItem(4, visuals.GetItem(WeaponVisuals.EquipmentItemId(AssignedEquipment1, syncTeam.Value, syncClass.Value)));
        soldierDriver.SetItem(5, visuals.GetItem(WeaponVisuals.EquipmentItemId(AssignedEquipment2, syncTeam.Value, syncClass.Value)));
    }

    private static HealthComponent FindDummySource(Team team) => GarrisonSoldierView.FindDummySource(team);

    // Applies the chosen class's stats to this instance. Runs once per
    // instance (the host reaches it from both server and client callbacks).
    private void ApplyClass()
    {
        if (classApplied)
        {
            return;
        }

        classApplied = true;

        PlayerClassDefinition definition = PlayerClasses.Get(syncClass.Value);

        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();

        if (health != null)
        {
            health.maxHealth = definition.maxHealth;
            health.ServerResetHealthToMax();
        }

        BoltActionRifle rifle = GetComponent<BoltActionRifle>();

        if (rifle != null)
        {
            // Reserve ammo is weapon-defined inside the profile.
            rifle.Weapon = syncWeapon.Value;
            rifle.ApplyWeaponProfile(PlayerClasses.Gun(syncClass.Value, syncWeapon.Value));
            ApplyWeaponViewModel(rifle, syncWeapon.Value);
        }

        ApplyWorldWeapon();

        PlayerController controller = GetComponent<PlayerController>();

        if (controller != null && !Mathf.Approximately(definition.moveSpeedMultiplier, 1f))
        {
            controller.walkSpeed *= definition.moveSpeedMultiplier;
            controller.sprintSpeed *= definition.moveSpeedMultiplier;
        }
    }

    // Re-applies the view model state (used by the item-slot system after it
    // re-enables weapon renderers on switching back to the rifle).
    public void RefreshWeaponViewModel()
    {
        BoltActionRifle rifle = GetComponent<BoltActionRifle>();

        if (rifle != null)
        {
            ApplyWeaponViewModel(rifle, syncWeapon.Value);
        }
    }

    // The default rifle's muzzle and aim pose, restored when a weapon
    // without its own model is applied.
    private bool defaultWeaponPoseCaptured;
    private Transform defaultMuzzlePoint;
    private Vector3 defaultAimPosition;
    private Vector3 defaultAimEuler;

    // Swap the held weapon model for weapons that have a dedicated view
    // model (WeaponVisuals in Resources). The default rifle model is hidden,
    // not destroyed, so weapons without an entry keep it.
    private void ApplyWeaponViewModel(BoltActionRifle rifle, WeaponId weapon)
    {
        if (rifle.weaponHolder == null)
        {
            return;
        }

        if (!defaultWeaponPoseCaptured)
        {
            defaultWeaponPoseCaptured = true;
            defaultMuzzlePoint = rifle.muzzlePoint;
            defaultAimPosition = rifle.aimWeaponLocalPosition;
            defaultAimEuler = rifle.aimWeaponLocalRotation;
        }

        Transform existing = rifle.weaponHolder.Find("WeaponViewModel");

        if (existing != null)
        {
            // Destroy waits for the end of the frame: get it out of the way
            // now so a second call in the same frame does not find it.
            existing.name = "WeaponViewModel (old)";
            existing.gameObject.SetActive(false);
            Destroy(existing.gameObject);
        }

        WeaponVisuals visuals = WeaponVisuals.Load();
        WeaponVisuals.WeaponModel entry = visuals != null ? visuals.Get(weapon) : null;

        foreach (Renderer partRenderer in rifle.weaponHolder.GetComponentsInChildren<Renderer>(true))
        {
            partRenderer.enabled = entry == null;
        }

        rifle.muzzlePoint = defaultMuzzlePoint;
        rifle.aimWeaponLocalPosition = defaultAimPosition;
        rifle.aimWeaponLocalRotation = defaultAimEuler;
        rifle.fromTheHip = entry != null && entry.grips != null && entry.grips.fromAbove;

        ScopeView scope = GetComponent<ScopeView>();

        if (entry != null && entry.scopeOverlay)
        {
            if (scope == null)
            {
                scope = gameObject.AddComponent<ScopeView>();
            }

            scope.rifle = rifle;
            scope.enabled = true;
        }
        else if (scope != null)
        {
            scope.enabled = false;
        }

        if (entry == null)
        {
            if (HasBayonet) Bayonet.Fix(rifle.weaponHolder, visuals != null ? visuals.defaultGrips : null, syncTeam.Value);
            return;
        }

        GameObject model = Instantiate(entry.model, rifle.weaponHolder);
        model.name = "WeaponViewModel";
        model.transform.localPosition = entry.modelOffset;
        model.transform.localRotation = Quaternion.identity;
        model.transform.localScale = Vector3.one * entry.modelScale;

        foreach (Collider modelCollider in model.GetComponentsInChildren<Collider>(true))
        {
            Destroy(modelCollider);
        }

        WeaponVisuals.Dress(model, entry);
        if (HasBayonet) Bayonet.Fix(model.transform, entry.grips, syncTeam.Value);

        // Muzzle flash and tracers start at this model's barrel tip and
        // follow it into the aim pose.
        if (entry.muzzle != Vector3.zero)
        {
            Transform muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(model.transform, false);
            muzzle.localPosition = entry.muzzle;
            rifle.muzzlePoint = muzzle;
        }

        // Each model needs its own ADS pose so the sights line up
        // (tunable on the WeaponVisuals asset in Resources).
        rifle.aimWeaponLocalPosition = entry.aimPosition;
        rifle.aimWeaponLocalRotation = entry.aimEuler;
    }

    public void MoveOwnerToTeamSpawn()
    {
        if (!IsOwner)
        {
            return;
        }

        PlayerTeam localTeam = GetComponent<PlayerTeam>();

        if (localTeam == null)
        {
            return;
        }

        Transform spawnPoint = TeamSpawnArea.GetSpawnPoint(localTeam.team);

        if (spawnPoint == null)
        {
            return;
        }

        // The CharacterController caches its position; it must be disabled
        // for a teleport to stick.
        CharacterController controller = GetComponent<CharacterController>();

        if (controller != null)
        {
            controller.enabled = false;
        }

        // Same ground check as a fresh spawn: the base points sit below the
        // terrain surface, and a teleport into the ground falls through it.
        transform.position = ClassSpawnManager.TryFindGround(spawnPoint.position, out Vector3 ground)
            ? ground
            : spawnPoint.position;
        transform.rotation = Quaternion.Euler(0f, spawnPoint.eulerAngles.y, 0f);

        if (controller != null)
        {
            controller.enabled = true;
        }
    }

    // Scene UI kept Inspector references to the pre-networking scene Player.
    // A spawned prefab cannot carry those, so the owned player assigns itself
    // into the scene UI when it spawns. Replaced per-phase as UI becomes networked.
    private void WireLocalPlayerUI()
    {
        BoltActionRifle rifle = GetComponent<BoltActionRifle>();
        PlayerTeam team = GetComponent<PlayerTeam>();
        Camera playerCamera = cameraRoot != null ? cameraRoot.GetComponent<Camera>() : null;

        ownCamera = playerCamera;

        // Everyone carries a shovel and can build/repair (hold F); placement
        // options inside are gated by class (Engineer structures, Support
        // ammo box, Medic med box).
        if (GetComponent<FortificationBuilder>() == null)
        {
            FortificationBuilder builder = gameObject.AddComponent<FortificationBuilder>();
            builder.playerCamera = playerCamera;
        }

        // The Officer's artillery; does nothing for any other class.
        if (GetComponent<StrikeCaller>() == null)
        {
            gameObject.AddComponent<StrikeCaller>().playerCamera = playerCamera;
        }

        if (GetComponent<BayonetCharge>() == null)
        {
            gameObject.AddComponent<BayonetCharge>().playerCamera = playerCamera;
        }

        if (GetComponent<MortarCrew>() == null)
        {
            gameObject.AddComponent<MortarCrew>().playerCamera = playerCamera;
            gameObject.AddComponent<MortarSpotter>();
            gameObject.AddComponent<MortarHelper>();
        }

        if (GetComponent<GasMask>() == null)
        {
            gameObject.AddComponent<GasMask>();
        }

        if (GetComponent<PauseMenu>() == null)
        {
            gameObject.AddComponent<PauseMenu>();
        }

        if (GetComponent<PlayerItemSlots>() == null)
        {
            gameObject.AddComponent<PlayerItemSlots>();
        }

        if (GetComponent<SoldierCard>() == null)
        {
            gameObject.AddComponent<SoldierCard>();
        }

        // Shared by every damage source (melee, grenades, fire, structures).
        hitMarkerUI = FindAnyObjectByType<HitMarkerUI>(FindObjectsInactive.Include);

        if (rifle != null)
        {
            rifle.hitMarkerUI = hitMarkerUI;

            AmmoUI ammoUI = FindAnyObjectByType<AmmoUI>(FindObjectsInactive.Include);
            if (ammoUI != null)
            {
                ammoUI.rifle = rifle;
            }
        }

        CrosshairUI crosshairUI = FindAnyObjectByType<CrosshairUI>(FindObjectsInactive.Include);
        if (crosshairUI != null)
        {
            crosshairUI.rifle = rifle;
            crosshairUI.playerCamera = playerCamera;
        }

        // His own, never one that is lying about in the scene.
        if (!TryGetComponent(out ReviveInteractor reviveInteractor))
        {
            reviveInteractor = gameObject.AddComponent<ReviveInteractor>();
        }

        reviveInteractor.playerCamera = playerCamera;
        reviveInteractor.localPlayerTeam = team;

        foreach (ObjectiveUI ui in FindObjectsByType<ObjectiveUI>(FindObjectsInactive.Include))
        {
            ui.localPlayerTeam = team;
        }

        foreach (ObjectiveHUDLayout ui in FindObjectsByType<ObjectiveHUDLayout>(FindObjectsInactive.Include))
        {
            ui.localPlayerTeam = team;
        }

        foreach (ObjectiveMessageUI ui in FindObjectsByType<ObjectiveMessageUI>(FindObjectsInactive.Include))
        {
            ui.localPlayerTeam = team;
        }

        foreach (TeamTicketUI ui in FindObjectsByType<TeamTicketUI>(FindObjectsInactive.Include))
        {
            ui.localPlayerTeam = team;
        }

        foreach (DownedWorldMarker marker in FindObjectsByType<DownedWorldMarker>(FindObjectsInactive.Include))
        {
            marker.localPlayerTeam = team;
            marker.playerCamera = playerCamera;
        }
    }
}
