using System;
using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    public sealed partial class SkyrelayGame
    {
        sealed class CardView
        {
            public int Slot;
            public GameObject Root;
            public Transform Visual;
            public MeshFilter Face, Seal;
            public BillboardText Title, Hint;
            public CardKind DisplayedKind = (CardKind)(-1);
            public Vector3 RestLocalPos;
            public Vector3 CurrentLocalPos;
            public bool PoseInitialized;
        }

        const int MaxCardViews = 3;
        Transform playerCardsRoot;
        Transform enemyCardsRoot;
        readonly CardView[] playerCardViews = new CardView[MaxCardViews];
        readonly GameObject[] enemyCardBacks = new GameObject[MaxCardViews];
        BillboardText enemyCardsBadge;
        MeshFilter enemyCardsBadgePlate;

        CardView enemyRevealView;
        bool enemyRevealActive;
        CardKind enemyRevealKind;
        Vector3 enemyRevealEndLocal;
        float enemyRevealStart;

        LineRenderer cardTargetRing;
        LineRenderer cardGlobalRing;

        Material cardEnemyBackMat, cardEnemyTrimMat;
        readonly List<Material> cardExtraMats = new List<Material>();

        float towerShakeUntil = -10f;
        float towerShakeStrength;

        Material MakeCardMat(Color color)
        {
            var m = Visuals.Unlit(color);
            cardExtraMats.Add(m);
            return m;
        }

        void CreateCardViews()
        {
            cardEnemyBackMat = MakeCardMat(new Color(0.54f, 0.12f, 0.14f));
            cardEnemyTrimMat = MakeCardMat(new Color(0.94f, 0.72f, 0.26f));

            playerCardsRoot = new GameObject("Player Decree Cards").transform;
            playerCardsRoot.SetParent(hudRoot, false);

            for (int i = 0; i < MaxCardViews; i++)
                playerCardViews[i] = BuildCardView("Player Card " + i, playerCardsRoot, i, true);

            // Enemy Monarch floating crimson-gold card backs + real-time remaining counter.
            enemyCardsRoot = new GameObject("Enemy Monarch Cards").transform;
            enemyCardsRoot.SetParent(hudRoot, false);
            for (int i = 0; i < MaxCardViews; i++)
            {
                var back = new GameObject("Enemy Card Back " + i);
                back.transform.SetParent(enemyCardsRoot, false);
                back.transform.localPosition = new Vector3((i - 1) * 0.56f, 0.08f - Mathf.Abs(i - 1) * 0.04f, i * 0.03f);
                back.transform.localRotation = Quaternion.Euler(0f, 0f, (1 - i) * 7f);

                var trim = Visuals.Primitive(PrimitiveType.Cube, "Trim", back.transform,
                    new Vector3(0f, 0f, 0.03f), new Vector3(0.68f, 0.94f, 0.06f), cardEnemyTrimMat);
                RemoveView(trim.GetComponent<Collider>());
                var body = Visuals.Primitive(PrimitiveType.Cube, "Body", back.transform,
                    Vector3.zero, new Vector3(0.58f, 0.84f, 0.07f), cardEnemyBackMat);
                RemoveView(body.GetComponent<Collider>());
                var crest = Visuals.Primitive(PrimitiveType.Cube, "Crest", back.transform,
                    new Vector3(0f, 0f, -0.045f), new Vector3(0.22f, 0.22f, 0.03f), cardEnemyTrimMat);
                crest.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                RemoveView(crest.GetComponent<Collider>());
                enemyCardBacks[i] = back;
            }
            enemyCardsBadge = deck.Text("Enemy Card Count", enemyCardsRoot, new Vector3(0f, -0.66f, -0.06f),
                "敌牌 3", Ivory, .34f, 1.85f, layer: 8);
            enemyCardsBadgePlate = deck.Art(enemyCardsBadge.transform, "alert", 0f, -.018f, 1.92f, .56f, 6);

            // Dramatic enemy card reveal token (flips face-up for ~1.2s when Enemy Monarch casts).
            enemyRevealView = BuildCardView("Enemy Card Reveal", hudRoot, -1, false);
            enemyRevealView.Root.SetActive(false);

            // Target lock ring & global omen halo (rendered with Skyrelay/Course, zero bare-hand ray!).
            cardTargetRing = Visuals.Line("Card Target Ring", boardRoot, course, 1f, false);
            cardTargetRing.numCapVertices = cardTargetRing.numCornerVertices = 0;
            cardTargetRing.gameObject.SetActive(false);

            cardGlobalRing = Visuals.Line("Card Global Halo", boardRoot, course, 1f, false);
            cardGlobalRing.numCapVertices = cardGlobalRing.numCornerVertices = 0;
            ConfigureRing(cardGlobalRing, 4.6f);
            cardGlobalRing.gameObject.SetActive(false);

            ApplyCardTrayLayout(giantTabletop);
        }

        CardView BuildCardView(string name, Transform parent, int slot, bool interactive)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            if (interactive)
            {
                var box = root.AddComponent<BoxCollider>();
                box.size = new Vector3(1.94f, 1.32f, 0.72f);
                var target = root.AddComponent<InteractiveTarget>();
                target.Kind = InteractiveKind.Card;
                target.Index = slot;
            }

            var visual = new GameObject("Card Visual").transform;
            visual.SetParent(root.transform, false);

            var view = new CardView
            {
                Slot = slot, Root = root, Visual = visual,
                Face = deck.Art(visual,"seal",0,0,1.95f,1.27f,7),
                Seal = deck.Art(visual,"seal0",-.55f,0,.61f,.61f,8)
            };

            view.Title = deck.Text("Card Title", visual, new Vector3(0.28f, 0.18f, -0.095f),
                "征兵", Ivory, .395f, 1.06f, layer: 9);
            view.Title.enabled = false; // Parent visual already faces camera cleanly.
            view.Hint = deck.Text("Card Hint", visual, new Vector3(0.28f, -0.24f, -0.095f),
                "紧急增兵", Honey, .22f, 1.08f, layer: 9);
            view.Hint.enabled = false;

            return view;
        }

        void ApplyCardTrayLayout(bool giant)
        {
            if (playerCardsRoot == null) return;
            enemyCardsRoot.localRotation = giant ? Quaternion.Euler(12, 0, 0) : ReadingAngle;
            if (giant)
            {
                playerCardsRoot.localPosition = new Vector3(0f, -0.76f, -6.75f);
                enemyCardsRoot.localPosition = new Vector3(6.10f, 4.42f, 5.35f);
            }
            else
            {
                playerCardsRoot.localPosition = new Vector3(0f, -1.32f, -6.78f);
                enemyCardsRoot.localPosition = new Vector3(7.10f, 3.20f, 5.80f);
            }
            for (int i = 0; i < MaxCardViews; i++)
                if (playerCardViews[i] != null) playerCardViews[i].PoseInitialized = false;
        }

        void BindCardFace(CardView view, CardKind kind)
        {
            if (view.DisplayedKind == kind) return;
            view.DisplayedKind = kind;
            var spec = CardCatalog.Get(kind);
            view.Seal.sharedMesh = deck["seal"+(int)kind];
            view.Title.text = spec.Title;
            view.Hint.text = spec.ShortHint;
        }

        HandState GetCardDraggingHand()
        {
            if (rightHand != null && rightHand.CardDragging) return rightHand;
            if (leftHand != null && leftHand.CardDragging) return leftHand;
            if (mouseHand != null && mouseHand.CardDragging) return mouseHand;
            return null;
        }

        void UpdateHeldCardState(HandState hand, Vector3 worldAnchor)
        {
            hand.CardTargetTower = -1;
            hand.CardGlobalArmed = false;
            if (!hand.CardDragging || match == null || hand.HeldCardSlot < 0 || hand.HeldCardSlot >= match.PlayerHand.Count)
                return;
            var spec = CardCatalog.Get(hand.HeldCardKind);
            Vector3 boardLocal = boardRoot.InverseTransformPoint(worldAnchor);

            if (spec.Target == CardTargetMode.Global)
            {
                // Accept a visible outlying island as well as the open play area.
                // Keep the tray, buttons and a ray missing the table out of bounds.
                if (!match.IsValidCardTarget(hand.HeldCardKind,1,-1)) return;
                if (!hand.Optical && hand.Hover != null)
                {
                    hand.CardGlobalArmed = hand.Hover.Kind == InteractiveKind.Tower && Visible(hand.Hover.Index);
                    return;
                }
                if (boardLocal.z <= -4.8f || boardLocal.z >= 5f || boardLocal.y <= -1.2f || boardLocal.y >= 3.6f) return;
                hand.CardGlobalArmed = boardLocal.z > -3.75f && Mathf.Abs(boardLocal.x) < 8.2f;
                if (hand.Optical && !hand.CardGlobalArmed && layout.Dense)
                {
                    PickNear(worldAnchor, false, out var hit, out _);
                    hand.CardGlobalArmed = hit != null && hit.Kind == InteractiveKind.Tower;
                }
                return;
            }

            if (hand.Optical)
            {
                PickNear(worldAnchor, true, out InteractiveTarget t, out _, hand.Magnet);
                hand.Magnet = t != null ? t.Index : -1;
                if (t != null && t.Kind == InteractiveKind.Tower && match.IsValidCardTarget(hand.HeldCardKind, MatchModel.PlayerSide, t.Index))
                    hand.CardTargetTower = t.Index;
            }
            else if (hand.Hover != null && hand.Hover.Kind == InteractiveKind.Tower &&
                     match.IsValidCardTarget(hand.HeldCardKind, MatchModel.PlayerSide, hand.Hover.Index))
            {
                hand.CardTargetTower = hand.Hover.Index;
            }
        }

        void RefreshCardViews(float dt)
        {
            if (match == null || playerCardsRoot == null) return;
            bool showTray = !menuOpen && !Finished && match.PlayerHand.Count > 0;
            playerCardsRoot.gameObject.SetActive(showTray);

            // Board micro-shake on Skyfire impact (keep map and flights together, leaving the HUD fixed).
            if (towerRoot != null)
            {
                if (clock < towerShakeUntil)
                {
                    float remain = Mathf.Clamp01((towerShakeUntil - clock) / 0.28f);
                    float mag = towerShakeStrength * remain;
                    towerRoot.localPosition = new Vector3(
                        Mathf.Sin(clock * 78f) * mag,
                        Mathf.Cos(clock * 64f) * mag * 0.55f,
                        Mathf.Sin(clock * 53f) * mag * 0.65f);
                }
                else if (towerRoot.localPosition.sqrMagnitude > 0.000001f)
                {
                    towerRoot.localPosition = Vector3.zero;
                }
            }

            flightRoot.localPosition = towerRoot.localPosition;
            HandState dragHand = GetCardDraggingHand();
            int count = match.PlayerHand.Count;
            float spacing = 2.02f;
            float lerpT = inputTimeOverride >= 0f ? 1f : 1f - Mathf.Exp(-18f * Mathf.Max(0.001f, dt));

            for (int i = 0; i < MaxCardViews; i++)
            {
                var view = playerCardViews[i];
                bool active = showTray && i < count;
                view.Root.SetActive(active);
                if (!active)
                {
                    view.PoseInitialized = false;
                    continue;
                }
                CardKind kind = match.PlayerHand[i];
                BindCardFace(view, kind);

                float x = (i - (count - 1) * 0.5f) * spacing;
                bool hovered = dragHand == null && IsHovering(view.Root);
                bool guided = dragHand == null && guideCard == kind;
                bool held = dragHand != null && dragHand.HeldCardSlot == i;
                view.RestLocalPos = new Vector3(x, hovered && !giantTabletop ? 0.26f : 0f, hovered && !giantTabletop ? 0.24f : 0f);

                Vector3 targetLocal;
                if (held)
                {
                    Vector3 dragWorld = (dragHand.Optical ? dragHand.PinchWorldPosition : dragHand.HitPoint)
                        + boardRoot.rotation * ReadingAngle * new Vector3(-.084f, .038f, -.05f);
                    targetLocal = playerCardsRoot.InverseTransformPoint(dragWorld);
                }
                else
                {
                    targetLocal = view.RestLocalPos;
                }

                if (!view.PoseInitialized)
                {
                    view.CurrentLocalPos = targetLocal;
                    view.PoseInitialized = true;
                }
                else
                {
                    view.CurrentLocalPos = Vector3.Lerp(view.CurrentLocalPos, targetLocal, held && dragHand.Optical ? 1f : lerpT);
                }
                view.Root.transform.localPosition = view.CurrentLocalPos;
                bool reserved = false;
                if (Planning)
                    foreach (var order in match.Plans)
                        reserved |= order.card == kind;
                float scale = reserved ? .8f : held ? .72f : hovered ? 1.07f : guided ? 1.035f + .025f * Mathf.Sin(clock * 5) : 1.0f;
                view.Root.transform.localScale = Vector3.one * scale;
                view.Face.sharedMesh = deck[hovered || held || guided ? "sealLit" : "seal"];
                view.Root.transform.localRotation = held ? ReadingAngle : TrayAngle;
            }

            // Card Target Lock Ring & Global Omen Halo.
            bool showTargetRing = dragHand != null && dragHand.CardTargetTower >= 0 && dragHand.CardTargetTower < match.Towers.Count;
            cardTargetRing.gameObject.SetActive(showTargetRing);
            if (showTargetRing)
            {
                var t = match.Towers[dragHand.CardTargetTower];
                var spec = CardCatalog.Get(dragHand.HeldCardKind);
                ConfigureRing(cardTargetRing, t.Radius + 0.34f);
                cardTargetRing.transform.localPosition = towerRoot.localPosition + towerViews[t.Index].Root.transform.localPosition + Vector3.up * .08f;
                StyleCourse(cardTargetRing, spec.Accent, 0f);
            }

            bool showGlobalHalo = dragHand != null && dragHand.CardGlobalArmed;
            cardGlobalRing.gameObject.SetActive(showGlobalHalo);
            if (showGlobalHalo)
            {
                var spec = CardCatalog.Get(dragHand.HeldCardKind);
                cardGlobalRing.transform.localPosition = new Vector3(0f, 0.25f, 0f);
                StyleCourse(cardGlobalRing, spec.Accent, 6f);
            }

            // Enemy Monarch floating crimson-gold card backs & real-time count badge.
            bool showEnemyCards = !match.HasWarFog && match.EnemyCardsRemaining > 0 && !menuOpen && !Finished && match.Conquest && match.CardsEnabled;
            enemyCardsRoot.gameObject.SetActive(showEnemyCards);
            if (showEnemyCards)
            {
                int rem = match.EnemyCardsRemaining;
                for (int i = 0; i < MaxCardViews; i++)
                {
                    enemyCardBacks[i].SetActive(i < rem);
                }
                string label = $"敌牌 {rem}";
                if (enemyCardsBadge.text != label) enemyCardsBadge.text = label;
                enemyCardsBadgePlate.sharedMesh = deck[rem > 0 ? "alert" : "navy"];
            }

            // Enemy Monarch card flip-reveal showcase animation (~1.2s face-up before arcing to target).
            if (enemyRevealActive)
            {
                float dur = Mathf.Max(0.4f, SkyrelayBalance.Current.EnemyCardRevealSeconds);
                float t = (clock - enemyRevealStart) / dur;
                if (t >= 1f || menuOpen)
                {
                    enemyRevealActive = false;
                    enemyRevealView.Root.SetActive(false);
                }
                else
                {
                    enemyRevealView.Root.SetActive(true);
                    BindCardFace(enemyRevealView, enemyRevealKind);
                    Vector3 startLocal = enemyCardsRoot.localPosition;
                    Vector3 midLocal = new Vector3(0f, 2.75f, 2.55f);
                    Vector3 pos = t < 0.72f
                        ? Vector3.Lerp(startLocal, midLocal, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t / 0.30f)))
                        : Vector3.Lerp(midLocal, enemyRevealEndLocal, Mathf.SmoothStep(0f, 1f, (t - 0.72f) / 0.28f));
                    enemyRevealView.Root.transform.localPosition = pos;
                    float flipAngle = t < 0.28f ? Mathf.Lerp(180f, 0f, t / 0.28f) : 0f;
                    float scale = t < 0.72f ? 1.15f : Mathf.Lerp(1.15f, 0.35f, (t - 0.72f) / 0.28f);
                    enemyRevealView.Root.transform.localScale = Vector3.one * scale;
                    enemyRevealView.Visual.localRotation = ReadingAngle * Quaternion.Euler(0f, flipAngle, 0f);
                }
            }
        }

        bool HasBridgeRoute()
        {
            foreach (var from in match.Towers)
            {
                if (from.Owner != 1) continue;
                foreach (var to in match.Towers)
                    if (Visible(to.Index) && match.Shortcut(from.Index,to.Index)) return true;
            }
            return false;
        }

        string CardReason(HandState hand)
        {
            var k = hand.HeldCardKind;
            if (Planning && match.Plans.Count >= 4) return "队列已满 · 先撤销";
            foreach (var order in match.Plans) if (order.card == k) return "这张牌已预排";
            if (k == CardKind.CloudBridge && !match.IsValidCardTarget(k,1,-1)) return "捷径已经开放";
            return k switch
            {
                CardKind.Rally => "需缺金格或冰封的蓝塔",
                CardKind.ScoutFlare => "拖到未点亮星探的岛",
                CardKind.FrostSeal => "需未冰封的可见敌塔",
                CardKind.Skyfire => "需有兵的可见敌塔或白塔",
                CardKind.IronWall => "需未开铁壁的蓝塔",
                CardKind.Conscript => "需有增兵余量的蓝塔",
                _ => CardCatalog.Get(k).TargetHint+"松开"
            };
        }

        static string Loss(int count) => count > 0 ? $"-{count}" : "无损";

        string CardPreview(CardKind kind, int index)
        {
            var c = SkyrelayBalance.Current;
            var t = index >= 0 ? match.Towers[index] : null;
            return kind switch
            {
                CardKind.ScoutFlare => "松开照亮此岛周边12秒",
                CardKind.CloudBridge when !HasBridgeRoute() => "暂无可用山路 · 拖回留牌",
                CardKind.CloudBridge => "松开开启我方捷径10秒",
                CardKind.Rally => "松开解冻己塔 · 立即补满两格",
                CardKind.Conscript => $"松开增兵 · 预计{t.Units}变{t.Units + match.RecruitGain(t)}人",
                CardKind.Skyfire when match.HasWarFog => $"松开预计守军{Loss(match.FireLoss(t))} · 波及附近敌军",
                CardKind.Skyfire => $"松开预计守军{Loss(match.FireLoss(t))} · 附近敌队{Loss(match.FireSplash(t, 1))}",
                CardKind.FrostSeal => $"松开停产禁派{c.FrostSealDuration:0.##}秒 · 不影响在途兵",
                CardKind.IronWall => $"松开守{c.IronWallDuration:0.##}秒 · 攻城减伤{c.IronWallDamageReduction:0%} 非零至少1攻",
                CardKind.ForcedMarch => $"松开我军行速x{c.ForcedMarchSpeedMultiplier:0.##} · 含在途 共{c.ForcedMarchDuration:0.##}秒",
                _ => $"松开雷击 · 每{c.ThunderstormTickInterval:0.##}秒敌方空中每队-{c.ThunderstormFlightTickDamage}"
            };
        }

        void OnStormDamage(int side, int lost)
        {
            if (match.HasWarFog && side == 1) return;
            stormHit = (side == 1 ? "敌军" : "受击共") + $"-{lost}";
            stormUntil = match.Time + .95f;
        }

        void ShowWeather()
        {
            string text = "";
            if (match.CardsEnabled && !Finished && !menuOpen)
            {
                for (int i = 1; i < match.ForcedMarchUntil.Length; i++)
                {
                    string side = i == 1 ? "我" : "敌";
                    if ((i==1 || !match.HasWarFog) && match.IsForcedMarchActive(i))
                        text += $"{side}急行{Mathf.CeilToInt(match.ForcedMarchUntil[i]-match.Time)}s ";
                    if (match.IsThunderstormActive(i))
                        text += $"{side}雷暴{Mathf.CeilToInt(match.ThunderstormUntil[i]-match.Time)}s ";
                }
                if (stormUntil > match.Time && match.AnyThunderstormActive()) text += stormHit;
            }
            if (!menuOpen && !Finished && Advanced)
            {
                if (match.BridgeUntil[1] > match.Time) text += $"云桥{Mathf.CeilToInt(match.BridgeUntil[1]-match.Time)}s ";
                foreach (var tower in match.Towers)
                    if (match.ScoutUntil(1,tower.Index) > match.Time) text += $"星探{Mathf.CeilToInt(match.ScoutUntil(1,tower.Index)-match.Time)}s ";
                text += SkyStatus();
            }
            weather.gameObject.SetActive(text.Length > 0);
            weather.text = text;
        }

        void OnCardCast(CardCastEvent ev)
        {
            if (ev.Side != 1 && match.HasWarFog && (ev.TargetTower < 0 || !Visible(ev.TargetTower))) return;
            Vector3 worldPos = boardRoot != null ? boardRoot.TransformPoint(layout.Project(ev.BoardPosition)) : transform.position;
            effects?.CardEffect(ev.Card, ev.BoardPosition);
            battleAudio?.PlayCardCast(ev.Card, worldPos);

            if (ev.Card == CardKind.Skyfire)
            {
                towerShakeUntil = clock + 0.28f;
                towerShakeStrength = 0.22f;
                if (ev.TargetTower >= 0) TriggerTowerPulse(ev.TargetTower, 0.50f, 0.20f);
            }
            else if (ev.TargetTower >= 0)
            {
                TriggerTowerPulse(ev.TargetTower, 0.42f, 0.15f);
                if (ev.TargetTower < towerViews.Count) towerViews[ev.TargetTower].BadgePopStart = clock;
            }

            var cfg = SkyrelayBalance.Current;
            string result = ev.Card switch
            {
                CardKind.ScoutFlare => "星探 · 开雾12秒",
                CardKind.CloudBridge => "云桥 · 捷径开放10秒",
                CardKind.Rally => "集结 · 解冻并补满金格",
                CardKind.Skyfire when match.HasWarFog => $"天火 守军{Loss(ev.PrimaryValue)}",
                CardKind.Conscript => $"征兵+{ev.PrimaryValue}人",
                CardKind.Skyfire => $"天火 守军{Loss(ev.PrimaryValue)} 在途{Loss(ev.FlightLoss)}",
                CardKind.FrostSeal => $"冰封{cfg.FrostSealDuration:0.##}秒 · 停产禁派",
                CardKind.ForcedMarch => $"急行x{cfg.ForcedMarchSpeedMultiplier:0.##} · 行军加速{cfg.ForcedMarchDuration:0.##}秒",
                CardKind.IronWall => $"铁壁减伤{ev.PrimaryValue}% · 产速x{cfg.IronWallGrowthMultiplier:0.##} 共{cfg.IronWallDuration:0.##}秒",
                _ => $"雷暴{cfg.ThunderstormDuration:0.##}秒 · 施法方速x{cfg.ThunderstormFriendlySpeedMultiplier:0.##} 其余x{cfg.ThunderstormEnemySpeedMultiplier:0.##}"
            };
            if (ev.Card is CardKind.Conscript or CardKind.Skyfire)
                Receipt(ev.TargetTower, ev.Card == CardKind.Conscript ? $"征兵+{ev.PrimaryValue}" : $"天火{Loss(ev.PrimaryValue)}");
            notice = (ev.Side == MatchModel.PlayerSide ? "我方" : "敌方") + result;
            noticeUntil = clock + 2.4f;
            if (ev.Side == MatchModel.PlayerSide)
            {
                Pulse(activeHand ?? rightHand, 0.36f);
            }
            else
            {
                if (match.HasWarFog) return;
                battleAudio?.PlayEnemyCardReveal(enemyCardsRoot != null ? enemyCardsRoot.position : worldPos);
                enemyRevealActive = true;
                enemyRevealKind = ev.Card;
                enemyRevealStart = clock;
                enemyRevealEndLocal = layout.Project(ev.BoardPosition);
                noticeUntil = clock + 3.0f;
                Pulse(activeHand ?? rightHand, 0.30f);
            }
        }

        void OnLightningStrike(Vector3 boardLocalPos, int casterSide)
        {
            if (!Lit(boardLocalPos)) return;
            effects?.Lightning(boardLocalPos);
            Vector3 worldPos = flightRoot != null ? flightRoot.TransformPoint(layout.Project(boardLocalPos)) : boardRoot.position;
            battleAudio?.PlayImpact(worldPos, false, clock);
        }

        InteractiveTarget FindNearCard(Vector3 worldPoint, float padX, float padY, float padZ, out Vector3 hitPoint, out float bestDist)
        {
            InteractiveTarget best = null;
            hitPoint = worldPoint;
            bestDist = float.PositiveInfinity;
            if (match == null || menuOpen || Finished || playerCardsRoot == null || !playerCardsRoot.gameObject.activeInHierarchy)
                return null;
            for (int i = 0; i < match.PlayerHand.Count && i < MaxCardViews; i++)
            {
                var view = playerCardViews[i];
                if (view == null || !view.Root.activeInHierarchy) continue;
                Vector3 rel = view.Root.transform.InverseTransformPoint(worldPoint);
                if (Mathf.Abs(rel.x) > 0.98f + padX || Mathf.Abs(rel.y) > 0.68f + padY || Mathf.Abs(rel.z) > 0.42f + padZ)
                    continue;
                float dist = rel.magnitude;
                if (dist < bestDist)
                {
                    bestDist = dist;
                    best = view.Root.GetComponent<InteractiveTarget>();
                    hitPoint = view.Root.transform.position;
                }
            }
            return best;
        }

        void CancelHeldCard(HandState hand, bool playSound = true)
        {
            if (hand == null || !hand.CardDragging) return;
            hand.CardDragging = false;
            hand.HeldCardSlot = -1;
            hand.CardTargetTower = -1;
            hand.CardGlobalArmed = false;
            if (playSound) battleAudio?.PlayCardPick(true);
        }

        void ResetCardViewsForMission()
        {
            playerCardsRoot.gameObject.SetActive(false);
            enemyCardsRoot.gameObject.SetActive(false);
            enemyRevealActive = false;
            if (enemyRevealView != null) enemyRevealView.Root.SetActive(false);
            if (cardTargetRing != null) cardTargetRing.gameObject.SetActive(false);
            if (cardGlobalRing != null) cardGlobalRing.gameObject.SetActive(false);
            towerShakeUntil = -10f;
            if (towerRoot != null) towerRoot.localPosition = flightRoot.localPosition = Vector3.zero;
            for (int i = 0; i < MaxCardViews; i++)
                if (playerCardViews[i] != null) playerCardViews[i].PoseInitialized = false;
            CancelHeldCard(leftHand, false);
            CancelHeldCard(rightHand, false);
            CancelHeldCard(mouseHand, false);
        }

        void DisposeCardViews()
        {
            for (int i = 0; i < cardExtraMats.Count; i++) RemoveView(cardExtraMats[i]);
            cardExtraMats.Clear();
        }
    }
}
