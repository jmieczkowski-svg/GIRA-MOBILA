using System.Collections.Generic;
using System.Collections;
using TMPro;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Presentation-only screen flow. Online actions stay intentionally unbound.</summary>
public sealed class GameUIFlow : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset pixelFont;
    [SerializeField] private GameObject playerPrefab;
    private readonly Dictionary<string, GameObject> screens = new Dictionary<string, GameObject>();
    private readonly Dictionary<int, int> buttonCounts = new Dictionary<int, int>();
    private string currentScreen;
    private readonly Image[] characterCards = new Image[2];
    private readonly Outline[] characterOutlines = new Outline[2];
    private TMP_Text playStatus;
    private int selectedCharacter;
    private Rect lastSafeArea;
    private GameTimer gameTimer;
    private EnemySpawner enemySpawner;
    private GameObject offlinePlayer;
    private Transform cameraTransform;
    private Transform originalCameraParent;
    private Vector3 originalCameraPosition;
    private Quaternion originalCameraRotation;
    private TMP_Text resultPlayer1Score;
    private TMP_Text resultStatus;
    private string settingsReturnScreen = "MainMenu";
    private Transform timerObject;
    private Transform joystickObject;
    private CanvasGroup transitionCanvasGroup;
    private Coroutine screenTransition;
    private const float ScreenTransitionDuration = .16f;

    private static readonly Color Ink = new Color32(13, 11, 20, 248);
    private static readonly Color Card = new Color32(29, 23, 40, 250);
    private static readonly Color Gold = new Color32(224, 179, 91, 255);
    private static readonly Color Violet = new Color32(111, 77, 145, 255);
    private static readonly Color Paper = new Color32(234, 224, 205, 255);
    private static readonly Color Dim = new Color32(150, 140, 157, 255);

    private void Awake()
    {
        if (Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
            originalCameraParent = cameraTransform.parent;
            originalCameraPosition = cameraTransform.position;
            originalCameraRotation = cameraTransform.rotation;
        }

        NetworkStartUI networkOverlay = FindFirstObjectByType<NetworkStartUI>();
        if (networkOverlay != null) networkOverlay.enabled = false;

        gameTimer = FindFirstObjectByType<GameTimer>();
        if (gameTimer != null) gameTimer.enabled = false;
        enemySpawner = FindFirstObjectByType<EnemySpawner>();
        if (enemySpawner != null) enemySpawner.enabled = false;

        timerObject = GameObject.Find("TimerText")?.transform;
        joystickObject = GameObject.Find("Fixed Joystick")?.transform;
        if (timerObject != null) timerObject.gameObject.SetActive(false);
        if (joystickObject != null) joystickObject.gameObject.SetActive(false);

        Transform hud = transform.parent != null ? transform.parent.Find("HUD") : null;
        if (hud != null) hud.gameObject.SetActive(false);

        BuildMainMenu();
        BuildCharacterSelect();
        BuildSettings();
        BuildCredits();
        BuildPause();
        BuildResults();
        CreateTransitionOverlay();
        Show("MainMenu");
    }

    private void Start()
    {
        ApplySafeArea();
        ApplyReadableFontScale();
    }

    private void Update()
    {
        ApplySafeArea();
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (currentScreen == "Gameplay") Show("Pause");
            else if (currentScreen == "Pause") Show("Gameplay");
            else if (currentScreen == "Settings") CloseSettings();
            else if (currentScreen != "MainMenu") Show("MainMenu");
        }
    }

    private void LateUpdate()
    {
        if (offlinePlayer == null || cameraTransform == null) return;
        Vector3 position = offlinePlayer.transform.position;
        cameraTransform.position = new Vector3(position.x, position.y, originalCameraPosition.z);
    }

    public int SelectedCharacter => selectedCharacter;

    public void ShowGameplayHud() => Show("Gameplay");

    public void ShowResultsScreen()
    {
        if (offlinePlayer != null)
        {
            PlayerScore score = offlinePlayer.GetComponent<PlayerScore>();
            if (score != null && resultPlayer1Score != null) resultPlayer1Score.text = score.score.ToString("0000");
            if (resultStatus != null) resultStatus.text = "SOLO ROUND COMPLETE";
        }
        Show("Results");
    }

    private void BuildMainMenu()
    {
        RectTransform root = NewScreen("MainMenu", "MAIN MENU");
        Text(root, "GIRA MOBILA", 34, Gold, new Vector2(0, .74f), new Vector2(1, .74f), new Vector2(0, 72), new Vector2(-60, 70), TextAlignmentOptions.Center);
        Text(root, "A DARK FANTASY ARENA", 10, Paper, new Vector2(0, .74f), new Vector2(1, .74f), new Vector2(0, 30), new Vector2(-60, 24), TextAlignmentOptions.Center);
        RectTransform menu = CardBox(root, "MenuCard", new Vector2(.5f, .47f), new Vector2(0, 0), new Vector2(390, 350));
        AddButton(menu, "PLAY", "", () => Show("CharacterSelect"), false);
        AddButton(menu, "SETTINGS", "", OpenSettings, false);
        AddButton(menu, "CREDITS", "", () => Show("Credits"), false);
        AddButton(menu, "EXIT", "", () => Application.Quit(), false);
    }

    private void BuildCharacterSelect()
    {
        RectTransform root = NewScreen("CharacterSelect", "CHARACTER SELECT");
        CardBox(root, "CharacterCard", new Vector2(.5f, .5f), Vector2.zero, new Vector2(720, 470));
        Text(root, "CHOOSE YOUR CHARACTER", 11, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 168), new Vector2(500, 30), TextAlignmentOptions.Center);
        for (int i = 0; i < 2; i++)
        {
            float x = (i == 0 ? -1 : 1) * 180;
            RectTransform slot = Box(root, "CharacterSlot" + (i + 1), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(x, 18), new Vector2(290, 250), Card);
            characterCards[i] = slot.GetComponent<Image>();
            characterOutlines[i] = slot.gameObject.AddComponent<Outline>();
            characterOutlines[i].effectColor = Gold;
            characterOutlines[i].effectDistance = new Vector2(3, -3);
            Button cardButton = slot.gameObject.AddComponent<Button>();
            cardButton.targetGraphic = characterCards[i];
            int choice = i;
            cardButton.onClick.AddListener(() => SelectCharacter(choice));
            Text(slot, "?", 42, Violet, new Vector2(0, .5f), new Vector2(1, .5f), new Vector2(0, 36), new Vector2(0, 112), TextAlignmentOptions.Center);
            Text(slot, "CHARACTER " + (i + 1), 10, Gold, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 42), new Vector2(0, 30), TextAlignmentOptions.Center);
            Text(slot, "CHARACTER ART / DETAILS", 7, Dim, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 18), new Vector2(0, 22), TextAlignmentOptions.Center);
        }
        Text(root, "PLAYER 2 WILL CHOOSE ON THEIR DEVICE", 7, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -126), new Vector2(480, 22), TextAlignmentOptions.Center);
        playStatus = Text(root, "SELECT A CHARACTER", 6, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -158), new Vector2(620, 20), TextAlignmentOptions.Center);
        AddButton(root, "BACK", "", () => Show("MainMenu"), true, new Vector2(.5f, .5f), new Vector2(170, 46), new Vector2(-125, -206));
        AddButton(root, "PLAY", "", StartSelectedCharacter, true, new Vector2(.5f, .5f), new Vector2(210, 46), new Vector2(125, -206));
        SelectCharacter(0);
    }

    private void BuildSettings()
    {
        RectTransform root = NewScreen("Settings", "SETTINGS");
        CardBox(root, "SettingsCard", new Vector2(.5f, .5f), Vector2.zero, new Vector2(650, 520));
        Text(root, "AUDIO", 10, Gold, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-220, 177), new Vector2(180, 24), TextAlignmentOptions.Left);
        SettingRow(root, "MUSIC VOLUME", "GiraMobila.MusicVolume", .68f, 120);
        SettingRow(root, "SFX VOLUME", "GiraMobila.SfxVolume", .82f, 68);
        Text(root, "AUDIO WILL BE ADDED LATER", 5, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 25), new Vector2(430, 20), TextAlignmentOptions.Center);
        Text(root, "CONTROLS", 10, Gold, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-220, -48), new Vector2(180, 24), TextAlignmentOptions.Left);
        Text(root, "MOVE     WASD / JOYSTICK", 7, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -92), new Vector2(430, 24), TextAlignmentOptions.Center);
        Text(root, "ATTACK   SPACE", 7, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -130), new Vector2(430, 24), TextAlignmentOptions.Center);
        Text(root, "MENU     ESC", 7, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -168), new Vector2(430, 24), TextAlignmentOptions.Center);
        AddButton(root, "BACK", "", CloseSettings, true, new Vector2(.5f, .5f), new Vector2(180, 44), new Vector2(0, -222));
    }

    private void BuildCredits()
    {
        RectTransform root = NewScreen("Credits", "CREDITS");
        CardBox(root, "CreditsCard", new Vector2(.5f, .5f), Vector2.zero, new Vector2(570, 360));
        Text(root, "GIRA MOBILA", 20, Gold, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 88), new Vector2(440, 42), TextAlignmentOptions.Center);
        Text(root, "A DARK FANTASY ARENA", 8, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 42), new Vector2(440, 24), TextAlignmentOptions.Center);
        Text(root, "TEAM CREDITS AND ASSET ATTRIBUTION\nWILL BE ADDED HERE", 8, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -25), new Vector2(440, 62), TextAlignmentOptions.Center);
        AddButton(root, "BACK", "", () => Show("MainMenu"), true, new Vector2(.5f, .5f), new Vector2(190, 46), new Vector2(0, -115));
    }

    private void BuildPause()
    {
        RectTransform root = NewScreen("Pause", "PAUSE");
        RectTransform card = CardBox(root, "PauseCard", new Vector2(.5f, .5f), Vector2.zero, new Vector2(420, 500));
        Text(card, "PAUSED", 18, Gold, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -34), new Vector2(-40, 46), TextAlignmentOptions.Center);
        AddButton(card, "RESUME", "", () => Show("Gameplay"), true);
        AddButton(card, "SETTINGS", "", OpenSettings, true);
        AddButton(card, "RETURN TO MENU", "", () => Show("MainMenu"), true);
        AddButton(card, "EXIT", "", () => Application.Quit(), true);
    }

    private void BuildResults()
    {
        RectTransform root = NewScreen("Results", "RESULTS");
        CardBox(root, "ResultsCard", new Vector2(.5f, .5f), Vector2.zero, new Vector2(700, 450));
        Text(root, "ROUND COMPLETE", 16, Gold, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, 144), new Vector2(500, 42), TextAlignmentOptions.Center);
        Text(root, "PLAYER 1", 10, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-160, 55), new Vector2(220, 26), TextAlignmentOptions.Center);
        resultPlayer1Score = Text(root, "Player1FinalScore", "0000", 24, Gold, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-160, 14), new Vector2(180, 48), TextAlignmentOptions.Center);
        Text(root, "PLAYER 2", 10, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(160, 55), new Vector2(220, 26), TextAlignmentOptions.Center);
        Text(root, "--", 24, MutedColor(), new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(160, 14), new Vector2(180, 48), TextAlignmentOptions.Center);
        Text(root, "RESULTS WILL APPEAR WHEN A ROUND ENDS", 7, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -58), new Vector2(520, 24), TextAlignmentOptions.Center);
        resultStatus = Text(root, "ResultStatus", "SOLO ROUND", 6, Dim, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(0, -84), new Vector2(560, 20), TextAlignmentOptions.Center);
        AddButton(root, "REMATCH", "", StartSelectedCharacter, true, new Vector2(.5f, .5f), new Vector2(190, 46), new Vector2(-115, -135));
        AddButton(root, "RETURN TO MENU", "", () => Show("MainMenu"), true, new Vector2(.5f, .5f), new Vector2(220, 46), new Vector2(125, -135));
    }

    private void SelectCharacter(int index)
    {
        selectedCharacter = Mathf.Clamp(index, 0, characterCards.Length - 1);
        for (int i = 0; i < characterOutlines.Length; i++)
        {
            if (characterOutlines[i] != null) characterOutlines[i].enabled = i == selectedCharacter;
        }
        if (playStatus != null) playStatus.text = "SELECTED: CHARACTER " + (selectedCharacter + 1);
    }

    private void StartSelectedCharacter()
    {
        if (playerPrefab == null)
        {
            if (playStatus != null) playStatus.text = "PLAYER PREFAB IS NOT ASSIGNED";
            return;
        }

        if (NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening)
        {
            if (playStatus != null) playStatus.text = "STOP THE NETWORK SESSION BEFORE STARTING SOLO";
            return;
        }

        CleanupOfflineRound();
        if (gameTimer != null) gameTimer.ResetTimer(120f);
        Time.timeScale = 1f;
        Show("Gameplay");
        offlinePlayer = Instantiate(playerPrefab, Vector3.zero, Quaternion.identity);
        PlayerScore score = offlinePlayer.GetComponent<PlayerScore>();
        if (score != null) score.score = 0;
        Health health = offlinePlayer.GetComponent<Health>();
        if (health != null) health.currentHealth.Value = health.maxHealth;
    }

    private void CleanupOfflineRound()
    {
        if (offlinePlayer != null)
        {
            Destroy(offlinePlayer);
            offlinePlayer = null;
        }

        bool networkSessionActive = NetworkManager.Singleton != null && NetworkManager.Singleton.IsListening;
        if (!networkSessionActive)
        {
            EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
            foreach (EnemyHealth enemy in enemies) Destroy(enemy.gameObject);
            EnemyBullet[] enemyBullets = FindObjectsByType<EnemyBullet>(FindObjectsSortMode.None);
            foreach (EnemyBullet bullet in enemyBullets) Destroy(bullet.gameObject);
            Bullet[] playerBullets = FindObjectsByType<Bullet>(FindObjectsSortMode.None);
            foreach (Bullet bullet in playerBullets) Destroy(bullet.gameObject);
        }

        if (cameraTransform != null)
        {
            cameraTransform.SetParent(originalCameraParent);
            cameraTransform.position = originalCameraPosition;
            cameraTransform.rotation = originalCameraRotation;
        }
    }

    private void OpenSettings()
    {
        settingsReturnScreen = currentScreen;
        Show("Settings");
    }

    private void CloseSettings()
    {
        Show(settingsReturnScreen == "Pause" ? "Pause" : "MainMenu");
    }

    private RectTransform NewScreen(string id, string title)
    {
        GameObject screen = new GameObject(id, typeof(RectTransform));
        RectTransform root = screen.GetComponent<RectTransform>();
        root.SetParent((RectTransform)transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        Image backdrop = screen.AddComponent<Image>();
        backdrop.color = Ink;
        backdrop.raycastTarget = true;
        Text(root, "ScreenTitle", title, 8, Dim, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -26), new Vector2(-40, 22), TextAlignmentOptions.Center);
        screens[id] = screen;
        return root;
    }

    private RectTransform CardBox(RectTransform parent, string name, Vector2 anchor, Vector2 position, Vector2 size)
    {
        RectTransform card = Box(parent, name, anchor, anchor, position, size, Card);
        Box(card, "GoldEdge", new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 2), new Vector2(0, 3), Gold);
        return card;
    }

    private RectTransform Box(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 position, Vector2 size, Color color)
    {
        RectTransform rect = Rect(parent, name, min, max, position, size, new Vector2(.5f, .5f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private void AddButton(RectTransform parent, string label, string hint, UnityAction action, bool compact,
        Vector2? anchor = null, Vector2? size = null, Vector2? position = null, bool disabled = false)
    {
        RectTransform host = parent;
        Vector2 a = anchor ?? new Vector2(.5f, .5f);
        Vector2 s = size ?? new Vector2(300, compact ? 48 : 64);
        int key = host.GetInstanceID();
        buttonCounts.TryGetValue(key, out int index);
        buttonCounts[key] = index + 1;
        float defaultY = host.name == "MenuCard" ? 115 - index * 75 : host.name == "PauseCard" ? -55 - index * 57 : -125 - index * 58;
        Vector2 p = position ?? new Vector2(0, defaultY);
        RectTransform rect = Rect(host, label.Replace(" ", string.Empty) + "Button", a, a, p, s, new Vector2(.5f, .5f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = disabled ? new Color32(48, 42, 55, 240) : new Color32(48, 36, 59, 255);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.interactable = !disabled;
        ColorBlock colors = button.colors;
        colors.normalColor = disabled ? new Color32(76, 69, 82, 255) : new Color32(89, 64, 112, 255);
        colors.highlightedColor = new Color32(145, 102, 161, 255);
        colors.pressedColor = new Color32(193, 145, 79, 255);
        colors.disabledColor = new Color32(76, 69, 82, 255);
        button.colors = colors;
        if (action != null && !disabled) button.onClick.AddListener(action);
        Text(rect, "Label", label, compact ? 7 : 9, disabled ? Dim : Paper, Vector2.zero, Vector2.one,
            new Vector2(0, string.IsNullOrEmpty(hint) ? 0 : 7), new Vector2(-18, string.IsNullOrEmpty(hint) ? -8 : -22), TextAlignmentOptions.Center);
        if (!string.IsNullOrEmpty(hint))
            Text(rect, "Hint", hint, 5, Dim, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 5), new Vector2(-12, 14), TextAlignmentOptions.Center);
    }

    private void SettingRow(RectTransform parent, string label, string preferenceKey, float defaultValue, float y)
    {
        Text(parent, label, 7, Paper, new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(-190, y), new Vector2(210, 22), TextAlignmentOptions.Left);
        RectTransform track = Box(parent, label.Replace(" ", string.Empty) + "Slider", new Vector2(.5f, .5f), new Vector2(.5f, .5f),
            new Vector2(35, y), new Vector2(205, 10), new Color32(68, 57, 78, 255));
        RectTransform fillRect = Box(track, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Violet);
        Slider slider = track.gameObject.AddComponent<Slider>();
        slider.fillRect = fillRect;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0;
        slider.maxValue = 1;
        slider.value = PlayerPrefs.GetFloat(preferenceKey, defaultValue);
        slider.targetGraphic = track.GetComponent<Image>();
        slider.interactable = true;
        TMP_Text valueText = Text(parent, label.Replace(" ", string.Empty) + "Value", Mathf.RoundToInt(slider.value * 100f) + "%", 6, Dim,
            new Vector2(.5f, .5f), new Vector2(.5f, .5f), new Vector2(205, y), new Vector2(70, 20), TextAlignmentOptions.Center);
        slider.onValueChanged.AddListener(value =>
        {
            PlayerPrefs.SetFloat(preferenceKey, value);
            PlayerPrefs.Save();
            valueText.text = Mathf.RoundToInt(value * 100f) + "%";
        });
    }

    private TMP_Text Text(RectTransform parent, string name, string value, float size, Color color,
        Vector2 min, Vector2 max, Vector2 position, Vector2 dimensions,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        RectTransform rect = Rect(parent, name, min, max, position, dimensions, new Vector2(.5f, .5f));
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.font = pixelFont != null ? pixelFont : TMP_Settings.defaultFontAsset;
        text.fontSize = size;
        text.color = color;
        text.alignment = align;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }

    private TMP_Text Text(RectTransform parent, string value, float size, Color color,
        Vector2 min, Vector2 max, Vector2 position, Vector2 dimensions,
        TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        return Text(parent, value, value, size, color, min, max, position, dimensions, align);
    }

    private RectTransform Rect(RectTransform parent, string name, Vector2 min, Vector2 max, Vector2 position, Vector2 size, Vector2 pivot)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.pivot = pivot;
        return rect;
    }

    private void Show(string id)
    {
        if (transitionCanvasGroup == null)
        {
            ShowImmediately(id);
            return;
        }

        if (screenTransition != null) StopCoroutine(screenTransition);
        screenTransition = StartCoroutine(TransitionTo(id));
    }

    private void ShowImmediately(string id)
    {
        currentScreen = id;
        bool inGameplay = id == "Gameplay";
        bool paused = id == "Pause" || id == "Results" || (id == "Settings" && settingsReturnScreen == "Pause");
        if (id == "MainMenu") CleanupOfflineRound();
        Time.timeScale = paused ? 0f : 1f;
        foreach (KeyValuePair<string, GameObject> screen in screens) screen.Value.SetActive(!inGameplay && screen.Key == id);
        if (timerObject != null) timerObject.gameObject.SetActive(inGameplay);
        Transform hud = transform.parent != null ? transform.parent.Find("HUD") : null;
        if (hud != null) hud.gameObject.SetActive(inGameplay);
        if (gameTimer != null) gameTimer.enabled = inGameplay;
        if (enemySpawner != null) enemySpawner.enabled = inGameplay;
        if (joystickObject != null) joystickObject.gameObject.SetActive(inGameplay);
    }

    private void CreateTransitionOverlay()
    {
        RectTransform overlay = Rect((RectTransform)transform, "ScreenTransition", Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, new Vector2(.5f, .5f));
        Image image = overlay.gameObject.AddComponent<Image>();
        image.color = new Color32(9, 8, 14, 255);
        image.raycastTarget = true;
        transitionCanvasGroup = overlay.gameObject.AddComponent<CanvasGroup>();
        transitionCanvasGroup.alpha = 0f;
        transitionCanvasGroup.interactable = false;
        transitionCanvasGroup.blocksRaycasts = false;
        overlay.SetAsLastSibling();
    }

    private IEnumerator TransitionTo(string id)
    {
        transitionCanvasGroup.blocksRaycasts = true;
        float elapsed = 0f;
        float startAlpha = transitionCanvasGroup.alpha;
        while (elapsed < ScreenTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            transitionCanvasGroup.alpha = Mathf.Lerp(startAlpha, 1f, elapsed / ScreenTransitionDuration);
            yield return null;
        }

        transitionCanvasGroup.alpha = 1f;
        ShowImmediately(id);

        elapsed = 0f;
        while (elapsed < ScreenTransitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            transitionCanvasGroup.alpha = 1f - Mathf.Clamp01(elapsed / ScreenTransitionDuration);
            yield return null;
        }

        transitionCanvasGroup.alpha = 0f;
        transitionCanvasGroup.blocksRaycasts = false;
        screenTransition = null;
    }

    private void ApplyReadableFontScale()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        float canvasScale = canvas != null ? Mathf.Max(.1f, canvas.scaleFactor) : 1f;
        float multiplier = 1.6f / canvasScale;
        TMP_Text[] labels = GetComponentsInChildren<TMP_Text>(true);
        foreach (TMP_Text label in labels) label.fontSize *= multiplier;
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

    private static Color MutedColor() => new Color32(150, 140, 157, 255);
}
