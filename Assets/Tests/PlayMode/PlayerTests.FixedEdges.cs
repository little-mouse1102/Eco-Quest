#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        private void FixedEdgeFixture(int side, bool outside)
        {
            LevelProfile();
            fixtureFloor.size = new Vector2(4f, .6f);
            Object.DestroyImmediate(shape);
            var box = fixturePlayer.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.06f, 3.19f);
            fixturePlayer.transform.localScale = new Vector3(.43f, .43f, 1f);
            box.sharedMaterial = floorMaterial;
            shape = box; Write("bodyCollider", box);
            Write("cratePlatform", null);
            body.interpolation = RigidbodyInterpolation2D.None;
            Physics2D.SyncTransforms();
            float edge = side < 0 ? fixtureFloor.bounds.min.x : fixtureFloor.bounds.max.x;
            SetFeet(edge + side * (outside ? .025f : -.2f), fixtureFloor.bounds.max.y + .01f);
            body.velocity = Vector2.zero;
        }
        private IEnumerator FixedEdgeDrop(int side)
        {
            FixedEdgeFixture(side, true);
            float top = fixtureFloor.bounds.max.y;
            for (int i = 0; i < 55; i++)
            {
                Phys();
                Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False,
                    "Ordinary fixed platform must retain collision, including its side");
            }
            Assert.That(shape.bounds.min.y, Is.LessThan(top - .3f), "Release at edge must fall");
            Assert.That(Grounded, Is.False);
            yield break;
        }
        private IEnumerator FixedEdgeReverse(int side)
        {
            FixedEdgeFixture(side, false);
            float top = fixtureFloor.bounds.max.y;
            bool outside = false;
            for (int i = 0; i < 18; i++)
            {
                Phys(side);
                Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False,
                    "Walking off must not disable the whole platform");
                if (shape.bounds.min.y < top - .08f) { outside = true; break; }
            }
            Assert.That(outside, Is.True, "Must first leave the deck");
            for (int i = 0; i < 8; i++)
            {
                Phys(-side);
                Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False);
                var distance = shape.Distance(fixtureFloor);
                Assert.That(distance.distance, Is.GreaterThan(-.04f), "Reversing must not penetrate the platform");
            }
            yield break;
        }
        private IEnumerator FixedEdgeJumpBack(int side)
        {
            FixedEdgeFixture(side, true);
            float edge = side < 0 ? fixtureFloor.bounds.min.x : fixtureFloor.bounds.max.x;
            float top = fixtureFloor.bounds.max.y;
            SetFeet(edge + side * (shape.bounds.extents.x + .06f), top - .4f);
            body.velocity = new Vector2(0, LevelJump);
            bool landed = false;
            for (int i = 0; i < 120; i++)
            {
                Phys(i < 12 ? -side : 0);
                Assert.That(Physics2D.GetIgnoreCollision(shape, fixtureFloor), Is.False);
                Assert.That(shape.Distance(fixtureFloor).distance, Is.GreaterThan(-.04f),
                    "Side jump must remain outside solid geometry");
                if (i > 15 && Grounded && shape.bounds.min.y >= top - .04f) { landed = true; break; }
            }
            Assert.That(landed, Is.True, "Jumping back must regain the platform top");
            yield break;
        }
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_JumpBackLeftLands() => FixedEdgeJumpBack(-1);
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_JumpBackRightLands() => FixedEdgeJumpBack(1);
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_ReleaseLeftFalls() => FixedEdgeDrop(-1);
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_ReleaseRightFalls() => FixedEdgeDrop(1);
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_ReverseLeftRemainsSolid() => FixedEdgeReverse(-1);
        [UnityTest, Category("PC_FixedEdges")]
        public IEnumerator Edge_ReverseRightRemainsSolid() => FixedEdgeReverse(1);
    }
}
#endif