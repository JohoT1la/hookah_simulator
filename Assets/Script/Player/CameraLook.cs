using UnityEngine;
using UnityEngine.InputSystem;

public class CameraLook : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform playerBody;

    [Header("Чувствительность")]
    [SerializeField] private float mouseSensitivity = 0.12f;

    [Header("Ограничение по вертикали")]
    [SerializeField] private float minPitch = -80f;
    [SerializeField] private float maxPitch = 80f;

    [Header("Курсор")]
    [SerializeField] private bool lockCursorOnStart = true;

    private float _pitch;

    private void Start()
    {
        if (lockCursorOnStart)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        _pitch = playerBody != null ? 0f : transform.localEulerAngles.x;
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        { ToggleCursorLock(); }

        if (Cursor.lockState != CursorLockMode.Locked) 
        { return; }

        Vector2 delta = Mouse.current != null ? Mouse.current.delta.ReadValue() : Vector2.zero;

        float yawDelta = delta.x * mouseSensitivity;
        float pitchDelta = delta.y * mouseSensitivity;

        _pitch -= pitchDelta;
        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
        transform.localRotation = Quaternion.Euler(_pitch, 0f, 0f);

        if (playerBody != null)
        { playerBody.Rotate(Vector3.up * yawDelta); }
    }

    private void ToggleCursorLock()
    {
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = locked;
    }
}
