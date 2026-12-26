using UnityEngine;

// The weight of his own body in his view: his head goes down as he lands and a little with every step, and
// he leans into going sideways (FeelRules has the numbers). His own screen only, and the feel only: it
// changes neither how he moves nor where a shot goes, which is always the middle of what he sees.
public partial class PlayerController
{
    [Header("Weight of his steps")]
    [Range(0f, 1.5f)]
    [Tooltip("How much of landing, steps and leaning he sees. 0 = none.")]
    public float headMotion = 1f;

    private Spring headDrop, headNod, headLean;
    private float headHeld;     // what of it is in the camera's height now
    private float falling;
    private bool stood = true;

    // One foot comes down (FootstepAudio, with the sound of it).
    public void Footfall()
    {
        if (!IsOwner || playerCamera == null) return;

        float drop = FeelRules.Footfall(lastHorizontalSpeed, isSprinting) * (isCrouching ? 0.5f : 1f);
        PushHead(drop, drop * FeelRules.FootfallNod);
    }

    private void PushHead(float drop, float nod)
    {
        headDrop.Push(-drop, FeelRules.HeadFrequency, FeelRules.HeadDamping);
        headNod.Push(nod, FeelRules.HeadFrequency, FeelRules.HeadDamping);
    }

    private void MoveHead()
    {
        if (playerCamera == null) return;

        bool grounded = characterController.isGrounded, held = IsOnLadder || IsClambering || IsVaulting;

        if (held)
        {
            falling = 0f;
        }
        else if (!grounded)
        {
            if (stood && verticalVelocity.y > 2f) PushHead(FeelRules.JumpDip, 0f);
            falling = Mathf.Max(falling, -verticalVelocity.y);
        }
        else if (!stood)
        {
            PushHead(FeelRules.Landing(falling), FeelRules.LandingNod(falling));
            falling = 0f;
        }

        stood = grounded || held;

        float aside = Vector3.Dot(characterController.velocity, transform.right) / Mathf.Max(0.5f, walkSpeed);
        float lean = grounded ? -Mathf.Clamp(aside, -1.4f, 1.4f) * FeelRules.Lean : 0f;
        headDrop.Step(Time.deltaTime, FeelRules.HeadFrequency, FeelRules.HeadDamping);
        headNod.Step(Time.deltaTime, FeelRules.HeadFrequency, FeelRules.HeadDamping);
        headLean.Step(Time.deltaTime, 11f, 0.8f, lean);

        HoldHead(headDrop.at * HeadShare);
        AimCamera();
    }

    private float HeadShare => headMotion * FeelRules.HeadShare(playerCamera.fieldOfView, lookReferenceFieldOfView);

    // 1 = as from the hip, less the closer he sees (PlayerSuppression).
    public float Zoom => playerCamera == null ? 1f : LookRules.ZoomScale(playerCamera.fieldOfView, lookReferenceFieldOfView);

    private void HoldHead(float drop)
    {
        playerCamera.transform.localPosition += Vector3.up * (drop - headHeld);
        headHeld = drop;
    }

    // Where he looks, with what shakes and moves his head. Written from scratch each time, so nothing adds up.
    private void AimCamera()
    {
        if (playerCamera == null) return;

        if (suppression == null)
        {
            suppression = GetComponent<PlayerSuppression>();
        }

        Vector3 shake = suppression != null ? suppression.CameraShakeEuler : Vector3.zero;
        float share = HeadShare;
        playerCamera.transform.localRotation = Quaternion.Euler(pitch + shake.x + headNod.at * share, shake.y, shake.z + headLean.at * share);
    }

    // Down, dead, another camera: his head is where whoever comes next puts it.
    private void OnDisable()
    {
        if (playerCamera != null && headHeld != 0f) HoldHead(0f);
        headDrop = headNod = headLean = default;
        pace = Vector3.zero;
        vaultUntil = 0f;
        falling = 0f;
        stood = true;
    }
}
