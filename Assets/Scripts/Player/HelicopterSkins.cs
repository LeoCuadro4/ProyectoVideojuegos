using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Aspectos del helicóptero que se eligen en el HANGAR del menú.
///
/// El elegido se guarda en PlayerPrefs. Al cargar cada escena se cambia solo el sprite del hijo
/// "HelicopterBody" del jugador: la colisión, el movimiento y el giro no se tocan.
/// El aspecto por defecto (MENSAJERO) deja el sprite original del nivel (Helicopter.png).
/// Los sprites se dibujan por código con la misma silueta que Tools/generate_vector_art.py.
/// </summary>
public static class HelicopterSkins
{
    public enum Pattern { None, Stripes, Dots, Stars }

    public sealed class Skin
    {
        public string Name;
        public Color32 Body;
        public Color32 BodyLight;
        public Color32 Tips;
        public Color32 Cabin;
        public Color32 Accent;
        public Pattern Pattern;
    }

    private const string SkinKey = "Kururin.Helicopter.Skin";
    private static readonly Color32 Ink = new Color32(74, 46, 32, 255);
    private static readonly Color32 Window = new Color32(217, 241, 255, 255);
    private static readonly Color32 White = new Color32(255, 255, 255, 255);

    public static readonly Skin[] All =
    {
        new Skin { Name = "MENSAJERO", Body = new Color32(61, 139, 224, 255), BodyLight = new Color32(140, 194, 245, 255),
            Tips = new Color32(242, 85, 75, 255), Cabin = new Color32(255, 201, 74, 255), Pattern = Pattern.None },
        new Skin { Name = "BOMBERO", Body = new Color32(226, 62, 50, 255), BodyLight = new Color32(255, 128, 108, 255),
            Tips = new Color32(255, 201, 74, 255), Cabin = new Color32(250, 246, 236, 255),
            Accent = new Color32(255, 201, 74, 255), Pattern = Pattern.Stripes },
        new Skin { Name = "PATRULLA", Body = new Color32(244, 244, 238, 255), BodyLight = new Color32(255, 255, 255, 255),
            Tips = new Color32(46, 52, 72, 255), Cabin = new Color32(70, 120, 225, 255),
            Accent = new Color32(46, 52, 72, 255), Pattern = Pattern.Stripes },
        new Skin { Name = "TROPICAL", Body = new Color32(38, 186, 188, 255), BodyLight = new Color32(140, 230, 220, 255),
            Tips = new Color32(255, 118, 140, 255), Cabin = new Color32(255, 214, 90, 255),
            Accent = new Color32(255, 244, 205, 255), Pattern = Pattern.Dots },
        new Skin { Name = "NOCTURNO", Body = new Color32(98, 70, 168, 255), BodyLight = new Color32(158, 130, 220, 255),
            Tips = new Color32(255, 200, 70, 255), Cabin = new Color32(255, 200, 70, 255),
            Accent = new Color32(255, 232, 140, 255), Pattern = Pattern.Stars },
        new Skin { Name = "SELVA", Body = new Color32(88, 168, 68, 255), BodyLight = new Color32(160, 220, 110, 255),
            Tips = new Color32(255, 150, 40, 255), Cabin = new Color32(255, 230, 120, 255),
            Accent = new Color32(58, 126, 50, 255), Pattern = Pattern.Stripes },
    };

    private static readonly Dictionary<int, Sprite> GameSprites = new Dictionary<int, Sprite>();

    public static int SelectedIndex
    {
        get => Mathf.Clamp(PlayerPrefs.GetInt(SkinKey, 0), 0, All.Length - 1);
        set
        {
            PlayerPrefs.SetInt(SkinKey, Mathf.Clamp(value, 0, All.Length - 1));
            PlayerPrefs.Save();
        }
    }

    public static Skin Selected => All[SelectedIndex];

    // ------------------------------------------------------------------ aplicar en los niveles

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        int index = SelectedIndex;
        if (index == 0)
            return; // MENSAJERO: se queda el sprite original del nivel.

        foreach (PlayerMovement player in Object.FindObjectsByType<PlayerMovement>())
        {
            Transform body = player.transform.Find("HelicopterBody");
            SpriteRenderer renderer = body != null ? body.GetComponent<SpriteRenderer>() : null;
            if (renderer != null)
                renderer.sprite = GetGameSprite(index);
        }
    }

    /// <summary>Sprite del nivel: 2 x 2 u, barra vertical, igual que Helicopter.png.</summary>
    public static Sprite GetGameSprite(int index)
    {
        if (!GameSprites.TryGetValue(index, out Sprite sprite) || sprite == null)
        {
            sprite = Draw(All[index], 256, 256, true, 126f, 20f, 40f, 5.5f, 30f, 20f, 128f);
            sprite.name = "Helicopter " + All[index].Name;
            GameSprites[index] = sprite;
        }
        return sprite;
    }

    /// <summary>Sprite del menú: barra horizontal de 520 x 112 px (mismas medidas que tenía el menú).</summary>
    public static Sprite CreateMenuSprite(int index)
    {
        Sprite sprite = Draw(All[index], 520, 112, false, 248f, 17f, 44f, 7f, 58f, 40f, 100f);
        sprite.name = "Menu Helicopter " + All[index].Name;
        return sprite;
    }

    // ------------------------------------------------------------------ dibujo

    /// <summary>
    /// Dibuja la barra con cabina central. Se calcula en coordenadas de la barra
    /// (u a lo largo, v a lo ancho) y se gira si la barra es vertical.
    /// </summary>
    private static Sprite Draw(Skin skin, int width, int height, bool vertical, float halfLength,
        float barRadius, float cabinRadius, float outline, float tipLength, float patternPeriod, float pixelsPerUnit)
    {
        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            float px = x + 0.5f - width / 2f, py = y + 0.5f - height / 2f;
            float u = vertical ? py : px;
            float v = vertical ? -px : py;

            float bar = new Vector2(Mathf.Max(Mathf.Abs(u) - (halfLength - barRadius), 0f), v).magnitude - barRadius;
            float cabin = Mathf.Sqrt(u * u + v * v) - cabinRadius;
            float distance = Mathf.Min(bar, cabin);
            if (distance > 0.5f)
                continue;

            Color32 color;
            if (cabin < -outline)
            {
                // Cabina con ventanilla y brillo.
                float wu = u - cabinRadius * 0.23f, wv = v - cabinRadius * 0.23f;
                float windowRadius = cabinRadius * 0.39f;
                float window = Mathf.Sqrt(wu * wu + wv * wv);
                float gu = wu + windowRadius * 0.3f, gv = wv - windowRadius * 0.3f;
                if (gu * gu + gv * gv < windowRadius * windowRadius * 0.1f)
                    color = White;
                else if (window < windowRadius)
                    color = Window;
                else if (window < windowRadius + outline * 0.5f)
                    color = Ink;
                else
                    color = skin.Cabin;
            }
            else if (cabin < 0f || bar > -outline)
            {
                color = Ink;
            }
            else if (Mathf.Abs(u) > halfLength - tipLength)
            {
                color = skin.Tips;
            }
            else
            {
                color = v > barRadius * 0.25f ? skin.BodyLight : skin.Body;
                if (PatternHit(skin.Pattern, u, v, barRadius - outline, patternPeriod))
                    color = skin.Accent;
            }

            color.a = (byte)(Mathf.Clamp01(0.5f - distance) * 255f);
            pixels[y * width + x] = color;
        }

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.name = "Runtime Helicopter " + skin.Name;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
    }

    /// <summary>Motivo sobre el cuerpo de la barra; inner es el medio ancho interior (sin contorno).</summary>
    private static bool PatternHit(Pattern pattern, float u, float v, float inner, float period)
    {
        float local = Mathf.Repeat(u, period) - period * 0.5f;
        switch (pattern)
        {
            case Pattern.Stripes:
                return Mathf.Abs(local + v * 0.6f) < period * 0.22f;
            case Pattern.Dots:
                float dot = period * 0.2f;
                return local * local + v * v < dot * dot;
            case Pattern.Stars:
                float star = Mathf.Min(inner * 0.8f, period * 0.35f);
                return Mathf.Abs(local) + Mathf.Abs(v) < star &&
                       Mathf.Abs(local) * Mathf.Abs(v) < star * star * 0.06f;
            default:
                return false;
        }
    }
}
