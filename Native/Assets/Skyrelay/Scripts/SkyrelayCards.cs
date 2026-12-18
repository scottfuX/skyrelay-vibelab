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
        Thunderstorm  // 雷暴（天象 · 全局）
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
        Global
    }

    public struct CardSpec
    {
        public CardKind Kind;
        public CardCategory Category;
        public CardTargetMode Target;
        public string Title;        // 2-char badge title
        public string ShortHint;    // 4-char card face hint
        public string BannerName;   // 4-char dramatic broadcast name
        public string Tooltip;      // Full status bar hint
        public Color Accent;
    }

    public struct CardCastEvent
    {
        public CardKind Card;
        public int Side;
        public int TargetTower;
        public Vector3 BoardPosition;
        public int RemainingCards;
        public int PrimaryValue;
    }

    public static class CardCatalog
    {
        public static readonly CardKind[] All = {
            CardKind.Conscript,
            CardKind.ForcedMarch,
            CardKind.IronWall,
            CardKind.Skyfire,
            CardKind.FrostSeal,
            CardKind.Thunderstorm
        };

        public static CardSpec Get(CardKind kind) => kind switch
        {
            CardKind.Conscript => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.FriendlyTower,
                Title = "征兵", ShortHint = "紧急增兵", BannerName = "紧急征兵",
                Tooltip = "国策 · 拖至己方蓝塔松开，立刻征召精锐增兵",
                Accent = new Color(0.98f, 0.78f, 0.24f)
            },
            CardKind.ForcedMarch => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.Global,
                Title = "急行", ShortHint = "全军加速", BannerName = "疾风急行",
                Tooltip = "国策 · 拖进战场松开，己方全军行军大幅加速",
                Accent = new Color(0.24f, 0.88f, 0.72f)
            },
            CardKind.IronWall => new CardSpec {
                Kind = kind, Category = CardCategory.Decree, Target = CardTargetMode.FriendlyTower,
                Title = "铁壁", ShortHint = "固守减伤", BannerName = "金城铁壁",
                Tooltip = "国策 · 拖至己方蓝塔松开，城防光罩减伤并提速产兵",
                Accent = new Color(0.94f, 0.68f, 0.20f)
            },
            CardKind.Skyfire => new CardSpec {
                Kind = kind, Category = CardCategory.Celestial, Target = CardTargetMode.EnemyOrNeutralTower,
                Title = "天火", ShortHint = "重创敌城", BannerName = "烈焰天火",
                Tooltip = "天象 · 拖至敌方或中立塔松开，陨石轰塔并焚毁周边敌军",
                Accent = new Color(1.00f, 0.36f, 0.14f)
            },
            CardKind.FrostSeal => new CardSpec {
                Kind = kind, Category = CardCategory.Celestial, Target = CardTargetMode.EnemyTower,
                Title = "冰封", ShortHint = "冻塔停产", BannerName = "凛冬冰封",
                Tooltip = "天象 · 拖至敌方塔松开，冰封城池停产并禁止出兵",
                Accent = new Color(0.36f, 0.86f, 1.00f)
            },
            _ => new CardSpec {
                Kind = CardKind.Thunderstorm, Category = CardCategory.Celestial, Target = CardTargetMode.Global,
                Title = "雷暴", ShortHint = "敌军减速", BannerName = "云海雷暴",
                Tooltip = "天象 · 拖进战场松开，雷云令敌军减速并承受雷击减员",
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
        float enemyCardTime;
        static int deckRollSeed = 1337;

        public event Action<CardCastEvent> CardCast;
        public event Action<Vector3, int> LightningStrike;

        public int EnemyCardsRemaining => EnemyHand.Count;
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
            var cfg = SkyrelayBalance.Current;
            PlayerHand.Clear();
            EnemyHand.Clear();
            DrawUnique(PlayerHand, Mathf.Clamp(cfg.PlayerCardsPerMatch, 0, CardCatalog.All.Length));
            int enemyCount = (!Conquest || Mission == 1) ? 0 : Mathf.Clamp(cfg.EnemyCardsPerMatch, 0, CardCatalog.All.Length);
            DrawUnique(EnemyHand, enemyCount);
            enemyCardTime = cfg.InitialDelay(DifficultyLevel);
            Array.Clear(ForcedMarchUntil, 0, ForcedMarchUntil.Length);
            Array.Clear(ThunderstormUntil, 0, ThunderstormUntil.Length);
            Array.Clear(thunderstormNextTick, 0, thunderstormNextTick.Length);
        }

        static void DrawUnique(List<CardKind> hand, int count)
        {
            hand.Clear();
            if (count <= 0) return;
            var pool = (CardKind[])CardCatalog.All.Clone();
            deckRollSeed = unchecked(deckRollSeed * 1664525 + 1013904223 + Environment.TickCount);
            var rng = new System.Random(deckRollSeed);
            for (int i = pool.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            for (int i = 0; i < count && i < pool.Length; i++)
                hand.Add(pool[i]);
        }

        public void TestSetHands(CardKind[] playerCards, CardKind[] enemyCards, float initialEnemyDelay = -1f)
        {
            PlayerHand.Clear();
            if (playerCards != null) PlayerHand.AddRange(playerCards);
            EnemyHand.Clear();
            if (enemyCards != null) EnemyHand.AddRange(enemyCards);
            if (initialEnemyDelay >= 0f) enemyCardTime = initialEnemyDelay;
        }

        public bool IsValidCardTarget(CardKind card, int side, int targetTower)
        {
            var spec = CardCatalog.Get(card);
            if (spec.Target == CardTargetMode.Global) return true;
            if (targetTower < 0 || targetTower >= Towers.Count) return false;
            var tower = Towers[targetTower];
            return spec.Target switch
            {
                CardTargetMode.FriendlyTower => tower.Owner == side,
                CardTargetMode.EnemyTower => tower.Owner != 0 && tower.Owner != side,
                CardTargetMode.EnemyOrNeutralTower => tower.Owner != side,
                _ => true
            };
        }

        public bool CastCard(int side, int handSlot, int targetTower = -1)
        {
            if (State != MatchState.Ready && State != MatchState.Playing) return false;
            var hand = side == PlayerSide ? PlayerHand : EnemyHand;
            if (handSlot < 0 || handSlot >= hand.Count) return false;
            CardKind card = hand[handSlot];
            if (!IsValidCardTarget(card, side, targetTower)) return false;

            var cfg = SkyrelayBalance.Current;
            bool opening = State == MatchState.Ready;
            State = MatchState.Playing;
            hand.RemoveAt(handSlot);

            Vector3 effectPos = Vector3.zero;
            int primaryValue = 0;

            switch (card)
            {
                case CardKind.Conscript:
                {
                    var t = Towers[targetTower];
                    int cap = Mathf.Max(t.MaxUnits + cfg.ConscriptOverflowCap, t.Units + cfg.ConscriptUnits);
                    int before = t.Units;
                    t.Units = Mathf.Min(cap, t.Units + cfg.ConscriptUnits);
                    primaryValue = t.Units - before;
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
                    int towerDmg = Mathf.Max(cfg.SkyfireMinDamage, Mathf.CeilToInt(t.Units * cfg.SkyfireDamageRatio));
                    int before = t.Units;
                    t.Units = Mathf.Max(0, t.Units - towerDmg);
                    primaryValue = before - t.Units;
                    effectPos = GroundPosition(t);
                    float rSq = cfg.SkyfireAoeRadius * cfg.SkyfireAoeRadius;
                    for (int i = Flights.Count - 1; i >= 0; i--)
                    {
                        var f = Flights[i];
                        if (f.Side == side || f.Arrived) continue;
                        Vector2 fp = new Vector2(f.Position.x, f.Position.z);
                        if ((fp - t.Position).sqrMagnitude > rSq) continue;
                        int fdmg = Mathf.Max(cfg.SkyfireFlightMinDamage, Mathf.CeilToInt(f.Units * cfg.SkyfireFlightDamageRatio));
                        f.Units = Math.Max(0, f.Units - fdmg);
                        if (f.Units <= 0) Flights.RemoveAt(i);
                    }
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
                PrimaryValue = primaryValue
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
                bool struck = false;
                for (int i = Flights.Count - 1; i >= 0; i--)
                {
                    var f = Flights[i];
                    if (f.Side == caster || !f.Airborne || f.Arrived) continue;
                    f.Units = Math.Max(0, f.Units - cfg.ThunderstormFlightTickDamage);
                    LightningStrike?.Invoke(f.Position, caster);
                    Impact?.Invoke(f.Position, caster, ImpactKind.Contact);
                    struck = true;
                    if (f.Units <= 0) Flights.RemoveAt(i);
                }
                if (!struck)
                {
                    // Ambient lightning bolt over battlefield center so the storm feels alive.
                    LightningStrike?.Invoke(new Vector3(Mathf.Sin(Time * 3.7f) * 2.4f, 0.9f, Mathf.Cos(Time * 2.9f) * 1.8f), caster);
                }
                forecastDirty = true;
            }

            if (EnemyHand.Count == 0 || enemiesMask == 0) return;
            enemyCardTime -= dt;
            if (enemyCardTime > 0.000001f) return;

            // Choose the primary active enemy monarch side (lowest active enemy side >= 2).
            int monarchSide = -1;
            for (int s = 2; s < attackBySide.Length; s++)
            {
                if ((enemiesMask & (1 << s)) != 0) { monarchSide = s; break; }
            }
            if (monarchSide < 0) return;

            if (TryEnemyCastCard(monarchSide))
                enemyCardTime = cfg.Cooldown(DifficultyLevel);
            else
                enemyCardTime = 2.0f; // Re-evaluate calmly if no good tactical moment yet.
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
                if (f.Arrived) continue;
                if (f.Side == PlayerSide) { playerFlightsCount++; playerFlightsUnits += f.Units; }
                else if (f.Side == side) { ownFlightsUnits += f.Units; }
            }

            for (int slot = 0; slot < EnemyHand.Count; slot++)
            {
                CardKind card = EnemyHand[slot];
                switch (card)
                {
                    case CardKind.IronWall:
                        foreach (var t in Towers)
                        {
                            if (t.Owner != side || t.IronWallUntil > Time) continue;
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
                            if (t.Owner != side) continue;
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
                            if (t.Owner != PlayerSide) continue;
                            int nearUnits = 0;
                            float rSq = cfg.SkyfireAoeRadius * cfg.SkyfireAoeRadius;
                            foreach (var f in Flights)
                            {
                                if (f.Side != PlayerSide || f.Arrived) continue;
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
                            if (t.Owner != PlayerSide || t.FrozenUntil > Time) continue;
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
