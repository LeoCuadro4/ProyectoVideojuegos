using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the Level01 overlay and pause panel using the levels' cartoon palette (cream + dark outline).
/// UI graphics are generated at runtime so this feature adds no external art assets.
/// </summary>
[DisallowMultipleComponent]
public sealed class Level01HudController : MonoBehaviour
{
    [SerializeField] private Font pixelFont;

    private const string MainMenuScene = "MainMenu";

    // Misma paleta que los niveles: crema con contorno marrón oscuro.
    private static readonly Color32 PanelColor = new Color32(255, 242, 214, 245);
    private static readonly Color32 InkColor = new Color32(74, 46, 32, 255);

    private Canvas canvas;
    private GameObject pausePanel;
    private Text timerText;
    private Image[] lifeHearts;
    private PlayerLives playerLives;
    private bool isPaused;
    private bool isDefeated;
    private bool isFinished;
    private GoalVictory goal;
    private float elapsedTime;

    private void Awake()
    {
        Time.timeScale = 1f;
        EnsureEventSystem();
        BuildCanvas();
        BuildHud();
        BuildPausePanel();
    }

    private void Start()
    {
        goal = FindAnyObjectByType<GoalVictory>();
        if (goal != null)
            goal.Reached += OnGoalReached;

        // Los corazones muestran las vidas reales del helicóptero (si la escena lo tiene).
        playerLives = FindAnyObjectByType<PlayerLives>();
        if (playerLives == null)
            return;

        playerLives.LivesChanged += UpdateHearts;
        playerLives.Defeated += OnDefeated;
        UpdateHearts(playerLives.CurrentLives);
    }

    private void OnGoalReached()
    {
        isFinished = true;
        StartCoroutine(ShowVictoryAfterDelay());
    }

    private IEnumerator ShowVictoryAfterDelay()
    {
        // Un momento para ver el helicóptero posado sobre la meta.
        yield return new WaitForSeconds(0.6f);
        BuildVictoryPanel();
    }

    private void OnDefeated()
    {
        if (isFinished)
            return;

        isDefeated = true;
        StartCoroutine(DefeatSequence(playerLives.transform.position));
    }

    /// <summary>Deja ver la explosión, cierra el círculo sobre el helicóptero y reinicia el nivel.</summary>
    private IEnumerator DefeatSequence(Vector3 explosionPosition)
    {
        yield return new WaitForSeconds(0.8f);
        CircleTransition.CloseAndLoad(explosionPosition, SceneManager.GetActiveScene().name);
    }

    private void Update()
    {
        // Tras perder o llegar a la meta no hay pausa y el cronómetro queda parado.
        if (isDefeated || isFinished)
            return;

        // La ventana de inicio de nivel ya tiene el juego en pausa: Escape no abre la otra pausa.
        if (LevelIntroPanel.IsOpen)
            return;

        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (isPaused)
                ResumeGame();
            else
                PauseGame();
        }

        if (!isPaused)
        {
            elapsedTime += Time.deltaTime;
            if (timerText != null)
                timerText.text = FormatTime(elapsedTime);
        }
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
        if (goal != null)
            goal.Reached -= OnGoalReached;
        if (playerLives != null)
        {
            playerLives.LivesChanged -= UpdateHearts;
            playerLives.Defeated -= OnDefeated;
        }
    }

    private void UpdateHearts(int lives)
    {
        // Corazón perdido: gris y semitransparente.
        Color lost = new Color32(120, 104, 96, 110);
        for (int i = 0; i < lifeHearts.Length; i++)
            lifeHearts[i].color = i < lives ? Color.white : lost;
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject(
            "Level01 HUD Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));

        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
    }

    private void BuildHud()
    {
        RectTransform root = (RectTransform)canvas.transform;
        Image infoPanel = CreatePanel("HUD Info Panel", root, PanelColor);
        SetRect(infoPanel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -22f), new Vector2(438f, 112f));
        // Sin este pivote el panel quedaba centrado en la esquina y medio fuera de la pantalla.
        infoPanel.rectTransform.pivot = new Vector2(0f, 1f);

        CreateText("Level Label", infoPanel.rectTransform, LevelLabel(), 24,
            InkColor, TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), new Vector2(-48f, 36f));

        timerText = CreateText("Run Timer", infoPanel.rectTransform, "00:00", 28,
            InkColor, TextAnchor.MiddleRight,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -32f), new Vector2(-48f, 36f));

        CreateText("Lives Label", infoPanel.rectTransform, "VIDAS", 20,
            InkColor, TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(76f, 30f), new Vector2(104f, 36f));

        Sprite heart = CreateHeartSprite();
        lifeHearts = new Image[3];
        for (int i = 0; i < lifeHearts.Length; i++)
        {
            Image heartImage = CreateImage("Life Heart " + (i + 1), infoPanel.rectTransform, heart);
            lifeHearts[i] = heartImage;
            SetRect(heartImage.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(150f + i * 46f, 30f), new Vector2(34f, 30f));
        }

        Button pauseButton = CreateButton(root, "Pause Button", "PAUSA", new Vector2(146f, 58f),
            new Color32(255, 176, 59, 255), PauseGame);
        SetRect(pauseButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-98f, -54f), new Vector2(150f, 62f));
    }

    private void BuildPausePanel()
    {
        RectTransform root = (RectTransform)canvas.transform;
        Image dimmer = CreateImage("Pause Dimmer", root, null);
        dimmer.color = new Color32(40, 28, 20, 150);
        SetRect(dimmer.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image panel = CreatePanel("Pause Panel", root, PanelColor);
        SetRect(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(610f, 570f));

        pausePanel = new GameObject("Pause Overlay", typeof(RectTransform));
        RectTransform overlay = (RectTransform)pausePanel.transform;
        overlay.SetParent(root, false);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        overlay.offsetMin = Vector2.zero;
        overlay.offsetMax = Vector2.zero;
        overlay.SetAsLastSibling();
        pausePanel.SetActive(false);

        dimmer.transform.SetParent(overlay, false);
        panel.transform.SetParent(overlay, false);
        SetRect(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(610f, 570f));

        CreateText("Pause Title", panel.rectTransform, "PAUSA", 44,
            InkColor, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(-56f, 72f));

        CreateButton(panel.rectTransform, "Resume Button", "CONTINUAR", new Vector2(0f, 112f),
            new Color32(118, 196, 74, 255), ResumeGame);
        CreateButton(panel.rectTransform, "Restart Button", "REINICIAR NIVEL", new Vector2(0f, 24f),
            new Color32(255, 176, 59, 255), RestartLevel);
        CreateButton(panel.rectTransform, "Main Menu Button", "MENÚ PRINCIPAL", new Vector2(0f, -64f),
            new Color32(98, 176, 226, 255), ReturnToMenu);
        CreateButton(panel.rectTransform, "Quit Button", "SALIR", new Vector2(0f, -152f),
            new Color32(178, 150, 214, 255), QuitGame);

        // Store the panel parent; the pause panel is used as the visibility switch for both layers.
        pausePanel = overlay.gameObject;
    }

    /// <summary>Panel de "entrega completada": tiempo, vidas restantes y botones para seguir.</summary>
    private void BuildVictoryPanel()
    {
        RectTransform root = (RectTransform)canvas.transform;
        GameObject overlay = new GameObject("Victory Overlay", typeof(RectTransform));
        RectTransform overlayRect = (RectTransform)overlay.transform;
        overlayRect.SetParent(root, false);
        SetRect(overlayRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image dimmer = CreateImage("Victory Dimmer", overlayRect, null);
        dimmer.color = new Color32(40, 28, 20, 130);
        dimmer.raycastTarget = true;
        SetRect(dimmer.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image panel = CreatePanel("Victory Panel", overlayRect, PanelColor);
        SetRect(panel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(610f, 610f));
        RectTransform panelRect = panel.rectTransform;

        CreateText("Victory Title", panelRect, "¡ENTREGA\nCOMPLETADA!", 38, InkColor, TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -78f), new Vector2(-56f, 110f));
        CreateText("Victory Time", panelRect, "TIEMPO  " + FormatTime(elapsedTime), 28, InkColor,
            TextAnchor.MiddleCenter, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -168f),
            new Vector2(-56f, 40f));

        // Vidas con las que se llegó.
        Sprite heart = CreateHeartSprite();
        int lives = playerLives != null ? playerLives.CurrentLives : lifeHearts.Length;
        Color lost = new Color32(120, 104, 96, 110);
        for (int i = 0; i < lifeHearts.Length; i++)
        {
            Image heartImage = CreateImage("Victory Heart " + (i + 1), panelRect, heart);
            heartImage.color = i < lives ? Color.white : lost;
            SetRect(heartImage.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2((i - 1) * 56f, -222f), new Vector2(42f, 38f));
        }

        string nextLevel = NextLevelScene();
        float y = 18f;
        if (nextLevel != null)
        {
            CreateButton(panelRect, "Next Level Button", "SIGUIENTE NIVEL", new Vector2(0f, y),
                new Color32(118, 196, 74, 255), () => LoadNextLevel(nextLevel));
            y -= 88f;
        }

        CreateButton(panelRect, "Replay Button", "REPETIR NIVEL", new Vector2(0f, y),
            new Color32(255, 176, 59, 255), RestartLevel);
        CreateButton(panelRect, "Victory Menu Button", "MENÚ PRINCIPAL", new Vector2(0f, y - 88f),
            new Color32(98, 176, 226, 255), ReturnToMenu);
    }

    /// <summary>"Level02" -> "NIVEL 2". Si la escena no acaba en número, solo "NIVEL".</summary>
    private static string LevelLabel()
    {
        string current = SceneManager.GetActiveScene().name;
        int digits = 0;
        while (digits < current.Length && char.IsDigit(current[current.Length - 1 - digits]))
            digits++;
        return digits == 0 ? "NIVEL" : "NIVEL " + int.Parse(current.Substring(current.Length - digits));
    }

    /// <summary>Level01 -> Level02. Devuelve null si esa escena no está en el juego.</summary>
    private static string NextLevelScene()
    {
        string current = SceneManager.GetActiveScene().name;
        int digits = 0;
        while (digits < current.Length && char.IsDigit(current[current.Length - 1 - digits]))
            digits++;
        if (digits == 0)
            return null;

        int number = int.Parse(current.Substring(current.Length - digits));
        string next = current.Substring(0, current.Length - digits) + (number + 1).ToString(new string('0', digits));
        return Application.CanStreamedLevelBeLoaded(next) ? next : null;
    }

    private void LoadNextLevel(string sceneName)
    {
        Vector3 focus = playerLives != null ? playerLives.transform.position
            : goal != null ? goal.transform.position : Vector3.zero;
        CircleTransition.CloseAndLoad(focus, sceneName);
    }

    private Image CreatePanel(string objectName, Transform parent, Color fill)
    {
        Image image = CreateImage(objectName, parent, CreateFrameSprite());
        image.type = Image.Type.Sliced;
        image.color = fill;
        return image;
    }

    private Button CreateButton(Transform parent, string objectName, string label, Vector2 position,
        Color32 color, Action onClick)
    {
        Image image = CreateImage(objectName, parent, CreateFrameSprite());
        image.type = Image.Type.Sliced;
        image.color = color;
        image.raycastTarget = true;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(440f, 68f);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color32(255, 242, 191, 255);
        colors.pressedColor = new Color32(255, 203, 111, 255);
        colors.selectedColor = new Color32(255, 242, 191, 255);
        colors.disabledColor = new Color32(120, 120, 120, 180);
        colors.colorMultiplier = 1f;
        button.colors = colors;
        button.onClick.AddListener(() => onClick?.Invoke());

        CreateText(objectName + " Label", image.transform, label, 23,
            InkColor, TextAnchor.MiddleCenter,
            Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20f, -10f));
        return button;
    }

    private Text CreateText(string objectName, Transform parent, string value, int size,
        Color color, TextAnchor alignment, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        Text text = textObject.GetComponent<Text>();
        text.font = pixelFont != null ? pixelFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Truncate;
        text.raycastTarget = false;
        RectTransform rect = text.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        return text;
    }

    private static Image CreateImage(string objectName, Transform parent, Sprite sprite)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        GameObject eventSystem = new GameObject("EventSystem", typeof(EventSystem));
        eventSystem.AddComponent<InputSystemUIInputModule>();
    }

    private void PauseGame()
    {
        if (isPaused || isDefeated || isFinished)
            return;

        isPaused = true;
        Time.timeScale = 0f;
        if (pausePanel != null)
            pausePanel.SetActive(true);
    }

    private void ResumeGame()
    {
        isPaused = false;
        Time.timeScale = 1f;
        if (pausePanel != null)
            pausePanel.SetActive(false);
    }

    private void RestartLevel()
    {
        Time.timeScale = 1f;
        isPaused = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    private void ReturnToMenu()
    {
        Time.timeScale = 1f;
        isPaused = false;
        SceneManager.LoadScene(MainMenuScene);
    }

    private static void QuitGame()
    {
        Time.timeScale = 1f;
#if UNITY_EDITOR
        // En el editor "salir del juego" es detener el modo Play.
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private static string FormatTime(float seconds)
    {
        TimeSpan time = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));
        return time.TotalHours >= 1d
            ? time.ToString(@"h\:mm\:ss")
            : time.ToString(@"mm\:ss");
    }

    /// <summary>Marco redondeado: contorno oscuro y relleno blanco que se tiñe con Image.color.</summary>
    private static Sprite CreateFrameSprite()
    {
        const int size = 48;
        const float radius = 16f;
        const float outlineWidth = 5f;
        const int border = 20;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "HUD Rounded Frame";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        Color32 outline = new Color32(74, 46, 32, 255);
        Color32 fill = new Color32(255, 255, 255, 255);
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            // Distancia con signo al rectángulo redondeado (negativa dentro).
            float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
            float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
            float distance = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                             + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
            float alpha = Mathf.Clamp01(0.5f - distance);
            float inner = Mathf.Clamp01(-distance - outlineWidth + 0.5f);
            Color32 color = Color32.Lerp(outline, fill, inner);
            color.a = (byte)(alpha * 255f);
            pixels[y * size + x] = color;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = "HUD Rounded Frame";
        return sprite;
    }

    private static Sprite CreateHeartSprite()
    {
        const int width = 12;
        const int height = 11;
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "HUD Pixel Heart";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32 clear = new Color32(0, 0, 0, 0);
        Color32 outline = new Color32(78, 43, 55, 255);
        Color32 red = new Color32(229, 72, 75, 255);
        Color32 light = new Color32(255, 151, 126, 255);
        Color32[] pixels = new Color32[width * height];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = clear;
        string[] rows = { "..XX..XX....", ".XXXXXXXX...", "XXXXXXXXXX..", "XXXXXXXXXXX.", ".XXXXXXXXXX.", "..XXXXXXXX..", "...XXXXXX...", "....XXXX....", ".....XX.....", "............", "............" };
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < rows[y].Length; x++)
            if (rows[y][x] == 'X') pixels[(height - 1 - y) * width + x] = red;

        Color32[] mask = (Color32[])pixels.Clone();
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            int index = y * width + x;
            if (mask[index].a == 0)
                continue;
            bool outer = false;
            for (int dy = -1; dy <= 1 && !outer; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                int nx = x + dx;
                int ny = y + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height || mask[ny * width + nx].a == 0)
                {
                    outer = true;
                    break;
                }
            }
            if (outer)
                pixels[index] = outline;
        }
        pixels[(height - 1) * width + 2] = light;
        pixels[(height - 1) * width + 3] = light;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
        sprite.name = "HUD Pixel Heart";
        return sprite;
    }
}
