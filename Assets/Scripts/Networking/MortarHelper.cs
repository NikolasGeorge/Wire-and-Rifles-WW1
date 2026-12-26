using UnityEngine;
using UnityEngine.InputSystem;

// The second man at a trench mortar (the user: "players can assist a mortar which speeds up loading by 55% and
// increases turn speed"): any mate who comes up to one that is manned presses Interact and is at it, both hands
// busy. Who it is the server says (FortificationManager.Assist.cs). He goes by walking away, by Interact again,
// or by what he does when he is attacked: sprint, jump, left mouse. On the owner's player.
public class MortarHelper : MonoBehaviour
{
    public static MortarHelper Local { get; private set; }

    // Checked with GasMask.HandsBusy.
    public static bool Busy => Local != null && Local.at;

    // The Interact key is the mortar's: before it is a building's, or a taking from the gunner, whose hands are full.
    public static bool AtOne => Local != null && (Local.at || Local.offered != null);

    private PlayerNetworkSetup setup;
    private PlayerItemSlots slots;
    private FirstPersonView view;
    private static GUIStyle style;

    private MortarGun helps, offered;
    private bool at;
    private float askedAt = -9f, quitAt = -9f;

    private void OnEnable() => Local = this;

    private void OnDisable()
    {
        End();
        if (Local == this) Local = null;
    }

    private void Start()
    {
        setup = GetComponent<PlayerNetworkSetup>();
        slots = GetComponent<PlayerItemSlots>();
        enabled = !FrontAmbience.Headless;
        useGUILayout = false;
    }

    private static bool ScreenFree => !PauseMenu.IsOpen && !ChatBox.BlocksInput && !FortificationBuilder.MenuOpen && !SpawnSwoop.IsPlaying;

    private void Update()
    {
        if (setup == null || !setup.IsSpawned || FortificationManager.Instance == null)
        {
            return;
        }

        // The server's word; for a moment after he left it may be an old one.
        MortarGun his = setup.IsAliveNow() && Time.time - quitAt > 1f ? MortarGun.HelpedBy(setup.OwnerId) : null;

        if (at && (his == null || his != helps))
        {
            End();
        }

        if (!at && his != null)
        {
            Begin(his);
        }

        if (at)
        {
            offered = null;

            if (GasMask.OnOrOff || !MortarGun.InReach(helps, transform.position) || (ScreenFree && WantsAway()))
            {
                FortificationManager.Instance.RequestHelpMortar(helps.Structure.id, false);
                quitAt = Time.time;
                End();
            }

            return;
        }

        offered = Find();

        if (offered != null && GameSettings.Pressed(GameAction.Interact) && Time.time - askedAt > 0.5f)
        {
            askedAt = Time.time;
            FortificationManager.Instance.RequestHelpMortar(offered.Structure.id, true);
        }
    }

    private static bool WantsAway() => GameSettings.Pressed(GameAction.Interact) || GameSettings.Pressed(GameAction.Jump) || GameSettings.Pressed(GameAction.Sprint)
        || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);

    private MortarGun Find()
    {
        if (!setup.IsAliveNow() || !ScreenFree || slots == null || slots.IsCooking || GasMask.HandsBusy || setup.AtEliteCrate || ReviveInteractor.HasTarget
            || (TryGetComponent(out FortificationBuilder builder) && builder.Placing))
        {
            return null;
        }

        MortarGun near = MortarGun.Near(transform.position, MortarGun.HelpReach);
        return near != null && near.Structure != null && !near.Structure.placedHere && near.Structure.team == setup.AssignedTeam && near.Manned && near.Helper < 0 ? near : null;
    }

    private void Begin(MortarGun gun)
    {
        helps = gun;
        at = true;
        Show(HeldAction.Build);
    }

    private void End()
    {
        if (at)
        {
            at = false;
            helps = null;
            Show(HeldAction.None);
        }
    }

    // His hands at it, in his own view and for everyone else.
    private void Show(HeldAction task)
    {
        if (setup == null || !setup.IsSpawned || GasMask.OnOrOff)
        {
            return;
        }

        view = view != null ? view : GetComponentInChildren<FirstPersonView>();
        if (view != null) view.PlayHands(task);
        setup.ShowHands(task);
        SoldierTracks.NoteHands(setup, task);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || (!at && offered == null) || PauseMenu.IsOpen)
        {
            return;
        }

        style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = false };
        style.normal.textColor = Color.white;
        string key = GameSettings.DisplayName(GameAction.Interact);
        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        var panel = new Rect(GuiScale.Width * 0.5f - 240f, GuiScale.Height * 0.67f, 480f, 32f);
        GuiScale.RoundedBox(panel, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
        GUI.Label(panel, at ? "HELPING AT THE MORTAR     " + key + ": LEAVE IT" : key + ": HELP AT THE MORTAR (LOADS AND TURNS FASTER)", style);
        GUI.matrix = before;
    }
}
