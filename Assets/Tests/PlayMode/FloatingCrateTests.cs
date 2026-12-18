#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    // Crate module only. Use the same default 2D physics scene as the controller tests,
    // manually step physics, and restore global simulation mode even on failure.
    public sealed class FloatingCrateTests
    {
        private const float StepTime = .02f, PushSpeed = 1.45f, PosTolerance = .025f;
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly Vector2 Offset = new Vector2(100f, 100f);
        private SimulationMode2D oldMode;
        private bool ownsMode;
        private GameObject fixture;
        private PhysicsMaterial2D contact;
        private Type crateType;

        private sealed class Profile
        {
            public readonly int Level;
            public readonly Vector2 Start;
            public readonly float Water, Drag;
            public Profile(int level, Vector2 start, float water, float drag)
            { Level = level; Start = start + Offset; Water = water + Offset.y; Drag = drag; }
        }

        private static Profile ActualProfile(int level)
        {
            if (level == 2) return new Profile(2, new Vector2(-1.56f, -.88f), -4.14f, .05f);
            if (level == 4) return new Profile(4, new Vector2(-2.32f, 2.16f), -3.58f, 3.5f);
            throw new ArgumentOutOfRangeException(nameof(level));
        }

        private sealed class Crate
        {
            public Profile Config;
            public MonoBehaviour Component;
            public Rigidbody2D Body;
            public BoxCollider2D Solid, Trigger;
        }

        [SetUp]
        public void SetUp()
        {
            // Physics2D.Simulate advances the shared scene. Never step a live gameplay scene.
            foreach (var body in Resources.FindObjectsOfTypeAll<Rigidbody2D>())
                if (body.gameObject.scene.IsValid() && body.gameObject.scene.isLoaded &&
                    body.simulated && body.bodyType != RigidbodyType2D.Static)
                    Assert.Inconclusive("Run FloatingCrateTests from an empty scene; live body: " + body.name);
            crateType = AppDomain.CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest.FloatingCrate")).FirstOrDefault(t => t != null);
            Assert.That(crateType, Is.Not.Null);
            Assert.That(LayerMask.NameToLayer("Ground"), Is.GreaterThanOrEqualTo(0));
            Assert.That(LayerMask.NameToLayer("Interactable"), Is.GreaterThanOrEqualTo(0));
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(StepTime).Within(.0001f));
            Assert.That(Physics2D.gravity.x, Is.EqualTo(0f).Within(.001f));
            Assert.That(Physics2D.gravity.y, Is.EqualTo(-9.81f).Within(.001f));
            contact = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>("Assets/_EcoQuest/Data/Level1_PlayerContact.physicsMaterial2D");
            Assert.That(contact, Is.Not.Null, "Actual crate solid material.");
            oldMode = Physics2D.simulationMode;
            ownsMode = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            fixture = new GameObject("FloatingCrate module fixture");
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (fixture != null) Object.DestroyImmediate(fixture);
            }
            finally
            {
                if (ownsMode) { Physics2D.simulationMode = oldMode; ownsMode = false; }
            }
        }

        private FieldInfo Field(string name)
        {
            var field = crateType.GetField(name, Flags);
            Assert.That(field, Is.Not.Null, name);
            return field;
        }
        private object Call(Crate c, string method, params object[] args)
        {
            var m = crateType.GetMethod(method, Flags);
            Assert.That(m, Is.Not.Null, method);
            return m.Invoke(c.Component, args);
        }
        private bool Falling(Crate c) => (bool)Field("falling").GetValue(c.Component);
        private bool Submerged(Crate c) => c.Solid.bounds.min.y < c.Config.Water;
        private bool Surface(Crate c, Collider2D surface) => (bool)Call(c, "IsFloatingSurface", surface);
        private bool Locked(Crate c) => (c.Body.constraints & RigidbodyConstraints2D.FreezePositionX) != 0;
        private void Push(Crate c, float speed) => Call(c, "Push", speed);
        private void Tick(Crate c) => Call(c, "FixedUpdate");
        private void Simulate() => Assert.That(Physics2D.Simulate(StepTime), Is.True);
        private void Step(Crate c) { Tick(c); Simulate(); }
        private void Steps(Crate c, int count) { for (int i = 0; i < count; i++) Step(c); }

        private Crate Build(int level)
        {
            var profile = ActualProfile(level);
            var root = new GameObject("Crate L" + level);
            root.transform.SetParent(fixture.transform);
            root.SetActive(false);
            root.layer = LayerMask.NameToLayer("Interactable");
            root.transform.position = profile.Start;
            var body = root.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Dynamic;
            body.mass = 2f;
            body.gravityScale = 1.9f;
            body.drag = profile.Drag;
            body.angularDrag = .05f;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            // Disable render interpolation only for deterministic manual stepping.
            // Actual scene interpolation remains unchanged.
            body.interpolation = RigidbodyInterpolation2D.None;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            var trigger = root.AddComponent<BoxCollider2D>();
            trigger.isTrigger = true;
            trigger.size = new Vector2(1.52f, 1.36f);
            var child = new GameObject("Crate solid");
            child.transform.SetParent(root.transform, false);
            child.layer = LayerMask.NameToLayer("Ground");
            var solid = child.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(1.22f, 1.22f);
            solid.sharedMaterial = contact;
            var component = (MonoBehaviour)root.AddComponent(crateType);
            Field("solid").SetValue(component, solid);
            Field("waterHeight").SetValue(component, profile.Water);
            // Awake still runs upon activation; FixedUpdate is advanced explicitly.
            component.enabled = false;
            root.SetActive(true);
            Physics2D.SyncTransforms();
            Assert.That(solid.attachedRigidbody, Is.SameAs(body));
            return new Crate { Config = profile, Component = component, Body = body, Solid = solid, Trigger = trigger };
        }

        private BoxCollider2D Ground(float left, float right, float top)
        {
            var obj = new GameObject("Controlled dry platform");
            obj.transform.SetParent(fixture.transform);
            obj.layer = LayerMask.NameToLayer("Ground");
            obj.transform.position = new Vector2((left + right) / 2f, top - .25f);
            var collider = obj.AddComponent<BoxCollider2D>();
            collider.size = new Vector2(right - left, .5f);
            // Solid has the actual contact material; platform geometry is synthetic.
            Physics2D.SyncTransforms();
            return collider;
        }

        private float SpawnDeck(Crate c) => c.Config.Start.y - .61f - .025f;
        private BoxCollider2D FlatGround(Crate c) =>
            Ground(c.Config.Start.x - 5f, c.Config.Start.x + 5f, SpawnDeck(c));

        private void SettleOn(Crate c, Collider2D ground)
        {
            Steps(c, 35);
            Assert.That(c.Solid.IsTouching(ground), Is.True, "Fixture must establish real floor contact.");
            Assert.That(Mathf.Abs(c.Body.velocity.y), Is.LessThan(.1f));
            Assert.That(Locked(c), Is.True);
            Assert.That(Submerged(c), Is.False);
            Assert.That(Falling(c), Is.False, "Settled crate must clear falling state.");
        }

        private void Place(Crate c, Vector2 position, Vector2 velocity)
        {
            c.Body.position = position;
            c.Component.transform.position = position;
            Physics2D.SyncTransforms();
            c.Body.velocity = velocity;
            c.Body.WakeUp();
        }

        private void ExpectOtherConstraints(Crate c)
        {
            Assert.That(c.Body.constraints & ~RigidbodyConstraints2D.FreezePositionX,
                Is.EqualTo(RigidbodyConstraints2D.FreezeRotation),
                "Changing X lock must not freeze Y or remove rotation constraint.");
        }

        private BoxCollider2D SideProbe(Crate c)
        {
            var obj = new GameObject("Controlled valid side bounds");
            obj.transform.SetParent(fixture.transform);
            var probe = obj.AddComponent<BoxCollider2D>();
            probe.size = new Vector2(.5f, 1f);
            probe.isTrigger = true;
            MoveSideProbe(c, probe);
            return probe;
        }
        private void MoveSideProbe(Crate c, BoxCollider2D probe)
        {
            probe.transform.position = new Vector2(c.Solid.bounds.min.x - .25f - .05f, c.Solid.bounds.center.y);
            Physics2D.SyncTransforms();
        }
        private bool CanPush(Crate c, Collider2D probe) => (bool)Call(c, "CanPushFrom", probe);

        // Test fixture starts on a narrow ledge. Drive the actual Push API until the body
        // has physically lost contact and is falling, then release once during dry fall.
        private void LaunchAndRelease(Crate c, BoxCollider2D upper)
        {
            SettleOn(c, upper);
            bool falling = false;
            for (int i = 0; i < 100; i++)
            {
                Push(c, PushSpeed);
                Step(c);
                if (!c.Solid.IsTouching(upper) && c.Body.velocity.y < -.2f)
                { falling = true; break; }
            }
            Assert.That(falling, Is.True, "Crate must physically leave the ledge.");
            Assert.That(Submerged(c), Is.False, "Release must occur in dry fall.");
            float vx = c.Body.velocity.x, vy = c.Body.velocity.y;
            Assert.That(vx, Is.GreaterThan(.5f), "Fixture requires meaningful launch momentum.");
            Push(c, 0f);
            Assert.That(c.Body.velocity.x, Is.EqualTo(vx).Within(.005f));
            Assert.That(c.Body.velocity.y, Is.EqualTo(vy).Within(.005f));
            Assert.That(Locked(c), Is.False);
        }

        [TestCase(2), TestCase(4), Category("FC_T01")]
        public void FC_T01_InitializeAndPreserveConstraints(int level)
        {
            var c = Build(level);
            Assert.That((Rigidbody2D)Field("body").GetValue(c.Component), Is.SameAs(c.Body));
            Assert.That(Vector2.Distance((Vector2)Field("start").GetValue(c.Component), c.Config.Start), Is.LessThan(.001f));
            Assert.That(Locked(c), Is.True);
            ExpectOtherConstraints(c);
            Assert.That(Falling(c), Is.False);
            Assert.That(Submerged(c), Is.False);
            Assert.That(c.Body.mass, Is.EqualTo(2f));
            Assert.That(c.Body.gravityScale, Is.EqualTo(1.9f));
            Assert.That(c.Body.drag, Is.EqualTo(c.Config.Drag));
            var floor = FlatGround(c);
            SettleOn(c, floor);
            Assert.That(c.Body.position.x, Is.EqualTo(c.Config.Start.x).Within(PosTolerance));
        }

        [TestCase(2), TestCase(4), Category("FC_T02")]
        public void FC_T02_DryPushStopResumeBothDirections(int level)
        {
            var c = Build(level); var floor = FlatGround(c);
            SettleOn(c, floor);
            foreach (float sign in new[] { 1f, -1f })
            {
                // Command modifies vx only. This is a controlled API assertion.
                c.Body.velocity = new Vector2(0f, .2f);
                Push(c, sign * PushSpeed);
                Assert.That(c.Body.velocity.x, Is.EqualTo(sign * PushSpeed).Within(.001f));
                Assert.That(c.Body.velocity.y, Is.EqualTo(.2f).Within(.001f));
                Assert.That(Locked(c), Is.False);
                ExpectOtherConstraints(c);
                c.Body.velocity = new Vector2(c.Body.velocity.x, 0f);
                float before = c.Body.position.x;
                for (int i = 0; i < 20; i++) { Push(c, sign * PushSpeed); Step(c); }
                Assert.That((c.Body.position.x - before) * sign, Is.GreaterThan(.2f));
                Assert.That(c.Solid.IsTouching(floor), Is.True);
                Push(c, 0f); Push(c, 0f);
                Assert.That(Locked(c), Is.True);
                ExpectOtherConstraints(c);
                float stoppedAt = c.Body.position.x;
                Steps(c, 25);
                Assert.That(c.Body.position.x, Is.EqualTo(stoppedAt).Within(PosTolerance));
                Assert.That(Mathf.Abs(c.Body.velocity.x), Is.LessThan(.05f));
            }
        }

        [Test, Category("FC_T03")]
        public void FC_T03_DryFallMomentumThenPhysicalLanding()
        {
            var c = Build(2);
            float top = SpawnDeck(c);
            var upper = Ground(c.Config.Start.x - 4f, c.Config.Start.x + .20f, top);
            var lower = Ground(c.Config.Start.x - 3f, c.Config.Start.x + 7f, top - 1.5f);
            Assert.That(lower.bounds.max.y, Is.GreaterThan(c.Config.Water));
            LaunchAndRelease(c, upper);
            float releaseX = c.Body.position.x;
            bool landed = false;
            int flightSteps = 0;
            for (int i = 0; i < 100; i++)
            {
                Step(c);
                Assert.That(Submerged(c), Is.False);
                if (c.Solid.IsTouching(lower)) { landed = true; break; }
                flightSteps++;
                Assert.That(Locked(c), Is.False, "Do not end dry free flight before ground contact.");
                Assert.That(c.Body.velocity.x, Is.GreaterThan(.25f), "Dry fall must retain motion.");
            }
            Assert.That(flightSteps, Is.GreaterThanOrEqualTo(2));
            Assert.That(landed, Is.True, "Real lower floor contact required.");
            Assert.That(c.Body.position.x, Is.GreaterThan(releaseX + .04f));
            Steps(c, 25);
            Assert.That(c.Solid.IsTouching(lower), Is.True);
            Assert.That(Locked(c), Is.True, "Landing must restore horizontal lock.");
            Assert.That(Falling(c), Is.False);
            float landedX = c.Body.position.x;
            Steps(c, 25);
            Assert.That(c.Body.position.x, Is.EqualTo(landedX).Within(PosTolerance));
            Assert.That(Mathf.Abs(c.Body.velocity.x), Is.LessThan(.05f));
        }

        [Test, Category("FC_T04")]
        public void FC_T04_DryLaunchToWaterLocksHorizontalMotion()
        {
            var c = Build(2);
            var upper = Ground(c.Config.Start.x - 4f, c.Config.Start.x + .20f, SpawnDeck(c));
            var probe = SideProbe(c);
            Assert.That(CanPush(c, probe), Is.True, "Dry-side eligibility precondition.");
            LaunchAndRelease(c, upper);
            bool entered = false;
            for (int i = 0; i < 120; i++)
            {
                Step(c);
                if (Submerged(c)) { entered = true; break; }
            }
            Assert.That(entered, Is.True, "Crate must naturally enter water from the dry ledge.");
            Tick(c); // First crate update observing submerged state.
            Assert.That(Locked(c), Is.True);
            Assert.That(Falling(c), Is.False);
            ExpectOtherConstraints(c);
            float lockedX = c.Body.position.x;
            Simulate(); // Consume the buoyancy force from that tick.
            Steps(c, 150);
            Assert.That(c.Body.position.x, Is.EqualTo(lockedX).Within(PosTolerance));
            Assert.That(Submerged(c), Is.True);
            Assert.That(c.Solid.bounds.max.y, Is.GreaterThan(c.Config.Water));
            Assert.That(Mathf.Abs(c.Body.velocity.x), Is.LessThan(.05f));
            MoveSideProbe(c, probe);
            Assert.That(CanPush(c, probe), Is.False, "Even valid side geometry cannot enable submerged grab.");
            Assert.That(Surface(c, c.Solid), Is.True);
        }

        [TestCase(-.4f), TestCase(.25f), Category("FC_T05")]
        public void FC_T05_UnloadedBuoyancySettlesFromBothDepths(float offsetFromNominalCenter)
        {
            var c = Build(2);
            float nominalCenter = c.Config.Water + .61f * .36f;
            var start = new Vector2(c.Config.Start.x + 1f, nominalCenter + offsetFromNominalCenter);
            Place(c, start, Vector2.zero);
            Assert.That(Submerged(c), Is.True);
            float minY = float.PositiveInfinity, maxY = float.NegativeInfinity;
            for (int i = 0; i < 200; i++)
            {
                Step(c);
                Assert.That(c.Body.position.x, Is.EqualTo(start.x).Within(PosTolerance));
                if (i >= 150)
                {
                    minY = Mathf.Min(minY, c.Body.position.y); maxY = Mathf.Max(maxY, c.Body.position.y);
                    Assert.That(Mathf.Abs(c.Body.velocity.y), Is.LessThan(.15f), "Settled vertical-speed tolerance.");
                    Assert.That(Submerged(c), Is.True);
                    Assert.That(c.Solid.bounds.max.y, Is.GreaterThan(c.Config.Water));
                }
            }
            Assert.That(maxY - minY, Is.LessThan(.08f), "No sustained oscillation in final second.");
            Assert.That(Locked(c), Is.True);
            // Gameplay oracle is a stable partly-submerged deck, not exact spring coefficient.
            Assert.That(c.Body.position.y, Is.InRange(c.Config.Water - .1f, c.Config.Water + .61f));
        }

        [Test, Category("FC_T06")]
        public void FC_T06_FloatingSurfaceRequiresOwnSolidAndWater()
        {
            var c = Build(2);
            var unrelated = Ground(c.Config.Start.x + 10f, c.Config.Start.x + 12f, c.Config.Start.y);
            Assert.That(Surface(c, c.Solid), Is.False, "Dry crate.");
            Place(c, new Vector2(c.Config.Start.x, c.Config.Water + .2f), Vector2.zero);
            Assert.That(Submerged(c), Is.True);
            Assert.That(Surface(c, c.Solid), Is.True);
            Assert.That(Surface(c, c.Trigger), Is.False, "Same Rigidbody2D root trigger is not solid support.");
            Assert.That(Surface(c, unrelated), Is.False);
            Assert.That(Surface(c, null), Is.False);
        }

        [TestCase(2), TestCase(4), Category("FC_T07"), Category("Characterization")]
        public void FC_T07_DeepResetThresholdAndRepeatedReuse(int level)
        {
            var c = Build(level);
            var floor = FlatGround(c);
            float threshold = c.Config.Water - 2f;
            // Shared fallback in L4 is synthetic: the real runway limits its motion.
            foreach (float delta in new[] { .02f, 0f })
            {
                var near = new Vector2(c.Config.Start.x + 2f, threshold + delta);
                Place(c, near, Vector2.zero);
                Assert.That(c.Body.position.y, Is.GreaterThanOrEqualTo(threshold));
                Tick(c);
                Assert.That(Vector2.Distance(c.Body.position, near), Is.LessThan(.002f),
                    "At or above the strict reset boundary must not teleport.");
                Simulate();
            }
            for (int run = 0; run < 2; run++)
            {
                Place(c, c.Config.Start + new Vector2(2f, .3f), Vector2.zero);
                Push(c, PushSpeed);
                c.Body.velocity = new Vector2(PushSpeed, -1f);
                Tick(c); Assert.That(Falling(c), Is.True); Simulate();
                Place(c, new Vector2(c.Config.Start.x + 2f, threshold - .02f), new Vector2(PushSpeed, -2f));
                Tick(c);
                Assert.That(Vector2.Distance(c.Body.position, c.Config.Start), Is.LessThan(.002f));
                Assert.That(c.Body.velocity.magnitude, Is.LessThan(.001f));
                Assert.That(Locked(c), Is.True); Assert.That(Falling(c), Is.False);
                ExpectOtherConstraints(c);
                Simulate();
                SettleOn(c, floor);
                float x = c.Body.position.x;
                for (int i = 0; i < 12; i++) { Push(c, PushSpeed); Step(c); }
                Assert.That(Locked(c), Is.False);
                Assert.That(c.Body.position.x, Is.GreaterThan(x + .08f), "Reset crate can be pushed again.");
                Push(c, 0f); Steps(c, 5);
            }
        }

        [Test, Category("FC_T08")]
        public void FC_T08_PromptAndNonPlayerInteraction()
        {
            var c = Build(2);
            var other = new GameObject("Not a player"); other.transform.SetParent(fixture.transform);
            Assert.That((string)Call(c, "GetPrompt"), Does.Contain("Grab or release crate"));
            Vector2 before = c.Body.position;
            Call(c, "Interact", other);
            Assert.That(c.Body.position, Is.EqualTo(before));
            Assert.That(c.Body.velocity, Is.EqualTo(Vector2.zero));
            Assert.That(Locked(c), Is.True);
        }
    }
}
#endif
