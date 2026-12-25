#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    // Temporary identities only. Never registers/logs out an account or overwrites a real profile.
    [Category("UI_Progress")]
    public sealed class UIProgressTests
    {
        const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;
        const string Legacy = "EcoQuest.TrashCodex.v1", LegacyNotice = "EcoQuest.TrashCodex.Notified.v1";
        Type accountType, profileType, codexType, progressType, promptType, achievementType;
        string a, b, originalUser;
        object originalProfile, originalProfileFor, originalAccountData;
        bool originalLoaded, originalWrong, originalRespawn;
        object originalCodexAccount;
        string[] originalSeen, originalNotified;
        readonly Dictionary<FieldInfo, object> promptBackup = new Dictionary<FieldInfo, object>();
        readonly HashSet<string> ownedKeys = new HashSet<string>();
        readonly List<Object> ownedObjects = new List<Object>();
        readonly List<string> ownedProfilePaths = new List<string>();
        float oldTime;
        bool ownsState;
        GameObject root;
        static Type T(string name) => AppDomain.CurrentDomain.GetAssemblies().Select(x => x.GetType("EcoQuest." + name)).First(x => x != null);
        static FieldInfo Field(Type type, string name) { var f = type.GetField(name, F); Assert.That(f, Is.Not.Null, type.Name + "." + name); return f; }
        static object Get(Type t, string name, object target = null) => Field(t, name).GetValue(target);
        static void Put(Type t, string name, object value, object target = null) => Field(t, name).SetValue(target, value);
        static object Call(Type t, string method, object target = null, params object[] args)
        {
            var m = t.GetMethod(method, F); Assert.That(m, Is.Not.Null, t.Name + "." + method); return m.Invoke(target, args);
        }
        static V Prop<V>(Type t, string name, object target = null) => (V)t.GetProperty(name, F).GetValue(target);
        object Profile => Prop<object>(profileType, "Current");
        void Switch(string user)
        {
            Put(accountType, "<CurrentUser>k__BackingField", user);
            Put(profileType, "current", null); Put(profileType, "currentFor", null);
            // Prevent legacy migration from touching a real user's global keys in ordinary UI tests.
            ((HashSet<string>)Get(codexType, "seen")).Clear();
            ((HashSet<string>)Get(codexType, "notified")).Clear();
            Put(codexType, "loaded", true); Put(codexType, "account", user);
        }
        void ColdCodex()
        {
            if (PlayerPrefs.HasKey(Legacy) || PlayerPrefs.HasKey(LegacyNotice))
                Assert.Inconclusive("Legacy global codex exists. Migration/cold-load test needs a clean test environment; no legacy key was changed.");
            Put(codexType, "loaded", false);
        }
        void TrackAccount(string user)
        {
            foreach (string prefix in new[] { "EcoQuest.TrashCodex.v1.", "EcoQuest.TrashCodex.Notified.v1." })
            {
                string key = prefix + user; Assert.That(PlayerPrefs.HasKey(key), Is.False); ownedKeys.Add(key);
            }
            string path = (string)Call(profileType, "PathFor", null, user);
            Assert.That(File.Exists(path), Is.False, "Fresh unique test profile required");
            ownedProfilePaths.Add(path);
        }
        void TrackLevel(string user, string level)
        {
            foreach (string suffix in new[] { ".Sorted", ".Carried", ".Crates", ".WrongSort", ".Respawned", ".World" })
            {
                string key = "EcoQuest.LevelProgress." + user + "." + level + suffix;
                if (!ownedKeys.Contains(key)) Assert.That(PlayerPrefs.HasKey(key), Is.False);
                ownedKeys.Add(key);
            }
        }
        Object Item(string name)
        {
            var item = ScriptableObject.CreateInstance(T("TrashData")); ownedObjects.Add(item);
            Put(item.GetType(), "displayName", name, item); return item;
        }
        Array Items(params Object[] items)
        {
            var array = Array.CreateInstance(T("TrashData"), items.Length);
            for (int i = 0; i < items.Length; i++) array.SetValue(items[i], i);
            return array;
        }
        MonoBehaviour Panel(string name, params Object[] items)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.SetActive(false); go.transform.SetParent(root.transform, false);
            var panel = (MonoBehaviour)go.AddComponent(T(name));
            var font = Resources.Load<Font>("Settings/Fredoka-SemiBold"); Assert.That(font, Is.Not.Null);
            Put(panel.GetType(), "font", font, panel);
            if (name == "CodexBook") Put(panel.GetType(), "items", Items(items), panel);
            go.SetActive(true); return panel;
        }
        [SetUp] public void Before()
        {
            accountType = T("AccountManager"); profileType = T("PlayerProfile"); codexType = T("TrashCodex");
            progressType = T("LevelProgress"); promptType = T("LevelSavePrompt"); achievementType = T("Achievements");
            foreach (var m in Object.FindObjectsOfType<MonoBehaviour>())
                if (new[] { "Level1Game", "HomeMenu", "MapMenu", "LoginMenu", "CodexBook", "ProfilePanel", "AchievementsPanel" }.Contains(m.GetType().Name))
                    Assert.Inconclusive("Open an empty scene before UIProgressTests: " + m.name);
            if (Prop<bool>(T("LoadingScreen"), "Busy")) Assert.Inconclusive("Wait for scene loading to finish");
            a = "EQTest_" + Guid.NewGuid().ToString("N"); b = a + "_B";
            TrackAccount(a); TrackAccount(b);
            originalUser = (string)Get(accountType, "<CurrentUser>k__BackingField"); originalAccountData = Get(accountType, "data");
            originalProfile = Get(profileType, "current"); originalProfileFor = Get(profileType, "currentFor");
            originalLoaded = (bool)Get(codexType, "loaded"); originalCodexAccount = Get(codexType, "account");
            originalSeen = ((HashSet<string>)Get(codexType, "seen")).ToArray();
            originalNotified = ((HashSet<string>)Get(codexType, "notified")).ToArray();
            originalWrong = (bool)Get(achievementType, "wrongSort"); originalRespawn = (bool)Get(achievementType, "respawned");
            foreach (var f in promptType.GetFields(F).Where(f => f.IsStatic && !f.IsLiteral)) promptBackup[f] = f.GetValue(null);
            oldTime = Time.timeScale; ownsState = true;
            Switch(a); Call(promptType, "Clear"); Put(achievementType, "wrongSort", false); Put(achievementType, "respawned", false);
            root = new GameObject("Temporary UI progress test", typeof(RectTransform), typeof(Canvas));
            Time.timeScale = 1f;
        }
        [TearDown] public void After()
        {
            if (!ownsState) return;
            try
            {
                if (root != null) Object.DestroyImmediate(root);
                foreach (var item in ownedObjects) if (item != null) Object.DestroyImmediate(item);
                foreach (string key in ownedKeys) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                foreach (string path in ownedProfilePaths)
                    if (File.Exists(path)) File.Delete(path); // Exact paths proven absent before this fixture; no recursive deletion.
            }
            finally
            {
                Put(accountType, "<CurrentUser>k__BackingField", originalUser); Put(accountType, "data", originalAccountData);
                Put(profileType, "current", originalProfile); Put(profileType, "currentFor", originalProfileFor);
                Put(codexType, "loaded", originalLoaded); Put(codexType, "account", originalCodexAccount);
                var seen = (HashSet<string>)Get(codexType, "seen"); seen.Clear(); seen.UnionWith(originalSeen);
                var notified = (HashSet<string>)Get(codexType, "notified"); notified.Clear(); notified.UnionWith(originalNotified);
                Put(achievementType, "wrongSort", originalWrong); Put(achievementType, "respawned", originalRespawn);
                foreach (var entry in promptBackup) entry.Key.SetValue(null, entry.Value);
                Time.timeScale = oldTime; ownedObjects.Clear(); ownedKeys.Clear(); ownedProfilePaths.Clear(); promptBackup.Clear(); ownsState = false;
            }
        }

        [Test] public void UP_T01_ProfileRoundTripAndAccountIsolation()
        {
            Assert.That(Prop<string>(profileType, "DisplayName", Profile), Is.EqualTo("player"));
            Put(profileType, "displayName", "  Forest Friend  ", Profile);
            Put(profileType, "avatar", "Ashi_2", Profile); Put(profileType, "levelsCleared", 2, Profile);
            Call(profileType, "Save", Profile);
            Switch(b); Assert.That(Prop<string>(profileType, "DisplayName", Profile), Is.EqualTo("player"));
            Assert.That((int)Get(profileType, "levelsCleared", Profile), Is.EqualTo(0));
            Switch(a); Assert.That(Prop<string>(profileType, "DisplayName", Profile), Is.EqualTo("Forest Friend"));
            Assert.That((string)Get(profileType, "avatar", Profile), Is.EqualTo("Ashi_2"));
            Assert.That((int)Get(profileType, "levelsCleared", Profile), Is.EqualTo(2));
        }
        [TestCase("", "Tayin", 0), TestCase("Ashi_2", "Ashi", 2), TestCase("Tayin_-3", "Tayin", 0), TestCase("Tayin_99", "Tayin", 4)]
        public void UP_T02_AvatarParsingAndUnlockBoundaries(string id, string species, int tier)
        {
            var args = new object[] { id, null, 0 }; profileType.GetMethod("ParseAvatar").Invoke(null, args);
            Assert.That(args[1], Is.EqualTo(species)); Assert.That(args[2], Is.EqualTo(tier));
            Put(profileType, "levelsCleared", 2, Profile);
            var unlocked = profileType.GetMethod("IsUnlocked", new[] { typeof(int) });
            Assert.That((bool)unlocked.Invoke(Profile, new object[] { 2 }), Is.True);
            Assert.That((bool)unlocked.Invoke(Profile, new object[] { 3 }), Is.False);
        }
        [TestCase(false, false), TestCase(false, true), TestCase(true, false), TestCase(true, true)]
        public void UP_T03_AchievementAwardDecisionTable(bool wrong, bool respawn)
        {
            if (wrong) Call(achievementType, "WrongSort"); if (respawn) Call(achievementType, "Respawned");
            Call(achievementType, "LevelCleared", null, 2);
            Assert.That((int)Get(profileType, "clearMask", Profile), Is.EqualTo(2));
            Assert.That((int)Get(profileType, "perfectMask", Profile), Is.EqualTo(wrong ? 0 : 2));
            Assert.That((int)Get(profileType, "noRespawnMask", Profile), Is.EqualTo(respawn ? 0 : 2));
            Assert.That(Prop<int>(achievementType, "Count"), Is.EqualTo(1 + (wrong ? 0 : 1) + (respawn ? 0 : 1)));
            Assert.That((int)Get(profileType, "levelsCleared", Profile), Is.EqualTo(2));
            Switch(b); Assert.That(Prop<int>(achievementType, "Count"), Is.EqualTo(0));
            Switch(a); Assert.That((int)Get(profileType, "clearMask", Profile), Is.EqualTo(2));
        }
        [TestCase(0), TestCase(5)] public void UP_T04_InvalidAchievementLevelIsNoOp(int level)
        {
            Call(achievementType, "LevelCleared", null, level);
            Assert.That(Prop<int>(achievementType, "Count"), Is.EqualTo(0));
            Assert.That(File.Exists(ownedProfilePaths[0]), Is.False);
        }
        [Test] public void UP_T05_LevelProgressRoundTripLevelAndAccountIsolation()
        {
            string l1 = "Level1_AFreshBeginning", l2 = "Level2_WaterwayCleanup";
            TrackLevel(a, l1); TrackLevel(a, l2); TrackLevel(b, l1);
            Call(progressType, "Save", null, l1, new[] { "newspaper" }, new[] { "battery", "paper bag" },
                "crate-a|1|2", true, true, "{\"valid\":true}");
            var args = new object[] { l1, null, null, null, null, null, null };
            Assert.That((bool)progressType.GetMethod("Load").Invoke(null, args), Is.True);
            Assert.That((IEnumerable)args[1], Is.EqualTo(new[] { "newspaper" }));
            Assert.That((IEnumerable)args[2], Is.EqualTo(new[] { "battery", "paper bag" }));
            Assert.That(args[3], Is.EqualTo("crate-a|1|2"));
            Assert.That(args[4], Is.True);
            Assert.That(args[5], Is.True);
            Assert.That(args[6], Is.EqualTo("{\"valid\":true}"));
            args[0] = l2; Assert.That((bool)progressType.GetMethod("Load").Invoke(null, args), Is.False);
            Switch(b); args[0] = l1; Assert.That((bool)progressType.GetMethod("Load").Invoke(null, args), Is.False);
            Switch(a); Assert.That((bool)progressType.GetMethod("Load").Invoke(null, args), Is.True);
            Call(progressType, "Clear", null, l1);
            Assert.That((bool)progressType.GetMethod("Load").Invoke(null, args), Is.False);
            Assert.That((IEnumerable)args[1], Is.Empty); Assert.That((IEnumerable)args[2], Is.Empty);
        }
        [Test] public void UP_T06_SavePromptCapturesSnapshotWithoutPersisting()
        {
            string level = "Level2_WaterwayCleanup"; TrackLevel(a, level);
            var paper = Item("  Newspaper  "); var bottle = Item("Plastic Bottle");
            var sorted = Items(paper); var carried = Items(bottle);
            Call(promptType, "Begin", null, level, sorted, carried, "", true, true, "{\"valid\":true}");
            Assert.That(Prop<bool>(promptType, "HasPending"), Is.True);
            Put(paper.GetType(), "displayName", "changed", paper); sorted.SetValue(null, 0);
            Assert.That((string)Get(promptType, "sorted"), Is.EqualTo("newspaper"));
            Assert.That((string)Get(promptType, "carried"), Is.EqualTo("plastic bottle"));
            Assert.That(Get(promptType, "wrongSort"), Is.True);
            Assert.That(Get(promptType, "respawned"), Is.True);
            Assert.That(Get(promptType, "world"), Is.EqualTo("{\"valid\":true}"));
            Assert.That(PlayerPrefs.HasKey("EcoQuest.LevelProgress." + a + "." + level + ".Sorted"), Is.False,
                "Opening the save prompt must not commit progress");
            Call(promptType, "Clear"); Assert.That(Prop<bool>(promptType, "HasPending"), Is.False);
            Assert.That(Get(promptType, "sorted"), Is.Null); Assert.That(Get(promptType, "carried"), Is.Null);
        }
        [Test] public void UP_T07_CodexColdLoadAndAccountIsolation()
        {
            var paper = Item("Newspaper");
            Assert.That((bool)Call(codexType, "Unlock", null, paper), Is.True);
            Assert.That((bool)Call(codexType, "Unlock", null, paper), Is.False);
            ColdCodex(); Assert.That((bool)Call(codexType, "IsUnlocked", null, paper), Is.True);
            Switch(b); ColdCodex(); Assert.That((bool)Call(codexType, "IsUnlocked", null, paper), Is.False);
            Switch(a); ColdCodex(); Assert.That((bool)Call(codexType, "IsUnlocked", null, paper), Is.True);
        }
        [Test] public void UP_T08_CodexNotificationIsPersistentAndAccountScoped()
        {
            var paper = Item("Newspaper"); Call(codexType, "Unlock", null, paper);
            Assert.That((bool)Call(codexType, "IsNew", null, paper), Is.True);
            Call(codexType, "MarkNotified", null, paper);
            Assert.That((bool)Call(codexType, "IsNew", null, paper), Is.False);
            ColdCodex(); Assert.That((bool)Call(codexType, "IsNew", null, paper), Is.False);
            Switch(b); Call(codexType, "Unlock", null, paper);
            Assert.That((bool)Call(codexType, "IsNew", null, paper), Is.True);
        }
        [Test] public void UP_T09_EmptyBookHasNoPageBeyondBoundaries()
        {
            var book = Panel("CodexBook"); Call(book.GetType(), "Open", book);
            Assert.That(((Button)Get(book.GetType(), "prevBtn", book)).interactable, Is.False);
            Assert.That(((Button)Get(book.GetType(), "nextBtn", book)).interactable, Is.False);
            Call(book.GetType(), "Prev", book); Call(book.GetType(), "Next", book);
            Assert.That((int)Get(book.GetType(), "spread", book), Is.EqualTo(0));
            Call(book.GetType(), "Close", book);
            Assert.That(((GameObject)Get(book.GetType(), "root", book)).activeSelf, Is.False);
        }
        [UnityTest] public IEnumerator UP_T10_BookRapidNextCloseReopenAndPausedTurn()
        {
            var items = Enumerable.Range(0, 12).Select(i => Item("Test item " + i)).ToArray();
            var book = Panel("CodexBook", items); Call(book.GetType(), "Open", book); Time.timeScale = 0f;
            Call(book.GetType(), "Next", book); Call(book.GetType(), "Next", book);
            Assert.That((bool)Get(book.GetType(), "busy", book), Is.True);
            float end = Time.realtimeSinceStartup + 3f;
            while ((bool)Get(book.GetType(), "busy", book) && Time.realtimeSinceStartup < end) yield return null;
            Assert.That((bool)Get(book.GetType(), "busy", book), Is.False, "Turn must finish while paused");
            Assert.That((int)Get(book.GetType(), "spread", book), Is.EqualTo(1), "Rapid Next must advance only once");
            Assert.That(((Button)Get(book.GetType(), "nextBtn", book)).interactable, Is.False);
            Call(book.GetType(), "Prev", book); Call(book.GetType(), "Close", book); Call(book.GetType(), "Open", book);
            yield return new WaitForSecondsRealtime(.7f);
            Assert.That((int)Get(book.GetType(), "spread", book), Is.EqualTo(0));
            Assert.That((bool)Get(book.GetType(), "busy", book), Is.False);
            Assert.That(((RectTransform)Get(book.GetType(), "flip", book)).gameObject.activeSelf, Is.False);
        }
        [Test] public void UP_T11_ProfileCancelBlankSaveAndLockedAvatar()
        {
            var panel = Panel("ProfilePanel"); Call(panel.GetType(), "Open", panel);
            string before = (string)Get(profileType, "avatar", Profile);
            Call(panel.GetType(), "PickAvatar", panel, "Ashi", 4);
            Assert.That((string)Get(panel.GetType(), "editAvatar", panel), Is.EqualTo(before));
            var input = (InputField)Get(panel.GetType(), "nameInput", panel); input.text = "   ";
            Call(panel.GetType(), "Save", panel);
            Assert.That((bool)Get(profileType, "profileSaved", Profile), Is.False);
            Assert.That(File.Exists(ownedProfilePaths[0]), Is.False);
            input.text = "Unsaved display name"; Call(panel.GetType(), "Close", panel);
            Call(panel.GetType(), "Open", panel);
            Assert.That(input.text, Is.EqualTo("player"), "Unsaved edits must not become profile data");
        }
        [Test] public void UP_T13_ProfileSavePersistsEditsAndRaisesSavedOnce()
        {
            var panel = Panel("ProfilePanel"); Call(panel.GetType(), "Open", panel);
            int events = 0; Action onSaved = () => events++;
            panel.GetType().GetEvent("Saved").AddEventHandler(panel, onSaved);
            ((InputField)Get(panel.GetType(), "nameInput", panel)).text = "  player  ";
            Call(panel.GetType(), "PickAvatar", panel, "Ashi", 0);
            Call(panel.GetType(), "PickGender", panel, 1); Call(panel.GetType(), "ChangeAge", panel, 1);
            Call(panel.GetType(), "Save", panel);
            Assert.That(events, Is.EqualTo(1)); Assert.That((bool)Get(profileType, "profileSaved", Profile), Is.True);
            Switch(a);
            Assert.That((string)Get(profileType, "displayName", Profile), Is.EqualTo("player"));
            Assert.That((string)Get(profileType, "avatar", Profile), Is.EqualTo("Ashi_0"));
            Assert.That((string)Get(profileType, "gender", Profile), Is.EqualTo("Girl"));
            Assert.That((int)Get(profileType, "age", Profile), Is.EqualTo(6));
        }
        [Test] public void UP_T14_HomeCodexButtonOpensRealBook()
        {
            Put(profileType, "seenHomeTutorial", true, Profile);
            var book = Panel("CodexBook");
            var go = new GameObject("Controlled Home", typeof(RectTransform)); go.SetActive(false); go.transform.SetParent(root.transform, false);
            var home = (MonoBehaviour)go.AddComponent(T("HomeMenu")); home.enabled = false;
            var buttonGo = new GameObject("Codex button", typeof(RectTransform), typeof(Image), typeof(Button));
            buttonGo.transform.SetParent(go.transform, false);
            Put(home.GetType(), "codexBook", book, home); Put(home.GetType(), "codexButton", buttonGo.GetComponent<Button>(), home);
            go.SetActive(true); Call(home.GetType(), "Start", home);
            Assert.That(((GameObject)Get(book.GetType(), "root", book)).activeSelf, Is.False);
            buttonGo.GetComponent<Button>().onClick.Invoke();
            Assert.That(((GameObject)Get(book.GetType(), "root", book)).activeSelf, Is.True);
            Call(book.GetType(), "Close", book);
            Assert.That(((GameObject)Get(book.GetType(), "root", book)).activeSelf, Is.False);
        }
        [Test] public void UP_T12_AchievementPanelClosesAndReopensOnIntroduction()
        {
            var panel = Panel("AchievementsPanel"); Call(panel.GetType(), "Open", panel);
            Assert.That((int)Get(panel.GetType(), "spread", panel), Is.EqualTo(0));
            Call(panel.GetType(), "Close", panel);
            Assert.That(((GameObject)Get(panel.GetType(), "root", panel)).activeSelf, Is.False);
            Call(panel.GetType(), "Open", panel);
            Assert.That((int)Get(panel.GetType(), "spread", panel), Is.EqualTo(0));
            Assert.That((bool)Get(panel.GetType(), "busy", panel), Is.False);
        }

        [Test] public void UP_T15_ResetAttemptClearsFailureFlagsForFreshRun()
        {
            Call(achievementType, "WrongSort");
            Call(achievementType, "Respawned");
            Assert.That(Prop<bool>(achievementType, "WrongSortHappened"), Is.True);
            Assert.That(Prop<bool>(achievementType, "RespawnedHappened"), Is.True);

            Call(achievementType, "ResetAttempt");
            Assert.That(Prop<bool>(achievementType, "WrongSortHappened"), Is.False);
            Assert.That(Prop<bool>(achievementType, "RespawnedHappened"), Is.False);

            Call(achievementType, "LevelCleared", null, 1);
            Assert.That((int)Get(profileType, "perfectMask", Profile), Is.EqualTo(1));
            Assert.That((int)Get(profileType, "noRespawnMask", Profile), Is.EqualTo(1));
        }
    }
}
#endif
