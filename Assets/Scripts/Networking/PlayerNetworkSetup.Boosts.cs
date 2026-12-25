using FishNet.Connection;
using FishNet.Object;
using FishNet.Object.Synchronizing;
using UnityEngine;

// The Officer's whistle and the Medic's morphine (BoostRules). The server says
// who has it and tells him; he runs faster by his own count of it, the server
// lets him (PlayerController) and takes less off his health.
public partial class PlayerNetworkSetup
{
    private readonly float[] boostUntil = new float[2]; // by BoostKind; the server's, and his own

    private bool Boosted(BoostKind kind) => Time.time < boostUntil[(int)kind];

    public float BoostLeft(BoostKind kind) => Mathf.Max(0f, boostUntil[(int)kind] - Time.time);

    public bool OnMorphine => Boosted(BoostKind.Morphine);

    public float SpeedBoost => eliteStats.Speed * BoostRules.Speed(Boosted(BoostKind.Whistle), Boosted(BoostKind.Morphine));

    // His own count ends later than the server's, by the way there.
    private const float BoostGrace = 1f;

    public float ServerSpeedBoost => eliteStats.Speed * BoostRules.Speed(Time.time < boostUntil[0] + BoostGrace, Time.time < boostUntil[1] + BoostGrace);

    private void ServerBoost(BoostKind kind, string message)
    {
        boostUntil[(int)kind] = Time.time + BoostRules.Seconds;

        if (Owner != null && Owner.IsValid)
        {
            TargetBoost(Owner, kind, message);
        }
    }

    [TargetRpc]
    private void TargetBoost(NetworkConnection connection, BoostKind kind, string message)
    {
        boostUntil[(int)kind] = Time.time + BoostRules.Seconds;

        if (!string.IsNullOrEmpty(message) && TryGetComponent(out PlayerItemSlots slots))
        {
            slots.ShowKitMessage(message);
        }
    }

    // Beside his health: what he has, and for how long yet.
    public void DrawBoosts(float x, float bottom)
    {
        DrawBoost(BoostKind.Morphine, "MORPHINE", new Color(0.85f, 0.35f, 0.3f, 0.95f), x, ref bottom);
        DrawBoost(BoostKind.Whistle, "WHISTLE", new Color(0.92f, 0.74f, 0.32f, 0.95f), x, ref bottom);

        if (BayonetCharge.Local != null)
        {
            DrawChip("CHARGE IN", BayonetCharge.Local.ReadyIn, ChargeRules.CooldownSeconds, new Color(0.7f, 0.72f, 0.7f, 0.9f), x, ref bottom);
        }
    }

    private static GUIStyle boostStyle, boostSecondsStyle;
    private static readonly string[] secondsText = new string[(int)BoostRules.Seconds + 2];

    private void DrawBoost(BoostKind kind, string name, Color colour, float x, ref float bottom) =>
        DrawChip(name, BoostLeft(kind), BoostRules.Seconds, colour, x, ref bottom);

    private static void DrawChip(string name, float left, float of, Color colour, float x, ref float bottom)
    {
        if (left <= 0f)
        {
            return;
        }

        if (boostStyle == null)
        {
            boostStyle = new GUIStyle(GUI.skin.label) { fontSize = 12, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            boostStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            boostSecondsStyle = new GUIStyle(boostStyle) { alignment = TextAnchor.MiddleRight };
        }

        const float width = 138f, height = 32f;
        int seconds = Mathf.Clamp(Mathf.CeilToInt(left), 0, secondsText.Length - 1);
        var panel = new Rect(x, bottom - height, width, height);
        GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
        GUI.Label(new Rect(panel.x + 10f, panel.y + 3f, width - 20f, 18f), name, boostStyle);
        GUI.Label(new Rect(panel.x + 10f, panel.y + 3f, width - 20f, 18f), secondsText[seconds] ??= seconds + " s", boostSecondsStyle);
        GuiScale.RoundedBox(new Rect(panel.x + 10f, panel.yMax - 9f, width - 20f, 4f), new Color(0f, 0f, 0f, 0.6f), 2f);
        GuiScale.RoundedBox(new Rect(panel.x + 10f, panel.yMax - 9f, (width - 20f) * Mathf.Clamp01(left / of), 4f), colour, 2f);
        bottom -= height + 6f;
    }

    // ---- The whistle ----

    // Why he cannot blow it now, or null.
    public string BlowWhistle()
    {
        if (FortificationManager.Instance == null || !Carries(EquipmentType.CommandWhistle))
        {
            return "";
        }

        float wait = FortificationManager.Instance.WhistleWaitLeft;

        if (wait > 0f)
        {
            return "OUT OF BREATH  " + Mathf.CeilToInt(wait) + "s";
        }

        // Counted from now; the server's word puts it right.
        FortificationManager.Instance.ClientNoteWhistle(BoostRules.WhistleWait(FortificationManager.Instance.OfficersOn(AssignedTeam)) * EliteRules.CallWait(eliteStats));
        PlayWhistle();
        RequestWhistle();
        return null;
    }

    [ServerRpc]
    private void RequestWhistle()
    {
        FortificationManager manager = FortificationManager.Instance;

        if (manager == null || !Carries(EquipmentType.CommandWhistle) || !IsAliveNow())
        {
            return;
        }

        if (!manager.ServerTryWhistle(ServerClientId, AssignedTeam, EliteRules.CallWait(eliteStats), out float wait))
        {
            TargetWhistle(Owner, wait, -1);
            return;
        }

        int heard = 0;

        foreach (NetworkConnection connection in ServerManager.Clients.Values)
        {
            PlayerNetworkSetup man = connection.FirstObject != null ? connection.FirstObject.GetComponent<PlayerNetworkSetup>() : null;

            if (man == null || man.AssignedTeam != AssignedTeam || !man.IsAliveNow()
                || (man.transform.position - transform.position).sqrMagnitude > BoostRules.WhistleRadius * BoostRules.WhistleRadius)
            {
                continue;
            }

            if (man != this)
            {
                heard++;
            }

            man.ServerBoost(BoostKind.Whistle, man == this ? "" : PlayerName.ToUpperInvariant() + "'S WHISTLE: FASTER FOR " + BoostRules.Seconds.ToString("0") + " s");
        }

        TargetWhistle(Owner, wait, heard);
        ObserversWhistle();
    }

    [TargetRpc]
    private void TargetWhistle(NetworkConnection connection, float wait, int heard)
    {
        FortificationManager.Instance?.ClientNoteWhistle(wait);

        if (TryGetComponent(out PlayerItemSlots slots))
        {
            slots.ShowKitMessage(heard > 0 ? "WHISTLE HEARD BY " + heard : heard == 0 ? "NOBODY NEAR ENOUGH" : "OUT OF BREATH");
        }
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversWhistle() => PlayWhistle();

    // Both sides hear it, and where from.
    private void PlayWhistle()
    {
        WeaponSounds.PlayFar(ProceduralAudio.Whistle, transform.position + Vector3.up * 1.6f,
            WhistleVolume * GameSettings.Volume(SoundCategory.Effects), WhistleHalfAt);
    }

    private const float WhistleVolume = 0.12f;
    private const float WhistleHalfAt = 45f; // metres

    // ---- Morphine ----

    private readonly SyncVar<int> syncMorphinesLeft = new SyncVar<int>();
    public int MorphinesLeft => syncMorphinesLeft.Value;

    // Begun with RequestBeginBandage, as a bandage is.
    [ServerRpc]
    public void RequestUseMorphine(bool onMate)
    {
        float held = serverBandageStart >= 0f ? Time.time - serverBandageStart : -1f;
        PlayerNetworkSetup patient = onMate ? serverBandageMate : this;
        serverBandageStart = -1f;
        serverBandageMate = null;

        if (!BoostRules.HeldLongEnough(held, onMate) || !Carries(EquipmentType.Morphine) || Time.time < serverNextKitUse
            || !IsAliveNow() || (onMate && !ServerMateInReach(patient)))
        {
            return;
        }

        if (!BoostRules.CanInject(patient.IsAliveNow(), syncMorphinesLeft.Value, patient.BoostLeft(BoostKind.Morphine)))
        {
            ServerKitMessage(syncMorphinesLeft.Value <= 0 ? "NO MORPHINE LEFT" : patient.PlayerName.ToUpperInvariant() + " HAS HAD SOME");
            return;
        }

        serverNextKitUse = Time.time + FieldKitRules.UseCooldownSeconds;
        syncMorphinesLeft.Value--;
        string what = "MORPHINE" + (onMate ? " FROM " + PlayerName.ToUpperInvariant() : "") + ": " + MorphineWords;
        patient.ServerBoost(BoostKind.Morphine, what);

        if (onMate)
        {
            ServerKitMessage("MORPHINE GIVEN TO " + patient.PlayerName.ToUpperInvariant());
        }
    }

    private static string MorphineWords => "FASTER, " + ((1f - BoostRules.MorphineDamage) * 100f).ToString("0") + "% LESS HURT, "
        + BoostRules.Seconds.ToString("0") + " s";
}
