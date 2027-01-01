using System.Collections.Generic;
using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed partial class AshiCompanion : MonoBehaviour
    {
        [SerializeField] private PlayerController player;
        [SerializeField] private Sprite idle;
        [SerializeField] private Sprite walk;
        [SerializeField] private Sprite jump;
        [SerializeField] private Sprite fall;
        [SerializeField] private Sprite climb;
        [SerializeField] private Sprite celebrate;
        [SerializeField] private float leadDistance = 1.07f;
        [SerializeField] private float height = .86f;
        [SerializeField] private Sprite sniff;
        [SerializeField] private Sprite barkA;
        [SerializeField] private Sprite barkB;
        [SerializeField] private AudioClip barkSfx;
        [SerializeField] private float barkInterval = 2.5f;
        [SerializeField] private AudioClip sniffSfx;
        [SerializeField] private float sniffVolume = .7f;
        [SerializeField] private SearchBush[] scentBushes;

        private SpriteRenderer sticker;
        private Collider2D playerCollider;
        private int groundMask;
        private Vector3 startingPosition;
        private Vector3 smoothingVelocity;
        private bool celebrating;
        private bool barking;
        private bool sniffing;
        private float stillTime;
        private Vector2 lastPosition;
        private float followDir = -1f;
        private AudioSource barkAudio;
        private AudioSource sniffAudio;
        private float nextBark;
        private float nextSniff;

        public void SetTideCue(bool warning, bool scent)
        {
            barking = warning;
            sniffing = scent;
            if (warning && barkSfx != null && barkAudio != null && Time.time >= nextBark)
            {
                nextBark = Time.time + barkInterval;
                barkAudio.PlayOneShot(barkSfx, .55f);
            }
        }

        private void Awake()
        {
            sticker = GetComponent<SpriteRenderer>();
            playerCollider = player.GetComponent<Collider2D>();
            groundMask = 1 << LayerMask.NameToLayer("Ground");
            startingPosition = transform.position;
            followDir = player.IsFacingRight ? 1f : -1f;
            barkAudio = gameObject.AddComponent<AudioSource>();
            barkAudio.playOnAwake = false;
            barkAudio.Stop();
            barkAudio.spatialBlend = 0f;
            sniffAudio = gameObject.AddComponent<AudioSource>();
            sniffAudio.playOnAwake = false;
            sniffAudio.loop = false;
            sniffAudio.spatialBlend = 0f;
            sniffAudio.volume = sniffVolume;
            sniffAudio.clip = sniffSfx;
            sniffAudio.Stop();
            SetPose(idle);
            ClearFollow();
        }

        private void Update()
        {
            if (sniffAudio == null || sniffSfx == null) return;
            bool wanted = sniffing && !barking && !celebrating && Time.timeScale > 0f;
            if (wanted)
            {
                if (!sniffAudio.isPlaying && Time.time >= nextSniff)
                {
                    sniffAudio.clip = sniffSfx;
                    sniffAudio.Play();
                    nextSniff = Time.time + 2f;
                }
            }
            else
            {
                nextSniff = 0f;
                if (sniffAudio.isPlaying)
                    sniffAudio.Stop();
            }
        }

        public void ResetToStart()
        {
            ClearFollow();
            transform.position = startingPosition;
            smoothingVelocity = Vector3.zero;
            celebrating = false;
            followDir = 1f;
            sticker.flipX = false;
            SetPose(idle);
        }

        // Save restoration: put Ashi back where the snapshot was taken and let the normal
        // follow logic continue from there. Timers, barks and poses are transient.
        public void RestorePosition(Vector2 position)
        {
            ClearFollow();
            transform.position = new Vector3(position.x, position.y, startingPosition.z);
            smoothingVelocity = Vector3.zero;
            celebrating = false;
            stillTime = 0f;
            lastPosition = playerCollider.bounds.center;
            followDir = player.IsFacingRight ? 1f : -1f;
            sticker.flipX = followDir < 0f;
            SetPose(idle);
        }

        public void Celebrate()
        {
            ClearFollow();
            celebrating = true;
            SetPose(celebrate);
        }

        private void CheckBushes(Bounds bounds)
        {
            Vector2 position = bounds.center;
            bool still = player.IsGrounded && !player.IsOnLadder &&
                (position - lastPosition).sqrMagnitude <= .000001f;
            lastPosition = position;
            bool nearby = false;
            if (still)
            {
                foreach (SearchBush bush in scentBushes)
                {
                    if (bush == null || !bush.isActiveAndEnabled || !bush.CanInteract) continue;
                    Vector3 point = bush.transform.position;
                    if (Mathf.Abs(point.x - position.x) > 1.25f || Mathf.Abs(point.y - bounds.min.y) > .9f) continue;
                    nearby = true;
                    break;
                }
            }
            stillTime = nearby ? stillTime + Time.deltaTime : 0f;
            sniffing = stillTime >= 3f;
        }

        private Sprite WithCue(Sprite pose)
        {
            if (barking && barkA != null && barkB != null)
                return Mathf.FloorToInt(Time.time * 6f) % 2 == 0 ? barkA : barkB;
            return sniffing && sniff != null ? sniff : pose;
        }

        private struct Footstep
        {
            public Vector2 feet;
            public bool jump, grounded, right;
            public float dx;
        }

        private readonly Queue<Footstep> history = new Queue<Footstep>(20);
        private Motion autoMotion;
        private uint lastJump;
        private bool ridePlatform;
        private bool followingJump;
        private float? dropTarget;
        private float dropDirection;
        private bool jumpPending;
        private float? previousFeetX;
        private float jumpSpacing;
        private float takeoffY;
        private float? shortJumpRise;
        private float takeoffX;
        private float? approachX;
        private float approachTime;
        private bool useLaunchPoint;
        private bool replayRight;
        private bool retryAvailable;
        private readonly RaycastHit2D[] landingHits = new RaycastHit2D[8];

        private void ClearFollow()
        {
            history.Clear();
            shortJumpRise = null;
            previousFeetX = null;
            approachX = null;
            useLaunchPoint = false;
            retryAvailable = false;
            jumpPending = false;
            dropTarget = null;
            autoMotion = null;
            lastJump = player.JumpSequence;
            ridePlatform = false;
            followingJump = false;
            smoothingVelocity = Vector3.zero;
        }

        private void FixedUpdate()
        {
            if (celebrating || Time.timeScale == 0f || !player.isActiveAndEnabled) return;
            FollowStep(Time.fixedDeltaTime);
        }

        private void FollowStep(float dt)
        {
            Bounds bounds = playerCollider.bounds;
            Vector2 feet = new Vector2(bounds.center.x, bounds.min.y);
            // Ladders and moving surfaces retain their original alignment for now.
            if (player.IsOnLadder)
            {
                if (autoMotion != null) ClearFollow();
                lastJump = player.JumpSequence;
                return;
            }
            if (player.IsGrounded)
            {
                var floor = Physics2D.Raycast(feet + Vector2.up * .08f, Vector2.down, .17f, groundMask);
                if (floor.collider != null && !floor.collider.isTrigger &&
                    ((floor.rigidbody != null && floor.rigidbody.bodyType != RigidbodyType2D.Static) ||
                     floor.normal.y < .98f))
                {
                    if (!ridePlatform) ClearFollow();
                    ridePlatform = true;
                    return;
                }
            }
            ridePlatform = false;
            if (autoMotion == null) autoMotion = new Motion(this);
            bool tookOff = lastJump != player.JumpSequence;
            if (tookOff && !followingJump && !approachX.HasValue) jumpPending = true;
            history.Enqueue(new Footstep { feet = feet, jump = tookOff, grounded = player.IsGrounded,
                right = player.IsFacingRight, dx = feet.x - (previousFeetX ?? feet.x) });
            previousFeetX = feet.x;
            lastJump = player.JumpSequence;
            // At running speed the delay itself accounts for the normal gap.
            int delay = Mathf.Clamp(Mathf.RoundToInt(leadDistance / (Mathf.Max(.1f, player.RunSpeed) * dt)), 1, 30);
            float target = transform.position.x;
            // On reset or ladder exit the starting point can be on a lip.
            // Steer back onto supported ground while the first samples accumulate.
            if (history.Count <= delay && player.IsGrounded &&
                Mathf.Abs(feet.y - transform.position.y) < .12f &&
                !Physics2D.Raycast((Vector2)transform.position + Vector2.up * .08f,
                    Vector2.down, .16f, groundMask))
                target = FindLeadX(feet.x, feet.y, player.IsFacingRight ? -1f : 1f);
            // Keep airborne samples queued while Ashi walks to the launch point.
            // Leave the takeoff and subsequent route queued until the motor can jump.
            // A fall onto a crate can outlast the normal input buffer.
            if (history.Count > delay && !approachX.HasValue &&
                !(history.Peek().jump && !autoMotion.Grounded &&
                  (followingJump || !autoMotion.HasEdgeGrace)))
            {
                if (autoMotion.Grounded && !followingJump && history.Count > delay + 1 &&
                    history.Peek().grounded && !history.Peek().jump)
                    history.Dequeue();
                var past = history.Dequeue();
                replayRight = past.right;
                if (past.grounded && autoMotion.Grounded && followingJump)
                {
                    followingJump = false;
                    if (player.IsGrounded && retryAvailable && !jumpPending &&
                        Mathf.Abs(transform.position.y - takeoffY) < .15f &&
                        TryHigherLanding(feet, out float retryX) &&
                        Mathf.Abs(retryX - transform.position.x) < player.RunSpeed * .55f)
                    {
                        RequestFollowJump(true);
                    }
                    retryAvailable = false;
                }
                if (past.jump)
                {
                    takeoffX = past.feet.x;
                    takeoffY = past.feet.y;
                    shortJumpRise = EarlyReversalRise(takeoffY, dt);
                    jumpSpacing = Mathf.Clamp(takeoffX - transform.position.x, -leadDistance, leadDistance);
                    retryAvailable = true;
                    // Small in-place hops retain their own starting positions.
                    float travel = Mathf.Abs(feet.x - takeoffX);
                    bool travelling = travel > .45f || Mathf.Abs(past.dx) > .04f ||
                        (travel > .04f && autoMotion.UnderCeiling(transform.position));
                    RequestFollowJump(travelling);
                }
                target = past.feet.x;
                bool replaying = jumpPending || followingJump;
                bool sameDeck = Mathf.Abs(past.feet.y - transform.position.y) < .12f;
                if (past.grounded && player.IsGrounded && sameDeck && !replaying &&
                    Mathf.Abs(feet.y - past.feet.y) < .12f)
                {
                    float side = player.IsFacingRight ? -1f : 1f;
                    float rest = FindLeadX(feet.x, feet.y, side);
                    target = side < 0f ? Mathf.Min(target, rest) : Mathf.Max(target, rest);
                }
                // Keep walking off the lip if Tayin stopped just below the edge.
                if (replaying || past.feet.y >= transform.position.y - .12f)
                    dropTarget = null;
                else if (autoMotion.Grounded && !dropTarget.HasValue)
                {
                    dropDirection = Mathf.Sign(target - transform.position.x);
                    dropTarget = target + dropDirection * height * .6f;
                }
                if (dropTarget.HasValue)
                    target = dropDirection > 0f ? Mathf.Max(target, dropTarget.Value) : Mathf.Min(target, dropTarget.Value);
                if (replaying) target = JumpTarget(past, feet, dt);
            }
            if (approachX.HasValue)
            {
                float launch = approachX.Value;
                approachTime -= dt;
                target = Mathf.MoveTowards(transform.position.x, launch, player.RunSpeed * dt);
                if (Mathf.Abs(transform.position.x - launch) < .005f &&
                    autoMotion.Grounded && autoMotion.CanLaunchAt(transform.position))
                {
                    StartFollowJump();
                    target = transform.position.x;
                }
                else if (approachTime <= 0f)
                {
                    approachX = null;
                    jumpPending = false;
                    if (autoMotion.Grounded) StartFollowJump();
                }
            }
            if (followingJump && autoMotion.Rising)
            {
                Vector2 paw = transform.position;
                Vector2 proposed = new Vector2(target, paw.y);
                if (autoMotion.Headroom(proposed) + .01f < autoMotion.Headroom(paw))
                    target = paw.x;
            }
            if (!autoMotion.Rising && player.IsGrounded && !jumpPending && !followingJump &&
                !approachX.HasValue && !dropTarget.HasValue &&
                Mathf.Abs(feet.y - transform.position.y) < .12f)
                target = autoMotion.SupportedRestX(transform.position, target, bounds);
            autoMotion.Aim(target);
            autoMotion.Step(this, dt);
        }

        // At a low overhang Tayin may already be coming down before Ashi takes off.
        // Read only this jump's delayed samples, without consuming the walking route.
        private float? EarlyReversalRise(float startY, float dt)
        {
            float peak = 0f;
            int remaining = Mathf.RoundToInt(.14f / dt);
            foreach (var step in history)
            {
                if (remaining-- <= 0 || step.jump) break;
                float rise = step.feet.y - startY;
                peak = Mathf.Max(peak, rise);
                if (peak > .6f) break;
                if (peak > .02f && rise < peak - .01f) return peak;
                if (step.grounded) break;
            }
            return null;
        }

        private void RequestFollowJump(bool travel)
        {
            jumpPending = false;
            Vector2 paw = transform.position;
            // Tayin can start moving sideways only after clearing the summit lip.
            // Check headroom even when the delayed samples are still vertical.
            if (!shortJumpRise.HasValue && autoMotion.TryClearLaunch(paw, player.CratePlatform,
                new Vector2(takeoffX, takeoffY), out var launch))
            {
                useLaunchPoint = true;
                transform.position = new Vector3(paw.x, launch.y, transform.position.z);
                ApproachLaunch(launch.x);
                return;
            }
            useLaunchPoint = travel;
            if (travel)
            {
                // A slightly wider dog may need to stand back from a riser.
                // Prefer the recorded X, then correct toward the approach side.
                float back = replayRight ? -1f : 1f;
                for (int i = 0; i <= 16; i++)
                {
                    float offset = ((i + 1) / 2) * .05f * (i % 2 == 0 ? -back : back);
                    float x = takeoffX + offset;
                    if (!autoMotion.CanLaunchAt(new Vector2(x, paw.y))) continue;
                    if (Mathf.Abs(x - paw.x) < .005f && autoMotion.Grounded) break;
                    ApproachLaunch(x);
                    return;
                }
            }
            // When the exact point is unavailable, keep the motor's normal jump
            // buffer and collision checks instead of cancelling the whole jump.
            StartFollowJump();
        }

        private void ApproachLaunch(float x)
        {
            approachX = x;
            approachTime = Mathf.Abs(x - transform.position.x) / Mathf.Max(.1f, player.RunSpeed) + .18f;
            jumpPending = true;
        }

        private void StartFollowJump()
        {
            approachX = null;
            jumpPending = false;
            autoMotion.QueueFollowJump(shortJumpRise);
            shortJumpRise = null;
            followingJump = true;
        }

        private bool TryHigherLanding(Vector2 live, out float targetX)
        {
            targetX = 0f;
            float rise = live.y - takeoffY;
            if (rise <= .15f) return false;
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
            int count = Physics2D.Raycast(live + Vector2.up * .08f, Vector2.down,
                filter, landingHits, rise + .08f);
            for (int i = 0; i < count; i++)
            {
                var hit = landingHits[i];
                if (hit.distance <= .001f || hit.normal.y < .98f) continue;
                if (!(hit.collider is BoxCollider2D) ||
                    (hit.rigidbody != null && hit.rigidbody.bodyType != RigidbodyType2D.Static) ||
                    hit.point.y <= takeoffY + .15f) return false;
                if (player.IsGrounded && Mathf.Abs(live.y - hit.point.y) > .1f) return false;
                Bounds deck = hit.collider.bounds;
                float inset = Mathf.Min(deck.extents.x, autoMotion.HalfWidth + .02f);
                // Stay on the approach side even if Tayin turns at the top.
                float side = Mathf.Sign(jumpSpacing);
                targetX = Mathf.Clamp(live.x - side * leadDistance, deck.min.x + inset, deck.max.x - inset);
                return true;
            }
            return false;
        }

        private float JumpTarget(Footstep past, Vector2 live, float dt)
        {
            // Replay travel from Ashi's own position, including the steps before takeoff.
            float x = transform.position.x;
            float step = player.RunSpeed * dt;
            float next = x + Mathf.Clamp(past.dx, -step, step);
            if (jumpPending) return next;
            if (useLaunchPoint && past.jump) return x;
            if (useLaunchPoint && !past.grounded)
            {
                // Reproduce stops and reversals relative to Ashi's corrected X.
                // Keep vertical travel entirely under the dog's motor.
                if (autoMotion.Rising || Mathf.Abs(past.dx) > .001f) return next;
            }

            // Correct the landing after replaying the horizontal input.
            if (TryHigherLanding(live, out float landingX) &&
                (player.IsGrounded || transform.position.y > takeoffY + .15f))
                return Mathf.MoveTowards(x, landingX, step);

            // For level jumps keep the original spacing.
            float side = Mathf.Sign(jumpSpacing);
            float route = past.feet.x;
            if (Mathf.Abs(jumpSpacing) > .04f)
            {
                float behind = live.x - jumpSpacing;
                if ((route - behind) * side > 0f) route = behind;
                if ((next - behind) * side > 0f && (next - x) * side > 0f)
                    next = x + side * Mathf.Max(0f, (behind - x) * side);
            }
            if ((route - next) * side <= 0f) return next;
            return Mathf.MoveTowards(next, route, step * .18f);
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0f || celebrating) return;

            Bounds playerBounds = playerCollider.bounds;
            if (scentBushes != null && scentBushes.Length > 0) CheckBushes(playerBounds);
            float playerX = playerBounds.center.x;
            // Follow the player facing: edge sliding, platform motion and resets can move
            // the body without the player turning.
            followDir = player.IsFacingRight ? 1f : -1f;
            float feet = playerBounds.min.y;
            sticker.flipX = followDir < 0f;
            if (!player.IsOnLadder && !ridePlatform)
            {
                if (approachX.HasValue) sticker.flipX = approachX.Value < transform.position.x;
                else if (followingJump) sticker.flipX = !replayRight;
                SetPose(WithCue(autoMotion?.Pose ?? idle));
                return;
            }
            float x = FindLeadX(playerX, feet, -followDir);
            float y = feet + .025f;

            if (player.IsOnLadder)
            {
                x = playerBounds.center.x;
                y += .67f;
            }

            Vector3 goal = new Vector3(x, y, startingPosition.z);
            Vector3 next = Vector3.SmoothDamp(transform.position, goal, ref smoothingVelocity,
                .09f, 24f);
            Sprite pose = idle;
            if (player.IsOnLadder) pose = climb;
            else if (!player.IsGrounded) pose = player.VerticalSpeed > 0f ? jump : fall;
            else if (Mathf.Abs(smoothingVelocity.x) > .28f && Mathf.FloorToInt(Time.time * 12f) % 2 == 0)
                pose = walk;

            SetPose(player.IsOnLadder ? pose : WithCue(pose));
            float limit = 7.64f - sticker.bounds.extents.x - .02f;
            next.x = Mathf.Clamp(next.x, -limit, limit);
            transform.position = next;
        }

        private float FindLeadX(float playerX, float feet, float direction)
        {
            float fullLead = Mathf.Clamp(playerX + direction * leadDistance, -7.12f, 7.12f);
            if (!player.IsGrounded) return fullLead;

            for (int step = 4; step > 0; step--)
            {
                float x = Mathf.Lerp(playerX, fullLead, step / 4f);
                RaycastHit2D ground = Physics2D.Raycast(new Vector2(x, feet + .14f), Vector2.down,
                    .23f, groundMask);
                if (ground.collider != null) return x;
            }

            return playerX;
        }

        private void SetPose(Sprite pose)
        {
            if (pose == null || sticker.sprite == pose) return;
            sticker.sprite = pose;
            float scale = height / pose.bounds.size.y;
            if (pose == fall)
            {
                float walkingWidth = walk.bounds.size.x * height / walk.bounds.size.y;
                scale = Mathf.Min(scale, walkingWidth * 1.10f / pose.bounds.size.x);
            }
            transform.localScale = new Vector3(scale, scale, 1f);
        }
    }
}
