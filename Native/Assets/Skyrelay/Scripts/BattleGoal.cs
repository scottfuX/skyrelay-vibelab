using UnityEngine;

namespace Skyrelay
{
    public enum Objective { Conquer, Hold, Control, Relief, Capture }
    public enum Difficulty { Scout, Captain, Admiral }

    public sealed class BattleGoal
    {
        public readonly Objective Type;
        public readonly int Site, Seconds;
        public const int Supplies = 24;
        public int Delivered { get; private set; }
        public float BlueSeconds => control[MatchModel.PlayerSide];
        public float RivalSeconds { get; private set; }
        readonly float[] control = new float[5];

        public static Objective For(int mission) => mission switch
        {
            8 => Objective.Hold,
            12 or 22 or 24 or 28 => Objective.Control,
            15 => Objective.Relief,
            19 or 26 => Objective.Capture,
            _ => Objective.Conquer
        };

        public static string Name(Objective type) => type switch
        {
            Objective.Hold => "坚守",
            Objective.Control => "争夺",
            Objective.Relief => "解围",
            Objective.Capture => "攻坚",
            _ => "征服"
        };

        public BattleGoal(MatchModel match, bool tactical)
        {
            Type = tactical ? For(match.Mission) : Objective.Conquer;
            Site = -1;
            switch (Type)
            {
                case Objective.Hold:
                    Site = 0;
                    Seconds = 60;
                    // Four outposts form one coalition instead of fighting each other.
                    foreach (var tower in match.Towers)
                        if (tower.Owner > MatchModel.PlayerSide) tower.Owner = 2;
                    break;
                case Objective.Control:
                    Site = match.Towers.FindIndex(t => t.Kind == TowerKind.Beacon);
                    Seconds = match.Mission == 12 ? 30 : 40;
                    break;
                case Objective.Relief:
                    Site = 2;
                    Seconds = 45;
                    match.Towers[6].Units = 36;
                    match.Towers[0].Units = 22; // Reserve for four relief waves at the slower production rate.
                    break;
                case Objective.Capture:
                    Site = 6;
                    break;
            }
        }

        public void Reinforce(FlightState wave)
        {
            if (Type == Objective.Relief && wave.Side == MatchModel.PlayerSide && wave.To == Site)
                Delivered += wave.Units;
        }

        public void Advance(int owner, float dt)
        {
            if (Type != Objective.Control || owner == 0) return;
            control[owner] += dt;
            if (owner != MatchModel.PlayerSide) RivalSeconds = Mathf.Max(RivalSeconds, control[owner]);
        }

        public MatchState Result(MatchModel match, bool eliminatedRivals)
        {
            bool ours = Site >= 0 && match.Towers[Site].Owner == MatchModel.PlayerSide;
            switch (Type)
            {
                case Objective.Hold:
                    if (!ours) return MatchState.Lost;
                    if (match.Time >= Seconds) return MatchState.Won;
                    break;
                case Objective.Control:
                    if (RivalSeconds >= Seconds) return MatchState.Lost;
                    if (BlueSeconds >= Seconds) return MatchState.Won;
                    // An uncontested crystal still has to be taken, not watched for 40 seconds.
                    if (!ours) return MatchState.Playing;
                    break;
                case Objective.Relief:
                    if (!ours) return MatchState.Lost;
                    if (Delivered >= Supplies && match.Towers[Site].SiegeUntil == 0) return MatchState.Won;
                    return match.Time >= Seconds ? MatchState.Lost : MatchState.Playing;
                case Objective.Capture:
                    return ours ? MatchState.Won : MatchState.Playing;
            }
            return eliminatedRivals ? MatchState.Won : MatchState.Playing;
        }
    }
}
