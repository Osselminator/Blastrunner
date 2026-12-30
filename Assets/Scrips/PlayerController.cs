using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 12f;
    public float sprintSpeed = 20f;
    public float acceleration = 15f;
    public float deceleration = 10f;

    [Header("Rotation")]
    public float rotationSpeed = 5f;
    public float mouseSensitivity = 0.1f;
    public float verticalLookSpeed = 2f;
    public float verticalLookLimit = 60f;
    public Transform cameraRoot;
    public float recentreDelay = 0.5f;      // Seconds after releasing stick before recentring
    public float recentreSpeed = 3f;        // How fast it springs back to centre

    [Header("Jumping")]
    public float jumpHeight = 3f;
    public float doubleJumpHeight = 2.5f;
    public float gravity = -25f;
    public float floatyFallMultiplier = 0.6f;

    [Header("Glide")]
    public float glideDescentSpeed = 4f;
    public float glideHorizontalSpeed = 8f;

    [Header("Coyote Time")]
    public float coyoteTime = 0.15f;

    [Header("Edge Detection")]
    public float edgeCheckDistance = 0.5f;
    public float edgeCheckDepth = 1.5f;

    [Header("Ground Detection")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.3f;
    public LayerMask groundLayer;

    // Internal state
    private CharacterController _controller;
    private Vector3 _velocity;
    private Vector3 _moveDirection;
    private bool _isGrounded;
    private bool _canDoubleJump;
    private bool _isSprinting = false;
    private float _currentSpeed;
    private bool _hasJumped = false;
    private bool _movementFrozen = false;
    private bool _justDoubleJumped = false;
    private bool _isGliding = false;
    private Vector3 _lastGroundedPosition;
    private Quaternion _lastGroundedRotation;
    private float _coyoteTimer = 0f;
    private bool _wasGrounded = false;
    private bool _isOnEdge = false;

    // Vertical look state
    private float _verticalLookAngle = 0f;
    private float _recentreTimer = 0f;
    private bool _isLooking = false;

    // Input values
    private Vector2 _moveInput;
    private Vector2 _lookInput;
    private bool _lookFromMouse;        // true when the last Look input came from the mouse
    private float _lookScale = 1f;      // "Look Sensitivity" from the menu (1 = 100%)
    private bool _jumpPressed;

    void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _currentSpeed = moveSpeed;

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Update()
    {
        // Paused: the mouse must not turn the character behind the menu.
        if (PauseManager.GameplayInputBlocked) return;

        bool keyboardSprint = Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed;
        bool gamepadSprint = Gamepad.current != null && Gamepad.current.rightTrigger.isPressed;
        _isSprinting = keyboardSprint || gamepadSprint;

        HandleRotation();

        if (_isGliding)
        {
            HandleGlide();
        }
        else if (!_movementFrozen)
        {
            CheckGrounded();
            CheckEdge();
            HandleMovement();
            HandleJump();
            ApplyGravity();
            ApplyMovement();
        }
    }

    // -------------------------------------------------------------------------
    // Glide entry / exit
    // -------------------------------------------------------------------------
    public void StartGlide()
    {
        _isGliding = true;
        _movementFrozen = false;
        _velocity = Vector3.zero;
        _jumpPressed = false;
        // The LevelStart animation is handled by PlayerAnimatorController.ResetLevelStart()
    }

    public void EndGlide()
    {
        _isGliding = false;
    }

    public bool IsGliding => _isGliding;

    // -------------------------------------------------------------------------
    // Input Callbacks
    // -------------------------------------------------------------------------
    public void FreezeMovement(bool freeze)
    {
        _movementFrozen = freeze;
        _jumpPressed = false;   // forget jumps pressed before the freeze / hand-over
    }

    public void OnMove(InputValue value)
    {
        _moveInput = value.Get<Vector2>();
    }

    public void OnLook(InputValue value)
    {
        _lookInput = value.Get<Vector2>();
    }

    void OnEnable()
    {
        _lookScale = Mathf.Clamp(PlayerPrefs.GetInt(StartScreen.PREF_LOOK, 100), 25, 300) / 100f;
    }

    public void OnJump(InputValue value)
    {
        // A also confirms menus and "Press A to GO!". Don't remember it as a jump
        // while paused or while the player is frozen on the results screen.
        if (value.isPressed && !_movementFrozen && !PauseManager.GameplayInputBlocked)
            _jumpPressed = true;
    }

    public void EnableMovement(bool enabled)
    {
        this.enabled = enabled;
    }

    // -------------------------------------------------------------------------
    // Rotation
    // -------------------------------------------------------------------------
    void HandleRotation()
    {
        // Mouse or stick? Ask the gamepad directly: if the right stick is pushed,
        // it's the stick; otherwise the look input came from the mouse.
        _lookFromMouse = !(Gamepad.current != null && Gamepad.current.rightStick.ReadValue().sqrMagnitude > 0.01f);

        // Horizontal — rotates the character
        if (Mathf.Abs(_lookInput.x) > 0.1f)
        {
            bool isMouse = _lookFromMouse;
            float sensitivity = (isMouse ? mouseSensitivity : rotationSpeed * 100f * Time.deltaTime) * _lookScale;
            float rotationAmount = _lookInput.x * sensitivity;
            transform.Rotate(Vector3.up, rotationAmount);
        }

        // Vertical — tilts camera up/down with auto recentre
        if (Mathf.Abs(_lookInput.y) > 0.1f)
        {
            bool isMouse = _lookFromMouse;
            float sensitivity = (isMouse ? mouseSensitivity : verticalLookSpeed * 100f * Time.deltaTime) * _lookScale;

            _verticalLookAngle -= _lookInput.y * sensitivity;
            _verticalLookAngle = Mathf.Clamp(_verticalLookAngle, -verticalLookLimit, verticalLookLimit);

            // Reset recentre timer while actively looking
            _recentreTimer = 0f;
            _isLooking = true;
        }
        else
        {
            // Stick released — start counting toward recentre
            if (_isLooking)
            {
                _recentreTimer += Time.deltaTime;

                // After delay — smoothly spring back to centre
                if (_recentreTimer >= recentreDelay)
                {
                    _verticalLookAngle = Mathf.Lerp(
                        _verticalLookAngle,
                        0f,
                        recentreSpeed * Time.deltaTime
                    );

                    // Close enough — snap to centre
                    if (Mathf.Abs(_verticalLookAngle) < 0.1f)
                    {
                        _verticalLookAngle = 0f;
                        _isLooking = false;
                        _recentreTimer = 0f;
                    }
                }
            }
        }

        // Apply vertical rotation to camera root
        if (cameraRoot != null)
            cameraRoot.localRotation = Quaternion.Euler(_verticalLookAngle, 0f, 0f);
    }

    // -------------------------------------------------------------------------
    // Movement
    // -------------------------------------------------------------------------
    void HandleMovement()
    {
        Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right   = Vector3.ProjectOnPlane(transform.right,   Vector3.up).normalized;

        Vector3 targetDirection = (forward * _moveInput.y + right * _moveInput.x).normalized;

        float targetSpeed = _isSprinting ? sprintSpeed : moveSpeed;
        _currentSpeed = Mathf.MoveTowards(_currentSpeed, targetSpeed, acceleration * Time.deltaTime * 10f);

        float blendSpeed = targetDirection.magnitude > 0.1f ? acceleration : deceleration;
        _moveDirection = Vector3.Lerp(_moveDirection, targetDirection * _currentSpeed, blendSpeed * Time.deltaTime);
    }

    // -------------------------------------------------------------------------
    // Ground Check
    // -------------------------------------------------------------------------

    void CheckGrounded()
    {
        // Larger radius on slopes + extra downward check for slope detection
        _isGrounded = Physics.CheckSphere(
            groundCheck.position,
            groundCheckRadius,
            groundLayer
        );

        // Extra raycast straight down for slope surfaces
        if (!_isGrounded)
        {
            RaycastHit hit;
            if (Physics.Raycast(groundCheck.position, Vector3.down, out hit, 0.3f, groundLayer))
                _isGrounded = true;
        }

        if (_isGrounded && _velocity.y < 0f)
        {
            _velocity.y = -2f;
            _hasJumped = false;
            _canDoubleJump = true;
            _lastGroundedPosition = transform.position;
            _lastGroundedRotation = transform.rotation;
        }

        if (_isGrounded)
        {
            _coyoteTimer = 0f;
            _wasGrounded = true;
        }
        else
        {
            if (_wasGrounded && !_hasJumped)
                _coyoteTimer = coyoteTime;
            else
                _coyoteTimer = Mathf.Max(0f, _coyoteTimer - Time.deltaTime);
            _wasGrounded = false;
        }
    }

    // -------------------------------------------------------------------------
    // Edge Detection
    // -------------------------------------------------------------------------
    void CheckEdge()
    {
        if (!_isGrounded || _hasJumped || _isGliding)
        {
            _isOnEdge = false;
            return;
        }

        Vector3 origin = groundCheck.position + transform.forward * edgeCheckDistance;
        bool hitGround = Physics.Raycast(origin, Vector3.down, edgeCheckDepth, groundLayer);
        bool onEdge = !hitGround;

        _isOnEdge = onEdge;
    }

    // -------------------------------------------------------------------------
    // Jump & Double Jump
    // -------------------------------------------------------------------------
    void HandleJump()
    {
        if (!_jumpPressed)
            return;

        _jumpPressed = false;

        if ((_isGrounded || _coyoteTimer > 0f) && !_hasJumped)
        {
            _velocity.y = JumpVelocity(jumpHeight);
            _canDoubleJump = true;
            _hasJumped = true;
            _coyoteTimer = 0f;
        }
        else if (_canDoubleJump)
        {
            _velocity.y = JumpVelocity(doubleJumpHeight);
            _canDoubleJump = false;
            _justDoubleJumped = true;
        }
    }

    float JumpVelocity(float height)
    {
        return Mathf.Sqrt(2f * Mathf.Abs(gravity) * height);
    }

    // -------------------------------------------------------------------------
    // Gravity
    // -------------------------------------------------------------------------
    void ApplyGravity()
    {
        if (_isGrounded)
            return;

        float gravityScale = _velocity.y < 0f ? floatyFallMultiplier : 1f;
        _velocity.y += gravity * gravityScale * Time.deltaTime;
    }

    // -------------------------------------------------------------------------
    // Final Move
    // -------------------------------------------------------------------------
    void ApplyMovement()
    {
        if (!_controller.enabled) return;

        Vector3 motion = _moveDirection + Vector3.up * _velocity.y;
        _controller.Move(motion * Time.deltaTime);
    }

    // -------------------------------------------------------------------------
    // Glide movement — steerable slow descent, ends on ground contact
    // -------------------------------------------------------------------------
    void HandleGlide()
    {
        if (!_controller.enabled) return;

        CheckGrounded();

        if (_isGrounded)
        {
            _isGliding = false;
            _velocity.y = -2f;
            return;
        }

        Vector3 forward    = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 right      = Vector3.ProjectOnPlane(transform.right,   Vector3.up).normalized;
        Vector3 horizontal = (forward * _moveInput.y + right * _moveInput.x).normalized * glideHorizontalSpeed;

        _controller.Move((horizontal + Vector3.down * glideDescentSpeed) * Time.deltaTime);
    }

    // -------------------------------------------------------------------------
    // Debug Gizmos
    // -------------------------------------------------------------------------
    void OnDrawGizmosSelected()
    {
        if (groundCheck == null) return;
        Gizmos.color = Color.green;
        Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);

        Gizmos.color = Color.yellow;
        Vector3 edgeOrigin = groundCheck.position + transform.forward * edgeCheckDistance;
        Gizmos.DrawLine(edgeOrigin, edgeOrigin + Vector3.down * edgeCheckDepth);
    }

    // Public access for AnimatorController
    public float CurrentSpeed => _currentSpeed;
    public float SprintSpeed => sprintSpeed;
    public bool IsGrounded => _isGrounded;
    public bool HasJumped => _hasJumped;
    public bool IsOnEdge => _isOnEdge;
    public Vector3 LastGroundedPosition => _lastGroundedPosition;
    public Quaternion LastGroundedRotation => _lastGroundedRotation;

    public void ResetGroundedState()
    {
        _isGrounded = false;
    }

    public bool IsApproachingGround(float lookAheadDistance)
    {
        if (!_isGliding) return false;
        return Physics.Raycast(groundCheck.position, Vector3.down, lookAheadDistance, groundLayer);
    }

    public bool ConsumeDoubleJump()
    {
        if (_justDoubleJumped)
        {
            _justDoubleJumped = false;
            return true;
        }
        return false;
    }

    public Vector2 MoveInput => _moveInput;
}
