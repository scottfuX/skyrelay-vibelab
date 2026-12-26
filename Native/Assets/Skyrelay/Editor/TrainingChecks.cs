using System;
using System.Reflection;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    static class TrainingChecks
    {
        static void Require(bool ok,string message)
        {
            if (!ok) throw new Exception("Training: " + message);
        }

        public static void Play(SkyrelayGame game, Transform board, Action<string> shot)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var type = typeof(SkyrelayGame);
            object Call(string name, params object[] args) => type.GetMethod(name,flags).Invoke(game,args);
            object Read(string name) => type.GetField(name,flags).GetValue(game);
            MatchModel Battle() => (MatchModel)Read("match");
            void Click(string name) => Call("ClickButton",name);
            void Advance(float dt)
            {
                Battle().Tick(dt);
                Call("RefreshVisuals",Mathf.Min(.4f,dt));
                Physics.SyncTransforms();
            }
            var key = "Skyrelay.Test." + Guid.NewGuid();
            try
            {
                Require((bool)Call("ShouldTrain",key),"new user");
                Call("SaveTraining",key);
                Require(!(bool)Call("ShouldTrain",key),"marked user");
            }
            finally { PlayerPrefs.DeleteKey(key); PlayerPrefs.Save(); }

            Call("LoadMission",11);
            var suspended = Battle();
            Require(suspended.Send(0,1,1),"campaign setup");
            Advance(.3f);
            Click("map");
            shot("Training-Menu.png");
            Click("next");
            Click("choiceA");
            Require((int)Read("lesson")==1,"replay");
            Click("next");
            Require((int)Read("lesson")==0 && Battle()==suspended && Battle().EnemyHand.Count==0 && Battle().Flights.Count==1,"skip");
            Click("map");
            Click("next");
            Click("choiceA");
            Advance(.1f);
            shot("Training-1.png");

            float time = 32;
            Vector3 Tower(int i)
            {
                var t=Battle().Towers[i];
                return board.TransformPoint(new Vector3(t.Position.x,t.Height+1.1f,t.Position.y));
            }
            void Pinch(Vector3 p,float strength)
            {
                time += .09f;
                Call("TestSetOpticalHandDirect",true,true,p,Quaternion.Euler(26,-34,-12),strength,time);
                Advance(0);
            }
            void Drag(Vector3 a,Vector3 b,string image=null)
            {
                Pinch(a,0);
                time += .32f;
                Pinch(a,0);
                Pinch(a,.95f);
                Pinch(a,.95f);
                Pinch(b,.95f);
                if(image!=null) shot(image);
                Pinch(b,.03f);
                Pinch(b,.03f);
                Call("TestSetOpticalHandDirect",true,false,b,Quaternion.identity,0f,time+.02f);
            }
            Drag(Tower(1),Tower(2));
            Require(Battle().State==MatchState.Ready,"neutral source started battle");
            Drag(Tower(0),Tower(1),"Training-Drag.png");
            Require(Battle().Orders==1 && Battle().Flights[0].Units==12,"pinch dispatch");
            Advance(5);
            Require(Battle().Towers[1].Owner==1,"first capture");
            shot("Training-Capture.png");
            Click("reset");
            Require(Battle().State==MatchState.Ready && Battle().Orders==0,"reset");

            for(int lesson=1;lesson<=2;lesson++)
            {
                Advance(.1f);
                if(lesson==2) shot("Training-2.png");
                int[] order = lesson==1 ? new[]{1,2,3,4} : new[]{2,1,3,4};
                foreach(int dest in order)
                {
                    for(int n=0;n<5 && Battle().Towers[dest].Owner!=1;n++)
                    {
                        int from=-1, power=-1;
                        foreach(var t in Battle().Towers)
                            if(Battle().Preview(t.Index,dest,out var p) && p.Power>power)
                            { from=t.Index; power=p.Power; }
                        Require(from>=0,"no ready source");
                        Drag(Tower(from),Tower(dest));
                        Advance(6);
                    }
                    Require(Battle().Towers[dest].Owner==1,"uncaptured site "+dest);
                    if(lesson==2 && dest==1) shot("Training-Production.png");
                }
                Require(Battle().State==MatchState.Won,"neutral conquest");
                Debug.Log($"Training {lesson} passed {Battle().Time:F2}s, orders {Battle().Orders}");
                Click("continue");
            }

            Require(Battle()==suspended && (int)Read("lesson")==0, "second lesson should return");
            Click("map");
            Click("next");
            Click("choiceB");
            Advance(.2f);
            var m=Battle();
            Require(m.PlayerHand.Count==3 && m.EnemyHand.Count==3,"fixed hands");
            shot("Training-3.png");
            Vector3 FirstCard()=>Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t=>t.Kind==InteractiveKind.Card && t.Index==0).transform.position;
            Drag(FirstCard(),Tower(3));
            Require(m.PlayerHand.Count==3 && m.State==MatchState.Ready,"invalid card consumed");
            Drag(FirstCard(),Tower(0));
            Require(m.Towers[0].Units==34+SkyrelayBalance.Current.ConscriptUnits,"recruit");
            Advance(.5f);
            shot("Training-Recruit.png");
            Advance(3);
            Drag(FirstCard(),Tower(3));
            Require(m.PlayerHand.Count==1 && m.Towers[3].Units<26,"strike");
            Advance(.3f);
            shot("Training-Fire.png");
            Advance(3);
            Drag(FirstCard(),board.position);
            Require(m.IsForcedMarchActive(1) && m.PlayerHand.Count==0,"march");
            void FinishCards(int lessonIndex)
            {
                var current=Battle();
                for(int n=0;n<24 && current.State==MatchState.Playing;n++)
                {
                    int to=current.Towers.FindLastIndex(t=>t.Owner>1);
                    if(to>=0)
                    {
                        int from=-1, power=0;
                        foreach(var t in current.Towers)
                            if(t.Owner==1 && current.Preview(t.Index,to,out var p) && p.Power>power)
                            { from=t.Index; power=p.Power; }
                        if(from>=0) Drag(Tower(from),Tower(to));
                    }
                    Advance(3);
                    if(n==0 && lessonIndex==3) shot("Training-March.png");
                }
                Require(current.State==MatchState.Won,"card conquest "+current.State+" "+current.Orders);
                Debug.Log($"Training {lessonIndex} passed {current.Time:F2}s, orders {current.Orders}");
            }
            FinishCards(3);
            Advance(.4f);
            shot("Training-Won.png");
            Click("continue");
            Advance(.1f);
            Require((int)Read("lesson")==4 && Battle().PlayerHand.Count==3, "second card practice");
            shot("Training-4.png");
            Drag(FirstCard(),Tower(3));
            Require(Battle().Towers[3].FrozenUntil>Battle().Time,"freeze");
            Advance(.25f);
            Drag(FirstCard(),Tower(0));
            Require(Battle().Towers[0].IronWallUntil>Battle().Time,"iron wall");
            Advance(.25f);
            Drag(FirstCard(),board.position);
            Require(Battle().IsThunderstormActive(1),"storm");
            Advance(.4f);
            shot("Training-Storm.png");
            var weather=(BillboardText)Read("weather");
            Require(weather.text.Contains("我雷暴6s") && Label(0).Contains("铁壁8s") && Label(3).Contains("冰封6s"),"timers");
            FinishCards(4);
            Click("continue");
            Require(Battle()==suspended && Battle().Time<.31f && (int)Read("lesson")==0,"return");
            Require(new MatchModel(4).Towers[1].Kind==TowerKind.Guard && new MatchModel(2).Towers[3].Units==6,"atlas mutated");
            CheckTiming();
            Click("map");
            Click("next");
            Click("choiceB");
            Require(Battle().CastCard(1,0,0),"loss case");
            Advance(180);
            Require(Battle().State==MatchState.Lost,"unopposed enemy should win");
            Click("continue");
            Require(Battle().State==MatchState.Ready && Battle().PlayerHand.Count==3,"loss retry");
            Click("next");
            CheckContributions();
            string Detail() => ((BillboardText)Read("detailText")).text;
            string Label(int i) => board.Find("Towers/Tower "+i+"/Units/Signal").GetComponent<BillboardText>().text;
            Call("BeginTraining",2);
            Advance(.1f);
            Drag(Tower(0),Tower(1));
            Advance(6);
            Drag(Tower(0),Tower(2));
            Advance(6);
            Require(Battle().Towers[2].Owner==1 && Battle().Towers[1].Owner==1,"workshop first");
            shot("Quick-Growth.png");
            Require(Detail().Contains("普通") && Detail().Contains("晶塔"),"same-condition comparison");
            Require(Battle().Preview(1,3,out var plan) && plan.Attack.Bonus>0 && plan.Attack.Block==3,"workshop preview");
            int sieges=0;
            AttackResult report=default;
            Battle().SiegeResolved += (site,hit) => { if (site==3) { sieges++; report=hit; } };
            Drag(Tower(1),Tower(3),"Workshop-Preview.png");
            for(int i=0;i<70 && sieges==0;i++) Advance(.1f);
            Require(sieges==1 && report.Power==plan.Power && report.Units==plan.Arriving &&
                Label(3).Contains($"工坊+{report.Bonus}") && Label(3).Contains($"盾挡{report.Block}") &&
                Detail().Contains($"攻{report.Power}"),"settlement receipt "+Detail()+" "+Label(3));
            Debug.Log($"Workshop evidenced: {report.Units} +{report.Bonus} -{report.Block} = {report.Power}, after {Battle().Towers[3].Units}");
            Advance(.35f);
            shot("Workshop-Result.png");
            Click("next");
            Call("LoadMission",22);
            Advance(.1f);
            Require(Battle().Preview(0,3,out var live),"22 route");
            Drag(Tower(0),Tower(3),"Live-Preview.png");
            Require(Battle().Orders==1,"22 order");
            Advance(live.Duration+MatchModel.NeutralSeconds+.35f);
            Require(Label(3).Contains($"工坊+{live.Attack.Bonus}") && Battle().Towers[3].Owner==1,"22 settlement "+Label(3));
            Debug.Log($"M22 live factory: sent {live.Sent} +{live.Attack.Bonus} = {live.Power}, after {Battle().Towers[3].Units}");
            shot("Live-Result.png");
            Call("LoadMission",8);
            Battle().TestSetHands(new[]{CardKind.Conscript,CardKind.Skyfire,CardKind.IronWall},
                new[]{CardKind.FrostSeal,CardKind.Thunderstorm,CardKind.ForcedMarch});
            Advance(.2f);
            Drag(FirstCard(),Tower(1));
            Require(Battle().PlayerHand.Count==3 && Detail().Contains("未消耗"),"live invalid");
            int before=Battle().Towers[0].Units;
            Drag(FirstCard(),Tower(0),"Live-Recruit-Preview.png");
            Advance(.4f);
            int gain=Battle().Towers[0].Units-before;
            Require(gain==8 && Label(0).Contains("征兵+8") && Detail().Contains("征兵+8"),"live gain "+Detail());
            shot("Live-Recruit-Result.png");
            Debug.Log($"M8 live conscript: {before}+{gain}={Battle().Towers[0].Units}, cards {Battle().PlayerHand.Count}");
            Drag(FirstCard(),Tower(1),"Live-Fire-Preview.png");
            Advance(.32f);
            shot("Live-Fire-Result.png");
            Require(Detail().Contains("在途无损"),"empty splash");
            Click("reset");
            Advance(.1f);
            Require(!Label(0).Contains("征兵") && !Detail().Contains("天火"),"reset receipts");
            foreach (int level in new[] {0,11,22})
            {
                Call("LoadMission",level);
                Advance(.1f);
                foreach(var t in Battle().Towers)
                {
                    var expected=t.Kind switch
                    {
                        TowerKind.Beacon=>"快产", TowerKind.Guard=>"抵挡",
                        TowerKind.Factory=>"加攻", _=>"产兵"
                    };
                    if (!Battle().VisibleTo(1,t.Index)) continue;
                    var node=board.Find("Towers/Tower "+t.Index).GetComponent<InteractiveTarget>();
                    type.GetField("desktopHover",flags).SetValue(game,node);
                    Advance(0);
                    var tip=t.Kind switch
                    {
                        TowerKind.Beacon=>"x1.8", TowerKind.Guard=>"挡3攻",
                        TowerKind.Factory=>"4人+1攻", _=>t.Owner==0 ? "占领才产兵" : "人/秒"
                    };
                    Require(Label(t.Index).Contains(expected) || Battle().SiteAt(t.Index)>0,"role "+level+"/"+t.Index);
                    Require(Detail().Contains(tip) || Battle().SiteAt(t.Index)>0 && Detail().Contains("得"),"inspect "+level+"/"+t.Index+" "+Detail());
                    if(level==11 && t.Index==1) shot("Inspect-Factory.png");
                    if(level==0 && t.Port) shot("Inspect-Port.png");
                }
            }
            Debug.Log("Training checks passed: skip, campaign resume, preference, defeat/retry and expiry ETA");
        }

        public static void Tabletop(SkyrelayGame game, Camera camera, Transform board, Action<string> shot)
        {
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
            var type = game.GetType();
            object Call(string method, params object[] args) => type.GetMethod(method,flags).Invoke(game,args);
            object Read(string field) => type.GetField(field, flags).GetValue(game);
            MatchModel Model() => (MatchModel)Read("match");
            void Click(string action) => Call("ClickButton", action);
            void Frame(float dt = 0) => Call("RefreshVisuals", dt);
            void Pose(Vector3 at, float yaw, bool valid = true) =>
                Call("TestStepXrAlignment", .03f, valid, at, yaw, 0f);
            var head = new Vector3(.4f, 1.18f, -.18f);
            const float heading = 27;
            var rotation = Quaternion.Euler(0, heading, 0);
            camera.fieldOfView = 78;
            void Front() => camera.transform.SetPositionAndRotation(head, rotation * Quaternion.Euler(39, 0, 0));
            Front();
            Call("TestResetXrAlignmentState");
            for (int i=0; i<90; i++) Pose(Vector3.one, 0, false);
            for (int i=0; i<35; i++) Pose(head, i * 4);
            Require(!board.gameObject.activeSelf, "premature placement");
            for (int i=0; i<10; i++) Pose(head, heading);
            var anchor = board.position;
            Require(board.gameObject.activeSelf && Vector3.Distance(anchor, head + rotation * new Vector3(0,-.38f,.505f)) < .0001f, "placement");
            var tray = (Transform)Read("playerCardsRoot");
            var rivals = (Transform)Read("enemyCardsRoot");
            int compared = 0;
            float maxDistance = 0, maxAngle = 0, reach = 0;
            void Turn(string name = null)
            {
                Front();
                Frame();
                if (name != null) shot(name + ".png");
                var nodes = board.GetComponentsInChildren<Transform>();
                var saved = Array.ConvertAll(nodes, t => new Pose(t.position, t.rotation));
                camera.transform.SetPositionAndRotation(head + rotation * new Vector3(.05f, -.17f, .07f),
                    Quaternion.Euler(27, heading + 28, 9));
                for (int i=0; i<40; i++) Pose(camera.transform.position, heading + 28);
                Frame();
                if (name != null) shot(name + "-Turn.png");
                for (int i=0; i<nodes.Length; i++)
                {
                    var t = nodes[i];
                    maxDistance = Mathf.Max(maxDistance, Vector3.Distance(t.position,saved[i].position));
                    Vector3 delta = (Quaternion.Inverse(saved[i].rotation) * t.rotation).eulerAngles;
                    maxAngle = Mathf.Max(maxAngle, Mathf.Abs(Mathf.DeltaAngle(delta.x,0)),
                        Mathf.Abs(Mathf.DeltaAngle(delta.y,0)), Mathf.Abs(Mathf.DeltaAngle(delta.z,0)));
                    compared++;
                }
                Require(maxDistance < .0001f && maxAngle < .01f, $"head drift {maxDistance} {maxAngle}");
                Front();
            }
            foreach (int level in new[] {0, 8, 7, 1, 9, 2, 3, 4, 5, 6, 22, 8})
            {
                Call("LoadMission",level);
                Frame();
                bool cards = level >= 8;
                Require(!tray.gameObject.activeInHierarchy && !rivals.gameObject.activeInHierarchy && Model().CardsEnabled==cards, "tray " + level);
                int count = 0;
                foreach (var target in board.GetComponentsInChildren<InteractiveTarget>())
                    if (target.Kind == InteractiveKind.Card) count++;
                Require(count == 0, "hidden card collider");
                if (!cards) Require(!Model().CastCard(1,0,0) && !Model().CastCard(2,0,0), "early cast");
                if (level == 0)
                {
                    Turn("Opening");
                    Require(Model().Send(0,5,1),"flight");
                    Model().Tick(.4f);
                    Turn();
                }
                if (cards) Turn(level == 22 ? "Summit" : null);
                Click("pause"); Frame(); Click("pause");
                Require(board.position == anchor, "level or pause drift");
            }
            string key = "Skyrelay.Test." + Guid.NewGuid();
            const string skinKey = "Skyrelay.HandSkin.v1";
            int previous = PlayerPrefs.GetInt(skinKey,-1);
            try
            {
                foreach (string action in new[] {"choiceA","choiceB"})
                {
                    PlayerPrefs.DeleteKey(key);
                    var destination = Model();
                    Call("OfferCards",key);
                    Turn("Unlock");
                    Click(action);
                    if (action=="choiceA")
                    {
                        Require((int)Read("lesson")==3,"level 8 practice");
                        shot("Lesson.png");
                        Click("next");
                    }
                    Require(Model()==destination && !(bool)Read("menuOpen"),"return to 8");
                    Click("reset");
                    Call("OfferCards",key);
                    Require(!(bool)Read("menuOpen") && Model().PlayerHand.Count==0,"repeat offer");
                }
                Click("map");
                Turn("Chart");
                foreach (var target in board.GetComponentsInChildren<InteractiveTarget>())
                {
                    var p = Quaternion.Inverse(rotation) * (target.transform.position-head);
                    p.x = Mathf.Abs(p.x);
                    reach = Mathf.Max(reach, Vector3.Distance(p, new Vector3(.16f,-.17f,0)));
                }
                Require(reach<.68f, "menu reach");
                Click("skin");
                Call("SetSkin",0,false);
                for(int i=0;i<4;i++)
                {
                    Turn("Skin"+i);
                    Click("next");
                    int saved = PlayerPrefs.GetInt(skinKey, -1);
                    Require(saved==(i+1)%4 && (int)Read("skin")==saved, "skin preference");
                    Call("SetSkin",saved,false);
                    foreach(bool right in new[] {false,true})
                    {
                        var hand = Read(right ? "rightHand" : "leftHand");
                        var rig = hand.GetType().GetField("Rig").GetValue(hand);
                        var visible = rig.GetType().GetProperty("Visible");
                        var tip = rig.GetType().GetProperty("IndexTipWorld");
                        var point = anchor + Vector3.up * .15f;
                        float now = 100 + i;
                        Call("TestSetOpticalHandDirect",right,true,point,rotation,.05f,now);
                        Require((bool)visible.GetValue(rig) && Vector3.Distance((Vector3)tip.GetValue(rig),point)<.035f, "skin fingertip");
                        Call("TestSetOpticalHandDirect",right,false,point,rotation,0f,now+.02f);
                        Require(!(bool)visible.GetValue(rig),"lost hand");
                        Call("TestSetOpticalHandDirect",right,false,point,rotation,0f,now+.17f);
                    }
                }
                Click("map");
                board.position += Vector3.right * .21f;
                board.localScale *= 1.3f;
                Click("align");
                var standing = new Vector3(.1f,1.65f,.2f);
                for (int i=0;i<10;i++) Pose(standing,-36);
                Require(Vector3.Distance(board.position,standing+Quaternion.Euler(0,-36,0)*new Vector3(0,-.38f,.505f))<.0001f &&
                    Mathf.Abs(board.localScale.x-.051f)<.0001f,"manual recenter");
                Click("map");
                Call("TestEnableGiantTabletop",head,heading);
                Call("LoadMission",1);
                var fx = Read("effects");
                float FireTime() => (float)fx.GetType().GetField("victoryStart",flags).GetValue(fx);
                Require(Model().Send(0,1,1),"win order");
                Model().Tick(8);
                Frame(1.10f);
                float start = FireTime();
                Require(Model().State==MatchState.Won && float.IsFinite(start),"fireworks");
                Turn("Victory");
                Frame(2);
                Require(start==FireTime(),"replayed fireworks");
                Click("reset");
                Require(float.IsNegativeInfinity(FireTime()),"fireworks not cleared");
                Model().State = MatchState.Lost;
                Frame(.4f);
                Require(float.IsNegativeInfinity(FireTime()),"loss fireworks");
                Turn();
            }
            finally
            {
                if(previous<0) PlayerPrefs.DeleteKey(skinKey); else PlayerPrefs.SetInt(skinKey,previous);
                PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
                Call("TestClearTimeOverride");
            }
            Debug.Log($"Tabletop PASS: {compared} transforms, max drift {maxDistance*1000:F4}mm {maxAngle:F4}deg, menu reach {reach:F3}m, pitch {Mathf.Atan2(.38f,.505f)*Mathf.Rad2Deg:F2}deg, seated/standing center {1.18f-.38f:F2}/{1.65f-.38f:F2}m, recenter, unlock, skins, tracking loss, fireworks.");
        }

        static void CheckContributions()
        {
            var m = new MatchModel(4);
            var a=m.Towers[0];
            var b=m.Towers[1];
            var other=m.Towers[2];
            a.Kind=other.Kind=TowerKind.Factory;
            other.Owner=1;
            a.Units=7;
            other.Units=17;
            b.Units=4;
            var plan=m.PreviewGroup(5,1,1);
            Require(plan.Sent==11 && plan.Attack.Bonus==2 && plan.Attack.Block==6 && plan.Power==7,"per-wave floor");
            b.Units=0;
            Require(m.Preview(0,1,out var zero) && zero.Power==3 && zero.Attack.Block==0,"empty guard");
            b.Units=4;
            a.Units=2;
            Require(m.Preview(0,1,out var tiny) && tiny.Power==0 && tiny.Attack.Block==1,"overblock");
            a.Units=7;
            b.IronWallUntil=1;
            Require(m.PreviewGroup(5,1,1,atSettlement:true).Attack.Wall==0,"expiry before settlement");
            b.IronWallUntil=20;
            var wall=m.PreviewGroup(5,1,1);
            Require(wall.Power==4 && wall.Attack.Wall==3,"bankers rounding");
            int events=0;
            m.SiegeResolved+=(i,hit)=>{
                Require(i==1 && hit.Units==11 && hit.Power==4 && hit.Wall==3 && hit.Block==6,"merged settlement");
                events++;
            };
            Require(m.SendGroup(5,1,1)==2,"launch two");
            m.Tick(wall.Duration + MatchModel.NeutralSeconds+.2f);
            Require(events==1 && b.Owner==0 && b.Units==0,"tie and single receipt");

            m=new MatchModel(2);
            a=m.Towers[0];
            b=m.Towers[1];
            a.Kind=TowerKind.Factory;
            b.Kind=TowerKind.Guard;
            b.Units=b.MaxUnits;
            int aid=0,produced=0;
            m.Reinforced+=(i,n)=>aid+=n;
            m.Produced+=(i,n)=>{if(i==1) produced+=n;};
            Require(m.Preview(0,1,out var supply) && supply.Power==supply.Sent && supply.Attack.Bonus==0 &&
                supply.Attack.Block==0 && m.Send(0,1,1),"reinforcement modifiers");
            m.Tick(supply.Duration+.2f);
            Require(aid==supply.Sent && produced==0 && b.Units==b.MaxUnits+aid,"no cap or double credit");
            m.TestSetHands(new[]{CardKind.Conscript},null,99);
            int before=b.Units;
            int gain=m.RecruitGain(b);
            Require(m.CastCard(1,0,1) && b.Units==before+gain && b.Units==b.MaxUnits+m.Rules.ConscriptOverflowCap,"overcap recruit");
            m.TestSetHands(new[]{CardKind.Conscript},null,99);
            Require(!m.CastCard(1,0,1) && m.PlayerHand.Count==1,"full recruits should keep card");

            m=new MatchModel(2);
            a=m.Towers[0];
            b=m.Towers[1];
            b.Units=a.Units=3;
            b.Kind=TowerKind.Beacon;
            m.State=MatchState.Playing;
            m.Tick(4);
            Require(a.Units==5 && b.Units==7 && Mathf.Abs(m.Production(b)/m.Production(a)-1.8f)<.001f,"production comparison");
            Debug.Log($"Same rank 4s: regular +{a.Units-3}, beacon +{b.Units-3}");

            m=new MatchModel(2);
            m.TestSetHands(new[]{CardKind.Skyfire,CardKind.Thunderstorm},null,99);
            var target=m.Towers[3];
            target.Units=7;
            Require(m.Send(3,0,2),"enemy launch");
            int splash=m.FireSplash(target,1);
            CardCastEvent cast=default;
            m.CardCast+=e=>cast=e;
            Require(splash==3 && m.Flights.Count==1 && m.FireLoss(target)==4 && m.CastCard(1,0,3)
                && cast.PrimaryValue==4 && cast.FlightLoss==3 && target.Units==0 && m.Flights.Count==0,"capped fire losses");
            int hitCount=0;
            m.StormDamage+=(side,loss)=>hitCount+=loss;
            Require(m.CastCard(1,0),"storm");
            m.Tick(1.4f);
            Require(hitCount==0,"ambient bolt");
            target.Units=10;
            Require(m.Send(3,0,2),"storm launch");
            m.Tick(1.2f);
            Require(hitCount==1 && m.Flights[0].Units==4,"one real lightning casualty");
            Debug.Log("Contributions PASS: per-wave floors, cap, empty guard, wall rounding/expiry, tie, aid, growth, splash, ambient and actual lightning");
        }

        static void CheckTiming()
        {
            foreach(int scenario in new[]{0,1,2})
            {
                var m = new MatchModel(1);
                m.TestSetHands(new[]{CardKind.ForcedMarch},new[]{CardKind.Thunderstorm},99);
                Require(m.CastCard(1,0),"speed");
                m.Tick(5.4f);
                if(scenario != 0) Require(m.CastCard(2,0),"storm");
                if(scenario == 2) m.Tick(SkyrelayBalance.Current.ThunderstormDuration - .6f);
                Require(m.Preview(0,1,out var p) && m.Send(0,1,1),"speed preview");
                float start=m.Time;
                while(m.Time-start<7 && !m.Flights[0].Arrived) m.Tick(.01f);
                Require(!m.IsForcedMarchActive(1) && (scenario != 2 || !m.IsThunderstormActive(2)), "speed effect expiry");
                Require(Mathf.Abs(m.Time-start-p.Duration)<.05f, $"expiration ETA {p.Duration} vs {m.Time-start}");
            }
        }
    }
}
