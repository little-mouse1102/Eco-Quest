using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(CapsuleCollider2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("移动参数（Step 2）")]
        [SerializeField] private float moveSpeed = 4f; // 来源：Step 2 玩家控制器要求
        [SerializeField] private float jumpForce = 11f; // 来源：Step 2 玩家控制器要求
        [SerializeField] private float climbSpeed = 3f; // 来源：Step 2 玩家控制器要求
        [SerializeField] private float gravityScale = 3f; // 来源：Step 2 物理设置要求
        [SerializeField] private float ladderGravityScale = 0f; // 来源：Step 2 梯子逻辑要求；爬梯时关闭重力
        [SerializeField] private float coyoteTime = 0.1f; // 来源：Step 2 玩家控制器要求
        [SerializeField] private float jumpBufferTime = 0.1f; // 来源：Step 2 玩家控制器要求

        [Header("地面检测（Step 2）")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private float groundCheckRadius = 0.15f; // 来源：Step 2 玩家控制器要求

        [Header("运行时状态")]
        [SerializeField] private bool isGrounded;
        [SerializeField] private bool isOnLadder;

        private Rigidbody2D rb;
        private CapsuleCollider2D capsuleCollider;
        private LayerMask groundMask;
        private int ladderLayer = -1;
        private float horizontalInput;
        private float verticalInput;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private Vector3 initialScale;

        public bool IsFacingRight { get; private set; } = true;
        public bool IsGrounded => isGrounded;
        public bool IsOnLadder => isOnLadder;
        public float VerticalSpeed => rb != null ? rb.velocity.y : 0f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            capsuleCollider = GetComponent<CapsuleCollider2D>();
            initialScale = transform.localScale;

            rb.gravityScale = gravityScale;
            rb.freezeRotation = true;

            int playerLayer = LayerMask.NameToLayer("Player");
            if (playerLayer >= 0)
            {
                SetLayerRecursively(transform, playerLayer);
            }
            else
            {
                Debug.LogError("EcoQuest requires a layer named 'Player'.", this);
            }

            // Player is a built-in tag. CompareTag keeps the identity check tag-based.
            if (!CompareTag("Player"))
            {
                gameObject.tag = "Player";
            }

            int groundLayer = LayerMask.NameToLayer("Ground");
            if (groundLayer >= 0)
            {
                groundMask = 1 << groundLayer;
            }
            else
            {
                Debug.LogError("EcoQuest requires a layer named 'Ground'.", this);
            }

            ladderLayer = LayerMask.NameToLayer("Ladder");
            if (ladderLayer < 0)
            {
                Debug.LogError("EcoQuest requires a layer named 'Ladder'.", this);
            }

            if (groundCheck == null)
            {
                Debug.LogError("Assign GroundCheck on the Player prefab.", this);
            }
        }

        private void Update()
        {
            horizontalInput = Input.GetAxisRaw("Horizontal");
            verticalInput = Input.GetAxisRaw("Vertical");

            if (horizontalInput > 0f)
            {
                SetFacingDirection(true);
            }
            else if (horizontalInput < 0f)
            {
                SetFacingDirection(false);
            }

            if (isGrounded)
            {
                coyoteTimer = coyoteTime;
            }
            else
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - Time.deltaTime);
            }

            if (Input.GetKeyDown(KeyCode.Space))
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);
            }

            if (isOnLadder && Input.GetKeyDown(KeyCode.Space))
            {
                StopClimbing();
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
            }
            else if (!isOnLadder && jumpBufferTimer > 0f && (isGrounded || coyoteTimer > 0f))
            {
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
            }
        }

        private void FixedUpdate()
        {
            if (groundCheck != null)
            {
                isGrounded = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundMask) != null;
            }

            float targetVerticalSpeed = isOnLadder ? verticalInput * climbSpeed : rb.velocity.y;
            rb.velocity = new Vector2(horizontalInput * moveSpeed, targetVerticalSpeed);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (ladderLayer >= 0 && other.gameObject.layer == ladderLayer)
            {
                StartClimbing();
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (ladderLayer >= 0 && other.gameObject.layer == ladderLayer)
            {
                StopClimbing();
            }
        }

        private void StartClimbing()
        {
            isOnLadder = true;
            rb.gravityScale = ladderGravityScale;
            rb.velocity = new Vector2(rb.velocity.x, 0f);
        }

        private void StopClimbing()
        {
            isOnLadder = false;
            rb.gravityScale = gravityScale;
        }

        private void SetFacingDirection(bool facesRight)
        {
            IsFacingRight = facesRight;
            Vector3 scale = initialScale;
            scale.x = Mathf.Abs(initialScale.x) * (IsFacingRight ? 1f : -1f);
            transform.localScale = scale;
        }

        private static void SetLayerRecursively(Transform current, int layer)
        {
            current.gameObject.layer = layer;
            for (int i = 0; i < current.childCount; i++)
            {
                SetLayerRecursively(current.GetChild(i), layer);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (groundCheck == null)
            {
                return;
            }

            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(groundCheck.position, groundCheckRadius);
        }
    }
}
