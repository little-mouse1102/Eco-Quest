using UnityEngine;

namespace EcoQuest
{
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed partial class AshiCompanion : MonoBehaviour
    {
        private const int WalkFrameCount = 6;
        private const float WalkFrameSeconds = .28f;
        private static readonly string[] WalkFrameResources =
        {
            "Characters/Ashi/WalkCycle/AshiWalk_00",
            "Characters/Ashi/WalkCycle/AshiWalk_01",
            "Characters/Ashi/WalkCycle/AshiWalk_02",
            "Characters/Ashi/WalkCycle/AshiWalk_03",
            "Characters/Ashi/WalkCycle/AshiWalk_04",
            "Characters/Ashi/WalkCycle/AshiWalk_05"
        };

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
        private bool celebrating;
        private bool barking;
        private bool sniffing;
        private float stillTime;
        private Vector2 lastPosition;
        private float followDir = -1f;
        private float followTurn;
        private float followTurnDir;
        private Sprite[] walkCycle;
        private int walkFrameIndex;
        private float walkFrameClock;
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
            LoadWalkCycle();
            SetPose(idle);
            ClearFollow();
        }

        private void LoadWalkCycle()
        {
            var frames = new Sprite[WalkFrameCount];
            for (int i = 0; i < WalkFrameCount; i++)
            {
                frames[i] = Resources.Load<Sprite>(WalkFrameResources[i]);
                if (frames[i] == null) return;
            }
            walkCycle = frames;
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

        private readonly RaycastHit2D[] floorHits = new RaycastHit2D[8];
        private readonly Collider2D[] obstacles = new Collider2D[1];
        private const float TrailDelay = .15f;
        private struct TrailPoint
        {
            public float time;
            public Vector2 feet;
            public bool grounded, ladder, right;
            public bool rising;
            public Collider2D floor;
            public Vector2 localFeet;

            public Vector2 Position => floor != null && floor.enabled && floor.gameObject.activeInHierarchy
                ? (Vector2)floor.transform.TransformPoint(localFeet) : feet;
        }

        private readonly System.Collections.Generic.Queue<TrailPoint> trail =
            new System.Collections.Generic.Queue<TrailPoint>(48);
        private TrailPoint previous;
        private bool hasPrevious;
        private enum AirPose { Ground, Rising, Falling }
        private AirPose airPose;
        private float walkHold;
        private Vector2 lastAnchor;
        private Collider2D support;
        private Vector2 localPaw;

        private void ClearFollow()
        {
            trail.Clear();
            hasPrevious = false;
            airPose = AirPose.Ground;
            walkHold = 0f;
            walkFrameIndex = 0;
            walkFrameClock = 0f;
            followTurn = followTurnDir = 0f;
            support = null;
            lastAnchor = playerCollider.bounds.center;
        }

        private bool FloorAt(float x, float y, out RaycastHit2D floor)
        {
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
            int count = Physics2D.Raycast(new Vector2(x, y + .16f), Vector2.down, filter, floorHits, .32f);
            for (int i = 0; i < count; i++)
            {
                var hit = floorHits[i];
                if (hit.distance <= 0f || hit.normal.y < .6f) continue;
                floor = hit;
                return true;
            }
            floor = default;
            return false;
        }

        // Search outwards from Tayin. Stop at the first gap or obstruction.
        private Vector2 SafeOffset(Vector2 origin, float offset, bool grounded, float width)
        {
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
            Vector2 safe = origin;
            float surfaceY = origin.y;
            float footOffset = .025f;
            if (grounded && FloorAt(origin.x, origin.y, out var originFloor))
                footOffset = origin.y - originFloor.point.y;
            // The visual feet sit slightly lower than the old .025 clearance. Keep the
            // obstacle probe at its original clearance above the floor, otherwise the
            // box intersects the platform itself and SafeOffset returns the origin.
            float obstacleLift = Mathf.Max(0f, .025f - footOffset);
            bool TrySafeCandidate(Vector2 point, float groundY, out Vector2 result, out float newGroundY)
            {
                result = point;
                newGroundY = groundY;
                if (grounded)
                {
                    if (!FloorAt(point.x, groundY, out var floor)) return false;
                    newGroundY = floor.point.y;
                    result.y = floor.point.y + footOffset;
                    if (Mathf.Abs(result.y - origin.y) > .45f) return false;
                    // Keep the uphill paw above a tilting deck.
                    result.y += Mathf.Abs(floor.normal.x) * width * .5f / floor.normal.y;
                }
                Vector2 centre = result + Vector2.up * (height * .5f + obstacleLift);
                return Physics2D.OverlapBox(centre, new Vector2(width, height), 0f, filter, obstacles) == 0;
            }
            float distance = Mathf.Abs(offset);
            if (distance < .0001f) return origin;
            float direction = Mathf.Sign(offset);
            int steps = Mathf.CeilToInt(distance / .06f);
            for (int i = 1; i <= steps; i++)
            {
                float sampled = distance * i / steps;
                Vector2 point = new Vector2(origin.x + direction * sampled, origin.y);
                if (!TrySafeCandidate(point, surfaceY, out var candidate, out var nextSurfaceY))
                {
                    // The coarse 6cm grid shifts with the moving origin and makes the
                    // returned rest point saw-tooth around a wall. Refine the boundary
                    // continuously so the dog can hold a stable spot there.
                    float low = Mathf.Abs(safe.x - origin.x);
                    float high = sampled;
                    for (int refine = 0; refine < 7; refine++)
                    {
                        float mid = (low + high) * .5f;
                        Vector2 probe = new Vector2(origin.x + direction * mid, origin.y);
                        if (TrySafeCandidate(probe, surfaceY, out var refined, out var refinedGroundY))
                        {
                            safe = refined;
                            surfaceY = refinedGroundY;
                            low = mid;
                        }
                        else high = mid;
                    }
                    break;
                }
                safe = candidate;
                surfaceY = nextSurfaceY;
            }
            return safe;
        }

        private void LateUpdate()
        {
            if (Time.timeScale == 0f || celebrating) return;
            Bounds bounds = playerCollider.bounds;
            if (scentBushes != null && scentBushes.Length > 0) CheckBushes(bounds);
            var sample = new TrailPoint
            {
                time = Time.time,
                // bounds.center is a 50Hz physics-step value while the player's
                // Rigidbody2D interpolation makes transform.position smooth at render rate.
                // Sampling bounds here made Ashi pause and restart every physics step.
                feet = new Vector2(player.transform.position.x, bounds.min.y - .015f),
                ladder = player.IsOnLadder,
                grounded = player.IsGrounded && !player.IsOnLadder,
                rising = !player.IsGrounded && player.VerticalSpeed > .1f,
                right = player.IsFacingRight
            };
            if (sample.grounded && FloorAt(sample.feet.x, sample.feet.y, out var ground))
            {
                sample.floor = ground.collider;
                sample.localFeet = ground.collider.transform.InverseTransformPoint(sample.feet);
            }
            bool stopped = Mathf.Abs(sample.feet.x - lastAnchor.x) < .001f;
            lastAnchor = sample.feet;
            trail.Enqueue(sample);
            float playback = sample.time - TrailDelay;
            while (trail.Count > 0 && trail.Peek().time <= playback)
            {
                previous = trail.Dequeue();
                hasPrevious = true;
            }
            if (!hasPrevious || trail.Count == 0) return;

            var next = trail.Peek();
            float t = Mathf.InverseLerp(previous.time, next.time, playback);
            Vector2 from = previous.Position;
            Vector2 to = next.Position;
            Vector2 target = Vector2.Lerp(from, to, t);
            var state = t < .5f ? previous : next;
            Vector2 start = transform.position;
            if (support != null && support.enabled && support.gameObject.activeInHierarchy)
                start = support.transform.TransformPoint(localPaw);
            support = null;
            float width = Mathf.Clamp(bounds.size.x - .02f, .1f, height * 1.08f);

            // The delay already provides spacing while running. Only settle back
            // when Tayin has stopped on the same continuous stretch of ground.
            // While pushing, the walk speed (1.45 m/s) is much slower than the 0.15s
            // trail delay assumed, so keep the full lead instead of freezing at ~0.22m.
            if ((stopped || player.IsPushing) && state.grounded && sample.grounded &&
                Mathf.Abs(target.y - sample.feet.y) < .1f &&
                Mathf.Abs(target.x - sample.feet.x) < leadDistance &&
                Mathf.Abs(start.y - target.y) < .12f)
            {
                float side = start.x < sample.feet.x ? -1f : 1f;
                if (Mathf.Abs(start.x - sample.feet.x) < .02f) side = sample.right ? -1f : 1f;
                float spacing = player.IsPushing
                    ? leadDistance
                    : Mathf.Min(leadDistance, Mathf.Abs(start.x - sample.feet.x));
                Vector2 rest = SafeOffset(sample.feet, side * spacing, true, width);
                if ((rest.x - target.x) * side > 0f && Mathf.Abs(rest.y - target.y) < .12f)
                    target = rest;
            }
            if (state.ladder) target.y += .67f;
            float stride = player.RunSpeed * 1.25f * Time.deltaTime;
            Vector2 paw = new Vector2(Mathf.MoveTowards(start.x, target.x, stride),
                Mathf.MoveTowards(start.y, target.y, 24f * Time.deltaTime));

            // Only correct an obstructed interpolation. An open ledge is a valid
            // part of the trail, even after Tayin has landed on another floor.
            var filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = groundMask };
            // Keep this obstacle probe at its old clearance. The feet were lowered by
            // .04m for visual contact; without this the probe hits the floor itself and
            // bypasses the MoveTowards interpolation on every frame.
            if (!state.ladder && Physics2D.OverlapBox(paw + Vector2.up * (height * .5f + .04f),
                new Vector2(width, height), 0f, filter, obstacles) > 0)
            {
                Vector2 corrected = SafeOffset(target, paw.x - target.x, false, width);
                paw = corrected;
            }
            RaycastHit2D contact = default;
            bool onFloor = !state.ladder && FloorAt(paw.x, paw.y, out contact) &&
                Mathf.Abs(paw.y - contact.point.y) < .07f;
            if (onFloor)
            {
                support = contact.collider;
                localPaw = support.transform.InverseTransformPoint(paw);
            }
            float dx = paw.x - start.x;
            // Adjacent render frames can share one physics sample. Keep the
            // current phase through those frames, including at the apex.
            float dy = paw.y - start.y;
            bool takingOff = !state.ladder && (state.rising ||
                (next.rising && dy > .001f));
            if (state.ladder || (state.grounded && !takingOff &&
                (onFloor || Mathf.Abs(paw.y - target.y) < .001f)))
                airPose = AirPose.Ground;
            else if (takingOff)
                airPose = AirPose.Rising;
            else if ((airPose == AirPose.Rising && dy < -.001f) ||
                (airPose == AirPose.Ground && !onFloor))
                airPose = AirPose.Falling;

            // Measure paw travel relative to the support. A render frame without
            // a new physics sample should not interrupt a slow walking cycle.
            bool moving = Mathf.Abs(dx) > .28f * Time.deltaTime;
            if (state.ladder || airPose != AirPose.Ground)
            {
                walkHold = 0f;
                walkFrameIndex = 0;
                walkFrameClock = 0f;
            }
            else if (moving)
            {
                if (walkHold <= 0f)
                {
                    walkFrameIndex = 0;
                    walkFrameClock = 0f;
                }
                walkHold = .07f;
                if (walkCycle != null)
                {
                    walkFrameClock += Time.deltaTime;
                    while (walkFrameClock >= WalkFrameSeconds)
                    {
                        walkFrameClock -= WalkFrameSeconds;
                        walkFrameIndex = (walkFrameIndex + 1) % walkCycle.Length;
                    }
                }
            }
            else
            {
                walkHold = Mathf.Max(0f, walkHold - Time.deltaTime);
                if (walkHold <= 0f)
                {
                    walkFrameIndex = 0;
                    walkFrameClock = 0f;
                }
            }

            if (airPose == AirPose.Ground)
            {
                if (moving)
                {
                    float moveDir = Mathf.Sign(dx);
                    if (moveDir == followDir) followTurn = 0f;
                    else
                    {
                        if (moveDir != followTurnDir) followTurnDir = moveDir;
                        followTurn += Time.deltaTime;
                        // A landing correction or a one-frame overshoot at a wall
                        // can briefly reverse dx. Only turn for a sustained direction.
                        if (followTurn >= .045f)
                        {
                            followDir = moveDir;
                            followTurn = 0f;
                        }
                    }
                }
                else
                {
                    followTurn = 0f;
                    if (walkHold <= 0f) followDir = state.right ? 1f : -1f;
                }
            }
            else followTurn = 0f;
            sticker.flipX = followDir < 0f;
            Sprite pose = idle;
            if (walkHold > 0f)
                pose = walkCycle != null ? walkCycle[walkFrameIndex] : walk;
            if (state.ladder) SetPose(climb);
            else if (airPose == AirPose.Rising) SetPose(jump);
            else if (airPose == AirPose.Falling) SetPose(fall);
            else SetPose(WithCue(pose));
            transform.position = new Vector3(paw.x, paw.y, startingPosition.z);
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
