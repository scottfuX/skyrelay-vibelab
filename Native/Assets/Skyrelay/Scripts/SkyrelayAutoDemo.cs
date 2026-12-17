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
        bool demoBoardAnchored;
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
                demoCaptureCam.fieldOfView = 52f;
                demoCaptureCam.stereoTargetEye = StereoTargetEyeMask.None;
                demoCaptureCam.depth = -10f;
                demoCaptureCam.targetTexture = demoCaptureRt;
                demoCaptureCam.enabled = true;
            }
            BillboardText.OverrideCamera = demoCaptureCam;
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
                    BillboardText.OverrideCamera = null;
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
            if (!demoBoardAnchored)
            {
                Vector3 headPos = (eye != null && eye.transform.position.sqrMagnitude > 0.0004f)
                    ? eye.transform.position
                    : new Vector3(0f, 1.56f, 0f);
                float headYaw = eye != null ? eye.transform.eulerAngles.y : 0f;
                PlaceGiantTabletop(headPos, headYaw);
                demoBoardAnchored = true;
            }
            if (demoCaptureFrames && demoCaptureCam != null)
            {
                // Anchor single-eye capture camera directly in front-above the live horizontal tabletop
                // so BOTH the worn headset user AND the captured 36s video view the board straight-on at ~34.7°!
                Vector3 camPos = boardRoot.position + boardRoot.rotation * new Vector3(0f, 0.48f, -0.70f);
                Vector3 lookTarget = boardRoot.position + boardRoot.rotation * new Vector3(0f, 0.01f, -0.02f);
                demoCaptureCam.transform.position = camPos;
                demoCaptureCam.transform.rotation = Quaternion.LookRotation(lookTarget - camPos, Vector3.up);
            }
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
            Quaternion boardYaw = boardRoot != null ? boardRoot.rotation : Quaternion.identity;
            Quaternion rot = boardYaw * Quaternion.Euler(34f, -24f, -10f);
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

        Vector3 DemoBoardPos(float bx, float by, float bz) =>
            boardRoot != null ? boardRoot.TransformPoint(new Vector3(bx, by, bz)) : Vector3.zero;

        void StepDemoActWindport(float dt)
        {
            Vector3 t0 = DemoTowerAnchor(0);
            Vector3 t3 = DemoTowerAnchor(3);
            Vector3 t6 = DemoTowerAnchor(6);
            Vector3 c0 = playerCardViews[0].Root.transform.position;
            Vector3 rest = DemoBoardPos(4.5f, 2.6f, -3.6f);

            if (demoPhase == 0)
            {
                // Phase 0 (0.0 .. 1.0s): Reach smoothly over Blue Citadel & pinch to drag to Crystal Beacon!
                float u = Mathf.Clamp01(demoStageClock / 0.85f);
                DemoPoseHand(Vector3.Lerp(rest, t0, Mathf.SmoothStep(0f, 1f, u)), 0.04f, dt);
                if (demoStageClock >= 0.90f)
                {
                    demoPhase = 1;
                    DemoPoseHand(t0, 0.96f, 0.06f);
                    DemoPoseHand(t0, 0.96f, 0.06f);
                }
            }
            else if (demoPhase == 1)
            {
                // Phase 1 (0.9 .. 2.3s): Smoothly drag golden arc from Blue Citadel to Crystal Beacon & release!
                float u = Mathf.Clamp01((demoStageClock - 0.90f) / 1.25f);
                DemoPoseHand(Vector3.Lerp(t0, t3, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.03f), 0.96f, dt);
                if (demoStageClock >= 2.25f)
                {
                    demoPhase = 2;
                    DemoPoseHand(t3, 0.04f, 0.06f);
                    DemoPoseHand(t3, 0.04f, 0.06f); // Dispatches Blue -> Beacon!
                    match.Send(6, 3, 2); // Red contests Beacon -> clash!
                    match.Send(0, 5, 1);
                }
            }
            else if (demoPhase == 2)
            {
                // Phase 2 (2.25 .. 3.4s): Glide down to front-edge Skyfire card!
                float u = Mathf.Clamp01((demoStageClock - 2.25f) / 1.05f);
                DemoPoseHand(Vector3.Lerp(t3, c0, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 3.35f)
                {
                    demoPhase = 3;
                    DemoPoseHand(c0, 0.96f, 0.06f);
                    DemoPoseHand(c0, 0.96f, 0.06f); // Grabs Skyfire card!
                }
            }
            else if (demoPhase == 3)
            {
                // Phase 3 (3.35 .. 5.2s): Lift & carry Skyfire card across the horizontal tabletop onto Red Citadel!
                float u = Mathf.Clamp01((demoStageClock - 3.35f) / 1.75f);
                DemoPoseHand(Vector3.Lerp(c0, t6, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.05f), 0.96f, dt);
                if (demoStageClock >= 5.20f)
                {
                    demoPhase = 4;
                    DemoPoseHand(t6, 0.04f, 0.06f);
                    DemoPoseHand(t6, 0.04f, 0.06f); // Drops Skyfire meteor on Red Citadel!
                }
            }
            else if (demoPhase == 4)
            {
                // Phase 4 (5.2 .. 6.6s): Glide smoothly to IronWall card & drop onto Blue Citadel!
                float u = Mathf.Clamp01((demoStageClock - 5.20f) / 1.25f);
                DemoPoseHand(Vector3.Lerp(t6, t0, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * 0.03f, 0.05f, dt);
                if (demoStageClock >= 6.50f)
                {
                    demoPhase = 5;
                    if (match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, 0); // IronWall!
                    if (match.EnemyHand.Count > 0) match.CastCard(2, 0, -1); // Enemy Thunderstorm flip-reveal!
                }
            }
            else
            {
                // Gentle living patrol hover across the horizontal diorama
                float sway = demoStageClock - 6.50f;
                Vector3 patrol = Vector3.Lerp(t0, rest, Mathf.Clamp01(sway / 1.6f)) + boardRoot.rotation * new Vector3(Mathf.Sin(sway * 1.4f) * 0.04f, Mathf.Cos(sway * 1.8f) * 0.015f, 0f);
                DemoPoseHand(patrol, 0.05f, dt);
            }
        }

        void StepDemoActTwinRally(float dt)
        {
            Vector3 t0 = DemoTowerAnchor(0);
            Vector3 t1 = DemoTowerAnchor(1);
            Vector3 t3 = DemoTowerAnchor(3);
            Vector3 rest = DemoBoardPos(4.2f, 2.5f, -3.4f);
            if (demoPhase == 0)
            {
                float u = Mathf.Clamp01(demoStageClock / 0.55f);
                DemoPoseHand(Vector3.Lerp(rest, t0, Mathf.SmoothStep(0f, 1f, u)), 0.04f, dt);
                if (demoStageClock >= 0.60f)
                {
                    demoPhase = 1;
                    DemoPoseHand(t0, 0.96f, 0.06f);
                    DemoPoseHand(t0, 0.96f, 0.06f); // Selects Blue 0
                }
            }
            else if (demoPhase == 1)
            {
                float u = Mathf.Clamp01((demoStageClock - 0.60f) / 1.15f);
                DemoPoseHand(Vector3.Lerp(t0, t1, Mathf.SmoothStep(0f, 1f, u)), 0.96f, dt); // One-stroke sweeps Blue 1!
                if (demoStageClock >= 1.80f) demoPhase = 2;
            }
            else if (demoPhase == 2)
            {
                float u = Mathf.Clamp01((demoStageClock - 1.80f) / 1.65f);
                DemoPoseHand(Vector3.Lerp(t1, t3, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.03f), 0.95f, dt); // Dual golden rally arcs onto Red 3!
                if (demoStageClock >= 3.55f)
                {
                    demoPhase = 3;
                    DemoPoseHand(t3, 0.04f, 0.06f);
                    DemoPoseHand(t3, 0.04f, 0.06f); // Simultaneous multi-tower dispatch!
                }
            }
            else if (demoPhase == 3)
            {
                Vector3 center = DemoBoardPos(0f, 1.4f, 0f);
                float u = Mathf.Clamp01((demoStageClock - 3.55f) / 1.0f);
                DemoPoseHand(Vector3.Lerp(t3, center, Mathf.SmoothStep(0f, 1f, u)), 0.06f, dt);
                if (demoStageClock >= 4.60f)
                {
                    demoPhase = 4;
                    if (match.PlayerHand.Count > 0) match.CastCard(MatchModel.PlayerSide, 0, -1); // ForcedMarch golden trails!
                    if (match.EnemyHand.Count > 0) match.CastCard(2, 0, 3); // Enemy Monarch casts IronWall!
                }
            }
            else if (demoPhase == 4)
            {
                Vector3 center = DemoBoardPos(0f, 1.4f, 0f);
                float u = Mathf.Clamp01((demoStageClock - 4.60f) / 2.0f);
                DemoPoseHand(Vector3.Lerp(center, rest, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 6.8f)
                {
                    demoPhase = 5;
                    match.Towers[2].Owner = 1;
                    match.Towers[2].Units = 20;
                    match.Towers[3].Units = 3;
                    match.SendGroup((1 << 0) | (1 << 1) | (1 << 2), 3, 1);
                }
            }
            else if (Finished && medallionRoot != null)
            {
                Vector3 medApproach = medallionRoot.transform.position + boardRoot.rotation * new Vector3(0.11f, -0.02f, -0.07f);
                DemoPoseHand(medApproach, 0.06f, dt);
            }
            else
            {
                DemoPoseHand(rest, 0.05f, dt);
            }
        }

        void StepDemoActSunburst(float dt)
        {
            int enemyIdx = match.Towers.FindIndex(t => t.Owner > MatchModel.PlayerSide);
            int ownIdx = match.Towers.FindIndex(t => t.Owner == MatchModel.PlayerSide);
            Vector3 c0 = playerCardViews[0].Root.transform.position;
            Vector3 enemyPos = enemyIdx >= 0 ? DemoTowerAnchor(enemyIdx) : DemoBoardPos(2f, 1.4f, 0f);
            Vector3 ownPos = ownIdx >= 0 ? DemoTowerAnchor(ownIdx) : DemoBoardPos(-3f, 1.4f, 0f);
            Vector3 rest = DemoBoardPos(4.5f, 2.4f, -3.5f);

            if (demoPhase == 0)
            {
                float u = Mathf.Clamp01(demoStageClock / 1.0f);
                DemoPoseHand(Vector3.Lerp(rest, c0, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 1.05f)
                {
                    demoPhase = 1;
                    DemoPoseHand(c0, 0.96f, 0.06f);
                    DemoPoseHand(c0, 0.96f, 0.06f); // Grabs FrostSeal!
                }
            }
            else if (demoPhase == 1)
            {
                float u = Mathf.Clamp01((demoStageClock - 1.05f) / 1.55f);
                DemoPoseHand(Vector3.Lerp(c0, enemyPos, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.045f), 0.96f, dt);
                if (demoStageClock >= 2.65f)
                {
                    demoPhase = 2;
                    DemoPoseHand(enemyPos, 0.04f, 0.06f);
                    DemoPoseHand(enemyPos, 0.04f, 0.06f); // Drops FrostSeal!
                }
            }
            else if (demoPhase == 2)
            {
                float u = Mathf.Clamp01((demoStageClock - 2.65f) / 1.35f);
                DemoPoseHand(Vector3.Lerp(enemyPos, c0, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 4.05f)
                {
                    demoPhase = 3;
                    DemoPoseHand(c0, 0.96f, 0.06f);
                    DemoPoseHand(c0, 0.96f, 0.06f); // Grabs Conscript!
                }
            }
            else if (demoPhase == 3)
            {
                float u = Mathf.Clamp01((demoStageClock - 4.05f) / 1.45f);
                DemoPoseHand(Vector3.Lerp(c0, ownPos, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.045f), 0.96f, dt);
                if (demoStageClock >= 5.55f)
                {
                    demoPhase = 4;
                    DemoPoseHand(ownPos, 0.04f, 0.06f);
                    DemoPoseHand(ownPos, 0.04f, 0.06f); // Drops Conscript!
                }
            }
            else
            {
                float sway = demoStageClock - 5.55f;
                DemoPoseHand(Vector3.Lerp(ownPos, rest, Mathf.Clamp01(sway / 1.8f)), 0.05f, dt);
            }
        }

        void StepDemoActSummit(float dt)
        {
            int enemyIdx = match.Towers.FindIndex(t => t.Owner > MatchModel.PlayerSide);
            Vector3 c0 = playerCardViews[0].Root.transform.position;
            Vector3 center = DemoBoardPos(0f, 1.5f, 0f);
            Vector3 enemyPos = enemyIdx >= 0 ? DemoTowerAnchor(enemyIdx) : DemoBoardPos(3.5f, 1.5f, 0.5f);
            Vector3 rest = DemoBoardPos(4.5f, 2.4f, -3.5f);

            if (demoPhase == 0)
            {
                float u = Mathf.Clamp01(demoStageClock / 1.0f);
                DemoPoseHand(Vector3.Lerp(rest, c0, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 1.05f)
                {
                    demoPhase = 1;
                    DemoPoseHand(c0, 0.96f, 0.06f);
                    DemoPoseHand(c0, 0.96f, 0.06f); // Grabs Thunderstorm!
                }
            }
            else if (demoPhase == 1)
            {
                float u = Mathf.Clamp01((demoStageClock - 1.05f) / 1.35f);
                DemoPoseHand(Vector3.Lerp(c0, center, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.04f), 0.96f, dt);
                if (demoStageClock >= 2.45f)
                {
                    demoPhase = 2;
                    DemoPoseHand(center, 0.04f, 0.06f);
                    DemoPoseHand(center, 0.04f, 0.06f); // Releases Thunderstorm!
                }
            }
            else if (demoPhase == 2)
            {
                float u = Mathf.Clamp01((demoStageClock - 2.45f) / 1.25f);
                DemoPoseHand(Vector3.Lerp(center, c0, Mathf.SmoothStep(0f, 1f, u)), 0.05f, dt);
                if (demoStageClock >= 3.75f)
                {
                    demoPhase = 3;
                    DemoPoseHand(c0, 0.96f, 0.06f);
                    DemoPoseHand(c0, 0.96f, 0.06f); // Grabs Skyfire!
                }
            }
            else if (demoPhase == 3)
            {
                float u = Mathf.Clamp01((demoStageClock - 3.75f) / 1.55f);
                DemoPoseHand(Vector3.Lerp(c0, enemyPos, Mathf.SmoothStep(0f, 1f, u)) + Vector3.up * (Mathf.Sin(u * Mathf.PI) * 0.05f), 0.96f, dt);
                if (demoStageClock >= 5.35f)
                {
                    demoPhase = 4;
                    DemoPoseHand(enemyPos, 0.04f, 0.06f);
                    DemoPoseHand(enemyPos, 0.04f, 0.06f); // Drops Skyfire meteor!
                }
            }
            else
            {
                float sway = demoStageClock - 5.35f;
                DemoPoseHand(Vector3.Lerp(enemyPos, rest, Mathf.Clamp01(sway / 1.8f)), 0.05f, dt);
            }
        }

        void AdvanceDemoStage()
        {
            TestClearTimeOverride();
            StartDemoStage((demoStage + 1) % DemoPlaylist.Length);
        }

        void DisposeDemoCapture()
        {
            BillboardText.OverrideCamera = null;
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
