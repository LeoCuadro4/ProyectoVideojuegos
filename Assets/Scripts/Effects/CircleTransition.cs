using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Transición de círculo: la pantalla se cierra en un círculo (todo lo de fuera en negro),
/// se carga la escena y el círculo se vuelve a abrir centrado en el helicóptero.
/// Se dibuja por código y sobrevive al cambio de escena mientras dura.
/// </summary>
public sealed class CircleTransition : MonoBehaviour
{
    private const float CloseDuration = 0.7f;
    private const float OpenDuration = 0.6f;
    private const float BlackHold = 0.15f;
    private const int HoleTextureSize = 256;

    private static CircleTransition active;

    private RectTransform hole;
    private RectTransform left, right, top, bottom;

    public static bool IsRunning => active != null;

    // Con ConstantPixelSize (escala 1) las unidades del canvas son píxeles de pantalla.
    private static Vector2 ScreenSize => new Vector2(Screen.width, Screen.height);

    /// <summary>Cierra el círculo sobre un punto del mundo, carga la escena y lo vuelve a abrir.</summary>
    public static void CloseAndLoad(Vector3 worldFocus, string sceneName)
    {
        if (active != null)
            return;

        GameObject go = new GameObject("Circle Transition");
        DontDestroyOnLoad(go);
        active = go.AddComponent<CircleTransition>();
        active.Build();
        active.StartCoroutine(active.Run(worldFocus, sceneName));
    }

    private void OnDestroy()
    {
        if (active == this)
            active = null;
    }

    private IEnumerator Run(Vector3 worldFocus, string sceneName)
    {
        Vector2 focus = WorldToCanvas(worldFocus);
        float maxRadius = FarthestCornerDistance(focus);

        GameAudio.Play(GameAudio.Sfx.CircleClose);
        yield return Animate(focus, maxRadius, 0f, CloseDuration);
        yield return new WaitForSecondsRealtime(BlackHold);

        SceneManager.LoadScene(sceneName);
        yield return null; // la escena nueva ya ha hecho Awake/Start
        Time.timeScale = 1f;

        PlayerMovement player = FindAnyObjectByType<PlayerMovement>();
        focus = player != null ? WorldToCanvas(player.transform.position) : ScreenSize / 2f;
        GameAudio.Play(GameAudio.Sfx.CircleOpen);
        yield return Animate(focus, 0f, FarthestCornerDistance(focus), OpenDuration);

        Destroy(gameObject);
    }

    private IEnumerator Animate(Vector2 focus, float fromRadius, float toRadius, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float eased = t * t * (3f - 2f * t);
            Layout(focus, Mathf.Lerp(fromRadius, toRadius, eased));
            yield return null;
        }

        Layout(focus, toRadius);
    }

    /// <summary>Coloca el agujero y los cuatro rectángulos negros que tapan el resto de la pantalla.</summary>
    private void Layout(Vector2 focus, float radius)
    {
        Vector2 size = ScreenSize;
        float d = radius * 2f;
        hole.anchoredPosition = focus - new Vector2(radius, radius);
        hole.sizeDelta = new Vector2(d, d);

        // 1 px de solape para que no se vea ninguna rendija entre piezas.
        float xMin = focus.x - radius + 1f, xMax = focus.x + radius - 1f;
        float yMin = focus.y - radius + 1f, yMax = focus.y + radius - 1f;
        if (radius <= 1f)
        {
            xMin = xMax = focus.x;
            yMin = yMax = focus.y;
        }

        SetBlock(left, 0f, 0f, Mathf.Max(0f, xMin), size.y);
        SetBlock(right, xMax, 0f, Mathf.Max(0f, size.x - xMax), size.y);
        SetBlock(bottom, xMin, 0f, Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, yMin));
        SetBlock(top, xMin, yMax, Mathf.Max(0f, xMax - xMin), Mathf.Max(0f, size.y - yMax));
    }

    private static void SetBlock(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private Vector2 WorldToCanvas(Vector3 world)
    {
        Camera cam = Camera.main;
        return cam != null ? (Vector2)cam.WorldToScreenPoint(world) : ScreenSize / 2f;
    }

    private float FarthestCornerDistance(Vector2 focus)
    {
        Vector2 size = ScreenSize;
        float dx = Mathf.Max(focus.x, size.x - focus.x);
        float dy = Mathf.Max(focus.y, size.y - focus.y);
        return Mathf.Sqrt(dx * dx + dy * dy) + 4f;
    }

    // ------------------------------------------------------------------ construcción

    private void Build()
    {
        Canvas canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000; // por encima del HUD
        gameObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        Sprite holeSprite = CreateHoleSprite();
        hole = CreatePiece("Hole", holeSprite);
        left = CreatePiece("Left", null);
        right = CreatePiece("Right", null);
        top = CreatePiece("Top", null);
        bottom = CreatePiece("Bottom", null);
        Layout(ScreenSize / 2f, FarthestCornerDistance(ScreenSize / 2f));
    }

    private RectTransform CreatePiece(string pieceName, Sprite sprite)
    {
        GameObject go = new GameObject(pieceName, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(transform, false);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = Color.black;
        image.raycastTarget = true; // bloquea los clics mientras dura
        RectTransform rect = image.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        return rect;
    }

    /// <summary>Cuadrado negro con un círculo transparente que toca los cuatro bordes.</summary>
    private static Sprite CreateHoleSprite()
    {
        const int size = HoleTextureSize;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "Circle Transition Hole";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        float radius = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = x + 0.5f - radius, dy = y + 0.5f - radius;
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            byte alpha = (byte)(Mathf.Clamp01(distance - (radius - 1.5f)) * 255f);
            pixels[y * size + x] = new Color32(255, 255, 255, alpha);
        }

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
