using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds and controls the Heli Express menu in the same cartoon style as the levels
/// (hedge garden, cream panels, dark brown outlines).
/// Visual textures are generated at runtime, so the menu needs no imported art pack.
/// </summary>
[DisallowMultipleComponent]
public sealed class MainMenuController : MonoBehaviour
{
    [SerializeField] private Font pixelFont;
    [SerializeField] private string firstLevelScene = "Level01";

    private const int ReferenceWidth = 1600;
    private const int ReferenceHeight = 900;
    private const string MusicVolumeKey = "Kururin.Menu.MusicVolume";
    private const string SfxVolumeKey = "Kururin.Menu.SfxVolume";

    // Misma paleta que los niveles (Tools/generate_vector_art.py).
    private static readonly Color32 Ink = new Color32(74, 46, 32, 255);
    private static readonly Color32 Cream = new Color32(255, 242, 214, 255);
    private static readonly Color32 CreamLight = new Color32(255, 250, 236, 255);
    private static readonly Color32 Muted = new Color32(150, 112, 80, 255);
    private static readonly Color32 Green = new Color32(118, 196, 74, 255);
    private static readonly Color32 Orange = new Color32(255, 176, 59, 255);
    private static readonly Color32 Blue = new Color32(98, 176, 226, 255);
    private static readonly Color32 Lilac = new Color32(178, 150, 214, 255);
    private static readonly Color32 Red = new Color32(236, 98, 82, 255);
    private static readonly Color32 Locked = new Color32(204, 198, 186, 255);

    private readonly List<ButtonVisual> buttonVisuals = new List<ButtonVisual>();
    private readonly List<FloatingDecor> floatingDecorations = new List<FloatingDecor>();

    private Canvas canvas;
    private RectTransform helicopterRoot;
    private RectTransform rotorRoot;
    private RectTransform mainPage;
    private RectTransform levelPage;
    private RectTransform optionsPage;
    private RectTransform creditsPage;
    private RectTransform hangarPage;
    private RectTransform activePage;
    private Image menuHelicopterBar;
    private Text helicopterNameLabel;
    private RectTransform hangarRotor;
    private Image hangarHelicopterBar;
    private Text hangarSkinName;
    private Text hangarSkinCounter;
    private Text hangarEquippedLabel;
    private int hangarIndex;
    private readonly Dictionary<int, Sprite> menuHelicopterSprites = new Dictionary<int, Sprite>();
    private RectTransform toastRoot;
    private CanvasGroup toastGroup;
    private Text toastText;
    private AudioSource musicSource;
    private AudioSource sfxSource;
    private AudioClip hoverClip;
    private AudioClip clickClip;
    private Coroutine pageTransition;
    private Coroutine toastRoutine;
    private float musicVolume;
    private float sfxVolume;
    private float helicopterBaseY;

    private sealed class ButtonVisual
    {
        public Button button;
        public Image image;
        public Vector3 baseScale;
        public Color baseColor;
        public bool wasHot;
    }

    private sealed class FloatingDecor
    {
        public RectTransform rect;
        public Vector2 basePosition;
        public float speed;
        public float drift;
        public float phase;
        public bool wrap;
    }

    private void Awake()
    {
        Application.targetFrameRate = 60;
        musicVolume = PlayerPrefs.GetFloat(MusicVolumeKey, 0.32f);
        sfxVolume = PlayerPrefs.GetFloat(SfxVolumeKey, 0.55f);

        EnsureAudioListener();
        EnsureEventSystem();
        BuildFont();
        BuildCanvas();
        BuildBackground();
        BuildPages();
        BuildToast();
        BuildAudio();
    }

    private void Update()
    {
        AnimateHelicopter();
        AnimateDecorations();
        AnimateButtons();
    }

    private void EnsureAudioListener()
    {
        if (FindAnyObjectByType<AudioListener>() != null)
            return;

        GameObject cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        cameraObject.tag = "MainCamera";
        cameraObject.transform.position = new Vector3(0f, 0f, -10f);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.orthographic = true;
        camera.orthographicSize = 5f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.27f, 0.72f, 0.82f, 1f);
    }

    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
            return;

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildFont()
    {
        if (pixelFont == null)
            pixelFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject(
            "MainMenuCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster));

        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.pixelPerfect = true;
        canvas.sortingOrder = 0;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        scaler.referencePixelsPerUnit = 100f;
    }

    private void BuildBackground()
    {
        Sprite backgroundSprite = CreateGardenBackground();
        Image background = CreateImage(
            "Hedge Garden",
            canvas.transform,
            backgroundSprite,
            Color.white,
            Vector2.zero,
            Vector2.zero,
            true);
        Stretch(background.rectTransform);
        background.raycastTarget = false;

        Sprite circle = CreateCircleSprite(12);
        CreateCloud("Cloud Drift A", new Vector2(-610f, 185f), 1.0f, circle, 0.96f);
        CreateCloud("Cloud Drift B", new Vector2(280f, 218f), 0.72f, circle, 0.82f);
        CreateCloud("Cloud Drift C", new Vector2(650f, 118f), 0.54f, circle, 0.75f);
        CreateSparkle(new Vector2(-60f, 185f), 1.3f);
        CreateSparkle(new Vector2(70f, 115f), 1.8f);
        CreateSparkle(new Vector2(575f, 220f), 1.5f);
    }

    private void BuildPages()
    {
        mainPage = CreatePage("Main Page");
        levelPage = CreatePage("Level Select Page");
        optionsPage = CreatePage("Options Page");
        creditsPage = CreatePage("Credits Page");
        hangarPage = CreatePage("Hangar Page");

        BuildMainPage(mainPage);
        BuildLevelPage(levelPage);
        BuildOptionsPage(optionsPage);
        BuildCreditsPage(creditsPage);
        BuildHangarPage(hangarPage);

        mainPage.gameObject.SetActive(true);
        levelPage.gameObject.SetActive(false);
        optionsPage.gameObject.SetActive(false);
        creditsPage.gameObject.SetActive(false);
        hangarPage.gameObject.SetActive(false);
        activePage = mainPage;
        CanvasGroup mainGroup = mainPage.GetComponent<CanvasGroup>();
        mainGroup.alpha = 1f;
        mainGroup.interactable = true;
        mainGroup.blocksRaycasts = true;
    }

    private void BuildMainPage(RectTransform page)
    {
        CreatePanel("Title Banner", page, new Vector2(0f, 323f), new Vector2(805f, 142f), Cream, CreamLight);

        // Sombra desplazada + texto con contorno: rótulo de dibujos animados.
        CreateText("Title Shadow", page, "HELI EXPRESS", new Vector2(5f, 344f), new Vector2(790f, 80f),
            66f, Ink, TextAnchor.MiddleCenter, false);
        CreateText("Title", page, "HELI EXPRESS", new Vector2(0f, 350f), new Vector2(790f, 80f),
            66f, Orange, TextAnchor.MiddleCenter, true);
        CreateText("Title Subtitle", page, "MENSAJERÍA ENTRE LABERINTOS", new Vector2(0f, 293f), new Vector2(790f, 40f),
            22f, Muted, TextAnchor.MiddleCenter, false);

        CreatePanel("Arcade Badge", page, new Vector2(602f, 391f), new Vector2(224f, 46f), Blue,
            Color32.Lerp(Blue, CreamLight, 0.3f));
        CreateText("Arcade Badge Text", page, "2D ARCADE", new Vector2(602f, 391f), new Vector2(215f, 36f),
            20f, Ink, TextAnchor.MiddleCenter, true);

        BuildHelicopter(page);

        CreatePanel("Main Button Backplate", page, new Vector2(347f, -22f), new Vector2(462f, 505f),
            new Color32(255, 242, 214, 235), new Color32(255, 250, 236, 235));

        Button play = CreateButton(page, "Play Button", "JUGAR", ">", new Vector2(347f, 151f),
            new Vector2(408f, 70f), Green, LoadLevel01);
        CreateButton(page, "Select Level Button", "SELECCIONAR NIVEL", "1", new Vector2(347f, 63f),
            new Vector2(408f, 70f), Orange, () => ShowPage(levelPage, FirstSelectable(levelPage)));
        CreateButton(page, "Options Button", "OPCIONES", "+", new Vector2(347f, -25f),
            new Vector2(408f, 70f), Blue, () => ShowPage(optionsPage, FirstSelectable(optionsPage)));
        CreateButton(page, "Credits Button", "CRÉDITOS", "*", new Vector2(347f, -113f),
            new Vector2(408f, 70f), Lilac, () => ShowPage(creditsPage, FirstSelectable(creditsPage)));
        CreateButton(page, "Exit Button", "SALIR", "X", new Vector2(347f, -201f),
            new Vector2(408f, 70f), Red, ExitGame);

        CreateText("Main Tagline", page, "VUELA, GIRA Y LLEGA A LA META", new Vector2(-356f, -376f),
            new Vector2(620f, 38f), 18f, CreamLight, TextAnchor.MiddleCenter, true);
        CreateText("Main Footer", page, "UN PEQUEÑO VIAJE DE GRANDES VUELOS", new Vector2(0f, -420f),
            new Vector2(680f, 30f), 14f, CreamLight, TextAnchor.MiddleCenter, true);

        // La placa del helicóptero va la última: FirstSelectable(mainPage) debe seguir siendo JUGAR.
        helicopterNameLabel.transform.parent.SetAsLastSibling();
        EventSystem.current?.SetSelectedGameObject(play.gameObject);
    }

    private void BuildHelicopter(RectTransform page)
    {
        Image shadow = CreateImage("Helicopter Ground Shadow", page, CreateCircleSprite(16),
            new Color(0.2f, 0.36f, 0.12f, 0.3f), new Vector2(-335f, -12f), new Vector2(210f, 210f));
        shadow.raycastTarget = false;

        helicopterRoot = CreateRect("Heli Express Helicopter", page, new Vector2(-347f, 25f), new Vector2(380f, 380f));
        helicopterBaseY = 25f;

        // Igual que en el juego: toda la barra gira alrededor de la cabina.
        rotorRoot = CreateRect("Spinning Helicopter", helicopterRoot, Vector2.zero, new Vector2(364f, 78f));
        menuHelicopterBar = CreateImage("Helicopter Bar", rotorRoot, MenuHelicopterSprite(HelicopterSkins.SelectedIndex),
            Color.white, Vector2.zero, new Vector2(364f, 78f));
        menuHelicopterBar.preserveAspect = true;
        menuHelicopterBar.raycastTarget = false;

        // La placa del nombre abre el HANGAR para elegir otro aspecto.
        Button nameTag = CreateButton(page, "Helicopter Name Tag", HelicopterSkins.Selected.Name, ">",
            new Vector2(-347f, -186f), new Vector2(278f, 54f), Cream, OpenHangar);
        SetButtonFontSize(nameTag, 20f);
        helicopterNameLabel = ButtonLabel(nameTag);
    }

    // ------------------------------------------------------------------ hangar (aspectos del helicóptero)

    private void BuildHangarPage(RectTransform page)
    {
        BuildPageHeader(page, "HANGAR", "ELIGE EL ASPECTO DE TU HELICÓPTERO");
        CreatePanel("Hangar Panel", page, new Vector2(0f, 14f), new Vector2(930f, 398f), Cream, CreamLight);

        Image shadow = CreateImage("Hangar Helicopter Shadow", page, CreateCircleSprite(16),
            new Color(0.29f, 0.18f, 0.12f, 0.12f), new Vector2(0f, 70f), new Vector2(200f, 200f));
        shadow.raycastTarget = false;
        hangarRotor = CreateRect("Hangar Spinning Helicopter", page, new Vector2(0f, 78f), new Vector2(364f, 78f));
        hangarHelicopterBar = CreateImage("Hangar Helicopter Bar", hangarRotor,
            MenuHelicopterSprite(HelicopterSkins.SelectedIndex), Color.white, Vector2.zero, new Vector2(364f, 78f));
        hangarHelicopterBar.preserveAspect = true;
        hangarHelicopterBar.raycastTarget = false;

        Button previous = CreateButton(page, "Hangar Previous Button", "", "<", new Vector2(-355f, 78f),
            new Vector2(96f, 96f), Orange, () => ShowHangarSkin(hangarIndex - 1));
        CenterButtonIcon(previous);
        Button next = CreateButton(page, "Hangar Next Button", "", ">", new Vector2(355f, 78f),
            new Vector2(96f, 96f), Orange, () => ShowHangarSkin(hangarIndex + 1));
        CenterButtonIcon(next);

        hangarSkinName = CreateText("Hangar Skin Name", page, "", new Vector2(0f, -66f), new Vector2(600f, 50f),
            34f, Ink, TextAnchor.MiddleCenter, true);
        hangarSkinCounter = CreateText("Hangar Skin Counter", page, "", new Vector2(0f, -108f), new Vector2(300f, 30f),
            16f, Muted, TextAnchor.MiddleCenter, false);
        hangarEquippedLabel = CreateText("Hangar Equipped", page, "EQUIPADO", new Vector2(0f, -142f),
            new Vector2(300f, 30f), 16f, Green, TextAnchor.MiddleCenter, true);

        Button choose = CreateButton(page, "Hangar Choose Button", "ELEGIR", "+", new Vector2(-170f, -328f),
            new Vector2(300f, 62f), Green, ChooseHangarSkin);
        SetButtonFontSize(choose, 20f);
        Button back = CreateButton(page, "Hangar Back Button", "VOLVER", "<", new Vector2(170f, -328f),
            new Vector2(300f, 62f), Blue, () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 20f);

        ShowHangarSkin(HelicopterSkins.SelectedIndex);
    }

    private void OpenHangar()
    {
        ShowHangarSkin(HelicopterSkins.SelectedIndex);
        ShowPage(hangarPage, hangarPage.Find("Hangar Next Button")?.gameObject);
    }

    private void ShowHangarSkin(int index)
    {
        int count = HelicopterSkins.All.Length;
        hangarIndex = ((index % count) + count) % count;
        hangarHelicopterBar.sprite = MenuHelicopterSprite(hangarIndex);
        hangarSkinName.text = HelicopterSkins.All[hangarIndex].Name;
        hangarSkinCounter.text = (hangarIndex + 1) + " / " + count;
        hangarEquippedLabel.gameObject.SetActive(hangarIndex == HelicopterSkins.SelectedIndex);
    }

    private void ChooseHangarSkin()
    {
        HelicopterSkins.SelectedIndex = hangarIndex;
        menuHelicopterBar.sprite = MenuHelicopterSprite(hangarIndex);
        helicopterNameLabel.text = HelicopterSkins.All[hangarIndex].Name;
        hangarEquippedLabel.gameObject.SetActive(true);
        ShowToast("HELICÓPTERO " + HelicopterSkins.All[hangarIndex].Name + " EQUIPADO");
    }

    private Sprite MenuHelicopterSprite(int index)
    {
        if (!menuHelicopterSprites.TryGetValue(index, out Sprite sprite) || sprite == null)
        {
            sprite = HelicopterSkins.CreateMenuSprite(index);
            menuHelicopterSprites[index] = sprite;
        }
        return sprite;
    }

    private static Text ButtonLabel(Button button)
    {
        foreach (Text text in button.GetComponentsInChildren<Text>(true))
            if (text.name.StartsWith("Button Label"))
                return text;
        return null;
    }

    /// <summary>Botones solo con icono (flechas): el icono va centrado y sin etiqueta.</summary>
    private static void CenterButtonIcon(Button button)
    {
        foreach (Text text in button.GetComponentsInChildren<Text>(true))
        {
            if (text.name.StartsWith("Button Label"))
            {
                text.gameObject.SetActive(false);
                continue;
            }
            RectTransform rect = text.rectTransform;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(80f, 80f);
            text.fontSize = 40;
        }
    }

    private void BuildLevelPage(RectTransform page)
    {
        BuildPageHeader(page, "SELECCIONAR NIVEL", "UNA RUTA NUEVA TE ESPERA");
        CreatePanel("Level Card Backplate", page, new Vector2(0f, 12f), new Vector2(1030f, 386f),
            new Color32(255, 242, 214, 235), new Color32(255, 250, 236, 235));

        Button levelOne = CreateButton(page, "Level 1 Button", "NIVEL 01\nJUGAR", "1",
            new Vector2(-330f, 92f), new Vector2(286f, 138f), Green, LoadLevel01);
        SetButtonFontSize(levelOne, 23f);

        Button levelTwo = CreateButton(page, "Level 2 Button", "NIVEL 02\nJUGAR", "2",
            new Vector2(0f, 92f), new Vector2(286f, 138f), Green, () => LoadLevel("Level02"));
        SetButtonFontSize(levelTwo, 23f);

        Button levelThree = CreateButton(page, "Level 3 Button", "NIVEL 03\nJUGAR", "3",
            new Vector2(330f, 92f), new Vector2(286f, 138f), Green, () => LoadLevel("Level03"));
        SetButtonFontSize(levelThree, 23f);

        Button levelFour = CreateButton(page, "Level 4 Button", "NIVEL 04\nJUGAR", "4",
            new Vector2(-330f, -87f), new Vector2(286f, 138f), Green, () => LoadLevel("Level04"));
        SetButtonFontSize(levelFour, 23f);

        Button levelFive = CreateButton(page, "Level 5 Button", "NIVEL 05\nJUGAR", "5",
            new Vector2(0f, -87f), new Vector2(286f, 138f), Green, () => LoadLevel("Level05"));
        SetButtonFontSize(levelFive, 23f);
        Button levelSix = CreateButton(page, "Level 6 Button", "NIVEL 06\nJUGAR", "6",
            new Vector2(330f, -87f), new Vector2(286f, 138f), Red, () => LoadLevel("Level06"));
        SetButtonFontSize(levelSix, 23f);

        Button back = CreateButton(page, "Levels Back Button", "VOLVER", "<", new Vector2(0f, -329f),
            new Vector2(260f, 62f), Blue, () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 20f);
        EventSystem.current?.SetSelectedGameObject(levelOne.gameObject);
    }

    private void CreateLockedLevel(RectTransform page, int level, Vector2 position)
    {
        Button locked = CreateButton(page, "Locked Level " + level, "NIVEL " + level.ToString("00") + "\nBLOQUEADO", "-",
            position, new Vector2(286f, 138f), Locked, null);
        locked.interactable = false;
        SetButtonFontSize(locked, 19f);
        foreach (Text label in locked.GetComponentsInChildren<Text>())
        {
            label.color = Muted;
            if (label.text == "-")
                label.text = string.Empty; // el candado ocupa el sitio del icono
        }

        Image padlock = CreateImage("Padlock", locked.transform, CreatePadlockSprite(), Color.white,
            new Vector2(-286f * 0.39f, 0f), new Vector2(34f, 42f));
        padlock.preserveAspect = true;
    }

    private void BuildOptionsPage(RectTransform page)
    {
        BuildPageHeader(page, "OPCIONES", "AJUSTA EL SONIDO A TU GUSTO");
        CreatePanel("Options Panel", page, new Vector2(0f, 14f), new Vector2(930f, 398f), Cream, CreamLight);

        CreateText("Music Volume Label", page, "VOLUMEN DE MÚSICA", new Vector2(-250f, 99f),
            new Vector2(410f, 44f), 22f, Ink, TextAnchor.MiddleCenter, true);
        Slider musicSlider = CreateVolumeSlider(page, "Music Volume Slider", new Vector2(142f, 97f),
            musicVolume, SetMusicVolume, out Text musicValue);
        musicValue.text = Percent(musicVolume);

        CreateText("Sfx Volume Label", page, "EFECTOS DE SONIDO", new Vector2(-250f, -39f),
            new Vector2(410f, 44f), 22f, Ink, TextAnchor.MiddleCenter, true);
        Slider sfxSlider = CreateVolumeSlider(page, "Sfx Volume Slider", new Vector2(142f, -41f),
            sfxVolume, SetSfxVolume, out Text sfxValue);
        sfxValue.text = Percent(sfxVolume);

        musicSlider.onValueChanged.AddListener(value => musicValue.text = Percent(value));
        sfxSlider.onValueChanged.AddListener(value => sfxValue.text = Percent(value));

        CreateText("Options Hint", page, "LOS CAMBIOS SE GUARDAN AUTOMÁTICAMENTE", new Vector2(0f, -146f),
            new Vector2(680f, 32f), 15f, Muted, TextAnchor.MiddleCenter, false);
        Button back = CreateButton(page, "Options Back Button", "VOLVER AL MENÚ", "<", new Vector2(0f, -328f),
            new Vector2(316f, 62f), Blue, () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 19f);
        EventSystem.current?.SetSelectedGameObject(musicSlider.gameObject);
    }

    private void BuildCreditsPage(RectTransform page)
    {
        BuildPageHeader(page, "CRÉDITOS", "HECHO CON CARIÑO Y MUCHAS ASPAS");
        CreatePanel("Credits Panel", page, new Vector2(0f, 9f), new Vector2(980f, 430f), Cream, CreamLight);

        CreateText("Project Credits Title", page, "HELI EXPRESS · JUEGO 2D", new Vector2(0f, 148f),
            new Vector2(830f, 42f), 25f, Orange, TextAnchor.MiddleCenter, true);
        CreateText("Santiago Credit", page, "SANTIAGO", new Vector2(-275f, 62f), new Vector2(340f, 38f),
            23f, Ink, TextAnchor.MiddleCenter, true);
        CreateText("Santiago Role", page, "DISEÑO DEL LABERINTO Y META", new Vector2(-275f, 20f),
            new Vector2(430f, 36f), 15f, Muted, TextAnchor.MiddleCenter, false);
        CreateText("Leonardo Credit", page, "LEONARDO", new Vector2(275f, 62f), new Vector2(340f, 38f),
            23f, Ink, TextAnchor.MiddleCenter, true);
        CreateText("Leonardo Role", page, "HELICÓPTERO, MOVIMIENTO Y COLISIONES", new Vector2(275f, 20f),
            new Vector2(480f, 36f), 14f, Muted, TextAnchor.MiddleCenter, false);

        CreateText("Project Info", page, "UNITY 6 · UNIVERSAL 2D\nPROYECTO UNIVERSITARIO", new Vector2(0f, -76f),
            new Vector2(740f, 82f), 18f, Ink, TextAnchor.MiddleCenter, true);
        CreateText("Original Art Note", page, "INSPIRADO EN LOS JUEGOS DE LABERINTOS GIRATORIOS", new Vector2(0f, -147f),
            new Vector2(760f, 32f), 14f, Muted, TextAnchor.MiddleCenter, false);

        Button back = CreateButton(page, "Credits Back Button", "VOLVER AL MENÚ", "<", new Vector2(0f, -329f),
            new Vector2(316f, 62f), Blue, () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 19f);
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    private void BuildPageHeader(RectTransform page, string title, string subtitle)
    {
        CreatePanel(title + " Header Panel", page, new Vector2(0f, 304f), new Vector2(790f, 116f), Cream, CreamLight);
        CreateText(title + " Header", page, title, new Vector2(0f, 322f), new Vector2(760f, 56f),
            34f, Ink, TextAnchor.MiddleCenter, true);
        CreateText(title + " Subtitle", page, subtitle, new Vector2(0f, 276f), new Vector2(760f, 34f),
            15f, Muted, TextAnchor.MiddleCenter, false);
    }

    private Slider CreateVolumeSlider(RectTransform parent, string name, Vector2 position, float value,
        Action<float> onChanged, out Text valueText)
    {
        RectTransform sliderRoot = CreateRect(name, parent, position, new Vector2(438f, 44f));
        Image track = sliderRoot.gameObject.AddComponent<Image>();
        track.sprite = CreatePanelSprite(CreamLight, CreamLight);
        track.type = Image.Type.Sliced;
        track.raycastTarget = true;

        RectTransform fillArea = CreateRect("Fill Area", sliderRoot, Vector2.zero, new Vector2(398f, 20f));
        fillArea.anchorMin = new Vector2(0f, 0.5f);
        fillArea.anchorMax = new Vector2(1f, 0.5f);
        fillArea.offsetMin = new Vector2(14f, -10f);
        fillArea.offsetMax = new Vector2(-14f, 10f);
        RectTransform fillRect = CreateRect("Fill", fillArea, Vector2.zero, Vector2.zero);
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        Image fill = fillRect.gameObject.AddComponent<Image>();
        fill.color = Green;
        fill.raycastTarget = false;

        RectTransform handleRect = CreateRect("Handle", sliderRoot, Vector2.zero, new Vector2(34f, 38f));
        Image handle = handleRect.gameObject.AddComponent<Image>();
        handle.sprite = CreatePanelSprite(Orange, Color32.Lerp(Orange, CreamLight, 0.3f));
        handle.type = Image.Type.Sliced;

        Slider slider = sliderRoot.gameObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.direction = Slider.Direction.LeftToRight;
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle;
        slider.value = Mathf.Clamp01(value);
        slider.onValueChanged.AddListener(valueChanged => onChanged(valueChanged));

        GameObject valueObject = CreateTextObject(name + " Value", parent, new Vector2(390f, position.y),
            new Vector2(96f, 42f), 19f, Ink, TextAnchor.MiddleCenter, true);
        valueText = valueObject.GetComponent<Text>();
        valueText.text = Percent(value);
        return slider;
    }

    private void BuildToast()
    {
        toastRoot = CreateRect("Menu Toast", canvas.transform, new Vector2(0f, -352f), new Vector2(610f, 52f));
        Image image = toastRoot.gameObject.AddComponent<Image>();
        image.sprite = CreatePanelSprite(Cream, CreamLight);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        toastGroup = toastRoot.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.interactable = false;
        toastGroup.blocksRaycasts = false;
        toastText = CreateText("Toast Text", toastRoot, string.Empty, Vector2.zero, new Vector2(580f, 42f),
            15f, Ink, TextAnchor.MiddleCenter, true);
        toastRoot.gameObject.SetActive(false);
    }

    private void BuildAudio()
    {
        musicSource = gameObject.AddComponent<AudioSource>();
        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
        musicSource.volume = musicVolume;
        musicSource.clip = CreateChiptuneClip();

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;
        sfxSource.loop = false;
        sfxSource.spatialBlend = 0f;
        sfxSource.volume = sfxVolume;
        hoverClip = CreateToneClip("Menu Hover", 660f, 880f, 0.055f, 0.045f);
        clickClip = CreateToneClip("Menu Confirm", 520f, 980f, 0.1f, 0.07f);

        if (musicSource.clip != null && musicVolume > 0.001f)
            musicSource.Play();
    }

    private void LoadLevel(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            ShowToast(sceneName.ToUpperInvariant() + " NO ESTÁ EN LAS ESCENAS DE COMPILACIÓN");
            return;
        }
        SceneManager.LoadScene(sceneName);
    }

    private void LoadLevel01()
    {
        if (!Application.CanStreamedLevelBeLoaded(firstLevelScene))
        {
            ShowToast("LEVEL 1 NO ESTÁ EN LAS ESCENAS DE COMPILACIÓN");
            return;
        }
        SceneManager.LoadScene(firstLevelScene);
    }

    private void ExitGame()
    {
#if UNITY_EDITOR
        ShowToast("SALIR SE ACTIVA EN UNA COMPILACIÓN DEL JUEGO");
#else
        Application.Quit();
#endif
    }

    private void SetMusicVolume(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        if (musicSource != null)
        {
            musicSource.volume = musicVolume;
            if (musicVolume > 0.001f && !musicSource.isPlaying)
                musicSource.Play();
            else if (musicVolume <= 0.001f && musicSource.isPlaying)
                musicSource.Pause();
        }
        PlayerPrefs.SetFloat(MusicVolumeKey, musicVolume);
    }

    private void SetSfxVolume(float value)
    {
        sfxVolume = Mathf.Clamp01(value);
        if (sfxSource != null)
            sfxSource.volume = sfxVolume;
        PlayerPrefs.SetFloat(SfxVolumeKey, sfxVolume);
    }

    private void PlaySfx(bool hover)
    {
        if (sfxSource == null || sfxVolume <= 0.001f)
            return;
        AudioClip clip = hover ? hoverClip : clickClip;
        if (clip != null)
            sfxSource.PlayOneShot(clip);
    }

    private void ShowToast(string message)
    {
        if (toastRoot == null)
            return;
        if (toastRoutine != null)
            StopCoroutine(toastRoutine);
        toastText.text = message;
        toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        toastRoot.gameObject.SetActive(true);
        float elapsed = 0f;
        const float duration = 2.4f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float inAmount = Mathf.Clamp01(elapsed / 0.18f);
            float outAmount = Mathf.Clamp01((duration - elapsed) / 0.24f);
            toastGroup.alpha = Mathf.Min(inAmount, outAmount);
            toastRoot.localScale = Vector3.one * Mathf.Lerp(0.94f, 1f, inAmount);
            yield return null;
        }
        toastGroup.alpha = 0f;
        toastRoot.gameObject.SetActive(false);
        toastRoutine = null;
    }

    private void ShowPage(RectTransform next, GameObject selected)
    {
        if (next == null || activePage == next)
        {
            if (selected != null)
                EventSystem.current?.SetSelectedGameObject(selected);
            return;
        }
        if (pageTransition != null)
            StopCoroutine(pageTransition);
        pageTransition = StartCoroutine(PageTransition(next, selected));
    }

    private IEnumerator PageTransition(RectTransform next, GameObject selected)
    {
        RectTransform previous = activePage;
        CanvasGroup previousGroup = previous != null ? previous.GetComponent<CanvasGroup>() : null;
        CanvasGroup nextGroup = next.GetComponent<CanvasGroup>();
        next.gameObject.SetActive(true);
        nextGroup.alpha = 0f;
        nextGroup.interactable = false;
        nextGroup.blocksRaycasts = false;
        next.localScale = Vector3.one * 0.975f;

        if (previousGroup != null)
        {
            previousGroup.interactable = false;
            previousGroup.blocksRaycasts = false;
        }

        float elapsed = 0f;
        const float duration = 0.2f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            nextGroup.alpha = t;
            next.localScale = Vector3.Lerp(Vector3.one * 0.975f, Vector3.one, t);
            if (previousGroup != null)
                previousGroup.alpha = 1f - t;
            yield return null;
        }

        if (previous != null)
        {
            previousGroup.alpha = 1f;
            previous.gameObject.SetActive(false);
        }
        nextGroup.alpha = 1f;
        nextGroup.interactable = true;
        nextGroup.blocksRaycasts = true;
        activePage = next;
        if (selected != null)
            EventSystem.current?.SetSelectedGameObject(selected);
        pageTransition = null;
    }

    private GameObject FirstSelectable(RectTransform page)
    {
        Button button = page.GetComponentInChildren<Button>(true);
        return button != null && button.interactable ? button.gameObject : null;
    }

    private void AnimateHelicopter()
    {
        if (helicopterRoot == null)
            return;
        float time = Time.unscaledTime;
        Vector2 position = helicopterRoot.anchoredPosition;
        position.y = helicopterBaseY + Mathf.Sin(time * 1.75f) * 9f;
        helicopterRoot.anchoredPosition = position;
        if (rotorRoot != null)
            rotorRoot.Rotate(0f, 0f, -60f * Time.unscaledDeltaTime);
        if (hangarRotor != null && activePage == hangarPage)
            hangarRotor.Rotate(0f, 0f, -60f * Time.unscaledDeltaTime);
    }

    private void AnimateDecorations()
    {
        float time = Time.unscaledTime;
        foreach (FloatingDecor decor in floatingDecorations)
        {
            if (decor.rect == null)
                continue;
            float x = decor.basePosition.x + Mathf.Sin(time * decor.speed + decor.phase) * decor.drift;
            float y = decor.basePosition.y + Mathf.Sin(time * decor.speed * 0.72f + decor.phase) * 5f;
            if (decor.wrap)
            {
                float wrapWidth = ReferenceWidth * 0.5f + 60f;
                x = Mathf.Repeat(x + wrapWidth, wrapWidth * 2f) - wrapWidth;
            }
            decor.rect.anchoredPosition = new Vector2(x, y);
        }
    }

    private void AnimateButtons()
    {
        Vector2 pointer = Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-10000f, -10000f);
        foreach (ButtonVisual visual in buttonVisuals)
        {
            if (visual.button == null || !visual.button.gameObject.activeInHierarchy)
                continue;

            bool hovered = RectTransformUtility.RectangleContainsScreenPoint(
                visual.button.transform as RectTransform, pointer, null);
            bool selected = EventSystem.current != null &&
                EventSystem.current.currentSelectedGameObject == visual.button.gameObject;
            bool hot = visual.button.interactable && (hovered || selected);

            float targetScale = hot ? 1.045f : 1f;
            Vector3 target = visual.baseScale * targetScale;
            visual.button.transform.localScale = Vector3.Lerp(
                visual.button.transform.localScale,
                target,
                1f - Mathf.Exp(-13f * Time.unscaledDeltaTime));
            Color hoverColor = new Color(1.06f, 1.04f, 0.97f, 1f);
            visual.image.color = Color.Lerp(visual.baseColor, hoverColor, hot ? 0.3f : 0f);

            if (hot && !visual.wasHot)
                PlaySfx(true);
            visual.wasHot = hot;
        }
    }

    private RectTransform CreatePage(string name)
    {
        RectTransform page = CreateRect(name, canvas.transform, Vector2.zero, Vector2.zero);
        Stretch(page);
        CanvasGroup group = page.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;
        group.interactable = true;
        group.blocksRaycasts = true;
        return page;
    }

    private Button CreateButton(RectTransform parent, string name, string label, string icon,
        Vector2 position, Vector2 size, Color32 fillColor, Action action)
    {
        RectTransform root = CreateRect(name, parent, position, size);
        Image background = root.gameObject.AddComponent<Image>();
        background.sprite = CreatePanelSprite(fillColor, Color32.Lerp(fillColor, CreamLight, 0.3f));
        background.type = Image.Type.Sliced;

        Button button = root.gameObject.AddComponent<Button>();
        button.targetGraphic = background;
        button.transition = Selectable.Transition.None;
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.Automatic;
        button.navigation = navigation;
        if (action != null)
            button.onClick.AddListener(() =>
            {
                PlaySfx(false);
                action.Invoke();
            });

        CreateText("Button Icon " + icon, root, icon, new Vector2(-size.x * 0.39f, 0f),
            new Vector2(46f, size.y - 10f), 27f, Ink, TextAnchor.MiddleCenter, true);
        Text text = CreateText("Button Label " + label, root, label, new Vector2(17f, 0f),
            new Vector2(size.x - 100f, size.y - 10f), 22f, Ink,
            TextAnchor.MiddleCenter, true);
        text.resizeTextForBestFit = true;
        text.resizeTextMinSize = 14;
        text.resizeTextMaxSize = 24;

        buttonVisuals.Add(new ButtonVisual
        {
            button = button,
            image = background,
            baseScale = Vector3.one,
            baseColor = Color.white,
            wasHot = false
        });
        return button;
    }

    private void SetButtonFontSize(Button button, float size)
    {
        if (button == null)
            return;
        Text[] texts = button.GetComponentsInChildren<Text>(true);
        foreach (Text text in texts)
        {
            text.resizeTextForBestFit = false;
            text.fontSize = Mathf.RoundToInt(size);
        }
    }

    private void CreatePanel(string name, RectTransform parent, Vector2 position, Vector2 size,
        Color32 fill, Color32 highlight)
    {
        Image image = CreateImage(name, parent, CreatePanelSprite(fill, highlight), Color.white, position, size);
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
    }

    private Text CreateText(string name, Transform parent, string value, Vector2 position,
        Vector2 size, float fontSize, Color color, TextAnchor alignment, bool shadow)
    {
        GameObject textObject = CreateTextObject(name, parent, position, size, fontSize, color, alignment, shadow);
        Text text = textObject.GetComponent<Text>();
        text.text = value;
        return text;
    }

    private GameObject CreateTextObject(string name, Transform parent, Vector2 position, Vector2 size,
        float fontSize, Color color, TextAnchor alignment, bool shadow)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Text text = go.GetComponent<Text>();
        text.font = pixelFont;
        text.fontSize = Mathf.RoundToInt(fontSize);
        text.fontStyle = FontStyle.Normal;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        // Los textos claros llevan contorno oscuro, como los carteles del nivel.
        // Los textos oscuros ya contrastan sobre los paneles crema y no lo necesitan.
        if (shadow && color.grayscale > 0.55f)
        {
            Outline component = go.AddComponent<Outline>();
            component.effectColor = Ink;
            component.effectDistance = new Vector2(2.5f, -2.5f);
            component.useGraphicAlpha = true;
        }
        return go;
    }

    private RectTransform CreateRect(string name, Transform parent, Vector2 position, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private Image CreateImage(string name, Transform parent, Sprite sprite, Color color,
        Vector2 position, Vector2 size, bool stretch = false)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        if (stretch)
            Stretch(rect);
        else
        {
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void CreateCloud(string name, Vector2 position, float scale, Sprite circle, float alpha)
    {
        RectTransform cloud = CreateRect(name, canvas.transform, position, new Vector2(156f, 66f) * scale);
        // Nubes vistas desde arriba: manchas crema translúcidas que pasan sobre el jardín.
        Color color = new Color(1f, 0.98f, 0.92f, alpha * 0.55f);
        CreateImage("Cloud Base", cloud, circle, color, new Vector2(0f, -7f), new Vector2(100f, 33f) * scale);
        CreateImage("Cloud Puff A", cloud, circle, color, new Vector2(-34f, 3f), new Vector2(52f, 43f) * scale);
        CreateImage("Cloud Puff B", cloud, circle, color, new Vector2(6f, 15f), new Vector2(65f, 58f) * scale);
        CreateImage("Cloud Puff C", cloud, circle, color, new Vector2(43f, 2f), new Vector2(56f, 42f) * scale);
        floatingDecorations.Add(new FloatingDecor
        {
            rect = cloud,
            basePosition = position,
            speed = 0.18f + scale * 0.07f,
            drift = 18f + scale * 8f,
            phase = UnityEngine.Random.Range(0f, 6f),
            wrap = false
        });
    }

    private void CreateSparkle(Vector2 position, float speed)
    {
        Image image = CreateImage("Sparkle", canvas.transform, CreateStarSprite(),
            new Color32(255, 250, 225, 220), position, new Vector2(26f, 26f));
        floatingDecorations.Add(new FloatingDecor
        {
            rect = image.rectTransform,
            basePosition = position,
            speed = speed,
            drift = 4f,
            phase = UnityEngine.Random.Range(0f, 6f),
            wrap = false
        });
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    /// <summary>
    /// Jardín visto desde arriba, como el nivel: setos verdes con textura de hojas, un camino
    /// crema con baldosas y contorno oscuro que cruza la pantalla, y flores por los setos.
    /// </summary>
    private Sprite CreateGardenBackground()
    {
        const int width = 960;
        const int height = 540;
        const float pathHalfWidth = 46f;
        const float outlineWidth = 6f;
        Color32 hedge = new Color32(118, 196, 74, 255);
        Color32 hedgeDark = new Color32(92, 166, 58, 255);
        Color32 hedgeLight = new Color32(160, 222, 110, 255);
        Color32 tile = new Color32(214, 236, 140, 255);

        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float pathDistance = PathDistance(px, py, height) - pathHalfWidth;

            Color32 color;
            if (pathDistance < 0f)
            {
                // Camino: suelo crema con baldosas verde claro redondeadas.
                float cellX = Mathf.Repeat(px, 40f) - 20f, cellY = Mathf.Repeat(py, 40f) - 20f;
                float tileDistance = RoundedRectDistance(cellX, cellY, 16f, 16f, 6f);
                color = Color32.Lerp(tile, Cream, Mathf.Clamp01(tileDistance + 0.5f));
            }
            else
            {
                color = HedgeTexture(px, py, hedge, hedgeDark, hedgeLight);
            }

            // Contorno oscuro centrado en el borde del camino.
            float edge = Mathf.Abs(pathDistance) - outlineWidth * 0.5f;
            color = Color32.Lerp(Ink, color, Mathf.Clamp01(edge + 0.5f));
            pixels[y * width + x] = color;
        }

        System.Random random = new System.Random(7);
        Color32[] petals =
        {
            new Color32(255, 255, 255, 255), new Color32(255, 150, 190, 255),
            new Color32(120, 170, 255, 255), new Color32(255, 160, 70, 255)
        };
        for (int i = 0, placed = 0; i < 400 && placed < 46; i++)
        {
            float fx = (float)random.NextDouble() * width;
            float fy = (float)random.NextDouble() * height;
            if (PathDistance(fx, fy, height) < pathHalfWidth + 22f)
                continue;
            DrawCartoonFlower(pixels, width, height, fx, fy, 9f, petals[random.Next(petals.Length)]);
            placed++;
        }

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Hedge Garden";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Distancia aproximada al eje del camino, que serpentea de izquierda a derecha.</summary>
    private static float PathDistance(float x, float y, int height)
    {
        float centerY = height * 0.27f + Mathf.Sin(x * 0.0105f + 0.6f) * 62f + Mathf.Sin(x * 0.023f) * 18f;
        float slope = Mathf.Cos(x * 0.0105f + 0.6f) * 62f * 0.0105f + Mathf.Cos(x * 0.023f) * 18f * 0.023f;
        return Mathf.Abs(y - centerY) / Mathf.Sqrt(1f + slope * slope);
    }

    /// <summary>Seto con manchas de hojas: zonas oscuras y brillos claros repartidos en una rejilla.</summary>
    private static Color32 HedgeTexture(float x, float y, Color32 hedge, Color32 dark, Color32 light)
    {
        const float cell = 26f;
        int cx = Mathf.FloorToInt(x / cell), cy = Mathf.FloorToInt(y / cell);
        float best = float.MaxValue;
        float bestHash = 0f;
        for (int oy = -1; oy <= 1; oy++)
        for (int ox = -1; ox <= 1; ox++)
        {
            float hash = Hash(cx + ox, cy + oy);
            float centerX = (cx + ox + 0.2f + hash * 0.6f) * cell;
            float centerY = (cy + oy + 0.2f + Hash(cy + oy, cx + ox) * 0.6f) * cell;
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(centerX, centerY));
            if (d < best)
            {
                best = d;
                bestHash = hash;
            }
        }

        // Cada hoja: sombra abajo y brillo arriba, con bordes suaves.
        if (best < 9f)
        {
            float t = Mathf.Clamp01(9f - best);
            return Color32.Lerp(hedge, bestHash > 0.5f ? light : dark, t * 0.8f);
        }
        return hedge;
    }

    private static float Hash(int a, int b)
    {
        unchecked
        {
            int h = a * 374761393 + b * 668265263;
            h = (h ^ (h >> 13)) * 1274126177;
            return ((h ^ (h >> 16)) & 0xFFFF) / 65535f;
        }
    }

    /// <summary>Flor de cinco pétalos con contorno oscuro y centro amarillo.</summary>
    private static void DrawCartoonFlower(Color32[] pixels, int width, int height, float cx, float cy, float radius, Color32 petal)
    {
        Color32 center = new Color32(255, 201, 74, 255);
        int extent = Mathf.CeilToInt(radius * 2.2f);
        for (int y = Mathf.FloorToInt(cy) - extent; y <= cy + extent; y++)
        for (int x = Mathf.FloorToInt(cx) - extent; x <= cx + extent; x++)
        {
            if (x < 0 || x >= width || y < 0 || y >= height)
                continue;

            float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            float angle = Mathf.Atan2(dy, dx);
            float petalRadius = radius * (1.25f + 0.55f * Mathf.Cos(angle * 5f));
            float edge = petalRadius - distance;
            if (edge <= -0.5f)
                continue;

            float outline = 2.5f;
            Color32 fillColor = distance < radius * 0.5f ? center : petal;
            Color32 color = edge < outline ? Ink : fillColor;
            if (distance < radius * 0.5f + outline && distance > radius * 0.5f)
                color = Ink;
            int index = y * width + x;
            pixels[index] = Color32.Lerp(pixels[index], color, Mathf.Clamp01(edge + 0.5f));
        }
    }

    /// <summary>El helicóptero del juego visto desde arriba: barra azul, puntas rojas y cabina amarilla.</summary>
    private Sprite CreateCircleSprite(int size)
    {
        // Círculo suave (sin dientes de pixel art); se dibuja a 4x para que escale bien.
        size *= 4;
        Color32[] pixels = new Color32[size * size];
        float radius = size * 0.5f - 1f;
        float center = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + 0.5f - center;
            float dy = y + 0.5f - center;
            float alpha = Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Soft Circle";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    /// <summary>Candado con contorno oscuro para los niveles bloqueados.</summary>
    private Sprite CreatePadlockSprite()
    {
        const int width = 68;
        const int height = 84;
        Color32 body = new Color32(255, 201, 74, 255);
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float px = x + 0.5f - width / 2f, py = y + 0.5f;
            // Cuerpo: rectángulo redondeado abajo. Arco: anillo en la mitad superior.
            float box = RoundedRectDistance(px, py - 26f, 30f, 24f, 8f);
            float ring = Mathf.Abs(new Vector2(px, Mathf.Max(py - 54f, 0f)).magnitude - 19f) - 6f;
            if (py < 46f)
                ring = Mathf.Max(ring, 1f);
            float distance = Mathf.Min(box, ring);
            if (distance > 0.5f)
                continue;

            Color32 color = box < -5f ? body : Ink;
            float keyhole = new Vector2(px, py - 30f).magnitude - 5f;
            if (box < -5f && (keyhole < 0f || (Mathf.Abs(px) < 2.5f && py > 16f && py < 30f)))
                color = Ink;
            color.a = (byte)(Mathf.Clamp01(0.5f - distance) * 255f);
            pixels[y * width + x] = color;
        }
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Padlock";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreateStarSprite()
    {
        // Destello de cuatro puntas suave.
        const int size = 48;
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Abs(x + 0.5f - half) / half;
            float dy = Mathf.Abs(y + 0.5f - half) / half;
            float shape = Mathf.Sqrt(dx) + Mathf.Sqrt(dy);
            float alpha = Mathf.Clamp01((1f - shape) * 6f);
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
        }
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Soft Sparkle";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreatePanelSprite(Color32 fill, Color32 highlight)
    {
        // Rectángulo redondeado con contorno oscuro y una franja superior más clara.
        const int size = 48;
        const float radius = 16f;
        const float outlineWidth = 5f;
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float distance = RoundedRectDistance(x + 0.5f - half, y + 0.5f - half, half, half, radius);
            float alpha = Mathf.Clamp01(0.5f - distance);
            float inner = Mathf.Clamp01(-distance - outlineWidth + 0.5f);
            Color32 body = y >= size * 0.62f ? highlight : fill;
            Color32 color = Color32.Lerp(Ink, body, inner);
            // El contorno siempre es opaco; el relleno conserva su transparencia.
            color.a = (byte)(alpha * Mathf.Lerp(255f, body.a, inner));
            pixels[y * size + x] = color;
        }
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Rounded UI Panel";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(20f, 20f, 20f, 20f));
    }

    /// <summary>Distancia con signo a un rectángulo redondeado centrado (negativa dentro).</summary>
    private static float RoundedRectDistance(float x, float y, float halfWidth, float halfHeight, float radius)
    {
        float qx = Mathf.Abs(x) - (halfWidth - radius);
        float qy = Mathf.Abs(y) - (halfHeight - radius);
        return new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    private AudioClip CreateChiptuneClip()
    {
        const int sampleRate = 22050;
        const float stepSeconds = 0.268f;
        int[] notes = { 72, 76, 79, 84, 79, 76, 74, 77, 81, 86, 81, 77, 72, 76, 79, 83,
                        84, 79, 76, 72, 74, 77, 81, 86, 83, 79, 76, 74, 72, 76, 79, 84 };
        int stepSamples = Mathf.RoundToInt(sampleRate * stepSeconds);
        int sampleCount = stepSamples * notes.Length;
        float[] samples = new float[sampleCount];
        float[] frequencies = new float[notes.Length];
        for (int i = 0; i < notes.Length; i++)
            frequencies[i] = 440f * Mathf.Pow(2f, (notes[i] - 69) / 12f);

        for (int i = 0; i < sampleCount; i++)
        {
            int step = i / stepSamples;
            float localTime = (i % stepSamples) / (float)sampleRate;
            float t = i / (float)sampleRate;
            float envelope = Mathf.Clamp01(localTime / 0.012f) * Mathf.Clamp01((stepSeconds - localTime) / 0.038f);
            float lead = Mathf.Sin(2f * Mathf.PI * frequencies[step] * t) > 0f ? 0.052f : -0.052f;
            float bass = Mathf.Sin(2f * Mathf.PI * frequencies[(step / 4 * 4) % notes.Length] * 0.25f * t) * 0.035f;
            float pluck = Mathf.Sin(2f * Mathf.PI * frequencies[(step + 7) % notes.Length] * 2f * t) * 0.012f;
            samples[i] = (lead + bass + pluck) * envelope;
        }

        AudioClip clip = AudioClip.Create("Original Menu Chiptune", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private AudioClip CreateToneClip(string name, float startFrequency, float endFrequency, float duration, float amplitude)
    {
        const int sampleRate = 22050;
        int sampleCount = Mathf.Max(1, Mathf.RoundToInt(sampleRate * duration));
        float[] samples = new float[sampleCount];
        float phase = 0f;
        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            float p = t / duration;
            float frequency = Mathf.Lerp(startFrequency, endFrequency, p);
            phase += 2f * Mathf.PI * frequency / sampleRate;
            float envelope = Mathf.Clamp01(t / 0.008f) * Mathf.Clamp01((duration - t) / 0.025f);
            samples[i] = Mathf.Sin(phase) * amplitude * envelope;
        }
        AudioClip clip = AudioClip.Create(name, sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }

    private static string Percent(float value)
    {
        return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f).ToString("00") + "%";
    }
}
