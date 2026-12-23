using UnityEngine;

// The man you are this life: his name typed out over the health panel as the
// view comes down to him, and his name with a line about him when he dies.
// Owner only (PlayerNetworkSetup.WireLocalPlayerUI). Quiet: once at each end
// of a life, in the corner while you can fight, in the middle only when dead.
public class SoldierCard : MonoBehaviour
{
    private const float TypeDelay = 0.35f;
    private const float LettersPerSecond = 42f;
    private const float HoldSeconds = 6f;
    private const float FadeSeconds = 0.9f;

    private static readonly Color Paper = new Color(0.93f, 0.89f, 0.8f);

    private PlayerNetworkSetup setup;
    private PlayerNetworkHealth health;
    private Soldier soldier;
    private bool known;
    private float bornAt;
    private float diedAt = -1f;
    private string epitaph;

    // Kills that landed as he fell still count: his stats are read a moment
    // after the death, just before the words come up.
    private const float LastStatsDelay = 0.25f;

    // Moves on with every death, so the same thing done twice running is
    // told in other words. Starts anywhere.
    private static int variation = -1;
    private PlayerScore before;
    private GUIStyle nameStyle;
    private GUIStyle lineStyle;

    private void Start()
    {
        setup = GetComponent<PlayerNetworkSetup>();
        health = GetComponent<PlayerNetworkHealth>();
        bornAt = Time.time;
        TryGetScore(out before);
    }

    private void Update()
    {
        if (!known && setup != null && setup.AssignedTeam != Team.Neutral)
        {
            soldier = setup.Soldier;
            known = true;
        }

        if (diedAt < 0f && health != null && health.State == PlayerLifeState.Dead)
        {
            diedAt = Time.time;
        }

        if (diedAt >= 0f && epitaph == null && Time.time - diedAt >= LastStatsDelay)
        {
            if (variation < 0)
            {
                variation = Random.Range(0, 60);
            }

            TryGetScore(out PlayerScore now);

            // Stats start again with every round, never within a life.
            epitaph = SoldierNames.Epitaph(variation++, diedAt - bornAt, Mathf.Max(0, now.Kills - before.Kills),
                Mathf.Max(0, now.Revives - before.Revives), Mathf.Max(0, now.Captures - before.Captures));
        }
    }
    private bool TryGetScore(out PlayerScore score)
    {
        score = default;
        return TeamTicketManager.Instance != null && setup != null && setup.Owner != null
            && TeamTicketManager.Instance.TryGetScore(setup.Owner.ClientId, out score);
    }

    private void OnGUI()
    {
        // His name over the fade to black (it counts in the layout event).
        GUI.depth = diedAt >= 0f ? -20 : 0;

        if (!known || Event.current.type != EventType.Repaint)
        {
            return;
        }

        GuiScale.Begin();

        if (nameStyle == null)
        {
            nameStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { fontSize = 27, wordWrap = false });
            lineStyle = GuiFonts.Typed(new GUIStyle(GUI.skin.label) { fontSize = 17, wordWrap = false });
        }

        if (diedAt >= 0f)
        {
            // Not across the result at the end of a round.
            if (TeamTicketManager.Instance == null || !RoundRules.IsRoundDecided(TeamTicketManager.Instance.CurrentPhase))
            {
                DrawDeath();
            }
        }
        else if (health == null || health.State == PlayerLifeState.Alive)
        {
            DrawArrival();
        }
    }

    private void DrawArrival()
    {
        float age = Time.time - bornAt - TypeDelay;

        if (age <= 0f || age > HoldSeconds + FadeSeconds)
        {
            return;
        }

        float alpha = 1f - Mathf.Clamp01((age - HoldSeconds) / FadeSeconds);
        int letters = Mathf.FloorToInt(age * LettersPerSecond);
        const float x = 28f;
        float y = GuiScale.Height - PlayerNetworkHealth.HealthPanelTop - 116f;

        Color edge = setup.AssignedTeam == Team.CentralPowers ? new Color(0.72f, 0.28f, 0.22f) : new Color(0.38f, 0.5f, 0.72f);
        edge.a = 0.9f * alpha;
        GUI.color = edge;
        GUI.DrawTexture(new Rect(x, y + 3f, 3f, 30f), Texture2D.whiteTexture);
        GUI.color = Color.white;

        nameStyle.alignment = TextAnchor.MiddleLeft;
        Label(new Rect(x + 14f, y, 620f, 36f), Typed(soldier.FullLine, letters), nameStyle, alpha);
    }

    // Over the fade to black.
    private void DrawDeath()
    {
        float alpha = Mathf.Clamp01((Time.time - diedAt - 0.3f) / 0.5f);
        float y = GuiScale.Height * 0.42f;
        nameStyle.alignment = TextAnchor.MiddleCenter;
        lineStyle.alignment = TextAnchor.MiddleCenter;
        Label(new Rect(0f, y, GuiScale.Width, 40f), soldier.FullLine, nameStyle, alpha);
        Label(new Rect(0f, y + 44f, GuiScale.Width, 28f), epitaph, lineStyle, alpha);
    }

    private static string Typed(string text, int letters)
    {
        return letters <= 0 ? "" : letters >= text.Length ? text : text.Substring(0, letters);
    }

    private static void Label(Rect rect, string text, GUIStyle style, float alpha)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        style.normal.textColor = new Color(0f, 0f, 0f, 0.75f * alpha);
        GUI.Label(new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height), text, style);
        style.normal.textColor = new Color(Paper.r, Paper.g, Paper.b, alpha);
        GUI.Label(rect, text, style);
    }
}
