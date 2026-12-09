using UnityEngine;

[DisallowMultipleComponent]
public sealed class Level01CameraBoundsFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Camera levelCamera;
    [SerializeField] private SpriteRenderer levelBounds;
    [SerializeField, Min(0.01f)] private float smoothTime = 0.18f;

    [Header("Zoom")]
    [Tooltip("Mitad de la altura visible en unidades. Más pequeño = cámara más cerca.")]
    [SerializeField, Min(1f)] private float orthographicSize = 6f;

    [Header("Anticipación")]
    [Tooltip("Cuánto se adelanta la cámara hacia donde se mueve el helicóptero. 0 = desactivado.")]
    [SerializeField, Min(0f)] private float lookAheadDistance = 2f;
    [SerializeField, Min(0.01f)] private float lookAheadSmoothTime = 0.4f;
    [Tooltip("Velocidad mínima (unidades/s) para considerar que el helicóptero se está moviendo.")]
    [SerializeField, Min(0f)] private float lookAheadMinSpeed = 0.5f;
    [Tooltip("Velocidad (unidades/s) a la que la anticipación llega a su distancia máxima.")]
    [SerializeField, Min(0.01f)] private float lookAheadFullSpeed = 4f;

    private Vector3 velocity;
    private float fixedZ;
    private Vector3 lookAhead;
    private Vector3 lookAheadVelocity;
    // Velocidad del helicóptero medida en los pasos de física (regulares), no en cada fotograma.
    private Rigidbody2D targetBody;
    private Vector2 lastPhysicsPosition;
    private Vector2 physicsVelocity;

    private void Awake()
    {
        if (levelCamera == null) levelCamera = GetComponent<Camera>();
        if (levelCamera != null) levelCamera.orthographicSize = orthographicSize;
        fixedZ = transform.position.z;
        SnapToTarget();
    }

    private void LateUpdate()
    {
        ApplyFollowStep(Time.deltaTime);
    }

    private void FixedUpdate()
    {
        if (target == null) return;
        Vector2 position = PhysicsPosition();
        physicsVelocity = (position - lastPhysicsPosition) / Time.fixedDeltaTime;
        lastPhysicsPosition = position;
    }

    private Vector2 PhysicsPosition()
    {
        if (targetBody == null || targetBody.transform != target)
            targetBody = target.GetComponent<Rigidbody2D>();
        return targetBody != null ? targetBody.position : (Vector2)target.position;
    }

    public void Configure(Transform followTarget, Camera followCamera, SpriteRenderer boundsSource, float followSmoothTime)
    {
        target = followTarget;
        levelCamera = followCamera;
        levelBounds = boundsSource;
        smoothTime = Mathf.Max(0.01f, followSmoothTime);
        fixedZ = transform.position.z;
    }

    public Vector3 GetBoundedTargetPosition(Vector3 targetPosition)
    {
        if (levelCamera == null || levelBounds == null) return new Vector3(targetPosition.x, targetPosition.y, fixedZ);

        Bounds bounds = levelBounds.bounds;
        float halfHeight = levelCamera.orthographicSize;
        float halfWidth = halfHeight * levelCamera.aspect;

        return new Vector3(
            ClampAxis(targetPosition.x, bounds.min.x, bounds.max.x, halfWidth),
            ClampAxis(targetPosition.y, bounds.min.y, bounds.max.y, halfHeight),
            fixedZ);
    }

    public void SnapToTarget()
    {
        if (target == null) return;
        velocity = Vector3.zero;
        lookAhead = Vector3.zero;
        lookAheadVelocity = Vector3.zero;
        physicsVelocity = Vector2.zero;
        lastPhysicsPosition = PhysicsPosition();
        transform.position = GetBoundedTargetPosition(target.position);
    }

    public void ApplyFollowStep(float deltaTime)
    {
        if (target == null) return;

        UpdateLookAhead(deltaTime);
        Vector3 desired = GetBoundedTargetPosition(target.position + lookAhead);
        Vector3 next = Vector3.SmoothDamp(
            transform.position,
            desired,
            ref velocity,
            smoothTime,
            Mathf.Infinity,
            Mathf.Max(0f, deltaTime));
        next.z = fixedZ;
        transform.position = next;
    }

    private void UpdateLookAhead(float deltaTime)
    {
        // En pausa (timeScale = 0) deltaTime es 0: la anticipación se queda como está.
        if (deltaTime <= 0f) return;

        // Proporcional a la velocidad (sin saltos de "me muevo / no me muevo"); un teletransporte
        // (reaparecer) no la dispara porque se limita a la distancia máxima.
        float speed = physicsVelocity.magnitude;
        float amount = Mathf.Clamp01((speed - lookAheadMinSpeed) / Mathf.Max(0.01f, lookAheadFullSpeed - lookAheadMinSpeed));
        Vector3 desiredLookAhead = speed > 0.0001f
            ? (Vector3)(physicsVelocity / speed) * (lookAheadDistance * amount)
            : Vector3.zero;

        lookAhead = Vector3.SmoothDamp(lookAhead, desiredLookAhead, ref lookAheadVelocity,
            lookAheadSmoothTime, Mathf.Infinity, deltaTime);
    }

    private static float ClampAxis(float value, float min, float max, float halfView)
    {
        float lower = min + halfView;
        float upper = max - halfView;
        if (lower > upper) return (min + max) * 0.5f;
        return Mathf.Clamp(value, lower, upper);
    }
}
