#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    public partial class PlayerTests
    {
        private const string PAControllerPath =
            "Assets/_EcoQuest/Art/Characters/Tayin/Tayin.controller";
        private const string PAPushPath = "Assets/_EcoQuest/Art/Characters/Tayin/Tayin_Push.png";

        private sealed class AnimationRig
        {
            public MonoBehaviour Script;
            public Animator Animator;
            public SpriteRenderer Renderer;

            public AnimationClip Clip(string name) =>
                Animator.runtimeAnimatorController.animationClips.Single(c => c.name == name);
        }

        private static FieldInfo PAField(AnimationRig a, string name)
        {
            var f = a.Script.GetType().GetField(name, AllInstance);
            Assert.That(f, Is.Not.Null, name);
            return f;
        }

        private AnimationRig PASetup(bool pushPose = false)
        {
            var type = controller.GetType().Assembly.GetType("EcoQuest.PlayerAnimator");
            Assert.That(type, Is.Not.Null);
            var a = new AnimationRig
            {
                Script = (MonoBehaviour)fixturePlayer.GetComponent(type),
                Animator = fixturePlayer.GetComponent<Animator>(),
                Renderer = fixturePlayer.GetComponent<SpriteRenderer>(),
            };
            Assert.That(a.Script, Is.Not.Null);
            Assert.That(a.Animator, Is.Not.Null);
            Assert.That(a.Renderer, Is.Not.Null);
            var actual = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PAControllerPath);
            Assert.That(actual, Is.Not.Null);
            Assert.That(
                a.Animator.runtimeAnimatorController,
                Is.SameAs(actual),
                "Use actual shared state machine."
            );
            Assert.That((float)PAField(a, "speedThreshold").GetValue(a.Script), Is.EqualTo(.1f));
            var push = pushPose ? AssetDatabase.LoadAssetAtPath<Sprite>(PAPushPath) : null;
            if (pushPose)
                Assert.That(push, Is.Not.Null);
            PAField(a, "pushingPose").SetValue(a.Script, push);
            a.Script.enabled = false;
            a.Animator.enabled = true;
            a.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Animator.Rebind();
            a.Animator.Update(0f);
            PAState(a, true, false, 0f, 0f);
            PAExpect(a, "Idle", 4);
            return a;
        }

        private void PAState(AnimationRig a, bool ground, bool ladder, float vx, float vy)
        {
            Write("isGrounded", ground);
            Write("isOnLadder", ladder);
            body.velocity = new Vector2(vx, vy);
        }

        private void PATick(AnimationRig a)
        {
            InvokeOn(a.Script, "Update");
            if (a.Animator.enabled)
                a.Animator.Update(Step);
            InvokeOn(a.Script, "LateUpdate");
        }

        private void PATicks(AnimationRig a, int steps)
        {
            for (int i = 0; i < steps; i++)
                PATick(a);
        }

        private static bool PAIn(AnimationRig a, string state) =>
            a.Animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer." + state)
            && !a.Animator.IsInTransition(0);

        private static Sprite[] PASprites(AnimationRig a, string state)
        {
            var clip = a.Clip(state);
            var result = AnimationUtility
                .GetObjectReferenceCurveBindings(clip)
                .Where(b =>
                    b.type == typeof(SpriteRenderer) && b.propertyName == "m_Sprite" && b.path == ""
                )
                .SelectMany(b => AnimationUtility.GetObjectReferenceCurve(clip, b))
                .Select(k => k.value)
                .OfType<Sprite>()
                .Distinct()
                .ToArray();
            Assert.That(result, Is.Not.Empty, "Actual clip sprite keys: " + state);
            return result;
        }

        private static string PAInfo(AnimationRig a) =>
            $"state={a.Animator.GetCurrentAnimatorStateInfo(0).fullPathHash} "
            + $"sprite={a.Renderer.sprite?.name} "
            + $"speed={a.Animator.GetFloat("Speed")} grounded={a.Animator.GetBool("IsGrounded")} "
            + $"vy={a.Animator.GetFloat("VerticalSpeed")} ladder={a.Animator.GetBool("OnLadder")}";

        private static void PAAssert(AnimationRig a, string state, string evidence = "")
        {
            Assert.That(
                PAIn(a, state),
                Is.True,
                evidence + " expected " + state + "; " + PAInfo(a)
            );
            Assert.That(
                PASprites(a, state),
                Does.Contain(a.Renderer.sprite),
                evidence + " sprite mismatch: " + PAInfo(a)
            );
        }

        private void PAExpect(AnimationRig a, string state, int steps = 5)
        {
            for (int i = 0; i < steps; i++)
            {
                PATick(a);
                if (PAIn(a, state) && PASprites(a, state).Contains(a.Renderer.sprite))
                    return;
            }
            PAAssert(a, state);
        }

        private void PACollect(AnimationRig a)
        {
            InvokeOn(a.Script, "PlayCollectAnimation");
        }

        // Covers: configuration and bindings.
        [UnityTest, Category("PA_Module"), Category("PA_T01")]
        public IEnumerator PA_T01_ConfigurationAndBindings()
        {
            var a = PASetup();
            Assert.That(PAField(a, "animator").GetValue(a.Script), Is.SameAs(a.Animator));
            Assert.That(PAField(a, "playerController").GetValue(a.Script), Is.SameAs(controller));
            Assert.That(PAField(a, "rb").GetValue(a.Script), Is.SameAs(body));
            Assert.That(PAField(a, "playerSprite").GetValue(a.Script), Is.SameAs(a.Renderer));
            foreach (var name in new[] { "animator", "playerController", "rb" })
                PAField(a, name).SetValue(a.Script, null);
            InvokeOn(a.Script, "Awake");
            Assert.That(PAField(a, "animator").GetValue(a.Script), Is.SameAs(a.Animator));
            Assert.That(PAField(a, "playerController").GetValue(a.Script), Is.SameAs(controller));
            Assert.That(PAField(a, "rb").GetValue(a.Script), Is.SameAs(body));
            var expected = new[]
            {
                "Speed",
                "IsGrounded",
                "VerticalSpeed",
                "OnLadder",
                "Collect",
                "CollectWalkReady",
            };
            Assert.That(a.Animator.parameters.Select(p => p.name), Is.EquivalentTo(expected));
            foreach (var name in new[] { "Speed", "VerticalSpeed" })
                Assert.That(
                    a.Animator.parameters.Single(p => p.name == name).type,
                    Is.EqualTo(AnimatorControllerParameterType.Float)
                );
            foreach (var name in new[] { "IsGrounded", "OnLadder", "CollectWalkReady" })
                Assert.That(
                    a.Animator.parameters.Single(p => p.name == name).type,
                    Is.EqualTo(AnimatorControllerParameterType.Bool)
                );
            Assert.That(
                a.Animator.parameters.Single(p => p.name == "Collect").type,
                Is.EqualTo(AnimatorControllerParameterType.Trigger)
            );
            foreach (var state in new[] { "Idle", "Walk", "Jump", "Fall", "Climb", "Collect" })
                PASprites(a, state);
            Assert.That(a.Clip("Collect").isLooping, Is.False);
            Assert.That(a.Clip("Collect").length, Is.EqualTo(.6333333f).Within(.02f));
            string scriptGuid = AssetDatabase.AssetPathToGUID(
                "Assets/_EcoQuest/Scripts/Player/PlayerAnimator.cs"
            );
            string controllerGuid = AssetDatabase.AssetPathToGUID(PAControllerPath);
            string pushGuid = AssetDatabase.AssetPathToGUID(PAPushPath);
            var scenes = Directory.GetFiles("Assets/_EcoQuest/Scenes", "Level*.unity");
            for (int level = 1; level <= 4; level++)
            {
                string path = scenes.Single(s =>
                    Path.GetFileName(s).StartsWith("Level" + level + "_")
                );
                var docs = Regex.Split(
                    File.ReadAllText(path),
                    @"(?=^--- !u!)",
                    RegexOptions.Multiline
                );
                var pa = docs.Single(d =>
                    d.StartsWith("--- !u!114 ") && d.Contains("guid: " + scriptGuid)
                );
                Assert.That(pa, Does.Contain("speedThreshold: 0.1"), path);
                string animatorId = Regex.Match(pa, @"animator: \{fileID: (\d+)\}").Groups[1].Value;
                Assert.That(animatorId, Is.Not.Empty, path);
                var ad = docs.Single(d =>
                    Regex.IsMatch(d, @"^--- !u!95 &" + animatorId + @"(?:\s|$)")
                );
                Assert.That(ad, Does.Contain("guid: " + controllerGuid), path);
                Assert.That(
                    pa,
                    Does.Contain(
                        level == 2 || level == 4 ? "guid: " + pushGuid : "pushingPose: {fileID: 0}"
                    ),
                    path
                );
            }
            yield break;
        }

        // Covers: speed deadzone and grounded mapping.
        [UnityTest, Category("PA_Module"), Category("PA_T02")]
        public IEnumerator PA_T02_SpeedDeadzoneAndGroundedMapping()
        {
            var a = PASetup();
            foreach (
                float vx in new[]
                {
                    -.11f,
                    -.1f,
                    -.09f,
                    0f,
                    .09f,
                    .1f,
                    .11f,
                    LevelSpeed,
                    -LevelSpeed,
                }
            )
            {
                PAState(a, true, false, vx, 0);
                PAExpect(a, Mathf.Abs(vx) > .1f ? "Walk" : "Idle");
                Assert.That(
                    a.Animator.GetFloat("Speed"),
                    Is.EqualTo(Mathf.Abs(vx) > .1f ? Mathf.Abs(vx) : 0f).Within(.0001f)
                );
                Assert.That(a.Animator.GetBool("IsGrounded"), Is.True);
                Assert.That(a.Animator.GetBool("OnLadder"), Is.False);
            }
            PAState(a, false, false, 0f, 2f);
            PAExpect(a, "Jump");
            Assert.That(a.Animator.GetFloat("VerticalSpeed"), Is.EqualTo(2f));
            PAState(a, false, false, 0f, 0f);
            PATick(a);
            PAState(a, false, false, 0f, -2f);
            PAExpect(a, "Fall");
            Assert.That(a.Animator.GetFloat("VerticalSpeed"), Is.EqualTo(-2f));
            PAState(a, true, false, 0f, 0f);
            PAExpect(a, "Idle");
            yield break;
        }

        // Covers: controller walk stop reverse and jump.
        [UnityTest, Category("PA_Integration"), Category("PA_T03")]
        public IEnumerator PA_T03_ControllerWalkStopReverseAndJump()
        {
            var a = PASetup();
            LevelProfile();
            foreach (float h in new[] { 1f, 0f, -1f, 0f })
            {
                for (int i = 0; i < 5; i++)
                {
                    Phys(h);
                    PATick(a);
                }
                Assert.That(Grounded, Is.True, "Controller support");
                PAAssert(a, h == 0 ? "Idle" : "Walk");
            }
            Phys(0f, 0f, true);
            PAExpect(a, "Jump");
            bool fell = false;
            bool landed = false;
            for (int i = 0; i < 100; i++)
            {
                Phys();
                PATick(a);
                if (!Grounded && body.velocity.y < -.3f && !fell)
                {
                    PAExpect(a, "Fall");
                    fell = true;
                }
                if (fell && Grounded && shape.IsTouching(fixtureFloor))
                {
                    PAExpect(a, "Idle");
                    landed = true;
                    break;
                }
            }
            Assert.That(fell && landed, Is.True, "Actual jump, descent and landing required.");
            yield break;
        }

        // Covers: climb pause resume and exit.
        [UnityTest, Category("PA_Integration"), Category("PA_T04")]
        public IEnumerator PA_T04_ClimbPauseResumeAndExit()
        {
            var a = PASetup();
            var ladder = Ladder(out var top);
            SetFeet(ladder.bounds.center.x, ladder.bounds.min.y + 1);
            Call("StartClimbing");
            Input(0, 1);
            Fixed();
            PAExpect(a, "Climb");
            Assert.That(a.Animator.speed, Is.EqualTo(1f));
            Input(0, 0);
            Fixed();
            PAExpect(a, "Climb");
            Assert.That(a.Animator.speed, Is.Zero);
            float t = a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            PATicks(a, 8);
            Assert.That(
                a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
                Is.EqualTo(t).Within(.001f),
                "Climb legs pause"
            );
            Input(0, -1);
            Fixed();
            PAExpect(a, "Climb");
            PATicks(a, 3);
            Assert.That(a.Animator.speed, Is.EqualTo(1f));
            Assert.That(
                a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime,
                Is.GreaterThan(t),
                "Climb resumes"
            );
            Input(0, 0, true);
            Fixed();
            PAExpect(a, "Jump");
            Assert.That(a.Animator.speed, Is.EqualTo(1f));
            Assert.That(Climbing, Is.False);
            yield break;
        }

        private int PACollectBudget(AnimationRig a) =>
            Mathf.CeilToInt(a.Clip("Collect").length / Step) + 6;

        private void PAStartGroundCue(AnimationRig a, float direction)
        {
            PAState(a, true, false, direction * LevelSpeed, 0);
            PAExpect(a, direction == 0 ? "Idle" : "Walk");
            PACollect(a);
            PAExpect(a, "Collect", 4);
        }

        private const float PAMovingCueTarget = .15f;
        private const float PAMovingCueMax = .23f;

        private static float PACollectElapsed(AnimationRig a)
        {
            var state = a.Animator.GetCurrentAnimatorStateInfo(0);
            return state.normalizedTime * state.length;
        }

        private void PAEndGroundCue(AnimationRig a, float direction, bool repeated = false)
        {
            PAState(a, true, false, direction * LevelSpeed, 0);
            string expected = direction == 0 ? "Idle" : "Walk";
            if (repeated)
            {
                int limit = 2 * Mathf.CeilToInt(PAMovingCueMax / Step) + 4;
                PATicks(a, limit);
                PAAssert(a, expected, "After final repeated pickup deadline");
            }
            else
            {
                float lastCollectTime = 0f;
                int limit =
                    direction == 0
                        ? PACollectBudget(a)
                        : Mathf.CeilToInt(PAMovingCueMax / Step) + 3;
                bool recovered = false;
                for (int i = 0; i < limit; i++)
                {
                    if (PAIn(a, "Collect"))
                        lastCollectTime = PACollectElapsed(a);
                    PATick(a);
                    if (!PAIn(a, expected))
                        continue;
                    PAAssert(a, expected, "After pickup");
                    recovered = true;
                    break;
                }
                Assert.That(
                    recovered,
                    Is.True,
                    "Collect did not exit before deadline: " + PAInfo(a)
                );
                float target = direction == 0 ? a.Clip("Collect").length : PAMovingCueTarget;
                float max = direction == 0 ? target + 6 * Step : PAMovingCueMax;
                Assert.That(
                    lastCollectTime,
                    Is.InRange(target - 2 * Step, max),
                    "Pickup state duration; stationary full clip, walking short cue"
                );
                TestContext.WriteLine(
                    $"Collect last evaluated time={lastCollectTime:F3}s; target={target:F3}s"
                );
            }
            for (int i = 0; i < 8; i++)
            {
                PATick(a);
                PAAssert(a, expected, "No delayed replay");
            }
        }

        private IEnumerator PASingleCollect(float before, float after)
        {
            var a = PASetup();
            PAStartGroundCue(a, before);
            PATicks(a, 5);
            PAAssert(a, "Collect", "Brief pickup cue must be observable");
            PAEndGroundCue(a, after);
            yield break;
        }

        // Covers: collect idle returns idle.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectIdleReturnsIdle() => PASingleCollect(0, 0);

        // Covers: collect walk right returns walk.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectWalkRightReturnsWalk() => PASingleCollect(1, 1);

        // Covers: collect walk left returns walk.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectWalkLeftReturnsWalk() => PASingleCollect(-1, -1);

        // Covers: collect stop returns idle.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectStopReturnsIdle() => PASingleCollect(1, 0);

        // Covers: collect start walking returns walk.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectStartWalkingReturnsWalk() => PASingleCollect(0, 1);

        // Covers: collect reverse returns walk.
        [UnityTest, Category("PA_Module"), Category("PA_T05")]
        public IEnumerator PA_T05_CollectReverseReturnsWalk() => PASingleCollect(1, -1);

        // Covers: collect late start walk exits promptly.
        [UnityTest, Category("PA_Module"), Category("PA_T05"), Category("PA_Regression")]
        public IEnumerator PA_T05_CollectLateStartWalkExitsPromptly()
        {
            var a = PASetup();
            PAStartGroundCue(a, 0);
            PATicks(a, 15);
            PAAssert(a, "Collect", "Stationary cue still active after 0.3s");
            Assert.That(PACollectElapsed(a), Is.GreaterThan(.15f));
            PAState(a, true, false, LevelSpeed, 0);
            PAExpect(a, "Walk", 4);
            for (int i = 0; i < 8; i++)
            {
                PATick(a);
                PAAssert(a, "Walk");
            }
            yield break;
        }

        // Covers: consecutive collect recovers.
        [UnityTest, Category("PA_Module"), Category("PA_T06")]
        public IEnumerator PA_T06_ConsecutiveCollectRecovers()
        {
            var a = PASetup();
            PAStartGroundCue(a, 1);
            PATicks(a, 3);
            PAAssert(a, "Collect");
            PACollect(a);
            PAEndGroundCue(a, 1, true);
            yield break;
        }

        // Covers: actual walking collect recovery.
        [UnityTest, Category("PA_Integration"), Category("PA_T06")]
        public IEnumerator PA_T06_ActualWalkingCollectRecovery()
        {
            var a = PASetup();
            LevelProfile();
            for (int i = 0; i < 5; i++)
            {
                Phys(1);
                PATick(a);
            }
            PAAssert(a, "Walk");
            PACollect(a);
            int firstCollect = -1;
            int firstWalk = -1;
            for (int i = 0; i < PACollectBudget(a); i++)
            {
                Phys(1);
                PATick(a);
                if (
                    firstCollect < 0
                    && PAIn(a, "Collect")
                    && PASprites(a, "Collect").Contains(a.Renderer.sprite)
                )
                    firstCollect = i;
                if (
                    firstCollect >= 0
                    && firstWalk < 0
                    && PAIn(a, "Walk")
                    && PASprites(a, "Walk").Contains(a.Renderer.sprite)
                )
                    firstWalk = i;
            }
            Assert.That(
                firstCollect,
                Is.GreaterThanOrEqualTo(0),
                "Brief Collect must actually be displayed"
            );
            Assert.That(firstWalk, Is.GreaterThan(firstCollect), "Return to Walk");
            Assert.That(
                (firstWalk - firstCollect) * Step,
                Is.InRange(PAMovingCueTarget - 2 * Step, PAMovingCueMax),
                "Sustained real walking may not stay crouched for the full stationary clip"
            );
            Assert.That(Grounded, Is.True, "Controller must still be on the floor");
            PAAssert(a, "Walk", "Walking pickup recovery");
            yield break;
        }

        // Covers: actual pickup accepted and rejected cue.
        [UnityTest, Category("PA_Integration"), Category("PA_T06")]
        public IEnumerator PA_T06_ActualPickupAcceptedAndRejectedCue()
        {
            var a = PASetup();
            var asm = controller.GetType().Assembly;
            var inventory = fixturePlayer.GetComponent(asm.GetType("EcoQuest.Inventory"));
            Assert.That(inventory, Is.Not.Null);
            var items = (IList)
                inventory.GetType().GetField("items", AllInstance).GetValue(inventory);
            int capacity = (int)inventory.GetType().GetProperty("Capacity").GetValue(inventory);
            Assert.That(capacity, Is.GreaterThan(0));
            string assetPath = AssetDatabase
                .FindAssets("Level1_Bananapeel", new[] { "Assets/_EcoQuest/Data" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Single(p => Path.GetFileName(p) == "Level1_Bananapeel.asset");
            var source = AssetDatabase.LoadAssetAtPath(
                assetPath,
                asm.GetType("EcoQuest.TrashData")
            );
            Assert.That(source, Is.Not.Null);
            var data = UnityEngine.Object.Instantiate(source);
            data.GetType().GetField("pickupSfx").SetValue(data, null);
            var codex = asm.GetType("EcoQuest.TrashCodex");
            const BindingFlags staticFields = BindingFlags.Static | BindingFlags.NonPublic;
            var loadedField = codex.GetField("loaded", staticFields);
            var seen = (System.Collections.Generic.HashSet<string>)
                codex.GetField("seen", staticFields).GetValue(null);
            bool oldLoaded = (bool)loadedField.GetValue(null);
            var oldSeen = seen.ToArray();
            var notified = (System.Collections.Generic.HashSet<string>)
                codex.GetField("notified", staticFields).GetValue(null);
            var oldNotified = notified.ToArray();
            string oldAccount = (string)codex.GetField("account", staticFields).GetValue(null);
            bool oldHasAttempt = (bool)codex.GetField("hasAttempt", staticFields).GetValue(null);
            string oldAttemptSeen = (string)
                codex.GetField("attemptSeen", staticFields).GetValue(null);
            string oldAttemptNotified = (string)
                codex.GetField("attemptNotified", staticFields).GetValue(null);
            string oldAttemptAccount = (string)
                codex.GetField("attemptAccount", staticFields).GetValue(null);
            string prefsKey = (string)codex.GetProperty("PrefsKey", staticFields).GetValue(null);
            string notifiedKey = (string)
                codex.GetProperty("NotifiedKey", staticFields).GetValue(null);
            string who = (string)codex.GetProperty("Who", staticFields).GetValue(null);
            Assert.That(prefsKey, Is.Not.Empty);
            Assert.That(notifiedKey, Is.Not.Empty);
            bool prefExisted = PlayerPrefs.HasKey(prefsKey);
            string prefValue = PlayerPrefs.GetString(prefsKey, "");
            bool notifiedExisted = PlayerPrefs.HasKey(notifiedKey);
            string notifiedValue = PlayerPrefs.GetString(notifiedKey, "");
            try
            {
                string name = (string)data.GetType().GetField("displayName").GetValue(data);
                Assert.That(name, Is.Not.Empty);
                seen.Clear();
                notified.Clear();
                loadedField.SetValue(null, true);
                codex.GetField("account", staticFields).SetValue(null, who);
                codex.GetField("hasAttempt", staticFields).SetValue(null, false);
                codex.GetField("attemptSeen", staticFields).SetValue(null, null);
                codex.GetField("attemptNotified", staticFields).SetValue(null, null);
                codex.GetField("attemptAccount", staticFields).SetValue(null, null);
                seen.Add(name.Trim().ToLowerInvariant());
                var root = new GameObject("Animation pickup cue fixture");
                root.transform.SetParent(fixtureRoot.transform, false);
                root.SetActive(false);
                var box = root.AddComponent<BoxCollider2D>();
                box.isTrigger = true;
                var trash = (MonoBehaviour)root.AddComponent(asm.GetType("EcoQuest.TrashItem"));
                InvokeOn(trash, "SetData", data);
                root.SetActive(true);
                while (items.Count < capacity)
                    items.Add(data);
                PAState(a, true, false, LevelSpeed, 0);
                PAExpect(a, "Walk");
                InvokeOn(trash, "Interact", fixturePlayer);
                PATicks(a, 5);
                PAAssert(a, "Walk", "Rejected full-bag pickup must not trigger Collect.");
                Assert.That(
                    (bool)trash.GetType().GetProperty("CanInteract").GetValue(trash),
                    Is.True
                );
                items.RemoveAt(items.Count - 1);
                InvokeOn(trash, "Interact", fixturePlayer);
                PAExpect(a, "Collect", 4);
                Assert.That(
                    (bool)trash.GetType().GetProperty("CanInteract").GetValue(trash),
                    Is.False
                );
                PAEndGroundCue(a, 1);
            }
            finally
            {
                seen.Clear();
                foreach (var key in oldSeen)
                    seen.Add(key);
                notified.Clear();
                foreach (var key in oldNotified)
                    notified.Add(key);
                loadedField.SetValue(null, oldLoaded);
                codex.GetField("account", staticFields).SetValue(null, oldAccount);
                codex.GetField("hasAttempt", staticFields).SetValue(null, oldHasAttempt);
                codex.GetField("attemptSeen", staticFields).SetValue(null, oldAttemptSeen);
                codex.GetField("attemptNotified", staticFields).SetValue(null, oldAttemptNotified);
                codex.GetField("attemptAccount", staticFields).SetValue(null, oldAttemptAccount);
                if (prefExisted)
                    PlayerPrefs.SetString(prefsKey, prefValue);
                else
                    PlayerPrefs.DeleteKey(prefsKey);
                if (notifiedExisted)
                    PlayerPrefs.SetString(notifiedKey, notifiedValue);
                else
                    PlayerPrefs.DeleteKey(notifiedKey);
                PlayerPrefs.Save();
                UnityEngine.Object.DestroyImmediate(data);
            }
            yield break;
        }

        // Covers: airborne pickup does not override jump.
        [UnityTest, Category("PA_Module"), Category("PA_T07"), Category("PA_Risk")]
        public IEnumerator PA_T07_AirbornePickupDoesNotOverrideJump()
        {
            var a = PASetup();
            PAState(a, false, false, 0, 3);
            PAExpect(a, "Jump");
            PACollect(a);
            PATicks(a, 5);
            PAAssert(a, "Jump", "Rising action priority");
            yield break;
        }

        // Covers: airborne pickup does not override fall.
        [UnityTest, Category("PA_Module"), Category("PA_T07"), Category("PA_Risk")]
        public IEnumerator PA_T07_AirbornePickupDoesNotOverrideFall()
        {
            var a = PASetup();
            PAState(a, false, false, 0, -3);
            PAExpect(a, "Fall");
            PACollect(a);
            PATicks(a, 5);
            PAAssert(a, "Fall", "Falling action priority");
            yield break;
        }

        // Covers: jump during collect.
        [UnityTest, Category("PA_Integration"), Category("PA_T07"), Category("PA_Risk")]
        public IEnumerator PA_T07_JumpDuringCollect()
        {
            var a = PASetup();
            LevelProfile();
            PAStartGroundCue(a, 0);
            Fixed();
            Assert.That(Grounded, Is.True, "Actual level-profile pre-jump support");
            Input(0, 0, true);
            Assert.That(Grounded, Is.False, "Controller must clear grounded at launch");
            Assert.That(body.velocity.y, Is.EqualTo(LevelJump).Within(Vtol), "Actual jump impulse");
            Fixed();
            Assert.That(Physics2D.Simulate(Step), Is.True);
            for (int i = 0; i < 3; i++)
            {
                Fixed();
                Assert.That(Physics2D.Simulate(Step), Is.True);
                PATick(a);
            }
            Assert.That(body.velocity.y, Is.GreaterThan(0f), "Actual rising player required");
            Assert.That(Grounded, Is.False, "Controller support before animation verdict");
            PAExpect(a, "Jump", 5);
            yield break;
        }

        // Covers: queued collect cancelled before jump evaluation.
        [UnityTest, Category("PA_Module"), Category("PA_T07"), Category("PA_Regression")]
        public IEnumerator PA_T07_QueuedCollectCancelledBeforeJumpEvaluation()
        {
            var a = PASetup();
            PACollect(a);
            PAState(a, false, false, 0, 3f);
            PAExpect(a, "Jump", 5);
            PAState(a, false, false, 0, -3f);
            PAExpect(a, "Fall", 5);
            PAState(a, true, false, 0, 0);
            PAExpect(a, "Idle", 5);
            for (int i = 0; i < PACollectBudget(a); i++)
            {
                PATick(a);
                PAAssert(a, "Idle", "Stale Collect trigger must not replay on landing");
            }
            yield break;
        }

        // Covers: collect interrupted by fall and no delayed replay.
        [UnityTest, Category("PA_Module"), Category("PA_T07"), Category("PA_Regression")]
        public IEnumerator PA_T07_CollectInterruptedByFallAndNoDelayedReplay()
        {
            var a = PASetup();
            PAStartGroundCue(a, 1);
            PAState(a, false, false, LevelSpeed, -3f);
            PAExpect(a, "Fall", 5);
            PAState(a, true, false, LevelSpeed, 0f);
            PAExpect(a, "Walk", 5);
            for (int i = 0; i < PACollectBudget(a); i++)
            {
                PATick(a);
                PAAssert(a, "Walk", "Interrupted pickup must not replay on landing");
            }
            yield break;
        }

        // Covers: grab hold release and jump pose.
        [UnityTest, Category("PA_Integration"), Category("PA_T08")]
        public IEnumerator PA_T08_GrabHoldReleaseAndJumpPose()
        {
            var a = PASetup(true);
            LevelProfile();
            var crate = MakeCrate(1f);
            var push = (Sprite)PAField(a, "pushingPose").GetValue(a.Script);
            Acquire(crate);
            PATicks(a, 3);
            Assert.That(a.Renderer.sprite, Is.SameAs(push), "Stationary grab uses Push");
            for (int i = 0; i < 5; i++)
            {
                Phys(1);
                PATick(a);
            }
            Assert.That(Pushing, Is.True);
            Assert.That(a.Renderer.sprite, Is.SameAs(push), "Moving grab uses Push");
            Call("ReleaseCrate");
            Input(-1);
            Fixed();
            PAExpect(a, "Walk");
            Assert.That(a.Renderer.sprite, Is.Not.SameAs(push));
            crate.Component.gameObject.SetActive(false);
            Input(0);
            Fixed();
            PAExpect(a, "Idle");
            var second = MakeCrate(-1f);
            Acquire(second);
            PATicks(a, 3);
            Assert.That(a.Renderer.sprite, Is.SameAs(push));
            Phys(0, 0, true);
            PAExpect(a, "Jump");
            Assert.That(Pushing, Is.False);
            Assert.That(a.Renderer.sprite, Is.Not.SameAs(push));
            yield break;
        }

        // Covers: celebration overrides normal pose.
        [UnityTest, Category("PA_Module"), Category("PA_T09")]
        public IEnumerator PA_T09_CelebrationOverridesNormalPose()
        {
            var a = PASetup(true);
            PAState(a, true, false, LevelSpeed, 0);
            PAExpect(a, "Walk");
            var celebration = Resources.Load<Sprite>("Characters/Tayin_Celebrate");
            Assert.That(celebration, Is.Not.Null, "Actual shared resource");
            InvokeOn(a.Script, "Celebrate");
            Assert.That(a.Animator.enabled, Is.False);
            Assert.That(a.Renderer.sprite, Is.SameAs(celebration));
            PAState(a, false, false, 0, -4);
            PATicks(a, 8);
            Assert.That(a.Renderer.sprite, Is.SameAs(celebration));
            InvokeOn(a.Script, "Celebrate");
            PATicks(a, 3);
            Assert.That(a.Animator.enabled, Is.False);
            Assert.That(a.Renderer.sprite, Is.SameAs(celebration));
            yield break;
        }

        private bool PAInsideTop(CrateFixture c)
        {
            Bounds p = shape.bounds;
            Bounds d = c.Shape.bounds;
            return shape.IsTouching(c.Shape)
                && p.center.x >= d.min.x
                && p.center.x <= d.max.x
                && Mathf.Abs(p.min.y - d.max.y) <= .09f
                && Mathf.Abs(body.velocity.y - c.Body.velocity.y) <= .08f
                && PATopContact(c);
        }

        private bool PATopContact(CrateFixture c)
        {
            var contacts = new ContactPoint2D[8];
            int count = shape.GetContacts(contacts);
            for (int i = 0; i < count; i++)
                if (
                    (contacts[i].collider == c.Shape || contacts[i].otherCollider == c.Shape)
                    && Mathf.Abs(contacts[i].normal.y) >= .55f
                )
                    return true;
            return false;
        }

        private string PAEdgeEvidence(CrateFixture c, AnimationRig a)
        {
            Bounds p = shape.bounds;
            Bounds d = c.Shape.bounds;
            return $"contact={shape.IsTouching(c.Shape)} pcGrounded={Grounded} "
                + $"centerOffset={p.center.x - d.center.x:F4} deckHalf={d.extents.x:F4} "
                + $"feetGap={p.min.y - d.max.y:F4} playerVy={body.velocity.y:F4} "
                + $"deckVy={c.Body.velocity.y:F4}; "
                + PAInfo(a);
        }

        private void PAFloatingStep(CrateFixture c, AnimationRig a, float h = 0)
        {
            FloatingStep(c, h);
            PATick(a);
        }

        private void PAStableLanding(CrateFixture c, AnimationRig a, string context)
        {
            int stable = 0;
            for (int i = 0; i < 100; i++)
            {
                PAFloatingStep(c, a);
                stable = PAInsideTop(c) ? stable + 1 : 0;
                if (stable >= 5)
                {
                    string evidence = PAEdgeEvidence(c, a);
                    TestContext.WriteLine(context + " " + evidence);
                    Assert.That(
                        Grounded,
                        Is.True,
                        "CONTROLLER: supported stationary player reported airborne. " + evidence
                    );
                    Assert.That(
                        a.Animator.GetBool("IsGrounded"),
                        Is.True,
                        "ANIMATOR parameter mapping. " + evidence
                    );
                    PAExpect(a, "Idle", 5);
                    PAAssert(a, "Idle", "ANIMATOR: stable support should show Idle. " + evidence);
                    return;
                }
            }
            Assert.Fail(
                "PHYSICS: no stable inner-top support within 2 seconds. "
                    + context
                    + " "
                    + PAEdgeEvidence(c, a)
            );
        }

        private IEnumerator PAJumpLandOnCrate(int side)
        {
            var a = PASetup();
            var c = FloatingSupport();
            for (int i = 0; i < 120; i++)
                PAFloatingStep(c, a);
            if (side != 0)
            {
                float x = c.Shape.bounds.center.x + side * (c.Shape.bounds.extents.x - .10f);
                SetFeet(x, c.Shape.bounds.max.y + .10f);
                body.velocity = c.Body.velocity;
                for (int i = 0; i < 60; i++)
                    PAFloatingStep(c, a);
                Assert.That(
                    Mathf.Abs(shape.bounds.center.x - c.Shape.bounds.center.x),
                    Is.EqualTo(c.Shape.bounds.extents.x - .10f).Within(.08f),
                    "Controlled near-edge start"
                );
            }
            PAStableLanding(c, a, "Before jumping");
            Input(0, 0, true);
            Assert.That(Grounded, Is.False, "Controller start jump");
            PAExpect(a, "Jump");
            bool descending = false;
            bool firstContact = false;
            for (int i = 0; i < 150; i++)
            {
                PAFloatingStep(c, a);
                if (!Grounded && body.velocity.y < -.3f && !descending)
                {
                    PAExpect(a, "Fall");
                    descending = true;
                }
                if (descending && PAInsideTop(c))
                {
                    firstContact = true;
                    break;
                }
            }
            Assert.That(descending, Is.True, "Actual descent required");
            Assert.That(
                firstContact,
                Is.True,
                "PHYSICS: jump did not return to inner crate top. " + PAEdgeEvidence(c, a)
            );
            PAStableLanding(c, a, "After landing");
            if (side != 0)
                Assert.That(
                    Mathf.Abs(shape.bounds.center.x - c.Shape.bounds.center.x),
                    Is.EqualTo(c.Shape.bounds.extents.x - .10f).Within(.08f),
                    "Landing actually stayed near the edge"
                );
            yield break;
        }

        // Covers: floating crate center jump landing.
        [UnityTest, Category("PA_Integration"), Category("PA_T10")]
        public IEnumerator PA_T10_FloatingCrateCenterJumpLanding() => PAJumpLandOnCrate(0);

        // Covers: floating crate walk off switches to fall.
        [UnityTest, Category("PA_Integration"), Category("PA_T11")]
        public IEnumerator PA_T11_FloatingCrateWalkOffSwitchesToFall()
        {
            var a = PASetup();
            var c = FloatingSupport();
            for (int i = 0; i < 120; i++)
                PAFloatingStep(c, a);
            PAStableLanding(c, a, "Before walk-off");
            bool clear = false;
            for (int i = 0; i < 35; i++)
            {
                PAFloatingStep(c, a, 1);
                if (shape.bounds.min.x > c.Shape.bounds.max.x + .15f)
                {
                    clear = true;
                    break;
                }
            }
            Assert.That(clear, Is.True, "PHYSICS: unable to leave crate.");
            for (int i = 0; i < 5; i++)
                PAFloatingStep(c, a, 1);
            Assert.That(Grounded, Is.False, "CONTROLLER: still grounded past crate.");
            Assert.That(body.velocity.y, Is.LessThan(-.1f), "PHYSICS: should descend.");
            PAExpect(a, "Fall");
            yield break;
        }

        // Covers: return to restores grounded pose.
        [UnityTest, Category("PA_Integration"), Category("PA_T13")]
        public IEnumerator PA_T13_ReturnToRestoresGroundedPose()
        {
            var a = PASetup();
            LevelProfile();
            Vector2 checkpoint = body.position;
            Phys(0, 0, true);
            PAExpect(a, "Jump");
            for (int i = 0; i < 5; i++)
            {
                Phys();
                PATick(a);
            }
            Call("ReturnTo", checkpoint);
            for (int i = 0; i < 15; i++)
            {
                Phys();
                PATick(a);
            }
            Assert.That(
                shape.IsTouching(fixtureFloor),
                Is.True,
                "Actual support after controlled ReturnTo"
            );
            Assert.That(Grounded, Is.True, "Controller state after ReturnTo");
            PAExpect(a, "Idle");
            Assert.That(a.Animator.speed, Is.EqualTo(1f));
            yield break;
        }
    }
}
#endif
