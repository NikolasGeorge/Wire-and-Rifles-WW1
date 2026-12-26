using System.Collections.Generic;
using UnityEngine;

// Synthesized sound effects, in the same spirit as ExplosionFx's boom: no
// audio assets to import or wire up, everything generated from noise and
// tones at first use.
//
// Clips are CACHED. The existing boom rebuilt a 22,050-sample clip on every
// single explosion, which is exactly the kind of per-event allocation that
// stutters a firefight; each sound here is built once and reused.
public static class ProceduralAudio
{
    private const int SampleRate = 44100;

    private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

    // ---- Playback ----

    public static void PlayAt(AudioClip clip, Vector3 position, float volume = 1f)
    {
        if (clip != null)
        {
            AudioSource.PlayClipAtPoint(clip, position, Mathf.Clamp01(volume) * GameSettings.Volume(SoundCategory.Effects));
        }
    }

    // ---- Sounds ----

    // Air moving round a swung tool.
    public static AudioClip Swing => Build("swing", 0.28f, (t, i) =>
    {
        // Noise pushed through a filter that opens then shuts: a whoosh
        // rather than a hiss.
        float envelope = Mathf.Sin(t * Mathf.PI);
        return Noise(i) * envelope * envelope * 0.5f;
    }, lowPass: 0.25f);

    // Tool into a body: dull, no ring.
    public static AudioClip MeleeFlesh => Build("meleeFlesh", 0.22f, (t, i) =>
    {
        float envelope = Mathf.Exp(-18f * t);
        float body = Mathf.Sin(2f * Mathf.PI * 90f * t * 0.22f);
        return (Noise(i) * 0.6f + body * 0.4f) * envelope;
    }, lowPass: 0.09f);

    // Tool into timber or sandbags: harder, with a short knock.
    public static AudioClip MeleeHard => Build("meleeHard", 0.26f, (t, i) =>
    {
        float envelope = Mathf.Exp(-14f * t);
        float knock = Mathf.Sin(2f * Mathf.PI * 160f * t * 0.26f);
        return (Noise(i) * 0.45f + knock * 0.55f) * envelope;
    }, lowPass: 0.2f);

    // Pin leaving a grenade: small, bright, metallic.
    public static AudioClip PinPull => Build("pinPull", 0.16f, (t, i) =>
    {
        float envelope = Mathf.Exp(-30f * t);
        float ring = Mathf.Sin(2f * Mathf.PI * 2100f * t * 0.16f)
            + 0.5f * Mathf.Sin(2f * Mathf.PI * 3300f * t * 0.16f);
        return (ring * 0.5f + Noise(i) * 0.25f) * envelope;
    });

    // Grenade landing on something hard.
    public static AudioClip Bounce => Build("bounce", 0.18f, (t, i) =>
    {
        float envelope = Mathf.Exp(-26f * t);
        float clink = Mathf.Sin(2f * Mathf.PI * 1400f * t * 0.18f);
        return (clink * 0.6f + Noise(i) * 0.3f) * envelope;
    });

    // One beat of shovel work on a fortification.
    public static AudioClip BuildTick => Build("buildTick", 0.2f, (t, i) =>
    {
        float envelope = Mathf.Exp(-16f * t);
        float thud = Mathf.Sin(2f * Mathf.PI * 210f * t * 0.2f);
        return (thud * 0.5f + Noise(i) * 0.5f) * envelope;
    }, lowPass: 0.18f);

    // The Officer's: two notes at odds, as the trench whistles had, with breath in it. It
    // starts once he has it at his lips.
    public static AudioClip Whistle => Build("whistle", HeldActionRules.WhistleUp + 0.95f, (t, i) =>
    {
        float seconds = i / (float)SampleRate - HeldActionRules.WhistleUp;

        if (seconds < 0f)
        {
            return 0f;
        }

        float envelope = Mathf.Clamp01(seconds / 0.05f) * Mathf.Clamp01((0.95f - seconds) / 0.18f);
        float bend = 1f - 0.05f * Mathf.Exp(-seconds * 14f) - 0.03f * Mathf.Clamp01((seconds - 0.77f) / 0.18f);
        float turns = 2f * Mathf.PI * seconds * bend;
        float notes = Mathf.Sin(turns * 2180f) * 0.5f + Mathf.Sin(turns * 2560f) * 0.4f;
        return (notes * (0.9f + 0.1f * Mathf.Sin(turns * 23f)) + Noise(i) * 0.07f) * envelope * 0.8f;
    });

    // Relief: soft, warm, no attack.
    public static AudioClip HealTick => Build("healTick", 0.5f, (t, i) =>
    {
        float envelope = Mathf.Sin(t * Mathf.PI) * 0.5f;
        return (Mathf.Sin(2f * Mathf.PI * 520f * t * 0.5f)
            + 0.5f * Mathf.Sin(2f * Mathf.PI * 780f * t * 0.5f)) * envelope * 0.35f;
    });

    // Ammunition changing hands: mechanical, curt.
    public static AudioClip Resupply => Build("resupply", 0.22f, (t, i) =>
    {
        float envelope = Mathf.Exp(-22f * t);
        float clack = Mathf.Sin(2f * Mathf.PI * 900f * t * 0.22f);
        return (clack * 0.45f + Noise(i) * 0.55f) * envelope;
    }, lowPass: 0.3f);

    // A round going past faster than its own sound: the snap, then a breath of hiss.
    public static AudioClip BulletCrack(int take) => Build("bulletCrack" + take, 0.2f, (t, i) =>
    {
        float seconds = i / (float)SampleRate, snap = seconds < 0.0004f ? 1f : seconds < 0.001f ? -0.9f : 0f;
        int at = i * 3 + take * 7919;
        float hiss = (Noise(at) - Noise(at - 3)) * 0.35f;
        return snap + hiss * (0.9f * Mathf.Exp(-240f * seconds) + 0.15f * Mathf.Exp(-26f * seconds));
    }, lowPass: 0.75f);

    // A small mortar going off: a hollow cough, deep, with a breath of gas after it.
    public static AudioClip MortarThump => Build("mortarThump", 0.55f, (t, i) =>
    {
        float seconds = i / (float)SampleRate;
        float note = Mathf.Sin(2f * Mathf.PI * (62f * seconds + 78f * (1f - Mathf.Exp(-22f * seconds)) / 22f));
        float hollow = Mathf.Sin(2f * Mathf.PI * 310f * seconds) * Mathf.Exp(-38f * seconds);
        return note * Mathf.Exp(-9f * seconds) * 0.9f + hollow * 0.3f + Noise(i) * (0.7f * Mathf.Exp(-60f * seconds) + 0.12f * Mathf.Exp(-9f * seconds));
    }, lowPass: 0.35f);

    // A heavy shell going into the ground without going off: a deep blow, earth giving way, clods coming down after it.
    public static AudioClip ShellThud => Build("shellThud", 0.7f, (t, i) =>
    {
        float seconds = i / (float)SampleRate;
        float note = Mathf.Sin(2f * Mathf.PI * (38f * seconds + 60f * (1f - Mathf.Exp(-30f * seconds)) / 30f));
        float crunch = Noise(i) * (0.9f * Mathf.Exp(-45f * seconds) + 0.25f * Mathf.Exp(-12f * seconds));
        float clods = Noise(i / 5) * 0.12f * Mathf.Clamp01((seconds - 0.12f) * 8f) * Mathf.Exp(-6f * seconds);
        return note * Mathf.Exp(-11f * seconds) + crunch + clods;
    }, lowPass: 0.3f);

    // A slower one: no snap, a short falling whistle.
    public static AudioClip BulletWhistle => Build("bulletWhistle", 0.24f, (t, i) =>
    {
        float seconds = i / (float)SampleRate, swell = Mathf.Sin(t * Mathf.PI);
        float note = Mathf.Sin(2f * Mathf.PI * (2900f * seconds - 3300f * seconds * seconds));
        return (note * 0.2f + (Noise(i) - Noise(i - 1)) * 0.2f) * swell * swell;
    });

    // Seamless loop for the ear-ring under heavy fire: a high tone over a
    // low rumble. Built from whole cycles so the loop point is inaudible.
    public static AudioClip SuppressionRing => BuildLoop("suppressionRing", 1f, t =>
    {
        float ring = Mathf.Sin(2f * Mathf.PI * 1000f * t) * 0.35f;
        float rumble = Mathf.Sin(2f * Mathf.PI * 60f * t) * 0.5f;
        return ring + rumble;
    });

    // ---- Builders ----

    private static float Noise(int index)
    {
        // Deterministic hash noise: same clip every run, no Random state
        // touched (which would perturb gameplay rolls).
        int hashed = index * 1103515245 + 12345;
        hashed = (hashed >> 16) ^ hashed;
        return (hashed % 20001) / 10000f - 1f;
    }

    private static AudioClip Build(string key, float duration, System.Func<float, int, float> sample,
        float lowPass = 1f)
    {
        if (cache.TryGetValue(key, out AudioClip cached) && cached != null)
        {
            return cached;
        }

        int sampleCount = Mathf.Max(1, (int)(SampleRate * duration));
        float[] samples = new float[sampleCount];
        float filtered = 0f;

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleCount;
            float raw = sample(t, i);

            // A one-pole low pass; 1 leaves the sound untouched.
            filtered = lowPass >= 1f ? raw : Mathf.Lerp(filtered, raw, lowPass);
            samples[i] = Mathf.Clamp(filtered, -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(key, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        cache[key] = clip;
        return clip;
    }

    private static AudioClip BuildLoop(string key, float duration, System.Func<float, float> sample)
    {
        if (cache.TryGetValue(key, out AudioClip cached) && cached != null)
        {
            return cached;
        }

        int sampleCount = Mathf.Max(1, (int)(SampleRate * duration));
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            samples[i] = Mathf.Clamp(sample(i / (float)SampleRate), -1f, 1f);
        }

        AudioClip clip = AudioClip.Create(key, sampleCount, 1, SampleRate, false);
        clip.SetData(samples, 0);
        cache[key] = clip;
        return clip;
    }
}
