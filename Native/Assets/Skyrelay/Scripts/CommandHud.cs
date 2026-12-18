using UnityEngine;

namespace Skyrelay
{
    public sealed partial class SkyrelayGame
    {
        Transform hudRoot;
        static readonly Color Ink = new Color(.076f,.164f,.26f);
        static readonly Color Ivory = new Color(1,.976f,.892f);
        static readonly Color Honey = new Color(1,.843f,.52f);
        static readonly Color Mint = new Color(.04f,.9f,.74f);
        static readonly Color Coral = new Color(1,.34f,.14f);
        static readonly Color Brass = new Color(1,.67f,.12f);
        MaterialPropertyBlock courseStyle;
        BillboardText actionText, scoreText, goalText, blueScore, redScore;
        Transform goalFill;
        MeshFilter actionPlate;
        Front[] fronts;
        DispatchPreview preview;
        int scoreKey, urgentTower = -1;
        float nextAlert, noticeUntil;
        string notice;
        bool Finished => match.State == MatchState.Won || match.State == MatchState.Lost;
        bool MultiRallyReinforce => OpticalActive && !collecting && CountBits(selected) >= 2 &&
            hoverTower >= 0 && Selected(hoverTower) && match.Towers[hoverTower].Owner == MatchModel.PlayerSide &&
            (IsDraggingTower(leftHand) || IsDraggingTower(rightHand));
        bool Aiming => selected != 0 && hoverTower >= 0 && ((!Selected(hoverTower) &&
            !(collecting && match.Towers[hoverTower].Owner == MatchModel.PlayerSide)) || MultiRallyReinforce);
        static string DifficultyName(Difficulty value) => value switch
        {
            Difficulty.Scout => "休闲",
            Difficulty.Admiral => "激战",
            _ => "标准"
        };

        void CreateCommandHud()
        {
            hudRoot = new GameObject("Command deck").transform;
            hudRoot.SetParent(boardRoot, false);
            titleText = deck.Text("Mission", hudRoot, new Vector3(-7.26f, 4.25f, 6.25f), "", Ivory, .448f, 2.27f, .87f);
            var title = titleText.transform;
            deck.Art(title, "title", 0, -.025f, 5.54f, .96f);
            deck.Art(title, "compass", -2.48f, 0, 1.28f, 1.28f, 3);
            chapterText = deck.Text("Chapter", title, new Vector3(-1.15f,0,0), "", Honey, .326f, 1.1f);
            scoreText = deck.Text("Clock", hudRoot, new Vector3(-.39f, 4.25f, 6.25f), "", Ivory, .418f, 1.58f);
            deck.Art(scoreText.transform, "score", 0, -.03f, 5.13f, .91f);
            blueScore = deck.Text("Allies", scoreText.transform, Vector3.left*1.38f, "", new Color(.55f,.86f,1), .465f, .72f);
            redScore = deck.Text("Rivals", scoreText.transform, Vector3.right*1.38f, "", new Color(1,.65f,.53f), .465f, .72f);
            goalText = deck.Text("Objective", hudRoot, new Vector3(-.39f, 3.43f, 5.85f), "", Honey, .337f, 5.57f);
            deck.Art(goalText.transform, "objective", 0, -.025f, 6.16f, .708f);
            goalFill = deck.Art(goalText.transform, "progress", 0, 0, 1, .056f, 3).transform;

            detailText = deck.Text("Order", hudRoot, new Vector3(0, -.59f, -5.56f), "", Ink, .316f, 5.56f, .62f);
            deck.Art(detailText.transform, "order", 0, -.017f, 8.25f, .856f);
            actionText = deck.Text("Action", detailText.transform, new Vector3(-3.17f, 0, 0), "", Ivory, .345f, 1.12f);
            actionPlate = deck.Art(actionText.transform, "action", 0, -.018f, 1.57f, .675f, 3);
        }

        void CreateBadge(TowerView view, float height)
        {
            view.Units = deck.Text("Units", view.Root.transform, Vector3.up * height, "", Color.white, .482f, .82f);
            var anchor = view.Units.transform;
            view.Plate = deck.Art(anchor, "pin0", 0, -.065f, 1.06f, .9f);
            for (int i = 0; i < view.Charges.Length; i++)
                view.Charges[i] = deck.Art(anchor, "charge", 0, 0, .31f, .072f, 3);

            view.Signal = deck.Text("Signal", anchor, Vector3.up*.655f, "", Ivory, .302f, 1.65f, layer: 8);
            view.SignalPlate = deck.Art(view.Signal.transform, "alert", 0, -.018f, 1.98f, .574f, 6);
            view.Countdown = deck.Art(view.Signal.transform, "charge", 0, 0, 1, .055f, 7).transform;
            view.Signal.gameObject.SetActive(false);
        }

        void RefreshBadge(TowerState tower, TowerView view)
        {
            bool ours = tower.Owner == MatchModel.PlayerSide;
            if (view.DisplayedUnits != tower.Units)
            {
                view.DisplayedUnits = tower.Units;
                view.Units.text = tower.Units.ToString();
            }
            for (int slot = 0; slot < view.Charges.Length; slot++)
            {
                var bar = view.Charges[slot];
                if (!ours)
                {
                    bar.gameObject.SetActive(false);
                    continue;
                }
                bool ready = slot < tower.Dispatches;
                float fill = ready ? 1 : slot == tower.Dispatches ? 1 - tower.Recharge / MatchModel.DispatchSeconds : 0;
                var art = deck[ready ? "charge" : "progress"];
                if (bar.sharedMesh != art) bar.sharedMesh = art;
                Fill(bar.transform, -.353f + slot * .396f, -.231f, .31f, fill);
            }

            var front = fronts[tower.Index];
            bool siege = tower.SiegeUntil > 0;
            bool threat = ours && !Finished && (siege || front.Incoming > 0);
            bool critical = threat && ((siege && front.Attack >= tower.Units) ||
                (front.Incoming > 0 && front.Incoming + front.Attack >= tower.Units) ||
                (front.Incoming >= 6 && tower.Units <= 10));
            bool contested = !ours && !Finished && (front.OwnAttack > 0 || front.Friendly > 0) && front.EnemyWave > 0;
            view.CriticalDanger = critical;
            if (threat || contested)
            {
                bool defending = urgentTower >= 0 && match.Towers[urgentTower].Owner == MatchModel.PlayerSide;
                bool urgentCrit = urgentTower >= 0 && urgentTower < towerViews.Count && towerViews[urgentTower].CriticalDanger;
                if (urgentTower < 0 ||
                    (critical != urgentCrit ? critical : ours != defending ? ours : front.Deadline < fronts[urgentTower].Deadline))
                    urgentTower = tower.Index;
                if ((!view.Warned || critical) && match.Time >= nextAlert)
                {
                    battleAudio?.PlayDangerAlarm(view.Root.transform.position, clock);
                    Pulse(activeHand ?? rightHand, critical ? .32f : .23f);
                    nextAlert = match.Time + (critical ? 2.2f : 1.5f);
                }
            }
            view.Warned = threat || contested;
            bool focus = Aiming && tower.Index == hoverTower;
            bool blocked = Aiming && preview.Routes > 0 && Selected(tower.Index) && routes[tower.Index].Sent == 0 && tower.Index != hoverTower;
            bool objective = tower.Index == match.Goal.Site;
            bool inspired = ours && !Finished && tower.InspireUntil > match.Time;
            bool frozen = !Finished && tower.FrozenUntil > match.Time;
            bool ironWall = !Finished && tower.IronWallUntil > match.Time;
            string marker = PracticeSignal(tower);
            view.Signal.gameObject.SetActive(!Finished && (marker != null || siege || view.Warned || focus || blocked || objective || inspired || frozen || ironWall));
            if (!view.Signal.gameObject.activeSelf)
            {
                view.SignalBounds = default;
                return;
            }
            if (!siege) view.Countdown.gameObject.SetActive(false);
            if (focus)
            {
                if (preview.Routes == 0)
                    Signal(view, "航线受阻", "alert");
                else if (preview.Arriving == 0)
                    Signal(view, "仅清障", "alert");
                else if (threat && preview.Timely > 0 && preview.Timely < preview.Arriving)
                    Signal(view, $"及时 {preview.Timely}", "action");
                else if (threat)
                    Signal(view, OnTime(front) ? "能赶上" : $"晚 {preview.Duration - front.Deadline:F1}s",
                        OnTime(front) ? "action" : "alert");
                else if (preview.Routes > 1)
                    Signal(view, $"{(ours ? "合援" : "合围")} {preview.Power} · {preview.Duration:F1}s", ours ? "action" : "navy");
                else
                    Signal(view, $"{(ours ? "援" : "攻")} {preview.Power}  {preview.Duration:F1}s", ours ? "action" : "navy");
            }
            else if (frozen)
                Signal(view, $"冰封 {Mathf.CeilToInt(tower.FrozenUntil - match.Time)}s", "navy");
            else if (contested)
                Signal(view, $"来袭 {front.EnemyWave}", "alert");
            else if (siege)
                Signal(view, $"{(critical ? "危城" : "攻")} {front.Attack}  {front.Deadline:F1}s", ours ? "alert" : "navy");
            else if (blocked && !threat)
                Signal(view, "留守", "alert");
            else if (critical)
                Signal(view, $"危城 {front.Incoming}", "alert");
            else if (threat)
                Signal(view, $"来袭 {front.Incoming}", "alert");
            else if (ironWall)
                Signal(view, $"铁壁 {Mathf.CeilToInt(tower.IronWallUntil - match.Time)}s", "action");
            else if (marker != null) Signal(view, marker, tower.Index == guideTarget ? "action" : "navy");
            else if (objective)
                Signal(view, BattleGoal.Name(match.Goal.Type), "objectivePin");
            else
                Signal(view, "破城鼓舞", "action");
            if (siege)
            {
                float duration = tower.Owner == 0 ? MatchModel.NeutralSeconds : MatchModel.SiegeSeconds;
                Fill(view.Countdown, -.73f, -.195f, 1.46f, front.Deadline / duration);
            }
        }

        static void Fill(Transform bar, float left, float y, float width, float portion)
        {
            width *= Mathf.Clamp01(portion);
            bar.gameObject.SetActive(width > .001f);
            bar.localPosition = new Vector3(left + width / 2, y, 0);
            bar.localScale = new Vector3(width, bar.localScale.y, 1);
        }

        void Signal(TowerView view, string label, string background)
        {
            if (view.SignalPlate.sharedMesh != deck[background]) view.SignalPlate.sharedMesh = deck[background];
            if (view.Signal.text == label) return;
            view.Signal.text = label;
            float w = label.Length == 2 ? 1.18f : label.Length >= 11 ? 2.24f : 1.98f;
            view.SignalPlate.transform.localScale = new Vector3(w, .574f, 1);
        }

        // Compare angular extents from the centre eye so both eyes see the same placement.
        // Only the callout moves, never the clickable garrison or the tower's collider.
        void PlaceSignals()
        {
            var camera = eye.transform.worldToLocalMatrix;
            float scale = boardRoot.lossyScale.x;
            foreach (var v in towerViews)
            {
                var p = camera.MultiplyPoint3x4(v.Units.transform.position);
                float depth = Mathf.Max(.01f, p.z);
                v.ScreenScale = scale/depth;
                v.PinBounds = new Rect((Vector2)p/depth - new Vector2(.57f,.47f)*v.ScreenScale,
                    new Vector2(1.14f,.87f)*v.ScreenScale);
            }
            for (int i = 0; i < towerViews.Count; i++)
            {
                var v = towerViews[i];
                if (!v.Signal.gameObject.activeSelf) continue;
                float half = v.SignalPlate.transform.localScale.x*.5f;
                var size = new Vector2(half*2, .57f)*v.ScreenScale;
                var origin = v.PinBounds.center + Vector2.up*(.035f*v.ScreenScale);
                float best = float.PositiveInfinity;
                Vector2 chosen = default;
                for (int attempt = 0; attempt < 5; attempt++)
                {
                    var offset = attempt switch
                    {
                        1 => new Vector2(-.36f, .655f),
                        2 => new Vector2(.36f, .655f),
                        3 => new Vector2(-half-.58f, 0),
                        4 => new Vector2(half+.58f, 0),
                        _ => new Vector2(0, .655f)
                    };
                    var bounds = new Rect(origin + offset*v.ScreenScale - size*.5f, size);
                    // A small preference for the current side avoids flicker during head motion.
                    float cost = attempt == 0 ? 0 : attempt < 3 ? 1 : 2;
                    if (v.SignalBounds.width > 0 && (Vector2)v.Signal.transform.localPosition == offset) cost -= 1.1f;
                    if (Practice && giantTabletop && i == 1 && lesson < 3 && attempt < 3) cost += 6;
                    if (cost >= best) continue;
                    for (int j = 0; j < towerViews.Count; j++)
                    {
                        var other = towerViews[j];
                        if (i == j) continue;
                        if (bounds.Overlaps(other.PinBounds)) cost += 20;
                        if (j < i && other.Signal.gameObject.activeSelf && bounds.Overlaps(other.SignalBounds)) cost += 5;
                    }
                    if (cost >= best) continue;
                    best = cost;
                    chosen = offset;
                }
                v.SignalBounds = new Rect(origin + chosen*v.ScreenScale - size*.5f, size);
                v.Signal.transform.localPosition = chosen;
            }
        }

        bool OnTime(Front front) => preview.Duration <= front.Deadline;

        void StyleCourse(LineRenderer line, Color tint, float marks = 0)
        {
            line.widthMultiplier = (marks > 0 ? .305f : .204f) * boardRoot.lossyScale.x;
            courseStyle.SetVector("_Dye", tint.linear);
            courseStyle.SetFloat("_Marks", marks);
            line.SetPropertyBlock(courseStyle);
        }

        void RefreshRoute(TowerState source, TowerView view)
        {
            var route = routes[source.Index];
            bool visible = Aiming && route.Sent > 0;
            view.Route.gameObject.SetActive(visible);
            if (!visible) return;
            var target = match.Towers[hoverTower];
            bool friendly = target.Owner == MatchModel.PlayerSide;
            bool risk = route.Arriving == 0 || friendly && route.Duration > fronts[hoverTower].Deadline;
            float length = Vector2.Distance(source.Position, target.Position);
            float start = Mathf.Min(.31f, .73f * source.Radius / length);
            float end = 1 - Mathf.Min(.31f, .73f * target.Radius / length);
            StyleCourse(view.Route, risk ? Coral : friendly ? Mint : Brass, Mathf.Max(1.4f, length*(end-start)/1.67f));
            if (view.RouteTo == hoverTower) return;
            view.RouteTo = hoverTower;
            const int segments = 48;
            view.Route.positionCount = segments+1;
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.Lerp(start, end, i/(float)segments);
                view.Route.SetPosition(i, match.FlightPosition(source.Index, hoverTower, t));
            }
        }

        void ShowGoal()
        {
            if (Practice)
            {
                goalText.gameObject.SetActive(!menuOpen && !Finished);
                goalText.text = instruction ?? "";
                goalFill.gameObject.SetActive(false);
                return;
            }
            var goal = match.Goal;
            goalText.gameObject.SetActive(goal.Site >= 0 && !menuOpen);
            if (!goalText.gameObject.activeSelf) return;
            int remaining = Mathf.Max(0, Mathf.CeilToInt(goal.Seconds - match.Time));
            string text;
            float fill;
            switch (goal.Type)
            {
                case Objective.Hold:
                    text = $"坚守晶塔   ·   还剩 {remaining} 秒";
                    fill = match.Time / goal.Seconds;
                    break;
                case Objective.Control:
                    text = $"控塔 {goal.Seconds} 秒   ·   我 {(int)goal.BlueSeconds}   敌 {(int)goal.RivalSeconds}";
                    fill = goal.BlueSeconds / goal.Seconds;
                    break;
                case Objective.Relief:
                    text = $"前哨增援 {goal.Delivered} / {BattleGoal.Supplies}   ·   剩 {remaining} 秒";
                    fill = (float)goal.Delivered / BattleGoal.Supplies;
                    break;
                default:
                    text = "攻坚   ·   夺下金环标记的主城";
                    fill = 0;
                    break;
            }
            if (goalText.text != text) goalText.text = text;
            Fill(goalFill, -2.68f, -.25f, 5.36f, fill);
        }

        void RefreshCommandHud()
        {
            ShowGoal();
            int ours = 0, rivals = 0;
            foreach (var tower in match.Towers)
            {
                if (tower.Owner == MatchModel.PlayerSide) ours++;
                else if (tower.Owner != 0) rivals++;
            }
            int seconds = (int)match.Time;
            int key = seconds * 1000 + ours * 20 + rivals;
            if (key != scoreKey)
            {
                scoreKey = key;
                scoreText.text = $"{seconds / 60:00}:{seconds % 60:00}";
                blueScore.text = ours.ToString();
                redScore.text = rivals.ToString();
            }
            if (menuOpen)
            {
                var hovered = activeHand?.Hover ?? desktopHover ?? rightHand.Hover ?? leftHand.Hover;
                if (hovered != null && hovered.Kind == InteractiveKind.Mission)
                {
                    int index = hovered.Index;
                    var mode = menuTactical ? BattleGoal.For(index) : Objective.Conquer;
                    Show(BattleGoal.Name(mode), $"{MatchModel.MissionName(index)}  ·  {DifficultyName(menuDifficulty)}  ·  {(OpticalActive ? "捏合开战" : "点选开战")}");
                }
                else Show("航图", OpticalActive ? "捏合选关  ·  左切规则，右选难度，选关开战" : "左切规则  ·  右选难度  ·  再点关卡");
            }
            else if (Finished) Show(match.State == MatchState.Won ? "胜利" : "失守", $"用时 {match.Time:F1} 秒  ·  派兵 {match.Orders} 次");
            else if (paused) Show("暂停", "金格可派兵  ·  每 5 秒恢复一格");
            else if (grabbing) Show("沙盘", "移动双手调整位置、角度和大小");
            else if (GetCardDraggingHand() is HandState cardHand)
            {
                var spec = CardCatalog.Get(cardHand.HeldCardKind);
                if (cardHand.CardTargetTower >= 0)
                    Show("施放", $"松开释放 {spec.Title}  ·  {spec.ShortHint}");
                else if (cardHand.CardGlobalArmed)
                    Show("施放", $"松开全局释放 {spec.Title}  ·  {spec.ShortHint}");
                else
                    Show(spec.Title, spec.Target == CardTargetMode.Global ? "拖进沙盘中央松开释放  ·  拖回取消" : "拖至合法哨塔松开释放  ·  空处松开取消");
            }
            else if (Aiming) ShowRoute();
            else if (clock < noticeUntil) Show("提示", notice, true);
            else if ((activeHand?.Hover ?? desktopHover ?? rightHand.Hover ?? leftHand.Hover) is InteractiveTarget hoveredCard &&
                     hoveredCard.Kind == InteractiveKind.Card && hoveredCard.Index >= 0 && hoveredCard.Index < match.PlayerHand.Count)
            {
                var spec = CardCatalog.Get(match.PlayerHand[hoveredCard.Index]);
                Show(spec.Title, spec.Tooltip);
            }
            else if (Practice && !collecting)
            {
                if (lesson == 1) Show("占领", match.Orders == 0 ? "捏合或按住扳机 · 空处松开可取消" :
                    "攻大于守就换旗 · 新塔需恢复金格");
                else if (lesson == 2)
                {
                    var cfg = SkyrelayBalance.Current;
                    Show("取舍", $"工坊每{cfg.FactoryUnitsPerBonus}人加1攻 · 晶塔产兵x{cfg.BeaconProduction:0.##}");
                }
                else if (match.PlayerHand.Count > 0) Show("手牌", "每张一次 · 拖错目标不会消耗");
                else if (match.IsForcedMarchActive(1))
                    Show("急行", $"行军 x{SkyrelayBalance.Current.ForcedMarchSpeedMultiplier:0.##} · 还剩 {match.ForcedMarchUntil[1] - match.Time:F1} 秒");
                else Show("合攻", "让多队在围攻结束前抵达");
            }
            else if (selected != 0 || collecting)
            {
                int count = 0, units = 0;
                foreach (var tower in match.Towers)
                    if (Selected(tower.Index)) { count++; units += tower.Units / 2; }
                if (collecting) Show("多选", count == 0 ? "依次点蓝塔，再点敌塔或「定目标」" : $"{count} 塔 {units} 人  ·  增援请点「定目标」");
                else if (OpticalActive && count > 1) Show("合围", $"连携 {count} 塔 {units} 人  ·  继续划过蓝塔或拖向目标松开");
                else Show(count > 1 ? "联军" : "派兵", OpticalActive ? $"{count} 塔 {units} 人  ·  划过友塔合围，拖到目标松开" : $"{count} 塔 {units} 人  ·  指向目标预览航线");
            }
            else if (urgentTower >= 0 && urgentTower < match.Towers.Count)
            {
                var t = match.Towers[urgentTower];
                var front = fronts[urgentTower];
                bool crit = urgentTower < towerViews.Count && towerViews[urgentTower].CriticalDanger;
                if (t.Owner != MatchModel.PlayerSide) Show("争夺", $"敌军 {front.EnemyWave} 人正赶往同一据点", true);
                else if (crit) Show("危城", $"危城告急  ·  敌军 {Mathf.Max(front.Incoming, front.Attack)} 人扑向薄弱据点，速援！", true);
                else if (t.SiegeUntil > 0) Show("守城", $"攻 {front.Attack}  /  守 {t.Units}  ·  剩 {front.Deadline:F1} 秒", true);
                else Show("来袭", $"敌军 {front.Incoming} 人  ·  约 {front.FirstArrival:F1} 秒后抵达", true);
            }
            else if (match.State == MatchState.Ready && match.Goal.Site >= 0)
            {
                string tip = match.Goal.Type switch
                {
                    Objective.Hold => "首次派兵开始计时，晶塔失守即败",
                    Objective.Control => "各方分开累计，换旗后进度保留",
                    Objective.Relief => "首令引来 18 人  ·  先增援蓝色前哨",
                    _ => "先占侧翼，再向主城集结"
                };
                Show(BattleGoal.Name(match.Goal.Type), tip);
            }
            else if (hoverTower >= 0 && hoverTower < match.Towers.Count)
            {
                var t = match.Towers[hoverTower];
                var cfg = SkyrelayBalance.Current;
                if (t.Owner == MatchModel.PlayerSide && (t.Dispatches == 0 || t.FrozenUntil > match.Time || t.Kind == TowerKind.Tower))
                    Show("驻军", t.FrozenUntil > match.Time ? $"冰封中  ·  {t.FrozenUntil - match.Time:F1} 秒后解冻" :
                        t.Dispatches == 0 ? $"整备中  ·  {t.Recharge:F1} 秒后可派兵" :
                        t.Units < 2 ? "兵力不足  ·  至少需要 2 人" : $"可派 {t.Units / 2} 人  ·  剩余 {t.Dispatches} 次");
                else if (t.Kind == TowerKind.Beacon) Show("晶塔", $"占领后产兵速度 x{cfg.BeaconProduction:0.##}");
                else if (t.Kind == TowerKind.Guard) Show("盾塔", $"有守军时，每队抵消 {cfg.GuardBlock} 点进攻");
                else if (t.Kind == TowerKind.Factory) Show("工坊", $"每抵达 {cfg.FactoryUnitsPerBonus} 人，进攻多 1 点");
                else Show(t.Port ? "港口" : "哨塔", "先选蓝塔，再点这里发起进攻");
            }
            else if (match.State == MatchState.Ready) Show("出击", OpticalActive ? "捏住蓝塔划过友塔合围，拖到目标松开  ·  双手空捏移缩放" : ours > 1 ? "多选蓝塔  ·  A / X 或 Shift 加选" : "先选蓝塔，再点目标派出一半兵力");
            else if (match.Flights.Exists(f => f.Clash != null && f.Side == MatchModel.PlayerSide)) Show("拦截", "空中遭遇  ·  余兵将继续前进");
            else if (match.Goal.Site >= 0) Show(BattleGoal.Name(match.Goal.Type), match.Goal.Type == Objective.Relief ?
                "援军抵达才计数  ·  击退围攻后获胜" : "金环标记目标  ·  多选可联合派兵");
            else if (!match.Conquest) Show("占领", $"夺下中立盾塔  ·  每队抵消 {SkyrelayBalance.Current.GuardBlock} 点进攻");
            else Show("目标", rivals == 0 ? "守住据点，击退敌方在途部队" : "夺下所有敌塔  ·  可向蓝塔增援");
        }

        void ShowRoute()
        {
            var front = fronts[hoverTower];
            bool friendly = match.Towers[hoverTower].Owner == MatchModel.PlayerSide;
            if (preview.Routes == 0) Show("阻断", "直线受阻  ·  换一个目标中转", true);
            else if (preview.Blocked > 0) Show("分兵", $"{preview.Routes} 队到 {preview.Arriving} 人  ·  {preview.Blocked} 塔受阻留守", true);
            else if (preview.Arriving == 0) Show("清障", $"派出 {preview.Sent} 人  ·  预计全部用于清障", true);
            else if (friendly && !float.IsInfinity(front.Deadline))
            {
                float slack = front.Deadline - preview.Duration;
                if (preview.Timely > 0 && slack < 0)
                    Show("救援", $"{preview.Timely} 人及时  ·  {preview.Arriving - preview.Timely} 人晚到", true);
                else Show("救援", $"约 {preview.Arriving} 人抵达  ·  {(slack >= 0 ? "提前" : "晚到")} {Mathf.Abs(slack):F1} 秒", slack < 0);
            }
            else
            {
                var extra = preview.Sent > preview.Arriving ? $"损 {preview.Sent - preview.Arriving}" :
                    front.Friendly > 0 ? $"在途 {front.Friendly}" : $"{preview.Duration:F1} 秒";
                if (!friendly && preview.Power != preview.Arriving)
                    Show("攻防", $"抵达 {preview.Arriving}  ·  攻 {preview.Power}  对  守 {match.Towers[hoverTower].Units}");
                else if (preview.Routes > 1)
                    Show(friendly ? "合援" : "合围", $"{preview.Routes} 塔共 {preview.Power}  ·  预计 {preview.Duration:F1} 秒");
                else
                    Show(friendly ? "增援" : "进攻", $"发 {preview.Sent}  ·  预计到 {preview.Arriving}  ·  {extra}");
            }
        }

        void Show(string action, string message, bool danger = false)
        {
            var plate = deck[danger ? "alert" : "action"];
            if (actionPlate.sharedMesh != plate) actionPlate.sharedMesh = plate;
            if (actionText.text != action) actionText.text = action;
            if (detailText.text != message) detailText.text = message;
        }
    }
}
