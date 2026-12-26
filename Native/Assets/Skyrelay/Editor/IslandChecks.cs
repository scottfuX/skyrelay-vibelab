using System;
using System.IO;
using System.Reflection;
using System.Linq;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    public static class IslandChecks
    {
        const BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
        static void Check(bool pass,string test)
        {
            if (!pass) throw new Exception("Island check failed: "+test);
            Debug.Log("PASS islands "+test);
        }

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
            void Frame(float dt=0)
            {
                Call("RefreshVisuals",dt);
                Physics.SyncTransforms();
                m=Field<MatchModel>("match");
            }
            void Shot(string name)
            {
                Frame();
                cam.Render();
                var old=RenderTexture.active;
                RenderTexture.active=rt;
                img.ReadPixels(new Rect(0,0,img.width,img.height),0,0,false);
                RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,name+".png"),img.EncodeToPNG());
            }
            void Load(int n) {Call("LoadMission",n);Frame();}
            void Click(string s) {Call("ClickButton",s);Frame();}
            Vector3 Site(int i)
            {
                return board.Find("Towers/Tower "+i).TransformPoint(Vector3.up*.96f);
            }
            float now=33;
            void Stay(Vector3 point,float pinch,int ticks=18,bool tracked=true)
            {
                for(int i=0;i<ticks;i++)
                    Call("TestSetOpticalHandDirect",true,tracked,point,Quaternion.identity,pinch,now+=1/90f);
                Frame();
            }
            void Tap(Vector3 point) {Stay(point,0,36);Stay(point,.98f);Stay(point,0);}
            void Lose() => Stay(head,0,1,false);
            void Drag(Vector3 a,Vector3 b) {Stay(a,0,40);Stay(a,1);Stay(b,1);Stay(b,0);}
            int Plans() => ((System.Collections.ICollection)m.GetType().GetField("Plans",Hidden).GetValue(m)).Count;
            Vector3 Card() => board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Kind==InteractiveKind.Card && x.Index==0).transform.position;
            Vector3 Button(string action) => board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Action==action).transform.position;
            bool Active(int i) => board.Find("Towers/Tower "+i).gameObject.activeInHierarchy;
            void Step(float t) {while(t>.001f) {m.Tick(Mathf.Min(.05f,t));t-=.05f;} Frame();}
            try
            {
                foreach(int n in new[]{0,8,20,22,23,24,25,26,27,28})
                {
                    Load(n); Shot("Level"+n);
                }
                Click("map"); Shot("NewChapter"); Click("chapter"); Shot("Campaign"); Click("map");
                Load(8);
                Check(m.PlayerHand.Count==0,"eighth empty");
                Drag(Site(0),Site(3));Lose();Step(5);
                Check(m.RewardSpent(3) && m.PlayerHand.Contains(CardKind.Conscript),"eighth earned");
                Drag(Card(),Site(0));Lose();
                Check(!m.PlayerHand.Any(),"eighth cast");
                Load(12);
                m.Towers[4].Units=36;
                m.Send(4,3,3);m.Send(4,3,3);Step(5.7f);
                Check(m.EnemyCardsRemaining==1 && m.EnemyHand.Count==0 && Field<Transform>("enemyCardsRoot").gameObject.activeSelf,
                    "amber hand in public score");
                foreach (var spec in new[]{(16,4,3),(21,3,1)})
                {
                    Load(spec.Item1);
                    var obstacle=Field<System.Collections.Generic.List<GameObject>>("terrain")[spec.Item3];
                    Check(!obstacle.activeSelf && m.Send(6,spec.Item2,2),"hidden obstacle start "+spec.Item1);
                    for (int f=0;f<140 && m.Durability[spec.Item3]>0;f++) Step(.05f);
                    Check(!obstacle.activeSelf && m.Durability[spec.Item3]==0,"hidden impact "+spec.Item1);
                    m.Towers[6].Owner=1;Frame();
                    Check(m.ObstacleVisibleTo(1,spec.Item3) && !obstacle.activeSelf,"expose destroyed obstacle "+spec.Item1);
                    m.Durability[spec.Item3]=1;Frame();
                    Check(obstacle.activeSelf,"intact obstacle "+spec.Item1);
                    m.Towers[6].Owner=2;Frame();
                    Check(!obstacle.activeSelf,"revoke obstacle "+spec.Item1);
                }
                Load(26);
                string Detail() => Field<BillboardText>("detailText").text;
                string Labels() => string.Join("|",board.GetComponentsInChildren<BillboardText>().Select(x=>x.text));
                void ToggleMoonRules()
                {
                    Click("map");Click("rules");
                    var moon=board.GetComponentsInChildren<InteractiveTarget>().Single(x=>x.Kind==InteractiveKind.Mission && x.Index==26);
                    Tap(moon.transform.position);Lose();
                }
                Check(m.Goal.Type==Objective.Capture && m.Goal.Site==6 && m.Towers[6].Kind==TowerKind.Guard &&
                    Labels().Contains("得铁壁") && Labels().Contains("月蚀 19s") && Detail().Contains("星灯工坊"),"moon tactical opening");
                int grants=0;
                m.CardEarned+=(side,site,kind)=>{if(site==1) grants++;};
                Drag(Site(0),Site(1));Lose();Step(5);Frame(3.2f);
                Check(grants==1 && m.RewardSpent(1) && m.PlayerHand.Single()==CardKind.IronWall,"moon first capture");
                Shot("IronWall");
                Drag(Card(),Site(1));Lose();
                Check(m.PlayerHand.Count==0 && m.Towers[1].IronWallUntil>m.Time,"moon cast iron wall");
                // Force only the arriving armies, then resolve two changes of flag in the model.
                foreach(int side in new[]{2,1})
                {
                    var fort=m.Towers[1];
                    fort.SiegeUntil=m.Time+.01f;
                    m.Flights.Add(new FlightState{From=side==1?0:6,To=1,Side=side,Units=200,Arrived=true});
                    Step(.04f);
                    Check(fort.Owner==side && m.RewardSpent(1) && grants==1 && m.PlayerHand.Count==0 &&
                        m.EnemyHand.Count==0,"moon no repeated award side "+side);
                }
                Load(26);
                Check(m.Send(0,1,1),"moon north start");Step(3);
                Check(m.Send(0,10,1),"moon light");Step(7);Frame(3.2f);
                Check(Mathf.Approximately(m.Towers[5].Height,.22f) && Active(5) && !Active(6) && Labels().Contains("星灯工坊") && Labels().Contains("云渡"),"moon landmarks");
                Shot("North");
                Stay(Site(5),0,42);Frame(4);Shot("Workshop26");
                Check(Detail().Contains("直攻主城"),"moon workshop hint "+Detail());
                Lose();
                Check(m.SendGroup(3,5,1)==2,"moon two to five");Step(3);
                Click("pause");Tap(Site(10));Stay(Site(11),0,36);
                Check(Detail().Contains("占云渡或走侧翼") && !Labels().Contains("云桥") && !Labels().Contains("星潮"),"moon ferry only "+Detail());
                Shot("Pass");Lose();Click("pause");
                Check(m.Send(10,5,1),"moon secure five");Step(8.2f);
                Check(m.Towers[5].Owner==1 && m.EventActive && Active(6) && m.RouteOpen(1,5,6) && m.SightRadius(5)==6.65f,
                    "moon capital visible during eclipse");
                Click("pause");Drag(Site(5),Site(6));Lose();
                Check(Plans()==1,"moon plan from forge");
                Click("pause");Check(m.Flights.Any(f=>f.Side==1 && f.From==5 && f.To==6),"moon direct attack");
                ToggleMoonRules();
                Check(m.Goal.Type==Objective.Conquer && m.RewardAt(1)==CardKind.CloudBridge &&
                    m.SiteAt(5)==0 && m.Towers[5].Height==0 && m.SiteAt(10)==1 && m.SiteAt(12)==1 &&
                    Labels().Contains("得云桥") && !Labels().Contains("星灯工坊"),"moon classic selection");
                Shot("Classic26");
                Drag(Site(0),Site(1));Lose();Step(5);
                Check(m.PlayerHand.Single()==CardKind.CloudBridge,"moon classic reward");
                ToggleMoonRules();
                Check(m.Goal.Type==Objective.Capture && m.RewardAt(1)==CardKind.IronWall && !m.RewardSpent(1) &&
                    m.SiteAt(5)==1 && m.SiteAt(10)==1 && m.SiteAt(12)==1,"moon tactical restored");
                m.Time=18.99f;Frame();Check(!m.EventActive && m.SkyEvent==4,"eclipse forecast");
                m.Time=19;Frame();Check(m.EventActive && m.SightRadius(0)==3.35f && m.SightRadius(10)==6.65f,"eclipse onset");
                m.Time=30;Frame();Check(!m.EventActive && m.SightRadius(0)==4.18f,"eclipse ends");
                Click("reset");Check(!m.EventActive && m.Time==0 && m.EventRemaining==19,"forecast reset");
                Load(24);
                m.Send(0,2,1);Step(5.5f);
                Check(m.PlayerHand.Single()==CardKind.CloudBridge,"claim bridge");
                Stay(Card(),0,40);Stay(Card(),1);Stay(board.position,1);
                Check(Field<BillboardText>("detailText").text.Contains("暂无可用山路"),"bridge warning");
                Lose();Check(m.PlayerHand.Count==1,"tracking keeps bridge");
                Click("near");Click("pause");
                Vector3 Near(int i)
                {
                    var point=board.InverseTransformPoint(Site(i));
                    if(Mathf.Abs(point.x)>4) point.x=Mathf.Sign(point.x)*(4+(Mathf.Abs(point.x)-4)/1.5f);
                    point.z=(point.z+4.3f)/1.52f-4.3f;
                    return board.TransformPoint(point);
                }
                Drag(Near(0),Near(3));Lose();
                Check(Plans()==1,"near plan");
                var beforeLesson=m;float start=m.Time;
                Click("map");Click("next");Click("choiceA");Click("next");
                Stay(Near(3),0,38);
                Check(Field<bool>("nearControl") && Field<int>("hoverTower")==3 && m==beforeLesson && m.Time==start &&
                    m.RewardSpent(2) && m.PlayerHand.Single()==CardKind.CloudBridge && Plans()==1,"near restored");
                Lose();Click("pause");Click("pause");Click("pause");
                Check(m.Orders==2 && Plans()==0,"once only");
                Drag(Card(),board.position);Lose();Check(m.BridgeUntil[1]>m.Time,"cast bridge");
                // Simulate the ferry falling after reservation. No stale route may take troops.
                Load(24);
                m.Towers[3].Owner=m.Towers[5].Owner=1;
                m.Towers[3].Units=16;
                Frame();Click("pause");Drag(Site(3),Site(6));Lose();
                Check(m.RouteOpen(1,3,6) && Plans()==1,"ferry plan");
                m.Towers[5].Owner=2;Frame();Click("pause");
                Check(!m.RouteOpen(1,3,6) && Plans()==0 && m.Orders==0 && m.Towers[3].Units==16,"ferry lost");
                Load(23);
                m.Towers[3].Owner=1;Frame();Click("pause");Drag(Site(0),Site(5));Lose();
                Check(Plans()==1 && Active(5),"lamp plan");
                m.Towers[3].Owner=2;Frame();Click("pause");
                Check(!Active(5) && Plans()==0 && m.Orders==0 && m.Towers[0].Dispatches==2,"refog blocks stale order");
                Load(28);
                m.Send(0,3,1);Step(10.5f);
                Click("pause");Tap(Site(3));Stay(Site(6),0,24);
                int via=Field<int>("relay");
                Check(via is 7 or 5 && m.RouteOpen(1,3,via) && m.RouteOpen(1,via,6),"two-hop relay "+via);
                Shot("Relay");Lose();
                Load(23);
                Check(!Active(11) && m.PlayerHand.Count==0 && !m.Send(0,11,1),"fog, no free cards");
                Tap(Button("gather")); Stay(Site(2),0,36);
                Shot("Muster");
                Stay(Site(2),1);Stay(Site(2),0);Lose();
                Check(m.Orders==1 && !m.RewardSpent(2),"opening batch");
                Step(5);
                Shot("Earn");
                Check(m.RewardSpent(2) && m.PlayerHand.SequenceEqual(new[]{CardKind.ScoutFlare}),"first capture");
                Click("pause");
                Drag(Card(),Site(11));Lose();
                Check(Plans()==1 && !Active(11),"reserve scout");
                Click("next");
                Check(Plans()==0 && m.PlayerHand.Count==1,"undo card");
                Drag(Card(),Site(11));Lose();
                var saved=m; float time=m.Time;
                Click("map");Click("next");Click("choiceA");Click("reset");Click("next");
                Check(m==saved && m.Time==time && Plans()==1 && m.RewardSpent(2),"lesson preserves plan and claims");
                Click("pause"); Shot("Scout");
                m.ForcedMarchUntil[2]=m.Time+4;Frame();
                Check(!Field<BillboardText>("weather").text.Contains("敌急行"),"private march");
                Check(Active(11) && Plans()==0 && m.PlayerHand.Count==0,"execute scout");
                Step(12.2f);Shot("Refog");
                Check(!Active(11) && m.KnownTo(1,11) && !m.VisibleTo(1,11),"scout expires");
                Click("reset");
                Check(m!=saved && !m.RewardSpent(2) && !m.PlayerHand.Any(),"retry");
                Click("map");Click("chapter");Tap(Button("chapter"));
                var tile=board.GetComponentsInChildren<InteractiveTarget>().First(x=>x.Kind==InteractiveKind.Mission && x.Index==28);
                Tap(tile.transform.position);Lose();
                Check(m.Mission==28,"chapter pinch");
                m.Send(0,1,1);Step(5.3f);
                Check(m.PlayerHand.Single()==CardKind.Rally,"claim rally");
                Click("pause");
                void Aim(Vector3 p,bool trigger,bool add=false)
                {
                    var origin=head+new Vector3(.12f,-.15f,.05f);
                    Call("TestSetController",true,true,origin,Quaternion.LookRotation(p-origin),trigger,false,add,now+=.4f);
                    Frame();
                }
                Aim(Card(),false);Aim(Card(),false);Aim(Card(),true);
                Check(Call("GetCardDraggingHand")!=null,"controller took card");
                var badge = board.Find("Towers/Tower 1/Units").position; Aim(badge,true);
                Check(Field<int>("hoverTower")==1,"controller tower aim "+Field<int>("hoverTower"));
                Aim(badge,false,true);
                Check(Plans()==1 && m.PlayerHand.Count==1 && Call("GetCardDraggingHand")==null,"controller release plus add");
                Click("pause");Check(m.PlayerHand.Count==0 && m.Towers[1].Dispatches==2,"cast rally once");
                Call("TestSetController",true,false,head,Quaternion.identity,false,false,false,now+=.4f);
                Load(25);
                m.Send(0,3,1);
                Step(15);Shot("Forecast");
                Step(5);Shot("Storm");
                Load(20);
                foreach(var pair in new[]{(4,2),(5,0),(1,-1)})
                {
                    Load(20);
                    var preview=m.PreviewGroup(5,pair.Item1,1);
                    int reserve=pair.Item2==2?0:2;
                    int before=m.Towers[reserve].Units;
                    Click("pause");Click("group");Tap(Site(0));Tap(Site(2));Tap(Site(pair.Item1));Lose();
                    Check(Plans()==1 && m.Orders==0,"single plan "+pair.Item1);
                    Click("next");Check(Plans()==0 && m.Orders==0,"undo batch");
                    Click("group");Tap(Site(0));Tap(Site(2));Tap(Site(pair.Item1));Lose();
                    Click("pause");
                    Check(m.Orders==preview.Routes && m.Orders==(pair.Item2<0?2:1) &&
                        (pair.Item2<0 || m.Towers[reserve].Units==before && m.Towers[reserve].Dispatches==2),"reserve untouched "+pair.Item1);
                    var flights=m.Flights.Where(f=>f.Side==1).ToArray();
                    Step(preview.Duration+.05f);
                    Check(flights.All(f=>f.Progress>=1) && flights.Sum(f=>f.Units)==preview.Arriving,"landed "+pair.Item1+" units "+flights.Sum(f=>f.Units));
                    Debug.Log($"L20 -> {pair.Item1} send {preview.Sent}, ETA {preview.Duration:F2}, forecast arrival {preview.Arriving}");
                }
                Load(28);
                foreach(var t in m.Towers) if(t.Index!=6 && t.Index!=12) { t.Owner=1;t.Units=16;t.Dispatches=2; }
                Frame();
                Click("pause");Tap(Button("gather"));Stay(Site(6),0,40);
                int count=Field<int>("selected");
                var waves=m.PreviewGroup(count,6,1);
                Shot("Joint");
                var summary=Field<BillboardText>("detailText").text;
                Check(summary.Contains($"攻{waves.Power}") && summary.Contains("守9") && summary.Contains($"{waves.Duration:F1}s"),"visible forecast "+summary);
                Stay(Site(6),.97f);Stay(Site(6),0);Lose();
                Check(waves.Routes>=3 && Plans()==1 && m.Orders==0,"multi batch "+waves.Routes);
                Click("next");Click("gather");Stay(Site(6),0,40);Lose();
                Check(Plans()==0 && !Field<bool>("gathering"),"tracking cancels batch");
                Click("gather");Tap(Site(6));Lose();
                Click("pause");
                Check(m.Orders==waves.Routes && m.Towers.Where(t=>t.Owner==1).All(t=>t.Units>=4),"two taps dispatch "+m.Orders);
                Load(23);Click("near");
                var near=board.InverseTransformPoint(Site(1));near.z=(near.z+4.3f)/1.52f-4.3f;
                Drag(Site(0)-board.forward*.045f,board.TransformPoint(near));Lose();
                Check(m.Orders==1 && m.Flights[0].To==1,"near control");
                Load(23);
                m.Towers[3].Owner=m.Towers[6].Owner=1;
                Frame();
                int overlap=5;
                Check(Active(overlap),"two vision sources");
                m.Towers[3].Owner=2;Frame();Check(Active(overlap),"one vision source");
                m.Towers[6].Owner=2;Frame();Check(!Active(overlap),"loss of last source");
                string hud=Field<BillboardText>("detailText").text;
                m.Towers[overlap].Units+=20;
                Call("OnTowerImpact",overlap,2,ImpactKind.Contact);
                Call("OnLightningStrike",board.InverseTransformPoint(Site(overlap)),2);
                Frame();
                Check(Field<BillboardText>("detailText").text==hud && m.ReadFront(overlap).Attack==0,"fog hides impact");
            }
            finally
            {
                cam.targetTexture=null;
                Object.DestroyImmediate(rt);Object.DestroyImmediate(img);
                Object.DestroyImmediate(game.gameObject);
            }
        }
    }
}
