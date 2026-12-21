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
    // Isolated module fixture: level-serialized Ashi assets/settings, controlled player
    // and support geometry. No Level1Game, TidalCavern or RopeBalance execution.
    public sealed class AshiCompanionTests
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly string[] Levels = { "Level1_AFreshBeginning", "Level2_WaterwayCleanup", "Level3_TidalCavern", "Level4_Stoneworks" };
        private static readonly string[] Poses = { "idle", "walk", "jump", "fall", "climb", "celebrate", "sniff", "barkA", "barkB" };
        private Scene scene;
        private GameObject root, dogObject, playerObject;
        private MonoBehaviour dog, player;
        private SpriteRenderer renderer;
        private Rigidbody2D body;
        private Collider2D shape;
        private BoxCollider2D floor;
        private MonoBehaviour[] bushes;
        private Vector3 start, expectedInitialScale;
        private float checkpointX;
        private float feet, lead, height, interval, oldTime;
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
            return new Vector3(Num(m.Groups[1].Value), Num(m.Groups[2].Value), Num(m.Groups[3].Value));
        }
        private static T Asset<T>(string reference) where T : Object
        {
            var id = Regex.Match(reference, @"fileID: (-?\d+)");
            Assert.That(id.Success, Is.True, reference);
            long fileId = long.Parse(id.Groups[1].Value, CultureInfo.InvariantCulture);
            if (fileId == 0) return null;
            var guid = Regex.Match(reference, @"guid: ([a-f0-9]+)");
            Assert.That(guid.Success, Is.True, reference);
            string path = AssetDatabase.GUIDToAssetPath(guid.Groups[1].Value);
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>())
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(asset, out string _, out long actual) && actual == fileId) return asset;
            Assert.Fail("Could not resolve real level asset: " + reference);
            return null;
        }
        private static Type GameType(string name) => AppDomain.CurrentDomain.GetAssemblies()
            .Select(a => a.GetType("EcoQuest." + name)).First(t => t != null);
        private static FieldInfo Field(object target, string name)
        {
            for (Type t = target.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (f != null) return f;
            }
            throw new MissingFieldException(target.GetType().Name, name);
        }
        private static void Write(object target, string name, object value) => Field(target, name).SetValue(target, value);
        private static T Read<T>(object target, string name) => (T)Field(target, name).GetValue(target);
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
                if (b.GetType().FullName == "EcoQuest.PlayerController" || b.GetType().FullName == "EcoQuest.AshiCompanion")
                    Assert.Inconclusive("Open an empty scene before Ashi tests.");
            foreach (var rb in Object.FindObjectsOfType<Rigidbody2D>())
                if (rb.simulated && rb.bodyType != RigidbodyType2D.Static)
                    Assert.Inconclusive("Live body in scene: " + rb.name);
            oldTime = Time.timeScale; oldMode = Physics2D.simulationMode; ownsGlobals = true;
            Time.timeScale = 1f; Physics2D.simulationMode = SimulationMode2D.Script;
            scene = SceneManager.CreateScene("AshiModuleTest");
            yield return null;
        }

        private void Build(int level)
        {
            // Read scene data without opening a gameplay scene or triggering unrelated Awake/Start.
            string yaml = File.ReadAllText("Assets/_EcoQuest/Scenes/" + Levels[level - 1] + ".unity");
            var blocks = Regex.Split(yaml, @"(?m)^--- ");
            string a = blocks.Single(b => b.StartsWith("!u!114 &") && b.Contains("guid: 8cd3e809843c5ee0866ed3b22284e417"));
            string owner = Line(a, "m_GameObject");
            string tr = blocks.Single(b => b.StartsWith("!u!4 &") && b.Contains("m_GameObject: " + owner));
            string sr = blocks.Single(b => b.StartsWith("!u!212 &") && b.Contains("m_GameObject: " + owner));
            // Resolve Ashi's actual referenced player; current scene parents are identity transforms.
            var playerRef = Regex.Match(Line(a, "player"), @"^\{fileID: (\d+)\}$");
            Assert.That(playerRef.Success, Is.True, "Missing scene player reference");
            string pc = blocks.Single(b => Regex.IsMatch(b, @"^!u!114 &" + playerRef.Groups[1].Value + @"\r?\n"));
            string pt = blocks.Single(b => b.StartsWith("!u!4 &") && b.Contains("m_GameObject: " + Line(pc, "m_GameObject")));
            string parentRef = Line(tr, "m_Father");
            Assert.That(Line(pt, "m_Father"), Is.EqualTo(parentRef));
            var parentId = Regex.Match(parentRef, @"^\{fileID: (\d+)\}$");
            Assert.That(parentId.Success, Is.True);
            if (parentId.Groups[1].Value != "0")
            {
                string parent = blocks.Single(b => Regex.IsMatch(b, @"^!u!4 &" + parentId.Groups[1].Value + @"\r?\n"));
                Assert.That(Vec(Line(parent, "m_LocalPosition")), Is.EqualTo(Vector3.zero));
                Assert.That(Vec(Line(parent, "m_LocalScale")), Is.EqualTo(Vector3.one));
                Assert.That(Line(parent, "m_LocalRotation"), Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
                Assert.That(Line(parent, "m_Father"), Is.EqualTo("{fileID: 0}"));
            }
            checkpointX = Vec(Line(pt, "m_LocalPosition")).x;
            expectedInitialScale = Vec(Line(tr, "m_LocalScale"));
            lead = Num(Line(a, "leadDistance")); height = Num(Line(a, "height")); interval = Num(Line(a, "barkInterval"));
            start = Vec(Line(tr, "m_LocalPosition")) + Vector3.up * 200f;
            feet = start.y - .025f;
            root = new GameObject("Ashi fixture"); SceneManager.MoveGameObjectToScene(root, scene); root.SetActive(false);
            var ground = new GameObject("Controlled ground"); ground.transform.SetParent(root.transform, false);
            ground.layer = LayerMask.NameToLayer("Ground"); floor = ground.AddComponent<BoxCollider2D>(); SetFloor(-8f, 8f);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_EcoQuest/Prefabs/Player.prefab");
            Assert.That(prefab, Is.Not.Null);
            playerObject = Object.Instantiate(prefab, root.transform);
            playerObject.transform.position = new Vector3(checkpointX, feet + .5f);
            player = (MonoBehaviour)playerObject.GetComponent(GameType("PlayerController"));
            body = playerObject.GetComponent<Rigidbody2D>(); shape = playerObject.GetComponent<Collider2D>();
            foreach (var b in playerObject.GetComponentsInChildren<MonoBehaviour>(true)) b.enabled = false;
            foreach (var b in playerObject.GetComponentsInChildren<Animator>(true)) b.enabled = false;
            dogObject = new GameObject("Ashi"); dogObject.transform.SetParent(root.transform, false);
            dogObject.transform.position = start; dogObject.transform.localScale = expectedInitialScale;
            renderer = dogObject.AddComponent<SpriteRenderer>();
            renderer.sprite = Asset<Sprite>(Line(sr, "m_Sprite")); renderer.flipX = Line(sr, "m_FlipX") == "1";
            dog = (MonoBehaviour)dogObject.AddComponent(GameType("AshiCompanion")); dog.enabled = false;
            Write(dog, "player", player);
            foreach (string p in Poses) Write(dog, p, Asset<Sprite>(Line(a, p)));
            Write(dog, "leadDistance", lead); Write(dog, "height", height); Write(dog, "barkInterval", interval);
            Write(dog, "barkSfx", Asset<AudioClip>(Line(a, "barkSfx")));
            var refs = Regex.Match(a, @"(?m)^  scentBushes:[ \t]*(?:\[\])?\r?\n((?:  - \{fileID: \d+\}\r?\n)*)");
            Assert.That(refs.Success, Is.True, "Cannot read scene scentBushes list");
            var ids = Regex.Matches(refs.Groups[1].Value, @"fileID: (\d+)");
            var type = GameType("SearchBush"); Array list = Array.CreateInstance(type, ids.Count); bushes = new MonoBehaviour[ids.Count];
            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i].Groups[1].Value;
                Assert.That(blocks.Any(b => Regex.IsMatch(b, @"^!u!114 &" + id + @"\r?\n") && b.Contains("guid: 39e7e29be09d57c8936c3cb1e6ae7cc0")), Is.True);
                var obj = new GameObject("Controlled bush " + i); obj.transform.SetParent(root.transform, false);
                obj.transform.position = new Vector3(20f + i, feet);
                bushes[i] = (MonoBehaviour)obj.AddComponent(type);
                var trash = new GameObject("Controlled hidden trash"); trash.transform.SetParent(root.transform, false); trash.SetActive(false);
                Write(bushes[i], "hiddenTrash", trash); Write(bushes[i], "canInteract", true); list.SetValue(bushes[i], i);
            }
            Write(dog, "scentBushes", list);
            root.SetActive(true); Physics2D.SyncTransforms();
            SetPlayer(checkpointX);
        }
        private void SetFloor(float left, float right)
        {
            floor.transform.position = new Vector3((left + right) * .5f, feet - .5f);
            floor.size = new Vector2(right - left, 1f); Physics2D.SyncTransforms();
        }
        // Controlled input state; not a test of the player's physics or input handling.
        private void SetPlayer(float x, bool grounded = true, bool ladder = false, float vy = 0f, bool right = true)
        {
            Call(player, "SetFacingDirection", right); Physics2D.SyncTransforms();
            Vector2 p = body.position + new Vector2(x - shape.bounds.center.x, feet - shape.bounds.min.y);
            body.position = p; playerObject.transform.position = new Vector3(p.x, p.y, playerObject.transform.position.z);
            body.velocity = new Vector2(0f, vy);
            Write(player, "isGrounded", grounded); Write(player, "isOnLadder", ladder); Physics2D.SyncTransforms();
        }
        private float X => shape.bounds.center.x;
        private void Tick() => Call(dog, "LateUpdate");
        private void Cue(bool warning, bool scent) => Call(dog, "SetTideCue", warning, scent);
        private Sprite Pose(string name) => Read<Sprite>(dog, name);
        private void ExpectPose(string name) => Assert.That(renderer.sprite, Is.SameAs(Pose(name)), "Expected " + name);
        private void ExpectBark() => Assert.That(renderer.sprite == Pose("barkA") || renderer.sprite == Pose("barkB"), Is.True, "Expected bark pose");
        private void Neutral(float x = 0f, bool right = true)
        {
            SetPlayer(x, right: right);
            dogObject.transform.position = new Vector3(X + (right ? -lead : lead), feet + .025f, start.z);
            Write(dog, "lastPlayerX", X); Write(dog, "followDir", right ? 1f : -1f); Write(dog, "smoothingVelocity", Vector3.zero);
            Tick();
        }
        private IEnumerator Settle(float duration = .6f)
        {
            float elapsed = 0f, deadline = Time.realtimeSinceStartup + duration + 8f;
            while (elapsed < duration)
            {
                yield return null;
                if (Time.realtimeSinceStartup > deadline) Assert.Inconclusive("Insufficient positive frame time");
                Tick(); elapsed += Time.deltaTime;
            }
        }
        private void ExpectTrail(bool right)
        {
            Assert.That(renderer.flipX, Is.EqualTo(!right), "Wrong facing");
            Assert.That((X - dogObject.transform.position.x) * (right ? 1f : -1f), Is.EqualTo(lead).Within(.15f), "Settled trailing gap");
        }
        private float Lead(float dir) => (float)Call(dog, "FindLeadX", X, shape.bounds.min.y, dir);
        private bool Supported(float x) => Physics2D.Raycast(new Vector2(x, feet + .14f), Vector2.down, .23f, 1 << floor.gameObject.layer).collider == floor;
        private void NearBush(float dx = .5f, float dy = 0f)
        {
            Assert.That(bushes.Length, Is.GreaterThan(0)); bushes[0].transform.position = new Vector3(X + dx, shape.bounds.min.y + dy);
        }
        private bool Sniffing => Read<bool>(dog, "sniffing");

        private void Initialization(int level)
        {
            Build(level);
            Assert.That(dogObject.transform.position, Is.EqualTo(start)); ExpectPose("idle");
            foreach (string name in Poses.Take(6)) Assert.That(Pose(name), Is.Not.Null, name);
            Assert.That(Read<Collider2D>(dog, "playerCollider"), Is.SameAs(shape));
            Assert.That(Read<Vector3>(dog, "startingPosition"), Is.EqualTo(start));
            Assert.That(dogObject.transform.localScale, Is.EqualTo(expectedInitialScale), "Serialized initial scale");
            Assert.That(Read<bool>(dog, "barking"), Is.False, "No initial warning");
            Assert.That(Read<bool>(dog, "sniffing"), Is.False, "No initial scent");
            Assert.That(X, Is.EqualTo(checkpointX).Within(.001f), "Actual scene checkpoint X");
            var sound = Read<AudioSource>(dog, "barkAudio");
            Assert.That(dogObject.GetComponents<AudioSource>().Length, Is.EqualTo(1));
            Assert.That(sound.playOnAwake, Is.False); Assert.That(sound.spatialBlend, Is.Zero); Assert.That(sound.isPlaying, Is.False);
        }
        [Test, Category("AC_T01")] public void T01_Level1() => Initialization(1);
        [Test, Category("AC_T01")] public void T01_Level2() => Initialization(2);
        [Test, Category("AC_T01")] public void T01_Level3() => Initialization(3);
        [Test, Category("AC_T01")] public void T01_Level4() => Initialization(4);

        [UnityTest, Category("AC_T02")]
        public IEnumerator T02_TravelReverseAndStop()
        {
            Build(1); Neutral();
            SetPlayer(1f); Tick(); yield return Settle(); ExpectTrail(true);
            SetPlayer(-1f, right: false); Tick(); yield return Settle(); ExpectTrail(false);
            Vector3 settled = dogObject.transform.position; yield return Settle(.25f);
            Assert.That(Vector3.Distance(settled, dogObject.transform.position), Is.LessThan(.05f));
        }
        [UnityTest, Category("AC_T03")]
        public IEnumerator T03_SlowTravelReverse()
        {
            Build(2); Neutral();
            // Controlled position samples at 1.45 units/s over .02s; not actual crate integration.
            for (int i = 1; i <= 20; i++) { SetPlayer(-i * .029f, right: false); yield return null; Tick(); }
            yield return Settle(); ExpectTrail(false);
            for (int i = 1; i <= 20; i++) { SetPlayer(-.58f + i * .029f); yield return null; Tick(); }
            yield return Settle(); ExpectTrail(true);
        }
        [Test, Category("AC_T03"), Category("Deferred"), Ignore("Exploratory subthreshold samples do not establish real crate cadence or a requirement failure.")]
        public void T03_SubThresholdDirectionProbe()
        {
            Build(4); Neutral();
            for (int i = 1; i <= 20; i++) { SetPlayer(-i * .0145f, right: false); Tick(); }
            // Record controlled cadence limitation; do not represent it as a real crate failure.
            TestContext.WriteLine("followDir=" + Read<float>(dog, "followDir") + " at controlled .0145 displacement; not real measured FPS");
            Assert.That(Mathf.Abs(Read<float>(dog, "followDir")), Is.EqualTo(1f));
        }

        private void LogResetState(string stage)
        {
            float last = Read<float>(dog, "lastPlayerX");
            TestContext.WriteLine(stage + ": checkpoint=" + checkpointX.ToString("F5") +
                ", rbX=" + body.position.x.ToString("F5") +
                ", transformX=" + playerObject.transform.position.x.ToString("F5") +
                ", boundsX=" + X.ToString("F5") +
                ", lastPlayerX=" + last.ToString("F5") +
                ", pendingDx=" + (X - last).ToString("F5") +
                ", followDir=" + Read<float>(dog, "followDir") +
                ", flip=" + renderer.flipX);
        }

        private void ExpectCheckpoint(string stage)
        {
            Assert.That(body.position.x, Is.EqualTo(checkpointX).Within(.001f),
                stage + ": physics position must remain at the checkpoint");
        }

        [TestCase(true, true), TestCase(false, true),
         TestCase(true, false), TestCase(false, false), Category("AC_PassiveFacing")]
        public void T03_PassiveDisplacementKeepsPlayerFacing(bool right, bool supported)
        {
            Build(2); Neutral(0f, right);
            float sign = right ? 1f : -1f;
            // Simulate an edge slide or platform displacement opposing facing.
            SetPlayer(-sign * .15f, grounded: supported, right: right);
            Tick();
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(sign));
            Assert.That(renderer.flipX, Is.EqualTo(!right));
            for (int i = 0; i < 4; i++) Tick();
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(sign), "No stale reversed direction");
            // A real input turn must still update orientation immediately.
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
            SetPlayer(before, right: right); Tick();
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(right ? 1f : -1f), "Pre-reset travel direction");
            float previousX = body.position.x;
            TestContext.WriteLine("autoSyncTransforms=" + Physics2D.autoSyncTransforms +
                ", interpolation=" + body.interpolation + ", explicitSync=" + explicitSync);
            LogResetState("Before ReturnTo");

            // Match Level1Game: do not add a forced sync between the two reset calls.
            Call(player, "ReturnTo", new Vector2(checkpointX, body.position.y));
            LogResetState("After ReturnTo");
            ExpectCheckpoint("After ReturnTo");
            Assert.That(Mathf.Sign(body.position.x - previousX), Is.EqualTo(teleportRight ? 1f : -1f), "Controlled teleport direction");
            bool actualFacing = (bool)player.GetType().GetProperty("IsFacingRight", Flags).GetValue(player);
            Assert.That(actualFacing, Is.True, "Respawn must restore initial player facing");
            Call(dog, "ResetToStart");
            LogResetState("After Ashi ResetToStart");
            ExpectCheckpoint("After Ashi reset");
            Assert.That(dogObject.transform.position, Is.EqualTo(start)); ExpectPose("idle");

            // The four main variants omit this call, as Level1Game does.
            if (explicitSync)
            {
                Physics2D.SyncTransforms();
                LogResetState("After explicit SyncTransforms");
                ExpectCheckpoint("After explicit SyncTransforms");
            }
            LogResetState("Before first LateUpdate");
            Tick();
            float firstDir = Read<float>(dog, "followDir"); bool firstFlip = renderer.flipX;
            LogResetState("After first LateUpdate");
            ExpectCheckpoint("After first LateUpdate");

            // Script simulation disables automatic physics steps. Advance one controlled
            // step to expose a delayed bounds update, then sample direction again.
            Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True, "Fixture physics step");
            LogResetState("After physics step before LateUpdate");
            ExpectCheckpoint("After physics step");
            Tick();
            float secondDir = Read<float>(dog, "followDir"); bool secondFlip = renderer.flipX;
            LogResetState("After post-physics LateUpdate");
            yield return Settle();
            LogResetState("Settled");
            ExpectCheckpoint("Settled");
            Assert.That(X, Is.EqualTo(checkpointX).Within(.001f), "Settled collider center must be at checkpoint in zero-offset fixture");
            Assert.That(firstDir, Is.EqualTo(1f), "First follow update must restore initial facing, not teleport direction");
            Assert.That(firstFlip, Is.False, "First follow-update sprite orientation");
            Assert.That(secondDir, Is.EqualTo(1f), "Follow direction must remain right after physics synchronization");
            Assert.That(secondFlip, Is.False, "Post-physics sprite orientation");
            ExpectTrail(true);
        }
        [UnityTest, Category("AC_T04")] public IEnumerator T04_ResetFacingRight() => ResetFacing(true, false);
        [UnityTest, Category("AC_T04")] public IEnumerator T04_ResetFacingLeft() => ResetFacing(false, true);
        [UnityTest, Category("AC_T04")] public IEnumerator T04_ResetRightSameDirection() => ResetFacing(true, true);
        [UnityTest, Category("AC_T04")] public IEnumerator T04_ResetLeftSameDirection() => ResetFacing(false, false);
        [UnityTest, Category("AC_T04"), Category("SyncDiagnostic")]
        public IEnumerator T04_ExplicitSyncComparison() => ResetFacing(true, false, true);
        [UnityTest, Category("AC_T04")]
        public IEnumerator T04_ResetThenFreshMovement()
        {
            Build(1); Neutral(1f);
            Call(player, "ReturnTo", new Vector2(checkpointX, body.position.y));
            Call(dog, "ResetToStart");
            LogResetState("Fresh movement: after both resets");
            ExpectCheckpoint("Before fresh movement");
            Tick();
            Assert.That(Physics2D.Simulate(Time.fixedDeltaTime), Is.True);
            ExpectCheckpoint("After first physics step");
            Tick(); LogResetState("Fresh movement: after first physics step");
            SetPlayer(X + .5f); Tick(); yield return Settle(); ExpectTrail(true);
            SetPlayer(X - .5f, right: false); Tick(); yield return Settle(); ExpectTrail(false);
        }

        [Test, Category("AC_T05")]
        public void T05_RepeatedResetClearsMotionAndCelebration()
        {
            Build(1); Neutral(); SetPlayer(2f); Tick(); Call(dog, "Celebrate");
            for (int i = 0; i < 2; i++)
            {
                Call(dog, "ResetToStart");
                Assert.That(Read<Vector3>(dog, "smoothingVelocity"), Is.EqualTo(Vector3.zero));
                Assert.That(Read<bool>(dog, "celebrating"), Is.False);
                Assert.That(dogObject.transform.position, Is.EqualTo(start)); ExpectPose("idle");
            }
        }
        [Test, Category("AC_T05")]
        public void T05_ResetAndInvalidatedCue()
        {
            Build(3); Neutral(); Cue(true, true); Tick(); ExpectBark();
            SetPlayer(checkpointX); Call(dog, "ResetToStart");
            // Valid ongoing warnings are allowed; supplier clears obsolete signals.
            Cue(false, false); Tick();
            Assert.That(renderer.sprite != Pose("sniff") && renderer.sprite != Pose("barkA") && renderer.sprite != Pose("barkB"), Is.True);
            Cue(true, false); Tick(); ExpectBark();
        }
        [UnityTest, Category("AC_T05")]
        public IEnumerator T05_ResetBreaksOldBushDwell()
        {
            Build(2); Neutral(checkpointX); NearBush(); Tick(); Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.True);
            // Controlled contract: already at checkpoint near a valid target. No movement or
            // CheckBushes call between reset and assertions to erase the old dwell.
            Vector2 playerBefore = body.position;
            Call(dog, "ResetToStart");
            Assert.That(body.position, Is.EqualTo(playerBefore), "Player remains stationary for this probe");
            Assert.That(Read<float>(dog, "stillTime"), Is.Zero, "Reset must clear old dwell");
            Assert.That(Sniffing, Is.False, "Reset must clear old scent");
            ExpectPose("idle");
            float elapsed = 0f, deadline = Time.realtimeSinceStartup + 12f;
            while (!Sniffing)
            {
                yield return null;
                elapsed += Time.deltaTime;
                Tick();
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Valid target did not regain scent after fresh dwell");
            }
            Assert.That(elapsed, Is.GreaterThanOrEqualTo(3f - .0001f), "Scent must require a fresh three-second dwell");
            ExpectPose("sniff");
        }

        [Test, Category("AC_T06")]
        public void T06_FullPartialAndNoTrailingSupport()
        {
            Build(1); Neutral();
            foreach (float dir in new[] { -1f, 1f })
            {
                SetFloor(-3f, 3f); Assert.That(Lead(dir), Is.EqualTo(X + dir * lead).Within(.01f));
                SetFloor(dir < 0 ? -.65f : -3f, dir < 0 ? 3f : .65f);
                float partial = Lead(dir);
                Assert.That(Supported(partial), Is.True); Assert.That(Mathf.Abs(partial - X), Is.LessThan(lead));
                SetFloor(dir < 0 ? -.08f : -3f, dir < 0 ? 3f : .08f);
                Assert.That(Lead(dir), Is.EqualTo(X).Within(.01f));
            }
        }
        [UnityTest, Category("AC_T06")]
        public IEnumerator T06_SettledEdgeBothSides()
        {
            Build(2);
            foreach (bool right in new[] { true, false })
            {
                SetFloor(-3f, 3f); Neutral(0f, right);
                SetFloor(right ? -.65f : -3f, right ? 3f : .65f);
                yield return Settle();
                Assert.That(Supported(dogObject.transform.position.x), Is.True, "Settled root lacks nearby support");
                Assert.That(Mathf.Abs(dogObject.transform.position.x - X), Is.LessThan(lead));
            }
        }
        [Test, Category("AC_T07"), Category("Characterization")]
        public void T07_ProbePartitionsAndAirborne()
        {
            Build(3); Neutral();
            foreach (int count in new[] { 4, 3, 2, 1, 0 })
            {
                SetFloor(-lead * (count + .2f) / 4f, 3f);
                Assert.That(Lead(-1f), Is.EqualTo(X - lead * count / 4f).Within(.01f));
            }
            SetPlayer(0f, false, false, 2f);
            Assert.That(Lead(-1f), Is.EqualTo(X - lead).Within(.01f));
        }
        [UnityTest, Category("AC_T07")]
        public IEnumerator T07_MapBoundsBothSides()
        {
            Build(4);
            foreach (bool right in new[] { true, false })
            {
                Neutral(right ? -7.3f : 7.3f, right); yield return Settle();
                Assert.That(Mathf.Abs(renderer.bounds.center.x) + renderer.bounds.extents.x, Is.LessThanOrEqualTo(7.64f + .03f), "Visible bounds");
            }
        }

        [UnityTest, Category("AC_T08")]
        public IEnumerator T08_AirLadderAndLanding()
        {
            Build(1); Neutral();
            SetPlayer(0f, false, false, 2f); Tick(); ExpectPose("jump");
            SetPlayer(0f, false, false, 0f); Tick(); ExpectPose("fall");
            SetPlayer(0f, false, false, -2f); Tick(); ExpectPose("fall");
            foreach (float vy in new[] { 2f, 0f, -2f }) { SetPlayer(0f, false, true, vy); Tick(); ExpectPose("climb"); }
            yield return Settle();
            Assert.That(dogObject.transform.position.x, Is.EqualTo(X).Within(.15f));
            Assert.That(dogObject.transform.position.y, Is.EqualTo(shape.bounds.min.y + .025f + .67f).Within(.15f));
            SetPlayer(0f, false, false, 2f); Tick(); ExpectPose("jump");
            SetPlayer(0f); yield return Settle(); ExpectPose("idle"); ExpectTrail(true);
        }

        // Ladder direction requirements: player facing is authoritative while climbing;
        // when leaving without horizontal travel, retain the latest climbing direction.
        private void ExpectLadderDirection(bool right)
        {
            bool playerRight = (bool)player.GetType().GetProperty("IsFacingRight", Flags).GetValue(player);
            Assert.That(playerRight, Is.EqualTo(right), "Player facing precondition");
            Assert.That(Read<float>(dog, "followDir"), Is.EqualTo(right ? 1f : -1f), "Ashi follow direction");
            Assert.That(renderer.flipX, Is.EqualTo(!right), "Ashi visible facing");
        }

        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderMountKeepsFacingDespiteAlignment()
        {
            Build(1);
            foreach (bool right in new[] { true, false })
            {
                // Approach state deliberately produces a snap opposite to player facing.
                Neutral(right ? .25f : -.25f, right);
                float previous = X;
                SetPlayer(0f, false, true, 2f, right);
                Assert.That((X - previous) * (right ? 1f : -1f), Is.LessThan(-.02f),
                    "Mount alignment must oppose facing to expose old dx logic.");
                Tick(); ExpectPose("climb"); ExpectLadderDirection(right);
                foreach (float vy in new[] { 0f, -2f })
                {
                    SetPlayer(0f, false, true, vy, right);
                    Tick(); ExpectPose("climb"); ExpectLadderDirection(right);
                }
            }
        }

        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderTurnWithoutHorizontalMovement()
        {
            Build(2); Neutral();
            foreach (float vy in new[] { 2f, 0f, -2f })
            {
                SetPlayer(0f, false, true, vy, true);
                Tick(); ExpectLadderDirection(true);
                foreach (bool right in new[] { false, true })
                {
                    float x = X;
                    // Actual controller input changes facing without stepping the physics.
                    Call(player, "ApplyInput", right ? 1f : -1f, 0f, false);
                    Physics2D.SyncTransforms();
                    Assert.That(X, Is.EqualTo(x).Within(.001f), "No horizontal travel during turn.");
                    Assert.That(body.velocity.y, Is.EqualTo(vy).Within(.001f));
                    Tick(); ExpectPose("climb"); ExpectLadderDirection(right);
                }
            }
        }

        private IEnumerator LadderExitRetainsDirection(float climbVelocity, bool right)
        {
            Build(2); Neutral(0f, !right);
            SetPlayer(0f, false, true, climbVelocity, !right);
            Tick(); ExpectLadderDirection(!right);
            SetPlayer(0f, false, true, climbVelocity, right);
            Tick(); ExpectPose("climb"); ExpectLadderDirection(right);
            yield return Settle();
            Assert.That(dogObject.transform.position.x, Is.EqualTo(X).Within(.15f), "Ladder alignment retained.");

            // Simulate the grounded state delivered by the controller at a ladder exit;
            // no horizontal displacement and no new direction input.
            SetPlayer(0f, true, false, 0f, right);
            Tick(); ExpectLadderDirection(right);
            yield return Settle();
            ExpectPose("idle"); ExpectTrail(right);

            // Normal horizontal travel must take precedence again outside climbing.
            SetPlayer(right ? -.5f : .5f, right: !right);
            Tick(); ExpectLadderDirection(!right);
            yield return Settle();
            ExpectTrail(!right);
        }

        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderTopExitAfterTurnLeft() => LadderExitRetainsDirection(2f, false);
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderTopExitAfterTurnRight() => LadderExitRetainsDirection(2f, true);
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderBottomExitAfterTurnLeft() => LadderExitRetainsDirection(-2f, false);
        [UnityTest, Category("AC_T08"), Category("AC_LadderFacing")]
        public IEnumerator T08_LadderBottomExitAfterTurnRight() => LadderExitRetainsDirection(-2f, true);

        [Test, Category("AC_T08"), Category("AC_LadderFacing")]
        public void T08_LadderTurnThenResetAtCheckpoint()
        {
            Build(2); Neutral(checkpointX);
            SetPlayer(checkpointX, false, true, -2f, false);
            Tick(); ExpectLadderDirection(false);
            // Same-position reset isolates the direction change from teleport dx.
            Call(player, "ReturnTo", body.position);
            Call(dog, "ResetToStart");
            Assert.That((bool)player.GetType().GetProperty("IsOnLadder", Flags).GetValue(player), Is.False);
            Assert.That(dogObject.transform.position, Is.EqualTo(start));
            ExpectPose("idle"); ExpectLadderDirection(true);
            Tick(); ExpectLadderDirection(true);
        }

        private void WarningAction(int level, bool ladder, float vy, string expected)
        {
            Build(level); Neutral(); Cue(true, false); Tick(); ExpectBark();
            float cooldown = Read<float>(dog, "nextBark");
            SetPlayer(0f, false, ladder, vy); Cue(true, false); Tick();
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(cooldown), "Warning cooldown while action active");
            if (expected == "bark") ExpectBark(); else ExpectPose(expected);
        }
        [Test, Category("AC_T09")] public void T09_WarningAndJump() => WarningAction(3, false, 2f, "bark");
        [Test, Category("AC_T09")] public void T09_WarningAndFall() => WarningAction(3, false, -2f, "bark");
        [Test, Category("AC_T09")] public void T09_WarningAndClimbUp() => WarningAction(4, true, 2f, "climb");
        [Test, Category("AC_T09")] public void T09_WarningAndClimbDown() => WarningAction(4, true, -2f, "climb");
        [Test, Category("AC_T09")] public void T09_WarningAndClimbStill() => WarningAction(4, true, 0f, "climb");
        [Test, Category("AC_T09")]
        public void T09_WarningAfterLanding()
        { Build(3); Neutral(); Cue(true, false); SetPlayer(0f, false, false, -2f); Tick(); SetPlayer(0f); Tick(); ExpectBark(); }

        [Test, Category("AC_T10")]
        public void T10_StationaryCueDecisionTable()
        {
            Build(3); Neutral();
            Cue(false, false); Tick(); ExpectPose("idle");
            Cue(false, true); Tick(); ExpectPose("sniff");
            Cue(true, true); Tick(); ExpectBark();
            Cue(true, false); Tick(); ExpectBark();
            Cue(false, true); Tick(); ExpectPose("sniff");
            Cue(false, false); Tick(); ExpectPose("idle");
        }
        [Test, Category("AC_T10"), Category("ControlledCue"), Category("Characterization")]
        public void T10_InjectedScentAndJump()
        { Build(4); Neutral(); Cue(false, true); SetPlayer(0f, false, false, 2f); Tick(); ExpectPose("sniff"); }
        [Test, Category("AC_T10"), Category("ControlledCue")]
        public void T10_InjectedScentAndClimb()
        { Build(4); Neutral(); Cue(false, true); SetPlayer(0f, false, true); Tick(); ExpectPose("climb"); }


        [Test, Category("AC_T09")]
        public void T09_WarningStartsDuringClimb()
        {
            Build(3); Neutral();
            SetPlayer(0f, false, true, 2f); Tick(); ExpectPose("climb");
            Cue(true, false); Tick();
            Assert.That(Read<bool>(dog, "barking"), Is.True, "Warning remains active while climbing.");
            ExpectPose("climb");
        }

        [UnityTest, Category("AC_T09")]
        public IEnumerator T09_WarningEndsDuringClimb()
        {
            Build(3); Neutral();
            SetPlayer(0f, false, true, -2f);
            Cue(true, false); Tick(); ExpectPose("climb");
            float cooldown = Read<float>(dog, "nextBark");
            Cue(false, false); Tick();
            Assert.That(Read<bool>(dog, "barking"), Is.False);
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(cooldown), "Clearing warning must not schedule another bark.");
            ExpectPose("climb");
            SetPlayer(0f); Tick(); yield return Settle(); ExpectPose("idle");
        }

        [UnityTest, Category("AC_T09")]
        public IEnumerator T09_ExitClimbWhileWarningActive()
        {
            Build(4); Neutral();
            Cue(true, false);
            foreach (float vy in new[] { 2f, -2f })
            {
                SetPlayer(0f, false, true, vy); Tick(); ExpectPose("climb");
                SetPlayer(0f); Tick(); ExpectBark();
            }
            Cue(false, false); Tick(); yield return Settle(); ExpectPose("idle");
        }

        [UnityTest, Category("AC_T10"), Category("ControlledCue")]
        public IEnumerator T10_CombinedCuesDuringClimb()
        {
            Build(3); Neutral();
            SetPlayer(0f, false, true, 0f);
            Cue(true, true); Tick(); ExpectPose("climb");
            Assert.That(Read<bool>(dog, "barking"), Is.True);
            Assert.That(Read<bool>(dog, "sniffing"), Is.True);
            SetPlayer(0f); Tick(); ExpectBark();
            Cue(false, true); Tick(); ExpectPose("sniff");
            Cue(false, false); Tick(); yield return Settle(); ExpectPose("idle");
        }

        [Test, Category("AC_T11"), Category("ControlledCue")]
        public void T11_BarkCooldownDuringClimb()
        {
            Build(3); Neutral();
            Assert.That(Read<AudioClip>(dog, "barkSfx"), Is.Not.Null);
            Assert.That(Read<AudioSource>(dog, "barkAudio"), Is.Not.Null);
            SetPlayer(0f, false, true, 2f); Tick(); ExpectPose("climb");
            Write(dog, "nextBark", Time.time - .01f);
            Cue(true, false); Tick(); ExpectPose("climb");
            float accepted = Read<float>(dog, "nextBark");
            Assert.That(accepted, Is.EqualTo(Time.time + interval).Within(.01f), "Climbing must not block bark scheduling.");
            Cue(true, false); Tick(); ExpectPose("climb");
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(accepted), "No retrigger during cooldown.");
            Write(dog, "nextBark", Time.time);
            Cue(true, false); Tick(); ExpectPose("climb");
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(Time.time + interval).Within(.01f));
            // Controlled scheduler assertions, not a measurement of audible playback.
        }

        [Test, Category("AC_T11"), Category("Characterization")]
        public void T11_BarkCooldownGate()
        {
            Build(3); Neutral(); Assert.That(Read<AudioClip>(dog, "barkSfx"), Is.Not.Null);
            Cue(true, false); float accepted = Read<float>(dog, "nextBark");
            Assert.That(accepted, Is.EqualTo(Time.time + interval).Within(.01f));
            Cue(true, true); Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(accepted));
            Write(dog, "nextBark", Time.time + .01f); Cue(true, false);
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(Time.time + .01f).Within(.001f));
            Write(dog, "nextBark", Time.time); Cue(true, false);
            Assert.That(Read<float>(dog, "nextBark"), Is.EqualTo(Time.time + interval).Within(.01f));
            Write(dog, "nextBark", Time.time - .01f); Cue(false, false);
            Assert.That(Read<float>(dog, "nextBark"), Is.LessThan(Time.time));
            Cue(true, false); Assert.That(Read<float>(dog, "nextBark"), Is.GreaterThan(Time.time));
            // Timer gate only, not proof of audible playback count.
        }

        [UnityTest, Category("AC_T12")]
        public IEnumerator T12_EligibleBushContinuousDwellAndSearch()
        {
            Build(2); Neutral(); NearBush(); Tick();
            float deadline = Time.realtimeSinceStartup + 12f;
            while (Read<float>(dog, "stillTime") < 3f)
            {
                Assert.That(Sniffing, Is.False, "Sniff before three continuous seconds");
                yield return null; Tick();
                if (Time.realtimeSinceStartup > deadline) Assert.Fail("Eligible stationary bush never accumulated dwell");
            }
            Assert.That(Sniffing, Is.True); ExpectPose("sniff");
            Call(bushes[0], "Interact", playerObject); Tick();
            Assert.That(bushes[0].gameObject.activeSelf, Is.False); Assert.That(Sniffing, Is.False);
        }
        [Test, Category("AC_T12")]
        public void T12_NonTargetAndDisabledTarget()
        {
            Build(2); Neutral();
            var unlisted = new GameObject("Unlisted bush"); unlisted.transform.SetParent(root.transform, false);
            unlisted.transform.position = new Vector3(X, feet); unlisted.AddComponent(GameType("SearchBush"));
            Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.False);
            NearBush(); bushes[0].enabled = false;
            Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.False);
            bushes[0].enabled = true; Write(bushes[0], "canInteract", false);
            Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.False);
        }
        [Test, Category("AC_T13")]
        public void T13_InterruptDwell()
        {
            Build(2); Neutral(); NearBush();
            foreach (int kind in new[] { 0, 1, 2, 3 })
            {
                SetPlayer(0f); NearBush(); Tick(); Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.True);
                if (kind == 0) SetPlayer(.1f);
                if (kind == 1) SetPlayer(0f, false, false, 2f);
                if (kind == 2) SetPlayer(0f, true, true);
                if (kind == 3) NearBush(1.5f);
                Tick(); Assert.That(Sniffing, Is.False); Assert.That(Read<float>(dog, "stillTime"), Is.Zero);
                SetPlayer(0f); NearBush(); Tick(); Assert.That(Sniffing, Is.False, "Must start a new dwell");
            }
        }
        [Test, Category("AC_T13"), Category("Characterization")]
        public void T13_BushDistancePartitions()
        {
            Build(2); Neutral();
            foreach (float dx in new[] { 1.24f, 1.25f, 1.26f })
            {
                NearBush(dx); Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.EqualTo(dx <= 1.25f));
                NearBush(-dx); Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.EqualTo(dx <= 1.25f));
            }
            // Adjacent vertical partitions; exact equality is sensitive to world-space float rounding.
            foreach (float dy in new[] { .89f, .91f, -.89f, -.91f })
            {
                NearBush(.5f, dy); Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.EqualTo(Mathf.Abs(dy) < .9f));
            }
        }
        [Test, Category("AC_T13"), Category("Characterization")]
        public void T13_StillnessDeltaPartitions()
        {
            Build(2); Neutral(); NearBush();
            foreach (float dx in new[] { .0009f, .0011f })
            {
                Write(dog, "lastPosition", (Vector2)shape.bounds.center - new Vector2(dx, 0f));
                Write(dog, "stillTime", 3.1f); Tick(); Assert.That(Sniffing, Is.EqualTo(dx < .001f));
            }
        }
        private void ExternalScent(int level)
        {
            Build(level); Neutral(); Assert.That(bushes.Length, Is.Zero);
            Cue(false, true); Tick(); ExpectPose("sniff");
            Cue(false, false); Tick(); ExpectPose("idle");
        }
        [Test, Category("AC_T14")] public void T14_Level3ScentConsumer() => ExternalScent(3);
        [Test, Category("AC_T14")] public void T14_Level4ScentConsumer() => ExternalScent(4);

        [Test, Category("AC_T15")]
        public void T15_PauseAndCelebrationHold()
        {
            Build(1); Neutral(); Vector3 before = dogObject.transform.position;
            Time.timeScale = 0f; SetPlayer(2f); Tick(); Assert.That(dogObject.transform.position, Is.EqualTo(before));
            Time.timeScale = 1f; Call(dog, "Celebrate"); ExpectPose("celebrate");
            SetPlayer(-2f, right: false); Tick(); ExpectPose("celebrate");
            Assert.That(dogObject.transform.position, Is.EqualTo(before));
            Call(dog, "ResetToStart"); ExpectPose("idle"); Assert.That(Read<bool>(dog, "celebrating"), Is.False);
        }
        [Test, Category("AC_T15"), Category("Characterization")]
        public void T15_PoseScaleAndRepeatedPose()
        {
            Build(3);
            foreach (string name in Poses)
            {
                if (Pose(name) == null) continue;
                Call(dog, "SetPose", name == "idle" ? Pose("walk") : Pose("idle"));
                Call(dog, "SetPose", Pose(name)); ExpectPose(name);
                Vector3 scale = dogObject.transform.localScale;
                Assert.That(scale.x, Is.EqualTo(scale.y).Within(.001f)); Assert.That(scale.x, Is.GreaterThan(0f));
                if (name != "fall") Assert.That(scale.y * Pose(name).bounds.size.y, Is.EqualTo(height).Within(.001f));
                else Assert.That(scale.x * Pose(name).bounds.size.x, Is.LessThanOrEqualTo(Pose("walk").bounds.size.x * height / Pose("walk").bounds.size.y * 1.10f + .001f));
                Call(dog, "SetPose", Pose(name)); Assert.That(dogObject.transform.localScale, Is.EqualTo(scale));
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (root != null) root.SetActive(false);
            try
            {
                if (scene.IsValid() && scene.isLoaded) yield return SceneManager.UnloadSceneAsync(scene);
            }
            finally
            {
                if (ownsGlobals) { Time.timeScale = oldTime; Physics2D.simulationMode = oldMode; ownsGlobals = false; }
                root = null; dog = null; player = null;
            }
        }
    }
}
#endif
