using System;
using System.IO;
using UnityEngine;

namespace Skyrelay
{
    /// <summary>
    /// 集中可调数值配置表（支持可选运行期 JSON 覆盖）。
    /// 所有卡牌强度、持续时间、冷却与敌王 AI 出牌节奏均集中在此管理，方便随时微调。
    /// </summary>
    [Serializable]
    public sealed class SkyrelayBalance
    {
        // Independent of the simulation clock, charge timers and card durations.
        public float ProductionRate = .68f;
        public float MarchSpeed = .65f;
        public float ReliefSpeed = .90f;
        public float SiegeWindow = 3.1f;
        public float NeutralWindow = 1.8f;

        public int MidReserves = 6;
        public int LateReserves = 7;
        public float CounterWeight = 6f;

        public int GuardBlock = 3;
        public int FactoryUnitsPerBonus = 4;
        public float BeaconProduction = 1.80f;
        public float RivalProductionBase = 0.80f;

        // --- 每局发牌数量 ---
        public int PlayerCardsPerMatch = 3;         // 玩家每局抽取的不重复手牌数（用完不补）
        public int EnemyCardsPerMatch = 3;          // 敌王每局抽取的不重复手牌数（教学第 1 关黎明堡自动为 0）

        // --- 国策 · 军政 3 张 ---
        public int ConscriptUnits = 8;              // 【征兵】为目标己方塔立刻增加的精锐兵力
        public int ConscriptOverflowCap = 12;       // 【征兵】允许超过塔兵力上限的额外溢出额度

        public float ForcedMarchDuration = 6.0f;    // 【急行】全局行军加速持续秒数
        public float ForcedMarchSpeedMultiplier = 2.00f; // 【急行】己方行军速度倍率（+100%）

        public float IronWallDuration = 8.0f;       // 【铁壁】目标己方塔城防光罩持续秒数
        public float IronWallDamageReduction = 0.50f;    // 【铁壁】承受敌军攻城伤害减免比例（50%）
        public float IronWallGrowthMultiplier = 1.25f;   // 【铁壁】持续期间产兵微幅加速倍率（+25%）

        // --- 天象 · 神威 3 张 ---
        public float SkyfireDamageRatio = 0.40f;    // 【天火】轰减目标塔当前兵力的比例（40%）
        public int SkyfireMinDamage = 6;            // 【天火】对目标塔的保底伤害
        public float SkyfireAoeRadius = 2.60f;      // 【天火】落点周边焚毁敌方空中部队的 AoE 半径（沙盘局部单位）
        public float SkyfireFlightDamageRatio = 0.55f;   // 【天火】对范围内敌方空中部队的伤害比例
        public int SkyfireFlightMinDamage = 4;      // 【天火】对范围内敌方空中部队的保底伤害

        public float FrostSealDuration = 6.0f;      // 【冰封】冻结敌方塔（停产且禁出兵）的持续秒数

        public float ThunderstormDuration = 6.0f;   // 【雷暴】全局天象持续秒数
        public float ThunderstormEnemySpeedMultiplier = 0.50f;    // 【雷暴】敌方空中行军速度倍率（-50%）
        public float ThunderstormFriendlySpeedMultiplier = 1.15f; // 【雷暴】施法方顺风微提速倍率（+15%）
        public float ThunderstormTickInterval = 1.25f;            // 【雷暴】雷击劈落间隔秒数
        public int ThunderstormFlightTickDamage = 1;              // 【雷暴】每次雷击对敌方空中部队的减员

        // --- 敌王 AI 出牌节奏与门槛（按难度梯度） ---
        public float EnemyCardInitialDelayScout = 22.0f;    // 休闲档：开局最小等待秒数
        public float EnemyCardInitialDelayCaptain = 14f;  // 标准档：开局最小等待秒数（兼顾开局节奏与既有战术关卡平衡）
        public float EnemyCardInitialDelayAdmiral = 12.0f;  // 激战档：开局最小等待秒数

        public float EnemyCardCooldownScout = 18.0f;        // 休闲档：两张牌之间的最小冷却秒数
        public float EnemyCardCooldownCaptain = 11.0f;      // 标准档：两张牌之间的最小冷却秒数
        public float EnemyCardCooldownAdmiral = 10.0f;      // 激战档：两张牌之间的最小冷却秒数

        public float EnemyCardScoreThresholdScout = 14.0f;   // 休闲档：敌王出牌最低战术得分门槛（较克制）
        public float EnemyCardScoreThresholdCaptain = 9.0f;  // 标准档：敌王出牌最低战术得分门槛
        public float EnemyCardScoreThresholdAdmiral = 6.0f;  // 激战档：敌王出牌最低战术得分门槛（更积极）

        public float EnemyCardRevealSeconds = 1.20f;        // 敌王出牌亮面悬浮展示秒数

        // Private copy per pilot battle. Never leak trial values into a resumed lesson or campaign.
        internal SkyrelayBalance HarborRules()
        {
            var rules = (SkyrelayBalance)MemberwiseClone();
            rules.ProductionRate *= .8f;
            rules.MarchSpeed *= .8f;
            rules.SiegeWindow = 3.8f;
            rules.GuardBlock = 4;
            rules.FactoryUnitsPerBonus = 3;
            rules.BeaconProduction = 2f;
            rules.EnemyCardInitialDelayCaptain = 18;
            rules.EnemyCardCooldownCaptain = 17;
            rules.EnemyCardCooldownAdmiral = 15;
            return rules;
        }

        static SkyrelayBalance current;
        public static SkyrelayBalance Current => current ??= Load();

        public static SkyrelayBalance Load()
        {
            var cfg = new SkyrelayBalance();
            try
            {
                var asset = Resources.Load<TextAsset>("SkyrelayBalance");
                if (asset != null && !string.IsNullOrWhiteSpace(asset.text))
                    JsonUtility.FromJsonOverwrite(asset.text, cfg);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("SkyrelayBalance Resources override skipped: " + ex.Message);
            }
            try
            {
                if (Application.isPlaying && !string.IsNullOrEmpty(Application.persistentDataPath))
                {
                    string customPath = Path.Combine(Application.persistentDataPath, "skyrelay_balance.json");
                    if (File.Exists(customPath))
                        JsonUtility.FromJsonOverwrite(File.ReadAllText(customPath), cfg);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("SkyrelayBalance runtime JSON override skipped: " + ex.Message);
            }
            return cfg;
        }

        public static void ApplyJsonOverride(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return;
            JsonUtility.FromJsonOverwrite(json, Current);
        }

        public static void ResetDefaults()
        {
            current = new SkyrelayBalance();
        }

        public float InitialDelay(Difficulty diff) => diff switch
        {
            Difficulty.Scout => EnemyCardInitialDelayScout,
            Difficulty.Admiral => EnemyCardInitialDelayAdmiral,
            _ => EnemyCardInitialDelayCaptain
        };

        public float Cooldown(Difficulty diff) => diff switch
        {
            Difficulty.Scout => EnemyCardCooldownScout,
            Difficulty.Admiral => EnemyCardCooldownAdmiral,
            _ => EnemyCardCooldownCaptain
        };

        public float ScoreThreshold(Difficulty diff) => diff switch
        {
            Difficulty.Scout => EnemyCardScoreThresholdScout,
            Difficulty.Admiral => EnemyCardScoreThresholdAdmiral,
            _ => EnemyCardScoreThresholdCaptain
        };
    }
}
