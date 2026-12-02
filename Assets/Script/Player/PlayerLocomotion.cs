using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Базовое движение игрока от первого лица.
/// Висит на корневом объекте игрока (том же, что вращается по Yaw в CameraLook).
/// Требует CharacterController на этом же объекте.
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerLocomotion : MonoBehaviour
{
    [Header("Скорость")]
    [SerializeField] private float walkSpeed = 3.2f;
    [SerializeField] private float sprintSpeed = 5.5f;
    [SerializeField] private float acceleration = 12f; // сглаживание разгона/торможения

    [Header("Гравитация")]
    [SerializeField] private float gravity = -19.6f; // немного сильнее -9.8, ощущается лучше для CharacterController
    [SerializeField] private float groundedStickForce = -2f; // чтобы контроллер не "подпрыгивал" на спусках

    private CharacterController _controller;
    private Vector3 _horizontalVelocity; // текущая горизонтальная скорость (для сглаживания)
    private float _verticalVelocity;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        Vector2 input = ReadMoveInput();
        bool sprintHeld = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;

        // Направление относительно поворота тела игрока (yaw), не камеры по pitch
        Vector3 wishDir = transform.right * input.x + transform.forward * input.y;
        if (wishDir.sqrMagnitude > 1f)
        { wishDir.Normalize(); }

        float targetSpeed = sprintHeld ? sprintSpeed : walkSpeed;
        Vector3 targetVelocity = wishDir * targetSpeed;

        _horizontalVelocity = Vector3.MoveTowards
            (
            _horizontalVelocity,
            targetVelocity,
            acceleration * Time.deltaTime
            );

        ApplyGravity();

        Vector3 motion = _horizontalVelocity + Vector3.up * _verticalVelocity;
        _controller.Move(motion * Time.deltaTime);
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded && _verticalVelocity < 0f)
        { _verticalVelocity = groundedStickForce; }
        else
        { _verticalVelocity += gravity * Time.deltaTime; }
    }

    private Vector2 ReadMoveInput()
    {
        if (Keyboard.current == null)
        { return Vector2.zero; }

        float x = 0f;
        float y = 0f;

        if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed)
        { x -= 1f; }
        if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed)
        { x += 1f; }
        if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed)
        { y -= 1f; }
        if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed)
        { y += 1f; }

        Vector2 raw = new Vector2(x, y);

        return raw.sqrMagnitude > 1f ? raw.normalized : raw;
    }
}
