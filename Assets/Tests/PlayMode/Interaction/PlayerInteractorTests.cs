#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace EcoQuest.Tests
{
    public sealed class PlayerInteractorTests
    {
        const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        const BindingFlags SF = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        const float Radius = 1.02f;
        static readonly string[] Levels =
        {
            "Level1_AFreshBeginning",
            "Level2_WaterwayCleanup",
            "Level3_TidalCavern",
            "Level4_Stoneworks",
        };
        Type playerType;
        Type interactorType;
        Type bagType;
        Type trashType;
        Type crateType;
        Type rockType;
        Type configType;
        Type gameType;
        Type codexType;
        string codexKey;
        string notifiedKey;
        GameObject root;
        GameObject playerGo;
        MonoBehaviour player;
        MonoBehaviour interactor;
        MonoBehaviour bag;
        MonoBehaviour lessonCandidate;
        Rigidbody2D body;
        BoxCollider2D shape;
        Transform origin;
        Object config;
        Object[] assets;
        readonly List<Object> clones = new List<Object>();
        HashSet<string> seen;
        HashSet<string> notified;
        string[] oldSeen;
        string[] oldNotified;
        string prefValue;
        string notifiedValue;
        bool oldLoaded;
        bool prefExisted;
        bool notifiedExisted;
        string oldAccount;
        bool oldHasAttempt;
        string oldAttemptSeen;
        string oldAttemptNotified;
        string oldAttemptAccount;
        int[] oldTutorialFlags;
        string oldTutorialUser;
        bool oldHasTutorialAttempt;
        bool ownsCodex;
        bool ownsMode;
        SimulationMode2D oldMode;
        float oldTime;
        int ground;
        int interactable;

        sealed class Target
        {
            public GameObject Root;
            public GameObject Hidden;
            public MonoBehaviour C;
            public BoxCollider2D Hit;
            public BoxCollider2D Solid;
            public Rigidbody2D Body;
            public Object Data;
        }

        static Type TypeOf(string n)
        {
            var t = AppDomain
                .CurrentDomain.GetAssemblies()
                .Select(a => a.GetType("EcoQuest." + n))
                .FirstOrDefault(x => x != null);
            Assert.That(t, Is.Not.Null, n);
            return t;
        }

        static FieldInfo Field(object o, string n)
        {
            for (Type t = o.GetType(); t != null; t = t.BaseType)
            {
                var f = t.GetField(n, F | BindingFlags.DeclaredOnly);
                if (f != null)
                    return f;
            }
            Assert.Fail(n);
            return null;
        }

        static T Read<T>(object o, string n) => (T)Field(o, n).GetValue(o);

        static void Write(object o, string n, object v) => Field(o, n).SetValue(o, v);

        static T Prop<T>(object o, string n) => (T)o.GetType().GetProperty(n, F).GetValue(o);

        static object Call(object o, string n, params object[] a)
        {
            var m = o.GetType().GetMethod(n, F);
            Assert.That(m, Is.Not.Null, n);
            return m.Invoke(o, a);
        }

        static string[] Docs(int l) =>
            Regex.Split(
                File.ReadAllText("Assets/_EcoQuest/Scenes/" + Levels[l - 1] + ".unity"),
                @"(?=^--- !u!)",
                RegexOptions.Multiline
            );

        static string Val(string d, string n)
        {
            var m = Regex.Match(d, @"^  " + Regex.Escape(n) + @": *(.*)$", RegexOptions.Multiline);
            Assert.That(m.Success, Is.True, n);
            return m.Groups[1].Value.Trim();
        }

        static string Ref(string v) => Regex.Match(v, @"fileID: (-?\d+)").Groups[1].Value;

        static string Doc(string[] d, string id) =>
            d.Single(x => Regex.IsMatch(x, @"^--- !u!\d+ &" + id + @"(?:\s|$)"));

        static string Comp(string[] d, string o, int t) =>
            d.Single(x =>
                x.StartsWith("--- !u!" + t + " ")
                && Regex.IsMatch(
                    x,
                    @"^  m_GameObject: \{fileID: " + o + @"\}",
                    RegexOptions.Multiline
                )
            );

        static string Script(string[] d, string p)
        {
            string g = AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/" + p);
            Assert.That(g, Is.Not.Empty);
            return d.Single(x =>
                Regex.IsMatch(x, @"^  m_Script: .*guid: " + g + @"\b", RegexOptions.Multiline)
            );
        }

        static float Num(string s) => float.Parse(s, CultureInfo.InvariantCulture);

        static Vector3 XYZ(string s)
        {
            var m = Regex.Match(s, @"x: ([-.\d]+), y: ([-.\d]+)(?:, z: ([-.\d]+))?");
            Assert.That(m.Success, Is.True, s);
            return new Vector3(
                Num(m.Groups[1].Value),
                Num(m.Groups[2].Value),
                m.Groups[3].Success ? Num(m.Groups[3].Value) : 0
            );
        }

        [SetUp]
        public void SetUp()
        {
            playerType = TypeOf("PlayerController");
            interactorType = TypeOf("PlayerInteractor");
            bagType = TypeOf("Inventory");
            trashType = TypeOf("TrashItem");
            crateType = TypeOf("FloatingCrate");
            rockType = TypeOf("SearchBush");
            configType = TypeOf("LevelConfig");
            gameType = TypeOf("Level1Game");
            codexType = TypeOf("TrashCodex");
            codexKey = (string)codexType.GetProperty("PrefsKey", SF).GetValue(null);
            notifiedKey = (string)codexType.GetProperty("NotifiedKey", SF).GetValue(null);
            Assert.That(codexKey, Is.Not.Empty);
            Assert.That(notifiedKey, Is.Not.Empty);
            foreach (var c in Resources.FindObjectsOfTypeAll<Collider2D>())
                if (
                    c.gameObject.scene.IsValid()
                    && c.gameObject.scene.isLoaded
                    && c.isActiveAndEnabled
                )
                    Assert.Inconclusive("Run from empty scene: " + c.name);
            foreach (var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if (
                    (m.GetType() == gameType || m.GetType() == bagType)
                    && m.gameObject.scene.IsValid()
                    && m.gameObject.scene.isLoaded
                )
                    Assert.Inconclusive("Run from empty scene: " + m.name);
            ground = LayerMask.NameToLayer("Ground");
            interactable = LayerMask.NameToLayer("Interactable");
            Assert.That(ground, Is.GreaterThanOrEqualTo(0));
            Assert.That(interactable, Is.GreaterThanOrEqualTo(0));
            Assert.That(Physics2D.queriesHitTriggers, Is.True);
            if (
                File.Exists(
                    Path.Combine(
                        Application.temporaryCachePath,
                        "EcoQuest.WasteSortingTests.PrefsBackup.json"
                    )
                )
                || File.Exists(
                    Path.Combine(
                        Application.temporaryCachePath,
                        "EcoQuest.InventoryTests.CodexBackup.json"
                    )
                )
            )
                Assert.Inconclusive("Recover existing preference backup first.");
            seen = (HashSet<string>)codexType.GetField("seen", SF).GetValue(null);
            notified = (HashSet<string>)codexType.GetField("notified", SF).GetValue(null);
            oldSeen = seen.ToArray();
            oldNotified = notified.ToArray();
            oldLoaded = (bool)codexType.GetField("loaded", SF).GetValue(null);
            oldAccount = (string)codexType.GetField("account", SF).GetValue(null);
            oldHasAttempt = (bool)codexType.GetField("hasAttempt", SF).GetValue(null);
            oldAttemptSeen = (string)codexType.GetField("attemptSeen", SF).GetValue(null);
            oldAttemptNotified = (string)codexType.GetField("attemptNotified", SF).GetValue(null);
            oldAttemptAccount = (string)codexType.GetField("attemptAccount", SF).GetValue(null);
            oldTutorialFlags = (int[])gameType.GetField("attemptTutorialFlags", SF).GetValue(null);
            oldTutorialUser = (string)gameType.GetField("attemptTutorialUser", SF).GetValue(null);
            oldHasTutorialAttempt = (bool)
                gameType.GetField("hasTutorialAttempt", SF).GetValue(null);
            prefExisted = PlayerPrefs.HasKey(codexKey);
            prefValue = PlayerPrefs.GetString(codexKey, "");
            notifiedExisted = PlayerPrefs.HasKey(notifiedKey);
            notifiedValue = PlayerPrefs.GetString(notifiedKey, "");
            string who = (string)codexType.GetProperty("Who", SF).GetValue(null);
            ownsCodex = true;
            seen.Clear();
            notified.Clear();
            codexType.GetField("loaded", SF).SetValue(null, true);
            codexType.GetField("account", SF).SetValue(null, who);
            codexType.GetField("hasAttempt", SF).SetValue(null, false);
            codexType.GetField("attemptSeen", SF).SetValue(null, null);
            codexType.GetField("attemptNotified", SF).SetValue(null, null);
            codexType.GetField("attemptAccount", SF).SetValue(null, null);
            gameType.GetField("hasTutorialAttempt", SF).SetValue(null, false);
            gameType.GetField("attemptTutorialFlags", SF).SetValue(null, null);
            gameType.GetField("attemptTutorialUser", SF).SetValue(null, null);
            oldMode = Physics2D.simulationMode;
            oldTime = Time.timeScale;
            ownsMode = true;
            Physics2D.simulationMode = SimulationMode2D.Script;
            Time.timeScale = 1;
        }

        [TearDown]
        public void TearDown()
        {
            bool changed = false;
            try
            {
                if (root != null)
                    Object.DestroyImmediate(root);
                foreach (var a in clones)
                    if (a != null)
                        Object.DestroyImmediate(a);
                clones.Clear();
            }
            finally
            {
                try
                {
                    if (ownsCodex)
                    {
                        changed =
                            PlayerPrefs.HasKey(codexKey) != prefExisted
                            || PlayerPrefs.GetString(codexKey, "") != prefValue
                            || PlayerPrefs.HasKey(notifiedKey) != notifiedExisted
                            || PlayerPrefs.GetString(notifiedKey, "") != notifiedValue;
                        if (changed)
                        {
                            if (prefExisted)
                                PlayerPrefs.SetString(codexKey, prefValue);
                            else
                                PlayerPrefs.DeleteKey(codexKey);
                            if (notifiedExisted)
                                PlayerPrefs.SetString(notifiedKey, notifiedValue);
                            else
                                PlayerPrefs.DeleteKey(notifiedKey);
                            PlayerPrefs.Save();
                        }
                        seen.Clear();
                        seen.UnionWith(oldSeen);
                        notified.Clear();
                        notified.UnionWith(oldNotified);
                        codexType.GetField("loaded", SF).SetValue(null, oldLoaded);
                        codexType.GetField("account", SF).SetValue(null, oldAccount);
                        codexType.GetField("hasAttempt", SF).SetValue(null, oldHasAttempt);
                        codexType.GetField("attemptSeen", SF).SetValue(null, oldAttemptSeen);
                        codexType
                            .GetField("attemptNotified", SF)
                            .SetValue(null, oldAttemptNotified);
                        codexType.GetField("attemptAccount", SF).SetValue(null, oldAttemptAccount);
                        gameType
                            .GetField("hasTutorialAttempt", SF)
                            .SetValue(null, oldHasTutorialAttempt);
                        gameType
                            .GetField("attemptTutorialFlags", SF)
                            .SetValue(null, oldTutorialFlags);
                        gameType
                            .GetField("attemptTutorialUser", SF)
                            .SetValue(null, oldTutorialUser);
                        ownsCodex = false;
                    }
                }
                finally
                {
                    if (ownsMode)
                    {
                        Physics2D.simulationMode = oldMode;
                        Time.timeScale = oldTime;
                        ownsMode = false;
                    }
                }
            }
            Assert.That(
                changed,
                Is.False,
                "Unexpected persistent codex change (original restored)."
            );
        }

        GameObject Child(string n)
        {
            var go = new GameObject(n);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        void Build(int level = 2, bool fallback = false)
        {
            var d = Docs(level);
            var ic = Script(d, "Player/PlayerInteractor.cs");
            string owner = Ref(Val(ic, "m_GameObject"));
            var pt = Comp(d, owner, 4);
            var pc = Comp(d, owner, 61);
            var ot = Doc(d, Ref(Val(ic, "interactionOrigin")));
            var scale = XYZ(Val(pt, "m_LocalScale"));
            var off = XYZ(Val(ot, "m_LocalPosition"));
            Assert.That(Num(Val(ic, "interactionRadius")), Is.EqualTo(Radius).Within(.0001f));
            Assert.That(Val(ic, "requireClearReach"), Is.EqualTo("1"));
            Assert.That(Val(ic, "drawInteractionGizmo"), Is.EqualTo("0"));
            Assert.That(off, Is.EqualTo(new Vector3(0, -.48f, 0)));
            Assert.That(XYZ(Val(ot, "m_LocalScale")), Is.EqualTo(Vector3.one));
            config = AssetDatabase.LoadAssetAtPath(
                "Assets/_EcoQuest/Data/" + Levels[level - 1] + ".asset",
                configType
            );
            Assert.That(config, Is.Not.Null);
            assets = Read<IEnumerable>(config, "placedTrash").Cast<Object>().Distinct().ToArray();
            Assert.That(assets.Length, Is.GreaterThanOrEqualTo(4));
            root = new GameObject("PlayerInteractor controlled fixture");
            root.SetActive(false);
            playerGo = Child("Player");
            playerGo.transform.localScale = scale;
            playerGo.transform.position = fallback ? Vector3.zero : -Vector3.Scale(off, scale);
            body = playerGo.AddComponent<Rigidbody2D>();
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            shape = playerGo.AddComponent<BoxCollider2D>();
            shape.size = XYZ(Val(pc, "m_Size"));
            shape.offset = XYZ(Val(pc, "m_Offset"));
            var foot = new GameObject("GroundCheck");
            foot.transform.SetParent(playerGo.transform, false);
            foot.transform.localPosition = Vector3.down * shape.size.y / 2;
            var o = new GameObject("Interaction origin");
            o.transform.SetParent(playerGo.transform, false);
            o.transform.localPosition = off;
            player = (MonoBehaviour)playerGo.AddComponent(playerType);
            Write(player, "groundCheck", foot.transform);
            player.enabled = false;
            bag = (MonoBehaviour)playerGo.AddComponent(bagType);
            Write(bag, "capacity", 4);
            interactor = (MonoBehaviour)playerGo.AddComponent(interactorType);
            interactor.enabled = false;
            Write(interactor, "interactionRadius", Radius);
            Write(interactor, "requireClearReach", true);
            Write(interactor, "drawInteractionGizmo", false);
            if (!fallback)
                Write(interactor, "interactionOrigin", o.transform);
            root.SetActive(true);
            Physics2D.SyncTransforms();
            origin = Read<Transform>(interactor, "interactionOrigin");
            Assert.That(origin, Is.SameAs(fallback ? playerGo.transform : o.transform));
            Assert.That(Read<Collider2D>(interactor, "playerShape"), Is.SameAs(shape));
            Assert.That(Read<int>(interactor, "interactableLayer"), Is.EqualTo(interactable));
            Assert.That(Read<int>(interactor, "groundMask"), Is.EqualTo(1 << ground));
            Assert.That(playerGo.CompareTag("Player"), Is.True);
            Ground(true);
        }

        Vector2 O => origin.position;

        void Ground(bool g, bool ladder = false)
        {
            Write(player, "isGrounded", g);
            Write(player, "isOnLadder", ladder);
        }

        MonoBehaviour Current => Prop<object>(interactor, "CurrentTarget") as MonoBehaviour;
        string Prompt => Prop<string>(interactor, "CurrentPrompt");
        bool Pushing => Prop<bool>(player, "IsPushing");
        Object[] Items => Prop<IEnumerable>(bag, "Items").Cast<Object>().ToArray();

        void Scan()
        {
            Physics2D.SyncTransforms();
            Call(interactor, "FindNearestInteractable");
        }

        void Dispatch() => Call(interactor, "Interact");

        void Select(Target t)
        {
            Scan();
            Assert.That(Current, Is.SameAs(t?.C), "selected real target");
            if (t != null)
                Assert.That(Prompt, Is.EqualTo((string)Call(t.C, "GetPrompt")));
            else
                Assert.That(Prompt, Is.Empty);
        }

        void Empty() => Select(null);

        void Move(Target t, Vector2 local)
        {
            Vector2 p = O + local;
            if (t.Body != null)
                t.Body.position = p;
            t.Root.transform.position = p;
            Physics2D.SyncTransforms();
        }

        BoxCollider2D Hit(GameObject go, Vector2 size, Vector2? off = null, int layer = -1)
        {
            go.layer = layer < 0 ? interactable : layer;
            var h = go.AddComponent<BoxCollider2D>();
            h.size = size;
            h.offset = off ?? Vector2.zero;
            h.isTrigger = true;
            return h;
        }

        Target Bush(
            float x,
            float y = 0,
            Vector2? size = null,
            bool childHit = false,
            int layer = -1
        )
        {
            var go = Child("Search target");
            go.SetActive(false);
            go.transform.position = O + new Vector2(x, y);
            var hidden = Child("Hidden trash");
            hidden.SetActive(false);
            var r = (MonoBehaviour)go.AddComponent(rockType);
            Write(r, "hiddenTrash", hidden);
            var hg = go;
            if (childHit)
            {
                hg = new GameObject("Collider child");
                hg.transform.SetParent(go.transform, false);
            }
            var h = Hit(hg, size ?? new Vector2(.2f, .2f), null, layer);
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return new Target
            {
                Root = go,
                C = r,
                Hit = h,
                Hidden = hidden,
            };
        }

        Object CloneData(int i, bool priority)
        {
            Object source = priority
                ? assets.FirstOrDefault(a =>
                    Read<string>(a, "displayName")
                        .Trim()
                        .Equals("newspaper", StringComparison.OrdinalIgnoreCase)
                )
                : assets[i];
            Assert.That(source, Is.Not.Null);
            var data = Object.Instantiate(source);
            clones.Add(data);
            Write(data, "pickupSfx", null);
            Write(data, "icon", null);
            string k = Read<string>(data, "displayName").Trim().ToLowerInvariant();
            Assert.That(k, Is.Not.Empty);
            seen.Add(k);
            return data;
        }

        Target Trash(float x, float y = 0, bool priority = false, int index = 0)
        {
            var go = Child("Trash");
            go.SetActive(false);
            go.transform.position = O + new Vector2(x, y);
            var h = Hit(
                go,
                priority ? new Vector2(1.08f, .589427f) : new Vector2(.2f, .2f),
                priority ? new Vector2(-.23f, 0) : Vector2.zero
            );
            var data = CloneData(index, priority);
            var t = (MonoBehaviour)go.AddComponent(trashType);
            Write(t, "prioritizePickup", priority);
            Write(t, "english", true);
            Call(t, "SetData", data);
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return new Target
            {
                Root = go,
                C = t,
                Hit = h,
                Data = data,
            };
        }

        Target Crate(float x = 1.18f, float y = 0, bool submerged = false, int level = 2)
        {
            var docs = Docs(level);
            var d = Script(docs, "Level2/FloatingCrate.cs");
            string owner = Ref(Val(d, "m_GameObject"));
            var tr = Comp(docs, owner, 4);
            var hd = Comp(docs, owner, 61);
            var sd = Doc(docs, Ref(Val(d, "solid")));
            string so = Ref(Val(sd, "m_GameObject"));
            var st = Comp(docs, so, 4);
            Assert.That(Val(Doc(docs, owner), "m_Layer"), Is.EqualTo(interactable.ToString()));
            Assert.That(Val(Doc(docs, so), "m_Layer"), Is.EqualTo(ground.ToString()));
            var go = Child("Crate");
            go.SetActive(false);
            go.transform.position = O + new Vector2(x, y);
            var rb = go.AddComponent<Rigidbody2D>();
            rb.constraints = RigidbodyConstraints2D.FreezeRotation;
            rb.mass = 2;
            var h = Hit(go, XYZ(Val(hd, "m_Size")), XYZ(Val(hd, "m_Offset")));
            var child = new GameObject("Crate solid");
            child.transform.SetParent(go.transform, false);
            child.layer = ground;
            child.transform.localPosition = XYZ(Val(st, "m_LocalPosition"));
            var solid = child.AddComponent<BoxCollider2D>();
            solid.size = XYZ(Val(sd, "m_Size"));
            solid.offset = XYZ(Val(sd, "m_Offset"));
            var c = (MonoBehaviour)go.AddComponent(crateType);
            Write(c, "solid", solid);
            Write(
                c,
                "waterHeight",
                submerged
                    ? O.y + y
                    : O.y + y + Num(Val(d, "waterHeight")) - XYZ(Val(tr, "m_LocalPosition")).y
            );
            go.SetActive(true);
            Physics2D.SyncTransforms();
            return new Target
            {
                Root = go,
                C = c,
                Hit = h,
                Solid = solid,
                Body = rb,
            };
        }

        BoxCollider2D Wall(float x)
        {
            var go = Child("Ground wall");
            go.layer = ground;
            go.transform.position = O + new Vector2(x, 0);
            var w = go.AddComponent<BoxCollider2D>();
            w.size = new Vector2(.04f, .4f);
            Physics2D.SyncTransforms();
            return w;
        }

        bool Pushable(Target c) => (bool)Call(c.C, "CanPushFrom", shape);

        void Grab(Target c)
        {
            Assert.That(Pushable(c), Is.True);
            Ground(true);
            Select(c);
            Dispatch();
            Assert.That(Pushing, Is.True);
            Call(c.C, "Push", 1.45f);
            Assert.That(c.Body.velocity.x, Is.EqualTo(1.45f).Within(.001f));
        }

        void Released(Target c)
        {
            Assert.That(Pushing, Is.False);
            Assert.That(Read<MonoBehaviour>(player, "crate"), Is.Null);
            Assert.That(c.Body.velocity.x, Is.EqualTo(0).Within(.001f));
        }

        void FillBag()
        {
            IList l = Read<IList>(bag, "items");
            foreach (var a in assets.Take(4))
                l.Add(a);
            Assert.That(Items.Length, Is.EqualTo(4));
        }

        void Lesson(Target t)
        {
            lessonCandidate = t?.C;
            if (t == null)
            {
                Write(interactor, "LessonTarget", null);
                return;
            }
            var f = Field(interactor, "LessonTarget");
            var field = typeof(PlayerInteractorTests).GetField(nameof(lessonCandidate), F);
            var e = Expression.Convert(
                Expression.Field(Expression.Constant(this), field),
                f.FieldType.GetGenericArguments()[0]
            );
            Write(interactor, "LessonTarget", Expression.Lambda(f.FieldType, e).Compile());
        }

        // Covers: actual level profiles.
        [TestCase(1), TestCase(2), TestCase(3), TestCase(4), Category("PI_T01")]
        public void PI_T01_ActualLevelProfiles(int level)
        {
            Build(level);
            Assert.That(origin.localPosition, Is.EqualTo(new Vector3(0, -.48f, 0)));
            Empty();
        }

        // Covers: layer parent trigger and can interact.
        [Test, Category("PI_T03")]
        public void PI_T03_LayerParentTriggerAndCanInteract()
        {
            Build();
            var wrong = Bush(.15f, layer: 0);
            var invalid = Bush(.25f);
            Call(invalid.C, "SetCanInteract", false);
            var parent = Bush(1.5f, size: new Vector2(1.1f, .2f), childHit: true);
            Assert.That(
                Vector2.Distance(O, parent.Root.transform.position),
                Is.GreaterThan(Radius)
            );
            Select(parent);
            parent.Hit.enabled = false;
            Empty();
            parent.Hit.enabled = true;
            Call(invalid.C, "SetCanInteract", true);
            Select(invalid);
            invalid.Root.SetActive(false);
            Select(parent);
            wrong.Hit.gameObject.layer = interactable;
            Select(wrong);
        }

        // Covers: own crate solid versus unrelated wall.
        [TestCase(2), TestCase(4), Category("PI_T04")]
        public void PI_T04_OwnCrateSolidVersusUnrelatedWall(int level)
        {
            Build(level);
            var c = Crate(level: level);
            Assert.That(Pushable(c), Is.True);
            Assert.That(
                Physics2D.Linecast(O, c.Hit.bounds.center, 1 << ground).collider,
                Is.SameAs(c.Solid),
                "own-solid branch"
            );
            Select(c);
            var wall = Wall(.5f);
            Assert.That(
                Physics2D.Linecast(O, c.Hit.bounds.center, 1 << ground).collider,
                Is.SameAs(wall),
                "unrelated wall in front"
            );
            Empty();
            wall.gameObject.SetActive(false);
            Select(c);
        }

        // Covers: blocked priority cannot beat reachable ordinary.
        [Test, Category("PI_T04")]
        public void PI_T04_BlockedPriorityCannotBeatReachableOrdinary()
        {
            Build();
            var special = Trash(.9f, priority: true);
            var ordinary = Bush(-.6f);
            var wall = Wall(.35f);
            Select(ordinary);
            wall.gameObject.SetActive(false);
            Select(special);
        }

        // Covers: rank precedes distance and nearest ordinary.
        [Test, Category("PI_T05")]
        public void PI_T05_RankPrecedesDistanceAndNearestOrdinary()
        {
            Build();
            var near = Bush(-.25f);
            var far = Bush(-.8f);
            var c = Crate();
            var special = Trash(0, .95f, priority: true);
            Assert.That(Pushable(c), Is.True);
            Select(special);
            special.Root.SetActive(false);
            Select(c);
            c.Root.SetActive(false);
            Select(near);
            near.Root.SetActive(false);
            Select(far);
        }

        // Covers: L4 crate beats closer bush.
        [Test, Category("PI_T05")]
        public void PI_T05_L4CrateBeatsCloserBush()
        {
            Build(4);
            var c = Crate(level: 4);
            var bush = Bush(-.25f);
            Assert.That(Pushable(c), Is.True);
            Select(c);
            Dispatch();
            Assert.That(Pushing, Is.True);
            Assert.That(bush.Hidden.activeSelf, Is.False);
        }

        // Covers: tutorial overrides priority and unavailable target.
        [TestCase("inactive"), TestCase("outside"), TestCase("blocked"), Category("PI_T07")]
        public void PI_T07_TutorialOverridesPriorityAndUnavailableTarget(string unavailable)
        {
            Build(1);
            var required = Bush(.75f);
            var near = Bush(-.4f);
            Lesson(required);
            Select(required);
            BoxCollider2D wall = null;
            if (unavailable == "inactive")
                required.Root.SetActive(false);
            else if (unavailable == "outside")
                Move(required, new Vector2(2, 0));
            else
                wall = Wall(.4f);
            Empty();
            Dispatch();
            Assert.That(required.Hidden.activeSelf, Is.False);
            Assert.That(near.Hidden.activeSelf, Is.False);
            if (wall != null)
                wall.gameObject.SetActive(false);
            Lesson(near);
            Select(near);
            Lesson(null);
            Select(near);
            near.Root.SetActive(false);
            required.Root.SetActive(true);
            Move(required, new Vector2(.75f, 0));
            Select(required);
        }

        // Covers: no target and cached invalid target do nothing.
        [Test, Category("PI_T08")]
        public void PI_T08_NoTargetAndCachedInvalidTargetDoNothing()
        {
            Build();
            Empty();
            Dispatch();
            Assert.That(Items, Is.Empty);
            var t = Trash(.55f);
            Select(t);
            Call(t.C, "SetCanInteract", false);
            Dispatch();
            Assert.That(Items, Is.Empty);
            Assert.That(t.Root.activeSelf, Is.True);
            Empty();
            Dispatch();
            Assert.That(Items, Is.Empty);
        }

        // Covers: ordinary pickup refresh and destroyed target.
        [UnityTest, Category("PI_T09")]
        public IEnumerator PI_T09_OrdinaryPickupRefreshAndDestroyedTarget()
        {
            Build();
            var t = Trash(.35f);
            var other = Bush(-.7f);
            Hit(t.Root, new Vector2(.22f, .22f));
            Select(t);
            Dispatch();
            Assert.That(Items, Is.EqualTo(new[] { t.Data }));
            Assert.That(Prop<bool>(t.C, "CanInteract"), Is.False);
            Assert.That(Current, Is.SameAs(other.C));
            yield return null;
            Assert.That(t.Root == null, Is.True, "successfully picked object destroyed");
            Select(other);
            Assert.That(Items, Is.EqualTo(new[] { t.Data }));
        }

        // Covers: search dispatch reveals and refreshes.
        [Test, Category("PI_T10")]
        public void PI_T10_SearchDispatchRevealsAndRefreshes()
        {
            Build();
            var first = Bush(.35f);
            var second = Bush(-.8f);
            Select(first);
            Dispatch();
            Assert.That(first.Hidden.activeSelf, Is.True);
            Assert.That(first.Root.activeSelf, Is.False);
            Assert.That(second.Hidden.activeSelf, Is.False);
            Assert.That(Current, Is.SameAs(second.C));
            Select(second);
            Dispatch();
            Assert.That(second.Hidden.activeSelf, Is.True);
            Empty();
        }

        // Covers: release then dispatch only priority pickup.
        [
            TestCase("none"),
            TestCase("ordinary"),
            TestCase("priority"),
            TestCase("full"),
            Category("PI_T11")
        ]
        public void PI_T11_ReleaseThenDispatchOnlyPriorityPickup(string scenario)
        {
            Build();
            var c = Crate();
            Grab(c);
            Target t = null;
            if (scenario == "none" || scenario == "ordinary")
            {
                Move(c, new Vector2(3, 0));
                if (scenario == "ordinary")
                    t = Bush(-.4f);
            }
            else
            {
                t = Trash(-.45f, priority: true);
                if (scenario == "full")
                    FillBag();
            }
            var initial = Items;
            Select(t);
            var pickupStates = new List<bool>();
            Action changed = () => pickupStates.Add(Pushing);
            var evt = bag.GetType().GetEvent("InventoryChanged", F);
            evt.AddEventHandler(bag, changed);
            try
            {
                Dispatch();
            }
            finally
            {
                evt.RemoveEventHandler(bag, changed);
            }
            Released(c);
            if (scenario == "priority")
                Assert.That(
                    pickupStates,
                    Is.EqualTo(new[] { false }),
                    "crate must already be released when inventory callback fires"
                );
            else
                Assert.That(
                    pickupStates,
                    Is.Empty,
                    "release/rejected pickup must not mutate inventory"
                );
            if (scenario == "none")
            {
                Assert.That(Items, Is.Empty);
                Empty();
            }
            else if (scenario == "ordinary")
            {
                Assert.That(
                    t.Hidden.activeSelf,
                    Is.False,
                    "ordinary target must not fire on release"
                );
                Select(t);
                Dispatch();
                Assert.That(t.Hidden.activeSelf, Is.True);
            }
            else if (scenario == "priority")
            {
                Assert.That(Items, Is.EqualTo(new[] { t.Data }));
                Assert.That(Prop<bool>(t.C, "CanInteract"), Is.False);
            }
            else
            {
                Assert.That(Items, Is.EqualTo(initial));
                Assert.That(Prop<bool>(t.C, "CanInteract"), Is.True);
                Assert.That((bool)Call(bag, "TryRemove", initial[0]), Is.True);
                Select(t);
                Dispatch();
                Assert.That(Items, Is.EqualTo(initial.Skip(1).Concat(new[] { t.Data })));
            }
        }

        // Covers: same crate grab then release.
        [Test, Category("PI_T11")]
        public void PI_T11_SameCrateGrabThenRelease()
        {
            Build();
            var c = Crate();
            Grab(c);
            Select(c);
            Dispatch();
            Released(c);
            Select(c);
            Dispatch();
            Assert.That(Pushing, Is.True);
        }

        // Covers: station dispatch sorts exactly once.
        [Test, Category("PI_T12")]
        public void PI_T12_StationDispatchSortsExactlyOnce()
        {
            Build(1);
            var item = CloneData(0, false);
            var cfg = Object.Instantiate(config);
            clones.Add(cfg);
            IList placed = (IList)Activator.CreateInstance(Field(cfg, "placedTrash").FieldType);
            foreach (var a in assets)
                placed.Add(a == assets[0] ? item : a);
            Write(cfg, "placedTrash", placed);
            var mgrGo = Child("Level manager");
            mgrGo.SetActive(false);
            var mgr = (MonoBehaviour)mgrGo.AddComponent(gameType);
            mgr.enabled = false;
            Write(mgr, "Player", player);
            Write(mgr, "config", cfg);
            Write(mgr, "showUnlockCards", false);

            var camera = Child("Fixture camera").AddComponent<Camera>();
            camera.enabled = false;
            Write(mgr, "levelCamera", camera);

            mgrGo.SetActive(true);
            Read<IList>(bag, "items").Add(item);
            Call(mgr, "Select", 0);
            var go = Child("Station");
            go.SetActive(false);
            go.transform.position = O + new Vector2(.65f, 0);
            var s = (MonoBehaviour)go.AddComponent(TypeOf("Level1Station"));
            Write(s, "level", mgr);
            Write(s, "category", Read<object>(item, "category"));
            var hit = Hit(go, new Vector2(.2f, .2f));
            go.SetActive(true);
            var station = new Target
            {
                Root = go,
                C = s,
                Hit = hit,
            };
            Select(station);
            Dispatch();
            Assert.That(Prop<int>(mgr, "SortedCount"), Is.EqualTo(1));
            Assert.That(Items, Is.Empty);
            Select(station);
            Dispatch();
            Assert.That(Prop<int>(mgr, "SortedCount"), Is.EqualTo(1));
        }

        // Covers: lever dispatch and live prompt.
        [Test, Category("PI_T12")]
        public void PI_T12_LeverDispatchAndLivePrompt()
        {
            Build(3);
            var rg = Child("Rail");
            rg.SetActive(false);
            rg.transform.position = new Vector2(5, 5);
            rg.AddComponent<Rigidbody2D>();
            var rail = (MonoBehaviour)rg.AddComponent(TypeOf("RailMotion"));
            rail.enabled = false;
            Write(rail, "travel", 2.22f);
            rg.SetActive(true);
            var go = Child("Lever");
            go.SetActive(false);
            go.transform.position = O + new Vector2(.65f, 0);
            var lever = (MonoBehaviour)go.AddComponent(TypeOf("RailLever"));
            Write(lever, "rail", rail);
            Write(lever, "artwork", go.AddComponent<SpriteRenderer>());
            var hit = Hit(go, new Vector2(.2f, .2f));
            go.SetActive(true);
            var t = new Target
            {
                Root = go,
                C = lever,
                Hit = hit,
            };
            Select(t);
            string before = Prompt;
            Dispatch();
            Assert.That(Read<bool>(rail, "lowered"), Is.True);
            Assert.That(Read<bool>(lever, "lowered"), Is.True);
            Assert.That(Prompt, Is.Not.EqualTo(before));
            Select(t);
            Dispatch();
            Assert.That(Read<bool>(rail, "lowered"), Is.False);
            Assert.That(Prompt, Is.EqualTo(before));
        }

        // Covers: target lifecycle and prompt events.
        [Test, Category("PI_T13")]
        public void PI_T13_TargetLifecycleAndPromptEvents()
        {
            Build();
            var events = new List<string>();
            Action<string> handler = events.Add;
            var evt = interactor.GetType().GetEvent("PromptChanged", F);
            evt.AddEventHandler(interactor, handler);
            var first = Bush(.4f);
            var second = Bush(-.8f);
            try
            {
                Select(first);
                Assert.That(events.Count, Is.EqualTo(1));
                Assert.That(events.Last(), Is.EqualTo(Prompt));
                Select(first);
                Assert.That(events.Count, Is.EqualTo(1), "stable non-null target");
                Move(first, new Vector2(2, 0));
                Select(second);
                Assert.That(events.Count, Is.EqualTo(2));
                Assert.That(events.Last(), Is.EqualTo(Prompt));
                Call(second.C, "SetCanInteract", false);
                Assert.That(Prompt, Is.Empty);
                Empty();
                Assert.That(events.Count, Is.EqualTo(3));
                Assert.That(events.Last(), Is.Empty);
                Empty();
                TestContext.WriteLine(
                    "Empty-to-empty callback total: "
                        + events.Count
                        + " (legacy API characterization)."
                );
            }
            finally
            {
                evt.RemoveEventHandler(interactor, handler);
            }
        }
    }
}
#endif
