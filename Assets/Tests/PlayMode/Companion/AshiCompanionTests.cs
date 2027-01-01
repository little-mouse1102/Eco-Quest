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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class AshiCompanionTests
    {
        private const BindingFlags Flags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Levels =
        {
            "Level1_AFreshBeginning",
            "Level2_WaterwayCleanup",
            "Level3_TidalCavern",
            "Level4_Stoneworks",
        };
        private static readonly string[] Poses =
        {
            "idle",
            "walk",
            "jump",
            "fall",
            "climb",
            "celebrate",
            "sniff",
            "barkA",
            "barkB",
        };
        private Scene scene;
        private GameObject root;
        private GameObject dogObject;
        private GameObject playerObject;
        private MonoBehaviour dog;
        private MonoBehaviour player;
        private SpriteRenderer renderer;
        private Rigidbody2D body;
        private Collider2D shape;
        private BoxCollider2D floor;
        private MonoBehaviour[] bushes;
        private Vector3 start;
        private Vector3 expectedInitialScale;
        private float checkpointX;
        private float feet;
        private float lead;
        private float height;
        private float interval;
        private float oldTime;
        private SimulationMode2D oldMode;
        private bool ownsGlobals;

        private static string Line(string block, string field)
        {
            var m = Regex.Match(block, @"(?m)^  " + Regex.Escape(field) + @":[ \t]*([^\r\n]*)");
            Assert.That(m.Success, Is.True, "Missing scene field: " + field);
            return m.Groups[1].Value.Trim();
        }

        private static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static Vector3 Vec(string s)
        {
            var m = Regex.Match(s, @"\{x: ([^,]+), y: ([^,]+), z: ([^}]+)\}");
            Assert.That(m.Success, Is.True, s);
            return new Vector3(
                Num(m.Groups[1].Value),
                Num(m.Groups[2].Value),
                Num(m.Groups[3].Value)
            );
        }

        private static T Asset<T>(string reference)
            where T : Object
        {
            var id = Regex.Match(reference, @"fileID: (-?\d+)");
            Assert.That(id.Success, Is.True, reference);
            long fileId = long.Parse(id.Groups[1].Value, CultureInfo.InvariantCulture);
            if (fileId == 0)
                return null;
            var guid = Regex.Match(reference, @"guid: ([a-f0-9]+)");
            Assert.That(guid.Success, Is.True, reference);
            string path = AssetDatabase.GUIDToAssetPath(guid.Groups[1].Value);
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>())
                if (
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                        asset,
                        out string _,
                        out long actual
                    )
                    && actual == fileId
                )
                    return asset;
            Assert.Fail("Could not resolve real level asset: " + reference);
            return null;
        }

        private static Type GameType(string name) =>
            AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .First(t => t != null);

        private static FieldInfo Field(object target, string name)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (f != null)
                    return f;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }

        private static void Write(object target, string name, object value) =>
            Field(target, name).SetValue(target, value);

        private static T Read<T>(object target, string name) =>
            (T)Field(target, name).GetValue(target);

        private static object Call(object target, string name, params object[] args)
        {
            var m = target.GetType().GetMethod(name, Flags);
            Assert.That(m, Is.Not.Null, name);
            return m.Invoke(target, args);
        }

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            foreach (var b in Object.FindObjectsOfType<MonoBehaviour>())
                if (
                    b.GetType().FullName == "EcoQuest.PlayerController"
                    || b.GetType().FullName == "EcoQuest.AshiCompanion"
                )
                    Assert.Inconclusive("Open an empty scene before Ashi tests.");
            foreach (var rb in Object.FindObjectsOfType<Rigidbody2D>())
                if (rb.simulated && rb.bodyType != RigidbodyType2D.Static)
                    Assert.Inconclusive("Live body in scene: " + rb.name);
            oldTime = Time.timeScale;
            oldMode = Physics2D.simulationMode;
            ownsGlobals = true;
            Time.timeScale = 1f;
            Physics2D.simulationMode = SimulationMode2D.Script;
            scene = SceneManager.CreateScene("AshiModuleTest");
            yield return null;
        }

        private void Build(int level)
        {
            string yaml = File.ReadAllText(
                "Assets/_EcoQuest/Scenes/" + Levels[level - 1] + ".unity"
            );
            var blocks = Regex.Split(yaml, @"(?m)^--- ");
            string a = blocks.Single(b =>
                b.StartsWith("!u!114 &") && b.Contains("guid: 8cd3e809843c5ee0866ed3b22284e417")
            );
            string owner = Line(a, "m_GameObject");
            string tr = blocks.Single(b =>
                b.StartsWith("!u!4 &") && b.Contains("m_GameObject: " + owner)
            );
            string sr = blocks.Single(b =>
                b.StartsWith("!u!212 &") && b.Contains("m_GameObject: " + owner)
            );
            var playerRef = Regex.Match(Line(a, "player"), @"^\{fileID: (\d+)\}$");
            Assert.That(playerRef.Success, Is.True, "Missing scene player reference");
            string pc = blocks.Single(b =>
                Regex.IsMatch(b, @"^!u!114 &" + playerRef.Groups[1].Value + @"\r?\n")
            );
            string pt = blocks.Single(b =>
                b.StartsWith("!u!4 &") && b.Contains("m_GameObject: " + Line(pc, "m_GameObject"))
            );
            string parentRef = Line(tr, "m_Father");
            Assert.That(Line(pt, "m_Father"), Is.EqualTo(parentRef));
            var parentId = Regex.Match(parentRef, @"^\{fileID: (\d+)\}$");
            Assert.That(parentId.Success, Is.True);
            if (parentId.Groups[1].Value != "0")
            {
                string parent = blocks.Single(b =>
                    Regex.IsMatch(b, @"^!u!4 &" + parentId.Groups[1].Value + @"\r?\n")
                );
                Assert.That(Vec(Line(parent, "m_LocalPosition")), Is.EqualTo(Vector3.zero));
                Assert.That(Vec(Line(parent, "m_LocalScale")), Is.EqualTo(Vector3.one));
                Assert.That(
                    Line(parent, "m_LocalRotation"),
                    Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}")
                );
                Assert.That(Line(parent, "m_Father"), Is.EqualTo("{fileID: 0}"));
            }
            checkpointX = Vec(Line(pt, "m_LocalPosition")).x;
            expectedInitialScale = Vec(Line(tr, "m_LocalScale"));
            lead = Num(Line(a, "leadDistance"));
            height = Num(Line(a, "height"));
            interval = Num(Line(a, "barkInterval"));
            start = Vec(Line(tr, "m_LocalPosition")) + Vector3.up * 200f;
            feet = start.y - .025f;
            root = new GameObject("Ashi fixture");
            SceneManager.MoveGameObjectToScene(root, scene);
            root.SetActive(false);
            var ground = new GameObject("Controlled ground");
            ground.transform.SetParent(root.transform, false);
            ground.layer = LayerMask.NameToLayer("Ground");
            floor = ground.AddComponent<BoxCollider2D>();
            SetFloor(-8f, 8f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_EcoQuest/Prefabs/Player.prefab"
            );
            Assert.That(prefab, Is.Not.Null);
            playerObject = Object.Instantiate(prefab, root.transform);
            playerObject.transform.position = new Vector3(checkpointX, feet + .5f);
            player = (MonoBehaviour)playerObject.GetComponent(GameType("PlayerController"));
            // The levels override the prefab's speed, jump and input timing.
            foreach (string field in new[] { "moveSpeed", "jumpForce", "gravityScale", "coyoteTime", "jumpBufferTime" })
                Write(player, field, Num(Line(pc, field)));
            body = playerObject.GetComponent<Rigidbody2D>();
            var playerBox = blocks.Single(b => b.StartsWith("!u!61 &")
                && b.Contains("m_GameObject: " + Line(pc, "m_GameObject")));
            playerObject.transform.localScale = Vec(Line(pt, "m_LocalScale"));
            Object.DestroyImmediate(playerObject.GetComponent<Collider2D>());
            var collider = playerObject.AddComponent<BoxCollider2D>();
            collider.size = Vec(Line(playerBox, "m_Size").TrimEnd('}') + ", z: 0}");
            collider.offset = Vec(Line(playerBox, "m_Offset").TrimEnd('}') + ", z: 0}");
            shape = collider;
            foreach (var b in playerObject.GetComponentsInChildren<MonoBehaviour>(true))
                b.enabled = false;
            foreach (var b in playerObject.GetComponentsInChildren<Animator>(true))
                b.enabled = false;
            dogObject = new GameObject("Ashi");
            dogObject.transform.SetParent(root.transform, false);
            dogObject.transform.position = start;
            dogObject.transform.localScale = expectedInitialScale;
            renderer = dogObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Asset<Sprite>(Line(sr, "m_Sprite"));
            renderer.flipX = Line(sr, "m_FlipX") == "1";
            dog = (MonoBehaviour)dogObject.AddComponent(GameType("AshiCompanion"));
            dog.enabled = false;
            Write(dog, "player", player);
            foreach (string p in Poses)
                Write(dog, p, Asset<Sprite>(Line(a, p)));
            Write(dog, "leadDistance", lead);
            Write(dog, "height", height);
            Write(dog, "barkInterval", interval);
            Write(dog, "barkSfx", Asset<AudioClip>(Line(a, "barkSfx")));
            var refs = Regex.Match(
                a,
                @"(?m)^  scentBushes:[ \t]*(?:\[\])?\r?\n((?:  - \{fileID: \d+\}\r?\n)*)"
            );
            Assert.That(refs.Success, Is.True, "Cannot read scene scentBushes list");
            var ids = Regex.Matches(refs.Groups[1].Value, @"fileID: (\d+)");
            var type = GameType("SearchBush");
            Array list = Array.CreateInstance(type, ids.Count);
            bushes = new MonoBehaviour[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i].Groups[1].Value;
                Assert.That(
                    blocks.Any(b =>
                        Regex.IsMatch(b, @"^!u!114 &" + id + @"\r?\n")
                        && b.Contains("guid: 39e7e29be09d57c8936c3cb1e6ae7cc0")
                    ),
                    Is.True
                );
                var obj = new GameObject("Controlled bush " + i);
                obj.transform.SetParent(root.transform, false);
                obj.transform.position = new Vector3(20f + i, feet);
                bushes[i] = (MonoBehaviour)obj.AddComponent(type);
                var trash = new GameObject("Controlled hidden trash");
                trash.transform.SetParent(root.transform, false);
                trash.SetActive(false);
                Write(bushes[i], "hiddenTrash", trash);
                Write(bushes[i], "canInteract", true);
                list.SetValue(bushes[i], i);
            }
            Write(dog, "scentBushes", list);
            root.SetActive(true);
            Physics2D.SyncTransforms();
            SetPlayer(checkpointX);
        }

        private void SetFloor(float left, float right)
        {
            floor.transform.position = new Vector3((left + right) * .5f, feet - .5f);
            floor.size = new Vector2(right - left, 1f);
            Physics2D.SyncTransforms();
        }

        private void SetPlayer(
            float x,
            bool grounded = true,
            bool ladder = false,
            float vy = 0f,
            bool right = true
        )
        {
            Call(player, "SetFacingDirection", right);
            Physics2D.SyncTransforms();
            Vector2 p =
                body.position + new Vector2(x - shape.bounds.center.x, feet - shape.bounds.min.y);
            body.position = p;
            playerObject.transform.position = new Vector3(
                p.x,
                p.y,
                playerObject.transform.position.z
            );
            body.velocity = new Vector2(0f, vy);
            Write(player, "isGrounded", grounded);
            Write(player, "isOnLadder", ladder);
            Physics2D.SyncTransforms();
        }

        private float X => shape.bounds.center.x;

        // The fixture disables MonoBehaviours. Drive the movement and rendering phases explicitly.
        private void Tick()
        {
            if (Time.timeScale > 0f && !Read<bool>(dog, "celebrating"))
                Call(dog, "FollowStep", Time.fixedDeltaTime);
            Call(dog, "LateUpdate");
        }

        private void Cue(bool warning, bool scent) => Call(dog, "SetTideCue", warning, scent);

        private Sprite Pose(string name) => Read<Sprite>(dog, name);

        private void ExpectPose(string name) =>
            Assert.That(renderer.sprite, Is.SameAs(Pose(name)), "Expected " + name);

        private void ExpectBark() =>
            Assert.That(
                renderer.sprite == Pose("barkA") || renderer.sprite == Pose("barkB"),
                Is.True,
                "Expected bark pose"
            );

        private void Neutral(float x = 0f, bool right = true)
        {
            SetPlayer(x, right: right);
            dogObject.transform.position = new Vector3(
                X + (right ? -lead : lead),
                feet + .025f,
                start.z
            );
            Write(dog, "followDir", right ? 1f : -1f);
            Call(dog, "ClearFollow");
            Tick();
        }

        private IEnumerator Settle(float duration = .6f)
        {
            float elapsed = 0f;
            float deadline = Time.realtimeSinceStartup + duration + 8f;
            while (elapsed < duration)
            {
                yield return null;
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Inconclusive("Insufficient positive frame time");
                Tick();
                elapsed += Time.deltaTime;
            }
        }

        private void ExpectTrail(bool right)
        {
            Assert.That(renderer.flipX, Is.EqualTo(!right), "Wrong facing");
            Assert.That(
                (X - dogObject.transform.position.x) * (right ? 1f : -1f),
                Is.EqualTo(lead).Within(.15f),
                "Settled trailing gap"
            );
        }

        private bool Supported(float x) =>
            Physics2D
                .Raycast(
                    new Vector2(x, feet + .14f),
                    Vector2.down,
                    .23f,
                    1 << floor.gameObject.layer
                )
                .collider == floor;

        private void NearBush(float dx = .5f, float dy = 0f)
        {
            Assert.That(bushes.Length, Is.GreaterThan(0));
            bushes[0].transform.position = new Vector3(X + dx, shape.bounds.min.y + dy);
        }

        private bool Sniffing => Read<bool>(dog, "sniffing");

        private void Initialization(int level)
        {
            Build(level);
            Assert.That(dogObject.transform.position, Is.EqualTo(start));
            ExpectPose("idle");
            foreach (string name in Poses.Take(6))
                Assert.That(Pose(name), Is.Not.Null, name);
            Assert.That(Read<Collider2D>(dog, "playerCollider"), Is.SameAs(shape));
            Assert.That(Read<Vector3>(dog, "startingPosition"), Is.EqualTo(start));
            Assert.That(
                dogObject.transform.localScale,
                Is.EqualTo(expectedInitialScale),
                "Serialized initial scale"
            );
            Assert.That(Read<bool>(dog, "barking"), Is.False, "No initial warning");
            Assert.That(Read<bool>(dog, "sniffing"), Is.False, "No initial scent");
            Assert.That(X, Is.EqualTo(checkpointX).Within(.001f), "Actual scene checkpoint X");
            var sound = Read<AudioSource>(dog, "barkAudio");
            Assert.That(dogObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            Assert.That(sound.playOnAwake, Is.False);
            Assert.That(sound.spatialBlend, Is.Zero);
            Assert.That(sound.isPlaying, Is.False);
        }

        // Covers: Ashi setup in Level 1.
        [Test, Category("AC_T01")]
        public void T01_Level1() => Initialization(1);

        // Covers: Ashi setup in Level 4.
        [Test, Category("AC_T01")]
        public void T01_Level4() => Initialization(4);

        private object StartMotorTest()
        {
            Build(1);
            Neutral();
            return Read<object>(dog, "autoMotion");
        }

        [Test, Category("AC_Motor")]
        public void MotorJumpLandsAndStaysStill()
        {
            object motion = StartMotorTest();
            for (int i = 0; i < 10; i++) Call(motion, "Step", dog, .02f);
            float baseline = dogObject.transform.position.y;
            Assert.That(baseline, Is.EqualTo(feet).Within(.03f));
            Call(motion, "QueueFollowJump", (object)null);
            Call(motion, "Step", dog, .02f);
            Call(dog, "LateUpdate");
            ExpectPose("jump");
            Assert.That(dogObject.transform.position.y, Is.GreaterThan(baseline));
            bool fell = false;
            for (int i = 0; i < 100; i++)
            {
                Call(motion, "Step", dog, .02f);
                Call(dog, "LateUpdate");
                fell |= renderer.sprite == Pose("fall");
                if (i >= 65)
                    Assert.That(dogObject.transform.position.y, Is.EqualTo(baseline).Within(.002f));
            }
            Assert.That(fell, Is.True);
            ExpectPose("idle");
            Call(dog, "ResetToStart");
            Assert.That(Read<object>(dog, "autoMotion"), Is.Null);
        }

        [Test, Category("AC_Motor")]
        public void MotorWalkStopsAtWallAndCanBackAway()
        {
            object motion = StartMotorTest();
            var wall = new GameObject("Solid wall");
            wall.transform.SetParent(root.transform, false);
            wall.layer = floor.gameObject.layer;
            wall.transform.position = new Vector3(1f, feet + 1f);
            wall.AddComponent<BoxCollider2D>().size = new Vector2(.2f, 2f);
            Physics2D.SyncTransforms();
            Call(motion, "Aim", 5f);
            for (int i = 0; i < 45; i++) Call(motion, "Step", dog, .02f);
            float stopped = dogObject.transform.position.x;
            Assert.That(stopped, Is.InRange(.25f, .48f));
            Call(motion, "Aim", -5f);
            for (int i = 0; i < 10; i++) Call(motion, "Step", dog, .02f);
            Assert.That(dogObject.transform.position.x, Is.LessThan(stopped - .3f));
            Assert.That(dogObject.transform.position.y, Is.EqualTo(feet).Within(.03f));
        }

        // Level 1 geometry relative to the lower floor, including the overhanging deck.
        private void BuildFirstStep()
        {
            SetFloor(-7.64f, -.54f);
            void Box(string name, float x, float y, float width, float h)
            {
                var obj = new GameObject(name);
                obj.transform.SetParent(root.transform, false);
                obj.layer = floor.gameObject.layer;
                obj.transform.position = new Vector3(x, feet + y);
                obj.AddComponent<BoxCollider2D>().size = new Vector2(width, h);
            }
            Box("Step wall collider", -.325f, .095f, .51f, 1.13f);
            Box("Lower terrace collider", 3.535f, .745f, 8.21f, .51f);
            Physics2D.SyncTransforms();
        }

        [Test, Category("AC_Motor")]
        public void MotorFirstStepBlocksBodyAndAllowsRetreat()
        {
            Build(1);
            BuildFirstStep();
            Neutral(-2f);
            object motion = Read<object>(dog, "autoMotion");
            Call(motion, "Aim", 5f);
            for (int i = 0; i < 55; i++)
            {
                Call(motion, "Step", dog, .02f);
                Call(dog, "LateUpdate");
                Assert.That(renderer.bounds.max.x, Is.LessThanOrEqualTo(-.58f + .001f));
            }
            Assert.That(dogObject.transform.position.x, Is.InRange(-1.15f, -1f));
            Call(motion, "Aim", -5f);
            Call(motion, "Step", dog, .02f);
            Assert.That(dogObject.transform.position.x, Is.LessThan(-1.15f));
        }

        [Test, Category("AC_AutoFollow")]
        public void FollowTurnAtFirstStepKeepsAshiOutsideWall()
        {
            Build(1);
            BuildFirstStep();
            Neutral(-1.25f);
            SetPlayer(-1.25f, right: false);
            for (int i = 0; i < 55; i++)
            {
                Tick();
                Assert.That(renderer.bounds.max.x, Is.LessThanOrEqualTo(-.579f));
            }
            Assert.That(dogObject.transform.position.x, Is.GreaterThan(-1.2f));
            for (int i = 0; i < 12; i++)
            {
                Tick();
                ExpectPose("idle");
            }
        }

        [TestCase(true), TestCase(false), Category("AC_AutoFollow")]
        public void VerticalJumpKeepsSeparateTakeoffPositions(bool right)
        {
            Build(1);
            Neutral(0f, right);
            for (int i = 0; i < 20; i++) Tick();
            float dogX = dogObject.transform.position.x;
            float floorY = feet;
            Call(player, "ApplyInput", 0f, 0f, true);
            bool jumped = false;
            for (int frame = 0; frame < 70; frame++)
            {
                float t = frame * .02f;
                feet = floorY + Mathf.Max(0f, 11.78f * t - 14.715f * t * t);
                SetPlayer(0f, frame >= 41, false, frame >= 41 ? 0f : 11.78f - 29.43f * t, right);
                Tick();
                Assert.That(dogObject.transform.position.x, Is.EqualTo(dogX).Within(.02f),
                    "Ashi moved toward Tayin during vertical jump at step " + frame);
                if (frame < 5) Assert.That(dogObject.transform.position.y, Is.EqualTo(floorY).Within(.04f));
                jumped |= dogObject.transform.position.y > floorY + .4f;
            }
            Assert.That(jumped, Is.True);
            ExpectPose("idle");
        }

        [TestCase(.20f), TestCase(.28f), Category("AC_AutoFollow")]
        public void EarlyCeilingHitLimitsOnlyTheMatchingJump(float rise)
        {
            Build(1);
            Neutral();
            for (int i = 0; i < 20; i++) Tick();
            float floorY = feet;
            float startY = dogObject.transform.position.y;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                Call(player, "ApplyInput", 0f, 0f, true);
                float peak = 0f;
                for (int frame = 0; frame < 65; frame++)
                {
                    float t = frame * .02f;
                    float y = attempt == 0
                        ? (frame == 0 ? 0f : rise - 14.715f * (t - .02f) * (t - .02f))
                        : 11.78f * t - 14.715f * t * t;
                    feet = floorY + Mathf.Max(0f, y);
                    SetPlayer(0f, grounded: frame > 0 && y <= 0f);
                    Tick();
                    peak = Mathf.Max(peak, dogObject.transform.position.y - startY);
                }
                if (attempt == 0) Assert.That(peak, Is.EqualTo(rise).Within(.04f));
                else Assert.That(peak, Is.GreaterThan(2f));
                Assert.That(dogObject.transform.position.y, Is.EqualTo(startY).Within(.03f));
            }
        }

        [TestCase(true), TestCase(false), Category("AC_AutoFollow")]
        public void ShortMovingJumpDoesNotPullAshiToPlayer(bool right)
        {
            Build(1);
            Neutral(0f, right);
            for (int i = 0; i < 20; i++) Tick();
            float sign = right ? 1f : -1f;
            float startX = dogObject.transform.position.x;
            float floorY = feet;
            Call(player, "ApplyInput", sign, 0f, true);
            for (int frame = 0; frame < 60; frame++)
            {
                float t = frame * .02f;
                feet = floorY + Mathf.Max(0f, 11.78f * t - 14.715f * t * t);
                SetPlayer(sign * Mathf.Min(frame * .13f, .39f), frame >= 41, false, 0f, right);
                Tick();
                float dogX = dogObject.transform.position.x;
                if (frame < 7) Assert.That(dogX, Is.EqualTo(startX).Within(.02f));
                Assert.That((X - dogX) * sign, Is.GreaterThanOrEqualTo(lead - .05f));
            }
            ExpectTrail(right);
        }

        [Test, Category("AC_AutoFollow")]
        public void JumpOntoFirstStepDoesNotPullAshiForwardBeforeTakeoff()
        {
            Build(1);
            BuildFirstStep();
            Neutral(-1.5f);
            for (int i = 0; i < 20; i++) Tick();
            float startX = dogObject.transform.position.x;
            float lower = feet;
            Call(player, "ApplyInput", 1f, 0f, true);
            for (int frame = 0; frame < 70; frame++)
            {
                float t = frame * .02f;
                feet = lower + (frame >= 36 ? 1f : 11.78f * t - 14.715f * t * t);
                SetPlayer(Mathf.Min(-1.5f + frame * .13f, 1.5f), frame >= 36);
                Tick();
                if (frame < 7)
                    Assert.That(dogObject.transform.position.x, Is.EqualTo(startX).Within(.02f));
            }
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower + 1f).Within(.04f));
            ExpectTrail(true);
        }

        [TestCase(false), TestCase(true), Category("AC_AutoFollow")]
        public void FollowShortStepJumpWhenPlayerStopsAtLip(bool lateMove)
        {
            Build(1);
            BuildFirstStep();
            Neutral(-1.55f);
            for (int i = 0; i < 20; i++) Tick();
            float lower = feet;
            float startX = dogObject.transform.position.x;
            Call(player, "ApplyInput", 0f, 0f, true);
            bool landed = false;
            for (int frame = 0; frame < 110; frame++)
            {
                float t = frame * .02f;
                feet = lower + (frame >= 36 ? 1f : 11.78f * t - 14.715f * t * t);
                float travel = Mathf.Max(0, frame - (lateMove ? 26 : 4)) * .13f;
                SetPlayer(Mathf.Min(-1.55f + travel, -.41f), frame >= 36);
                Tick();
                Vector3 paw = dogObject.transform.position;
                if (frame < 7) Assert.That(paw.x, Is.EqualTo(startX).Within(.02f));
                if (paw.y < lower + .99f)
                    Assert.That(paw.x, Is.LessThan(-1.02f), "Passed through the riser");
                if (frame > 37 && paw.x >= -.57f && Mathf.Abs(paw.y - (lower + 1f)) < .04f)
                    landed = true;
                if (landed) Assert.That(paw.y, Is.EqualTo(lower + 1f).Within(.04f));
            }
            Assert.That(landed, Is.True, "Ashi missed the upper terrace");
            ExpectPose("idle");
        }

        // Level 1 trace #4. The first step has a roof below the full jump apex.
        [Test, Category("AC_AutoFollow")]
        public void LowRoofAllowsCorrectedLaunchBesideStep()
        {
            Build(1);
            BuildFirstStep();
            float lower = feet;
            var roof = new GameObject("Left terrace collider");
            roof.transform.SetParent(root.transform, false);
            roof.layer = floor.gameObject.layer;
            roof.transform.position = new Vector3(-3.58f, lower + 2.96f);
            roof.AddComponent<BoxCollider2D>().size = new Vector2(8.12f, .34f);
            Physics2D.SyncTransforms();
            Neutral(-1.038f);
            for (int i = 0; i < 20; i++) Tick();
            Call(player, "ApplyInput", 1f, 0f, true);
            bool rising = false;
            int launches = 0;
            for (int i = 0; i < 100; i++)
            {
                float t = i * .02f;
                float rise = i < 8 ? 11.78f * t - 14.715f * t * (t + .02f)
                    : Mathf.Max(1f, 1.388f - .005886f * (i - 8) * (i - 7));
                feet = lower + .015f + rise;
                float x = i < 5 ? -1.038f : Mathf.Min(-.118f, -1.028f + .13f * (i - 5));
                SetPlayer(x, i >= 15);
                Tick();
                var motor = Read<object>(dog, "autoMotion");
                bool wasRising = rising;
                rising = Read<float>(motor, "vy") > 0f;
                if (rising && !wasRising)
                {
                    launches++;
                    Assert.That(dogObject.transform.position.x, Is.InRange(-1.16f, -1.04f));
                }
                Assert.That(dogObject.transform.position.y, Is.LessThan(lower + 1.94f));
            }
            Assert.That(launches, Is.EqualTo(1));
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower + 1f).Within(.04f));
        }

        [TestCase(true), TestCase(false), Category("AC_AutoFollow")]
        public void MovingJumpReplaysReversalAfterLaunch(bool right)
        {
            Build(1);
            Neutral(0f, right);
            for (int i = 0; i < 20; i++) Tick();
            float sign = right ? 1f : -1f;
            float lower = feet;
            Call(player, "ApplyInput", sign, 0f, true);
            bool rising = false, launched = false, reversed = false;
            float farthest = 0f;
            for (int i = 0; i < 54; i++)
            {
                float t = i * .02f;
                feet = lower + Mathf.Max(0f, 11.78f * t - 14.715f * t * (t + .02f));
                float travel = .13f * (Mathf.Min(i, 12) - Mathf.Clamp(i - 12, 0, 9));
                SetPlayer(sign * travel, i >= 40, false, 0f, i <= 12 ? right : !right);
                Tick();
                var motor = Read<object>(dog, "autoMotion");
                float x = dogObject.transform.position.x * sign;
                bool wasRising = rising;
                rising = Read<float>(motor, "vy") > 0f;
                if (rising && !wasRising)
                {
                    launched = true;
                    Assert.That(x, Is.EqualTo(0f).Within(.05f));
                }
                if (!launched) continue;
                farthest = Mathf.Max(farthest, x);
                if (farthest > 1f && x < farthest - .3f && dogObject.transform.position.y > lower + .3f)
                {
                    Assert.That(renderer.flipX, Is.EqualTo(right));
                    reversed = true;
                    break;
                }
            }
            Assert.That(reversed, Is.True);
        }

        // Level 4 traces #8, #9 and #25: Tayin can balance beyond the wall centre.
        // Trace #46: Tayin moves right only after rising past the ledge.
        [Test, Category("AC_AutoFollow")]
        public void WalkOutFromUnderLedgeBeforeFirstJump()
        {
            Build(4);
            float lower = feet;
            var ledge = new GameObject("Left second floor");
            ledge.transform.SetParent(root.transform, false);
            ledge.layer = floor.gameObject.layer;
            ledge.transform.position = new Vector3(-4.1f, lower + 1.87f);
            ledge.AddComponent<BoxCollider2D>().size = new Vector2(4f, .46f);
            Neutral(-6.982f, false);
            for (int i = 0; i < 20; i++) Tick();
            Call(player, "ApplyInput", 0f, 0f, true);
            bool rose = false;
            for (int frame = 0; frame < 100; frame++)
            {
                float t = frame * .02f;
                feet = lower + (frame >= 26 ? 2.115f : 11.78f * t - 14.715f * t * t);
                float x = -6.982f + .13f * Mathf.Clamp(frame - 12, 0, 20);
                SetPlayer(x, frame >= 26, right: frame > 12);
                Tick();
                Vector3 paw = dogObject.transform.position;
                if (!rose && paw.y > lower + .1f)
                {
                    Assert.That(paw.x, Is.LessThan(-6.56f));
                    rose = true;
                }
                if (rose) Assert.That(paw.y, Is.GreaterThan(lower + .05f));
            }
            Assert.That(rose, Is.True);
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower + 2.12f).Within(.04f));
        }

        // Crate traces include #40, where Ashi is still falling at replay time.
        [TestCase(1.177f, .107f, -1.782f, false, 1.14f)]
        [TestCase(1.047f, .271f, -.482f, false, 1.14f)]
        [TestCase(.818f, -.009f, -1.132f, true, 1.245f)]
        [Category("AC_AutoFollow")]
        [TestCase(.818f, .738f, .038f, true, 2.58f)]
        public void WalkClearOfSummitBeforeJumpingFromCrate(
            float x, float pawX, float stop, bool lateTurn, float initialHeight)
        {
            Build(4);
            float lower = feet;
            BoxCollider2D AddDeck(string label, float cx, float cy, float width, float h)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(root.transform, false);
                obj.layer = floor.gameObject.layer;
                obj.transform.position = new Vector3(cx, lower + cy);
                var box = obj.AddComponent<BoxCollider2D>();
                box.size = new Vector2(width, h);
                return box;
            }
            var crate = AddDeck("Crate", .555f, .61f, 1.22f, 1.22f);
            Write(player, "cratePlatform", crate);
            AddDeck("Center summit", -1.515f, 2.99f, 3.49f, .46f);
            feet = lower + 1.235f;
            SetPlayer(x, right: false);
            dogObject.transform.position = new Vector3(pawX, lower + initialHeight, start.z);
            Call(dog, "ClearFollow");
            Call(player, "ApplyInput", -1f, 0f, true);
            for (int frame = 0; frame < 100; frame++)
            {
                float t = frame * .02f;
                feet = lower + 1.235f + (frame >= 26 ? 2f : 11.78f * t - 14.715f * t * t);
                float route = lateTurn
                    ? x - Mathf.Max(0, frame - 15) * .13f
                    : Mathf.Max(.688f, x - frame * .13f) - Mathf.Max(0, frame - 14) * .13f;
                SetPlayer(Mathf.Max(stop, route), frame >= 26, right: false);
                Tick();
            }
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower + 3.24f).Within(.04f));
        }

        [TestCase(1.908f, false)]
        [TestCase(2.038f, false)]
        [TestCase(1.778f, true)]
        [TestCase(1.623f, true)]
        [Category("AC_AutoFollow")]
        public void NarrowWallSettlesThenAllowsWalkOff(float playerX, bool withCrate)
        {
            Build(4);
            float lower = feet;
            void Solid(string label, float x, float y, float width, float h)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(root.transform, false);
                obj.layer = floor.gameObject.layer;
                obj.transform.position = new Vector3(x, lower + y);
                obj.AddComponent<BoxCollider2D>().size = new Vector2(width, h);
            }
            Solid("Fixed third-floor stone wall", 1.44f, .4f, .54f, 1f);
            if (withCrate) Solid("Plank crate solid", .555f, .61f, 1.22f, 1.22f);
            Physics2D.SyncTransforms();
            feet = lower + .915f;
            SetPlayer(playerX, right: false);
            dogObject.transform.position = new Vector3(Mathf.Max(playerX, 1.778f), lower + .92f, start.z);
            Call(dog, "ClearFollow");
            for (int i = 0; i < 25; i++) Tick();
            Vector3 settled = dogObject.transform.position;
            Assert.That(settled.x, Is.InRange(1.17f, 1.71f));
            if (withCrate) Assert.That(settled.x, Is.GreaterThan(1.62f));
            for (int i = 0; i < 100; i++)
            {
                Tick();
                Assert.That(Vector3.Distance(dogObject.transform.position, settled), Is.LessThan(.002f));
                ExpectPose("idle");
            }
            feet = lower;
            SetPlayer(3.8f);
            for (int i = 0; i < 80; i++) Tick();
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower).Within(.04f));
            ExpectTrail(true);
        }

        // Level 1 trace #2: Tayin rises between two decks before moving right.
        [TestCase(3.852f), TestCase(2.45f), Category("AC_AutoFollow")]
        public void FollowThroughOpeningWithoutHittingEitherCeiling(float stopX)
        {
            Build(1);
            float lower = feet;
            void Deck(string label, float centre, float width, float top)
            {
                var obj = new GameObject(label);
                obj.transform.SetParent(root.transform, false);
                obj.layer = floor.gameObject.layer;
                obj.transform.position = new Vector3(centre, lower + top - .17f);
                obj.AddComponent<BoxCollider2D>().size = new Vector2(width, .34f);
            }
            Deck("Left terrace collider", -3.58f, 8.12f, 2.13f);
            Deck("Right terrace collider", 5f, 5.28f, 2.08f);
            Physics2D.SyncTransforms();
            Neutral(1.702f);
            for (int i = 0; i < 20; i++) Tick();
            Call(player, "ApplyInput", 1f, 0f, true);
            bool rising = false;
            int launches = 0;
            for (int i = 0; i < 120; i++)
            {
                float t = i * .02f;
                float x = i < 2 ? 1.702f + .13f * i : 1.902f + .13f * Mathf.Max(0, i - 15);
                feet = lower + .015f + (i >= 25 ? 2.08f : 11.78f * t - 14.715f * t * (t + .02f));
                SetPlayer(Mathf.Min(x, stopX), i >= 24, false, i >= 25 ? 0f : 11.78f - 29.43f * t);
                Tick();
                object motor = Read<object>(dog, "autoMotion");
                Vector3 paw = dogObject.transform.position;
                bool wasRising = rising;
                rising = Read<float>(motor, "vy") > 0f;
                if (rising && !wasRising)
                {
                    launches++;
                    Assert.That(paw.x, Is.InRange(.96f, 1.88f), "Launch must clear both decks");
                }
                if (paw.y > lower + .05f && paw.y < lower + 2.08f)
                    Assert.That(paw.x, Is.InRange(.94f, 1.90f), "Crossed a deck before clearing it");
            }
            Assert.That(launches, Is.EqualTo(1));
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower + 2.08f).Within(.04f));
            Assert.That(dogObject.transform.position.x, Is.GreaterThanOrEqualTo(2.36f));
            ExpectPose("idle");
        }

        [Test, Category("AC_AutoFollow")]
        public void FollowReplaysOneSuccessfulJumpAfterDelay()
        {
            Build(1);
            Neutral();
            for (int i = 0; i < 20; i++) Tick();
            Call(player, "ApplyInput", 1f, 0f, true);
            for (int i = 0; i < 4; i++)
            {
                Tick();
                Assert.That(dogObject.transform.position.y, Is.EqualTo(feet).Within(.04f));
            }
            bool jumped = false, fell = false;
            for (int i = 0; i < 65; i++)
            {
                SetPlayer(1f, grounded: i > 35);
                Tick();
                if (renderer.sprite == Pose("jump"))
                {
                    Assert.That(fell, Is.False, "Jump replayed after descent");
                    jumped = true;
                }
                if (renderer.sprite == Pose("fall")) fell = true;
            }
            Assert.That(jumped && fell, Is.True);
            Assert.That(dogObject.transform.position.y, Is.EqualTo(feet).Within(.04f));
            ExpectTrail(true);
        }

        [Test, Category("AC_AutoFollow")]
        public void FollowDropsOnlyAfterClearingFirstStep()
        {
            Build(1);
            BuildFirstStep();
            float lower = feet;
            feet += 1f;
            Neutral(.5f, false);
            for (int i = 0; i < 15; i++) Tick();
            feet = lower;
            SetPlayer(-1.1f, right: false);
            for (int i = 0; i < 65; i++)
            {
                Tick();
                Vector3 paw = dogObject.transform.position;
                if (paw.x > -1.02f)
                    Assert.That(paw.y, Is.GreaterThanOrEqualTo(lower + .99f));
            }
            Assert.That(dogObject.transform.position.y, Is.EqualTo(lower).Within(.04f));
            Assert.That(renderer.bounds.max.x, Is.LessThanOrEqualTo(-.579f));
        }

        [Test, Category("AC_AutoFollow")]
        public void ResetDiscardsPendingJump()
        {
            Build(1);
            Neutral(checkpointX);
            Call(player, "ApplyInput", 0f, 0f, true);
            Tick();
            SetPlayer(checkpointX);
            Call(dog, "ResetToStart");
            for (int i = 0; i < 30; i++)
            {
                Tick();
                Assert.That(dogObject.transform.position.y, Is.EqualTo(feet).Within(.04f));
            }
        }

        // Covers: travel reverse and stop.
        [UnityTest, Category("AC_T02")]
        public IEnumerator T02_TravelReverseAndStop()
        {
            Build(1);
            Neutral();
            SetPlayer(1f);
            Tick();
            yield return Settle();
            ExpectTrail(true);
            SetPlayer(-1f, right: false);
            Tick();
            yield return Settle();
            ExpectTrail(false);
            Vector3 settled = dogObject.transform.position;
            yield return Settle(.25f);
            Assert.That(Vector3.Distance(settled, dogObject.transform.position), Is.LessThan(.05f));
        }

        private void LogResetState(string stage)
        {
            TestContext.WriteLine(
                stage
                    + ": checkpoint="
                    + checkpointX.ToString("F5")
                    + ", rbX="
                    + body.position.x.ToString("F5")
                    + ", transformX="
                    + playerObject.transform.position.x.ToString("F5")
                    + ", boundsX="
                    + X.ToString("F5")
                    + ", followDir="
                    + Read<float>(dog, "followDir")
                    + ", flip="
                    + renderer.flipX
            );
        }

        private void ExpectCheckpoint(string stage)
        {
            Assert.That(
                body.position.x,
                Is.EqualTo(checkpointX).Within(.001f),
                stage + ": physics position must remain at the checkpoint"
            );
        }

        // Covers: passive displacement keeps player facing.
        [
            TestCase(true, true),
            TestCase(false, true),
            TestCase(true, false),
            TestCase(false, false),
            Category("AC_PassiveFacing")
        ]
        public void T03_PassiveDisplacementKeepsPlayerFacing(bool right, bool supported)
        {
            Build(2);
            Neutral(0f, right);
            float sign = right ? 1f : -1f;
            SetPlayer(-sign * .15f, grounded: supported, right: right);
            Tick();
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(sign));
            Assert.That(renderer.flipX, Is.EqualTo(!right));
            for (int i = 0; i < 4; i++)
                Tick();
            Assert.That(
                Read<float>(dog, "followDir"),
                Is.EqualTo(sign),
                "No stale reversed direction"
            );
            Call(player, "ApplyInput", right ? -1f : 1f, 0f, false);
            Tick();
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(-sign));
            Assert.That(renderer.flipX, Is.EqualTo(right));
        }

        private IEnumerator ResetFacing(bool right, bool teleportRight, bool explicitSync = false)
        {
            Build(2);
            float before = checkpointX + (teleportRight ? -1.25f : 1.25f);
            Neutral(before + (right ? -.4f : .4f), right);
            SetPlayer(before, right: right);
            Tick();
            Assert.That(
                Read<float>(dog, "followDir"),
                Is.EqualTo(right ? 1f : -1f),
                "Pre-reset travel direction"
            );
            float previousX = body.position.x;
            TestContext.WriteLine(
                "autoSyncTransforms="
                    + Physics2D.autoSyncTransforms
                    + ", interpolation="
                    + body.interpolation
                    + ", explicitSync="
                    + explicitSync
            );
            LogResetState("Before ReturnTo");

            Call(player, "ReturnTo", new Vector2(checkpointX, body.position.y));
            LogResetState("After ReturnTo");
            ExpectCheckpoint("After ReturnTo");
            Assert.That(
                Mathf.Sign(body.position.x - previousX),
                Is.EqualTo(teleportRight ? 1f : -1f),
                "Controlled teleport direction"
            );
            bool actualFacing = (bool)
                player.GetType().GetProperty("IsFacingRight", Flags).GetValue(player);
            Assert.That(actualFacing, Is.True, "Respawn must restore initial player facing");
            Call(dog, "ResetToStart");
            LogResetState("After Ashi ResetToStart");
            ExpectCheckpoint("After Ashi reset");
            Assert.That(dogObject.transform.position, Is.EqualTo(start));
            ExpectPose("idle");

            if (explicitSync)
            {
                Physics2D.SyncTransforms();
                LogResetState("After explicit SyncTransforms");
                ExpectCheckpoint("After explicit SyncTransforms");
            }
            LogResetState("Before first LateUpdate");
            Tick();
            float firstDir = Read<float>(dog, "followDir");
            bool firstFlip = renderer.flipX;
            LogResetState("After first LateUpdate");
            ExpectCheckpoint("After first LateUpdate");

            Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True, "Fixture physics step");
            LogResetState("After physics step before LateUpdate");
            ExpectCheckpoint("After physics step");
            Tick();
            float secondDir = Read<float>(dog, "followDir");
            bool secondFlip = renderer.flipX;
            LogResetState("After post-physics LateUpdate");
            yield return Settle();
            LogResetState("Settled");
            ExpectCheckpoint("Settled");
            Assert.That(
                X,
                Is.EqualTo(checkpointX).Within(.001f),
                "Settled collider center must be at checkpoint in zero-offset fixture"
            );
            Assert.That(
                firstDir,
                Is.EqualTo(1f),
                "First follow update must restore initial facing, not teleport direction"
            );
            Assert.That(firstFlip, Is.False, "First follow-update sprite orientation");
            Assert.That(
                secondDir,
                Is.EqualTo(1f),
                "Follow direction must remain right after physics synchronization"
            );
            Assert.That(secondFlip, Is.False, "Post-physics sprite orientation");
            ExpectTrail(true);
        }

        // Covers: reset facing right.
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetFacingRight() => ResetFacing(true, false);

        // Covers: reset facing left.
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetFacingLeft() => ResetFacing(false, true);

        // Covers: reset right same direction.
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetRightSameDirection() => ResetFacing(true, true);

        // Covers: reset left same direction.
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetLeftSameDirection() => ResetFacing(false, false);

        // Covers: reset then fresh movement.
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetThenFreshMovement()
        {
            Build(1);
            Neutral(1f);
            Call(player, "ReturnTo", new Vector2(checkpointX, body.position.y));
            Call(dog, "ResetToStart");
            LogResetState("Fresh movement: after both resets");
            ExpectCheckpoint("Before fresh movement");
            Tick();
            Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True);
            ExpectCheckpoint("After first physics step");
            Tick();
            LogResetState("Fresh movement: after first physics step");
            SetPlayer(X + .5f);
            Tick();
            yield return Settle();
            ExpectTrail(true);
            SetPlayer(X - .5f, right: false);
            Tick();
            yield return Settle();
            ExpectTrail(false);
        }

        // Covers: repeated reset clears motion and celebration.
        [Test, Category("AC_T05")]
        public void T05_RepeatedResetClearsMotionAndCelebration()
        {
            Build(1);
            Neutral();
            SetPlayer(2f);
            Tick();
            Call(dog, "Celebrate");
            for (int i = 0; i < 2; i++)
            {
                Call(dog, "ResetToStart");
                Assert.That(Read<Vector3>(dog, "smoothingVelocity"), Is.EqualTo(Vector3.zero));
                Assert.That(Read<bool>(dog, "celebrating"), Is.False);
                Assert.That(dogObject.transform.position, Is.EqualTo(start));
                ExpectPose("idle");
            }
        }

        // Covers: reset and invalidated cue.
        [Test, Category("AC_T05")]
        public void T05_ResetAndInvalidatedCue()
        {
            Build(3);
            Neutral();
            Cue(true, true);
            Tick();
            ExpectBark();
            SetPlayer(checkpointX);
            Call(dog, "ResetToStart");
            Cue(false, false);
            Tick();
            Assert.That(
                renderer.sprite != Pose("sniff")
                    && renderer.sprite != Pose("barkA")
                    && renderer.sprite != Pose("barkB"),
                Is.True
            );
            Cue(true, false);
            Tick();
            ExpectBark();
        }

        // Covers: settled edge both sides.
        [UnityTest, Category("AC_T06")]
        public IEnumerator T06_SettledEdgeBothSides()
        {
            Build(2);
            foreach (bool right in new[] { true, false })
            {
                SetFloor(-3f, 3f);
                Neutral(0f, right);
                SetFloor(right ? -.65f : -3f, right ? 3f : .65f);
                yield return Settle();
                Assert.That(
                    Supported(dogObject.transform.position.x),
                    Is.True,
                    "Settled root lacks nearby support"
                );
                Assert.That(Mathf.Abs(dogObject.transform.position.x - X), Is.LessThan(lead));
            }
        }

        // Covers: air ladder and landing.
        [UnityTest, Category("AC_T08")]
        public IEnumerator T08_AirLadderAndLanding()
        {
            Build(1);
            Neutral();
            // An airborne player alone must not change the dog's pose.
            SetPlayer(0f, false, false, 2f);
            Tick();
            ExpectPose("idle");
            SetPlayer(0f, false, false, -2f);
            Tick();
            ExpectPose("idle");
            foreach (float vy in new[] { 2f, 0f, -2f })
            {
                SetPlayer(0f, false, true, vy);
                Tick();
                ExpectPose("climb");
            }
            yield return Settle();
            Assert.That(dogObject.transform.position.x, Is.EqualTo(X).Within(.15f));
            Assert.That(
                dogObject.transform.position.y,
                Is.EqualTo(shape.bounds.min.y + .025f + .67f).Within(.15f)
            );
            SetPlayer(0f, false, false, 2f);
            Tick();
            ExpectPose("fall");
            SetPlayer(0f);
            yield return Settle();
            ExpectPose("idle");
            ExpectTrail(true);
        }

        private void ExpectLadderDirection(bool right)
        {
            bool playerRight = (bool)
                player.GetType().GetProperty("IsFacingRight", Flags).GetValue(player);
            Assert.That(playerRight, Is.EqualTo(right), "Player facing precondition");
            Assert.That(
                Read<float>(dog, "followDir"),
                Is.EqualTo(right ? 1f : -1f),
                "Ashi follow direction"
            );
            Assert.That(renderer.flipX, Is.EqualTo(!right), "Ashi visible facing");
        }

        // Covers: ladder mount keeps facing despite alignment.
        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderMountKeepsFacingDespiteAlignment()
        {
            Build(1);
            foreach (bool right in new[] { true, false })
            {
                Neutral(right ? .25f : -.25f, right);
                float previous = X;
                SetPlayer(0f, false, true, 2f, right);
                Assert.That(
                    (X - previous) * (right ? 1f : -1f),
                    Is.LessThan(-.02f),
                    "Mount alignment must oppose facing to expose old dx logic."
                );
                Tick();
                ExpectPose("climb");
                ExpectLadderDirection(right);
                foreach (float vy in new[] { 0f, -2f })
                {
                    SetPlayer(0f, false, true, vy, right);
                    Tick();
                    ExpectPose("climb");
                    ExpectLadderDirection(right);
                }
            }
        }

        // Covers: ladder turn without horizontal movement.
        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderTurnWithoutHorizontalMovement()
        {
            Build(2);
            Neutral();
            foreach (float vy in new[] { 2f, 0f, -2f })
            {
                SetPlayer(0f, false, true, vy, true);
                Tick();
                ExpectLadderDirection(true);
                foreach (bool right in new[] { false, true })
                {
                    float x = X;
                    Call(player, "ApplyInput", right ? 1f : -1f, 0f, false);
                    Physics2D.SyncTransforms();
                    Assert.That(
                        X,
                        Is.EqualTo(x).Within(.001f),
                        "No horizontal travel during turn."
                    );
                    Assert.That(body.velocity.y, Is.EqualTo(vy).Within(.001f));
                    Tick();
                    ExpectPose("climb");
                    ExpectLadderDirection(right);
                }
            }
        }

        private IEnumerator LadderExitRetainsDirection(float climbVelocity, bool right)
        {
            Build(2);
            Neutral(0f, !right);
            SetPlayer(0f, false, true, climbVelocity, !right);
            Tick();
            ExpectLadderDirection(!right);
            SetPlayer(0f, false, true, climbVelocity, right);
            Tick();
            ExpectPose("climb");
            ExpectLadderDirection(right);
            yield return Settle();
            Assert.That(
                dogObject.transform.position.x,
                Is.EqualTo(X).Within(.15f),
                "Ladder alignment retained."
            );

            SetPlayer(0f, true, false, 0f, right);
            Tick();
            ExpectLadderDirection(right);
            yield return Settle();
            ExpectPose("idle");
            ExpectTrail(right);

            SetPlayer(right ? -.5f : .5f, right: !right);
            Tick();
            ExpectLadderDirection(!right);
            yield return Settle();
            ExpectTrail(!right);
        }

        // Covers: ladder top exit after turn left.
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderTopExitAfterTurnLeft() =>
            LadderExitRetainsDirection(2f, false);

        // Covers: ladder top exit after turn right.
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderTopExitAfterTurnRight() =>
            LadderExitRetainsDirection(2f, true);

        // Covers: ladder bottom exit after turn left.
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderBottomExitAfterTurnLeft() =>
            LadderExitRetainsDirection(-2f, false);

        // Covers: ladder bottom exit after turn right.
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderBottomExitAfterTurnRight() =>
            LadderExitRetainsDirection(-2f, true);

        // Covers: ladder turn then reset at checkpoint.
        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderTurnThenResetAtCheckpoint()
        {
            Build(2);
            Neutral(checkpointX);
            SetPlayer(checkpointX, false, true, -2f, false);
            Tick();
            ExpectLadderDirection(false);
            Call(player, "ReturnTo", body.position);
            Call(dog, "ResetToStart");
            Assert.That(
                (bool)player.GetType().GetProperty("IsOnLadder", Flags).GetValue(player),
                Is.False
            );
            Assert.That(dogObject.transform.position, Is.EqualTo(start));
            ExpectPose("idle");
            ExpectLadderDirection(true);
            Tick();
            ExpectLadderDirection(true);
        }

        private void WarningAction(int level, bool ladder, float vy, string expected)
        {
            Build(level);
            Neutral();
            Cue(true, false);
            Tick();
            ExpectBark();
            float cooldown = Read<float>(dog, "nextBark");
            SetPlayer(0f, false, ladder, vy);
            Cue(true, false);
            Tick();
            Assert.That(
                Read<float>(dog, "nextBark"),
                Is.EqualTo(cooldown),
                "Warning cooldown while action active"
            );
            if (expected == "bark")
                ExpectBark();
            else
                ExpectPose(expected);
        }

        // Covers: warning and jump.
        [Test, Category("AC_T09")]
        public void T09_WarningAndJump() => WarningAction(3, false, 2f, "bark");

        // Covers: warning and fall.
        [Test, Category("AC_T09")]
        public void T09_WarningAndFall() => WarningAction(3, false, -2f, "bark");

        // Covers: warning and climb up.
        [Test, Category("AC_T09")]
        public void T09_WarningAndClimbUp() => WarningAction(4, true, 2f, "climb");

        // Covers: warning and climb down.
        [Test, Category("AC_T09")]
        public void T09_WarningAndClimbDown() => WarningAction(4, true, -2f, "climb");

        // Covers: warning and climb still.
        [Test, Category("AC_T09")]
        public void T09_WarningAndClimbStill() => WarningAction(4, true, 0f, "climb");

        // Covers: warning after landing.
        [Test, Category("AC_T09")]
        public void T09_WarningAfterLanding()
        {
            Build(3);
            Neutral();
            Cue(true, false);
            SetPlayer(0f, false, false, -2f);
            Tick();
            SetPlayer(0f);
            Tick();
            ExpectBark();
        }

        // Covers: stationary cue decision table.
        [Test, Category("AC_T10")]
        public void T10_StationaryCueDecisionTable()
        {
            Build(3);
            Neutral();
            Cue(false, false);
            Tick();
            ExpectPose("idle");
            Cue(false, true);
            Tick();
            ExpectPose("sniff");
            Cue(true, true);
            Tick();
            ExpectBark();
            Cue(true, false);
            Tick();
            ExpectBark();
            Cue(false, true);
            Tick();
            ExpectPose("sniff");
            Cue(false, false);
            Tick();
            ExpectPose("idle");
        }

        // Covers: warning starts during climb.
        [Test, Category("AC_T09")]
        public void T09_WarningStartsDuringClimb()
        {
            Build(3);
            Neutral();
            SetPlayer(0f, false, true, 2f);
            Tick();
            ExpectPose("climb");
            Cue(true, false);
            Tick();
            Assert.That(
                Read<bool>(dog, "barking"),
                Is.True,
                "Warning remains active while climbing."
            );
            ExpectPose("climb");
        }

        // Covers: warning ends during climb.
        [UnityTest, Category("AC_T09")]
        public IEnumerator T09_WarningEndsDuringClimb()
        {
            Build(3);
            Neutral();
            SetPlayer(0f, false, true, -2f);
            Cue(true, false);
            Tick();
            ExpectPose("climb");
            float cooldown = Read<float>(dog, "nextBark");
            Cue(false, false);
            Tick();
            Assert.That(Read<bool>(dog, "barking"), Is.False);
            Assert.That(
                Read<float>(dog, "nextBark"),
                Is.EqualTo(cooldown),
                "Clearing warning must not schedule another bark."
            );
            ExpectPose("climb");
            SetPlayer(0f);
            Tick();
            yield return Settle();
            ExpectPose("idle");
        }

        // Covers: exit climb while warning active.
        [UnityTest, Category("AC_T09")]
        public IEnumerator T09_ExitClimbWhileWarningActive()
        {
            Build(4);
            Neutral();
            Cue(true, false);
            foreach (float vy in new[] { 2f, -2f })
            {
                SetPlayer(0f, false, true, vy);
                Tick();
                ExpectPose("climb");
                SetPlayer(0f);
                Tick();
                ExpectBark();
            }
            Cue(false, false);
            Tick();
            yield return Settle();
            ExpectPose("idle");
        }

        // Covers: eligible bush continuous dwell and search.
        [UnityTest, Category("AC_T12")]
        public IEnumerator T12_EligibleBushContinuousDwellAndSearch()
        {
            Build(2);
            Neutral();
            NearBush();
            Tick();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Read<float>(dog, "stillTime") < 3f)
            {
                Assert.That(Sniffing, Is.False, "Sniff before three continuous seconds");
                yield return null;
                Tick();
                if (Time.realtimeSinceStartup > deadline)
                    Assert.Fail("Eligible stationary bush never accumulated dwell");
            }
            Assert.That(Sniffing, Is.True);
            ExpectPose("sniff");
            Call(bushes[0], "Interact", playerObject);
            Tick();
            Assert.That(bushes[0].gameObject.activeSelf, Is.False);
            Assert.That(Sniffing, Is.False);
        }

        // Covers: non-target and disabled target.
        [Test, Category("AC_T12")]
        public void T12_NonTargetAndDisabledTarget()
        {
            Build(2);
            Neutral();
            var unlisted = new GameObject("Unlisted bush");
            unlisted.transform.SetParent(root.transform, false);
            unlisted.transform.position = new Vector3(X, feet);
            unlisted.AddComponent(GameType("SearchBush"));
            Write(dog, "stillTime", 3.1f);
            Tick();
            Assert.That(Sniffing, Is.False);
            NearBush();
            bushes[0].enabled = false;
            Write(dog, "stillTime", 3.1f);
            Tick();
            Assert.That(Sniffing, Is.False);
            bushes[0].enabled = true;
            Write(bushes[0], "canInteract", false);
            Write(dog, "stillTime", 3.1f);
            Tick();
            Assert.That(Sniffing, Is.False);
        }

        private void ExternalScent(int level)
        {
            Build(level);
            Neutral();
            Assert.That(bushes.Length, Is.Zero);
            Cue(false, true);
            Tick();
            ExpectPose("sniff");
            Cue(false, false);
            Tick();
            ExpectPose("idle");
        }

        // Covers: level 3 scent consumer.
        [Test, Category("AC_T14")]
        public void T14_Level3ScentConsumer() => ExternalScent(3);

        // Covers: level 4 scent consumer.
        [Test, Category("AC_T14")]
        public void T14_Level4ScentConsumer() => ExternalScent(4);

        // Covers: pause and celebration hold.
        [Test, Category("AC_T15")]
        public void T15_PauseAndCelebrationHold()
        {
            Build(1);
            Neutral();
            Vector3 before = dogObject.transform.position;
            Time.timeScale = 0f;
            SetPlayer(2f);
            Tick();
            Assert.That(dogObject.transform.position, Is.EqualTo(before));
            Time.timeScale = 1f;
            Call(dog, "Celebrate");
            ExpectPose("celebrate");
            SetPlayer(-2f, right: false);
            Tick();
            ExpectPose("celebrate");
            Assert.That(dogObject.transform.position, Is.EqualTo(before));
            Call(dog, "ResetToStart");
            ExpectPose("idle");
            Assert.That(Read<bool>(dog, "celebrating"), Is.False);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (root != null)
                root.SetActive(false);
            try
            {
                if (scene.IsValid() && scene.isLoaded)
                    yield return SceneManager.UnloadSceneAsync(scene);
            }
            finally
            {
                if (ownsGlobals)
                {
                    Time.timeScale = oldTime;
                    Physics2D.simulationMode = oldMode;
                    ownsGlobals = false;
                }
                root = null;
                dog = null;
                player = null;
            }
        }
    }
}
#endif
