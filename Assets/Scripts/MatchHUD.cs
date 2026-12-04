using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Local HUD view of both authoritative network player states.</summary>
public sealed class MatchHUD : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset pixelFont;
    [SerializeField] private RectTransform legacyPlayerPanel;

    private sealed class PlayerPanelView
    {
        public TMP_Text name;
        public TMP_Text hp;
        public TMP_Text score;
        public TMP_Text scoreGain;
        public Image hpFill;
        public PlayerMovement player;
        public int previousHealth = -1;
        public int previousScore = -1;
        public float scoreGainRemaining;
        public Vector2 scoreGainStart;
        public Vector3 scoreBaseScale;
    }

    private readonly PlayerPanelView[] panels = new PlayerPanelView[2];
    private Image damageOverlay;
    private TMP_Text eliminatedBanner;
    private PlayerAttack localAttack;
    private Button attackButton;
    private float damageFlashRemaining;
    private float rescanAt;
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
        RefreshPlayers();
    }

    private void Start()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        float canvasScale = canvas != null ? Mathf.Max(.1f, canvas.scaleFactor) : 1f;
        float multiplier = 1.6f / canvasScale;
        foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
            if (label.gameObject.name != "TimerText") label.fontSize *= multiplier;
        GameTimer gameTimer = FindFirstObjectByType<GameTimer>();
        TMP_Text timer = gameTimer != null ? gameTimer.timerText : GameObject.Find("TimerText")?.GetComponent<TMP_Text>();
        if (timer != null) timer.fontSize *= multiplier;
    }

    private void Update()
    {
        ApplySafeArea();
        UpdateCombatFeedback();
        if (Time.unscaledTime >= rescanAt) RefreshPlayers();

        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        PlayerMovement host = networkActive ? PlayerMovement.FindHostPlayer() : PlayerMovement.FindLocalPlayer();
        PlayerMovement guest = networkActive ? FindGuest() : null;
        UpdatePanel(0, host, damageFlashOnThisClient: host != null && (!host.IsSpawned || host.IsOwner));
        UpdatePanel(1, guest, damageFlashOnThisClient: guest != null && guest.IsOwner);
        localAttack = PlayerMovement.FindLocalPlayer()?.GetComponent<PlayerAttack>();
        if (attackButton != null) attackButton.interactable = localAttack != null && localAttack.enabled && !GameUIFlow.IsLocalInputBlocked;
    }

    public void ShowEliminatedMessage()
    {
        if (eliminatedBanner != null) eliminatedBanner.gameObject.SetActive(true);
    }

    private void RefreshPlayers()
    {
        rescanAt = Time.unscaledTime + .5f;
        bool networkActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        panels[0].player = networkActive ? PlayerMovement.FindHostPlayer() : PlayerMovement.FindLocalPlayer();
        panels[1].player = networkActive ? FindGuest() : null;
        localAttack = PlayerMovement.FindLocalPlayer()?.GetComponent<PlayerAttack>();
    }

    private static PlayerMovement FindGuest()
    {
        foreach (PlayerMovement player in PlayerMovement.Players)
            if (player != null && player.IsSpawned && player.OwnerClientId != NetworkManager.ServerClientId) return player;
        return null;
    }

    private void UpdatePanel(int index, PlayerMovement player, bool damageFlashOnThisClient)
    {
        PlayerPanelView view = panels[index];
        if (player == null)
        {
            view.hp.text = index == 0 ? "-- / --" : "WAITING FOR PLAYER";
            view.hpFill.fillAmount = 0f;
            view.score.text = index == 0 ? "SCORE  0000" : "SCORE  ----";
            view.previousHealth = -1;
            view.previousScore = -1;
            return;
        }

        Health health = player.GetComponent<Health>();
        int currentHealth = health != null ? health.currentHealth.Value : 0;
        int maximumHealth = health != null ? Mathf.Max(1, health.maxHealth) : 1;
        if (view.previousHealth >= 0 && currentHealth < view.previousHealth && damageFlashOnThisClient)
            damageFlashRemaining = DamageFlashDuration;
        view.previousHealth = currentHealth;
        view.hp.text = $"{currentHealth} / {maximumHealth}";
        view.hpFill.fillAmount = Mathf.Clamp01((float)currentHealth / maximumHealth);

        PlayerScore scoreComponent = player.GetComponent<PlayerScore>();
        int currentScore = scoreComponent != null ? scoreComponent.score : 0;
        if (view.previousScore >= 0 && currentScore > view.previousScore && damageFlashOnThisClient)
        {
            view.scoreGain.text = $"+{currentScore - view.previousScore}";
            view.scoreGain.color = Gold;
            view.scoreGain.rectTransform.anchoredPosition = view.scoreGainStart;
            view.scoreGain.gameObject.SetActive(true);
            view.scoreGainRemaining = ScoreGainDuration;
        }
        view.previousScore = currentScore;
        view.score.text = $"SCORE  {currentScore:0000}";
    }

    private void UpdateCombatFeedback()
    {
        float deltaTime = Time.unscaledDeltaTime;
        damageFlashRemaining = Mathf.Max(0f, damageFlashRemaining - deltaTime);
        Color flash = new Color32(190, 31, 52, 255);
        flash.a = .2f * damageFlashRemaining / DamageFlashDuration;
        damageOverlay.color = flash;

        foreach (PlayerPanelView view in panels)
        {
            view.scoreGainRemaining = Mathf.Max(0f, view.scoreGainRemaining - deltaTime);
            if (view.scoreGainRemaining <= 0f)
            {
                view.scoreGain.gameObject.SetActive(false);
                view.score.rectTransform.localScale = view.scoreBaseScale;
                continue;
            }
            float progress = 1f - view.scoreGainRemaining / ScoreGainDuration;
            Color popupColor = Gold;
            popupColor.a = 1f - progress;
            view.scoreGain.color = popupColor;
            view.scoreGain.rectTransform.anchoredPosition = view.scoreGainStart + Vector2.up * (22f * progress);
            view.score.rectTransform.localScale = view.scoreBaseScale * (1f + .16f * Mathf.Sin(progress * Mathf.PI));
        }
    }

    private void BuildHud()
    {
        RectTransform root = (RectTransform)transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        BuildDamageOverlay(root);
        BuildPlayerPanel(root, 0);
        BuildPlayerPanel(root, 1);
        BuildTimerFrame(root);
        eliminatedBanner = MakeText("EliminatedBanner", root, "YOU HAVE BEEN DEFEATED", 12, new Color32(245, 119, 130, 255),
            new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -89), new Vector2(360, 28), TextAlignmentOptions.Center);
        eliminatedBanner.gameObject.SetActive(false);
        BuildBonusPanel(root);
        BuildAttackButton(root);
    }

    private void BuildDamageOverlay(RectTransform root)
    {
        RectTransform overlay = MakeRect("DamageFlashOverlay", root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f));
        damageOverlay = MakeImage(overlay, new Color32(190, 31, 52, 0));
        damageOverlay.raycastTarget = false;
    }

    private void BuildPlayerPanel(RectTransform root, int index)
    {
        bool right = index == 1;
        string prefix = right ? "Player2" : "Player1";
        RectTransform panel = MakeRect(prefix + "Panel", root,
            right ? new Vector2(1, 1) : new Vector2(0, 1), right ? new Vector2(1, 1) : new Vector2(0, 1),
            right ? new Vector2(-24, -24) : new Vector2(24, -24), new Vector2(330, 142), right ? new Vector2(1, 1) : new Vector2(0, 1));
        MakeImage(panel, Panel);
        MakeImage(MakeRect("GoldTrim", panel, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 3), new Vector2(0, 4), new Vector2(.5f, 0)), Gold);

        PlayerPanelView view = new PlayerPanelView();
        panels[index] = view;
        view.name = MakeText("NameText", panel, right ? "PLAYER 2" : "PLAYER 1", 16, Gold, new Vector2(0, 1), new Vector2(1, 1),
            new Vector2(right ? -20 : 20, -27), new Vector2(-40, 30), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
        RectTransform bar = MakeRect("HPBar", panel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -72), new Vector2(-40, 16), new Vector2(.5f, .5f));
        MakeImage(bar, new Color32(64, 34, 48, 255));
        view.hpFill = MakeImage(MakeRect("HPFill", bar, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Vector2(.5f, .5f)),
            right ? new Color32(119, 72, 151, 255) : new Color32(151, 54, 75, 255));
        view.hpFill.type = Image.Type.Filled;
        view.hpFill.fillMethod = Image.FillMethod.Horizontal;
        view.hp = MakeText("HPText", panel, right ? "WAITING FOR PLAYER" : "-- / --", 10, right ? Muted : Color.white,
            new Vector2(0, 1), new Vector2(1, 1), new Vector2(right ? 0 : 20, -101), new Vector2(-40, 22), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
        view.score = MakeText("ScoreText", panel, right ? "SCORE  ----" : "SCORE  0000", 10, right ? Muted : Color.white,
            new Vector2(0, 0), new Vector2(1, 0), new Vector2(right ? 0 : 20, 18), new Vector2(-40, 26), right ? TextAlignmentOptions.Right : TextAlignmentOptions.Left);
        view.scoreBaseScale = view.score.rectTransform.localScale;
        view.scoreGain = MakeText("ScoreGainText", panel, string.Empty, 10, Gold, new Vector2(.5f, 0), new Vector2(.5f, 0),
            new Vector2(0, 38), new Vector2(90, 24), TextAlignmentOptions.Center);
        view.scoreGainStart = view.scoreGain.rectTransform.anchoredPosition;
        view.scoreGain.gameObject.SetActive(false);
    }

    private void BuildTimerFrame(RectTransform root)
    {
        RectTransform frame = MakeRect("RoundTimerFrame", root, new Vector2(.5f, 1), new Vector2(.5f, 1), new Vector2(0, -18), new Vector2(190, 62), new Vector2(.5f, 1));
        MakeImage(frame, Panel);
        MakeImage(MakeRect("TimerGoldTrim", frame, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero,
            new Vector2(0, 3), new Vector2(.5f, 0)), Gold);
        GameTimer gameTimer = FindFirstObjectByType<GameTimer>();
        TMP_Text timer = gameTimer != null ? gameTimer.timerText : GameObject.Find("TimerText")?.GetComponent<TMP_Text>();
        if (timer == null) return;
        RectTransform rect = timer.rectTransform;
        // Keep the timer and its backing frame inside the gameplay HUD. This avoids
        // sibling-order issues with menus and makes the whole group follow HUD visibility.
        rect.SetParent(frame, false);
        rect.anchorMin = new Vector2(.5f, 1);
        rect.anchorMax = new Vector2(.5f, 1);
        rect.pivot = new Vector2(.5f, 1);
        rect.anchoredPosition = new Vector2(0, -4);
        rect.sizeDelta = new Vector2(180, 54);
        rect.SetAsLastSibling();
        timer.font = pixelFont != null ? pixelFont : TMP_Settings.defaultFontAsset;
        timer.fontSize = 22;
        timer.color = Gold;
        timer.alignment = TextAlignmentOptions.Center;
        timer.raycastTarget = false;
    }

    private void BuildBonusPanel(RectTransform root)
    {
        RectTransform panel = MakeRect("BonusPanel", root, new Vector2(.5f, 0), new Vector2(.5f, 0), new Vector2(0, 24), new Vector2(264, 66), new Vector2(.5f, 0));
        MakeImage(panel, Panel);
        MakeText("BonusTitle", panel, "ACTIVE RELICS", 8, Gold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -14), new Vector2(-12, 18), TextAlignmentOptions.Center);
        for (int i = 0; i < 3; i++)
        {
            RectTransform slot = MakeRect("BonusSlot" + (i + 1), panel, new Vector2(.5f, 0), new Vector2(.5f, 0),
                new Vector2((i - 1) * 54, 13), new Vector2(38, 22), new Vector2(.5f, 0));
            MakeImage(slot, new Color32(53, 42, 66, 255));
            MakeText("Empty", slot, "-", 8, Muted, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        }
    }

    private void BuildAttackButton(RectTransform root)
    {
        RectTransform rect = MakeRect("AttackButton", root, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-62, 126), new Vector2(100, 62), new Vector2(.5f, .5f));
        Image image = MakeImage(rect, new Color32(78, 50, 105, 240));
        image.raycastTarget = true;
        attackButton = rect.gameObject.AddComponent<Button>();
        attackButton.targetGraphic = image;
        ColorBlock colors = attackButton.colors;
        colors.normalColor = new Color32(111, 77, 145, 255);
        colors.highlightedColor = new Color32(160, 115, 177, 255);
        colors.pressedColor = new Color32(224, 179, 91, 255);
        attackButton.colors = colors;
        attackButton.onClick.AddListener(() => localAttack?.AttackButtonPressed());
        MakeText("AttackLabel", rect, "ATTACK", 8, Color.white, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-8, -8), TextAlignmentOptions.Center);
    }

    private RectTransform MakeRect(string objectName, RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Vector2 pivot)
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
        RectTransform rect = MakeRect(objectName, parent, anchorMin, anchorMax, position, rectSize, new Vector2(.5f, .5f));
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
}
