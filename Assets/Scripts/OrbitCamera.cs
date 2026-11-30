using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Caméra orbitale : tourne lentement autour de la cible, clic gauche/droit + glisser pour orbiter,
/// molette pour zoomer. Ne descend jamais sous le niveau de l'eau.
/// </summary>
public class OrbitCamera : MonoBehaviour
{
    public Transform target;
    public Vector3 targetOffset = new Vector3(0f, 1f, 0f);

    [Header("Orbite automatique")]
    public float autoRotateSpeed = 6f;        // degrés / seconde
    public float autoResumeDelay = 3f;        // secondes après la dernière interaction

    [Header("Contrôles")]
    public float mouseSensitivity = 0.2f;     // degrés par pixel
    public float zoomStep = 3f;               // mètres par cran de molette
    public float minDistance = 12f;
    public float maxDistance = 70f;
    public float minPitch = 6f;
    public float maxPitch = 75f;
    public float smoothing = 8f;

    [Header("Eau")]
    public float waterLevel = 0f;
    public float minHeightAboveWater = 1.5f;

    public float yaw = 30f;
    public float pitch = 22f;
    public float distance = 40f;

    float _yaw, _pitch, _distance;
    float _lastInputTime = -100f;

    void Start()
    {
        _yaw = yaw; _pitch = pitch; _distance = distance;
        Apply();
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        Vector2 drag = Vector2.zero;
        float scroll = 0f;
        bool dragging = false;

#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse != null)
        {
            dragging = mouse.leftButton.isPressed || mouse.rightButton.isPressed;
            if (dragging) drag = mouse.delta.ReadValue();
            scroll = mouse.scroll.ReadValue().y;
        }
#else
        dragging = Input.GetMouseButton(0) || Input.GetMouseButton(1);
        if (dragging) drag = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 10f;
        scroll = Input.mouseScrollDelta.y;
#endif

        if (dragging && drag.sqrMagnitude > 0f)
        {
            yaw += drag.x * mouseSensitivity;
            pitch -= drag.y * mouseSensitivity;
            _lastInputTime = Time.time;
        }
        if (Mathf.Abs(scroll) > 0.01f)
        {
            // Le delta de molette varie selon la plateforme (120 sous Windows, ~1-100 sur le web) : on ne garde que le signe.
            distance -= Mathf.Sign(scroll) * zoomStep;
            _lastInputTime = Time.time;
        }

        if (!dragging && Time.time - _lastInputTime > autoResumeDelay)
            yaw += autoRotateSpeed * dt;

        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
        distance = Mathf.Clamp(distance, minDistance, maxDistance);

        float k = 1f - Mathf.Exp(-smoothing * dt);
        _yaw = Mathf.LerpAngle(_yaw, yaw, k);
        _pitch = Mathf.Lerp(_pitch, pitch, k);
        _distance = Mathf.Lerp(_distance, distance, k);
        Apply();
    }

    void Apply()
    {
        Vector3 center = (target != null ? target.position : Vector3.zero) + targetOffset;
        Quaternion rot = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 pos = center - rot * Vector3.forward * _distance;
        float minY = waterLevel + minHeightAboveWater;
        if (pos.y < minY) pos.y = minY;
        transform.position = pos;
        transform.LookAt(center);
    }
}
