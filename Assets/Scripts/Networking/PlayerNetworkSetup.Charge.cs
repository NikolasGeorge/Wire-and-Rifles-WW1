using FishNet.Connection;
using FishNet.Object;
using UnityEngine;

// The bayonet charge on the server (ChargeRules; his own side of it: BayonetCharge).
public partial class PlayerNetworkSetup
{
    private float serverChargeBegan = -99f, serverChargeReadyAt;

    private bool ServerCharging => ChargeRules.MayHit(Time.time - serverChargeBegan);

    public float ServerChargeSpeed => ServerCharging ? ChargeRules.SpeedFactor : 1f;

    [ServerRpc]
    public void RequestCharge()
    {
        if (!IsAliveNow() || !HasBayonet || Time.time < serverChargeReadyAt - ChargeRules.Grace)
        {
            return;
        }

        serverChargeBegan = Time.time;
        serverChargeReadyAt = Time.time + ChargeRules.CooldownSeconds;
        ObserversChargeYell();
    }

    [ObserversRpc(ExcludeOwner = true)]
    private void ObserversChargeYell() => PlayChargeYell();

    public void PlayChargeYell() => ChargeYell.Play(transform.position + Vector3.up * 1.6f, syncSoldierSeed.Value);

    // The blade met somebody on his screen: a player, or a garrison man (post, else -1).
    [ServerRpc]
    public void RequestChargeHit(Vector3 origin, Vector3 hitPoint, NetworkObject targetObject, int post)
    {
        float ranFor = Time.time - serverChargeBegan;

        if (!ServerCharging || !IsAliveNow() || !ServerValidation.IsFinite(origin) || !ServerValidation.IsFinite(hitPoint)
            || Vector3.Distance(transform.position + Vector3.up * 1.6f, origin) > 3f
            || Vector3.Distance(origin, hitPoint) > ChargeRules.Reach + 1f)
        {
            return;
        }

        if (targetObject != null && targetObject.TryGetComponent(out PlayerNetworkSetup other)
            && ChargeRules.Loses(serverChargeBegan, other.ServerCharging, other.serverChargeBegan, Vector3.Dot(transform.forward, other.transform.forward) < -0.5f))
        {
            return;
        }

        serverChargeBegan = -99f;

        // What he saw took a moment to get here.
        float damage = ChargeRules.Damage(ranFor + 0.1f);

        if (ServerStrikeMan(origin, hitPoint, targetObject, post, ChargeRules.Reach, damage, "Bayonet", 1.6f, DamageType.Charge))
        {
            serverChargeReadyAt = 0f;
            TargetChargeKill(Owner);
        }
    }

    [TargetRpc]
    private void TargetChargeKill(NetworkConnection connection)
    {
        if (TryGetComponent(out BayonetCharge charge))
        {
            charge.GotHim();
        }
    }
}
