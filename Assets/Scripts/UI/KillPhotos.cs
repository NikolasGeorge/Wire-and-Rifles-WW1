using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

// The photograph on the front page (Newspaper): every time a man is brought
// down by the enemy in a live round, each client takes one picture of it, one
// extra view of the world in a single frame through the eyes of the one who did
// it, half a second after the hit (a sniper's at once, through his scope; a grenade
// or shell's from where the camera that followed it pulls up), and keeps the
// latest of each side, with the film of how it came to it (KillFilm).
// When the round is over the page prints the last man of the losing side to
// fall. Nothing is sent but who shot whom (PlayerNetworkHealth.
// ObserversTakenDown). Added to the TicketManager object on clients, never on
// headless ones. Runs after everything that poses soldiers and cameras.
[DefaultExecutionOrder(1100)]
public class KillPhotos : MonoBehaviour
{
    // Drawn for the player alone (bullet lines, the officer's ring): on this
    // layer (TransparentFX) and so not in the picture.
    public const int NotInPhotos = 1;

    private const int Width = 1184;
    private const int Height = 660;

    // What the newspaper prints. Names are rank and player name.
    public struct Photo
    {
        public Texture Picture;
        public string Fallen;
        public string By;
        public bool ThroughScope;
        public bool InGas; // all one tone: printed harder
        public KillClip Film; // how it came to it; null = the picture alone
        public int Number; // a new one with every picture
    }

    private sealed class Shot
    {
        public RenderTexture picture;
        public bool taken;
        public Photo photo;

        // The one still to be taken.
        public PlayerNetworkHealth victim;
        public PlayerNetworkSetup killer;
        public string victimName;
        public string killerName;
        public Vector3? window; // a garrison soldier did it, from here
        public bool scoped; // the killer is looking through one
        public KillCause cause;
        public Vector3 blast; // where the grenade or shell burst
        public FlightTrack flight; // it, once this client has seen it burst
        public float hitAt = -1f;
        public float wasHitAt;
        public bool seen;
        public View view; // the last from which he was seen
        public bool fell; // the player's own soldier has been laid down for it
    }

    private struct View
    {
        public bool eyes; // the killer's: his helmet is not in the way
        public bool followed; // where the camera behind a grenade or shell pulls up
        public bool close; // on a man the gas killed
        public Vector3 position;
        public Vector3 direction;
        public float fieldOfView;
    }

    private static KillPhotos instance;

    private readonly Dictionary<Team, Shot> shots = new Dictionary<Team, Shot>
    {
        { Team.AlliedPowers, new Shot() },
        { Team.CentralPowers, new Shot() }
    };

    private int count;
    private Camera lens;
    private PlayerNetworkSetup ownBody; // shown to the camera only, hidden from its player
    private readonly List<Renderer> parts = new List<Renderer>();
    private readonly List<Renderer> hidden = new List<Renderer>();
    private readonly List<View> views = new List<View>();

    private void Awake()
    {
        instance = this;
    }

    // Off the server: nothing of its last round belongs on the next one's page.
    private void OnDisable()
    {
        foreach (Shot shot in shots.Values)
        {
            shot.taken = false;
            shot.hitAt = -1f;
        }
    }

    private void OnDestroy()
    {
        foreach (Shot shot in shots.Values)
        {
            if (shot.picture != null)
            {
                shot.picture.Release();
                Destroy(shot.picture);
            }
        }

        if (lens != null)
        {
            Destroy(lens.gameObject);
        }
    }

    // The picture of the last man of a side to fall this round; Neutral = of
    // either side.
    public static bool TryGet(Team victims, out Photo photo)
    {
        Shot best = null;

        if (instance != null)
        {
            foreach (KeyValuePair<Team, Shot> side in instance.shots)
            {
                if (side.Value.taken && (victims == Team.Neutral || side.Key == victims) && (best == null || side.Value.photo.Number > best.photo.Number))
                {
                    best = side.Value;
                }
            }
        }

        photo = best != null ? best.photo : default;
        return best != null;
    }

    // A man of that side has just been hit: his picture is a moment away.
    public static bool IsPending(Team victims)
    {
        if (instance != null)
        {
            foreach (KeyValuePair<Team, Shot> side in instance.shots)
            {
                if (side.Value.hitAt >= 0f && (victims == Team.Neutral || side.Key == victims))
                {
                    return true;
                }
            }
        }

        return false;
    }

    // killer null: a garrison soldier at window, or gone already.
    public static void Report(PlayerNetworkHealth victim, Team side, PlayerNetworkSetup killer, string killerName, Vector3? window, KillCause cause, Vector3 from)
    {
        if (instance == null || victim == null || !instance.shots.TryGetValue(side, out Shot shot))
        {
            return;
        }

        shot.victim = victim;
        shot.killer = killer;
        shot.victimName = victim.TryGetComponent(out PlayerNetworkSetup fallen) ? NameOf(fallen) : null;
        shot.killerName = killerName; // he may be gone himself by now
        shot.window = window;
        shot.cause = cause;
        shot.blast = from;
        shot.flight = null;
        shot.scoped = cause == KillCause.Shot && killer != null && LooksThroughScope(killer.PoseBits, killer.AssignedWeapon);
        shot.hitAt = Time.time;
        shot.wasHitAt = Time.time;
        shot.seen = false;
        shot.view = default;
        shot.fell = false;
    }

    private static string NameOf(PlayerNetworkSetup man) => KillPhotoRules.Name(man.Soldier.Rank, man.PlayerName);

    public static bool LooksThroughScope(ushort pose, WeaponId weapon)
    {
        if (!SoldierPoseRules.IsAiming(pose) || SoldierPoseRules.HeldSlot(pose) != 1 || WeaponVisuals.Load() == null)
        {
            return false;
        }

        WeaponVisuals.WeaponModel model = WeaponVisuals.Load().Get(weapon);
        return model != null && model.scopeOverlay;
    }

    private void LateUpdate()
    {
        RoundPhase phase = TeamTicketManager.Phase;

        if (phase == RoundPhase.PreRound || phase == RoundPhase.Warmup)
        {
            foreach (Shot shot in shots.Values)
            {
                shot.taken = false;
                shot.hitAt = -1f;
            }
        }

        PlayerNetworkSetup own = null;

        foreach (Shot shot in shots.Values)
        {
            if (shot.hitAt >= 0f)
            {
                own = OwnSoldierIn(shot) ?? own;
            }
        }

        ShowOwnBody(own);

        foreach (Shot shot in shots.Values)
        {
            if (shot.hitAt < 0f)
            {
                continue;
            }

            // His soldier was hidden when he fell, so he falls now.
            if (!shot.fell && ownBody != null && shot.victim != null && shot.victim.gameObject == ownBody.gameObject)
            {
                shot.fell = shot.victim.FallForPhoto();
            }

            // A blast is photographed from where the camera that followed the
            // thing pulled up, once it is known.
            if (shot.cause == KillCause.Gas && shot.victim != null)
            {
                if (!shot.view.close && FallenView(shot, out View near))
                {
                    near.close = true;
                    shot.view = near;
                }

                if (shot.view.close)
                {
                    KeepOnHim(shot, 0.35f);
                }
            }
            else if (shot.flight != null && shot.victim != null)
            {
                KeepOnHim(shot, shot.flight.IsShell ? 0.5f : 0f);
            }
            else if (shot.cause != KillCause.Shot && shot.victim != null)
            {
                FlightTrack flight = SoldierTracks.FindFlight(shot.cause, shot.blast, shot.wasHitAt);

                if (flight != null && !flight.IsShell)
                {
                    flight.LeadTo(shot.blast);
                }

                if (flight != null && BlastView(shot, flight, out View view))
                {
                    shot.flight = flight;
                    shot.view = view;
                }
            }

            bool seen = shot.flight != null || shot.view.close || (shot.victim != null && EyeView(shot, out shot.view)) || shot.cause != KillCause.Shot;
            bool shoot = KillPhotoRules.TimeToShoot(Time.time - (shot.flight != null ? Mathf.Max(shot.hitAt, shot.flight.EndedAt) : shot.hitAt),
                shot.view.close ? KillPhotoRules.GasShutterSeconds : KillPhotoRules.Shutter(shot.scoped, shot.flight != null), shot.seen, seen);
            shot.seen |= seen && (shot.flight != null || shot.view.close || shot.view.eyes);

            if (shoot)
            {
                shot.hitAt = -1f;
                Take(shot);
            }
        }
    }

    // ---- The player's own soldier ----

    private static PlayerNetworkSetup OwnSoldierIn(Shot shot)
    {
        if (shot.killer != null && shot.killer.IsOwner)
        {
            return shot.killer;
        }

        return shot.victim != null && shot.victim.IsOwner ? shot.victim.GetComponent<PlayerNetworkSetup>() : null;
    }

    // He never sees himself: his soldier is switched on ahead of the picture,
    // to be in his pose by then, but drawn for the picture alone.
    private void ShowOwnBody(PlayerNetworkSetup wanted)
    {
        // Dead he sees it himself: nothing to switch on or hide.
        if (DeathView.Of(wanted) || MortarCrew.Shows(wanted))
        {
            wanted = null;
        }

        if (wanted != ownBody)
        {
            if (ownBody != null)
            {
                if (!DeathView.Of(ownBody) && !MortarCrew.Shows(ownBody))
                {
                    ownBody.ShowOwnBody(false);
                }

                Draw(ownBody, true);
            }

            ownBody = null;

            // The way down from the deploy map shows it already.
            if (wanted != null && !SpawnSwoop.IsPlaying)
            {
                ownBody = wanted;
                ownBody.ShowOwnBody(true);
            }
        }

        if (ownBody != null)
        {
            Draw(ownBody, false);
        }
    }

    private void Draw(PlayerNetworkSetup soldier, bool draw)
    {
        if (soldier.remoteBody == null)
        {
            return;
        }

        soldier.remoteBody.GetComponentsInChildren(true, parts);

        foreach (Renderer part in parts)
        {
            part.forceRenderingOff = !draw;
        }
    }

    // ---- The picture ----

    public static Camera MakeLens(string name)
    {
        Camera made = new GameObject(name).AddComponent<Camera>();
        made.enabled = false;
        made.farClipPlane = 1000f;
        made.allowMSAA = false;
        made.cullingMask = ~((1 << NotInPhotos) | (1 << 5)); // no UI either
        made.GetUniversalAdditionalCameraData().renderPostProcessing = false;
        return made;
    }

    private void Take(Shot shot)
    {
        using FrameCosts.Taken cost = FrameCosts.Of("kill photo");
        View view = shot.view;

        if (shot.victim == null || (!shot.seen && !FallenView(shot, out view)))
        {
            return;
        }

        if (lens == null)
        {
            lens = MakeLens("Kill Photo Camera");
        }

        if (shot.picture == null)
        {
            shot.picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Kill Photo" };
        }

        lens.transform.SetPositionAndRotation(view.position, Quaternion.LookRotation(view.direction));
        lens.fieldOfView = view.fieldOfView;
        lens.nearClipPlane = view.eyes ? KillPhotoRules.NearClip(shot.killer != null && !shot.scoped, view.fieldOfView) : 0.1f;
        lens.targetTexture = shot.picture;

        hidden.Clear();

        // The first-person arms and weapon float at the player's eye.
        if (PlayerNetworkSetup.LocalPlayerCamera != null)
        {
            Hide(PlayerNetworkSetup.LocalPlayerCamera);
        }

        if (ownBody != null)
        {
            Draw(ownBody, true);
        }

        if (view.eyes && shot.killer != null && shot.scoped && shot.killer.remoteBody != null)
        {
            Hide(shot.killer.remoteBody.transform); // the scope is all he sees
        }
        else if (view.eyes && shot.killer != null)
        {
            HelmetPopOff helmet = shot.killer.GetComponentInChildren<HelmetPopOff>();

            if (helmet != null && helmet.helmet != null)
            {
                Hide(helmet.helmet);
            }
        }

        float fog = RenderSettings.fogDensity;
        RenderSettings.fogDensity = KillPhotoRules.FogDensity(fog, view.direction.magnitude);
        DeathView.WithHead(true);
        MortarCrew.WithHead(true);
        SoldierAnimationDriver.PoseFor(lens);
        lens.Render();
        DeathView.WithHead(false);
        MortarCrew.WithHead(false);
        RenderSettings.fogDensity = fog;

        foreach (Renderer part in hidden)
        {
            if (part != null)
            {
                part.forceRenderingOff = false;
            }
        }

        if (ownBody != null)
        {
            Draw(ownBody, false);
        }

        hidden.Clear();
        lens.targetTexture = null;
        shot.photo = new Photo
        {
            Picture = shot.picture,
            Fallen = shot.victimName,
            By = shot.killerName,
            ThroughScope = view.eyes && shot.scoped,
            InGas = view.close,
            Film = view.eyes || view.followed || view.close ? CutFilm(shot, view) : null,
            Number = ++count
        };
        shot.taken = true;
    }

    private static KillClip CutFilm(Shot shot, View view)
    {
        PlayerNetworkSetup victim = shot.victim.GetComponent<PlayerNetworkSetup>();
        KillClip clip = KillClip.Cut(view.close ? null : shot.killer, victim, shot.flight, shot.wasHitAt);

        if (clip != null)
        {
            clip.Eye = view.position;
            clip.Direction = view.direction;
            clip.FieldOfView = view.fieldOfView;
            clip.CloseUp = view.close;
            clip.AddOthers(shot.killer, victim, shot.wasHitAt);
            clip.AddBlasts(shot.wasHitAt);
        }

        return clip;
    }

    private void Hide(Component under)
    {
        under.GetComponentsInChildren(true, parts);

        foreach (Renderer part in parts)
        {
            if (!part.forceRenderingOff)
            {
                part.forceRenderingOff = true;
                hidden.Add(part);
            }
        }
    }

    // ---- Where he stands ----

    // From the killer's eyes at the man he brought down. False = he does not
    // see him: thrown over a wall, or dead himself.
    private static bool EyeView(Shot shot, out View view)
    {
        view = shot.view;
        Vector3 body = Bone(shot.victim, HumanBodyBones.Hips, out Transform hips) ? hips.position : shot.victim.transform.position + Vector3.up * 0.5f;
        Vector3 eye;

        if (shot.killer != null)
        {
            if (!shot.killer.TryGetComponent(out PlayerNetworkHealth health) || health.State != PlayerLifeState.Alive
                || !Bone(shot.killer, HumanBodyBones.Head, out Transform head))
            {
                return false;
            }

            eye = EyeOf(head, body - head.position);
        }
        else if (shot.window.HasValue)
        {
            eye = shot.window.Value;
        }
        else
        {
            return false;
        }

        if (!ServerValidation.HasLineOfSight(eye, body + Vector3.up * 0.15f))
        {
            return false;
        }

        float metres = Vector3.Distance(eye, body);
        float fieldOfView = shot.scoped ? KillPhotoRules.ScopeFov(metres) : KillPhotoRules.EyeFov(metres);

        Vector3 at = AimAt(body, metres, fieldOfView, shot.scoped);
        view = new View { position = eye, direction = at - eye, fieldOfView = fieldOfView, eyes = true };
        return true;
    }

    public static Vector3 EyeOf(Transform head, Vector3 ahead)
    {
        ahead.y = 0f;
        return head.position + Vector3.up * 0.1f + ahead.normalized * 0.12f;
    }

    // The man a little below the middle; in a scope the cross is on him.
    public static Vector3 AimAt(Vector3 body, float metres, float fieldOfView, bool scoped)
    {
        return body + Vector3.up * (scoped ? 0.2f : metres * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.2f);
    }

    private static bool Bone(Component soldier, HumanBodyBones bone, out Transform found)
    {
        SoldierAnimationDriver driver = soldier.GetComponentInChildren<SoldierAnimationDriver>();

        if (driver != null)
        {
            driver.PoseNow();       // nobody may have looked at him
        }

        found = driver != null && driver.animator != null && driver.animator.isHuman ? driver.animator.GetBoneTransform(bone) : null;
        return found != null;
    }

    // The burst and the man, from the side the thing came from as far as there
    // is room: where the camera that followed it comes to rest.
    private static bool BlastView(Shot shot, FlightTrack flight, out View found)
    {
        Vector3 body = Bone(shot.victim, HumanBodyBones.Hips, out Transform hips) ? hips.position : shot.victim.transform.position + Vector3.up * 0.5f;
        Vector3 blast = flight.End;
        Vector3 gap = body - blast;
        gap.y = 0f;
        float metres = KillFilmRules.BlastMetres(gap.magnitude, flight.IsShell);
        float clear = flight.IsShell ? 3f : 1.2f;
        Vector3 middle = Vector3.Lerp(blast, body, 0.6f);

        // First not through the smoke, then as best it can.
        for (int pass = 0; pass < 2; pass++)
        {
            foreach (float turn in new[] { 0f, 25f, -25f, 50f, -50f, 80f, -80f, 120f, -120f, 180f })
            {
                Vector3 from = AboveGround(middle - Quaternion.AngleAxis(turn, Vector3.up) * flight.Way * metres + Vector3.up * metres * 0.28f, 0.6f);

                if ((pass == 0 && Between(blast, from, body) < clear)
                    || Physics.CheckSphere(from, 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || !ServerValidation.HasLineOfSight(from, body + Vector3.up * 0.2f))
                {
                    continue;
                }

                Vector3 at = Vector3.Lerp(blast, body, 0.65f) + Vector3.up * 0.5f;
                float spread = Vector3.Angle(blast - from, body - from);
                found = new View { position = from, direction = at - from, fieldOfView = KillFilmRules.BlastFov(spread), followed = true };
                return true;
            }
        }

        found = default;
        return false;
    }

    // The camera stands; he is thrown about.
    private static void KeepOnHim(Shot shot, float above)
    {
        if (!Bone(shot.victim, HumanBodyBones.Hips, out Transform hips))
        {
            return;
        }

        Vector3 at = (shot.flight != null ? Vector3.Lerp(shot.flight.End, hips.position, 0.65f) : hips.position) + Vector3.up * above;
        shot.view.direction = at - shot.view.position;

        if (shot.flight != null)
        {
            shot.view.fieldOfView = KillFilmRules.BlastFov(Vector3.Angle(shot.flight.End - shot.view.position, hips.position - shot.view.position));
        }
    }

    // Metres from the line between the two; far if it is behind the man.
    private static float Between(Vector3 point, Vector3 from, Vector3 to)
    {
        Vector3 line = to - from;
        float along = Vector3.Dot(point - from, line) / Mathf.Max(0.01f, line.sqrMagnitude);
        return along > 1f ? float.MaxValue : Vector3.Distance(point, from + line * Mathf.Max(0f, along));
    }

    public static Vector3 AboveGround(Vector3 at, float metres)
    {
        Terrain ground = Terrain.activeTerrain;

        if (ground != null && !FortificationManager.InADugout(at, out _))
        {
            at.y = Mathf.Max(at.y, ground.SampleHeight(at) + ground.transform.position.y + metres);
        }

        return at;
    }

    // The fallen man himself, from wherever there is room.
    private bool FallenView(Shot shot, out View found)
    {
        Vector3 fallen = shot.victim.transform.position;

        // Thrown by what killed him, he is no longer where his player stood.
        if (Bone(shot.victim, HumanBodyBones.Hips, out Transform hips))
        {
            fallen = new Vector3(hips.position.x, Mathf.Min(fallen.y, hips.position.y), hips.position.z);
        }

        Vector3 along = shot.killer != null ? fallen - shot.killer.transform.position : shot.victim.transform.forward;
        along.y = 0f;
        along = along.sqrMagnitude > 0.1f ? along.normalized : Vector3.forward;

        views.Clear();
        foreach (float turn in new[] { 35f, -35f, 70f, -70f, 110f, -110f, 150f, -150f, 0f, 180f })
        {
            Vector3 from = fallen - Quaternion.AngleAxis(turn, Vector3.up) * along * KillPhotoRules.FallenMetres + Vector3.up * 1.1f;
            Add(from, fallen + Vector3.up * 0.75f, KillPhotoRules.FallenFov);
        }

        for (int i = 0; i < views.Count; i++)
        {
            Vector3 from = views[i].position;

            if (!Physics.CheckSphere(from, 0.25f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && ServerValidation.HasLineOfSight(from, fallen + Vector3.up * 0.6f))
            {
                found = views[i];
                return true;
            }
        }

        found = default;
        return false;
    }

    // Never in the ground: in a trench or a shell hole he stands on its edge.
    private void Add(Vector3 from, Vector3 target, float fieldOfView)
    {
        from = AboveGround(from, 0.5f);
        views.Add(new View { position = from, direction = target - from, fieldOfView = fieldOfView });
    }
}
