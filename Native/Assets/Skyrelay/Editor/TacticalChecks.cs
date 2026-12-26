using System;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    static class TacticalChecks
    {
        static void Require(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        public static void Run()
        {
            Objectives();
            var pair = new MatchModel(3, Difficulty.Admiral) { State = MatchState.Playing };
            pair.Towers[0].Units = 14;
            pair.Towers[1].Owner = 1;
            pair.Towers[1].Units = 45;
            pair.Towers[2].Owner = 2;
            pair.Towers[2].Units = pair.Towers[3].Units = 26;
            pair.Tick(1.1f);
            Require(pair.Flights.Count == 2 && pair.Flights.TrueForAll(f => f.To == 0 && f.Side == 2) &&
                pair.Towers[2].Dispatches == 1 && pair.Towers[3].Dispatches == 1, "Joint AI move did not use two legal orders");
            var joint = new MatchModel(15, tactical: false);
            var team = (1 << 0) | (1 << 2);
            var forecast = joint.PreviewGroup(team, 5, 1);
            Require(forecast.Routes == 2 && forecast.Sent == 14 && forecast.Arriving == 7 && forecast.Power == 8,
                "Joint forecast charged the same wall twice or pooled the workshop bonus");
            Require(joint.SendGroup(team, 5, 1) == 2 && joint.Orders == 2 && joint.Time == 0, "Joint launch was not simultaneous");
            joint.Tick(forecast.Duration + .05f);
            Require(joint.ReadFront(5).Attack == forecast.Power && joint.Durability[1] == 0, "Joint arrival diverged from forecast");
            var split = new MatchModel(9);
            Require(split.PreviewGroup(3, 5, 1).Blocked == 1 && split.SendGroup(3, 5, 1) == 1 &&
                split.Towers[0].Units == 17 && split.Towers[0].Dispatches == 2, "Blocked reserve spent an order");

            foreach (bool rescue in new[] { false, true })
            {
                var harbor = new MatchModel(0);
                harbor.Send(0, 5, 1);
                harbor.Tick(5.8f);
                var port = harbor.Towers[5];
                Require(port.Owner == 0 && harbor.ReadFront(5).EnemyWave > 0, "No advance warning at Windport");
                harbor.Tick(1f);
                Require(port.Owner == 1 && port.Dispatches == 0 && harbor.ReadFront(5).EnemyWave > port.Units, "No counterattack");
                harbor.Tick(.35f);
                Require(harbor.Preview(0, 5, out var reinforcements) && reinforcements.Duration < harbor.ReadFront(5).Deadline,
                    "No time to react to the siege");
                if (rescue) Require(harbor.Send(0, 5, 1), "Rescue order rejected");
                harbor.Tick(.9f);
                Require(reinforcements.Duration > harbor.ReadFront(5).Deadline, "Late order shown as timely");
                Require(harbor.ReadFront(5).Attack > port.Units, "No siege after counterattack");
                harbor.Tick(3f);
                Require(port.Owner == (rescue ? 1 : 2) && port.Dispatches == 0, "Unexpected flag or free order after capture");
                harbor.Tick(.8f);
                Require(port.Dispatches == (rescue ? 1 : 0), "Capture did not start a fresh five-second recharge");
            }

            var wall = new MatchModel(17);
            Require(!wall.Send(2, 0, 1) && wall.Orders == 0, "Blocked order started the clock");
            wall.Send(2, 1, 1);
            wall.Tick(.25f);
            Require(wall.Preview(2, 1, out var wave) && wave.Arriving == 5 && wall.Durability[2] == 4,
                "The forecast charged the wall twice or changed its durability");
            wall.Send(2, 1, 1);
            Require(!wall.Send(2, 1, 1), "Third consecutive order accepted");
            wall.Tick(wave.Duration + .05f);
            Require(wall.ReadFront(1).Attack == 11 && wall.Durability[2] == 0, "Wave forecast disagrees with contact");

            var defence = new MatchModel(2);
            defence.Send(1, 2, 1);
            defence.Tick(1.5f);
            defence.Send(0, 3, 1);
            defence.Tick(4.7f);
            Require(defence.Towers[3].SiegeUntil > 0 && defence.Towers[3].Dispatches == 2, "Defender emptied a holdable tower");
            defence.Tick(2);
            Require(defence.Towers[3].Owner == 2, "Defender surrendered the tower");

            var supply = new MatchModel(17) { State = MatchState.Playing };
            foreach (var tower in supply.Towers)
            {
                tower.Owner = tower.Index == 2 ? 1 : 2;
                tower.Units = tower.Index == 0 || tower.Index == 2 ? 40 : 2;
            }
            supply.Tick(6.1f);
            Require(supply.Flights.Exists(f => f.From == 0 && f.Side == 2 && !supply.Path(f.To, 2).blocked),
                "Isolated rear reserve did not supply the front");

            var last = new MatchModel(3);
            last.Towers[0].Units = 40;
            last.Towers[3].Units = 4;
            last.Send(0, 3, 1);
            last.Tick(6.4f);
            last.Send(3, 1, 2);
            last.Tick(1);
            Require(last.Towers[3].Owner == 1 && last.State == MatchState.Playing, "Ignored the last enemy flight");
            last.Tick(6);
            Require(last.State == MatchState.Won && last.Towers[2].Owner == 0, "Required neutral cleanup after conquest");
            Debug.Log("Tactical checks passed: warning, relief, recharge, wall, defence, supply and conquest");
        }

        static void Objectives()
        {
            var hold = new MatchModel(8) { State = MatchState.Playing, Time = 59.8f };
            hold.Tick(.25f);
            Require(hold.State == MatchState.Won, "Held crystal did not win at deadline");
            var lost = new MatchModel(8) { State = MatchState.Playing };
            lost.Towers[1].Owner = 1;
            lost.Towers[0].Owner = 2;
            lost.Tick(.1f);
            Require(lost.State == MatchState.Lost && new MatchModel(8, tactical: false).Towers[2].Owner == 3,
                "Loss of core or reset of classic map failed");
            var race = new MatchModel(12) { State = MatchState.Playing };
            var crystal = race.Towers[race.Goal.Site];
            race.Goal.Advance(1, 29);
            race.Goal.Advance(2, 16);
            race.Goal.Advance(3, 16);
            crystal.Owner = 1;
            race.Tick(.5f);
            Require(race.State == MatchState.Playing && race.Goal.RivalSeconds == 16, "Opponent clocks were combined");
            race.Tick(.6f);
            Require(race.State == MatchState.Won, "Progress lost across captures");
            var rival = new MatchModel(22) { State = MatchState.Playing };
            rival.Goal.Advance(2, 39.9f);
            rival.Towers[rival.Goal.Site].Owner = 2;
            rival.Tick(.2f);
            Require(rival.State == MatchState.Lost, "Opponent did not win the race");
            var siege = new MatchModel(19) { State = MatchState.Playing };
            siege.Towers[siege.Goal.Site].Owner = 3;
            siege.Tick(.1f);
            Require(siege.State == MatchState.Playing, "Third party capture gave player a win");
            siege.Towers[siege.Goal.Site].Owner = 1;
            siege.Tick(.1f);
            Require(siege.State == MatchState.Won, "Capture required unrelated enemies to be eliminated");
            var relief = new MatchModel(15);
            relief.Send(0, 2, 1);
            Require(relief.Goal.Delivered == 0 && relief.Towers[6].Units == 18, "Opening supply counted before arrival");
            float eta = 0;
            foreach (var flight in relief.Flights) eta = Mathf.Max(eta,relief.RemainingSeconds(flight));
            relief.Tick(eta+.08f);
            Require(relief.Goal.Delivered == 11 && relief.Towers[2].SiegeUntil > 0, "Opening siege or relief count wrong");
            relief.Time = 44.9f;
            relief.Tick(.2f);
            Require(relief.State == MatchState.Lost, "Relief deadline ignored");
            var saved = new MatchModel(15);
            saved.Reinforced += (tower,units) => Debug.Log($"Relief arrived at {saved.Time:F2}, tower {tower}, units {units}");
            for (int i = 0; i < 15 && saved.State is MatchState.Ready or MatchState.Playing; i++)
            {
                Debug.Log($"Relief t={saved.Time:F2} sent={saved.Send(0,2,1)} orders={saved.Orders} delivered={saved.Goal.Delivered}");
                saved.Tick(3);
            }
            Debug.Log($"Relief result {saved.State} {saved.Time:F2} delivered={saved.Goal.Delivered}");
            Require(saved.State == MatchState.Won && saved.Goal.Delivered >= BattleGoal.Supplies, "Timely relief did not win");
        }
    }
}
