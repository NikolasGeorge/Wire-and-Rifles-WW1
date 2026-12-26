using FishNet.Object;
using UnityEngine;

// The player's own bayonet charge (put on the owner by PlayerNetworkSetup): starts it, keeps
// him going (PlayerController asks Local), feels for the man in front of him and shows how
// much of it is left. Numbers in ChargeRules; damage in PlayerNetworkSetup.Charge.cs.
public class BayonetCharge : MonoBehaviour
{
    public static BayonetCharge Local;

    // Charging, or the blade still in him: his hands do nothing else.
    public static bool Busy => Local != null && (Local.Charging || Local.Rooted);

    public Camera playerCamera;

    public bool Charging { get; private set; }
    public bool Rooted => Time.time < rootedUntil;
    public bool Winded => Time.time < windedUntil;
    public float ReadyIn => Mathf.Max(0f, readyAt - Time.time);

    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private PlayerController controller;
    private PlayerItemSlots slots;
    private CharacterController body;
    private float began, readyAt, rootedUntil, windedUntil, stuckFor;

    private void Awake()
    {
        Local = this;
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        controller = GetComponent<PlayerController>();
        body = GetComponent<CharacterController>();
        useGUILayout = false;
    }

    private void OnDestroy()
    {
        if (Local == this)
        {
            Local = null;
        }
    }

    private bool Alive => health == null || health.State == PlayerLifeState.Alive;

    private void Update()
    {
        // The slots are put on him after this.
        if (setup == null || !setup.IsSpawned || controller == null || slots == null && !TryGetComponent(out slots))
        {
            return;
        }

        if (Charging)
        {
            Run();
        }
        else if (GameSettings.Pressed(GameAction.Charge))
        {
            TryBegin();
        }
    }

    private void TryBegin()
    {
        if (!Alive || Rooted || GasMask.HandsBusy || PauseMenu.IsOpen || FortificationBuilder.MenuOpen || SpawnSwoop.IsPlaying)
        {
            return;
        }

        // One key, as in Battlefield 1: at a run with a bayonet the charge, else a blow with his tool.
        bool runs = slots.ActiveSlot == 1 && setup.HasBayonet && controller.IsSprinting && controller.IsGrounded;

        if (!runs || ReadyIn > 0f)
        {
            if (runs) slots.ShowKitMessage("CHARGE AGAIN IN  " + Mathf.CeilToInt(ReadyIn) + "s");
            slots.QuickMelee();
        }
        else
        {
            Charging = true;
            began = Time.time;
            stuckFor = 0f;
            Show(HeldAction.Charge);
            setup.PlayChargeYell();
            setup.RequestCharge();
        }
    }

    private void Run()
    {
        float ranFor = Time.time - began;
        Vector3 speed = body != null ? body.velocity : Vector3.zero;
        speed.y = 0f;
        stuckFor = ranFor > 0.3f && speed.magnitude < 1f ? stuckFor + Time.deltaTime : 0f;

        if (!Alive || ranFor >= ChargeRules.Seconds || stuckFor > 0.2f || controller.IsClambering || controller.IsOnLadder)
        {
            End();
            Show(HeldAction.None);
        }
        else if (FindMan(out Vector3 origin, out Vector3 point, out NetworkObject man, out int post))
        {
            End();
            rootedUntil = Time.time + ChargeRules.TakedownSeconds;
            Show(HeldAction.Thrust);
            ProceduralAudio.PlayAt(ProceduralAudio.MeleeFlesh, point, 0.9f);
            setup.RequestChargeHit(origin, point, man, post);
        }
    }

    private void End()
    {
        Charging = false;
        windedUntil = Time.time + ChargeRules.WindedSeconds;
        readyAt = Time.time + ChargeRules.CooldownSeconds;
    }

    // The server says he is dead: breath enough for the next.
    public void GotHim()
    {
        windedUntil = 0f;
        readyAt = 0f;
    }

    private void Show(HeldAction action)
    {
        if (TryGetComponent(out FirstPersonView view))
        {
            view.PlayHands(action);
        }

        setup.ShowHands(action);
        SoldierTracks.NoteHands(setup, action);
    }

    // Straight ahead, a hand's breadth to either side, and at his belt.
    private static readonly Vector2[] Feelers = { Vector2.zero, new Vector2(-7f, 0f), new Vector2(7f, 0f), new Vector2(0f, 14f) };

    private bool FindMan(out Vector3 origin, out Vector3 point, out NetworkObject man, out int post)
    {
        origin = playerCamera.transform.position;
        point = origin;
        man = null;
        post = -1;

        foreach (Vector2 feeler in Feelers)
        {
            var ray = new Ray(origin, playerCamera.transform.rotation * Quaternion.Euler(feeler.y, feeler.x, 0f) * Vector3.forward);

            if (!SoldierHitboxes.Raycast(ray, out RaycastHit hit, ChargeRules.Reach, out _))
            {
                continue;
            }

            point = hit.point;
            GarrisonBody soldier = hit.collider.GetComponentInParent<GarrisonBody>();

            if (soldier != null && soldier.PostIndex >= 0)
            {
                if (GarrisonManager.Instance != null && GarrisonManager.Instance.TeamOf(soldier.PostIndex) != setup.AssignedTeam)
                {
                    post = soldier.PostIndex;
                    return true;
                }

                continue;
            }

            PlayerNetworkSetup other = hit.collider.GetComponentInParent<PlayerNetworkSetup>();

            if (other != null && other != setup && other.AssignedTeam != setup.AssignedTeam
                && (!other.TryGetComponent(out PlayerNetworkHealth his) || his.State != PlayerLifeState.Dead))
            {
                man = other.NetworkObject;
                return true;
            }
        }

        return false;
    }

    // ---- What he sees of it: a ring of dots round the crosshair that runs out ----

    private const int Dots = 36;
    private static readonly Vector2[] dotAt = new Vector2[Dots];

    private void OnGUI()
    {
        if (!Charging || Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (dotAt[0] == Vector2.zero)
        {
            for (int i = 0; i < Dots; i++)
            {
                float turn = i * 2f * Mathf.PI / Dots;
                dotAt[i] = new Vector2(Mathf.Sin(turn), -Mathf.Cos(turn)) * 46f;
            }
        }

        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        var middle = new Vector2(GuiScale.Width * 0.5f, GuiScale.Height * 0.5f);
        float left = ChargeRules.Left(Time.time - began) * Dots;

        for (int i = 0; i < Dots; i++)
        {
            var dot = new Rect(middle.x + dotAt[i].x - 2.5f, middle.y + dotAt[i].y - 2.5f, 5f, 5f);
            GuiScale.RoundedBox(dot, i < left ? new Color(0.95f, 0.9f, 0.78f, 0.95f) : new Color(0f, 0f, 0f, 0.35f), 2.5f);
        }

        GUI.matrix = before;
    }
}
