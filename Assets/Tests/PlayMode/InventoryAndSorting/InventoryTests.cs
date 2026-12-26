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
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class InventoryTests
    {
        private const string DataPath = "Assets/_EcoQuest/Data/";
        private const int ConfiguredCapacity = 4;
        private const BindingFlags Flags =
            BindingFlags.Public
            | BindingFlags.NonPublic
            | BindingFlags.Instance
            | BindingFlags.Static;
        private Type inventoryType;
        private Type trashType;
        private Type codexType;
        private string prefsKey;
        private string notifiedKey;
        private FieldInfo seenField;
        private FieldInfo loadedField;
        private HashSet<string> seen;
        private HashSet<string> notified;
        private string[] savedSeen;
        private string[] savedNotified;
        private string savedAccount;
        private string savedAttemptSeen;
        private string savedAttemptNotified;
        private string savedAttemptAccount;
        private bool savedLoaded;
        private bool savedHasAttempt;
        private bool ownsCodex;
        private string backupPath;
        private PrefsBackup backup;
        private readonly List<GameObject> roots = new List<GameObject>();

        [Serializable]
        private sealed class PrefsBackup
        {
            public string key;
            public bool existed;
            public string value;
            public string notifiedKey;
            public bool notifiedExisted;
            public string notifiedValue;
        }

        private static Type GameType(string name)
        {
            Type type = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .FirstOrDefault(t => t != null);
            Assert.That(type, Is.Not.Null, name);
            return type;
        }

        private static FieldInfo Field(Type type, string name)
        {
            var field = type.GetField(name, Flags);
            Assert.That(field, Is.Not.Null, name);
            return field;
        }

        private static object Call(Type type, object target, string name, params object[] args)
        {
            var method = type.GetMethod(name, Flags);
            Assert.That(method, Is.Not.Null, name);
            return method.Invoke(target, args);
        }

        private static T Property<T>(Type type, object target, string name)
        {
            var property = type.GetProperty(name, Flags);
            Assert.That(property, Is.Not.Null, name);
            return (T)property.GetValue(target);
        }

        [SetUp]
        public void SetUp()
        {
            inventoryType = GameType("Inventory");
            trashType = GameType("TrashData");
            codexType = GameType("TrashCodex");
            prefsKey = (string)codexType.GetProperty("PrefsKey", Flags).GetValue(null);
            notifiedKey = (string)codexType.GetProperty("NotifiedKey", Flags).GetValue(null);
            Assert.That(prefsKey, Is.Not.Empty);
            Assert.That(notifiedKey, Is.Not.Empty);
            foreach (var component in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (
                    component.GetType() == inventoryType
                    && component.gameObject.scene.IsValid()
                    && component.gameObject.scene.isLoaded
                )
                    Assert.Inconclusive(
                        "Open an empty scene before InventoryTests (live Inventory found)."
                    );

            seenField = Field(codexType, "seen");
            loadedField = Field(codexType, "loaded");
            seen = (HashSet<string>)seenField.GetValue(null);
            notified = (HashSet<string>)Field(codexType, "notified").GetValue(null);
            savedSeen = seen.ToArray();
            savedNotified = notified.ToArray();
            savedLoaded = (bool)loadedField.GetValue(null);
            savedAccount = (string)Field(codexType, "account").GetValue(null);
            savedHasAttempt = (bool)Field(codexType, "hasAttempt").GetValue(null);
            savedAttemptSeen = (string)Field(codexType, "attemptSeen").GetValue(null);
            savedAttemptNotified = (string)Field(codexType, "attemptNotified").GetValue(null);
            savedAttemptAccount = (string)Field(codexType, "attemptAccount").GetValue(null);
            backup = new PrefsBackup
            {
                key = prefsKey,
                existed = PlayerPrefs.HasKey(prefsKey),
                value = PlayerPrefs.GetString(prefsKey, string.Empty),
                notifiedKey = notifiedKey,
                notifiedExisted = PlayerPrefs.HasKey(notifiedKey),
                notifiedValue = PlayerPrefs.GetString(notifiedKey, string.Empty),
            };

            backupPath = Path.Combine(
                Application.temporaryCachePath,
                "EcoQuest.InventoryTests.CodexBackup.json"
            );
            if (File.Exists(backupPath))
                Assert.Inconclusive(
                    "Recover the previous codex backup before running: " + backupPath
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
            ownsCodex = true;
            seen.Clear();
            notified.Clear();
            loadedField.SetValue(null, true);
            Field(codexType, "account").SetValue(null, who);
            Field(codexType, "hasAttempt").SetValue(null, false);
            Field(codexType, "attemptSeen").SetValue(null, null);
            Field(codexType, "attemptNotified").SetValue(null, null);
            Field(codexType, "attemptAccount").SetValue(null, null);
            PlayerPrefs.DeleteKey(prefsKey);
            PlayerPrefs.DeleteKey(notifiedKey);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (ownsCodex)
                {
                    try
                    {
                        if (backup.existed)
                            PlayerPrefs.SetString(prefsKey, backup.value);
                        else
                            PlayerPrefs.DeleteKey(prefsKey);
                        if (backup.notifiedExisted)
                            PlayerPrefs.SetString(notifiedKey, backup.notifiedValue);
                        else
                            PlayerPrefs.DeleteKey(notifiedKey);
                        PlayerPrefs.Save();
                    }
                    finally
                    {
                        seen.Clear();
                        seen.UnionWith(savedSeen);
                        notified.Clear();
                        notified.UnionWith(savedNotified);
                        loadedField.SetValue(null, savedLoaded);
                        Field(codexType, "account").SetValue(null, savedAccount);
                        Field(codexType, "hasAttempt").SetValue(null, savedHasAttempt);
                        Field(codexType, "attemptSeen").SetValue(null, savedAttemptSeen);
                        Field(codexType, "attemptNotified").SetValue(null, savedAttemptNotified);
                        Field(codexType, "attemptAccount").SetValue(null, savedAttemptAccount);
                    }
                    Assert.That(PlayerPrefs.HasKey(prefsKey), Is.EqualTo(backup.existed));
                    if (backup.existed)
                        Assert.That(PlayerPrefs.GetString(prefsKey), Is.EqualTo(backup.value));
                    Assert.That(
                        PlayerPrefs.HasKey(notifiedKey),
                        Is.EqualTo(backup.notifiedExisted)
                    );
                    if (backup.notifiedExisted)
                        Assert.That(
                            PlayerPrefs.GetString(notifiedKey),
                            Is.EqualTo(backup.notifiedValue)
                        );
                    Assert.That(seen.SetEquals(savedSeen), Is.True);
                    Assert.That(notified.SetEquals(savedNotified), Is.True);
                    Assert.That((bool)loadedField.GetValue(null), Is.EqualTo(savedLoaded));
                    Assert.That(
                        (string)Field(codexType, "account").GetValue(null),
                        Is.EqualTo(savedAccount)
                    );
                    File.Delete(backupPath);
                    ownsCodex = false;
                }
            }
            finally
            {
                foreach (var root in roots)
                    if (root != null)
                        Object.DestroyImmediate(root);
                roots.Clear();
            }
        }

        private MonoBehaviour NewBag()
        {
            var root = new GameObject("Inventory module fixture");
            roots.Add(root);
            var inventory = (MonoBehaviour)root.AddComponent(inventoryType);
            Field(inventoryType, "english").SetValue(inventory, true);
            return inventory;
        }

        private Object Asset(string file)
        {
            var asset = AssetDatabase.LoadAssetAtPath(DataPath + file + ".asset", trashType);
            Assert.That(asset, Is.Not.Null, file);
            return asset;
        }

        private string Name(Object item) => (string)Field(trashType, "displayName").GetValue(item);

        private Object[] Level1() =>
            new[]
            {
                Asset("Level1_Newspaper"),
                Asset("Level1_Plasticbottle"),
                Asset("Level1_Aluminiumcan"),
                Asset("Level1_Bananapeel"),
            };

        private Object[] Level4()
        {
            var type = GameType("LevelConfig");
            var config = AssetDatabase.LoadAssetAtPath(DataPath + "Level4_Stoneworks.asset", type);
            Assert.That(config, Is.Not.Null);
            var items = ((IEnumerable)Field(type, "placedTrash").GetValue(config))
                .Cast<Object>()
                .ToArray();
            Assert.That(items.Length, Is.EqualTo(11));
            Assert.That(items.Distinct().Count(), Is.EqualTo(11));
            Assert.That(items.All(item => item != null), Is.True);
            return items;
        }

        private Object[] Items(MonoBehaviour bag) =>
            Property<IEnumerable>(inventoryType, bag, "Items").Cast<Object>().ToArray();

        private int Count(MonoBehaviour bag) => Property<int>(inventoryType, bag, "Count");

        private int CodexCount => Property<int>(codexType, null, "Count");

        private bool Unlocked(Object item) => (bool)Call(codexType, null, "IsUnlocked", item);

        private void ExpectBag(MonoBehaviour bag, IEnumerable<Object> expected)
        {
            var list = expected.ToArray();
            Assert.That(
                Property<int>(inventoryType, bag, "Capacity"),
                Is.EqualTo(ConfiguredCapacity)
            );
            Assert.That(Count(bag), Is.EqualTo(list.Length));
            Assert.That(Items(bag), Is.EqualTo(list), "Stored reference identity and order");
            Assert.That(
                Property<bool>(inventoryType, bag, "IsFull"),
                Is.EqualTo(list.Length == ConfiguredCapacity)
            );
        }

        private sealed class Recorder
        {
            public readonly List<int> ChangedCounts = new List<int>();
            public readonly List<Object> FirstItems = new List<Object>();
            public readonly List<int> FirstCounts = new List<int>();
            public readonly List<string> Notices = new List<string>();
            private readonly MonoBehaviour bag;
            private readonly Type type;

            public Recorder(MonoBehaviour bag, Type type, Type trashType)
            {
                this.bag = bag;
                this.type = type;
                type.GetEvent("InventoryChanged", Flags).AddEventHandler(bag, (Action)Changed);
                type.GetEvent("NoticeChanged", Flags).AddEventHandler(bag, (Action<string>)Notice);
                var first = type.GetEvent("FirstCollected", Flags);
                var method = GetType().GetMethod("First", Flags).MakeGenericMethod(trashType);
                first.AddEventHandler(
                    bag,
                    Delegate.CreateDelegate(first.EventHandlerType, this, method)
                );
            }

            private void Changed() => ChangedCounts.Add(Property<int>(type, bag, "Count"));

            private void Notice(string message) => Notices.Add(message);

            private void First<T>(T item)
                where T : Object
            {
                FirstItems.Add(item);
                FirstCounts.Add(Property<int>(type, bag, "Count"));
            }
        }

        private Recorder Observe(MonoBehaviour bag) => new Recorder(bag, inventoryType, trashType);

        private string SavedValue() => PlayerPrefs.GetString(prefsKey, string.Empty);

        private void ExpectSaveUnchanged(bool hadKey, string value)
        {
            Assert.That(PlayerPrefs.HasKey(prefsKey), Is.EqualTo(hadKey));
            Assert.That(SavedValue(), Is.EqualTo(value));
        }

        private void Add(MonoBehaviour bag, Recorder events, Object item, bool success, bool first)
        {
            var before = Items(bag);
            int codexBefore = CodexCount;
            bool initiallyUnlocked = item != null && Unlocked(item);
            bool hadKey = PlayerPrefs.HasKey(prefsKey);
            string saved = SavedValue();
            int changed = events.ChangedCounts.Count;
            int firstCount = events.FirstItems.Count;
            int notices = events.Notices.Count;
            Assert.That((bool)Call(inventoryType, bag, "TryAdd", item), Is.EqualTo(success));
            ExpectBag(bag, success ? before.Concat(new[] { item }) : before);
            Assert.That(events.ChangedCounts.Count, Is.EqualTo(changed + (success ? 1 : 0)));
            Assert.That(events.FirstItems.Count, Is.EqualTo(firstCount + (first ? 1 : 0)));
            Assert.That(events.Notices.Count, Is.EqualTo(notices + 1));
            Assert.That(events.Notices.Last(), Is.Not.Null.And.Not.Empty);
            Assert.That(CodexCount, Is.EqualTo(codexBefore + (first ? 1 : 0)));
            if (item != null)
                Assert.That(Unlocked(item), Is.EqualTo(success || initiallyUnlocked));
            if (success)
            {
                Assert.That(events.ChangedCounts.Last(), Is.EqualTo(before.Length + 1));
                Assert.That(events.Notices.Last(), Does.Contain(Name(item)));
                if (first)
                {
                    Assert.That(events.FirstItems.Last(), Is.SameAs(item));
                    Assert.That(events.FirstCounts.Last(), Is.EqualTo(before.Length + 1));
                }
            }
            else if (item != null && before.Length == ConfiguredCapacity)
                Assert.That(events.Notices.Last(), Does.Contain("full").IgnoreCase);
            if (!first)
                ExpectSaveUnchanged(hadKey, saved);
        }

        private void Remove(MonoBehaviour bag, Recorder events, Object item, bool success)
        {
            var expected = Items(bag).ToList();
            int codexBefore = CodexCount;
            int changed = events.ChangedCounts.Count;
            int firstCount = events.FirstItems.Count;
            int notices = events.Notices.Count;
            bool hadKey = PlayerPrefs.HasKey(prefsKey);
            string saved = SavedValue();
            if (success)
                Assert.That(expected.Remove(item), Is.True, "Fixture removal precondition.");
            Assert.That((bool)Call(inventoryType, bag, "TryRemove", item), Is.EqualTo(success));
            ExpectBag(bag, expected);
            Assert.That(events.ChangedCounts.Count, Is.EqualTo(changed + (success ? 1 : 0)));
            if (success)
                Assert.That(events.ChangedCounts.Last(), Is.EqualTo(expected.Count));
            Assert.That(events.FirstItems.Count, Is.EqualTo(firstCount));
            Assert.That(events.Notices.Count, Is.EqualTo(notices));
            Assert.That(CodexCount, Is.EqualTo(codexBefore));
            ExpectSaveUnchanged(hadKey, saved);
        }

        private void Fill(MonoBehaviour bag, Recorder events, int count)
        {
            foreach (var item in Level1().Take(count))
                Add(bag, events, item, true, true);
        }

        // Covers: initialization and level configuration.
        [Test, Category("INV_T01")]
        public void INV_T01_InitializationAndLevelConfiguration()
        {
            var bag = NewBag();
            ExpectBag(bag, new Object[0]);
            string[] levels =
            {
                "Level1_AFreshBeginning",
                "Level2_WaterwayCleanup",
                "Level3_TidalCavern",
                "Level4_Stoneworks",
            };
            string guid = AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Player/Inventory.cs"
            );
            Assert.That(guid, Is.Not.Empty);
            foreach (string level in levels)
            {
                string yaml = File.ReadAllText("Assets/_EcoQuest/Scenes/" + level + ".unity");
                var blocks = Regex
                    .Split(yaml, @"(?m)^--- ")
                    .Where(b => b.StartsWith("!u!114 &") && b.Contains("guid: " + guid))
                    .ToArray();
                Assert.That(blocks.Length, Is.EqualTo(1), level);
                Assert.That(blocks[0], Does.Match(@"(?m)^  capacity: 4\s*$"));
                Assert.That(blocks[0], Does.Match(@"(?m)^  english: 1\s*$"));
                Assert.That(blocks[0], Does.Match(@"(?m)^  items: \[\]\s*$"));
            }
        }

        // Covers: capacity boundary and rejected unlock.
        [Test, Category("INV_T02")]
        public void INV_T02_CapacityBoundaryAndRejectedUnlock()
        {
            var bag = NewBag();
            var events = Observe(bag);
            Fill(bag, events, 4);
            var newType = Asset("Level2_Fishskeleton");
            Assert.That(Unlocked(newType), Is.False);
            Add(bag, events, newType, false, false);
            Assert.That(Unlocked(newType), Is.False);
            var knownType = Asset("Level2_Newspaper");
            Assert.That(Unlocked(knownType), Is.True);
            Add(bag, events, knownType, false, false);
        }

        // Covers: remove by position.
        [TestCase(0), TestCase(1), TestCase(3), Category("INV_T04")]
        public void INV_T04_RemoveByPosition(int position)
        {
            var bag = NewBag();
            var events = Observe(bag);
            Fill(bag, events, 4);
            Remove(bag, events, Items(bag)[position], true);
            Assert.That(Property<bool>(inventoryType, bag, "IsFull"), Is.False);
        }

        // Covers: L4 eleven item reuse cycle.
        [Test, Category("INV_T06")]
        public void INV_T06_L4ElevenItemReuseCycle()
        {
            var bag = NewBag();
            var events = Observe(bag);
            var level = Level4();
            for (int i = 0; i < 4; i++)
                Add(bag, events, level[i], true, true);
            for (int i = 4; i < level.Length; i++)
            {
                Add(bag, events, level[i], false, false);
                Remove(bag, events, Items(bag)[0], true);
                Add(bag, events, level[i], true, true);
            }
            while (Count(bag) > 0)
                Remove(bag, events, Items(bag)[0], true);
            ExpectBag(bag, new Object[0]);
            Assert.That(CodexCount, Is.EqualTo(11));
            Assert.That(events.ChangedCounts.Count, Is.EqualTo(22));
        }

        // Covers: same type distinct assets.
        [Test, Category("INV_T07")]
        public void INV_T07_SameTypeDistinctAssets()
        {
            var bag = NewBag();
            var events = Observe(bag);
            var a = Asset("Level1_Newspaper");
            var b = Asset("Level2_Newspaper");
            Assert.That(a, Is.Not.SameAs(b));
            Assert.That(Name(a), Is.EqualTo(Name(b)));
            Add(bag, events, a, true, true);
            Add(bag, events, b, true, false);
            var paperBag = Asset("Level3_Paperbag");
            Assert.That(
                Field(trashType, "category").GetValue(paperBag),
                Is.EqualTo(Field(trashType, "category").GetValue(a))
            );
            Add(bag, events, paperBag, true, true);
            Remove(bag, events, a, true);
            ExpectBag(bag, new[] { b, paperBag });
            Remove(bag, events, b, true);
            Remove(bag, events, paperBag, true);
            Assert.That(Unlocked(a), Is.True);
            Assert.That(Unlocked(b), Is.True);
        }

        // Covers: global codex across bags and cold load.
        [Test, Category("INV_T08")]
        public void INV_T08_GlobalCodexAcrossBagsAndColdLoad()
        {
            var a = Asset("Level1_Newspaper");
            var b = Asset("Level2_Newspaper");
            var bag = NewBag();
            var events = Observe(bag);
            Add(bag, events, a, true, true);
            Assert.That(PlayerPrefs.HasKey(prefsKey), Is.True);
            Assert.That(SavedValue().Split('|'), Does.Contain(Name(a).Trim().ToLowerInvariant()));
            Remove(bag, events, a, true);
            var second = NewBag();
            var secondEvents = Observe(second);
            Add(second, secondEvents, b, true, false);
            Remove(second, secondEvents, b, true);
            seen.Clear();
            loadedField.SetValue(null, false);
            Assert.That(Unlocked(b), Is.True, "Load saved codex on first access.");
            Assert.That(CodexCount, Is.EqualTo(1));
            var third = NewBag();
            var thirdEvents = Observe(third);
            Add(third, thirdEvents, b, true, false);
        }

        // Covers: inventory change notification.
        [Test, Category("INV_T09")]
        public void INV_T09_Notify()
        {
            var bag = NewBag();
            var a = Asset("Level1_Newspaper");
            Assert.That((bool)Call(inventoryType, bag, "TryAdd", a), Is.True);
            ExpectBag(bag, new[] { a });
            Assert.That((bool)Call(inventoryType, bag, "TryRemove", a), Is.True);
            ExpectBag(bag, new Object[0]);
            var events = Observe(bag);
            int codex = CodexCount;
            bool hadKey = PlayerPrefs.HasKey(prefsKey);
            string saved = SavedValue();
            Call(inventoryType, bag, "Notify", "Backpack test notification");
            Assert.That(events.Notices, Is.EqualTo(new[] { "Backpack test notification" }));
            Assert.That(events.ChangedCounts, Is.Empty);
            Assert.That(events.FirstItems, Is.Empty);
            ExpectBag(bag, new Object[0]);
            Assert.That(CodexCount, Is.EqualTo(codex));
            ExpectSaveUnchanged(hadKey, saved);
        }
    }
}
#endif
