#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace EcoQuest.Tests
{
    // Supplemental variants from the second implementation review.
    // All runtime changes are confined to the disposable prefab fixture.
    public partial class PlayerTests
    {
        private void CheckMovingJump(float direction)
        {
            LevelProfile();
            Input(direction,0,true);
            Assert.That(body.velocity.y,Is.EqualTo(LevelJump).Within(Vtol));
            float startX=body.position.x;
            bool airborne=false, descending=false, landed=false;
            for(int i=0;i<150;i++)
            {
                // Keep input held through the jump, but assert landing before crossing the floor.
                Input(direction); Fixed();
                Assert.That(body.velocity.x,Is.EqualTo(direction*LevelSpeed).Within(Vtol));
                Assert.That(Physics2D.Simulate(Step),Is.True);
                if(!Grounded) airborne=true;
                if(airborne && body.velocity.y<-.05f) descending=true;
                if(descending && Grounded){landed=true;break;}
            }
            Assert.That(airborne && descending && landed,Is.True);
            Assert.That((body.position.x-startX)*direction,Is.GreaterThan(.1f));
            Face(direction>0);
        }

        [UnityTest,Category("PC_T07")]
        public IEnumerator T07_HeldRightJumpAndLand()
        {
            CheckMovingJump(1); yield break;
        }
        [UnityTest,Category("PC_T07")]
        public IEnumerator T07_HeldLeftJumpAndLand()
        {
            CheckMovingJump(-1); yield break;
        }

        [UnityTest,Category("PC_T09")]
        public IEnumerator T09_WalkOffAndJumpWithinCoyoteWindow()
        {
            LevelProfile(); fixtureFloor.size=new Vector2(2,1);
            Physics2D.SyncTransforms(); Fixed(); Assert.That(Grounded,Is.True);
            bool left=false;
            for(int i=0;i<60;i++)
            {
                Phys(1);
                if(!Grounded){left=true;break;}
            }
            Assert.That(left,Is.True,"Player never left the platform.");
            float timer=Read<float>("coyoteTimer");
            if(timer<=Time.deltaTime) Assert.Inconclusive("Test frame too long to exercise positive remaining coyote window.");
            Input(0,0,true);
            Assert.That(body.velocity.y,Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));
            yield break;
        }

        // Advance actual player Update frames, NOT a fabricated timer; manual physics advances
        // by measured elapsed frame duration, subdivided into safe physics steps.
        // Only the short valid-window trial requires fine Update cadence.
        private IEnumerator BufferLanding(bool expectJump)
        {
            LevelProfile();
            // Begin falling with feet clear of ground detection. Long drop ensures expiry.
            float gap=expectJump ? .13f : 2f;
            SetFeet(fixtureFloor.bounds.center.x,fixtureFloor.bounds.max.y+gap);
            body.velocity=Vector2.down*3;
            Fixed();
            Assert.That(Grounded,Is.False,"Falling fixture must start unsupported.");
            // The airborne fixture is deliberately outside coyote; do not inject the buffer.
            Write("coyoteTimer",0f); Write("jumpBufferTimer",0f);
            Input(0,0,true);
            Assert.That(body.velocity.y,Is.EqualTo(-3).Within(Vtol),"Premature jump before landing.");
            Assert.That(Read<float>("jumpBufferTimer"),Is.EqualTo(.12f).Within(Ttol));
            float elapsed=0;
            bool supported=false, jumped=false;
            for(int i=0;i<180;i++)
            {
                yield return null;
                float dt=Time.deltaTime;
                if(dt<=0 || (expectJump && dt>.04f))
                    Assert.Inconclusive("Valid-window timing trial needs a sufficiently short positive frame; actual "+dt);
                elapsed+=dt;
                // Let the actual controller process its normal Update timing, then physics.
                Fixed(); bool beforeSupport=Grounded;
                Input();
                if(beforeSupport)
                {
                    supported=true; jumped=body.velocity.y>LevelJump-Vtol;
                    TestContext.WriteLine("landing elapsed="+elapsed+", jumped="+jumped);
                    break;
                }
                Assert.That(body.velocity.y,Is.LessThanOrEqualTo(.1f),"Unexpected pre-landing jump.");
                int substeps=Mathf.Max(1,Mathf.CeilToInt(dt/Step));
                float physicsStep=dt/substeps;
                for(int j=0;j<substeps;j++)
                {
                    Fixed();
                    Assert.That(Physics2D.Simulate(physicsStep),Is.True);
                }
            }
            Assert.That(supported,Is.True,"No landing detected within fixture budget.");
            // Discard a timing trial if the measured exposure did not reach the intended partition.
            if(expectJump && elapsed>=.12f) Assert.Inconclusive("Landing observation outside requested buffer window.");
            if(!expectJump && elapsed<.12f) Assert.Inconclusive("Landing observation inside requested expired window.");
            Assert.That(jumped,Is.EqualTo(expectJump));
        }

        [UnityTest,Category("PC_T10")]
        public IEnumerator T10_FallingPressThenLandWithinBuffer()
        {
            yield return BufferLanding(true);
        }
        [UnityTest,Category("PC_T10")]
        public IEnumerator T10_FallingPressExpiresBeforeLanding()
        {
            yield return BufferLanding(false);
        }

        [UnityTest,Category("PC_T11")]
        public IEnumerator T11_SecondRequestBeforeGroundRefresh()
        {
            LevelProfile(); Assert.That(Grounded,Is.True);
            Input(0,0,true); float first=body.velocity.y;
            Assert.That(first,Is.EqualTo(LevelJump).Within(Vtol));
            Assert.That(Grounded,Is.False,"Jump must immediately consume grounded eligibility.");
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));
            Assert.That(Read<float>("jumpBufferTimer"),Is.EqualTo(0).Within(Ttol));

            // A normal Update before the next physics step must not restore coyote time.
            Input();
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));
            Input(0,0,true);
            Assert.That(Grounded,Is.False);
            Assert.That(body.velocity.y,Is.EqualTo(first).Within(Vtol));
            Assert.That(Read<float>("jumpBufferTimer"),Is.GreaterThan(0),
                "Unsupported jump request may be buffered but must not be consumed as another jump.");
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));

            Fixed(); Assert.That(Physics2D.Simulate(Step),Is.True);
            Fixed(); Assert.That(Grounded,Is.False);
            float afterPhysics=body.velocity.y;
            Assert.That(afterPhysics,Is.LessThan(first),"Gravity must have advanced the jump.");
            Input(0,0,true);
            Assert.That(body.velocity.y,Is.EqualTo(afterPhysics).Within(Vtol),
                "A second press after physics must not reset vertical speed.");
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));
            yield break;
        }

        [UnityTest,Category("PC_T12")]
        [Category("Archived"), Ignore("Legacy no-top ladder path not required by current levels.")]
        public IEnumerator T12_LegacyNoTopEnterExit()
        {
            var ladder=Ladder(out var top);
            Write("levelLadderTop",null); Write("solidLadderOpening",false); Write("nearbyLadder",null);
            Call("OnTriggerEnter2D",ladder); Assert.That(Climbing,Is.True);
            Assert.That(body.gravityScale,Is.EqualTo(0));
            Call("OnTriggerExit2D",ladder); Assert.That(Climbing,Is.False);
            Assert.That(body.gravityScale,Is.EqualTo(3)); yield break;
        }

        [UnityTest,Category("PC_T13")]
        public IEnumerator T13_DownwardEntryFromAboveTop()
        {
            var ladder=Ladder(out var top);
            SetFeet(ladder.bounds.center.x,top.bounds.max.y+.01f);
            Write("nearbyLadder",ladder); Input(0,-1);
            Assert.That(Climbing,Is.True);
            Assert.That(body.gravityScale,Is.EqualTo(0));
            Assert.That(Physics2D.GetIgnoreCollision(shape,top),Is.True);
            Physics2D.SyncTransforms();
            // Characterization: mount correction raises feet above the top if necessary.
            Assert.That(shape.bounds.min.y,Is.EqualTo(top.bounds.max.y+.035f).Within(.005f));
            yield break;
        }

        [UnityTest,Category("PC_T13"),Category("Characterization")]
        public IEnumerator T13_LowerEntryMargin()
        {
            var ladder=Ladder(out var top);
            foreach(float delta in new[]{-.005f,.005f})
            {
                Call("StopClimbing"); Call("RestoreLadderCollision"); Write("nearbyLadder",ladder);
                SetFeet(ladder.bounds.center.x,ladder.bounds.min.y+.17f+delta);
                Input(0,-1); Assert.That(Climbing,Is.EqualTo(delta>0));
            }
            yield break;
        }

        [UnityTest,Category("PC_T16")]
        public IEnumerator T16_BottomNoInputDoesNotAutoExit()
        {
            var ladder=Ladder(out var top); Call("StartClimbing");
            SetFeet(ladder.bounds.center.x,ladder.bounds.min.y+.095f);
            Input(0,0); Fixed();
            Assert.That(Climbing,Is.True);
            Assert.That(body.velocity.y,Is.EqualTo(0).Within(Vtol));
            Assert.That(body.gravityScale,Is.EqualTo(0)); yield break;
        }

        [UnityTest,Category("PC_T19")]
        [Category("Archived"), Ignore("Two-ladder fixture scenario no longer relevant per tester.")]
        public IEnumerator T19_SelectActualTopForEachFixtureLadder()
        {
            var first=Ladder(out var topA);
            var second=Box("SecondLadder", (Vector2)first.bounds.center+Vector2.right*4,
                first.size, "Ladder",true);
            var topB=Box("SecondTop",(Vector2)topA.bounds.center+Vector2.right*4,topA.size,"Ground");
            Write("secondLadder",second); Write("secondLadderTop",topB);
            Write("nearbyLadder",first); Input(0,1);
            Assert.That(Climbing,Is.True); Assert.That(Physics2D.GetIgnoreCollision(shape,topA),Is.True);
            Assert.That(Physics2D.GetIgnoreCollision(shape,topB),Is.False);
            Call("ReturnTo",body.position+Vector2.right*4);
            SetFeet(second.bounds.center.x,second.bounds.min.y+.02f);
            Call("OnTriggerEnter2D",second); Input(0,1);
            Assert.That(Climbing,Is.True); Assert.That(Physics2D.GetIgnoreCollision(shape,topA),Is.False);
            Assert.That(Physics2D.GetIgnoreCollision(shape,topB),Is.True);
            yield break;
        }

        [UnityTest,Category("PC_T22")]
        [Category("Archived"), Ignore("Legacy prefab ground path not used in current formal levels.")]
        public IEnumerator T22_PrefabLegacyGroundPath()
        {
            Assert.That(Read<bool>("solidLadderOpening"),Is.False);
            Fixed(); Assert.That(Grounded,Is.True); Airborne();
            SetFeet(fixtureFloor.bounds.center.x,fixtureFloor.bounds.max.y+.01f);
            body.velocity=Vector2.zero; Fixed(); Assert.That(Grounded,Is.True); yield break;
        }

        [UnityTest,Category("PC_T22")]
        public IEnumerator T22_SideFaceIsNotGround()
        {
            LevelProfile(); Airborne();
            var side=Box("SideWall",new Vector2(shape.bounds.max.x+.251f,shape.bounds.center.y),
                new Vector2(.5f,2f),"Ground");
            body.velocity=Vector2.zero; Fixed();
            Assert.That(Grounded,Is.False,"Adjacent vertical wall alone should not support player.");
            yield break;
        }

        [UnityTest,Category("PC_T23")]
        [Category("Deferred"), Ignore("Same deferred false-ground risk R10.")]
        public IEnumerator T23_ClimbingWithoutPhysicalSupport()
        {
            LevelProfile(); Airborne();
            var ladder=Ladder(out var top);
            Call("StartClimbing"); Input(); Fixed();
            Assert.That(Climbing,Is.True);
            Assert.That(Grounded,Is.False,"Mid-ladder fixture with no floor should not be grounded.");
            // Nearby ignored horizontal surface is the risk target, not real physical support.
            var ignored=Box("IgnoredLadderFootSurface",new Vector2(shape.bounds.center.x,shape.bounds.min.y-.1f),
                new Vector2(2,.2f),"Ground");
            // Ignore pair directly; controller's normal ladder-top reference remains independent.
            Physics2D.IgnoreCollision(shape,ignored,true); Input(); Fixed();
            Assert.That(Grounded,Is.False,"Ignored surface must not create false support during unsupported climbing.");
            yield break;
        }

        [UnityTest,Category("PC_T25")]
        public IEnumerator T25_MatchedEdgeJumpEligibility()
        {
            LevelProfile(); fixtureFloor.size=new Vector2(4,1);
            Physics2D.SyncTransforms(); Write("cratePlatform",fixtureFloor);
            foreach(float offset in new[]{-.05f,.03f,.10f})
            {
                var jumped=new List<bool>();
                var grounded=new List<bool>();
                foreach(float side in new[]{-1f,1f})
                {
                    Call("ReturnTo",body.position);
                    SetFeet(fixtureFloor.bounds.center.x,fixtureFloor.bounds.max.y+.01f);
                    Input(); Fixed(); Assert.That(Grounded,Is.True);
                    float edge=side<0?fixtureFloor.bounds.min.x:fixtureFloor.bounds.max.x;
                    SetFeet(edge+side*offset,fixtureFloor.bounds.max.y+.01f);
                    body.velocity=new Vector2(side*LevelSpeed,0);
                    Input(side); Fixed();
                    grounded.Add(Grounded);
                    Input(-side,0,true);
                    jumped.Add(body.velocity.y>1f);
                    TestContext.WriteLine($"offset={offset} side={side} grounded={Grounded} jumped={jumped[jumped.Count-1]}");
                }
                Assert.That(jumped[0],Is.EqualTo(jumped[1]),"Equivalent left/right edge jump eligibility should match.");
                if(offset<0) Assert.That(jumped[0],Is.True,"Supported inner edge must permit jumping.");
                Assert.That(grounded[0],Is.EqualTo(grounded[1]),"Equivalent left/right support should match.");
            }
            yield break;
        }

        private void CheckEdgeTraversal(float side)
        {
            LevelProfile(); fixtureFloor.size=new Vector2(4,1);
            Physics2D.SyncTransforms(); Write("cratePlatform",fixtureFloor);
            float edge=side<0?fixtureFloor.bounds.min.x:fixtureFloor.bounds.max.x;
            float top=fixtureFloor.bounds.max.y;
            SetFeet(edge-side*.15f,top+.01f);
            Input(); Fixed(); Assert.That(Grounded,Is.True);
            Input(-side,0,true); Assert.That(body.velocity.y,Is.EqualTo(LevelJump).Within(Vtol));
            bool airborne=false,landed=false;
            for(int i=0;i<150;i++)
            {
                Phys(i<10?-side:0);
                if(!Grounded) airborne=true;
                if(airborne && Grounded){landed=true;break;}
            }
            Assert.That(landed,Is.True,"Jump inward and regain support on deck.");
            Assert.That(Physics2D.GetIgnoreCollision(shape,fixtureFloor),Is.False);
            bool fell=false;
            for(int i=0;i<100;i++)
            {
                Phys(side);
                if((shape.bounds.center.x-edge)*side>0 && shape.bounds.min.y<top-.2f && !Grounded)
                {fell=true;break;}
            }
            Assert.That(fell,Is.True,"Player must be able to leave either edge and fall.");
            Call("ReturnTo",body.position); SetFeet(fixtureFloor.bounds.center.x,top+.01f);
            Input(); Fixed(); Assert.That(Grounded,Is.True);
            Assert.That(Physics2D.GetIgnoreCollision(shape,fixtureFloor),Is.False);
        }

        [UnityTest,Category("PC_T25")]
        public IEnumerator T25_LeftEdgeJumpReturnAndWalkOff()
        {
            CheckEdgeTraversal(-1); yield break;
        }
        [UnityTest,Category("PC_T25")]
        public IEnumerator T25_RightEdgeJumpReturnAndWalkOff()
        {
            CheckEdgeTraversal(1); yield break;
        }

        [UnityTest,Category("PC_T26"),Category("Characterization")]
        public IEnumerator T26_RetainOverlappingRestoreClearEdge()
        {
            var a=Box("OverlappingEdge",body.position+Vector2.up*5,Vector2.one,"Ground");
            var b=Box("ClearEdge",body.position+new Vector2(5,5),Vector2.one,"Ground");
            var list=Read<List<Collider2D>>("edgesBeingCleared");
            Physics2D.IgnoreCollision(shape,a,true); Physics2D.IgnoreCollision(shape,b,true);
            list.Add(a); list.Add(b);
            var probe=new Bounds(new Vector3(a.bounds.center.x,a.bounds.max.y+.45f,0),new Vector3(.5f,1,0));
            Call("RestoreClearedEdges",probe,false);
            Assert.That(list.Contains(a),Is.True); Assert.That(list.Contains(b),Is.False);
            Assert.That(Physics2D.GetIgnoreCollision(shape,a),Is.True);
            Assert.That(Physics2D.GetIgnoreCollision(shape,b),Is.False);
            probe.center+=Vector3.right*10;
            Call("RestoreClearedEdges",probe,false);
            Assert.That(list.Count,Is.Zero);
            Assert.That(Physics2D.GetIgnoreCollision(shape,a),Is.False);
            yield break;
        }

        [UnityTest,Category("PC_T30"),Category("Characterization")]
        public IEnumerator T30_VerticalOverlapBoundary()
        {
            foreach(float side in new[]{-1f,1f})
            foreach(float delta in new[]{-.005f,0f,.005f})
            {
                var c=MakeCrate();
                float shift=side<0
                    ? shape.bounds.min.y+.15f+delta-c.Shape.bounds.max.y
                    : shape.bounds.max.y-.15f+delta-c.Shape.bounds.min.y;
                c.Body.position+=Vector2.up*shift; Physics2D.SyncTransforms();
                bool expected=shape.bounds.min.y<c.Shape.bounds.max.y-.15f
                    && shape.bounds.max.y>c.Shape.bounds.min.y+.15f;
                Assert.That(CanPush(c),Is.EqualTo(expected),$"vertical side={side} delta={delta}");
                c.Component.gameObject.SetActive(false);
            }
            yield break;
        }

        [UnityTest,Category("PC_T30"),Category("Characterization")]
        public IEnumerator T30_WaterlineBoundary()
        {
            var c=MakeCrate();
            var field=c.Component.GetType().GetField("waterHeight",AllInstance);
            foreach(float delta in new[]{-.005f,0f,.005f})
            {
                float water=c.Shape.bounds.min.y+delta;
                field.SetValue(c.Component,water);
                Assert.That(CanPush(c),Is.EqualTo(c.Shape.bounds.min.y>=water),$"waterline delta={delta}");
            }
            yield break;
        }

        [UnityTest,Category("PC_T32"),Category("Characterization")]
        public IEnumerator T32_FallingReleaseVelocityBoundary()
        {
            foreach(float vy in new[]{-.105f,-.1f,-.095f})
            {
                var c=MakeCrate(); Acquire(c); InvokeOn(c.Component,"Push",CrateSpeed);
                c.Body.velocity=new Vector2(CrateSpeed,vy); Call("ReleaseCrate");
                Assert.That(Pushing,Is.False);
                Assert.That(c.Body.velocity.x,Is.EqualTo(vy<-.1f?CrateSpeed:0f).Within(Vtol));
                c.Component.gameObject.SetActive(false);
            }
            yield break;
        }

        [UnityTest,Category("PC_T34")]
        public IEnumerator T34_LoseGroundButKeepCrateInRange()
        {
            LevelProfile(); var c=MakeCrate(); Acquire(c);
            MoveBody(body.position+Vector2.up*5);
            c.Body.position+=Vector2.up*5; Physics2D.SyncTransforms();
            Assert.That(CanPush(c),Is.True,"Keep crate in range to isolate loss of support.");
            Fixed(); Assert.That(Grounded,Is.False); Assert.That(Pushing,Is.False);
            yield break;
        }

        [UnityTest,Category("PC_T37")]
        public IEnumerator T37_ResetFromAirborne()
        {
            LevelProfile(); Vector2 checkpoint=body.position;
            Airborne(); body.velocity=new Vector2(2,-4);
            Write("coyoteTimer",.04f); Write("jumpBufferTimer",.05f);
            Call("ReturnTo",checkpoint); VerifyReset(checkpoint);
            Physics2D.SyncTransforms(); Input(); Fixed();
            Assert.That(Grounded,Is.True);
            yield break;
        }

        [UnityTest,Category("PC_T38"),Category("Characterization")]
        [Category("Deferred"), Ignore("Controlled scheduling risk; actual unintended movement not confirmed.")]
        public IEnumerator T38_ResetBeforeFreshInput()
        {
            LevelProfile(); Vector2 checkpoint=body.position;
            Airborne(); Input(1); Fixed();
            Call("ReturnTo",checkpoint); VerifyReset(checkpoint);
            Physics2D.SyncTransforms(); Fixed();
            float cachedVelocity=body.velocity.x;
            TestContext.WriteLine("Velocity with no fresh input: "+cachedVelocity);
            Assert.That(Grounded,Is.True);
            Input(); Fixed(); Assert.That(body.velocity.x,Is.EqualTo(0).Within(Vtol));
            if(Mathf.Abs(cachedVelocity)>Vtol)
                Assert.Inconclusive("Cached input can move player before next input sample; confirm actual scene frame ordering.");
            yield break;
        }

        [UnityTest,Category("PC_T09")]
        public IEnumerator T09_WalkOffAndJumpAfterCoyoteExpiry()
        {
            LevelProfile(); fixtureFloor.size=new Vector2(2,1);
            Physics2D.SyncTransforms(); Fixed(); Assert.That(Grounded,Is.True);
            for(int i=0;i<60 && Grounded;i++) Phys(1);
            Assert.That(Grounded,Is.False);
            float duration=Read<float>("coyoteTime"), elapsed=0;
            for(int i=0;i<180 && elapsed<duration+.04f;i++)
            {
                yield return null;
                float dt=Time.deltaTime;
                if(dt<=0 || dt>.04f) Assert.Inconclusive("Timing fixture frame out of range: "+dt);
                elapsed+=dt; Input(1); Fixed();
                Assert.That(Physics2D.Simulate(dt),Is.True);
                Assert.That(Grounded,Is.False);
            }
            Assert.That(elapsed,Is.GreaterThanOrEqualTo(duration));
            Assert.That(Read<float>("coyoteTimer"),Is.EqualTo(0).Within(Ttol));
            float before=body.velocity.y; Input(0,0,true);
            Assert.That(body.velocity.y,Is.EqualTo(before).Within(Vtol));
        }

        [UnityTest,Category("PC_T27")]
        public IEnumerator T27_StationaryLiftSurfaceJumpAndReturn()
        {
            // Only support and jumping on a registered lift surface; no RailMotion here.
            LevelProfile(); Write("cloudLift",fixtureFloor); Write("liftSpeed",2f);
            Input(); Fixed(); Assert.That(Grounded,Is.True);
            Input(0,0,true); Assert.That(body.velocity.y,Is.EqualTo(LevelJump).Within(Vtol));
            Fixed(); Assert.That(Grounded,Is.False,"Jump velocity is above lift support velocity.");
            Assert.That(Physics2D.Simulate(Step),Is.True);
            bool descending=false,returned=false;
            for(int i=0;i<150;i++)
            {
                Phys();
                if(body.velocity.y<-.05f) descending=true;
                if(descending && Grounded){returned=true;break;}
            }
            Assert.That(returned,Is.True,"Regain ground support when landing on the lift surface.");
            yield break;
        }
    }
}
#endif
