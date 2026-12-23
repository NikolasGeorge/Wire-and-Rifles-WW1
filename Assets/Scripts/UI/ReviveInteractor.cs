using UnityEngine;
using UnityEngine.InputSystem;

// The medic's own (PlayerNetworkSetup puts it on the player it belongs to): hold
// the revive key on the downed teammate he looks at.
public class ReviveInteractor : MonoBehaviour
{
    // A man he could revive is in front of him: the key is taken (GarrisonManager
    // mans posts with the same one).
    public static bool HasTarget { get; private set; }

    public Camera playerCamera;
    public PlayerTeam localPlayerTeam;
    public RevivePromptUI revivePromptUI;

    [Header("Revive")]
    public float reviveDistance = 2f;
    public float reviveRadius = 0.35f;
    public float reviveHoldTime = HeldActionRules.ReviveSeconds;

    [Header("Display")]
    public string reviverDisplayName = "Player";
    public bool useGettingRevivedStyleText = true;

    // Either a PlayerNetworkHealth (networked player) or a HealthComponent
    // (local practice dummy).
    private Component currentTarget;
    private float reviveTimer;
    private float nextHoldReportTime;
    private PlayerNetworkSetup localPlayerSetup;

    // Only medics can revive networked players. Dummies stay revivable by
    // anyone for testing.
    private bool LocalPlayerCanRevivePlayers()
    {
        if (localPlayerSetup == null || !localPlayerSetup.IsOwner)
        {
            localPlayerSetup = null;

            foreach (PlayerNetworkSetup setup in FindObjectsByType<PlayerNetworkSetup>())
            {
                if (setup.IsOwner)
                {
                    localPlayerSetup = setup;
                    break;
                }
            }
        }

        if (localPlayerSetup == null)
        {
            return true;
        }

        return PlayerClasses.Get(localPlayerSetup.AssignedClass).canRevive;
    }

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = GetComponentInChildren<Camera>();
        }

        if (localPlayerTeam == null)
        {
            localPlayerTeam = GetComponentInParent<PlayerTeam>();
        }

        if (revivePromptUI == null)
        {
            revivePromptUI = FindAnyObjectByType<RevivePromptUI>();
        }

        if (revivePromptUI != null)
        {
            revivePromptUI.Hide();
        }
    }

    private PlayerNetworkHealth ownHealth;
    private PlayerItemSlots ownSlots;

    // Down himself, both hands at his mask, or a pin out.
    private bool CannotHelp()
    {
        if (ownHealth == null)
        {
            ownHealth = GetComponent<PlayerNetworkHealth>();
        }

        if (ownSlots == null)
        {
            ownSlots = GetComponent<PlayerItemSlots>();
        }

        return (ownHealth != null && ownHealth.State != PlayerLifeState.Alive) || GasMask.HandsBusy
            || (ownSlots != null && ownSlots.Cooking) || SpawnSwoop.IsPlaying;
    }

    private void OnDisable()
    {
        HasTarget = false;

        if (revivePromptUI != null)
        {
            revivePromptUI.Hide();
        }
    }

    private void Update()
    {
        HasTarget = false;

        if (Keyboard.current == null || CannotHelp())
        {
            HidePromptAndReset();
            return;
        }

        Component target = FindReviveTarget();
        HasTarget = target != null;

        if (target == null)
        {
            // Looking away hides the prompt but keeps the checkpointed
            // progress for the remembered target, unless they are no longer
            // revivable (revived by someone else, died, despawned).
            if (currentTarget == null || !IsStillRevivable(currentTarget))
            {
                HidePromptAndReset();
                return;
            }

            SnapTimerToCheckpoint();
            ShowReviving(false);

            if (revivePromptUI != null)
            {
                revivePromptUI.Hide();
            }

            return;
        }

        if (target != currentTarget)
        {
            currentTarget = target;
            reviveTimer = 0f;
        }

        // Rebindable in Options > Keybinds (Revive, default E).
        bool reviveHeld = GameSettings.Held(GameAction.Revive);
        float holdTime = Mathf.Max(0.01f, reviveHoldTime);

        if (!reviveHeld)
        {
            ShowReviving(false);
            // Releasing keeps the last completed quarter (25/50/75%) instead
            // of resetting, so a briefly interrupted revive resumes from there.
            float checkpoint = SnapTimerToCheckpoint();

            if (revivePromptUI != null)
            {
                revivePromptUI.ShowAvailablePrompt(checkpoint, GameSettings.DisplayName(GameAction.Revive));
            }

            return;
        }

        reviveTimer += Time.deltaTime;
        ShowReviving(true);

        // Tell the downed player who is helping them, a few times a second.
        if (currentTarget is PlayerNetworkHealth heldTarget && Time.time >= nextHoldReportTime)
        {
            nextHoldReportTime = Time.time + 0.25f;
            heldTarget.ReportReviveHold();
        }

        float progress01 = Mathf.Clamp01(reviveTimer / holdTime);

        if (revivePromptUI != null)
        {
            if (currentTarget is PlayerNetworkHealth revivingPlayer)
            {
                // Online the medic sees who they are reviving; the downed
                // player gets "BEING REVIVED BY <medic>" on their own screen.
                PlayerNetworkSetup revivingSetup = revivingPlayer.GetComponent<PlayerNetworkSetup>();
                string targetName = revivingSetup != null ? revivingSetup.PlayerName : revivingPlayer.name;
                revivePromptUI.ShowReviving(progress01, targetName.ToUpperInvariant());
            }
            else if (useGettingRevivedStyleText)
            {
                revivePromptUI.ShowGettingRevivedBy(progress01, reviverDisplayName);
            }
            else
            {
                revivePromptUI.ShowReviving(progress01, currentTarget.name);
            }
        }

        if (reviveTimer >= reviveHoldTime)
        {
            if (currentTarget is PlayerNetworkHealth playerHealth)
            {
                // Networked player: the server validates and applies the revive.
                playerHealth.RequestRevive();
                Debug.Log("Requested revive of " + playerHealth.name);
            }
            else if (currentTarget is HealthComponent dummyHealth)
            {
                if (dummyHealth.Revive())
                {
                    Debug.Log("Revived " + dummyHealth.name);
                }
            }

            HidePromptAndReset();
        }
    }

    private bool showing;

    // His hands on the man he revives, for himself and the others.
    private void ShowReviving(bool now)
    {
        if (showing == now)
        {
            return;
        }

        showing = now;
        HeldAction task = now ? HeldAction.Revive : HeldAction.None;
        FirstPersonView view = GetComponentInParent<FirstPersonView>();
        PlayerNetworkSetup setup = GetComponentInParent<PlayerNetworkSetup>();

        if (view != null)
        {
            view.PlayHands(task);
        }

        if (setup != null && setup.IsOwner)
        {
            setup.ShowHands(task);
            SoldierTracks.NoteHands(setup, task);
        }
    }

    private Component FindReviveTarget()
    {
        if (playerCamera == null || localPlayerTeam == null)
        {
            return null;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        RaycastHit[] hits = Physics.SphereCastAll(ray, reviveRadius, reviveDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0)
        {
            return null;
        }

        Component closestValidTarget = null;
        float closestDistance = float.MaxValue;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null)
            {
                continue;
            }

            Component candidate = null;

            PlayerNetworkHealth playerHealth = hit.collider.GetComponentInParent<PlayerNetworkHealth>();

            if (playerHealth != null)
            {
                if (playerHealth.CanBeRevivedBy(localPlayerTeam) && LocalPlayerCanRevivePlayers())
                {
                    candidate = playerHealth;
                }
            }
            else
            {
                HealthComponent health = hit.collider.GetComponentInParent<HealthComponent>();

                if (health != null && health.CanBeRevivedBy(localPlayerTeam))
                {
                    candidate = health;
                }
            }

            // Not through a wall.
            if (candidate == null || !ServerValidation.CanTouch(ray.origin, hit))
            {
                continue;
            }

            if (hit.distance < closestDistance)
            {
                closestDistance = hit.distance;
                closestValidTarget = candidate;
            }
        }

        return closestValidTarget;
    }

    private float SnapTimerToCheckpoint()
    {
        float holdTime = Mathf.Max(0.01f, reviveHoldTime);
        float checkpoint = Mathf.Floor(Mathf.Clamp01(reviveTimer / holdTime) / 0.25f) * 0.25f;
        checkpoint = Mathf.Min(checkpoint, 0.75f);
        reviveTimer = checkpoint * holdTime;

        return checkpoint;
    }

    private bool IsStillRevivable(Component target)
    {
        if (target is PlayerNetworkHealth playerHealth)
        {
            return playerHealth.CanBeRevivedBy(localPlayerTeam);
        }

        if (target is HealthComponent dummyHealth)
        {
            return dummyHealth.CanBeRevivedBy(localPlayerTeam);
        }

        return false;
    }

    private void HidePromptAndReset()
    {
        ShowReviving(false);
        currentTarget = null;
        reviveTimer = 0f;

        if (revivePromptUI != null)
        {
            revivePromptUI.Hide();
        }
    }
}