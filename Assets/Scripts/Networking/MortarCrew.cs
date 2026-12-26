using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

// The Support at his trench mortar, on his own screen. The user wants it as in Arma, not as in
// Battlefield 1: he crouches behind it and sees no more than his own eyes do. He turns it to a
// number on its dial and tips the tube to another, by hand; how far that throws it he reads off a
// table of ranges, printed for this one alone (MortarRules.Sights, against calculators). On his map (right mouse) he measures, and pencils in what he wants to hit. Nothing
// shows him where a bomb will fall or has fallen, nor how the wind is (WindRules): he looks, or a mate tells him, and he lays it
// again. // again. With a spotter there is nothing to reckon: a click on his marker on the map lays it there and fires. MortarRules has the numbers, FortificationManager.Mortar.cs is the server's side.
// After everything that moves the player and his own camera.
[DefaultExecutionOrder(900)]
public class MortarCrew : MonoBehaviour
{
    public static MortarCrew Local { get; private set; }

    // Both hands are at it: checked with GasMask.HandsBusy.
    public static bool Busy => Local != null && Local.Serving;

    // His own soldier is there to be seen.
    public static bool Shows(PlayerNetworkSetup who) => Busy && Local.setup == who;

    public Camera playerCamera;

    public bool Serving => gun != null && manned;
    public Camera View => Serving && view != null && view.enabled ? view : null;

    // Where his own head is, whatever he looks at.
    public Vector3 Eye => playerCamera != null ? playerCamera.transform.position : transform.position + Vector3.up;

    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private PlayerItemSlots slots;

    private MortarGun gun, mapped;
    private bool manned;
    private MortarGun former;
    private float awaitedTill, nextSetDown;
    private bool letGo;

    // As it is laid: degrees from the way it was set down, and how far up the tube is tipped.
    private float turned, elevation = 75f;
    private float askedAt = -9f, saidAt = -9f, firedAt = -9f, laidAt;
    private Vector2 laid;

    private float Metres => MortarRules.RangeOf(elevation);
    private float Bearing => Mathf.Repeat(gun.transform.eulerAngles.y + turned, 360f);

    private const float ReachToServe = 1.5f;
    public const float LooksDown = 46f; // others see him bent over it

    private void OnEnable() => Local = this;

    private void OnDisable()
    {
        Leave();
        if (Local == this) Local = null;
    }

    private void Start()
    {
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        slots = GetComponent<PlayerItemSlots>();
    }

    private bool Alive => health == null || health.State == PlayerLifeState.Alive;
    private static bool ScreenFree => !PauseMenu.IsOpen && !ChatBox.BlocksInput && !FortificationBuilder.MenuOpen && !SpawnSwoop.IsPlaying;

    // ---- To it and away from it ----

    // Left mouse with it in his hands.
    public void SetDown()
    {
        if (FrontAmbience.Headless || Time.time < nextSetDown || FortificationManager.Instance == null || slots == null)
        {
            return;
        }

        if (!FortificationManager.MortarSpot(transform.position, transform.forward, out Vector3 at, out string why))
        {
            slots.ShowKitMessage(why);
            return;
        }

        nextSetDown = Time.time + MortarRules.SetUpWait;
        awaitedTill = Time.time + 3f;
        former = MortarGun.Own;
        FortificationManager.Instance.RequestPlaceMortar(at, transform.eulerAngles.y);
    }

    // His own one, near enough to be manned: the Interact key is its before it is a building's.
    public bool AtOwn { get; private set; }

    private MortarGun FindOwn()
    {
        MortarGun own = MortarGun.Own;

        if (own == null || setup == null || slots == null || !setup.Carries(EquipmentType.Mortar) || slots.IsCooking
            || GasMask.HandsBusy || setup.AtEliteCrate || setup.CanTakeNow || !Alive || !ScreenFree)
        {
            return null;
        }

        Vector3 off = own.transform.position - transform.position;
        return Mathf.Abs(off.y) < 1f && new Vector2(off.x, off.z).magnitude < ReachToServe ? own : null;
    }

    private void Man(MortarGun own)
    {
        if (!slots.TakeOut(EquipmentType.Mortar))
        {
            return;
        }

        gun = own;
        manned = true;
        awaitedTill = 0f;
        letGo = false;
        mapUp = false;
        elevation = MortarRules.OnTheDial(MortarRules.Elevation(gun.Range), MortarRules.ElevationStep);
        // Whole notches of the compass, not of the way he happened to stand.
        turned = Mathf.Clamp(MortarRules.OnTheDial(gun.transform.eulerAngles.y + gun.Yaw, MortarRules.BearingStep) - gun.transform.eulerAngles.y, -MortarRules.Traverse, MortarRules.Traverse);
        laid = new Vector2(turned, elevation);
        look = new Vector2(0f, StartsDown);

        // One picture for as long as it stands there: his bombs are not on it.
        if (mapped != gun)
        {
            mapped = gun;
            crosses.Clear();
            pencil = new Vector2(0f, 100f);
            photographed = false;
        }

        zones = FindObjectsByType<ObjectiveCaptureZone>();
        setup.ShowHands(HeldAction.Mortar);
        setup.ShowOwnHands(HeldAction.Mortar);
        SoldierTracks.NoteHands(setup, HeldAction.Mortar);
        SeeForHimself(true);
    }

    // Also from PlayerNetworkHealth, the moment he goes down: before he sees himself fall.
    public void Leave()
    {
        if (!manned)
        {
            return;
        }

        manned = false;
        mapUp = false;
        gun = null;
        toMark = thenFire = false;
        SeeForHimself(false);

        if (setup != null && setup.IsSpawned)
        {
            setup.ShowOwnHands(HeldAction.None);
            setup.ShowHands(HeldAction.None);
            SoldierTracks.NoteHands(setup, HeldAction.None);
        }

        if (slots != null && Alive && slots.HasOut(EquipmentType.Mortar))
        {
            slots.BackToGun();
        }
    }

    private void Update()
    {
        if (setup == null || !setup.IsSpawned)
        {
            return;
        }

        if (manned && (gun == null || !Alive || !slots.HasOut(EquipmentType.Mortar)))
        {
            Leave();
        }

        if (!manned)
        {
            MortarGun own = FindOwn();
            AtOwn = own != null;

            // The one he has just set down is there: at it at once.
            if (own != null && own != former && Time.time < awaitedTill)
            {
                Man(own);
            }
            else if (own != null && GameSettings.Pressed(GameAction.Interact) && !(TryGetComponent(out FortificationBuilder builder) && builder.Placing))
            {
                Man(own);
            }

            return;
        }

        AtOwn = false;
        gun.Lay(turned, Metres);
        TellTheOthers();
        FortificationManager.Instance.Marked(setup.AssignedTeam, spots);
        LayItself();

        if (!ScreenFree || Keyboard.current == null || Mouse.current == null)
        {
            return;
        }

        if (Keyboard.current.xKey.wasPressedThisFrame || GameSettings.Pressed(GameAction.Interact) || GameSettings.Pressed(GameAction.Jump))
        {
            Leave();
            return;
        }

        if (Mouse.current.rightButton.wasPressedThisFrame)
        {
            mapUp = !mapUp;
            letGo = false;
        }

        if (GameSettings.Pressed(GameAction.Reload))
        {
            LayOnMark();
        }

        // His own hands on the wheels again.
        if (GameSettings.Held(GameAction.MoveLeft) || GameSettings.Held(GameAction.MoveRight) || GameSettings.Held(GameAction.MoveForward) || GameSettings.Held(GameAction.MoveBackward))
        {
            toMark = thenFire = false;
        }

        turned = Mathf.Clamp(turned + side.Heavy(GameAction.MoveLeft, GameAction.MoveRight, MortarRules.BearingStep / MortarRules.TurnSpeed(gun.Helped)) * MortarRules.BearingStep, -MortarRules.Traverse, MortarRules.Traverse);
        elevation = Mathf.Clamp(elevation + tip.Steps(GameAction.MoveBackward, GameAction.MoveForward) * MortarRules.ElevationStep, MortarRules.LeastElevation, MortarRules.MostElevation);

        // The click that set it down, or that put the map away, fires nothing.
        letGo |= !Mouse.current.leftButton.isPressed;

        if (!letGo || !Mouse.current.leftButton.wasPressedThisFrame)
        {
            return;
        }

        if (mapUp && UnderPencil() is int marker && marker >= 0)
        {
            LayOn(spots[marker].at, true);
        }
        else if (mapUp)
        {
            Pencil();
        }
        else
        {
            Shoot();
        }
    }

    // ---- What the spotters have marked ----

    private bool toMark, thenFire;
    private const float OnMarker = 9f; // metres on the map from the pencil to one that a click means
    private float markTurn, markUp;

    // As it stands now it is laid on that one.
    private bool LaidOn(Vector3 mark)
    {
        Vector3 spot = Quaternion.Inverse(gun.transform.rotation) * (mark - gun.transform.position);
        Vector3 laidFor = Quaternion.Euler(0f, turned, 0f) * Vector3.forward * Metres;
        return new Vector2(spot.x - laidFor.x, spot.z - laidFor.z).sqrMagnitude < 9f;
    }

    // On to the next one of them; else to the one that most of them have marked.
    private void LayOnMark()
    {
        if (spots.Count == 0)
        {
            Refused("NOBODY HAS MARKED ANYTHING");
            return;
        }

        int on = spots.FindIndex(s => LaidOn(s.at)), to = on >= 0 ? (on + 1) % spots.Count : 0;

        for (int i = 0; on < 0 && i < spots.Count; i++)
        {
            if (spots[i].spotters > spots[to].spotters) to = i;
        }

        LayOn(spots[to].at, false);
    }

    private int UnderPencil()
    {
        int nearest = -1;
        float best = OnMarker;

        for (int i = 0; i < spots.Count; i++)
        {
            float off = Vector2.Distance(FromIt(spots[i].at), pencil);

            if (off < best)
            {
                best = off;
                nearest = i;
            }
        }

        return nearest;
    }

    // fire: as soon as it is laid and there is a bomb to hand. One click, one bomb.
    private void LayOn(Vector3 mark, bool fire)
    {
        Vector3 spot = Quaternion.Inverse(gun.transform.rotation) * (mark - gun.transform.position);
        string refusal = MortarRules.LayOn(spot.x, spot.z, out markTurn, out markUp);
        toMark = refusal == null;
        thenFire = toMark && fire;
        if (refusal != null) Refused(refusal);
    }

    // No quicker than he could by hand.
    private void LayItself()
    {
        if (toMark)
        {
            turned = Mathf.MoveTowards(turned, markTurn, MortarRules.TurnSpeed(gun.Helped) * Time.deltaTime);
            elevation = Mathf.MoveTowards(elevation, markUp, 25f * Time.deltaTime);
            toMark = turned != markTurn || elevation != markUp;
        }
        else if (thenFire && (FortificationManager.Instance.MortarBombs <= 0 || (FortificationManager.Instance.MortarLoadLeft <= 0f && Time.time - askedAt >= 0.4f)))
        {
            thenFire = false;
            Shoot();
        }
    }

    // ---- Laying it, firing it ----

    // A hand wheel: a notch at a time, held down one after the other, with Sprint quickly.
    private struct Wheel
    {
        private float next, free;
        private int way;

        // The whole of it has to come round: never quicker than a notch in so long, however often he presses.
        public int Heavy(GameAction less, GameAction more, float every)
        {
            int now = (GameSettings.Held(more) ? 1 : 0) - (GameSettings.Held(less) ? 1 : 0);
            bool begins = now != way;
            way = now;

            if (now == 0 || Time.time < free || (!begins && Time.time < next))
            {
                return 0;
            }

            free = begins ? Time.time + every : Mathf.Max(next, Time.time - 0.05f) + every;
            next = begins ? Time.time + Mathf.Max(every, 0.3f) : free;
            return now;
        }

        public int Steps(GameAction less, GameAction more)
        {
            int now = (GameSettings.Held(more) ? 1 : 0) - (GameSettings.Held(less) ? 1 : 0);
            bool quick = GameSettings.Held(GameAction.Sprint);

            if (now == 0 || now != way)
            {
                way = now;
                next = Time.time + (quick ? 0.05f : 0.35f);
                return now;
            }

            if (Time.time < next)
            {
                return 0;
            }

            next = Time.time + (quick ? 0.03f : 0.09f);
            return quick ? now * 3 : now;
        }
    }

    private Wheel side, tip;

    // PlayerController hands him the mouse, in degrees: he looks about, or moves the pencil.
    public void Look(Vector2 degrees)
    {
        if (!Serving || degrees == Vector2.zero)
        {
            return;
        }

        if (mapUp)
        {
            pencil += degrees * MetresPerDegree;
            pencil.x = Mathf.Clamp(pencil.x, -MapAcross * 0.5f, MapAcross * 0.5f);
            pencil.y = Mathf.Clamp(pencil.y, -MapBehind, MapAcross - MapBehind);
            return;
        }

        look.x = Mathf.Clamp(look.x + degrees.x, -100f, 100f);
        look.y = Mathf.Clamp(look.y - degrees.y, -50f, 72f);
    }

    private void TellTheOthers()
    {
        var now = new Vector2(turned, elevation);

        if (Time.time - laidAt < 0.25f || Vector2.Distance(laid, now) < 0.9f)
        {
            return;
        }

        laidAt = Time.time;
        laid = now;
        FortificationManager.Instance.RequestLayMortar(gun.Structure.id, turned, Metres);
    }

    private void Shoot()
    {
        FortificationManager manager = FortificationManager.Instance;

        // Till the server has answered the last one.
        if (Time.time - askedAt < 0.4f || manager.MortarBombs <= 0 || manager.MortarLoadLeft > 0f)
        {
            if (manager.MortarBombs <= 0) Refused("NO BOMBS LEFT");
            else if (manager.MortarSettles) Refused("NOT FIRM YET");
            return;
        }

        string refusal = manager.MortarRefusal(setup.AssignedTeam, gun.Muzzle, Bearing, Metres, out _, out _, manager.Wind);

        if (refusal != null)
        {
            Refused(refusal);
            return;
        }

        askedAt = Time.time;
        manager.RequestFireMortar(gun.Structure.id, turned, Metres);
    }

    private string word;
    private bool good;

    public void Refused(string why)
    {
        word = why;
        good = false;
        saidAt = Time.time;
    }

    // A spotter has marked something for him (FortificationManager.Spotters.cs).
    public void Marked()
    {
        word = "A SPOTTER HAS MARKED A TARGET";
        good = true;
        saidAt = Time.time;
    }

    private readonly List<(Vector3 at, int spotters, float left)> spots = new List<(Vector3 at, int spotters, float left)>();

    private Vector2 FromIt(Vector3 world)
    {
        Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, mapped.transform.eulerAngles.y, 0f)) * (world - mapped.transform.position);
        return new Vector2(local.x, local.z);
    }

    // The server let one go: he feels it.
    public void Fired() => firedAt = Time.time;

    // ---- Where he is meanwhile (PlayerController asks) ----

    // Behind it, going round it as it turns.
    public Vector3 Step(Vector3 feet)
    {
        Vector3 to = gun.transform.position - gun.Way * MortarGun.CrewBehind - feet;
        to.y = 0f;
        return to.magnitude < 0.03f ? Vector3.zero : Vector3.ClampMagnitude(to / Mathf.Max(0.001f, Time.deltaTime), 1.6f);
    }

    public Quaternion Facing(Quaternion now) => Quaternion.RotateTowards(now, Quaternion.LookRotation(gun.Way), 260f * Time.deltaTime);

    // ---- What he sees ----

    private Camera view;
    private Vector2 look; // to the right of the way it points, and down
    private readonly List<Renderer> viewModel = new List<Renderer>();

    // Where the eyes of a man are who crouches there, from the foot of the mortar. His own head with
    // all that is on it is drawn too small to see, or it would fill the view (as in DeathView).
    public static readonly Vector3 EyesFromIt = new Vector3(0.02f, 1.02f, -0.135f);
    public const float HeadScale = 0.01f;
    private Transform head;
    private Vector3 headScale;
    private readonly List<SkinnedMeshRenderer> skins = new List<SkinnedMeshRenderer>();

    private void HideHead()
    {
        if (head == null && setup.remoteBody != null)
        {
            foreach (Animator body in setup.remoteBody.GetComponentsInChildren<Animator>())
            {
                if (body.isHuman && body.GetBoneTransform(HumanBodyBones.Head) is Transform his && his != null)
                {
                    head = his;
                    headScale = his.localScale;
                    setup.remoteBody.GetComponentsInChildren(true, skins);
                    foreach (SkinnedMeshRenderer skin in skins) skin.forceMatrixRecalculationPerRender = true;
                    break;
                }
            }
        }

        if (head != null) head.localScale = headScale * HeadScale;
    }

    private void GiveHeadBack()
    {
        if (head == null)
        {
            return;
        }

        head.localScale = headScale;
        head = null;

        foreach (SkinnedMeshRenderer skin in skins)
        {
            if (skin != null) skin.forceMatrixRecalculationPerRender = false;
        }
    }

    // For one picture of him by another camera (KillPhotos).
    public static void WithHead(bool shown)
    {
        if (Busy && Local.head != null)
        {
            Local.head.localScale = Local.headScale * (shown ? 1f : HeadScale);
        }
    }

    public const float StartsDown = 35f;

    private void SeeForHimself(bool on)
    {
        if (playerCamera == null)
        {
            return;
        }

        if (on && view == null)
        {
            // His own child: whoever looks for the player over the camera finds him.
            var holder = new GameObject("Mortar View");
            holder.transform.SetParent(transform, false);
            view = holder.AddComponent<Camera>();
            view.CopyFrom(playerCamera);
            view.tag = playerCamera.tag;
            UniversalAdditionalCameraData mine = view.GetUniversalAdditionalCameraData(), his = playerCamera.GetUniversalAdditionalCameraData();
            mine.renderPostProcessing = his.renderPostProcessing;
            mine.antialiasing = his.antialiasing;
            mine.antialiasingQuality = his.antialiasingQuality;
            mine.renderShadows = his.renderShadows;
            mine.volumeLayerMask = his.volumeLayerMask;
        }

        if (on)
        {
            view.fieldOfView = GameSettings.FieldOfView;
            view.transform.SetPositionAndRotation(playerCamera.transform.position, playerCamera.transform.rotation);
        }

        if (view != null)
        {
            view.enabled = on;
        }

        playerCamera.enabled = !on;
        if (!on) GiveHeadBack();

        // Dead he sees his own soldier fall: that is DeathView's then.
        if (setup != null && (on || !DeathView.Of(setup)))
        {
            setup.ShowOwnBody(on);
        }

        HideViewModel(on);
    }

    // As on the way down from the deploy map (SpawnSwoop).
    private void HideViewModel(bool hide)
    {
        playerCamera.GetComponentsInChildren(true, viewModel);

        foreach (Renderer part in viewModel)
        {
            part.forceRenderingOff = hide;
        }

        viewModel.Clear();
    }

    private void LateUpdate()
    {
        if (!Serving || view == null)
        {
            return;
        }

        // The soldier may only have been built since.
        setup.ShowOwnBody(true);
        HideViewModel(true);
        HideHead();

        Vector3 eyes = gun.transform.position + Quaternion.LookRotation(gun.Way) * EyesFromIt;
        float since = Time.time - firedAt, jolt = since < 0.35f ? Mathf.Sin(since / 0.35f * Mathf.PI) * (1f - since / 0.35f) * 1.6f : 0f;
        Quaternion wanted = Quaternion.Euler(look.y - jolt, gun.transform.eulerAngles.y + gun.Turned + look.x, 0f);
        Transform eye = view.transform;
        eye.SetPositionAndRotation(Vector3.Lerp(eye.position, eyes, 1f - Mathf.Exp(-14f * Time.deltaTime)), Quaternion.Slerp(eye.rotation, wanted, 1f - Mathf.Exp(-45f * Time.deltaTime)));

        if (!photographed)
        {
            photographed = true;
            Photograph();
        }
    }

    private void OnDestroy()
    {
        if (lens != null) Destroy(lens.gameObject);
        if (map != null) { map.Release(); Destroy(map); }
    }

    // ---- The map ----
    // A photograph from the air, taken once as he sets it down, with squares of 10 and 50 metres.
    // Nobody is on it, neither mates nor enemies, and nothing of where his bombs go.

    public const float MapAcross = 250f, MapBehind = 25f; // metres, and how many of them behind the mortar
    private const float MetresPerDegree = 2.2f;           // the pencil, of what would turn his head
    private const int MapSize = 1024, MostCrosses = 3, MostSpots = 3;
    private Camera lens;
    private RenderTexture map;
    private bool mapUp, photographed;
    private Vector2 pencil = new Vector2(0f, 100f); // metres to the right and ahead, as it was set down
    private readonly List<Vector2> crosses = new List<Vector2>();
    private ObjectiveCaptureZone[] zones = new ObjectiveCaptureZone[0];
    private static Texture2D scale;

    // A cross where the pencil is; on one that is there already: rubbed out.
    private void Pencil()
    {
        int there = crosses.FindIndex(c => Vector2.Distance(c, pencil) < 5f);

        if (there >= 0)
        {
            crosses.RemoveAt(there);
            return;
        }

        if (crosses.Count >= MostCrosses)
        {
            crosses.RemoveAt(0);
        }

        crosses.Add(pencil);
    }

    // Both dials of this one, and its table.
    private int sights;
    private float turnFrom, tubeFrom;
    private (string metres, string up, string seconds)[] table;

    private void ReadSights()
    {
        int its = FortificationManager.Instance.MortarSights;

        if (table == null || its != sights)
        {
            sights = its;
            MortarRules.Sights(its, out turnFrom, out tubeFrom);
            table = MakeTable(tubeFrom);
        }
    }

    private string OnTurnDial(float compass) => Mathf.Repeat(MortarRules.OnTheDial(compass + turnFrom, 0.1f), 360f).ToString("000.0", Plain) + "\u00b0";

    // What the dial would say to a spot on it, and a ruler.
    private string Measured(Vector2 spot) =>
        OnTurnDial(MortarRules.OnTheDial(mapped.transform.eulerAngles.y + Mathf.Atan2(spot.x, spot.y) * Mathf.Rad2Deg, MortarRules.BearingStep)) + "   " + Mathf.RoundToInt(spot.magnitude) + " M";

    private static readonly System.Globalization.CultureInfo Plain = System.Globalization.CultureInfo.InvariantCulture;

    private void Photograph()
    {
        using FrameCosts.Taken cost = FrameCosts.Of("mortar map");

        if (map == null)
        {
            map = new RenderTexture(MapSize, MapSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Mortar Map" };
        }

        TakeMap(ref lens, gun.transform, map);
    }

    // Editor pictures too.
    public static void TakeMap(ref Camera lens, Transform from, RenderTexture on)
    {
        if (lens == null)
        {
            lens = KillPhotos.MakeLens("Mortar Map Camera");
            lens.orthographic = true;
            lens.orthographicSize = MapAcross * 0.5f;
            lens.nearClipPlane = 1f;
            lens.farClipPlane = 220f;
        }

        lens.transform.SetPositionAndRotation(from.position + from.forward * (MapAcross * 0.5f - MapBehind) + Vector3.up * 110f, Quaternion.LookRotation(Vector3.down, from.forward));
        lens.targetTexture = on;

        // Everything there is on it, as if from close by; no haze.
        bool fog = RenderSettings.fog;
        float detail = QualitySettings.lodBias;
        RenderSettings.fog = false;
        QualitySettings.lodBias = detail * 5f;
        SoldierAnimationDriver.HideAll(true);
        lens.Render();
        SoldierAnimationDriver.HideAll(false);
        QualitySettings.lodBias = detail;
        RenderSettings.fog = fog;
        lens.targetTexture = null;
    }

    // The squares, and in pencil how far it turns and reaches; once and for all.
    public static Texture2D Scale()
    {
        if (scale != null)
        {
            return scale;
        }

        scale = new Texture2D(MapSize, MapSize, TextureFormat.RGBA32, false) { name = "Mortar Scale", wrapMode = TextureWrapMode.Clamp };
        var dots = new Color32[MapSize * MapSize];
        float metre = MapSize / MapAcross;

        for (int y = 0; y < MapSize; y++)
        for (int x = 0; x < MapSize; x++)
        {
            float right = (x + 0.5f) / metre - MapAcross * 0.5f, ahead = (y + 0.5f) / metre - MapBehind;

            float Line(float every, float wide) => Mathf.Clamp01(wide - Mathf.Min(Mathf.Abs(Mathf.Repeat(right + every * 0.5f, every) - every * 0.5f),
                Mathf.Abs(Mathf.Repeat(ahead + every * 0.5f, every) - every * 0.5f)) * metre);

            float far = Mathf.Sqrt(right * right + ahead * ahead), turns = Mathf.Abs(Mathf.Atan2(right, ahead)) * Mathf.Rad2Deg;
            float aside = (turns - MortarRules.Traverse) * Mathf.Deg2Rad * far; // metres past the side of what it covers
            float outside = Mathf.Max(Mathf.Max(far - MortarRules.MaxRange, MortarRules.MinRange - far), aside);
            float edge = Mathf.Clamp01(1.9f - Mathf.Abs(outside) * metre);
            float squares = Mathf.Max(Line(10f, 0.9f) * 0.2f, Line(50f, 1.5f) * 0.5f);
            dots[y * MapSize + x] = Color.Lerp(new Color(0.08f, 0.06f, 0.04f, squares), new Color(0.97f, 0.91f, 0.74f, 0.8f), edge);
        }

        scale.SetPixels32(dots);
        scale.Apply(false, Application.isPlaying);
        return scale;
    }

    // ---- HUD ----

    private static readonly Color Cream = new Color(0.95f, 0.92f, 0.82f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.32f);
    private static GUIStyle style;
    private static readonly Color Marker = new Color(1f, 0.8f, 0.3f);
    private static readonly Color Ink = new Color(0.13f, 0.1f, 0.07f, 0.95f);
    private static readonly Color Paper = new Color(0.85f, 0.79f, 0.65f, 0.96f);
    private const float Panel = 660f, CardWide = 268f, Row = 21f;

    private static void Words(Rect at, string text, int size, TextAnchor where, Color colour, bool heading = false)
    {
        style ??= new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow };
        style.font = null;
        style.fontSize = size;
        style.fontStyle = FontStyle.Bold;
        style.alignment = where;
        GUIStyle used = heading ? GuiFonts.Heading(new GUIStyle(style)) : style;
        used.normal.textColor = new Color(0f, 0f, 0f, 0.75f * colour.a);
        GUI.Label(new Rect(at.x + 1.5f, at.y + 1.5f, at.width, at.height), text, used);
        used.normal.textColor = colour;
        GUI.Label(at, text, used);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint || setup == null || !Alive)
        {
            return;
        }

        if (!Serving)
        {
            if (AtOwn)
            {
                Matrix4x4 was = GUI.matrix;
                GuiScale.Begin();
                var prompt = new Rect(GuiScale.Width * 0.5f - 210f, GuiScale.Height * 0.67f, 420f, 32f);
                GuiScale.RoundedBox(prompt, new Color(0.05f, 0.06f, 0.05f, 0.62f), 7f);
                Words(prompt, GameSettings.DisplayName(GameAction.Interact) + ": MAN THE MORTAR", 16, TextAnchor.MiddleCenter, Color.white);
                GUI.matrix = was;
            }

            return;
        }

        if (PauseMenu.IsOpen)
        {
            return;
        }

        Matrix4x4 before = GUI.matrix;
        GuiScale.Begin();
        GUI.depth = -4;
        float middle = GuiScale.Width * 0.5f;
        ReadSights();
        int laidOn = toMark ? -1 : spots.FindIndex(s => LaidOn(s.at));

        if (mapUp)
        {
            DrawMap(new Rect(middle - Panel * 0.5f, 150f, Panel, Panel));
        }

        DrawCard(new Rect(GuiScale.Width - CardWide - 28f, 150f, CardWide, 96f + Row * (table.Length + 1 + MostCrosses + MostSpots)));
        DrawDials(new Rect(middle - 270f, GuiScale.Height - 212f, 540f, 92f), laidOn >= 0 ? Marker : Cream);

        if (Time.time - saidAt < 1.6f)
        {
            Words(new Rect(0f, GuiScale.Height - 250f, GuiScale.Width, 30f), word, 21, TextAnchor.MiddleCenter, good ? Marker : Red);
        }
        else if (spots.Count > 0)
        {
            string says = toMark || thenFire ? "LAYING IT ON THE MARK"
                : laidOn < 0 ? GameSettings.ShortName(GameAction.Reload) + " = LAY IT ON THE MARK"
                : spots[laidOn].spotters > 1 ? "ON THE MARK, PIN POINT: FIRE" : "ON THE MARK: FIRE";
            Words(new Rect(0f, GuiScale.Height - 250f, GuiScale.Width, 30f), says, 21, TextAnchor.MiddleCenter, Marker);
        }

        string Key(GameAction action) => GameSettings.ShortName(action);
        Words(new Rect(0f, GuiScale.Height - 112f, GuiScale.Width, 22f), Key(GameAction.MoveLeft) + " " + Key(GameAction.MoveRight) + (gun.Helped ? " = TURN IT, FASTER WITH " + HelperName() : " = TURN IT, SLOW ALONE") + "     "
            + Key(GameAction.MoveForward) + " " + Key(GameAction.MoveBackward) + " = TUBE UP / DOWN, QUICKLY WITH " + Key(GameAction.Sprint), 15, TextAnchor.MiddleCenter, Faint);
        Words(new Rect(0f, GuiScale.Height - 88f, GuiScale.Width, 22f), (mapUp ? (spots.Count > 0 ? "LEFT MOUSE ON A MARKER = FIRE AT IT, ELSEWHERE = PENCIL A CROSS     RIGHT" : "LEFT MOUSE = PENCIL A CROSS, OR RUB IT OUT     RIGHT") + " MOUSE = PUT THE MAP AWAY     " : "LEFT MOUSE = FIRE     RIGHT MOUSE = MAP     ")
            + Key(GameAction.Interact) + " = LEAVE IT", 15, TextAnchor.MiddleCenter, Faint);
        GUI.matrix = before;
    }

    private static readonly Color Faint = new Color(1f, 1f, 1f, 0.85f);
    private static GUIStyle typed;

    // On paper: typed, no shadow.
    private static void Type(Rect at, string text, int size, TextAnchor where, Color colour)
    {
        typed ??= GuiFonts.Typed(new GUIStyle(GUI.skin.label) { wordWrap = false, clipping = TextClipping.Overflow });
        typed.fontSize = size;
        typed.alignment = where;
        typed.normal.textColor = colour;
        GUI.Label(at, text, typed);
    }

    private void DrawMap(Rect at)
    {
        GuiScale.RoundedBox(new Rect(at.x - 14f, at.y - 14f, at.width + 28f, at.height + 46f), Paper, 4f);

        if (map != null)
        {
            Color was = GUI.color;
            GUI.color = new Color(1f, 0.93f, 0.8f);
            GUI.DrawTexture(at, map, ScaleMode.StretchToFill, false);
            GUI.color = was;
        }

        GUI.DrawTexture(at, Scale());
        float metre = at.width / MapAcross;
        Vector2 Spot(Vector2 metres) => new Vector2(at.x + (metres.x + MapAcross * 0.5f) * metre, at.yMax - (metres.y + MapBehind) * metre);
        void Dot(Vector2 spot, float size, Color colour) => GuiScale.RoundedBox(new Rect(spot.x - size * 0.5f, spot.y - size * 0.5f, size, size), colour, size * 0.5f);

        void Strokes(Vector2 spot, float turn, float half, float wide, Color colour)
        {
            Matrix4x4 straight = GUI.matrix;
            Color was = GUI.color;
            GUI.matrix = straight * Matrix4x4.TRS(spot, Quaternion.Euler(0f, 0f, turn), Vector3.one);
            GUI.color = colour;
            GUI.DrawTexture(new Rect(-half, -wide * 0.5f, half * 2f, wide), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(-wide * 0.5f, -half, wide, half * 2f), Texture2D.whiteTexture);
            GUI.matrix = straight;
            GUI.color = was;
        }

        foreach (ObjectiveCaptureZone zone in zones)
        {
            if (zone != null)
            {
                Vector2 spot = Spot(FromIt(zone.transform.position));

                if (!at.Contains(spot))
                {
                    continue;
                }

                Dot(spot, 28f, new Color(Paper.r, Paper.g, Paper.b, 0.85f));
                Type(new Rect(spot.x - 20f, spot.y - 12f, 40f, 26f), zone.objectiveLetter, 20, TextAnchor.MiddleCenter, Ink);
            }
        }

        // The mortar, his crosses, and where the pencil is.
        Vector2 own = Spot(Vector2.zero);
        Dot(own, 15f, Ink);
        Dot(own, 10f, Paper);

        for (int i = 0; i < crosses.Count; i++)
        {
            Vector2 spot = Spot(crosses[i]);
            Strokes(spot, 45f, 11f, 5f, new Color(0f, 0f, 0f, 0.55f));
            Strokes(spot, 45f, 10f, 3f, Red);
            Words(new Rect(spot.x + 13f, spot.y - 24f, 30f, 20f), (i + 1).ToString(), 16, TextAnchor.MiddleLeft, Red);
        }

        // What the spotters have marked.
        int meant = UnderPencil();

        for (int i = 0; i < spots.Count; i++)
        {
            Vector2 spot = Spot(FromIt(spots[i].at));

            if (at.Contains(spot))
            {
                float size = i == meant ? 30f : 22f;
                Dot(spot, size + 5f, new Color(0f, 0f, 0f, 0.7f));
                Dot(spot, size, Marker);
                if (spots[i].spotters < 2) Dot(spot, size * 0.5f, new Color(0.1f, 0.08f, 0.05f));
                bool atEdge = spot.x > at.xMax - 150f;
                Words(new Rect(atEdge ? spot.x - 150f : spot.x + 20f, spot.y + 5f, 130f, 20f), i == meant ? "CLICK = FIRE AT IT" : spots[i].spotters > 1 ? "PIN POINT" : "SPOTTED",
                    14, atEdge ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, Marker);
            }
        }

        Vector2 tip = Spot(pencil);
        Strokes(tip, 0f, 15f, 4f, new Color(0f, 0f, 0f, 0.6f));
        Strokes(tip, 0f, 14f, 2f, Cream);
        bool left = tip.x > at.xMax - 180f, below = tip.y < at.y + 40f;
        Words(new Rect(left ? tip.x - 180f : tip.x + 12f, below ? tip.y + 12f : tip.y - 32f, 168f, 20f), Measured(pencil), 16, left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, Cream);
        Type(new Rect(at.x, at.yMax + 6f, at.width, 22f), "FROM THE AIR.  SMALL SQUARES 10 M, LARGE ONES 50 M", 15, TextAnchor.MiddleLeft, Ink);
    }

    // ---- The table of ranges, as printed on a card; under it what he has pencilled in ----

    private static (string, string, string)[] MakeTable(float tubeFrom)
    {
        var rows = new List<(string, string, string)>();

        for (float metres = MortarRules.TableFrom; metres <= MortarRules.MaxRange; metres += MortarRules.TableStep)
        {
            rows.Add((metres.ToString("0"), (MortarRules.OnTheDial(MortarRules.Elevation(metres), MortarRules.ElevationStep) + tubeFrom).ToString("0.00", Plain),
                MortarRules.Flight(metres).ToString("0.0", Plain)));
        }

        return rows.ToArray();
    }

    private void DrawCard(Rect at)
    {
        GuiScale.RoundedBox(at, Paper, 4f);
        GuiScale.RoundedBox(new Rect(at.x + 5f, at.y + 5f, at.width - 10f, at.height - 10f), new Color(Ink.r, Ink.g, Ink.b, 0.5f), 3f, 1.5f);
        float x = at.x + 16f, y = at.y + 12f, wide = at.width - 32f;
        Type(new Rect(x, y, wide, 24f), "TABLE FOR THIS MORTAR", 16, TextAnchor.MiddleCenter, Ink);
        y += 28f;

        void Line(string metres, string up, string seconds, Color colour)
        {
            Type(new Rect(x, y, 62f, Row), metres, 16, TextAnchor.MiddleRight, colour);
            Type(new Rect(x + 62f, y, 100f, Row), up, 16, TextAnchor.MiddleRight, colour);
            Type(new Rect(x + 162f, y, wide - 168f, Row), seconds, 16, TextAnchor.MiddleRight, colour);
            y += Row;
        }

        var pale = new Color(Ink.r, Ink.g, Ink.b, 0.65f);
        Line("METRES", "TUBE", "SECS", pale);
        foreach ((string metres, string up, string seconds) in table) Line(metres, up, seconds, Ink);
        y += 10f;
        Type(new Rect(x, y, wide, 22f), "LEVEL GROUND, NO WIND", 14, TextAnchor.MiddleCenter, pale);
        y += 24f;

        for (int i = 0; i < crosses.Count; i++, y += Row)
        {
            Type(new Rect(x, y, wide, Row), "x" + (i + 1) + "   " + Measured(crosses[i]), 16, TextAnchor.MiddleLeft, new Color(0.62f, 0.1f, 0.06f));
        }

        // Those of the spotters: "!" by one of them, "!!" by two.
        for (int i = 0; i < spots.Count && i < MostSpots; i++, y += Row)
        {
            Type(new Rect(x, y, wide, Row), (spots[i].spotters > 1 ? "!!" : "! ") + "   " + Measured(FromIt(spots[i].at)), 16, TextAnchor.MiddleLeft, new Color(0.5f, 0.32f, 0f));
        }
    }

    // ---- What it is laid to, and its bombs ----

    private string HelperName()
    {
        PlayerNetworkSetup mate = PlayerNetworkSetup.OnThisScreen.Find(man => man != null && man.OwnerId == gun.Helper);
        return mate != null ? mate.PlayerName.ToUpperInvariant() : "HELP";
    }

    private void DrawDials(Rect at, Color numbers)
    {
        FortificationManager manager = FortificationManager.Instance;
        GuiScale.RoundedBox(at, new Color(0.06f, 0.05f, 0.04f, 0.78f), 6f);
        Words(new Rect(at.x, at.y + 6f, at.width * 0.5f, 18f), "TURN", 13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        Words(new Rect(at.x + at.width * 0.5f, at.y + 6f, at.width * 0.5f, 18f), "TUBE", 13, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.7f));
        Words(new Rect(at.x, at.y + 22f, at.width * 0.5f, 34f), OnTurnDial(Bearing), 27, TextAnchor.MiddleCenter, numbers, true);
        Words(new Rect(at.x + at.width * 0.5f, at.y + 22f, at.width * 0.5f, 34f), (elevation + tubeFrom).ToString("0.00", Plain) + "\u00b0", 27, TextAnchor.MiddleCenter, numbers, true);
        int left = manager.MortarBombs;
        float loading = left > 0 ? 1f - manager.MortarLoadLeft / manager.MortarLoadTime : 0f;

        // A bomb each: standing there, gone, or on its way on to it.
        for (int i = 0; i < MortarRules.Bombs; i++)
        {
            var one = new Rect(at.x + 20f + i * 24f, at.y + 62f, 17f, 20f);
            GuiScale.RoundedBox(one, new Color(1f, 1f, 1f, 0.14f), 5f);

            if (i < left)
            {
                float full = i == left - 1 ? Mathf.Clamp01(loading) : 1f;
                GuiScale.RoundedBox(new Rect(one.x, one.yMax - one.height * full, one.width, one.height * full), full < 1f ? new Color(1f, 0.78f, 0.3f, 0.6f) : new Color(1f, 0.78f, 0.3f, 0.95f), 5f);
            }
        }

        float refill = left < MortarRules.Bombs ? manager.MortarRefillLeft : 0f;

        if (refill > 0f)
        {
            Words(new Rect(at.x + 160f, at.y + 61f, at.width - 180f, 22f), (MortarRules.Bombs > 1 ? "ALL AGAIN IN " : "NEXT BOMB IN ") + Mathf.CeilToInt(refill) + " S", 14, TextAnchor.MiddleRight, left == 0 ? Red : new Color(1f, 1f, 1f, 0.75f));
        }
    }
}
