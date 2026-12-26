using System.Collections.Generic;
using UnityEngine;

// Front Line: the guns of both sides shell the ground between the trenches
// shortly before the middle opens. Two curtains of fire creep towards each
// other, cross over the middle and stop in front of the trenches. For the look,
// the noise and the shaking only: no damage, no digging. A shell close by does
// suppress and shake the local player.
//
// Resources/ShellBarrage.prefab, made by Tools > Wire and Warfare > Set Up
// Shelling (tune it there), installs itself. Every client plans the same shells
// from the round number and the synced clock; not on headless servers or bots.
//
// The Officer's strikes are drawn and heard with the same shells (ShowStrike);
// those are real, and the server does their damage.
public class ShellBarrage : MonoBehaviour
{
    [System.Serializable]
    public class Layer
    {
        public ParticleSystem system;
        [Tooltip("Particles per shell.")]
        public int count = 1;
        [Tooltip("On the ground below, for a shell that bursts in the air.")]
        public bool onGround;
    }

    [System.Serializable]
    public class Kind
    {
        public string name;
        [Tooltip("How often it comes up against the others. 0 = never.")]
        public float weight = 1f;
        [Tooltip("Metres above the ground it bursts (the first and last a third lower and higher).")]
        public float height;
        [Tooltip("Pitch of its burst: lower = bigger.")]
        public float pitch = 1f;
        [Tooltip("How hard it shakes and suppresses against an ordinary shell.")]
        public float strength = 1f;
        [Tooltip("A small charge (smoke, gas, flares): no flash of light, a quieter burst.")]
        public bool dull;
        public Layer[] layers = new Layer[0];
        [Tooltip("The shell itself as it comes down, nose along z. Only the Officer's strikes show it.")]
        public GameObject model;
    }

    [Header("When: seconds left before the middle opens")]
    public float startsAt = 20f;
    public float endsAt = 10f;

    [Header("Where")]
    public int shellsPerSide = 54;
    [Tooltip("No shell lands closer to the middle of a trench than this, in metres. Players can go 8 m in front of it.")]
    public float stopShort = 20f;
    [Tooltip("How far to either side of the middle point the shells spread, in metres.")]
    public float halfWidth = 55f;

    [Header("Felt by the local player")]
    [Tooltip("Metres at which a shell shakes and suppresses at its hardest.")]
    public float fullWithin = 14f;
    public float shakeReach = 90f;
    public float suppressReach = 50f;
    [Tooltip("Suppression of one close shell, as the damage of a bullet that just missed (a rifle's is 100). Cover cuts it as usual.")]
    public float suppressionDamage = 110f;

    [Header("Sound")]
    public AudioClip[] incoming = new AudioClip[0];
    [Tooltip("Seconds into each incoming sound that the shell lands.")]
    public float[] incomingLands = new float[0];
    public AudioClip burst;
    public AudioClip burstFar;
    [Range(0f, 1f)] public float incomingVolume = 0.4f;
    [Range(0f, 1f)] public float burstVolume = 0.65f;
    [Tooltip("Shells further off than this are heard as the far burst, in metres.")]
    public float farBeyond = 95f;

    [Header("Effect")]
    public Kind[] kinds = new Kind[0];
    [Tooltip("Left by each smoke shell: the cloud of SmokeRules.Shell.")]
    public GameObject smokeShellCloud;
    public GasCloud gasCloud;
    [Tooltip("What each shell of a flare strike lets out.")]
    public StrikeFlare strikeFlare;
    public Color flashColour = new Color(1f, 0.72f, 0.38f);
    public float flashIntensity = 60f;

    // The guns stand this far behind their side's base, in metres.
    private const float GunsBehindBase = 75f;
    private const float SpeedOfSound = 343f;
    private const float WarningSeconds = 2f;
    private const float IncomingHeardWithin = 110f;
    private const float IncomingGap = 0.3f;
    private const float FlashSeconds = 0.16f;
    private const float ThudHeardWithin = 130f;

    private struct Shell
    {
        public float lands;
        public Vector3 at;
        public bool allied;
        public int voice;
        public Kind kind;
        public float height;
        public bool heardComing;
        public bool harmless; // his own side's strike: never pins him down
        public StrikeType strike;
        public Vector3 way; // level, from the guns
        public Transform body; // while it can be seen coming down
        public bool lies; // in the ground, its fuse burning (StrikeStats.Fuse)
        public Vector3 muzzle; // a trench mortar's bomb: seen all the way
        public float metres, fired;
        public Vector2 wind;
    }

    private readonly List<Shell> shells = new List<Shell>();
    private readonly List<Shell> strikes = new List<Shell>();
    private readonly List<Shell> bombs = new List<Shell>();
    private readonly List<Shell> lying = new List<Shell>();
    private static ShellBarrage instance;
    private bool planned;
    private float nextIncoming;

    private AudioSource[] bursts;
    private AudioSource[] whistles, thuds;
    private Light[] flashes;
    private float[] flashLeft;
    private int nextBurst, nextWhistle, nextFlash, nextThud;

    private Camera viewer;
    private PlayerSuppression suppression;
    private PlayerNetworkHealth health;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Install()
    {
        if (Application.isBatchMode || FrontAmbience.Headless || FindAnyObjectByType<ShellBarrage>() != null)
        {
            return;
        }

        GameObject prefab = Resources.Load<GameObject>("ShellBarrage");

        if (prefab != null)
        {
            DontDestroyOnLoad(Instantiate(prefab, Vector3.zero, Quaternion.identity));
        }
    }

    private void Awake()
    {
        instance = this;
        bursts = Voices("Burst", 22, 45f, 500f, 60);
        whistles = Voices("Incoming", 6, 25f, 200f, 90);
        thuds = Voices("Thud", 6, 12f, ThudHeardWithin, 80);
        flashes = new Light[4];
        flashLeft = new float[flashes.Length];

        for (int i = 0; i < flashes.Length; i++)
        {
            Light flash = new GameObject("Flash").AddComponent<Light>();
            flash.transform.SetParent(transform, false);
            flash.type = LightType.Point;
            flash.range = 45f;
            flash.color = flashColour;
            flash.shadows = LightShadows.None;
            flash.enabled = false;
            flashes[i] = flash;
        }
    }

    private AudioSource[] Voices(string label, int count, float near, float far, int priority)
    {
        var voices = new AudioSource[count];

        for (int i = 0; i < count; i++)
        {
            AudioSource voice = new GameObject(label).AddComponent<AudioSource>();
            voice.transform.SetParent(transform, false);
            voice.playOnAwake = false;
            voice.spatialBlend = 0.92f;
            voice.dopplerLevel = 0f;
            voice.rolloffMode = AudioRolloffMode.Logarithmic;
            voice.minDistance = near;
            voice.maxDistance = far;
            voice.priority = priority;
            voices[i] = voice;
        }

        return voices;
    }

    private void Update()
    {
        FadeFlashes();
        UpdateCurtain();

        if (shells.Count > 0 || strikes.Count > 0 || bombs.Count > 0 || lying.Count > 0)
        {
            FindViewer();
            RunShells(shells);
            RunShells(strikes);
            RunShells(bombs);
            RunShells(lying);
            FlyStrikes();
            FlyBombs();
        }
    }

    // Gas that already lies there, for someone who has only just joined.
    public static void ShowGas(StrikeType type, Vector3 mark, Vector3 ahead, int seed, float start)
    {
        if (instance != null)
        {
            GasCloud.Show(instance.gasCloud, GasField.Add(type, mark, ahead, seed, start));
        }
    }

    public static void ShowGasGrenade(Vector3 at, Team side, int thrower, float start)
    {
        if (instance != null)
        {
            GasCloud.Show(instance.gasCloud, GasField.Release(at, side, thrower, start));
        }
    }

    // The flare of a flare strike under its parachute. Null: none made yet.
    public static StrikeFlare HangFlare(Transform on, bool enemy)
    {
        if (instance == null || instance.strikeFlare == null)
        {
            return null;
        }

        StrikeFlare flare = Instantiate(instance.strikeFlare, on.position, Quaternion.identity);
        flare.name = "StrikeFlare Cloud"; // "Cloud": its smoke stays in the kill film
        flare.Colour(enemy);
        return flare;
    }

    // A strike the server has just accepted: its first shell lands in `delay`
    // seconds. ahead: which way its pattern lies (FortificationManager.LayStrike).
    public static void ShowStrike(StrikeType type, Vector3 target, Vector3 ahead, Team team, int seed, float delay)
    {
        if (instance == null)
        {
            return;
        }

        StrikeStats stats = StrikeRules.Get(type);
        string[] looks = stats.Looks;
        float[] weights = System.Array.ConvertAll(instance.kinds, kind => System.Array.IndexOf(looks, kind.name) >= 0 ? Mathf.Max(0.01f, kind.weight) : 0f);

        Vector3 way = WayFromGuns(team, target);

        if (stats.Effect == StrikeEffect.Gas)
        {
            GasCloud.Show(instance.gasCloud, GasField.Add(type, target, ahead, seed, Time.time + delay));
        }

        foreach (StrikeShell fall in StrikeRules.Plan(type, seed))
        {
            int which = ShellingRules.Pick(fall.Look, weights);

            if (which >= 0)
            {
                instance.strikes.Add(new Shell
                {
                    lands = Time.time + delay + fall.Time,
                    at = FortificationManager.StrikeSpot(target, ahead, fall.X, fall.Z),
                    height = stats.BurstHeight,
                    allied = team == Team.AlliedPowers,
                    voice = instance.strikes.Count,
                    kind = instance.kinds[which],
                    harmless = team == ClassSelectHud.LastKnownTeam,
                    strike = type,
                    way = way
                });
            }
        }

        instance.strikes.Sort((a, b) => a.lands.CompareTo(b.lands));
    }

    public static void ClearStrikes()
    {
        if (instance != null)
        {
            instance.strikes.ForEach(TakeDown);
            instance.strikes.Clear();
            instance.bombs.ForEach(TakeDown);
            instance.bombs.Clear();
            instance.lying.ForEach(TakeDown);
            instance.lying.Clear();
            instance.smokeUp.ForEach(cloud => Destroy(cloud));
            instance.smokeUp.Clear();
        }

        GasCloud.ClearAll();
    }

    // Smoke shells' clouds still standing.
    private readonly List<GameObject> smokeUp = new List<GameObject>();

    private void LetOutSmoke(Vector3 at)
    {
        smokeUp.RemoveAll(cloud => cloud == null);

        if (smokeShellCloud != null)
        {
            // The same for everyone, only turned about by where it lies.
            GameObject cloud = Instantiate(smokeShellCloud, at, Quaternion.Euler(0f, Mathf.Repeat(at.x * 37f + at.z * 91f, 360f), 0f));
            smokeUp.Add(cloud);
            Destroy(cloud, SmokeRules.Shell.Seconds + 5f);
        }
    }

    private static Vector3 WayFromGuns(Team team, Vector3 target)
    {
        if (!TeamSpawnArea.TryGetCentre(team, out Vector3 home) || !TeamSpawnArea.TryGetCentre(AttackSecureRules.OtherTeam(team), out Vector3 enemy))
        {
            return Vector3.forward;
        }

        Vector3 way = target - (home + (home - enemy).normalized * GunsBehindBase);
        way.y = 0f;
        return way.sqrMagnitude > 1f ? way.normalized : (enemy - home).normalized;
    }

    // The Officer's shells on their last way down. In the order they land.
    private void FlyStrikes()
    {
        for (int i = 0; i < strikes.Count && strikes[i].lands - Time.time <= StrikeRules.FlightSeconds; i++)
        {
            Shell shell = strikes[i];

            if (shell.kind.model == null)
            {
                continue;
            }

            if (shell.body == null)
            {
                shell.at.y = SurfaceY(shell.at);
                shell.body = Instantiate(shell.kind.model, transform).transform;
                strikes[i] = shell;
            }

            PlaceShell(shell.body, shell.strike, shell.at + Vector3.up * shell.height, shell.way, shell.lands - Time.time);
        }
    }

    // A trench mortar's bomb (FortificationManager.Mortar.cs) on its way, from this moment. at: where
    // the server has it come down, so many seconds from now.
    public static void Lob(Vector3 muzzle, float worldYaw, float metres, Vector3 at, float seconds, Vector2 wind, Team team)
    {
        Kind kind = Charge;

        if (kind == null)
        {
            return;
        }

        instance.bombs.Add(new Shell
        {
            lands = Time.time + seconds,
            at = at,
            allied = team == Team.AlliedPowers,
            voice = Random.Range(0, 99),
            kind = kind,
            harmless = team == ClassSelectHud.LastKnownTeam,
            strike = StrikeType.Mortar, // the film shows it come down like one of those
            way = Quaternion.Euler(0f, worldYaw, 0f) * Vector3.forward,
            muzzle = muzzle,
            metres = metres,
            wind = wind,
            fired = Time.time
        });
        instance.bombs.Sort((a, b) => a.lands.CompareTo(b.lands));
    }

    private void FlyBombs()
    {
        GameObject model = FortificationVisuals.Load() != null ? FortificationVisuals.Load().mortarBomb : null;

        for (int i = 0; i < bombs.Count && model != null; i++)
        {
            Shell bomb = bombs[i];

            if (bomb.body == null)
            {
                bomb.body = Instantiate(model, transform).transform;
                bombs[i] = bomb;
            }

            float since = Time.time - bomb.fired;
            Vector3 now = MortarGun.PathAt(bomb.muzzle, bomb.way, bomb.metres, since, bomb.wind);
            bomb.body.SetPositionAndRotation(now, Quaternion.LookRotation(MortarGun.PathAt(bomb.muzzle, bomb.way, bomb.metres, since + 0.02f, bomb.wind) - now));
        }
    }

    // Where a shell is `left` seconds before it lands (the set-up tool's
    // preview uses it too).
    public static void PlaceShell(Transform body, StrikeType strike, Vector3 at, Vector3 way, float left)
    {
        StrikeFlight flight = StrikeRules.Flight(strike, left);
        body.SetPositionAndRotation(at - way * flight.Back + Vector3.up * flight.Up,
            Quaternion.LookRotation(way * flight.Forward + Vector3.down * flight.Down));
    }

    private static void TakeDown(Shell shell)
    {
        if (shell.body != null)
        {
            Destroy(shell.body.gameObject);
        }
    }

    private void UpdateCurtain()
    {
        TeamTicketManager rounds = TeamTicketManager.Instance;

        if (rounds == null || rounds.CurrentPhase != RoundPhase.Live || rounds.CurrentFrontStage != FrontStage.Prepare)
        {
            planned = false;
            shells.Clear();
            return;
        }

        if (!planned && rounds.PhaseSecondsRemaining <= startsAt + WarningSeconds)
        {
            // The clock is synced in whole seconds: on the frame it changes,
            // just that many are left.
            planned = true;
            PlanShells(rounds, Time.time + rounds.PhaseSecondsRemaining - startsAt);
        }
    }

    private void PlanShells(TeamTicketManager rounds, float start)
    {
        shells.Clear();

        if (!rounds.TryGetTrenches(out Vector3 allied, out Vector3 central))
        {
            return;
        }

        Vector3 way = central - allied;
        way.y = 0f;
        float length = way.magnitude;
        way /= Mathf.Max(0.01f, length);
        Vector3 aside = new Vector3(way.z, 0f, -way.x);
        float seconds = Mathf.Max(0.5f, startsAt - endsAt);
        float[] weights = System.Array.ConvertAll(kinds, kind => kind.weight);

        foreach (ShellFall fall in ShellingRules.Plan(1918 + rounds.RoundNumber * 31, shellsPerSide, seconds))
        {
            float along = Mathf.Lerp(stopShort, length - stopShort, fall.Allied ? fall.Along : 1f - fall.Along);

            int which = ShellingRules.Pick(fall.Kind, weights);

            // Joined late: the ones that have landed are gone.
            if (which >= 0 && start + fall.Time >= Time.time)
            {
                shells.Add(new Shell
                {
                    lands = start + fall.Time,
                    at = allied + way * along + aside * (fall.Across * halfWidth),
                    allied = fall.Allied,
                    voice = shells.Count,
                    kind = kinds[which],
                    height = kinds[which].height * Mathf.Lerp(0.67f, 1.33f, Mathf.Abs(fall.Across))
                });
            }
        }

        Debug.Log("[Shelling] " + shells.Count + " shells.");
    }

    // coming: in the order they land.
    private void RunShells(List<Shell> coming)
    {
        float now = Time.time;
        Vector3 ear = Ear();

        for (int i = 0; i < coming.Count; i++)
        {
            Shell shell = coming[i];

            if (shell.heardComing || incoming.Length == 0 || now < nextIncoming)
            {
                continue;
            }

            int which = shell.voice % incoming.Length;
            float lead = which < incomingLands.Length ? incomingLands[which] : 1.5f;

            if (now < shell.lands - lead || now > shell.lands - lead + 0.15f || Vector3.Distance(ear, shell.at) > IncomingHeardWithin)
            {
                continue;
            }

            shell.heardComing = true;
            coming[i] = shell;
            nextIncoming = now + IncomingGap;
            Play(whistles[nextWhistle++ % whistles.Length], incoming[which], shell.at + Vector3.up * 8f, incomingVolume, Random.Range(0.94f, 1.06f), 0f);
        }

        while (coming.Count > 0 && now >= coming[0].lands)
        {
            Shell shell = coming[0];
            coming.RemoveAt(0);

            if (!shell.lies && shell.fired <= 0f && shell.way != Vector3.zero && StrikeRules.Get(shell.strike).Fuse > 0f)
            {
                Strike(shell, ear);
                continue;
            }

            Land(shell, ear);
            TakeDown(shell);
        }
    }

    // It goes into the ground with a thud and a spout of earth, and lies there till its fuse is out.
    private void Strike(Shell shell, Vector3 ear)
    {
        float fuse = StrikeRules.Get(shell.strike).Fuse;
        shell.at.y = GroundY(shell.at, out bool earth);
        shell.lands += fuse;
        shell.lies = shell.heardComing = true;

        if (shell.body != null)
        {
            Stick(shell.body, shell.strike, shell.at, shell.way);
        }

        lying.Add(shell);
        SoldierTracks.NoteShell(shell.strike, shell.kind, shell.at, shell.way, fuse);
        float distance = Vector3.Distance(ear, shell.at);

        if (distance > ThudHeardWithin)
        {
            return;
        }

        if (earth)
        {
            EarthSpray.Struck(shell.at, shell.way);
        }

        Play(thuds[nextThud++ % thuds.Length], ProceduralAudio.ShellThud, shell.at, 0.8f, shell.kind.pitch * Random.Range(0.92f, 1.08f), distance / SpeedOfSound);
        float shake = ShellingRules.Felt(distance, 3f, 20f) * 0.3f;

        if (shake > 0f && suppression != null && health != null && health.State == PlayerLifeState.Alive)
        {
            suppression.ApplyBlastShake(shake);
        }
    }

    // Nose first, half of it in the ground (the set-up tool's preview uses it too).
    public static void Stick(Transform body, StrikeType strike, Vector3 at, Vector3 way)
    {
        PlaceShell(body, strike, at, way, 0f);

        if (body.TryGetComponent(out MeshFilter look) && look.sharedMesh != null)
        {
            Bounds shape = look.sharedMesh.bounds;
            body.position += body.forward * ((shape.size.z * 0.5f - shape.max.z) * body.lossyScale.z);
        }
    }

    private void Land(Shell shell, Vector3 ear)
    {
        Vector3 at = shell.at;
        if (shell.fired <= 0f && !shell.lies) at.y = SurfaceY(at); // a bomb's is known, under an arch too
        ShowBurst(shell.kind, at, shell.height);

        // The Officer's: for the film of the last kill.
        if (!shell.lies && shell.way != Vector3.zero && StrikeRules.Get(shell.strike).MaxDamage > 0f)
        {
            SoldierTracks.NoteShell(shell.strike, shell.kind, at, shell.way, 0f);
        }

        if (shell.way != Vector3.zero && StrikeRules.Get(shell.strike).Effect == StrikeEffect.Smoke)
        {
            LetOutSmoke(at);
        }

        SoldierRagdoll.Blast(at + Vector3.up * shell.height, shell.kind.dull ? 3f : 10f);

        at.y += shell.height;

        if (!shell.kind.dull)
        {
            Flash(at);
        }

        float distance = Vector3.Distance(ear, at);
        Sound(shell.kind, at, distance);

        if (suppression == null || health == null || health.State != PlayerLifeState.Alive)
        {
            return;
        }

        float shake = ShellingRules.Felt(distance, fullWithin, shakeReach) * shell.kind.strength;
        float pinned = ShellingRules.Felt(distance, fullWithin, suppressReach) * shell.kind.strength;

        if (shake > 0f)
        {
            suppression.ApplyBlastShake(shake);
        }

        if (pinned > 0f && !shell.harmless)
        {
            // Each side's guns count as one shooter; never a client's id.
            suppression.RegisterNearMiss(shell.allied ? -101 : -102, suppressionDamage * pinned);
        }
    }

    // What a bundle grenade bursts like: a mortar shell. Null on a server without a screen.
    public static Kind Charge => instance != null ? System.Array.Find(instance.kinds, k => k.name == "Mortar") : null;

    // Its burst, light and sound; the shaking comes from the server, as with every grenade.
    public static bool ShowCharge(Vector3 at)
    {
        Kind kind = Charge;

        if (kind == null)
        {
            return false;
        }

        instance.FindViewer();
        instance.ShowBurst(kind, at, 0f);
        instance.Flash(at);
        instance.Sound(kind, at, Vector3.Distance(instance.Ear(), at));
        return true;
    }

    private void Flash(Vector3 at)
    {
        int slot = nextFlash++ % flashes.Length;
        flashes[slot].transform.position = at + Vector3.up * 2.5f;
        flashLeft[slot] = FlashSeconds;
    }

    private void Sound(Kind kind, Vector3 at, float distance)
    {
        bool far = distance > farBeyond && burstFar != null;
        Play(bursts[nextBurst++ % bursts.Length], far || burst == null ? burstFar : burst, at, burstVolume * (kind.dull ? 0.4f : 1f),
            kind.pitch * Random.Range(0.9f, 1.1f), distance / SpeedOfSound);
    }

    // The look of one shell, `height` over the ground at `ground` (the set-up
    // tool's preview uses it too).
    public void ShowBurst(Kind kind, Vector3 ground, float height)
    {
        foreach (Layer layer in kind.layers)
        {
            if (layer.system != null)
            {
                Vector3 at = ground + Vector3.up * (layer.onGround ? 0f : height);
                layer.system.Emit(new ParticleSystem.EmitParams { position = at, applyShapeToPosition = true }, layer.count);
            }
        }
    }

    // What a shell coming down there strikes. The server asks for the strikes.
    public static float SurfaceY(Vector3 at)
    {
        return Physics.Raycast(new Vector3(at.x, 80f, at.z), Vector3.down, out RaycastHit hit, 160f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y;
    }

    private static readonly RaycastHit[] under = new RaycastHit[24];

    // The same past anybody who stands there: where it comes to lie. earth: it goes in.
    public static float GroundY(Vector3 at, out bool earth)
    {
        earth = false;
        float highest = float.MinValue;
        int hits = Physics.RaycastNonAlloc(new Vector3(at.x, 80f, at.z), Vector3.down, under, 160f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits; i++)
        {
            Collider hit = under[i].collider;

            if (under[i].point.y > highest && hit.GetComponentInParent<PlayerNetworkSetup>() == null && hit.GetComponentInParent<GarrisonBody>() == null)
            {
                highest = under[i].point.y;
                earth = hit is TerrainCollider;
            }
        }

        return highest > float.MinValue ? highest : at.y;
    }

    private static void Play(AudioSource voice, AudioClip clip, Vector3 at, float volume, float pitch, float delay)
    {
        if (clip == null)
        {
            return;
        }

        voice.Stop();
        voice.transform.position = at;
        voice.clip = clip;
        voice.pitch = pitch;
        voice.volume = volume * GameSettings.Volume(SoundCategory.Effects);
        voice.PlayDelayed(delay);
    }

    private void FadeFlashes()
    {
        for (int i = 0; i < flashes.Length; i++)
        {
            flashLeft[i] -= Time.deltaTime;
            flashes[i].enabled = flashLeft[i] > 0f;
            flashes[i].intensity = flashIntensity * Mathf.Clamp01(flashLeft[i] / FlashSeconds);
        }
    }

    private void FindViewer()
    {
        Camera current = PlayerNetworkSetup.LocalPlayerCamera;

        if (current != viewer || (viewer != null && suppression == null))
        {
            viewer = current;
            suppression = viewer != null ? viewer.GetComponentInParent<PlayerSuppression>() : null;
            health = viewer != null ? viewer.GetComponentInParent<PlayerNetworkHealth>() : null;
        }
    }

    private Vector3 Ear()
    {
        if (viewer != null && viewer.isActiveAndEnabled)
        {
            return viewer.transform.position;
        }

        Camera main = Camera.main;
        return main != null ? main.transform.position : Vector3.up * 50f;
    }
}
