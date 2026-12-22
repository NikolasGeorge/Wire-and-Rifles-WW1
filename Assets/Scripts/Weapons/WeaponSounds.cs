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

    [Tooltip("Metres round a shot where others hear it at full volume; it halves with every doubling beyond. Raise it to hear other people's guns further off.")]
    [Min(0.1f)] public float othersFullVolumeDistance = 1f;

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

        volume = gun.volume;
        pitch = gun.pitch * (1f + Random.Range(-gun.pitchSpread, gun.pitchSpread));
        return gun.fire[pick];
    }

    // Somebody else's shot, in the world.
    public static void PlayShotAt(WeaponId weapon, AudioClip fallback, Vector3 position, float baseVolume)
    {
        AudioClip clip = NextShot(weapon, fallback, out float volume, out float pitch);

        if (clip == null)
        {
            return;
        }

        WeaponSounds library = Load();
        var shot = new GameObject("Shot");
        shot.transform.position = position;
        AudioSource source = shot.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = Mathf.Clamp01(baseVolume * volume);
        source.pitch = pitch;
        source.spatialBlend = 1f;
        source.minDistance = library != null ? Mathf.Max(0.1f, library.othersFullVolumeDistance) : 1f;
        source.Play();
        Destroy(shot, clip.length / Mathf.Max(0.1f, pitch) + 0.1f);
    }
}
