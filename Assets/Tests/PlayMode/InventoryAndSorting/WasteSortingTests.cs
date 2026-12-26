#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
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
    public sealed class WasteSortingTests
    {
        private const BindingFlags Flags =
            BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Instance
            | BindingFlags.Static;
        private const string DataDir = "Assets/_EcoQuest/Data/";
        private const string SceneDir = "Assets/_EcoQuest/Scenes/";
        private static readonly string[] Levels =
        {
            "Level1_AFreshBeginning",
            "Level2_WaterwayCleanup",
            "Level3_TidalCavern",
            "Level4_Stoneworks",
        };
        private static readonly int[] Totals = { 4, 7, 8, 11 };
        private static readonly int[,] Categories =
        {
            { 1, 1, 1, 1, 0 },
            { 1, 2, 2, 2, 0 },
            { 1, 1, 2, 2, 2 },
            { 2, 3, 2, 2, 2 },
        };
        private static readonly string[] BinNames =
        {
            "the blue bin",
            "the white bin",
            "the green bin",
            "the black bin",
            "the red bin",
        };
        private Type gameType;
        private Type playerType;
        private Type bagType;
        private Type interactorType;
        private Type dogType;
        private Type itemType;
        private Type dataType;
        private Type configType;
        private Type stationType;
        private Type categoryType;
        private Type codexType;
        private string codexPrefsKey;
        private string notifiedKey;
        private GameObject root;
        private GameObject player;
        private MonoBehaviour game;
        private MonoBehaviour bag;
        private MonoBehaviour controller;
        private MonoBehaviour interactor;
        private MonoBehaviour dog;
        private SpriteRenderer gate;
        private Sprite closedGate;
        private Sprite openGate;
        private Object[] assets;
        private AudioClip probeClip;
        private readonly List<GameObject> ownedPickupAudio = new List<GameObject>();
        private HashSet<string> seen;
        private HashSet<string> notified;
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
        private bool ownsPrefs;
        private bool ownsTime;
        private float oldTime;
        private string backupPath;
        private PrefsBackup backup;

        [Serializable]
        private sealed class PrefsBackup
        {
            public string codexKey;
            public string codexValue;
            public string notifiedKey;
            public string notifiedValue;
            public string tutorialKey;
            public bool codexExisted;
            public bool notifiedExisted;
            public bool tutorialExisted;
            public int tutorialValue;
        }

        private static Type GameType(string name)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }

        private static FieldInfo Field(Type t, string n)
        {
            var f = t.GetField(n, Flags);
            Assert.That(f, Is.Not.Null, n);
            return f;
        }

        private static T Read<T>(object o, string n) => (T)Field(o.GetType(), n).GetValue(o);

        private static void Write(object o, string n, object v) =>
            Field(o.GetType(), n).SetValue(o, v);

        private static T Prop<T>(object o, string n) =>
            (T)o.GetType().GetProperty(n, Flags).GetValue(o);

        private static object Call(object o, string n, params object[] args)
        {
            var m = o.GetType().GetMethod(n, Flags);
            Assert.That(m, Is.Not.Null, n);
            return m.Invoke(o, args);
        }

        private object Category(int i) => Enum.ToObject(categoryType, i);

        private int Cat(Object item) => Convert.ToInt32(Read<object>(item, "category"));

        private string Display(Object item) => Read<string>(item, "displayName");

        private Object Config(int level) =>
            AssetDatabase.LoadAssetAtPath(DataDir + Levels[level - 1] + ".asset", configType);

        private Object[] ConfigItems(Object c) =>
            Read<IEnumerable>(c, "placedTrash").Cast<Object>().ToArray();

        private Object[] BagItems => Prop<IEnumerable>(bag, "Items").Cast<Object>().ToArray();
        private Object[] Sorted => Read<IEnumerable>(game, "sorted").Cast<Object>().ToArray();
        private Object Selected => Read<Object>(game, "selected");
        private int Count => Prop<int>(game, "SortedCount");
        private bool Unlocked => Prop<bool>(game, "ExitUnlocked");
        private bool Complete => Prop<bool>(game, "IsComplete");

        private void Select(int slot) => Call(game, "Select", slot);

        private bool Sort(int category) =>
            (bool)Call(game, "TrySort", Category(category), Vector2.zero, null);

        private bool Finish() => (bool)Call(game, "TryFinish");

        private bool Add(Object item) => (bool)Call(bag, "TryAdd", item);

        private void Lesson(string value) =>
            Write(game, "lesson", Enum.Parse(Field(gameType, "lesson").FieldType, value));

        [SetUp]
        public void SetUp()
        {
            gameType = GameType("Level1Game");
            playerType = GameType("PlayerController");
            bagType = GameType("Inventory");
            interactorType = GameType("PlayerInteractor");
            dogType = GameType("AshiCompanion");
            itemType = GameType("TrashItem");
            dataType = GameType("TrashData");
            configType = GameType("LevelConfig");
            stationType = GameType("Level1Station");
            categoryType = GameType("TrashCategory");
            codexType = GameType("TrashCodex");
            codexPrefsKey = (string)codexType.GetProperty("PrefsKey", Flags).GetValue(null);
            notifiedKey = (string)codexType.GetProperty("NotifiedKey", Flags).GetValue(null);
            Assert.That(codexPrefsKey, Is.Not.Empty);
            Assert.That(notifiedKey, Is.Not.Empty);
            foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (
                    (m.GetType() == gameType || m.GetType() == bagType)
                    && m.gameObject.scene.IsValid()
                    && m.gameObject.scene.isLoaded
                )
                    Assert.Inconclusive("Run WasteSortingTests from an empty scene: " + m.name);
            string tutorialKey = (string)gameType.GetProperty("TutorialKey", Flags).GetValue(null);
            seen = (HashSet<string>)Field(codexType, "seen").GetValue(null);
            notified = (HashSet<string>)Field(codexType, "notified").GetValue(null);
            oldSeen = seen.ToArray();
            oldNotified = notified.ToArray();
            oldLoaded = (bool)Field(codexType, "loaded").GetValue(null);
            oldAccount = (string)Field(codexType, "account").GetValue(null);
            oldHasAttempt = (bool)Field(codexType, "hasAttempt").GetValue(null);
            oldAttemptSeen = (string)Field(codexType, "attemptSeen").GetValue(null);
            oldAttemptNotified = (string)Field(codexType, "attemptNotified").GetValue(null);
            oldAttemptAccount = (string)Field(codexType, "attemptAccount").GetValue(null);
            oldTutorialFlags = (int[])Field(gameType, "attemptTutorialFlags").GetValue(null);
            oldTutorialUser = (string)Field(gameType, "attemptTutorialUser").GetValue(null);
            oldHasTutorialAttempt = (bool)Field(gameType, "hasTutorialAttempt").GetValue(null);
            backup = new PrefsBackup
            {
                codexKey = codexPrefsKey,
                codexExisted = PlayerPrefs.HasKey(codexPrefsKey),
                codexValue = PlayerPrefs.GetString(codexPrefsKey, ""),
                notifiedKey = notifiedKey,
                notifiedExisted = PlayerPrefs.HasKey(notifiedKey),
                notifiedValue = PlayerPrefs.GetString(notifiedKey, ""),
                tutorialKey = tutorialKey,
                tutorialExisted = PlayerPrefs.HasKey(tutorialKey),
                tutorialValue = PlayerPrefs.GetInt(tutorialKey, 0),
            };
            backupPath = Path.Combine(
                Application.temporaryCachePath,
                "EcoQuest.WasteSortingTests.PrefsBackup.json"
            );
            if (
                File.Exists(backupPath)
                || File.Exists(
                    Path.Combine(
                        Application.temporaryCachePath,
                        "EcoQuest.InventoryTests.CodexBackup.json"
                    )
                )
            )
                Assert.Inconclusive(
                    "Recover the existing test prefs backup before running. " + backupPath
                );
            Directory.CreateDirectory(Path.GetDirectoryName(backupPath));
            using (
                var stream = new FileStream(
                    backupPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None
                )
            )
            using (var writer = new StreamWriter(stream))
                writer.Write(JsonUtility.ToJson(backup));
            string who = (string)codexType.GetProperty("Who", Flags).GetValue(null);
            ownsPrefs = true;
            seen.Clear();
            notified.Clear();
            Field(codexType, "loaded").SetValue(null, true);
            Field(codexType, "account").SetValue(null, who);
            Field(codexType, "hasAttempt").SetValue(null, false);
            Field(codexType, "attemptSeen").SetValue(null, null);
            Field(codexType, "attemptNotified").SetValue(null, null);
            Field(codexType, "attemptAccount").SetValue(null, null);
            Field(gameType, "hasTutorialAttempt").SetValue(null, false);
            Field(gameType, "attemptTutorialFlags").SetValue(null, null);
            Field(gameType, "attemptTutorialUser").SetValue(null, null);
            PlayerPrefs.DeleteKey(codexPrefsKey);
            PlayerPrefs.DeleteKey(notifiedKey);
            PlayerPrefs.DeleteKey(tutorialKey);
            oldTime = Time.timeScale;
            ownsTime = true;
            Time.timeScale = 1f;
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                try
                {
                    if (root != null)
                        Object.DestroyImmediate(root);
                    foreach (var go in ownedPickupAudio)
                        if (go != null)
                            Object.DestroyImmediate(go);
                    ownedPickupAudio.Clear();
                    if (probeClip != null)
                    {
                        foreach (var source in ProbeAudio())
                            if (source != null)
                                Object.DestroyImmediate(source.gameObject);
                        Object.DestroyImmediate(probeClip);
                        probeClip = null;
                    }
                }
                finally
                {
                    if (ownsPrefs)
                    {
                        try
                        {
                            if (backup.codexExisted)
                                PlayerPrefs.SetString(backup.codexKey, backup.codexValue);
                            else
                                PlayerPrefs.DeleteKey(backup.codexKey);
                            if (backup.notifiedExisted)
                                PlayerPrefs.SetString(backup.notifiedKey, backup.notifiedValue);
                            else
                                PlayerPrefs.DeleteKey(backup.notifiedKey);
                            if (backup.tutorialExisted)
                                PlayerPrefs.SetInt(backup.tutorialKey, backup.tutorialValue);
                            else
                                PlayerPrefs.DeleteKey(backup.tutorialKey);
                            PlayerPrefs.Save();
                        }
                        finally
                        {
                            seen.Clear();
                            seen.UnionWith(oldSeen);
                            notified.Clear();
                            notified.UnionWith(oldNotified);
                            Field(codexType, "loaded").SetValue(null, oldLoaded);
                            Field(codexType, "account").SetValue(null, oldAccount);
                            Field(codexType, "hasAttempt").SetValue(null, oldHasAttempt);
                            Field(codexType, "attemptSeen").SetValue(null, oldAttemptSeen);
                            Field(codexType, "attemptNotified").SetValue(null, oldAttemptNotified);
                            Field(codexType, "attemptAccount").SetValue(null, oldAttemptAccount);
                            Field(gameType, "hasTutorialAttempt")
                                .SetValue(null, oldHasTutorialAttempt);
                            Field(gameType, "attemptTutorialFlags")
                                .SetValue(null, oldTutorialFlags);
                            Field(gameType, "attemptTutorialUser").SetValue(null, oldTutorialUser);
                        }
                        Assert.That(
                            PlayerPrefs.HasKey(backup.codexKey),
                            Is.EqualTo(backup.codexExisted)
                        );
                        if (backup.codexExisted)
                            Assert.That(
                                PlayerPrefs.GetString(backup.codexKey),
                                Is.EqualTo(backup.codexValue)
                            );
                        Assert.That(
                            PlayerPrefs.HasKey(backup.notifiedKey),
                            Is.EqualTo(backup.notifiedExisted)
                        );
                        if (backup.notifiedExisted)
                            Assert.That(
                                PlayerPrefs.GetString(backup.notifiedKey),
                                Is.EqualTo(backup.notifiedValue)
                            );
                        Assert.That(notified.SetEquals(oldNotified), Is.True);
                        Assert.That(
                            PlayerPrefs.HasKey(backup.tutorialKey),
                            Is.EqualTo(backup.tutorialExisted)
                        );
                        if (backup.tutorialExisted)
                            Assert.That(
                                PlayerPrefs.GetInt(backup.tutorialKey),
                                Is.EqualTo(backup.tutorialValue)
                            );
                        Assert.That(seen.SetEquals(oldSeen), Is.True);
                        Assert.That(
                            (bool)Field(codexType, "loaded").GetValue(null),
                            Is.EqualTo(oldLoaded)
                        );
                        File.Delete(backupPath);
                        ownsPrefs = false;
                    }
                }
            }
            finally
            {
                if (ownsTime)
                {
                    Time.timeScale = oldTime;
                    ownsTime = false;
                }
            }
        }

        private static string[] Documents(int level) =>
            Regex.Split(
                File.ReadAllText(SceneDir + Levels[level - 1] + ".unity"),
                @"(?=^--- !u!)",
                RegexOptions.Multiline
            );

        private static string Value(string doc, string name)
        {
            var m = Regex.Match(
                doc,
                @"^  " + Regex.Escape(name) + @": *(.*)$",
                RegexOptions.Multiline
            );
            Assert.That(m.Success, Is.True, "Missing scene field " + name);
            return m.Groups[1].Value.Trim();
        }

        private static string GuidOf(string value)
        {
            var m = Regex.Match(value, @"guid: ([a-fA-F0-9]+)");
            Assert.That(m.Success, Is.True, value);
            return m.Groups[1].Value;
        }

        private static string FileId(string value)
        {
            var m = Regex.Match(value, @"fileID: (-?\d+)");
            Assert.That(m.Success, Is.True, value);
            return m.Groups[1].Value;
        }

        private static string[] ScriptDocs(string[] docs, string path)
        {
            string guid = AssetDatabase.AssetPathToGUID(path);
            Assert.That(guid, Is.Not.Empty, path);
            return docs.Where(d =>
                    Regex.IsMatch(
                        d,
                        @"^  m_Script: .*guid: " + guid + @"\b",
                        RegexOptions.Multiline
                    )
                )
                .ToArray();
        }

        private const string Scripts = "Assets/_EcoQuest/Scripts/";

        private static string ManagerDoc(string[] docs) =>
            ScriptDocs(docs, Scripts + "Level1/Level1Game.cs").Single();

        private static T SceneAsset<T>(string reference)
            where T : Object
        {
            string path = AssetDatabase.GUIDToAssetPath(GuidOf(reference));
            long id = long.Parse(FileId(reference));
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (
                    asset is T t
                    && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                        asset,
                        out string _,
                        out long local
                    )
                    && local == id
                )
                    return t;
            Assert.Fail("Cannot resolve " + reference + " at " + path);
            return null;
        }

        private static string DocById(string[] docs, string id) =>
            docs.Single(d => Regex.IsMatch(d, @"^--- !u!\d+ &" + id + @"(?:\s|$)"));

        private GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        private void Build(int level)
        {
            var cfg = Config(level);
            Assert.That(cfg, Is.Not.Null);
            assets = ConfigItems(cfg);
            Assert.That(assets.Length, Is.EqualTo(Totals[level - 1]));
            var docs = Documents(level);
            string manager = ManagerDoc(docs);
            openGate = SceneAsset<Sprite>(Value(manager, "gateOpen"));
            closedGate = SceneAsset<Sprite>(
                Value(DocById(docs, FileId(Value(manager, "gate"))), "m_Sprite")
            );
            root = new GameObject("Waste sorting fixture");
            root.SetActive(false);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_EcoQuest/Prefabs/Player.prefab"
            );
            Assert.That(prefab, Is.Not.Null);
            player = Object.Instantiate(prefab, root.transform);
            player.SetActive(true);
            controller = (MonoBehaviour)player.GetComponent(playerType);
            bag = (MonoBehaviour)player.GetComponent(bagType);
            interactor = (MonoBehaviour)player.GetComponent(interactorType);
            Assert.That(controller, Is.Not.Null);
            Assert.That(bag, Is.Not.Null);
            Assert.That(interactor, Is.Not.Null);
            Write(bag, "capacity", 4);
            Write(bag, "english", true);
            Assert.That(BagItems, Is.Empty);
            foreach (var mb in player.GetComponentsInChildren<MonoBehaviour>(true))
                mb.enabled = false;
            foreach (var animator in player.GetComponentsInChildren<Animator>(true))
                animator.enabled = false;
            player.GetComponent<Rigidbody2D>().simulated = false;
            var dogGo = Child("Fixture Ashi");
            dogGo.AddComponent<SpriteRenderer>();
            dog = (MonoBehaviour)dogGo.AddComponent(dogType);
            Write(dog, "player", controller);
            var dogDoc = DocById(docs, FileId(Value(manager, "ashi")));
            Write(dog, "idle", SceneAsset<Sprite>(Value(dogDoc, "idle")));
            Write(dog, "celebrate", SceneAsset<Sprite>(Value(dogDoc, "celebrate")));
            dog.enabled = false;
            gate = Child("Fixture gate").AddComponent<SpriteRenderer>();
            gate.sprite = closedGate;
            var camera = Child("Fixture camera").AddComponent<Camera>();
            camera.enabled = false;
            game = (MonoBehaviour)Child("Fixture level manager").AddComponent(gameType);
            Write(game, "Player", controller);
            Write(game, "ashi", dog);
            Write(game, "levelCamera", camera);
            Write(game, "gate", gate);
            Write(game, "gateOpen", openGate);
            Write(game, "config", cfg);
            Write(game, "showUnlockCards", false);
            Write(game, "nextScene", Value(manager, "nextScene"));
            Lesson("None");
            game.enabled = false;
            root.SetActive(true);
            Assert.That(Read<MonoBehaviour>(game, "inventory"), Is.SameAs(bag));
            Call(game, "UpdateControls");
        }

        private void ExpectProgress(int n, int max)
        {
            Assert.That(Count, Is.EqualTo(n));
            Assert.That(Unlocked, Is.EqualTo(n == max));
            Assert.That(gate.sprite, Is.SameAs(n == max ? openGate : closedGate));
        }

        private void AddRequired(Object item) =>
            Assert.That(Add(item), Is.True, "Fixture add " + item.name);

        private void SortSelected(Object item)
        {
            var expected = BagItems.ToList();
            Assert.That(expected.Remove(item), Is.True);
            var before = Sorted;
            Assert.That(Selected, Is.SameAs(item));
            Assert.That(Sort(Cat(item)), Is.True, "Sort " + item.name);
            Assert.That(BagItems, Is.EqualTo(expected));
            Assert.That(Sorted, Is.EquivalentTo(before.Concat(new[] { item })));
            ExpectProgress(before.Length + 1, assets.Length);
            Assert.That(Selected, Is.Null);
        }

        private void Reject(int cat)
        {
            var items = BagItems;
            var sorted = Sorted;
            var selection = Selected;
            int n = Count;
            bool unlocked = Unlocked;
            bool complete = Complete;
            Sprite sprite = gate.sprite;
            Assert.That(Sort(cat), Is.False);
            Assert.That(BagItems, Is.EqualTo(items));
            Assert.That(Sorted, Is.EquivalentTo(sorted));
            Assert.That(Count, Is.EqualTo(n));
            Assert.That(Unlocked, Is.EqualTo(unlocked));
            Assert.That(Complete, Is.EqualTo(complete));
            Assert.That(gate.sprite, Is.SameAs(sprite));
            Assert.That(Selected, Is.SameAs(selection));
        }

        private void RejectFinish()
        {
            var items = BagItems;
            var sorted = Sorted;
            float time = Time.timeScale;
            bool p = controller.enabled;
            bool i = interactor.enabled;
            Assert.That(Finish(), Is.False);
            Assert.That(Complete, Is.False);
            Assert.That(BagItems, Is.EqualTo(items));
            Assert.That(Sorted, Is.EquivalentTo(sorted));
            Assert.That(controller.enabled, Is.EqualTo(p));
            Assert.That(interactor.enabled, Is.EqualTo(i));
            Assert.That(Time.timeScale, Is.EqualTo(time));
        }

        private void AllSort(bool wrongBin = false)
        {
            int offset = 0;
            while (offset < assets.Length)
            {
                var beforeCollect = Sorted;
                var batch = assets.Skip(offset).Take(4).ToArray();
                foreach (var item in batch)
                    AddRequired(item);
                offset += batch.Length;
                Assert.That(BagItems, Is.EqualTo(batch));
                Assert.That(Sorted, Is.EquivalentTo(beforeCollect));
                ExpectProgress(beforeCollect.Length, assets.Length);
                Assert.That(Complete, Is.False);
                while (BagItems.Length > 0)
                {
                    int idx = BagItems.Length > 1 ? 1 : 0;
                    var item = BagItems[idx];
                    Select(idx);
                    if (wrongBin)
                        Reject((Cat(item) + 1) % 5);
                    if (Count == assets.Length - 1)
                        RejectFinish();
                    SortSelected(item);
                    Assert.That(Complete, Is.False);
                }
            }
            Assert.That(Sorted, Is.EquivalentTo(assets));
            Assert.That(BagItems, Is.Empty);
        }

        private void ExpectFinished()
        {
            Assert.That(Complete, Is.True);
            Assert.That(Unlocked, Is.True);
            Assert.That(controller.enabled, Is.False);
            Assert.That(interactor.enabled, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(Read<bool>(dog, "celebrating"), Is.True);
            Assert.That(
                dog.GetComponent<SpriteRenderer>().sprite,
                Is.SameAs(Read<Sprite>(dog, "celebrate"))
            );
            var animation = player.GetComponent(GameType("PlayerAnimator"));
            if (animation != null && Resources.Load<Sprite>("Characters/Tayin_Celebrate") != null)
                Assert.That(Read<bool>(animation, "celebrating"), Is.True);
        }

        private MonoBehaviour Station(bool exit, int cat)
        {
            var s = (MonoBehaviour)Child("Fixture station").AddComponent(stationType);
            Write(s, "level", game);
            Write(s, "isExit", exit);
            Write(s, "category", Category(cat));
            return s;
        }

        private MonoBehaviour Trash(Object item)
        {
            var go = Child("Fixture trash");
            go.SetActive(false);
            go.AddComponent<BoxCollider2D>();
            var t = (MonoBehaviour)go.AddComponent(itemType);
            Call(t, "SetData", item);
            Write(t, "english", true);
            go.SetActive(true);
            return t;
        }

        // Covers: level configuration and initialization.
        [TestCase(1), TestCase(2), TestCase(3), TestCase(4), Category("WS_T01")]
        public void WS_T01_LevelConfigurationAndInitialization(int level)
        {
            Build(level);
            Assert.That(Read<int>(Config(level), "totalTrashCount"), Is.EqualTo(Totals[level - 1]));
            Assert.That(assets.All(a => a != null), Is.True);
            Assert.That(assets.Distinct().Count(), Is.EqualTo(assets.Length));
            var docs = Documents(level);
            var manager = ManagerDoc(docs);
            Assert.That(
                GuidOf(Value(manager, "config")),
                Is.EqualTo(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(Config(level))))
            );
            var sceneTrash = ScriptDocs(docs, Scripts + "Interaction/TrashItem.cs");
            Assert.That(
                sceneTrash.Select(d => GuidOf(Value(d, "trashData"))),
                Is.EquivalentTo(
                    assets.Select(a => AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(a)))
                )
            );
            var bins = ScriptDocs(docs, Scripts + "Level1/Level1Station.cs");
            Assert.That(bins.Count(d => Value(d, "isExit") == "1"), Is.EqualTo(1));
            var actualBins = bins.Where(d => Value(d, "isExit") == "0")
                .Select(d => int.Parse(Value(d, "category")))
                .ToArray();
            for (int c = 0; c < 5; c++)
                Assert.That(assets.Count(a => Cat(a) == c), Is.EqualTo(Categories[level - 1, c]));
            Assert.That(
                actualBins,
                Is.EquivalentTo(Enumerable.Range(0, 5).Where(c => Categories[level - 1, c] > 0))
            );
            var inv = ScriptDocs(docs, Scripts + "Player/Inventory.cs").Single();
            Assert.That(Value(inv, "capacity"), Is.EqualTo("4"));
            Assert.That(Value(inv, "items"), Is.EqualTo("[]"));
            Assert.That(Value(manager, "nextScene"), Is.EqualTo(level < 4 ? Levels[level] : ""));
            Assert.That(closedGate, Is.Not.SameAs(openGate));
            Assert.That(Prop<int>(bag, "Capacity"), Is.EqualTo(4));
            ExpectProgress(0, assets.Length);
            Assert.That(BagItems, Is.Empty);
            Assert.That(Selected, Is.Null);
            Assert.That(Complete, Is.False);
        }

        // Covers: select slot boundaries.
        [Test, Category("WS_T02")]
        public void WS_T02_SelectSlotBoundaries()
        {
            Build(1);
            Select(0);
            Assert.That(Selected, Is.Null);
            foreach (var a in assets)
                AddRequired(a);
            foreach (int idx in new[] { -1, 0, 1, 2, 3, 4 })
            {
                Select(idx);
                Assert.That(Selected, Is.SameAs(idx >= 0 && idx < 4 ? assets[idx] : null));
                Assert.That(BagItems, Is.EqualTo(assets));
                ExpectProgress(0, 4);
            }
            Select(1);
            SortSelected(assets[1]);
            Select(2);
            Assert.That(Selected, Is.SameAs(assets[3]));
            Select(3);
            Assert.That(Selected, Is.Null);
        }

        // Covers: rejected sort preserves state.
        [TestCase("NoSelection"), TestCase("WrongCategory"), Category("WS_T03")]
        public void WS_T03_RejectedSortPreservesState(string scenario)
        {
            Build(1);
            var a = assets[0];
            AddRequired(a);
            Select(0);
            SortSelected(a);
            var b = assets[1];
            AddRequired(b);
            if (scenario == "NoSelection")
            {
                Reject(Cat(b));
                Assert.That(Call(bag, "TryRemove", b), Is.True);
                Reject(Cat(b));
                return;
            }
            Select(0);
            Reject((Cat(b) + 1) % 5);
            SortSelected(b);
        }

        // Covers: full level sorting and completion.
        [TestCase(1), TestCase(2), TestCase(3), TestCase(4), Category("WS_T04")]
        public void WS_T04_FullLevelSortingAndCompletion(int level)
        {
            Build(level);
            ExpectProgress(0, assets.Length);
            RejectFinish();
            AllSort(true);
            Assert.That(Unlocked, Is.True);
            Assert.That(Finish(), Is.True);
            ExpectFinished();
        }

        // Covers: station forwarding.
        [Test, Category("WS_T05")]
        public void WS_T05_StationForwarding()
        {
            Build(1);
            var item = assets[0];
            AddRequired(item);
            Select(0);
            var correct = Station(false, Cat(item));
            var wrong = Station(false, (Cat(item) + 1) % 5);
            var exit = Station(true, 0);
            Call(exit, "Interact", player);
            Assert.That(Complete, Is.False);
            Call(wrong, "Interact", player);
            Assert.That(Count, Is.Zero);
            Assert.That(Selected, Is.SameAs(item));
            Assert.That(BagItems, Is.EqualTo(new[] { item }));
            Call(correct, "Interact", player);
            ExpectProgress(1, 4);
            Assert.That(BagItems, Is.Empty);
            Assert.That(Selected, Is.Null);
            foreach (var a in assets.Skip(1))
            {
                AddRequired(a);
                Select(0);
                SortSelected(a);
            }
            Call(exit, "Interact", player);
            ExpectFinished();
        }

        private AudioSource[] ProbeAudio() =>
            Resources
                .FindObjectsOfTypeAll<AudioSource>()
                .Where(s =>
                    s.gameObject.scene.IsValid()
                    && s.gameObject.scene.isLoaded
                    && s.clip == probeClip
                )
                .ToArray();

        private static AudioSource[] PickupAudio(AudioClip clip) =>
            clip == null
                ? new AudioSource[0]
                : Resources
                    .FindObjectsOfTypeAll<AudioSource>()
                    .Where(s =>
                        s.gameObject.scene.IsValid()
                        && s.gameObject.scene.isLoaded
                        && s.gameObject.name == "One shot audio"
                        && s.clip == clip
                    )
                    .ToArray();

        // Covers: pickup reject and repeat.
        [UnityTest, Category("WS_T07")]
        public IEnumerator WS_T07_PickupRejectAndRepeat()
        {
            Build(2);
            var item = assets[4];
            var trash = Trash(item);
            var other = Child("Nonplayer");
            Call(trash, "Interact", other);
            Assert.That(BagItems, Is.Empty);
            Assert.That(Prop<bool>(trash, "CanInteract"), Is.True);
            foreach (var a in assets.Take(4))
                AddRequired(a);
            Call(trash, "Interact", player);
            Assert.That(BagItems, Is.EqualTo(assets.Take(4)));
            Assert.That(Prop<bool>(trash, "CanInteract"), Is.True);
            controller.enabled = false;
            interactor.enabled = false;
            yield return null;
            Assert.That(
                trash != null,
                Is.True,
                "Full backpack must not destroy the world object at end of frame."
            );
            Assert.That(trash.gameObject.activeInHierarchy, Is.True);
            Assert.That(Prop<bool>(trash, "CanInteract"), Is.True);
            Assert.That(BagItems, Is.EqualTo(assets.Take(4)));
            Select(0);
            SortSelected(assets[0]);
            int n = BagItems.Length;
            var clip = Read<AudioClip>(item, "pickupSfx");
            var beforeAudio = PickupAudio(clip);
            try
            {
                Call(trash, "Interact", player);
            }
            finally
            {
                ownedPickupAudio.AddRange(
                    PickupAudio(clip).Except(beforeAudio).Select(a => a.gameObject)
                );
            }
            Assert.That(BagItems.Length, Is.EqualTo(n + 1));
            Assert.That(BagItems.Last(), Is.SameAs(item));
            Assert.That(Prop<bool>(trash, "CanInteract"), Is.False);
            Call(trash, "Interact", player);
            Assert.That(BagItems.Length, Is.EqualTo(n + 1));
            controller.enabled = false;
            interactor.enabled = false;
            yield return null;
            Assert.That(
                trash == null,
                Is.True,
                "Successful pickup must destroy the world object; failed pickup must not."
            );
        }

        private static T NullTarget<T>()
            where T : class => null;

        // Covers: tutorial collect completion.
        [Test, Category("WS_T08")]
        public void WS_T08_TutorialCollectCompletion()
        {
            Build(1);
            var paper = assets.Single(a => Cat(a) == 0);
            var other = assets.First(a => a != paper);
            Lesson("Collect");
            Write(game, "paper", paper);
            var targetField = Field(interactorType, "LessonTarget");
            var targetMethod = GetType()
                .GetMethod("NullTarget", Flags)
                .MakeGenericMethod(GameType("IInteractable"));
            var target = Delegate.CreateDelegate(targetField.FieldType, targetMethod);
            targetField.SetValue(interactor, target);
            AddRequired(paper);
            AddRequired(other);
            Select(0);
            Reject((Cat(paper) + 1) % 5);
            Assert.That(Read<object>(game, "lesson").ToString(), Is.EqualTo("Collect"));
            Assert.That(targetField.GetValue(interactor), Is.SameAs(target));
            Assert.That(PlayerPrefs.HasKey(backup.tutorialKey), Is.False);
            Select(1);
            SortSelected(other);
            Assert.That(Read<object>(game, "lesson").ToString(), Is.EqualTo("Collect"));
            Assert.That(targetField.GetValue(interactor), Is.SameAs(target));
            Select(0);
            SortSelected(paper);
            Assert.That(Read<object>(game, "lesson").ToString(), Is.EqualTo("None"));
            Assert.That(targetField.GetValue(interactor), Is.Null);
            Assert.That(PlayerPrefs.GetInt(backup.tutorialKey, 0), Is.EqualTo(2));
        }

        // Covers: bin and exit prompts.
        [Test, Category("WS_T09")]
        public void WS_T09_BinAndExitPrompts()
        {
            Build(3);
            var binName = gameType.GetMethod("BinName", Flags);
            for (int c = 0; c < 5; c++)
                Assert.That(binName.Invoke(null, new[] { Category(c) }), Is.EqualTo(BinNames[c]));
            var exit = Station(true, 0);
            Assert.That(Call(exit, "GetPrompt"), Is.EqualTo("Sort every item to open the gate"));
            var item = assets[0];
            Assert.That(
                Call(game, "BinPrompt", Category(Cat(item))),
                Is.EqualTo("Pick up waste first")
            );
            AddRequired(item);
            Assert.That(
                Call(game, "BinPrompt", Category(Cat(item))),
                Is.EqualTo("Click a piece of waste in your bag first")
            );
            Select(0);
            string matching = (string)Call(game, "BinPrompt", Category(Cat(item)));
            string wrong = (string)Call(game, "BinPrompt", Category((Cat(item) + 1) % 5));
            Assert.That(
                matching,
                Does.Contain("Throw").And.Contain(Display(item)).And.Contain(BinNames[Cat(item)])
            );
            Assert.That(
                wrong,
                Does.Contain("goes in").And.Contain(Display(item)).And.Contain(BinNames[Cat(item)])
            );
            Assert.That(BagItems, Is.EqualTo(new[] { item }));
            Assert.That(Selected, Is.SameAs(item));
            ExpectProgress(0, assets.Length);
            Assert.That(Call(bag, "TryRemove", item), Is.True);
            Select(-1);
            AllSort();
            Assert.That(Call(exit, "GetPrompt"), Is.EqualTo("E   Enter the gate"));
        }

        // Covers: control state gates.
        [Test, Category("WS_T10")]
        public void WS_T10_ControlStateGates()
        {
            Build(1);
            Action<bool> expect = active =>
            {
                Call(game, "UpdateControls");
                Assert.That(controller.enabled, Is.EqualTo(active));
                Assert.That(interactor.enabled, Is.EqualTo(active));
            };
            expect(true);
            foreach (string flag in new[] { "paused", "guideOpen", "complete", "waitingForTide" })
            {
                Write(game, flag, true);
                expect(false);
                Write(game, flag, false);
                expect(true);
            }
            Lesson("Pause");
            expect(false);
            Lesson("Collect");
            expect(true);
            Lesson("None");
            Write(game, "paused", true);
            Write(game, "waitingForTide", true);
            expect(false);
            Write(game, "paused", false);
            expect(false);
            Write(game, "waitingForTide", false);
            expect(true);
        }
    }
}
#endif
