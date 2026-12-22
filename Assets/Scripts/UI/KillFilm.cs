using System.Collections.Generic;
using UnityEngine;

// The film of the last kill, for the front page (Newspaper): the seconds
// before it through the killer's eyes, or from behind the grenade or shell that
// did it, played by stand-ins where it happened.
// It ends where the photograph was taken, which the page then prints. Only
// the soldiers and their shots go back in time; the ground, the smoke and what
// has been built are as they are now. A frame is one extra view of the world,
// 18 a second, with the real soldiers switched off for it and the stand-ins
// for everything else. KillPhotos cuts the clip, numbers are in KillFilmRules.
public sealed class KillClip
{
    public float From;             // seconds from the hit
    public float To;               // when the photograph was taken
    public SoldierTrack Killer;    // null: a garrison soldier, from his window
    public SoldierTrack Victim;
    public FlightTrack Flight;     // the grenade or shell the camera follows
    public readonly List<SoldierTrack> Others = new List<SoldierTrack>();

    // Everything else that burst round there meanwhile.
    public readonly List<KeyValuePair<float, FlightTrack>> Blasts = new List<KeyValuePair<float, FlightTrack>>();

    // The photograph's view.
    public Vector3 Eye;
    public Vector3 Direction;
    public float FieldOfView;

    // null = nothing worth showing was seen of it.
    public static KillClip Cut(PlayerNetworkSetup killer, PlayerNetworkSetup victim, FlightTrack flight, float hitAt)
    {
        SoldierTrack his = SoldierTracks.Of(victim)?.Cut(hitAt);

        // Behind a shell nobody looks out of the officer's eyes.
        SoldierTrack killers = killer != null && (flight == null || !flight.IsShell) ? SoldierTracks.Of(killer)?.Cut(hitAt) : null;

        if (his == null || (killer != null && killers == null && flight == null))
        {
            return null;
        }

        float from = Mathf.Max(his.Samples[0].Time, killers != null ? killers.Samples[0].Time : flight != null ? flight.StartsAt : float.MinValue);

        if (!KillFilmRules.WorthShowing(from))
        {
            return null;
        }

        return new KillClip { From = from, To = Time.time - hitAt, Killer = killers, Victim = his, Flight = flight };
    }

    public void AddBlasts(float hitAt)
    {
        foreach (FlightTrack flight in SoldierTracks.Flights())
        {
            float at = flight.EndedAt - hitAt;

            if (flight != Flight && flight.EndedAt >= 0f && at > From && at < To
                && (flight.End - Victim.At(0f).Position).sqrMagnitude < KillFilmRules.BlastReach * KillFilmRules.BlastReach)
            {
                Blasts.Add(new KeyValuePair<float, FlightTrack>(at, flight));
            }
        }

        Blasts.Sort((a, b) => a.Key.CompareTo(b.Key));
    }

    // Who else is in it: the men between and round the two.
    public void AddOthers(PlayerNetworkSetup killer, PlayerNetworkSetup victim, float hitAt)
    {
        Vector3 there = Victim.At(0f).Position;
        Vector3 line = there - Eye;
        line.y = 0f;
        float length = line.magnitude;
        line = length > 0.1f ? line / length : Vector3.forward;

        SoldierTrack killers = Killer != null ? SoldierTracks.Of(killer) : null;
        SoldierTrack his = SoldierTracks.Of(victim);
        var near = new List<KeyValuePair<float, SoldierTrack>>();

        foreach (SoldierTrack track in SoldierTracks.All())
        {
            if (track == killers || track == his || track.Samples.Count == 0)
            {
                continue;
            }

            Vector3 to = track.Samples[track.Samples.Count - 1].Position - Eye;
            to.y = 0f;
            float along = Vector3.Dot(to, line);
            float aside = (to - line * along).magnitude;

            if (KillFilmRules.InPicture(along, aside, length))
            {
                near.Add(new KeyValuePair<float, SoldierTrack>(aside + Mathf.Max(0f, along - length), track));
            }
        }

        near.Sort((a, b) => a.Key.CompareTo(b.Key));

        foreach (KeyValuePair<float, SoldierTrack> man in near)
        {
            SoldierTrack copy = Others.Count < KillFilmRules.MostOthers ? man.Value.Cut(hitAt) : null;

            if (copy != null && KillFilmRules.WorthShowing(copy.Samples[0].Time))
            {
                Others.Add(copy);
            }
        }
    }
}

[DefaultExecutionOrder(1100)]
public class KillFilm : MonoBehaviour
{
    private const int Width = 832;
    private const int Height = 464;

    public Texture Picture => picture;
    public bool ThroughScope { get; private set; }
    public int Frames { get; private set; }
    public bool Over { get; private set; }
    public float SecondsLeft => Over ? 0f : clip.To - time;
    public float Flash => clip.Flight != null ? KillFilmRules.BlastFlash(time) : 0f;

    public static double Cost, MakeCost; public static int Made; //TEMP
    public string Info => "from " + clip.From.ToString("0.00") + " to " + clip.To.ToString("0.00") + " others " + clip.Others.Count + " cast " + cast.Count + " acts " + (clip.Killer != null ? clip.Killer.Acts.Count : -1) + "/" + clip.Victim.Acts.Count + " fall " + string.Join(",", clip.Victim.Acts.FindAll(a => a.Kind == SoldierActKind.Fall || a.Kind == SoldierActKind.Helmet).ConvertAll(a => a.Kind + " " + a.Number + " at " + a.Time.ToString("0.00"))) + " fallen " + victim.HasFallen + " blasts " + clip.Blasts.Count + " start " + (clip.Flight != null ? clip.Flight.StartsAt : 0f) + " t " + time.ToString("0.00") + " fov " + lens.fieldOfView.ToString("0.0"); //TEMP
    private KillClip clip;
    private float time;
    private float nextFrame;
    private int othersMade;
    private Vector3 look;
    private GameObject flashPrefab;
    private SoldierStandIn killer;
    private SoldierStandIn victim;
    private readonly List<SoldierStandIn> cast = new List<SoldierStandIn>();

    // The grenade or shell it follows, and what bursts.
    private Transform thing;
    private Vector3 heading;
    private bool burst;
    private int nextBlast;
    private readonly List<Renderer> thingParts = new List<Renderer>();
    private readonly Dictionary<ShellBarrage.Kind, List<ShellBarrage.Layer>> shellBursts = new Dictionary<ShellBarrage.Kind, List<ShellBarrage.Layer>>();

    private Camera lens;
    private RenderTexture picture;
    private readonly List<Renderer> now = new List<Renderer>();     // the soldiers of today
    private readonly List<Renderer> flashes = new List<Renderer>();
    private readonly List<Renderer> parts = new List<Renderer>();
    private readonly List<Renderer> hidden = new List<Renderer>();

    // null = cannot be shown (no clip, no soldier to copy).
    public static KillFilm Show(KillClip clip, float spinLeft)
    {
        if (clip == null)
        {
            return null;
        }

        KillFilm film = new GameObject("Kill Film").AddComponent<KillFilm>();

        if (film.Load(clip, spinLeft))
        {
            return film;
        }

        film.Stop();
        return null;
    }

    public void Stop()
    {
        Over = true;
        Destroy(gameObject);
    }

    private bool Load(KillClip shown, float spinLeft)
    {
        clip = shown;
        time = KillFilmRules.StartsAt(clip.From, spinLeft);
        victim = Cast(clip.Victim);
        killer = clip.Killer != null ? Cast(clip.Killer) : null;

        if (victim == null || (clip.Killer != null && killer == null))
        {
            return false;
        }

        if (clip.Flight != null)
        {
            MakeThing(clip.Flight);
        }

        lens = KillPhotos.MakeLens("Kill Film Camera");
        lens.transform.SetParent(transform, false);
        picture = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Kill Film" };
        RenderTexture before = RenderTexture.active;
        RenderTexture.active = picture;
        GL.Clear(true, true, Color.black); // until the first frame
        RenderTexture.active = before;
        look = clip.Direction.normalized;
        FindNow();
        return true;
    }

    private SoldierStandIn Cast(SoldierTrack man)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew(); //TEMP
        SoldierStandIn standIn = SoldierStandIn.Make(man, transform, time);
        MakeCost += watch.Elapsed.TotalMilliseconds; Made++; //TEMP

        if (standIn != null)
        {
            cast.Add(standIn);
        }

        return standIn;
    }

    // Everyone as he is now, and the bodies: not in a film of before.
    private void FindNow()
    {
        foreach (PlayerNetworkSetup man in FindObjectsByType<PlayerNetworkSetup>(FindObjectsSortMode.None))
        {
            if (man.remoteBody != null)
            {
                Collect(man.remoteBody.transform);
            }

            if (flashPrefab == null && man.TryGetComponent(out BoltActionRifle rifle))
            {
                flashPrefab = rifle.muzzleFlashPrefab;
            }
        }

        foreach (HelmetPopOff helmet in FindObjectsByType<HelmetPopOff>(FindObjectsSortMode.None))
        {
            if (helmet.IsOff && helmet.GetComponentInParent<GarrisonBody>() == null)
            {
                Collect(helmet.helmet);
            }
        }

        // What is still in the air from the blast itself: it has yet to come.
        GrenadeVisuals visuals = GrenadeVisuals.Load();
        string cloud = visuals != null && visuals.smokeFx != null ? visuals.smokeFx.name : null;

        foreach (ParticleSystemRenderer dust in FindObjectsByType<ParticleSystemRenderer>(FindObjectsSortMode.None))
        {
            if (dust.GetComponentInParent<FrontAmbience>() == null && (cloud == null || !dust.transform.root.name.StartsWith(cloud)))
            {
                now.Add(dust);
            }
        }

        Collect(FallenBodies.Root);
        Collect(PlayerNetworkSetup.LocalPlayerCamera);
    }

    private void Collect(Component under)
    {
        if (under != null)
        {
            under.GetComponentsInChildren(true, parts);
            now.AddRange(parts);
        }
    }

    private void Update()
    {
        if (Over)
        {
            return;
        }

        time += Time.deltaTime;

        // One a frame: a man takes a few milliseconds to dress.
        if (othersMade < clip.Others.Count)
        {
            Cast(clip.Others[othersMade++]);
        }

        foreach (SoldierStandIn man in cast)
        {
            if (man.Play(time, out SoldierTrack.Sample at) && !(man == killer && LooksThroughScope(at)))
            {
                MuzzleFlash(man, Ahead(at));
            }
        }

        while (nextBlast < clip.Blasts.Count && clip.Blasts[nextBlast].Key <= time)
        {
            Burst(clip.Blasts[nextBlast++].Value);
        }

        if (clip.Flight != null && !burst)
        {
            MoveThing();
        }

        // His fall was not seen (he came into view just then).
        if (time > 0.1f && !victim.HasFallen)
        {
            victim.Fall(0, Quaternion.identity, time);
        }
    }

    private void LateUpdate()
    {
        if (Over)
        {
            return;
        }

        if (time >= clip.To)
        {
            Over = true;
            return;
        }

        if (Time.time >= nextFrame)
        {
            nextFrame = Mathf.Max(nextFrame + KillFilmRules.FrameSeconds, Time.time);
            Expose();
        }
    }

    private void OnDestroy()
    {
        foreach (SoldierStandIn man in cast)
        {
            man.Remove();
        }

        if (picture != null)
        {
            picture.Release();
            Destroy(picture);
        }
    }

    // ---- A frame ----

    private static Vector3 Ahead(SoldierTrack.Sample at) => Quaternion.Euler(at.Pitch, at.Yaw, 0f) * Vector3.forward;

    private bool LooksThroughScope(SoldierTrack.Sample at) => KillPhotos.LooksThroughScope(at.Pose, clip.Killer.Weapon);

    private void Expose()
    {
        Vector3 body = victim.Hips.position;
        bool inHisEyes = killer != null && (clip.Flight == null || time < clip.Flight.StartsAt);
        bool scoped = false;
        float thinned = 1f;
        Vector3 eye;
        Vector3 direction;
        float fieldOfView;

        if (clip.Flight == null || inHisEyes)
        {
            LookThroughEyes(body, out eye, out direction, out fieldOfView, out scoped, out thinned);
            thrownFrom = eye;
            thrownAlong = direction;
        }
        else
        {
            Follow(out eye, out direction, out fieldOfView);
        }

        Shoot(eye, direction, fieldOfView, scoped, inHisEyes, KillPhotoRules.FogDensity(RenderSettings.fogDensity, Vector3.Distance(eye, body)), thinned);
    }

    private Vector3 thrownFrom;
    private Vector3 thrownAlong;

    // Behind it, up over it a little, and pulling up where the photograph is
    // taken as it comes down.
    private void Follow(out Vector3 eye, out Vector3 direction, out float fieldOfView)
    {
        FlightTrack flight = clip.Flight;
        float metres = KillFilmRules.FollowMetres(flight.IsShell);
        Vector3 at = flight.At(Mathf.Min(time, 0f));
        Vector3 way = flight.At(Mathf.Min(time + 0.06f, 0f)) - flight.At(Mathf.Min(time, 0f) - 0.12f);

        // Lying still it is looked at the way it came.
        if (way.sqrMagnitude > 0.03f)
        {
            heading = heading == Vector3.zero || flight.IsShell ? way.normalized
                : Vector3.Slerp(heading, way.normalized, 1f - Mathf.Exp(-7f * KillFilmRules.FrameSeconds));
        }
        else if (heading == Vector3.zero)
        {
            heading = flight.Way;
        }

        // A shell from a little to the side, or there is only its round end.
        eye = at - heading * metres + Vector3.up * metres * 0.35f
            + Vector3.Cross(Vector3.up, flight.Way) * (flight.IsShell ? metres * 0.75f : metres * 0.15f);

        // Not through a wall behind it.
        if (!flight.IsShell && Physics.Linecast(at + Vector3.up * 0.15f, eye, out RaycastHit wall, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            eye = wall.point + wall.normal * 0.2f;
        }

        direction = at + heading * metres * 0.6f - eye;

        if (thrownAlong != Vector3.zero)
        {
            float left = KillFilmRules.LeftTheHand(time - flight.StartsAt);
            eye = Vector3.Lerp(thrownFrom, eye, left);
            direction = Vector3.Slerp(thrownAlong.normalized, direction.normalized, left);
        }

        float arrived = KillFilmRules.Arrived(time);
        eye = KillPhotos.AboveGround(Vector3.Lerp(eye, clip.Eye, arrived), 0.3f);
        direction = Vector3.Slerp(direction.normalized, clip.Direction.normalized, arrived);
        fieldOfView = Mathf.Lerp(KillFilmRules.FollowFov, clip.FieldOfView, arrived);

        if (time > 0f)
        {
            direction = Quaternion.Euler(Jolt(0f), Jolt(7f), 0f) * direction;
        }
    }

    // The blast shakes the camera, less and less.
    private float Jolt(float which)
    {
        return (Mathf.PerlinNoise(time * 17f, which) - 0.5f) * 5f * Mathf.Exp(-time * 6f) * (1f - KillFilmRules.Settled(time, clip.To));
    }

    // His eyes, or the garrison soldier's window.
    private void LookThroughEyes(Vector3 body, out Vector3 eye, out Vector3 direction, out float fieldOfView, out bool scoped, out float closeness)
    {
        // About to throw: he looks where he looked.
        closeness = clip.Flight == null ? KillFilmRules.Closeness(time) : 0f;
        eye = clip.Eye;
        scoped = false;
        Vector3 ahead = body - eye;

        if (killer != null)
        {
            SoldierTrack.Sample at = clip.Killer.At(time);
            scoped = LooksThroughScope(at);
            ahead = Ahead(at);
            eye = KillPhotos.EyeOf(killer.Head, ahead);
        }

        float metres = Vector3.Distance(eye, body);
        fieldOfView = scoped ? KillPhotoRules.ScopeFov(metres) : KillFilmRules.Fov(KillPhotoRules.EyeFov(metres), closeness);
        Vector3 toHim = KillPhotos.AimAt(body, metres, fieldOfView, scoped) - eye;

        // Where he looks, eased: a step of the recorded pitch is 3 degrees.
        look = Vector3.Slerp(look, ahead.normalized, Frames == 0 ? 1f : 1f - Mathf.Exp(-9f * KillFilmRules.FrameSeconds));
        direction = Vector3.RotateTowards(toHim.normalized, look,
            KillFilmRules.Slack(fieldOfView, closeness, scoped) * Mathf.Deg2Rad, 0f);

        if (clip.Flight == null)
        {
            float settled = KillFilmRules.Settled(time, clip.To);
            eye = Vector3.Lerp(eye, clip.Eye, settled);
            direction = Vector3.Slerp(direction, clip.Direction.normalized, settled);
            fieldOfView = Mathf.Lerp(fieldOfView, clip.FieldOfView, settled);
        }

        if (killer != null)
        {
            float kick = KillFilmRules.Kick(time - killer.LastShot) * fieldOfView;
            direction = Quaternion.AngleAxis(-kick, Vector3.Cross(Vector3.up, direction).normalized) * direction;
        }

        closeness = scoped ? 1f : closeness;
    }

    private void Shoot(Vector3 eye, Vector3 direction, float fieldOfView, bool scoped, bool inHisEyes, float thinFog, float thinned)
    {
        lens.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(direction));
        lens.fieldOfView = fieldOfView;
        lens.nearClipPlane = clip.Flight != null ? (inHisEyes ? 0.05f : 0.15f) : KillPhotoRules.NearClip(killer != null && !scoped, fieldOfView);
        lens.targetTexture = picture;

        // On stage: the stand-ins, not the men of today.
        hidden.Clear();

        foreach (Renderer part in now)
        {
            if (part != null && !part.forceRenderingOff)
            {
                part.forceRenderingOff = true;
                hidden.Add(part);
            }
        }

        foreach (SoldierStandIn man in cast)
        {
            if (!(man == killer && scoped))
            {
                Draw(man.Parts, true);
            }
        }

        if (inHisEyes)
        {
            Draw(killer.HelmetParts, false);
        }

        Draw(flashes, true);
        Draw(thingParts, !inHisEyes && !burst);

        float fog = RenderSettings.fogDensity;
        RenderSettings.fogDensity = Mathf.Lerp(fog, thinFog, thinned);
        var watch = System.Diagnostics.Stopwatch.StartNew(); //TEMP
        lens.Render();
        Cost += watch.Elapsed.TotalMilliseconds; //TEMP
        RenderSettings.fogDensity = fog;
        lens.targetTexture = null;

        foreach (SoldierStandIn man in cast)
        {
            Draw(man.Parts, false);
        }

        Draw(flashes, false);
        Draw(thingParts, false);

        foreach (Renderer part in hidden)
        {
            if (part != null)
            {
                part.forceRenderingOff = false;
            }
        }

        ThroughScope = scoped;
        Frames++;
    }

    private static void Draw(List<Renderer> of, bool draw)
    {
        foreach (Renderer part in of)
        {
            if (part != null)
            {
                part.forceRenderingOff = !draw;
            }
        }
    }

    // The gun's own flash, drawn in the film alone.
    private void MuzzleFlash(SoldierStandIn man, Vector3 ahead)
    {
        if (flashPrefab == null)
        {
            return;
        }

        GameObject flash = Stage(Instantiate(flashPrefab, man.Muzzle(ahead), Quaternion.LookRotation(ahead), transform));

        foreach (ParticleSystem system in flash.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = system.main;
            main.loop = false;

            // Right before his eyes, and drawn nearer still.
            if (man == killer)
            {
                main.startSizeMultiplier *= 0.4f;
            }

            system.Clear();
            system.Play();
        }

        Destroy(flash, 0.25f);
    }

    // An effect for the film alone: no light or sound in the world of today.
    private GameObject Stage(GameObject effect)
    {
        foreach (Light lamp in effect.GetComponentsInChildren<Light>(true))
        {
            lamp.enabled = false;
        }

        // They would switch the lights on again.
        foreach (MonoBehaviour script in effect.GetComponentsInChildren<MonoBehaviour>(true))
        {
            script.enabled = false;
        }

        foreach (AudioSource voice in effect.GetComponentsInChildren<AudioSource>(true))
        {
            voice.enabled = false;
        }

        flashes.RemoveAll(part => part == null);
        effect.GetComponentsInChildren(true, parts);
        flashes.AddRange(parts);
        Draw(parts, false);
        return effect;
    }

    // ---- What he was killed with, on its way ----

    private void MakeThing(FlightTrack flight)
    {
        GrenadeVisuals visuals = GrenadeVisuals.Load();
        GameObject model = flight.IsShell ? flight.Kind?.model : visuals != null ? visuals.GetGrenadeModel(flight.Grenade) : null;

        if (model == null)
        {
            return;
        }

        thing = Instantiate(model, transform).transform;

        foreach (Collider part in thing.GetComponentsInChildren<Collider>(true))
        {
            part.enabled = false;
            Destroy(part);
        }

        thing.GetComponentsInChildren(true, thingParts);
        Draw(thingParts, false);
        SoldierKit.KeepVisible(thing.gameObject);
        MoveThing();
    }

    private void MoveThing()
    {
        FlightTrack flight = clip.Flight;

        if (time >= 0f)
        {
            burst = true;
            Burst(flight);
            return;
        }

        if (thing == null)
        {
            return;
        }

        if (flight.IsShell)
        {
            ShellBarrage.PlaceShell(thing, flight.Strike, flight.End, flight.Way, -time);
            return;
        }

        // Over and over until it lies still.
        Vector3 at = flight.At(time);
        float moved = Vector3.Distance(at, thing.position);
        thing.position = at;
        thing.Rotate(Vector3.Cross(Vector3.up, flight.Way), Mathf.Min(moved * 55f, 40f), Space.World);
    }

    private void Burst(FlightTrack flight)
    {
        if (!flight.IsShell)
        {
            GrenadeVisuals visuals = GrenadeVisuals.Load();

            if (visuals != null && visuals.explosionFx != null && flight.Grenade != GrenadeType.Smoke && flight.Grenade != GrenadeType.Flare)
            {
                Stage(Instantiate(visuals.explosionFx, flight.End, Quaternion.identity, transform));
            }

            return;
        }

        if (flight.Kind == null)
        {
            return;
        }

        // Copies of the barrage's own particles, one set for every kind.
        if (!shellBursts.TryGetValue(flight.Kind, out List<ShellBarrage.Layer> layers))
        {
            layers = new List<ShellBarrage.Layer>();
            shellBursts.Add(flight.Kind, layers);

            foreach (ShellBarrage.Layer layer in flight.Kind.layers)
            {
                if (layer.system != null)
                {
                    GameObject copy = Stage(Instantiate(layer.system.gameObject, transform));
                    layers.Add(new ShellBarrage.Layer { system = copy.GetComponent<ParticleSystem>(), count = layer.count, onGround = layer.onGround });
                }
            }
        }

        foreach (ShellBarrage.Layer layer in layers)
        {
            layer.system.Emit(new ParticleSystem.EmitParams { position = flight.End, applyShapeToPosition = true }, layer.count);
        }
    }
}
