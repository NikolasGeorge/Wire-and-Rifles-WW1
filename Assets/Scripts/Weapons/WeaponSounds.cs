using System.Collections.Generic;
using UnityEngine;

// Each gun's own shot (Resources/WeaponSounds, filled by Tools > Wire and
// Warfare > Set Up Gun Sounds and Impacts). Loudness stays with the shared
// WeaponData's Fire Sound Volume: volume here only evens the recordings out
// and sets guns against each other. A gun without a sound here keeps the
// WeaponData's.
public class WeaponSounds : ScriptableObject
{
    [System.Serializable]
    public class Gun
    {
        public WeaponId weapon;

        [Tooltip("One is picked at random per shot, never the same twice running.")]
        public AudioClip[] fire = new AudioClip[0];

        [Tooltip("Times the WeaponData's Fire Sound Volume.")]
        public float volume = 1f;

        [Tooltip("The same shot recorded from far off: what others hear past 60 m. None = the one above.")]
        public AudioClip[] fireFar = new AudioClip[0];
        public float farVolume = 1f;

        [Tooltip("Lower = heavier.")]
        [Range(0.5f, 1.5f)] public float pitch = 1f;

        [Tooltip("Each shot is up to this much higher or lower.")]
        [Range(0f, 0.2f)] public float pitchSpread = 0.03f;

        [Header("Spent case (SpentBrass)")]
        public GameObject brass;
        public AudioClip[] brassLands = new AudioClip[0];

        [Tooltip("Times the WeaponData's Fire Sound Volume; on earth it is much quieter.")]
        public float brassVolume = 1f;

        [System.NonSerialized] public int last = -1;
    }

    public Gun[] guns = new Gun[0];

    [Tooltip("Other people's guns are half as loud as one's own this many metres away, a third at twice that. Raise it to hear them further off.")]
    [Min(0.1f)] public float othersHalfVolumeDistance = 20f;

    // What is heard of a bolt, a pump, a reload (GunSoundRules has the moments).
    [System.Serializable]
    public class Part
    {
        public GunSound sound;
        public AudioClip clip;

        [Tooltip("Seconds into the recording of the click that must fall on the moment.")]
        public float beat;

        [Tooltip("Times the WeaponData's Reload (or Bolt Cycle) Sound Volume.")]
        public float volume = 1f;
    }

    [Tooltip("Several of one kind: any of them, by chance.")]
    public Part[] parts = new Part[0];

    public static Part Pick(GunSound sound)
    {
        WeaponSounds library = Load();
        Part found = null;
        int seen = 0;

        for (int i = 0; library != null && i < library.parts.Length; i++)
        {
            if (library.parts[i].sound == sound && library.parts[i].clip != null && Random.Range(0, ++seen) == 0)
            {
                found = library.parts[i];
            }
        }

        return found;
    }

    private static WeaponSounds cached;

    public static WeaponSounds Load()
    {
        if (cached == null)
        {
            cached = Resources.Load<WeaponSounds>("WeaponSounds");
        }

        return cached;
    }

    public Gun Get(WeaponId weapon)
    {
        foreach (Gun gun in guns)
        {
            if (gun != null && gun.weapon == weapon && gun.fire != null && gun.fire.Length > 0)
            {
                return gun;
            }
        }

        return null;
    }

    // The next shot of this weapon.
    public static AudioClip NextShot(WeaponId weapon, AudioClip fallback, out float volume, out float pitch)
    {
        WeaponSounds library = Load();
        Gun gun = library != null ? library.Get(weapon) : null;
        volume = 1f;
        pitch = 1f;

        if (gun == null)
        {
            return fallback;
        }

        int pick = Random.Range(0, gun.fire.Length);

        if (pick == gun.last)
        {
            pick = (pick + 1) % gun.fire.Length;
        }

        gun.last = pick;

        if (gun.fire[pick] == null)
        {
            return fallback;
        }

        volume = gun.volume * (WeaponProfiles.IsSilenced(weapon) ? WeaponProfiles.SilencedVolume : 1f);
        pitch = gun.pitch * (1f + Random.Range(-gun.pitchSpread, gun.pitchSpread));
        return gun.fire[pick];
    }

    // Somebody else's shot, in the world.
    public static void PlayShotAt(WeaponId weapon, AudioClip fallback, Vector3 position, float baseVolume)
    {
        if (FrontAmbience.Headless)
        {
            return;
        }

        AudioClip clip = NextShot(weapon, fallback, out float volume, out float pitch);

        if (clip == null)
        {
            return;
        }

        WeaponSounds library = Load();
        float metres = Ear.TryGet(out Vector3 ear) ? Vector3.Distance(ear, position) : 0f;
        Gun gun = metres > GunSoundRules.FarFrom && library != null && !WeaponProfiles.IsSilenced(weapon) ? library.Get(weapon) : null;

        if (gun != null && gun.fireFar.Length > 0)
        {
            AudioClip far = gun.fireFar[Random.Range(0, gun.fireFar.Length)];

            if (far != null)
            {
                clip = far;
                volume = gun.farVolume;
            }
        }

        Play(clip, position, baseVolume * volume, pitch, metres, library != null ? library.othersHalfVolumeDistance : 20f);
    }

    // Anything else that carries over the front the same way (a whistle): half as loud halfAt metres off.
    public static void PlayFar(AudioClip clip, Vector3 position, float volume, float halfAt)
    {
        if (clip != null && !FrontAmbience.Headless)
        {
            Play(clip, position, volume, 1f, Ear.TryGet(out Vector3 ear) ? Vector3.Distance(ear, position) : 0f, halfAt);
        }
    }

    private static void Play(AudioClip clip, Vector3 position, float volume, float pitch, float metres, float halfAt)
    {
        MakeRoom();
        var shot = new GameObject("Shot");
        shot.transform.position = position;
        AudioSource source = shot.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = Mathf.Clamp01(volume * GunSoundRules.Loudness(metres, halfAt));
        source.pitch = pitch;
        source.spatialBlend = 1f;
        source.dopplerLevel = 0f;

        // The distance is in the volume already: only where it comes from is left to Unity.
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 9000f;
        source.maxDistance = 10000f;
        source.priority = metres < GunSoundRules.FarFrom ? 100 : 180; // under steps and voices nearby

        if (metres > GunSoundRules.MuffledFrom)
        {
            shot.AddComponent<AudioLowPassFilter>().cutoffFrequency = GunSoundRules.Cutoff(metres);
        }

        source.Play();
        heard.Add(source);
        Destroy(shot, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
    }

    private static readonly List<AudioSource> heard = new List<AudioSource>();

    // The faintest makes way, by what is left of it.
    private static void MakeRoom()
    {
        heard.RemoveAll(source => source == null);

        while (heard.Count >= GunSoundRules.MostAtOnce)
        {
            int faintest = 0;
            float least = float.MaxValue;

            for (int i = 0; i < heard.Count; i++)
            {
                float left = heard[i].volume * (1f - heard[i].time / heard[i].clip.length);

                if (left < least)
                {
                    least = left;
                    faintest = i;
                }
            }

            Destroy(heard[faintest].gameObject);
            heard.RemoveAt(faintest);
        }
    }
}
