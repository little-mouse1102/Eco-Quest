using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class AshiCompanion : MonoBehaviour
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
        private float lastPlayerX;
        private float followDir = -1f;
        private AudioSource barkAudio;
        private float nextBark;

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
            lastPlayerX = playerCollider.bounds.center.x;
            followDir = player.IsFacingRight ? 1f : -1f;
            barkAudio = gameObject.AddComponent<AudioSource>();
            barkAudio.playOnAwake = false;
            barkAudio.spatialBlend = 0f;
            SetPose(idle);
        }

        public void ResetToStart()
        {
            transform.position = startingPosition;
            smoothingVelocity = Vector3.zero;
            celebrating = false;
            lastPlayerX = playerCollider.bounds.center.x;
            followDir = 1f;
            sticker.flipX = false;
            SetPose(idle);
        }

        // Save restoration: put Ashi back where the snapshot was taken and let the normal
        // follow logic continue from there. Timers, barks and poses are transient.
        public void RestorePosition(Vector2 position)
        {
            transform.position = new Vector3(position.x, position.y, startingPosition.z);
            smoothingVelocity = Vector3.zero;
            celebrating = false;
            stillTime = 0f;
            lastPlayerX = playerCollider.bounds.center.x;
            lastPosition = playerCollider.bounds.center;
            followDir = player.IsFacingRight ? 1f : -1f;
            sticker.flipX = followDir < 0f;
            SetPose(idle);
        }

        public void Celebrate()
        {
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

        private void LateUpdate()
        {
            if (Time.timeScale == 0f || celebrating) return;

            Bounds playerBounds = playerCollider.bounds;
            if (scentBushes != null && scentBushes.Length > 0) CheckBushes(playerBounds);
            float playerX = playerBounds.center.x;
            // Follow the player facing: edge sliding, platform motion and resets can move
            // the body without the player turning.
            followDir = player.IsFacingRight ? 1f : -1f;
            lastPlayerX = playerX;
            float feet = playerBounds.min.y;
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
            sticker.flipX = followDir < 0f;
            Sprite pose = idle;
            if (player.IsOnLadder) pose = climb;
            else if (!player.IsGrounded) pose = player.VerticalSpeed > 0f ? jump : fall;
            else if (Mathf.Abs(smoothingVelocity.x) > .28f && Mathf.FloorToInt(Time.time * 12f) % 2 == 0)
                pose = walk;

            // Keep the climbing pose while cues remain active; warning audio is independent.
            if (!player.IsOnLadder)
            {
                if (barking && barkA != null && barkB != null)
                    pose = Mathf.FloorToInt(Time.time * 6f) % 2 == 0 ? barkA : barkB;
                else if (sniffing && sniff != null) pose = sniff;
            }

            SetPose(pose);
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
