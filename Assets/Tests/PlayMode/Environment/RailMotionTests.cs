#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class RailMotionTests
    {
        private const float Dt = .02f;
        private const float Tol = .001f;
        private const BindingFlags Flags =
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        private static readonly Vector2 Offset = new Vector2(100f, 100f);
        private static readonly string Scene3 = "Assets/_EcoQuest/Scenes/Level3_TidalCavern.unity";
        private static readonly string Scene4 = "Assets/_EcoQuest/Scenes/Level4_Stoneworks.unity";
        private Type railType;
        private Type plateType;
        private Type leverType;
        private Type linkedType;
        private Type secondaryType;
        private Type playerType;
        private GameObject fixture;
        private SimulationMode2D oldMode;
        private bool ownsMode;

        private sealed class Profile
        {
            public string Name;
            public string Scene;
            public Vector2 Start;
            public Vector2 Size;
            public Vector2 ColliderOffset;
            public float Travel;
            public float Speed;
            public bool Horizontal;
            public Vector2 Target => Start + (Horizontal ? Vector2.right : Vector2.down) * Travel;

            public Profile(
                string name,
                string scene,
                Vector2 start,
                float travel,
                bool horizontal,
                float speed,
                Vector2 size,
                Vector2 offset
            )
            {
                Name = name;
                Scene = scene;
                Start = start;
                Travel = travel;
                Horizontal = horizontal;
                Speed = speed;
                Size = size;
                ColliderOffset = offset;
            }
        }

        private static Profile P(int i)
        {
            switch (i)
            {
                case 0:
                    return new Profile(
                        "Lever-operated sliding wall",
                        Scene3,
                        new Vector2(5.03f, .02f),
                        2.22f,
                        false,
                        1.11f,
                        new Vector2(.49f, 2.55f),
                        Vector2.zero
                    );
                case 1:
                    return new Profile(
                        "Pressure-operated cloud lift",
                        Scene3,
                        new Vector2(.12f, 3.75f),
                        2.42f,
                        false,
                        1.21f,
                        new Vector2(2.17f, .44f),
                        new Vector2(-.125f, 0)
                    );
                case 2:
                    return new Profile(
                        "Sliding stone ledge",
                        Scene4,
                        new Vector2(-6.885f, -1.01f),
                        1.32f,
                        true,
                        .66f,
                        new Vector2(1.07f, .42f),
                        Vector2.zero
                    );
                case 3:
                    return new Profile(
                        "Rising stone wall",
                        Scene4,
                        new Vector2(-3.64f, -2.1f),
                        -2.5f,
                        false,
                        1.25f,
                        new Vector2(.43f, 1.6f),
                        Vector2.zero
                    );
                default:
                    throw new ArgumentOutOfRangeException(nameof(i));
            }
        }

        private sealed class Rail
        {
            public Profile Profile;
            public MonoBehaviour Component;
            public Rigidbody2D Body;
            public Vector2 Start;
            public Vector2 End;
        }

        private sealed class Plate
        {
            public Rail Lift;
            public MonoBehaviour Component;
            public MonoBehaviour Player;
            public Rigidbody2D Body;
            public Collider2D Feet;
            public Collider2D Pad;
            public SpriteRenderer Art;
            public Sprite Released;
            public Sprite Pressed;
        }

        private static Type GameType(string n)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + n))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, n);
            return t;
        }

        private static FieldInfo Field(object o, string n)
        {
            var f = o.GetType().GetField(n, Flags);
            Assert.That(f, Is.Not.Null, n);
            return f;
        }

        private static T Read<T>(object o, string n) => (T)Field(o, n).GetValue(o);

        private static void Write(object o, string n, object v) => Field(o, n).SetValue(o, v);

        private static T Prop<T>(object o, string n) =>
            (T)o.GetType().GetProperty(n, Flags).GetValue(o);

        private static object Call(object o, string n, params object[] args)
        {
            var m = o.GetType().GetMethod(n, Flags);
            Assert.That(m, Is.Not.Null, n);
            return m.Invoke(o, args);
        }

        private static bool At(Rail r) => Prop<bool>(r.Component, "AtBottom");

        private static bool Command(Rail r) => Read<bool>(r.Component, "lowered");

        private static void Set(Rail r, bool v) => Call(r.Component, "SetLowered", v);

        private static void Near(Vector2 a, Vector2 b, string context = "")
        {
            Assert.That(
                Vector2.Distance(a, b),
                Is.LessThanOrEqualTo(Tol),
                context + " expected " + b + " actual " + a
            );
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
                    Assert.Inconclusive("Run RailMotionTests from an empty scene: " + b.name);
            railType = GameType("RailMotion");
            plateType = GameType("RailPressurePlate");
            leverType = GameType("RailLever");
            linkedType = GameType("LinkedRailControls");
            secondaryType = GameType("LinkedRailLever");
            playerType = GameType("PlayerController");
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(Dt).Within(.0001f));
            oldMode = Physics2D.simulationMode;
            ownsMode = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            fixture = new GameObject("RailMotion controlled fixture");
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

        private GameObject Child(string n)
        {
            var go = new GameObject(n);
            go.transform.SetParent(fixture.transform, false);
            return go;
        }

        private Rail Build(int i, Vector2? position = null)
        {
            var p = P(i);
            var go = Child(p.Name);
            go.SetActive(false);
            go.layer = LayerMask.NameToLayer("Ground");
            Vector2 start = position ?? (p.Start + Offset);
            go.transform.position = start;
            var body = go.AddComponent<Rigidbody2D>();
            body.bodyType = RigidbodyType2D.Kinematic;
            body.gravityScale = 0;
            body.mass = 1;
            body.drag = 0;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.interpolation = RigidbodyInterpolation2D.None;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            var box = go.AddComponent<BoxCollider2D>();
            box.size = p.Size;
            box.offset = p.ColliderOffset;
            var component = (MonoBehaviour)go.AddComponent(railType);
            Write(component, "travel", p.Travel);
            Write(component, "horizontal", p.Horizontal);
            component.enabled = false;
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return new Rail
            {
                Profile = p,
                Component = component,
                Body = body,
                Start = start,
                End = start + (p.Target - p.Start),
            };
        }

        private static void Sim() => Assert.That(Physics2D.Simulate(Dt), Is.True);

        private static void Tick(Rail r) => Call(r.Component, "FixedUpdate");

        private static void Step(Rail r)
        {
            Vector2 before = r.Body.position;
            Vector2 target = Command(r) ? r.End : r.Start;
            Vector2 expected = Vector2.MoveTowards(before, target, r.Profile.Speed * Dt);
            Tick(r);
            Sim();
            Near(r.Body.position, expected, r.Profile.Name + " step");
            Assert.That(r.Body.rotation, Is.EqualTo(0f).Within(.01f));
        }

        private static void Steps(Rail r, int n)
        {
            for (int i = 0; i < n; i++)
                Step(r);
        }

        private static int Reach(Rail r, bool target)
        {
            Set(r, target);
            Vector2 dest = target ? r.End : r.Start;
            int steps = 0;
            while (Vector2.Distance(r.Body.position, dest) > Tol && steps < 105)
            {
                Step(r);
                steps++;
            }
            Near(r.Body.position, dest, "Failed to reach endpoint");
            return steps;
        }

        private static void AssertDuration(int steps) =>
            Assert.That(
                steps * Dt,
                Is.InRange(1.98f, 2.04f),
                "full traverse approximately 2 seconds"
            );

        private static string[] Docs(string path) =>
            Regex.Split(File.ReadAllText(path), @"(?=^--- !u!)", RegexOptions.Multiline);

        private static string Val(string doc, string key)
        {
            var m = Regex.Match(
                doc,
                @"^  " + Regex.Escape(key) + @": *(.*)$",
                RegexOptions.Multiline
            );
            Assert.That(m.Success, Is.True, key);
            return m.Groups[1].Value.Trim();
        }

        private static string Id(string doc)
        {
            var m = Regex.Match(doc, @"^--- !u!\d+ &(-?\d+)");
            Assert.That(m.Success, Is.True);
            return m.Groups[1].Value;
        }

        private static string Ref(string value)
        {
            var m = Regex.Match(value, @"fileID: (-?\d+)");
            Assert.That(m.Success, Is.True);
            return m.Groups[1].Value;
        }

        private static float Num(string x) => float.Parse(x, CultureInfo.InvariantCulture);

        private static Vector2 XY(string value)
        {
            var m = Regex.Match(value, @"x: ([-.\d]+), y: ([-.\d]+)");
            Assert.That(m.Success, Is.True, value);
            return new Vector2(Num(m.Groups[1].Value), Num(m.Groups[2].Value));
        }

        private static string Component(string[] docs, string go, int type) =>
            docs.Single(d =>
                d.StartsWith("--- !u!" + type + " ")
                && Regex.IsMatch(
                    d,
                    @"^  m_GameObject: \{fileID: " + go + @"\}",
                    RegexOptions.Multiline
                )
            );

        private static string DocById(string[] docs, string id) =>
            docs.Single(d => Regex.IsMatch(d, @"^--- !u!\d+ &" + id + @"(?:\s|$)"));

        private static string RailDoc(string[] docs, string go)
        {
            string path = "Assets/_EcoQuest/Scripts/Level3/RailMotion.cs";
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.That(guid, Is.Not.Empty, path);
            return docs.Single(d =>
                Regex.IsMatch(
                    d,
                    @"^  m_GameObject: \{fileID: " + go + @"\}",
                    RegexOptions.Multiline
                )
                && Regex.IsMatch(d, @"^  m_Script: .*guid: " + guid + @"\b", RegexOptions.Multiline)
            );
        }

        private static void ConfigCheck(Profile p)
        {
            var docs = Docs(p.Scene);
            string go = Id(
                docs.Single(d =>
                    d.StartsWith("--- !u!1 ")
                    && Regex.IsMatch(
                        d,
                        @"^  m_Name: " + Regex.Escape(p.Name) + @"\r?$",
                        RegexOptions.Multiline
                    )
                )
            );
            var tr = Component(docs, go, 4);
            var rb = Component(docs, go, 50);
            var box = Component(docs, go, 61);
            var rail = RailDoc(docs, go);
            Near(XY(Val(tr, "m_LocalPosition")), p.Start);
            Assert.That(Ref(Val(tr, "m_Father")), Is.EqualTo("0"));
            Assert.That(Num(Val(rail, "travel")), Is.EqualTo(p.Travel).Within(Tol));
            Assert.That(Val(rail, "horizontal"), Is.EqualTo(p.Horizontal ? "1" : "0"));
            Assert.That(Val(rb, "m_BodyType"), Is.EqualTo("1"));
            Assert.That(Val(rb, "m_Simulated"), Is.EqualTo("1"));
            Assert.That(Num(Val(rb, "m_GravityScale")), Is.EqualTo(0));
            Assert.That(Val(rb, "m_Constraints"), Is.EqualTo("4"));
            Assert.That(Num(Val(rb, "m_Mass")), Is.EqualTo(1f));
            Assert.That(Num(Val(rb, "m_LinearDrag")), Is.EqualTo(0f));
            Assert.That(Val(rb, "m_Interpolate"), Is.EqualTo("1"));
            Assert.That(Val(rb, "m_CollisionDetection"), Is.EqualTo("1"));
            Near(XY(Val(box, "m_Size")), p.Size);
            Near(XY(Val(box, "m_Offset")), p.ColliderOffset);
        }

        private static Sprite SpriteRef(string value)
        {
            var match = Regex.Match(value, @"guid: (\w+)");
            Assert.That(match.Success, Is.True, value);
            string path = AssetDatabase.GUIDToAssetPath(match.Groups[1].Value);
            long id = long.Parse(Ref(value));
            var sprite = AssetDatabase
                .LoadAllAssetsAtPath(path)
                .OfType<Sprite>()
                .FirstOrDefault(s =>
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(s, out string _, out long local)
                    && local == id
                );
            Assert.That(sprite, Is.Not.Null, path);
            return sprite;
        }

        private static Sprite SceneSprite(string scene, string id, string field) =>
            SpriteRef(Val(DocById(Docs(scene), id), field));

        // Covers: configuration and initial rest.
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), Category("RM_T01")]
        public void RM_T01_ConfigurationAndInitialRest(int profile)
        {
            var r = Build(profile);
            ConfigCheck(r.Profile);
            Near(Read<Vector2>(r.Component, "start"), r.Start);
            Near(Read<Vector2>(r.Component, "end"), r.End);
            Assert.That(
                Prop<float>(r.Component, "TravelSpeed"),
                Is.EqualTo(r.Profile.Speed).Within(Tol)
            );
            Assert.That(Command(r), Is.False);
            Assert.That(At(r), Is.False);
            Steps(r, 25);
            Near(r.Body.position, r.Start);
        }

        // Covers: full travel both ways.
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), Category("RM_T02")]
        public void RM_T02_FullTravelBothWays(int profile)
        {
            var r = Build(profile);
            AssertDuration(Reach(r, true));
            Assert.That(At(r), Is.True);
            Steps(r, 25);
            Near(r.Body.position, r.End);
            AssertDuration(Reach(r, false));
            Assert.That(At(r), Is.False);
            Steps(r, 25);
            Near(r.Body.position, r.Start);
        }

        // Covers: reverse and repeat commands.
        [TestCase(0), TestCase(1), TestCase(2), TestCase(3), Category("RM_T03")]
        public void RM_T03_ReverseAndRepeatCommands(int profile)
        {
            var r = Build(profile);
            Set(r, true);
            for (int i = 0; i < 35; i++)
            {
                Set(r, true);
                Step(r);
            }
            Near(r.Body.position, Vector2.MoveTowards(r.Start, r.End, r.Profile.Speed * Dt * 35));
            Vector2 before = r.Body.position;
            Set(r, false);
            Near(r.Body.position, before);
            Step(r);
            Near(r.Body.position, Vector2.MoveTowards(before, r.Start, r.Profile.Speed * Dt));
            for (int i = 0; i < 10; i++)
            {
                Set(r, false);
                Step(r);
            }
            before = r.Body.position;
            Set(r, true);
            Near(r.Body.position, before);
            Step(r);
            Near(r.Body.position, Vector2.MoveTowards(before, r.End, r.Profile.Speed * Dt));
            Reach(r, true);
            Set(r, false);
            Step(r);
            Assert.That(Vector2.Distance(r.Body.position, r.End), Is.GreaterThan(Tol));
            Reach(r, false);
        }

        private GameObject Actor(bool player)
        {
            var go = Child(player ? "Player tag probe" : "Nonplayer");
            if (player)
                go.tag = "Player";
            return go;
        }

        private SpriteRenderer Art(string name, Sprite image)
        {
            var s = Child(name).AddComponent<SpriteRenderer>();
            s.sprite = image;
            return s;
        }

        // Covers: L3 lever toggle.
        [Test, Category("RM_T05")]
        public void RM_T05_L3LeverToggle()
        {
            var r = Build(0);
            var lever = (MonoBehaviour)Child("L3 lever").AddComponent(leverType);
            var left = SceneSprite(Scene3, "1819", "left");
            var right = SceneSprite(Scene3, "1819", "right");
            var art = Art("Lever art", right);
            Write(lever, "rail", r.Component);
            Write(lever, "artwork", art);
            Write(lever, "left", left);
            Write(lever, "right", right);
            var player = Actor(true);
            var other = Actor(false);
            Assert.That(Call(lever, "GetPrompt"), Is.EqualTo("E   Lower the wall"));
            Call(lever, "Interact", other);
            Assert.That(Command(r), Is.False);
            Assert.That(art.sprite, Is.SameAs(right));
            Call(lever, "Interact", player);
            Assert.That(Command(r), Is.True);
            Assert.That(art.sprite, Is.SameAs(left));
            Assert.That(Call(lever, "GetPrompt"), Is.EqualTo("E   Raise the wall"));
            Steps(r, 102);
            Near(r.Body.position, r.End);
            Call(lever, "Interact", player);
            Assert.That(Command(r), Is.False);
            Assert.That(art.sprite, Is.SameAs(right));
            Steps(r, 102);
            Near(r.Body.position, r.Start);
            Call(lever, "Interact", player);
            Assert.That(Command(r), Is.True);
            Steps(r, 25);
            Vector2 before = r.Body.position;
            Call(lever, "Interact", player);
            Assert.That(Command(r), Is.False);
            Assert.That(art.sprite, Is.SameAs(right));
            Step(r);
            Near(r.Body.position, Vector2.MoveTowards(before, r.Start, r.Profile.Speed * Dt));
            Steps(r, 30);
            Near(r.Body.position, r.Start);
        }

        private Plate BuildPlate()
        {
            var lift = Build(1);
            var padGo = Child("L3 pad");
            padGo.transform.position = new Vector2(-1.72f, 1.68f) + Offset;
            var pad = padGo.AddComponent<BoxCollider2D>();
            pad.size = new Vector2(.58f, .27f);
            pad.isTrigger = true;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_EcoQuest/Prefabs/Player.prefab"
            );
            Assert.That(prefab, Is.Not.Null);
            var parent = Child("Player container");
            parent.SetActive(false);
            var go = Object.Instantiate(prefab, parent.transform);
            go.transform.position = padGo.transform.position + Vector3.up;
            var player = (MonoBehaviour)go.GetComponent(playerType);
            Assert.That(player, Is.Not.Null);
            foreach (var m in go.GetComponentsInChildren<MonoBehaviour>(true))
                m.enabled = false;
            foreach (var a in go.GetComponentsInChildren<Animator>(true))
                a.enabled = false;
            var body = go.GetComponent<Rigidbody2D>();
            var collider = go.GetComponent<Collider2D>();
            Assert.That(collider, Is.Not.Null);
            parent.SetActive(true);
            body.gravityScale = 0;
            body.constraints = RigidbodyConstraints2D.FreezeAll;
            body.interpolation = RigidbodyInterpolation2D.None;
            Physics2D.IgnoreCollision(collider, lift.Component.GetComponent<Collider2D>());
            var released = SceneSprite(Scene3, "1918", "released");
            var pressed = SceneSprite(Scene3, "1918", "pressed");
            var artwork = Art("Plate art", released);
            var pg = Child("Plate controller");
            pg.SetActive(false);
            var pc = (MonoBehaviour)pg.AddComponent(plateType);
            Write(pc, "player", player);
            Write(pc, "plate", pad);
            Write(pc, "rail", lift.Component);
            Write(pc, "artwork", artwork);
            Write(pc, "released", released);
            Write(pc, "pressed", pressed);
            pc.enabled = false;
            pg.SetActive(true);
            Physics2D.SyncTransforms();
            var p = new Plate
            {
                Lift = lift,
                Component = pc,
                Player = player,
                Body = body,
                Feet = collider,
                Pad = pad,
                Art = artwork,
                Released = released,
                Pressed = pressed,
            };
            Assert.That(Read<Collider2D>(pc, "feet"), Is.SameAs(collider));
            SetStanding(p, true);
            return p;
        }

        private static void Feet(Plate p, float x, float y)
        {
            var b = p.Feet.bounds;
            Vector2 target = p.Body.position + new Vector2(x - b.center.x, y - b.min.y);
            p.Body.position = target;
            p.Player.transform.position = target;
            Physics2D.SyncTransforms();
            Assert.That(p.Feet.bounds.center.x, Is.EqualTo(x).Within(.0005f));
            Assert.That(p.Feet.bounds.min.y, Is.EqualTo(y).Within(.0005f));
        }

        private static void SetStanding(Plate p, bool standing)
        {
            Write(p.Player, "isGrounded", standing);
            Write(p.Player, "isOnLadder", false);
            p.Body.velocity = Vector2.zero;
            Feet(p, p.Pad.bounds.center.x, p.Pad.bounds.center.y);
        }

        private static void TickPlate(Plate p) => Call(p.Component, "FixedUpdate");

        private static void PlateStep(Plate p, bool railFirst = false)
        {
            if (railFirst)
            {
                Tick(p.Lift);
                TickPlate(p);
                Sim();
            }
            else
            {
                TickPlate(p);
                Tick(p.Lift);
                Sim();
            }
        }

        private static void PlateSteps(Plate p, int n, bool railFirst = false)
        {
            for (int i = 0; i < n; i++)
                PlateStep(p, railFirst);
        }

        private static void ExpectHeld(Plate p, bool held)
        {
            Assert.That(Read<bool>(p.Component, "held"), Is.EqualTo(held));
            Assert.That(p.Art.sprite, Is.SameAs(held ? p.Pressed : p.Released));
        }

        private static void StandProbe(Plate p, bool expected)
        {
            Write(p.Component, "held", false);
            Write(p.Component, "remaining", 0f);
            p.Art.sprite = p.Released;
            Set(p.Lift, false);
            TickPlate(p);
            ExpectHeld(p, expected);
            Assert.That(Command(p.Lift), Is.EqualTo(expected));
        }

        // Covers: pressure plate standing conditions.
        [
            TestCase("Grounded"),
            TestCase("Climbing"),
            TestCase("Velocity"),
            TestCase("X"),
            TestCase("Feet"),
            Category("RM_T06")
        ]
        public void RM_T06_PressurePlateStandingConditions(string condition)
        {
            var p = BuildPlate();
            StandProbe(p, true);
            var bounds = p.Pad.bounds;
            switch (condition)
            {
                case "Grounded":
                    Write(p.Player, "isGrounded", false);
                    StandProbe(p, false);
                    break;
                case "Climbing":
                    Write(p.Player, "isOnLadder", true);
                    StandProbe(p, false);
                    break;
                case "Velocity":
                    p.Body.constraints = RigidbodyConstraints2D.FreezeRotation;
                    foreach (float v in new[] { -.1f, 0f, .099f, .1f, .101f })
                    {
                        p.Body.velocity = new Vector2(0, v);
                        Assert.That(
                            Prop<float>(p.Player, "VerticalSpeed"),
                            Is.EqualTo(v).Within(.00001f)
                        );
                        StandProbe(p, v <= .1f);
                    }
                    break;
                case "X":
                    foreach (
                        float x in new[]
                        {
                            bounds.min.x - .005f,
                            bounds.min.x + .005f,
                            bounds.max.x - .005f,
                            bounds.max.x + .005f,
                        }
                    )
                    {
                        Feet(p, x, bounds.center.y);
                        StandProbe(p, x >= bounds.min.x && x <= bounds.max.x);
                    }
                    break;
                case "Feet":
                    foreach (
                        float y in new[]
                        {
                            bounds.min.y - .045f,
                            bounds.min.y - .035f,
                            bounds.max.y - .005f,
                            bounds.max.y + .005f,
                        }
                    )
                    {
                        Feet(p, bounds.center.x, y);
                        StandProbe(p, y >= bounds.min.y - .04f && y <= bounds.max.y);
                    }
                    break;
            }
        }

        private static void ReachPlateBottom(Plate p, bool railFirst)
        {
            int n = 0;
            while (Vector2.Distance(p.Lift.Body.position, p.Lift.End) > Tol && n++ < 105)
            {
                PlateStep(p, railFirst);
                Assert.That(
                    Command(p.Lift),
                    Is.True,
                    "Lift must finish outbound direction before dwell."
                );
            }
            Near(p.Lift.Body.position, p.Lift.End);
            Assert.That(At(p.Lift), Is.True);
        }

        private static int WaitForReturn(Plate p, bool railFirst)
        {
            Near(p.Lift.Body.position, p.Lift.End);
            int n = 0;
            while (Vector2.Distance(p.Lift.Body.position, p.Lift.End) <= Tol && n < 160)
            {
                PlateStep(p, railFirst);
                n++;
            }
            Assert.That(
                n,
                Is.InRange(148, 153),
                "Dwell approx 3 seconds including fixed-step scheduling/arrival tolerance."
            );
            Assert.That(Command(p.Lift), Is.False);
            return n;
        }

        // Covers: pressure plate release and dwell.
        [TestCase(true), TestCase(false), Category("RM_T07")]
        public void RM_T07_PressurePlateReleaseAndDwell(bool earlyRelease)
        {
            var p = BuildPlate();
            bool railFirst = earlyRelease;
            PlateSteps(p, 25, railFirst);
            ExpectHeld(p, true);
            Assert.That(Command(p.Lift), Is.True);
            if (earlyRelease)
            {
                Assert.That(At(p.Lift), Is.False);
                SetStanding(p, false);
                PlateStep(p, railFirst);
                ExpectHeld(p, false);
                Assert.That(Read<float>(p.Component, "remaining"), Is.EqualTo(3f).Within(.001f));
                ReachPlateBottom(p, railFirst);
            }
            else
            {
                ReachPlateBottom(p, railFirst);
                PlateSteps(p, 175, railFirst);
                Near(p.Lift.Body.position, p.Lift.End);
                ExpectHeld(p, true);
                Assert.That(Command(p.Lift), Is.True);
                SetStanding(p, false);
            }
            WaitForReturn(p, railFirst);
            ExpectHeld(p, false);
            PlateSteps(p, 105, railFirst);
            Near(p.Lift.Body.position, p.Lift.Start);
            Assert.That(At(p.Lift), Is.False);
        }

        // Covers: pressure plate repress.
        [TestCase(false), TestCase(true), Category("RM_T08")]
        public void RM_T08_PressurePlateRepress(bool duringReturn)
        {
            var p = BuildPlate();
            ReachPlateBottom(p, false);
            SetStanding(p, false);
            if (duringReturn)
            {
                WaitForReturn(p, false);
                PlateSteps(p, 10);
            }
            else
            {
                PlateSteps(p, 75);
                Near(p.Lift.Body.position, p.Lift.End);
            }
            Vector2 before = p.Lift.Body.position;
            SetStanding(p, true);
            PlateStep(p);
            ExpectHeld(p, true);
            Assert.That(Command(p.Lift), Is.True);
            Near(
                p.Lift.Body.position,
                Vector2.MoveTowards(before, p.Lift.End, p.Lift.Profile.Speed * Dt)
            );
            ReachPlateBottom(p, false);
            PlateSteps(p, 155);
            Near(p.Lift.Body.position, p.Lift.End);
            SetStanding(p, false);
            WaitForReturn(p, false);
            PlateSteps(p, 105);
            Near(p.Lift.Body.position, p.Lift.Start);
        }

        private static void LinkedStep(Rail a, Rail b)
        {
            Vector2 nextA = Vector2.MoveTowards(
                a.Body.position,
                Command(a) ? a.End : a.Start,
                a.Profile.Speed * Dt
            );
            Vector2 nextB = Vector2.MoveTowards(
                b.Body.position,
                Command(b) ? b.End : b.Start,
                b.Profile.Speed * Dt
            );
            Tick(a);
            Tick(b);
            Sim();
            Near(a.Body.position, nextA);
            Near(b.Body.position, nextB);
        }

        private static void LinkedReach(Rail a, Rail b, bool end, bool fullTraverse = false)
        {
            int sa = 0;
            int sb = 0;
            for (int i = 1; i <= 103; i++)
            {
                LinkedStep(a, b);
                if (sa == 0 && Vector2.Distance(a.Body.position, end ? a.End : a.Start) <= Tol)
                    sa = i;
                if (sb == 0 && Vector2.Distance(b.Body.position, end ? b.End : b.Start) <= Tol)
                    sb = i;
                if (sa != 0 && sb != 0)
                    break;
            }
            Assert.That(sa, Is.GreaterThan(0));
            Assert.That(sb, Is.GreaterThan(0));
            Assert.That(Math.Abs(sa - sb), Is.LessThanOrEqualTo(2));
            Near(a.Body.position, end ? a.End : a.Start);
            Near(b.Body.position, end ? b.End : b.Start);
            if (fullTraverse)
            {
                AssertDuration(sa);
                AssertDuration(sb);
            }
        }

        private static void SetCan(MonoBehaviour component, bool enabled)
        {
            var f = component.GetType().BaseType.GetField("canInteract", Flags);
            Assert.That(f, Is.Not.Null);
            f.SetValue(component, enabled);
        }

        // Covers: L4 linked levers and rails.
        [Test, Category("RM_T09")]
        public void RM_T09_L4LinkedLeversAndRails()
        {
            var ledge = Build(2);
            var wall = Build(3);
            var left = SceneSprite(Scene4, "2121", "left");
            var right = SceneSprite(Scene4, "2121", "right");
            var firstArt = Art("L4 ground lever art", right);
            var secondArt = Art("L4 summit lever art", right);
            var primary = (MonoBehaviour)Child("Primary control").AddComponent(linkedType);
            Write(primary, "wall", wall.Component);
            Write(primary, "platform", ledge.Component);
            Write(primary, "firstLever", firstArt);
            Write(primary, "secondLever", secondArt);
            Write(primary, "left", left);
            Write(primary, "right", right);
            var secondary = (MonoBehaviour)Child("Secondary lever").AddComponent(secondaryType);
            Write(secondary, "controls", primary);
            var player = Actor(true);
            var other = Actor(false);
            Action<bool> state = shifted =>
            {
                Assert.That(Command(wall), Is.EqualTo(shifted));
                Assert.That(Command(ledge), Is.EqualTo(shifted));
                Assert.That(firstArt.sprite, Is.SameAs(shifted ? left : right));
                Assert.That(secondArt.sprite, Is.SameAs(firstArt.sprite));
            };
            Assert.That(Call(primary, "GetPrompt"), Is.EqualTo(Call(secondary, "GetPrompt")));
            Call(primary, "Interact", other);
            state(false);
            Call(secondary, "Interact", other);
            state(false);
            SetCan(secondary, false);
            Call(secondary, "Interact", player);
            state(false);
            SetCan(secondary, true);
            SetCan(primary, false);
            Call(secondary, "Interact", player);
            state(false);
            Call(primary, "Interact", player);
            state(false);
            SetCan(primary, true);
            Call(primary, "Interact", player);
            state(true);
            LinkedReach(wall, ledge, true, true);
            Call(secondary, "Interact", player);
            state(false);
            LinkedReach(wall, ledge, false, true);
            Call(secondary, "Interact", player);
            state(true);
            for (int n = 0; n < 30; n++)
                LinkedStep(wall, ledge);
            Vector2 a = wall.Body.position;
            Vector2 b = ledge.Body.position;
            Call(primary, "Interact", player);
            state(false);
            LinkedStep(wall, ledge);
            Near(wall.Body.position, Vector2.MoveTowards(a, wall.Start, wall.Profile.Speed * Dt));
            Near(
                ledge.Body.position,
                Vector2.MoveTowards(b, ledge.Start, ledge.Profile.Speed * Dt)
            );
            LinkedReach(wall, ledge, false);
        }
    }
}
#endif
