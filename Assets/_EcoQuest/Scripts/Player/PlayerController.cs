using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(Rigidbody2D))]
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

        [SerializeField] private Collider2D levelLadderTop;
        [SerializeField] private bool solidLadderOpening;
        private readonly RaycastHit2D[] floorHits = new RaycastHit2D[4];
        private readonly Collider2D[] mountOverlaps = new Collider2D[4];
        private readonly Collider2D[] footHits = new Collider2D[4];
        [SerializeField] private Collider2D secondLadder;
        [SerializeField] private Collider2D secondLadderTop;
        
        private Collider2D nearbyLadder;
        private Collider2D ignoredLadderTop;
        [SerializeField] private Collider2D cratePlatform;
        [SerializeField] private Collider2D cloudLift;
        private float liftSpeed;
        private const float CrateSpeed = 1.45f;
        private float crateEdgeSupportTime;
        private const float CrateEdgeGrace = .08f;
        private const float DryCrateEdgeSlipSpeed = 1.25f;
        private readonly List<Collider2D> edgesBeingCleared = new List<Collider2D>(2);
        private FloatingCrate crate;
        private float runwayAirborneGripTime;
        private const float RunwayAirborneGripSeconds = .4f;
        private Collider2D LadderTop => secondLadder != null && nearbyLadder == secondLadder
            ? secondLadderTop : levelLadderTop;
        public bool IsPushing => crate != null;

        public void ToggleCrate(FloatingCrate value)
        {
            if (crate == value) { ReleaseCrate(); return; }
            if (!isGrounded || isOnLadder || !value.CanPushFrom(bodyCollider)) return;
            crate = value;
            runwayAirborneGripTime = 0f;
            SetFacingDirection(value.SideFrom(rb.position.x) > 0f);
        }

        public void ReleaseCrate()
        {
            if (crate != null) crate.Push(0f);
            crate = null;
            runwayAirborneGripTime = 0f;
        }

        private void UpdateCrateGrip()
        {
            if (crate == null) return;
            if (!crate.CanPushFrom(bodyCollider)) { ReleaseCrate(); return; }
            if (isGrounded) { runwayAirborneGripTime = 0f; return; }
            // Keep an existing grip across a short step down beside the L4 runway crate.
            // Jumping and climbing still release through their normal input paths.
            if (isOnLadder || rb.velocity.y > .1f || !crate.TryGetComponent<CrateRunway>(out _))
            { ReleaseCrate(); return; }
            runwayAirborneGripTime += Time.fixedDeltaTime;
            if (runwayAirborneGripTime > RunwayAirborneGripSeconds) ReleaseCrate();
        }

        private void IgnoreLadderTop(Collider2D top)
        {
            if (ignoredLadderTop != null && ignoredLadderTop != top)
                Physics2D.IgnoreCollision(bodyCollider, ignoredLadderTop, false);
            ignoredLadderTop = top;
            Physics2D.IgnoreCollision(bodyCollider, top, true);
        }

        private void RestoreLadderCollision()
        {
            if (ignoredLadderTop == null) return;
            Physics2D.IgnoreCollision(bodyCollider, ignoredLadderTop, false);
            ignoredLadderTop = null;
        }
        private Rigidbody2D rb;
        private Collider2D bodyCollider;
        private LayerMask groundMask;
        private int ladderLayer = -1;
        private float horizontalInput;
        private float verticalInput;
        private float coyoteTimer;
        private float jumpBufferTimer;
        private Vector3 initialScale;

        // Read-only movement settings and successful take-offs for Ashi.
        internal float RunSpeed => moveSpeed;
        internal Collider2D CratePlatform => cratePlatform;
        internal float JumpSpeed => jumpForce;
        internal float GravityScale => gravityScale;
        internal float EdgeGrace => coyoteTime;
        internal float JumpBuffer => jumpBufferTime;
        internal uint JumpSequence { get; private set; }

        public bool IsFacingRight { get; private set; } = true;
        public bool IsGrounded => isGrounded;
        public bool IsOnLadder => isOnLadder;
        public float VerticalSpeed => rb != null ? rb.velocity.y : 0f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<Collider2D>();
            // The collider sits on the physics skin above the floor while the sprite
            // feet are drawn at the collider bottom. Raise the collider relative to
            // the root so the visual character stands that same small distance lower.
            if (bodyCollider is BoxCollider2D playerBox)
            {
                float scaleY = Mathf.Max(.0001f, Mathf.Abs(bodyCollider.transform.lossyScale.y));
                playerBox.offset += new Vector2(0f, .015f / scaleY);
            }
            if (cloudLift != null)
            {
                var rail = cloudLift.GetComponent<RailMotion>();
                if (rail == null && cloudLift.TryGetComponent(out RopeBalance deck)) rail = deck.Carrier;
                if (rail != null) liftSpeed = rail.TravelSpeed;
            }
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

            if (levelLadderTop != null) rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            if (groundCheck == null)
            {
                Debug.LogError("Assign GroundCheck on the Player prefab.", this);
            }
        }

        private void Update()
        {
            float horizontal = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float vertical = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            ApplyInput(horizontal, vertical, Input.GetKeyDown(KeyCode.Space));
        }

        private void ApplyInput(float horizontal, float vertical, bool jumpPressed)
        {
            horizontalInput = horizontal;
            verticalInput = vertical;

            if (crate != null && (jumpPressed || !crate.CanPushFrom(bodyCollider) ||
                (horizontal != 0f && horizontal != crate.SideFrom(rb.position.x))))
                ReleaseCrate();

            if (horizontalInput > 0f)
            {
                SetFacingDirection(true);
            }
            else if (horizontalInput < 0f)
            {
                SetFacingDirection(false);
            }

            if (solidLadderOpening && nearbyLadder == null && ladderLayer >= 0 && Mathf.Abs(verticalInput) > .1f)
            {
                Vector2 atFeet = new Vector2(bodyCollider.bounds.center.x, bodyCollider.bounds.min.y + .08f);
                nearbyLadder = Physics2D.OverlapPoint(atFeet, 1 << ladderLayer);
            }

            if (levelLadderTop != null && nearbyLadder != null && !isOnLadder && Mathf.Abs(verticalInput) > .1f)
            {
                Bounds ladder = nearbyLadder.bounds;
                float feet = bodyCollider.bounds.min.y;
                Collider2D top = LadderTop;
                float upper = top.bounds.max.y;
                if ((verticalInput > 0f && feet < upper - .13f) ||
                    (verticalInput < 0f && feet > ladder.min.y + .17f))
                {
                    Vector2 mount = new Vector2(ladder.center.x, rb.position.y);
                    if (solidLadderOpening)
                    {
                        if (Mathf.Abs(feet - upper) < .10f)
                            mount.y += Mathf.Max(0f, upper + .035f - feet);

                        var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
                        Vector2 center = (Vector2)bodyCollider.bounds.center + mount - rb.position;
                        int overlaps = Physics2D.OverlapBox(center, (Vector2)bodyCollider.bounds.size * .97f,
                            0f, filter, mountOverlaps);
                        if (overlaps == 0 || (overlaps == 1 && mountOverlaps[0] == top))
                        {
                            IgnoreLadderTop(top);
                            rb.position = mount;
                            StartClimbing();
                        }
                    }
                    else
                    {
                        rb.position = mount;
                        IgnoreLadderTop(top);
                        StartClimbing();
                    }
                }
            }

            if (isGrounded)
            {
                coyoteTimer = coyoteTime;
            }
            else
            {
                coyoteTimer = Mathf.Max(0f, coyoteTimer - Time.deltaTime);
            }

            if (jumpPressed)
            {
                jumpBufferTimer = jumpBufferTime;
            }
            else
            {
                jumpBufferTimer = Mathf.Max(0f, jumpBufferTimer - Time.deltaTime);
            }

            if (isOnLadder && jumpPressed)
            {
                StopClimbing();
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                JumpSequence++;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                isGrounded = false;
            }
            else if (!isOnLadder && jumpBufferTimer > 0f && (isGrounded || coyoteTimer > 0f))
            {
                
                rb.velocity = new Vector2(rb.velocity.x, jumpForce);
                JumpSequence++;
                jumpBufferTimer = 0f;
                coyoteTimer = 0f;
                isGrounded = false;
            }
        }

        

        private bool IsDryCrateDeck(Collider2D floor, Rigidbody2D deckBody)
        {
            if (floor != cratePlatform || deckBody == null ||
                deckBody.bodyType != RigidbodyType2D.Dynamic) return false;
            return !(deckBody.TryGetComponent(out FloatingCrate floatingCrate) &&
                     floatingCrate.IsFloatingSurface(floor));
        }

        private void RestoreClearedEdges(Bounds playerBounds, bool force = false)
        {
            for (int i = edgesBeingCleared.Count - 1; i >= 0; i--)
            {
                Collider2D edge = edgesBeingCleared[i];
                if (edge != null)
                {
                    Bounds deck = edge.bounds;
                    bool backAboveDeck = playerBounds.min.y >= deck.max.y &&
                        playerBounds.center.x >= deck.min.x && playerBounds.center.x <= deck.max.x;
                    bool clear = playerBounds.min.x > deck.max.x || playerBounds.max.x < deck.min.x ||
                        playerBounds.max.y < deck.min.y || playerBounds.min.y > deck.max.y + .09f;
                    // Re-enabling a fixed platform while the bodies still overlap can catch the player on its lip.
                    bool clearedCrateEdge = edge == cratePlatform && playerBounds.min.y < deck.max.y - .12f;
                    if (!force && !backAboveDeck && !clear && !clearedCrateEdge) continue;
                    Physics2D.IgnoreCollision(bodyCollider, edge, false);
                }
                edgesBeingCleared.RemoveAt(i);
            }
        }

        private readonly ContactPoint2D[] runwaySupportContacts = new ContactPoint2D[16];

        private bool HasRunwayWallSupport()
        {
            if (isOnLadder || rb.velocity.y > .1f || cratePlatform == null ||
                cratePlatform.attachedRigidbody == null ||
                !cratePlatform.attachedRigidbody.TryGetComponent<CrateRunway>(out var runway))
                return false;
            Collider2D wall = runway.SupportWall;
            if (wall == null || !wall.enabled || !wall.gameObject.activeInHierarchy ||
                Physics2D.GetIgnoreCollision(bodyCollider, wall)) return false;
            Bounds playerBounds = bodyCollider.bounds, deck = wall.bounds;
            float overlap = Mathf.Min(playerBounds.max.x, deck.max.x) -
                Mathf.Max(playerBounds.min.x, deck.min.x);
            // Actual upward wall contact establishes support; centre/width cutoffs can strand the player.
            if (overlap <= 0f ||
                playerBounds.min.y < deck.max.y - .045f ||
                playerBounds.min.y > deck.max.y + .04f) return false;
            int count = rb.GetContacts(runwaySupportContacts);
            for (int i = 0; i < count; i++)
            {
                var contact = runwaySupportContacts[i];
                if ((contact.collider == wall || contact.otherCollider == wall) &&
                    contact.normal.y >= .55f) return true;
            }
            return false;
        }
        private void FixedUpdate()
        {
            float horizontalEdgeSlide = 0f;
            if (!isOnLadder && ignoredLadderTop != null)
            {
                Bounds landing = ignoredLadderTop.bounds;
                bool approaching = rb.velocity.y > 0f && bodyCollider.bounds.max.y < landing.min.y;
                if (!approaching && !bodyCollider.bounds.Intersects(landing)) RestoreLadderCollision();
            }

            if (groundCheck != null)
            {
                if (solidLadderOpening)
                {
                    Bounds playerBounds = bodyCollider.bounds;
                    RestoreClearedEdges(playerBounds);
                    var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
                    int contacts = bodyCollider.Cast(Vector2.down, filter, floorHits, .075f);
                    isGrounded = false;
                    bool supportedByCratePlatform = false;
                    float dryCrateOverhang = playerBounds.extents.x * .18f;
                    for (int i = 0; i < contacts; i++)
                    {
                        Collider2D floor = floorHits[i].collider;
                        if (isOnLadder || floorHits[i].normal.y < .55f ||
                            Physics2D.GetIgnoreCollision(bodyCollider, floor)) continue;
                        // On the lift the character rises with the deck, even while standing still.
                        // Any real contact still carries the player, so keep grounded even when
                        // the centre is at/over the lip. Releasing the direction at the lip makes
                        // the player slide off instead of staying in the jump pose on an upward vy.
                        bool overLiftDeck = playerBounds.center.x >= floor.bounds.min.x &&
                            playerBounds.center.x <= floor.bounds.max.x;
                        if (floor == cloudLift && rb.velocity.y <= liftSpeed + .1f)
                        {
                            isGrounded = true;
                            if (!overLiftDeck && Mathf.Abs(horizontalInput) < .01f)
                                horizontalEdgeSlide = (playerBounds.center.x < floor.bounds.min.x ? -1f : 1f)
                                    * DryCrateEdgeSlipSpeed;
                            continue;
                        }
                        Bounds deck = floor.bounds;
                        Rigidbody2D deckBody = floor.attachedRigidbody;
                        bool dryCrateDeck = IsDryCrateDeck(floor, deckBody);
                        if (rb.velocity.y > .1f)
                        {
                            // Any solid dynamic/kinematic deck can carry a supported player
                            // upward (floating crate, swinging rope deck, hoist, lift).
                            // Accept only actual top contact while moving with that deck; a
                            // real jump separates faster and is rejected by the relative speed.
                            if (deckBody == null || deckBody.bodyType == RigidbodyType2D.Static ||
                                !bodyCollider.IsTouching(floor) ||
                                playerBounds.min.y < deck.max.y - .045f) continue;
                            Vector2 deckPointVelocity = deckBody.GetPointVelocity(
                                new Vector2(playerBounds.center.x, deck.max.y));
                            if (deckPointVelocity.y <= .1f ||
                                rb.velocity.y - deckPointVelocity.y > .1f) continue;
                            if (playerBounds.center.x < deck.min.x || playerBounds.center.x > deck.max.x)
                            {
                                // The collider still touches the rising deck: keep the grounded
                                // pose instead of treating the carry as a jump. With no input,
                                // slide off the edge while still grounded, then drop when contact ends.
                                if (Mathf.Abs(horizontalInput) < .01f)
                                    horizontalEdgeSlide = (playerBounds.center.x < deck.min.x ? -1f : 1f)
                                        * DryCrateEdgeSlipSpeed;
                                isGrounded = true;
                                continue;
                            }
                        }
                        if (playerBounds.center.x < deck.min.x || playerBounds.center.x > deck.max.x)
                        {
                            if (floor == cratePlatform && playerBounds.center.x > deck.max.x &&
                                crateEdgeSupportTime > 0f && playerBounds.min.y >= deck.max.y - .045f &&
                                (!dryCrateDeck || playerBounds.center.x <= deck.max.x + dryCrateOverhang))
                            {
                                isGrounded = true;
                                continue;
                            }

                            //fix
                            if (dryCrateDeck)
                            {
                                // Keep the crate solid at its edge; the foot probe handles the overhang.
                                Physics2D.IgnoreCollision(bodyCollider, floor, false);
                                edgesBeingCleared.Remove(floor);
                            }
                            else if (floor == cratePlatform && playerBounds.min.y >= deck.max.y - .045f)
                            {
                                bool leaving = (playerBounds.center.x > deck.max.x && rb.velocity.x > 0f) || (playerBounds.center.x < deck.min.x && rb.velocity.x < 0f);
                                if (leaving)
                                {
                                    Physics2D.IgnoreCollision(bodyCollider, floor, true);
                                    if (!edgesBeingCleared.Contains(floor)) edgesBeingCleared.Add(floor);
                                }
                                else
                                {
                                    Physics2D.IgnoreCollision(bodyCollider, floor, false);
                                    edgesBeingCleared.Remove(floor);
                                }
                            }
                            continue;
                        }
                        isGrounded = true;
                        supportedByCratePlatform |= floor == cratePlatform;
                    }
                    // A downward cast reports a side face when the player balances on a
                    // platform corner, so probe a thin box under the feet instead.
                    if (!isGrounded && rb.velocity.y <= .1f)
                    {
                        Vector2 probeCenter = new Vector2(playerBounds.center.x, playerBounds.min.y - .04f);
                        Vector2 probeSize = new Vector2(playerBounds.size.x + .1f, .10f);
                        int probes = Physics2D.OverlapBox(probeCenter, probeSize, 0f, filter, footHits);
                        for (int i = 0; i < probes; i++)
                        {
                            Collider2D floor = footHits[i];
                            Bounds deck = floor.bounds;
                            if (deck.max.y < playerBounds.min.y - .10f ||
                                deck.max.y > playerBounds.min.y + .04f) continue;

                            // Release the last bit of box contact when the player's centre leaves a fixed deck.
                            // Moving platforms and the crate landing retain their existing support rules.
                            Rigidbody2D deckBody = floor.attachedRigidbody;
                            bool fixedPlatform = floor is BoxCollider2D &&
                                (deckBody == null || deckBody.bodyType == RigidbodyType2D.Static);
                            bool dryCrateDeck = IsDryCrateDeck(floor, deckBody);
                            float overhang = Mathf.Max(deck.min.x - playerBounds.center.x,
                                playerBounds.center.x - deck.max.x);
                            bool beyondEdge = overhang > 0f;
                            if (fixedPlatform && beyondEdge && !isOnLadder &&
                                floor != cratePlatform && floor != ignoredLadderTop)
                            {
                                if (Mathf.Abs(horizontalInput) < .01f &&
                                    playerBounds.min.y >= deck.max.y - .045f)
                                {
                                    // Slide off the lip with collision still enabled.
                                    // Inward input remains under player control.
                                    horizontalEdgeSlide = playerBounds.center.x < deck.min.x ? -moveSpeed : moveSpeed;
                                }
                                continue;
                            }
                            if (dryCrateDeck && beyondEdge && !isOnLadder && floor != ignoredLadderTop)
                            {
                                if (Mathf.Abs(horizontalInput) < .01f &&
                                    playerBounds.min.y >= deck.max.y - .045f)
                                {
                                    // A dry crate corner stays solid; slip off gently instead of
                                    // snapping sideways or hovering with only the corner touching.
                                    float side = playerBounds.center.x < deck.min.x ? -1f : 1f;
                                    horizontalEdgeSlide = side * DryCrateEdgeSlipSpeed;
                                }
                                continue;
                            }

                            // Moving supports (the floating crate in water and the cloud lift)
                            // must not keep grounded=true once the player's centre has left
                            // the deck. No input means a gentle slide off the lip; holding a
                            // direction still leaves that direction under player control.
                            if (beyondEdge && !isOnLadder && floor != ignoredLadderTop)
                            {
                                if (Mathf.Abs(horizontalInput) < .01f &&
                                    playerBounds.min.y >= deck.max.y - .045f)
                                {
                                    float side = playerBounds.center.x < deck.min.x ? -1f : 1f;
                                    horizontalEdgeSlide = side * DryCrateEdgeSlipSpeed;
                                }
                                continue;
                            }

                            isGrounded = true;
                            break;
                        }
                    }
                    crateEdgeSupportTime = supportedByCratePlatform ? CrateEdgeGrace :
                        Mathf.Max(0f, crateEdgeSupportTime - Time.fixedDeltaTime);
                }
                else
                {
                    Collider2D ground = Physics2D.OverlapCircle(groundCheck.position, groundCheckRadius, groundMask);
                    isGrounded = ground != null && (levelLadderTop == null ||
                        (!isOnLadder && rb.velocity.y <= .1f && bodyCollider.bounds.min.y >= ground.bounds.max.y - .07f));
                }
            }

            if (!isGrounded && HasRunwayWallSupport())
            {
                isGrounded = true;
                horizontalEdgeSlide = 0f;
            }

            float targetVerticalSpeed = isOnLadder ? verticalInput * climbSpeed : rb.velocity.y;
            float targetHorizontalSpeed = horizontalInput * moveSpeed;
            if (Mathf.Abs(horizontalInput) < .01f && !isOnLadder && crate == null)
                targetHorizontalSpeed = horizontalEdgeSlide;
            if (isOnLadder && levelLadderTop != null && nearbyLadder != null)
            {
                float feet = bodyCollider.bounds.min.y;
                float top = LadderTop.bounds.max.y;
                if (verticalInput >= 0f && (solidLadderOpening || verticalInput > 0f) && feet >= top + .03f)
                {
                    StopClimbing();
                    targetVerticalSpeed = 0f;
                }
                else if (verticalInput < 0f && feet <= nearbyLadder.bounds.min.y + .10f)
                {
                    StopClimbing();
                    targetVerticalSpeed = 0f;
                }
                else if (Mathf.Abs(verticalInput) > .1f)
                {
                    targetHorizontalSpeed = 0f;
                }
            }
            if (isOnLadder) targetHorizontalSpeed = 0f;   // fix by tester:prevent horizontal movement while climbing ladder
            UpdateCrateGrip();
            if (crate != null)
            {
                targetHorizontalSpeed = horizontalInput * CrateSpeed;
                crate.Push(isGrounded ? targetHorizontalSpeed : 0f);
            }
            rb.velocity = new Vector2(targetHorizontalSpeed, targetVerticalSpeed);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (ladderLayer >= 0 && other.gameObject.layer == ladderLayer)
            {
                nearbyLadder = other;
                if (levelLadderTop == null) StartClimbing();
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (ladderLayer >= 0 && other.gameObject.layer == ladderLayer)
            {
                if (other != nearbyLadder) return;
                nearbyLadder = null;
                StopClimbing();
            }
        }

        public void ReturnTo(Vector2 position)
        {
            nearbyLadder = null;
            ReleaseCrate();
            StopClimbing();
            RestoreLadderCollision();
            RestoreClearedEdges(bodyCollider.bounds, true);
            crateEdgeSupportTime = 0f;
            rb.velocity = Vector2.zero;
            rb.position = position;
            SetFacingDirection(true);
            coyoteTimer = 0f;
            jumpBufferTimer = 0f;
        }

        private void StartClimbing()
        {
            ReleaseCrate();
            isOnLadder = true;
            rb.gravityScale = ladderGravityScale;
            rb.velocity = new Vector2(rb.velocity.x, 0f);
        }

        private void StopClimbing()
        {
            isOnLadder = false;
            if (ignoredLadderTop != null && (!solidLadderOpening || !bodyCollider.bounds.Intersects(ignoredLadderTop.bounds)))
                RestoreLadderCollision();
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
