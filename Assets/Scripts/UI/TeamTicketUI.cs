using TMPro;
using UnityEngine;

public class TeamTicketUI : MonoBehaviour
{
    public TeamTicketManager ticketManager;
    public PlayerTeam localPlayerTeam;

    [Header("Text")]
    public TMP_Text alliedPowersTicketText;
    public TMP_Text centralPowersTicketText;

    [Header("Colors")]
    public Color friendlyColor = new Color(0.1f, 0.45f, 1f, 1f);
    public Color enemyColor = new Color(1f, 0.15f, 0.1f, 1f);

    private void Awake()
    {
        if (ticketManager == null)
        {
            ticketManager = FindAnyObjectByType<TeamTicketManager>(FindObjectsInactive.Include);
        }

        if (localPlayerTeam == null)
        {
            localPlayerTeam = FindLocalPlayerTeam();
        }

        GuiFonts.Heading(alliedPowersTicketText);
        GuiFonts.Heading(centralPowersTicketText);
        alliedShadow = MakeShadow(alliedPowersTicketText);
        centralShadow = MakeShadow(centralPowersTicketText);
    }

    [Header("Drop Shadow")]
    public Vector2 shadowOffset = new Vector2(2.5f, -2.5f);
    public Color shadowColor = new Color(0f, 0f, 0f, 0.8f);

    private TMP_Text alliedShadow, centralShadow;

    // The same text in black behind it: easy to read against sky and smoke.
    private static TMP_Text MakeShadow(TMP_Text text)
    {
        if (text == null)
        {
            return null;
        }

        var go = new GameObject(text.name + " Shadow", typeof(RectTransform));
        go.layer = text.gameObject.layer;
        go.transform.SetParent(text.transform.parent, false);
        go.transform.SetSiblingIndex(text.transform.GetSiblingIndex());
        go.AddComponent<UnityEngine.UI.LayoutElement>().ignoreLayout = true;
        TMP_Text shadow = go.AddComponent<TextMeshProUGUI>();
        shadow.raycastTarget = false;
        return shadow;
    }

    private void DrawShadow(TMP_Text shadow, TMP_Text text)
    {
        if (shadow == null || text == null)
        {
            return;
        }

        RectTransform to = shadow.rectTransform, from = text.rectTransform;
        to.anchorMin = from.anchorMin;
        to.anchorMax = from.anchorMax;
        to.pivot = from.pivot;
        to.sizeDelta = from.sizeDelta;
        to.localScale = from.localScale;
        to.anchoredPosition = from.anchoredPosition + shadowOffset;
        shadow.font = text.font;
        shadow.fontStyle = text.fontStyle;
        shadow.enableAutoSizing = false;
        shadow.fontSize = text.fontSize;
        shadow.alignment = text.alignment;
        shadow.characterSpacing = text.characterSpacing;
        shadow.textWrappingMode = text.textWrappingMode;
        shadow.overflowMode = text.overflowMode;
        shadow.margin = text.margin;
        shadow.text = text.text;
        shadow.color = shadowColor;
        shadow.enabled = text.isActiveAndEnabled;
    }

    private void OnEnable()
    {
        TeamTicketManager.OnTicketsChanged += UpdateTicketUI;
        UpdateTicketUI();
    }

    private void OnDisable()
    {
        TeamTicketManager.OnTicketsChanged -= UpdateTicketUI;
    }

    private void Update()
    {
        UpdateTicketUI();
    }

    private void UpdateTicketUI()
    {
        if (ticketManager == null)
        {
            // On clients the networked TicketManager starts deactivated until
            // the server spawns it, which is after Awake ran. Keep retrying,
            // including while it is still inactive.
            ticketManager = FindAnyObjectByType<TeamTicketManager>(FindObjectsInactive.Include);

            if (ticketManager == null)
            {
                return;
            }
        }

        if (alliedPowersTicketText != null)
        {
            alliedPowersTicketText.text = "Allied Powers: " + TicketText(Team.AlliedPowers);
            alliedPowersTicketText.color = GetTeamColor(Team.AlliedPowers);
        }

        if (centralPowersTicketText != null)
        {
            centralPowersTicketText.text = "Central Powers: " + TicketText(Team.CentralPowers);
            centralPowersTicketText.color = GetTeamColor(Team.CentralPowers);
        }

        DrawShadow(alliedShadow, alliedPowersTicketText);
        DrawShadow(centralShadow, centralPowersTicketText);
    }

    // Attack and Secure defenders have no ticket limit, so a count would
    // only mislead.
    private string TicketText(Team team)
    {
        return ticketManager.PaysTickets(team) ? ticketManager.GetTickets(team).ToString() : "DEFENDING";
    }

    private Color GetTeamColor(Team team)
    {
        Team mine = ClassSelectHud.HudTeam(localPlayerTeam);

        if (mine == Team.Neutral)
        {
            return Color.white;
        }

        return team == mine ? friendlyColor : enemyColor;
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