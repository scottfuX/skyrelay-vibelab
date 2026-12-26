using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    public static class SpaceChecks
    {
        const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
        public static void Capture()
        {
            var dir=Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            var cam=Camera.main;
            if(!cam) {cam=new GameObject("Camera").AddComponent<Camera>();cam.tag="MainCamera";}
            var game=new GameObject("Trial").AddComponent<SkyrelayGame>();
            object Call(string key,params object[] args) => typeof(SkyrelayGame).GetMethod(key,Hidden).Invoke(game,args);
            T Field<T>(string key) => (T)typeof(SkyrelayGame).GetField(key,Hidden).GetValue(game);
            var head=new Vector3(0,1.56f,0);
            Call("Start");
            Call("TestEnableGiantTabletop",head,0f);
            Call("SetSkin",3,false);
            var board=Field<Transform>("boardRoot");
            var rt=new RenderTexture(1920,1200,24){antiAliasing=4};
            var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            cam.fieldOfView=72;
            cam.targetTexture=rt;
            cam.transform.SetPositionAndRotation(head,Quaternion.Euler(39,0,0));
            MatchModel m=null;
            Transform Tower(int i)=>board.Find("Towers/Tower "+i);
            void Frame(float dt=0)
            {
                Call("RefreshVisuals",dt);
                Physics.SyncTransforms();
                m=Field<MatchModel>("match");
            }
            using var csv=File.CreateText(Path.Combine(dir,"sites.csv"));
            using var boxes=File.CreateText(Path.Combine(dir,"plates.csv"));
            boxes.WriteLine("scene,i,plate,x,y,z");
            csv.WriteLine("scene,mission,time,flights,i,x,y,z,r,badge,signal,visible");
            void Shot(string name)
            {
                Frame();
                foreach(var t in m.Towers)
                {
                    var root=Tower(t.Index);
                    var p=root.localPosition;
                    var u=root.Find("Units");
                    foreach(var item in new[]{"pin0","Signal/alert"})
                    {
                        var mesh=u.Find(item);
                        if(!mesh.gameObject.activeInHierarchy) continue;
                        foreach(var vertex in mesh.GetComponent<MeshFilter>().sharedMesh.vertices)
                        {
                            var q=board.InverseTransformPoint(mesh.TransformPoint(vertex));
                            boxes.WriteLine(FormattableString.Invariant($"{name},{t.Index},{item},{q.x},{q.y},{q.z}"));
                        }
                    }
                    csv.WriteLine(FormattableString.Invariant($"{name},{m.Mission},{m.Time},{m.Flights.Count},{t.Index},{p.x},{p.y},{p.z},{t.Radius},{u.localPosition.y},{u.Find("Signal").gameObject.activeSelf},{root.gameObject.activeSelf}"));
                }
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=rt;
                img.ReadPixels(new Rect(0,0,img.width,img.height),0,0,false);
                RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,name+".jpg"),img.EncodeToJPG(92));
            }
            void Load(int n) {Call("LoadMission",n);Frame();}
            void Step(float t) {while(t>.001f) {m.Tick(Mathf.Min(.05f,t));t-=.05f;} Frame();}
            try
            {
                foreach(int n in new[]{22,23,24,25,26,27,28})
                {
                    Load(n);
                    if(n==28 || n==23) Shot("Start"+n);
                    typeof(MatchModel).GetProperty("HasWarFog").SetValue(m,false);
                    board.Find("Towers/Sea fog").gameObject.SetActive(false);
                    Shot("Full"+n);
                }
                Load(25);m.Send(0,3,1);Step(15);Step(5);Shot("Storm25");
                Load(26);m.Send(0,1,1);Step(3);m.Send(0,10,1);Step(7);
                m.SendGroup(3,5,1);Step(3);m.Send(10,5,1);Step(8.2f);Shot("Moon26");
                Load(28);
                var commands=File.ReadLines("../build/arch040/Data/Trials.csv").First(x=>x.StartsWith("28,400,expand,0,2.0,")).Split(',')[15].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                int next=0;
                for(int tick=0;tick<494;tick++)
                {
                    if(tick==Mathf.RoundToInt(float.Parse(commands[next].Split(':')[0])*10))
                        if(!IslandReplays.Dispatch(m,commands[next++])) throw new Exception("Replay mismatch");
                    m.Tick(.1f);Frame(.1f);
                }
                Shot("Battle28");
                float now=20;
                Vector3 Site(int i)=>Tower(i).TransformPoint(Vector3.up*.96f);
                void Hand(Vector3 p,float v,int count=1,bool right=true)
                {
                    for(int i=0;i<count;i++) Call("TestSetOpticalHandDirect",right,true,p,Quaternion.identity,v,now+=1/90f);
                }
                void Stroke(Vector3 a,Vector3 b,int count)
                {
                    for(int j=1;j<=count;j++) Hand(Vector3.Lerp(a,b,(float)j/count),1);
                }
                void Friends()
                {
                    Load(24);
                    m.Towers[3].Owner=1;m.Towers[3].Units=20;Frame();
                    Hand(Site(0),0,40);Hand(Site(0),1,12);
                }
                void Check(bool ok,string message)
                {
                    Debug.Log("SPACE "+(ok?"PASS ":"FAIL ")+message);
                    if(!ok) throw new Exception(message);
                }
                Friends();
                var a=Site(0);var b=Site(3);
                var edge=b+Vector3.back*.064f;
                Stroke(a,edge,14);Stroke(edge,a,14);
                int mask=Field<int>("selected");
                Hand(a,0,8);
                Check(mask==1 && m.Orders==0 && Field<int>("selected")==0,$"graze 0-3-0 mask={mask} orders={m.Orders}");
                Friends();Stroke(a,b,18);Hand(b,1,14);
                Check(Field<int>("selected")==9,"intentional sweep");
                Stroke(b,a,18);Hand(a,0,8);
                Check(m.Orders==0,"source release cancels");
                Friends();Stroke(a,b,18);Hand(b,1,14);Hand(b,0,8);
                Check(m.Orders==1 && m.Flights[0].To==3,"intentional reinforce");
                Friends();
                Hand(b,0,40,false);Hand(head,1,6);Frame();
                Check(Field<int>("hoverTower")==-1,"blank drag ignores second hand");
                Hand(head,0,8);Check(m.Orders==0,"empty release");
                foreach(var right in new[]{true,false}) Call("TestSetOpticalHandDirect",right,false,head,Quaternion.identity,0f,now+=.1f);
                Load(28);
                int PickAt(Vector3 p)
                {
                    object[] args={board.TransformPoint(p),true,null,Vector3.zero,0,false};
                    Call("PickNear",args);
                    return (args[2] as InteractiveTarget)?.Index ?? -1;
                }
                int original=PickAt(new Vector3(-4.9475f,.96f,-4.1725f));
                Check(original!=0 || Vector3.Distance(Site(0),board.TransformPoint(new Vector3(-4.9475f,.96f,-4.1725f)))<.09f,"legacy edge winner "+original);
                var local=board.InverseTransformPoint(Site(0));
                var direction=(Site(13)-Site(0)).normalized;
                for(int side=-1;side<=1;side+=2)
                {
                    var point=local+Quaternion.Euler(0,side*14,0)*direction*(m.Towers[0].Radius*1.18f+.59f);
                    Check(PickAt(point)!=0,"outside magnet "+side);
                }
                var origin=board.TransformPoint(new Vector3(-4.725f,-1.693f,-7.125f));
                var group=board.GetComponentsInChildren<InteractiveTarget>().Single(x=>x.Action=="group").transform.position;
                void Aim(Vector3 p,bool trigger)
                {
                    Call("TestSetController",true,true,origin,Quaternion.LookRotation(p-origin),trigger,false,false,now+=.35f);
                    Frame();
                }
                Aim(group,false);Aim(group,false);Aim(group,true);
                Check(Field<bool>("collecting"),"group before tower");Aim(group,false);
                foreach(bool sky in new[]{true,false})
                {
                    Load(28);m.PlayerHand.Add(CardKind.ForcedMarch);Frame(.4f);
                    var card=board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Kind==InteractiveKind.Card).transform.position;
                    origin=head+new Vector3(.12f,-.15f,.34f);
                    Aim(card,false);Aim(card,true);Check(Call("GetCardDraggingHand")!=null,"trigger holds global");
                    var end=sky?origin+Vector3.up:board.position;
                    Aim(end,true);Aim(end,false);Check(m.PlayerHand.Count==(sky?1:0),"global sky="+sky);
                }
                int failures=0, tested=0;
                foreach(int n in new[]{25,26,27,28})
                foreach(int idx in n==25?new[]{10}:n==26?new[]{7}:n==27?new[]{7}:new[]{12,10,-1,-2})
                foreach(int mode in new[]{0,1,2})
                {
                    Load(n);
                    if(mode==1) Call("ClickButton","near");
                    typeof(MatchModel).GetProperty("HasWarFog").SetValue(m,false);
                    m.PlayerHand.Add(CardKind.ForcedMarch);Frame(.4f);
                    var card=board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Kind==InteractiveKind.Card).transform.position;
                    var pause=board.GetComponentsInChildren<InteractiveTarget>().Single(x=>x.Action=="pause").transform.position;
                    var end=idx<0?(idx==-1?card:pause):Site(idx);
                    if(mode==1 && idx>=0)
                    {
                        var p=board.InverseTransformPoint(end);
                        p.z=(p.z+4.3f)/1.52f-4.3f;
                        if(Mathf.Abs(p.x)>4) p.x=Mathf.Sign(p.x)*(4+(Mathf.Abs(p.x)-4)/1.5f);
                        end=board.TransformPoint(p);
                    }
                    if(mode==2)
                    {
                        origin=head+new Vector3(.1f,-.16f,.07f);
                        Aim(card,false);Aim(card,false);Aim(card,true);
                        if(Call("GetCardDraggingHand")==null) throw new Exception("Controller did not pick up card");
                        if(idx>=0) end=Tower(idx).Find("Units").position;
                        Aim(end,true);Aim(end,false);
                    }
                    else
                    {
                        Hand(card,0,45);Hand(card,1,12);
                        if(Call("GetCardDraggingHand")==null) throw new Exception("Pinch did not pick up card");
                        Stroke(card,end,28);Hand(end,0,8);
                    }
                    bool used=m.PlayerHand.Count==0;
                    if(used!=(idx>=0)) { failures++;Debug.Log($"EDGE miss level={n} island={idx} mode={mode} used={used}"); }
                    tested++;
                }
                Check(failures==0,$"edge cards including tray + button cancellation {tested-failures}/{tested}");
                // Loss of eligibility during a drag cannot leave the next UI press in tower-only mode.
                foreach(bool freeze in new[]{false,true})
                {
                    Load(28);Hand(Site(0),0,45);Hand(Site(0),1,12);
                    Check(Field<int>("selected")==1,"begin loss sample");
                    if(freeze) m.Towers[0].FrozenUntil=10; else m.Towers[0].Owner=2;
                    Frame();Hand(Site(0),0,10);
                    var pause=board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Action=="pause").transform.position;
                    Hand(pause,0,26);Hand(pause,1,12);Hand(pause,0,12);
                    Check(Field<bool>("paused"),"pause on first press after "+(freeze?"freeze":"loss"));
                }
                // Both hands sampled with one timestamp exercise the live same-frame guard.
                void Pair(Vector3 l,Vector3 r,float lv,float rv)
                {
                    now+=1/90f;
                    Call("TestSetOpticalHandDirect",false,true,l,Quaternion.identity,lv,now);
                    Call("TestSetOpticalHandDirect",true,true,r,Quaternion.identity,rv,now);
                }
                foreach(int lag in new[]{0,1})
                {
                    Load(28);
                    var start=board.position;
                    var l=head+new Vector3(-.17f,-.05f,.23f);
                    var r=head+new Vector3(.17f,-.05f,.23f);
                    for(int i=0;i<50;i++) Pair(l,r,0,0);
                    for(int i=0;i<14;i++) Pair(l,r,1,i>=lag?1:0);
                    var shift=new Vector3(.03f,-.02f,.035f);
                    Pair(l+shift,r+shift,1,1);
                    Check(Field<bool>("grabbing") && (board.position-start-shift).magnitude<.0001f,"empty grab lag="+lag);
                    for(int i=0;i<24;i++) Pair(l+shift,r+shift,0,0);
                    Check(!Field<bool>("grabbing") && (board.position-start-shift).magnitude<.0001f,"manual pose retained");
                    Call("TestEnableGiantTabletop",head,0f);Frame();
                }
                var button=board.GetComponentsInChildren<InteractiveTarget>().Single(x=>x.Action=="near").transform.position;
                for(int i=0;i<50;i++) Pair(button,button,0,0);
                for(int i=0;i<16;i++) Pair(button,button,1,1);
                Check(Field<bool>("nearControl"),"single UI toggle on two simultaneous pinches");
                for(int i=0;i<20;i++) Pair(button,button,0,0);
                Friends();
                var sideOrigin=head+new Vector3(-.09f,-.15f,.05f);
                for(int i=0;i<3;i++)
                    Call("TestSetController",false,true,sideOrigin,Quaternion.LookRotation(Tower(3).Find("Units").position-sideOrigin),false,false,i==2,now+=.4f);
                Check(Field<int>("selected")==1,"offhand A/X cannot add to active drag");
                Hand(a,0,8);
                Call("TestSetController",false,false,head,Quaternion.identity,false,false,false,now+=.4f);

                // Deliberately blue stress board: select each actual badge via the input handlers.
                int pinches=0,triggers=0;
                foreach(float height in new[]{1.18f,1.65f})
                {
                    var viewer=Vector3.up*height;
                    Call("TestEnableGiantTabletop",viewer,0f);
                    cam.transform.position=viewer;
                    foreach(int level in new[]{9,16,22,23,24,25,26,27,28})
                    {
                        Load(level);
                        var initial=m.Towers.Select(t=>Tower(t.Index).localPosition).ToArray();
                        foreach(var t in m.Towers) { t.Owner=1;t.Units=20; }
                        Frame();
                        foreach(var t in m.Towers)
                        {
                            var p=Tower(t.Index).localPosition;
                            CheckStable((p-initial[t.Index]).sqrMagnitude<1e-9f,level,t.Index,"reveal");
                            if(level<22) CheckStable(new Vector2(p.x,p.z)==t.Position,level,t.Index,"old map");
                        }
                        foreach(bool near in new[]{false,true})
                        {
                            if(near) Call("ClickButton","near");
                            foreach(var t in m.Towers)
                            {
                                var p=board.InverseTransformPoint(Site(t.Index));
                                if(near)
                                {
                                    p.z=(p.z+4.3f)/1.52f-4.3f;
                                    if(level>=22 && Mathf.Abs(p.x)>4) p.x=Mathf.Sign(p.x)*(4+(Mathf.Abs(p.x)-4)/1.5f);
                                }
                                foreach(var shift in new[]{Vector3.zero, new Vector3(.017f,.009f,-.019f),new Vector3(-.017f,-.009f,.019f)})
                                {
                                    var q=board.TransformPoint(p)+shift;
                                    Hand(q,0,25);Hand(q,1,9);
                                    CheckStable(Field<int>("selected")==1<<t.Index,level,t.Index,"pinch near="+near+" shift="+shift);
                                    Hand(q,0,6);Call("ClearSelection");pinches++;
                                }
                            }
                        }
                        foreach(var t in m.Towers)
                        {
                            origin=viewer+new Vector3(t.Position.x>=0?.14f:-.14f,-.16f,.07f);
                            foreach(float dx in new[]{0,.012f,-.012f})
                            {
                                var q=Tower(t.Index).Find("Units").position+new Vector3(dx,dx*.5f,0);
                                Aim(q,false);Aim(q,false);Aim(q,true);
                                CheckStable(Field<int>("selected")==1<<t.Index,level,t.Index,"trigger dx="+dx+" hover="+Field<int>("hoverTower"));
                                Aim(q,false);Call("ClearSelection");triggers++;
                            }
                        }
                    }
                }
                void CheckStable(bool ok,int level,int tower,string detail)
                {
                    if(!ok) throw new Exception($"Input failed level={level} tower={tower} {detail}");
                }
                Debug.Log($"SPACE PASS seated + standing, reveal stable, optical={pinches}, triggers={triggers}");
                // Cross the real sight boundary with an enemy wake. The number of
                // emitted quads must follow chart visibility even where projected
                // vertices would give a different answer.
                Load(28);
                var fx=Field<object>("effects");
                var fxType=fx.GetType();
                var meshPoints=(System.Collections.IList)fxType.GetField("vertices",Hidden).GetValue(fx);
                var fly=new FlightState{From=6,To=0,Duration=4,Side=2,Units=9};
                var travel=m.Towers[0].Position-m.Towers[6].Position;
                var normal=new Vector3(-travel.y,0,travel.x).normalized;
                int partialTails=0;
                for(int sample=1;sample<100;sample++)
                {
                    fly.Progress=sample*.01f;
                    fly.Position=m.FlightPosition(fly,fly.Progress);
                    if(!m.FlightVisibleTo(1,fly)) continue;
                    fxType.GetMethod("Begin").Invoke(fx,new object[]{cam,0f,0f});
                    fxType.GetMethod("Wake").Invoke(fx,new object[]{m,fly,false,false});
                    int expected=0;
                    for(int sign=-1;sign<=1;sign+=2)
                    for(int j=1;j<=10;j++)
                    {
                        float t=j*.1f;
                        var q=m.FlightPosition(fly,fly.Progress-.29f*t/fly.Duration)+normal*(sign*.17f*(1-t));
                        if(!m.PointVisibleTo(1,new Vector2(q.x,q.z))) break;
                        expected+=4;
                    }
                    if(expected>0 && expected<80) partialTails++;
                    if(meshPoints.Count!=expected) throw new Exception($"Wake at {sample} expected {expected} actual {meshPoints.Count}");
                }
                Check(partialTails>0,"fog clips enemy wake at chart edge, partial tails="+partialTails);
                Debug.Log("PASS space capture");
            }
            finally
            {
                cam.targetTexture=null;
                UnityEngine.Object.DestroyImmediate(game.gameObject);
                UnityEngine.Object.DestroyImmediate(img);
                UnityEngine.Object.DestroyImmediate(rt);
            }
        }
    }
}
