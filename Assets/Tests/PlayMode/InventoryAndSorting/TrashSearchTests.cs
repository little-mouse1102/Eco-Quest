#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class TrashSearchTests
    {
        private const BindingFlags Instance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
        private GameObject root;
        private GameObject player;
        private MonoBehaviour bag;
        private Type itemType;
        private Type bushType;
        private Type dataType;
        private Type codexType;
        private readonly List<Object> owned = new List<Object>();
        private HashSet<string> seen;
        private string[] oldSeen;
        private bool oldLoaded;
        private bool ownsCodex;
        private string codexKey;
        private string notifiedKey;
        private HashSet<string> notified;
        private string[] oldNotified;
        private bool prefExisted;
        private bool notifiedExisted;
        private string prefValue;
        private string notifiedValue;
        private string oldAccount;
        private bool oldHasAttempt;
        private string oldAttemptSeen;
        private string oldAttemptNotified;
        private string oldAttemptAccount;

        private static Type GameType(string name)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, name);
            return t;
        }

        private static FieldInfo Field(object target, string name)
        {
            var t = target.GetType();
            while (t != null)
            {
                var f = t.GetField(name, Instance | BindingFlags.DeclaredOnly);
                if (f != null)
                    return f;
                t = t.BaseType;
            }
            Assert.Fail("Missing field " + name);
            return null;
        }

        private static void Write(object target, string name, object value) =>
            Field(target, name).SetValue(target, value);

        private static T Read<T>(object target, string name) =>
            (T)Field(target, name).GetValue(target);

        private static object Call(object target, string name, params object[] args)
        {
            var m = target.GetType().GetMethod(name, Instance);
            Assert.That(m, Is.Not.Null, name);
            return m.Invoke(target, args);
        }

        private static T Prop<T>(object target, string name) =>
            (T)target.GetType().GetProperty(name, Instance).GetValue(target);

        private static bool Can(MonoBehaviour c) => Prop<bool>(c, "CanInteract");

        private static void Interact(MonoBehaviour c, GameObject actor) =>
            Call(c, "Interact", actor);

        private GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        [SetUp]
        public void SetUp()
        {
            itemType = GameType("TrashItem");
            bushType = GameType("SearchBush");
            dataType = GameType("TrashData");
            codexType = GameType("TrashCodex");
            codexKey = (string)codexType.GetProperty("PrefsKey", Static).GetValue(null);
            notifiedKey = (string)codexType.GetProperty("NotifiedKey", Static).GetValue(null);
            Assert.That(codexKey, Is.Not.Empty);
            Assert.That(notifiedKey, Is.Not.Empty);
            prefExisted = PlayerPrefs.HasKey(codexKey);
            prefValue = PlayerPrefs.GetString(codexKey, "");
            notifiedExisted = PlayerPrefs.HasKey(notifiedKey);
            notifiedValue = PlayerPrefs.GetString(notifiedKey, "");
            var loaded = codexType.GetField("loaded", Static);
            seen = (HashSet<string>)codexType.GetField("seen", Static).GetValue(null);
            notified = (HashSet<string>)codexType.GetField("notified", Static).GetValue(null);
            oldLoaded = (bool)loaded.GetValue(null);
            oldSeen = seen.ToArray();
            oldNotified = notified.ToArray();
            oldAccount = (string)codexType.GetField("account", Static).GetValue(null);
            oldHasAttempt = (bool)codexType.GetField("hasAttempt", Static).GetValue(null);
            oldAttemptSeen = (string)codexType.GetField("attemptSeen", Static).GetValue(null);
            oldAttemptNotified = (string)
                codexType.GetField("attemptNotified", Static).GetValue(null);
            oldAttemptAccount = (string)codexType.GetField("attemptAccount", Static).GetValue(null);
            string who = (string)codexType.GetProperty("Who", Static).GetValue(null);
            ownsCodex = true;
            seen.Clear();
            notified.Clear();
            loaded.SetValue(null, true);
            codexType.GetField("account", Static).SetValue(null, who);
            codexType.GetField("hasAttempt", Static).SetValue(null, false);
            codexType.GetField("attemptSeen", Static).SetValue(null, null);
            codexType.GetField("attemptNotified", Static).SetValue(null, null);
            codexType.GetField("attemptAccount", Static).SetValue(null, null);
            root = new GameObject("TrashSearch controlled fixture");
            player = Child("Player");
            player.tag = "Player";
            bag = (MonoBehaviour)player.AddComponent(GameType("Inventory"));
            Write(bag, "capacity", 4);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                foreach (var obj in owned)
                    if (obj != null)
                        Object.DestroyImmediate(obj);
                owned.Clear();
            }
            finally
            {
                if (ownsCodex)
                {
                    seen.Clear();
                    seen.UnionWith(oldSeen);
                    notified.Clear();
                    notified.UnionWith(oldNotified);
                    codexType.GetField("loaded", Static).SetValue(null, oldLoaded);
                    codexType.GetField("account", Static).SetValue(null, oldAccount);
                    codexType.GetField("hasAttempt", Static).SetValue(null, oldHasAttempt);
                    codexType.GetField("attemptSeen", Static).SetValue(null, oldAttemptSeen);
                    codexType
                        .GetField("attemptNotified", Static)
                        .SetValue(null, oldAttemptNotified);
                    codexType.GetField("attemptAccount", Static).SetValue(null, oldAttemptAccount);
                    if (prefExisted)
                        PlayerPrefs.SetString(codexKey, prefValue);
                    else
                        PlayerPrefs.DeleteKey(codexKey);
                    if (notifiedExisted)
                        PlayerPrefs.SetString(notifiedKey, notifiedValue);
                    else
                        PlayerPrefs.DeleteKey(notifiedKey);
                    PlayerPrefs.Save();
                    ownsCodex = false;
                }
            }
        }

        private ScriptableObject Data(string name, AudioClip clip = null)
        {
            var data = ScriptableObject.CreateInstance(dataType);
            owned.Add(data);
            Write(data, "displayName", name);
            Write(data, "pickupSfx", clip);
            seen.Add(name.Trim().ToLowerInvariant());
            return data;
        }

        private IList Items => Read<IList>(bag, "items");

        private MonoBehaviour Item(
            ScriptableObject data,
            bool priority = false,
            bool trigger = false
        )
        {
            var go = Child("Trash");
            go.SetActive(false);
            var box = go.AddComponent<BoxCollider2D>();
            box.isTrigger = trigger;
            var c = (MonoBehaviour)go.AddComponent(itemType);
            Write(c, "prioritizePickup", priority);
            Write(c, "english", true);
            Call(c, "SetData", data);
            go.SetActive(true);
            return c;
        }

        private MonoBehaviour Bush(GameObject target, string label)
        {
            var go = Child("Search " + label);
            go.SetActive(false);
            go.AddComponent<BoxCollider2D>().isTrigger = true;
            var c = (MonoBehaviour)go.AddComponent(bushType);
            Write(c, "hiddenTrash", target);
            Write(c, "objectLabel", label);
            go.SetActive(true);
            return c;
        }

        private MonoBehaviour HiddenItem(ScriptableObject data)
        {
            var c = Item(data);
            c.gameObject.SetActive(false);
            return c;
        }

        private static AudioSource[] ClipSources(AudioClip clip) =>
            Resources
                .FindObjectsOfTypeAll<AudioSource>()
                .Where(a => a != null && a.gameObject.scene.IsValid() && a.clip == clip)
                .ToArray();

        private void CleanAudio(AudioClip clip)
        {
            foreach (var source in ClipSources(clip))
                if (source != null)
                    Object.DestroyImmediate(source.gameObject);
        }

        // Covers: ordinary trigger remains trigger.
        [Test, Category("TS_T01")]
        public void TS_T01_OrdinaryTriggerRemainsTrigger()
        {
            var item = Item(Data("Paper"), false, true);
            Assert.That(item.GetComponent<Collider2D>().isTrigger, Is.True);
        }

        // Covers: set data updates prompt and pickup.
        [Test, Category("TS_T02")]
        public void TS_T02_SetDataUpdatesPromptAndPickup()
        {
            var first = Data("Paper");
            var second = Data("Bottle");
            var item = Item(first);
            Assert.That(Call(item, "GetPrompt"), Is.EqualTo("E   Pick up Paper"));
            Call(item, "SetData", second);
            Assert.That(Prop<object>(item, "Data"), Is.SameAs(second));
            Assert.That(Call(item, "GetPrompt"), Is.EqualTo("E   Pick up Bottle"));
            Interact(item, player);
            Assert.That(Items.Cast<object>(), Is.EqualTo(new object[] { second }));
            Assert.That(Can(item), Is.False);
        }

        // Covers: empty search and repeat.
        [TestCase("bush"), TestCase("rock"), Category("TS_T03")]
        public void TS_T03_EmptySearchAndRepeat(string label)
        {
            var bush = Bush(null, label);
            Assert.That(Call(bush, "GetPrompt"), Is.EqualTo("E   Search " + label));
            Interact(bush, player);
            Assert.That(Can(bush), Is.False);
            Assert.That(bush.gameObject.activeSelf, Is.False);
            Assert.That(Items.Count, Is.Zero);
            Interact(bush, player);
            Assert.That(Can(bush), Is.False);
            Assert.That(Items.Count, Is.Zero);
        }

        // Covers: full bag search then separate pickup.
        [Test, Category("TS_T05")]
        public void TS_T05_FullBagSearchThenSeparatePickup()
        {
            var filler = Data("Paper");
            var targetData = Data("Can");
            for (int i = 0; i < 4; i++)
                Items.Add(filler);
            var hidden = HiddenItem(targetData);
            var other = HiddenItem(Data("Bottle"));
            var bush = Bush(hidden.gameObject, "bush");
            Interact(bush, player);
            Assert.That(hidden.gameObject.activeSelf, Is.True);
            Assert.That(Can(hidden), Is.True);
            Assert.That(other.gameObject.activeSelf, Is.False);
            Assert.That(Items.Count, Is.EqualTo(4));
            Assert.That(Items.Cast<object>().All(x => ReferenceEquals(x, filler)), Is.True);
            Assert.That(Can(bush), Is.False);
            Assert.That(bush.gameObject.activeSelf, Is.False);
            hidden.gameObject.SetActive(false);
            Interact(bush, player);
            Assert.That(hidden.gameObject.activeSelf, Is.False);
            hidden.gameObject.SetActive(true);
            Interact(hidden, player);
            Assert.That(Can(hidden), Is.True);
            Assert.That(Items.Count, Is.EqualTo(4));
            Items.RemoveAt(0);
            Interact(hidden, player);
            Assert.That(Can(hidden), Is.False);
            Assert.That(Items.Count, Is.EqualTo(4));
            Assert.That(Items[3], Is.SameAs(targetData));
        }

        // Covers: audio only once on successful pickup.
        [Test, Category("TS_T06")]
        public void TS_T06_AudioOnlyOnceOnSuccessfulPickup()
        {
            var clip = AudioClip.Create("TS pickup", 44100 * 3, 1, 44100, false);
            owned.Add(clip);
            try
            {
                var data = Data("Can", clip);
                var item = Item(data);
                for (int i = 0; i < 4; i++)
                    Items.Add(data);
                Interact(item, player);
                Assert.That(ClipSources(clip), Is.Empty, "Full bag must not play pickup audio");
                Items.RemoveAt(0);
                Interact(item, player);
                Assert.That(Can(item), Is.False);
                Assert.That(ClipSources(clip).Length, Is.EqualTo(1), "One pickup source");
                Interact(item, player);
                Assert.That(ClipSources(clip).Length, Is.EqualTo(1), "Repeat must not replay");
            }
            finally
            {
                CleanAudio(clip);
            }
        }

        // Covers: scene search bindings.
        [Test, Category("TS_T08")]
        public void TS_T08_SceneSearchBindings()
        {
            string[] scenes =
            {
                "Level1_AFreshBeginning",
                "Level2_WaterwayCleanup",
                "Level3_TidalCavern",
                "Level4_Stoneworks",
            };
            int[] counts = { 0, 3, 4, 7 };
            var expected = new Dictionary<string, string>
            {
                { "Left bush", "Banana peel" },
                { "Right bush", "Plastic bottle" },
                { "Start rock", "Aluminium can" },
                { "East bank rock", "Plastic bottle" },
                { "West ground rock", "Hazardous container" },
                { "Second east bush", "Aluminium can" },
            };
            string bushGuid = UnityEditor.AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Level2/SearchBush.cs"
            );
            string itemGuid = UnityEditor.AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Interaction/TrashItem.cs"
            );
            Assert.That(bushGuid, Is.Not.Empty);
            Assert.That(itemGuid, Is.Not.Empty);
            int linked = 0;
            int empty = 0;
            for (int i = 0; i < scenes.Length; i++)
            {
                string yaml = File.ReadAllText(
                    Path.Combine(Application.dataPath, "_EcoQuest/Scenes", scenes[i] + ".unity")
                );
                var blocks = Regex
                    .Matches(yaml, @"(?ms)^--- !u!(\d+) &(-?\d+).*?(?=^--- !u!|\z)")
                    .Cast<Match>()
                    .ToDictionary(m => m.Groups[2].Value, m => m.Value);
                var bushes = blocks.Values.Where(b => b.Contains("guid: " + bushGuid)).ToArray();
                Assert.That(bushes.Length, Is.EqualTo(counts[i]), scenes[i]);
                foreach (string b in bushes)
                {
                    string owner = Regex
                        .Match(b, @"m_GameObject: \{fileID: (-?\d+)\}")
                        .Groups[1]
                        .Value;
                    Assert.That(blocks.ContainsKey(owner), Is.True, scenes[i]);
                    string name = Regex
                        .Match(blocks[owner], @"(?m)^  m_Name: (.*)$")
                        .Groups[1]
                        .Value.Trim();
                    string target = Regex
                        .Match(b, @"hiddenTrash: \{fileID: (-?\d+)\}")
                        .Groups[1]
                        .Value;
                    if (!expected.ContainsKey(name))
                    {
                        Assert.That(target, Is.EqualTo("0"), name);
                        empty++;
                        continue;
                    }
                    Assert.That(target, Is.Not.EqualTo("0"), name);
                    Assert.That(blocks.ContainsKey(target), Is.True, name);
                    string targetBlock = blocks[target];
                    Assert.That(
                        Regex.Match(targetBlock, @"(?m)^  m_Name: (.*)$").Groups[1].Value.Trim(),
                        Is.EqualTo(expected[name]),
                        name
                    );
                    Assert.That(
                        Regex.IsMatch(targetBlock, @"(?m)^  m_IsActive: 0\s*$"),
                        Is.True,
                        name
                    );
                    Assert.That(
                        blocks.Values.Any(c =>
                            c.Contains("guid: " + itemGuid)
                            && c.Contains("m_GameObject: {fileID: " + target + "}")
                        ),
                        Is.True,
                        name + " TrashItem"
                    );
                    expected.Remove(name);
                    linked++;
                }
            }
            Assert.That(expected, Is.Empty);
            Assert.That(linked, Is.EqualTo(6));
            Assert.That(empty, Is.EqualTo(8));
        }
    }
}
#endif
