using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using UnityEngine.UI;

/// <summary>
/// Ventana de inicio de nivel: muestra los obstáculos que hay en la escena y qué hace cada uno.
///
/// No hace falta configurar nada por nivel: al cargar una escena con HUD de nivel, busca qué
/// elementos existen (trampolines, plataformas, hielo, barras...) y usa como icono su sprite real,
/// así cada tema enseña su propio aspecto (boya, muñeco de nieve...). El juego queda en pausa hasta
/// cerrarla (botón, Enter o Espacio). Sale cada vez que se entra al nivel (desde el menú o desde
/// el nivel anterior), pero no cuando el mismo nivel se reinicia (al perder o con "Reiniciar nivel").
/// </summary>
public sealed class LevelIntroPanel : MonoBehaviour
{
    /// <summary>True mientras la ventana está abierta (el HUD no abre la pausa con Escape).</summary>
    public static bool IsOpen { get; private set; }

    // Última escena cargada: si se vuelve a cargar la misma, es un reinicio y no se repite la ventana.
    private static string lastSceneName;

    private static readonly Color32 PanelColor = new Color32(255, 242, 214, 250);
    private static readonly Color32 RowColor = new Color32(255, 250, 236, 255);
    private static readonly Color32 InkColor = new Color32(74, 46, 32, 255);
    private static readonly Color32 MutedColor = new Color32(130, 96, 70, 255);
    private static readonly Color32 GreenColor = new Color32(118, 196, 74, 255);

    private const float RowHeight = 70f;
    private const float PanelWidth = 860f;

    private sealed class Entry
    {
        public string Title;
        public string Description;
        public Sprite Icon;
    }

    private GameObject canvasObject;
    private Font font;

    // ------------------------------------------------------------------ arranque automático

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        IsOpen = false;
        lastSceneName = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        IsOpen = false;
        bool isRestart = scene.name == lastSceneName;
        lastSceneName = scene.name;

        // Solo en los niveles (las escenas con HUD de nivel) y no al reiniciar el mismo nivel.
        Level01HudController hud = FindAnyObjectByType<Level01HudController>();
        if (hud == null || isRestart)
            return;

        List<Entry> entries = CollectEntries();
        if (entries.Count == 0)
            return;

        LevelIntroPanel panel = new GameObject("Level Intro").AddComponent<LevelIntroPanel>();
        panel.font = FindHudFont(hud);
        panel.Build(scene.name, entries);
    }

    // ------------------------------------------------------------------ qué hay en el nivel

    private static List<Entry> CollectEntries()
    {
        List<Entry> entries = new List<Entry>();

        Tilemap walls = FindTilemap("Walls");
        if (walls != null)
        {
            Sprite wallSprite = FirstTileSprite(walls);
            bool lava = wallSprite != null && wallSprite.name.Contains("Lava");
            Add(entries, lava ? "LAVA" : "PAREDES",
                (lava ? "Quema: si la tocas" : "Si las tocas") + " pierdes una vida y tu giro se invierte un momento.",
                wallSprite);
        }

        // Obstáculos fijos (los crea el LevelBuilder con estos nombres).
        SpriteRenderer round = FindNamedRenderer("Obstacle Barrel");
        if (round != null)
            Add(entries, RoundObstacleName(round.sprite), "Obstáculo fijo: rodéalo sin rozarlo.", round.sprite);
        SpriteRenderer diamond = FindNamedRenderer("Obstacle Diamond");
        if (diamond != null)
            Add(entries, "SEÑAL", "Obstáculo fijo con picos: cuidado al girar cerca.", diamond.sprite);

        Trampoline trampoline = FindAnyObjectByType<Trampoline>();
        if (trampoline != null)
            Add(entries, "TRAMPOLÍN", "Te empuja sin quitarte vida e invierte tu sentido de giro.", RendererSprite(trampoline));

        MovingPlatform platform = FindAnyObjectByType<MovingPlatform>();
        if (platform != null)
            Add(entries, "PLATAFORMA MÓVIL", "Va y viene por su riel: espera a que deje el paso libre.", RendererSprite(platform));

        IceZone ice = FindAnyObjectByType<IceZone>();
        if (ice != null)
        {
            Sprite iceSprite = FirstTileSprite(ice.GetComponent<Tilemap>());
            bool obsidian = iceSprite != null && iceSprite.name.Contains("Obsidian");
            bool glass = iceSprite != null && iceSprite.name.Contains("RedGlass");
            bool moon = iceSprite != null && iceSprite.name.Contains("Moonglass");
            Add(entries, obsidian ? "OBSIDIANA" : glass ? "CRISTAL ROJO" : moon ? "CRISTAL LUNAR" : "HIELO",
                (obsidian ? "Pulida y resbaladiza" : glass || moon ? "Pulido y resbaladizo" : "Resbala") + ": tardas en frenar y en cambiar de dirección.",
                iceSprite);
        }

        ConveyorZone conveyor = FindAnyObjectByType<ConveyorZone>();
        if (conveyor != null)
        {
            Tilemap beltMap = conveyor.GetComponent<Tilemap>();
            Add(entries, "CINTA TRANSPORTADORA", "Te arrastra en la dirección de sus flechas: compénsalo al moverte.",
                beltMap.GetSprite(FirstCell(beltMap)));
        }

        RotatingBar bar = FindAnyObjectByType<RotatingBar>();
        if (bar != null)
            Add(entries, "BARRA GIRATORIA", "Gira sin parar: sincroniza tu giro con el suyo para cruzar.", RendererSprite(bar));

        GoalVictory goal = FindAnyObjectByType<GoalVictory>();
        if (goal != null)
            Add(entries, "META", "Llega hasta ella para completar el nivel.", RendererSprite(goal));

        return entries;
    }

    private static void Add(List<Entry> entries, string title, string description, Sprite icon)
    {
        entries.Add(new Entry { Title = title, Description = description, Icon = icon });
    }

    private static string RoundObstacleName(Sprite sprite)
    {
        string name = sprite != null ? sprite.name : "";
        if (name.Contains("Buoy")) return "BOYA";
        if (name.Contains("Snowman")) return "MUÑECO DE NIEVE";
        if (name.Contains("Boulder")) return "ROCA VOLCÁNICA";
        if (name.Contains("Orb")) return "ESFERA DE CRISTAL";
        if (name.Contains("Moon")) return "LUNA";
        return "BARRIL";
    }

    private static Sprite RendererSprite(Component component)
    {
        SpriteRenderer renderer = component.GetComponentInChildren<SpriteRenderer>();
        return renderer != null ? renderer.sprite : null;
    }

    private static Tilemap FindTilemap(string objectName)
    {
        foreach (Tilemap map in FindObjectsByType<Tilemap>())
            if (map.name == objectName)
                return map;
        return null;
    }

    private static Vector3Int FirstCell(Tilemap map)
    {
        foreach (Vector3Int cell in map.cellBounds.allPositionsWithin)
            if (map.HasTile(cell))
                return cell;
        return Vector3Int.zero;
    }

    private static Sprite FirstTileSprite(Tilemap map)
    {
        if (map == null)
            return null;
        TileBase[] tiles = new TileBase[map.GetUsedTilesCount()];
        map.GetUsedTilesNonAlloc(tiles);
        foreach (TileBase tile in tiles)
            if (tile is Tile simple && simple.sprite != null && !simple.sprite.name.Contains("_Diag_"))
                return simple.sprite;
        return null;
    }

    private static SpriteRenderer FindNamedRenderer(string objectName)
    {
        foreach (SpriteRenderer renderer in FindObjectsByType<SpriteRenderer>())
            if (renderer.name == objectName)
                return renderer;
        return null;
    }

    /// <summary>La fuente pixel del HUD (el LevelBuilder se la asigna); si no, la integrada.</summary>
    private static Font FindHudFont(Level01HudController hud)
    {
        foreach (Text text in FindObjectsByType<Text>())
            if (text.font != null && text.font.name != "LegacyRuntime")
                return text.font;
        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    // ------------------------------------------------------------------ ventana

    private void Build(string sceneName, List<Entry> entries)
    {
        IsOpen = true;
        Time.timeScale = 0f;
        GameAudio.Play(GameAudio.Sfx.PanelOpen);

        canvasObject = new GameObject("Level Intro Canvas",
            typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500; // sobre el HUD (la transición circular va en 1000)
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1600f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)canvasObject.transform;

        Sprite frame = CreateFrameSprite();

        Image dimmer = CreateImage("Intro Dimmer", root, null, new Color32(40, 28, 20, 150));
        dimmer.raycastTarget = true; // bloquea los clics al HUD mientras está abierta
        Stretch(dimmer.rectTransform);

        float panelHeight = 150f + entries.Count * RowHeight + 120f;
        Image panel = CreateImage("Intro Panel", root, frame, PanelColor);
        panel.type = Image.Type.Sliced;
        Place(panel.rectTransform, Vector2.zero, new Vector2(PanelWidth, panelHeight));
        RectTransform panelRect = panel.rectTransform;

        float top = panelHeight / 2f;
        CreateText("Intro Title", panelRect, LevelTitle(sceneName), 40, InkColor, TextAnchor.MiddleCenter,
            new Vector2(0f, top - 52f), new Vector2(PanelWidth - 60f, 56f));
        CreateText("Intro Subtitle", panelRect, "OBSTÁCULOS DE ESTE NIVEL", 17, MutedColor, TextAnchor.MiddleCenter,
            new Vector2(0f, top - 100f), new Vector2(PanelWidth - 60f, 30f));

        float y = top - 150f - RowHeight / 2f;
        foreach (Entry entry in entries)
        {
            BuildRow(panelRect, frame, entry, y);
            y -= RowHeight;
        }

        Button go = CreateButton(panelRect, frame, "¡A VOLAR!", new Vector2(0f, -top + 70f), Close);
        CreateText("Intro Hint", panelRect, "ENTER / ESPACIO", 13, MutedColor, TextAnchor.MiddleCenter,
            new Vector2(0f, -top + 24f), new Vector2(300f, 22f));

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(go.gameObject);
    }

    private void BuildRow(RectTransform parent, Sprite frame, Entry entry, float y)
    {
        Image row = CreateImage(entry.Title + " Row", parent, frame, RowColor);
        row.type = Image.Type.Sliced;
        Place(row.rectTransform, new Vector2(0f, y), new Vector2(PanelWidth - 70f, RowHeight - 10f));

        if (entry.Icon != null)
        {
            Image icon = CreateImage(entry.Title + " Icon", row.rectTransform, entry.Icon, Color.white);
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(-(PanelWidth - 70f) / 2f + 50f, 0f), new Vector2(64f, 48f));
        }

        float textX = -(PanelWidth - 70f) / 2f + 100f;
        Text title = CreateText(entry.Title + " Name", row.rectTransform, entry.Title, 19, InkColor,
            TextAnchor.MiddleLeft, Vector2.zero, new Vector2(PanelWidth - 200f, 26f));
        title.rectTransform.pivot = new Vector2(0f, 0.5f);
        title.rectTransform.anchoredPosition = new Vector2(textX, 12f);
        Text description = CreateText(entry.Title + " Description", row.rectTransform, entry.Description, 14,
            MutedColor, TextAnchor.MiddleLeft, Vector2.zero, new Vector2(PanelWidth - 200f, 24f));
        description.rectTransform.pivot = new Vector2(0f, 0.5f);
        description.rectTransform.anchoredPosition = new Vector2(textX, -14f);
    }

    private void Update()
    {
        // La transición circular pone timeScale = 1 al abrirse: la ventana mantiene la pausa.
        if (Time.timeScale != 0f)
            Time.timeScale = 0f;

        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame ||
                                 keyboard.spaceKey.wasPressedThisFrame))
            Close();
    }

    private void Close()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        Time.timeScale = 1f;
        GameAudio.Play(GameAudio.Sfx.PanelGo);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (IsOpen)
        {
            IsOpen = false;
            Time.timeScale = 1f;
        }
    }

    /// <summary>"Level05" -> "NIVEL 5".</summary>
    private static string LevelTitle(string sceneName)
    {
        int i = sceneName.Length;
        while (i > 0 && char.IsDigit(sceneName[i - 1]))
            i--;
        return i < sceneName.Length && int.TryParse(sceneName.Substring(i), out int number)
            ? "NIVEL " + number
            : "NIVEL";
    }

    // ------------------------------------------------------------------ utilidades de UI

    private Button CreateButton(RectTransform parent, Sprite frame, string label, Vector2 position, Action onClick)
    {
        Image image = CreateImage("Intro Go Button", parent, frame, GreenColor);
        image.type = Image.Type.Sliced;
        image.raycastTarget = true;
        Place(image.rectTransform, position, new Vector2(320f, 64f));
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.highlightedColor = new Color32(255, 242, 191, 255);
        colors.selectedColor = new Color32(255, 242, 191, 255);
        colors.pressedColor = new Color32(255, 203, 111, 255);
        button.colors = colors;
        button.onClick.AddListener(() => onClick());
        CreateText("Intro Go Label", image.rectTransform, label, 24, InkColor, TextAnchor.MiddleCenter,
            Vector2.zero, new Vector2(300f, 56f));
        return button;
    }

    private Text CreateText(string objectName, Transform parent, string value, int size, Color color,
        TextAnchor alignment, Vector2 position, Vector2 sizeDelta)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);
        Text text = textObject.GetComponent<Text>();
        text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        Place(text.rectTransform, position, sizeDelta);
        return text;
    }

    private static Image CreateImage(string objectName, Transform parent, Sprite sprite, Color color)
    {
        GameObject imageObject = new GameObject(objectName, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Place(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>Marco redondeado con contorno oscuro (igual que el del HUD); se tiñe con Image.color.</summary>
    internal static Sprite CreateFrameSprite()
    {
        const int size = 48;
        const float radius = 16f;
        const float outlineWidth = 5f;
        const int border = 20;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Intro Rounded Frame";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        Color32 outline = InkColor;
        Color32 fill = new Color32(255, 255, 255, 255);
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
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
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f,
            0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }
}
