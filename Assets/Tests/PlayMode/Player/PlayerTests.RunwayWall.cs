#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        // Covers: L4 short drop retains grip until landing.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_ShortDropRetainsGripUntilLanding()
        {
            var crate = RunwayWallFixture(out var wall);
            Input();
            Fixed();
            Call("ToggleCrate", crate);
            Assert.That(Pushing, Is.True);
            Write("isGrounded", false);
            body.velocity = Vector2.down;
            for (int i = 0; i < 10; i++)
                Call("UpdateCrateGrip");
            Assert.That(Pushing, Is.True, "Brief step down retains grip");
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            float direction = (float)InvokeOn(crate, "SideFrom", body.position.x);
            Input(direction);
            Fixed();
            Assert.That(Pushing, Is.True, "Landing resumes without another grab request");
            Assert.That(
                crate.GetComponent<Rigidbody2D>().velocity.x,
                Is.EqualTo(direction * 1.45f).Within(.001f)
            );
            yield break;
        }

        // Covers: L4 drop grip allows release and times out.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_DropGripAllowsReleaseAndTimesOut()
        {
            var crate = RunwayWallFixture(out var wall);
            Input();
            Fixed();
            Call("ToggleCrate", crate);
            Write("isGrounded", false);
            body.velocity = Vector2.down;
            Call("UpdateCrateGrip");
            Assert.That(Pushing, Is.True);
            Call("ToggleCrate", crate);
            Assert.That(Pushing, Is.False, "E releases during a drop");
            Write("isGrounded", true);
            Call("ToggleCrate", crate);
            Write("isGrounded", false);
            for (int i = 0; i < Mathf.CeilToInt(.5f / Time.fixedDeltaTime); i++)
                Call("UpdateCrateGrip");
            Assert.That(Pushing, Is.False, "Prolonged fall releases");
            yield break;
        }

        // Covers: L4 drop grip preserves jump and ordinary crate release.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_DropGripPreservesJumpAndOrdinaryCrateRelease()
        {
            var crate = RunwayWallFixture(out var wall);
            Input();
            Fixed();
            Call("ToggleCrate", crate);
            Input(0, 0, true);
            Assert.That(Pushing, Is.False);
            Object.DestroyImmediate(
                crate.GetComponent(controller.GetType().Assembly.GetType("EcoQuest.CrateRunway"))
            );
            Write("isGrounded", true);
            body.velocity = Vector2.zero;
            Call("ToggleCrate", crate);
            Assert.That(Pushing, Is.True);
            Write("isGrounded", false);
            body.velocity = Vector2.down;
            Call("UpdateCrateGrip");
            Assert.That(Pushing, Is.False, "Ordinary crates retain immediate airborne release");
            yield break;
        }

        private MonoBehaviour RunwayWallFixture(out BoxCollider2D wall, float playerX = 1.1514f)
        {
            LevelProfile();
            fixtureFloor.enabled = false;
            Object.DestroyImmediate(shape);
            var box = fixturePlayer.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.06f, 3.19f);
            box.sharedMaterial = floorMaterial;
            shape = box;
            Write("bodyCollider", box);
            fixturePlayer.transform.localScale = new Vector3(.43f, .43f, 1);
            Write("initialScale", fixturePlayer.transform.localScale);
            body.interpolation = RigidbodyInterpolation2D.None;
            Vector2 origin = fixtureRoot.transform.position;
            wall = Box(
                "L4 narrow wall",
                origin + new Vector2(1.44f, 1.95f),
                new Vector2(.54f, 1f),
                "Ground"
            );
            var go = new GameObject("L4 runway crate");
            go.SetActive(false);
            go.transform.SetParent(fixtureRoot.transform, false);
            go.transform.position = origin + new Vector2(playerX - 1.0679f, 2.16f);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0;
            rb.constraints = RigidbodyConstraints2D.FreezeAll;
            var child = new GameObject("L4 crate solid");
            child.transform.SetParent(go.transform, false);
            child.layer = LayerMask.NameToLayer("Ground");
            var solid = child.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1.22f, 1.22f);
            solid.sharedMaterial = floorMaterial;
            var assembly = controller.GetType().Assembly;
            var crate = (MonoBehaviour)go.AddComponent(assembly.GetType("EcoQuest.FloatingCrate"));
            crate.GetType().GetField("solid", AllInstance).SetValue(crate, solid);
            crate.GetType().GetField("waterHeight", AllInstance).SetValue(crate, -100f);
            crate.enabled = false;
            var runway = go.AddComponent(assembly.GetType("EcoQuest.CrateRunway"));
            runway.GetType().GetField("rightWall", AllInstance).SetValue(runway, wall);
            runway.GetType().GetField("crateShape", AllInstance).SetValue(runway, solid);
            runway.GetType().GetField("leftTravel", AllInstance).SetValue(runway, 1.75f);
            go.SetActive(true);
            Write("cratePlatform", solid);
            Physics2D.SyncTransforms();
            SetFeet(origin.x + playerX, wall.bounds.max.y + .015f);
            body.velocity = Vector2.zero;
            for (int i = 0; i < 10; i++)
                Assert.That(Physics2D.Simulate(Step), Is.True);
            Write("coyoteTimer", 0f);
            Write("jumpBufferTimer", 0f);
            Assert.That(shape.IsTouching(wall), Is.True, "Actual wall-top contact required");
            Assert.That(
                shape.bounds.center.x,
                Is.LessThan(wall.bounds.min.x),
                "Reproduce centre just outside wall while feet are supported"
            );
            return crate;
        }

        // Covers: L4 wall narrow snapshot foothold can grab and jump.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_WallNarrowSnapshotFootholdCanGrabAndJump()
        {
            var crate = RunwayWallFixture(out var wall, .9295f);
            float overlap = shape.bounds.max.x - wall.bounds.min.x;
            Assert.That(overlap, Is.InRange(.18f, .22f), "Reproduce the second reported foothold");
            Input();
            Fixed();
            Assert.That(
                Grounded,
                Is.True,
                "Actual upward support must not be rejected by a width ratio"
            );
            Call("ToggleCrate", crate);
            Assert.That(Pushing, Is.True);
            Call("ReleaseCrate");
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(.05f));
            Assert.That(Grounded, Is.False);
            yield break;
        }

        // Covers: L4 wall foothold restores ground and grab.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_WallFootholdRestoresGroundAndGrab()
        {
            var crate = RunwayWallFixture(out var wall);
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            Assert.That((bool)InvokeOn(crate, "CanPushFrom", shape), Is.True);
            Call("ToggleCrate", crate);
            Assert.That(Pushing, Is.True, "Ground qualification must no longer reject grabbing");
            Call("ReleaseCrate");
            yield break;
        }

        // Covers: L4 wall foothold can jump without second impulse.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_WallFootholdCanJumpWithoutSecondImpulse()
        {
            RunwayWallFixture(out var wall);
            Input();
            Fixed();
            Assert.That(Grounded, Is.True);
            Input(0, 0, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(.05f));
            Assert.That(Grounded, Is.False);
            Assert.That(Physics2D.Simulate(Step), Is.True);
            Fixed();
            float vy = body.velocity.y;
            Input(0, 0, true);
            Assert.That(
                body.velocity.y,
                Is.LessThanOrEqualTo(vy + .05f),
                "No unintended second jump"
            );
            yield break;
        }

        // Covers: L4 wall foothold does not automatically slide.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_WallFootholdDoesNotAutomaticallySlide()
        {
            RunwayWallFixture(out var wall);
            float x = body.position.x;
            for (int i = 0; i < 20; i++)
                Phys();
            Assert.That(Grounded, Is.True);
            Assert.That(body.position.x, Is.EqualTo(x).Within(.02f));
            Assert.That(Physics2D.GetIgnoreCollision(shape, wall), Is.False);
            yield break;
        }

        // Covers: L4 wall recovery rejects airborne and ignored contact.
        [UnityTest, Category("PC_RunwayWall")]
        public IEnumerator L4_WallRecoveryRejectsAirborneAndIgnoredContact()
        {
            RunwayWallFixture(out var wall);
            body.velocity = Vector2.up * 3f;
            Assert.That((bool)Call("HasRunwayWallSupport"), Is.False, "Rising jump is not support");
            body.velocity = Vector2.zero;
            Physics2D.IgnoreCollision(shape, wall, true);
            Assert.That(
                (bool)Call("HasRunwayWallSupport"),
                Is.False,
                "Ignored wall is not support"
            );
            yield break;
        }
    }
}
#endif
