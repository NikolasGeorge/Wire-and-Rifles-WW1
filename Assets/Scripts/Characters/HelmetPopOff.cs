using System.Collections;
using UnityEngine;

public class HelmetPopOff : MonoBehaviour
{
    public Transform helmet;

    [Header("Physics")]
    public float horizontalForce = 3f;
    public float upwardForce = 7f;
    public float torqueForce = 10f;
    public bool reverseHorizontalDirection;

    [Header("Collider")]
    public Vector3 helmetColliderCenter = new Vector3(0f, 0.03f, 0f);
    public Vector3 helmetColliderSize = new Vector3(0.35f, 0.18f, 0.35f);
    public bool ignoreTargetColliders = true;
    public bool ignorePlayerColliders = true;

    [Header("Reset")]
    public float resetDelay = 2f;

    [Tooltip("Off on players and garrison soldiers: the helmet stays on the ground until PutBack (revive, re-manning).")]
    public bool autoReset = true;

    [Tooltip("A helmet still lying loose when its soldier is removed stays this long, then goes.")]
    public float looseHelmetSeconds = 30f;

    private Transform originalParent;
    private Vector3 originalLocalPosition;
    private Quaternion originalLocalRotation;
    private Vector3 originalLocalScale;

    private Rigidbody helmetRigidbody;
    private BoxCollider helmetCollider;
    private Collider[] targetColliders;
    private Coroutine resetCoroutine;

    private void Awake()
    {
        if (helmet == null)
        {
            return;
        }

        originalParent = helmet.parent;
        originalLocalPosition = helmet.localPosition;
        originalLocalRotation = helmet.localRotation;
        originalLocalScale = helmet.localScale;

        helmetRigidbody = helmet.GetComponent<Rigidbody>();

        if (helmetRigidbody == null)
        {
            helmetRigidbody = helmet.gameObject.AddComponent<Rigidbody>();
        }

        helmetCollider = helmet.GetComponent<BoxCollider>();

        if (helmetCollider == null)
        {
            helmetCollider = helmet.gameObject.AddComponent<BoxCollider>();
        }

        targetColliders = GetComponentsInChildren<Collider>(true);

        // Whom it is not to shove is told as it comes off (PopOff): worn, its collider is
        // switched off. Told here, for every helmet and every collider of every player, it was
        // 100000 pairs with 64 players, and Unity goes through them for each collider made or
        // destroyed: joining such a match took 25 seconds.
        ApplyColliderSettings();
        SetHelmetAttachedState();
    }

    public void PopOff(Vector3 attackDirection)
    {
        if (helmet == null || helmetRigidbody == null)
        {
            return;
        }

        if (resetCoroutine != null)
        {
            StopCoroutine(resetCoroutine);
        }

        helmet.SetParent(null, true);

        // Lies about for the players only: it must not stop a bullet (or a step)
        // that passes on the server.
        if (!off)
        {
            wornLayer = helmet.gameObject.layer;
        }

        off = true;
        helmet.gameObject.layer = SoldierRagdoll.Layer;

        ApplyColliderSettings();

        if (helmetCollider != null)
        {
            helmetCollider.enabled = true;
        }

        IgnoreTargetCollisions();
        IgnorePlayerCollisions();

        helmetRigidbody.isKinematic = false;
        helmetRigidbody.useGravity = true;
        helmetRigidbody.linearVelocity = Vector3.zero;
        helmetRigidbody.angularVelocity = Vector3.zero;

        Vector3 horizontalDirection = new Vector3(attackDirection.x, 0f, attackDirection.z);

        if (horizontalDirection.sqrMagnitude < 0.001f)
        {
            horizontalDirection = helmet.forward;
        }

        horizontalDirection.Normalize();

        if (reverseHorizontalDirection)
        {
            horizontalDirection *= -1f;
        }

        Vector3 force = horizontalDirection * horizontalForce + Vector3.up * upwardForce;

        helmetRigidbody.AddForce(force, ForceMode.Impulse);
        helmetRigidbody.AddTorque(Random.insideUnitSphere * torqueForce, ForceMode.Impulse);

        if (autoReset)
        {
            resetCoroutine = StartCoroutine(ResetAfterDelay());
        }
    }

    private IEnumerator ResetAfterDelay()
    {
        yield return new WaitForSeconds(resetDelay);

        ResetHelmet();
    }

    // Remembered, not read from its parent: the soldier it belongs to may be
    // half gone when it is asked (OnDestroy).
    private bool off;
    private int wornLayer;
    public bool IsOff => off && helmet != null;

    // Back on the head (revive, a post manned again). Nothing if it is on.
    public void PutBack()
    {
        if (resetCoroutine != null)
        {
            StopCoroutine(resetCoroutine);
            resetCoroutine = null;
        }

        if (IsOff)
        {
            ResetHelmet();
        }
    }

    // A helmet knocked off is no longer under the soldier, so it would
    // outlive him: let it lie a while, then clear it.
    private void OnDestroy()
    {
        if (IsOff)
        {
            Destroy(helmet.gameObject, Mathf.Max(0f, looseHelmetSeconds));
        }
    }

    private void ResetHelmet()
    {
        if (helmet == null || helmetRigidbody == null)
        {
            return;
        }

        if (!helmetRigidbody.isKinematic)
        {
            helmetRigidbody.linearVelocity = Vector3.zero;
            helmetRigidbody.angularVelocity = Vector3.zero;
        }

        SetHelmetAttachedState();

        if (off)
        {
            helmet.gameObject.layer = wornLayer;
            off = false;
        }

        helmet.SetParent(originalParent, false);
        helmet.localPosition = originalLocalPosition;
        helmet.localRotation = originalLocalRotation;
        helmet.localScale = originalLocalScale;

        resetCoroutine = null;
    }

    private void ApplyColliderSettings()
    {
        if (helmetCollider == null)
        {
            return;
        }

        helmetCollider.center = helmetColliderCenter;
        helmetCollider.size = helmetColliderSize;
    }

    private void IgnoreTargetCollisions()
    {
        if (!ignoreTargetColliders || helmetCollider == null || targetColliders == null)
        {
            return;
        }

        foreach (Collider targetCollider in targetColliders)
        {
            if (targetCollider == null || targetCollider == helmetCollider)
            {
                continue;
            }

            Physics.IgnoreCollision(helmetCollider, targetCollider, true);
        }
    }

    private void IgnorePlayerCollisions()
    {
        if (!ignorePlayerColliders || helmetCollider == null)
        {
            return;
        }

        CharacterController[] characterControllers = FindObjectsByType<CharacterController>();

        foreach (CharacterController characterController in characterControllers)
        {
            if (characterController != null)
            {
                Physics.IgnoreCollision(helmetCollider, characterController, true);
            }
        }

        PlayerController[] playerControllers = FindObjectsByType<PlayerController>();

        foreach (PlayerController playerController in playerControllers)
        {
            Collider[] playerColliders = playerController.GetComponentsInChildren<Collider>(true);

            foreach (Collider playerCollider in playerColliders)
            {
                // Only what is solid and there: nothing else can be shoved.
                if (playerCollider == null || playerCollider == helmetCollider || playerCollider.isTrigger || !playerCollider.enabled)
                {
                    continue;
                }

                Physics.IgnoreCollision(helmetCollider, playerCollider, true);
            }
        }
    }

    private void SetHelmetAttachedState()
    {
        if (helmetRigidbody != null)
        {
            helmetRigidbody.useGravity = false;
            helmetRigidbody.isKinematic = true;
        }

        if (helmetCollider != null)
        {
            helmetCollider.enabled = false;
        }
    }
}