using System;
using UnityEngine;

namespace Skyrelay
{
    // Test-only auto-player for automated tutorial and representative match verification.
    // Disabled by default on normal launches; never writes PlayerPrefs or persistent saves.
    public sealed partial class SkyrelayGame
    {
        static readonly int[] DemoPlaylist = { 1, 0, 11 };
        static readonly float[] DemoStageMaxSeconds = { 8.5f, 16.5f, 13.0f };

        bool autoDemoEnabled;
        int demoStage;
        float demoStageClock;
        float demoOrderCooldown;
        float demoPostFinishWait;

        void CheckAutoDemoLaunch()
        {
            if (ShouldStartAutoDemo()) EnableAutoDemo(true);
        }

        static bool ShouldStartAutoDemo()
        {
            if (Environment.GetEnvironmentVariable("SKYRELAY_AUTO_DEMO") == "1") return true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity?.Call<AndroidJavaObject>("getIntent");
                if (intent != null && intent.Call<bool>("getBooleanExtra", "skyrelay_demo", false))
                    return true;
            }
            catch (Exception)
            {
                // Ignore intent inspection errors on unsupported environments.
            }
#endif
            return false;
        }

        internal void EnableAutoDemo(bool startAtFirstStage = true)
        {
            autoDemoEnabled = true;
            demoStage = 0;
            demoStageClock = 0f;
            demoOrderCooldown = 0.7f;
            demoPostFinishWait = 0f;
            difficulty = Difficulty.Captain;
            tactical = true;
            if (startAtFirstStage) LoadMission(DemoPlaylist[0]);
        }

        internal void StepAutoDemo(float dt)
        {
            if (!autoDemoEnabled || match == null || paused || menuOpen || grabbing) return;
            demoStageClock += dt;
            if (Finished)
            {
                demoPostFinishWait += dt;
                if (demoPostFinishWait >= 1.6f) AdvanceDemoStage();
                return;
            }
            if (demoStageClock >= DemoStageMaxSeconds[demoStage])
            {
                AdvanceDemoStage();
                return;
            }
            demoOrderCooldown -= dt;
            if (demoOrderCooldown > 0f) return;
            if (IssueDemoOrder()) demoOrderCooldown = demoStage == 0 ? 1.4f : 1.05f;
            else demoOrderCooldown = 0.45f;
        }

        void AdvanceDemoStage()
        {
            demoStage = (demoStage + 1) % DemoPlaylist.Length;
            demoStageClock = 0f;
            demoPostFinishWait = 0f;
            demoOrderCooldown = 0.65f;
            LoadMission(DemoPlaylist[demoStage]);
        }

        bool IssueDemoOrder()
        {
            // Prefer coordinated multi-tower strike or timely friendly relief using real match rules.
            int bestTarget = -1;
            int bestMask = 0;
            float bestScore = float.NegativeInfinity;

            for (int targetIndex = 0; targetIndex < match.Towers.Count; targetIndex++)
            {
                TowerState target = match.Towers[targetIndex];
                bool friendly = target.Owner == MatchModel.PlayerSide;
                Front front = fronts != null && targetIndex < fronts.Length ? fronts[targetIndex] : default;
                if (friendly && front.Incoming == 0 && target.SiegeUntil <= 0f) continue;

                int mask = 0;
                int sources = 0;
                for (int fromIndex = 0; fromIndex < match.Towers.Count; fromIndex++)
                {
                    if (fromIndex == targetIndex) continue;
                    TowerState source = match.Towers[fromIndex];
                    if (!match.CanDispatch(fromIndex, MatchModel.PlayerSide)) continue;
                    if (match.Path(fromIndex, targetIndex).blocked) continue;
                    if (source.Units < (demoStage == 0 ? 4 : 6)) continue;
                    mask |= 1 << fromIndex;
                    sources++;
                    if (sources >= 2) break;
                }
                if (mask == 0) continue;

                var plan = match.PreviewGroup(mask, targetIndex, MatchModel.PlayerSide, front.Deadline);
                if (plan.Routes == 0 || plan.Arriving <= 0) continue;

                float score;
                if (friendly)
                {
                    score = 120f + front.Incoming * 4f - plan.Duration * 5f;
                }
                else
                {
                    float powerMargin = plan.Power - target.Units;
                    float kindBonus = target.Kind == TowerKind.Beacon ? 18f :
                        target.Kind == TowerKind.Factory ? 14f :
                        target.Kind == TowerKind.Guard ? 8f : 0f;
                    float goalBonus = targetIndex == match.Goal.Site ? 22f : 0f;
                    score = powerMargin * 3.5f + kindBonus + goalBonus + (target.Owner == 0 ? 12f : 6f) - plan.Duration * 2.2f;
                }
                if (score > bestScore)
                {
                    bestScore = score;
                    bestTarget = targetIndex;
                    bestMask = mask;
                }
            }

            if (bestTarget < 0 || bestMask == 0) return false;
            int sent = match.SendGroup(bestMask, bestTarget, MatchModel.PlayerSide);
            if (sent > 0)
            {
                Vector3 pos = bestTarget >= 0 && bestTarget < towerViews.Count ? towerViews[bestTarget].Root.transform.position : boardRoot.position;
                battleAudio?.PlayDispatch(sent, pos);
            }
            return sent > 0;
        }
    }
}
