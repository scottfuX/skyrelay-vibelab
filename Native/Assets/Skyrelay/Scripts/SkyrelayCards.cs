using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    public enum CardKind
    {
        Conscript,    // 征兵（国策 · 指向己方塔）
        ForcedMarch,  // 急行（国策 · 全局）
        IronWall,     // 铁壁（国策 · 指向己方塔）
        Skyfire,      // 天火（天象 · 指向敌方/中立塔）
        FrostSeal,    // 冰封（天象 · 指向敌方塔）
        Thunderstorm,
        ScoutFlare, CloudBridge, Rally
    }

    public enum CardCategory
    {
        Decree,     // 国策 · 军政
        Celestial   // 天象 · 神威
    }

    public enum CardTargetMode
    {
        FriendlyTower,
        EnemyTower,
        EnemyOrNeutralTower,
        Global,
        AnyTower
    }

    public struct CardSpec
    {
        public CardKind Kind;
        public CardCategory Category;
        public CardTargetMode Target;
        public string Title;        // 2-char badge title
        public string ShortHint;    // 4-char card face hint
        public string BannerName;   // 4-char dramatic broadcast name
        public string TargetHint => Target switch
        {
            CardTargetMode.FriendlyTower => "拖到己方塔",
            CardTargetMode.AnyTower => "拖到任意岛（含雾区）",
            CardTargetMode.EnemyTower => "拖到敌塔",
            CardTargetMode.EnemyOrNeutralTower => "拖到敌塔或白塔",
            _ => "拖入沙盘中央"
        };

        public string Tooltip
        {
            get
            {
                var c = SkyrelayBalance.Current;
                return Kind switch
                {
                    CardKind.Conscript => $"己塔最多+{c.ConscriptUnits}人 · 最高超编{c.ConscriptOverflowCap}人",
                    CardKind.ScoutFlare => "拖至任意岛 · 照亮周边12秒，可先探雾再进攻",
                    CardKind.CloudBridge => "拖入场中 · 己方捷径通行10秒，仍需看见目标",
                    CardKind.Rally => "拖到己塔 · 解冻并立即补满两次出兵令",
                    CardKind.ForcedMarch => $"进军时拖入场中 · 我军速度x{c.ForcedMarchSpeedMultiplier:0.##} 持续{c.ForcedMarchDuration:0.##}秒",
                    CardKind.IronWall => $"围攻结算前拖到己塔 · 减伤{c.IronWallDamageReduction:0%} 产速x{c.IronWallGrowthMultiplier:0.##} 共{c.IronWallDuration:0.##}秒",
                    CardKind.Skyfire => $"攻城前拖到敌塔或白塔 · 伤{c.SkyfireDamageRatio:0%} 至少{c.SkyfireMinDamage}人，波及敌队",
                    CardKind.FrostSeal => $"敌出兵前拖到敌塔 · 停产禁派{c.FrostSealDuration:0.##}秒",
                    _ => $"敌军在途拖入场中 · 敌速x{c.ThunderstormEnemySpeedMultiplier:0.##} 我速x{c.ThunderstormFriendlySpeedMultiplier:0.##} 共{c.ThunderstormDuration:0.##}秒"
                };
            }
        }
        public Color Accent;
    }

    public struct CardCastEvent
    {
        public CardKind Card;
        public int Side;
        public int TargetTower;
        public Vector3 BoardPosition;
        public int RemainingCards;
        public int PrimaryValue, FlightLoss;
    }

    public static class CardCatalog
    {
        public static readonly CardKind[] All = {
            CardKind.Conscript,
            CardKind.ForcedMarch,
            CardKind.IronWall,
            CardKind.Skyfire,
            CardKind.FrostSeal,
            CardKind.Thunderstorm,
            CardKind.ScoutFlare, CardKind.CloudBridge, CardKind.Rally
        };

        public static CardSpec Get(CardKind kind) => kind switch
        {
            CardKind.Conscript => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.FriendlyTower,
                Title = "征兵", ShortHint = "己塔增兵", BannerName = "紧急征兵",
                Accent = new Color(0.98f, 0.78f, 0.24f)
            },
            CardKind.ForcedMarch => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.Global,
                Title = "急行", ShortHint = "我军加速", BannerName = "疾风急行",
                Accent = new Color(0.24f, 0.88f, 0.72f)
            },
            CardKind.IronWall => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.FriendlyTower,
                Title = "铁壁", ShortHint = "己塔减伤", BannerName = "金城铁壁",
                Accent = new Color(0.94f, 0.68f, 0.20f)
            },
            CardKind.Skyfire => new CardSpec {
                Kind = kind, Category = CardCategory.Celestial, Target = CardTargetMode.EnemyOrNeutralTower,
                Title = "天火", ShortHint = "轰击守军", BannerName = "烈焰天火",
                Accent = new Color(1.00f, 0.36f, 0.14f)
            },
            CardKind.FrostSeal => new CardSpec {
                Kind = kind, Category = CardCategory.Celestial, Target = CardTargetMode.EnemyTower,
                Title = "冰封", ShortHint = "敌塔停产", BannerName = "凛冬冰封",
                Accent = new Color(0.36f, 0.86f, 1.00f)
            },
            CardKind.ScoutFlare => new CardSpec {
                Kind = kind, Category = CardCategory.Celestial, Target = CardTargetMode.AnyTower,
                Title = "星探", ShortHint = "驱散战雾", BannerName = "星灯探雾",
                Accent = new Color(.46f,.97f,.97f)
            },
            CardKind.CloudBridge => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.Global,
                Title = "云桥", ShortHint = "捷径通行", BannerName = "飞架云桥",
                Accent = new Color(.51f,.71f,1f)
            },
            CardKind.Rally => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.FriendlyTower,
                Title = "集结", ShortHint = "解冻补令", BannerName = "全军集结",
                Accent = new Color(1f,.68f,.42f)
            },
            _ => new CardSpec {
                Kind = CardKind.Thunderstorm, Category = CardCategory.Celestial, Target = CardTargetMode.Global,
                Title = "雷暴", ShortHint = "全场雷击", BannerName = "云海雷暴",
                Accent = new Color(0.66f, 0.48f, 1.00f)
            }
        };
    }

    public sealed partial class MatchModel
    {
        public readonly List<CardKind> PlayerHand = new List<CardKind>(3);
        public readonly List<CardKind> EnemyHand = new List<CardKind>(3);
        public readonly float[] ForcedMarchUntil = new float[5];
        public readonly float[] ThunderstormUntil = new float[5];
        readonly float[] thunderstormNextTick = new float[5];
        readonly float[] enemyCardTime = new float[5];
        readonly List<CardKind> amber = new List<CardKind>(3), jade = new List<CardKind>(3);
        List<CardKind> Hand(int side) => side switch {
            1 => PlayerHand, 2 => EnemyHand, 3 => amber, 4 => jade,
            _ => throw new ArgumentOutOfRangeException(nameof(side))
        };
        public IReadOnlyList<CardKind> HandFor(int side) => Hand(side);

        public event Action<CardCastEvent> CardCast;
        public event Action<Vector3, int> LightningStrike;

        public bool CardsEnabled { get; private set; }
        public int EnemyCardsRemaining
        {
            get
            {
                if (HasWarFog) return 0;
                int alive = 0, count = 0;
                foreach (var tower in Towers) alive |= 1 << tower.Owner;
                foreach (var flight in Flights) alive |= 1 << flight.Side;
                for (int s=2; s<enemyCardTime.Length; s++)
                    if ((alive & (1 << s)) != 0) count += Hand(s).Count;
                return count;
            }
        }
        public bool IsForcedMarchActive(int side) => side >= 0 && side < ForcedMarchUntil.Length && ForcedMarchUntil[side] > Time;
        public bool IsThunderstormActive(int side) => side >= 0 && side < ThunderstormUntil.Length && ThunderstormUntil[side] > Time;
        public bool AnyThunderstormActive()
        {
            for (int i = 1; i < ThunderstormUntil.Length; i++)
                if (ThunderstormUntil[i] > Time) return true;
            return false;
        }

        void InitializeHands()
        {
            for (int s=2; s<enemyCardTime.Length; s++)
                enemyCardTime[s] = Rules.InitialDelay(DifficultyLevel);
        }

        public void TestSetHands(CardKind[] playerCards, CardKind[] enemyCards, float initialEnemyDelay = -1f)
        {
#if UNITY_EDITOR
            // Numerical fixtures use small early maps to isolate card mechanics.
            if (playerCards?.Length > 0 || enemyCards?.Length > 0) CardsEnabled = true;
#endif
            if (!CardsEnabled) return;
            PlayerHand.Clear();
            if (playerCards != null) PlayerHand.AddRange(playerCards);
            EnemyHand.Clear();
            if (enemyCards != null) EnemyHand.AddRange(enemyCards);
            amber.Clear();
            jade.Clear();
            if (initialEnemyDelay >= 0f)
                for (int s=2; s<enemyCardTime.Length; s++) enemyCardTime[s] = initialEnemyDelay;
        }

        public bool IsValidCardTarget(CardKind card, int side, int targetTower)
        {
            if (side < 1 || side >= enemyCardTime.Length || (uint)card >= CardCatalog.All.Length) return false;
            if (card == CardKind.CloudBridge) return Mission >= 24 && BridgeUntil[side] <= Time &&
                !Ferry(side) && !(SkyEvent == 2 && EventActive);
            if (card == CardKind.Thunderstorm) return !IsThunderstormActive(side);
            if (card == CardKind.ForcedMarch) return !IsForcedMarchActive(side);
            var spec = CardCatalog.Get(card);
            if (spec.Target == CardTargetMode.Global) return true;
            if (targetTower < 0 || targetTower >= Towers.Count) return false;
            if (card == CardKind.ScoutFlare) return HasWarFog && scouts[side,targetTower] <= Time;
            if (!VisibleTo(side,targetTower)) return false;
            var tower = Towers[targetTower];
            if (card == CardKind.Rally) return tower.Owner == side &&
                (tower.FrozenUntil > Time || tower.Dispatches < DispatchLimit);
            if (card == CardKind.Conscript && RecruitGain(tower) <= 0 ||
                card == CardKind.IronWall && tower.IronWallUntil > Time ||
                card == CardKind.FrostSeal && tower.FrozenUntil > Time ||
                card == CardKind.Skyfire && tower.Units == 0 && FireSplash(tower,side) == 0) return false;
            return spec.Target switch
            {
                CardTargetMode.FriendlyTower => tower.Owner == side,
                CardTargetMode.EnemyTower => tower.Owner != 0 && tower.Owner != side,
                CardTargetMode.EnemyOrNeutralTower => tower.Owner != side,
                _ => true
            };
        }

        public int RecruitGain(TowerState t)
        {
            var cfg = SkyrelayBalance.Current;
            return Mathf.Max(0,Mathf.Min(cfg.ConscriptUnits,t.MaxUnits + cfg.ConscriptOverflowCap - t.Units));
        }

        public int FireLoss(TowerState t)
        {
            var cfg = SkyrelayBalance.Current;
            return Math.Min(t.Units, Mathf.Max(cfg.SkyfireMinDamage, Mathf.CeilToInt(t.Units * cfg.SkyfireDamageRatio)));
        }

        public int FireSplash(TowerState t, int side) => Splash(t, side, false);

        int Splash(TowerState t, int side, bool apply)
        {
            var cfg = SkyrelayBalance.Current;
            int lost = 0;
            float rSq = cfg.SkyfireAoeRadius * cfg.SkyfireAoeRadius;
            for (int i = Flights.Count - 1; i >= 0; i--)
            {
                var f = Flights[i];
                if (f.Side == side || f.Arrived || !FlightVisibleTo(side,f)) continue;
                Vector2 fp = new Vector2(f.Position.x, f.Position.z);
                if ((fp - t.Position).sqrMagnitude > rSq) continue;
                int damage = Math.Min(f.Units, Mathf.Max(cfg.SkyfireFlightMinDamage, Mathf.CeilToInt(f.Units * cfg.SkyfireFlightDamageRatio)));
                lost += damage;
                if (!apply) continue;
                f.Units -= damage;
                if (f.Units <= 0) Flights.RemoveAt(i);
            }
            return lost;
        }

        public event Action<int, int> StormDamage;

        public bool CastCard(int side, int handSlot, int targetTower = -1)
        {
            if (!CardsEnabled || (State != MatchState.Ready && State != MatchState.Playing)) return false;
            if (side < 1 || side >= enemyCardTime.Length) return false;
            var hand = Hand(side);
            if (handSlot < 0 || handSlot >= hand.Count) return false;
            CardKind card = hand[handSlot];
            if (!IsValidCardTarget(card, side, targetTower)) return false;

            var cfg = SkyrelayBalance.Current;
            bool opening = State == MatchState.Ready;
            State = MatchState.Playing;
            hand.RemoveAt(handSlot);

            Vector3 effectPos = Vector3.zero;
            int primaryValue = 0, flightLoss = 0;

            switch (card)
            {
                case CardKind.ScoutFlare:
                    scouts[side,targetTower] = Time + 12;
                    Remember();
                    primaryValue = 12;
                    effectPos = GroundPosition(Towers[targetTower]);
                    break;
                case CardKind.CloudBridge:
                    BridgeUntil[side] = Time + 10;
                    primaryValue = 10;
                    break;
                case CardKind.Rally:
                    var rallied = Towers[targetTower];
                    rallied.FrozenUntil = rallied.Recharge = 0;
                    rallied.Dispatches = DispatchLimit;
                    primaryValue = DispatchLimit;
                    effectPos = GroundPosition(rallied);
                    break;
                case CardKind.Conscript:
                {
                    var t = Towers[targetTower];
                    primaryValue = RecruitGain(t);
                    t.Units += primaryValue;
                    effectPos = GroundPosition(t);
                    Impact?.Invoke(effectPos, side, ImpactKind.Aid);
                    TowerImpact?.Invoke(targetTower, side, ImpactKind.Aid);
                    break;
                }
                case CardKind.ForcedMarch:
                {
                    ForcedMarchUntil[side] = Mathf.Max(ForcedMarchUntil[side], Time) + cfg.ForcedMarchDuration;
                    primaryValue = Mathf.RoundToInt((cfg.ForcedMarchSpeedMultiplier - 1f) * 100f);
                    effectPos = new Vector3(0f, 0.45f, 0f);
                    break;
                }
                case CardKind.IronWall:
                {
                    var t = Towers[targetTower];
                    t.IronWallUntil = Time + cfg.IronWallDuration;
                    primaryValue = Mathf.RoundToInt(cfg.IronWallDamageReduction * 100f);
                    effectPos = GroundPosition(t);
                    Impact?.Invoke(effectPos, side, ImpactKind.Aid);
                    TowerImpact?.Invoke(targetTower, side, ImpactKind.Aid);
                    break;
                }
                case CardKind.Skyfire:
                {
                    var t = Towers[targetTower];
                    primaryValue = FireLoss(t);
                    t.Units -= primaryValue;
                    effectPos = GroundPosition(t);
                    flightLoss = Splash(t, side, true);
                    Impact?.Invoke(effectPos, side, ImpactKind.Capture);
                    TowerImpact?.Invoke(targetTower, side, ImpactKind.Contact);
                    break;
                }
                case CardKind.FrostSeal:
                {
                    var t = Towers[targetTower];
                    t.FrozenUntil = Time + cfg.FrostSealDuration;
                    primaryValue = Mathf.RoundToInt(cfg.FrostSealDuration);
                    effectPos = GroundPosition(t);
                    Impact?.Invoke(effectPos, side, ImpactKind.Contact);
                    TowerImpact?.Invoke(targetTower, side, ImpactKind.Contact);
                    break;
                }
                case CardKind.Thunderstorm:
                {
                    ThunderstormUntil[side] = Mathf.Max(ThunderstormUntil[side], Time) + cfg.ThunderstormDuration;
                    thunderstormNextTick[side] = Time + cfg.ThunderstormTickInterval;
                    primaryValue = Mathf.RoundToInt((1f - cfg.ThunderstormEnemySpeedMultiplier) * 100f);
                    effectPos = new Vector3(0f, 1.2f, 0f);
                    break;
                }
            }

            forecastDirty = true;
            if (opening && Goal.Type == Objective.Relief) Send(6, Goal.Site, 2);

            CardCast?.Invoke(new CardCastEvent {
                Card = card,
                Side = side,
                TargetTower = targetTower,
                BoardPosition = effectPos,
                RemainingCards = hand.Count,
                PrimaryValue = primaryValue, FlightLoss = flightLoss
            });
            return true;
        }

        void StepCardEffects(float dt, int enemiesMask)
        {
            var cfg = SkyrelayBalance.Current;
            // Apply periodic thunderstorm lightning attrition to airborne hostile flights.
            for (int caster = 1; caster < ThunderstormUntil.Length; caster++)
            {
                if (ThunderstormUntil[caster] <= Time) continue;
                if (Time < thunderstormNextTick[caster]) continue;
                thunderstormNextTick[caster] = Time + Mathf.Max(0.25f, cfg.ThunderstormTickInterval);
                int lost = 0;
                for (int i = Flights.Count - 1; i >= 0; i--)
                {
                    var f = Flights[i];
                    if (f.Side == caster || !f.Airborne || f.Arrived || !FlightVisibleTo(caster,f)) continue;
                    lost += Math.Min(f.Units, cfg.ThunderstormFlightTickDamage);
                    f.Units = Math.Max(0, f.Units - cfg.ThunderstormFlightTickDamage);
                    LightningStrike?.Invoke(f.Position, caster);
                    Impact?.Invoke(f.Position, caster, ImpactKind.Contact);

                    if (f.Units <= 0) Flights.RemoveAt(i);
                }
                if (lost > 0) StormDamage?.Invoke(caster, lost);
                else
                {
                    // Ambient lightning bolt over battlefield center so the storm feels alive.
                    LightningStrike?.Invoke(new Vector3(Mathf.Sin(Time * 3.7f) * 2.4f, 0.9f, Mathf.Cos(Time * 2.9f) * 1.8f), caster);
                }
                forecastDirty = true;
            }

            for (int s=2; s<enemyCardTime.Length; s++)
            {
                if ((enemiesMask & (1 << s)) == 0) continue;
                enemyCardTime[s] -= dt;
                if (enemyCardTime[s] > 0 || Hand(s).Count == 0) continue;
                enemyCardTime[s] = TryEnemyCastCard(s) ? Rules.Cooldown(DifficultyLevel) : 2;
            }
        }

        bool TryEnemyCastCard(int side)
        {
            var cfg = SkyrelayBalance.Current;
            float threshold = cfg.ScoreThreshold(DifficultyLevel);
            int bestSlot = -1;
            int bestTarget = -1;
            float bestScore = threshold;

            for (int i = 0; i < Towers.Count; i++) aiFronts[i] = ReadFront(i, side);

            int playerFlightsCount = 0;
            int playerFlightsUnits = 0;
            int ownFlightsUnits = 0;
            foreach (var f in Flights)
            {
                if (f.Arrived || !FlightVisibleTo(side,f)) continue;
                if (f.Side != side) { playerFlightsCount++; playerFlightsUnits += f.Units; }
                else if (f.Side == side) { ownFlightsUnits += f.Units; }
            }

            for (int slot = 0; slot < Hand(side).Count; slot++)
            {
                CardKind card = Hand(side)[slot];
                switch (card)
                {
                    case CardKind.ScoutFlare:
                        foreach (var t in Towers)
                        {
                            if (VisibleTo(side,t.Index) || !IsValidCardTarget(card,side,t.Index)) continue;
                            int reach = 0;
                            foreach (var a in Towers)
                                if (a.Owner == side && !Path(a.Index,t.Index).blocked) reach++;
                            float score = reach == 0 ? 0 : 10 + reach + (Goal.Site == t.Index ? 6 : 0);
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;
                    case CardKind.CloudBridge:
                        if (!IsValidCardTarget(card,side,-1)) break;
                        foreach (var a in Towers)
                        foreach (var b in Towers)
                        {
                            if (!CanDispatch(a.Index,side) || !Shortcut(a.Index,b.Index) ||
                                !VisibleTo(side,b.Index) || b.Owner == side) continue;
                            float score = 10 + a.Units/2 - b.Units;
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = -1; }
                        }
                        break;
                    case CardKind.Rally:
                        foreach (var t in Towers)
                        {
                            if (!IsValidCardTarget(card,side,t.Index)) continue;
                            float score = t.FrozenUntil > Time ? 19 : t.Units*.7f;
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;
                    case CardKind.IronWall:
                        foreach (var t in Towers)
                        {
                            if (!IsValidCardTarget(card,side,t.Index)) continue;
                            var fr = aiFronts[t.Index];
                            int threat = fr.Attack + fr.Incoming;
                            if (threat <= 0) continue;
                            float score = threat * 0.95f + (t.SiegeUntil > 0 ? 7f : 3f) + (threat >= t.Units ? 6f : 0f);
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;

                    case CardKind.Conscript:
                        foreach (var t in Towers)
                        {
                            if (!IsValidCardTarget(card,side,t.Index)) continue;
                            var fr = aiFronts[t.Index];
                            int threat = fr.Attack + fr.Incoming;
                            float score = threat > 0 ? 10f + Mathf.Min(10f, threat * 0.6f) : (t.Units <= 10 ? 7.5f : 4f);
                            if (t.Kind == TowerKind.Beacon) score += 3f;
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;

                    case CardKind.Skyfire:
                        foreach (var t in Towers)
                        {
                            if (!IsValidCardTarget(card,side,t.Index) || t.Owner == 0) continue;
                            int nearUnits = 0;
                            float rSq = cfg.SkyfireAoeRadius * cfg.SkyfireAoeRadius;
                            foreach (var f in Flights)
                            {
                                if (f.Side == side || f.Arrived || !FlightVisibleTo(side,f)) continue;
                                if ((new Vector2(f.Position.x, f.Position.z) - t.Position).sqrMagnitude <= rSq)
                                    nearUnits += f.Units;
                            }
                            float focus = Counterattack(side) && aiFronts[t.Index].Friendly + aiFronts[t.Index].OwnAttack > 0 ? 8f : 0;
                            float score = focus + t.Units * 0.55f + nearUnits * 0.85f + (t.Kind == TowerKind.Beacon ? 4f : 0f);
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;

                    case CardKind.FrostSeal:
                        foreach (var t in Towers)
                        {
                            if (!IsValidCardTarget(card,side,t.Index)) continue;
                            float score = t.Units * 0.45f + (t.Kind == TowerKind.Beacon ? 7f : t.Kind == TowerKind.Factory ? 4f : 2f);
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = t.Index; }
                        }
                        break;

                    case CardKind.Thunderstorm:
                        if (ThunderstormUntil[side] <= Time && playerFlightsCount > 0)
                        {
                            float score = 5f + playerFlightsUnits * 0.65f + playerFlightsCount * 2.5f;
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = -1; }
                        }
                        break;

                    case CardKind.ForcedMarch:
                        if (ForcedMarchUntil[side] <= Time && ownFlightsUnits >= 6)
                        {
                            float score = 5f + ownFlightsUnits * 0.55f;
                            if (Counterattack(side) && Flights.Exists(f => f.Side == side && !f.Arrived && Remaining(f) > 2))
                                score += 4;
                            if (score > bestScore) { bestScore = score; bestSlot = slot; bestTarget = -1; }
                        }
                        break;
                }
            }

            if (bestSlot < 0) return false;
            return CastCard(side, bestSlot, bestTarget);
        }

        float FlightSpeedMultiplier(FlightState flight) => SpeedAt(flight.Side, Time);

        // Integrate up to each known expiration. Future casts and clashes remain unknown.
        float FlightSeconds(int side, float distance, float delay = 0)
        {
            float start = Time + delay, now = start;
            while (distance > 0)
            {
                float end = ForcedMarchUntil[side] > now ? ForcedMarchUntil[side] : float.PositiveInfinity;
                for (int i = 1; i < ThunderstormUntil.Length; i++)
                    if (ThunderstormUntil[i] > now) end = Mathf.Min(end, ThunderstormUntil[i]);
                float speed = SpeedAt(side, now);
                if (distance <= (end - now) * speed) return now - start + distance / speed;
                distance -= (end - now) * speed;
                now = end;
            }
            return now - start;
        }

        float SpeedAt(int side, float now)
        {
            var cfg = SkyrelayBalance.Current;
            float mul = 1f;
            if (ForcedMarchUntil[side] > now) mul *= cfg.ForcedMarchSpeedMultiplier;
            for (int caster = 1; caster < ThunderstormUntil.Length; caster++)
            {
                if (ThunderstormUntil[caster] <= now) continue;
                mul *= caster == side ? cfg.ThunderstormFriendlySpeedMultiplier : cfg.ThunderstormEnemySpeedMultiplier;
            }
            return Mathf.Clamp(mul, 0.25f, 3.0f);
        }
    }
}
