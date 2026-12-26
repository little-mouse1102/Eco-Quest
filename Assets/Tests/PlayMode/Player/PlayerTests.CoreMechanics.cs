#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        private const BindingFlags AllInstance =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private const float LevelSpeed = 6.5f;
        private const float LevelJump = 11.78f;
        private const float CrateSpeed = 1.45f;
        private const float Vtol = 0.05f;
        private const float Ptol = 0.02f;
        private const float Ttol = 0.0001f;

        private FieldInfo FindField(string name)
        {
            var field = controller.GetType().GetField(name, AllInstance);
            Assert.That(field, Is.Not.Null, "Missing field: " + name);
            return field;
        }

        private T Read<T>(string name)
        {
            return (T)FindField(name).GetValue(controller);
        }

        private void Write(string name, object value)
        {
            FindField(name).SetValue(controller, value);
        }

        private T Property<T>(string name)
        {
            var p = controller.GetType().GetProperty(name, AllInstance);
            Assert.That(p, Is.Not.Null, name);
            return (T)p.GetValue(controller);
        }

        private static object InvokeOn(object target, string name, params object[] args)
        {
            var method = target.GetType().GetMethod(name, AllInstance);
            Assert.That(method, Is.Not.Null, name);
            try
            {
                return method.Invoke(target, args);
            }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                System
                    .Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException)
                    .Throw();
                throw;
            }
        }

        private object Call(string name, params object[] args)
        {
            return InvokeOn(controller, name, args);
        }

        private bool Grounded
        {
            get { return Property<bool>("IsGrounded"); }
        }
        private bool Climbing
        {
            get { return Property<bool>("IsOnLadder"); }
        }
        private bool Pushing
        {
            get { return Property<bool>("IsPushing"); }
        }

        private void Input(float h = 0, float v = 0, bool jump = false)
        {
            Call("ApplyInput", h, v, jump);
        }

        private void Fixed()
        {
            Call("FixedUpdate");
        }

        private void Phys(float h = 0, float v = 0, bool jump = false)
        {
            Input(h, v, jump);
            Fixed();
            Assert.That(Physics2D.Simulate(Step), Is.True);
        }

        private void MoveBody(Vector2 position)
        {
            body.position = position;
            Physics2D.SyncTransforms();
        }

        private void SetFeet(float x, float feet)
        {
            var b = shape.bounds;
            MoveBody(body.position + new Vector2(x - b.center.x, feet - b.min.y));
        }

        private BoxCollider2D Box(
            string name,
            Vector2 center,
            Vector2 size,
            string layer,
            bool trigger = false
        )
        {
            var go = new GameObject(name);
            go.transform.SetParent(fixtureRoot.transform, false);
            go.transform.position = center;
            go.layer = LayerMask.NameToLayer(layer);
            var box = go.AddComponent<BoxCollider2D>();
            box.size = size;
            box.isTrigger = trigger;
            box.sharedMaterial = floorMaterial;
            Physics2D.SyncTransforms();
            return box;
        }

        private void LevelProfile()
        {
            Write("moveSpeed", LevelSpeed);
            Write("jumpForce", LevelJump);
            Write("jumpBufferTime", 0.12f);
            Write("groundCheckRadius", 0.12f);
            Write("solidLadderOpening", true);
            Write(
                "levelLadderTop",
                Box("UnusedTop", body.position + new Vector2(30, 20), Vector2.one, "Ground")
            );
        }

        private BoxCollider2D Ladder(out BoxCollider2D top)
        {
            float x = shape.bounds.center.x;
            float feet = shape.bounds.min.y;
            var ladder = Box("Ladder", new Vector2(x, feet + 2), new Vector2(1, 4), "Ladder", true);
            top = Box("Top", new Vector2(x, feet + 4), new Vector2(2, 0.2f), "Ground");
            Write("solidLadderOpening", true);
            Write("levelLadderTop", top);
            Write("nearbyLadder", ladder);
            return ladder;
        }

        private void Airborne()
        {
            MoveBody(body.position + Vector2.up * 5);
            body.velocity = Vector2.zero;
            Fixed();
            Assert.That(Grounded, Is.False, "Unsupported fixture required.");
            Write("coyoteTimer", 0f);
            Write("jumpBufferTimer", 0f);
        }

        private void Face(bool right)
        {
            Assert.That(Property<bool>("IsFacingRight"), Is.EqualTo(right));
            Vector3 initial = Read<Vector3>("initialScale");
            Vector3 current = fixturePlayer.transform.localScale;
            Assert.That(
                current.x,
                Is.EqualTo(Mathf.Abs(initial.x) * (right ? 1 : -1)).Within(0.001f)
            );
            Assert.That(current.y, Is.EqualTo(initial.y).Within(0.001f));
            Assert.That(current.z, Is.EqualTo(initial.z).Within(0.001f));
        }

        // Covers: prefab initialization.
        [UnityTest, Category("PC_T01")]
        public IEnumerator T01_PrefabInitialization()
        {
            Assert.That(Read<Rigidbody2D>("rb"), Is.SameAs(body));
            Assert.That(Read<Collider2D>("bodyCollider"), Is.SameAs(shape));
            Assert.That(Read<Transform>("groundCheck"), Is.Not.Null);
            Assert.That(fixturePlayer.CompareTag("Player"), Is.True);
            Assert.That(fixturePlayer.layer, Is.EqualTo(LayerMask.NameToLayer("Player")));
            Assert.That(
                Read<LayerMask>("groundMask").value,
                Is.EqualTo(1 << LayerMask.NameToLayer("Ground"))
            );
            Assert.That(Read<int>("ladderLayer"), Is.EqualTo(LayerMask.NameToLayer("Ladder")));
            Assert.That(body.gravityScale, Is.EqualTo(3f));
            Assert.That(body.freezeRotation, Is.True);
            Assert.That(Read<float>("moveSpeed"), Is.EqualTo(4f));
            Assert.That(Read<float>("jumpForce"), Is.EqualTo(11f));
            Assert.That(Read<float>("climbSpeed"), Is.EqualTo(3f));
            Assert.That(Read<float>("coyoteTime"), Is.EqualTo(.1f).Within(Ttol));
            Assert.That(Read<float>("jumpBufferTime"), Is.EqualTo(.1f).Within(Ttol));
            Assert.That(Read<float>("groundCheckRadius"), Is.EqualTo(.15f).Within(Ttol));
            yield break;
        }

        private void VerifyLevelMove(float direction)
        {
            LevelProfile();
            Vector2 start = body.position;
            for (int i = 0; i < 50; i++)
                Phys(direction);
            Assert.That(body.velocity.x, Is.EqualTo(direction * LevelSpeed).Within(Vtol));
            Assert.That(body.position.x - start.x, Is.EqualTo(direction * LevelSpeed).Within(.15f));
            Assert.That(body.position.y, Is.EqualTo(start.y).Within(.05f));
            Assert.That(Grounded, Is.True);
            Face(direction > 0);
        }

        // Covers: level profile right.
        [UnityTest, Category("PC_T05")]
        public IEnumerator T05_LevelProfileRight()
        {
            VerifyLevelMove(1);
            yield break;
        }

        // Covers: level profile left.
        [UnityTest, Category("PC_T05")]
        public IEnumerator T05_LevelProfileLeft()
        {
            VerifyLevelMove(-1);
            yield break;
        }

        // Covers: stop reverse facing.
        [UnityTest, Category("PC_T06")]
        public IEnumerator T06_StopReverseFacing()
        {
            Phys(1);
            Face(true);
            Input();
            Fixed();
            Assert.That(body.velocity.x, Is.EqualTo(0).Within(Vtol));
            float x = body.position.x;
            Phys();
            Phys();
            Assert.That(body.position.x, Is.EqualTo(x).Within(Ptol));
            Face(true);
            Phys(-1);
            Face(false);
            Assert.That(body.velocity.x, Is.EqualTo(-4f).Within(Vtol));
            Phys();
            Face(false);
            Phys(1);
            Face(true);
            yield break;
        }

        // Covers: jump rise fall land.
        [UnityTest, Category("PC_T07")]
        public IEnumerator T07_JumpRiseFallLand()
        {
            LevelProfile();
            float y = body.position.y;
            Assert.That(Grounded, Is.True);
            Input(1, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            Assert.That(Read<float>("jumpBufferTimer"), Is.EqualTo(0).Within(Ttol));
            Fixed();
            Assert.That(Physics2D.Simulate(Step), Is.True);
            bool air = false;
            bool fall = false;
            bool land = false;
            for (int i = 0; i < 150; i++)
            {
                Phys();
                if (!Grounded && body.position.y > y + .05f)
                    air = true;
                if (air && body.velocity.y < -.05f)
                    fall = true;
                if (fall && Grounded)
                {
                    land = true;
                    break;
                }
            }
            Assert.That(air && fall && land, Is.True);
            yield break;
        }

        // Covers: airborne reject jump.
        [UnityTest, Category("PC_T08")]
        public IEnumerator T08_AirborneRejectJump()
        {
            LevelProfile();
            Airborne();
            body.velocity = Vector2.down * 2;
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(-2).Within(Vtol));
            Assert.That(Read<float>("jumpBufferTimer"), Is.GreaterThan(0));
            yield break;
        }

        // Covers: second press after ground refresh.
        [UnityTest, Category("PC_T11")]
        public IEnumerator T11_SecondPressAfterGroundRefresh()
        {
            LevelProfile();
            Input(0, 0, true);
            Fixed();
            Assert.That(Physics2D.Simulate(Step), Is.True);
            Fixed();
            Assert.That(Grounded, Is.False);
            Input();
            float before = body.velocity.y;
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(before).Within(Vtol));
            yield break;
        }

        // Covers: trigger enter exit.
        [UnityTest, Category("PC_T12")]
        public IEnumerator T12_TriggerEnterExit()
        {
            var ladder = Ladder(out var top);
            Write("nearbyLadder", null);
            Call("OnTriggerEnter2D", top);
            Assert.That(Read<Collider2D>("nearbyLadder"), Is.Null);
            Call("OnTriggerEnter2D", ladder);
            Assert.That(Read<Collider2D>("nearbyLadder"), Is.SameAs(ladder));
            Assert.That(Climbing, Is.False);
            Call("StartClimbing");
            Call("OnTriggerExit2D", top);
            Assert.That(Climbing, Is.True);
            Call("OnTriggerExit2D", ladder);
            Assert.That(Climbing, Is.False);
            Assert.That(Read<Collider2D>("nearbyLadder"), Is.Null);
            Assert.That(body.gravityScale, Is.EqualTo(3));
            yield break;
        }

        // Covers: blocked mount.
        [UnityTest, Category("PC_T13")]
        public IEnumerator T13_BlockedMount()
        {
            var ladder = Ladder(out var top);
            MoveBody(body.position + Vector2.right * .8f);
            Box(
                "Block",
                new Vector2(ladder.bounds.center.x, shape.bounds.center.y),
                Vector2.one * .5f,
                "Ground"
            );
            Vector2 before = body.position;
            Input(0, 1);
            Assert.That(Climbing, Is.False);
            Assert.That(Vector2.Distance(before, body.position), Is.LessThanOrEqualTo(Ptol));
            yield break;
        }

        // Covers: mid ladder movement facing.
        [UnityTest, Category("PC_T15")]
        public IEnumerator T15_MidLadderMovementFacing()
        {
            var ladder = Ladder(out var top);
            SetFeet(ladder.bounds.center.x, ladder.bounds.min.y + 1);
            Call("StartClimbing");
            foreach (float h in new[] { -1f, 1f })
            foreach (float v in new[] { 1f, 0f, -1f })
            {
                Input(h, v);
                Fixed();
                Assert.That(Climbing, Is.True);
                Assert.That(body.velocity.x, Is.EqualTo(0).Within(Vtol));
                Assert.That(body.velocity.y, Is.EqualTo(v * 3).Within(Vtol));
                Face(h > 0);
                Assert.That(body.gravityScale, Is.EqualTo(0));
            }
            yield break;
        }

        // Covers: top exit including no input.
        [UnityTest, Category("PC_T16")]
        public IEnumerator T16_TopExitIncludingNoInput()
        {
            var ladder = Ladder(out var top);
            foreach (float v in new[] { 1f, 0f, -1f })
            foreach (float offset in new[] { -.005f, .005f })
            {
                Call("StartClimbing");
                Write("nearbyLadder", ladder);
                SetFeet(ladder.bounds.center.x, top.bounds.max.y + .03f + offset);
                Input(0, v);
                Fixed();
                bool exit = v >= 0 && offset > 0;
                Assert.That(Climbing, Is.EqualTo(!exit), "v=" + v + ", offset=" + offset);
                if (exit)
                    Assert.That(body.gravityScale, Is.EqualTo(3));
            }
            yield break;
        }

        // Covers: bottom exit.
        [UnityTest, Category("PC_T16")]
        public IEnumerator T16_BottomExit()
        {
            var ladder = Ladder(out var top);
            foreach (float offset in new[] { .005f, -.005f })
            {
                Call("StartClimbing");
                Write("nearbyLadder", ladder);
                SetFeet(ladder.bounds.center.x, ladder.bounds.min.y + .1f + offset);
                Input(0, -1);
                Fixed();
                Assert.That(Climbing, Is.EqualTo(offset > 0));
            }
            yield break;
        }

        // Covers: ladder jump.
        [UnityTest, Category("PC_T17")]
        public IEnumerator T17_LadderJump()
        {
            LevelProfile();
            var ladder = Ladder(out var top);
            SetFeet(ladder.bounds.center.x, ladder.bounds.min.y + 1);
            Call("StartClimbing");
            Call("IgnoreLadderTop", top);
            Input(1, 0, true);
            Assert.That(Climbing, Is.False);
            Assert.That(body.gravityScale, Is.EqualTo(3));
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Grounded, Is.False, "Ladder jump must also consume grounded eligibility.");
            Input();
            Assert.That(Read<float>("coyoteTimer"), Is.EqualTo(0).Within(Ttol));
            yield break;
        }

        // Covers: level support air and landing.
        [UnityTest, Category("PC_T22")]
        public IEnumerator T22_LevelSupportAirAndLanding()
        {
            LevelProfile();
            Fixed();
            Assert.That(Grounded, Is.True);
            Airborne();
            SetFeet(fixtureFloor.bounds.center.x, fixtureFloor.bounds.max.y + .01f);
            body.velocity = Vector2.zero;
            Fixed();
            Assert.That(Grounded, Is.True);
            yield break;
        }

        private sealed class CrateFixture
        {
            public MonoBehaviour Component;
            public Rigidbody2D Body;
            public BoxCollider2D Shape;
        }

        private CrateFixture MakeCrate(float direction = 1f, float gap = .12f)
        {
            var go = new GameObject("FixtureCrate");
            go.transform.SetParent(fixtureRoot.transform, false);
            go.SetActive(false);
            go.layer = LayerMask.NameToLayer("Ground");
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.freezeRotation = true;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = Vector2.one;
            box.sharedMaterial = floorMaterial;
            float x =
                direction > 0 ? shape.bounds.max.x + gap + .5f : shape.bounds.min.x - gap - .5f;
            go.transform.position = new Vector3(x, shape.bounds.center.y, 0);
            var type = controller.GetType().Assembly.GetType("EcoQuest.FloatingCrate");
            Assert.That(type, Is.Not.Null);
            var crate = (MonoBehaviour)go.AddComponent(type);
            type.GetField("solid", AllInstance).SetValue(crate, box);
            type.GetField("waterHeight", AllInstance).SetValue(crate, shape.bounds.min.y - 5f);
            crate.enabled = false;
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return new CrateFixture
            {
                Component = crate,
                Body = rb,
                Shape = box,
            };
        }

        private bool CanPush(CrateFixture c)
        {
            return (bool)InvokeOn(c.Component, "CanPushFrom", shape);
        }

        private void Acquire(CrateFixture c)
        {
            Assert.That(Grounded, Is.True);
            Assert.That(CanPush(c), Is.True, "Invalid test geometry.");
            Call("ToggleCrate", c.Component);
            Assert.That(Pushing, Is.True);
        }

        // Covers: grab release both sides.
        [UnityTest, Category("PC_T29")]
        public IEnumerator T29_GrabReleaseBothSides()
        {
            foreach (float side in new[] { -1f, 1f })
            {
                var c = MakeCrate(side);
                Acquire(c);
                Face(side > 0);
                Call("ToggleCrate", c.Component);
                Assert.That(Pushing, Is.False);
                c.Component.gameObject.SetActive(false);
            }
            yield break;
        }

        // Covers: invalid range and airborne.
        [UnityTest, Category("PC_T30")]
        public IEnumerator T30_InvalidRangeAndAirborne()
        {
            var c = MakeCrate(1, .35f);
            Assert.That(CanPush(c), Is.False);
            Call("ToggleCrate", c.Component);
            Assert.That(Pushing, Is.False);
            c.Component.gameObject.SetActive(false);
            LevelProfile();
            Airborne();
            var near = MakeCrate();
            Assert.That(CanPush(near), Is.True);
            Call("ToggleCrate", near.Component);
            Assert.That(Pushing, Is.False);
            yield break;
        }

        // Covers: release and repeat.
        [UnityTest, Category("PC_T32")]
        public IEnumerator T32_ReleaseAndRepeat()
        {
            var c = MakeCrate();
            Acquire(c);
            InvokeOn(c.Component, "Push", CrateSpeed);
            Call("ReleaseCrate");
            Call("ReleaseCrate");
            Assert.That(Pushing, Is.False);
            Assert.That(c.Body.velocity.x, Is.EqualTo(0).Within(Vtol));
            yield break;
        }

        // Covers: push stop resume.
        [UnityTest, Category("PC_T33")]
        public IEnumerator T33_PushStopResume()
        {
            var c = MakeCrate();
            Acquire(c);
            Input(1);
            Fixed();
            Assert.That(body.velocity.x, Is.EqualTo(CrateSpeed).Within(Vtol));
            Assert.That(c.Body.velocity.x, Is.EqualTo(CrateSpeed).Within(Vtol));
            Input();
            Fixed();
            Assert.That(Pushing, Is.True);
            Assert.That(body.velocity.x, Is.EqualTo(0).Within(Vtol));
            Assert.That(c.Body.velocity.x, Is.EqualTo(0).Within(Vtol));
            Input(1);
            Fixed();
            Assert.That(c.Body.velocity.x, Is.EqualTo(CrateSpeed).Within(Vtol));
            yield break;
        }

        // Covers: opposite direction and jump release.
        [UnityTest, Category("PC_T34")]
        public IEnumerator T34_OppositeDirectionAndJumpRelease()
        {
            var c = MakeCrate();
            Acquire(c);
            Input(-1);
            Assert.That(Pushing, Is.False);
            Acquire(c);
            Input(0, 0, true);
            Assert.That(Pushing, Is.False);
            Assert.That(body.velocity.y, Is.EqualTo(11f).Within(Vtol));
            yield break;
        }

        // Covers: climbing releases crate.
        [UnityTest, Category("PC_T35")]
        public IEnumerator T35_ClimbingReleasesCrate()
        {
            var c = MakeCrate();
            Acquire(c);
            Call("StartClimbing");
            Assert.That(Climbing, Is.True);
            Assert.That(Pushing, Is.False);
            Assert.That(body.gravityScale, Is.EqualTo(0));
            yield break;
        }

        private void VerifyReset(Vector2 checkpoint)
        {
            Assert.That(Vector2.Distance(body.position, checkpoint), Is.LessThanOrEqualTo(Ptol));
            Assert.That(body.velocity.magnitude, Is.LessThanOrEqualTo(.001f));
            Assert.That(Climbing, Is.False);
            Assert.That(Pushing, Is.False);
            Assert.That(body.gravityScale, Is.EqualTo(3));
            Assert.That(Read<Collider2D>("nearbyLadder"), Is.Null);
            Assert.That(Read<Collider2D>("ignoredLadderTop"), Is.Null);
            foreach (
                string timer in new[] { "coyoteTimer", "jumpBufferTimer", "crateEdgeSupportTime" }
            )
                Assert.That(Read<float>(timer), Is.EqualTo(0).Within(Ttol), timer);
        }

        // Covers: reset collision and repeat.
        [UnityTest, Category("PC_T37")]
        public IEnumerator T37_ResetCollisionAndRepeat()
        {
            Ladder(out var top);
            var edge = Box("IgnoredEdge", body.position + Vector2.up * 7, Vector2.one, "Ground");
            Call("StartClimbing");
            Call("IgnoreLadderTop", top);
            Physics2D.IgnoreCollision(shape, edge, true);
            Read<List<Collider2D>>("edgesBeingCleared").Add(edge);
            Write("coyoteTimer", .07f);
            Write("jumpBufferTimer", .08f);
            Write("crateEdgeSupportTime", .05f);
            body.velocity = new Vector2(2, 3);
            Vector2 checkpoint = (Vector2)fixtureRoot.transform.position + new Vector2(-3, .55f);
            Call("ReturnTo", checkpoint);
            VerifyReset(checkpoint);
            Assert.That(Physics2D.GetIgnoreCollision(shape, top), Is.False);
            Assert.That(Physics2D.GetIgnoreCollision(shape, edge), Is.False);
            Assert.That(Read<List<Collider2D>>("edgesBeingCleared").Count, Is.Zero);
            Call("ReturnTo", checkpoint);
            VerifyReset(checkpoint);
            yield break;
        }

        // Covers: reset held crate.
        [UnityTest, Category("PC_T37")]
        public IEnumerator T37_ResetHeldCrate()
        {
            var c = MakeCrate();
            Acquire(c);
            InvokeOn(c.Component, "Push", CrateSpeed);
            Vector2 checkpoint = body.position + Vector2.left * 3;
            Call("ReturnTo", checkpoint);
            VerifyReset(checkpoint);
            Assert.That(c.Body.velocity.x, Is.EqualTo(0).Within(Vtol));
            yield break;
        }

        // Covers: reset after fresh input.
        [UnityTest, Category("PC_T38")]
        public IEnumerator T38_ResetAfterFreshInput()
        {
            LevelProfile();
            Input(1);
            Fixed();
            Write("jumpBufferTimer", .1f);
            Vector2 checkpoint = body.position;
            Call("ReturnTo", checkpoint);
            VerifyReset(checkpoint);
            Input();
            Fixed();
            Assert.That(body.velocity.x, Is.EqualTo(0).Within(Vtol));
            Assert.That(body.velocity.y, Is.EqualTo(0).Within(Vtol));
            Assert.That(Grounded, Is.True);
            Input(1);
            Fixed();
            Assert.That(body.velocity.x, Is.EqualTo(LevelSpeed).Within(Vtol));
            yield break;
        }

        // Covers: reject climbing and submerged crate.
        [UnityTest, Category("PC_T30")]
        public IEnumerator T30_RejectClimbingAndSubmergedCrate()
        {
            var c = MakeCrate();
            Assert.That(CanPush(c), Is.True);
            Call("StartClimbing");
            Call("ToggleCrate", c.Component);
            Assert.That(Pushing, Is.False);
            Call("StopClimbing");
            c.Component.GetType()
                .GetField("waterHeight", AllInstance)
                .SetValue(c.Component, c.Shape.bounds.max.y + .1f);
            Assert.That(CanPush(c), Is.False);
            Call("ToggleCrate", c.Component);
            Assert.That(Pushing, Is.False);
            yield break;
        }
    }
}
#endif
