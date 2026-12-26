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

    public enum ImpactKind { Contact, Aid, Capture }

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
        public float InspireUntil;
        public float IronWallUntil;
        public float FrozenUntil;
        public float LastPlayerDispatchTime = -100f;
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

    public struct AttackResult
    {
        public int Units, Bonus, Block, Wall;
        public int Power => Units + Bonus - Block - Wall;
        public void Add(AttackResult wave)
        {
            Units += wave.Units;
            Bonus += wave.Bonus;
            Block += wave.Block;
            Wall += wave.Wall;
        }
    }

    public struct DispatchPreview
    {
        public int Sent, Arriving, Power, Routes, Blocked, Timely;
        public AttackResult Attack;
        public float Duration;
    }

    public struct Front
    {
        public int Incoming, Friendly, Attack, EnemyWave, Support, OwnAttack;
        public float FirstArrival, Deadline;
    }

    public sealed partial class MatchModel
    {
        public const int PlayerSide = 1;
        public const int DispatchLimit = 2;
        public const float DispatchSeconds = 5f;
        public static float SiegeSeconds => Mathf.Max(.1f, SkyrelayBalance.Current.SiegeWindow);
        public const float InspireSeconds = 4f, InspireMultiplier = 1.35f;
        public static float NeutralSeconds => Mathf.Max(.1f, SkyrelayBalance.Current.NeutralWindow);
        public const float ClashSeconds = 0.9f;
        public const float ContactDistance = 0.65f;

        public readonly int Mission;
        public readonly SkyrelayBalance Rules;
        public bool Harbor => Mission == 20;
        public float CaptureSeconds => Mathf.Max(.1f, Rules.SiegeWindow) + (Harbor || Mission < 8 ? 0 : HasWarFog ? .55f : .25f);
        public float GrowthPace => Mission == 0 || Harbor ? 1 : Mission < 8 ? .91f : HasWarFog ? .79f : .86f;
        public float MarchPace => Mission == 0 || Harbor ? 1 : Mission < 8 ? .95f : HasWarFog ? .78f : .85f;
        public readonly string Title;
        public readonly List<TowerState> Towers = new List<TowerState>();
        public readonly List<FlightState> Flights = new List<FlightState>();
        public MatchState State = MatchState.Ready;
        public float Time;
        public int Orders;
        public event Action<Vector3, int, ImpactKind> Impact;
        public event Action<int, int, ImpactKind> TowerImpact;
        public event Action<Vector3> AirClash;
        public event Action<int, int> Produced, Reinforced;
        public event Action<int, AttackResult> SiegeResolved;

        readonly List<ClashState> clashes = new List<ClashState>();
        float aiTime;

        static Atlas atlas;
        static Chart[] Maps => (atlas ??= ArchipelagoMap.Extend(JsonUtility.FromJson<Atlas>(Resources.Load<TextAsset>("Voyage").text))).maps;
        public static int MissionCount => Maps.Length;
        public static string MissionName(int mission) => Maps[mission].title;
        public readonly Chart Map;
        public readonly int[] Durability;
        public readonly bool Conquest;
        public const int FirstCardMission = 8;
        public readonly BattleGoal Goal;
        public readonly Difficulty DifficultyLevel;
        readonly int[] forecastHp;
        readonly List<int> forecastUnits = new List<int>();
        readonly List<(float time, int wave, int obstacle)> contacts = new List<(float, int, int)>();
        readonly int[] attackBySide = new int[5];
        readonly Front[] aiFronts;
        readonly int[] weakest;
        bool forecastDirty = true;
        public Chart.Route Path(int from,int to) => Map.routes[from*Towers.Count+to];

        public MatchModel(int mission, Difficulty difficulty = Difficulty.Captain, bool tactical = true) : this(mission, difficulty, tactical, 0) { }

        internal MatchModel(int mission, Difficulty difficulty, bool tactical, int lesson)
        {
            Mission = mission;
            Rules = Harbor ? SkyrelayBalance.Current.HarborRules() : SkyrelayBalance.Current;
            DifficultyLevel = difficulty;
            Map = Maps[mission];
            Title = Map.title;
            Durability = Map.obstacles.Select(o=>o.hp).ToArray();
            forecastHp = new int[Durability.Length];
            aiFronts = new Front[Map.towers.Length];
            weakest = new int[Map.towers.Length];
            scouts = new float[known.Length,Map.towers.Length];
            prizes = new CardKind?[Map.towers.Length];
            landmarks = new int[Map.towers.Length];
            aiTime = mission == 0 ? 5.4f : mission == 3 ? 1f : mission >= 24 ? 2.5f : 6f;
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
            if (lesson != 0) SetPracticeSites(lesson);
            else PrepareRivals();
            Conquest = Towers.Exists(t => t.Owner > PlayerSide);
            Goal = new BattleGoal(this, tactical);
            CardsEnabled = lesson >= 3 || lesson == 0 && mission >= FirstCardMission;
            if (!CardsEnabled) return;
            if (lesson == 0)
            {
                PrepareIslands();
                InitializeHands();
            }
            else
            {
                PlayerHand.AddRange(lesson == 3
                    ? new[] { CardKind.Conscript, CardKind.Skyfire, CardKind.ForcedMarch }
                    : new[] { CardKind.FrostSeal, CardKind.IronWall, CardKind.Thunderstorm });
                EnemyHand.AddRange(new[] { CardKind.Conscript, CardKind.ForcedMarch, CardKind.Thunderstorm });
                enemyCardTime[2] = Rules.InitialDelay(DifficultyLevel);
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

        public Vector3 FlightPosition(FlightState flight, float progress) => FlightPosition(flight.From, flight.To, progress);

        public Vector3 FlightPosition(int from, int to, float progress)
        {
            Vector3 a = GroundPosition(Towers[from]);
            Vector3 b = GroundPosition(Towers[to]);
            Vector3 position = Vector3.LerpUnclamped(a, b, progress);
            float length=Vector3.Distance(a,b);
            position.y += (Mission==0?.5f:.32f) + Mathf.Sin(progress*Mathf.PI)*(Mission==0?1+.13f*length:.38f+.065f*length);
            return position;
        }

        // Per surviving wave. Credit only the points actually removed by each defence.
        AttackResult AttackAt(TowerState defender, int units, bool factory, float settlement)
        {
            var cfg = Rules;
            var hit = new AttackResult { Units = units };
            if (factory) hit.Bonus = units / Math.Max(1, cfg.FactoryUnitsPerBonus);
            if (defender.Kind == TowerKind.Guard && defender.Units > 0)
                hit.Block = Math.Min(hit.Power, cfg.GuardBlock);
            if (hit.Power > 0 && defender.IronWallUntil > settlement)
            {
                float mult = Mathf.Clamp01(1f - cfg.IronWallDamageReduction);
                hit.Wall = hit.Power - Math.Max(1, Mathf.RoundToInt(hit.Power * mult));
            }
            return hit;
        }

        public float Production(TowerState tower) => tower.Units >= tower.MaxUnits ? 0 : GrowthStep(tower, 1);

        // Capped towers retain their original fractional cycle, but never report phantom recruits.
        float GrowthStep(TowerState tower, float dt)
        {
            if (tower.Owner == 0 || tower.FrozenUntil > Time) return 0;
            var cfg = Rules;
            bool inspired = tower.Owner == PlayerSide && tower.InspireUntil > Time && tower.SiegeUntil <= 0f;
            float speed = Mission == 0 ? 1f : (tower.Owner == PlayerSide ? 1f : cfg.RivalProductionBase + .09f * tower.Tier)
                * (1f + .1f * (Rank(tower) - 1));
            speed *= inspired ? InspireMultiplier : 1f;
            speed *= tower.IronWallUntil > Time ? cfg.IronWallGrowthMultiplier : 1f;
            return dt * (tower.Kind == TowerKind.Beacon ? cfg.BeaconProduction : 1f) * speed
                * Mathf.Max(.1f, cfg.ProductionRate) * GrowthPace * WeatherGrowth(tower);
        }

        float TravelTime(int from, int to)
        {
            float length = Distance(Towers[from], Towers[to]);
            float duration = Mission == 0 ? length / 3f : 0.55f + length / 7.5f;
            var cfg = Rules;
            // Lock the route speed on dispatch, even if the flag changes mid-flight.
            bool aid = Towers[from].Owner == Towers[to].Owner;
            float pace = aid ? (1 + MarchPace)*.5f : MarchPace;
            return duration * RouteCost(Towers[from].Owner,from,to) / Mathf.Max(.1f, pace * (aid ? cfg.ReliefSpeed : cfg.MarchSpeed));
        }

        float Remaining(FlightState flight, float progress = 1f)
        {
            float delay = flight.Clash == null ? 0 : Mathf.Max(0, flight.Clash.Until - Time);
            return delay + FlightSeconds(flight.Side, (progress - flight.Progress) * flight.Duration, delay);
        }

        // Replay contacts in time order on scratch data. A wall hit by the first
        // wave may be gone when a later wave arrives, even on a different route.
        int forecastSide;
        void Forecast(int side, int sources = 0, int to = -1)
        {
            if (sources == 0 && !forecastDirty && forecastSide == side) return;
            forecastSide = side;
            forecastDirty = sources != 0;
            // Terrain maps are public. Inside fog only the original maximum cost is known.
            for (int i=0; i<forecastHp.Length; i++)
                forecastHp[i] = ObstacleVisibleTo(side,i) ? Durability[i] : Map.obstacles[i].hp;
            forecastUnits.Clear();
            contacts.Clear();
            for (int i = 0; i < Flights.Count; i++)
            {
                var f = Flights[i];
                if (!FlightVisibleTo(side,f)) { forecastUnits.Add(0); continue; }
                int units = f.Units;
                if (f.Clash != null)
                    foreach (var rival in Flights)
                        if (rival.Clash == f.Clash && rival.Side != f.Side && FlightVisibleTo(side,rival)) units = Math.Max(0, units - rival.Units);
                forecastUnits.Add(units);
                var hits = Path(f.From, f.To).hits;
                for (int h = f.NextHit; h < hits.Length; h++)
                    contacts.Add((Remaining(f, hits[h].at), i, hits[h].index));
            }
            for (int from = 0; sources != 0; from++, sources >>= 1)
            {
                if ((sources & 1) == 0) continue;
                int wave = forecastUnits.Count;
                forecastUnits.Add(Towers[from].Units / 2);
                foreach (var hit in Path(from, to).hits) contacts.Add((FlightSeconds(Towers[from].Owner, TravelTime(from, to) * hit.at), wave, hit.index));
            }
            contacts.Sort();
            foreach (var hit in contacts)
            {
                int loss = Math.Min(forecastUnits[hit.wave], forecastHp[hit.obstacle]);
                forecastUnits[hit.wave] -= loss;
                forecastHp[hit.obstacle] -= loss;
            }
        }

        public bool Preview(int from, int to, out DispatchPreview preview)
        {
            preview = default;
            if (from < 0 || from >= Towers.Count || to < 0 || to >= Towers.Count || from == to) return false;
            if (!RouteOpen(Towers[from].Owner,from,to)) return false;
            preview = PreviewGroup(1 << from, to, Towers[from].Owner);
            return preview.Routes != 0;
        }

        // A bit per tower makes duplicates impossible. Forecast and launch in the
        // same order, paying shared hazards once but guard and workshop per wave.
        public int Eligible(int sources, int side)
        {
            int result = 0;
            for (int i = 0; i < Towers.Count; i++)
                if ((sources & (1 << i)) != 0 && CanDispatch(i, side)) result |= 1 << i;
            return result;
        }

        public DispatchPreview PreviewGroup(int sources, int to, int side, float deadline = float.PositiveInfinity,
            DispatchPreview[] routes = null, bool atSettlement = false)
        {
            DispatchPreview result = default;
            if (routes != null) Array.Clear(routes, 0, routes.Length);
            if (to < 0 || to >= Towers.Count) return result;
            int valid = Eligible(sources, side) & ~(1 << to);
            bool hazards = false;
            for (int i = 0; i < Towers.Count; i++)
            {
                if ((valid & (1 << i)) == 0) continue;
                if (!RouteOpen(side,i,to))
                {
                    valid &= ~(1 << i);
                    result.Blocked++;
                }
                else hazards |= Path(i, to).hits.Length > 0;
            }
            if (valid == 0) return result;
            var target = Towers[to];
            float window = target.Owner == 0 ? NeutralSeconds : CaptureSeconds;
            float close = target.SiegeUntil > 0 ? target.SiegeUntil - Time : deadline;
            // The HUD projects known expirations. Preserve commanders' original snapshot heuristic.
            bool pendingWall = atSettlement && target.IronWallUntil > Time && target.SiegeUntil == 0;
            if (pendingWall) close = Mathf.Min(close, ReadFront(to, side).Deadline);
            if (hazards) Forecast(side, valid, to);
            if (pendingWall)
            {
                int wave = Flights.Count;
                for (int i = 0; i < Towers.Count; i++)
                {
                    if ((valid & (1 << i)) == 0) continue;
                    if (!hazards || forecastUnits[wave++] > 0)
                        close = Mathf.Min(close, FlightSeconds(side, TravelTime(i, to)) + window);
                }
            }
            for (int i = 0; i < Towers.Count; i++)
            {
                if ((valid & (1 << i)) == 0) continue;
                int sent = Towers[i].Units / 2;
                int arriving = hazards ? forecastUnits[Flights.Count + result.Routes] : sent;
                float duration = FlightSeconds(side, TravelTime(i, to));
                float settlement = atSettlement ? Time + (duration <= close ? close : duration + window) : Time;
                var hit = target.Owner == side ? new AttackResult { Units = arriving }
                    : AttackAt(target, arriving, Towers[i].Kind == TowerKind.Factory, settlement);
                result.Attack.Add(hit);
                int power = hit.Power;
                if (routes != null)
                    routes[i] = new DispatchPreview { Sent = sent, Arriving = arriving, Power = power, Attack = hit, Duration = duration };
                result.Routes++;
                result.Sent += sent;
                result.Arriving += arriving;
                result.Power += power;
                if (duration <= deadline) result.Timely += arriving;
                if (arriving > 0) result.Duration = Mathf.Max(result.Duration, duration);
            }
            return result;
        }

        public int SendGroup(int sources, int to, int side)
        {
            int sent = 0;
            for (int i = 0; i < Towers.Count; i++)
                if ((sources & (1 << i)) != 0 && Send(i, to, side)) sent++;
            return sent;
        }

        public Front ReadFront(int index, int side = PlayerSide, bool atSettlement = false)
        {
            if (!VisibleTo(side,index)) return new Front {FirstArrival=float.PositiveInfinity, Deadline=float.PositiveInfinity};
            var target = Towers[index];
            var front = new Front { FirstArrival = float.PositiveInfinity, Deadline = target.SiegeUntil - Time };
            Forecast(side);
            Array.Clear(attackBySide, 0, attackBySide.Length);
            for (int i = 0; i < Flights.Count; i++)
            {
                var f = Flights[i];
                if (f.To != index || forecastUnits[i] == 0) continue;
                if (f.Side == side && !f.Arrived) front.Friendly += forecastUnits[i];
                if (f.Side == target.Owner)
                {
                    front.Support += forecastUnits[i];
                    continue;
                }
                if (f.Arrived)
                {
                    attackBySide[f.Side] += AttackAt(target, f.Units, f.Factory, atSettlement ? target.SiegeUntil : Time).Power;
                    front.Attack = Math.Max(front.Attack, attackBySide[f.Side]);
                    if (f.Side == side) front.OwnAttack = attackBySide[f.Side];
                }
                else
                {
                    front.Incoming += forecastUnits[i];
                    if (f.Side != side) front.EnemyWave += forecastUnits[i];
                    front.FirstArrival = Mathf.Min(front.FirstArrival, Remaining(f));
                }
            }
            if (target.SiegeUntil == 0)
                front.Deadline = front.FirstArrival + (target.Owner == 0 ? NeutralSeconds : CaptureSeconds);
            return front;
        }

        public bool CanDispatch(int index, int side)
        {
            if (index < 0 || index >= Towers.Count) return false;
            TowerState tower = Towers[index];
            if (tower.FrozenUntil > Time) return false;
            return side > 0 && tower.Owner == side && tower.Units >= 2 && tower.Dispatches > 0;
        }

        public bool Send(int from, int to, int side)
        {
            if (State != MatchState.Ready && State != MatchState.Playing) return false;
            if (from == to || from < 0 || from >= Towers.Count || to < 0 || to >= Towers.Count) return false;
            TowerState tower = Towers[from];
            if (!CanDispatch(from, side) || !RouteOpen(side,from,to)) return false;
            bool opening = State == MatchState.Ready;
            State = MatchState.Playing;
            if (side == PlayerSide)
            {
                Orders++;
                tower.LastPlayerDispatchTime = Time;
            }
            if (tower.Dispatches == DispatchLimit) tower.Recharge = DispatchSeconds;
            tower.Dispatches--;
            int units = tower.Units / 2;
            tower.Units -= units;
            FlightState flight = new FlightState
            {
                From = from,
                To = to,
                Side = side,
                Units = units,
                Duration = TravelTime(from, to),
                Factory = tower.Kind == TowerKind.Factory,
                Position = GroundPosition(tower)
            };
            flight.Position = FlightPosition(flight, 0f);
            Flights.Add(flight);
            ObserveRelief(flight);
            forecastDirty = true;
            if (opening && Goal.Type == Objective.Relief) Send(6, Goal.Site, 2);
            return true;
        }

        public void Tick(float dt)
        {
            if (State != MatchState.Playing || dt <= 0) return;
            int steps = Math.Max(1, Mathf.CeilToInt(dt / 0.02f));
            float step = dt / steps;
            for (int i = 0; i < steps && State != MatchState.Won && State != MatchState.Lost; i++) Step(step);
        }

        void Step(float dt)
        {
            bool eclipse = SkyEvent == 4 && EventActive;
            Time += dt;
            if (eclipse && !EventActive) Remember();
            if (Goal.Site >= 0) Goal.Advance(Towers[Goal.Site].Owner, dt);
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
                if (tower.FrozenUntil <= Time)
                {
                    tower.Growth += GrowthStep(tower, dt);
                    int produced = Mathf.FloorToInt(tower.Growth + 0.000001f);
                    tower.Growth = Math.Max(0f, tower.Growth - produced);
                    int added = Math.Min(produced, tower.MaxUnits - tower.Units);
                    if (added > 0)
                    {
                        tower.Units += added;
                        Produced?.Invoke(i, added);
                    }
                }
            }

            forecastDirty = true;
            for (int i = 0; i < Flights.Count; i++)
            {
                if (!Advance(Flights[i], dt)) Flights.RemoveAt(i--);
            }
            Encounters();
            for (int i = 0; i < Towers.Count; i++)
            {
                TowerState tower = Towers[i];
                if (tower.SiegeUntil > 0f && tower.SiegeUntil <= Time + 0.000001f) ResolveSiege(tower);
            }

            bool alive = false, hostileFlight = false, neutral = false;
            int enemies = 0;
            foreach (var tower in Towers)
            {
                if (tower.Owner == PlayerSide) alive = true;
                else if (tower.Owner == 0) neutral = true;
                else enemies |= 1 << tower.Owner;
            }
            foreach (var flight in Flights)
            {
                if (flight.Side == PlayerSide) alive = true;
                else hostileFlight = true;
            }
            // The first chart teaches capture with no opponent. Others end on the last hostile force.
            bool eliminated = enemies == 0 && !hostileFlight && (Conquest || !neutral);
            State = alive ? Goal.Result(this, eliminated) : MatchState.Lost;
            if (State != MatchState.Playing) return;

            StepCardEffects(dt, enemies);

            if (Harbor)
            {
                HarborStep(dt, enemies);
                return;
            }
            aiTime -= dt;
            if (aiTime <= 0.000001f)
            {
                for (int side = 2; side < attackBySide.Length; side++)
                    if ((enemies & (1 << side)) != 0) Think(side);
                float delay = MoonAssault && DifficultyLevel == Difficulty.Captain ? .6f :
                    Mission >= 24 ? .3f : HasWarFog ? 1.4f : 0;
                aiTime = Mission == 0 ? 2.7f : delay + (DifficultyLevel switch
                {
                    Difficulty.Scout => Math.Max(3.4f, 6.0f - Mission * 0.10f),
                    Difficulty.Admiral => Math.Max(1.9f, 3.9f - Mission * 0.09f),
                    _ => Math.Max(2.2f, 4.5f - Mission * 0.10f)
                });
            }
        }

        bool Advance(FlightState flight, float dt)
        {
            if (flight.Arrived || flight.Clash != null) return true;
            float speedMul = FlightSpeedMultiplier(flight);
            flight.Progress = Math.Min(1f, flight.Progress + dt * speedMul / Math.Max(0.01f, flight.Duration));
            var hits=Path(flight.From,flight.To).hits;
            while(flight.NextHit<hits.Length && hits[flight.NextHit].at<=flight.Progress)
            {
                int obstacle=hits[flight.NextHit++].index;
                int cost=Math.Min(flight.Units,Durability[obstacle]);
                Durability[obstacle]-=cost;
                flight.Units-=cost;
                if (cost > 0) Impact?.Invoke(FlightPosition(flight, hits[flight.NextHit-1].at), flight.Side, ImpactKind.Contact);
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
                Reinforced?.Invoke(target.Index, flight.Units);
                Goal.Reinforce(flight);
                Impact?.Invoke(GroundPosition(target), flight.Side, ImpactKind.Aid);
                TowerImpact?.Invoke(target.Index, flight.Side, ImpactKind.Aid);
                return false;
            }
            if (target.SiegeUntil <= 0f) target.SiegeUntil = Time + (target.Owner == 0 ? NeutralSeconds : CaptureSeconds);
            Impact?.Invoke(flight.Position, flight.Side, ImpactKind.Contact);
            TowerImpact?.Invoke(target.Index, flight.Side, ImpactKind.Contact);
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
                    bool sameLaneCross = a.From == b.To && a.To == b.From &&
                        a.Progress + b.Progress >= 0.94f && a.Progress + b.Progress <= 1.08f;
                    if (!sameLaneCross && (a.Position - b.Position).sqrMagnitude > ContactDistance * ContactDistance) continue;
                    ClashState clash = new ClashState
                    {
                        Position = (a.Position + b.Position) * 0.5f,
                        Until = Time + ClashSeconds
                    };
                    a.Clash = clash;
                    b.Clash = clash;
                    clashes.Add(clash);
                    Impact?.Invoke(clash.Position, a.Side, ImpactKind.Contact);
                    AirClash?.Invoke(clash.Position);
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
            var report = new AttackResult();
            foreach (FlightState flight in Flights.Where(f => f.To == defender.Index && f.Arrived))
            {
                var hit = AttackAt(defender, flight.Units, flight.Factory, Time);
                report.Add(hit);
                int power = hit.Power;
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
            defender.Units = units;
            defender.SiegeUntil = 0f;
            if (captured)
            {
                defender.Owner = owner;
                defender.Growth = 0f;
                defender.Dispatches = 0;
                defender.Recharge = DispatchSeconds;
                defender.FrozenUntil = 0f;
                defender.IronWallUntil = 0f;
                defender.InspireUntil = owner == PlayerSide ? Time + InspireSeconds : 0f;
                Occupied(owner,defender.Index);
                Impact?.Invoke(GroundPosition(defender), owner, ImpactKind.Capture);
                TowerImpact?.Invoke(defender.Index, owner, ImpactKind.Capture);
            }
            SiegeResolved?.Invoke(defender.Index, report);
            Flights.RemoveAll(f => f.To == defender.Index && f.Arrived);
        }

        // Rally only toward a stronger forward tower, never shuttle the same
        // garrison back and forth. Leave a viable capture ahead of a rally.
        float SupplyScore(int from, int to, DispatchPreview preview)
        {
            var a = Towers[from];
            var b = Towers[to];
            var front = aiFronts[to];
            if (preview.Arriving == 0 || preview.Duration > front.Deadline) return float.NegativeInfinity;
            if (front.Attack + front.Incoming > b.Units + front.Support)
            {
                bool key = CampaignTactics(a.Owner) && (to == Goal.Site || b.Kind != TowerKind.Tower);
                return (key ? 40 : 30) + preview.Arriving - preview.Duration;
            }
            if (DifficultyLevel == Difficulty.Scout || a.Units < 14 || weakest[to] == int.MaxValue || b.Units >= b.MaxUnits * 1.5f)
                return float.NegativeInfinity;
            if (weakest[from] == int.MaxValue) return 4 + preview.Arriving - preview.Duration;
            if (b.Units < a.Units || (b.Units == a.Units && to > from) ||
                a.Units / 2 > weakest[from] || b.Units / 2 > weakest[to] + 4)
                return float.NegativeInfinity;
            return 3 - preview.Duration;
        }

        float AttackScore(TowerState target, Front front, DispatchPreview preview)
        {
            int opposition = target.Units;
            int committed = 0;
            float objective = target.Kind == TowerKind.Beacon ? 5f : 0f;
            if (preview.Duration <= front.Deadline)
            {
                committed = front.OwnAttack;
                if (committed > target.Units && committed == front.Attack) return float.NegativeInfinity;
                if (committed < front.Attack) opposition = Math.Max(opposition, front.Attack);
            }
            else if (target.SiegeUntil > 0)
            {
                // A late wave fights the survivors, not the original garrison.
                if (front.OwnAttack > target.Units && front.OwnAttack == front.Attack) return float.NegativeInfinity;
                opposition = Math.Abs(target.Units - front.Attack);
                if (front.Attack > target.Units) objective += 5f;
            }
            int spare = preview.Power + committed - opposition;
            if (target.Owner != 0) objective += 3f;
            if (spare > 0) objective += 3f;
            return spare + objective;
        }

        void Think(int side)
        {
            if (DifficultyLevel == Difficulty.Admiral) ReadEconomy(side);
            for (int i = 0; i < Towers.Count; i++)
            {
                aiFronts[i] = ReadFront(i, side);
                weakest[i] = int.MaxValue;
                for (int j = 0; j < Towers.Count; j++)
                    if (RouteOpen(side,i,j) && Towers[j].Owner != side)
                        weakest[i] = Math.Min(weakest[i], Towers[j].Units);
            }
            float best = float.NegativeInfinity;
            int sources = 0;
            int bestTo = -1;
            for (int i = 0; i < Towers.Count; i++)
            {
                TowerState a = Towers[i];
                if (!CanDispatch(i, side) || a.Units < 8 - a.Tier) continue;
                int danger = aiFronts[i].Attack + aiFronts[i].Incoming;
                bool mustHold = danger > a.Units - a.Units / 2;
                if (mustHold && a.SiegeUntil > 0) continue;
                for (int j = 0; j < Towers.Count; j++)
                {
                    if (!RouteOpen(side,i,j)) continue;
                    TowerState b = Towers[j];
                    var front = aiFronts[j];
                    if (front.Friendly > 0) continue;
                    if (!Preview(i, j, out var preview)) continue;
                    bool intercepts = DifficultyLevel != Difficulty.Scout && preview.Arriving == preview.Sent &&
                        Intercepts(i, j, side, preview);
                    if (mustHold && !intercepts) continue;
                    float score;
                    if (b.Owner == side)
                    {
                        score = SupplyScore(i, j, preview);
                    }
                    else
                    {
                        float travel = Distance(a, b) * (Mission == 0 ? 1f : .31f);
                        score = intercepts ? 12f : AttackScore(b, front, preview) - travel;
                        // Don't let a high strategic value turn a futile attack into a priority.
                        if (!intercepts && DifficultyLevel == Difficulty.Admiral && b.Owner != 0 &&
                            b.SiegeUntil == 0 && preview.Arriving == preview.Sent &&
                            preview.Power <= b.Units + front.Support && a.Units < a.MaxUnits)
                            continue;
                    }
                    score += Priority(b, side, preview);
                    if (DifficultyLevel != Difficulty.Scout && b.Owner != side && a.Units >= Mathf.CeilToInt(a.MaxUnits * 0.80f))
                        score += 4.5f;
                    if (score > best)
                    {
                        best = score;
                        sources = 1 << i;
                        bestTo = j;
                    }
                }
            }
            if (DifficultyLevel != Difficulty.Scout || Goal.Type == Objective.Hold)
                Coordinate(side, ref best, ref sources, ref bestTo);
            diversion[side] = donor[side] = -1;
            if (sources == 0) return;
            if (best <= (Mission == 0 ? -9f : -3f))
            {
                bool full = false;
                foreach (var t in Towers)
                {
                    int capTrigger = DifficultyLevel == Difficulty.Scout ? t.MaxUnits : Mathf.CeilToInt(t.MaxUnits * 0.82f);
                    if ((sources & (1 << t.Index)) != 0 && t.Units >= capTrigger) full = true;
                }
                if (!full) return;
            }
            if (Harbor && side == 2 && Towers[bestTo].Owner != side)
            {
                Muster(sources, bestTo);
                return;
            }
            SendGroup(sources, bestTo, side);
            if (DifficultyLevel == Difficulty.Admiral || Counterattack(side)) CoverFlank(side, sources, bestTo);
        }
    }
}
