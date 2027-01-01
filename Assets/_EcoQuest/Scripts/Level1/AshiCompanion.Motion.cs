using UnityEngine;

namespace EcoQuest
{
    public sealed partial class AshiCompanion
    {
        // Probe the same ground layer as Tayin without registering a body with the scene.
        private sealed class Motion
        {
            private const float Skin = .015f;
            private readonly RaycastHit2D[] hits = new RaycastHit2D[16];
            private readonly ContactFilter2D filter;
            private readonly Vector2 size;
            private readonly float speed, jump, gravity, grace, buffer;
            private float vy, graceLeft, bufferLeft;
            private bool grounded;
            public readonly Vector3 start;
            public bool Grounded => grounded;
            public float HalfWidth => size.x * .5f;
            public Sprite Pose { get; private set; }
            private float targetX;

            public void Aim(float x) => targetX = x;

            public Motion(AshiCompanion dog)
            {
                start = dog.transform.position;
                targetX = start.x;
                speed = dog.player.RunSpeed;
                jump = dog.player.JumpSpeed;
                gravity = dog.player.GravityScale;
                grace = dog.player.EdgeGrace;
                buffer = dog.player.JumpBuffer;
                filter = new ContactFilter2D { useTriggers = false, useLayerMask = true, layerMask = dog.groundMask };
                // Foot pivots stay fixed across poses. Use one box even when the sprite changes.
                size = new Vector2(dog.height * 1.08f, dog.height);
            }

            private readonly Collider2D[] headroom = new Collider2D[1];

            public bool CanLaunchAt(Vector2 feet)
            {
                // Only check the body and the first few centimetres of lift.
                // The vertical sweep handles ceilings during the actual jump.
                Vector2 box = new Vector2(size.x + 2f * Skin, size.y + .05f);
                if (Physics2D.OverlapBox(feet + Vector2.up * (box.y * .5f + .001f),
                    box, 0f, filter, headroom) != 0) return false;
                Sweep(feet, Vector2.down, .015f, out var floor);
                return floor.collider != null;
            }

            public bool Rising => vy > 0f;

            public bool HasEdgeGrace => graceLeft > 0f;

            private static bool IsTidalRaft(RaycastHit2D floor) =>
                floor.rigidbody != null && floor.rigidbody.TryGetComponent(out FloatingCrate raft) &&
                raft.InFloatChannel;

            public bool TryClearLaunch(Vector2 paw, Collider2D crate, Vector2 takeoff,
                out Vector2 launch)
            {
                launch = default;
                if (!grounded) return false;
                Sweep(paw, Vector2.down, .015f, out var floor);
                if (floor.collider == null) return false;
                bool floating = IsTidalRaft(floor);
                bool onCrate = floor.collider == crate || floating;
                if (!onCrate && (!(floor.collider is BoxCollider2D) || floor.normal.y < .98f ||
                    (floor.rigidbody != null && floor.rigidbody.bodyType != RigidbodyType2D.Static)))
                    return false;
                Bounds deck = floor.collider.bounds;
                if (Mathf.Abs(takeoff.y - deck.max.y) > (floating ? .38f : .06f) ||
                    Mathf.Abs(paw.y - deck.max.y) > .12f ||
                    paw.x < deck.min.x - HalfWidth || paw.x > deck.max.x + HalfWidth ||
                    takeoff.x < deck.min.x - HalfWidth || takeoff.x > deck.max.x + HalfWidth)
                    return false;

                // Platform following can leave the paws slightly inside the crate.
                // Check the walk and the entire rise from the actual top surface.
                if (onCrate) paw.y = deck.max.y + Skin + .005f;
                if (!UnderCeiling(paw) || !CanLaunchAt(paw)) return false;
                float preferred = Mathf.Clamp(takeoff.x, deck.min.x, deck.max.x);
                // On a long floor stay near Tayin's takeoff, not a distant opening.
                int steps = onCrate ? Mathf.CeilToInt(deck.size.x / .05f) : 8;
                for (int i = 0; i <= steps * 2; i++)
                {
                    float x = preferred + ((i + 1) / 2) * .05f * (i % 2 == 0 ? 1 : -1);
                    if (x < deck.min.x || x > deck.max.x) continue;
                    Vector2 candidate = new Vector2(x, paw.y);
                    if (!CanLaunchAt(candidate) || UnderCeiling(candidate)) continue;
                    float distance = Mathf.Abs(x - paw.x);
                    Vector2 direction = Vector2.right * Mathf.Sign(x - paw.x);
                    if (Sweep(paw, direction, distance, out _) < distance - .001f) continue;
                    launch = candidate;
                    return true;
                }
                return false;
            }

            // A low roof limits height but does not prohibit a jump. While
            // ascending, avoid moving under a new, lower overhang.
            private float JumpHeight => jump * jump / (2f * Mathf.Max(.01f, -Physics2D.gravity.y * gravity));

            public bool UnderCeiling(Vector2 feet) => Headroom(feet) < JumpHeight;

            public float Headroom(Vector2 feet) => Sweep(feet, Vector2.up, JumpHeight, out _);

            // On a narrow wall Tayin can stand with her centre beyond the lip.
            // Keep Ashi's centre supported instead of chasing that overhang.
            public float SupportedRestX(Vector2 paw, float target, Bounds playerBounds)
            {
                Sweep(paw, Vector2.down, .015f, out var floor);
                if (!(floor.collider is BoxCollider2D) || floor.rigidbody != null) return target;
                Bounds deck = floor.collider.bounds;
                if (deck.size.x >= size.x || playerBounds.max.x <= deck.min.x ||
                    playerBounds.min.x >= deck.max.x ||
                    Mathf.Abs(playerBounds.min.y - deck.max.y) > .06f) return target;

                float inset = Mathf.Min(deck.extents.x, Skin * 2f);
                // Step still sweeps toward this point, so an adjoining crate
                // stops Ashi without ever disabling the crate's collision.
                return Mathf.Clamp(target, deck.min.x + inset, deck.max.x - inset);
            }

            private float? bufferedRise;


            public void QueueFollowJump(float? rise)
            {
                bufferedRise = rise;
                bufferLeft = buffer;
            }

            private float Sweep(Vector2 feet, Vector2 axis, float distance, out RaycastHit2D closest)
            {
                Vector2 centre = feet + Vector2.up * (size.y * .5f);
                int count = Physics2D.BoxCast(centre, size, 0f, axis, filter, hits, distance + Skin);
                closest = default;
                for (int i = 0; i < count; i++)
                {
                    var hit = hits[i];
                    if (Vector2.Dot(hit.normal, axis) > -.55f) continue;
                    if (closest.collider == null || hit.distance < closest.distance) closest = hit;
                }
                return closest.collider == null ? distance : Mathf.Clamp(closest.distance - Skin, 0f, distance);
            }

            public void Step(AshiCompanion dog, float dt)
            {
                Vector2 feet = dog.transform.position;
                Sweep(feet, Vector2.down, .015f, out var floor);
                grounded = vy <= 0f && floor.collider != null;
                // The box rises again as Tayin jumps off. Keep the paws on its
                // moving top so Ashi can walk out from under the hoist before jumping.
                if (grounded && IsTidalRaft(floor) &&
                    Mathf.Abs(feet.y - floor.collider.bounds.max.y) < .12f)
                    feet.y = floor.collider.bounds.max.y + Skin;
                if (grounded) graceLeft = grace;
                if (bufferLeft > 0f && (grounded || graceLeft > 0f))
                {
                    vy = jump;
                    if (bufferedRise.HasValue)
                    {
                        // Gravity is applied before each move, including the first step.
                        float g = -Physics2D.gravity.y * gravity;
                        if (g > 0f)
                            vy = Mathf.Min(jump, Mathf.Sqrt(2f * g * bufferedRise.Value) + .5f * g * dt);
                    }
                    bufferLeft = graceLeft = 0f;
                    grounded = false;
                }
                bufferLeft = Mathf.Max(0f, bufferLeft - dt);
                graceLeft = Mathf.Max(0f, graceLeft - dt);

                float previousX = feet.x;
                float gap = targetX - feet.x;
                float maxStep = speed * dt * Mathf.Lerp(1f, 1.45f, Mathf.InverseLerp(.35f, 1.6f, Mathf.Abs(gap)));
                float dx = Mathf.Clamp(gap, -maxStep, maxStep);
                int move = Mathf.Abs(dx) < .001f ? 0 : dx > 0f ? 1 : -1;
                if (grounded && move == 0 && floor.collider is BoxCollider2D && floor.rigidbody == null)
                {
                    // Clear a ledge without disabling its side collision.
                    Bounds deck = floor.collider.bounds;
                    if (feet.x < deck.min.x) move = -1;
                    if (feet.x > deck.max.x) move = 1;
                }
                if (move != 0)
                {
                    feet.x += move * Sweep(feet, Vector2.right * move,
                        Mathf.Abs(dx) < .001f ? speed * dt : Mathf.Abs(dx), out _);
                }

                float limit = 7.64f - size.x * .5f - .02f;
                feet.x = Mathf.Clamp(feet.x, -limit, limit);
                vy += Physics2D.gravity.y * gravity * dt;
                float sign = Mathf.Sign(vy);
                feet.y += sign * Sweep(feet, Vector2.up * sign, Mathf.Abs(vy) * dt, out var vertical);
                grounded = sign < 0f && vertical.collider != null;
                if (vertical.collider != null) vy = 0f;
                dog.transform.position = new Vector3(feet.x, feet.y, start.z);
                // The target may be behind a wall. Only animate actual travel.
                bool walking = Mathf.Abs(feet.x - previousX) > .28f * dt;
                Sprite pose = !grounded ? (vy > 0f ? dog.jump : dog.fall) :
                    walking && Mathf.FloorToInt(Time.time * 12f) % 2 == 0 ? dog.walk : dog.idle;
                Pose = pose;
            }
        }
    }
}
