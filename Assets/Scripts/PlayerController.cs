using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5f;

    [Header("Sprint (Shift)")]
    [Tooltip("Multiplicador de velocidad mientras se mantiene Shift (o el stick izquierdo presionado en un mando).")]
    [SerializeField] private float sprintMultiplier = 1.7f;
    [SerializeField] private bool canSprint = true;

    [Header("States")]
    [SerializeField] private bool canMove = true;
    [SerializeField] private bool canInteract = true;
    [SerializeField] private bool canScan = true;
    [SerializeField] private bool invertControls = false;

    private CharacterController controller;
    private Vector2 moveInput;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
    }
    private void Update()
    {
        MovePlayer();
    }
    #region INPUT
    public void OnMove(InputAction.CallbackContext context)
    {
        moveInput = context.ReadValue<Vector2>();

        if (invertControls)
            moveInput *= -1f;
    }
    #endregion

    #region MOVEMENT
    private void MovePlayer()
    {
        if (!canMove)
            return;

        Vector3 direction = transform.forward * moveInput.y + transform.right * moveInput.x;

        if (direction.sqrMagnitude > 1f)
            direction.Normalize();

        float speed = IsSprinting ? moveSpeed * sprintMultiplier : moveSpeed;
        controller.Move(direction * speed * Time.deltaTime);
    }

    // Se lee directamente del teclado o mando para no depender de una acción extra en el Input Actions.
    public bool IsSprinting
    {
        get
        {
            if (!canMove || !canSprint || moveInput.sqrMagnitude < 0.01f)
                return false;

            Keyboard keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed))
                return true;

            Gamepad gamepad = Gamepad.current;
            return gamepad != null && gamepad.leftStickButton.isPressed;
        }
    }
    #endregion

    #region PUBLIC FUNCTIONS
    public void EnableMovement(bool value)
    {
        canMove = value;
    }
    public void EnableSprint(bool value)
    {
        canSprint = value;
    }
    public void SetSprintMultiplier(float value)
    {
        sprintMultiplier = Mathf.Max(1f, value);
    }
    public void EnableInteraction(bool value)
    {
        canInteract = value;
    }
    public void EnableScanner(bool value)
    {
        canScan = value;
    }
    public void SetInvertControls(bool value)
    {
        invertControls = value;
    }
    public void SetMoveSpeed(float value)
    {
        moveSpeed = value;
    }
    #endregion

    #region GETTERS
    public bool CanMove => canMove;
    public bool CanInteract => canInteract;
    public bool CanScan => canScan;
    #endregion
}
