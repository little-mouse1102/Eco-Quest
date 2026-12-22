using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Animator))]
    [RequireComponent(typeof(PlayerController))]
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class PlayerAnimator : MonoBehaviour
    {
        [Header("必需组件")]
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerController playerController;
        [SerializeField] private Rigidbody2D rb;

        [Header("动画参数阈值")]
        [SerializeField] private float speedThreshold = 0.1f; // 来源：Step 2 动画过渡要求

        private static readonly int SpeedHash = Animator.StringToHash("Speed");
        private static readonly int IsGroundedHash = Animator.StringToHash("IsGrounded");
        private static readonly int VerticalSpeedHash = Animator.StringToHash("VerticalSpeed");
        private static readonly int OnLadderHash = Animator.StringToHash("OnLadder");
        private static readonly int CollectHash = Animator.StringToHash("Collect");
        private static readonly int CollectWalkReadyHash = Animator.StringToHash("CollectWalkReady");
        private const float MovingCollectSeconds = .15f;

        [SerializeField] private Sprite pushingPose;
        public Sprite PushingPose => pushingPose;   // used by the tutorial preview so its pose matches the level
        private SpriteRenderer playerSprite;
        private Sprite standingPose;
        private bool showingPushPose;
        private Sprite celebratePose;
        private bool celebrating;

        private void LateUpdate()
        {
            if (celebrating) return;
            if (pushingPose == null || playerSprite == null) return;
            if (playerController.IsPushing && playerController.IsGrounded)
            {
                if (!showingPushPose) standingPose = playerSprite.sprite;
                showingPushPose = true;
                playerSprite.sprite = pushingPose;
            }
            else if (showingPushPose)
            {
                showingPushPose = false;
                if (playerSprite.sprite == pushingPose) playerSprite.sprite = standingPose;
            }
        }

        private void Awake()
        {
            playerSprite = GetComponent<SpriteRenderer>();
            if (animator == null) animator = GetComponent<Animator>();
            if (playerController == null) playerController = GetComponent<PlayerController>();
            if (rb == null) rb = GetComponent<Rigidbody2D>();
        }

        private void Update()
        {
            if (animator == null || playerController == null || rb == null)
            {
                return;
            }
            if (celebrating) return;

            float horizontalSpeed = Mathf.Abs(rb.velocity.x);
            animator.SetFloat(SpeedHash, horizontalSpeed > speedThreshold ? horizontalSpeed : 0f);
            animator.SetBool(IsGroundedHash, playerController.IsGrounded);
            animator.SetFloat(VerticalSpeedHash, playerController.VerticalSpeed);
            animator.SetBool(OnLadderHash, playerController.IsOnLadder);
            // Cancel a queued pickup cue when motion takes priority (including same-frame jump).
            if (!playerController.IsGrounded || playerController.IsOnLadder) animator.ResetTrigger(CollectHash);
            // Use time in the current Collect state, not time since any queued trigger.
            // A player who starts moving after the brief cue can leave on the next evaluation.
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            animator.SetBool(CollectWalkReadyHash, state.shortNameHash == CollectHash &&
                state.normalizedTime * state.length >= MovingCollectSeconds);
            // Climbing: the legs only change while moving up or down (key pressed), like walking
            animator.speed = playerController.IsOnLadder && Mathf.Abs(playerController.VerticalSpeed) < speedThreshold ? 0f : 1f;
        }

        public void Celebrate()
        {
            // Kept under Resources so all four levels share one pose without per-scene wiring.
            if (celebratePose == null)
                celebratePose = Resources.Load<Sprite>("Characters/Tayin_Celebrate");
            if (celebratePose == null) return;

            celebrating = true;
            if (animator != null) animator.enabled = false;
            if (playerSprite != null) playerSprite.sprite = celebratePose;
        }

        public void PlayCollectAnimation()
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            // Picking up an item still succeeds; only suppress its pose in the air.
            if (celebrating || playerController == null || !playerController.IsGrounded || playerController.IsOnLadder) return;
            animator.SetTrigger(CollectHash);
        }
    }
}
