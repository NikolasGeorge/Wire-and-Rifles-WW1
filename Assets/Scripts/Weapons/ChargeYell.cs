using UnityEngine;

// The yell of a man charging with the bayonet; everybody near hears it. Recordings dropped
// into Assets/Resources/Voices/Charge are used, in turns by the man; as long as there are
// none it is made up here: a hoarse "RAAAH" (a buzzing throat through the shape of a mouth).
public static class ChargeYell
{
    // Off for now (the user, 24 December 2026).
    private static readonly bool On = false;
    private const float Volume = 0.55f, HalfAt = 18f; // metres

    private static AudioClip[] clips;

    public static void Play(Vector3 position, int seed)
    {
        if (!On || FrontAmbience.Headless)
        {
            return;
        }

        if (clips == null || clips.Length == 0 || clips[0] == null)
        {
            clips = Resources.LoadAll<AudioClip>("Voices/Charge");

            if (clips.Length == 0)
            {
                clips = new[] { Make(150f, 1), Make(172f, 2), Make(134f, 3) };
            }
        }

        WeaponSounds.PlayFar(clips[(seed & 0x7fffffff) % clips.Length], position, Volume * GameSettings.Volume(SoundCategory.Effects), HalfAt);
    }

    private static AudioClip Make(float pitch, int seed)
    {
        const int rate = 44100;
        const float seconds = 1.7f;
        var random = new System.Random(seed);
        var samples = new float[(int)(rate * seconds)];

        // The three strongest tones of an open mouth: from "R" into a wide "AAH".
        float[] from = { 420f, 1050f, 2100f }, to = { 830f, 1280f, 2750f }, wide = { 110f, 150f, 260f }, loud = { 1f, 0.75f, 0.45f };
        var a = new float[3];
        var b = new float[3];
        float phase = 0f, shake = 0f, loudest = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = i / (float)rate, u = t / seconds;
            shake += ((float)random.NextDouble() * 2f - 1f - shake) * 0.004f;
            float rise = Mathf.SmoothStep(0f, 1f, t / 0.28f), fall = Mathf.SmoothStep(0f, 1f, (u - 0.7f) / 0.3f);
            float tone = pitch * (1f + 0.75f * rise - 0.4f * fall + 4f * shake + 0.02f * Mathf.Sin(t * 38f));
            phase += tone / rate;
            phase -= Mathf.Floor(phase);

            // The throat: a sharp pulse, every second one weaker (hoarse), and breath.
            float pulse = Mathf.Pow(1f - phase, 3f) * 2f - 0.5f;
            float rasp = 0.75f + 0.25f * Mathf.Sin(t * tone * Mathf.PI);
            float air = ((float)random.NextDouble() * 2f - 1f) * (0.35f + 0.25f * fall);
            float source = pulse * rasp + air;
            float mouth = Mathf.SmoothStep(0f, 1f, t / 0.18f), sum = 0f;

            for (int k = 0; k < 3; k++)
            {
                float r = Mathf.Exp(-Mathf.PI * wide[k] / rate);
                float next = source * (1f - r) + 2f * r * Mathf.Cos(2f * Mathf.PI * Mathf.Lerp(from[k], to[k], mouth) / rate) * a[k] - r * r * b[k];
                b[k] = a[k];
                a[k] = next;
                sum += next * loud[k];
            }

            float envelope = Mathf.Clamp01(t / 0.06f) * (1f - Mathf.SmoothStep(0f, 1f, (u - 0.62f) / 0.38f));
            samples[i] = sum * envelope;
            loudest = Mathf.Max(loudest, Mathf.Abs(samples[i]));
        }

        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = (float)System.Math.Tanh(samples[i] / loudest * 2.2f) * 0.9f;
        }

        AudioClip clip = AudioClip.Create("Charge yell " + seed, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
