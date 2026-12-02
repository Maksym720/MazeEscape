using UnityEngine;

public class TopDownCameraFollow : MonoBehaviour
{
    public enum CameraViewMode
    {
        StationaryFitLevel,
        SmoothFollowPlayer
    }

    [Header("Camera Mode (GDD §6)")]
    [SerializeField] private CameraViewMode viewMode = CameraViewMode.StationaryFitLevel;
    [SerializeField] private Transform target;
    [SerializeField] private float smoothTime = 0.16f;
    [SerializeField] private float followOrthographicSize = 5f;

    [Header("Optional World Bounds")]
    [SerializeField] private bool clampToBounds;
    [SerializeField] private Vector2 minBounds = new Vector2(-9f, -5f);
    [SerializeField] private Vector2 maxBounds = new Vector2(9f, 5f);

    private Camera cam;
    private Vector3 currentVelocity;

    private void Awake()
    {
        cam = GetComponent<Camera>();
    }

    private void Start()
    {
        if (target == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                target = playerObj.transform;
            }
        }
    }

    private void LateUpdate()
    {
        if (viewMode != CameraViewMode.SmoothFollowPlayer) return;

        if (target == null)
        {
            GameObject playerObj = GameObject.FindGameObjectWithTag("Player");
            if (playerObj != null)
            {
                target = playerObj.transform;
            }
        }

        if (target == null) return;

        if (cam != null && cam.orthographic && followOrthographicSize > 0.5f)
        {
            cam.orthographicSize = Mathf.Lerp(cam.orthographicSize, followOrthographicSize, Time.unscaledDeltaTime * 5f);
        }

        Vector3 desired = new Vector3(target.position.x, target.position.y, transform.position.z);

        if (clampToBounds && cam != null && cam.orthographic)
        {
            float halfH = cam.orthographicSize;
            float halfW = halfH * cam.aspect;

            float minX = minBounds.x + halfW;
            float maxX = maxBounds.x - halfW;
            float minY = minBounds.y + halfH;
            float maxY = maxBounds.y - halfH;

            desired.x = minX < maxX ? Mathf.Clamp(desired.x, minX, maxX) : (minBounds.x + maxBounds.x) * 0.5f;
            desired.y = minY < maxY ? Mathf.Clamp(desired.y, minY, maxY) : (minBounds.y + maxBounds.y) * 0.5f;
        }

        transform.position = Vector3.SmoothDamp(transform.position, desired, ref currentVelocity, smoothTime);
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void FrameBounds(Bounds worldBounds, float padding = 0.85f)
    {
        if (cam == null)
        {
            cam = GetComponent<Camera>();
        }

        minBounds = worldBounds.min;
        maxBounds = worldBounds.max;

        if (viewMode == CameraViewMode.StationaryFitLevel && cam != null && cam.orthographic)
        {
            transform.position = new Vector3(worldBounds.center.x, worldBounds.center.y, -10f);
            float aspect = cam.aspect > 0.01f ? cam.aspect : (16f / 9f);
            float sizeByHeight = worldBounds.extents.y + padding;
            float sizeByWidth = (worldBounds.extents.x + padding) / aspect;
            cam.orthographicSize = Mathf.Max(5f, Mathf.Max(sizeByHeight, sizeByWidth));
        }
    }
}
