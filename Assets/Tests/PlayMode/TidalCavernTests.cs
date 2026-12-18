#if UNITY_EDITOR
using System;
using System.Collections;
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
    // Actual L3/L4 serialized profiles; controlled time and colliders, real waiting/reset/cue APIs.
    public sealed class TidalCavernTests
    {
        private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        private const float Dry=-3.58f,Flood=-1.55f,StepSize=.125f,Tol=.001f;
        private const string SceneDir="Assets/_EcoQuest/Scenes/",DataDir="Assets/_EcoQuest/Data/";
        private static readonly string[] Levels={"Level3_TidalCavern","Level4_Stoneworks"};
        private Type tideType,gameType,playerType,dogType,bagType,interactorType,rockType,configType;
        private GameObject root,playerObject,dogObject;
        private MonoBehaviour tide,game,player,dog,bag,interactor;
        private Rigidbody2D body;
        private BoxCollider2D shape;
        private Transform water;
        private MonoBehaviour[] rocks;
        private GameObject[] hidden;
        private Object config;
        private Vector2 checkpoint;
        private Vector3 dogStart,waterStart;
        private SimulationMode2D oldMode;
        private float oldTime;
        private bool ownsState;

        private static Type GameType(string name)
        {
            var t=AppDomain.CurrentDomain.GetAssemblies().Select(a=>a.GetType("EcoQuest."+name)).FirstOrDefault(x=>x!=null);
            Assert.That(t,Is.Not.Null,name);return t;
        }
        private static FieldInfo Field(object o,string name)
        {
            for(Type t=o.GetType();t!=null;t=t.BaseType)
            {
                var f=t.GetField(name,Flags|BindingFlags.DeclaredOnly);
                if(f!=null)return f;
            }
            Assert.Fail("Missing field "+name);return null;
        }
        private static T Read<T>(object o,string n)=>(T)Field(o,n).GetValue(o);
        private static void Write(object o,string n,object v)=>Field(o,n).SetValue(o,v);
        private static object Call(object o,string n,params object[] args)
        {var m=o.GetType().GetMethod(n,Flags);Assert.That(m,Is.Not.Null,n);return m.Invoke(o,args);}
        private static T Prop<T>(object o,string n)=>(T)o.GetType().GetProperty(n,Flags).GetValue(o);
        private static string[] Docs(int level)=>Regex.Split(File.ReadAllText(SceneDir+Levels[level-3]+".unity"),@"(?=^--- !u!)",RegexOptions.Multiline);
        private static string Val(string doc,string key)
        {var m=Regex.Match(doc,@"^  "+Regex.Escape(key)+@": *(.*)$",RegexOptions.Multiline);Assert.That(m.Success,Is.True,key);return m.Groups[1].Value.Trim();}
        private static string Ref(string value)
        {var m=Regex.Match(value,@"fileID: (-?\d+)");Assert.That(m.Success,Is.True,value);return m.Groups[1].Value;}
        private static string Doc(string[] docs,string id)=>docs.Single(d=>Regex.IsMatch(d,@"^--- !u!\d+ &"+id+@"(?:\s|$)"));
        private static string Comp(string[] docs,string owner,int type)=>docs.Single(d=>d.StartsWith("--- !u!"+type+" ")&&Regex.IsMatch(d,@"^  m_GameObject: \{fileID: "+owner+@"\}",RegexOptions.Multiline));
        private static string Script(string[] docs,string path)
        {
            string guid=AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/"+path);
            Assert.That(guid,Is.Not.Empty,path);
            return docs.Single(d=>Regex.IsMatch(d,@"^  m_Script: .*guid: "+guid+@"\b",RegexOptions.Multiline));
        }
        private static float Num(string s)=>float.Parse(s,CultureInfo.InvariantCulture);
        private static Vector3 XYZ(string value)
        {
            var m=Regex.Match(value,@"x: ([-.\d]+), y: ([-.\d]+)(?:, z: ([-.\d]+))?");
            Assert.That(m.Success,Is.True,value);
            return new Vector3(Num(m.Groups[1].Value),Num(m.Groups[2].Value),m.Groups[3].Success?Num(m.Groups[3].Value):0);
        }
        private static T Asset<T>(string value) where T:Object
        {
            var m=Regex.Match(value,@"guid: (\w+)");Assert.That(m.Success,Is.True,value);
            string path=AssetDatabase.GUIDToAssetPath(m.Groups[1].Value);long id=long.Parse(Ref(value));
            var asset=AssetDatabase.LoadAllAssetsAtPath(path).OfType<T>().FirstOrDefault(a=>AssetDatabase.TryGetGUIDAndLocalFileIdentifier(a,out string _,out long local)&&local==id);
            Assert.That(asset,Is.Not.Null,path);return asset;
        }
        private static void Near(Vector2 a,Vector2 b,string msg)=>Assert.That(Vector2.Distance(a,b),Is.LessThanOrEqualTo(Tol),msg);
        private static void Near(float a,float b,string msg)=>Assert.That(a,Is.EqualTo(b).Within(Tol),msg);

        [SetUp]
        public void SetUp()
        {
            tideType=GameType("TidalCavern");gameType=GameType("Level1Game");playerType=GameType("PlayerController");dogType=GameType("AshiCompanion");
            bagType=GameType("Inventory");interactorType=GameType("PlayerInteractor");rockType=GameType("SearchBush");configType=GameType("LevelConfig");
            foreach(var m in Resources.FindObjectsOfTypeAll<MonoBehaviour>())
                if((m.GetType()==gameType||m.GetType()==tideType||m.GetType()==bagType)&&m.gameObject.scene.IsValid()&&m.gameObject.scene.isLoaded)
                    Assert.Inconclusive("Run TidalCavernTests from an empty scene: "+m.name);
            oldMode=Physics2D.simulationMode;oldTime=Time.timeScale;ownsState=true;
            Physics2D.simulationMode=SimulationMode2D.Script;Time.timeScale=1;
        }
        [TearDown]
        public void TearDown()
        {
            try{if(root!=null)Object.DestroyImmediate(root);}
            finally{if(ownsState){Physics2D.simulationMode=oldMode;Time.timeScale=oldTime;ownsState=false;}}
        }
        private GameObject Child(string name)
        {var go=new GameObject(name);go.transform.SetParent(root.transform,false);return go;}
        private void Build(int level=3,bool audio=false)
        {
            var docs=Docs(level);
            var td=Script(docs,"Level3/TidalCavern.cs");
            var gd=Doc(docs,Ref(Val(td,"level")));var pd=Doc(docs,Ref(Val(gd,"Player")));var dd=Doc(docs,Ref(Val(gd,"ashi")));
            string po=Ref(Val(pd,"m_GameObject")),ao=Ref(Val(dd,"m_GameObject"));
            var pt=Comp(docs,po,4);var at=Comp(docs,ao,4);var pc=Comp(docs,po,61);
            var wt=Doc(docs,Ref(Val(td,"water")));
            Assert.That(Val(gd,"hasWater"),Is.EqualTo("0"));Assert.That(Val(dd,"scentBushes"),Is.EqualTo("[]"));
            Assert.That(Val(wt,"m_Father"),Is.EqualTo("{fileID: 0}"));
            foreach(var parentRef in new[]{Val(pt,"m_Father"),Val(at,"m_Father")}.Distinct())
            {
                if(Ref(parentRef)=="0")continue;
                var parent=Doc(docs,Ref(parentRef));
                Assert.That(XYZ(Val(parent,"m_LocalPosition")),Is.EqualTo(Vector3.zero));
                Assert.That(XYZ(Val(parent,"m_LocalScale")),Is.EqualTo(Vector3.one));
                Assert.That(Val(parent,"m_LocalRotation"),Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
                Assert.That(Val(parent,"m_Father"),Is.EqualTo("{fileID: 0}"));
            }
            Near(Num(Val(td,"dryHeight")),Dry,"scene dry height");Near(Num(Val(td,"floodHeight")),Flood,"scene flood height");
            Near(Num(Val(td,"tideLoopVolume")),.35f,"scene tide volume");
            checkpoint=XYZ(Val(pt,"m_LocalPosition"));dogStart=XYZ(Val(at,"m_LocalPosition"));waterStart=XYZ(Val(wt,"m_LocalPosition"));
            config=AssetDatabase.LoadAssetAtPath(DataDir+Levels[level-3]+".asset",configType);Assert.That(config,Is.Not.Null);
            root=new GameObject("TidalCavern controlled fixture");root.SetActive(false);
            // Actual level player BoxCollider2D shape and scale, without live input/physics steps.
            playerObject=Child("Player proxy");playerObject.transform.position=checkpoint;playerObject.transform.localScale=XYZ(Val(pt,"m_LocalScale"));
            body=playerObject.AddComponent<Rigidbody2D>();body.mass=Num(Val(Comp(docs,po,50),"m_Mass"));
            shape=playerObject.AddComponent<BoxCollider2D>();shape.size=XYZ(Val(pc,"m_Size"));shape.offset=XYZ(Val(pc,"m_Offset"));
            var foot=new GameObject("GroundCheck");foot.transform.SetParent(playerObject.transform,false);foot.transform.localPosition=Vector3.down*shape.size.y/2;
            player=(MonoBehaviour)playerObject.AddComponent(playerType);Write(player,"groundCheck",foot.transform);
            Write(player,"gravityScale",Num(Val(pd,"gravityScale")));player.enabled=false;
            bag=(MonoBehaviour)playerObject.AddComponent(bagType);interactor=(MonoBehaviour)playerObject.AddComponent(interactorType);
            interactor.enabled=false;Write(bag,"capacity",4);
            dogObject=Child("Ashi");dogObject.transform.position=dogStart;dogObject.AddComponent<SpriteRenderer>();
            dog=(MonoBehaviour)dogObject.AddComponent(dogType);dog.enabled=false;Write(dog,"player",player);Write(dog,"idle",Asset<Sprite>(Val(dd,"idle")));
            // Cue flags are observed through real SetTideCue; suppress unrelated bark sound/animation.
            game=(MonoBehaviour)Child("Level manager").AddComponent(gameType);game.enabled=false;
            Write(game,"Player",player);Write(game,"ashi",dog);Write(game,"config",config);Write(game,"showUnlockCards",false);
            var camera=Child("Fixture camera").AddComponent<Camera>();camera.enabled=false;Write(game,"levelCamera",camera);
            water=Child("Water").transform;water.localPosition=waterStart;
            var refs=Regex.Match(td,@"(?m)^  hiddenRocks:[ \t]*\r?\n((?:  - \{fileID: \d+\}\r?\n)+)");
            Assert.That(refs.Success,Is.True,"hiddenRocks references");
            var ids=Regex.Matches(refs.Groups[1].Value,@"fileID: (\d+)");
            Assert.That(ids.Count,Is.EqualTo(2));rocks=new MonoBehaviour[ids.Count];hidden=new GameObject[ids.Count];
            string rockGuid=AssetDatabase.AssetPathToGUID("Assets/_EcoQuest/Scripts/Level2/SearchBush.cs");
            for(int i=0;i<ids.Count;i++)
            {
                var rt=Doc(docs,ids[i].Groups[1].Value);string owner=Ref(Val(rt,"m_GameObject"));
                var parent=Doc(docs,Ref(Val(rt,"m_Father")));
                Assert.That(XYZ(Val(parent,"m_LocalPosition")),Is.EqualTo(Vector3.zero));
                Assert.That(XYZ(Val(parent,"m_LocalScale")),Is.EqualTo(Vector3.one));
                Assert.That(Val(parent,"m_LocalRotation"),Is.EqualTo("{x: 0, y: 0, z: 0, w: 1}"));
                var rd=docs.Single(d=>Regex.IsMatch(d,@"^  m_GameObject: \{fileID: "+owner+@"\}",RegexOptions.Multiline)&&d.Contains("guid: "+rockGuid));
                Assert.That(Val(Doc(docs,owner),"m_IsActive"),Is.EqualTo("1"));
                Assert.That(Val(rd,"canInteract"),Is.EqualTo("1"));
                Assert.That(Val(Doc(docs,Ref(Val(rd,"hiddenTrash"))),"m_IsActive"),Is.EqualTo("0"));
                var go=Child("Search marker "+i);go.transform.position=XYZ(Val(rt,"m_LocalPosition"));
                rocks[i]=(MonoBehaviour)go.AddComponent(rockType);hidden[i]=Child("Hidden trash "+i);hidden[i].SetActive(false);
                Write(rocks[i],"hiddenTrash",hidden[i]);Write(rocks[i],"canInteract",true);
            }
            tide=(MonoBehaviour)Child("TidalCavern").AddComponent(tideType);tide.enabled=false;
            Write(tide,"level",game);Write(tide,"water",water);Write(tide,"hiddenRocks",rocks.Select(r=>r.transform).ToArray());
            Write(tide,"dryHeight",Num(Val(td,"dryHeight")));Write(tide,"floodHeight",Num(Val(td,"floodHeight")));
            Write(tide,"tideLoopVolume",Num(Val(td,"tideLoopVolume")));
            if(audio)Write(tide,"tideLoop",Asset<AudioClip>(Val(td,"tideLoop")));
            if(audio&&!Object.FindObjectsOfType<AudioListener>().Any(a=>a.isActiveAndEnabled))Child("Audio listener").AddComponent<AudioListener>();
            root.SetActive(true);Physics2D.SyncTransforms();Call(game,"UpdateControls");
            Call(tide,"Start");
            if(audio)Read<AudioSource>(tide,"tideAudio").mute=true; // observe volume without playing audible fixture sound
            Assert.That(Read<Rigidbody2D>(tide,"playerBody"),Is.SameAs(body));Assert.That(Read<Collider2D>(tide,"playerShape"),Is.SameAs(shape));
            Near(Read<Vector2>(tide,"lastPosition"),checkpoint,"initial lastPosition");Near(Read<Vector2>(game,"checkpoint"),checkpoint,"actual checkpoint");
            Assert.That(Read<Vector3>(tide,"waterStart"),Is.EqualTo(waterStart));
            Assert.That(Read<Vector3>(dog,"startingPosition"),Is.EqualTo(dogStart));
            WaitState(false);Near(Elapsed,0,"initial elapsed");Near(Dwell,0,"initial dwell");
        }
        private float Elapsed=>Read<float>(tide,"elapsed");
        private float Dwell=>Read<float>(tide,"stillTime");
        private bool Warning=>Read<bool>(dog,"barking");
        private bool Scent=>Read<bool>(dog,"sniffing");
        private float Feet=>shape.bounds.min.y;
        private float Surface=>Dry+water.localPosition.y-waterStart.y;
        private void Advance(float dt=StepSize)=>Call(tide,"Advance",dt);
        private void To(float time)
        {
            Assert.That(time,Is.GreaterThanOrEqualTo(Elapsed));
            int limit=10000;
            while(Elapsed<time&&limit-->0)
            {float old=Elapsed;Advance(Mathf.Min(StepSize,time-old));Assert.That(Elapsed,Is.GreaterThan(old),"time must advance");}
            Near(Elapsed,time,"target elapsed");
        }
        private void Place(float x,float feet,bool grounded=true,Vector2? velocity=null)
        {
            Physics2D.SyncTransforms();
            Vector2 p=body.position+new Vector2(x-shape.bounds.center.x,feet-Feet);
            body.position=p;playerObject.transform.position=p;body.velocity=velocity??Vector2.zero;
            Write(player,"isGrounded",grounded);Physics2D.SyncTransforms();
            Near(shape.bounds.center.x,x,"fixture player x");Near(Feet,feet,"fixture feet");
        }
        private void DogY(float y)=>dogObject.transform.position=new Vector3(0,y,dogStart.z);
        private void Safe(){Place(0,1);DogY(1);}
        private void WaitState(bool waiting,bool otherGate=false)
        {
            Assert.That(Read<bool>(tide,"waiting"),Is.EqualTo(waiting),"tide waiting state");
            Assert.That(Read<bool>(game,"waitingForTide"),Is.EqualTo(waiting),"manager waiting state");
            Assert.That(player.enabled,Is.EqualTo(!waiting&&!otherGate),"player controls");
            Assert.That(interactor.enabled,Is.EqualTo(!waiting&&!otherGate),"interactor controls");
        }
        private void Respawned()
        {
            Near(body.position,checkpoint,"player reset");Near(dogObject.transform.position,dogStart,"Ashi reset");
            Near(body.velocity,Vector2.zero,"player velocity reset");
            Assert.That(Prop<bool>(player,"IsFacingRight"),Is.True);
        }
        private void ExpectSurface(float t,float surface)
        {
            To(t);Near(Surface,surface,"surface at "+t);Near(water.localPosition.x,waterStart.x,"water x");
            Near(water.localPosition.z,waterStart.z,"water z");WaitState(false);
        }

        [TestCase(3),TestCase(4),Category("TC_T01")]
        public void TC_T01_ActualConfigurationAndInitialization(int level)
        {
            Build(level,true);
            var source=Read<AudioSource>(tide,"tideAudio");Assert.That(source,Is.Not.Null);
            Assert.That(source.clip,Is.SameAs(Read<AudioClip>(tide,"tideLoop")));
            Assert.That(source.loop,Is.True);Assert.That(source.playOnAwake,Is.False);
            Near(source.volume,0,"initial tide volume");Near(Surface,Dry,"initial dry height");
            Assert.That(Warning,Is.False);Assert.That(Scent,Is.False);
        }
        [TestCase(3),TestCase(4),Category("TC_T02")]
        public void TC_T02_CycleCurveAndRepeatedPhases(int level)
        {
            Build(level);Safe();
            ExpectSurface(24.875f,Dry);ExpectSurface(29.875f,Dry);
            ExpectSurface(30,Dry);ExpectSurface(30.125f,Dry+(Flood-Dry)/32);
            ExpectSurface(32,(Dry+Flood)/2);ExpectSurface(33.875f,Flood-(Flood-Dry)/32);
            ExpectSurface(34,Flood);ExpectSurface(34.125f,Flood);ExpectSurface(37.875f,Flood);ExpectSurface(38,Flood);
            ExpectSurface(38.125f,Flood-(Flood-Dry)/32);ExpectSurface(40,(Dry+Flood)/2);
            ExpectSurface(41.875f,Dry+(Flood-Dry)/32);ExpectSurface(42,Dry);ExpectSurface(42.125f,Dry);
            ExpectSurface(59.875f,Dry);ExpectSurface(60,Dry);ExpectSurface(62,(Dry+Flood)/2);
            ExpectSurface(64,Flood);ExpectSurface(68,Flood);ExpectSurface(70,(Dry+Flood)/2);ExpectSurface(72,Dry);
            ExpectSurface(90,Dry);ExpectSurface(94,Flood);ExpectSurface(102,Dry);
        }
        [TestCase(false,false,false),TestCase(false,true,false),TestCase(false,false,true),TestCase(false,true,true),
         TestCase(true,false,false),TestCase(true,true,false),TestCase(true,false,true),TestCase(true,true,true),Category("TC_T03")]
        public void TC_T03_SubmersionDecisionTable(bool active,bool playerWet,bool dogWet)
        {
            Build();Safe();To(active?35:20);
            float surface=active?Flood:Dry;
            Place(0,surface+(playerWet?-.2f:.2f),true,new Vector2(1,-1));DogY(surface+(dogWet?-.2f:.2f));
            Vector2 p=body.position;Vector3 a=dogObject.transform.position;
            Advance();bool expected=active&&(playerWet||dogWet);WaitState(expected);
            if(expected)Respawned();else {Near(body.position,p,"no false player reset");Near(dogObject.transform.position,a,"no false Ashi reset");}
        }
        [TestCase("player",-1),TestCase("player",0),TestCase("player",1),TestCase("ashi",-1),TestCase("ashi",0),TestCase("ashi",1),
         Category("TC_T04"),Category("Characterization")]
        public void TC_T04_SubmersionThreshold(string target,int side)
        {
            Build();Safe();To(35);
            float peak=Mathf.Lerp(Dry,Flood,1f);
            float boundary=target=="player"?peak:peak-.06f;
            if(target=="player")Place(0,boundary+side*.01f);
            else DogY(boundary+side*.01f);
            float actual=target=="player"?Feet:dogObject.transform.position.y;
            if(side==0&&actual!=boundary)Assert.Inconclusive("Exact boundary not representable by collider bounds: "+actual.ToString("R"));
            Advance();WaitState(side<0);
        }
        [TestCase(3),TestCase(4),Category("TC_T05")]
        public void TC_T05_WaitUntilEndAndRepeat(int level)
        {
            Build(level);Safe();To(35);Place(0,Flood-.2f);Advance();WaitState(true);Respawned();
            // Position sentinels distinguish repeated reset from a state flag merely remaining true.
            Place(1,Flood-.2f);DogY(Flood-.3f);
            Vector2 p=body.position;Vector3 a=dogObject.transform.position;
            To(37);WaitState(true);Near(body.position,p,"no repeated player reset");Near(dogObject.transform.position,a,"no repeated dog reset");
            To(40);WaitState(true);Near(body.position,p,"no early release while falling");
            To(41.875f);WaitState(true);Near(dogObject.transform.position,a,"no duplicate reset");
            To(42);WaitState(false);Near(body.position,p,"release must not reset player");Near(dogObject.transform.position,a,"release must not reset Ashi");
            Safe();To(65);DogY(Flood-.2f);Advance();WaitState(true);Respawned();
            To(72);WaitState(false);
        }
        [TestCase("paused"),TestCase("guideOpen"),TestCase("complete"),TestCase("lesson"),Category("TC_T06")]
        public void TC_T06_WaitReleaseRespectsOtherControlGate(string gate)
        {
            Build();Safe();To(35);DogY(Flood-.2f);Advance();WaitState(true);
            // Controlled state conjunction, not elapsed time while game is actually paused.
            if(gate=="lesson")Write(game,"lesson",Enum.Parse(Field(game,"lesson").FieldType,"Pause"));
            else Write(game,gate,true);
            Call(game,"UpdateControls");To(42);WaitState(false,true);
            if(gate=="lesson")Write(game,"lesson",Enum.Parse(Field(game,"lesson").FieldType,"None"));
            else Write(game,gate,false);
            Call(game,"UpdateControls");WaitState(false);
        }
        [TestCase(3),TestCase(4),Category("TC_T07")]
        public void TC_T07_RespawnPreservesBagAndSortingProgress(int level)
        {
            Build(level);
            var items=Read<IEnumerable>(config,"placedTrash").Cast<Object>().Distinct().ToArray();
            Assert.That(items.Length,Is.GreaterThanOrEqualTo(3));
            // Seed prior valid progress directly to avoid persistent codex writes; real tide/reset APIs exercised below.
            IList list=Read<IList>(bag,"items");list.Add(items[1]);list.Add(items[2]);
            object sorted=Read<object>(game,"sorted");Call(sorted,"Add",items[0]);Call(game,"Select",1);
            Action preserve=()=>{
                Assert.That(Prop<IEnumerable>(bag,"Items").Cast<Object>().ToArray(),Is.EqualTo(new[]{items[1],items[2]}));
                Assert.That(Read<IEnumerable>(game,"sorted").Cast<Object>().ToArray(),Is.EquivalentTo(new[]{items[0]}));
                Assert.That(Prop<int>(game,"SortedCount"),Is.EqualTo(1));
                Assert.That(Read<Object>(game,"selected"),Is.SameAs(items[2]),"current selection characterization");
            };
            Safe();To(35);DogY(Flood-.2f);Advance();WaitState(true);Respawned();preserve();
            To(41.875f);preserve();To(42);WaitState(false);preserve();
        }
        [Test,Category("TC_T08")]
        public void TC_T08_WarningWindows()
        {
            Build();Safe();
            foreach(float time in new[]{24.875f,25f,29.875f,30f,41.875f,42f,54.875f,55f,59.875f,60f,85f,90f})
            {To(time);Assert.That(Warning,Is.EqualTo(time==25||time==29.875f||time==55||time==59.875f||time==85),"warning at "+time);}
        }
        private void PrimeScent(int index=0)
        {
            Safe();for(int i=0;i<rocks.Length;i++)rocks[i].gameObject.SetActive(i==index);
            rocks[index].transform.position=new Vector3(shape.bounds.center.x,Feet,0);
            body.velocity=Vector2.right;Advance();body.velocity=Vector2.zero;
            Near(Dwell,0,"scent precondition");Assert.That(Scent,Is.False);
        }
        private void DwellFor(float duration)
        {
            float target=Elapsed+duration;To(target);
        }
        [TestCase(3,0),TestCase(3,1),TestCase(4,0),TestCase(4,1),Category("TC_T09")]
        public void TC_T09_ContinuousDwellAndRealSearch(int level,int index)
        {
            Build(level);PrimeScent(index);
            DwellFor(2.875f);Near(Dwell,2.875f,"before 3s");Assert.That(Scent,Is.False);
            Advance();Near(Dwell,3,"at 3s");Assert.That(Scent,Is.True);
            Advance();Assert.That(Scent,Is.True);
            Call(rocks[index],"Interact",playerObject);
            Assert.That(hidden[index].activeSelf,Is.True);Assert.That(rocks[index].gameObject.activeSelf,Is.False);
            Advance();Near(Dwell,0,"searched marker clears");Assert.That(Scent,Is.False);
            DwellFor(3.25f);Assert.That(Scent,Is.False);
        }
        [TestCase("x",-1,-1),TestCase("x",-1,0),TestCase("x",-1,1),TestCase("x",1,-1),TestCase("x",1,0),TestCase("x",1,1),
         TestCase("y",-1,-1),TestCase("y",-1,0),TestCase("y",-1,1),TestCase("y",1,-1),TestCase("y",1,0),TestCase("y",1,1),
         Category("TC_T10"),Category("Characterization")]
        public void TC_T10_RockDistanceBoundaries(string axis,int direction,int offset)
        {
            Build();PrimeScent();float bound=axis=="x"?1.25f:.9f;
            Vector3 p=new Vector3(shape.bounds.center.x,Feet,0);
            if(axis=="x")p.x+=direction*(bound+offset*.01f);
            else p.y+=direction*(bound+offset*.01f);
            rocks[0].transform.position=p;
            float measured=axis=="x"?Mathf.Abs(p.x-body.position.x):Mathf.Abs(p.y-Feet);
            if(offset==0&&measured!=bound)Assert.Inconclusive("Exact rock threshold not representable: "+measured.ToString("R"));
            DwellFor(3.125f);Assert.That(Scent,Is.EqualTo(offset<=0));
        }
        [TestCase("motion"),TestCase("velocity"),TestCase("airborne"),TestCase("outside"),TestCase("inactive"),Category("TC_T11")]
        public void TC_T11_DwellResetAndFreshAccumulation(string cause)
        {
            Build();PrimeScent();DwellFor(3);Assert.That(Scent,Is.True);
            switch(cause)
            {
                case "motion":Place(.1f,1);break;
                case "velocity":body.velocity=new Vector2(.11f,0);break;
                case "airborne":Write(player,"isGrounded",false);break;
                case "outside":rocks[0].transform.position+=Vector3.right*2;break;
                case "inactive":rocks[0].gameObject.SetActive(false);break;
            }
            Advance();Near(Dwell,0,"dwell reset "+cause);Assert.That(Scent,Is.False);
            PrimeScent();DwellFor(2.875f);Assert.That(Scent,Is.False);
            Advance();Assert.That(Scent,Is.True);
        }
        [Test,Category("TC_T12")]
        public void TC_T12_WaitClearsScentAndRequiresNewDwell()
        {
            Build();Safe();To(30);PrimeScent();DwellFor(3);To(34);Assert.That(Scent,Is.True);
            DogY(Flood-.2f);Advance();WaitState(true);Near(Dwell,0,"waiting clears dwell");Assert.That(Scent,Is.False);Assert.That(Warning,Is.False);
            // Keep player stationary beside a valid marker during the wait, not just absent from targets.
            Safe();rocks[0].transform.position=new Vector3(shape.bounds.center.x,Feet,0);
            To(41.875f);WaitState(true);Near(Dwell,0,"waiting cannot accumulate");Assert.That(Scent,Is.False);
            To(42);WaitState(false);Near(Dwell,StepSize,"first eligible release sample");
            DwellFor(2.75f);Assert.That(Scent,Is.False);Advance();Assert.That(Scent,Is.True);
        }
        [TestCase(0f),TestCase(-.125f),Category("TC_T13")]
        public void TC_T13_NonpositiveDeltaPreservesState(float dt)
        {
            Build();Safe();To(25);PrimeScent();DwellFor(3);Assert.That(Scent&&Warning,Is.True);
            float elapsed=Elapsed,dwell=Dwell;Vector3 pos=water.localPosition;
            // Change inputs so inadvertent evaluation would modify the previous state.
            rocks[0].gameObject.SetActive(false);Advance(dt);
            Near(Elapsed,elapsed,"elapsed");Near(Dwell,dwell,"dwell");Assert.That(water.localPosition,Is.EqualTo(pos));
            Assert.That(Scent&&Warning,Is.True);WaitState(false);
        }
        [UnityTest,Category("TC_T14")]
        public IEnumerator TC_T14_PauseAndResumeThroughUpdate()
        {
            Build();PrimeScent();DwellFor(1);
            float elapsed=Elapsed,dwell=Dwell;
            Call(game,"ToggleOverlay",true,false);Assert.That(Time.timeScale,Is.EqualTo(0));
            yield return null;
            Call(tide,"Update");Near(Elapsed,elapsed,"paused elapsed");Near(Dwell,dwell,"paused dwell");
            Call(game,"ToggleOverlay",false,false);Assert.That(Time.timeScale,Is.EqualTo(1));
            // Keep controller input/physics out of the subsequent yielded frame.
            player.enabled=false;interactor.enabled=false;
            yield return null;
            if(Time.deltaTime<=0)Assert.Inconclusive("Resume frame did not advance scaled time.");
            float dt=Time.deltaTime;Call(tide,"Update");
            Near(Elapsed,elapsed+dt,"resumed elapsed");Near(Dwell,dwell+dt,"resumed dwell");
        }
        [TestCase(true),TestCase(false),Category("TC_T15")]
        public void TC_T15_OptionalTideAudioAndFade(bool audio)
        {
            Build(3,audio);Safe();
            var source=Read<AudioSource>(tide,"tideAudio");
            if(!audio)
            {Assert.That(source,Is.Null);Assert.That(tide.GetComponents<AudioSource>(),Is.Empty);To(34);Near(Surface,Flood,"no-clip tide");To(42);Near(Surface,Dry,"no-clip recovery");return;}
            To(29.875f);Near(source.volume,0,"dry silence");
            Advance();Near(source.volume,.0625f,"first fade-in step");
            Advance();Near(source.volume,.125f,"second fade-in step");
            To(34);Near(source.volume,.35f,"bounded active volume");
            To(41.875f);Near(source.volume,.35f,"active falling tide volume");
            To(42);Near(source.volume,.2875f,"first fade-out step");
            Advance();Near(source.volume,.225f,"second fade-out step");
            To(43);Near(source.volume,0,"silence after fade");
            To(64);Near(source.volume,.35f,"second-cycle volume");
        }
    }
}
#endif

