using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    public sealed partial class MatchModel
    {
        // Lives with the match, so a lesson can suspend it without spending the queue.
        internal readonly List<(int sources, int target, CardKind? card)> Plans = new(4);

        internal bool Plan(int sources, int target, CardKind? card)
        {
            if (!Harbor || Plans.Count >= 4) return false;
            if (card.HasValue)
            {
                if (!PlayerHand.Contains(card.Value) || !IsValidCardTarget(card.Value, 1, target)) return false;
            }
            else
            {
                if (PreviewGroup(sources, target, 1).Routes == 0) return false;
                sources = Eligible(sources, 1) & ~(1 << target);
                foreach (var tower in Towers)
                    if (Path(tower.Index,target).blocked) sources &= ~(1 << tower.Index);
            }
            // One reservation per tower and per unique card. Previews use the current board.
            foreach (var order in Plans)
                if ((order.sources & sources) != 0 || card.HasValue && order.card == card) return false;
            Plans.Add((sources,target,card));
            return true;
        }

        internal int ExecutePlans()
        {
            int done = 0;
            foreach (var order in Plans)
            {
                if (order.card.HasValue)
                {
                    // Earlier casts shift the tray. Resolve by identity at the point of use.
                    if (CastCard(1, PlayerHand.IndexOf(order.card.Value), order.target)) done++;
                }
                else if (SendGroup(order.sources, order.target, 1) > 0) done++;
            }
            Plans.Clear();
            return done;
        }
    }

    public sealed partial class SkyrelayGame
    {
        bool Planning => paused && match.Harbor && !Finished;
        bool HoldsOrder(HandState h) => h.Optical && h.HasPose && h.Trigger &&
            (h.CardDragging || IsDraggingTower(h) && match.CanDispatch(h.PressSource,1));
        bool SlowOrder => match.Harbor && !paused && !menuOpen && !grabbing && !Finished &&
            (HoldsOrder(leftHand) || HoldsOrder(rightHand));

        void AdvanceBattle(float dt)
        {
            if (match == null || paused || menuOpen || grabbing || Finished) return;
            match.Tick(SlowOrder ? dt * .25f : dt);
        }

        void CancelGesture()
        {
            ClearSelection();
            CancelHeldCard(leftHand,false);
            CancelHeldCard(rightHand,false);
            CancelHeldCard(mouseHand,false);
        }

        bool CommitCard(HandState hand, int target)
        {
            if (Planning) return match.Plan(0,target,hand.HeldCardKind);
            int slot = match.PlayerHand.IndexOf(hand.HeldCardKind);
            return match.CastCard(1,slot,target);
        }

        void TogglePause()
        {
            CancelGesture();
            paused = !paused;
            if (paused || match.Plans.Count == 0) return;
            int count = match.Plans.Count;
            int done = match.ExecutePlans();
            notice = $"已执行 {done}/{count} 令";
            noticeUntil = clock + 1.8f;
        }

        void ShowHarborGoal()
        {
            goalText.gameObject.SetActive(!menuOpen && !Finished);
            goalFill.gameObject.SetActive(false);
            if (menuOpen || Finished) return;
            string status = Planning ? $"预排 {match.Plans.Count}/4" : SlowOrder ? "慢速 x0.25" : "";
            if (match.WarningTarget >= 0)
                status += $"  敌军集结 {Mathf.Max(0, match.LaunchAt-match.Time):F1}s";
            if (status.Length == 0)
                status = match.State == MatchState.Ready ? "捏住减速  ·  暂停预排" : "红线预警  ·  冰封可阻止出兵";
            goalText.text = status;
        }
    }
}
