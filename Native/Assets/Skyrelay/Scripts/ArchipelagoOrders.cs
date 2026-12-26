using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        // A batch is one reservation. Keep at least four defenders and never draft
        // from the current battle line. Test again before executing a paused order.
        public int Muster(int target)
        {
            if (target < 0 || target >= Towers.Count || !VisibleTo(1,target)) return 0;
            int result = 0;
            foreach (var t in Towers)
            {
                if (t.Index == target || !CanDispatch(t.Index,1) || t.Units < 8 || t.SiegeUntil > 0 ||
                    WarningTarget == t.Index || !RouteOpen(1,t.Index,target)) continue;
                int bit = 1 << t.Index;
                bool reserved = false;
                foreach (var order in Plans) reserved |= (order.sources & bit) != 0;
                if (reserved || ReadFront(t.Index).Incoming > 0) continue;
                var route = PreviewGroup(bit,target,1);
                if (route.Arriving > 0) result |= bit;
            }
            return result;
        }
    }

    public sealed partial class SkyrelayGame
    {
        const int IslandChapter = 23;
        bool islandsPage, gathering, nearControl;
        bool MoonAssault => mission == 26 && match.Goal.Type == Objective.Capture;
        bool Advanced => !Practice && mission >= MatchModel.FirstCardMission;
        bool Visible(int i) => i >= 0 && i < match.Towers.Count && match.VisibleTo(1,i);
        bool Lit(Vector3 p) => !match.HasWarFog || match.PointVisibleTo(1,new Vector2(p.x,p.z));

        void ImpactVisible(Vector3 at, int side, ImpactKind kind)
        {
            if (Lit(at)) effects.Burst(at,side,kind);
        }

        void Earned(int side,int site,CardKind card)
        {
            if (side != 1) return;
            notice = $"获得{CardCatalog.Get(card).Title} · {CardCatalog.Get(card).TargetHint}松开";
            noticeUntil = clock + 3;
            battleAudio?.PlayCardPick(false);
        }

        void PageLayout(bool giant)
        {
            SetButtonPos("gather", giant ? new Vector3(-7.04f,-.42f,-5.65f) : new Vector3(-7.09f,-.59f,-5.56f));
            SetButtonPos("near",new Vector3(5.15f,-.42f,-5.65f));
            SetButtonPos("advance",giant ? new Vector3(7.04f,-.42f,-5.65f) : new Vector3(7.08f,-.59f,-5.56f));
            SetButtonPos("chapter",giant ? new Vector3(0,-.01f,-4.39f) : new Vector3(0,-.13f,-4.24f));
            for (int i=0; i<missionButtons.Count; i++)
            {
                bool late = i >= IslandChapter;
                int cols = late ? 3 : 5;
                int n = late ? i-IslandChapter : i;
                int row = n/cols;
                int span = Mathf.Min(cols,(late ? missionButtons.Count-IslandChapter : IslandChapter)-row*cols);
                float x = (n%cols - .5f*(span-1)) * (giant ? 2.28f : 2.55f);
                var p = giant ? new Vector3(x,1.44f-row*.31f,.7f-row*.99f)
                              : new Vector3(x,1.9f-row*.48f,2.8f-row*1.38f);
                if (late) { p.y -= .27f+row*.22f; p.z -= .45f+row*.32f; p.x *= 1.24f; }
                missionButtons[i].Root.transform.localPosition = p;
            }
        }

        void CreateFogPin(TowerState tower, TowerView view)
        {
            if (!match.HasWarFog) return;
            Vector3 position = view.Root.transform.localPosition + Vector3.up*.48f;
            var pin = deck.Text("Uncharted",towerRoot,position,"",Ivory,.42f,.56f);
            pin.transform.localRotation = ReadingAngle;
            bool goal = tower.Index == match.Goal.Site;
            deck.Art(pin.transform,goal ? "compass" : "target",0,0,goal ? .98f : .68f,goal ? .98f : .68f);
            var hit = pin.gameObject.AddComponent<InteractiveTarget>();
            hit.Kind = InteractiveKind.Tower;
            hit.Index = tower.Index;
            var box = pin.gameObject.AddComponent<BoxCollider>();
            box.size = new Vector3(1.12f,.94f,.15f);
            view.FogPin = pin;
            pin.gameObject.SetActive(goal && !Visible(tower.Index));
        }

        string Landmark(int i) => match.SiteAt(i) switch
        {
            1 when MoonAssault && match.Towers[i].Kind == TowerKind.Factory => "星灯工坊",
            1 => "星灯", 2 => "云渡", 3 => "风锚", 4 => "物资", _ => ""
        };

        string LandmarkTip(int i) => match.SiteAt(i) switch
        {
            1 => "占领扩大视野", 2 => "占领开山路", 3 => "占领避风暴", _ => ""
        };

        string Prize(int i)
        {
            if (!Visible(i) || match.RewardAt(i) is not CardKind k) return "";
            return match.RewardSpent(i) ? "已取" : CardCatalog.Get(k).Title;
        }

        int relay = -1;
        int SuggestRelay(int target)
        {
            if (!Visible(target)) return -1;
            int result = -1;
            float closest = float.PositiveInfinity;
            foreach (var mid in match.Towers)
            {
                int index = mid.Index;
                if (index == target || !Visible(index) || Selected(index) || !match.RouteOpen(1,index,target)) continue;
                float range = (mid.Position - match.Towers[target].Position).sqrMagnitude;
                if (range >= closest) continue;
                bool available = gathering && match.Muster(index) != 0;
                if (!gathering)
                    foreach (var t in match.Towers)
                        if (Selected(t.Index) && match.RouteOpen(1,t.Index,index)) available = true;
                if (available) { closest = range; result = index; }
            }
            return result;
        }

        string BlockReason(int to)
        {
            if (!Visible(to)) return "雾中未知 · 先夺星灯或用星探";
            foreach (var t in match.Towers)
                if (Selected(t.Index) && t.Index != to && !match.RouteOpen(1,t.Index,to))
                    return match.RouteHint(1,t.Index,to) + (relay < 0 ? "" : " · 可先到青环岛");
            return "直线受阻 · 换目标中转";
        }

        string SkyStatus()
        {
            if (match.SkyEvent == 0 || Finished || menuOpen) return "";
            string eventTitle = match.SkyEvent switch
            {
                1 => "风暴", 2 => "星潮", 3 => "追风", _ => "月蚀"
            };
            string area = match.SkyEvent is 2 or 4 ? "全图" : match.EventCenter.x < -1 ? "左圈" :
                match.EventCenter.x > 1 ? "右圈" : "中圈";
            string advice = match.SkyEvent switch
            {
                1 => "减产减速 · 夺锚", 2 => "开放山路", 3 => "减产 · 出发加速", _ => "视野缩小 · 星灯不变"
            };
            return $"{area}{eventTitle} {Mathf.CeilToInt(match.EventRemaining)}s{(match.EventActive?"结束":"后")} · {advice}";
        }

        string IslandLesson()
        {
            if (match.PlayerHand.Count > 0)
            {
                var card = CardCatalog.Get(match.PlayerHand[0]);
                return card.Kind == CardKind.ScoutFlare ? "用星探照亮远岛12秒" : "夺星灯扩视野 · 消灭敌军";
            }
            if (gathering) return "指向目标看合兵 · 空捏取消";
            foreach (var t in match.Towers)
                if (Visible(t.Index) && match.RewardAt(t.Index).HasValue && !match.RewardSpent(t.Index))
                    return $"点合兵 · 再夺{Prize(t.Index)}标记岛";
            return "夺星灯探雾 · 消灭敌军";
        }
    }
}
