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
    public sealed class CrateCoveredTrashTests
    {
        private GameObject fixture;
        private CrateSpecialtyProfile p;

        private sealed class Rig
        {
            public GameObject Root;
            public GameObject Trash;
            public BoxCollider2D Solid;
            public MonoBehaviour Cover;
            public Vector2 Origin;
            public Vector2 RootOrigin;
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
            if (fixture != null)
                Object.DestroyImmediate(fixture);
        }

        private Rig Build(float? x = null)
        {
            var root = CrateSpecialtyFixture.Child(fixture.transform, "Crate");
            root.SetActive(false);
            var pos = new Vector2(x ?? p.Start.x, p.Start.y + 100f);
            root.transform.position = pos;
            var solid = CrateSpecialtyFixture.Box(
                CrateSpecialtyFixture.Child(root.transform, "Solid"),
                p.Size
            );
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
            return new Rig
            {
                Root = root,
                Solid = solid,
                Trash = trash,
                Cover = cover,
                Origin = solid.bounds.center,
                RootOrigin = pos,
            };
        }

        private static float Move(Rig r, float dx)
        {
            r.Root.transform.position = r.RootOrigin + new Vector2(dx, 0f);
            Physics2D.SyncTransforms();
            return Vector2.Distance(r.Origin, r.Solid.bounds.center);
        }

        private static void Tick(Rig r)
        {
            Assert.That(
                r.Cover.enabled,
                Is.True,
                "Do not invoke a disabled component through reflection"
            );
            var method = r
                .Cover.GetType()
                .GetMethod("FixedUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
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

        // Covers: initial position and hidden state.
        [Test, Category("CT_T01")]
        public void CT_T01_InitialPositionAndHiddenState()
        {
            var r = Build();
            Assert.That(r.Origin.x, Is.EqualTo(p.Start.x).Within(.001f));
            Tick(r);
            Hidden(r);
            Move(r, p.Clear * .5f);
            Tick(r);
            Hidden(r);
        }

        // Covers: behaviour just below and above the reveal threshold.
        [TestCase(-1, -1), TestCase(1, -1), TestCase(-1, 1), TestCase(1, 1), Category("CT_T02")]
        public void CT_T02_ThresholdAdjacent(int direction, int side)
        {
            var r = Build();
            float actual = Move(r, direction * (p.Clear + side * .01f));
            Assert.That(
                actual,
                Is.EqualTo(p.Clear + side * .01f).Within(.001f),
                "Fixture displacement"
            );
            Tick(r);
            if (side < 0)
                Hidden(r);
            else
                Revealed(r);
        }

        // Covers: exact threshold.
        [TestCase(-1), TestCase(1), Category("CT_T02")]
        public void CT_T02_ExactThreshold(int direction)
        {
            float thresholdSquared = p.Clear * p.Clear;
            float closest = float.NaN;
            float closestError = float.PositiveInfinity;
            foreach (
                float origin in new[]
                {
                    p.Start.x,
                    0f,
                    -direction * p.Clear,
                    .25f,
                    -.25f,
                    .5f,
                    -.5f,
                    1f,
                    -1f,
                }
            )
            {
                var r = Build(origin);
                for (int i = 0; i <= 32; i++)
                {
                    int delta = i == 0 ? 0 : ((i + 1) / 2) * (i % 2 == 1 ? 1 : -1);
                    Move(r, direction * p.Clear + delta * .0000001f);
                    float measuredSquared = (
                        (Vector2)r.Solid.bounds.center - r.Origin
                    ).sqrMagnitude;
                    float error = Mathf.Abs(measuredSquared - thresholdSquared);
                    if (error < closestError)
                    {
                        closest = measuredSquared;
                        closestError = error;
                    }
                    if (measuredSquared != thresholdSquared)
                        continue;
                    TestContext.WriteLine(
                        $"Exact measured squared displacement={measuredSquared:R}; "
                            + $"origin={r.Origin.x:R}"
                    );
                    Tick(r);
                    Revealed(r);
                    return;
                }
                Object.DestroyImmediate(r.Root);
                Object.DestroyImmediate(r.Trash);
            }
            Assert.Inconclusive(
                "Exact collider displacement not representable in tried fixtures; "
                    + $"closest squared={closest:R}, required={thresholdSquared:R}. "
                    + "Adjacent tests are independent."
            );
        }

        // Covers: reveals from either direction.
        [TestCase(-1), TestCase(1), Category("CT_T03")]
        public void CT_T03_RevealsFromEitherDirection(int direction)
        {
            var r = Build();
            foreach (float fraction in new[] { .25f, .5f, .75f })
            {
                Move(r, direction * p.Clear * fraction);
                Tick(r);
                Hidden(r);
            }
            Move(r, direction * (p.Clear + .15f));
            Tick(r);
            Revealed(r);
        }

        // Covers: removed trash stays inactive.
        [UnityTest, Category("CT_T06")]
        public IEnumerator CT_T06_RemovedTrashStaysInactive()
        {
            var r = Build();
            Move(r, p.Clear + .02f);
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Revealed(r);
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
