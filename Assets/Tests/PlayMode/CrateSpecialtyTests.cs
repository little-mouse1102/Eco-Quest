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
    // Read the L4 configuration without loading the gameplay scene.
    internal sealed class CrateSpecialtyProfile
    {
        private const string Scene = "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity";
        public Vector2 Start, Size, WallPosition, WallSize;
        public float Left, Clear, Mass, Drag, Gravity;
        public float Right => WallPosition.x - WallSize.x / 2f - (Start.x + Size.x / 2f) - .01f;

        private static string Val(string d, string k)
        {
            var m = Regex.Match(d, @"^  " + Regex.Escape(k) + @": *(.*)$", RegexOptions.Multiline);
            Assert.That(m.Success, Is.True, k);
            return m.Groups[1].Value.Trim();
        }
        private static string Ref(string d, string k) => Regex.Match(Val(d, k), @"fileID: (-?\d+)").Groups[1].Value;
        private static string Id(string d) => Regex.Match(d, @"^--- !u!\d+ &(-?\d+)").Groups[1].Value;
        private static string Doc(string[] ds, string id) => ds.Single(d => Id(d) == id && id != "");
        private static string Component(string[] ds, string go, int type) => ds.Single(d =>
            d.StartsWith("--- !u!" + type + " ") && Ref(d, "m_GameObject") == go);
        private static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);
        private static Vector2 XY(string d, string k)
        {
            var m = Regex.Match(Val(d, k), @"x: ([^,]+), y: ([^,}]+)");
            Assert.That(m.Success, Is.True, k);
            return new Vector2(Num(m.Groups[1].Value), Num(m.Groups[2].Value));
        }
        private static string Script(string[] ds, string name)
        {
            string guid = AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/Level4/" + name + ".cs");
            Assert.That(guid, Is.Not.Empty);
            return ds.Single(d => d.StartsWith("--- !u!114 ") && d.Contains("guid: " + guid));
        }
        private static void Identity(string t)
        {
            Assert.That(XY(t, "m_LocalScale"), Is.EqualTo(Vector2.one));
            Assert.That(Val(t, "m_LocalRotation"), Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
        }
        private static void Solid(string d)
        {
            Assert.That(Val(d, "m_IsTrigger"), Is.EqualTo("0"));
            Assert.That(Val(d, "m_Enabled"), Is.EqualTo("1"));
            Assert.That(XY(d, "m_Offset"), Is.EqualTo(Vector2.zero));
        }
        public static CrateSpecialtyProfile Read()
        {
            var ds = Regex.Split(File.ReadAllText(Scene), @"(?=^--- !u!)", RegexOptions.Multiline);
            var run = Script(ds, "CrateRunway");
            var cover = Script(ds, "CrateCoveredTrash");
            string root = Ref(run, "m_GameObject");
            Assert.That(Ref(cover, "m_GameObject"), Is.EqualTo(root));
            Assert.That(Val(run, "m_Enabled"), Is.EqualTo("1"));
            Assert.That(Val(cover, "m_Enabled"), Is.EqualTo("1"));
            var tr = Component(ds, root, 4);
            var rb = Component(ds, root, 50);
            Identity(tr);
            Assert.That(Ref(tr, "m_Father"), Is.EqualTo("0"));
            Assert.That(Val(rb, "m_BodyType"), Is.EqualTo("0"));
            Assert.That(Val(rb, "m_Constraints"), Is.EqualTo("4"));
            string solidId = Ref(run, "crateShape");
            Assert.That(Ref(cover, "crate"), Is.EqualTo(solidId));
            var solid = Doc(ds, solidId);
            var st = Component(ds, Ref(solid, "m_GameObject"), 4);
            Identity(st); Solid(solid);
            Assert.That(Ref(st, "m_Father"), Is.EqualTo(Id(tr)));
            Assert.That(XY(st, "m_LocalPosition"), Is.EqualTo(Vector2.zero));
            var wall = Doc(ds, Ref(run, "rightWall"));
            var wt = Component(ds, Ref(wall, "m_GameObject"), 4);
            Identity(wt); Solid(wall);
            Assert.That(Ref(wt, "m_Father"), Is.EqualTo("0"));
            var trash = Doc(ds, Ref(cover, "trash"));
            Assert.That(Val(trash, "m_Name"), Is.EqualTo("Blue T-shirt"));
            Assert.That(Val(trash, "m_IsActive"), Is.EqualTo("0"));
            var p = new CrateSpecialtyProfile {
                Start = XY(tr, "m_LocalPosition"), Size = XY(solid, "m_Size"),
                WallPosition = XY(wt, "m_LocalPosition"), WallSize = XY(wall, "m_Size"),
                Left = Num(Val(run, "leftTravel")), Clear = Num(Val(cover, "clearDistance")),
                Mass = Num(Val(rb, "m_Mass")), Drag = Num(Val(rb, "m_LinearDrag")),
                Gravity = Num(Val(rb, "m_GravityScale"))
            };
            Assert.That(p.Left, Is.GreaterThan(0f));
            Assert.That(p.Right, Is.GreaterThan(0f));
            Assert.That(p.Clear, Is.EqualTo(.88f), "Confirmed reveal threshold");
            return p;
        }
    }

    internal static class CrateSpecialtyFixture
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        public static MonoBehaviour Add(GameObject root, string name)
        {
            var t = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("EcoQuest." + name)).FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return (MonoBehaviour)root.AddComponent(t);
        }
        public static void Set(MonoBehaviour c, string name, object value)
        {
            var f = c.GetType().GetField(name, Flags);
            Assert.That(f, Is.Not.Null, name);
            f.SetValue(c, value);
        }
        public static GameObject Child(Transform parent, string name)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); return go;
        }
        public static BoxCollider2D Box(GameObject go, Vector2 size)
        {
            var box = go.AddComponent<BoxCollider2D>(); box.size = size; return box;
        }
    }

    public sealed class CrateRunwayTests
    {
        private const float Dt = .02f, Speed = 1.45f, Tol = .04f;
        private static readonly Vector2 Offset = new Vector2(0f, 100f);
        private GameObject fixture;
        private SimulationMode2D oldMode;
        private bool ownsMode;
        private CrateSpecialtyProfile p;
        private sealed class Rig
        {
            public Rigidbody2D Body;
            public SliderJoint2D Joint;
            public BoxCollider2D Solid, Wall;
            public Vector2 Start;
        }
        [SetUp]
        public void SetUp()
        {
            foreach (var b in Resources.FindObjectsOfTypeAll<Rigidbody2D>())
                if (b.gameObject.scene.IsValid() && b.gameObject.scene.isLoaded &&
                    b.simulated && b.bodyType != RigidbodyType2D.Static)
                    Assert.Inconclusive("Run CrateRunwayTests from an empty scene: " + b.name);
            p = CrateSpecialtyProfile.Read();
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(Dt).Within(.0001f));
            oldMode = Physics2D.simulationMode; ownsMode = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            fixture = new GameObject("CrateRunway fixture");
        }
        [TearDown]
        public void TearDown()
        {
            try { if (fixture != null) Object.DestroyImmediate(fixture); }
            finally { if (ownsMode) { Physics2D.simulationMode = oldMode; ownsMode = false; } }
        }
        private Rig Build(bool physicalWall)
        {
            var wall = CrateSpecialtyFixture.Child(fixture.transform, "Wall");
            wall.transform.position = p.WallPosition + Offset;
            var wallBox = CrateSpecialtyFixture.Box(wall, p.WallSize);
            var root = CrateSpecialtyFixture.Child(fixture.transform, "Crate");
            root.SetActive(false); root.transform.position = p.Start + Offset;
            var body = root.AddComponent<Rigidbody2D>();
            body.mass = p.Mass; body.drag = p.Drag; body.gravityScale = p.Gravity;
            body.angularDrag = .05f; body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.None;
            var solid = CrateSpecialtyFixture.Box(CrateSpecialtyFixture.Child(root.transform, "Solid"), p.Size);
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
            // Disable wall AFTER Awake to isolate the joint from physical wall contact.
            wallBox.enabled = physicalWall;
            return new Rig { Body = body, Joint = joints[0], Solid = solid, Wall = wallBox, Start = p.Start + Offset };
        }
        private void WithinRunway(Rig r)
        {
            Assert.That(r.Body.position.x - r.Start.x, Is.InRange(-p.Left - Tol, p.Right + Tol), "World X limit");
            Assert.That(r.Body.position.y, Is.EqualTo(r.Start.y).Within(Tol), "Vertical drift");
            Assert.That(r.Body.rotation, Is.EqualTo(0f).Within(.1f));
            if (r.Wall.enabled) Assert.That(r.Solid.bounds.max.x, Is.LessThanOrEqualTo(r.Wall.bounds.min.x + Tol), "Wall penetration");
        }
        private void Step(Rig r) { Assert.That(Physics2D.Simulate(Dt), Is.True); WithinRunway(r); }
        private void Drive(Rig r, int direction, int steps)
        {
            for (int i = 0; i < steps; i++)
            {
                // Controlled input; FloatingCrate.Push has its own module tests.
                r.Body.velocity = new Vector2(direction * Speed, r.Body.velocity.y);
                Step(r);
            }
        }
        private int ReachSteps(int d) => Mathf.CeilToInt((d < 0 ? p.Left : p.Right) / (Speed * Dt) * 1.3f) + 60;
        private void AtEndpoint(Rig r, int d) => Assert.That(r.Body.position.x-r.Start.x,
            Is.EqualTo(d < 0 ? -p.Left : p.Right).Within(Tol), "Must reach endpoint, not merely stay fixed");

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
            for (int i = 0; i < 30; i++) Step(r);
        }
        [TestCase(-1), TestCase(1), Category("CR_T02")]
        public void CR_T02_ReachesBothJointLimits(int direction)
        {
            var r = Build(false); Drive(r, direction, ReachSteps(direction)); AtEndpoint(r, direction);
        }
        [TestCase(-1), TestCase(1), Category("CR_T03")]
        public void CR_T03_SustainedDriveAtLimit(int direction)
        {
            var r = Build(true); Drive(r, direction, ReachSteps(direction)); AtEndpoint(r, direction);
            float first = r.Body.position.x;
            Drive(r, direction, 150); AtEndpoint(r, direction);
            Assert.That(r.Body.position.x, Is.EqualTo(first).Within(Tol), "Progressive creep");
        }
        [TestCase(-1), TestCase(1), Category("CR_T04")]
        public void CR_T04_ReleaseAndReverseFromLimit(int direction)
        {
            var r = Build(true); Drive(r, direction, ReachSteps(direction)); AtEndpoint(r, direction);
            r.Body.velocity = Vector2.zero;
            for (int i = 0; i < 15; i++) Step(r);
            AtEndpoint(r, direction);
            float previous = r.Body.position.x;
            Drive(r, -direction, 25);
            Assert.That((r.Body.position.x - previous) * -direction, Is.GreaterThan(.3f), "Must leave old limit");
            Drive(r, -direction, ReachSteps(-direction) + ReachSteps(direction)); AtEndpoint(r, -direction);
        }
    }

    public sealed class CrateCoveredTrashTests
    {
        private GameObject fixture;
        private CrateSpecialtyProfile p;
        private sealed class Rig
        {
            public GameObject Root, Trash;
            public BoxCollider2D Solid;
            public MonoBehaviour Cover;
            public Vector2 Origin, RootOrigin;
        }
        [SetUp]
        public void SetUp()
        {
            p = CrateSpecialtyProfile.Read();
            fixture = new GameObject("CrateCoveredTrash fixture");
        }
        [TearDown]
        public void TearDown()
        {
            if (fixture != null) Object.DestroyImmediate(fixture);
        }
        private Rig Build(float? x = null)
        {
            var root = CrateSpecialtyFixture.Child(fixture.transform, "Crate");
            root.SetActive(false);
            var pos = new Vector2(x ?? p.Start.x, p.Start.y + 100f);
            root.transform.position = pos;
            var solid = CrateSpecialtyFixture.Box(CrateSpecialtyFixture.Child(root.transform, "Solid"), p.Size);
            var trash = CrateSpecialtyFixture.Child(fixture.transform, "Initially hidden shirt");
            trash.SetActive(false);
            var cover = CrateSpecialtyFixture.Add(root, "CrateCoveredTrash");
            CrateSpecialtyFixture.Set(cover, "crate", solid);
            CrateSpecialtyFixture.Set(cover, "trash", trash);
            CrateSpecialtyFixture.Set(cover, "clearDistance", p.Clear);
            root.SetActive(true);
            Physics2D.SyncTransforms();
            Assert.That(cover.enabled, Is.True);
            Assert.That(trash.activeSelf, Is.False);
            return new Rig { Root = root, Solid = solid, Trash = trash, Cover = cover,
                Origin = solid.bounds.center, RootOrigin = pos };
        }
        private static float Move(Rig r, float dx)
        {
            r.Root.transform.position = r.RootOrigin + new Vector2(dx, 0f);
            Physics2D.SyncTransforms();
            return Vector2.Distance(r.Origin, r.Solid.bounds.center);
        }
        private static void Tick(Rig r)
        {
            Assert.That(r.Cover.enabled, Is.True, "Do not invoke a disabled component through reflection");
            var method = r.Cover.GetType().GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(r.Cover, null);
        }
        private static void Hidden(Rig r)
        {
            Assert.That(r.Trash.activeSelf, Is.False);
            Assert.That(r.Cover.enabled, Is.True);
        }
        private static void Revealed(Rig r)
        {
            Assert.That(r.Trash.activeSelf, Is.True);
            Assert.That(r.Cover.enabled, Is.False, "Reveal must be a one-shot transition.");
        }
        [Test, Category("CT_T01")]
        public void CT_T01_InitialPositionAndHiddenState()
        {
            var r = Build();
            Assert.That(r.Origin.x, Is.EqualTo(p.Start.x).Within(.001f));
            Tick(r); Hidden(r);
            Move(r, p.Clear * .5f);
            Tick(r); Hidden(r);
        }
        [TestCase(-1, -1), TestCase(1, -1), TestCase(-1, 1), TestCase(1, 1), Category("CT_T02")]
        public void CT_T02_ThresholdAdjacent(int direction, int side)
        {
            var r = Build();
            float actual = Move(r, direction * (p.Clear + side * .01f));
            Assert.That(actual, Is.EqualTo(p.Clear + side * .01f).Within(.001f), "Fixture displacement");
            Tick(r);
            if (side < 0) Hidden(r); else Revealed(r);
        }
        [TestCase(-1), TestCase(1), Category("CT_T02")]
        public void CT_T02_ExactThreshold(int direction)
        {
            // Collider bounds are reconstructed from single-precision AABB edges.
            // Search near nominal positions without changing the actual collider
            // geometry, threshold, captured start or comparison oracle.
            float thresholdSquared = p.Clear * p.Clear;
            float closest = float.NaN, closestError = float.PositiveInfinity;
            foreach (float origin in new[] { p.Start.x, 0f, -direction * p.Clear,
                .25f, -.25f, .5f, -.5f, 1f, -1f })
            {
                var r = Build(origin);
                for (int i = 0; i <= 32; i++)
                {
                    // Alternate around nominal X (0, +1, -1, +2, -2, ...).
                    int delta = i == 0 ? 0 : ((i + 1) / 2) * (i % 2 == 1 ? 1 : -1);
                    Move(r, direction * p.Clear + delta * .0000001f);
                    float measuredSquared = ((Vector2)r.Solid.bounds.center - r.Origin).sqrMagnitude;
                    float error = Mathf.Abs(measuredSquared - thresholdSquared);
                    if (error < closestError) { closest = measuredSquared; closestError = error; }
                    if (measuredSquared != thresholdSquared) continue;
                    TestContext.WriteLine($"Exact measured squared displacement={measuredSquared:R}; origin={r.Origin.x:R}");
                    Tick(r);
                    Revealed(r);
                    return;
                }
                Object.DestroyImmediate(r.Root);
                Object.DestroyImmediate(r.Trash);
            }
            Assert.Inconclusive($"Exact collider displacement not representable in tried fixtures; closest squared={closest:R}, required={thresholdSquared:R}. Adjacent tests are independent.");
        }
        [TestCase(-1), TestCase(1), Category("CT_T03")]
        public void CT_T03_RevealsFromEitherDirection(int direction)
        {
            var r = Build();
            // Several subthreshold steps followed by a crossing, rather than teleport only.
            foreach (float fraction in new[] { .25f, .5f, .75f })
            {
                Move(r, direction * p.Clear * fraction);
                Tick(r); Hidden(r);
            }
            Move(r, direction * (p.Clear + .15f));
            Tick(r); Revealed(r);
        }
        [Test, Category("CT_T04")]
        public void CT_T04_OscillationDoesNotAccumulateDistance()
        {
            var r = Build();
            for (int i = 0; i < 8; i++)
            {
                Move(r, p.Clear * .8f); Tick(r); Hidden(r);
                Move(r, -p.Clear * .8f); Tick(r); Hidden(r);
                Move(r, 0f); Tick(r); Hidden(r);
            }
            Move(r, p.Clear + .02f); Tick(r); Revealed(r);
        }
        [UnityTest, Category("CT_T05")]
        public IEnumerator CT_T05_ReturnToOriginAfterReveal()
        {
            var r = Build();
            Move(r, p.Clear + .02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Revealed(r);
            Move(r, 0f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Revealed(r);
        }
        [UnityTest, Category("CT_T06")]
        public IEnumerator CT_T06_RemovedTrashStaysInactive()
        {
            var r = Build();
            Move(r, p.Clear + .02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Revealed(r);
            // Controlled equivalent of removing the target; no actual Inventory.
            r.Trash.SetActive(false);
            Move(r, -p.Clear - .02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(r.Trash.activeSelf, Is.False);
            Assert.That(r.Cover.enabled, Is.False);
            Move(r, p.Clear + .02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(r.Trash.activeSelf, Is.False);
            Assert.That(r.Cover.enabled, Is.False);
        }
    }
}
#endif
