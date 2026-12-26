using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    public static class ArchipelagoTrials
    {
        static void Check(bool ok,string message)
        {
            if (!ok) throw new InvalidOperationException(message);
        }

        public static void Run()
        {
#if !ARCH_BASE
            Verify();
#endif
            string path = Environment.GetEnvironmentVariable("SKYRELAY_TRIALS");
            if (string.IsNullOrEmpty(path)) return;
            using var report = File.CreateText(path);
            report.WriteLine("mission,seed,style,cards,secondsPerOrder,result,time,contact,commands,waves,casts,enemyCasts,produced,launched,meanBaseDuration,trace");
            for (int i=0; i<MatchModel.MissionCount; i++)
            foreach (int seed in new[]{400,8513,24701})
            foreach (int cadence in new[]{20,25,30,40,45,50})
            foreach (bool raid in new[]{false,true})
            foreach (bool use in new[]{false,true})
                Play(report,i,seed,cadence,raid,use);
        }

        static void Play(TextWriter writer,int i,int seed,int cadence,bool raid,bool use)
        {
            var m = new MatchModel(i);
            var random = new System.Random(seed);
#if ARCH_BASE
            // Pin the old time-seeded draw without changing the original source.
            var deck = new System.Random(seed);
            CardKind[] Deal() => CardCatalog.All.OrderBy(_=>deck.Next()).Take(3).ToArray();
            if (m.CardsEnabled) m.TestSetHands(Deal(),Deal());
#endif
            int orders=0, cards=0, rivals=0, produced=0, launched=0;
            float contact=-1, duration=0;
            m.AirClash += _=> { if (contact<0) contact=m.Time; };
            m.TowerImpact += (tower,s,kind)=>{
                if (kind==ImpactKind.Contact && m.Towers[tower].Owner!=0 && s!=m.Towers[tower].Owner && contact<0)
                    contact=m.Time;
            };
            m.CardCast += e=> { if (e.Side==1) cards++; else rivals++; };
            m.Produced += (index,n)=> { if (m.Towers[index].Owner==1) produced+=n; };
            var trace = new System.Text.StringBuilder();
            for (int step=0; step<3600 && m.State!=MatchState.Won && m.State!=MatchState.Lost; step++)
            {
                if (step%cadence==0)
                {
                    int prev = m.Flights.Count;
                    if (Order(m,random,raid,use,out string command))
                    {
                        orders++;
                        trace.Append(FormattableString.Invariant($"{step*.1:F1}:{command} "));
                    }
                    for (int j=prev; j<m.Flights.Count; j++)
                    {
                        var f=m.Flights[j];
                        if (f.Side!=1) continue;
                        launched+=f.Units;
                        duration+=f.Duration;
                    }
                }
                m.Tick(.1f);
            }
            writer.WriteLine(FormattableString.Invariant($"{i},{seed},{(raid?"raid":"expand")},{(use?1:0)},{cadence*.1:F1},{m.State},{m.Time:F1},{contact:F1},{orders},{m.Orders},{cards},{rivals},{produced},{launched},{duration/Math.Max(1,m.Orders):F2},{trace}"));
        }

        // One group, single tower or card per decision. Never inspect an unseen garrison.
        static bool Order(MatchModel m,System.Random random,bool raid,bool use,out string command)
        {
            command="0:2";
            float best=0;
            int mask=0, target=-1, slot=-1;
            void Offer(float score,int sources,int to,int hand=-1)
            {
                if (score<=0) return;
                score+=(float)random.NextDouble()*4;
                if (score<=best) return;
                (best,mask,target,slot)=(score,sources,to,hand);
            }
            if (m.Goal.Type == Objective.Relief && m.Goal.Delivered < BattleGoal.Supplies)
                return m.Send(0,m.Goal.Site,1);
            foreach (var t in m.Towers)
            {
                int b=t.Index;
#if !ARCH_BASE
                if (!m.VisibleTo(1,b))
                {
                    int flare=m.PlayerHand.IndexOf(CardKind.ScoutFlare);
                    if (use && flare>=0 && m.Towers.Any(a=>a.Owner==1 && !m.Path(a.Index,b).blocked))
                        Offer(raid?25:11,0,b,flare);
                    continue;
                }
#endif
                var front=m.ReadFront(b,1,true);
                int risk=front.Attack+front.Incoming-t.Units-front.Support;
                bool own=t.Owner==1, neutral=t.Owner==0;
                bool key=m.Goal.Site==b;
                int committed=front.Friendly+front.OwnAttack;
                if (use)
                for (int k=0; k<m.PlayerHand.Count; k++)
                {
                    var card=m.PlayerHand[k];
                    if (!m.IsValidCardTarget(card,1,b)) continue;
                    float score=card switch {
                        CardKind.IronWall when risk>=-2 && front.Incoming+front.Attack>0 => 48,
                        CardKind.Conscript when risk>0 => 46,
                        CardKind.Conscript when m.RecruitGain(t)>5 => 19,
                        CardKind.FrostSeal when committed>0 || t.Units>14 => 27,
                        CardKind.Skyfire when !neutral && (committed>0 || t.Units>=11) => 26+m.FireLoss(t),
                        CardKind.ForcedMarch when front.Friendly>6 => 23,
                        CardKind.Thunderstorm when front.EnemyWave>=5 => 32,
#if !ARCH_BASE
                        CardKind.CloudBridge when !own && m.Towers.Any(a=>a.Owner==1 && m.Shortcut(a.Index,b)) => 25,
                        CardKind.Rally when t.Units>=10 || t.FrozenUntil>m.Time => 20,
#endif
                        _=>0
                    };
                    Offer(score,0,b,k);
                }
                bool forward = m.Mission>=8 && own && m.Towers.Any(enemy=>
#if !ARCH_BASE
                    m.VisibleTo(1,enemy.Index) &&
#endif
                    enemy.Owner>1 && !m.Path(b,enemy.Index).blocked);
                int group=0, reserve=0;
                foreach (var a in m.Towers)
                {
                    int from=a.Index;
                    if (from==b || !m.CanDispatch(from,1) || a.Units<4) continue;
                    var p=m.PreviewGroup(1<<from,b,1,front.Deadline,null,true);
                    if (p.Arriving==0) continue;
                    var danger=m.ReadFront(from);
                    if (danger.Attack+danger.Incoming>a.Units-p.Sent+danger.Support && (!raid || m.Goal.Site==from)) continue;
                    if (own)
                    {
                        if (forward && a.Units>=18 && a.Units>=t.Units+5) reserve|=1<<from;
                        if (p.Timely>0 && risk>=-1) Offer((key?65:raid?22:42)+Math.Min(risk,p.Timely),1<<from,b);
                        else if (a.Units>=15 && t.Units<23 && (key || t.Kind==TowerKind.Factory))
                            Offer((key?12:4)+p.Arriving*.35f,1<<from,b);
                        continue;
                    }
                    if (committed>t.Units+3 || p.Power==0) continue;
                    // Save a larger wave when a guard would absorb most of the draft.
                    if (t.Kind==TowerKind.Guard && p.Power<5 && p.Power+committed<=t.Units+2) continue;
                    group|=1<<from;
                    float margin=p.Power+committed-t.Units-front.Support;
                    float value=margin-p.Duration+(margin>0?10:4);
                    if (neutral) value+=raid?1:10;
                    else value+=raid?12:5;
                    if (t.Kind==TowerKind.Beacon) value+=8;
                    if (key) value+=20;
                    if (margin>0 || p.Power>=5) Offer(value,1<<from,b);
                }
                if (reserve!=0 && t.Units<24)
                    Offer(Math.Min(18,m.PreviewGroup(reserve,b,1).Arriving*.6f),reserve,b);
                if (group==0 || (group&(group-1))==0 || neutral && !key && committed>0) continue;
                var all=m.PreviewGroup(group,b,1,front.Deadline,null,true);
                int spare=all.Power+committed-t.Units-front.Support;
                if (spare>0 || all.Power>=12)
                    Offer((key?35:neutral?8:raid?22:15)+Math.Min(9,spare)-all.Duration,group,b);
            }
            string source=slot>=0 ? m.PlayerHand[slot].ToString() :
                string.Join("+",m.Towers.Where(t=>(mask&(1<<t.Index))!=0).Select(t=>t.Index));
            command=$"{source}:{target}";
            return slot>=0 ? m.CastCard(1,slot,target) : mask!=0 && m.SendGroup(mask,target,1)>0;
        }

#if !ARCH_BASE
        // No internal access to the runtime assembly is needed for these playbacks.
        public static void Verify()
        {
            Check(MatchModel.MissionCount==29,"atlas count");
            for (int i=0; i<MatchModel.MissionCount; i++)
            {
                var m=new MatchModel(i);
                Check(m.Towers.Count<=16 && (i<23 || m.Towers.Count>=12),"island count "+i);
                Check(Enumerable.Range(1,4).All(s=>m.HandFor(s).Count==0),"free hand "+i);
                var prizes=m.Towers.Select(t=>m.RewardAt(t.Index)).Where(k=>k.HasValue).ToArray();
                Check((i<8 ? prizes.Length==0 : prizes.Length>0 && prizes.Length<=3) &&
                    prizes.Distinct().Count()==prizes.Length,"reward count "+i);
                if (m.HasWarFog) Reachable(m);
            }
            Claims();
            foreach (int side in new[]{1,2})
            {
                Check(HiddenWall(side,3)==HiddenWall(side,0),"fog revealed wall damage");
                var trap=new MatchModel(16);
                Check(!trap.ObstacleVisibleTo(1,3) && trap.ObstacleVisibleTo(2,3),"trap scope");
            }
            Sight();
            Windows();
            MoonModes();
            Check(Decision(2,3)==Decision(300,3),"AI saw a hidden garrison");
            Check(Decision(2,3)==Decision(2,300),"AI saw a hidden flight");
            Check(BlueForecast(2,3)==BlueForecast(300,3),"preview saw a hidden garrison");
            Check(BlueForecast(2,3)==BlueForecast(2,300),"preview saw a hidden flight");
            foreach (int interval in new[]{3,4,5,6})
            {
                var relief=new MatchModel(15);
                for (int t=0; t<45 && relief.State is MatchState.Ready or MatchState.Playing; t+=interval)
                {
                    relief.Send(0,2,1);
                    relief.Tick(interval);
                }
                Check(relief.State==MatchState.Won && relief.Time<=45 && relief.Goal.Delivered>=24,"relief "+interval);
            }
            Debug.Log("Archipelago PASS — atlas, permanent routes, fog, AI, awards, caps, events, ETA and relief");
        }

        static void Reachable(MatchModel m)
        {
            // Even without a ferry, star lamp or spell, occupying adjacent islands must suffice.
            int reached=1;
            for (int k=0; k<m.Towers.Count; k++)
            foreach (var a in m.Towers)
            foreach (var b in m.Towers)
            {
                if (a==b) continue;
                float d=Vector2.Distance(a.Position,b.Position);
                if (m.Mission>=23) Check(d>=2.4f,"crowded islands "+m.Mission);
                Check(m.Path(a.Index,b.Index).blocked==m.Path(b.Index,a.Index).blocked,"asymmetric terrain");
                if ((reached&(1<<a.Index))==0 || m.Path(a.Index,b.Index).blocked) continue;
                float sight=m.Mission>=23 ? 4.18f : m.Mission==17 ? 5.8f : 4.85f;
                if (d<=sight) reached|=1<<b.Index;
            }
            Check(reached==(1<<m.Towers.Count)-1,"isolated island "+m.Mission);
        }

        static int HiddenWall(int side,int health)
        {
            var m=new MatchModel(21);
            foreach (var t in m.Towers) t.Owner=0;
            m.Towers[0].Owner=side;
            m.Towers[2].Owner=side;
            m.Towers[6].Owner=side;
            m.Towers[6].Units=20;
            Check(m.Send(6,3,side),"wall departure");
            m.Towers[6].Owner=3-side;
            m.Durability[1]=health;
            Check(m.VisibleTo(side,3) && !m.ObstacleVisibleTo(side,1),"wall fixture");
            int projected=m.ReadFront(3,side).Friendly;
            Check(projected==7,"conservative wall forecast");
            var f=m.Flights.Single();
            m.Tick(f.Duration+.05f);
            Check(f.Units==10-health,"physical wall contact");
            return projected;
        }

        static void Claims()
        {
            var m=new MatchModel(12);
            int grants=0;
            m.CardEarned+=(side,i,k)=>{ Check(m.RewardSpent(i) && m.HandFor(side).Contains(k),"uncommitted prize"); grants++; };
            var amber=m.Towers[4];
            amber.Units=36;
            Check(m.Send(4,3,3) && m.Send(4,3,3),"two real waves");
            m.Tick(5.7f);
            Check(m.Towers[3].Owner==3 && grants==1 && m.HandFor(3).Single()==CardKind.IronWall &&
                m.EnemyCardsRemaining==1 && m.EnemyHand.Count==0 && !m.CastCard(2,0,5),"independent amber hand");
            // Transfer the same island twice by siege, without giving the other side another card.
            void Siege(int side)
            {
                var t=m.Towers[3];
                t.SiegeUntil=m.Time+.01f;
                m.Flights.Add(new FlightState {From=0,To=3,Side=side,Units=100+t.Units,Arrived=true});
                m.Tick(.02f);
                Check(t.Owner==side && grants==1,"repeated award");
            }
            Siege(1);
            Siege(3);
            foreach (var t in m.Towers) if (t.Owner==3) t.Owner=1;
            Check(m.EnemyCardsRemaining==0 && !new MatchModel(12).RewardSpent(3),"elimination/retry");

            var fog=new MatchModel(28);
            fog.TestSetHands(new[]{CardKind.Conscript,CardKind.Conscript,CardKind.Rally},new[]{CardKind.Conscript});
            Check(fog.EnemyCardsRemaining==0,"enemy hand leak");
            var home=fog.Towers[0];
            home.Units=home.MaxUnits+fog.Rules.ConscriptOverflowCap-1;
            Check(fog.RecruitGain(home)==1 && fog.CastCard(1,0,0) && !fog.CastCard(1,0,0) &&
                fog.PlayerHand.Count==2,"recruit cap");
            Check(!fog.CastCard(1,1,0),"wasted rally");
            home.FrozenUntil=6;
            home.Dispatches=0;
            Check(fog.CastCard(1,1,0) && fog.CanDispatch(0,1) && home.Dispatches==2,"rally thaw");
        }

        static void Sight()
        {
            var m=new MatchModel(23);
            Check(!m.VisibleTo(1,5) && !m.KnownTo(1,5) && !m.Send(0,5,1) && m.State==MatchState.Ready,"blind order");
            m.TestSetHands(new[]{CardKind.Skyfire,CardKind.ScoutFlare},null);
            Check(!m.CastCard(1,0,5) && m.PlayerHand.Count==2 && m.CastCard(1,1,5),"blind cast");
            Check(m.VisibleTo(1,5) && !m.VisibleTo(2,5) && m.Preview(0,5,out _),"scout scope");
            m.Towers[2].Owner=m.Towers[3].Owner=1;
            m.Time=12;
            m.Towers[2].Owner=2;
            Check(m.VisibleTo(1,5),"lost overlapping vision");
            m.Towers[3].Owner=2;
            Check(!m.VisibleTo(1,5) && m.KnownTo(1,5) && !m.Preview(0,5,out _) &&
                m.VisibleTo(2,5) && !m.CastCard(1,0,5),"expired scout/last source");
        }

        static void Windows()
        {
            var m=new MatchModel(24);
            m.Towers[3].Owner=1;
            Check(m.Shortcut(3,6) && !m.RouteOpen(1,3,6),"closed pass");
            m.Towers[5].Owner=1;
            Check(m.RouteOpen(1,3,6),"ferry");
            m.Towers[5].Owner=0;
            m.TestSetHands(new[]{CardKind.CloudBridge},null);
            Check(m.CastCard(1,0) && m.RouteOpen(1,3,6),"bridge");
            m.Time=10;
            Check(!m.RouteOpen(1,3,6),"bridge expiration");
            m.Time=18.99f;
            Check(!m.EventActive && m.EventRemaining<.02f,"warning");
            m.Tick(0);
            Check(!m.EventActive,"paused warning");
            m.Tick(.02f);
            Check(m.EventActive && m.RouteOpen(1,3,6),"tide");
            m.Time=29.95f;
            float eta=m.EstimateSeconds(1,3,6);
            Check(m.Send(3,6,1),"tide launch");
            var wave=m.Flights.Single();
            m.Tick(.1f);
            Check(!m.RouteOpen(1,3,6) && Mathf.Abs(m.RemainingSeconds(wave)+.1f-eta)<.01f,"locked ETA");
            m.State=MatchState.Won;
            float end=m.Time;
            m.Tick(70);
            Check(m.Time==end && !m.Send(3,6,1),"postgame");

            m=new MatchModel(25);
            m.Towers[3].Owner=1;
            float normal=m.Production(m.Towers[3]), calm=m.EstimateSeconds(1,3,4);
            m.Time=19;
            Check(m.SkyEvent==1 && m.Production(m.Towers[3])<normal && m.EstimateSeconds(1,3,4)>calm,"storm");
            m.Towers[4].Owner=1;
            Check(m.Sheltered(1,3) && m.ProtectedRoute(1,3,4) && !m.Sheltered(2,3) &&
                m.Production(m.Towers[3])==normal,"anchor");

            m=new MatchModel(28);
            Check(m.VisibleTo(1,1),"pre-eclipse");
            m.Time=19;
            Check(m.SkyEvent==4 && !m.VisibleTo(1,1) && m.KnownTo(1,1) && m.SightRadius(3)>6,"eclipse");
            m.Time=30;
            Check(m.VisibleTo(1,1),"eclipse ended");
            m=new MatchModel(26);
            m.Towers[11].Owner=1;
            float rate=m.Production(m.Towers[11]), travel=m.EstimateSeconds(1,11,5);
            m.Time=49;
            Check(m.SkyEvent==3 && m.Production(m.Towers[11])<rate && m.EstimateSeconds(1,11,5)<travel,"tailwind trade");
        }

        static void MoonModes()
        {
            var clock = typeof(MatchModel).GetField("aiTime",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            foreach (var level in new[]{Difficulty.Captain,Difficulty.Scout,Difficulty.Admiral})
            foreach (bool assault in new[]{true,false})
            {
                var m = new MatchModel(26,level,assault);
                Check(assault ? m.Goal.Type==Objective.Capture && m.Goal.Site==6 :
                    m.Goal.Type==Objective.Conquer,"moon objective");
                Check(m.Towers[6].Kind==TowerKind.Guard && m.Towers[6].Units==33 &&
                    m.Towers[12].Kind==TowerKind.Guard && m.Towers[5].Kind==TowerKind.Factory,"moon forts");
                Check(m.SiteAt(10)==1 && m.SiteAt(12)==1 && m.SiteAt(5)==(assault?1:0) &&
                    m.Towers[5].Height==(assault?.22f:0),"moon lamps");
                Check(m.RewardAt(1)==(assault?CardKind.IronWall:CardKind.CloudBridge) &&
                    m.RewardAt(11)==CardKind.ForcedMarch && m.RewardAt(7)==CardKind.ScoutFlare,"moon prizes");
                Check(clock!=null && (float)clock.GetValue(m)==2.5f,"moon opening");
                m.State=MatchState.Playing;
                m.Tick(2.55f);
                float interval=level==Difficulty.Scout?3.7f:level==Difficulty.Admiral?2.2f:assault?2.8f:2.5f;
                Check(Mathf.Abs((float)clock.GetValue(m)+.05f-interval)<.03f,"moon followup "+level);
            }
            var moon=new MatchModel(26){Time=19};
            Check(moon.SkyEvent==4 && !moon.VisibleTo(1,6),"moon hidden capital");
            moon.Towers[5].Owner=1;
            Check(moon.RouteOpen(1,5,6),"moon light during eclipse");
            moon.Towers[10].Owner=1;
            Check(!moon.RouteOpen(1,10,11) && moon.RouteHint(1,10,11)=="占云渡或走侧翼","moon pass hint");
            moon.Towers[4].Owner=1;
            Check(moon.RouteOpen(1,10,11),"moon ferry");
            Check(new MatchModel(24).RewardAt(2)==CardKind.CloudBridge,"other bridge prize");
        }

        static MatchModel Hidden(int side,int troops,int airborne)
        {
            var m=new MatchModel(23,Difficulty.Admiral) {State=MatchState.Playing};
            int source=side==1 ? 11 : 0, target=side==1 ? 0 : 11;
            m.Towers[source].Units=troops;
            var wave=new FlightState {
                Side=3-side, From=source, To=target, Units=airborne, Duration=1000,
                Position=m.FlightPosition(source,target,0)
            };
            m.Flights.Add(wave);
            Check(!m.VisibleTo(side,source) && !m.FlightVisibleTo(side,wave),"bad hidden fixture");
            return m;
        }

        static string Decision(int troops,int airborne)
        {
            var m=Hidden(2,troops,airborne);
            m.TestSetHands(null,new[]{CardKind.Skyfire,CardKind.Thunderstorm},0);
            m.Tick(6.05f);
            var moves=m.Flights.Where(f=>f.Side==2).Select(f=>$"{f.From}-{f.To}-{f.Units}").ToArray();
            Check(moves.Length>0 && m.EnemyHand.Count==2,"hidden-target cast or empty decision");
            return string.Join(",",moves);
        }

        static (int,int,int,float) BlueForecast(int troops,int airborne)
        {
            var m=Hidden(1,troops,airborne);
            var preview=m.PreviewGroup(1,2,1);
            Check(preview.Routes==1 && m.ReadFront(0).EnemyWave==0,"hidden flight forecast");
            return (preview.Sent,preview.Power,m.ReadFront(0).Incoming,preview.Duration);
        }
#endif
    }
}
