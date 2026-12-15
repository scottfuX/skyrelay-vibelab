using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Skyrelay
{
    public enum TowerKind
    {
        Tower,
        Guard,
        Factory,
        Beacon
    }

    public enum MatchState
    {
        Ready,
        Playing,
        Won,
        Lost
    }

    public sealed class TowerState
    {
        public int Index;
        public TowerKind Kind;
        public Vector2 Position;
        public float Height, Radius;
        public bool Port;
        public int Owner;
        public int Units;
        public int MaxUnits;
        public int Tier;
        public int Dispatches;
        public float Recharge;
        public float Growth;
        public float SiegeUntil;
    }

    public sealed class ClashState
    {
        public Vector3 Position;
        public float Until;
    }

    public sealed class FlightState
    {
        public int From;
        public int NextHit;
        public int To;
        public int Side;
        public int Units;
        public float Progress;
        public float Duration;
        public bool Factory;
        public bool Arrived;
        public bool Airborne;
        public Vector3 Position;
        public ClashState Clash;
    }

    public sealed class MatchModel
    {
        public const int PlayerSide = 1;
        public const int DispatchLimit = 2;
        public const float DispatchSeconds = 5f;
        public const float SiegeSeconds = 2.4f;
        public const float ClashSeconds = 0.9f;
        public const float ContactDistance = 0.65f;

        public readonly int Mission;
        public readonly string Title;
        public readonly List<TowerState> Towers = new List<TowerState>();
        public readonly List<FlightState> Flights = new List<FlightState>();
        public MatchState State = MatchState.Ready;
        public float Time;
        public int Orders;

        readonly List<ClashState> clashes = new List<ClashState>();
        float aiTime;

        static Atlas atlas;
        static Chart[] Maps => (atlas ??= JsonUtility.FromJson<Atlas>(Resources.Load<TextAsset>("Voyage").text)).maps;
        public static int MissionCount => Maps.Length;
        public static string MissionName(int mission) => Maps[mission].title;
        public readonly Chart Map;
        public readonly int[] Durability;
        public Chart.Route Path(int from,int to) => Map.routes[from*Towers.Count+to];

        public MatchModel(int mission)
        {
            Mission = mission;
            Map = Maps[mission];
            Title = Map.title;
            Durability = Map.obstacles.Select(o=>o.hp).ToArray();
            aiTime = mission == 0 ? 3.8f : mission == 3 ? 1f : 6f;
            float[] radii = {1.47f,1.1f,1.1f,1.23f,1.1f,1.52f,1.47f};
            foreach(var site in Map.towers)
            {
                Vector2 point = new Vector2(site.point.x,-site.point.z);
                float r=2.95f*Map.scale;
                foreach(var other in Map.towers)
                    if(other!=site) r=Mathf.Min(r,.36f*Vector2.Distance(point,new Vector2(other.point.x,-other.point.z)));
                foreach(var o in Map.obstacles) r=Mathf.Min(r,.78f*Vector2.Distance(point,new Vector2(o.x,-o.z)));
                Towers.Add(new TowerState {
                    Index=Towers.Count, Position=point, Height=site.point.y, Port=mission==0 && Towers.Count==5,
                    Radius=mission==0?radii[Towers.Count]:Mathf.Clamp(r,.69f,Map.towers.Length<5?1.42f:1.14f),
                    Kind=(TowerKind)Enum.Parse(typeof(TowerKind),site.kind,true), Owner=site.owner,
                    Units=site.units,MaxUnits=site.max,Tier=site.tier,Dispatches=DispatchLimit
                });
            }
        }

        public static int Rank(TowerState tower)
        {
            return 1 + (tower.Units >= 10 ? 1 : 0) + (tower.Units >= 20 ? 1 : 0);
        }

        float Distance(TowerState a, TowerState b)
        {
            return Vector2.Distance(a.Position, b.Position)/Map.scale;
        }

        static Vector3 GroundPosition(TowerState tower)
        {
            return new Vector3(tower.Position.x, tower.Height, tower.Position.y);
        }

        public Vector3 FlightPosition(FlightState flight, float progress)
        {
            Vector3 a = GroundPosition(Towers[flight.From]);
            Vector3 b = GroundPosition(Towers[flight.To]);
            Vector3 position = Vector3.LerpUnclamped(a, b, progress);
            float length=Vector3.Distance(a,b);
            position.y += (Mission==0?.5f:.32f) + Mathf.Sin(progress*Mathf.PI)*(Mission==0?1+.13f*length:.38f+.065f*length);
            return position;
        }

        static int Strength(TowerState defender, FlightState flight)
        {
            int bonus = flight.Factory ? flight.Units / 5 : 0;
            int shield = defender.Kind == TowerKind.Guard && defender.Units > 0 ? 2 : 0;
            return Math.Max(0, flight.Units + bonus - shield);
        }

        static void ResolveOutcome(TowerState defender, int incoming, int attacker, bool factory, out int owner, out int units)
        {
            if (defender.Owner == attacker)
            {
                owner = attacker;
                units = defender.Units + incoming;
                return;
            }
            int power = incoming + (factory ? incoming / 5 : 0) - (defender.Kind == TowerKind.Guard && defender.Units > 0 ? 2 : 0);
            power = Math.Max(0, power);
            int left = defender.Units - power;
            owner = left < 0 ? attacker : defender.Owner;
            units = Math.Abs(left);
        }

        public bool Preview(int from, int to, out int sent, out int resultUnits, out int resultOwner)
        {
            sent = 0;
            resultUnits = 0;
            resultOwner = 0;
            if (from < 0 || from >= Towers.Count || to < 0 || to >= Towers.Count || from == to) return false;
            TowerState a = Towers[from];
            var path=Path(from,to);
            if(path.blocked) return false;
            sent = Math.Max(0,a.Units/2-path.hits.Sum(h=>Durability[h.index]));
            ResolveOutcome(Towers[to], sent, a.Owner, a.Kind == TowerKind.Factory, out resultOwner, out resultUnits);
            return true;
        }

        public bool CanDispatch(int index, int side)
        {
            if (index < 0 || index >= Towers.Count) return false;
            TowerState tower = Towers[index];
            return tower.Owner == side && tower.Units >= 2 && tower.Dispatches > 0;
        }

        public bool Send(int from, int to, int side)
        {
            if (State != MatchState.Ready && State != MatchState.Playing) return false;
            if (from == to || from < 0 || from >= Towers.Count || to < 0 || to >= Towers.Count) return false;
            TowerState tower = Towers[from];
            if (Path(from,to).blocked || !CanDispatch(from, side)) return false;
            State = MatchState.Playing;
            if (side == PlayerSide) Orders++;
            if (tower.Dispatches == DispatchLimit) tower.Recharge = DispatchSeconds;
            tower.Dispatches--;
            int units = tower.Units / 2;
            tower.Units -= units;
            float length = Distance(tower, Towers[to]);
            FlightState flight = new FlightState
            {
                From = from,
                To = to,
                Side = side,
                Units = units,
                Duration = Mission == 0 ? length / 3f : 0.55f + length / 7.5f,
                Factory = tower.Kind == TowerKind.Factory,
                Position = GroundPosition(tower)
            };
            flight.Position = FlightPosition(flight, 0f);
            Flights.Add(flight);
            return true;
        }

        public void Tick(float dt)
        {
            if (State != MatchState.Playing) return;
            int steps = Math.Max(1, Mathf.CeilToInt(dt / 0.02f));
            float step = dt / steps;
            for (int i = 0; i < steps && State != MatchState.Won && State != MatchState.Lost; i++) Step(step);
        }

        void Step(float dt)
        {
            Time += dt;
            for (int i = 0; i < Towers.Count; i++)
            {
                TowerState tower = Towers[i];
                if (tower.Owner == 0) continue;
                if (tower.Dispatches < DispatchLimit)
                {
                    tower.Recharge -= dt;
                    while (tower.Dispatches < DispatchLimit && tower.Recharge <= 0.000001f)
                    {
                        tower.Dispatches++;
                        tower.Recharge = tower.Dispatches == DispatchLimit ? 0f : DispatchSeconds + Math.Min(0f, tower.Recharge);
                    }
                }
                int before = Rank(tower);
                float speed = Mission == 0 ? 1f : (tower.Owner == PlayerSide ? 1f : 0.66f + 0.09f * tower.Tier) * (1f + 0.1f * (before - 1));
                tower.Growth += dt * (tower.Kind == TowerKind.Beacon ? 2f : 1f) * speed;
                int produced = Mathf.FloorToInt(tower.Growth + 0.000001f);
                tower.Growth = Math.Max(0f, tower.Growth - produced);
                if (tower.Units < tower.MaxUnits) tower.Units = Math.Min(tower.MaxUnits, tower.Units + produced);
            }

            for (int i = Flights.Count - 1; i >= 0; i--)
            {
                if (!Advance(Flights[i], dt)) Flights.RemoveAt(i);
            }
            Encounters();
            for (int i = 0; i < Towers.Count; i++)
            {
                TowerState tower = Towers[i];
                if (tower.SiegeUntil > 0f && tower.SiegeUntil <= Time + 0.000001f) ResolveSiege(tower);
            }

            bool alive = Towers.Any(t => t.Owner == PlayerSide) || Flights.Any(f => f.Side == PlayerSide);
            HashSet<int> enemies = new HashSet<int>(Towers.Where(t => t.Owner > 1).Select(t => t.Owner));
            bool won = enemies.Count == 0 && !Flights.Any(f => f.Side != PlayerSide);
            if (Mission != 0) won = won && Towers.All(t => t.Owner == PlayerSide);
            if (!alive || won)
            {
                State = alive ? MatchState.Won : MatchState.Lost;
                return;
            }

            aiTime -= dt;
            if (aiTime <= 0.000001f)
            {
                foreach (int side in enemies) Think(side);
                aiTime = Mission == 0 ? 2.7f : Math.Max(2.8f, 5.5f - Mission * 0.115f);
            }
        }

        bool Advance(FlightState flight, float dt)
        {
            if (flight.Arrived || flight.Clash != null) return true;
            flight.Progress = Math.Min(1f, flight.Progress + dt / Math.Max(0.01f, flight.Duration));
            var hits=Path(flight.From,flight.To).hits;
            while(flight.NextHit<hits.Length && hits[flight.NextHit].at<=flight.Progress)
            {
                int obstacle=hits[flight.NextHit++].index;
                int cost=Math.Min(flight.Units,Durability[obstacle]);
                Durability[obstacle]-=cost;
                flight.Units-=cost;
                if(flight.Units==0) return false;
            }
            float margin=Mathf.Min(.24f,.8f/Vector2.Distance(Towers[flight.From].Position,Towers[flight.To].Position));
            flight.Airborne = flight.Progress > margin && flight.Progress < 1-margin;
            flight.Position = FlightPosition(flight, flight.Progress);
            if (flight.Progress < 1f) return true;

            TowerState target = Towers[flight.To];
            if (target.Owner == flight.Side)
            {
                target.Units += flight.Units;
                return false;
            }
            if (target.SiegeUntil <= 0f) target.SiegeUntil = Time + SiegeSeconds;
            flight.Arrived = true;
            return true;
        }

        void Encounters()
        {
            for (int i = 0; i < Flights.Count; i++)
            {
                FlightState a = Flights[i];
                if (!a.Airborne || a.Clash != null) continue;
                for (int j = i + 1; j < Flights.Count; j++)
                {
                    FlightState b = Flights[j];
                    if (!b.Airborne || b.Clash != null || a.Side == b.Side) continue;
                    if ((a.Position - b.Position).sqrMagnitude > ContactDistance * ContactDistance) continue;
                    ClashState clash = new ClashState
                    {
                        Position = (a.Position + b.Position) * 0.5f,
                        Until = Time + ClashSeconds
                    };
                    a.Clash = clash;
                    b.Clash = clash;
                    clashes.Add(clash);
                    break;
                }
            }

            for (int i = clashes.Count - 1; i >= 0; i--)
            {
                ClashState clash = clashes[i];
                if (clash.Until > Time + 0.000001f) continue;
                List<FlightState> squads = Flights.Where(f => f.Clash == clash).ToList();
                Dictionary<int, int> totals = new Dictionary<int, int>();
                foreach (FlightState squad in squads)
                {
                    int value;
                    totals.TryGetValue(squad.Side, out value);
                    totals[squad.Side] = value + squad.Units;
                }
                List<KeyValuePair<int, int>> forces = totals.OrderByDescending(p => p.Value).ThenBy(p => p.Key).ToList();
                int winner = forces.Count > 0 ? forces[0].Key : 0;
                int second = forces.Count > 1 ? forces[1].Value : 0;
                int survivors = forces.Count > 0 ? forces[0].Value - second : 0;
                int left = survivors;
                for (int j = squads.Count - 1; j >= 0; j--)
                {
                    FlightState squad = squads[j];
                    squad.Units = squad.Side == winner ? Math.Min(left, squad.Units) : 0;
                    left -= squad.Units;
                    squad.Clash = null;
                }
                clashes.RemoveAt(i);
                Flights.RemoveAll(f => f.Units <= 0);
            }
        }

        void ResolveSiege(TowerState defender)
        {
            Dictionary<int, int> totals = new Dictionary<int, int>();
            foreach (FlightState flight in Flights.Where(f => f.To == defender.Index && f.Arrived))
            {
                int power = Strength(defender, flight);
                int value;
                totals.TryGetValue(flight.Side, out value);
                totals[flight.Side] = value + power;
            }
            int defenderUnits;
            totals.TryGetValue(defender.Owner, out defenderUnits);
            totals[defender.Owner] = defenderUnits + defender.Units;
            List<KeyValuePair<int, int>> forces = totals.OrderByDescending(p => p.Value).ThenBy(p => p.Key).ToList();
            int firstUnits = forces.Count > 0 ? forces[0].Value : 0;
            int secondUnits = forces.Count > 1 ? forces[1].Value : 0;
            int units = firstUnits - secondUnits;
            int owner = units == 0 ? defender.Owner : forces[0].Key;
            bool captured = owner != defender.Owner;
            if (captured)
            {
                defender.Owner = owner;
                defender.Growth = 0f;
                defender.Dispatches = 0;
                defender.Recharge = DispatchSeconds;
            }
            defender.Units = units;
            defender.SiegeUntil = 0f;
            Flights.RemoveAll(f => f.To == defender.Index && f.Arrived);
        }

        void Think(int side)
        {
            float best = float.NegativeInfinity;
            int bestFrom = -1;
            int bestTo = -1;
            for (int i = 0; i < Towers.Count; i++)
            {
                TowerState a = Towers[i];
                if (!CanDispatch(i, side) || a.Units < 8 - a.Tier) continue;
                for (int j = 0; j < Towers.Count; j++)
                {
                    if (i == j) continue;
                    TowerState b = Towers[j];
                    if (Flights.Any(f => f.Side == side && f.To == j && f.Progress < 1f)) continue;
                    int incoming = Flights.Where(f => f.To == j && f.Side != side).Sum(f => f.Units);
                    if (b.Owner == side && incoming <= b.Units) continue;
                    int sent;
                    int resultUnits;
                    int resultOwner;
                    if(!Preview(i, j, out sent, out resultUnits, out resultOwner)) continue;
                    int spare = resultOwner == side ? resultUnits : -resultUnits;
                    float travel = Distance(a, b) * (Mission == 0 ? 1f : 0.31f);
                    bool intercepts = sent==a.Units/2 && b.Owner != 0 && b.Owner != side && Flights.Any(f => f.To == i && f.From == j && f.Side != side && f.Clash == null && f.Progress < 0.65f);
                    float score = b.Owner == side ? 15f : intercepts ? 8f : spare - travel + (b.Kind == TowerKind.Beacon ? 5f : 0f) + (b.Owner != 0 ? 3f : 0f);
                    if (score > best)
                    {
                        best = score;
                        bestFrom = i;
                        bestTo = j;
                    }
                }
            }
            if (bestFrom >= 0 && (best > (Mission == 0 ? -9f : -3f) || Towers[bestFrom].Units >= Towers[bestFrom].MaxUnits)) Send(bestFrom, bestTo, side);
        }
    }
}
