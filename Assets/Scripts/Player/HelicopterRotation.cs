
using UnityEngine;

public class HelicopterRotation : MonoBehaviour
{
    [SerializeField] private float rotationSpeed = 90f;

    private Rigidbody2D rb;
    private float rotationDirection = 1f;

    // Sentido base: los trampolines lo invierten de forma permanente.
    // rotationDirection es la inversión momentánea de los choques, que se aplica encima.
    private float baseDirection = 1f;

    /// <summary>1 = sentido original del prefab, -1 = invertido por un trampolín.</summary>
    public float BaseDirection => baseDirection;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void FixedUpdate()
    {
        float rotation = rb.rotation +
            rotationSpeed * baseDirection * rotationDirection * Time.fixedDeltaTime;

        rb.MoveRotation(rotation);
    }

    public void SetReverseRotation(bool reverse)
    {
        rotationDirection = reverse ? -1f : 1f;
    }

    /// <summary>Invierte el sentido de giro hasta la próxima vez que se llame (trampolines).</summary>
    public void FlipDirection()
    {
        baseDirection = -baseDirection;
    }
}

