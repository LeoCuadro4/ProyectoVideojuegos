using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds the Level01 overlay and pause panel using the project's pixel-art palette.
/// UI graphics are generated at runtime so this feature adds no external art assets.
/// </summary>
[DisallowMultipleComponent]
public sealed class Level01HudController : MonoBehaviour
{
    [SerializeField] private Font pixelFont;

    private const string MainMenuScene = "MainMenu";
    private const string LevelScene = "Level01";

    private Canvas canvas;
    private GameObject pausePanel;
    private Text timerText;
    private bool isPaused;
    private float elapsedTime;

    private void Awake()
    {
        Time.timeScale = 1f;
        EnsureEventSystem();
        BuildCanvas();
        BuildHud();
        BuildPausePanel();
    }

    private void Update()
    {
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
        Color32 panelFill = new Color32(24, 75, 92, 232);
        Color32 panelEdge = new Color32(255, 226, 157, 255);

        Image infoPanel = CreatePanel("HUD Info Panel", root, panelFill, panelEdge);
        SetRect(infoPanel.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
            new Vector2(24f, -22f), new Vector2(438f, 112f));

        CreateText("Level Label", infoPanel.rectTransform, "NIVEL 1", 24,
            new Color32(255, 239, 190, 255), TextAnchor.MiddleLeft,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(22f, -12f), new Vector2(-44f, 34f));

        timerText = CreateText("Run Timer", infoPanel.rectTransform, "00:00", 28,
            new Color32(255, 250, 220, 255), TextAnchor.MiddleRight,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(-22f, -12f), new Vector2(-44f, 34f));

        CreateText("Lives Label", infoPanel.rectTransform, "VIDAS", 20,
            new Color32(190, 232, 202, 255), TextAnchor.MiddleLeft,
            new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 19f), new Vector2(98f, 36f));

        Sprite heart = CreateHeartSprite();
        for (int i = 0; i < 3; i++)
        {
            Image heartImage = CreateImage("Life Heart " + (i + 1), infoPanel.rectTransform, heart);
            SetRect(heartImage.rectTransform, new Vector2(0f, 0f), new Vector2(0f, 0f),
                new Vector2(138f + i * 48f, 21f), new Vector2(34f, 30f));
        }

        Button pauseButton = CreateButton(root, "Pause Button", "PAUSA", new Vector2(146f, 58f),
            new Color32(206, 157, 61, 255), PauseGame);
        SetRect(pauseButton.GetComponent<RectTransform>(), new Vector2(1f, 1f), new Vector2(1f, 1f),
            new Vector2(-98f, -54f), new Vector2(150f, 62f));
    }

    private void BuildPausePanel()
    {
        RectTransform root = (RectTransform)canvas.transform;
        Image dimmer = CreateImage("Pause Dimmer", root, null);
        dimmer.color = new Color32(12, 31, 40, 170);
        SetRect(dimmer.rectTransform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        Image panel = CreatePanel("Pause Panel", root,
            new Color32(24, 75, 92, 250), new Color32(255, 226, 157, 255));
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
            new Color32(255, 239, 190, 255), TextAnchor.MiddleCenter,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -24f), new Vector2(-56f, 72f));

        CreateButton(panel.rectTransform, "Resume Button", "CONTINUAR", new Vector2(0f, 112f),
            new Color32(54, 153, 122, 255), ResumeGame);
        CreateButton(panel.rectTransform, "Restart Button", "REINICIAR NIVEL", new Vector2(0f, 24f),
            new Color32(206, 157, 61, 255), RestartLevel);
        CreateButton(panel.rectTransform, "Main Menu Button", "MENÚ PRINCIPAL", new Vector2(0f, -64f),
            new Color32(65, 135, 163, 255), ReturnToMenu);
        CreateButton(panel.rectTransform, "Quit Button", "SALIR", new Vector2(0f, -152f),
            new Color32(126, 108, 161, 255), QuitGame);

        // Store the panel parent; the pause panel is used as the visibility switch for both layers.
        pausePanel = overlay.gameObject;
    }

    private Image CreatePanel(string objectName, Transform parent, Color fill, Color edge)
    {
        Image image = CreateImage(objectName, parent, CreateFrameSprite());
        image.type = Image.Type.Sliced;
        image.color = fill;
        // Give pixel corners a warm tint while keeping the generated dark frame visible.
        image.color = Color.Lerp(fill, edge, 0.08f);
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
            new Color32(255, 250, 220, 255), TextAnchor.MiddleCenter,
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
        if (isPaused)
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
        SceneManager.LoadScene(LevelScene);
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
        Debug.Log("Salir: la aplicación se cerraría en una compilación ejecutable.");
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

    private static Sprite CreateFrameSprite()
    {
        const int size = 16;
        const int border = 4;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Retro UI Pixel Frame";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        Color32 outline = new Color32(24, 57, 76, 255);
        Color32 clear = new Color32(255, 255, 255, 255);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool edge = x < border || x >= size - border || y < border || y >= size - border;
            pixels[y * size + x] = edge ? outline : clear;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        sprite.name = "Retro UI Pixel Frame";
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
