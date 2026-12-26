using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        // Reuse authored geometry and routes. Never mutate the cached campaign atlas.
        void SetPracticeSites(int lesson)
        {
            if (lesson >= 3)
            {
                Towers[0].Units = 34;
                Towers[1].Units = 16;
                Towers[2].Owner = 2;
                Towers[2].Units = 8;
                Towers[3].Units = 26;
                return;
            }
            int[] units = lesson == 1 ? new[] { 24, 4, 6, 8, 14 } : new[] { 36, 5, 5, 7, 16 };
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
        const string CardLessonKey = "Skyrelay.CardLesson.v1";
        enum ChartPage { Missions, Lessons, Offer, Skins }
        ChartPage page;
        BillboardText chartTitle, chartInfo;
        string offerKey;
        int lesson;
        MatchModel suspendedMatch;
        bool suspendedPause, suspendedNear;
        int guideSource, guideTarget;
        CardKind? guideCard;
        string instruction;
        bool Practice => lesson != 0;
        bool CanReplayCards => match.CardsEnabled || !ShouldTrain(CardLessonKey);

        static string ButtonIcon(string action) => action switch
        {
            "chapter" => "next", "advance" => "next", "skin" => "group", "align" => "target", "choiceA" => "map", "choiceB" => "next", _ => action
        };

        void OfferCards(string key)
        {
            if (mission != MatchModel.FirstCardMission || !ShouldTrain(key)) return;
            offerKey = key;
            ClickButton("map");
            page = ChartPage.Offer;
            RefreshInterface();
        }

        bool HandleMenuAction(string action)
        {
            if (page == ChartPage.Offer)
            {
                if (action is not ("choiceA" or "choiceB")) return true;
                SaveTraining(offerKey);
                page = ChartPage.Missions;
                if (action == "choiceA") BeginTraining(3);
                else ClickButton("map");
                return true;
            }
            if (action == "map" && page != ChartPage.Missions) page = ChartPage.Missions;
            else if (action == "music" && page == ChartPage.Missions) battleAudio.ToggleMusic();
            else if (action == "skin") OpenSkins();
            else if (action == "align")
            {
                if (giantTabletop) RequestAlignment();
                else
                {
                    boardRoot.SetPositionAndRotation(new Vector3(0, .95f, 1.35f), Quaternion.identity);
                    boardRoot.localScale = Vector3.one * InitialBoardScale;
                }
            }
            else if (action == "next" && page == ChartPage.Skins) SetSkin((skin + 1) % SkinNames.Length, true);
            else if (action == "next") page = ChartPage.Lessons;
            else if (page == ChartPage.Lessons && action is "choiceA" or "choiceB")
            {
                if (action == "choiceA" || CanReplayCards) BeginTraining(action == "choiceA" ? 1 : 3);
            }
            else return false;
            RefreshInterface();
            return true;
        }

        void BeginTraining(int number)
        {
            if (!Practice)
            {
                suspendedMatch = match;
                suspendedPause = paused;
                suspendedNear = nearControl;
            }
            lesson = number;
            mission = lesson >= 3 ? 2 : 4;
            match = new MatchModel(mission, Difficulty.Captain, false, lesson);
            MountBoard();
            chapterText.text = lesson >= 3 ? $"手牌 {lesson-2}/2" : $"练习 {lesson}/2";
            titleText.text = lesson switch { 1 => "捏合派兵", 2 => "攻守取舍", 3 => "出击时机", _ => "攻防时机" };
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
            SaveTraining(lesson >= 3 ? CardLessonKey : TrainingKey);
        }

        void TrainingAction(string action)
        {
            if (action == "reset" || action == "continue" && match.State != MatchState.Won)
                BeginTraining(lesson);
            else if (action != "next" && lesson is 1 or 3)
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
                nearControl = suspendedNear;
            }
        }

        // Re-evaluate from actual ownership and live orders, including alternate routes and retries.
        void GuidePractice()
        {
            guideCard = null;
            guideSource = guideTarget = -1;
            if (!Practice || Finished) return;
            var towers = match.Towers;
            if (lesson >= 3)
            {
                foreach (var t in towers)
                {
                    if (t.Owner == 1 && (guideSource < 0 || t.Units > towers[guideSource].Units))
                        guideSource = t.Index;
                    if (t.Owner > 1 && (guideTarget < 0 || t.Units > towers[guideTarget].Units))
                        guideTarget = t.Index;
                }
                if (match.PlayerHand.Contains(CardKind.FrostSeal) && guideTarget >= 0)
                {
                    guideCard = CardKind.FrostSeal;
                    instruction = "冰封拖到红塔 · 禁派并停产";
                }
                else if (match.PlayerHand.Contains(CardKind.IronWall) && guideSource >= 0)
                {
                    foreach (var t in towers)
                        if (t.Owner == 1 && (t.SiegeUntil > 0 || fronts[t.Index].Incoming > 0)) guideSource = t.Index;
                    guideTarget = guideSource;
                    guideCard = CardKind.IronWall;
                    instruction = "铁壁拖到蓝塔 · 减伤又增产";
                }
                else if (match.PlayerHand.Contains(CardKind.Thunderstorm))
                {
                    guideTarget = -1;
                    guideCard = CardKind.Thunderstorm;
                    instruction = match.Flights.Exists(f => !f.Arrived && f.Side > 1)
                        ? "敌军在途 · 雷暴拖入场中" : "先派兵 · 敌军出动时放雷暴";
                }
                else if (match.PlayerHand.Contains(CardKind.Conscript) && guideSource >= 0)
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
                if (t.Owner != 0) continue;
                if (fronts[t.Index].OwnAttack > t.Units || fronts[t.Index].Friendly > 0)
                {
                    instruction = fronts[t.Index].Friendly > 0 ? "观察蓝塔补兵 · 等待队伍抵达" : "围攻中 · 攻强于守就能换旗";
                    return;
                }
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
                if (t.Owner != 1 || !match.Preview(t.Index, guideTarget, out var route)) continue;
                if (lesson == 2 && t.Kind == TowerKind.Factory && guideTarget >= 3 &&
                    route.Attack.Bonus > 0 && route.Power > towers[guideTarget].Units)
                {
                    guideSource = t.Index;
                    break;
                }
                if (route.Power <= bestPower) continue;
                bestPower = route.Power;
                guideSource = t.Index;
            }
            if (guideSource < 0)
            {
                instruction = "等蓝塔补兵和金格 · 再派一队";
                return;
            }
            if (lesson == 1)
            {
                instruction = selected != 0 ? "拖到金圈松开 · 派出一半" :
                    match.Orders == 0 ? "捏住蓝塔 · 拖到白塔松开" :
                    "金格可派兵 · 把白塔全变蓝";
            }
            else
            {
                instruction = guideTarget switch
                {
                    1 => "夺下工坊 · 从这里进攻有加成",
                    2 => "夺下晶塔 · 看青条更快补满",
                    _ when guideSource == 1 => "工坊拖向盾塔 · 对比人数和战力",
                    _ => "集兵攻盾塔 · 每队都会被挡"
                };
            }
        }

        string PracticeSignal(TowerState t)
        {
            if (!Practice || Finished) return null;
            if (t.Index == guideTarget)
                return guideCard.HasValue ? CardCatalog.Get(guideCard.Value).Title : "目标";
            return guideCard == null && t.Index == guideSource && selected == 0 ? "从这里" : null;
        }
    }
}
