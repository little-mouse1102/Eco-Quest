#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    public sealed class TidalCavernTests
    {
        private const BindingFlags Flags =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags StaticFlags =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        private const float Dry = -3.58f;
        private const float Flood = -1.55f;
        private const float StepSize = .125f;
        private const float Tol = .001f;
        private const string SceneDir = "Assets/_EcoQuest/Scenes/";
        private const string DataDir = "Assets/_EcoQuest/Data/";
        private static readonly string[] Levels = { "Level3_TidalCavern", "Level4_Stoneworks" };
        private Type tideType;
        private Type gameType;
        private Type playerType;
        private Type dogType;
        private Type bagType;
        private Type interactorType;
        private Type rockType;
        private Type configType;
        private GameObject root;
        private GameObject playerObject;
        private GameObject dogObject;
        private MonoBehaviour tide;
        private MonoBehaviour game;
        private MonoBehaviour player;
        private MonoBehaviour dog;
        private MonoBehaviour bag;
        private MonoBehaviour interactor;
        private Rigidbody2D body;
        private BoxCollider2D shape;
        private Transform water;
        private MonoBehaviour[] rocks;
        private GameObject[] hidden;
        private Object config;
        private Vector2 checkpoint;
        private Vector3 dogStart;
        private Vector3 waterStart;
        private SimulationMode2D oldMode;
        private float oldTime;
        private bool ownsState;
        private Type codexType;
        private string[] oldSeen;
        private string[] oldNotified;
        private bool oldLoaded;
        private string oldAccount;
        private bool oldHasAttempt;
        private string oldAttemptSeen;
        private string oldAttemptNotified;
        private string oldAttemptAccount;
        private int[] oldTutorialFlags;
        private string oldTutorialUser;
        private bool oldHasTutorialAttempt;
        private bool codexStateSaved;

        private static Type GameType(string name)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }

        private static FieldInfo Field(object o, string name)
        {
            for (Type t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(name, Flags | BindingFlags.DeclaredOnly);
                if (f != null)
                    return f;
            }
            Assert.Fail("Missing field " + name);
            return null;
        }

        private static T Read<T>(object o, string n) => (T)Field(o, n).GetValue(o);

        private static void Write(object o, string n, object v) => Field(o, n).SetValue(o, v);

        private static object Call(object o, string n, params object[] args)
        {
            var m = o.GetType().GetMethod(n, Flags);
            Assert.That(m, Is.Not.Null, n);
            return m.Invoke(o, args);
        }

        private static T Prop<T>(object o, string n) =>
            (T)o.GetType().GetProperty(n, Flags).GetValue(o);

        private static string[] Docs(int level) =>
            Regex.Split(
                File.ReadAllText(SceneDir + Levels[level - 3] + ".unity"),
                @"(?=^--- !u!)",
                RegexOptions.Multiline
            );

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

        private static string Ref(string value)
        {
            var m = Regex.Match(value, @"fileID: (-?\d+)");
            Assert.That(m.Success, Is.True, value);
            return m.Groups[1].Value;
        }

        private static string Doc(string[] docs, string id) =>
            docs.Single(d => Regex.IsMatch(d, @"^--- !u!\d+ &" + id + @"(?:\s|$)"));

        private static string Comp(string[] docs, string owner, int type) =>
            docs.Single(d =>
                d.StartsWith("--- !u!" + type + " ")
                && Regex.IsMatch(
                    d,
                    @"^  m_GameObject: \{fileID: " + owner + @"\}",
                    RegexOptions.Multiline
                )
            );

        private static string Script(string[] docs, string path)
        {
            string guid = AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/" + path);
            Assert.That(guid, Is.Not.Empty, path);
            return docs.Single(d =>
                Regex.IsMatch(d, @"^  m_Script: .*guid: " + guid + @"\b", RegexOptions.Multiline)
            );
        }

        private static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        private static Vector3 XYZ(string value)
        {
            var m = Regex.Match(value, @"x: ([-.\d]+), y: ([-.\d]+)(?:, z: ([-.\d]+))?");
            Assert.That(m.Success, Is.True, value);
            return new Vector3(
                Num(m.Groups[1].Value),
                Num(m.Groups[2].Value),
                m.Groups[3].Success ? Num(m.Groups[3].Value) : 0
            );
        }

        private static T Asset<T>(string value)
            where T : Object
        {
            var m = Regex.Match(value, @"guid: (\w+)");
            Assert.That(m.Success, Is.True, value);
            string path = AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);
            long id = long.Parse(Ref(value));
            var asset = AssetDatabase
                .LoadAllAssetsAtPath(path)
                .OfType<T>()
                .FirstOrDefault(a =>
                    AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a, out string _, out long local)
                    && local == id
                );
            Assert.That(asset, Is.Not.Null, path);
            return asset;
        }

        private static void Near(Vector2 a, Vector2 b, string msg) =>
            Assert.That(Vector2.Distance(a, b), Is.LessThanOrEqualTo(Tol), msg);

        private static void Near(float a, float b, string msg) =>
            Assert.That(a, Is.EqualTo(b).Within(Tol), msg);

        [SetUp]
        public void SetUp()
        {
            tideType = GameType("TidalCavern");
            gameType = GameType("Level1Game");
            playerType = GameType("PlayerController");
            dogType = GameType("AshiCompanion");
            bagType = GameType("Inventory");
            interactorType = GameType("PlayerInteractor");
            rockType = GameType("SearchBush");
            configType = GameType("LevelConfig");
            codexType = GameType("TrashCodex");
            foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (
                    (m.GetType() == gameType || m.GetType() == tideType || m.GetType() == bagType)
                    && m.gameObject.scene.IsValid()
                    && m.gameObject.scene.isLoaded
                )
                    Assert.Inconclusive("Run TidalCavernTests from an empty scene: " + m.name);
            oldMode = Physics2D.simulationMode;
            oldTime = Time.timeScale;
            oldSeen = (
                (HashSet<string>)codexType.GetField("seen", StaticFlags).GetValue(null)
            ).ToArray();
            oldNotified = (
                (HashSet<string>)codexType.GetField("notified", StaticFlags).GetValue(null)
            ).ToArray();
            oldLoaded = (bool)codexType.GetField("loaded", StaticFlags).GetValue(null);
            oldAccount = (string)codexType.GetField("account", StaticFlags).GetValue(null);
            oldHasAttempt = (bool)codexType.GetField("hasAttempt", StaticFlags).GetValue(null);
            oldAttemptSeen = (string)codexType.GetField("attemptSeen", StaticFlags).GetValue(null);
            oldAttemptNotified = (string)
                codexType.GetField("attemptNotified", StaticFlags).GetValue(null);
            oldAttemptAccount = (string)
                codexType.GetField("attemptAccount", StaticFlags).GetValue(null);
            oldTutorialFlags = (int[])
                gameType.GetField("attemptTutorialFlags", StaticFlags).GetValue(null);
            oldTutorialUser = (string)
                gameType.GetField("attemptTutorialUser", StaticFlags).GetValue(null);
            oldHasTutorialAttempt = (bool)
                gameType.GetField("hasTutorialAttempt", StaticFlags).GetValue(null);
            codexStateSaved = true;
            ownsState = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            Time.timeScale = 1;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (root != null)
                    Object.DestroyImmediate(root);
            }
            finally
            {
                if (ownsState)
                {
                    Physics2D.simulationMode = oldMode;
                    Time.timeScale = oldTime;
                    ownsState = false;
                }
                if (codexStateSaved)
                {
                    RestoreCodexAndTutorialState();
                    codexStateSaved = false;
                }
            }
        }

        private void RestoreCodexAndTutorialState()
        {
            var seen = (HashSet<string>)codexType.GetField("seen", StaticFlags).GetValue(null);
            seen.Clear();
            seen.UnionWith(oldSeen);
            var notified =
                (HashSet<string>)codexType.GetField("notified", StaticFlags).GetValue(null);
            notified.Clear();
            notified.UnionWith(oldNotified);
            codexType.GetField("loaded", StaticFlags).SetValue(null, oldLoaded);
            codexType.GetField("account", StaticFlags).SetValue(null, oldAccount);
            codexType.GetField("hasAttempt", StaticFlags).SetValue(null, oldHasAttempt);
            codexType.GetField("attemptSeen", StaticFlags).SetValue(null, oldAttemptSeen);
            codexType.GetField("attemptNotified", StaticFlags).SetValue(null, oldAttemptNotified);
            codexType.GetField("attemptAccount", StaticFlags).SetValue(null, oldAttemptAccount);
            gameType.GetField("attemptTutorialFlags", StaticFlags).SetValue(null, oldTutorialFlags);
            gameType.GetField("attemptTutorialUser", StaticFlags).SetValue(null, oldTutorialUser);
            gameType
                .GetField("hasTutorialAttempt", StaticFlags)
                .SetValue(null, oldHasTutorialAttempt);
        }

        private GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        private void Build(int level = 3, bool audio = false)
        {
            var docs = Docs(level);
            var td = Script(docs, "Level3/TidalCavern.cs");
            var gd = Doc(docs, Ref(Val(td, "level")));
            var pd = Doc(docs, Ref(Val(gd, "Player")));
            var dd = Doc(docs, Ref(Val(gd, "ashi")));
            string po = Ref(Val(pd, "m_GameObject"));
            string ao = Ref(Val(dd, "m_GameObject"));
            var pt = Comp(docs, po, 4);
            var at = Comp(docs, ao, 4);
            var pc = Comp(docs, po, 61);
            var wt = Doc(docs, Ref(Val(td, "water")));
            Assert.That(Val(gd, "hasWater"), Is.EqualTo("0"));
            Assert.That(Val(dd, "scentBushes"), Is.EqualTo("[]"));
            Assert.That(Val(wt, "m_Father"), Is.EqualTo("{fileID: 0}"));
            foreach (var parentRef in new[] { Val(pt, "m_Father"), Val(at, "m_Father") }.Distinct())
            {
                if (Ref(parentRef) == "0")
                    continue;
                var parent = Doc(docs, Ref(parentRef));
                Assert.That(XYZ(Val(parent, "m_LocalPosition")), Is.EqualTo(Vector3.zero));
                Assert.That(XYZ(Val(parent, "m_LocalScale")), Is.EqualTo(Vector3.one));
                Assert.That(Val(parent, "m_LocalRotation"), Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
                Assert.That(Val(parent, "m_Father"), Is.EqualTo("{fileID: 0}"));
            }
            Near(Num(Val(td, "dryHeight")), Dry, "scene dry height");
            Near(Num(Val(td, "floodHeight")), Flood, "scene flood height");
            Near(Num(Val(td, "tideLoopVolume")), .35f, "scene tide volume");
            checkpoint = XYZ(Val(pt, "m_LocalPosition"));
            dogStart = XYZ(Val(at, "m_LocalPosition"));
            waterStart = XYZ(Val(wt, "m_LocalPosition"));
            config = AssetDatabase.LoadAssetAtPath(
                DataDir + Levels[level - 3] + ".asset",
                configType
            );
            Assert.That(config, Is.Not.Null);
            root = new GameObject("TidalCavern controlled fixture");
            root.SetActive(false);
            playerObject = Child("Player proxy");
            playerObject.transform.position = checkpoint;
            playerObject.transform.localScale = XYZ(Val(pt, "m_LocalScale"));
            body = playerObject.AddComponent<Rigidbody2D>();
            body.mass = Num(Val(Comp(docs, po, 50), "m_Mass"));
            shape = playerObject.AddComponent<BoxCollider2D>();
            shape.size = XYZ(Val(pc, "m_Size"));
            shape.offset = XYZ(Val(pc, "m_Offset"));
            var foot = new GameObject("GroundCheck");
            foot.transform.SetParent(playerObject.transform, false);
            foot.transform.localPosition = Vector3.down * shape.size.y / 2;
            player = (MonoBehaviour)playerObject.AddComponent(playerType);
            Write(player, "groundCheck", foot.transform);
            Write(player, "gravityScale", Num(Val(pd, "gravityScale")));
            player.enabled = false;
            bag = (MonoBehaviour)playerObject.AddComponent(bagType);
            interactor = (MonoBehaviour)playerObject.AddComponent(interactorType);
            interactor.enabled = false;
            Write(bag, "capacity", 4);
            dogObject = Child("Ashi");
            dogObject.transform.position = dogStart;
            dogObject.AddComponent<SpriteRenderer>();
            dog = (MonoBehaviour)dogObject.AddComponent(dogType);
            dog.enabled = false;
            Write(dog, "player", player);
            Write(dog, "idle", Asset<Sprite>(Val(dd, "idle")));
            game = (MonoBehaviour)Child("Level manager").AddComponent(gameType);
            game.enabled = false;
            Write(game, "Player", player);
            Write(game, "ashi", dog);
            Write(game, "config", config);
            Write(game, "showUnlockCards", false);
            var camera = Child("Fixture camera").AddComponent<Camera>();
            camera.enabled = false;
            Write(game, "levelCamera", camera);
            water = Child("Water").transform;
            water.localPosition = waterStart;
            var refs = Regex.Match(
                td,
                @"(?m)^  hiddenRocks:[ \t]*\r?\n((?:  - \{fileID: \d+\}\r?\n)+)"
            );
            Assert.That(refs.Success, Is.True, "hiddenRocks references");
            var ids = Regex.Matches(refs.Groups[1].Value, @"fileID: (\d+)");
            Assert.That(ids.Count, Is.EqualTo(2));
            rocks = new MonoBehaviour[ids.Count];
            hidden = new GameObject[ids.Count];
            string rockGuid = AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Level2/SearchBush.cs"
            );
            for (int i = 0; i < ids.Count; i++)
            {
                var rt = Doc(docs, ids[i].Groups[1].Value);
                string owner = Ref(Val(rt, "m_GameObject"));
                var parent = Doc(docs, Ref(Val(rt, "m_Father")));
                Assert.That(XYZ(Val(parent, "m_LocalPosition")), Is.EqualTo(Vector3.zero));
                Assert.That(XYZ(Val(parent, "m_LocalScale")), Is.EqualTo(Vector3.one));
                Assert.That(Val(parent, "m_LocalRotation"), Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
                var rd = docs.Single(d =>
                    Regex.IsMatch(
                        d,
                        @"^  m_GameObject: \{fileID: " + owner + @"\}",
                        RegexOptions.Multiline
                    ) && d.Contains("guid: " + rockGuid)
                );
                Assert.That(Val(Doc(docs, owner), "m_IsActive"), Is.EqualTo("1"));
                Assert.That(Val(rd, "canInteract"), Is.EqualTo("1"));
                Assert.That(
                    Val(Doc(docs, Ref(Val(rd, "hiddenTrash"))), "m_IsActive"),
                    Is.EqualTo("0")
                );
                var go = Child("Search marker " + i);
                go.transform.position = XYZ(Val(rt, "m_LocalPosition"));
                rocks[i] = (MonoBehaviour)go.AddComponent(rockType);
                hidden[i] = Child("Hidden trash " + i);
                hidden[i].SetActive(false);
                Write(rocks[i], "hiddenTrash", hidden[i]);
                Write(rocks[i], "canInteract", true);
            }
            tide = (MonoBehaviour)Child("TidalCavern").AddComponent(tideType);
            tide.enabled = false;
            Write(tide, "level", game);
            Write(tide, "water", water);
            Write(tide, "hiddenRocks", rocks.Select(r => r.transform).ToArray());
            Write(tide, "dryHeight", Num(Val(td, "dryHeight")));
            Write(tide, "floodHeight", Num(Val(td, "floodHeight")));
            Write(tide, "tideLoopVolume", Num(Val(td, "tideLoopVolume")));
            if (audio)
                Write(tide, "tideLoop", Asset<AudioClip>(Val(td, "tideLoop")));
            if (audio && !Object.FindObjectsOfType<AudioListener>().Any(a => a.isActiveAndEnabled))
                Child("Audio listener").AddComponent<AudioListener>();
            root.SetActive(true);
            Physics2D.SyncTransforms();
            Call(game, "UpdateControls");
            Call(tide, "Start");
            if (audio)
                Read<AudioSource>(tide, "tideAudio").mute = true;
            Assert.That(Read<Rigidbody2D>(tide, "playerBody"), Is.SameAs(body));
            Assert.That(Read<Collider2D>(tide, "playerShape"), Is.SameAs(shape));
            Near(Read<Vector2>(tide, "lastPosition"), checkpoint, "initial lastPosition");
            Near(Read<Vector2>(game, "checkpoint"), checkpoint, "actual checkpoint");
            Assert.That(Read<Vector3>(tide, "waterStart"), Is.EqualTo(waterStart));
            Assert.That(Read<Vector3>(dog, "startingPosition"), Is.EqualTo(dogStart));
            WaitState(false);
            Near(Elapsed, 0, "initial elapsed");
            Near(Dwell, 0, "initial dwell");
        }

        private float Elapsed => Read<float>(tide, "elapsed");
        private float Dwell => Read<float>(tide, "stillTime");
        private bool Warning => Read<bool>(dog, "barking");
        private bool Scent => Read<bool>(dog, "sniffing");
        private float Feet => shape.bounds.min.y;
        private float Surface => Dry + water.localPosition.y - waterStart.y;

        private void Advance(float dt = StepSize) => Call(tide, "Advance", dt);

        private void To(float time)
        {
            Assert.That(time, Is.GreaterThanOrEqualTo(Elapsed));
            int limit = 10000;
            while (Elapsed < time && limit-- > 0)
            {
                float old = Elapsed;
                Advance(Mathf.Min(StepSize, time - old));
                Assert.That(Elapsed, Is.GreaterThan(old), "time must advance");
            }
            Near(Elapsed, time, "target elapsed");
        }

        private void Place(float x, float feet, bool grounded = true, Vector2? velocity = null)
        {
            Physics2D.SyncTransforms();
            Vector2 p = body.position + new Vector2(x - shape.bounds.center.x, feet - Feet);
            body.position = p;
            playerObject.transform.position = p;
            body.velocity = velocity ?? Vector2.zero;
            Write(player, "isGrounded", grounded);
            Physics2D.SyncTransforms();
            Near(shape.bounds.center.x, x, "fixture player x");
            Near(Feet, feet, "fixture feet");
        }

        private void DogY(float y) => dogObject.transform.position = new Vector3(0, y, dogStart.z);

        private void Safe()
        {
            Place(0, 1);
            DogY(1);
        }

        private void WaitState(bool waiting, bool otherGate = false)
        {
            Assert.That(Read<bool>(tide, "waiting"), Is.EqualTo(waiting), "tide waiting state");
            Assert.That(
                Read<bool>(game, "waitingForTide"),
                Is.EqualTo(waiting),
                "manager waiting state"
            );
            Assert.That(player.enabled, Is.EqualTo(!waiting && !otherGate), "player controls");
            Assert.That(
                interactor.enabled,
                Is.EqualTo(!waiting && !otherGate),
                "interactor controls"
            );
        }

        private void Respawned()
        {
            Near(body.position, checkpoint, "player reset");
            Near(dogObject.transform.position, dogStart, "Ashi reset");
            Near(body.velocity, Vector2.zero, "player velocity reset");
            Assert.That(Prop<bool>(player, "IsFacingRight"), Is.True);
        }

        private void ExpectSurface(float t, float surface)
        {
            To(t);
            Near(Surface, surface, "surface at " + t);
            Near(water.localPosition.x, waterStart.x, "water x");
            Near(water.localPosition.z, waterStart.z, "water z");
            WaitState(false);
        }

        // Covers: actual configuration and initialization.
        [TestCase(3), TestCase(4), Category("TC_T01")]
        public void TC_T01_ActualConfigurationAndInitialization(int level)
        {
            Build(level, true);
            var source = Read<AudioSource>(tide, "tideAudio");
            Assert.That(source, Is.Not.Null);
            Assert.That(source.clip, Is.SameAs(Read<AudioClip>(tide, "tideLoop")));
            Assert.That(source.loop, Is.True);
            Assert.That(source.playOnAwake, Is.False);
            Near(source.volume, 0, "initial tide volume");
            Near(Surface, Dry, "initial dry height");
            Assert.That(Warning, Is.False);
            Assert.That(Scent, Is.False);
        }

        // Covers: cycle curve and repeated phases.
        [TestCase(3), TestCase(4), Category("TC_T02")]
        public void TC_T02_CycleCurveAndRepeatedPhases(int level)
        {
            Build(level);
            Safe();
            ExpectSurface(24.875f, Dry);
            ExpectSurface(29.875f, Dry);
            ExpectSurface(30, Dry);
            ExpectSurface(30.125f, Dry + (Flood - Dry) / 32);
            ExpectSurface(32, (Dry + Flood) / 2);
            ExpectSurface(33.875f, Flood - (Flood - Dry) / 32);
            ExpectSurface(34, Flood);
            ExpectSurface(34.125f, Flood);
            ExpectSurface(37.875f, Flood);
            ExpectSurface(38, Flood);
            ExpectSurface(38.125f, Flood - (Flood - Dry) / 32);
            ExpectSurface(40, (Dry + Flood) / 2);
            ExpectSurface(41.875f, Dry + (Flood - Dry) / 32);
            ExpectSurface(42, Dry);
            ExpectSurface(42.125f, Dry);
            ExpectSurface(59.875f, Dry);
            ExpectSurface(60, Dry);
            ExpectSurface(62, (Dry + Flood) / 2);
            ExpectSurface(64, Flood);
            ExpectSurface(68, Flood);
            ExpectSurface(70, (Dry + Flood) / 2);
            ExpectSurface(72, Dry);
            ExpectSurface(90, Dry);
            ExpectSurface(94, Flood);
            ExpectSurface(102, Dry);
        }

        // Covers: submersion decision table.
        [
            TestCase(false, false, false),
            TestCase(false, true, false),
            TestCase(false, false, true),
            TestCase(false, true, true),
            TestCase(true, false, false),
            TestCase(true, true, false),
            TestCase(true, false, true),
            TestCase(true, true, true),
            Category("TC_T03")
        ]
        public void TC_T03_SubmersionDecisionTable(bool active, bool playerWet, bool dogWet)
        {
            Build();
            Safe();
            To(active ? 35 : 20);
            float surface = active ? Flood : Dry;
            Place(0, surface + (playerWet ? -.2f : .2f), true, new Vector2(1, -1));
            DogY(surface + (dogWet ? -.2f : .2f));
            Vector2 p = body.position;
            Vector3 a = dogObject.transform.position;
            Advance();
            bool expected = active && (playerWet || dogWet);
            WaitState(expected);
            if (expected)
                Respawned();
            else
            {
                Near(body.position, p, "no false player reset");
                Near(dogObject.transform.position, a, "no false Ashi reset");
            }
        }

        // Covers: wait until end and repeat.
        [TestCase(3), TestCase(4), Category("TC_T05")]
        public void TC_T05_WaitUntilEndAndRepeat(int level)
        {
            Build(level);
            Safe();
            To(35);
            Place(0, Flood - .2f);
            Advance();
            WaitState(true);
            Respawned();
            Place(1, Flood - .2f);
            DogY(Flood - .3f);
            Vector2 p = body.position;
            Vector3 a = dogObject.transform.position;
            To(37);
            WaitState(true);
            Near(body.position, p, "no repeated player reset");
            Near(dogObject.transform.position, a, "no repeated dog reset");
            To(40);
            WaitState(true);
            Near(body.position, p, "no early release while falling");
            To(41.875f);
            WaitState(true);
            Near(dogObject.transform.position, a, "no duplicate reset");
            To(42);
            WaitState(false);
            Near(body.position, p, "release must not reset player");
            Near(dogObject.transform.position, a, "release must not reset Ashi");
            Safe();
            To(65);
            DogY(Flood - .2f);
            Advance();
            WaitState(true);
            Respawned();
            To(72);
            WaitState(false);
        }

        // Covers: wait release respects other control gate.
        [
            TestCase("paused"),
            TestCase("guideOpen"),
            TestCase("complete"),
            TestCase("lesson"),
            Category("TC_T06")
        ]
        public void TC_T06_WaitReleaseRespectsOtherControlGate(string gate)
        {
            Build();
            Safe();
            To(35);
            DogY(Flood - .2f);
            Advance();
            WaitState(true);
            if (gate == "lesson")
                Write(game, "lesson", Enum.Parse(Field(game, "lesson").FieldType, "Pause"));
            else
                Write(game, gate, true);
            Call(game, "UpdateControls");
            To(42);
            WaitState(false, true);
            if (gate == "lesson")
                Write(game, "lesson", Enum.Parse(Field(game, "lesson").FieldType, "None"));
            else
                Write(game, gate, false);
            Call(game, "UpdateControls");
            WaitState(false);
        }

        // Covers: respawn preserves bag and sorting progress.
        [TestCase(3), TestCase(4), Category("TC_T07")]
        public void TC_T07_RespawnPreservesBagAndSortingProgress(int level)
        {
            Build(level);
            var items = Read<IEnumerable>(config, "placedTrash")
                .Cast<Object>()
                .Distinct()
                .ToArray();
            Assert.That(items.Length, Is.GreaterThanOrEqualTo(3));
            IList list = Read<IList>(bag, "items");
            list.Add(items[1]);
            list.Add(items[2]);
            object sorted = Read<object>(game, "sorted");
            Call(sorted, "Add", items[0]);
            Call(game, "Select", 1);
            Action preserve = () =>
            {
                Assert.That(
                    Prop<IEnumerable>(bag, "Items").Cast<Object>().ToArray(),
                    Is.EqualTo(new[] { items[1], items[2] })
                );
                Assert.That(
                    Read<IEnumerable>(game, "sorted").Cast<Object>().ToArray(),
                    Is.EquivalentTo(new[] { items[0] })
                );
                Assert.That(Prop<int>(game, "SortedCount"), Is.EqualTo(1));
                Assert.That(
                    Read<Object>(game, "selected"),
                    Is.SameAs(items[2]),
                    "current selection characterization"
                );
            };
            Safe();
            To(35);
            DogY(Flood - .2f);
            Advance();
            WaitState(true);
            Respawned();
            preserve();
            To(41.875f);
            preserve();
            To(42);
            WaitState(false);
            preserve();
        }

        // Covers: warning windows.
        [Test, Category("TC_T08")]
        public void TC_T08_WarningWindows()
        {
            Build();
            Safe();
            foreach (
                float time in new[]
                {
                    24.875f,
                    25f,
                    29.875f,
                    30f,
                    41.875f,
                    42f,
                    54.875f,
                    55f,
                    59.875f,
                    60f,
                    85f,
                    90f,
                }
            )
            {
                To(time);
                Assert.That(
                    Warning,
                    Is.EqualTo(
                        time == 25 || time == 29.875f || time == 55 || time == 59.875f || time == 85
                    ),
                    "warning at " + time
                );
            }
        }

        private void PrimeScent(int index = 0)
        {
            Safe();
            for (int i = 0; i < rocks.Length; i++)
                rocks[i].gameObject.SetActive(i == index);
            rocks[index].transform.position = new Vector3(shape.bounds.center.x, Feet, 0);
            body.velocity = Vector2.right;
            Advance();
            body.velocity = Vector2.zero;
            Near(Dwell, 0, "scent precondition");
            Assert.That(Scent, Is.False);
        }

        private void DwellFor(float duration)
        {
            float target = Elapsed + duration;
            To(target);
        }

        // Covers: continuous dwell and real search.
        [TestCase(3, 0), TestCase(3, 1), TestCase(4, 0), TestCase(4, 1), Category("TC_T09")]
        public void TC_T09_ContinuousDwellAndRealSearch(int level, int index)
        {
            Build(level);
            PrimeScent(index);
            DwellFor(2.875f);
            Near(Dwell, 2.875f, "before 3s");
            Assert.That(Scent, Is.False);
            Advance();
            Near(Dwell, 3, "at 3s");
            Assert.That(Scent, Is.True);
            Advance();
            Assert.That(Scent, Is.True);
            Call(rocks[index], "Interact", playerObject);
            Assert.That(hidden[index].activeSelf, Is.True);
            Assert.That(rocks[index].gameObject.activeSelf, Is.False);
            Advance();
            Near(Dwell, 0, "searched marker clears");
            Assert.That(Scent, Is.False);
            DwellFor(3.25f);
            Assert.That(Scent, Is.False);
        }

        // Covers: dwell reset and fresh accumulation.
        [
            TestCase("motion"),
            TestCase("velocity"),
            TestCase("airborne"),
            TestCase("outside"),
            TestCase("inactive"),
            Category("TC_T11")
        ]
        public void TC_T11_DwellResetAndFreshAccumulation(string cause)
        {
            Build();
            PrimeScent();
            DwellFor(3);
            Assert.That(Scent, Is.True);
            switch (cause)
            {
                case "motion":
                    Place(.1f, 1);
                    break;
                case "velocity":
                    body.velocity = new Vector2(.11f, 0);
                    break;
                case "airborne":
                    Write(player, "isGrounded", false);
                    break;
                case "outside":
                    rocks[0].transform.position += Vector3.right * 2;
                    break;
                case "inactive":
                    rocks[0].gameObject.SetActive(false);
                    break;
            }
            Advance();
            Near(Dwell, 0, "dwell reset " + cause);
            Assert.That(Scent, Is.False);
            PrimeScent();
            DwellFor(2.875f);
            Assert.That(Scent, Is.False);
            Advance();
            Assert.That(Scent, Is.True);
        }

        // Covers: wait clears scent and requires new dwell.
        [Test, Category("TC_T12")]
        public void TC_T12_WaitClearsScentAndRequiresNewDwell()
        {
            Build();
            Safe();
            To(30);
            PrimeScent();
            DwellFor(3);
            To(34);
            Assert.That(Scent, Is.True);
            DogY(Flood - .2f);
            Advance();
            WaitState(true);
            Near(Dwell, 0, "waiting clears dwell");
            Assert.That(Scent, Is.False);
            Assert.That(Warning, Is.False);
            Safe();
            rocks[0].transform.position = new Vector3(shape.bounds.center.x, Feet, 0);
            To(41.875f);
            WaitState(true);
            Near(Dwell, 0, "waiting cannot accumulate");
            Assert.That(Scent, Is.False);
            To(42);
            WaitState(false);
            Near(Dwell, StepSize, "first eligible release sample");
            DwellFor(2.75f);
            Assert.That(Scent, Is.False);
            Advance();
            Assert.That(Scent, Is.True);
        }

        // Covers: pause and resume through update.
        [UnityTest, Category("TC_T14")]
        public IEnumerator TC_T14_PauseAndResumeThroughUpdate()
        {
            Build();
            PrimeScent();
            DwellFor(1);
            float elapsed = Elapsed;
            float dwell = Dwell;
            Call(game, "ToggleOverlay", true, false);
            Assert.That(Time.timeScale, Is.EqualTo(0));
            yield return null;
            Call(tide, "Update");
            Near(Elapsed, elapsed, "paused elapsed");
            Near(Dwell, dwell, "paused dwell");
            Call(game, "ToggleOverlay", false, false);
            Assert.That(Time.timeScale, Is.EqualTo(1));
            player.enabled = false;
            interactor.enabled = false;
            yield return null;
            if (Time.deltaTime <= 0)
                Assert.Inconclusive("Resume frame did not advance scaled time.");
            float dt = Time.deltaTime;
            Call(tide, "Update");
            Near(Elapsed, elapsed + dt, "resumed elapsed");
            Near(Dwell, dwell + dt, "resumed dwell");
        }

        // Covers: optional tide audio and fade.
        [TestCase(true), TestCase(false), Category("TC_T15")]
        public void TC_T15_OptionalTideAudioAndFade(bool audio)
        {
            Build(3, audio);
            Safe();
            var source = Read<AudioSource>(tide, "tideAudio");
            if (!audio)
            {
                Assert.That(source, Is.Null);
                Assert.That(tide.GetComponents<AudioSource>(), Is.Empty);
                To(34);
                Near(Surface, Flood, "no-clip tide");
                To(42);
                Near(Surface, Dry, "no-clip recovery");
                return;
            }
            To(29.875f);
            Near(source.volume, 0, "dry silence");
            Advance();
            Near(source.volume, .0625f, "first fade-in step");
            Advance();
            Near(source.volume, .125f, "second fade-in step");
            To(34);
            Near(source.volume, .35f, "bounded active volume");
            To(41.875f);
            Near(source.volume, .35f, "active falling tide volume");
            To(42);
            Near(source.volume, .2875f, "first fade-out step");
            Advance();
            Near(source.volume, .225f, "second fade-out step");
            To(43);
            Near(source.volume, 0, "silence after fade");
            To(64);
            Near(source.volume, .35f, "second-cycle volume");
        }
    }
}
#endif
