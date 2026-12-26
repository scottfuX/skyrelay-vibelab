using System;
using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        public bool HasWarFog { get; private set; }
        public readonly float[] BridgeUntil = new float[5];
        readonly int[] known = new int[5];
        readonly float[,] scouts;
        readonly CardKind?[] prizes;
        readonly int[] landmarks;
        int claimed;
        public event Action<int,int,CardKind> CardEarned;
        public int SiteAt(int tower) => landmarks[tower];
        public CardKind? RewardAt(int tower) => prizes[tower];
        public bool RewardSpent(int tower) => (claimed & (1 << tower)) != 0;
        public float ScoutUntil(int side,int tower) => scouts[side,tower];
        public float SightRadius(int tower) => SiteAt(tower) == 1 ? 6.65f :
            Mission == 17 ? 5.8f : Mission < ArchipelagoMap.First ? 4.85f :
            SkyEvent == 4 && EventActive ? 3.35f : 4.18f;
        public const float ScoutRadius = 4.6f;
        bool MoonAssault => Mission == 26 && Goal.Type == Objective.Capture;

        void PrepareIslands()
        {
            HasWarFog = Mission >= 16 && !Harbor;
            if (Map is ArchipelagoMap chapter)
            {
                chapter.sites.CopyTo(landmarks,0);
                chapter.prizes.CopyTo(prizes,0);
                // Keep the shared map intact for classic conquest and retries.
                if (MoonAssault)
                {
                    landmarks[5] = 1;
                    Towers[5].Height = .22f;
                    prizes[1] = CardKind.IronWall;
                }
            }
            else
            {
                int award = 0;
                foreach (var t in Towers)
                {
                    if (t.Owner != 0 || award == 3) continue;
                    landmarks[t.Index] = HasWarFog && award == 0 ? 1 : 4;
                    prizes[t.Index] = HasWarFog && award == 0 ? CardKind.ScoutFlare :
                        (CardKind)((Mission - FirstCardMission + award*2)%6);
                    award++;
                }
            }
            Remember();
        }

        void Occupied(int side, int tower)
        {
            Remember();
            if (!prizes[tower].HasValue || RewardSpent(tower)) return;
            claimed |= 1 << tower;
            var card = prizes[tower].Value;
            Hand(side).Add(card);
            CardEarned?.Invoke(side,tower,card);
        }

        void Remember()
        {
            if (!HasWarFog) return;
            for (int s=1; s<known.Length; s++)
                for (int i=0; i<Towers.Count; i++)
                    if (VisibleTo(s,i)) known[s] |= 1 << i;
        }

        public bool KnownTo(int side,int tower) => VisibleTo(side,tower) ||
            (side > 0 && side < known.Length && tower >= 0 && tower < Towers.Count && (known[side] & (1 << tower)) != 0);

        public bool VisibleTo(int side,int tower) => tower >= 0 && tower < Towers.Count &&
            PointVisibleTo(side,Towers[tower].Position);

        public bool PointVisibleTo(int side,Vector2 point)
        {
            if (side < 1 || side >= known.Length) return false;
            if (!HasWarFog) return true;
            for (int i=0; i<Towers.Count; i++)
            {
                bool flare = scouts[side,i] > Time;
                if (Towers[i].Owner != side && !flare) continue;
                float radius = Towers[i].Owner == side ? SightRadius(i) : 0;
                if (flare) radius = Mathf.Max(radius,ScoutRadius);
                if ((Towers[i].Position-point).sqrMagnitude <= radius*radius) return true;
            }
            return false;
        }

        public bool ObstacleVisibleTo(int side,int index)
        {
            var obstacle = Map.obstacles[index];
            return PointVisibleTo(side,new Vector2(obstacle.x,-obstacle.z));
        }

        public bool FlightVisibleTo(int side,FlightState flight) => flight.Side == side ||
            PointVisibleTo(side,new Vector2(flight.Position.x,flight.Position.z));

        // Each 30s cycle has a 19s forecast followed by an 11s window.
        int Cycle => (int)(Time/30);
        public int SkyEvent => Map is ArchipelagoMap m && m.events.Length>0 ? m.events[Cycle%m.events.Length] : 0;
        public bool EventActive => SkyEvent != 0 && Time%30 >= 19;
        public float EventRemaining => SkyEvent == 0 ? 0 : (EventActive ? 30 : 19) - Time%30;
        public int EventTower => SkyEvent == 0 ? -1 : Map is ArchipelagoMap m ? m.weather[Cycle%m.weather.Length] : -1;
        public Vector2 EventCenter => EventTower < 0 ? Vector2.zero : Towers[EventTower].Position;
        public float EventRadius => SkyEvent is 2 or 4 ? 20f : 3.4f;
        bool InEvent(int i) => (Towers[i].Position-EventCenter).sqrMagnitude <= EventRadius*EventRadius;

        public bool Sheltered(int side,int tower)
        {
            if (Mission < 25 || side <= 0) return false;
            foreach (var t in Towers)
                if (SiteAt(t.Index) == 3 && t.Owner == side && (t.Position-Towers[tower].Position).sqrMagnitude <= 3.55f*3.55f)
                    return true;
            return false;
        }

        public bool ProtectedRoute(int side,int from,int to) => Sheltered(side,from) || Sheltered(side,to);
        public bool Shortcut(int from,int to) => Map is ArchipelagoMap m && m.passes[from*Towers.Count+to];

        bool Ferry(int side)
        {
            foreach (var t in Towers)
                if (SiteAt(t.Index) == 2 && t.Owner == side) return true;
            return false;
        }

        public bool RouteOpen(int side,int from,int to)
        {
            if (from == to || !VisibleTo(side,from) || !VisibleTo(side,to)) return false;
            return !Path(from,to).blocked || Shortcut(from,to) &&
                (BridgeUntil[side] > Time || SkyEvent == 2 && EventActive || Ferry(side));
        }

        bool Crosswind(int from,int to)
        {
            if (!EventActive || SkyEvent != 1 || from == to) return false;
            Vector2 d = Towers[to].Position-Towers[from].Position;
            Vector2 c = EventCenter-Towers[from].Position;
            return (c-d*Mathf.Clamp01(Vector2.Dot(c,d)/d.sqrMagnitude)).sqrMagnitude <= EventRadius*EventRadius;
        }

        float WeatherGrowth(TowerState tower)
        {
            if (!EventActive || SkyEvent is 2 or 4 || !InEvent(tower.Index) || Sheltered(tower.Owner,tower.Index)) return 1;
            return SkyEvent == 1 ? .6f : .5f;
        }

        float RouteCost(int side,int from,int to)
        {
            float cost = 1 + .45f * Mathf.Max(0,Towers[to].Height-Towers[from].Height);
            if (Crosswind(from,to) && !ProtectedRoute(side,from,to)) cost *= 1.45f;
            if (SkyEvent == 3 && EventActive && InEvent(from)) cost *= .65f;
            return cost;
        }

        public string RouteHint(int side,int from,int to)
        {
            if (!VisibleTo(side,to) || !VisibleTo(side,from)) return "雾中 · 先侦察";
            if (!RouteOpen(side,from,to))
            {
                if (!Shortcut(from,to)) return "山阻或超程";
                return MoonAssault ? "占云渡或走侧翼" : "需云渡、云桥或星潮";
            }
            foreach (var hit in Path(from,to).hits)
                if (!ObstacleVisibleTo(side,hit.index)) return "雾中障碍 · 按满耐久估算";
            if (Crosswind(from,to)) return ProtectedRoute(side,from,to) ? "风锚护航" : "风暴 · 耗时+45%";
            if (SkyEvent == 3 && EventActive && InEvent(from)) return "追风 · 耗时−35%";
            if (Shortcut(from,to)) return "捷径通行";
            return Towers[to].Height > Towers[from].Height ? "爬升" : "畅通";
        }

        public float EstimateSeconds(int side,int from,int to) => RouteOpen(side,from,to) && Towers[from].Owner == side
            ? FlightSeconds(side,TravelTime(from,to)) : float.PositiveInfinity;
        public float RemainingSeconds(FlightState flight) => Remaining(flight);
    }
}
