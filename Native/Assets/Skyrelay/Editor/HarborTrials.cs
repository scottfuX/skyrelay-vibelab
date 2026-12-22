using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    public static class HarborTrials
    {
        public static void Deal(MatchModel m, int seed)
        {
            var rng = new System.Random(seed);
            CardKind[] Draw() => CardCatalog.All.OrderBy(_ => rng.Next()).Take(3).ToArray();
            m.TestSetHands(Draw(), Draw());
        }

        // Uses only public tower data, own hand, visible traffic and route previews.
        // One opportunity = one single-source drag OR one cast, including the opener.
        public static string Command(MatchModel m, int style)
        {
            bool hold = style == 0, invest = style == 1, raid = style == 2;
            int from = -1, to = -1, slot = -1;
            float best = 0;
            void Offer(float score, int a, int b, int card = -1)
            {
                if (score <= best) return;
                (best, from, to, slot) = (score, a, b, card);
            }
            int red = m.Flights.Where(f => !f.Arrived && f.Side != 1).Sum(f => f.Units);
            int blue = m.Flights.Where(f => !f.Arrived && f.Side == 1).Sum(f => f.Units);
            foreach (var t in m.Towers)
            {
                int b = t.Index;
                var front = m.ReadFront(b,1,true);
                int risk = front.Incoming + front.Attack - t.Units - front.Support;
                bool own = t.Owner == 1, neutral = t.Owner == 0;
                bool crystal = t.Kind == TowerKind.Beacon, shield = t.Kind == TowerKind.Guard;
                int committed = front.OwnAttack + front.Friendly;
                for (int k = 0; k < m.PlayerHand.Count; k++)
                {
                    var c = m.PlayerHand[k];
                    if (!m.IsValidCardTarget(c,1,b)) continue;
                    float score = c switch
                    {
                        CardKind.Thunderstorm when red >= (hold ? 7 : 10) => 36 + red,
                        CardKind.IronWall when risk > 1 => 45 + risk,
                        CardKind.Conscript when risk > 0 && risk <= 10 => 42,
                        CardKind.Conscript when t.Kind == TowerKind.Factory && m.RecruitGain(t)>=7 => raid ? 19 : 13,
                        CardKind.Skyfire when !neutral && (committed>0 || t.Units>=14) => 13 + m.FireLoss(t) + m.FireSplash(t,1) + (committed>0?10:0),
                        CardKind.FrostSeal when committed>0 || t.Units>=16 => 9 + t.Units*.6f + (crystal?10:0) + (committed>0?9:0),
                        CardKind.ForcedMarch when blue>=7 => raid ? 31 : 18,
                        _ => 0
                    };
                    Offer(score,-1,b,k);
                }
                foreach (var a in m.Towers)
                {
                    int i = a.Index;
                    if (!m.CanDispatch(i,1) || a.Units < 5 || i == b) continue;
                    var p = m.PreviewGroup(1<<i,b,1,front.Deadline,null,true);
                    if (p.Arriving == 0) continue;
                    var danger = m.ReadFront(i);
                    if (danger.Attack + danger.Incoming > a.Units - p.Sent + danger.Support && !raid) continue;
                    if (own)
                    {
                        if (risk > 0 && p.Timely>0)
                            Offer((hold?40:raid?14:28) + Math.Min(risk,p.Arriving) - p.Duration,i,b);
                        else if (t.Kind == TowerKind.Factory && a.Kind!=TowerKind.Factory && a.Units>=14 && t.Units<24)
                            Offer(5+p.Arriving*.6f,i,b);
                        continue;
                    }
                    if (committed > t.Units+3 || p.Power==0) continue;
                    float margin = p.Power + committed - t.Units - front.Support;
                    float value = margin - p.Duration*.8f + (margin > 0 ? 10 : 5);
                    if (neutral) value += invest ? 13 : hold ? 8 : -4;
                    if (shield && hold && neutral) value += 15;
                    if (crystal) value += invest ? 13 : 4;
                    if (raid && !neutral) value += (t.Kind==TowerKind.Factory ? 11 : 6) + (committed>0?6:0);
                    if (margin <= 0 && p.Power<4) continue;
                    Offer(value,i,b);
                }
            }
            if (slot>=0)
            {
                var card=m.PlayerHand[slot];
                if (!m.CastCard(1,slot,to)) throw new Exception("Illegal cast");
                return $"{card}>{to}";
            }
            if (from<0) return "-";
            if (!m.Send(from,to,1)) throw new Exception("Illegal order");
            return $"{from}>{to}";
        }

        public static void Run()
        {
            string path = Environment.GetEnvironmentVariable("SIM_OUTPUT");
            using var output = File.CreateText(path);
            output.WriteLine("seed,style,interval,result,seconds,orders,cards,firstLaunch,firstContact,firstLoss,maxAlerts,multiSeconds,waves,meanGap,behind,recovered,trace");
            bool variable = Environment.GetEnvironmentVariable("SIM_JITTER") == "1";
            foreach(int start in variable ? new[]{91337} : new[]{101,8513,24701})
            for(int seed=start; seed<start+24; seed++)
            for(int s=0;s<3;s++)
            foreach(int period in variable ? new[]{0} : new[]{20,25,30})
            {
                var m=new MatchModel(20);
                Deal(m,seed);
                var cadence = new System.Random(seed+71);
                int next=0;
                var launched = new System.Collections.Generic.HashSet<FlightState>();
                int peak=0, multi=0, waves=0;
                float first=-1, last=-1, contact=-1, loss=-1;
                bool behind=false, recovered=false;
                string trace="";
                m.TowerImpact += (i,side,kind) =>
                {
                    if(kind==ImpactKind.Contact && side==2 && m.Towers[i].Owner==1 && contact<0) contact=m.Time;
                };
                m.CardCast += e=> { if(e.Side==2) trace+=$" {m.Time:F1}:R{e.Card}>{e.TargetTower}"; };
                for(int n=0;n<2400 && m.State is MatchState.Ready or MatchState.Playing;n++)
                {
                    if(n==next)
                    {
                        trace+=$" {n*.1f:F1}:{Command(m,s)}";
                        next+=variable ? cadence.Next(20,31) : period;
                    }
                    int owned=m.Towers.Count(t=>t.Owner==1);
                    m.Tick(.1f);
                    int alerts=0,b=0,r=0;
                    foreach(var t in m.Towers)
                    {
                        if(t.Owner==2) r++;
                        if(t.Owner!=1) continue;
                        b++;
                        var f=m.ReadFront(t.Index);
                        if(f.Incoming+f.Attack>0) alerts++;
                    }
                    if(b<owned && loss<0) loss=m.Time;
                    if(b!=owned) trace+=$" [{m.Time:F1}={b}-{r}]";
                    if(b+r==8 && b<r) behind=true;
                    if(behind && b>=r) recovered=true;
                    peak=Math.Max(peak,alerts);
                    if(alerts>=2) multi++;
                    foreach(var f in m.Flights)
                        if(launched.Add(f) && f.Side==2 && m.Towers[f.To].Owner==1 && m.Time-last>.5f)
                        {
                            if(first<0) first=m.Time;
                            last=m.Time; waves++;
                        }
                }
                float gap=waves>1?(last-first)/(waves-1):-1;
                output.WriteLine(FormattableString.Invariant($"{seed},{s},{period*.1:F1},{m.State},{m.Time:F1},{m.Orders},{3-m.PlayerHand.Count},{first:F1},{contact:F1},{loss:F1},{peak},{multi*.1:F1},{waves},{gap:F1},{behind},{recovered},{trace}"));
            }
        }
    }
}
