using UnityEngine;

[DisallowMultipleComponent]
public sealed class Level01CameraBoundsFollow : MonoBehaviour
{
    [SerializeField] private Transform target;
    [SerializeField] private Camera levelCamera;
    [SerializeField] private SpriteRenderer levelBounds;
    [SerializeField, Min(0.01f)] private float smoothTime = 0.18f;

    private Vector3 velocity;
    private float fixedZ;

    private void Awake()
    {
        if (levelCamera == null) levelCamera = GetComponent<Camera>();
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
        transform.position = GetBoundedTargetPosition(target.position);
    }

    public void ApplyFollowStep(float deltaTime)
    {
        if (target == null) return;

        Vector3 desired = GetBoundedTargetPosition(target.position);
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

    private static float ClampAxis(float value, float min, float max, float halfView)
    {
        float lower = min + halfView;
        float upper = max - halfView;
        if (lower > upper) return (min + max) * 0.5f;
        return Mathf.Clamp(value, lower, upper);
    }
}
