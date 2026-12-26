using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// What teammates take from him (the user, after Battlefield 4): walk up to a Medic, a
// Support or an Engineer, look at him and press Interact, and he has a bandage on, a clip
// more or two grenades (LoadoutData.Offers, FieldKitRules). It costs the other man nothing;
// the server counts for each soldier when he may again. The Engineer uses the same satchel
// himself, or hands out of it.
public partial class PlayerNetworkSetup
{
    private static readonly EquipmentType[] Shared = { EquipmentType.Bandages, EquipmentType.AmmoPouch, EquipmentType.GrenadeSatchel };
    private readonly float[] takeAgainAt = new float[3]; // by Shared; the server's, and his own

    public EquipmentType? Offers => LoadoutData.Offers(AssignedClass, Kit);

    public float TakeWait(EquipmentType what) => Mathf.Max(0f, takeAgainAt[System.Array.IndexOf(Shared, what)] - Time.time);

    private int UsualGrenades => LoadoutData.MaxGrenades(2, Kit, grenadesPerLife);
    private int WithGrenadesTaken => FieldKitRules.GrenadesAfterTaking(GrenadesIn(2), UsualGrenades, BundleRules.Taken(AssignedGrenade));

    // What he gets out of a satchel: two, or one bundle.
    public string GrenadesToTake => BundleRules.Taken(AssignedGrenade) == 1 ? "1 GRENADE" : "2 GRENADES";

    // Why he would get nothing now, as far as he knows, or null.
    public string TakeRefusal(EquipmentType what)
    {
        float wait = TakeWait(what);

        if (wait > 0f)
        {
            return "IN " + Mathf.CeilToInt(wait) + " s";
        }

        switch (what)
        {
            case EquipmentType.Bandages:
                return TryGetComponent(out PlayerNetworkHealth health) && health.IsWhole ? "HEALTH FULL" : null;
            case EquipmentType.AmmoPouch:
                BoltActionRifle rifle = OwnRifle;
                return rifle != null && (IsServerInitialized ? rifle.ServerReserveAmmo : rifle.ReserveAmmo) >= rifle.ReserveCap ? "AMMO FULL" : null;
            default:
                return WithGrenadesTaken <= GrenadesIn(2) ? "NO ROOM FOR MORE GRENADES" : null;
        }
    }

    private BoltActionRifle ownRifle;
    private BoltActionRifle OwnRifle => ownRifle != null ? ownRifle : ownRifle = GetComponentInChildren<BoltActionRifle>(true);

    // ---- On his own screen ----

    private PlayerNetworkSetup giver;
    private PlayerItemSlots takingSlots;

    // The Interact key is this mate's before it is a building's.
    public bool CanTakeNow { get; private set; }

    private void TickTaking()
    {
        giver = null;
        CanTakeNow = false;

        if (AtEliteCrate || MortarHelper.AtOne || !IsAliveNow() || PauseMenu.IsOpen || ChatBox.BlocksInput || FortificationBuilder.MenuOpen || GasMask.HandsBusy || SpawnSwoop.IsPlaying
            || (TryGetComponent(out FortificationBuilder builder) && builder.Placing))
        {
            return;
        }

        if (takingSlots == null && !TryGetComponent(out takingSlots))
        {
            return;
        }

        PlayerNetworkSetup mate = takingSlots.FindMateInReach();

        if (mate == null || !(mate.Offers is EquipmentType what))
        {
            return;
        }

        giver = mate;
        CanTakeNow = TakeRefusal(what) == null;

        if (CanTakeNow && GameSettings.Pressed(GameAction.Interact))
        {
            // His own count till the server's word comes, so that he does not ask twice.
            takeAgainAt[System.Array.IndexOf(Shared, what)] = Time.time + 1f;
            RequestTake(mate.NetworkObject);
        }
    }

    private static GUIStyle takeStyle;

    private void DrawTakePrompt()
    {
        if (giver == null || !(giver.Offers is EquipmentType what))
        {
            return;
        }

        string refusal = TakeRefusal(what), thing = what == EquipmentType.Bandages ? "BANDAGE" : what == EquipmentType.AmmoPouch ? "AMMO" : GrenadesToTake;
        string words = refusal != null ? thing + " FROM " + giver.PlayerName.ToUpperInvariant() + ": " + refusal
            : GameSettings.DisplayName(GameAction.Interact) + ": " + thing + " FROM " + giver.PlayerName.ToUpperInvariant();
        takeStyle ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        takeStyle.normal.textColor = new Color(1f, 1f, 1f, refusal != null ? 0.55f : 1f);
        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        var panel = new Rect(GuiScale.Width * 0.5f - 210f, GuiScale.Height * 0.67f, 420f, 32f);
        GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
        GUI.Label(panel, words, takeStyle);
        GUI.matrix = before;
    }

    // ---- The server ----

    [ServerRpc]
    private void RequestTake(NetworkObject from)
    {
        PlayerNetworkSetup mate = from != null ? from.GetComponent<PlayerNetworkSetup>() : null;

        if (IsAliveNow() && ServerMateInReach(mate) && mate.Offers is EquipmentType what)
        {
            ServerReceive(mate, what);
        }
    }

    // The Engineer himself: for him, or for the mate he looks at.
    [ServerRpc]
    public void RequestUseSatchel(NetworkObject mateObject)
    {
        PlayerNetworkSetup mate = mateObject != null ? mateObject.GetComponent<PlayerNetworkSetup>() : null;

        if (!Carries(EquipmentType.GrenadeSatchel) || Time.time < serverNextKitUse || !IsAliveNow() || (mateObject != null && !ServerMateInReach(mate)))
        {
            return;
        }

        serverNextKitUse = Time.time + FieldKitRules.UseCooldownSeconds;
        (mate != null ? mate : this).ServerReceive(this, EquipmentType.GrenadeSatchel);
    }

    private void ServerReceive(PlayerNetworkSetup from, EquipmentType what)
    {
        string refusal = TakeRefusal(what), who = PlayerName.ToUpperInvariant(), thing;
        PlayerNetworkHealth health = GetComponent<PlayerNetworkHealth>();
        float wait;

        if (refusal == null && what == EquipmentType.Bandages && health.ServerBandageStillWorks)
        {
            refusal = "THE LAST ONE STILL WORKS";
        }

        if (refusal != null)
        {
            // Whoever handed it over hears why not; else he who asked.
            (from != this && what == EquipmentType.GrenadeSatchel ? from : this).ServerKitMessage(refusal);
            return;
        }

        switch (what)
        {
            case EquipmentType.Bandages:
                health.ServerBandage();
                wait = FieldKitRules.BandageAgainSeconds;
                thing = "A BANDAGE";
                break;
            case EquipmentType.AmmoPouch:
                BoltActionRifle rifle = OwnRifle;
                rifle.ServerGrantReserveAmmo(FieldKitRules.AmmoPouchRounds(rifle.ClipSize));
                wait = FieldKitRules.AmmoPouchRechargeSeconds(rifle.ClipSize);
                thing = "A CLIP";
                break;
            default:
                GrenadeCount(2).Value = WithGrenadesTaken;
                wait = FieldKitRules.GrenadesAgainSeconds;
                thing = GrenadesToTake;
                break;
        }

        takeAgainAt[System.Array.IndexOf(Shared, what)] = Time.time + wait;

        if (Owner != null && Owner.IsValid)
        {
            TargetReceived(Owner, what, wait);
        }

        ServerKitMessage(from == this ? "+" + GrenadesToTake : thing + " FROM " + from.PlayerName.ToUpperInvariant()
            + (what == EquipmentType.Bandages ? FieldKitRules.BandageWords : ""));

        if (from != this)
        {
            from.ServerKitMessage(who + " HAS " + thing + " FROM YOU");
        }
    }

    [TargetRpc]
    private void TargetReceived(NetworkConnection connection, EquipmentType what, float wait)
    {
        takeAgainAt[System.Array.IndexOf(Shared, what)] = Time.time + wait;
    }
}
