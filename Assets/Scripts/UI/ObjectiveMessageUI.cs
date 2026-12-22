using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ObjectiveMessageUI : MonoBehaviour
{
    public PlayerTeam localPlayerTeam;
    public TMP_Text messageText;
    public CanvasGroup canvasGroup;

    [Header("Timing")]
    public float showTime = 1.4f;
    public float fadeTime = 0.35f;

    [Header("Colors")]
    public Color friendlyColor = new Color(0.1f, 0.45f, 1f, 1f);
    public Color enemyColor = new Color(1f, 0.15f, 0.1f, 1f);
    public Color neutralColor = Color.white;
    public Color contestedColor = new Color(1f, 0.85f, 0.15f, 1f);

    // Field telegram: dark type on a cream strip with a team-coloured edge,
    // typed out a letter at a time ("OBJECTIVE B UNDER ATTACK"). The strip
    // is built at runtime behind the text, so the scene needs nothing new.
    [Header("Telegram style")]
    public bool telegramStyle = true;
    public Color paperColor = new Color(0.91f, 0.87f, 0.77f, 0.96f);
    public Color inkColor = new Color(0.14f, 0.12f, 0.1f, 1f);
    public float charactersPerSecond = 45f;
    [Range(0f, 1f)] public float typewriterVolume = 0.15f;

    [Tooltip("An UNDER ATTACK telegram for the same point shows at most once in this many seconds.")]
    public float warningRepeatSeconds = 30f;

    private readonly System.Collections.Generic.Dictionary<ObjectiveCaptureZone, float> lastWarning =
        new System.Collections.Generic.Dictionary<ObjectiveCaptureZone, float>();

    private Coroutine messageCoroutine;
    private RectTransform paper;
    private Image accent;
    private AudioSource typewriter;

    private void Awake()
    {
        if (localPlayerTeam == null)
        {
            localPlayerTeam = FindLocalPlayerTeam();
        }

        if (canvasGroup == null)
        {
            canvasGroup = GetComponent<CanvasGroup>();
        }

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 0f;
        }

        if (messageText != null)
        {
            messageText.text = "";

            if (telegramStyle)
            {
                GuiFonts.Typed(messageText);
                BuildPaper();
            }
        }
    }

    private void OnEnable()
    {
        ObjectiveCaptureZone.OnObjectiveEvent += HandleObjectiveEvent;
    }

    private void OnDisable()
    {
        ObjectiveCaptureZone.OnObjectiveEvent -= HandleObjectiveEvent;
    }

    // Worded from the local player's side (ObjectiveTelegramRules): only
    // "OBJECTIVE B CAPTURED", "ENEMY CAPTURED OBJECTIVE B" and "OBJECTIVE B
    // UNDER ATTACK" (that one at most once per warningRepeatSeconds per point).
    private void HandleObjectiveEvent(ObjectiveCaptureZone objective, ObjectiveEventType eventType, Team relatedTeam)
    {
        if (objective == null)
        {
            return;
        }

        TelegramLine line = ObjectiveTelegramRules.For(eventType, relatedTeam, objective.controllingTeam, LocalTeam(), objective.objectiveLetter);

        if (line.IsEmpty)
        {
            return;
        }

        if (line.Warning)
        {
            if (lastWarning.TryGetValue(objective, out float shown) && Time.time - shown < warningRepeatSeconds)
            {
                return;
            }

            lastWarning[objective] = Time.time;
        }

        ShowMessage(line, ToneColor(line.Tone));
    }

    // The spawned player's team, else the team picked on the team screen
    // (the player is despawned while dead and between rounds).
    private Team LocalTeam()
    {
        Team mine = localPlayerTeam != null ? localPlayerTeam.team : Team.Neutral;
        return mine != Team.Neutral ? mine : ClassSelectHud.LastKnownTeam;
    }

    private Color ToneColor(TelegramTone tone)
    {
        switch (tone)
        {
            case TelegramTone.Friendly:
                return friendlyColor;

            case TelegramTone.Enemy:
                return enemyColor;

            case TelegramTone.Contested:
                return contestedColor;

            default:
                return neutralColor;
        }
    }

    private void ShowMessage(TelegramLine line, Color color)
    {
        // The newspaper has the news, and the typewriter.
        if (messageText == null || canvasGroup == null || Newspaper.IsUp)
        {
            return;
        }

        if (paper != null)
        {
            Color ink = InkVersion(color);
            messageText.text = "<size=55%><color=#6b5a45>FIELD TELEGRAM</color></size>\n"
                + line.Before + "<color=#" + ColorUtility.ToHtmlStringRGB(ink) + ">" + line.Word + "</color>" + line.After;
            messageText.color = inkColor;
            accent.color = ink;

            Vector2 size = messageText.GetPreferredValues(messageText.text, 2000f, 0f);
            messageText.rectTransform.sizeDelta = new Vector2(size.x + 4f, size.y + 4f);
            paper.sizeDelta = new Vector2(size.x + 56f, size.y + 26f);
            paper.anchoredPosition = messageText.rectTransform.anchoredPosition;
            paper.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-1.2f, 1.2f));
            messageText.rectTransform.localRotation = paper.localRotation;
            paper.gameObject.SetActive(true);
        }
        else
        {
            messageText.text = line.Text;
            messageText.color = color;
        }

        if (messageCoroutine != null)
        {
            StopCoroutine(messageCoroutine);
        }

        messageCoroutine = StartCoroutine(ShowMessageRoutine());
    }

    private IEnumerator ShowMessageRoutine()
    {
        canvasGroup.alpha = 1f;

        if (paper != null && charactersPerSecond > 0f)
        {
            messageText.ForceMeshUpdate();
            int total = messageText.textInfo.characterCount;
            int visible = 0;
            float typed = 0f;
            messageText.maxVisibleCharacters = 0;

            while (visible < total)
            {
                typed += Time.deltaTime * charactersPerSecond;
                int now = Mathf.Min(total, Mathf.FloorToInt(typed));

                if (now > visible)
                {
                    visible = now;
                    messageText.maxVisibleCharacters = visible;

                    if (typewriter != null && !Newspaper.IsUp && !char.IsWhiteSpace(messageText.textInfo.characterInfo[visible - 1].character))
                    {
                        keyVolume = typewriterVolume;
                        PlayKey(typewriter);
                    }
                }

                yield return null;
            }
        }

        messageText.maxVisibleCharacters = 99999;

        yield return new WaitForSeconds(showTime);

        float timer = 0f;

        while (timer < fadeTime)
        {
            timer += Time.deltaTime;
            float progress = Mathf.Clamp01(timer / fadeTime);

            canvasGroup.alpha = Mathf.Lerp(1f, 0f, progress);

            yield return null;
        }

        canvasGroup.alpha = 0f;

        if (messageText != null)
        {
            messageText.text = "";
        }

        if (paper != null)
        {
            paper.gameObject.SetActive(false);
        }

        messageCoroutine = null;
    }

    // The cream strip behind the text and the team-coloured edge on its left.
    private void BuildPaper()
    {
        RectTransform text = messageText.rectTransform;
        var paperObject = new GameObject("TelegramPaper", typeof(RectTransform), typeof(Image));
        paper = (RectTransform)paperObject.transform;
        paper.SetParent(text.parent, false);
        paper.SetSiblingIndex(text.GetSiblingIndex());
        paper.anchorMin = text.anchorMin;
        paper.anchorMax = text.anchorMax;
        paper.pivot = new Vector2(0.5f, 0.5f);
        paper.anchoredPosition = text.anchoredPosition;

        Image image = paperObject.GetComponent<Image>();
        image.color = paperColor;
        image.raycastTarget = false;
        Shadow shadow = paperObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.35f);
        shadow.effectDistance = new Vector2(4f, -4f);
        Outline edge = paperObject.AddComponent<Outline>();
        edge.effectColor = new Color(0.3f, 0.24f, 0.17f, 0.55f);
        edge.effectDistance = new Vector2(1.5f, -1.5f);

        var accentObject = new GameObject("Accent", typeof(RectTransform), typeof(Image));
        var bar = (RectTransform)accentObject.transform;
        bar.SetParent(paper, false);
        bar.anchorMin = new Vector2(0f, 0f);
        bar.anchorMax = new Vector2(0f, 1f);
        bar.pivot = new Vector2(0f, 0.5f);
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = new Vector2(8f, 0f);
        accent = accentObject.GetComponent<Image>();
        accent.raycastTarget = false;
        paperObject.SetActive(false);
        keyVolume = typewriterVolume;

        if (!FrontAmbience.Headless && typewriterVolume > 0f)
        {
            typewriter = gameObject.AddComponent<AudioSource>();
            typewriter.playOnAwake = false;
            typewriter.spatialBlend = 0f;
        }
    }

    private static AudioClip tick;
    private static float keyVolume = 0.15f;

    // One key tap, at the telegram's volume. The newspaper types with it too.
    public static void PlayKey(AudioSource source)
    {
        source.PlayOneShot(TypewriterTick, keyVolume * GameSettings.Volume(SoundCategory.Interface));
    }

    // One telegraph key tap: a short click on a low thunk, synthesized once
    // (seeded, so the same every run).
    private static AudioClip TypewriterTick
    {
        get
        {
            if (tick != null)
            {
                return tick;
            }

            const int rate = 44100;
            var random = new System.Random(500);
            float[] samples = new float[(int)(rate * 0.05f)];
            float low = 0f;
            float peak = 0f;

            for (int i = 0; i < samples.Length; i++)
            {
                float t = i / (float)rate;
                float white = (float)(random.NextDouble() * 2.0 - 1.0);
                low = Mathf.Lerp(low, white, 0.3f);
                float click = (white - low) * Mathf.Exp(-t / 0.0025f);
                float thunk = Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.5f * Mathf.Exp(-t / 0.012f);
                samples[i] = click + thunk;
                peak = Mathf.Max(peak, Mathf.Abs(samples[i]));
            }

            for (int i = 0; i < samples.Length; i++)
            {
                samples[i] *= 0.7f / Mathf.Max(peak, 1e-6f);
            }

            tick = AudioClip.Create("telegramTick", samples.Length, 1, rate, false);
            tick.SetData(samples, 0);
            return tick;
        }
    }

    // Team colours as ink: bright ones (yellow, white) darkened so they read
    // on the paper.
    private static Color InkVersion(Color colour)
    {
        float luminance = 0.2126f * colour.r + 0.7152f * colour.g + 0.0722f * colour.b;
        float scale = luminance > 0.45f ? 0.45f / luminance : 1f;
        return new Color(colour.r * scale, colour.g * scale, colour.b * scale, 1f);
    }

    private PlayerTeam FindLocalPlayerTeam()
    {
        PlayerController playerController = FindAnyObjectByType<PlayerController>();

        if (playerController != null)
        {
            PlayerTeam playerTeam = playerController.GetComponentInParent<PlayerTeam>();

            if (playerTeam != null)
            {
                return playerTeam;
            }
        }

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
        {
            return playerObject.GetComponentInParent<PlayerTeam>();
        }

        return null;
    }
}