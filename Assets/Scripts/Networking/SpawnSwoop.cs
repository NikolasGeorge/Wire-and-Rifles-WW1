using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Spawning: the deploy map's camera flies down into the soldier's eyes
// (path in SpawnSwoopRules). Lives on ClassSelectHud's DeployMapCamera. It
// follows the player's own camera, so he can already look and walk; only
// firing waits, and a click (fire or aim) lands at once. On the way down his
// own body stands there and the first-person arms and weapon stay hidden.
// Runs after everything that moves the player's camera.
[DefaultExecutionOrder(1000)]
public class SpawnSwoop : MonoBehaviour
{
    // Weapons, items and the crosshair wait while this is true.
    public static bool IsPlaying { get; private set; }

    // Headless servers and bots never draw it.
    public static bool CanPlay => !Application.isBatchMode && SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null;

    public float MapFogShare => SpawnSwoopRules.MapFogShare(progress);

    private Camera view;
    private Camera playerCamera;
    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private float duration;
    private float elapsed;
    private float progress;
    private Vector3 startPosition;
    private float startYaw;
    private float mapFieldOfView;
    private bool bodyShown;
    private readonly List<Renderer> viewModel = new List<Renderer>();

    public void Begin(Camera player, PlayerNetworkSetup playerSetup, float seconds)
    {
        if (IsPlaying || player == null || playerSetup == null || seconds <= 0f)
        {
            return;
        }

        view = GetComponent<Camera>();
        playerCamera = player;
        setup = playerSetup;
        health = playerSetup.GetComponent<PlayerNetworkHealth>();
        duration = seconds;
        elapsed = 0f;
        progress = 0f;
        startPosition = transform.position;
        startYaw = Mathf.Atan2(transform.up.x, transform.up.z) * Mathf.Rad2Deg; // looking straight down
        mapFieldOfView = view.fieldOfView;

        // One view is drawn, not two; and with the player's own grading, so
        // nothing changes at the landing.
        playerCamera.enabled = false;
        SetPostProcessing(true);
        setup.ShowOwnBody(true);
        bodyShown = true;
        IsPlaying = true;
    }

    // Straight to the end (the player left, the round reset).
    public void Cancel() => End(false);

    private void OnDisable() => End(false);

    private void LateUpdate()
    {
        if (!IsPlaying)
        {
            return;
        }

        if (playerCamera == null || (health != null && health.State != PlayerLifeState.Alive) || SkipPressed())
        {
            End(false);
            return;
        }

        // The spawn itself can cost a long frame; it must not eat the flight.
        elapsed += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        progress = Mathf.Clamp01(elapsed / duration);

        if (progress >= 1f)
        {
            End(true);
            return;
        }

        HideViewModel(true);
        Place(progress);
    }

    private void Place(float t)
    {
        Transform eye = playerCamera.transform;
        Vector3 angles = eye.eulerAngles;
        float height = SpawnSwoopRules.Height(t, startPosition.y - eye.position.y);
        Vector3 across = startPosition - eye.position;
        across.y = 0f;
        Vector3 back = Quaternion.Euler(0f, angles.y, 0f) * Vector3.back;

        Vector3 position = eye.position + Vector3.up * height
            + across * (1f - SpawnSwoopRules.Slide(t))
            + back * SpawnSwoopRules.Behind(t, height);
        Quaternion rotation = Quaternion.Euler(
            SpawnSwoopRules.Pitch(t, Mathf.DeltaAngle(0f, angles.x)),
            SpawnSwoopRules.Yaw(t, startYaw, angles.y), 0f);

        transform.SetPositionAndRotation(position, Quaternion.Slerp(rotation, eye.rotation, SpawnSwoopRules.Settle(t)));

        float distance = Vector3.Distance(position, eye.position);
        view.fieldOfView = Mathf.Lerp(mapFieldOfView, playerCamera.fieldOfView, SpawnSwoopRules.Zoom(t));
        view.nearClipPlane = SpawnSwoopRules.NearClip(distance, playerCamera.nearClipPlane);

        if (bodyShown && !SpawnSwoopRules.ShowsBody(distance))
        {
            bodyShown = false;
            setup.ShowOwnBody(false);
        }
    }

    private bool SkipPressed()
    {
        return elapsed > SpawnSwoopRules.SkipAfterSeconds && Mouse.current != null
            && (Mouse.current.leftButton.wasPressedThisFrame || Mouse.current.rightButton.isPressed);
    }

    // forceRenderingOff, not enabled: the weapon and arms code switches
    // renderers on and off itself. Collected every frame, as the arms and
    // the weapon model are built in the first frames of a life.
    private void HideViewModel(bool hide)
    {
        playerCamera.GetComponentsInChildren(true, viewModel);

        foreach (Renderer part in viewModel)
        {
            part.forceRenderingOff = hide;
        }

        viewModel.Clear();
    }

    private void End(bool landed)
    {
        if (!IsPlaying)
        {
            return;
        }

        IsPlaying = false;
        progress = 1f;

        if (playerCamera != null)
        {
            HideViewModel(false);
            playerCamera.enabled = true;
        }

        if (setup != null)
        {
            setup.ShowOwnBody(false);

            // He brings the weapon up as the view reaches him.
            if (landed && setup.TryGetComponent(out FirstPersonView hands))
            {
                hands.PlayDraw();
            }
        }

        // Ready for the next deploy map.
        if (view != null)
        {
            view.enabled = false;
            view.fieldOfView = mapFieldOfView;
            view.nearClipPlane = SpawnSwoopRules.MapNearClip;
            SetPostProcessing(false);
        }

        playerCamera = null;
        setup = null;
        health = null;
    }

    private void SetPostProcessing(bool on)
    {
        UniversalAdditionalCameraData data = view.GetUniversalAdditionalCameraData();

        if (data != null)
        {
            data.renderPostProcessing = on;
        }
    }
}
