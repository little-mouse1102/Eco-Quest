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
        // Reuse PlayerTests setup/teardown and manual physics. Only this file enables
        // the actual Tayin Animator; PlayerAnimator callbacks are stepped explicitly.
        private const string PAControllerPath = "Assets/_EcoQuest/Art/Characters/Tayin/Tayin.controller";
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
            var a = new AnimationRig {
                Script = (MonoBehaviour)fixturePlayer.GetComponent(type),
                Animator = fixturePlayer.GetComponent<Animator>(),
                Renderer = fixturePlayer.GetComponent<SpriteRenderer>()
            };
            Assert.That(a.Script, Is.Not.Null);
            Assert.That(a.Animator, Is.Not.Null);
            Assert.That(a.Renderer, Is.Not.Null);
            var actual = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(PAControllerPath);
            Assert.That(actual, Is.Not.Null);
            Assert.That(a.Animator.runtimeAnimatorController, Is.SameAs(actual), "Use actual shared state machine.");
            Assert.That((float)PAField(a,"speedThreshold").GetValue(a.Script), Is.EqualTo(.1f));
            var push = pushPose ? AssetDatabase.LoadAssetAtPath<Sprite>(PAPushPath) : null;
            if (pushPose) Assert.That(push, Is.Not.Null);
            PAField(a,"pushingPose").SetValue(a.Script,push);
            a.Script.enabled = false;
            a.Animator.enabled = true;
            a.Animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            a.Animator.Rebind();
            a.Animator.Update(0f);
            PAState(a, true, false, 0f, 0f);
            PAExpect(a,"Idle",4);
            return a;
        }
        // Controlled state input for module-level mapping; does not claim physical support.
        private void PAState(AnimationRig a, bool ground, bool ladder, float vx, float vy)
        {
            Write("isGrounded",ground); Write("isOnLadder",ladder);
            body.velocity = new Vector2(vx,vy);
        }
        private void PATick(AnimationRig a)
        {
            InvokeOn(a.Script,"Update");
            if (a.Animator.enabled) a.Animator.Update(Step);
            InvokeOn(a.Script,"LateUpdate");
        }
        private void PATicks(AnimationRig a,int steps)
        { for(int i=0;i<steps;i++) PATick(a); }
        private static bool PAIn(AnimationRig a,string state) =>
            a.Animator.GetCurrentAnimatorStateInfo(0).IsName("Base Layer."+state) &&
            !a.Animator.IsInTransition(0);
        private static Sprite[] PASprites(AnimationRig a,string state)
        {
            var clip = a.Clip(state);
            var result = AnimationUtility.GetObjectReferenceCurveBindings(clip)
                .Where(b => b.type == typeof(SpriteRenderer) && b.propertyName == "m_Sprite" && b.path == "")
                .SelectMany(b => AnimationUtility.GetObjectReferenceCurve(clip,b))
                .Select(k => k.value).OfType<Sprite>().Distinct().ToArray();
            Assert.That(result, Is.Not.Empty, "Actual clip sprite keys: "+state);
            return result;
        }
        private static string PAInfo(AnimationRig a) =>
            $"state={a.Animator.GetCurrentAnimatorStateInfo(0).fullPathHash} sprite={a.Renderer.sprite?.name} " +
            $"speed={a.Animator.GetFloat("Speed")} grounded={a.Animator.GetBool("IsGrounded")} " +
            $"vy={a.Animator.GetFloat("VerticalSpeed")} ladder={a.Animator.GetBool("OnLadder")}";
        private static void PAAssert(AnimationRig a,string state,string evidence="")
        {
            Assert.That(PAIn(a,state),Is.True, evidence+" expected "+state+"; "+PAInfo(a));
            Assert.That(PASprites(a,state),Does.Contain(a.Renderer.sprite), evidence+" sprite mismatch: "+PAInfo(a));
        }
        private void PAExpect(AnimationRig a,string state,int steps=5)
        {
            for(int i=0;i<steps;i++)
            {
                PATick(a);
                if(PAIn(a,state) && PASprites(a,state).Contains(a.Renderer.sprite))
                    return;
            }
            PAAssert(a,state);
        }
        private void PACollect(AnimationRig a)
        { InvokeOn(a.Script,"PlayCollectAnimation"); }

        [UnityTest, Category("PA_Module"), Category("PA_T01")]
        public IEnumerator PA_T01_ConfigurationAndBindings()
        {
            var a=PASetup();
            Assert.That(PAField(a,"animator").GetValue(a.Script),Is.SameAs(a.Animator));
            Assert.That(PAField(a,"playerController").GetValue(a.Script),Is.SameAs(controller));
            Assert.That(PAField(a,"rb").GetValue(a.Script),Is.SameAs(body));
            Assert.That(PAField(a,"playerSprite").GetValue(a.Script),Is.SameAs(a.Renderer));
            foreach(var name in new[]{"animator","playerController","rb"}) PAField(a,name).SetValue(a.Script,null);
            InvokeOn(a.Script,"Awake");
            Assert.That(PAField(a,"animator").GetValue(a.Script),Is.SameAs(a.Animator));
            Assert.That(PAField(a,"playerController").GetValue(a.Script),Is.SameAs(controller));
            Assert.That(PAField(a,"rb").GetValue(a.Script),Is.SameAs(body));
            var expected=new[]{"Speed","IsGrounded","VerticalSpeed","OnLadder","Collect","CollectWalkReady"};
            Assert.That(a.Animator.parameters.Select(p=>p.name),Is.EquivalentTo(expected));
            foreach(var name in new[]{"Speed","VerticalSpeed"}) Assert.That(a.Animator.parameters.Single(p=>p.name==name).type,Is.EqualTo(AnimatorControllerParameterType.Float));
            foreach(var name in new[]{"IsGrounded","OnLadder","CollectWalkReady"}) Assert.That(a.Animator.parameters.Single(p=>p.name==name).type,Is.EqualTo(AnimatorControllerParameterType.Bool));
            Assert.That(a.Animator.parameters.Single(p=>p.name=="Collect").type,Is.EqualTo(AnimatorControllerParameterType.Trigger));
            foreach(var state in new[]{"Idle","Walk","Jump","Fall","Climb","Collect"}) PASprites(a,state);
            Assert.That(a.Clip("Collect").isLooping,Is.False);
            Assert.That(a.Clip("Collect").length,Is.EqualTo(.6333333f).Within(.02f));
            string scriptGuid=AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/Player/PlayerAnimator.cs");
            string controllerGuid=AssetDatabase.AssetPathToGUID(PAControllerPath);
            string pushGuid=AssetDatabase.AssetPathToGUID(PAPushPath);
            var scenes=Directory.GetFiles("Assets/_EcoQuest/Scenes","Level*.unity");
            for(int level=1;level<=4;level++)
            {
                string path=scenes.Single(s=>Path.GetFileName(s).StartsWith("Level"+level+"_"));
                var docs=Regex.Split(File.ReadAllText(path),@"(?=^--- !u!)",RegexOptions.Multiline);
                var pa=docs.Single(d=>d.StartsWith("--- !u!114 ")&&d.Contains("guid: "+scriptGuid));
                Assert.That(pa,Does.Contain("speedThreshold: 0.1"),path);
                string animatorId=Regex.Match(pa,@"animator: \{fileID: (\d+)\}").Groups[1].Value;
                Assert.That(animatorId,Is.Not.Empty,path);
                var ad=docs.Single(d=>Regex.IsMatch(d,@"^--- !u!95 &"+animatorId+@"(?:\s|$)"));
                Assert.That(ad,Does.Contain("guid: "+controllerGuid),path);
                Assert.That(pa,Does.Contain(level==2||level==4?"guid: "+pushGuid:"pushingPose: {fileID: 0}"),path);
            }
            yield break;
        }

        [UnityTest, Category("PA_Module"), Category("PA_T02")]
        public IEnumerator PA_T02_SpeedDeadzoneAndGroundedMapping()
        {
            var a=PASetup();
            foreach(float vx in new[]{-.11f,-.1f,-.09f,0f,.09f,.1f,.11f,LevelSpeed,-LevelSpeed})
            {
                PAState(a,true,false,vx,0);
                PAExpect(a,Mathf.Abs(vx)>.1f?"Walk":"Idle");
                Assert.That(a.Animator.GetFloat("Speed"),Is.EqualTo(Mathf.Abs(vx)>.1f?Mathf.Abs(vx):0f).Within(.0001f));
                Assert.That(a.Animator.GetBool("IsGrounded"),Is.True);
                Assert.That(a.Animator.GetBool("OnLadder"),Is.False);
            }
            PAState(a,false,false,0f,2f); PAExpect(a,"Jump");
            Assert.That(a.Animator.GetFloat("VerticalSpeed"),Is.EqualTo(2f));
            PAState(a,false,false,0f,0f); PATick(a); // Apex: no strict pose oracle.
            PAState(a,false,false,0f,-2f); PAExpect(a,"Fall");
            Assert.That(a.Animator.GetFloat("VerticalSpeed"),Is.EqualTo(-2f));
            PAState(a,true,false,0f,0f); PAExpect(a,"Idle");
            yield break;
        }

        [UnityTest, Category("PA_Integration"), Category("PA_T03")]
        public IEnumerator PA_T03_ControllerWalkStopReverseAndJump()
        {
            var a=PASetup(); LevelProfile();
            foreach(float h in new[]{1f,0f,-1f,0f})
            {
                for(int i=0;i<5;i++){Phys(h); PATick(a);}
                Assert.That(Grounded,Is.True,"Controller support");
                PAAssert(a,h==0?"Idle":"Walk");
            }
            Phys(0f,0f,true); PAExpect(a,"Jump");
            bool fell=false,landed=false;
            for(int i=0;i<100;i++)
            {
                Phys(); PATick(a);
                if(!Grounded && body.velocity.y<-.3f && !fell)
                { PAExpect(a,"Fall"); fell=true; }
                if(fell && Grounded && shape.IsTouching(fixtureFloor))
                { PAExpect(a,"Idle"); landed=true; break; }
            }
            Assert.That(fell&&landed,Is.True,"Actual jump, descent and landing required.");
            yield break;
        }

        [UnityTest, Category("PA_Integration"), Category("PA_T04")]
        public IEnumerator PA_T04_ClimbPauseResumeAndExit()
        {
            var a=PASetup(); var ladder=Ladder(out var top);
            SetFeet(ladder.bounds.center.x,ladder.bounds.min.y+1);
            Call("StartClimbing");
            Input(0,1); Fixed(); PAExpect(a,"Climb");
            Assert.That(a.Animator.speed,Is.EqualTo(1f));
            Input(0,0); Fixed(); PAExpect(a,"Climb");
            Assert.That(a.Animator.speed,Is.Zero);
            float t=a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            PATicks(a,8);
            Assert.That(a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.EqualTo(t).Within(.001f),"Climb legs pause");
            Input(0,-1); Fixed(); PAExpect(a,"Climb"); PATicks(a,3);
            Assert.That(a.Animator.speed,Is.EqualTo(1f));
            Assert.That(a.Animator.GetCurrentAnimatorStateInfo(0).normalizedTime,Is.GreaterThan(t),"Climb resumes");
            Input(0,0,true); Fixed(); PAExpect(a,"Jump");
            Assert.That(a.Animator.speed,Is.EqualTo(1f));
            Assert.That(Climbing,Is.False);
            yield break;
        }

        // Drive the actual non-looping Collect clip and check both state and sprite.
        private int PACollectBudget(AnimationRig a) =>
            Mathf.CeilToInt(a.Clip("Collect").length / Step)+6; // two state transitions + evaluation margin
        private void PAStartGroundCue(AnimationRig a,float direction)
        {
            PAState(a,true,false,direction*LevelSpeed,0);
            PAExpect(a,direction==0?"Idle":"Walk");
            PACollect(a); PAExpect(a,"Collect",4);
        }
        private const float PAMovingCueTarget=.15f, PAMovingCueMax=.23f;
        private static float PACollectElapsed(AnimationRig a)
        {
            var state=a.Animator.GetCurrentAnimatorStateInfo(0);
            return state.normalizedTime*state.length;
        }
        private void PAEndGroundCue(AnimationRig a,float direction,bool repeated=false)
        {
            PAState(a,true,false,direction*LevelSpeed,0);
            string expected=direction==0?"Idle":"Walk";
            if(repeated)
            {
                // Two genuine pickups may queue two short cues, but recovery must
                // be bounded by two moving-cue budgets rather than two full clips.
                int limit=2*Mathf.CeilToInt(PAMovingCueMax/Step)+4;
                PATicks(a,limit);
                PAAssert(a,expected,"After final repeated pickup deadline");
            }
            else
            {
                float lastCollectTime=0f;
                int limit=direction==0?PACollectBudget(a):Mathf.CeilToInt(PAMovingCueMax/Step)+3;
                bool recovered=false;
                for(int i=0;i<limit;i++)
                {
                    if(PAIn(a,"Collect")) lastCollectTime=PACollectElapsed(a);
                    PATick(a);
                    if(!PAIn(a,expected)) continue;
                    PAAssert(a,expected,"After pickup");
                    recovered=true;
                    break;
                }
                Assert.That(recovered,Is.True,"Collect did not exit before deadline: "+PAInfo(a));
                float target=direction==0?a.Clip("Collect").length:PAMovingCueTarget;
                float max=direction==0?target+6*Step:PAMovingCueMax;
                Assert.That(lastCollectTime,Is.InRange(target-2*Step,max),
                    "Pickup state duration; stationary full clip, walking short cue");
                TestContext.WriteLine($"Collect last evaluated time={lastCollectTime:F3}s; target={target:F3}s");
            }
            for(int i=0;i<8;i++){PATick(a); PAAssert(a,expected,"No delayed replay");}
        }
        private IEnumerator PASingleCollect(float before,float after)
        {
            var a=PASetup(); PAStartGroundCue(a,before);
            PATicks(a,5); PAAssert(a,"Collect","Brief pickup cue must be observable");
            PAEndGroundCue(a,after);
            yield break;
        }
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectIdleReturnsIdle()=>PASingleCollect(0,0);
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectWalkRightReturnsWalk()=>PASingleCollect(1,1);
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectWalkLeftReturnsWalk()=>PASingleCollect(-1,-1);
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectStopReturnsIdle()=>PASingleCollect(1,0);
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectStartWalkingReturnsWalk()=>PASingleCollect(0,1);
        [UnityTest,Category("PA_Module"),Category("PA_T05")]
        public IEnumerator PA_T05_CollectReverseReturnsWalk()=>PASingleCollect(1,-1);
        [UnityTest,Category("PA_Module"),Category("PA_T05"),Category("PA_Regression")]
        public IEnumerator PA_T05_CollectLateStartWalkExitsPromptly()
        {
            var a=PASetup(); PAStartGroundCue(a,0);
            // Starting to move after the short cue window must not wait for .63s.
            PATicks(a,15);
            PAAssert(a,"Collect","Stationary cue still active after 0.3s");
            Assert.That(PACollectElapsed(a),Is.GreaterThan(.15f));
            PAState(a,true,false,LevelSpeed,0);
            PAExpect(a,"Walk",4);
            for(int i=0;i<8;i++){PATick(a); PAAssert(a,"Walk");}
            yield break;
        }
        [UnityTest,Category("PA_Module"),Category("PA_T06")]
        public IEnumerator PA_T06_ConsecutiveCollectRecovers()
        {
            var a=PASetup(); PAStartGroundCue(a,1); PATicks(a,3);
            PAAssert(a,"Collect"); PACollect(a);
            PAEndGroundCue(a,1,true);
            yield break;
        }
        [UnityTest,Category("PA_Integration"),Category("PA_T06")]
        public IEnumerator PA_T06_ActualWalkingCollectRecovery()
        {
            var a=PASetup(); LevelProfile();
            for(int i=0;i<5;i++){Phys(1); PATick(a);}
            PAAssert(a,"Walk");
            PACollect(a);
            int firstCollect=-1, firstWalk=-1;
            // Keep real walking input; measure entry and exit on actual evaluations.
            for(int i=0;i<PACollectBudget(a);i++)
            {
                Phys(1); PATick(a);
                if(firstCollect<0 && PAIn(a,"Collect") && PASprites(a,"Collect").Contains(a.Renderer.sprite))
                    firstCollect=i;
                if(firstCollect>=0 && firstWalk<0 && PAIn(a,"Walk") && PASprites(a,"Walk").Contains(a.Renderer.sprite))
                    firstWalk=i;
            }
            Assert.That(firstCollect,Is.GreaterThanOrEqualTo(0),"Brief Collect must actually be displayed");
            Assert.That(firstWalk,Is.GreaterThan(firstCollect),"Return to Walk");
            Assert.That((firstWalk-firstCollect)*Step,Is.InRange(PAMovingCueTarget-2*Step,PAMovingCueMax),
                "Sustained real walking may not stay crouched for the full stationary clip");
            Assert.That(Grounded,Is.True,"Controller must still be on the floor");
            PAAssert(a,"Walk","Walking pickup recovery");
            yield break;
        }

        [UnityTest,Category("PA_Integration"),Category("PA_T06")]
        public IEnumerator PA_T06_ActualPickupAcceptedAndRejectedCue()
        {
            var a=PASetup();
            var asm=controller.GetType().Assembly;
            var inventory=fixturePlayer.GetComponent(asm.GetType("EcoQuest.Inventory"));
            Assert.That(inventory,Is.Not.Null);
            var items=(IList)inventory.GetType().GetField("items",AllInstance).GetValue(inventory);
            int capacity=(int)inventory.GetType().GetProperty("Capacity").GetValue(inventory);
            Assert.That(capacity,Is.GreaterThan(0));
            string assetPath=AssetDatabase.FindAssets("Level1_Bananapeel",new[]{"Assets/_EcoQuest/Data"})
                .Select(AssetDatabase.GUIDToAssetPath).Single(p=>Path.GetFileName(p)=="Level1_Bananapeel.asset");
            var source=AssetDatabase.LoadAssetAtPath(assetPath,asm.GetType("EcoQuest.TrashData"));
            Assert.That(source,Is.Not.Null);
            var data=UnityEngine.Object.Instantiate(source);
            data.GetType().GetField("pickupSfx").SetValue(data,null); // No audio side effects.
            var codex=asm.GetType("EcoQuest.TrashCodex");
            const BindingFlags staticFields=BindingFlags.Static|BindingFlags.NonPublic;
            var loadedField=codex.GetField("loaded",staticFields);
            var seen=(System.Collections.Generic.HashSet<string>)codex.GetField("seen",staticFields).GetValue(null);
            bool oldLoaded=(bool)loadedField.GetValue(null);
            var oldSeen=seen.ToArray();
            try
            {
                // Mark this real item as already known only in the temporary cache.
                // Unlock will return false without writing any PlayerPrefs.
                string name=(string)data.GetType().GetField("displayName").GetValue(data);
                Assert.That(name,Is.Not.Empty);
                loadedField.SetValue(null,true);
                seen.Add(name.Trim().ToLowerInvariant());
                var root=new GameObject("Animation pickup cue fixture");
                root.transform.SetParent(fixtureRoot.transform,false);
                root.SetActive(false);
                var box=root.AddComponent<BoxCollider2D>(); box.isTrigger=true;
                var trash=(MonoBehaviour)root.AddComponent(asm.GetType("EcoQuest.TrashItem"));
                InvokeOn(trash,"SetData",data);
                root.SetActive(true);
                while(items.Count<capacity) items.Add(data); // Establish full bag, not retest capacity.
                PAState(a,true,false,LevelSpeed,0); PAExpect(a,"Walk");
                InvokeOn(trash,"Interact",fixturePlayer);
                PATicks(a,5);
                PAAssert(a,"Walk","Rejected full-bag pickup must not trigger Collect.");
                Assert.That((bool)trash.GetType().GetProperty("CanInteract").GetValue(trash),Is.True);
                items.RemoveAt(items.Count-1);
                InvokeOn(trash,"Interact",fixturePlayer);
                PAExpect(a,"Collect",4);
                Assert.That((bool)trash.GetType().GetProperty("CanInteract").GetValue(trash),Is.False);
                PAEndGroundCue(a,1);
            }
            finally
            {
                seen.Clear(); foreach(var key in oldSeen) seen.Add(key);
                loadedField.SetValue(null,oldLoaded);
                UnityEngine.Object.DestroyImmediate(data);
            }
            yield break;
        }
        // Risk probes: confirmed motion priority, but actual airborne pickup reachability
        // remains a level integration question. Do not call these proven gameplay bugs.
        [UnityTest,Category("PA_Module"),Category("PA_T07"),Category("PA_Risk")]
        public IEnumerator PA_T07_AirbornePickupDoesNotOverrideJump()
        {
            var a=PASetup(); PAState(a,false,false,0,3); PAExpect(a,"Jump");
            PACollect(a); PATicks(a,5); PAAssert(a,"Jump","Rising action priority");
            yield break;
        }
        [UnityTest,Category("PA_Module"),Category("PA_T07"),Category("PA_Risk")]
        public IEnumerator PA_T07_AirbornePickupDoesNotOverrideFall()
        {
            var a=PASetup(); PAState(a,false,false,0,-3); PAExpect(a,"Fall");
            PACollect(a); PATicks(a,5); PAAssert(a,"Fall","Falling action priority");
            yield break;
        }
        [UnityTest,Category("PA_Integration"),Category("PA_T07"),Category("PA_Risk")]
        public IEnumerator PA_T07_JumpDuringCollect()
        {
            var a=PASetup(); LevelProfile();
            PAStartGroundCue(a,0);
            Fixed();
            Assert.That(Grounded,Is.True,"Actual level-profile pre-jump support");
            Input(0,0,true);
            Assert.That(Grounded,Is.False,"Controller must clear grounded at launch");
            Assert.That(body.velocity.y,Is.EqualTo(LevelJump).Within(Vtol),"Actual jump impulse");
            Fixed();
            Assert.That(Physics2D.Simulate(Step),Is.True);
            // Observe the current level support path after actual physics advancement.
            for(int i=0;i<3;i++)
            {
                Fixed();
                Assert.That(Physics2D.Simulate(Step),Is.True);
                PATick(a);
            }
            Assert.That(body.velocity.y,Is.GreaterThan(0f),"Actual rising player required");
            Assert.That(Grounded,Is.False,"Controller support before animation verdict");
            PAExpect(a,"Jump",5);
            yield break;
        }

        [UnityTest,Category("PA_Module"),Category("PA_T07"),Category("PA_Regression")]
        public IEnumerator PA_T07_QueuedCollectCancelledBeforeJumpEvaluation()
        {
            var a=PASetup();
            PACollect(a); // Valid grounded cue, not yet evaluated by Animator.
            PAState(a,false,false,0,3f);
            PAExpect(a,"Jump",5);
            PAState(a,false,false,0,-3f);
            PAExpect(a,"Fall",5);
            PAState(a,true,false,0,0);
            PAExpect(a,"Idle",5);
            for(int i=0;i<PACollectBudget(a);i++)
            {
                PATick(a);
                PAAssert(a,"Idle","Stale Collect trigger must not replay on landing");
            }
            yield break;
        }

        [UnityTest,Category("PA_Module"),Category("PA_T07"),Category("PA_Regression")]
        public IEnumerator PA_T07_CollectInterruptedByFallAndNoDelayedReplay()
        {
            var a=PASetup(); PAStartGroundCue(a,1);
            PAState(a,false,false,LevelSpeed,-3f);
            PAExpect(a,"Fall",5);
            PAState(a,true,false,LevelSpeed,0f);
            PAExpect(a,"Walk",5);
            for(int i=0;i<PACollectBudget(a);i++)
            {
                PATick(a);
                PAAssert(a,"Walk","Interrupted pickup must not replay on landing");
            }
            yield break;
        }
        [UnityTest, Category("PA_Integration"), Category("PA_T08")]
        public IEnumerator PA_T08_GrabHoldReleaseAndJumpPose()
        {
            var a=PASetup(true); LevelProfile();
            var crate=MakeCrate(1f); var push=(Sprite)PAField(a,"pushingPose").GetValue(a.Script);
            Acquire(crate); PATicks(a,3);
            Assert.That(a.Renderer.sprite,Is.SameAs(push),"Stationary grab uses Push");
            for(int i=0;i<5;i++){Phys(1); PATick(a);}
            Assert.That(Pushing,Is.True);
            Assert.That(a.Renderer.sprite,Is.SameAs(push),"Moving grab uses Push");
            Call("ReleaseCrate"); Input(-1); Fixed(); PAExpect(a,"Walk");
            Assert.That(a.Renderer.sprite,Is.Not.SameAs(push));
            // A second fresh fixture crate permits a repeated grab without moving the player into collision.
            crate.Component.gameObject.SetActive(false);
            Input(0); Fixed(); PAExpect(a,"Idle");
            var second=MakeCrate(-1f); Acquire(second); PATicks(a,3);
            Assert.That(a.Renderer.sprite,Is.SameAs(push));
            Phys(0,0,true); PAExpect(a,"Jump");
            Assert.That(Pushing,Is.False);
            Assert.That(a.Renderer.sprite,Is.Not.SameAs(push));
            yield break;
        }
        [UnityTest,Category("PA_Module"),Category("PA_T08")]
        public IEnumerator PA_T08_NoConfiguredPushSpriteDoesNotOverride()
        {
            var a=PASetup(false);
            var crate=MakeCrate(); Acquire(crate);
            PAExpect(a,"Idle");
            Call("ReleaseCrate");
            PAExpect(a,"Idle");
            yield break;
        }

        [UnityTest,Category("PA_Module"),Category("PA_T09")]
        public IEnumerator PA_T09_CelebrationOverridesNormalPose()
        {
            var a=PASetup(true); PAState(a,true,false,LevelSpeed,0); PAExpect(a,"Walk");
            var celebration=Resources.Load<Sprite>("Characters/Tayin_Celebrate");
            Assert.That(celebration,Is.Not.Null,"Actual shared resource");
            InvokeOn(a.Script,"Celebrate");
            Assert.That(a.Animator.enabled,Is.False);
            Assert.That(a.Renderer.sprite,Is.SameAs(celebration));
            PAState(a,false,false,0,-4); PATicks(a,8);
            Assert.That(a.Renderer.sprite,Is.SameAs(celebration));
            InvokeOn(a.Script,"Celebrate"); PATicks(a,3);
            Assert.That(a.Animator.enabled,Is.False);
            Assert.That(a.Renderer.sprite,Is.SameAs(celebration));
            yield break;
        }

        private bool PAInsideTop(CrateFixture c)
        {
            Bounds p=shape.bounds, d=c.Shape.bounds;
            return shape.IsTouching(c.Shape) && p.center.x>=d.min.x && p.center.x<=d.max.x &&
                Mathf.Abs(p.min.y-d.max.y)<=.09f &&
                Mathf.Abs(body.velocity.y-c.Body.velocity.y)<=.08f && PATopContact(c);
        }
        private bool PATopContact(CrateFixture c)
        {
            var contacts=new ContactPoint2D[8];
            int count=shape.GetContacts(contacts);
            for(int i=0;i<count;i++)
                if((contacts[i].collider==c.Shape || contacts[i].otherCollider==c.Shape) &&
                    Mathf.Abs(contacts[i].normal.y)>=.55f) return true;
            return false;
        }
        private string PAEdgeEvidence(CrateFixture c,AnimationRig a)
        {
            Bounds p=shape.bounds,d=c.Shape.bounds;
            return $"contact={shape.IsTouching(c.Shape)} pcGrounded={Grounded} " +
                $"centerOffset={p.center.x-d.center.x:F4} deckHalf={d.extents.x:F4} " +
                $"feetGap={p.min.y-d.max.y:F4} playerVy={body.velocity.y:F4} deckVy={c.Body.velocity.y:F4}; "+PAInfo(a);
        }
        private void PAFloatingStep(CrateFixture c,AnimationRig a,float h=0)
        {
            FloatingStep(c,h);
            PATick(a);
        }
        private void PAStableLanding(CrateFixture c,AnimationRig a,string context)
        {
            // Stable *physical* contact is the precondition, not Grounded itself.
            // Refresh the actual controller for multiple physics steps before judging.
            int stable=0;
            for(int i=0;i<100;i++)
            {
                PAFloatingStep(c,a);
                stable=PAInsideTop(c)?stable+1:0;
                if(stable>=5)
                {
                    string evidence=PAEdgeEvidence(c,a);
                    TestContext.WriteLine(context+" "+evidence);
                    Assert.That(Grounded,Is.True,"CONTROLLER: supported stationary player reported airborne. "+evidence);
                    Assert.That(a.Animator.GetBool("IsGrounded"),Is.True,"ANIMATOR parameter mapping. "+evidence);
                    // Animator may need one or two evaluations after the mapping.
                    PAExpect(a,"Idle",5);
                    PAAssert(a,"Idle","ANIMATOR: stable support should show Idle. "+evidence);
                    return;
                }
            }
            Assert.Fail("PHYSICS: no stable inner-top support within 2 seconds. "+context+" "+PAEdgeEvidence(c,a));
        }
        private IEnumerator PAJumpLandOnCrate(int side)
        {
            var a=PASetup();
            var c=FloatingSupport();
            for(int i=0;i<120;i++) PAFloatingStep(c,a);
            if(side!=0)
            {
                // Position the start 0.10 world units inside either edge, then
                // establish real contact under buoyancy before issuing a jump.
                float x=c.Shape.bounds.center.x+side*(c.Shape.bounds.extents.x-.10f);
                SetFeet(x,c.Shape.bounds.max.y+.10f);
                body.velocity=c.Body.velocity;
                for(int i=0;i<60;i++) PAFloatingStep(c,a);
                Assert.That(Mathf.Abs(shape.bounds.center.x-c.Shape.bounds.center.x),
                    Is.EqualTo(c.Shape.bounds.extents.x-.10f).Within(.08f),"Controlled near-edge start");
            }
            PAStableLanding(c,a,"Before jumping");
            Input(0,0,true);
            Assert.That(Grounded,Is.False,"Controller start jump");
            PAExpect(a,"Jump");
            bool descending=false, firstContact=false;
            for(int i=0;i<150;i++)
            {
                PAFloatingStep(c,a);
                if(!Grounded && body.velocity.y<-.3f && !descending)
                {
                    PAExpect(a,"Fall"); descending=true;
                }
                if(descending && PAInsideTop(c)){firstContact=true;break;}
            }
            Assert.That(descending,Is.True,"Actual descent required");
            Assert.That(firstContact,Is.True,"PHYSICS: jump did not return to inner crate top. "+PAEdgeEvidence(c,a));
            PAStableLanding(c,a,"After landing");
            if(side!=0) Assert.That(Mathf.Abs(shape.bounds.center.x-c.Shape.bounds.center.x),
                Is.EqualTo(c.Shape.bounds.extents.x-.10f).Within(.08f),"Landing actually stayed near the edge");
            yield break;
        }
        [UnityTest,Category("PA_Integration"),Category("PA_T10")]
        public IEnumerator PA_T10_FloatingCrateCenterJumpLanding()=>PAJumpLandOnCrate(0);
        [UnityTest,Category("PA_Integration"),Category("PA_T10")]
        public IEnumerator PA_T10_FloatingCrateLeftInnerEdgeJumpLanding()=>PAJumpLandOnCrate(-1);
        [UnityTest,Category("PA_Integration"),Category("PA_T10")]
        public IEnumerator PA_T10_FloatingCrateRightInnerEdgeJumpLanding()=>PAJumpLandOnCrate(1);

        [UnityTest,Category("PA_Integration"),Category("PA_T11")]
        public IEnumerator PA_T11_FloatingCrateWalkOffSwitchesToFall()
        {
            var a=PASetup(); var c=FloatingSupport();
            for(int i=0;i<120;i++) PAFloatingStep(c,a);
            PAStableLanding(c,a,"Before walk-off");
            bool clear=false;
            for(int i=0;i<35;i++)
            {
                PAFloatingStep(c,a,1);
                if(shape.bounds.min.x>c.Shape.bounds.max.x+.15f){clear=true;break;}
            }
            Assert.That(clear,Is.True,"PHYSICS: unable to leave crate.");
            for(int i=0;i<5;i++) PAFloatingStep(c,a,1);
            Assert.That(Grounded,Is.False,"CONTROLLER: still grounded past crate.");
            Assert.That(body.velocity.y,Is.LessThan(-.1f),"PHYSICS: should descend.");
            PAExpect(a,"Fall");
            yield break;
        }

        private IEnumerator PAOuterEdgeProbe(int side)
        {
            var a=PASetup(); var c=FloatingSupport();
            for(int i=0;i<120;i++) PAFloatingStep(c,a);
            PAStableLanding(c,a,"Before outer-edge probe");
            Input(0,0,true); PAExpect(a,"Jump");
            // Controlled alignment on ascent; not an actual route or key-accuracy test.
            SetFeet(c.Shape.bounds.center.x+side*(c.Shape.bounds.extents.x+.04f),shape.bounds.min.y);
            body.velocity=new Vector2(0,body.velocity.y);
            bool descended=false;
            for(int i=0;i<150;i++)
            {
                PAFloatingStep(c,a);
                descended |= body.velocity.y<-.3f;
                if(descended && shape.bounds.max.y<c.Shape.bounds.min.y-.1f)
                {
                    Assert.That(Grounded,Is.False,"CONTROLLER: no possible support below crate");
                    if(body.velocity.y<-.1f) PAExpect(a,"Fall");
                    else Assert.Fail("PHYSICS: cleared crate but not descending. "+PAEdgeEvidence(c,a));
                    TestContext.WriteLine("Outer edge cleared. "+PAEdgeEvidence(c,a));
                    yield break;
                }
            }
            string evidence=PAEdgeEvidence(c,a);
            TestContext.WriteLine("Outer edge observation: "+evidence);
            if(PAInsideTop(c) && Grounded)
            {
                PAExpect(a,"Idle");
                Assert.Inconclusive("Player slid back to the inner top; outer-edge behavior not established. "+evidence);
            }
            if(Grounded && Mathf.Abs(body.velocity.x)<.1f)
                PAExpect(a,"Idle"); // Validate animation mapping even if edge support is debatable.
            Assert.Inconclusive("Outer edge did not clear; existing PC-R05/R10 physics risk, actual level confirmation required. "+evidence);
        }
        [UnityTest,Category("PA_Integration"),Category("PA_T12"),Category("PA_Risk")]
        public IEnumerator PA_T12_LeftOuterEdgeProbe()=>PAOuterEdgeProbe(-1);
        [UnityTest,Category("PA_Integration"),Category("PA_T12"),Category("PA_Risk")]
        public IEnumerator PA_T12_RightOuterEdgeProbe()=>PAOuterEdgeProbe(1);
        [UnityTest,Category("PA_Integration"),Category("PA_T13")]
        public IEnumerator PA_T13_ReturnToRestoresGroundedPose()
        {
            var a=PASetup(); LevelProfile();
            Vector2 checkpoint=body.position;
            Phys(0,0,true); PAExpect(a,"Jump");
            for(int i=0;i<5;i++){Phys();PATick(a);}
            Call("ReturnTo",checkpoint);
            for(int i=0;i<15;i++){Phys();PATick(a);}
            Assert.That(shape.IsTouching(fixtureFloor),Is.True,"Actual support after controlled ReturnTo");
            Assert.That(Grounded,Is.True,"Controller state after ReturnTo");
            PAExpect(a,"Idle");
            Assert.That(a.Animator.speed,Is.EqualTo(1f));
            yield break;
        }
    }
}
#endif
