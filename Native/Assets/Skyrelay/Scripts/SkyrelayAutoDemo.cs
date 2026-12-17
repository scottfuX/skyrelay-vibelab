using System;
using System.IO;
using UnityEngine;

namespace Skyrelay
{
    // Test-only auto-player for automated tutorial, showcase, and unattended real-device verification.
    // Disabled by default on normal launches; never writes PlayerPrefs or user save data.
    public sealed partial class SkyrelayGame
    {
        static readonly int[] DemoPlaylist = { 0, 2, 12, 22 };
        static readonly float[] DemoStageMaxSeconds = { 10.5f, 11.5f, 9.5f, 9.5f };

        bool autoDemoEnabled;
        bool demoCaptureFrames;
        bool demoCaptureDone;
        int demoStage;
        int demoPhase;
        float demoStageClock;
        float demoOrderCooldown;
        float demoPostFinishWait;
        float demoSimTime;
        int demoCapturedCount;
        string demoCaptureDir;
        Camera demoCaptureCam;
        RenderTexture demoCaptureRt;
        Texture2D demoCaptureTex;
        const int DemoCaptureFps = 24;
        const int DemoCaptureTargetFrames = 864; // 36.0 seconds at 24fps

        void CheckAutoDemoLaunch()
        {
            if (ShouldStartAutoDemo(out bool captureFrames))
                EnableAutoDemo(true, captureFrames);
        }

        static bool ShouldStartAutoDemo(out bool captureFrames)
        {
            captureFrames = Environment.GetEnvironmentVariable("SKYRELAY_CAPTURE_FRAMES") == "1";
            if (Environment.GetEnvironmentVariable("SKYRELAY_AUTO_DEMO") == "1") return true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var intent = activity?.Call<AndroidJavaObject>("getIntent");
                if (intent != null && intent.Call<bool>("getBooleanExtra", "skyrelay_demo", false))
                {
                    captureFrames = intent.Call<bool>("getBooleanExtra", "skyrelay_capture_frames", false);
                    return true;
                }
            }
            catch (Exception)
            {
                // Ignore intent inspection errors on unsupported environments.
            }
#endif
            return false;
        }

        internal void EnableAutoDemo(bool startAtFirstStage = true, bool captureFrames = false)
        {
            autoDemoEnabled = true;
            demoCaptureFrames = captureFrames;
            demoCaptureDone = false;
            demoStage = 0;
            demoPhase = 0;
            demoStageClock = 0f;
            demoOrderCooldown = 0.7f;
            demoPostFinishWait = 0f;
            demoSimTime = 50f;
            demoCapturedCount = 0;
            difficulty = Difficulty.Captain;
            tactical = true;
            if (demoCaptureFrames) PrepareDemoFrameCapture();
            if (startAtFirstStage) StartDemoStage(0);
        }

        void PrepareDemoFrameCapture()
        {
            demoCaptureDir = Path.Combine(Application.persistentDataPath, "demo_capture");
            if (Directory.Exists(demoCaptureDir))
            {
                try { Directory.Delete(demoCaptureDir, true); } catch (Exception) { }
            }
            Directory.CreateDirectory(demoCaptureDir);
            if (demoCaptureRt == null)
            {
                demoCaptureRt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                demoCaptureRt.Create();
            }
            if (demoCaptureTex == null)
                demoCaptureTex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            if (demoCaptureCam == null)
            {
                var go = new GameObject("Demo SingleEye Capture Camera");
                demoCaptureCam = go.AddComponent<Camera>();
                demoCaptureCam.clearFlags = CameraClearFlags.SolidColor;
                demoCaptureCam.backgroundColor = eye != null ? eye.backgroundColor : new Color(0.025f, 0.07f, 0.13f);
                demoCaptureCam.nearClipPlane = 0.025f;
                demoCaptureCam.farClipPlane = 85f;
                demoCaptureCam.fieldOfView = 57f;
                demoCaptureCam.stereoTargetEye = StereoTargetEyeMask.None;
                demoCaptureCam.depth = -10f;
                demoCaptureCam.targetTexture = demoCaptureRt;
                demoCaptureCam.enabled = true;
            }
            StartCoroutine(DemoCaptureEndOfFrameLoop());
        }

        System.Collections.IEnumerator DemoCaptureEndOfFrameLoop()
        {
            var wait = new WaitForEndOfFrame();
            while (autoDemoEnabled && demoCaptureFrames && !demoCaptureDone)
            {
                yield return wait;
                if (demoCaptureRt == null || demoCaptureTex == null || demoCaptureCam == null) yield break;
                if (demoCapturedCount >= DemoCaptureTargetFrames)
                {
                    demoCaptureDone = true;
                    demoCaptureCam.enabled = false;
                    try { File.WriteAllText(Path.Combine(demoCaptureDir, "done.flag"), demoCapturedCount.ToString()); } catch (Exception) { }
                    Debug.Log($"Skyrelay demo single-eye capture finished: {demoCapturedCount} frames");
                    yield break;
                }
                RenderTexture prev = RenderTexture.active;
                RenderTexture.active = demoCaptureRt;
                demoCaptureTex.ReadPixels(new Rect(0f, 0f, demoCaptureRt.width, demoCaptureRt.height), 0, 0);
                demoCaptureTex.Apply();
                RenderTexture.active = prev;
                string path = Path.Combine(demoCaptureDir, $"frame_{demoCapturedCount:D4}.jpg");
                File.WriteAllBytes(path, demoCaptureTex.EncodeToJPG(90));
                demoCapturedCount++;
            }
        }

        void LateUpdate()
        {
            if (!autoDemoEnabled || !demoCaptureFrames || demoCaptureDone || demoCaptureCam == null) return;
            voyage?.Draw(demoCaptureCam, clock);
            if (medallionRoot != null && medallionRoot.activeSelf)
                medallionRoot.transform.rotation = demoCaptureCam.transform.rotation;
            foreach (var label in UnityEngine.Object.FindObjectsByType<BillboardText>(FindObjectsSortMode.None))
            {
                if (label.enabled) label.transform.rotation = demoCaptureCam.transform.rotation;
            }
        }

        Camera DemoCamera => (autoDemoEnabled && demoCaptureFrames && demoCaptureCam != null) ? demoCaptureCam : eye;

        void AlignDemoTabletopToCamera()
        {
            if (!autoDemoEnabled || boardRoot == null) return;
            giantTabletop = true;
            xrBoardCentered = true;
            if (demoCaptureFrames && demoCaptureCam != null)
            {
                Vector3 giantHead = new Vector3(0f, 1.56f, 0f);
                PlaceGiantTabletop(giantHead, 0f);
                demoCaptureCam.transform.position = giantHead + new Vector3(0f, 0.17f, -0.09f);
                demoCaptureCam.transform.rotation = Quaternion.LookRotation((boardRoot.position + Vector3.down * 0.035f) - demoCaptureCam.transform.position, Vector3.up);
                return;
            }
            if (eye == null) return;
            Transform cam = eye.transform;
            // Anchor diorama directly in front of live headset camera forward/up so single-eye renders
            // are centered and unclipped even when the headset rests flat on a desk.
            boardRoot.position = cam.position + cam.forward * 0.66f + cam.up * 0.015f;
            boardRoot.rotation = cam.rotation * Quaternion.Euler(-52.2f, 0f, 0f);
            boardRoot.localScale = Vector3.one * GiantBoardScale;
            if (hudRoot != null) ApplyHudLayout(true);
        }

        void StartDemoStage(int stageIndex)
        {
            demoStage = stageIndex % DemoPlaylist.Length;
            demoPhase = 0;
            demoStageClock = 0f;
            demoPostFinishWait = 0f;
            demoOrderCooldown = 0.5f;
            LoadMission(DemoPlaylist[demoStage]);
            AlignDemoTabletopToCamera();

            // Seed rich deterministic card hands per showcase act (real MatchModel rules & balance).
            if (demoStage == 0)
            {
                match.TestSetHands(
                    new[] { CardKind.Skyfire, CardKind.IronWall, CardKind.Conscript },
                    new[] { CardKind.Thunderstorm, CardKind.FrostSeal, CardKind.ForcedMarch },
                    99f);
            }
            else if (demoStage == 1)
            {
                match.Towers[0].Units = 24;
                match.Towers[1].Units = 22;
                match.Towers[3].Units = 16;
                match.TestSetHands(
                    new[] { CardKind.ForcedMarch, CardKind.Skyfire, CardKind.Conscript },
                    new[] { CardKind.IronWall, CardKind.FrostSeal, CardKind.Skyfire },
                    99f);
            }
            else if (demoStage == 2)
            {
                match.TestSetHands(
                    new[] { CardKind.FrostSeal, CardKind.Conscript, CardKind.IronWall },
                    new[] { CardKind.Skyfire, CardKind.ForcedMarch, CardKind.Thunderstorm },
                    99f);
            }
            else
            {
                match.TestSetHands(
                    new[] { CardKind.Thunderstorm, CardKind.Skyfire, CardKind.ForcedMarch },
                    new[] { CardKind.IronWall, CardKind.Conscript, CardKind.FrostSeal },
                    99f);
            }
            notice = "自动对局演示  ·  进度已隔离";
            noticeUntil = clock + 2.0f;
        }

        Vector3 DemoTowerAnchor(int idx)
        {
            if (idx < 0 || idx >= towerViews.Count) return boardRoot.position;
            return towerViews[idx].Root.transform.position + boardRoot.up * (1.10f * boardRoot.lossyScale.x);
        }

        void DemoPoseHand(Vector3 worldPos, float pinchStrength, float dt)
        {
            demoSimTime += Mathf.Max(0.016f, dt);
            Camera cam = DemoCamera;
            Quaternion rot = demoCaptureFrames
                ? Quaternion.Euler(26f, -38f, -12f)
                : (cam != null ? cam.transform.rotation * Quaternion.Euler(22f, -20f, -8f) : Quaternion.Euler(22f, -20f, -8f));
            TestSetOpticalHandDirect(true, true, worldPos, rot, pinchStrength, demoSimTime);
        }

        internal void StepAutoDemo(float dt)
        {
            if (!autoDemoEnabled || match == null || paused || menuOpen || grabbing) return;
            AlignDemoTabletopToCamera();
            demoStageClock += dt;

            // Scripted high-action showcase using real rules, real cards, and animated 3D giant bare hand.
            if (demoStage == 0) StepDemoActWindport(dt);
            else if (demoStage == 1) StepDemoActTwinRally(dt);
            else if (demoStage == 2) StepDemoActSunburst(dt);
            else StepDemoActSummit(dt);

            if (Finished)
            {
                demoPostFinishWait += dt;
                if (demoPostFinishWait >= 2.2f) AdvanceDemoStage();
                return;
            }
            if (demoStageClock >= DemoStageMaxSeconds[demoStage])
            {
                AdvanceDemoStage();
                return;
            }
            demoOrderCooldown -= dt;
            if (demoOrderCooldown <= 0f)
            {
                if (IssueDemoOrder()) demoOrderCooldown = 1.65f;
                else demoOrderCooldown = 0.65f;
            }
        }

        void StepDemoActWindport(float dt)
        {
            Transform ct = DemoCamera.transform;
            Vector3 rest = ct.position + ct.forward * 0.42f + ct.right * 0.16f - ct.up * 0.10f;
            if (demoPhase == 0 && demoStageClock >= 0.8f)
            {
                demoPhase = 1;
                match.Send(0, 3, 1); // Blue Citadel attacks Crystal Beacon
                match.Send(6, 3, 2); // Red Citadel contests Beacon -> mid-air/beacon clash!
                match.Send(0, 5, 1); // Blue dispatches to Windport Harbor
                battleAudio?.PlayDispatch(2, DemoTowerAnchor(3));
            }
            else if (demoPhase == 1 && demoStageClock >= 3.2f)
            {
                demoPhase = 2;
                // Pose 3D giant hand grabbing Skyfire card (slot 0) and dragging toward Red Citadel (6)!
                Vector3 c0 = playerCardViews[0].Root.transform.position;
                DemoPoseHand(c0, 0f, 0.30f);
                DemoPoseHand(c0, 0.96f, 0.06f);
                DemoPoseHand(c0, 0.96f, 0.06f);
            }
            else if (demoPhase == 2)
            {
                float u = Mathf.Clamp01((demoStageClock - 3.2f) / 1.8f);
                Vector3 c0 = playerCardViews[0].Root.transform.position;
                Vector3 target = DemoTowerAnchor(6);
                DemoPoseHand(Vector3.Lerp(c0, target, Mathf.SmoothStep(0f, 1f, u)), 0.95f, dt);
                if (demoStageClock >= 5.2f)
                {
                    demoPhase = 3;
                    DemoPoseHand(target, 0.04f, 0.06f);
                    DemoPoseHand(target, 0.04f, 0.06f); // Releases Skyfire on Red Citadel!
                }
            }
            else if (demoPhase == 3 && demoStageClock >= 6.4f)
            {
                demoPhase = 4;
                if (match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, 0); // IronWall on Blue Citadel!
                if (match.EnemyHand.Count > 0) match.CastCard(2, 0, -1); // Enemy Monarch flips & casts Thunderstorm!
                DemoPoseHand(rest, 0.05f, dt);
            }
            else if (demoPhase >= 4)
            {
                DemoPoseHand(rest, 0.05f, dt);
            }
            else
            {
                DemoPoseHand(Vector3.Lerp(rest, DemoTowerAnchor(0), 0.35f), 0.05f, dt);
            }
        }

        void StepDemoActTwinRally(float dt)
        {
            Vector3 t0 = DemoTowerAnchor(0);
            Vector3 t1 = DemoTowerAnchor(1);
            Vector3 t3 = DemoTowerAnchor(3);
            Transform ct = DemoCamera.transform;
            Vector3 rest = ct.position + ct.forward * 0.42f + ct.right * 0.16f - ct.up * 0.10f;
            if (demoPhase == 0 && demoStageClock >= 0.6f)
            {
                demoPhase = 1;
                DemoPoseHand(t0, 0.04f, 0.30f);
                DemoPoseHand(t0, 0.96f, 0.06f);
                DemoPoseHand(t0, 0.96f, 0.06f); // Selects Blue 0
            }
            else if (demoPhase == 1)
            {
                float u = Mathf.Clamp01((demoStageClock - 0.6f) / 1.2f);
                DemoPoseHand(Vector3.Lerp(t0, t1, u), 0.96f, dt); // One-stroke sweeps Blue 1!
                if (demoStageClock >= 1.85f) demoPhase = 2;
            }
            else if (demoPhase == 2)
            {
                float u = Mathf.Clamp01((demoStageClock - 1.85f) / 1.6f);
                DemoPoseHand(Vector3.Lerp(t1, t3, u), 0.95f, dt); // Dual golden rally arcs onto Red 3!
                if (demoStageClock >= 3.65f)
                {
                    demoPhase = 3;
                    DemoPoseHand(t3, 0.04f, 0.06f);
                    DemoPoseHand(t3, 0.04f, 0.06f); // Simultaneous multi-tower dispatch!
                }
            }
            else if (demoPhase == 3 && demoStageClock >= 4.5f)
            {
                demoPhase = 4;
                if (match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, -1); // ForcedMarch golden trails!
                if (match.EnemyHand.Count > 0) match.CastCard(2, 0, 3); // Enemy Monarch casts IronWall!
                DemoPoseHand(rest, 0.05f, dt);
            }
            else if (demoPhase == 4 && demoStageClock >= 6.8f)
            {
                demoPhase = 5;
                // Ensure clean conquest climax so the 3D Victory Medallion appears in frame!
                match.Towers[2].Owner = 1;
                match.Towers[2].Units = 20;
                match.Towers[3].Units = 3;
                match.SendGroup((1 << 0) | (1 << 1) | (1 << 2), 3, 1);
            }
            else if (Finished && medallionRoot != null)
            {
                Vector3 medApproach = medallionRoot.transform.position + ct.right * 0.13f - ct.forward * 0.05f - ct.up * 0.04f;
                DemoPoseHand(medApproach, 0.06f, dt);
            }
            else
            {
                DemoPoseHand(rest, 0.05f, dt);
            }
        }

        void StepDemoActSunburst(float dt)
        {
            Transform ct = DemoCamera.transform;
            Vector3 rest = ct.position + ct.forward * 0.42f + ct.right * 0.16f - ct.up * 0.10f;
            if (demoPhase == 0 && demoStageClock >= 1.2f)
            {
                demoPhase = 1;
                int enemyIdx = match.Towers.FindIndex(t => t.Owner > MatchModel.PlayerSide);
                if (enemyIdx >= 0 && match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, enemyIdx); // FrostSeal!
            }
            else if (demoPhase == 1 && demoStageClock >= 4.0f)
            {
                demoPhase = 2;
                int ownIdx = match.Towers.FindIndex(t => t.Owner == MatchModel.PlayerSide);
                if (ownIdx >= 0 && match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, ownIdx); // Conscript!
            }
            DemoPoseHand(rest, 0.05f, dt);
        }

        void StepDemoActSummit(float dt)
        {
            Transform ct = DemoCamera.transform;
            Vector3 rest = ct.position + ct.forward * 0.42f + ct.right * 0.16f - ct.up * 0.10f;
            if (demoPhase == 0 && demoStageClock >= 1.4f)
            {
                demoPhase = 1;
                if (match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, -1); // Thunderstorm over Aurora!
            }
            else if (demoPhase == 1 && demoStageClock >= 4.2f)
            {
                demoPhase = 2;
                int enemyIdx = match.Towers.FindIndex(t => t.Owner > MatchModel.PlayerSide);
                if (enemyIdx >= 0 && match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, enemyIdx); // Skyfire climax!
            }
            DemoPoseHand(rest, 0.05f, dt);
        }

        void AdvanceDemoStage()
        {
            TestClearTimeOverride();
            StartDemoStage((demoStage + 1) % DemoPlaylist.Length);
        }

        void DisposeDemoCapture()
        {
            if (demoCaptureCam != null)
            {
                demoCaptureCam.enabled = false;
                demoCaptureCam.targetTexture = null;
            }
            if (demoCaptureRt != null)
            {
                demoCaptureRt.Release();
                RemoveView(demoCaptureRt);
                demoCaptureRt = null;
            }
            if (demoCaptureTex != null)
            {
                RemoveView(demoCaptureTex);
                demoCaptureTex = null;
            }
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
                    if (source.Units < 6) continue;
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
