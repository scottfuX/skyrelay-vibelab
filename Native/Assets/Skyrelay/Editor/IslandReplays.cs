using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    // Replay actual successful orders from ArchipelagoTrials without changing its policy.
    // Pressure uses only the information available to the player at the time.
    public static class IslandReplays
    {
        public static void Run()
        {
            string file=Environment.GetEnvironmentVariable("SKYRELAY_TRIALS");
            using var output=File.CreateText(file+".pressure");
            output.WriteLine("mission,seed,style,cards,interval,result,seconds,firstAlert,firstWindow,underPressure,multiple,peak,firstLoss,firstFog,orders");
            foreach (var line in File.ReadLines(file).Skip(1))
            {
                var parts=line.Split(',');
                int n=int.Parse(parts[0]);
                if (n<23) continue;
                var m=new MatchModel(n);
                var commands=parts[15].Split(' ',StringSplitOptions.RemoveEmptyEntries);
                int next=0, any=0, multiple=0, peak=0;
                float first=-1,window=-1,loss=-1,fog=-1;
                int owned=1,visible=0;
                for (int tick=0;tick<3600 && m.State is MatchState.Ready or MatchState.Playing;tick++)
                {
                    if (next<commands.Length)
                    {
                        var order=commands[next].Split(':');
                        if (tick==Mathf.RoundToInt(float.Parse(order[0])*10))
                        {
                            bool ok=Dispatch(m,commands[next]);
                            if (!ok) throw new Exception($"Replay diverged {n} {commands[next]}");
                            next++;
                        }
                    }
                    m.Tick(.1f);
                    int live=0, pressure=0,seen=0;
                    foreach (var t in m.Towers)
                    {
                        int bit=1<<t.Index;
                        if (m.VisibleTo(1,t.Index)) seen|=bit;
                        if (t.Owner!=1) continue;
                        live|=bit;
                        var front=m.ReadFront(t.Index);
                        if (front.Incoming==0 && t.SiegeUntil<=0) continue;
                        pressure++;
                        if (first<0) { first=m.Time; window=front.Deadline; }
                    }
                    if ((owned&~live)!=0 && loss<0) loss=m.Time;
                    if ((owned&~live)!=0 && (visible&~seen)!=0 && fog<0) fog=m.Time;
                    owned=live;visible=seen;
                    if (pressure>=1) any++;
                    if (pressure>=2) multiple++;
                    peak=Math.Max(peak,pressure);
                }
                if (parts[5]!=m.State.ToString() || Math.Abs(m.Time-float.Parse(parts[6]))>.06f || next!=commands.Length)
                    throw new Exception($"Result diverged {n} {m.State} {m.Time}");
                output.WriteLine(string.Join(",",parts.Take(5))+FormattableString.Invariant($",{m.State},{m.Time:F1},{first:F1},{window:F1},{any*.1:F1},{multiple*.1:F1},{peak},{loss:F1},{fog:F1},{next}"));
            }
            Debug.Log("Replay pressure PASS");
        }

        public static bool Dispatch(MatchModel model,string action)
        {
            var cmd=action.Split(':');
            int to=int.Parse(cmd[2]);
            return char.IsDigit(cmd[1][0])
                ? model.SendGroup(cmd[1].Split('+').Aggregate(0,(mask,s)=>mask|(1<<int.Parse(s))),to,1)>0
                : model.CastCard(1,model.PlayerHand.IndexOf(Enum.Parse<CardKind>(cmd[1])),to);
        }
    }
}
