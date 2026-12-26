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
            body = playerObject.GetComponent<Rigidbody2D>();
            shape = playerObject.GetComponent<Collider2D>();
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

        private void Tick() => Call(dog, "LateUpdate");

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
            Write(dog, "lastPlayerX", X);
            Write(dog, "followDir", right ? 1f : -1f);
            Write(dog, "smoothingVelocity", Vector3.zero);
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
            float last = Read<float>(dog, "lastPlayerX");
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
                    + ", lastPlayerX="
                    + last.ToString("F5")
                    + ", pendingDx="
                    + (X - last).ToString("F5")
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
            SetPlayer(0f, false, false, 2f);
            Tick();
            ExpectPose("jump");
            SetPlayer(0f, false, false, 0f);
            Tick();
            ExpectPose("fall");
            SetPlayer(0f, false, false, -2f);
            Tick();
            ExpectPose("fall");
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
            ExpectPose("jump");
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
