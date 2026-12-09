using System.Collections;
using UnityEngine;

/// <summary>
/// Explosión de dibujos animados: un estallido naranja y amarillo con contorno oscuro
/// y unas nubes de humo que se dispersan. Se dibuja por código y se destruye sola.
/// </summary>
public sealed class HelicopterExplosion : MonoBehaviour
{
    private const int SortingOrder = 20;
    private const float BurstDuration = 0.45f;
    private const float SmokeDuration = 0.85f;
    private const int SmokeCount = 7;

    private static readonly Color32 Ink = new Color32(74, 46, 32, 255);
    private static readonly Color32 Orange = new Color32(255, 140, 40, 255);
    private static readonly Color32 Yellow = new Color32(255, 222, 89, 255);
    private static readonly Color32 Smoke = new Color32(238, 228, 210, 255);

    private static Sprite burstSprite;
    private static Sprite smokeSprite;

    public static void Spawn(Vector3 position)
    {
        GameObject go = new GameObject("Helicopter Explosion");
        go.transform.position = position;
        go.AddComponent<HelicopterExplosion>();
    }

    private IEnumerator Start()
    {
        if (burstSprite == null)
            burstSprite = CreateBurstSprite();
        if (smokeSprite == null)
            smokeSprite = CreateSmokeSprite();

        SpriteRenderer burst = CreatePart("Burst", burstSprite, SortingOrder + 1);
        SpriteRenderer[] puffs = new SpriteRenderer[SmokeCount];
        Vector2[] directions = new Vector2[SmokeCount];
        for (int i = 0; i < SmokeCount; i++)
        {
            puffs[i] = CreatePart("Smoke " + i, smokeSprite, SortingOrder);
            float angle = (i / (float)SmokeCount + Random.Range(-0.05f, 0.05f)) * Mathf.PI * 2f;
            directions[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Random.Range(1.1f, 1.6f);
        }

        float elapsed = 0f;
        while (elapsed < SmokeDuration)
        {
            elapsed += Time.deltaTime;

            // Estallido: crece rápido, gira un poco y se encoge al final.
            float b = Mathf.Clamp01(elapsed / BurstDuration);
            float burstScale = b < 0.35f ? Mathf.Lerp(0.3f, 1.35f, b / 0.35f) : Mathf.Lerp(1.35f, 0f, (b - 0.35f) / 0.65f);
            burst.transform.localScale = Vector3.one * burstScale;
            burst.transform.localRotation = Quaternion.Euler(0f, 0f, b * 25f);

            // Humo: sale hacia fuera frenando, crece y se desvanece.
            float s = Mathf.Clamp01(elapsed / SmokeDuration);
            float travel = 1f - (1f - s) * (1f - s);
            for (int i = 0; i < SmokeCount; i++)
            {
                puffs[i].transform.localPosition = directions[i] * travel;
                puffs[i].transform.localScale = Vector3.one * Mathf.Lerp(0.35f, 0.75f, s);
                Color c = puffs[i].color;
                c.a = 1f - s * s;
                puffs[i].color = c;
            }

            yield return null;
        }

        Destroy(gameObject);
    }

    private SpriteRenderer CreatePart(string partName, Sprite sprite, int order)
    {
        GameObject go = new GameObject(partName, typeof(SpriteRenderer));
        go.transform.SetParent(transform, false);
        go.transform.localScale = Vector3.zero;
        SpriteRenderer renderer = go.GetComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = order;
        return renderer;
    }

    // ------------------------------------------------------------------ dibujo

    /// <summary>Estrella de 10 puntas: contorno oscuro, cuerpo naranja y centro amarillo (2 u).</summary>
    private static Sprite CreateBurstSprite()
    {
        const int size = 192;
        const float outline = 7f;
        return CreateSprite("Explosion Burst", size, (dx, dy) =>
        {
            float angle = Mathf.Atan2(dy, dx);
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            // Radio de la estrella según el ángulo: alterna puntas largas y valles.
            float wave = Mathf.Abs(Mathf.Cos(angle * 5f));
            float radius = Mathf.Lerp(size * 0.27f, size * 0.47f, Mathf.Pow(wave, 3f));
            float edge = radius - distance;
            if (edge <= -1f)
                return new Color32(0, 0, 0, 0);

            Color32 color = edge < outline ? Ink : distance < radius * 0.55f ? Yellow : Orange;
            color.a = (byte)(Mathf.Clamp01(edge + 1f) * 255f);
            return color;
        }, size / 2f);
    }

    /// <summary>Nube de humo redonda con contorno oscuro (1 u).</summary>
    private static Sprite CreateSmokeSprite()
    {
        const int size = 96;
        const float outline = 6f;
        return CreateSprite("Explosion Smoke", size, (dx, dy) =>
        {
            float distance = Mathf.Sqrt(dx * dx + dy * dy);
            float edge = size * 0.46f - distance;
            if (edge <= -1f)
                return new Color32(0, 0, 0, 0);

            Color32 color = edge < outline ? Ink : Smoke;
            color.a = (byte)(Mathf.Clamp01(edge + 1f) * 255f);
            return color;
        }, size);
    }

    private static Sprite CreateSprite(string spriteName, int size, System.Func<float, float, Color32> shade, float pixelsPerUnit)
    {
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = spriteName;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32[] pixels = new Color32[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            pixels[y * size + x] = shade(x + 0.5f - half, y + 0.5f - half);

        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        Sprite sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        sprite.name = spriteName;
        return sprite;
    }
}
