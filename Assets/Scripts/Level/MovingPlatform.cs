using UnityEngine;

/// <summary>
/// Plataforma que va y viene entre dos puntos siguiendo su riel. Es sólida: si el helicóptero
/// la toca, cuenta como chocar con una pared (lo gestiona PlayerCollision).
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class MovingPlatform : MonoBehaviour
{
    [SerializeField] private Vector2 pointA;
    [SerializeField] private Vector2 pointB;
    [SerializeField] private float speed = 2f;
    [SerializeField] private float pauseAtEnds = 0.4f;

    private Rigidbody2D body;
    private bool towardsB = true;
    private float pauseTimer;

    public void Configure(Vector2 from, Vector2 to)
    {
        pointA = from;
        pointB = to;
    }

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
    }

    private void FixedUpdate()
    {
        if (pauseTimer > 0f)
        {
            pauseTimer -= Time.fixedDeltaTime;
            return;
        }

        Vector2 target = towardsB ? pointB : pointA;
        Vector2 next = Vector2.MoveTowards(body.position, target, speed * Time.fixedDeltaTime);
        body.MovePosition(next);

        if ((next - target).sqrMagnitude < 0.0001f)
        {
            towardsB = !towardsB;
            pauseTimer = pauseAtEnds;
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(pointA, pointB);
    }
}
