using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ObjectiveUI : MonoBehaviour
{
    public ObjectiveCaptureZone objective;
    public PlayerTeam localPlayerTeam;

    [Header("Text")]
    public TMP_Text objectiveLetterText;
    public TMP_Text progressText;

    [Header("Radial Capture UI")]
    public Image ownershipBackground;
    public Image progressFill;

    [Header("Colors")]
    public Color friendlyColor = new Color(0.1f, 0.45f, 1f, 1f);
    public Color enemyColor = new Color(1f, 0.15f, 0.1f, 1f);
    public Color neutralColor = new Color(0.45f, 0.45f, 0.45f, 0.65f);

    [Tooltip("Opacity of a marker whose point is locked (Attack and Secure: behind or ahead of the front).")]
    [Range(0f, 1f)]
    public float lockedOpacity = 0.35f;

    private void Awake()
    {
        if (localPlayerTeam == null)
        {
            localPlayerTeam = FindLocalPlayerTeam();
        }

        SetupImages();
        EnsureTextRendersOnTop();
        GuiFonts.Heading(objectiveLetterText);
    }

    private void OnValidate()
    {
        EnsureTextRendersOnTop();
    }

    private Eased eased;

    private void Update()
    {
        if (objective == null)
        {
            return;
        }

        float controlPercent = eased.Step(objective.ControlPercent, Time.unscaledTime);
        float absoluteProgress = Mathf.Abs(controlPercent) / 100f;
        float opacity = objective.IsLocked ? lockedOpacity : 1f;

        if (objectiveLetterText != null)
        {
            objectiveLetterText.text = objective.objectiveLetter;
        }

        if (progressText != null)
        {
            int percent = Mathf.RoundToInt(Mathf.Abs(controlPercent));
            progressText.text = objective.IsLocked ? "LOCKED" : percent + "%";
            progressText.alpha = opacity;
        }

        if (ownershipBackground != null)
        {
            ownershipBackground.color = Faded(GetTeamColor(objective.controllingTeam), opacity);
        }

        if (progressFill != null)
        {
            progressFill.fillAmount = Mathf.Clamp01(absoluteProgress);
            progressFill.fillClockwise = controlPercent >= 0f;
            progressFill.color = Faded(GetTeamColor(GetTeamFromControlPercent(controlPercent)), opacity);
        }

        if (objectiveLetterText != null)
        {
            objectiveLetterText.alpha = opacity;
        }

        EnsureTextRendersOnTop();
    }

    private static Color Faded(Color color, float opacity)
    {
        color.a *= opacity;
        return color;
    }

    private void SetupImages()
    {
        if (ownershipBackground != null)
        {
            ownershipBackground.type = Image.Type.Simple;
            ownershipBackground.raycastTarget = false;
        }

        if (progressFill != null)
        {
            progressFill.type = Image.Type.Filled;
            progressFill.fillMethod = Image.FillMethod.Radial360;
            progressFill.fillOrigin = 2;
            progressFill.fillAmount = 0f;
            progressFill.raycastTarget = false;
        }
    }

    private void EnsureTextRendersOnTop()
    {
        if (objectiveLetterText != null)
        {
            objectiveLetterText.transform.SetAsLastSibling();
        }

        if (progressText != null)
        {
            progressText.transform.SetAsLastSibling();
        }
    }

    private Team GetTeamFromControlPercent(float percent)
    {
        if (percent > 0f)
        {
            return Team.AlliedPowers;
        }

        if (percent < 0f)
        {
            return Team.CentralPowers;
        }

        return Team.Neutral;
    }

    private Color GetTeamColor(Team team)
    {
        if (team == Team.Neutral)
        {
            return neutralColor;
        }

        Team mine = ClassSelectHud.HudTeam(localPlayerTeam);

        if (mine == Team.Neutral)
        {
            return neutralColor;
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