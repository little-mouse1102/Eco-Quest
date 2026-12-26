#if UNITY_EDITOR
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class CrateRunwayTests
    {
        private const float Dt = .02f;
        private const float Speed = 1.45f;
        private const float Tol = .04f;
        private static readonly Vector2 Offset = new Vector2(0f, 100f);
        private GameObject fixture;
        private SimulationMode2D oldMode;
        private bool ownsMode;
        private CrateSpecialtyProfile p;

        private sealed class Rig
        {
            public Rigidbody2D Body;
            public SliderJoint2D Joint;
            public BoxCollider2D Solid;
            public BoxCollider2D Wall;
            public Vector2 Start;
        }

        [SetUp]
        public void SetUp()
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<Rigidbody2D>())
                if (
                    b.gameObject.scene.IsValid()
                    && b.gameObject.scene.isLoaded
                    && b.simulated
                    && b.bodyType != RigidbodyType2D.Static
                )
                    Assert.Inconclusive("Run CrateRunwayTests from an empty scene: " + b.name);
            p = CrateSpecialtyProfile.Read();
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(Dt).Within(.0001f));
            oldMode = Physics2D.simulationMode;
            ownsMode = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            fixture = new GameObject("CrateRunway fixture");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (fixture != null)
                    Object.DestroyImmediate(fixture);
            }
            finally
            {
                if (ownsMode)
                {
                    Physics2D.simulationMode = oldMode;
                    ownsMode = false;
                }
            }
        }

        private Rig Build(bool physicalWall)
        {
            var wall = CrateSpecialtyFixture.Child(fixture.transform, "Wall");
            wall.transform.position = p.WallPosition + Offset;
            var wallBox = CrateSpecialtyFixture.Box(wall, p.WallSize);
            var root = CrateSpecialtyFixture.Child(fixture.transform, "Crate");
            root.SetActive(false);
            root.transform.position = p.Start + Offset;
            var body = root.AddComponent<Rigidbody2D>();
            body.mass = p.Mass;
            body.drag = p.Drag;
            body.gravityScale = p.Gravity;
            body.angularDrag = .05f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.None;
            var solid = CrateSpecialtyFixture.Box(
                CrateSpecialtyFixture.Child(root.transform, "Solid"),
                p.Size
            );
            var runway = CrateSpecialtyFixture.Add(root, "CrateRunway");
            CrateSpecialtyFixture.Set(runway, "leftTravel", p.Left);
            CrateSpecialtyFixture.Set(runway, "rightWall", wallBox);
            CrateSpecialtyFixture.Set(runway, "crateShape", solid);
            Physics2D.SyncTransforms();
            root.SetActive(true);
            Physics2D.SyncTransforms();
            var joints = root.GetComponents<SliderJoint2D>();
            Assert.That(joints.Length, Is.EqualTo(1));
            Assert.That(solid.attachedRigidbody, Is.SameAs(body));
            wallBox.enabled = physicalWall;
            return new Rig
            {
                Body = body,
                Joint = joints[0],
                Solid = solid,
                Wall = wallBox,
                Start = p.Start + Offset,
            };
        }

        private void WithinRunway(Rig r)
        {
            Assert.That(
                r.Body.position.x - r.Start.x,
                Is.InRange(-p.Left - Tol, p.Right + Tol),
                "World X limit"
            );
            Assert.That(r.Body.position.y, Is.EqualTo(r.Start.y).Within(Tol), "Vertical drift");
            Assert.That(r.Body.rotation, Is.EqualTo(0f).Within(.1f));
            if (r.Wall.enabled)
                Assert.That(
                    r.Solid.bounds.max.x,
                    Is.LessThanOrEqualTo(r.Wall.bounds.min.x + Tol),
                    "Wall penetration"
                );
        }

        private void Step(Rig r)
        {
            Assert.That(Physics2D.Simulate(Dt), Is.True);
            WithinRunway(r);
        }

        private void Drive(Rig r, int direction, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                r.Body.velocity = new Vector2(direction * Speed, r.Body.velocity.y);
                Step(r);
            }
        }

        private int ReachSteps(int d) =>
            Mathf.CeilToInt((d < 0 ? p.Left : p.Right) / (Speed * Dt) * 1.3f) + 60;

        private void AtEndpoint(Rig r, int d) =>
            Assert.That(
                r.Body.position.x - r.Start.x,
                Is.EqualTo(d < 0 ? -p.Left : p.Right).Within(Tol),
                "Must reach endpoint, not merely stay fixed"
            );

        // Covers: configuration and joint initialization.
        [Test, Category("CR_T01")]
        public void CR_T01_ConfigurationAndJointInitialization()
        {
            var r = Build(true);
            Assert.That(r.Joint.enabled, Is.True);
            Assert.That(r.Joint.connectedBody, Is.Null);
            Assert.That(r.Joint.autoConfigureConnectedAnchor, Is.False);
            Assert.That(r.Joint.connectedAnchor, Is.EqualTo(r.Start));
            Assert.That(r.Joint.autoConfigureAngle, Is.False);
            Assert.That(r.Joint.angle, Is.EqualTo(0f).Within(.001f));
            Assert.That(r.Joint.useLimits, Is.True);
            Assert.That(r.Joint.limits.min, Is.EqualTo(-p.Right).Within(.001f));
            Assert.That(r.Joint.limits.max, Is.EqualTo(p.Left).Within(.001f));
            TestContext.WriteLine($"Current L4 configuration: left={p.Left}, right={p.Right}");
            for (int i = 0; i < 30; i++)
                Step(r);
        }

        // Covers: reaches both joint limits.
        [TestCase(-1), TestCase(1), Category("CR_T02")]
        public void CR_T02_ReachesBothJointLimits(int direction)
        {
            var r = Build(false);
            Drive(r, direction, ReachSteps(direction));
            AtEndpoint(r, direction);
        }

        // Covers: release and reverse from limit.
        [TestCase(-1), TestCase(1), Category("CR_T04")]
        public void CR_T04_ReleaseAndReverseFromLimit(int direction)
        {
            var r = Build(true);
            Drive(r, direction, ReachSteps(direction));
            AtEndpoint(r, direction);
            r.Body.velocity = Vector2.zero;
            for (int i = 0; i < 15; i++)
                Step(r);
            AtEndpoint(r, direction);
            float previous = r.Body.position.x;
            Drive(r, -direction, 25);
            Assert.That(
                (r.Body.position.x - previous) * -direction,
                Is.GreaterThan(.3f),
                "Must leave old limit"
            );
            Drive(r, -direction, ReachSteps(-direction) + ReachSteps(direction));
            AtEndpoint(r, -direction);
        }
    }
}
#endif
