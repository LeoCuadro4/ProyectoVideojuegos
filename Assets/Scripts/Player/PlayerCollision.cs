

using System.Collections;
using UnityEngine;

public class PlayerCollision : MonoBehaviour
{
    [Header("Retroceso")]
    [SerializeField] private float knockbackDistance = 0.25f;
    [SerializeField] private float knockbackDuration = 0.15f;

    [Header("Rotacion")]
    [SerializeField] private float reverseRotationDuration = 0.15f;

    [Header("Efecto visual")]
    [SerializeField] private Color hitColor = Color.red;
    [SerializeField] private float hitColorDuration = 0.12f;

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;
    private HelicopterRotation helicopterRotation;
    private PlayerMovement playerMovement;
    private PlayerLives playerLives;

    private Color originalColor;
    private bool isColliding;
    private Coroutine reverseRotationRoutine;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        helicopterRotation = GetComponent<HelicopterRotation>();
        playerMovement = GetComponent<PlayerMovement>();
        playerLives = GetComponent<PlayerLives>();

        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;

        if (playerLives != null)
            playerLives.Defeated += Explode;
    }

    private void OnDestroy()
    {
        if (playerLives != null)
            playerLives.Defeated -= Explode;
    }

    /// <summary>Sin vidas: el helicóptero se queda quieto, desaparece y explota.</summary>
    private void Explode()
    {
        StopAllCoroutines();
        playerMovement.SetCanMove(false);
        helicopterRotation.enabled = false;
        rb.simulated = false;

        foreach (SpriteRenderer part in GetComponentsInChildren<SpriteRenderer>())
            part.enabled = false;

        HelicopterExplosion.Spawn(transform.position);
    }

    // Unity solo llama a los "Enter" cuando el contacto empieza. Si el helicóptero sigue
    // rozando la pared (por ejemplo al girar), los "Stay" permiten que el choque vuelva a contar.
    private void OnTriggerEnter2D(Collider2D other) => HandleTrigger(other);
    private void OnTriggerStay2D(Collider2D other) => HandleTrigger(other);
    private void OnCollisionEnter2D(Collision2D collision) => HandleCollision(collision);
    private void OnCollisionStay2D(Collision2D collision) => HandleCollision(collision);

    private void HandleTrigger(Collider2D other)
    {
        if (other.GetComponent<GoalVictory>() != null)
            return;

        Vector2 impactDirection =
            (Vector2)transform.position - other.ClosestPoint(transform.position);

        StartImpact(impactDirection);
    }

    private void HandleCollision(Collision2D collision)
    {
        // Los trampolines no hacen daño: gestionan ellos mismos el rebote.
        if (collision.contactCount == 0 || collision.collider.GetComponentInParent<Trampoline>() != null)
            return;

        Vector2 impactDirection =
            (Vector2)transform.position - collision.GetContact(0).point;

        StartImpact(impactDirection);
    }

    private void StartImpact(Vector2 impactDirection)
    {
        if (isColliding || (playerLives != null && playerLives.IsDefeated))
            return;

        isColliding = true;

        // Resta una vida (PlayerLives ignora el choque si el jugador está parpadeando).
        if (playerLives != null)
            playerLives.LoseLife();

        // El choque que quita la última vida no tiene retroceso: el helicóptero explota.
        if (playerLives != null && playerLives.IsDefeated)
            return;

        StartCoroutine(ImpactEffect(impactDirection.normalized));
    }

    private IEnumerator ImpactEffect(Vector2 direction)
    {
        playerMovement.SetCanMove(false);

        if (spriteRenderer != null)
            spriteRenderer.color = hitColor;

        // Si un giro invertido anterior sigue activo, se reinicia con la duración completa.
        if (reverseRotationRoutine != null)
            StopCoroutine(reverseRotationRoutine);
        reverseRotationRoutine = StartCoroutine(ReverseRotationFor(reverseRotationDuration));

        yield return MoveBack(direction, knockbackDistance);

        float remainingColorTime =
            Mathf.Max(0f, hitColorDuration - knockbackDuration);

        yield return new WaitForSeconds(remainingColorTime);

        if (spriteRenderer != null)
            spriteRenderer.color = originalColor;

        playerMovement.SetCanMove(true);
        isColliding = false;
    }

    /// <summary>
    /// Rebote sin daño (trampolines): empuja al helicóptero sin quitar vida ni teñirlo.
    /// Devuelve false si ya estaba en medio de otro choque o rebote.
    /// </summary>
    public bool Bounce(Vector2 direction, float distance)
    {
        if (isColliding || (playerLives != null && playerLives.IsDefeated))
            return false;

        isColliding = true;
        StartCoroutine(BounceEffect(direction.normalized, distance));
        return true;
    }

    private IEnumerator BounceEffect(Vector2 direction, float distance)
    {
        playerMovement.SetCanMove(false);
        yield return MoveBack(direction, distance);
        playerMovement.SetCanMove(true);
        isColliding = false;
    }

    private IEnumerator MoveBack(Vector2 direction, float distance)
    {
        Vector2 startPosition = rb.position;
        Vector2 targetPosition = startPosition + direction * distance;

        float elapsed = 0f;

        while (elapsed < knockbackDuration)
        {
            elapsed += Time.fixedDeltaTime;

            float progress = Mathf.Clamp01(elapsed / knockbackDuration);

            rb.MovePosition(Vector2.Lerp(
                startPosition,
                targetPosition,
                progress
            ));

            yield return new WaitForFixedUpdate();
        }
    }

    private IEnumerator ReverseRotationFor(float duration)
    {
        helicopterRotation.SetReverseRotation(true);
        yield return new WaitForSeconds(duration);
        helicopterRotation.SetReverseRotation(false);
        reverseRotationRoutine = null;
    }
}

