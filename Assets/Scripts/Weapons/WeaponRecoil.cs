using UnityEngine;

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

    private Vector3 currentPositionOffset;
    private Vector3 currentRotationOffset;

    public Vector3 PositionOffset => currentPositionOffset;
    public Vector3 RotationOffset => currentRotationOffset;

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
        owedUp = owedAside = 0f;
    }

    private void Update()
    {
        ComeDown();
        currentPositionOffset = Vector3.Lerp(currentPositionOffset, Vector3.zero, Time.deltaTime * positionRecoverySpeed);
        currentRotationOffset = Vector3.Lerp(currentRotationOffset, Vector3.zero, Time.deltaTime * rotationRecoverySpeed);
    }

    public void ApplyRecoil()
    {
        ApplyRecoil(hipRecoilMultiplier);
    }

    private void ComeDown()
    {
        if (like == null || playerController == null || owedUp <= 0f)
        {
            return;
        }

        owedUp = Mathf.Max(0f, owedUp - Mathf.Max(0f, playerController.Pitch - pitchWas));

        // Between two shots of a rifle or a pistol already; an automatic climbs until he lets go.
        if (owedUp > 0f && Time.time > lastKickAt + (like.Mode == WeaponFireMode.Automatic ? shotInterval + 0.02f : 0.1f))
        {
            float step = Mathf.Min(owedUp, like.Settle * Time.deltaTime), aside = owedAside * step / owedUp;
            playerController.AddCameraRecoil(-step, -aside);
            owedUp -= step;
            owedAside -= aside;
        }

        pitchWas = playerController.Pitch;
    }

    private void KickLikeIt(float steadied)
    {
        bool first = Time.time > lastKickAt + shotInterval * 1.5f + 0.05f;
        float up = like.Up * (first ? like.First : 1f) * steadied, aside = Random.Range(-like.Left, like.Right) * steadied;
        lastKickAt = Time.time;

        if (playerController == null)
        {
            return;
        }

        if (owedUp <= 0f)
        {
            owedAside = 0f;
        }
        else
        {
            owedUp = Mathf.Max(0f, owedUp - Mathf.Max(0f, playerController.Pitch - pitchWas));
        }

        playerController.AddCameraRecoil(up, aside);
        owedUp += up;
        owedAside += aside;
        pitchWas = playerController.Pitch;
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

        float finalPitchKick = cameraPitchKick * recoilMultiplier;
        float finalYawRandom = cameraYawRandom * recoilMultiplier;

        float randomYaw = Random.Range(-finalYawRandom, finalYawRandom);

        if (playerController != null)
        {
            playerController.AddCameraRecoil(finalPitchKick, randomYaw);
        }

        MoveGun(recoilMultiplier);
    }

    private void MoveGun(float recoilMultiplier)
    {
        currentPositionOffset += weaponPositionKick * recoilMultiplier;

        currentRotationOffset.x += weaponRotationKick.x * recoilMultiplier;
        currentRotationOffset.y += Random.Range(-weaponRotationKick.y, weaponRotationKick.y) * recoilMultiplier;
        currentRotationOffset.z += Random.Range(-weaponRotationKick.z, weaponRotationKick.z) * recoilMultiplier;
    }

    public float GetRecoilMultiplier(bool isAiming)
    {
        return isAiming ? aimRecoilMultiplier : hipRecoilMultiplier;
    }
}