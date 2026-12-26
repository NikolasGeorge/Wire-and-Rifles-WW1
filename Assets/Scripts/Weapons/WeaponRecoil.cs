using UnityEngine;

// After the gun and the look, so that a shot is felt in the frame it is fired in.
[DefaultExecutionOrder(50)]
public class WeaponRecoil : MonoBehaviour
{
    public PlayerController playerController;

    [Header("Recoil Multipliers")]
    public float hipRecoilMultiplier = 1f;
    public float aimRecoilMultiplier = 0.55f;

    [Header("Camera Recoil")]
    public float cameraPitchKick = 2.2f;
    public float cameraYawRandom = 0.35f;

    [Header("Weapon Visual Recoil")]
    public Vector3 weaponPositionKick = new Vector3(0f, -0.03f, -0.08f);
    public Vector3 weaponRotationKick = new Vector3(-6f, 1.5f, 1.5f);

    [Header("Recovery")]
    public float positionRecoverySpeed = 14f;
    public float rotationRecoverySpeed = 16f;

    // The gun on its springs: back and up, and turned (FeelRules).
    private Spring aside, up, back, tipped, turned, rolled;

    public Vector3 PositionOffset => new Vector3(aside.at, up.at, back.at);
    public Vector3 RotationOffset => new Vector3(tipped.at, turned.at, rolled.at);

    // How far the gun is up at his eye (BoltActionRifle).
    public float Aimed { get; set; }

    // What being shot at makes of the kick of his view (BoltActionRifle).
    public SuppressionRules.Penalty Pinned { get; set; }

    // The first of two barrels: the view waits for the second, or for him to let go (BoltActionRifle).
    public bool HeldBack
    {
        get => heldBack;
        set
        {
            if (heldBack && !value) lastKickAt = Time.time;
            heldBack = value;
        }
    }

    private bool heldBack;

    // What has not come yet never comes: one kick for both barrels.
    public void ForgetKick()
    {
        owedUp = Mathf.Max(0f, owedUp - comingUp);
        owedAside -= comingAside;
        comingUp = comingAside = 0f;
    }

    // Of the kick of his view, what is still to come (FeelRules.KickNow).
    private float comingUp, comingAside;

    private void Awake()
    {
        if (playerController == null)
        {
            playerController = GetComponent<PlayerController>();
        }
    }

    // Battlefield 1's (Bf1Guns): so many degrees a shot, more with the first of a burst, and once he
    // lets go the view comes down again by what he has not pulled down himself. null = ours, which stays up.
    private Bf1Gun like;
    private float shotInterval, lastKickAt = -99f, owedUp, owedAside, pitchWas;

    public void Like(Bf1Gun gun, float interval)
    {
        like = gun;
        shotInterval = interval;
        owedUp = owedAside = comingUp = comingAside = 0f;
    }

    private void Update()
    {
        MoveView();

        float dt = Time.deltaTime, moves = FeelRules.KickFrequency(positionRecoverySpeed), turns = FeelRules.KickFrequency(rotationRecoverySpeed);
        aside.Step(dt, moves, FeelRules.KickDamping);
        up.Step(dt, moves, FeelRules.KickDamping);
        back.Step(dt, moves, FeelRules.KickDamping);
        tipped.Step(dt, turns, FeelRules.KickDamping);
        turned.Step(dt, turns, FeelRules.KickDamping);
        rolled.Step(dt, turns, FeelRules.KickDamping);
    }

    private void MoveView()
    {
        // Down or dead: his view is not the gun's to move.
        if (playerController == null || !playerController.enabled)
        {
            owedUp = owedAside = comingUp = comingAside = 0f;
            return;
        }

        if (HeldBack)
        {
            pitchWas = playerController.Pitch;
            return;
        }

        // What he has pulled down himself since the last frame.
        owedUp = Mathf.Max(0f, owedUp - Mathf.Max(0f, playerController.Pitch - pitchWas));

        if (comingUp != 0f || comingAside != 0f)
        {
            float now = FeelRules.KickNow(comingUp, Time.deltaTime), across = FeelRules.KickNow(comingAside, Time.deltaTime);
            playerController.AddCameraRecoil(now, across);
            comingUp -= now;
            comingAside -= across;
        }

        ComeDown();
        pitchWas = playerController.Pitch;
    }

    public void ApplyRecoil()
    {
        ApplyRecoil(hipRecoilMultiplier);
    }

    private void ComeDown()
    {
        if (like == null || owedUp <= 0f)
        {
            return;
        }

        // Between two shots of a rifle or a pistol already; an automatic climbs until he lets go.
        float since = Time.time - lastKickAt - (like.Mode == WeaponFireMode.Automatic ? shotInterval + 0.02f : 0.1f);

        if (since > 0f)
        {
            float step = FeelRules.SettleNow(owedUp, like.Settle, since, Time.deltaTime), across = owedAside * step / owedUp;
            playerController.AddCameraRecoil(-step, -across);
            owedUp -= step;
            owedAside -= across;
        }
    }

    // The view's kick, over the next few frames.
    private void Kick(float up, float across)
    {
        comingUp += up;
        comingAside += across;
    }

    private void KickLikeIt(float steadied)
    {
        bool first = Time.time > lastKickAt + shotInterval * 1.5f + 0.05f;
        float kick = like.Up * (first ? like.First * (1f + Pinned.First) : 1f) * (1f + Pinned.Up) * steadied;
        float across = Random.Range(-like.Left, like.Right) * (1f + Pinned.Aside) * steadied;
        lastKickAt = Time.time;

        if (owedUp <= 0f)
        {
            owedAside = 0f;
        }

        Kick(kick, across);
        owedUp += kick;
        owedAside += across;
    }

    // recoilMultiplier: of the gun in his hands and of our own kick; steadied: what a bipod leaves of
    // Battlefield 1's.
    public void ApplyRecoil(float recoilMultiplier, float steadied = 1f)
    {
        if (like != null)
        {
            KickLikeIt(steadied);
            MoveGun(recoilMultiplier);
            return;
        }

        float finalPitchKick = cameraPitchKick * (1f + Pinned.Up) * recoilMultiplier;
        float finalYawRandom = cameraYawRandom * (1f + Pinned.Aside) * recoilMultiplier;

        float randomYaw = Random.Range(-finalYawRandom, finalYawRandom);

        Kick(finalPitchKick, randomYaw);
        MoveGun(recoilMultiplier);
    }

    private void MoveGun(float recoilMultiplier)
    {
        Vector3 moved = weaponPositionKick * (recoilMultiplier * FeelRules.KickMoves(Aimed));
        Vector3 turn = weaponRotationKick * (recoilMultiplier * FeelRules.KickTurns(Aimed));
        float moves = FeelRules.KickFrequency(positionRecoverySpeed), turns = FeelRules.KickFrequency(rotationRecoverySpeed);
        aside.Push(moved.x, moves, FeelRules.KickDamping);
        up.Push(moved.y, moves, FeelRules.KickDamping);
        back.Push(moved.z, moves, FeelRules.KickDamping);
        tipped.Push(turn.x, turns, FeelRules.KickDamping);
        turned.Push(Random.Range(-turn.y, turn.y), turns, FeelRules.KickDamping);
        rolled.Push(Random.Range(-turn.z, turn.z), turns, FeelRules.KickDamping);
    }

    public float GetRecoilMultiplier(bool isAiming)
    {
        return isAiming ? aimRecoilMultiplier : hipRecoilMultiplier;
    }
}