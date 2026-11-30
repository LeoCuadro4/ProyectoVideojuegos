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
/// Builds and controls Kururin Paradise's original pixel-art menu.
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

    private readonly List<ButtonVisual> buttonVisuals = new List<ButtonVisual>();
    private readonly List<FloatingDecor> floatingDecorations = new List<FloatingDecor>();

    private Canvas canvas;
    private RectTransform helicopterRoot;
    private RectTransform rotorRoot;
    private RectTransform mainPage;
    private RectTransform levelPage;
    private RectTransform optionsPage;
    private RectTransform creditsPage;
    private RectTransform activePage;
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
        Sprite backgroundSprite = CreatePixelLandscape();
        Image background = CreateImage(
            "Pixel Paradise",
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

        BuildMainPage(mainPage);
        BuildLevelPage(levelPage);
        BuildOptionsPage(optionsPage);
        BuildCreditsPage(creditsPage);

        mainPage.gameObject.SetActive(true);
        levelPage.gameObject.SetActive(false);
        optionsPage.gameObject.SetActive(false);
        creditsPage.gameObject.SetActive(false);
        activePage = mainPage;
        CanvasGroup mainGroup = mainPage.GetComponent<CanvasGroup>();
        mainGroup.alpha = 1f;
        mainGroup.interactable = true;
        mainGroup.blocksRaycasts = true;
    }

    private void BuildMainPage(RectTransform page)
    {
        CreatePanel("Title Banner", page, new Vector2(0f, 323f), new Vector2(805f, 142f),
            new Color32(248, 226, 157, 255), new Color32(255, 246, 205, 255));

        CreateText("Title Shadow Kururin", page, "KURURIN", new Vector2(4f, 353f), new Vector2(790f, 76f),
            70f, new Color32(20, 71, 94, 255), TextAnchor.MiddleCenter, true);
        CreateText("Title Kururin", page, "KURURIN", new Vector2(0f, 359f), new Vector2(790f, 76f),
            70f, new Color32(255, 250, 220, 255), TextAnchor.MiddleCenter, true);
        CreateText("Title Shadow Paradise", page, "PARADISE", new Vector2(4f, 309f), new Vector2(790f, 48f),
            38f, new Color32(20, 71, 94, 255), TextAnchor.MiddleCenter, true);
        CreateText("Title Paradise", page, "PARADISE", new Vector2(0f, 315f), new Vector2(790f, 48f),
            38f, new Color32(238, 112, 75, 255), TextAnchor.MiddleCenter, true);

        CreatePanel("Arcade Badge", page, new Vector2(602f, 391f), new Vector2(224f, 46f),
            new Color32(25, 106, 119, 255), new Color32(104, 196, 163, 255));
        CreateText("Arcade Badge Text", page, "2D ARCADE", new Vector2(602f, 391f), new Vector2(215f, 36f),
            20f, new Color32(255, 244, 189, 255), TextAnchor.MiddleCenter, true);

        BuildHelicopter(page);

        CreatePanel("Main Button Backplate", page, new Vector2(347f, -22f), new Vector2(462f, 505f),
            new Color32(24, 75, 92, 224), new Color32(78, 158, 151, 255));

        Button play = CreateButton(page, "Play Button", "JUGAR", ">", new Vector2(347f, 151f),
            new Vector2(408f, 70f), new Color32(54, 153, 122, 255), LoadLevel01);
        CreateButton(page, "Select Level Button", "SELECCIONAR NIVEL", "1", new Vector2(347f, 63f),
            new Vector2(408f, 70f), new Color32(206, 157, 61, 255), () => ShowPage(levelPage, FirstSelectable(levelPage)));
        CreateButton(page, "Options Button", "OPCIONES", "+", new Vector2(347f, -25f),
            new Vector2(408f, 70f), new Color32(65, 135, 163, 255), () => ShowPage(optionsPage, FirstSelectable(optionsPage)));
        CreateButton(page, "Credits Button", "CRÉDITOS", "*", new Vector2(347f, -113f),
            new Vector2(408f, 70f), new Color32(126, 108, 161, 255), () => ShowPage(creditsPage, FirstSelectable(creditsPage)));
        CreateButton(page, "Exit Button", "SALIR", "X", new Vector2(347f, -201f),
            new Vector2(408f, 70f), new Color32(197, 94, 77, 255), ExitGame);

        CreateText("Main Tagline", page, "VUELA, GIRA Y LLEGA A LA META", new Vector2(-356f, -376f),
            new Vector2(620f, 38f), 18f, new Color32(252, 246, 200, 255), TextAnchor.MiddleCenter, true);
        CreateText("Main Footer", page, "UN PEQUEÑO VIAJE DE GRANDES VUELOS", new Vector2(0f, -420f),
            new Vector2(680f, 30f), 14f, new Color32(24, 80, 71, 255), TextAnchor.MiddleCenter, false);

        EventSystem.current?.SetSelectedGameObject(play.gameObject);
    }

    private void BuildHelicopter(RectTransform page)
    {
        Image shadow = CreateImage("Helicopter Ground Shadow", page, CreateCircleSprite(16),
            new Color(0.08f, 0.28f, 0.24f, 0.28f), new Vector2(-349f, -144f), new Vector2(244f, 40f));
        shadow.raycastTarget = false;

        helicopterRoot = CreateRect("Kururin Helicopter", page, new Vector2(-347f, 25f), new Vector2(290f, 265f));
        helicopterBaseY = 25f;
        Image body = CreateImage("Helicopter Body Pixel Art", helicopterRoot, CreateHelicopterSprite(),
            Color.white, Vector2.zero, new Vector2(226f, 226f));
        body.preserveAspect = true;
        body.raycastTarget = false;

        rotorRoot = CreateRect("Spinning Rotor", helicopterRoot, new Vector2(0f, 84f), new Vector2(284f, 42f));
        Image rotor = CreateImage("Rotor Blades", rotorRoot, CreateRotorSprite(), Color.white, Vector2.zero,
            new Vector2(284f, 38f));
        rotor.preserveAspect = true;
        rotor.raycastTarget = false;

        CreatePanel("Helicopter Name Tag", page, new Vector2(-347f, -186f), new Vector2(278f, 54f),
            new Color32(35, 127, 127, 255), new Color32(125, 210, 159, 255));
        CreateText("Helicopter Name", page, "KURURIN", new Vector2(-347f, -186f), new Vector2(266f, 44f),
            22f, new Color32(255, 247, 210, 255), TextAnchor.MiddleCenter, true);
    }

    private void BuildLevelPage(RectTransform page)
    {
        BuildPageHeader(page, "SELECCIONAR NIVEL", "UNA RUTA NUEVA TE ESPERA");
        CreatePanel("Level Card Backplate", page, new Vector2(0f, 12f), new Vector2(1030f, 386f),
            new Color32(28, 82, 94, 226), new Color32(81, 166, 157, 255));

        Button levelOne = CreateButton(page, "Level 1 Button", "NIVEL 01\nJUGAR", "1",
            new Vector2(-330f, 92f), new Vector2(286f, 138f), new Color32(68, 158, 111, 255), LoadLevel01);
        SetButtonFontSize(levelOne, 23f);

        CreateLockedLevel(page, 2, new Vector2(0f, 92f));
        CreateLockedLevel(page, 3, new Vector2(330f, 92f));
        CreateLockedLevel(page, 4, new Vector2(-330f, -87f));
        CreateLockedLevel(page, 5, new Vector2(0f, -87f));
        CreateLockedLevel(page, 6, new Vector2(330f, -87f));

        Button back = CreateButton(page, "Levels Back Button", "VOLVER", "<", new Vector2(0f, -329f),
            new Vector2(260f, 62f), new Color32(65, 135, 163, 255), () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 20f);
        EventSystem.current?.SetSelectedGameObject(levelOne.gameObject);
    }

    private void CreateLockedLevel(RectTransform page, int level, Vector2 position)
    {
        Button locked = CreateButton(page, "Locked Level " + level, "NIVEL " + level.ToString("00") + "\nBLOQUEADO", "-",
            position, new Vector2(286f, 138f), new Color32(92, 118, 122, 255), null);
        locked.interactable = false;
        foreach (ButtonVisual visual in buttonVisuals)
        {
            if (visual.button == locked)
            {
                visual.image.color = new Color(0.76f, 0.82f, 0.78f, 0.88f);
                break;
            }
        }
        SetButtonFontSize(locked, 19f);
        Text label = locked.GetComponentInChildren<Text>();
        if (label != null)
            label.color = new Color32(211, 220, 200, 255);
    }

    private void BuildOptionsPage(RectTransform page)
    {
        BuildPageHeader(page, "OPCIONES", "AJUSTA EL SONIDO A TU GUSTO");
        CreatePanel("Options Panel", page, new Vector2(0f, 14f), new Vector2(930f, 398f),
            new Color32(29, 83, 97, 238), new Color32(107, 190, 164, 255));

        CreateText("Music Volume Label", page, "VOLUMEN DE MÚSICA", new Vector2(-250f, 99f),
            new Vector2(410f, 44f), 22f, new Color32(255, 241, 190, 255), TextAnchor.MiddleCenter, true);
        Slider musicSlider = CreateVolumeSlider(page, "Music Volume Slider", new Vector2(142f, 97f),
            musicVolume, SetMusicVolume, out Text musicValue);
        musicValue.text = Percent(musicVolume);

        CreateText("Sfx Volume Label", page, "EFECTOS DE SONIDO", new Vector2(-250f, -39f),
            new Vector2(410f, 44f), 22f, new Color32(255, 241, 190, 255), TextAnchor.MiddleCenter, true);
        Slider sfxSlider = CreateVolumeSlider(page, "Sfx Volume Slider", new Vector2(142f, -41f),
            sfxVolume, SetSfxVolume, out Text sfxValue);
        sfxValue.text = Percent(sfxVolume);

        musicSlider.onValueChanged.AddListener(value => musicValue.text = Percent(value));
        sfxSlider.onValueChanged.AddListener(value => sfxValue.text = Percent(value));

        CreateText("Options Hint", page, "LOS CAMBIOS SE GUARDAN AUTOMÁTICAMENTE", new Vector2(0f, -146f),
            new Vector2(680f, 32f), 15f, new Color32(181, 221, 193, 255), TextAnchor.MiddleCenter, false);
        Button back = CreateButton(page, "Options Back Button", "VOLVER AL MENÚ", "<", new Vector2(0f, -328f),
            new Vector2(316f, 62f), new Color32(65, 135, 163, 255), () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 19f);
        EventSystem.current?.SetSelectedGameObject(musicSlider.gameObject);
    }

    private void BuildCreditsPage(RectTransform page)
    {
        BuildPageHeader(page, "CRÉDITOS", "HECHO CON CARIÑO Y MUCHAS ASPAS");
        CreatePanel("Credits Panel", page, new Vector2(0f, 9f), new Vector2(980f, 430f),
            new Color32(29, 83, 97, 238), new Color32(107, 190, 164, 255));

        CreateText("Project Credits Title", page, "KURURIN PARADISE · RECREACIÓN 2D", new Vector2(0f, 148f),
            new Vector2(830f, 42f), 25f, new Color32(255, 231, 145, 255), TextAnchor.MiddleCenter, true);
        CreateText("Santiago Credit", page, "SANTIAGO", new Vector2(-275f, 62f), new Vector2(340f, 38f),
            23f, new Color32(255, 245, 207, 255), TextAnchor.MiddleCenter, true);
        CreateText("Santiago Role", page, "DISEÑO DEL LABERINTO Y META", new Vector2(-275f, 20f),
            new Vector2(430f, 36f), 15f, new Color32(184, 225, 201, 255), TextAnchor.MiddleCenter, false);
        CreateText("Leonardo Credit", page, "LEONARDO", new Vector2(275f, 62f), new Vector2(340f, 38f),
            23f, new Color32(255, 245, 207, 255), TextAnchor.MiddleCenter, true);
        CreateText("Leonardo Role", page, "HELICÓPTERO, MOVIMIENTO Y COLISIONES", new Vector2(275f, 20f),
            new Vector2(480f, 36f), 14f, new Color32(184, 225, 201, 255), TextAnchor.MiddleCenter, false);

        CreateText("Project Info", page, "UNITY 6 · UNIVERSAL 2D\nPROYECTO UNIVERSITARIO", new Vector2(0f, -76f),
            new Vector2(740f, 82f), 18f, new Color32(255, 245, 207, 255), TextAnchor.MiddleCenter, true);
        CreateText("Original Art Note", page, "ARTE Y CÓDIGO PROPIOS PARA ESTA RECREACIÓN", new Vector2(0f, -147f),
            new Vector2(760f, 32f), 14f, new Color32(184, 225, 201, 255), TextAnchor.MiddleCenter, false);

        Button back = CreateButton(page, "Credits Back Button", "VOLVER AL MENÚ", "<", new Vector2(0f, -329f),
            new Vector2(316f, 62f), new Color32(65, 135, 163, 255), () => ShowPage(mainPage, FirstSelectable(mainPage)));
        SetButtonFontSize(back, 19f);
        EventSystem.current?.SetSelectedGameObject(back.gameObject);
    }

    private void BuildPageHeader(RectTransform page, string title, string subtitle)
    {
        CreatePanel(title + " Header Panel", page, new Vector2(0f, 304f), new Vector2(790f, 116f),
            new Color32(248, 226, 157, 255), new Color32(255, 246, 205, 255));
        CreateText(title + " Header", page, title, new Vector2(0f, 322f), new Vector2(760f, 56f),
            34f, new Color32(25, 91, 105, 255), TextAnchor.MiddleCenter, true);
        CreateText(title + " Subtitle", page, subtitle, new Vector2(0f, 276f), new Vector2(760f, 34f),
            15f, new Color32(184, 100, 62, 255), TextAnchor.MiddleCenter, false);
    }

    private Slider CreateVolumeSlider(RectTransform parent, string name, Vector2 position, float value,
        Action<float> onChanged, out Text valueText)
    {
        RectTransform sliderRoot = CreateRect(name, parent, position, new Vector2(438f, 44f));
        Image track = sliderRoot.gameObject.AddComponent<Image>();
        track.sprite = CreatePanelSprite(new Color32(29, 74, 91, 255), new Color32(86, 143, 141, 255));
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
        fill.color = new Color32(255, 207, 91, 255);
        fill.raycastTarget = false;

        RectTransform handleRect = CreateRect("Handle", sliderRoot, Vector2.zero, new Vector2(34f, 38f));
        Image handle = handleRect.gameObject.AddComponent<Image>();
        handle.sprite = CreatePanelSprite(new Color32(245, 117, 77, 255), new Color32(255, 216, 125, 255));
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
            new Vector2(96f, 42f), 19f, new Color32(255, 245, 211, 255), TextAnchor.MiddleCenter, true);
        valueText = valueObject.GetComponent<Text>();
        valueText.text = Percent(value);
        return slider;
    }

    private void BuildToast()
    {
        toastRoot = CreateRect("Menu Toast", canvas.transform, new Vector2(0f, -352f), new Vector2(610f, 52f));
        Image image = toastRoot.gameObject.AddComponent<Image>();
        image.sprite = CreatePanelSprite(new Color32(27, 74, 91, 247), new Color32(126, 199, 166, 255));
        image.type = Image.Type.Sliced;
        image.raycastTarget = false;
        toastGroup = toastRoot.gameObject.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.interactable = false;
        toastGroup.blocksRaycasts = false;
        toastText = CreateText("Toast Text", toastRoot, string.Empty, Vector2.zero, new Vector2(580f, 42f),
            15f, new Color32(255, 245, 207, 255), TextAnchor.MiddleCenter, true);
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
        helicopterRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(time * 1.15f) * 2.2f);
        if (rotorRoot != null)
            rotorRoot.Rotate(0f, 0f, -840f * Time.unscaledDeltaTime);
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
        background.sprite = CreatePanelSprite(fillColor, Color32.Lerp(fillColor, new Color32(255, 235, 157, 255), 0.45f));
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
            new Vector2(46f, size.y - 10f), 27f, new Color32(255, 246, 205, 255), TextAnchor.MiddleCenter, true);
        Text text = CreateText("Button Label " + label, root, label, new Vector2(17f, 0f),
            new Vector2(size.x - 100f, size.y - 10f), 22f, new Color32(255, 250, 225, 255),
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
        if (shadow)
        {
            Shadow component = go.AddComponent<Shadow>();
            component.effectColor = new Color(0.035f, 0.16f, 0.2f, 0.74f);
            component.effectDistance = new Vector2(2f, -3f);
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
        Color color = new Color(1f, 0.97f, 0.8f, alpha);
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
        Image image = CreateImage("Pixel Sparkle", canvas.transform, CreateStarSprite(),
            new Color32(255, 247, 185, 210), position, new Vector2(21f, 21f));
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

    private Sprite CreatePixelLandscape()
    {
        const int width = 320;
        const int height = 180;
        Color32[] pixels = new Color32[width * height];
        Color32 skyTop = new Color32(78, 185, 215, 255);
        Color32 skyBottom = new Color32(157, 225, 226, 255);
        for (int y = 0; y < height; y++)
        {
            float t = Mathf.InverseLerp(47f, 179f, y);
            Color32 color = Color32.Lerp(new Color32(80, 188, 211, 255), skyTop, t);
            if (y < 48)
                color = new Color32(54, 145, 93, 255);
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = color;
        }

        DrawMountain(pixels, width, height, 38, 50, 42, 41, new Color32(77, 163, 171, 255));
        DrawMountain(pixels, width, height, 144, 49, 54, 54, new Color32(71, 152, 164, 255));
        DrawMountain(pixels, width, height, 284, 51, 45, 45, new Color32(76, 162, 170, 255));
        DrawMountain(pixels, width, height, 145, 67, 18, 21, new Color32(188, 228, 195, 255));
        DrawMountain(pixels, width, height, 284, 64, 14, 17, new Color32(188, 228, 195, 255));

        for (int x = 0; x < width; x++)
        {
            int farEdge = 39 + Mathf.RoundToInt(Mathf.Sin(x * 0.047f) * 6f + Mathf.Sin(x * 0.018f + 1.3f) * 4f);
            int nearEdge = 23 + Mathf.RoundToInt(Mathf.Sin(x * 0.036f + 1.1f) * 4f + Mathf.Sin(x * 0.012f) * 3f);
            for (int y = 0; y <= farEdge; y++)
                PutPixel(pixels, width, height, x, y, y < nearEdge ? new Color32(63, 172, 88, 255) : new Color32(93, 191, 92, 255));
            if (farEdge >= 0 && farEdge < height)
                PutPixel(pixels, width, height, x, farEdge, new Color32(119, 203, 107, 255));
        }

        DrawCloud(pixels, width, height, 37, 142, new Color32(247, 248, 213, 255));
        DrawCloud(pixels, width, height, 176, 157, new Color32(247, 248, 213, 255));
        DrawCloud(pixels, width, height, 256, 129, new Color32(247, 248, 213, 255));
        DrawDisc(pixels, width, height, 270, 142, 15, new Color32(255, 217, 104, 255));
        DrawDisc(pixels, width, height, 270, 142, 11, new Color32(255, 232, 151, 255));
        DrawRect(pixels, width, height, 269, 163, 271, 170, new Color32(255, 218, 101, 255));
        DrawRect(pixels, width, height, 247, 141, 253, 143, new Color32(255, 218, 101, 255));
        DrawRect(pixels, width, height, 287, 141, 293, 143, new Color32(255, 218, 101, 255));

        // A pale winding trail across the meadow ties the menu world to the maze theme.
        for (int x = 0; x < width; x++)
        {
            int y = 11 + Mathf.RoundToInt(5f + Mathf.Sin(x * 0.028f) * 5f + Mathf.Sin(x * 0.065f) * 2f);
            DrawRect(pixels, width, height, x, y - 2, x, y + 2, new Color32(221, 199, 127, 255));
            PutPixel(pixels, width, height, x, y + 2, new Color32(243, 222, 159, 255));
        }

        DrawBush(pixels, width, height, 21, 40);
        DrawBush(pixels, width, height, 91, 35);
        DrawBush(pixels, width, height, 220, 38);
        DrawBush(pixels, width, height, 302, 43);
        DrawFlower(pixels, width, height, 58, 18, new Color32(255, 123, 108, 255));
        DrawFlower(pixels, width, height, 111, 27, new Color32(255, 231, 112, 255));
        DrawFlower(pixels, width, height, 198, 20, new Color32(255, 132, 179, 255));
        DrawFlower(pixels, width, height, 262, 31, new Color32(255, 231, 112, 255));

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Pixel Paradise Landscape";
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreateHelicopterSprite()
    {
        const int width = 32;
        const int height = 32;
        Color32[] pixels = new Color32[width * height];
        Color32 outline = new Color32(28, 62, 79, 255);
        Color32 body = new Color32(237, 105, 78, 255);
        Color32 bodyLight = new Color32(255, 160, 103, 255);
        Color32 teal = new Color32(43, 146, 151, 255);
        Color32 glass = new Color32(255, 231, 155, 255);

        DrawRect(pixels, width, height, 1, 13, 12, 17, outline);
        DrawRect(pixels, width, height, 2, 14, 12, 16, teal);
        DrawRect(pixels, width, height, 3, 18, 5, 24, outline);
        DrawRect(pixels, width, height, 4, 19, 5, 22, bodyLight);
        DrawRect(pixels, width, height, 8, 7, 10, 10, outline);
        DrawRect(pixels, width, height, 7, 6, 22, 8, outline);
        DrawRect(pixels, width, height, 9, 7, 20, 8, glass);
        DrawRect(pixels, width, height, 12, 19, 19, 24, outline);
        DrawRect(pixels, width, height, 14, 20, 17, 24, bodyLight);
        DrawRect(pixels, width, height, 10, 4, 22, 5, outline);
        DrawRect(pixels, width, height, 12, 3, 20, 4, teal);

        int[] left = {11, 9, 7, 6, 6, 6, 7, 9, 12};
        int[] right = {20, 22, 24, 25, 25, 25, 24, 22, 19};
        int startY = 9;
        for (int row = 0; row < left.Length; row++)
        {
            int y = startY + row;
            DrawRect(pixels, width, height, left[row] - 1, y - 1, right[row] + 1, y + 1, outline);
            DrawRect(pixels, width, height, left[row], y, right[row], y, row < 4 ? bodyLight : body);
        }
        DrawRect(pixels, width, height, 16, 12, 22, 17, outline);
        DrawRect(pixels, width, height, 17, 13, 21, 16, glass);
        PutPixel(pixels, width, height, 18, 15, new Color32(255, 250, 209, 255));
        DrawRect(pixels, width, height, 10, 17, 14, 18, new Color32(205, 78, 69, 255));

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Kururin Helicopter Pixel Art";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreateRotorSprite()
    {
        const int width = 32;
        const int height = 8;
        Color32[] pixels = new Color32[width * height];
        DrawRect(pixels, width, height, 1, 2, 30, 5, new Color32(28, 62, 79, 255));
        DrawRect(pixels, width, height, 3, 3, 28, 4, new Color32(255, 236, 177, 255));
        DrawRect(pixels, width, height, 13, 1, 18, 6, new Color32(28, 62, 79, 255));
        DrawRect(pixels, width, height, 14, 2, 17, 5, new Color32(239, 112, 77, 255));
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Pixel Rotor";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreateCircleSprite(int size)
    {
        Color32[] pixels = new Color32[size * size];
        float radius = (size - 2) * 0.5f;
        float center = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x - center;
            float dy = y - center;
            if (dx * dx + dy * dy <= radius * radius)
                pixels[y * size + x] = Color.white;
        }
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Pixel Circle";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreateStarSprite()
    {
        const int size = 9;
        Color32[] pixels = new Color32[size * size];
        Color32 star = new Color32(255, 249, 200, 255);
        DrawRect(pixels, size, size, 4, 0, 4, 8, star);
        DrawRect(pixels, size, size, 0, 4, 8, 4, star);
        DrawRect(pixels, size, size, 3, 3, 5, 5, star);
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Runtime Pixel Sparkle";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private Sprite CreatePanelSprite(Color32 fill, Color32 highlight)
    {
        const int width = 24;
        const int height = 20;
        Color32[] pixels = new Color32[width * height];
        Color32 outline = new Color32(24, 57, 76, 255);
        Color32 edgeLight = new Color32(255, 235, 173, 255);
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            bool cutCorner = (x < 3 && y < 3) || (x < 3 && y >= height - 3) ||
                             (x >= width - 3 && y < 3) || (x >= width - 3 && y >= height - 3);
            if (cutCorner)
                continue;

            bool outer = x == 3 || x == width - 4 || y == 2 || y == height - 3;
            bool inner = x == 4 || x == width - 5 || y == 3 || y == height - 4;
            if (outer)
                pixels[y * width + x] = outline;
            else if (inner)
                pixels[y * width + x] = edgeLight;
            else if (y >= height * 0.63f)
                pixels[y * width + x] = highlight;
            else
                pixels[y * width + x] = fill;
        }
        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Pixel UI Panel";
        texture.filterMode = FilterMode.Point;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(6f, 6f, 6f, 6f));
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

    private static void DrawMountain(Color32[] pixels, int width, int height, int centerX, int baseY,
        int halfWidth, int peakHeight, Color32 color)
    {
        for (int y = 0; y <= peakHeight; y++)
        {
            float t = 1f - y / (float)peakHeight;
            int rowHalf = Mathf.RoundToInt(halfWidth * t);
            int py = baseY + y;
            for (int x = centerX - rowHalf; x <= centerX + rowHalf; x++)
                PutPixel(pixels, width, height, x, py, color);
        }
    }

    private static void DrawCloud(Color32[] pixels, int width, int height, int x, int y, Color32 color)
    {
        DrawRect(pixels, width, height, x, y, x + 18, y + 5, color);
        DrawRect(pixels, width, height, x + 4, y + 4, x + 10, y + 10, color);
        DrawRect(pixels, width, height, x + 11, y + 6, x + 17, y + 12, color);
        DrawRect(pixels, width, height, x + 19, y + 3, x + 25, y + 8, color);
    }

    private static void DrawBush(Color32[] pixels, int width, int height, int x, int y)
    {
        Color32 dark = new Color32(37, 118, 70, 255);
        Color32 light = new Color32(125, 201, 91, 255);
        DrawRect(pixels, width, height, x - 5, y, x + 5, y + 4, dark);
        DrawRect(pixels, width, height, x - 3, y + 3, x + 2, y + 7, light);
        PutPixel(pixels, width, height, x - 5, y + 2, light);
        PutPixel(pixels, width, height, x + 5, y + 2, light);
    }

    private static void DrawFlower(Color32[] pixels, int width, int height, int x, int y, Color32 petal)
    {
        Color32 center = new Color32(255, 237, 147, 255);
        PutPixel(pixels, width, height, x, y + 2, petal);
        PutPixel(pixels, width, height, x - 2, y, petal);
        PutPixel(pixels, width, height, x + 2, y, petal);
        PutPixel(pixels, width, height, x, y - 2, petal);
        PutPixel(pixels, width, height, x, y, center);
        DrawRect(pixels, width, height, x, y - 5, x, y - 3, new Color32(49, 128, 68, 255));
    }

    private static void DrawDisc(Color32[] pixels, int width, int height, int centerX, int centerY, int radius, Color32 color)
    {
        int sqr = radius * radius;
        for (int y = -radius; y <= radius; y++)
        for (int x = -radius; x <= radius; x++)
            if (x * x + y * y <= sqr)
                PutPixel(pixels, width, height, centerX + x, centerY + y, color);
    }

    private static void DrawRect(Color32[] pixels, int width, int height, int xMin, int yMin, int xMax, int yMax, Color32 color)
    {
        for (int y = yMin; y <= yMax; y++)
        for (int x = xMin; x <= xMax; x++)
            PutPixel(pixels, width, height, x, y, color);
    }

    private static void PutPixel(Color32[] pixels, int width, int height, int x, int y, Color32 color)
    {
        if (x >= 0 && x < width && y >= 0 && y < height)
            pixels[y * width + x] = color;
    }
}
