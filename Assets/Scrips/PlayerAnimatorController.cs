using UnityEngine;

/// <summary>
/// Reads movement and jump state from PlayerController
/// and feeds it into the Animator to drive character animations.
/// Attach this script to the same object as your PlayerController (the Player root).
/// Generic rig version with 2D Blend Tree support for strafing.
/// Starts gameplay music on first landing.
/// </summary>
public class PlayerAnimatorController : MonoBehaviour
{
    [Header("References")]
    public Animator characterAnimator;

    [Header("Ground Detection")]
    public Transform groundCheck;
    public float groundCheckRadius = 0.3f;
    public LayerMask groundLayer;

    [Header("Settings")]
    public float animationDampTime = 0.05f;
    public float maxMoveSpeed = 12f;
    public float landAnticipationDistance = 1.5f;

    [Header("Glide Lean")]
    public float maxLeanAngle = 15f;
    public float leanSpeed = 5f;

    // Cached references
    private CharacterController _characterController;
    private Transform _playerTransform;

    // Animator parameter IDs (static so they are ready even if another
    // script's Awake calls into us before our own Awake has run)
    private static readonly int _speedHash        = Animator.StringToHash("Speed");
    private static readonly int _strafeSpeedHash  = Animator.StringToHash("StrafeSpeed");
    private static readonly int _isJumpingHash    = Animator.StringToHash("IsJumping");
    private static readonly int _doubleJumpHash   = Animator.StringToHash("SomersaultJump");
    private static readonly int _isGlidingHash    = Animator.StringToHash("IsGliding");
    private static readonly int _landTriggerHash  = Animator.StringToHash("Land");
    private static readonly int _isOnEdgeHash     = Animator.StringToHash("IsOnEdge");
    private static readonly int _isLevelStartHash = Animator.StringToHash("IsLevelStart");

    // Name of the LevelStart state in all four PlayerAnimator_* controllers
    private const string LevelStartState = "root_LevelStart";

    // Internal state
    private bool _wasGrounded = true;
    private bool _wasGliding = false;
    private bool _landTriggered = false;
    private PlayerController _playerController;
    private int _doubleJumpCounter = 0;
    private int _doubleJumpThreshold;
    private float _airborneTime = 0f;
    private const float AirborneAnimThreshold = 0.3f;
    private bool _prevHasJumped = false;
    private float _currentLeanAngle = 0f;
    private Quaternion _meshBaseRotation;
    private bool _levelStartDone = false;
    private bool _hasStartedMusic = false;
    private bool _awake = false;

    // Only true when animator exists, has a controller, and is on an active object
    bool AnimatorReady => characterAnimator != null 
        && characterAnimator.runtimeAnimatorController != null
        && characterAnimator.gameObject.activeInHierarchy;

    void Awake()
    {
        _characterController = GetComponent<CharacterController>();
        _playerTransform = transform;
        _playerController = GetComponent<PlayerController>();
        if (_playerController == null)
            Debug.LogError("PlayerAnimatorController: PlayerController not found on this GameObject!");

        _meshBaseRotation = characterAnimator != null
            ? characterAnimator.transform.localRotation
            : Quaternion.identity;

        _doubleJumpThreshold = Random.Range(3, 5);
        _awake = true;

        if (AnimatorReady)
            characterAnimator.SetBool(_isLevelStartHash, true);
    }

    void Update()
    {
        if (!AnimatorReady) return;

        UpdateMovementParameters();
        UpdateJumpParameter();

        if (_playerController != null)
            characterAnimator.SetBool(_isOnEdgeHash, _playerController.IsOnEdge);

        bool isGliding = _playerController != null && _playerController.IsGliding;

        if (!_levelStartDone && isGliding)
        {
            _levelStartDone = true;
            characterAnimator.SetBool(_isLevelStartHash, false);
        }

        // Safety net: if for any reason we missed the gliding-start (build timing
        // differs from editor), also clear LevelStart when the player is grounded.
        if (!_levelStartDone && _playerController != null && _playerController.IsGrounded)
        {
            _levelStartDone = true;
            characterAnimator.SetBool(_isLevelStartHash, false);
        }

        if (isGliding && !_landTriggered && _playerController != null
            && _playerController.IsApproachingGround(landAnticipationDistance))
        {
            _landTriggered = true;
            characterAnimator.SetBool(_isGlidingHash, false);
            characterAnimator.SetTrigger(_landTriggerHash);
        }
        else if (!_landTriggered)
        {
            characterAnimator.SetBool(_isGlidingHash, isGliding);
        }

        if (_wasGliding && !isGliding)
        {
            characterAnimator.SetBool(_isJumpingHash, false);
            characterAnimator.ResetTrigger(_doubleJumpHash);
            _airborneTime = 0f;
            _wasGrounded = true;
            if (!_landTriggered)
            {
                characterAnimator.SetBool(_isGlidingHash, false);
                characterAnimator.SetTrigger(_landTriggerHash);
            }
            _landTriggered = false;
        }
        _wasGliding = isGliding;

        if (_playerController != null && _playerController.ConsumeDoubleJump())
        {
            _doubleJumpCounter++;
            if (_doubleJumpCounter >= _doubleJumpThreshold)
            {
                characterAnimator.SetTrigger(_doubleJumpHash);
                _doubleJumpCounter = 0;
                _doubleJumpThreshold = Random.Range(3, 5);
            }
        }
    }

    // -------------------------------------------------------------------------
    // Movement — drives the 2D Blend Tree
    // -------------------------------------------------------------------------
    void UpdateMovementParameters()
    {
        Vector3 velocity = _characterController.velocity;
        velocity.y = 0f;

        Vector3 localVelocity = _playerTransform.InverseTransformDirection(velocity);

        float forwardSpeed = Mathf.Clamp(localVelocity.z / maxMoveSpeed, -1f, 1f);
        float strafeSpeed  = Mathf.Clamp(localVelocity.x / maxMoveSpeed, -1f, 1f);

        characterAnimator.SetFloat(_speedHash,       forwardSpeed, animationDampTime, Time.deltaTime);
        characterAnimator.SetFloat(_strafeSpeedHash, strafeSpeed,  animationDampTime, Time.deltaTime);
    }

    // -------------------------------------------------------------------------
    // Glide lean
    // -------------------------------------------------------------------------
    void LateUpdate()
    {
        if (!AnimatorReady || _playerController == null) return;

        float targetLean = _playerController.IsGliding
            ? -_playerController.MoveInput.x * maxLeanAngle
            : 0f;

        _currentLeanAngle = Mathf.Lerp(_currentLeanAngle, targetLean, leanSpeed * Time.deltaTime);

        characterAnimator.transform.localRotation =
            _meshBaseRotation * Quaternion.Euler(0f, 0f, _currentLeanAngle);
    }

    // -------------------------------------------------------------------------
    // Jump — drives Jump animation
    // -------------------------------------------------------------------------
    void UpdateJumpParameter()
    {
        bool isGrounded = _playerController != null
            ? _playerController.IsGrounded
            : Physics.CheckSphere(groundCheck.position, groundCheckRadius, groundLayer);

        if (isGrounded)
        {
            _airborneTime = 0f;
            _prevHasJumped = false;

            if (!_wasGrounded)
            {
                characterAnimator.SetBool(_isJumpingHash, false);
                characterAnimator.ResetTrigger(_doubleJumpHash);

                if (!_hasStartedMusic && MusicManager.Instance != null)
                {
                    _hasStartedMusic = true;
                    MusicManager.Instance.StartGameplayMusic();
                }
            }
        }
        else
        {
            _airborneTime += Time.deltaTime;

            bool hasJumped = _playerController != null && _playerController.HasJumped;

            if (!_prevHasJumped && hasJumped && _levelStartDone)
                characterAnimator.SetBool(_isJumpingHash, true);

            if (!characterAnimator.GetBool(_isJumpingHash)
                && _airborneTime >= AirborneAnimThreshold
                && !(_playerController != null && _playerController.IsGliding)
                && _levelStartDone)
                characterAnimator.SetBool(_isJumpingHash, true);

            _prevHasJumped = hasJumped;
        }

        _wasGrounded = isGrounded;
    }

    // -------------------------------------------------------------------------
    // LevelStart: this script is the ONLY place that writes IsLevelStart or
    // plays the root_LevelStart state. Other scripts call ResetLevelStart()
    // or SkipLevelStart() instead.
    // -------------------------------------------------------------------------

    /// <summary>
    /// Called by CharacterSelector when the character is swapped.
    /// Puts the old mesh's glide lean back and switches to the new animator.
    /// </summary>
    public void SetAnimator(Animator anim)
    {
        // Only after our own Awake has stored the base rotation
        if (_awake && characterAnimator != null && characterAnimator != anim)
            characterAnimator.transform.localRotation = _meshBaseRotation;

        characterAnimator = anim;
        _currentLeanAngle = 0f;
    }

    /// <summary>
    /// Called by TurnManager at the start of each turn to re-arm the LevelStart animation.
    /// Resets the done-flag so the next glide correctly exits LevelStart.
    /// </summary>
    public void ResetLevelStart()
    {
        _levelStartDone = false;
        _landTriggered = false;
        _wasGliding = false;
        _airborneTime = 0f;
        _prevHasJumped = false;

        if (AnimatorReady)
        {
            characterAnimator.SetBool(_isLevelStartHash, true);
            // Restart the LevelStart clip from frame 0 (moved here from
            // PlayerController.StartGlide so only this script touches it)
            characterAnimator.Play(LevelStartState, 0, 0f);
            characterAnimator.SetBool(_isJumpingHash, false);
            characterAnimator.SetBool(_isGlidingHash, false);
            // Zero the blend tree so run/strafe clips don't bleed through LevelStart
            characterAnimator.SetFloat(_speedHash, 0f);
            characterAnimator.SetFloat(_strafeSpeedHash, 0f);
        }
    }

    /// <summary>
    /// Called for turn 2+ players who teleport to spawn instead of gliding in.
    /// Turns LevelStart off so they go straight to Locomotion.
    /// </summary>
    public void SkipLevelStart()
    {
        _levelStartDone = true;
        if (AnimatorReady)
            characterAnimator.SetBool(_isLevelStartHash, false);
    }
}
