#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        private CrateFixture FloatingSupport(bool submerged = true)
        {
            LevelProfile();
            Write("cratePlatform", fixtureFloor);
            fixtureFloor.enabled = false;
            var root = new GameObject("FloatingSupportRoot");
            root.transform.SetParent(fixtureRoot.transform, false);
            root.SetActive(false);
            root.layer = LayerMask.NameToLayer("Interactable");
            root.transform.position = new Vector3(
                body.position.x,
                fixtureRoot.transform.position.y - 4f,
                0f
            );
            var deckBody = root.AddComponent<Rigidbody2D>();
            deckBody.mass = 2f;
            deckBody.gravityScale = 1.9f;
            deckBody.drag = .05f;
            deckBody.angularDrag = .05f;
            deckBody.freezeRotation = true;
            deckBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var child = new GameObject("Crate solid");
            child.transform.SetParent(root.transform, false);
            child.layer = LayerMask.NameToLayer("Ground");
            var solid = child.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1.22f, 1.22f);
            solid.sharedMaterial = floorMaterial;
            var type = controller.GetType().Assembly.GetType("EcoQuest.FloatingCrate");
            Assert.That(type, Is.Not.Null);
            var component = (MonoBehaviour)root.AddComponent(type);
            type.GetField("solid", AllInstance).SetValue(component, solid);
            type.GetField("waterHeight", AllInstance)
                .SetValue(component, root.transform.position.y - (submerged ? .61f * .36f : 2f));
            component.enabled = false;
            root.SetActive(true);
            deckBody.constraints |= RigidbodyConstraints2D.FreezePositionY;
            Physics2D.SyncTransforms();
            Assert.That(solid.attachedRigidbody, Is.SameAs(deckBody));
            Assert.That(solid.GetComponent(type), Is.Null, "FloatingCrate must be on the root.");
            SetFeet(solid.bounds.center.x, solid.bounds.max.y + .15f);
            body.velocity = Vector2.zero;
            for (int i = 0; i < 30; i++)
            {
                Fixed();
                Assert.That(Physics2D.Simulate(Step), Is.True);
            }
            Fixed();
            Assert.That(
                shape.IsTouching(solid),
                Is.True,
                "Fixture must establish actual top contact."
            );
            Assert.That(Grounded, Is.True, "Stationary crate must support the player.");
            deckBody.constraints &= ~RigidbodyConstraints2D.FreezePositionY;
            return new CrateFixture
            {
                Component = component,
                Body = deckBody,
                Shape = solid,
            };
        }

        // Covers: floating crate co-moving support.
        [UnityTest, Category("PC_FloatingCrate")]
        public IEnumerator T40_FloatingCrateCoMovingSupport()
        {
            var c = FloatingSupport();
            foreach (float speed in new[] { 0f, .5f, -.5f })
            {
                c.Body.velocity = body.velocity = Vector2.up * speed;
                Fixed();
                Assert.That(Grounded, Is.True, "Supported player moving with deck, vy=" + speed);
            }
            yield break;
        }

        // Covers: dry crate does not grant upward support.
        [UnityTest, Category("PC_FloatingCrate")]
        public IEnumerator T40_DryCrateDoesNotGrantUpwardSupport()
        {
            var c = FloatingSupport(false);
            c.Body.velocity = body.velocity = Vector2.up * .5f;
            Fixed();
            Assert.That(Grounded, Is.False, "Dry crate must not use floating support exception.");
            yield break;
        }

        // Covers: floating crate no contact rejects upward support.
        [UnityTest, Category("PC_FloatingCrate")]
        public IEnumerator T40_FloatingCrateNoContactRejectsUpwardSupport()
        {
            var c = FloatingSupport();
            c.Body.constraints |= RigidbodyConstraints2D.FreezePositionY;
            SetFeet(c.Shape.bounds.center.x, c.Shape.bounds.max.y + .05f);
            body.gravityScale = 0f;
            body.velocity = Vector2.zero;
            Assert.That(Physics2D.Simulate(Step), Is.True);
            Assert.That(shape.IsTouching(c.Shape), Is.False, "No-contact fixture required.");
            var hits = new RaycastHit2D[4];
            var filter = new ContactFilter2D
            {
                useTriggers = false,
                useLayerMask = true,
                layerMask = 1 << LayerMask.NameToLayer("Ground"),
            };
            int count = shape.Cast(Vector2.down, filter, hits, .075f);
            bool seesDeck = false;
            for (int i = 0; i < count; i++)
                if (hits[i].collider == c.Shape && hits[i].normal.y >= .55f)
                    seesDeck = true;
            Assert.That(seesDeck, Is.True, "Deck must still be within the downward cast range.");
            c.Body.constraints &= ~RigidbodyConstraints2D.FreezePositionY;
            c.Body.velocity = body.velocity = Vector2.up * .5f;
            Fixed();
            Assert.That(
                Grounded,
                Is.False,
                "Matching velocity without contact must not grant support."
            );
            yield break;
        }

        private void FloatingStep(CrateFixture c, float horizontal = 0f)
        {
            Input(horizontal);
            Fixed();
            InvokeOn(c.Component, "FixedUpdate");
            Assert.That(Physics2D.Simulate(Step), Is.True);
        }

        // Covers: floating crate jump return and reject double jump.
        [UnityTest, Category("PC_FloatingCrate")]
        public IEnumerator T40_FloatingCrateJumpReturnAndRejectDoubleJump()
        {
            var c = FloatingSupport();
            for (int i = 0; i < 120; i++)
                FloatingStep(c);
            Fixed();
            Assert.That(Grounded, Is.True, "Loaded crate must settle with support.");
            Input(0f, 0f, true);
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Grounded, Is.False);
            Input(0f, 0f, true);
            Assert.That(
                Read<float>("jumpBufferTimer"),
                Is.GreaterThan(0f),
                "Second request must not be consumed as another jump."
            );
            Write("jumpBufferTimer", 0f);
            Fixed();
            Assert.That(Grounded, Is.False);
            InvokeOn(c.Component, "FixedUpdate");
            Assert.That(Physics2D.Simulate(Step), Is.True);
            float risingSpeed = body.velocity.y;
            Input(0f, 0f, true);
            Assert.That(
                body.velocity.y,
                Is.EqualTo(risingSpeed).Within(Vtol),
                "No second launch after ground refresh."
            );
            Write("jumpBufferTimer", 0f);
            bool descended = false;
            bool landed = false;
            for (int i = 0; i < 150; i++)
            {
                FloatingStep(c);
                if (body.velocity.y < -.1f)
                    descended = true;
                if (descended && Grounded && shape.IsTouching(c.Shape))
                {
                    landed = true;
                    break;
                }
            }
            Assert.That(landed, Is.True, "Player must land back on the buoyant crate.");
            yield break;
        }

        // Covers: floating crate walk off.
        [UnityTest, Category("PC_FloatingCrate")]
        public IEnumerator T40_FloatingCrateWalkOff()
        {
            var c = FloatingSupport();
            for (int i = 0; i < 120; i++)
                FloatingStep(c);
            Fixed();
            Assert.That(Grounded, Is.True);
            bool clear = false;
            for (int i = 0; i < 30; i++)
            {
                FloatingStep(c, 1f);
                if (shape.bounds.min.x > c.Shape.bounds.max.x + .15f)
                {
                    clear = true;
                    break;
                }
            }
            Assert.That(clear, Is.True, "Must completely leave the crate geometry.");
            Fixed();
            Assert.That(Grounded, Is.False, "Fully unsupported player must not remain grounded.");
            for (int i = 0; i < 5; i++)
                FloatingStep(c);
            Assert.That(body.velocity.y, Is.LessThan(-.1f), "Walking off must lead to a fall.");
            yield break;
        }
    }
}
#endif
