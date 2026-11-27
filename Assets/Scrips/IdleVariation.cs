using UnityEngine;

/// <summary>
/// Randomly triggers a second idle animation after the character
/// has been standing still for a random amount of time.
/// Attach to the Player root object.
/// </summary>
public class IdleVariation : MonoBehaviour
{
    [Header("References")]
    public Animator characterAnimator;  // Drag o_Ossel here

    [Header("Timing")]
    public float minIdleTime = 2f;
    public float maxIdleTime = 5f;

    [Header("Settings")]
    public float speedThreshold = 0.1f;

    // Internal state
    private float _idleTimer = 0f;
    private float _nextVariationTime;
    private bool _isPlayingVariation = false;

    // Animator parameter IDs
    private int _speedHash;
    private int _strafeSpeedHash;
    private int _idleVariationHash;

    void Awake()
    {
        _speedHash         = Animator.StringToHash("Speed");
        _strafeSpeedHash   = Animator.StringToHash("StrafeSpeed");
        _idleVariationHash = Animator.StringToHash("IdleVariation");

        PickNextVariationTime();
    }

    void Update()
    {
        if (characterAnimator == null) return;

        // Check if character is idle
        float speed       = Mathf.Abs(characterAnimator.GetFloat(_speedHash));
        float strafeSpeed = Mathf.Abs(characterAnimator.GetFloat(_strafeSpeedHash));
        bool isIdle       = speed < speedThreshold && strafeSpeed < speedThreshold;

        // Get current animator state
        AnimatorStateInfo stateInfo = characterAnimator.GetCurrentAnimatorStateInfo(0);
        bool isInLocomotion = stateInfo.IsName("Locomotion");
        bool isInVariation  = stateInfo.IsName("IdleVariation");

        // If variation just finished — reset and pick new timer
        if (_isPlayingVariation && isInLocomotion)
        {
            _isPlayingVariation = false;
            _idleTimer = 0f;
            PickNextVariationTime();
        }

        // Count up while idle and in Locomotion state
        if (isIdle && isInLocomotion && !_isPlayingVariation)
        {
            _idleTimer += Time.deltaTime;

            if (_idleTimer >= _nextVariationTime)
                TriggerVariation();
        }

        // Reset timer if player starts moving
        if (!isIdle && !isInVariation)
        {
            _idleTimer = 0f;
            _isPlayingVariation = false;
            PickNextVariationTime();
        }
    }

    void TriggerVariation()
    {
        characterAnimator.SetTrigger(_idleVariationHash);
        _isPlayingVariation = true;
        _idleTimer = 0f;
    }

    void PickNextVariationTime()
    {
        _nextVariationTime = Random.Range(minIdleTime, maxIdleTime);
    }
}
