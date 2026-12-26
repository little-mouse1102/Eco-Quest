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
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    [Category("UI_Flow")]
    public sealed class UIFlowTests
    {
        const BindingFlags F =
            BindingFlags.Instance
            | BindingFlags.Static
            | BindingFlags.Public
            | BindingFlags.NonPublic;
        const string Scenes = "Assets/_EcoQuest/Scenes/";
        static readonly string[] Levels =
        {
            "Level1_AFreshBeginning",
            "Level2_WaterwayCleanup",
            "Level3_TidalCavern",
            "Level4_Stoneworks",
        };
        static readonly string[] Pages =
        {
            "Login",
            "Home",
            "Map",
            "Loading",
            "Saving",
            "Victory",
            "Ending",
            "Level1_AFreshBeginning",
            "Level2_WaterwayCleanup",
            "Level3_TidalCavern",
            "Level4_Stoneworks",
        };
        GameObject root;
        MonoBehaviour game;
        MonoBehaviour player;
        MonoBehaviour interactor;
        float oldTime;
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

        static Type T(string name) =>
            AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + name))
                .First(t => t != null);

        static FieldInfo Field(object o, string name)
        {
            var f = o.GetType().GetField(name, F);
            Assert.That(f, Is.Not.Null, name);
            return f;
        }

        static void Put(object o, string name, object value) => Field(o, name).SetValue(o, value);

        static V Get<V>(object o, string name) => (V)Field(o, name).GetValue(o);

        static object Call(object o, string name, params object[] args)
        {
            var m = o.GetType().GetMethod(name, F);
            Assert.That(m, Is.Not.Null, name);
            return m.Invoke(o, args);
        }

        GameObject Child(string name, params Type[] components)
        {
            var go = new GameObject(name, components);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        void Lesson(bool paused)
        {
            Put(
                game,
                "lesson",
                Enum.Parse(Field(game, "lesson").FieldType, paused ? "Basics" : "None")
            );
        }

        [SetUp]
        public void Before()
        {
            oldTime = Time.timeScale;
            var codex = T("TrashCodex");
            var tutorial = T("Level1Game");
            oldSeen = ((HashSet<string>)codex.GetField("seen", F).GetValue(null)).ToArray();
            oldNotified = ((HashSet<string>)codex.GetField("notified", F).GetValue(null)).ToArray();
            oldLoaded = (bool)codex.GetField("loaded", F).GetValue(null);
            oldAccount = (string)codex.GetField("account", F).GetValue(null);
            oldHasAttempt = (bool)codex.GetField("hasAttempt", F).GetValue(null);
            oldAttemptSeen = (string)codex.GetField("attemptSeen", F).GetValue(null);
            oldAttemptNotified = (string)codex.GetField("attemptNotified", F).GetValue(null);
            oldAttemptAccount = (string)codex.GetField("attemptAccount", F).GetValue(null);
            oldTutorialFlags = (int[])tutorial.GetField("attemptTutorialFlags", F).GetValue(null);
            oldTutorialUser = (string)tutorial.GetField("attemptTutorialUser", F).GetValue(null);
            oldHasTutorialAttempt = (bool)tutorial.GetField("hasTutorialAttempt", F).GetValue(null);
            codexStateSaved = true;
            foreach (var m in Object.FindObjectsOfType<MonoBehaviour>())
                if (m.GetType() == T("Level1Game") || m.GetType() == T("HelpPanel"))
                    Assert.Inconclusive(
                        "Run UIFlowTests from an empty scene; existing live UI/game found: "
                            + m.name
                    );
            Assert.That(
                (bool)T("LoadingScreen").GetProperty("Busy").GetValue(null),
                Is.False,
                "Do not run during a scene transition"
            );
            root = new GameObject("UI flow controlled fixture");
            root.SetActive(false);
        }

        [TearDown]
        public void After()
        {
            try
            {
                if (root != null)
                    Object.DestroyImmediate(root);
            }
            finally
            {
                Time.timeScale = oldTime;
                if (codexStateSaved)
                {
                    RestoreCodexAndTutorialState();
                    codexStateSaved = false;
                }
            }
        }

        void RestoreCodexAndTutorialState()
        {
            var codex = T("TrashCodex");
            var seen = (HashSet<string>)codex.GetField("seen", F).GetValue(null);
            seen.Clear();
            seen.UnionWith(oldSeen);
            var notified = (HashSet<string>)codex.GetField("notified", F).GetValue(null);
            notified.Clear();
            notified.UnionWith(oldNotified);
            codex.GetField("loaded", F).SetValue(null, oldLoaded);
            codex.GetField("account", F).SetValue(null, oldAccount);
            codex.GetField("hasAttempt", F).SetValue(null, oldHasAttempt);
            codex.GetField("attemptSeen", F).SetValue(null, oldAttemptSeen);
            codex.GetField("attemptNotified", F).SetValue(null, oldAttemptNotified);
            codex.GetField("attemptAccount", F).SetValue(null, oldAttemptAccount);
            var tutorial = T("Level1Game");
            tutorial.GetField("attemptTutorialFlags", F).SetValue(null, oldTutorialFlags);
            tutorial.GetField("attemptTutorialUser", F).SetValue(null, oldTutorialUser);
            tutorial.GetField("hasTutorialAttempt", F).SetValue(null, oldHasTutorialAttempt);
        }

        void BuildLevel(int level)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_EcoQuest/Prefabs/Player.prefab"
            );
            Assert.That(prefab, Is.Not.Null);
            var p = Object.Instantiate(prefab, root.transform);
            foreach (var b in p.GetComponentsInChildren<MonoBehaviour>(true))
                b.enabled = false;
            foreach (var a in p.GetComponentsInChildren<Animator>(true))
                a.enabled = false;
            p.GetComponent<Rigidbody2D>().simulated = false;
            player = (MonoBehaviour)p.GetComponent(T("PlayerController"));
            interactor = (MonoBehaviour)p.GetComponent(T("PlayerInteractor"));
            var camera = Child("Fixture camera", typeof(Camera)).GetComponent<Camera>();
            camera.enabled = false;
            game = (MonoBehaviour)Child("Fixture level manager").AddComponent(T("Level1Game"));
            Put(game, "Player", player);
            Put(game, "levelCamera", camera);
            var cfg = AssetDatabase.LoadAssetAtPath(
                "Assets/_EcoQuest/Data/" + Levels[level - 1] + ".asset",
                T("LevelConfig")
            );
            Assert.That(cfg, Is.Not.Null);
            Put(game, "config", cfg);
            Put(game, "showUnlockCards", false);
            Lesson(false);
            game.enabled = false;
            root.SetActive(true);
            foreach (var cameraInFixture in root.GetComponentsInChildren<Camera>(true))
                cameraInFixture.enabled = false;
        }

        void Controls(bool active, string evidence)
        {
            Assert.That(player.enabled, Is.EqualTo(active), "Player: " + evidence);
            Assert.That(interactor.enabled, Is.EqualTo(active), "Interactor: " + evidence);
        }

        // Covers: enabled build scenes and their navigation destinations.
        [Test]
        public void UI_T01_NavigationDestinationsAreEnabledBuildScenes()
        {
            var enabled = EditorBuildSettings
                .scenes.Where(s => s.enabled)
                .Select(s => s.path)
                .ToArray();
            foreach (string page in Pages)
            {
                string path = Scenes + page + ".unity";
                Assert.That(File.Exists(path), Is.True, path);
                Assert.That(
                    enabled,
                    Does.Contain(path),
                    "Destination missing from enabled Build Settings: " + page
                );
            }
            Assert.That(
                enabled.Select(Path.GetFileNameWithoutExtension).Distinct().Count(),
                Is.EqualTo(enabled.Length),
                "Scene-name navigation requires unambiguous build scene names"
            );
            Assert.That(Path.GetFileNameWithoutExtension(enabled[0]), Is.EqualTo("Login"));
            AssertField("Login", "nextScene", "Home");
            AssertField("Home", "mapScene", "Map");
            AssertField("Map", "homeScene", "Home");
            for (int i = 0; i < 4; i++)
                AssertField(Levels[i], "nextScene", i < 3 ? Levels[i + 1] : "");
            var map = File.ReadAllText(Scenes + "Map.unity");
            var routes = Regex.Match(map, @"(?m)^  levelScenes:\r?\n((?:  - [^\r\n]+\r?\n)+)");
            Assert.That(routes.Success, Is.True, "Map level scene list");
            var actual = Regex
                .Matches(routes.Groups[1].Value, @"(?m)^  - ([^\r\n]+)")
                .Cast<Match>()
                .Select(m => m.Groups[1].Value.Trim())
                .ToArray();
            Assert.That(actual, Is.EqualTo(Levels), "Map destinations must follow L1 to L4");
        }

        static void AssertField(string page, string field, string expected)
        {
            var matches = Regex.Matches(
                File.ReadAllText(Scenes + page + ".unity"),
                @"(?m)^  " + field + @":[ \t]*([^\r\n]*)"
            );
            Assert.That(matches.Count, Is.EqualTo(1), page + "/" + field);
            Assert.That(
                matches[0].Groups[1].Value.Trim(),
                Is.EqualTo(expected),
                page + "/" + field
            );
        }

        // Covers: all overlay control combinations.
        [TestCase(1), TestCase(2), TestCase(3), TestCase(4)]
        public void UI_T03_AllOverlayControlCombinations(int level)
        {
            BuildLevel(level);
            for (int mask = 0; mask < 64; mask++)
            {
                bool pause = (mask & 1) != 0;
                bool guide = (mask & 2) != 0;
                bool settings = (mask & 4) != 0;
                bool lesson = (mask & 8) != 0;
                bool complete = (mask & 16) != 0;
                bool tide = (mask & 32) != 0;
                Put(game, "paused", pause);
                Put(game, "guideOpen", guide);
                Put(game, "complete", complete);
                Put(game, "waitingForTide", tide);
                Lesson(lesson);
                Call(game, "SetSettingsOpen", settings);
                Controls(mask == 0, "L" + level + " blocker mask=" + mask);
                bool frozen = pause || guide || settings || lesson || complete;
                Assert.That(Time.timeScale, Is.EqualTo(frozen ? 0f : 1f), "mask=" + mask);
                Call(game, "SetSettingsOpen", false);
                Controls(
                    !(pause || guide || lesson || complete || tide),
                    "closing settings mask=" + mask
                );
            }
            Put(game, "complete", false);
            Put(game, "waitingForTide", false);
            Lesson(false);
            Call(game, "ToggleOverlay", false, false);
            Controls(true, "all blockers cleared");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        // Covers: actual settings panel preserves underlying pause.
        [Test]
        public void UI_T04_ActualSettingsPanelPreservesUnderlyingPause()
        {
            BuildLevel(4);
            var settings = (MonoBehaviour)Child("Test settings").AddComponent(T("SettingsPanel"));
            settings.enabled = false;
            var dim = Get<GameObject>(settings, "dim");
            Call(game, "ToggleOverlay", true, false);
            Call(settings, "Open");
            Call(settings, "Open");
            Assert.That(dim.activeSelf, Is.True);
            Controls(false, "settings open over pause");
            Call(settings, "Close");
            Call(settings, "Close");
            Assert.That(dim.activeSelf, Is.False);
            Controls(false, "pause remains after closing settings");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Call(game, "ToggleOverlay", false, false);
            Controls(true, "resume pause");
            Call(settings, "Open");
            Controls(false, "settings alone");
            Call(settings, "Close");
            Controls(true, "settings alone closed");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        // Covers: completion allows settings without enabling controls.
        [Test]
        public void UI_T05_CompletionAllowsSettingsWithoutEnablingControls()
        {
            BuildLevel(4);
            var settings = (MonoBehaviour)Child("Test settings").AddComponent(T("SettingsPanel"));
            settings.enabled = false;
            Put(game, "complete", true);
            Call(game, "ToggleOverlay", false, false);
            float frozenTime = Time.timeScale;
            Call(settings, "Open");
            Assert.That(Get<GameObject>(settings, "dim").activeSelf, Is.True);
            Controls(false, "completed game");
            Assert.That(Time.timeScale, Is.EqualTo(frozenTime));
            Call(settings, "Close");
            Assert.That(Get<GameObject>(settings, "dim").activeSelf, Is.False);
            Controls(false, "completed game after closing settings");
            Assert.That(Time.timeScale, Is.EqualTo(frozenTime));
        }

        // Covers: help repeated open close restores previous time.
        [TestCase(0f), TestCase(.5f), TestCase(1f)]
        public void UI_T06_HelpRepeatedOpenCloseRestoresPreviousTime(float before)
        {
            var help = (MonoBehaviour)Child("Test help").AddComponent(T("HelpPanel"));
            Put(help, "panel", Child("Help card", typeof(RectTransform)).transform);
            Put(help, "dim", Child("Help dim"));
            Put(help, "popTime", 0f);
            root.SetActive(true);
            Time.timeScale = before;
            Call(help, "Open");
            Call(help, "Open");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(Get<RectTransform>(help, "panel").gameObject.activeSelf, Is.True);
            Call(help, "Close");
            Call(help, "Close");
            Assert.That(
                Time.timeScale,
                Is.EqualTo(before),
                "Must restore the previous speed exactly"
            );
            Assert.That(Get<RectTransform>(help, "panel").gameObject.activeSelf, Is.False);
            Call(help, "Open");
            help.enabled = false;
            Assert.That(
                Time.timeScale,
                Is.EqualTo(before),
                "Disabling an open help panel must release its pause"
            );
        }

        // Covers: help animation finishes while paused.
        [UnityTest]
        public IEnumerator UI_T07_HelpAnimationFinishesWhilePaused()
        {
            var help = (MonoBehaviour)Child("Test help").AddComponent(T("HelpPanel"));
            Put(help, "panel", Child("Help card", typeof(RectTransform)).transform);
            Put(help, "dim", Child("Help dim"));
            Put(help, "popTime", .05f);
            root.SetActive(true);
            Time.timeScale = 1f;
            Call(help, "Open");
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(Get<RectTransform>(help, "panel").localScale, Is.EqualTo(Vector3.one));
            Call(help, "Close");
            yield return new WaitForSecondsRealtime(.15f);
            Assert.That(Get<RectTransform>(help, "panel").gameObject.activeSelf, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        // Covers: overlay mouse clicks do not change inventory selection.
        [Test]
        public void UI_T09_OverlayMouseClicksDoNotChangeInventorySelection()
        {
            BuildLevel(4);
            var bag = player.GetComponent(T("Inventory"));
            var item = ScriptableObject.CreateInstance(T("TrashData"));
            try
            {
                ((IList)Field(bag, "items").GetValue(bag)).Add(item);
                for (int blocker = 0; blocker < 5; blocker++)
                {
                    Put(game, "paused", blocker == 0);
                    Put(game, "guideOpen", blocker == 1);
                    Put(game, "settingsOpen", blocker == 2);
                    Put(game, "complete", blocker == 3);
                    Lesson(blocker == 4);
                    Put(game, "selected", null);
                    var click = new Event
                    {
                        type = EventType.MouseDown,
                        button = 0,
                        mousePosition = new Vector2(5, 5),
                    };
                    Call(game, "TrySelectInventorySlot", 0, new Rect(0, 0, 10, 10), click);
                    Assert.That(
                        Get<Object>(game, "selected"),
                        Is.Null,
                        "Overlay blocker=" + blocker
                    );
                    Assert.That(
                        click.type,
                        Is.EqualTo(EventType.MouseDown),
                        "Blocked overlay must not consume a bag click"
                    );
                }
            }
            finally
            {
                Object.DestroyImmediate(item);
            }
        }

        // Covers: confirmation buttons cancel or confirm without logging out.
        [Test]
        public void UI_T10_ConfirmationButtonsCancelOrConfirmWithoutLoggingOut()
        {
            BuildLevel(4);
            var settings = (MonoBehaviour)Child("Test settings").AddComponent(T("SettingsPanel"));
            settings.enabled = false;
            Call(settings, "Open");
            int calls = 0;
            UnityEngine.Events.UnityAction harmlessAction = () => calls++;
            var confirm = Get<GameObject>(settings, "confirm");
            Call(settings, "Ask", "Controlled confirmation?", harmlessAction);
            Button no = confirm
                .GetComponentsInChildren<Text>(true)
                .Single(t => t.text == "No")
                .GetComponentInParent<Button>();
            Button yes = confirm
                .GetComponentsInChildren<Text>(true)
                .Single(t => t.text == "Yes")
                .GetComponentInParent<Button>();
            no.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(0));
            Assert.That(confirm.activeSelf, Is.False);
            Assert.That(Get<GameObject>(settings, "dim").activeSelf, Is.True);
            Controls(false, "cancel returns to settings");
            Call(settings, "Ask", "Controlled confirmation?", harmlessAction);
            yes.onClick.Invoke();
            Assert.That(calls, Is.EqualTo(1));
            Assert.That(confirm.activeSelf, Is.False);
            Call(settings, "Close");
            Controls(true, "close after confirmation");
        }

        // Covers: locked map stop does not navigate.
        [
            TestCase(0, 1),
            TestCase(0, 2),
            TestCase(0, 3),
            TestCase(1, 2),
            TestCase(1, 3),
            TestCase(2, 3)
        ]
        public void UI_T08_LockedMapStopDoesNotNavigate(int cleared, int index)
        {
            var map = (MonoBehaviour)Child("Controlled map").AddComponent(T("MapMenu"));
            Put(map, "cleared", cleared);
            string scene = SceneManager.GetActiveScene().path;
            Call(map, "OnStop", index);
            Assert.That(SceneManager.GetActiveScene().path, Is.EqualTo(scene));
            Assert.That((bool)T("LoadingScreen").GetProperty("Busy").GetValue(null), Is.False);
        }
    }
}
#endif
