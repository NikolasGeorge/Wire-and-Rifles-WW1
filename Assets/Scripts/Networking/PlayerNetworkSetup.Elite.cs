using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// Taking an elite's kit out of a crate (EliteRules, EliteCrate): hold Interact at it.
// The server times the hold, gives him the kit and heals him; it is his till he is dead.
// Every screen puts it on him once all of it has arrived.
public partial class PlayerNetworkSetup
{
    private readonly SyncVar<EliteKind> syncElite = new SyncVar<EliteKind>();
    private EliteKind appliedElite;
    private EliteKit eliteStats = EliteRules.Get(EliteKind.None);

    public EliteKind Elite => appliedElite;
    public EliteKit EliteStats => eliteStats;

    private float eliteHeld;
    private int eliteCrate = -1;
    private float serverEliteSince = -1f;
    private int serverEliteCrate = -1;

    // Called every frame, on every screen and the server.
    private void PutOnElite()
    {
        if (appliedElite == syncElite.Value || !classApplied)
        {
            return;
        }

        EliteKit kit = EliteRules.Get(syncElite.Value);
        WeaponId? gun = EliteRules.Gun(kit, AssignedTeam);

        // The parts of it may come one after the other.
        if ((gun != null && syncWeapon.Value != gun) || (kit.Tool != null && AssignedDigTool != kit.Tool))
        {
            return;
        }

        appliedElite = syncElite.Value;
        eliteStats = kit;
        grenadesPerLife = kit.Grenades;

        if (TryGetComponent(out PlayerNetworkHealth health))
        {
            health.maxHealth = kit.Health;
            health.ServerResetHealthToMax();
        }

        if (TryGetComponent(out BoltActionRifle rifle))
        {
            if (IsOwner)
            {
                rifle.BreakOffReload();
                rifle.ForceStopAiming();
            }

            rifle.Weapon = syncWeapon.Value;
            rifle.ApplyWeaponProfile(EliteRules.Arm(PlayerClasses.Gun(syncClass.Value, syncWeapon.Value), kit));
            ApplyWeaponViewModel(rifle, syncWeapon.Value);
        }

        ApplyWorldWeapon();
        DressAsElite();

        if (!IsOwner)
        {
            return;
        }

        if (TryGetComponent(out GasMask mask))
        {
            mask.TakeOff();
        }

        if (kit.ReviveSeconds > 0f && TryGetComponent(out ReviveInteractor medic))
        {
            medic.reviveHoldTime = kit.ReviveSeconds;
        }

        if (TryGetComponent(out PlayerItemSlots slots))
        {
            slots.KitChanged(1);
            slots.ShowKitMessage(kit.Name.ToUpperInvariant() + ": " + kit.Line, 5f);
        }
    }

    // His plates or his tank, once he has a body to put them on.
    private void DressAsElite()
    {
        if (soldierDriver != null && appliedElite != EliteKind.None && !FrontAmbience.Headless)
        {
            SoldierKit.DressElite(soldierDriver.gameObject, soldierDriver.animator, soldierModelHelmet != null ? soldierModelHelmet.helmet : null, syncTeam.Value, appliedElite, soldierDriver);
        }
    }

    // ---- The crate, on his own screen ----

    public bool AtEliteCrate => eliteCrate >= 0;

    // What stands under the crosshair while he is at one, or null; share = how far the hold is.
    public string ElitePrompt(out float share)
    {
        share = Mathf.Clamp01(eliteHeld / EliteRules.TakeSeconds);

        return eliteCrate < 0 ? null
            : "HOLD " + GameSettings.DisplayName(GameAction.Interact) + ": " + EliteRules.Get(EliteRules.For(AssignedClass)).Name.ToUpperInvariant();
    }

    private static GUIStyle eliteStyle;

    // The Sentry looks out through his visor.
    public void DrawEliteView()
    {
        if (appliedElite != EliteKind.Sentry || !IsAliveNow() || SpawnSwoop.IsPlaying)
        {
            return;
        }

        Color before = GUI.color;
        GUI.color = new Color(0.03f, 0.03f, 0.03f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height * 0.075f), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0f, Screen.height * 0.955f, Screen.width, Screen.height * 0.045f), Texture2D.whiteTexture);
        GUI.color = before;
    }

    public void DrawElitePrompt()
    {
        string words = ElitePrompt(out float share);

        if (words == null)
        {
            DrawTakePrompt();
            return;
        }

        eliteStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        var panel = new Rect(GuiScale.Width * 0.5f - 170f, GuiScale.Height * 0.62f, 340f, 40f);
        GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
        GUI.Label(new Rect(panel.x, panel.y + 4f, panel.width, 24f), words, eliteStyle);
        GuiScale.RoundedBox(new Rect(panel.x + 12f, panel.yMax - 9f, panel.width - 24f, 4f), new Color(0f, 0f, 0f, 0.6f), 2f);
        GuiScale.RoundedBox(new Rect(panel.x + 12f, panel.yMax - 9f, (panel.width - 24f) * share, 4f), new Color(0.92f, 0.74f, 0.32f, 0.95f), 2f);
        GUI.matrix = before;
    }

    private void TickEliteCrate()
    {
        bool free = !PauseMenu.IsOpen && !ChatBox.BlocksInput && !FortificationBuilder.MenuOpen && !GasMask.HandsBusy && !SpawnSwoop.IsPlaying
            && (!TryGetComponent(out PlayerItemSlots slots) || !slots.Cooking) && (!TryGetComponent(out FortificationBuilder builder) || !builder.Placing);
        int near = free ? EliteCrate.At(transform.position, IsAliveNow(), syncElite.Value) : -1;

        if (near < 0 || near != eliteCrate || !GameSettings.Held(GameAction.Interact))
        {
            eliteCrate = near;
            eliteHeld = 0f;
            return;
        }

        if (eliteHeld <= 0f)
        {
            RequestBeginElite((byte)near);
        }

        bool before = eliteHeld < EliteRules.TakeSeconds;
        eliteHeld += Time.deltaTime;

        if (before && eliteHeld >= EliteRules.TakeSeconds)
        {
            RequestTakeElite((byte)near);
        }
    }

    // ---- The server ----

    [ServerRpc]
    private void RequestBeginElite(byte crate)
    {
        serverEliteCrate = crate;
        serverEliteSince = Time.time;
    }

    [ServerRpc]
    private void RequestTakeElite(byte crate)
    {
        FortificationManager manager = FortificationManager.Instance;
        float held = serverEliteSince >= 0f && serverEliteCrate == crate ? Time.time - serverEliteSince : 0f;
        serverEliteSince = -1f;

        if (manager == null || !EliteRules.HeldLongEnough(held) || EliteCrate.At(transform.position, IsAliveNow(), syncElite.Value, 1f) != crate)
        {
            return;
        }

        manager.ServerEliteTaken(crate);
        ServerBecomeElite(EliteRules.For(AssignedClass));
        Debug.Log("[Elites] Client " + ServerClientId + " is the " + eliteStats.Name + " now (crate " + crate + ").");
    }

    // Without a crate (TestRange).
    public void ServerMakeElite() => ServerBecomeElite(EliteRules.For(AssignedClass));

    private void ServerBecomeElite(EliteKind kind)
    {
        EliteKit kit = EliteRules.Get(kind);
        if (EliteRules.Gun(kit, AssignedTeam) is WeaponId gun) syncWeapon.Value = gun;
        if (kit.Tool != null) syncDigTool.Value = kit.Tool.Value;
        syncElite.Value = kind;
        PutOnElite();

        foreach (int slot in GrenadeSlots)
        {
            GrenadeCount(slot).Value = LoadoutData.MaxGrenades(slot, Kit, grenadesPerLife);
        }

        syncBandagesLeft.Value = FieldKitRules.BandagesPerLife;
        syncAmmoPouchesLeft.Value = FieldKitRules.AmmoPouchCharges;
    }
}
