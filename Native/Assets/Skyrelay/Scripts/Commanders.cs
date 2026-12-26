using System;
using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        readonly FlightState scout = new FlightState();
        readonly int[] production = new int[5];
        readonly int[] diversion = { -1, -1, -1, -1, -1 };
        readonly int[] donor = { -1, -1, -1, -1, -1 };

        bool CampaignTactics(int side) => side != PlayerSide && DifficultyLevel != Difficulty.Scout &&
            Mission >= 8 && Mission != 15;
        bool Counterattack(int side) => CampaignTactics(side) && Mission >= 16;

        // Work on live copies only. Rear outposts open a reinforcement
        // route. Coalitions share command but still pay for every order.
        void PrepareRivals()
        {
            var cfg = Rules;
            int reserve = Mission switch
            {
                0 => -4,
                5 => 3,
                6 or 10 or 18 => 2,
                20 => 6,
                7 or 19 => -2,
                8 => 1,
                9 => cfg.MidReserves,
                11 => 4,
                12 => -1,
                13 => 5,
                16 => cfg.LateReserves,
                17 => 2,
                21 => -3,
                _ => 0
            };
            if (Mission == 14) Towers[2].Owner = 2;
            if (Mission == 17) Towers[4].Owner = 2;
            foreach (var t in Towers)
            {
                if (t.Owner <= PlayerSide) continue;
                if (Mission is 16 or 20 or 21) t.Owner = 2;
                if (t.Owner == 2 || Mission is 7 or 19)
                    t.Units = Mathf.Clamp(t.Units + reserve, 1, t.MaxUnits);
            }
        }

        public int WarningTarget { get; private set; } = -1;
        public int WarningSources { get; private set; }
        public float LaunchAt { get; private set; }

        void Muster(int sources, int target)
        {
            WarningSources = sources;
            WarningTarget = target;
            LaunchAt = Time + (DifficultyLevel == Difficulty.Scout ? 5 : DifficultyLevel == Difficulty.Admiral ? 3 : 3.5f);
        }

        // Commit to a single lane. A frozen or captured donor cannot be replaced at launch.
        void HarborStep(float dt, int enemies)
        {
            if (WarningTarget >= 0)
            {
                if (Time < LaunchAt) return;
                if (Towers[WarningTarget].Owner != 2)
                    SendGroup(WarningSources, WarningTarget, 2);
                WarningTarget = -1;
                WarningSources = 0;
                aiTime = DifficultyLevel == Difficulty.Scout ? 5 : DifficultyLevel == Difficulty.Admiral ? 2 : 3;
                return;
            }
            aiTime -= dt;
            if (aiTime > 0 || (enemies & (1 << 2)) == 0) return;
            Think(2);
            aiTime = 1.8f;
        }

        void ReadEconomy(int side)
        {
            Array.Clear(production, 0, production.Length);
            foreach (var tower in Towers)
                if (VisibleTo(side,tower.Index) && tower.Owner != 0) production[tower.Owner] += tower.Kind == TowerKind.Beacon ? 2 : 1;
        }

        bool Intercepts(int from, int to, int side, DispatchPreview order)
        {
            foreach (var f in Flights)
            {
                if (f.Side == side || f.Arrived || f.Clash != null || !FlightVisibleTo(side,f) || !VisibleTo(side,f.To)) continue;
                var destination = Towers[f.To];
                bool defending = destination.Owner == side;
                if (defending && f.To == from && f.From == to && f.Progress < .65f) return true;
                if (DifficultyLevel != Difficulty.Admiral || order.Sent < f.Units) continue;
                var front = aiFronts[f.To];
                bool relief = destination.Owner == f.Side && front.OwnAttack > destination.Units &&
                    destination.Units + f.Units >= front.OwnAttack && Remaining(f) <= front.Deadline;
                if (!relief && !(defending && f.Units + front.Attack > destination.Units)) continue;
                // Samples are on the same 3D flight arcs used for live encounters.
                scout.From = from;
                scout.To = to;
                for (int k = 3; k <= 9; k++)
                {
                    float t = k / 12f;
                    float other = f.Progress + t * order.Duration / f.Duration;
                    if (other > .75f) break;
                    if (other >= .25f && (FlightPosition(scout, t) - FlightPosition(f, other)).sqrMagnitude <
                        ContactDistance * ContactDistance) return true;
                }
            }
            return false;
        }

        // After showing pressure on one flank, exploit the actual donor of
        // reinforcements. If no one took the bait, keep the normal ranking.
        void ObserveRelief(FlightState wave)
        {
            if (Towers[wave.To].Owner != wave.Side) return;
            for (int side = 2; side < diversion.Length; side++)
                if ((DifficultyLevel == Difficulty.Admiral || Counterattack(side)) && side != wave.Side && wave.To == diversion[side] &&
                    VisibleTo(side,wave.To) && VisibleTo(side,wave.From)) donor[side] = wave.From;
        }

        float Priority(TowerState target, int side, DispatchPreview order)
        {
            float bonus = target.Owner != side && RewardAt(target.Index).HasValue && !RewardSpent(target.Index) ? 3 : 0;
            var front = aiFronts[target.Index];
            if (target.Index == Goal.Site)
            {
                if (target.Owner == side) bonus = front.Incoming + front.Attack > 0 ? 16 : 0;
                else if (Goal.Type == Objective.Control) bonus = 12 + Goal.RivalSeconds * .2f;
                else if (Goal.Type == Objective.Relief || Goal.Type == Objective.Hold) bonus = 9;
            }
            if (DifficultyLevel == Difficulty.Scout || target.Owner == side) return bonus;
            if (target.Owner == PlayerSide)
            {
                bool justEmptied = !HasWarFog && target.LastPlayerDispatchTime >= 0f && Time - target.LastPlayerDispatchTime <= 4.5f;
                bool vulnerable = target.Dispatches == 0 || justEmptied;
                if (vulnerable && order.Power + front.OwnAttack > target.Units + front.Support)
                    bonus += DifficultyLevel == Difficulty.Admiral ? 9f : 6.5f;
                else if (justEmptied && target.Units <= 10)
                    bonus += DifficultyLevel == Difficulty.Admiral ? 5f : 3.5f;
            }
            if (CampaignTactics(side))
            {
                if (target.Kind == TowerKind.Beacon) bonus += 4;
                if (target.Kind == TowerKind.Factory) bonus += 2;
                if (target.Owner == PlayerSide && Counterattack(side) &&
                    (target.Dispatches == 0 || target.Index == donor[side] || target.Index == Goal.Site))
                    bonus += Rules.CounterWeight;
            }
            if (DifficultyLevel != Difficulty.Admiral) return bonus;
            if (order.Arriving == 0) return bonus - 8;
            if (target.Kind == TowerKind.Beacon) bonus += 7;
            if (target.Kind == TowerKind.Factory) bonus += 3;
            if (target.Owner != 0)
            {
                bonus += Mathf.Clamp(production[target.Owner] - production[side], -1, 3) * 4;
                if (target.Dispatches == 0) bonus += 5;
                // Don't keep chasing a diversion once its relief force is committed.
                if (front.Support > 0) bonus -= Math.Min(15, front.Support);
                if (order.Power <= target.Units && front.OwnAttack == 0 && target.SiegeUntil == 0) bonus -= 8;
            }
            return bonus + (donor[side] == target.Index ? 18 : 0) - order.Duration;
        }

        void Coordinate(int side, ref float best, ref int sources, ref int destination)
        {
            bool triple = DifficultyLevel == Difficulty.Admiral || Counterattack(side);
            int limit = Goal.Type == Objective.Hold ? 4 : triple ? 3 : 2;
            foreach (var target in Towers)
            {
                int to = target.Index;
                if (!VisibleTo(side,to)) continue;
                var front = aiFronts[to];
                if (target.Owner == side || front.Friendly > 0 || front.OwnAttack > target.Units) continue;
                int force = 0;
                float earliest = float.PositiveInfinity;
                for (int count = 1; count <= limit; count++)
                {
                    int next = -1;
                    float value = float.NegativeInfinity;
                    foreach (var a in Towers)
                    {
                        int i = a.Index;
                        int minUnits = DifficultyLevel == Difficulty.Scout ? 7 : 6;
                        if ((force & (1 << i)) != 0 || !CanDispatch(i, side) || a.Units < minUnits || !RouteOpen(side,i,to)) continue;
                        if (aiFronts[i].Attack + aiFronts[i].Incoming > a.Units - a.Units / 2) continue;
                        if (!Preview(i, to, out var wave) || wave.Duration > front.Deadline) continue;
                        float rating = wave.Power - wave.Duration;
                        if (rating <= value) continue;
                        next = i;
                        value = rating;
                    }
                    if (next < 0) break;
                    force |= 1 << next;
                    earliest = Mathf.Min(earliest, FlightSeconds(side, TravelTime(next, to)));
                    var order = PreviewGroup(force, to, side);
                    float window = target.Owner == 0 ? NeutralSeconds : CaptureSeconds;
                    if (order.Duration > earliest + window) break;
                    int defenders = Math.Max(target.Units + front.Support, front.Attack);
                    if (target.Owner != 0)
                    {
                        float until = Mathf.Min(front.Deadline, earliest + window);
                        // The player-side benchmark retains its original growth heuristic.
                        float rate = target.Kind == TowerKind.Beacon ? Rules.BeaconProduction : 1f;
                        if (side != PlayerSide) rate = Production(target);
                        int growth = Mathf.FloorToInt(until * rate);
                        defenders += Mathf.Clamp(target.MaxUnits - target.Units, 0, growth);
                    }
                    int margin = order.Power + front.OwnAttack - defenders;
                    if (margin <= 0) continue;
                    if (count == 1) break;
                    float score = 9 + Mathf.Min(8, margin) - order.Duration - count + Priority(target, side, order);
                    if (target.Owner != 0) score += 4;
                    if (target.Owner == PlayerSide && DifficultyLevel != Difficulty.Scout &&
                        (target.Dispatches == 0 || target.Kind == TowerKind.Beacon ||
                         (!HasWarFog && target.LastPlayerDispatchTime >= 0f && Time - target.LastPlayerDispatchTime <= 4.5f)))
                        score += DifficultyLevel == Difficulty.Admiral ? 6.5f : 4.5f;
                    if (score > best)
                    {
                        best = score;
                        sources = force;
                        destination = to;
                    }
                    break;
                }
            }
        }

        // A single safe reserve can pull defenders off a neighbouring tower.
        // It pays the same charge as any other order, even if the bait is ignored.
        void CoverFlank(int side, int sources, int destination)
        {
            if (Towers[destination].Owner == side) return;
            int from = -1, to = -1;
            float best = 0;
            foreach (var a in Towers)
            {
                if ((sources & (1 << a.Index)) != 0 || !CanDispatch(a.Index, side) || a.Units < 12 ||
                    aiFronts[a.Index].Incoming + aiFronts[a.Index].Attack > 0) continue;
                foreach (var b in Towers)
                {
                    if (!VisibleTo(side,b.Index)) continue;
                    var front = aiFronts[b.Index];
                    if (b.Index == destination || b.Owner == side || front.Friendly > 0 || front.OwnAttack > 0) continue;
                    if (!Preview(a.Index, b.Index, out var wave)) continue;
                    int growth = b.Owner == 0 ? 0 : Mathf.CeilToInt((wave.Duration + CaptureSeconds) * Rules.ProductionRate);
                    if (wave.Power <= b.Units + front.Support) continue;
                    if (wave.Power <= b.Units + growth && (a.Dispatches < 2 || a.Units < 18)) continue;
                    float value = wave.Power - b.Units - wave.Duration + (b.Owner == 0 ? 1 : 5);
                    if (value <= best) continue;
                    best = value;
                    from = a.Index;
                    to = b.Index;
                }
            }
            if (from >= 0 && Send(from, to, side) && Towers[to].Owner != 0) diversion[side] = to;
        }
    }
}
