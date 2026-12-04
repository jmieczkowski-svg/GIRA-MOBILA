using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds the in-match HUD without creating or changing any network systems.</summary>
public sealed class MatchHUD : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset pixelFont;
    [SerializeField] private RectTransform legacyPlayerPanel;

    private TMP_Text hpText;
    private TMP_Text scoreText;
    private TMP_Text scoreGainText;
    private Image hpFill;
    private Image damageOverlay;
    private PlayerMovement localPlayer;
    private Health localHealth;
    private PlayerScore localScore;
    private float rescanAt;
    private float damageFlashRemaining;
    private float scoreGainRemaining;
    private int previousHealth = -1;
    private int previousScore = -1;
    private Vector2 scoreGainStartPosition;
    private Vector3 scoreBaseScale = Vector3.one;
    private Rect lastSafeArea;

    private const float DamageFlashDuration = .28f;
    private const float ScoreGainDuration = .62f;

    private static readonly Color Panel = new Color32(20, 16, 31, 235);
    private static readonly Color Gold = new Color32(224, 179, 91, 255);
    private static readonly Color Muted = new Color32(147, 135, 157, 255);

    private void Awake()
    {
        if (legacyPlayerPanel != null) legacyPlayerPanel.gameObject.SetActive(false);
        ApplySafeArea();
        BuildHud();
        FindLocalPlayer();
    }

    private void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        float canvasScale = canvas != null ? Mathf.Max(.1f, canvas.scaleFactor) : 1f;
        float multiplier = 1.6f / canvasScale;
        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text label in labels) label.fontSize *= multiplier;

        TMP_Text timer = GameObject.Find("TimerText")?.GetComponent<TMP_Text>();
        if (timer != null) timer.fontSize *= multiplier;
    }

    private void Update()
    {
        ApplySafeArea();
        UpdateCombatFeedback();
        if (localPlayer == null && Time.unscaledTime >= rescanAt) FindLocalPlayer();
        if (localPlayer == null) return;

        if (localHealth != null)
        {
            int current = localHealth.currentHealth.Value;
            int max = Mathf.Max(1, localHealth.maxHealth);
            if (previousHealth >= 0 && current < previousHealth)
                damageFlashRemaining = DamageFlashDuration;
            previousHealth = current;
            hpText.text = $"{current} / {max}";
            hpFill.fillAmount = Mathf.Clamp01((float)current / max);
        }

        if (localScore != null)
        {
            int currentScore = localScore.score;
            if (previousScore >= 0 && currentScore > previousScore)
            {
                scoreGainText.text = $"+{currentScore - previousScore}";
                scoreGainText.color = Gold;
                scoreGainText.rectTransform.anchoredPosition = scoreGainStartPosition;
                scoreGainText.gameObject.SetActive(true);
                scoreGainRemaining = ScoreGainDuration;
            }
            previousScore = currentScore;
            scoreText.text = $"SCORE  {currentScore:0000}";
        }
    }

    private void UpdateCombatFeedback()
    {
        float deltaTime = Time.unscaledDeltaTime;
        if (damageOverlay != null)
        {
            damageFlashRemaining = Mathf.Max(0f, damageFlashRemaining - deltaTime);
            Color flash = new Color32(190, 31, 52, 255);
            flash.a = .2f * (damageFlashRemaining / DamageFlashDuration);
            damageOverlay.color = flash;
        }

        if (scoreGainText == null || scoreText == null) return;
        scoreGainRemaining = Mathf.Max(0f, scoreGainRemaining - deltaTime);
        if (scoreGainRemaining <= 0f)
        {
            scoreGainText.gameObject.SetActive(false);
            scoreText.rectTransform.localScale = scoreBaseScale;
            return;
        }

        float progress = 1f - scoreGainRemaining / ScoreGainDuration;
        Color popupColor = Gold;
        popupColor.a = 1f - progress;
        scoreGainText.color = popupColor;
        scoreGainText.rectTransform.anchoredPosition = scoreGainStartPosition + Vector2.up * (22f * progress);
        scoreText.rectTransform.localScale = scoreBaseScale * (1f + .16f * Mathf.Sin(progress * Mathf.PI));
    }

    private void FindLocalPlayer()
    {
        rescanAt = Time.unscaledTime + 1f;
        PlayerMovement[] players = FindObjectsByType<PlayerMovement>(FindObjectsSortMode.None);
        foreach (PlayerMovement candidate in players)
        {
            NetworkBehaviour networkPlayer = candidate;
            if (networkPlayer.IsSpawned && !networkPlayer.IsOwner) continue;
            localPlayer = candidate;
            localHealth = candidate.GetComponent<Health>();
            localScore = candidate.GetComponent<PlayerScore>();
            previousHealth = localHealth != null ? localHealth.currentHealth.Value : -1;
            previousScore = localScore != null ? localScore.score : -1;
            return;
        }
    }

    private void ApplySafeArea()
    {
        Rect safe = Screen.safeArea;
        if (safe == lastSafeArea || Screen.width <= 0 || Screen.height <= 0) return;
        lastSafeArea = safe;

        if (transform.parent is not RectTransform safeAreaRect) return;
        safeAreaRect.anchorMin = new Vector2(safe.xMin / Screen.width, safe.yMin / Screen.height);
        safeAreaRect.anchorMax = new Vector2(safe.xMax / Screen.width, safe.yMax / Screen.height);
        safeAreaRect.offsetMin = Vector2.zero;
        safeAreaRect.offsetMax = Vector2.zero;
    }

    private void BuildHud()
    {
        RectTransform root = (RectTransform)transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;

        BuildDamageOverlay(root);
        BuildPlayerPanel(root, false);
        BuildPlayerPanel(root, true);
        BuildTimerFrame(root);
        BuildBonusPanel(root);
    }

    private void BuildDamageOverlay(RectTransform root)
    {
        RectTransform overlay = MakeRect("DamageFlashOverlay", root, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, new Vector2(.5f, .5f));
        damageOverlay = MakeImage(overlay, new Color32(190, 31, 52, 0));
        damageOverlay.raycastTarget = false;
    }

    private void BuildTimerFrame(RectTransform root)
    {
        RectTransform frame = MakeRect("RoundTimerFrame", root, new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -18), new Vector2(190, 62), new Vector2(0.5f, 1));
        MakeImage(frame, Panel);
        MakeImage(MakeRect("TimerGoldTrim", frame, new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(0, 2), new Vector2(0, 3), new Vector2(0.5f, 0)), Gold);

        TMP_Text timer = GameObject.Find("TimerText")?.GetComponent<TMP_Text>();
        if (timer == null) return;
        RectTransform timerRect = timer.rectTransform;
        timerRect.anchorMin = new Vector2(0.5f, 1);
        timerRect.anchorMax = new Vector2(0.5f, 1);
        timerRect.pivot = new Vector2(0.5f, 1);
        timerRect.anchoredPosition = new Vector2(0, -26);
        timerRect.sizeDelta = new Vector2(180, 54);
        timer.font = pixelFont != null ? pixelFont : TMP_Settings.defaultFontAsset;
        timer.fontSize = 22;
        timer.color = Gold;
        timer.alignment = TextAlignmentOptions.Center;
        timer.raycastTarget = false;
    }

    private void BuildPlayerPanel(RectTransform root, bool right)
    {
        string prefix = right ? "Player2" : "Player1";
        RectTransform panel = MakeRect(prefix + "Panel", root,
            right ? new Vector2(1, 1) : new Vector2(0, 1),
            right ? new Vector2(1, 1) : new Vector2(0, 1),
            right ? new Vector2(-24, -24) : new Vector2(24, -24), new Vector2(330, 142),
            right ? new Vector2(1, 1) : new Vector2(0, 1));
        MakeImage(panel, Panel);
        MakeImage(MakeRect("GoldTrim", panel, new Vector2(0, 0), new Vector2(1, 0),
            new Vector2(0, 3), new Vector2(0, 4), new Vector2(0.5f, 0)), Gold);

        string heading = right ? "PLAYER 2" : "PLAYER 1";
        MakeText("NameText", panel, heading, 16, Gold, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(right ? -20 : 20, -27), new Vector2(-40, 30), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);

        RectTransform bar = MakeRect("HPBar", panel, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(0, -72), new Vector2(-40, 16), new Vector2(0.5f, 0.5f));
        MakeImage(bar, new Color32(64, 34, 48, 255));
        if (right)
        {
            MakeImage(MakeRect("HPPlaceholder", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)),
                new Color32(130, 110, 142, 255));
            MakeText("HPText", panel, "WAITING FOR PLAYER", 8, Muted, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(0, -101), new Vector2(-40, 22), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
            MakeText("ScorePlaceholder", panel, "SCORE  ----", 10, Muted, new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(0, 18), new Vector2(-40, 26), TextAlignmentOptions.Right);
        }
        else
        {
            hpFill = MakeImage(MakeRect("HPFill", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f)),
                new Color32(151, 54, 75, 255));
            hpFill.type = Image.Type.Filled;
            hpFill.fillMethod = Image.FillMethod.Horizontal;
            hpText = MakeText("HPText", panel, "-- / --", 10, Color.white, new Vector2(0, 1), new Vector2(1, 1),
                new Vector2(20, -101), new Vector2(-40, 22), TextAlignmentOptions.Left);
            scoreText = MakeText("ScoreText", panel, "SCORE  0000", 10, Color.white, new Vector2(0, 0), new Vector2(1, 0),
                new Vector2(20, 18), new Vector2(-40, 26), TextAlignmentOptions.Left);
            scoreBaseScale = scoreText.rectTransform.localScale;
            scoreGainText = MakeText("ScoreGainText", panel, string.Empty, 10, Gold, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2(0, 38), new Vector2(90, 24), TextAlignmentOptions.Center);
            scoreGainStartPosition = scoreGainText.rectTransform.anchoredPosition;
            scoreGainText.gameObject.SetActive(false);
        }
    }

    private void BuildBonusPanel(RectTransform root)
    {
        RectTransform panel = MakeRect("BonusPanel", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
            new Vector2(0, 24), new Vector2(264, 66), new Vector2(0.5f, 0));
        MakeImage(panel, Panel);
        MakeText("BonusTitle", panel, "ACTIVE RELICS", 8, Gold, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(0, -14), new Vector2(-12, 18), TextAlignmentOptions.Center);
        for (int i = 0; i < 3; i++)
        {
            RectTransform slot = MakeRect("BonusSlot" + (i + 1), panel, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2((i - 1) * 54, 13), new Vector2(38, 22), new Vector2(0.5f, 0));
            MakeImage(slot, new Color32(53, 42, 66, 255));
            MakeText("Empty", slot, "-", 8, Muted, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        }
    }

    private RectTransform MakeRect(string objectName, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size, Vector2 pivot)
    {
        GameObject go = new GameObject(objectName, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.pivot = pivot;
        return rect;
    }

    private Image MakeImage(RectTransform rect, Color color)
    {
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private TMP_Text MakeText(string objectName, RectTransform parent, string value, float size, Color color,
        Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 rectSize, TextAlignmentOptions alignment)
    {
        RectTransform rect = MakeRect(objectName, parent, anchorMin, anchorMax, position, rectSize, new Vector2(0.5f, 0.5f));
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.font = pixelFont != null ? pixelFont : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
