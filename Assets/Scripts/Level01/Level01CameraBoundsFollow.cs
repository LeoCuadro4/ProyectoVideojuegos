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

    private Vector3 velocity;
    private float fixedZ;
    private Vector3 lookAhead;
    private Vector3 lookAheadVelocity;
    private Vector3 lastTargetPosition;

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
        lastTargetPosition = target.position;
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

        Vector3 delta = target.position - lastTargetPosition;
        lastTargetPosition = target.position;
        delta.z = 0f;

        bool isMoving = delta.magnitude / deltaTime >= lookAheadMinSpeed;
        Vector3 desiredLookAhead = isMoving ? delta.normalized * lookAheadDistance : Vector3.zero;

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
