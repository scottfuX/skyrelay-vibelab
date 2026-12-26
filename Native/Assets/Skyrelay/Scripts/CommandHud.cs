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
        BillboardText weather;
        float stormUntil;
        string stormHit;
        MeshFilter actionPlate;
        Front[] fronts;
        DispatchPreview preview;
        int scoreKey, urgentTower = -1;
        float nextAlert, noticeUntil;
        string notice;
        bool Finished => match.State == MatchState.Won || match.State == MatchState.Lost;
        bool MultiRallyReinforce => OpticalActive && !collecting && CountBits(selected) >= 2 &&
            hoverTower >= 0 && hoverTower != (IsDraggingTower(rightHand) ? rightHand : leftHand).PressSource && Selected(hoverTower) && match.Towers[hoverTower].Owner == MatchModel.PlayerSide &&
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
            weather = deck.Text("March timers", scoreText.transform, new Vector3(-.8f, .84f, 0), "", Honey, .34f, 7.1f);
            deck.Art(weather.transform, "objective", 0, -.025f, 7.65f, .68f);
            goalText = deck.Text("Objective", hudRoot, new Vector3(-.39f, 3.43f, 5.85f), "", Honey, .337f, 5.57f);
            deck.Art(goalText.transform, "objective", 0, -.025f, 6.16f, .708f);
            goalFill = deck.Art(goalText.transform, "progress", 0, 0, 1, .056f, 3).transform;

            detailText = deck.Text("Order", hudRoot, new Vector3(0, -.59f, -5.56f), "", Ivory, .32f, 5.56f, .62f);
            deck.Art(detailText.transform, "orderStrip", 0, -.017f, 8.25f, .856f);
            actionText = deck.Text("Action", detailText.transform, new Vector3(-3.17f, 0, 0), "", Ivory, .345f, 1.12f);
            actionPlate = deck.Art(actionText.transform, "action", 0, -.018f, 1.45f, .56f, 3);
        }

        void CreateBadge(TowerView view, float height)
        {
            view.Units = deck.Text("Units", view.Root.transform, Vector3.up * height, "", Color.white, .482f, .82f);
            var anchor = view.Units.transform;
            anchor.localRotation = ReadingAngle;
            view.Plate = deck.Art(anchor, "pin0", 0, -.065f, 1.06f, .9f);
            for (int i = 0; i < view.Charges.Length; i++)
                view.Charges[i] = deck.Art(anchor, "charge", 0, 0, .31f, .072f, 3);

            view.Signal = deck.Text("Signal", anchor, Vector3.up*.655f, "", Ivory, .302f, 1.65f, layer: 8);
            view.SignalPlate = deck.Art(view.Signal.transform, "alert", 0, -.018f, 1.98f, .574f, 6);
            view.Countdown = deck.Art(view.Signal.transform, "charge", 0, 0, 1, .055f, 7);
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
            view.Warned = threat || contested || match.WarningTarget == tower.Index;
            bool focus = Aiming && tower.Index == hoverTower;
            bool blocked = Aiming && preview.Routes > 0 && Selected(tower.Index) && routes[tower.Index].Sent == 0 && tower.Index != hoverTower;
            bool objective = tower.Index == match.Goal.Site;
            view.Role = tower.Kind switch
            {
                TowerKind.Factory => "加攻", TowerKind.Guard => "抵挡",
                TowerKind.Beacon => "快产", _ => "产兵"
            };
            bool frozen = !Finished && tower.FrozenUntil > match.Time;
            bool ironWall = !Finished && tower.IronWallUntil > match.Time;
            string marker = PracticeSignal(tower);
            string prize = Prize(tower.Index);
            string site = Landmark(tower.Index);
            bool expanded = tower.Index == relay || Practice || Selected(tower.Index) && !gathering || tower.Index == hoverTower;
            view.Signal.gameObject.SetActive(!Finished && (expanded || siege || frozen || threat || contested || ironWall ||
                match.Time < view.ReceiptUntil || objective || blocked || view.Warned || prize.Length > 0 && prize != "已取" || site.Length > 0 && site != "物资"));
            if (!view.Signal.gameObject.activeSelf)
            {
                view.SignalBounds = default;
                return;
            }
            bool receipt = match.Time < view.ReceiptUntil;
            bool growing = tower.Owner > 0 && !frozen && tower.Units < tower.MaxUnits;
            if (!siege && !growing) view.Countdown.gameObject.SetActive(false);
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
                else
                    Signal(view, $"{preview.Duration:F1}s", ours ? "action" : "navy");
            }
            else if (match.WarningTarget == tower.Index && !siege && !frozen && !ironWall)
                Signal(view, $"集火 {Mathf.CeilToInt(match.LaunchAt-match.Time)}s", "alert");
            else if (siege && (ironWall || frozen))
            {
                string effect = (ironWall ? $"壁{Mathf.CeilToInt(tower.IronWallUntil-match.Time)}s" : "")
                    + (frozen ? $"冻{Mathf.CeilToInt(tower.FrozenUntil-match.Time)}s" : "");
                Signal(view, $"攻{front.Attack} {effect}", ours ? "alert" : "navy");
            }
            else if (frozen)
                Signal(view, $"冰封{Mathf.CeilToInt(tower.FrozenUntil - match.Time)}s", "navy");
            else if (contested)
                Signal(view, $"来袭 {front.EnemyWave}", "alert");
            else if (siege)
                Signal(view, $"{(critical ? "危城" : "攻")} {front.Attack}  {front.Deadline:F1}s", ours ? "alert" : "navy");
            else if (receipt && !critical)
                Signal(view, view.Receipt, "action");
            else if (blocked && !threat)
                Signal(view, "留守", "alert");
            else if (critical)
                Signal(view, $"危城 {front.Incoming}", "alert");
            else if (threat)
                Signal(view, $"来袭 {front.Incoming}", "alert");
            else if (ironWall)
                Signal(view, $"铁壁{Mathf.CeilToInt(tower.IronWallUntil - match.Time)}s", "action");
            else if (tower.Index == relay) Signal(view,"中转","action");
            else if (marker != null) Signal(view, marker, tower.Index == guideTarget ? "action" : "navy");
            else if (ours && tower.InspireUntil > match.Time)
                Signal(view, "鼓舞", "action");
            else if (prize.Length > 0 && (expanded || prize != "已取"))
                Signal(view,(prize == "已取" ? "" : "得") + prize, prize == "已取" ? "navy" : "objectivePin");
            else if (site.Length > 0)
                Signal(view,site,"action");
            else if (objective)
                Signal(view, BattleGoal.Name(match.Goal.Type), "objectivePin");
            else
                Signal(view, "", "navy");
            var line = deck[siege ? "charge" : "progress"];
            if (view.Countdown.sharedMesh != line) view.Countdown.sharedMesh = line;
            if (!siege && growing)
            {
                float span = view.SignalPlate.transform.localScale.x - .42f;
                Fill(view.Countdown.transform, -span/2, -.20f, span, tower.Growth);
            }
            if (siege)
            {
                float duration = tower.Owner == 0 ? MatchModel.NeutralSeconds : match.CaptureSeconds;
                Fill(view.Countdown.transform, -.73f, -.195f, 1.46f, front.Deadline / duration);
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
            if (label.Length == 0) label = view.Role;
            else if (Practice && !(view.Role == "抵挡" && label.Contains("盾挡") || view.Role == "加攻" && label.Contains("工坊+")))
                label = view.Role + " " + label;
            if (view.SignalPlate.sharedMesh != deck[background]) view.SignalPlate.sharedMesh = deck[background];
            if (view.Signal.text == label) return;
            float w = label.Length == 2 ? 1.14f : label.Length == 3 || layout.Dense && label[0] == 'x' ? 1.39f : label.Length <= 6 ? 1.98f : 2.42f;
            view.Signal.MaxWidth = w - .27f;
            view.Signal.text = label;
            view.SignalPlate.transform.localScale = new Vector3(w, .574f, 1);
        }

        // Compare label extents from the authored viewing point, in board units.
        // Only the callout moves, never the clickable garrison or the tower's collider.
        void PlaceSignals()
        {
            Vector3 viewpoint = giantTabletop
                ? new Vector3(0, GiantDropMeters, -GiantForwardMeters) / GiantBoardScale
                : new Vector3(0, .60f, -1.15f) / InitialBoardScale;
            var projection = Quaternion.Inverse(giantTabletop ? ReadingAngle : Quaternion.Euler(22, 0, 0));
            Rect FixedPanel(Transform panel, float width, float height)
            {
                Vector3 q = projection * (panel.localPosition - viewpoint);
                Vector2 size = new Vector2(width, height) / q.z;
                return new Rect((Vector2)q / q.z - size * .5f, size);
            }
            var goalBox = FixedPanel(goalText.transform, 6.4f, .98f);
            var enemyBox = FixedPanel(enemyCardsRoot, 2.5f, 2.45f);
            for (int i = 0; i < towerViews.Count; i++)
            {
                var v = towerViews[i];
                var site = v.Root.transform.localPosition;
                var p = projection * (site + v.Units.transform.localPosition - viewpoint);
                if (layout.Dense)
                {
                    var k = projection * (site + Vector3.up*.72f - viewpoint);
                    var halfKeep = Vector2.one * (.43f/k.z);
                    v.KeepBounds = new Rect((Vector2)k/k.z-halfKeep,halfKeep*2);
                }
                float depth = Mathf.Max(.01f, p.z);
                v.ScreenScale = 1f/depth;
                v.PinBounds = new Rect((Vector2)p/depth - new Vector2(.63f,.51f)*v.ScreenScale,
                    new Vector2(1.26f,.95f)*v.ScreenScale);
            }
            for (int i = 0; i < towerViews.Count; i++)
            {
                var v = towerViews[i];
                if (!v.Signal.gameObject.activeSelf) continue;
                bool anchor = match.SiteAt(i) == 3;
                float half = v.SignalPlate.transform.localScale.x*.5f + .035f;
                var size = new Vector2(half*2, .61f)*v.ScreenScale;
                var origin = v.PinBounds.center + Vector2.up*(.035f*v.ScreenScale);
                float best = float.PositiveInfinity;
                Vector2 chosen = default;
                for (int attempt = 0; attempt < 12; attempt++)
                {
                    var offset = attempt switch
                    {
                        1 => new Vector2(-.36f, .655f),
                        2 => new Vector2(.36f, .655f),
                        3 => new Vector2(-half-.58f, 0),
                        4 => new Vector2(half+.58f, 0),
                        5 => new Vector2(-.72f, .655f),
                        6 => new Vector2(.72f, .655f),
                        7 => new Vector2(-half-.58f, -.42f),
                        8 => new Vector2(half+.58f, -.42f),
                        9 => new Vector2(0, -.82f),
                        10 => new Vector2(-.55f, -.82f),
                        11 => new Vector2(.55f, -.82f),
                        _ => new Vector2(0, .655f)
                    };
                    var bounds = new Rect(origin + offset*v.ScreenScale - size*.5f, size);
                    // A small preference for the current side avoids flicker during gameplay.
                    float cost = attempt == 0 ? 0 : attempt < 3 ? 1 : attempt < 7 ? 2 : attempt < 9 ? 3 : 4;
                    if (layout.Dense && attempt >= 9) cost += 9;
                    if (v.SignalBounds.width > 0 && (Vector2)v.Signal.transform.localPosition == offset) cost -= 1.1f;
                    if (bounds.Overlaps(goalBox) && (Practice || Advanced)) cost += 8;
                    if (bounds.Overlaps(enemyBox) && match.CardsEnabled) cost += 8;
                    if (cost >= best) continue;
                    for (int j = 0; j < towerViews.Count; j++)
                    {
                        if (cost >= best) break;
                        var other = towerViews[j];
                        if (i == j) continue;
                        if (bounds.Overlaps(other.PinBounds)) cost += 20;
                        else if (layout.Dense)
                        {
                            // Reserve binocular parallax around the pin, especially between rows.
                            var safe = other.PinBounds;
                            var pad = .16f * other.ScreenScale + 2.6f * Mathf.Abs(v.ScreenScale-other.ScreenScale);
                            safe.min -= Vector2.one * pad;
                            safe.max += Vector2.one * pad;
                            if (bounds.Overlaps(safe)) cost += 9;
                            // Keep a label off the landmark behind its island.
                            if (anchor ? bounds.Contains(other.KeepBounds.center) : bounds.Overlaps(other.KeepBounds)) cost += anchor ? 3 : 5;
                        }
                        if (j < i && other.Signal.gameObject.activeSelf)
                        {
                            var label = other.SignalBounds;
                            if (layout.Dense)
                            {
                                var pad = .09f * other.ScreenScale + 2.3f * Mathf.Abs(v.ScreenScale-other.ScreenScale);
                                label.min -= Vector2.one * pad;
                                label.max += Vector2.one * pad;
                            }
                            if (bounds.Overlaps(label)) cost += layout.Dense ? 6 : 5;
                        }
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
            bool warning = !Finished && match.WarningTarget >= 0 && (match.WarningSources & (1 << source.Index)) != 0 &&
                source.Owner == 2 && source.FrozenUntil <= match.Time;
            int planned = -1;
            if (Planning)
                foreach (var item in match.Plans)
                    if ((item.sources & (1 << source.Index)) != 0) planned = item.target;
            if (planned >= 0 && (!Visible(planned) || !match.RouteOpen(1,source.Index,planned))) planned = -1;
            bool visible = warning && Visible(match.WarningTarget) || planned >= 0 || Aiming && route.Sent > 0;
            view.Route.gameObject.SetActive(visible);
            if (!visible) return;
            int destination = warning ? match.WarningTarget : planned >= 0 ? planned : hoverTower;
            var target = match.Towers[destination];
            bool friendly = target.Owner == MatchModel.PlayerSide;
            bool risk = warning || planned < 0 && (route.Arriving == 0 || friendly && route.Duration > fronts[destination].Deadline);
            float length = Vector2.Distance(source.Position, target.Position);
            float start = Mathf.Min(.31f, .73f * source.Radius / length);
            float end = 1 - Mathf.Min(.31f, .73f * target.Radius / length);
            StyleCourse(view.Route, risk ? Coral : friendly ? Mint : Brass, Mathf.Max(1.4f, length*(end-start)/1.67f));
            if (view.RouteTo == destination) return;
            view.RouteTo = destination;
            const int segments = 48;
            view.Route.positionCount = segments+1;
            for (int i = 0; i <= segments; i++)
            {
                float t = Mathf.Lerp(start, end, i/(float)segments);
                view.Route.SetPosition(i, layout.Project(match.FlightPosition(source.Index, destination, t)));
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
            if (match.Harbor) { ShowHarborGoal(); return; }
            var goal = match.Goal;
            if (Advanced && goal.Site < 0 && !menuOpen && !Finished)
            {
                goalText.gameObject.SetActive(true);
                goalFill.gameObject.SetActive(false);
                goalText.text = mission == IslandChapter ? IslandLesson() :
                    match.HasWarFog ? "夺星灯拓视野 · 消灭敌军" : "夺带牌岛得牌 · 每岛仅一次";
                return;
            }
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
                    text = $"控塔 {goal.Seconds} 秒 · 我 {(int)goal.BlueSeconds}  敌 " +
                        (Visible(goal.Site) ? ((int)goal.RivalSeconds).ToString() : "?");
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
            ShowWeather();
            bool showHeader = menuOpen || match.State != MatchState.Won;
            titleText.gameObject.SetActive(showHeader);
            scoreText.gameObject.SetActive(showHeader);
            if (!showHeader) goalText.gameObject.SetActive(false);
            int ours = 0, rivals = 0;
            foreach (var tower in match.Towers)
            {
                if (tower.Owner == MatchModel.PlayerSide) ours++;
                else if (Visible(tower.Index) && tower.Owner != 0) rivals++;
            }
            int seconds = (int)match.Time;
            int key = Planning && !menuOpen ? -10 - match.Plans.Count : SlowOrder ? -20 : seconds;
            key = key * 1000 + ours * 20 + rivals;
            if (key != scoreKey)
            {
                scoreKey = key;
                scoreText.text = Planning && !menuOpen ? $"预排{match.Plans.Count}/4" :
                    SlowOrder ? "慢速" : $"{seconds / 60:00}:{seconds % 60:00}";
                blueScore.text = ours.ToString();
                redScore.text = match.HasWarFog ? "?" : rivals.ToString();
            }
            if (menuOpen)
            {
                var hovered = activeHand?.Hover ?? desktopHover ?? rightHand.Hover ?? leftHand.Hover;
                if (page == ChartPage.Offer) Show("第8关", "正式局空手 · 夺带牌岛获得手牌");
                else if (page == ChartPage.Lessons) Show("教程", CanReplayCards ? "基础两课 · 手牌两课 · 随时返回原局" : "基础两课 · 随时返回原局");
                else if (page == ChartPage.Skins) Show("换手", "切换双手外观 · 自动保存");
                else if (hovered != null && hovered.Kind == InteractiveKind.Mission)
                {
                    int index = hovered.Index;
                    var mode = menuTactical ? BattleGoal.For(index) : Objective.Conquer;
                    Show(BattleGoal.Name(mode), $"{MatchModel.MissionName(index)}  ·  {DifficultyName(menuDifficulty)}  ·  {(OpticalActive ? "捏合开战" : "点选开战")}");
                }
                else if (!islandsPage) Show("航图","点新群岛直达第23至28关");
                else Show("航图", OpticalActive ? "捏合选关  ·  左切规则，右选难度，选关开战" : "左切规则  ·  右选难度  ·  再点关卡");
            }
            else if (Finished) Show(match.State == MatchState.Won ? "胜利" : "失守", $"用时 {match.Time:F1} 秒  ·  派兵 {match.Orders} 次");
            else if (paused && !Planning) Show("暂停", "右下重开或下一关 · 继续返回");
            else if (grabbing) Show("沙盘", "移动双手调整位置、角度和大小");
            else if (GetCardDraggingHand() is HandState cardHand)
            {
                var spec = CardCatalog.Get(cardHand.HeldCardKind);
                if (cardHand.CardTargetTower >= 0 || cardHand.CardGlobalArmed)
                    Show(spec.Title, CardPreview(spec.Kind, cardHand.CardTargetTower));
                else Show(spec.Title,CardReason(cardHand));
            }
            else if (Aiming) ShowRoute();
            else if (gathering) Show("合兵",hoverTower < 0 ? "指向目标预览 · 空处取消 · 留守至少4人" : relay >= 0 ? "够不着 · 可先到青环岛中转" : "无安全航线或蓝塔不足8人");
            else if (clock < noticeUntil) Show("提示", notice);
            else if ((activeHand?.Hover ?? desktopHover ?? rightHand.Hover ?? leftHand.Hover) is InteractiveTarget hoveredCard &&
                     hoveredCard.Kind == InteractiveKind.Card && hoveredCard.Index >= 0 && hoveredCard.Index < match.PlayerHand.Count)
            {
                var spec = CardCatalog.Get(match.PlayerHand[hoveredCard.Index]);
                Show(spec.Title, spec.Kind == CardKind.CloudBridge && !HasBridgeRoute() ? "暂无可用山路 · 先占山口并探雾" : spec.Tooltip);
            }
            else if (hoverTower >= 0 && hoverTower < match.Towers.Count && !collecting)
                InspectTower(match.Towers[hoverTower]);
            else if (selected != 0 && !collecting && CountBits(selected) == 1)
            {
                foreach (var t in match.Towers)
                    if (Selected(t.Index)) InspectTower(t);
            }
            else if (Practice && !collecting && selected == 0)
            {
                if (lesson == 1)
                    Show("哨塔", match.Orders == 0 ? "蓝塔派一半 · 开战后青条满补1人" :
                        $"起点已产{towerViews[0].Produced}人 · 每{MatchModel.DispatchSeconds:0.#}秒回一金格");
                else if (lesson == 2)
                {
                    var cfg = match.Rules;
                    if (match.Towers[1].Owner == 0) Show("工坊", $"每队攻城 · 抵达每满{Mathf.Max(1,cfg.FactoryUnitsPerBonus)}人加1攻");
                    else if (match.Towers[2].Owner == 0) Show("晶塔", $"占领后同条件产速x{cfg.BeaconProduction:0.##} · 青条满补1人");
                    else if (towerViews[2].Produced < 6)
                        Show("晶塔", $"同条件产速x{cfg.BeaconProduction:0.##} · 已补{towerViews[2].Produced}人");
                    else Show("盾塔", $"有兵每队最多挡{cfg.GuardBlock}攻 · 晶塔已补{towerViews[2].Produced}人");
                }
                else if (guideCard.HasValue)
                {
                    var card = CardCatalog.Get(guideCard.Value);
                    Show(card.Title, card.Tooltip);
                }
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
            else if (Planning) Show("预排", "每塔每牌一次 · 继续执行 · 右侧撤销");
            else if (urgentTower >= 0 && urgentTower < match.Towers.Count)
            {
                var t = match.Towers[urgentTower];
                var front = fronts[urgentTower];
                bool crit = urgentTower < towerViews.Count && towerViews[urgentTower].CriticalDanger;
                if (t.Owner != MatchModel.PlayerSide) Show("争夺", $"敌军 {front.EnemyWave} 人正赶往同一据点", true);
                else if (crit) Show("危城", $"危城告急 · 在途{front.Incoming}人 围攻{front.Attack} 速援！", true);
                else if (t.SiegeUntil > 0) Show("守城", $"攻 {front.Attack}  /  守 {t.Units}  ·  剩 {front.Deadline:F1} 秒", true);
                else Show("来袭", $"敌军 {front.Incoming} 人  ·  约 {front.FirstArrival:F1} 秒后抵达", true);
            }
            else if (nearControl) Show("近控","在近侧前后移动 · 看亮环捏合选塔");
            else if (mission == 8 && match.State == MatchState.Ready) Show("坚守","先攻标牌岛 · 取牌后拖到目标");
            else if (MoonAssault && match.State == MatchState.Ready)
                Show("攻坚","先夺铁壁岛 · 占星灯工坊攻主城");
            else if (MoonAssault && match.PlayerHand.Contains(CardKind.IronWall))
                Show("铁壁","拖至友塔防守 · 占云渡开山路");
            else if (mission >= IslandChapter) Show("战术",match.PlayerHand.Count > 0 ? "拖牌查看落点 · 拖回取消" : "合兵留防 · 暂停排令");
            else if (match.State == MatchState.Ready && match.Goal.Site >= 0)
            {
                string tip = match.Goal.Type switch
                {
                    Objective.Hold => "派兵或出牌开始计时，晶塔失守即败",
                    Objective.Control => "各方分开累计，换旗后进度保留",
                    Objective.Relief => "首令引来 18 人  ·  先增援蓝色前哨",
                    _ => "先占侧翼，再向主城集结"
                };
                Show(BattleGoal.Name(match.Goal.Type), tip);
            }
            else if (match.State == MatchState.Ready) Show("出击", OpticalActive ? "捏住蓝塔划过友塔合围，拖到目标松开  ·  双手空捏移缩放" : ours > 1 ? "多选蓝塔  ·  A / X 或 Shift 加选" : "先选蓝塔，再点目标派出一半兵力");
            else if (match.Flights.Exists(f => f.Clash != null && f.Side == MatchModel.PlayerSide)) Show("拦截", "空中遭遇  ·  余兵将继续前进");
            else if (match.Goal.Site >= 0) Show(BattleGoal.Name(match.Goal.Type), match.Goal.Type == Objective.Relief ?
                "援军抵达才计数  ·  击退围攻后获胜" : "金环标记目标  ·  多选可联合派兵");
            else if (!match.Conquest) Show("占领", $"有守军的盾塔 · 每队最多抵消 {match.Rules.GuardBlock} 点进攻");
            else Show("目标", !match.HasWarFog && rivals == 0 ? "守住据点，击退敌方在途部队" : "夺下所有敌塔  ·  可向蓝塔增援");
        }

        void ShowRoute()
        {
            var front = fronts[hoverTower];
            bool friendly = match.Towers[hoverTower].Owner == MatchModel.PlayerSide;
            if (preview.Routes == 0) Show("阻断", BlockReason(hoverTower), true);
            else if (gathering)
            {
                // Keep the comparison below the hand even if the fingertip hides the target pin.
                int defenders = match.Towers[hoverTower].Units;
                string effect = friendly ? $"援{preview.Arriving}" : $"攻{preview.Power}";
                string timing = preview.Duration > front.Deadline ? "晚到" : "预计";
                Show(friendly ? "合援" : "合攻",
                    $"{preview.Routes}塔派{preview.Sent}人 · {preview.Duration:F1}s · {timing}{effect} 守{defenders}");
            }
            else if (mission >= IslandChapter && CountBits(selected) == 1)
            {
                foreach (var t in match.Towers)
                    if (Selected(t.Index)) Show("预计",$"{match.RouteHint(1,t.Index,hoverTower)} · {preview.Arriving}人 {preview.Duration:F1}s到");
            }
            else if (preview.Arriving == 0) Show("清障", $"派出 {preview.Sent} 人  ·  预计全部用于清障", true);
            else if (friendly && !float.IsInfinity(front.Deadline))
            {
                float slack = front.Deadline - preview.Duration;
                string cost = $"派{preview.Sent}" + (preview.Sent == preview.Arriving ? "" : $" 损{preview.Sent-preview.Arriving}");
                if (preview.Timely > 0 && slack < 0)
                    Show("救援", $"{cost} · 预计{preview.Timely}人及时 {preview.Arriving-preview.Timely}人晚到", true);
                else Show("救援", $"{cost} 约{preview.Arriving}人到 · {(slack >= 0 ? "提前" : "晚到")} {Mathf.Abs(slack):F1} 秒", slack < 0);
            }
            else
            {
                string blocked = preview.Blocked > 0 ? $" 留守{preview.Blocked}塔" : "";
                string journey = $"派{preview.Sent}" + (preview.Sent > preview.Arriving ? $" 路损{preview.Sent-preview.Arriving}" : "");
                foreach (var t in match.Towers)
                    if (routes[t.Index].Sent > 0 && match.HasWarFog)
                        foreach (var hazard in match.Path(t.Index,hoverTower).hits)
                            if (!match.ObstacleVisibleTo(1,hazard.index))
                            {
                                Show("预计",$"{journey} · 雾中障碍按满耐久估算");
                                return;
                            }
                if (friendly) Show("预计", $"{journey} · 增援+{preview.Arriving}人{blocked}");
                else
                {
                    var hit = preview.Attack;
                    bool factory = false;
                    foreach (var t in match.Towers)
                        if (routes[t.Index].Sent > 0 && t.Kind == TowerKind.Factory) factory = true;
                    string mods = Modifiers(hit, factory, match.Towers[hoverTower].Kind == TowerKind.Guard);
                    string opposition = preview.Duration > front.Deadline ? " 赶不上本轮" :
                        $" 对守{match.Towers[hoverTower].Units}";
                    Show("预计", $"{journey}{mods} 攻{hit.Power}{opposition}{blocked}");
                }
            }
        }

        static string Modifiers(AttackResult hit, bool factory = false, bool guard = false) =>
            (hit.Bonus > 0 || factory ? $" 工坊+{hit.Bonus}" : "") +
            (hit.Block > 0 || guard ? $" 盾挡{hit.Block}" : "") +
            (hit.Wall > 0 ? $" 铁壁挡{hit.Wall}" : "");

        void InspectTower(TowerState t)
        {
            var c = match.Rules;
            bool ours = t.Owner == MatchModel.PlayerSide;
            string who = ours ? "我方" : t.Owner == 0 ? "中立" : "敌方";
            string name = t.Kind switch
            {
                TowerKind.Guard => "盾塔", TowerKind.Factory => "工坊", TowerKind.Beacon => "晶塔",
                _ => t.Port ? "港口" : towerViews[t.Index].Keep.name == "Mill" ? "风车" : "哨塔"
            };
            string state = t.Owner == 0 ? "占领才产兵" : t.Units >= t.MaxUnits ? "已满员" :
                $"产{match.Production(t):0.##}人/秒";
            string rule = t.Kind switch
            {
                TowerKind.Guard => $"有兵每队最多挡{c.GuardBlock}攻",
                TowerKind.Factory => $"本塔攻城每队抵达满{Mathf.Max(1,c.FactoryUnitsPerBonus)}人+1攻",
                TowerKind.Beacon => $"同条件产速x{c.BeaconProduction:0.##}",
                _ => state
            };
            string side = ours ? t.Dispatches == 0 ? $"金格还需{t.Recharge:F1}秒" :
                t.Units < 2 ? "满2人可派" : $"可派{t.Units/2}人" :
                t.Kind == TowerKind.Tower ? $"产兵上限{t.MaxUnits}" : state;
            if (!ours && t.Kind == TowerKind.Factory) side = "增援不加";
            if (t.FrozenUntil > match.Time) side = $"冰封禁派停产{Mathf.CeilToInt(t.FrozenUntil-match.Time)}秒";
            if (t.IronWallUntil > match.Time) side += $" 铁壁{Mathf.CeilToInt(t.IronWallUntil-match.Time)}秒";
            if (ours && t.InspireUntil > match.Time && t.SiegeUntil <= 0 && t.FrozenUntil <= match.Time && t.Units < t.MaxUnits)
                side += $" 鼓舞x{MatchModel.InspireMultiplier:0.##}";
            if (ours && t.Kind == TowerKind.Beacon) rule += " " + state;
            string prize = Prize(t.Index);
            string site = Landmark(t.Index);
            if (prize.Length > 0 && prize != "已取") prize = "首占得" + prize;
            if (MoonAssault && t.Kind == TowerKind.Factory && match.SiteAt(t.Index) == 1)
                Show("星灯", ours ? $"工坊加攻 · 可直攻主城 · {side}" : "工坊加攻 · 占领后可直攻主城");
            else if (site.Length > 0)
                Show(site, $"{name} {LandmarkTip(t.Index)} {prize} · {side}");
            else Show(name, $"{who} {rule} · {side}");
        }

        void Receipt(int index, string text)
        {
            if (!Visible(index)) return;
            var view = towerViews[index];
            view.Receipt = text;
            view.ReceiptUntil = match.Time + 2.1f;
        }

        void OnProduced(int site, int count)
        {
            if (!Visible(site)) return;
            var view = towerViews[site];
            view.Produced += count;
            if (Practice && view.Produced == count && match.Time >= view.ReceiptUntil && match.Towers[site].Owner == 1)
                Receipt(site, $"补+{count}");
        }

        void OnReinforced(int site, int units) => Receipt(site, $"援+{units}");

        void OnSiege(int site, AttackResult hit)
        {
            if (!Visible(site)) return;
            var view = towerViews[site];
            var t = match.Towers[site];
            if (view.Owner != t.Owner) view.Produced = 0;
            string mods = Modifiers(hit);
            if (mods.Length > 0)
                Receipt(site, mods.TrimStart());
            else if (t.Owner == 1 && t.Kind == TowerKind.Beacon)
                Receipt(site, $"x{match.Rules.BeaconProduction:0.##}");
            else Receipt(site, $"战后{t.Units}");
            if (Practice && lesson <= 2)
            {
                if (t.Kind == TowerKind.Beacon && t.Owner == 1)
                {
                    var multiplier = match.Rules.BeaconProduction;
                    float speed = match.Production(t);
                    notice = speed > 0 ? $"同条件每秒 · 普通{speed/multiplier:0.##} 晶塔{speed:0.##}人" : "晶塔已满员";
                }
                else notice = $"实到{hit.Units}{mods} 攻{hit.Power} · 战后{t.Units}人";
                noticeUntil = clock + 2.3f;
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
