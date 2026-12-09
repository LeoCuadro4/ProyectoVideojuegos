using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Dos botones pequeños en todos los niveles, a la izquierda del botón PAUSA: silenciar la música y
/// silenciar los efectos. También con el teclado: M (música) y N (efectos).
///
/// Se añaden solos a las escenas con HUD de nivel (no hay que tocar escenas). Silenciar pone ese
/// volumen a 0 en GameAudio, así el deslizador de Opciones del menú lo muestra igual; al reactivarlo
/// vuelve el volumen que había.
/// </summary>
public sealed class AudioToggleButtons : MonoBehaviour
{
    private static readonly Color32 InkColor = new Color32(74, 46, 32, 255);
    private static readonly Color32 SlashColor = new Color32(224, 72, 58, 255);
    private static readonly Color32 MusicColor = new Color32(98, 176, 226, 255);
    private static readonly Color32 SfxColor = new Color32(178, 150, 214, 255);
    private static readonly Color32 MutedColor = new Color32(196, 186, 176, 255);

    private static Sprite musicOn, musicOff, sfxOn, sfxOff, frame;

    private Image musicBackground, musicIcon, sfxBackground, sfxIcon;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (FindAnyObjectByType<Level01HudController>() == null)
            return;
        new GameObject("Audio Toggle Buttons").AddComponent<AudioToggleButtons>().Build();
    }

    private void Build()
    {
        if (frame == null)
        {
            frame = LevelIntroPanel.CreateFrameSprite();
            musicOn = DrawIcon(true, false);
            musicOff = DrawIcon(true, true);
            sfxOn = DrawIcon(false, false);
            sfxOff = DrawIcon(false, true);
        }

        GameObject canvasObject = new GameObject("Audio Toggle Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // sobre el HUD (0), bajo la ventana de obstáculos (500)
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // El botón PAUSA del HUD ocupa x -173..-23 desde la esquina superior derecha.
        CreateToggle(canvasObject.transform, "Music Toggle", new Vector2(-279f, -54f),
            ToggleMusic, out musicBackground, out musicIcon);
        CreateToggle(canvasObject.transform, "Sfx Toggle", new Vector2(-209f, -54f),
            ToggleSfx, out sfxBackground, out sfxIcon);
        Refresh();
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
            return;
        if (keyboard.mKey.wasPressedThisFrame)
            ToggleMusic();
        if (keyboard.nKey.wasPressedThisFrame)
            ToggleSfx();
    }

    private void ToggleMusic()
    {
        GameAudio.ToggleMusic();
        GameAudio.Play(GameAudio.Sfx.Click);
        Refresh();
    }

    private void ToggleSfx()
    {
        GameAudio.ToggleSfx();
        GameAudio.Play(GameAudio.Sfx.Click); // solo suena al reactivar los efectos
        Refresh();
    }

    private void Refresh()
    {
        musicIcon.sprite = GameAudio.MusicMuted ? musicOff : musicOn;
        musicBackground.color = GameAudio.MusicMuted ? MutedColor : MusicColor;
        sfxIcon.sprite = GameAudio.SfxMuted ? sfxOff : sfxOn;
        sfxBackground.color = GameAudio.SfxMuted ? MutedColor : SfxColor;
    }

    private static void CreateToggle(Transform parent, string objectName, Vector2 position,
        System.Action onClick, out Image background, out Image icon)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)buttonObject.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 1f);
        rect.sizeDelta = new Vector2(62f, 62f);
        rect.anchoredPosition = position + new Vector2(31f, 31f); // posición = centro del botón

        background = buttonObject.GetComponent<Image>();
        background.sprite = frame;
        background.type = Image.Type.Sliced;

        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = background;
        button.navigation = new Navigation { mode = Navigation.Mode.None }; // las flechas mueven el helicóptero
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(255, 242, 191, 255);
        colors.pressedColor = new Color32(255, 203, 111, 255);
        colors.selectedColor = Color.white;
        button.colors = colors;
        button.onClick.AddListener(() =>
        {
            onClick();
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null); // que Espacio/Enter no lo vuelvan a pulsar
        });

        GameObject iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(buttonObject.transform, false);
        RectTransform iconRect = (RectTransform)iconObject.transform;
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(0.5f, 0.5f);
        iconRect.sizeDelta = new Vector2(40f, 40f);
        icon = iconObject.GetComponent<Image>();
        icon.raycastTarget = false;
    }

    // ------------------------------------------------------------------ iconos (dibujados por código)

    /// <summary>Nota musical o altavoz de 64 px; tachado en rojo si está silenciado.</summary>
    private static Sprite DrawIcon(bool music, bool muted)
    {
        const int size = 64;
        const int samples = 4; // suavizado de bordes
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            int ink = 0, slash = 0, slashEdge = 0;
            for (int sy = 0; sy < samples; sy++)
            for (int sx = 0; sx < samples; sx++)
            {
                float x = px + (sx + 0.5f) / samples;
                float y = size - (py + (sy + 0.5f) / samples); // y hacia abajo
                if (music ? InsideNote(x, y) : InsideSpeaker(x, y)) ink++;
                if (muted)
                {
                    float d = SegmentDistance(x, y, 10f, 54f, 54f, 10f);
                    if (d <= 4f) slash++;
                    else if (d <= 6.5f) slashEdge++;
                }
            }
            int total = samples * samples;
            float slashAlpha = slash / (float)total;
            float edgeAlpha = slashEdge / (float)total;
            float inkAlpha = muted ? Mathf.Max(ink / (float)total - slashAlpha - edgeAlpha, 0f) : ink / (float)total;
            // Capas: icono, borde oscuro del tachado (separa el rojo del icono), tachado rojo.
            Color result = new Color(0f, 0f, 0f, 0f);
            result = Over(result, InkColor, inkAlpha);
            result = Over(result, InkColor, edgeAlpha);
            result = Over(result, SlashColor, slashAlpha);
            pixels[py * size + px] = result;
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Color Over(Color under, Color32 color, float alpha)
    {
        Color top = color;
        float outAlpha = alpha + under.a * (1f - alpha);
        if (outAlpha <= 0f)
            return new Color(0f, 0f, 0f, 0f);
        Color rgb = (top * alpha + under * under.a * (1f - alpha)) / outAlpha;
        rgb.a = outAlpha;
        return rgb;
    }

    // Dos corcheas unidas.
    private static bool InsideNote(float x, float y)
    {
        if (Ellipse(x, y, 21f, 47f, 9f, 7f) || Ellipse(x, y, 45f, 41f, 9f, 7f)) return true;
        if (x >= 26f && x <= 30.5f && y >= 14f && y <= 47f) return true;   // plica izquierda
        if (x >= 50f && x <= 54.5f && y >= 8f && y <= 41f) return true;    // plica derecha
        return Convex(x, y, new Vector2(26f, 14f), new Vector2(54.5f, 8f),
            new Vector2(54.5f, 17f), new Vector2(26f, 23f));                // barra
    }

    // Altavoz con dos ondas.
    private static bool InsideSpeaker(float x, float y)
    {
        if (x >= 8f && x <= 20f && y >= 24f && y <= 40f) return true;
        if (Convex(x, y, new Vector2(19f, 24f), new Vector2(34f, 11f),
                new Vector2(34f, 53f), new Vector2(19f, 40f))) return true;
        float d = Vector2.Distance(new Vector2(x, y), new Vector2(34f, 32f));
        bool rightSide = x > 39f && Mathf.Abs(y - 32f) < (x - 34f) * 1.3f;
        return rightSide && ((d >= 10f && d <= 14.5f) || (d >= 19f && d <= 23.5f));
    }

    private static bool Ellipse(float x, float y, float cx, float cy, float rx, float ry)
    {
        float dx = (x - cx) / rx, dy = (y - cy) / ry;
        return dx * dx + dy * dy <= 1f;
    }

    private static bool Convex(float x, float y, params Vector2[] corners)
    {
        bool? sign = null;
        for (int i = 0; i < corners.Length; i++)
        {
            Vector2 a = corners[i], b = corners[(i + 1) % corners.Length];
            float cross = (b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x);
            if (Mathf.Abs(cross) < 1e-4f) continue;
            if (sign == null) sign = cross > 0f;
            else if (sign != cross > 0f) return false;
        }
        return true;
    }

    private static float SegmentDistance(float x, float y, float x0, float y0, float x1, float y1)
    {
        Vector2 p = new Vector2(x, y), a = new Vector2(x0, y0), b = new Vector2(x1, y1);
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }
}
