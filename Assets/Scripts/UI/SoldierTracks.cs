using System.Collections.Generic;
using UnityEngine;

// What every soldier did in the last few seconds, as this client saw it:
// where he stood, how he held himself and what he did (shots, reloads, throws,
// blows, falls). Nothing is sent for it. KillPhotos cuts the last kill's film
// out of it (KillFilm). Added with KillPhotos, never on headless clients.
[DefaultExecutionOrder(1090)]
public class SoldierTracks : MonoBehaviour
{
    private static SoldierTracks instance;

    private readonly Dictionary<PlayerNetworkSetup, SoldierTrack> tracks = new Dictionary<PlayerNetworkSetup, SoldierTrack>();
    private readonly List<PlayerNetworkSetup> gone = new List<PlayerNetworkSetup>();
    private readonly List<FlightTrack> flights = new List<FlightTrack>();
    private float nextSample;
    private float nextLook;

    private void Awake()
    {
        instance = this;
    }

    private void LateUpdate()
    {
        if (Time.time < nextSample)
        {
            return;
        }

        nextSample = Time.time + KillFilmRules.SampleSeconds;

        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.5f;

            foreach (PlayerNetworkSetup man in FindObjectsByType<PlayerNetworkSetup>())
            {
                // Anew for one who has taken an elite's kit: other weapon, other clothes.
                if ((!tracks.TryGetValue(man, out SoldierTrack known) || known.Elite != man.Elite) && man.NetworkObject != null && man.IsClientInitialized)
                {
                    tracks[man] = new SoldierTrack(man);
                }
            }
        }

        gone.Clear();

        foreach (KeyValuePair<PlayerNetworkSetup, SoldierTrack> track in tracks)
        {
            if (track.Key != null)
            {
                track.Value.Record(track.Key);
            }
            else if (Time.time - track.Value.LastSeen > KillFilmRules.KeepSeconds)
            {
                gone.Add(track.Key);
            }
        }

        foreach (PlayerNetworkSetup man in gone)
        {
            tracks.Remove(man);
        }

        flights.RemoveAll(flight => Time.time - flight.LastSeen > KillFilmRules.KeepSeconds);
    }

    // ---- Grenades and shells ----

    // null = nobody is watching (a headless client or server).
    public static FlightTrack StartGrenade(GrenadeType type, Vector3 from)
    {
        if (instance == null)
        {
            return null;
        }

        var flight = new FlightTrack { Grenade = type };
        flight.Add(from);
        instance.flights.Add(flight);
        return flight;
    }

    // One of the Officer's has just landed there. way: level, from the guns. fuse: seconds till it goes off.
    public static void NoteShell(StrikeType strike, ShellBarrage.Kind kind, Vector3 at, Vector3 way, float fuse)
    {
        if (instance != null)
        {
            var flight = new FlightTrack { IsShell = true, Strike = strike, Kind = kind, Way = way };
            flight.Add(at);
            flight.EndedAt = Time.time + fuse;
            instance.flights.Add(flight);
        }
    }

    // The one that burst there just now; null = not seen, or not yet: this
    // client's own grenade may be a moment behind the server's.
    public static FlightTrack FindFlight(KillCause cause, Vector3 blast, float hitAt)
    {
        FlightTrack best = null;
        float nearest = cause == KillCause.Shell ? 6f : 15f;

        if (instance != null && cause != KillCause.Shot)
        {
            foreach (FlightTrack flight in instance.flights)
            {
                float off = Vector3.Distance(flight.End, blast);

                if (flight.EndedAt >= 0f && flight.IsShell == (cause == KillCause.Shell) && Mathf.Abs(flight.EndedAt - hitAt) < 1f && off < nearest)
                {
                    nearest = off;
                    best = flight;
                }
            }
        }

        return best;
    }

    public static IEnumerable<FlightTrack> Flights()
    {
        return instance != null ? instance.flights : (IEnumerable<FlightTrack>)System.Array.Empty<FlightTrack>();
    }

    public static SoldierTrack Of(PlayerNetworkSetup man)
    {
        return instance != null && !ReferenceEquals(man, null) && instance.tracks.TryGetValue(man, out SoldierTrack track) ? track : null;
    }

    public static IEnumerable<SoldierTrack> All()
    {
        return instance != null ? instance.tracks.Values : (IEnumerable<SoldierTrack>)System.Array.Empty<SoldierTrack>();
    }

    // ---- What he did ----

    public static void NoteShot(PlayerNetworkSetup man, bool boltAction, float cycleTime)
    {
        Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Shot, Flag = boltAction, Seconds = cycleTime });
    }

    public static void NoteReload(PlayerNetworkSetup man, float seconds, int strokes, bool boltAction)
    {
        Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Reload, Flag = boltAction, Seconds = seconds, Number = strokes });
    }

    public static void NoteReloadStopped(PlayerNetworkSetup man) => Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.ReloadStopped });

    // allied: whose fire it is.
    public static void NoteBurn(PlayerNetworkSetup man, float seconds, bool allied) => Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Burn, Seconds = seconds, Flag = allied });

    public static void NoteThrow(PlayerNetworkSetup man) => Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Throw });

    public static void NoteSwing(PlayerNetworkSetup man) => Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Swing });

    public static void NoteHands(PlayerNetworkSetup man, HeldAction task) => Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Hands, Number = (int)task });

    // turn: from how he stood to how he lies (FitFall).
    public static void NoteFall(PlayerNetworkSetup man, int fall, Quaternion turn)
    {
        Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Fall, Number = fall, Turn = turn });
    }

    // Gone limp (SoldierRagdoll.Go): the film throws its own the same way.
    public static void NoteRagdoll(PlayerNetworkSetup man, Vector3 walking, Vector3 push, bool head, int seed)
    {
        Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Ragdoll, Walking = walking, Away = push, Flag = head, Number = seed });
    }

    public static void NoteHelmet(PlayerNetworkSetup man, Vector3 away)
    {
        Of(man)?.Note(new SoldierAct { Kind = SoldierActKind.Helmet, Away = away });
    }
}

// A grenade from the hand to the burst, as it flew here, or one of the
// Officer's shells (the same path every time: ShellBarrage.PlaceShell).
public sealed class FlightTrack
{
    public bool IsShell;
    public GrenadeType Grenade;
    public StrikeType Strike;
    public ShellBarrage.Kind Kind;
    public Vector3 Way;         // level
    public float EndedAt = -1f; // still flying

    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<float> times = new List<float>();

    public Vector3 End => points[points.Count - 1];
    public float LastSeen => times[times.Count - 1];

    // Seconds before the burst that it left the hand; a shell was always up
    // there.
    public float StartsAt => IsShell ? float.MinValue : times[0] - EndedAt;

    // When it stopped rolling, likewise.
    public float RestsAt
    {
        get
        {
            int last = points.Count - 1;

            while (!IsShell && last > 0 && (points[last - 1] - End).sqrMagnitude < 0.09f)
            {
                last--;
            }

            return IsShell ? 0f : times[last] - EndedAt;
        }
    }

    public void Add(Vector3 at)
    {
        points.Add(at);
        times.Add(Time.time);
    }

    // The server's went off there. This client's copy of it may have bounced
    // another way: led over to the right spot, the more the nearer the end.
    public void LeadTo(Vector3 blast)
    {
        Vector3 off = blast - End;

        for (int i = 1; i < points.Count; i++)
        {
            points[i] += off * (i / (points.Count - 1f));
        }

        FindWay();
    }

    public void Burst()
    {
        EndedAt = Time.time;

        FindWay();
    }

    private void FindWay()
    {
        if (!IsShell)
        {
            Way = End - points[0];
            Way.y = 0f;
            Way = Way.sqrMagnitude > 0.25f ? Way.normalized : Vector3.forward;
        }
    }

    // time: 0 = the burst, before it negative.
    public Vector3 At(float time)
    {
        if (IsShell)
        {
            StrikeFlight flight = StrikeRules.Flight(Strike, -time - StrikeRules.Get(Strike).Fuse);
            return End - Way * flight.Back + Vector3.up * flight.Up;
        }

        float then = EndedAt + time;
        int next = 0;

        while (next < times.Count && times[next] < then)
        {
            next++;
        }

        if (next == 0 || next == times.Count)
        {
            return points[Mathf.Min(next, times.Count - 1)];
        }

        return Vector3.Lerp(points[next - 1], points[next], (then - times[next - 1]) / (times[next] - times[next - 1]));
    }
}

public enum SoldierActKind { Shot, Reload, Throw, Swing, Fall, Ragdoll, Helmet, Hands, ReloadStopped, Burn }

public struct SoldierAct
{
    public float Time;
    public SoldierActKind Kind;
    public bool Flag;
    public float Seconds;
    public int Number;
    public Quaternion Turn;
    public Vector3 Away;
    public Vector3 Walking;
}

// One man, one life: who he is and his last seconds.
public sealed class SoldierTrack
{
    public struct Sample
    {
        public float Time;
        public Vector3 Position;
        public float Yaw;
        public float Pitch; // positive looks down
        public ushort Pose;
        public bool Alive;
    }

    public readonly Team Team;
    public readonly PlayerClass Class;
    public readonly WeaponId Weapon;
    public readonly GrenadeType Grenade;
    public readonly EquipmentType Equipment1;
    public readonly EquipmentType Equipment2;
    public readonly DigTool DigTool;
    public readonly EliteKind Elite;
    public readonly int Seed;
    public readonly Avatar Avatar;
    public readonly RuntimeAnimatorController Controller;
    public readonly float GroundOffset;
    public readonly float CrouchDrop = 0.45f;

    public readonly List<Sample> Samples = new List<Sample>();
    public readonly List<SoldierAct> Acts = new List<SoldierAct>();

    private readonly PlayerNetworkHealth health;
    private readonly PlayerController controls;
    private int at;

    public float LastSeen => Samples.Count > 0 ? Samples[Samples.Count - 1].Time : float.MinValue;

    public SoldierTrack(PlayerNetworkSetup man)
    {
        Team = man.AssignedTeam;
        Class = man.AssignedClass;
        Weapon = man.AssignedWeapon;
        Grenade = man.AssignedGrenade;
        Equipment1 = man.AssignedEquipment1;
        Equipment2 = man.AssignedEquipment2;
        DigTool = man.AssignedDigTool;
        Elite = man.Elite;
        Seed = man.SoldierSeed;
        Avatar = man.soldierAvatar;
        Controller = man.soldierAnimatorController;
        health = man.GetComponent<PlayerNetworkHealth>();
        controls = man.GetComponent<PlayerController>();

        // As PlayerNetworkSetup and SoldierAnimationDriver work them out.
        if (man.TryGetComponent(out CharacterController capsule))
        {
            GroundOffset = -capsule.skinWidth;

            if (controls != null)
            {
                CrouchDrop = Mathf.Clamp(capsule.height * (1f - controls.crouchHeightMultiplier), 0.2f, 0.7f);
            }
        }
    }

    private SoldierTrack(SoldierTrack man)
    {
        Team = man.Team;
        Class = man.Class;
        Weapon = man.Weapon;
        Grenade = man.Grenade;
        Equipment1 = man.Equipment1;
        Equipment2 = man.Equipment2;
        DigTool = man.DigTool;
        Elite = man.Elite;
        Seed = man.Seed;
        Avatar = man.Avatar;
        Controller = man.Controller;
        GroundOffset = man.GroundOffset;
        CrouchDrop = man.CrouchDrop;
    }

    public void Record(PlayerNetworkSetup man)
    {
        float old = Time.time - KillFilmRules.KeepSeconds;
        Samples.RemoveAll(sample => sample.Time < old);
        Acts.RemoveAll(act => act.Time < old);

        ushort pose = man.PoseBits;
        Samples.Add(new Sample
        {
            Time = Time.time,
            Position = man.transform.position,
            Yaw = man.transform.eulerAngles.y,
            Pitch = man.IsOwner && controls != null ? controls.Pitch : SoldierPoseRules.Pitch(pose),
            Pose = pose,
            Alive = health == null || health.State == PlayerLifeState.Alive
        });
    }

    public void Note(SoldierAct act)
    {
        act.Time = Time.time;
        Acts.Add(act);
    }

    // A copy with the times counted from the hit; null = he was not there yet
    // or lay on the ground already.
    public SoldierTrack Cut(float hitAt)
    {
        if (Samples.Count < 2 || !Samples[0].Alive)
        {
            return null;
        }

        var copy = new SoldierTrack(this);

        foreach (Sample sample in Samples)
        {
            Sample moved = sample;
            moved.Time -= hitAt;
            copy.Samples.Add(moved);
        }

        foreach (SoldierAct act in Acts)
        {
            SoldierAct moved = act;
            moved.Time -= hitAt;
            copy.Acts.Add(moved);
        }

        return copy;
    }

    public void Rewind()
    {
        at = 0;
    }

    // Where he was then. Asked for in order of time; held at either end.
    public Sample At(float time)
    {
        while (at < Samples.Count - 2 && Samples[at + 1].Time <= time)
        {
            at++;
        }

        Sample from = Samples[at];
        Sample to = Samples[Mathf.Min(at + 1, Samples.Count - 1)];
        float share = to.Time > from.Time ? Mathf.Clamp01((time - from.Time) / (to.Time - from.Time)) : 1f;

        // Put somewhere else, not walked there.
        if ((to.Position - from.Position).sqrMagnitude > 4f)
        {
            share = share < 0.5f ? 0f : 1f;
        }

        Sample now = share < 0.5f ? from : to;
        now.Position = Vector3.Lerp(from.Position, to.Position, share);
        now.Yaw = Mathf.LerpAngle(from.Yaw, to.Yaw, share);
        now.Pitch = Mathf.Lerp(from.Pitch, to.Pitch, share);
        return now;
    }
}
