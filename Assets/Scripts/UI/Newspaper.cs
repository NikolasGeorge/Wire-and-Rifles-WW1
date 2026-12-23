using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// The front page at the end of a round: it spins in over the result, a
// typewriter spells out the news (headline, the line under it, the losses and
// the score), and it slips away to leave the banner and the scoreboard. Tab
// puts it away at once. Every client prints his own from what is synced; the
// words and the timing are in NewspaperRules.
//
// The photograph is the last man of the losing side to be brought down
// (KillPhotos; after a draw, of either side). A round without one gets a view
// of the map from Resources/Newspaper/Map, in turns. Printed grey and in dots
// here (NewsPhoto.shader). The key taps are the telegram's
// (ObjectiveMessageUI).
public class Newspaper : MonoBehaviour
{
    private const string Folder = "Newspaper/";
    private const int SecondsNeeded = 11; // less left of the pause: no page

    // The page in units of a 1080 high screen.
    private const float Width = 640f;
    private const float Margin = 24f;
    private const float PhotoTop = 304f;
    private const float PhotoHeight = 312f;
    private const float Height = 912f;

    private static readonly Color Paper = new Color(0.86f, 0.81f, 0.69f);
    private static readonly Color Ink = new Color(0.12f, 0.11f, 0.1f);

    // The page covers the result banner and the scoreboard (TeamTicketManager).
    public static bool IsUp { get; private set; }

    private struct Line
    {
        public string Text;
        public GUIStyle Style;
        public Rect Rect;
    }

    private TeamTicketManager manager;
    private bool roundSeen;

    private NewsStory story;
    private string dateline;
    private int seed;
    private Texture photo;
    private string photoName; // who is in it
    private string photoCaption;
    private bool photoThroughScope;
    private bool photoInGas;
    private Texture mapView; // kept back while the last man's picture is being taken
    private int photoNumber; // of the kill photo, 0 = a view of the map
    private Team photoOf;

    // The kill photo's film runs in its place first and stops on it.
    private KillFilm film;
    private int filmFrame;
    private float filmEndsAt;
    private float frozeAt;
    private float startedAt;
    private float leavesAt;

    // Set for one screen size: text is drawn at its real size in pixels, so
    // it stays sharp on every screen.
    private float unit;
    private float pageHeight;
    private float leadTop;
    private RenderTexture printed;
    private Material printer;
    private Texture2D sheet;
    private GUIStyle masthead, small, caption, itemTitle, itemBody, footer, nameLine;
    private readonly List<Line> lines = new List<Line>();
    private readonly List<string> texts = new List<string>();
    private readonly List<float> starts = new List<float>();
    private int headlineLines;

    // CentralVictory and AlliedVictory in Resources/Newspaper play while that
    // side's win is on. The Allied recording is 5 dB quieter.
    private const float CentralMusicVolume = 0.25f;
    private const float AlliedMusicVolume = 0.42f;
    private const float MusicFadeSeconds = 1.5f;
    private AudioSource music;
    private float musicVolume;
    private float musicFade;

    private AudioSource speaker;
    private int lettersDown;

    private void Awake()
    {
        manager = GetComponent<TeamTicketManager>();
        speaker = gameObject.AddComponent<AudioSource>();
        speaker.playOnAwake = false;
        speaker.spatialBlend = 0f;
        music = gameObject.AddComponent<AudioSource>();
        music.playOnAwake = false;
        music.spatialBlend = 0f;
        music.priority = 0;
    }

    // Off the server with the page up.
    private void OnDisable()
    {
        PutAway();
    }

    private void OnDestroy()
    {
        PutAway();
        Destroy(sheet);
        Destroy(printer);
    }

    // After every Update, so the result that came in this frame has its page
    // before the banner is drawn.
    private void LateUpdate()
    {
        if (manager != null)
        {
            WatchRound();
        }

        if (!IsUp)
        {
            return;
        }

        if (Time.unscaledTime >= leavesAt + NewspaperRules.LeaveSeconds)
        {
            PutAway();
            return;
        }

        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame && !ChatBox.BlocksInput && !PauseMenu.IsOpen)
        {
            leavesAt = Mathf.Min(leavesAt, Time.unscaledTime);
        }

        // The kill that ended the round is taken while the page is spinning in.
        if (manager != null)
        {
            UseKillPhoto();
        }

        TypeSounds(Time.unscaledTime - startedAt - NewspaperRules.SpinSeconds);
    }

    private void WatchRound()
    {
        bool decided = manager.NetworkObject != null && manager.IsClientInitialized
            && RoundRules.IsRoundDecided(manager.CurrentPhase) && manager.CurrentMatchState != MatchState.InProgress;

        if (!decided)
        {
            roundSeen = false;
            PutAway();
            FadeMusic();
            return;
        }

        music.volume = musicVolume * GameSettings.Volume(SoundCategory.Interface);

        if (roundSeen)
        {
            return;
        }

        roundSeen = true;

        // Joined near the end of the pause, or the pause is set short.
        if (manager.PhaseSecondsRemaining > 0 && manager.PhaseSecondsRemaining < SecondsNeeded)
        {
            return;
        }

        MatchState result = manager.CurrentMatchState;
        int pageSeed = manager.RoundNumber * 7 + manager.GetTickets(Team.AlliedPowers) + manager.GetTickets(Team.CentralPowers);

        Show(NewspaperRules.Story(result, manager.LastEndReason, manager.CurrentPhase == RoundPhase.MatchOver, manager.RoundNumber,
            manager.AlliedRoundWins, manager.CentralRoundWins, manager.roundsToWinMatch > 1, manager.DeathsThisRound),
            manager.RoundNumber, pageSeed, MapView(manager.RoundNumber));

        photoOf = result == MatchState.AlliedWin ? Team.CentralPowers : result == MatchState.CentralWin ? Team.AlliedPowers : Team.Neutral;
        UseKillPhoto();
        PlayMusic(result);
    }

    private void PlayMusic(MatchState result)
    {
        AudioClip clip = result == MatchState.CentralWin ? Resources.Load<AudioClip>(Folder + "CentralVictory")
            : result == MatchState.AlliedWin ? Resources.Load<AudioClip>(Folder + "AlliedVictory") : null;
        music.Stop();
        music.clip = clip;
        musicVolume = result == MatchState.AlliedWin ? AlliedMusicVolume : CentralMusicVolume;
        music.volume = musicVolume * GameSettings.Volume(SoundCategory.Interface);
        musicFade = 1f;

        if (clip != null)
        {
            music.Play();
        }
    }

    // The next round is coming up.
    private void FadeMusic()
    {
        if (!music.isPlaying)
        {
            return;
        }

        musicFade -= Time.unscaledDeltaTime / MusicFadeSeconds;
        music.volume = musicVolume * GameSettings.Volume(SoundCategory.Interface) * Mathf.Max(0f, musicFade);

        if (musicFade <= 0f)
        {
            music.Stop();
        }
    }

    private void UseKillPhoto()
    {
        if (KillPhotos.IsPending(photoOf))
        {
            // The last blow has only just been struck: nothing in the frame yet.
            if (mapView == null)
            {
                mapView = photo;
                photo = Texture2D.blackTexture;
                photoCaption = "";
                unit = 0f;
            }

            return;
        }

        if (KillPhotos.TryGet(photoOf, out KillPhotos.Photo kill) && kill.Number != photoNumber)
        {
            photo = kill.Picture;
            photoName = kill.Fallen;
            photoCaption = KillPhotoRules.Caption(kill.By);
            photoNumber = kill.Number;
            photoThroughScope = kill.ThroughScope;
            photoInGas = kill.InGas;
            mapView = null;
            unit = 0f; // set the page again

            StopFilm();
            film = KillFilm.Show(kill.Film, NewspaperRules.SpinSeconds - (Time.unscaledTime - startedAt));
            filmEndsAt = film != null ? Time.unscaledTime + film.SecondsLeft : 0f;
        }
        else if (mapView != null)
        {
            photo = mapView; // it came to nothing
            photoCaption = "From our correspondent at the front";
            mapView = null;
            unit = 0f;
        }
    }

    private void StopFilm()
    {
        if (film != null)
        {
            film.Stop();
            film = null;
        }

        filmFrame = 0;
        frozeAt = float.MinValue;
    }

    // The next frame of it, or the photograph it stops on, out of the flash.
    private void RunFilm()
    {
        if (film != null && film.Over)
        {
            StopFilm();
            frozeAt = Time.unscaledTime;
        }

        if (film != null ? film.Frames != filmFrame : Time.unscaledTime - frozeAt < KillFilmRules.FlashSeconds + 0.1f)
        {
            PrintPhoto();
        }
    }

    public void Show(NewsStory news, int round, int pageSeed, Texture picture)
    {
        PutAway();
        story = news;
        seed = pageSeed;
        dateline = NewspaperRules.Dateline(round, pageSeed);
        photo = picture;
        photoName = null;
        photoCaption = "From our correspondent at the front";
        photoNumber = 0;
        photoThroughScope = false;
        photoInGas = false;
        mapView = null;
        startedAt = Time.unscaledTime;
        filmEndsAt = 0f;
        leavesAt = float.MaxValue; // known once the lines are set
        lettersDown = 0;
        IsUp = true;
    }

    private void PutAway()
    {
        StopFilm();
        IsUp = false;
        unit = 0f;
        photo = null;
        lines.Clear();
        DropPrint();
    }

    private static Texture MapView(int round)
    {
        Texture2D[] views = Resources.LoadAll<Texture2D>(Folder + "Map");
        return views.Length > 0 ? views[Mathf.Abs(round) % views.Length] : null;
    }

    // One key a frame at most, for the last letter that went down; none for a
    // space.
    private void TypeSounds(float time)
    {
        if (Time.unscaledTime >= leavesAt)
        {
            return;
        }

        int down = 0;
        char last = ' ';

        for (int i = 0; i < lines.Count; i++)
        {
            int typed = NewspaperRules.Typed(texts[i], starts[i], time, NewspaperRules.LetterSeconds(i < headlineLines));
            down += typed;

            if (typed > 0)
            {
                last = texts[i][typed - 1];
            }
        }

        if (down > lettersDown)
        {
            lettersDown = down;

            if (last != ' ')
            {
                ObjectiveMessageUI.PlayKey(speaker);
            }
        }
    }

    // ---- Setting the page ----

    private void SetPage()
    {
        unit = GuiScale.Factor;
        float inner = Width - Margin * 2f;
        Font roman = GuiFonts.Roman;

        masthead = Style(roman, 47f, FontStyle.Bold, TextAnchor.MiddleCenter);
        small = Style(roman, 13f, FontStyle.Normal, TextAnchor.MiddleCenter);
        caption = Style(roman, 14f, FontStyle.Italic, TextAnchor.MiddleCenter);
        nameLine = Style(roman, 21f, FontStyle.Bold, TextAnchor.MiddleCenter);
        itemTitle = Style(roman, 14f, FontStyle.Bold, TextAnchor.MiddleCenter);
        itemBody = Style(roman, 13f, FontStyle.Normal, TextAnchor.UpperLeft);
        itemBody.wordWrap = true;
        footer = Style(GuiFonts.Typewriter, 16f, FontStyle.Normal, TextAnchor.MiddleCenter);

        lines.Clear();
        texts.Clear();

        // The headline as large as two lines of it can be.
        GUIStyle headline = null;
        List<string> words = null;

        for (float size = 68f; size >= 40f; size -= 2f)
        {
            headline = Style(roman, size, FontStyle.Bold, TextAnchor.MiddleLeft);
            words = NewspaperRules.Wrap(story.Headline, inner * unit, text => WidthOf(headline, text));

            if (words.Count <= 2 && words.TrueForAll(text => WidthOf(headline, text) <= inner * unit))
            {
                break;
            }
        }

        headlineLines = words.Count;
        Set(words, headline, 114f, 140f, headline.fontSize / unit * 0.98f);
        Set(NewspaperRules.Wrap(story.Deck, inner * unit, text => WidthOf(DeckStyle, text)), DeckStyle, 256f, 34f, 26f);

        // Without a photograph the page closes up.
        leadTop = photo != null ? PhotoTop + PhotoHeight + 44f : PhotoTop + 2f;
        pageHeight = photo != null ? Height : Height - PhotoHeight - 42f;
        Set(NewspaperRules.Wrap(story.Lead, inner * unit, text => WidthOf(DeckStyle, text)), DeckStyle, leadTop, 60f, 27f);
        deckStyle = null;

        float typing = NewspaperRules.Schedule(texts, headlineLines, starts);

        if (Time.unscaledTime < leavesAt)
        {
            // Time to look at the photograph, too.
            float filming = filmEndsAt - startedAt - NewspaperRules.SpinSeconds;
            leavesAt = startedAt + NewspaperRules.WholeSeconds(Mathf.Max(typing, filming)) - NewspaperRules.LeaveSeconds;
        }

        PrintPhoto();
    }

    private GUIStyle deckStyle;

    private GUIStyle DeckStyle => deckStyle ??= Style(GuiFonts.Typewriter, 22f, FontStyle.Normal, TextAnchor.MiddleLeft);

    private GUIStyle Style(Font font, float size, FontStyle look, TextAnchor anchor)
    {
        var style = new GUIStyle
        {
            font = font,
            fontSize = Mathf.Max(1, Mathf.RoundToInt(size * unit)),
            fontStyle = look,
            alignment = anchor,
            clipping = TextClipping.Overflow,
            richText = false // player names are printed as they are
        };
        style.normal.textColor = Ink;
        return style;
    }

    private static float WidthOf(GUIStyle style, string text) => style.CalcSize(new GUIContent(text)).x;

    // Lines in the middle of a block of the page. Each keeps the place it has
    // when it is whole, so it does not move while it is typed.
    private void Set(List<string> words, GUIStyle style, float top, float height, float lineHeight)
    {
        float y = top + (height - words.Count * lineHeight) * 0.5f;

        foreach (string text in words)
        {
            float width = WidthOf(style, text);
            lines.Add(new Line { Text = text, Style = style, Rect = new Rect((Width * unit - width) * 0.5f, y * unit, width + 4f, lineHeight * unit) });
            texts.Add(text);
            y += lineHeight;
        }
    }

    private void PrintPhoto()
    {
        Texture picture = film != null ? film.Picture : photo;
        bool throughScope = film != null ? film.ThroughScope : photoThroughScope;

        if (picture == null)
        {
            return;
        }

        if (printer == null)
        {
            Shader shader = Resources.Load<Shader>(Folder + "NewsPhoto");

            if (shader == null)
            {
                return;
            }

            printer = new Material(shader);
        }

        int width = Mathf.Max(8, Mathf.RoundToInt((Width - Margin * 2f) * unit));
        int height = Mathf.Max(8, Mathf.RoundToInt(PhotoHeight * unit));

        // The middle of the picture, a little above it when it is a tall one.
        float wide = (float)picture.width / picture.height / ((float)width / height);
        Vector4 crop = wide > 1f
            ? new Vector4(1f / wide, 1f, (1f - 1f / wide) * 0.5f, 0f)
            : new Vector4(1f, wide, 0f, (1f - wide) * 0.6f);

        printer.SetVector("_Crop", crop);
        printer.SetVector("_Size", new Vector4(width, height));
        printer.SetVector("_Paper", Paper);
        printer.SetVector("_Ink", Ink);
        printer.SetFloat("_Scope", throughScope ? KillPhotoRules.ScopeCircle : 0f);
        printer.SetFloat("_Dot", Mathf.Max(2.5f, 3f * unit));

        // Film: the light is never quite steady.
        printer.SetFloat("_Light", film != null ? 0.96f + 0.08f * Mathf.PerlinNoise(filmFrame * 0.73f, 0.5f) : 1f);
        printer.SetFloat("_Hard", photoInGas ? 1f : 0f);
        printer.SetFloat("_Flash", film != null ? film.Flash : KillFilmRules.Flash(Time.unscaledTime - frozeAt));

        if (printed == null || printed.width != width || printed.height != height)
        {
            DropPrint();
            printed = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        }

        RenderTexture before = RenderTexture.active;
        Graphics.Blit(picture, printed, printer);
        RenderTexture.active = before;
        filmFrame = film != null ? film.Frames : 0;
    }

    private void DropPrint()
    {
        if (printed != null)
        {
            printed.Release();
            Destroy(printed);
            printed = null;
        }
    }

    // Old paper: blotches, darker towards the edges, the folds it was carried
    // home in.
    private static Texture2D MakeSheet()
    {
        const int width = 160, height = 228;
        var sheet = new Texture2D(width, height, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        var pixels = new Color[width * height];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                float blotch = Mathf.PerlinNoise(x * 0.03f + 7f, y * 0.03f + 3f) * 0.6f + Mathf.PerlinNoise(x * 0.11f, y * 0.11f + 40f) * 0.4f - 0.5f;
                float edge = Mathf.Min(Mathf.Min(x, width - 1 - x), Mathf.Min(y, height - 1 - y));
                float shade = 1f + blotch * 0.1f - 0.13f * Mathf.Exp(-edge / 7f);
                float fold = Mathf.Min(Mathf.Abs(y - height * 0.5f), Mathf.Abs(x - width * 0.5f) + 1f);
                shade -= 0.05f * Mathf.Exp(-fold * fold / 1.5f);
                pixels[y * width + x] = new Color(Paper.r * shade, Paper.g * shade, Paper.b * Mathf.Lerp(shade, shade * shade, 0.5f), 1f);
            }
        }

        sheet.SetPixels(pixels);
        sheet.Apply(false, true);
        return sheet;
    }

    // ---- Drawing ----

    private void OnGUI()
    {
        GUI.depth = -25; // over everything of the round's end

        if (!IsUp || PauseMenu.IsOpen || Event.current.type != EventType.Repaint)
        {
            return;
        }

        if (unit != GuiScale.Factor)
        {
            SetPage();
        }

        RunFilm();

        if (sheet == null)
        {
            sheet = MakeSheet();
        }

        float age = Time.unscaledTime - startedAt;
        float come = Mathf.Clamp01(age / NewspaperRules.SpinSeconds);
        float gone = Mathf.Clamp01((Time.unscaledTime - leavesAt) / NewspaperRules.LeaveSeconds);
        float alpha = 1f - gone;

        // The scene and the banners fall back behind the page.
        Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.55f * Mathf.Min(come * 2f, 1f) * alpha));

        float eased = 1f - Mathf.Pow(1f - come, 3f);
        float turn = (eased - 1f) * 1080f;
        float scale = Mathf.Lerp(0.04f, 1f, eased);
        Vector2 size = new Vector2(Width, pageHeight) * unit;
        Vector2 centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f + (gone * gone * 70f - 22f) * unit);

        Matrix4x4 before = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(centre, Quaternion.Euler(0f, 0f, turn), new Vector3(scale, scale, 1f))
            * Matrix4x4.Translate(new Vector3(-size.x * 0.5f, -size.y * 0.5f, 0f));
        DrawPage(size, alpha, age - NewspaperRules.SpinSeconds);
        GUI.matrix = before;

        // What comes after, and the way out.
        if (come >= 1f && manager != null)
        {
            int left = manager.PhaseSecondsRemaining;
            string next = left <= 0 ? "" : (manager.CurrentPhase == RoundPhase.MatchOver ? "NEW MATCH IN " : "NEXT ROUND IN ") + left + "   |   ";
            GUI.color = new Color(1f, 1f, 1f, 0.8f * alpha);
            footer.normal.textColor = Color.white;
            GUI.Label(new Rect(0f, centre.y + size.y * 0.5f + 16f * unit, Screen.width, 26f * unit), next + "TAB  SCOREBOARD", footer);
        }

        GUI.color = Color.white;
    }

    private void DrawPage(Vector2 size, float alpha, float time)
    {
        float inner = Width - Margin * 2f;

        Fill(Place(7f, 9f, Width, pageHeight), new Color(0f, 0f, 0f, 0.35f * alpha));
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(0f, 0f, size.x, size.y), sheet);

        GUI.Label(Place(Margin, 12f, inner, 60f), NewspaperRules.PaperName, masthead);
        Rule(74f, 3f, alpha);
        Rule(79f, 1f, alpha);
        small.alignment = TextAnchor.MiddleLeft;
        GUI.Label(Place(Margin + 2f, 81f, inner, 22f), "No. " + (900 + Mathf.Abs(seed) % 600), small);
        small.alignment = TextAnchor.MiddleCenter;
        GUI.Label(Place(Margin, 81f, inner, 22f), dateline, small);
        small.alignment = TextAnchor.MiddleRight;
        GUI.Label(Place(Margin, 81f, inner - 2f, 22f), "ONE PENNY", small);
        Rule(104f, 1f, alpha);
        Rule(294f, 1f, alpha);

        if (photo != null)
        {
            Rect frame = Place(Margin, PhotoTop, inner, PhotoHeight);
            Fill(new Rect(frame.x - 1f, frame.y - 1f, frame.width + 2f, frame.height + 2f), new Color(Ink.r, Ink.g, Ink.b, 0.8f * alpha));
            GUI.color = new Color(1f, 1f, 1f, alpha);
            GUI.DrawTexture(frame, printed != null ? (Texture)printed : photo, ScaleMode.ScaleAndCrop, false);

            if (!string.IsNullOrEmpty(photoName))
            {
                GUI.Label(Place(Margin, PhotoTop + PhotoHeight + 2f, inner, 24f), photoName, nameLine);
            }

            GUI.Label(Place(Margin, PhotoTop + PhotoHeight + (string.IsNullOrEmpty(photoName) ? 10f : 25f), inner, 18f), photoCaption, caption);
        }

        for (int i = 0; i < lines.Count; i++)
        {
            int typed = NewspaperRules.Typed(texts[i], starts[i], time, NewspaperRules.LetterSeconds(i < headlineLines));

            if (typed > 0)
            {
                GUI.Label(lines[i].Rect, texts[i].Substring(0, typed), lines[i].Style);
            }
        }

        // The rest of the page, two columns of it.
        float top = leadTop + 66f;
        Rule(top, 1f, alpha);
        float column = (inner - 24f) * 0.5f;
        Fill(Place(Width * 0.5f, top + 10f, 1f, pageHeight - top - 26f), new Color(Ink.r, Ink.g, Ink.b, 0.45f * alpha));
        GUI.color = new Color(1f, 1f, 1f, 0.85f * alpha);

        for (int i = 0; i < 4; i++)
        {
            string[] item = NewspaperRules.SmallPrint(seed, i);
            float x = Margin + (i % 2) * (column + 24f);
            float y = top + 6f + (i / 2) * 84f;
            GUI.Label(Place(x, y, column, 18f), item[0], itemTitle);
            GUI.Label(Place(x, y + 18f, column, 62f), item[1], itemBody);
        }

        GUI.color = Color.white;
    }

    private Rect Place(float x, float y, float width, float height)
    {
        return new Rect(x * unit, y * unit, width * unit, height * unit);
    }

    private void Rule(float y, float thickness, float alpha)
    {
        Rect rule = Place(Margin, y, Width - Margin * 2f, thickness);
        rule.height = Mathf.Max(1f, rule.height);
        Fill(rule, new Color(Ink.r, Ink.g, Ink.b, 0.85f * alpha));
        GUI.color = new Color(1f, 1f, 1f, alpha);
    }

    private static void Fill(Rect rect, Color colour)
    {
        GUI.color = colour;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
    }
}
