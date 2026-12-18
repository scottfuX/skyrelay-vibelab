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
            Require((int)Read("lesson")==1,"replay");
            Click("next");
            Require((int)Read("lesson")==0 && Battle()==suspended && Battle().EnemyHand.Count==3 && Battle().Flights.Count==1,"skip");
            Click("map");
            Click("next");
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
            for(int n=0;n<18 && m.State==MatchState.Playing;n++)
            {
                int to=m.Towers.FindLastIndex(t=>t.Owner>1);
                if(to>=0)
                {
                    int from=-1, power=0;
                    foreach(var t in m.Towers)
                        if(t.Owner==1 && m.Preview(t.Index,to,out var p) && p.Power>power)
                        { from=t.Index; power=p.Power; }
                    if(from>=0) Drag(Tower(from),Tower(to));
                }
                Advance(3);
                if(n==0) shot("Training-March.png");
            }
            Require(m.State==MatchState.Won,"card conquest "+m.State+" "+m.Orders);
            Debug.Log($"Training 3 passed {m.Time:F2}s, orders {m.Orders}");
            Advance(.4f);
            shot("Training-Won.png");
            Click("continue");
            Require(Battle()==suspended && Battle().Time<.31f && (int)Read("lesson")==0,"return");
            Require(new MatchModel(4).Towers[1].Kind==TowerKind.Guard && new MatchModel(2).Towers[3].Units==6,"atlas mutated");
            CheckTiming();
            Click("map");
            Click("next");
            Click("difficulty");
            Click("difficulty");
            Require(Battle().CastCard(1,0,0),"loss case");
            Advance(180);
            Require(Battle().State==MatchState.Lost,"unopposed enemy should win");
            Click("continue");
            Require(Battle().State==MatchState.Ready && Battle().PlayerHand.Count==3,"loss retry");
            Click("next");
            Debug.Log("Training checks passed: skip, campaign resume, preference, defeat/retry and expiry ETA");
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
