using System.Collections;
using UnityEngine;

/// <summary>
/// Trampolín pegado a una pared. Al tocarlo el helicóptero no pierde vida: rebota hacia
/// fuera (transform.up apunta hacia el pasillo) y su sentido de giro se invierte hasta
/// tocar otro trampolín.
/// </summary>
[RequireComponent(typeof(Collider2D))]
public class Trampoline : MonoBehaviour
{
    [SerializeField] private float bounceDistance = 0.6f;
    [SerializeField] private float cooldown = 0.3f;

    [Header("Animación")]
    [SerializeField] private float squashDuration = 0.3f;

    private Transform visual;
    private Vector3 visualScale;
    private Vector3 visualPosition;
    private float visualHeight;
    private float lastBounceTime = -10f;
    private Coroutine squashRoutine;

    private void Awake()
    {
        SpriteRenderer spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        if (spriteRenderer == null)
            return;

        visual = spriteRenderer.transform;
        visualScale = visual.localScale;
        visualPosition = visual.localPosition;
        visualHeight = spriteRenderer.drawMode == SpriteDrawMode.Simple
            ? spriteRenderer.sprite != null ? spriteRenderer.sprite.bounds.size.y : 0.5f
            : spriteRenderer.size.y;
    }

    // Solo al empezar el contacto: si siguiera tocando, no debe invertir el giro una y otra vez.
    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (Time.time - lastBounceTime < cooldown)
            return;

        PlayerCollision player = collision.collider.GetComponentInParent<PlayerCollision>();
        if (player == null || !player.Bounce(transform.up, bounceDistance))
            return;

        lastBounceTime = Time.time;
        GameAudio.Play(GameAudio.Sfx.Bounce);
        HelicopterRotation rotation = player.GetComponent<HelicopterRotation>();
        if (rotation != null)
            rotation.FlipDirection();

        if (visual != null)
        {
            if (squashRoutine != null)
                StopCoroutine(squashRoutine);
            squashRoutine = StartCoroutine(Squash());
        }
    }

    /// <summary>Se aplasta contra la pared y vuelve estirándose un poco, sin despegarse de ella.</summary>
    private IEnumerator Squash()
    {
        float elapsed = 0f;
        while (elapsed < squashDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / squashDuration);
            float stretch = t < 0.35f
                ? Mathf.Lerp(1f, 0.55f, t / 0.35f)
                : 1f + Mathf.Sin((t - 0.35f) / 0.65f * Mathf.PI) * 0.18f * (1f - t);
            SetStretch(stretch);
            yield return null;
        }

        SetStretch(1f);
        squashRoutine = null;
    }

    private void SetStretch(float stretch)
    {
        visual.localScale = new Vector3(visualScale.x, visualScale.y * stretch, visualScale.z);
        // La base sigue apoyada en la pared (lado -up).
        visual.localPosition = visualPosition - Vector3.up * (1f - stretch) * visualHeight * 0.5f;
    }
}
