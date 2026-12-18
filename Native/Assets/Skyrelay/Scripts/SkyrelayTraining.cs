using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        // Reuse authored geometry and routes. Never mutate the cached campaign atlas.
        void SetPracticeSites(int lesson)
        {
            if (lesson == 3)
            {
                Towers[0].Units = 34;
                Towers[1].Units = 16;
                Towers[2].Owner = 2;
                Towers[2].Units = 8;
                Towers[3].Units = 26;
                return;
            }
            int[] units = lesson == 1 ? new[] { 24, 4, 6, 8, 14 } : new[] { 30, 5, 5, 9, 16 };
            foreach (var t in Towers)
            {
                t.Owner = t.Index == 0 ? 1 : 0;
                t.Units = units[t.Index];
                t.Kind = lesson == 1 ? TowerKind.Tower : t.Index switch
                {
                    1 => TowerKind.Factory, 2 => TowerKind.Beacon,
                    3 or 4 => TowerKind.Guard, _ => TowerKind.Tower
                };
                t.MaxUnits = t.Kind switch
                {
                    TowerKind.Factory => 36, TowerKind.Beacon => 54,
                    TowerKind.Guard => 50, _ => 42
                };
            }
        }
    }

    public sealed partial class SkyrelayGame
    {
        const string TrainingKey = "Skyrelay.Training.v1";
        int lesson;
        MatchModel suspendedMatch;
        bool suspendedPause;
        int guideSource, guideTarget;
        CardKind? guideCard;
        string instruction;
        bool Practice => lesson != 0;

        void BeginTraining(int number)
        {
            if (!Practice)
            {
                suspendedMatch = match;
                suspendedPause = paused;
            }
            lesson = number;
            mission = lesson == 3 ? 2 : 4;
            match = new MatchModel(mission, Difficulty.Captain, false, lesson);
            MountBoard();
            chapterText.text = $"练习 {lesson}/3";
            titleText.text = lesson switch { 1 => "捏合派兵", 2 => "攻守取舍", _ => "国策天象" };
        }

        static bool ShouldTrain(string key) => PlayerPrefs.GetInt(key) == 0;

        static void SaveTraining(string key)
        {
            PlayerPrefs.SetInt(key, 1);
            PlayerPrefs.Save();
        }

        void RememberTraining()
        {
            if (!Practice || !Application.isPlaying || autoDemoEnabled) return;
            SaveTraining(TrainingKey);
        }

        void TrainingAction(string action)
        {
            if (action == "reset" || action == "continue" && match.State != MatchState.Won)
                BeginTraining(lesson);
            else if (action != "next" && lesson < 3)
                BeginTraining(lesson + 1);
            else
            {
                RememberTraining();
                lesson = 0;
                match = suspendedMatch;
                suspendedMatch = null;
                mission = match.Mission;
                MountBoard(true);
                paused = suspendedPause;
            }
        }

        // Re-evaluate from actual ownership and live orders, including alternate routes and retries.
        void GuidePractice()
        {
            guideCard = null;
            guideSource = guideTarget = -1;
            if (!Practice || Finished) return;
            var towers = match.Towers;
            if (lesson == 3)
            {
                foreach (var t in towers)
                {
                    if (t.Owner == 1 && (guideSource < 0 || t.Units > towers[guideSource].Units))
                        guideSource = t.Index;
                    if (t.Owner > 1 && (guideTarget < 0 || t.Units > towers[guideTarget].Units))
                        guideTarget = t.Index;
                }
                if (match.PlayerHand.Contains(CardKind.Conscript) && guideSource >= 0)
                {
                    guideCard = CardKind.Conscript;
                    guideTarget = guideSource;
                    instruction = "出兵前 · 征兵拖到蓝塔松开";
                }
                else if (match.PlayerHand.Contains(CardKind.Skyfire) && guideTarget >= 0)
                {
                    guideCard = CardKind.Skyfire;
                    instruction = "敌军密集 · 天火拖到红塔";
                }
                else if (match.PlayerHand.Contains(CardKind.ForcedMarch) && guideSource >= 0)
                {
                    guideCard = CardKind.ForcedMarch;
                    guideTarget = -1;
                    instruction = "急行拖入场中 · 趁加速出兵";
                }
                else
                {
                    instruction = guideTarget < 0 ? "守住蓝塔 · 消灭在途敌军" :
                        match.IsForcedMarchActive(1) ? "急行中 · 两座蓝塔齐攻红塔" : "多塔合攻 · 夺下全部红塔";
                    guideSource = -1;
                }
                return;
            }

            // Prefer the strongest ready source, but leave both opening choices available.
            int bestPower = -1;
            foreach (var t in towers)
            {
                if (t.Owner != 0 || fronts[t.Index].OwnAttack + fronts[t.Index].Friendly > t.Units) continue;
                guideTarget = t.Index;
                break;
            }
            if (guideTarget < 0)
            {
                instruction = "围攻中 · 攻强于守就能换旗";
                return;
            }
            foreach (var t in towers)
            {
                if (!match.Preview(t.Index, guideTarget, out var route)) continue;
                if (route.Power <= bestPower) continue;
                bestPower = route.Power;
                guideSource = t.Index;
            }
            if (lesson == 1)
            {
                instruction = selected != 0 ? "拖到金圈松开 · 派出一半" :
                    match.Orders == 0 ? "捏住蓝塔 · 拖到白塔松开" :
                    "金格可派兵 · 把白塔全变蓝";
            }
            else
            {
                instruction = guideTarget == 1 && towers[2].Owner == 0 ? "先选工坊加攻，或晶塔快产" :
                    guideTarget == 1 ? "晶塔快产 · 再占工坊加攻" :
                    guideTarget == 2 ? "工坊加攻 · 再占晶塔快产" :
                    "盾塔逐队抵消 · 集兵再攻";
            }
        }

        string PracticeSignal(TowerState t)
        {
            if (!Practice || Finished) return null;
            if (lesson == 2 && t.Index != 0)
                return t.Kind switch
                {
                    TowerKind.Factory => "工坊加攻", TowerKind.Beacon => "晶塔快产",
                    _ => $"盾塔 -{SkyrelayBalance.Current.GuardBlock}"
                };
            if (t.Index == guideTarget)
                return guideCard.HasValue ? CardCatalog.Get(guideCard.Value).Title : "攻这里";
            return guideCard == null && t.Index == guideSource && selected == 0 ? "从这里" : null;
        }
    }
}
