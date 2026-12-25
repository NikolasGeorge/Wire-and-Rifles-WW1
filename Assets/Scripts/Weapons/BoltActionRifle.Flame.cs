using UnityEngine;
using UnityEngine.InputSystem;

// The flamethrower (FlameRules): everything about its shots is another matter. The tongues go the
// way of a shotgun's pellets (FirePellets); here is the charged shot, and what the server makes
// of the fire: who is alight, who is pinned, what burns on on the ground.
public partial class BoltActionRifle
{
    public bool Burns => Weapon == WeaponId.Flamethrower;

    // Whose colour his flames have (FirePaint).
    private Team FlameSide => TryGetComponent(out PlayerNetworkSetup who) ? who.AssignedTeam : Team.Neutral;

    private float flameHeld;        // seconds the right button has been down for the next one
    private float othersHeld;       // the same as other screens reckon it
    private float serverLastFlameAt = -99f, serverLastPoolAt = -99f;

    public float FlameCharge01 => Burns ? FlameRules.Charge(flameHeld) : 0f;

    // The crosshair closes as it charges.
    public float ChargedSpread => Mathf.Lerp(1f, FlameRules.ShotSpread, FlameCharge01);

    private float RangeOf(bool charged) => charged ? FlameRules.ShotRange : weaponData.range;
    private int PelletsOf(bool charged) => charged ? 1 : Mathf.Max(1, pelletsPerShot);
    private float DamageOf(bool charged, float distance, bool headshot) => charged ? FlameRules.ShotDamage : GetBaseDamageAtDistance(distance, headshot);
    private float TravelOf(bool charged, float distance) => charged ? FlameRules.ShotTravel(distance) : GetBulletTravelTime(distance);

    // ---- The owner ----

    // Held, he zooms and it charges; let go once it is full, it is off. The left button takes it
    // back: he burns on, zoomed as ever. Let go of too early costs nothing.
    private void UpdateFlameCharge()
    {
        if (isAiming && !isReloading && !Mouse.current.leftButton.isPressed && FlameRules.CanCharge(currentAmmo) && Time.time >= nextAutomaticShotAt)
        {
            flameHeld += Time.deltaTime;

            if (muzzlePoint != null)
            {
                FlameCharge.Feed(muzzlePoint, muzzlePoint.position, FlameCharge01, true, FlameSide);
            }

            return;
        }

        bool off = flameHeld >= FlameRules.ChargeSeconds && !Mouse.current.rightButton.isPressed && !Mouse.current.leftButton.isPressed;
        flameHeld = 0f;

        if (off && !isReloading && CanFireAfterSprint() && FlameRules.CanCharge(currentAmmo))
        {
            FireCharged();
        }
    }

    private void FireCharged()
    {
        Ray ray = GetShotRay(FlameRules.ShotSpread);
        NoteShot();

        if (TryGetComponent(out FirstPersonView view))
        {
            view.PlayShot();
        }

        if (weaponRecoil != null)
        {
            weaponRecoil.ApplyRecoil(ShotKick);
        }

        FireOne(ray, FlameRules.ShotRange, true);
        currentAmmo -= FlameRules.ChargeFuel;
        nextAutomaticShotAt = Time.time + FlameRules.ShotRest;
        lastShotTime = Time.time;
    }

    private const float ShotKick = 1.2f; // the gun itself; the view hardly moves

    // Other men's: they are seen to aim (SoldierPoseRules.AimBit), and that is what charges it.
    private SoldierAnimationDriver othersBody;

    private void ShowOthersCharge()
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        if (othersBody == null)
        {
            othersBody = GetComponentInChildren<SoldierAnimationDriver>();
        }

        if (othersBody == null || !ShooterIsAlive || !othersBody.Aiming || othersBody.HeldSlot != 1 || Time.time < othersBurnedAt + 0.3f)
        {
            othersHeld = 0f;
            return;
        }

        GameObject gun = othersBody.HeldInstance(1);
        othersHeld += Time.deltaTime;

        if (gun != null && gun.activeInHierarchy)
        {
            Vector3 ahead = othersBody.transform.forward;
            FlameCharge.Feed(gun.transform, MuzzleFlash.TipOf(gun, ahead, gun.transform.position), FlameRules.Charge(othersHeld), false, FlameSide);
        }
    }

    private float othersBurnedAt = -99f;

    // ---- The server ----

    // charged: one shot, else a tick of the flame. struck: the man it hit.
    private void ServerFlames(Vector3 from, Vector3 to, FishNet.Object.NetworkObject struck, bool didHit, bool charged)
    {
        serverLastFlameAt = Time.time;

        if (!TryGetComponent(out PlayerNetworkSetup me))
        {
            return;
        }

        Vector3 ahead = (to - from).normalized;
        float range = charged ? Mathf.Min(FlameRules.ShotRange, Vector3.Distance(from, to)) : weaponData.range;
        bool stopped = CloudGround.Reaches(from, ahead, range, out float reach);
        Vector3 end = from + ahead * reach;
        Team team = me.AssignedTeam;

        System.Func<float, float> pins = GetSuppressionWeightAt;
        if (charged) pins = _ => FlameRules.ShotDamage * FlameRules.ShotPins;
        PlayerSuppression.ServerApplyShotSuppression(pins, from, end, team, OwnerId, struck, true);

        if (!charged)
        {
            ServerBurnCone(from, ahead, reach, me, team);
        }

        // The pool: under the man it hit, else where it comes down.
        Vector3 at = struck != null ? struck.transform.position + Vector3.up * 0.5f : end - ahead * Mathf.Min(0.4f, reach * 0.5f);
        float floor = CloudGround.FloorUnder(at);

        if (!stopped && !didHit && at.y - floor > FlameRules.FallsFrom)
        {
            return;
        }

        at.y = floor + 0.3f;

        if (charged)
        {
            StartCoroutine(ServerPoolAfter(FlameRules.ShotTravel(reach), at, me));
        }
        else if (FlameRules.LaysPool(Time.time - serverLastPoolAt, FireField.NearestFresh(at, FlameRules.PoolSeconds - FlameRules.PoolFresh, team)))
        {
            serverLastPoolAt = Time.time;
            me.ServerLayFlames(at);
        }
    }

    private System.Collections.IEnumerator ServerPoolAfter(float seconds, Vector3 at, PlayerNetworkSetup me)
    {
        yield return new WaitForSeconds(seconds);

        if (me != null)
        {
            me.ServerLayFlames(at);
        }
    }

    // Whoever is in the cone with nothing solid between is alight, as from a fire grenade; the
    // tongues that hit do their damage besides.
    private void ServerBurnCone(Vector3 from, Vector3 ahead, float reach, PlayerNetworkSetup me, Team team)
    {
        foreach (PlayerNetworkSetup man in PlayerSuppression.Players)
        {
            if (man == null || man == me || !allowFriendlyFire && man.AssignedTeam == team || !man.TryGetComponent(out PlayerNetworkHealth health)
                || health.State != PlayerLifeState.Alive || !health.ServerCanTakeDamage)
            {
                continue;
            }

            if (InCone(from, ahead, reach, man.transform.position, 1.5f))
            {
                health.ServerIgnite(EliteRules.FlameBurnPerSecond, EliteRules.FlameBurnSeconds, me);
            }
        }

        if (GarrisonManager.Instance != null)
        {
            GarrisonManager.Instance.ServerIgniteWhere(feet => InCone(from, ahead, reach, feet, 1.45f), EliteRules.FlameBurnPerSecond, EliteRules.FlameBurnSeconds, team, BurnReport(me));
        }
    }

    // His legs, his belt or his head.
    private static bool InCone(Vector3 from, Vector3 ahead, float reach, Vector3 feet, float head)
    {
        for (int i = 0; i < 3; i++)
        {
            Vector3 part = feet + Vector3.up * Mathf.Lerp(0.35f, head, i * 0.5f), to = part - from;
            float along = Vector3.Dot(to, ahead);

            if (FlameRules.Licks(along, (to - ahead * along).magnitude, reach) && ServerValidation.HasLineOfSight(from, part))
            {
                return true;
            }
        }

        return false;
    }

    private static System.Action<float, bool> BurnReport(PlayerNetworkSetup me) => (burn, killed) => me.ServerReportHit(burn, killed, false);
}
