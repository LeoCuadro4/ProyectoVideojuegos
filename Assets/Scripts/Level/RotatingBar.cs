using UnityEngine;

/// <summary>
/// Barra que gira sobre su centro (casillas 'R' y 'L' del mapa). Es sólida: si el helicóptero
/// la toca, cuenta como chocar con una pared (lo gestiona PlayerCollision).
/// Hay que cruzarla sincronizando el giro del helicóptero con el de la barra.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class RotatingBar : MonoBehaviour
{
    [Tooltip("Grados por segundo. Positivo = antihorario, negativo = horario.")]
    [SerializeField] private float angularSpeed = -70f;

    private Rigidbody2D body;

    public void Configure(float degreesPerSecond)
    {
        angularSpeed = degreesPerSecond;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void FixedUpdate()
    {
        body.MoveRotation(body.rotation + angularSpeed * Time.fixedDeltaTime);
    }
}
