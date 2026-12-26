using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    // All orders, production, flight contacts and results go through the shipping model.
    public static class BalanceTrials
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly MethodInfo Think = typeof(MatchModel).GetMethod("Think", Private);
        static readonly FieldInfo NextAI = typeof(MatchModel).GetField("aiTime", Private);

        // Separate stress fixtures keep the original comparison matrix and seeds stable.
        public static void Stress()
        {
            using var log = File.CreateText(Environment.GetEnvironmentVariable("SIM_OUTPUT") ?? "/tmp/stress.csv");
            log.WriteLine("case,seed,side,map,variant,result,seconds,margin,cast,enemyCast");
            for (int seed=8513; seed<8537; seed++)
                foreach (int side in new[]{1,2})
                {
                    foreach (var card in CardCatalog.All.Where(k=>k<=CardKind.Thunderstorm))
                        foreach (string timing in new[]{"none","early","fit"})
                            Card(log, seed, side, card, timing, true);
                    foreach (int first in new[]{1,3,5})
                        foreach (int second in new[]{1,3,5})
                            if(first!=second)
                            {
                                Order(log,seed,side,first,second,5);
                                Order(log,seed,side,first,second,1);
                            }
                    foreach (string timing in new[]{"none","early","fit"})
                        Card(log,seed,side,CardKind.IronWall,timing,true,true);
                }
            // Explicitly play to objective 15 rather than treating it as conquest.
            int wins=0, attempts=0;
            for (int i=0;i<CardCatalog.All.Length;i++)
                for(int j=0;j<i;j++)
                    for(int k=0;k<j;k++)
                    {
                        attempts++;
                        var m=new MatchModel(15);
                        m.TestSetHands(null,new[]{CardCatalog.All[i],CardCatalog.All[j],CardCatalog.All[k]});
                        for(int n=0;n<15 && m.State is MatchState.Ready or MatchState.Playing;n++)
                        {
                            m.Send(0,2,1);
                            m.Tick(3);
                        }
                        if(m.State==MatchState.Won) wins++;
                        Debug.Log($"Convoy {i}{j}{k} {m.State} at {m.Time:F2} supplied {m.Goal.Delivered}");
                    }
            Debug.Log($"Convoy wins {wins}/{attempts}");
            Require(wins==attempts);
        }

        public static void Run()
        {
            int start = int.Parse(Environment.GetEnvironmentVariable("SIM_SEED") ?? "101");
            string path = Environment.GetEnvironmentVariable("SIM_OUTPUT") ?? "/tmp/skyrelay.csv";
            SkyrelayBalance.ResetDefaults();
            SkyrelayBalance.ApplyJsonOverride(Environment.GetEnvironmentVariable("SIM_CONFIG"));
            File.WriteAllText(path + ".json", JsonUtility.ToJson(SkyrelayBalance.Current,true));
            using var log = File.CreateText(path);
            log.WriteLine("case,seed,side,map,variant,result,seconds,margin,cast,enemyCast");
            Probe(path);
            int count = int.Parse(Environment.GetEnvironmentVariable("SIM_COUNT") ?? "8");
            for (int seed=start; seed<start+Math.Max(24,count); seed++)
            {
                foreach (int side in new[]{1,2})
                {
                    if (seed >= start+24) break;
                    foreach (var card in CardCatalog.All.Where(k=>k<=CardKind.Thunderstorm))
                        foreach (string timing in new[]{"none","early","fit"})
                            Card(log, seed, side, card, timing);
                    foreach(var kind in (TowerKind[])Enum.GetValues(typeof(TowerKind)))
                        Defence(log,seed,side,kind);
                    foreach (int first in new[]{1,3,5})
                        foreach (int second in new[]{1,3,5})
                            if(first!=second) Order(log,seed,side,first,second);
                }
                if (seed >= start+count) continue;
                for (int map=0; map<MatchModel.MissionCount; map++)
                    foreach(string policy in new[]{"none","react","rush"}) Campaign(log,seed,map,policy);
            }
            Debug.Log("Balance trials passed " + path);
        }

        // A fixed lane, mirror sides. Time real contacts, growth and the last
        // successful relief order (0.1 s sweep), independently of campaign AI.
        static void Probe(string path)
        {
            using var log = File.CreateText(path + ".tempo");
            log.WriteLine("defender,interval,eta,contact,siege,capture,preGrowth,siegeGrowth,lastAid,lastWall");
            foreach (int side in new[]{1,2})
            {
                MatchModel Setup()
                {
                    var m = Arena(2);
                    m.Towers[0].Owner = 3-side;
                    m.Towers[0].Units = 40;
                    m.Towers[1].Owner = m.Towers[3].Owner = side;
                    m.Towers[1].Units = 36;
                    m.Towers[3].Units = 8;
                    return m;
                }
                var m = Setup();
                m.Tick(.01f);
                while (m.Towers[3].Units == 8 && m.Time < 10) m.Tick(.01f);
                float interval = m.Time;
                m = Setup();
                float contact = 0, capture = 0;
                int before = 0, after = 0;
                var site = m.Towers[3];
                m.TowerImpact += (index, owner, kind) =>
                {
                    if (kind == ImpactKind.Contact) { contact = m.Time; before = site.Units; }
                    if (kind == ImpactKind.Capture) { capture = m.Time; after = site.Units; }
                };
                Require(m.Preview(0,3,out var p) && m.Send(0,3,3-side));
                while (capture == 0 && m.Time < 15) m.Tick(.01f);
                Require(capture > contact && contact > 0 && Mathf.Abs(p.Duration-contact) < .03f);
                float Last(bool wall)
                {
                    float last = -1;
                    for (int step=0; step*.1f<capture; step++)
                    {
                        var trial = Setup();
                        GiveCard(trial, side, CardKind.IronWall);
                        Require(trial.Send(0,3,3-side));
                        trial.Tick(step*.1f);
                        if (wall ? !trial.CastCard(side,0,3) : !trial.Send(1,3,side)) continue;
                        trial.Tick(capture + .06f - trial.Time);
                        if (trial.Towers[3].Owner == side) last = step*.1f;
                    }
                    return last;
                }
                log.WriteLine(FormattableString.Invariant($"{side},{interval:F2},{p.Duration:F2},{contact:F2},{capture-contact:F2},{capture:F2},{before-8},{after-before},{Last(false):F1},{Last(true):F1}"));
            }
        }

        static void GiveCard(MatchModel m, int side, CardKind card)
        {
            var deal = new[] { card };
            m.TestSetHands(side == 1 ? deal : null, side == 1 ? null : deal, 999f);
        }

        static MatchModel Arena(int map)
        {
            var m = new MatchModel(map) {State=MatchState.Playing};
            foreach (var t in m.Towers) t.Units = m.Map.towers[t.Index].units;
            NextAI.SetValue(m, 999f); // Controlled orders on both sides, no autonomous decisions.
            m.TestSetHands(null,null,999f);
            return m;
        }

        static void Require(bool ok)
        {
            if (!ok) throw new InvalidOperationException("Illegal trial order");
        }

        static void Order(StreamWriter log,int seed,int side,int first,int second,int pressure=0)
        {
            var m=Arena(11);
            var rng=new System.Random(seed);
            foreach(var t in m.Towers) t.Owner=0;
            var home=m.Towers[0];
            home.Owner=side;
            home.Units=rng.Next(26,39);
            m.Towers[4].Owner=m.Towers[6].Owner=3-side;
            m.Towers[4].Units=rng.Next(2,10);
            Require(m.Send(0,first,side));
            if (pressure!=0)
            {
                // A rival rushes a contested site before the second order.
                m.Towers[6].Units=rng.Next(20,35);
                Require(m.Send(6,pressure,3-side));
            }
            m.Tick(6);
            Require(m.Send(0,second,side));
            m.Tick(11);
            m.SendGroup((1<<first)|(1<<second),4,side);
            m.Tick(8);
            int margin=m.Towers.Sum(t=>t.Owner==side?t.Units:t.Owner==0?0:-t.Units);
            string scenario = pressure==0 ? "order" : $"contest{pressure}";
            log.WriteLine($"{scenario},{seed},{side},11,{first}{second},{(m.Towers[4].Owner==side?1:0)},25,{margin},0,0");
        }

        static void Defence(StreamWriter log,int seed,int side,TowerKind kind)
        {
            var m=Arena(2);
            var rng=new System.Random(seed);
            m.Towers[0].Owner=m.Towers[1].Owner=3-side;
            m.Towers[0].Units=rng.Next(14,27);
            m.Towers[1].Units=rng.Next(12,23);
            m.Towers[3].Owner=side;
            m.Towers[3].Kind=kind;
            m.Towers[3].Units=rng.Next(4,15);
            Require(m.SendGroup(3,3,3-side)==2);
            m.Tick(7);
            var t=m.Towers[3];
            int sign=t.Owner==side?1:-1;
            log.WriteLine($"defence,{seed},{side},2,{kind},{(sign>0?1:0)},7,{t.Units*sign},0,0");
        }

        static void Card(StreamWriter log,int seed,int side,CardKind card,string timing,bool stress=false,bool joint=false)
        {
            var m=Arena(2);
            var rng=new System.Random(seed);
            bool defence=card==CardKind.IronWall || card==CardKind.Thunderstorm || card==CardKind.Conscript;
            int attacker=defence?3-side:side;
            m.Towers[0].Owner=attacker;
            bool frost=card==CardKind.FrostSeal;
            m.Towers[1].Owner=frost?3-side:side;
            if(frost) m.Towers[1].Units=rng.Next(3,13);
            m.Towers[3].Owner=3-attacker;
            m.Towers[0].Units=rng.Next(28,45);
            m.Towers[3].Units=rng.Next(1,11);
            if(joint)
            {
                m.Towers[2].Owner=attacker;
                m.Towers[2].Units=rng.Next(22,45);
            }
            var hand=side==1?m.PlayerHand:m.EnemyHand;
            GiveCard(m, side, card);
            bool global=CardCatalog.Get(card).Target==CardTargetMode.Global;
            if(stress)
            {
                // Same target but some early recruits leave with the outgoing convoy.
                if(defence)
                {
                    m.Towers[3].Units=rng.Next(6,14);
                    m.Towers[0].Units=rng.Next(40,60);
                }
                else m.Towers[3].Units+=8;
            }
            if(timing=="early") Require(m.CastCard(side,0,global?-1:((card==CardKind.Conscript && !stress) || frost)?1:3));
            if(stress && defence) Require(m.Send(3,1,side));
            m.Tick(10);
            Require(m.Send(0,3,attacker));
            if(joint) Require(m.Send(2,3,attacker));
            if(timing=="fit") Require(m.CastCard(side,0,global?-1:frost?1:3));
            if(frost) m.Send(1,3,3-side);
            while(m.Flights.Count>0) m.Tick(.04f);
            var t=m.Towers[3];
            int sign=t.Owner==side?1:-1;
            string scenario=joint?"IronWallJoint":card.ToString();
            log.WriteLine(FormattableString.Invariant($"{scenario},{seed},{side},2,{timing},{(sign>0?1:0)},{m.Time-10:F2},{sign*t.Units},{1-hand.Count},0"));
        }

        // Changing the deal seed no longer varies the early campaign. Vary order cadence instead.
        public static void Opening()
        {
            using var log = File.CreateText(Environment.GetEnvironmentVariable("SIM_OUTPUT"));
            log.WriteLine("case,intervalTenths,side,map,variant,result,seconds,margin,cast,enemyCast");
            for (int map = 0; map < MatchModel.FirstCardMission; map++)
                for (int ticks = 15; ticks <= 27; ticks++)
                    Campaign(log, ticks * 2, map, "none", ticks * .2f);
        }

        static void Campaign(StreamWriter log,int seed,int map,string policy,float interval = 0)
        {
            var rng=new System.Random(seed*100+map);
            var m=new MatchModel(map);
            CardKind[] Deal(int count)=>CardCatalog.All.OrderBy(_=>rng.Next()).Take(count).ToArray();
            int player=m.PlayerHand.Count, enemy=m.EnemyHand.Count;
            m.TestSetHands(Deal(player),Deal(enemy));
            float next=0,cast=0;
            int limit = int.Parse(Environment.GetEnvironmentVariable("SIM_SECONDS") ?? "180") * 5;
            for(int tick=0; tick<limit && m.State!=MatchState.Won && m.State!=MatchState.Lost;tick++)
            {
                float now=tick*.2f;
                if(now>=next)
                {
                    Think.Invoke(m,new object[]{1});
                    next=now+(interval > 0 ? interval : Math.Max(2.2f,4.5f-map*.1f));
                }
                if(policy!="none" && now>=cast && m.PlayerHand.Count>0)
                {
                    bool rush=policy=="rush";
                    for(int slot=0; slot<m.PlayerHand.Count;slot++)
                    {
                        var card=m.PlayerHand[slot];
                        var targets=m.Towers.Where(t=>m.IsValidCardTarget(card,1,t.Index));
                        var target=targets.OrderByDescending(t=>t.Units).FirstOrDefault();
                        if(card==CardKind.IronWall || card==CardKind.Conscript)
                            target=targets.FirstOrDefault(t=>rush || t.SiegeUntil>0 || m.ReadFront(t.Index).Incoming>0);
                        if(!rush && ((card==CardKind.Thunderstorm && !m.Flights.Any(f=>f.Side!=1 && !f.Arrived)) ||
                            (card==CardKind.ForcedMarch && !m.Flights.Any(f=>f.Side==1 && !f.Arrived)))) continue;
                        if(target!=null && m.CastCard(1,slot,target.Index)) {cast=now+(rush?1:10);break;}
                    }
                }
                m.Tick(.2f);
            }
            log.WriteLine(FormattableString.Invariant($"campaign,{seed},1,{map},{policy},{m.State},{m.Time:F1},0,{player-m.PlayerHand.Count},{enemy-m.EnemyHand.Count}"));
        }
    }
}
