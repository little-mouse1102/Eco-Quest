#if UNITY_EDITOR

using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        // Covers: walk off and jump within coyote window.
        [UnityTest, Category("PC_T09")]
        public IEnumerator T09_WalkOffAndJumpWithinCoyoteWindow()
        {
            LevelProfile();
            fixtureFloor.size = new Vector2(2, 1);
            Physics2D.SyncTransforms();
            Fixed();
            Assert.That(Grounded, Is.True);
            bool left = false;
            for (int i = 0; i < 60; i++)
            {
                Phys(1);
                if (!Grounded)
                {
                    left = true;
                    break;
                }
            }
            Assert.That(left, Is.True, "Player never left the platform.");
            float timer = Read<float>("coyoteTimer");
            if (timer <= Time.deltaTime)
                Assert.Inconclusive(
                    "Test frame too long to exercise positive remaining coyote window."
                );
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            yield break;
        }

        // Covers: falling press then land within buffer.
        [UnityTest, Category("PC_T10")]
        public IEnumerator T10_FallingPressThenLandWithinBuffer()
        {
            yield return BufferLanding(true);
        }

        // Covers: falling press expires before landing.
        [UnityTest, Category("PC_T10")]
        public IEnumerator T10_FallingPressExpiresBeforeLanding()
        {
            yield return BufferLanding(false);
        }

        private IEnumerator BufferLanding(bool expectJump)
        {
            LevelProfile();
            float gap = expectJump ? .13f : 2f;
            SetFeet(fixtureFloor.bounds.center.x, fixtureFloor.bounds.max.y + gap);
            body.velocity = Vector2.down * 3;
            Fixed();
            Assert.That(Grounded, Is.False, "Falling fixture must start unsupported.");
            Write("coyoteTimer", 0f);
            Write("jumpBufferTimer", 0f);
            Input(0, 0, true);
            Assert.That(
                body.velocity.y,
                Is.EqualTo(-3).Within(Vtol),
                "Premature jump before landing."
            );
            Assert.That(Read<float>("jumpBufferTimer"), Is.EqualTo(.12f).Within(Ttol));
            float elapsed = 0;
            bool supported = false;
            bool jumped = false;
            for (int i = 0; i < 180; i++)
            {
                yield return null;
                float dt = Time.deltaTime;
                if (dt <= 0 || (expectJump && dt > .04f))
                    Assert.Inconclusive(
                        "Valid-window timing trial needs a sufficiently short positive frame; "
                            + "actual "
                            + dt
                    );
                elapsed += dt;
                Fixed();
                bool beforeSupport = Grounded;
                Input();
                if (beforeSupport)
                {
                    supported = true;
                    jumped = body.velocity.y > LevelJump - Vtol;
                    TestContext.WriteLine("landing elapsed=" + elapsed + ", jumped=" + jumped);
                    break;
                }
                Assert.That(
                    body.velocity.y,
                    Is.LessThanOrEqualTo(.1f),
                    "Unexpected pre-landing jump."
                );
                int substeps = Mathf.Max(1, Mathf.CeilToInt(dt / Step));
                float physicsStep = dt / substeps;
                for (int j = 0; j < substeps; j++)
                {
                    Fixed();
                    Assert.That(Physics2D.Simulate(physicsStep), Is.True);
                }
            }
            Assert.That(supported, Is.True, "No landing detected within fixture budget.");
            if (expectJump && elapsed >= .12f)
                Assert.Inconclusive("Landing observation outside requested buffer window.");
            if (!expectJump && elapsed < .12f)
                Assert.Inconclusive("Landing observation inside requested expired window.");
            Assert.That(jumped, Is.EqualTo(expectJump));
        }

        // Covers: walk off and jump after coyote expiry.
        [UnityTest, Category("PC_T09")]
        public IEnumerator T09_WalkOffAndJumpAfterCoyoteExpiry()
        {
            LevelProfile();
            fixtureFloor.size = new Vector2(2, 1);
            Physics2D.SyncTransforms();
            Fixed();
            Assert.That(Grounded, Is.True);
            for (int i = 0; i < 60 && Grounded; i++)
                Phys(1);
            Assert.That(Grounded, Is.False);
            float duration = Read<float>("coyoteTime");
            float elapsed = 0;
            for (int i = 0; i < 180 && elapsed < duration + .04f; i++)
            {
                yield return null;
                float dt = Time.deltaTime;
                if (dt <= 0 || dt > .04f)
                    Assert.Inconclusive("Timing fixture frame out of range: " + dt);
                elapsed += dt;
                Input(1);
                Fixed();
                Assert.That(Physics2D.Simulate(dt), Is.True);
                Assert.That(Grounded, Is.False);
            }
            Assert.That(elapsed, Is.GreaterThanOrEqualTo(duration));
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            float before = body.velocity.y;
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(before).Within(Vtol));
        }

        // Covers: second request before ground refresh.
        [UnityTest, Category("PC_T11")]
        public IEnumerator T11_SecondRequestBeforeGroundRefresh()
        {
            LevelProfile();
            Assert.That(Grounded, Is.True);
            Input(0, 0, true);
            float first = body.velocity.y;
            Assert.That(first, Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Grounded, Is.False, "Jump must immediately consume grounded eligibility.");
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            Assert.That(Read<float>("jumpBufferTimer"), Is.EqualTo(0).Within(Ttol));
            Input();
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            Input(0, 0, true);
            Assert.That(Grounded, Is.False);
            Assert.That(body.velocity.y, Is.EqualTo(first).Within(Vtol));
            Assert.That(
                Read<float>("jumpBufferTimer"),
                Is.GreaterThan(0),
                "Unsupported jump request may be buffered but must not be consumed as another jump."
            );
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            Fixed();
            Assert.That(Physics2D.Simulate(Step), Is.True);
            Fixed();
            Assert.That(Grounded, Is.False);
            float afterPhysics = body.velocity.y;
            Assert.That(afterPhysics, Is.LessThan(first), "Gravity must have advanced the jump.");
            Input(0, 0, true);
            Assert.That(
                body.velocity.y,
                Is.EqualTo(afterPhysics).Within(Vtol),
                "A second press after physics must not reset vertical speed."
            );
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            yield break;
        }

        // Covers: matched edge jump eligibility.
        [UnityTest, Category("PC_T25")]
        public IEnumerator T25_MatchedEdgeJumpEligibility()
        {
            LevelProfile();
            fixtureFloor.size = new Vector2(4, 1);
            Physics2D.SyncTransforms();
            Write("cratePlatform", fixtureFloor);
            foreach (float offset in new[] { -.05f, .03f, .10f })
            {
                var jumped = new List<bool>();
                var grounded = new List<bool>();
                foreach (float side in new[] { -1f, 1f })
                {
                    Call("ReturnTo", body.position);
                    SetFeet(fixtureFloor.bounds.center.x, fixtureFloor.bounds.max.y + .01f);
                    Input();
                    Fixed();
                    Assert.That(Grounded, Is.True);
                    float edge = side < 0 ? fixtureFloor.bounds.min.x : fixtureFloor.bounds.max.x;
                    SetFeet(edge + side * offset, fixtureFloor.bounds.max.y + .01f);
                    body.velocity = new Vector2(side * LevelSpeed, 0);
                    Input(side);
                    Fixed();
                    grounded.Add(Grounded);
                    Input(-side, 0, true);
                    jumped.Add(body.velocity.y > 1f);
                    TestContext.WriteLine(
                        $"offset={offset} side={side} grounded={Grounded} "
                            + $"jumped={jumped[jumped.Count - 1]}"
                    );
                }
                Assert.That(
                    jumped[0],
                    Is.EqualTo(jumped[1]),
                    "Equivalent left/right edge jump eligibility should match."
                );
                if (offset < 0)
                    Assert.That(jumped[0], Is.True, "Supported inner edge must permit jumping.");
                Assert.That(
                    grounded[0],
                    Is.EqualTo(grounded[1]),
                    "Equivalent left/right support should match."
                );
            }
            yield break;
        }

        private void CheckEdgeTraversal(float side)
        {
            LevelProfile();
            fixtureFloor.size = new Vector2(4, 1);
            Physics2D.SyncTransforms();
            Write("cratePlatform", fixtureFloor);
            float edge = side < 0 ? fixtureFloor.bounds.min.x : fixtureFloor.bounds.max.x;
            float top = fixtureFloor.bounds.max.y;
            SetFeet(edge - side * .15f, top + .01f);
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            Input(-side, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            bool airborne = false;
            bool landed = false;
            for (int i = 0; i < 150; i++)
            {
                Phys(i < 10 ? -side : 0);
                if (!Grounded)
                    airborne = true;
                if (airborne && Grounded)
                {
                    landed = true;
                    break;
                }
            }
            Assert.That(landed, Is.True, "Jump inward and regain support on deck.");
            Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False);
            bool fell = false;
            for (int i = 0; i < 100; i++)
            {
                Phys(side);
                if (
                    (shape.bounds.center.x - edge) * side > 0
                    && shape.bounds.min.y < top - .2f
                    && !Grounded
                )
                {
                    fell = true;
                    break;
                }
            }
            Assert.That(fell, Is.True, "Player must be able to leave either edge and fall.");
            Call("ReturnTo", body.position);
            SetFeet(fixtureFloor.bounds.center.x, top + .01f);
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False);
        }

        // Covers: left edge jump return and walk off.
        [UnityTest, Category("PC_T25")]
        public IEnumerator T25_LeftEdgeJumpReturnAndWalkOff()
        {
            CheckEdgeTraversal(-1);
            yield break;
        }

        // Covers: right edge jump return and walk off.
        [UnityTest, Category("PC_T25")]
        public IEnumerator T25_RightEdgeJumpReturnAndWalkOff()
        {
            CheckEdgeTraversal(1);
            yield break;
        }

        // Covers: lose ground but keep crate in range.
        [UnityTest, Category("PC_T34")]
        public IEnumerator T34_LoseGroundButKeepCrateInRange()
        {
            LevelProfile();
            var c = MakeCrate();
            Acquire(c);
            MoveBody(body.position + Vector2.up * 5);
            c.Body.position += Vector2.up * 5;
            Physics2D.SyncTransforms();
            Assert.That(CanPush(c), Is.True, "Keep crate in range to isolate loss of support.");
            Fixed();
            Assert.That(Grounded, Is.False);
            Assert.That(Pushing, Is.False);
            yield break;
        }

        // Covers: stationary lift surface jump and return.
        [UnityTest, Category("PC_T27")]
        public IEnumerator T27_StationaryLiftSurfaceJumpAndReturn()
        {
            LevelProfile();
            Write("cloudLift", fixtureFloor);
            Write("liftSpeed", 2f);
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            Fixed();
            Assert.That(Grounded, Is.False, "Jump velocity is above lift support velocity.");
            Assert.That(Physics2D.Simulate(Step), Is.True);
            bool descending = false;
            bool returned = false;
            for (int i = 0; i < 150; i++)
            {
                Phys();
                if (body.velocity.y < -.05f)
                    descending = true;
                if (descending && Grounded)
                {
                    returned = true;
                    break;
                }
            }
            Assert.That(
                returned,
                Is.True,
                "Regain ground support when landing on the lift surface."
            );
            yield break;
        }
    }
}

#endif
