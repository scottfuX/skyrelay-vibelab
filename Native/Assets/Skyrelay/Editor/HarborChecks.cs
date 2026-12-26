using System;
using System.Linq;
using System.Reflection;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    public static class HarborChecks
    {
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static void Check(bool ok,string error)
        {
            if (!ok) throw new InvalidOperationException(error);
        }

        public static void Run()
        {
            if (!Camera.main) new GameObject("Camera").AddComponent<Camera>().tag="MainCamera";
            var game=new GameObject("Harbor checks").AddComponent<SkyrelayGame>();
            object Call(string name,params object[] args) => typeof(SkyrelayGame).GetMethod(name,Flags).Invoke(game,args);
            T Read<T>(string key) => (T)typeof(SkyrelayGame).GetField(key,Flags).GetValue(game);
            bool Slow() => (bool)typeof(SkyrelayGame).GetProperty("SlowOrder",Flags).GetValue(game);
            void Button(string action) => Call("ClickButton",action);
            MatchModel Load(int index)
            {
                Call("LoadMission",index);
                Call("RefreshVisuals",0f);
                return Read<MatchModel>("match");
            }
            Call("Start");
            Call("SetSkin",3,false);
            Call("TestEnableGiantTabletop",new Vector3(0,1.56f,0),0f);
            Transform board=Read<Transform>("boardRoot");
            object hand=Read<object>("rightHand");
            int Magnet()=> (int)hand.GetType().GetField("Magnet").GetValue(hand);
            Vector3 Tower(int i)
            {
                var t=Read<MatchModel>("match").Towers[i];
                return board.TransformPoint(new Vector3(t.Position.x,t.Height+.95f,t.Position.y));
            }
            float now=1, dt=1f/90;
            void Touch(Vector3 point,float pinch,bool tracked=true)
            {
                now+=dt;
                Call("TestSetOpticalHandDirect",true,tracked,point,Quaternion.identity,pinch,now);
            }
            void Stay(Vector3 point,float strength,int frames)
            {
                for(int n=0;n<frames;n++) Touch(point,strength);
            }
            try
            {
                foreach(int fps in new[]{72,90,120})
                {
                    dt=1f/fps;
                    var m=Load(20);
                    Stay(Tower(0),0,40);
                    for(int i=0;i<120;i++) Touch(Tower(0),i%3==0?.91f:.78f);
                    Check(!Slow() && Read<int>("selected")==0,"noise triggered");
                    int down=0,up=0;
                    while(!Slow() && down++<14) Touch(Tower(0),.94f);
                    Check(Slow() && Read<int>("selected")==1,"source lock");
                    Stay(Tower(4),.94f,2);
                    foreach(int other in new[]{5,7})
                    {
                        Vector3 edge=(Tower(4)+Tower(other))*.5f;
                        for(int i=0;i<60;i++)
                        {
                            Touch(edge+board.right*board.lossyScale.x*(i%2==0?.055f:-.055f),.93f);
                            Check(Magnet()==4 && Read<int>("selected")==1,$"jitter {Magnet()} frame {i}");
                        }
                    }
                    Touch(Tower(7),.97f);
                    Check(Magnet()==7,"switch");
                    Touch(Tower(5),.96f);
                    Touch(Tower(5),.1f);
                    Touch(Tower(5),.96f);
                    Check(m.Orders==0,"one weak sample");
                    while(Slow() && up++<10) Touch(Tower(5),.1f);
                    Check(up<=4 && m.Orders==1 && m.Flights.Single().To==5,"release");
                    Debug.Log($"PASS {fps} Hz press {down} frames release {up} frames / 120 spikes, 120 boundary samples, no flip");
                    Stay(Tower(2),0,22);
                    Stay(Tower(2),.98f,14);
                    Check(Slow(),"second hold");
                    Call("AdvanceBattle",1f);
                    Check(Math.Abs(m.Time-.25f)<.001f,"quarter clock");
                    Touch(Tower(1),.98f,false);
                    Check(!Slow() && Read<int>("selected")==0,"lost");
                    Stay(Tower(1),.99f,40);
                    Stay(Tower(1),0,15);
                    Call("AdvanceBattle",1f);
                    Check(m.Orders==1 && Math.Abs(m.Time-1.25f)<.001f,"phantom on return");
                }
                var match=Load(20);
                match.TestSetHands(new[]{CardKind.Conscript,CardKind.ForcedMarch,CardKind.FrostSeal},null);
                Call("RefreshVisuals",0f);
                Vector3 Card(int index) => Read<Transform>("playerCardsRoot").GetComponentsInChildren<InteractiveTarget>()
                    .Single(t=>t.Index==index).transform.position;
                void Drag(Vector3 source,Vector3 dest)
                {
                    Stay(source,0,28);
                    Stay(source,.97f,15);
                    Stay(dest,.97f,4);
                    Stay(dest,0,6);
                    Call("RefreshVisuals",.02f);
                }
                var card=Card(0);
                Stay(card,0,45);
                Stay(card,.98f,16);
                Check(Slow(),"card hold");
                Button("map");
                Check(!Slow() && match.PlayerHand.Count==3,"card menu cancel");
                Button("map");
                Stay(card,0,12);
                Button("pause");
                Drag(Card(1),board.TransformPoint(new Vector3(0,6,9)));
                Drag(Card(0),Tower(0));
                Drag(Card(0),Tower(0));
                Drag(Tower(0),Tower(1));
                Drag(Tower(0),Tower(5));
                Drag(Card(1),Tower(1));
                Button("next");
                Call("AdvanceBattle",5f);
                Check(match.Orders==0 && match.Time==0 && match.PlayerHand.Count==3,"spent before resume");
                Button("pause");
                Check(match.Orders==1 && match.PlayerHand.Count==2 && match.Flights.Single().Units==14 &&
                    match.Flights.Single().To==1 && !match.IsForcedMarchActive(1),"queue order/undo");
                Button("pause");
                Drag(Tower(2),Tower(1));
                Drag(Card(1),Tower(4));
                match.Towers[2].Units=1;
                match.PlayerHand.Remove(CardKind.ForcedMarch);
                match.PlayerHand.Remove(CardKind.FrostSeal);
                Button("pause");
                Check(match.Orders==1 && match.Towers[4].FrozenUntil==0,"stale order");
                Button("pause");
                Drag(Tower(0),Tower(1));
                Button("reset");
                Button("pause"); Button("pause");
                Check(Read<MatchModel>("match").Orders==0,"queue leaked");
                Debug.Log("PASS quarter speed, card hold, loss, map, duplicate orders, undo, resume, stale resources, reset");
                foreach(int n in Enumerable.Range(0,MatchModel.MissionCount))
                {
                    var m=new MatchModel(n);
                    Check(m.CardsEnabled==(n>=8) && (n==20 || m.Rules==SkyrelayBalance.Current),"scope");
                }
                var control=Load(8);
                control.Send(0,1,1);
                Stay(Tower(0),0,40);
                Stay(Tower(0),.96f,16);
                Check(Slow(),"campaign hold failed");
                Button("pause");
                Call("AdvanceBattle",1f);
                Check(control.Time==0,"classic pause");
                CheckWave();
                Debug.Log("PASS scope, control, classic pause and counterplay");
            }
            finally { Object.DestroyImmediate(game.gameObject); }
        }

        static void CheckWave()
        {
            var m=new MatchModel(20);
            m.TestSetHands(new[]{CardKind.FrostSeal,CardKind.ForcedMarch,CardKind.Thunderstorm},null);
            Check(m.Send(0,1,1),"open");
            m.Tick(6.2f);
            int source=m.Towers.First(t=>(m.WarningSources & 1<<t.Index)!=0).Index;
            Check(m.WarningTarget>=0 && m.LaunchAt-m.Time>3 && m.CastCard(1,0,source),"warning");
            int units=m.Towers[source].Units;
            m.Tick(3.6f);
            Check(!m.Flights.Any(f=>f.From==source) && m.Towers[source].Units==units,"frozen launch");
            var before=m.PreviewGroup(1,1,1);
            m.CastCard(1,0);
            var after=m.PreviewGroup(1,1,1);
            Check(before.Duration>0 && Mathf.Abs(before.Duration-2*after.Duration)<.01f,"haste");
            var wall=new MatchModel(20);
            wall.TestSetHands(new[]{CardKind.IronWall,CardKind.Thunderstorm},null);
            wall.Send(5,0,2);
            wall.CastCard(1,0,0);
            wall.CastCard(1,0);
            var wave=wall.Flights.Single();
            wall.Tick(1);
            Check(wave.Progress*wave.Duration<.55f,"storm speed");
            wall.Tick(2.5f);
            Check(wave.Units<7,"storm damage");
            var attack=wall.PreviewGroup(1<<5,0,2);
            Check(attack.Attack.Wall>0,"wall block");
            Debug.Log($"PASS frost source {source}, march {before.Duration:F2}/{after.Duration:F2}, storm survivors {wave.Units}, wall blocks {attack.Attack.Wall}");
        }
    }
}
