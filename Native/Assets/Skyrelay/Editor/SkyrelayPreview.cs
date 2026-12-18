using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    public static class SkyrelayPreview
    {
        public static void CaptureCommandLine()
        {
            string output = Environment.GetEnvironmentVariable("SKYRELAY_PREVIEW_OUTPUT");
            if (string.IsNullOrEmpty(output)) output = "/tmp/skyrelay-preview.png";
            Capture(output);
            EditorApplication.Exit(0);
        }

        public static void CaptureSequenceCommandLine()
        {
            string output = Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            if (string.IsNullOrEmpty(output)) output = "/tmp/skyrelay-frames";
            CaptureSequence(output);
            EditorApplication.Exit(0);
        }

        static void CaptureSequence(string outputDirectory)
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Preview Camera");
                camera = cameraObject.AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            Transform originalParent = camera.transform.parent;
            Vector3 originalPosition = camera.transform.position;
            Quaternion originalRotation = camera.transform.rotation;
            camera.transform.SetParent(null, true);
            camera.transform.position = new Vector3(0f, 1.72f, 0.15f);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.98f, 1.35f) - camera.transform.position, Vector3.up);
            camera.fieldOfView = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.07f, 0.13f);

            GameObject host = new GameObject("Skyrelay Sequence Host");
            SkyrelayGame game = host.AddComponent<SkyrelayGame>();
            Invoke(game, "Start");
            MethodInfo enableDemo = typeof(SkyrelayGame).GetMethod("EnableAutoDemo", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo stepDemo = typeof(SkyrelayGame).GetMethod("StepAutoDemo", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo matchField = typeof(SkyrelayGame).GetField("match", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo refresh = typeof(SkyrelayGame).GetMethod("RefreshVisuals", BindingFlags.Instance | BindingFlags.NonPublic);
            if (enableDemo == null || stepDemo == null || matchField == null || refresh == null)
                throw new Exception("Unable to access Skyrelay auto-demo hooks for sequence capture");
            enableDemo.Invoke(game, new object[] { true, false });
            MatchModel match = matchField.GetValue(game) as MatchModel;
            if (match == null) throw new Exception("Unable to access Skyrelay match for sequence capture");

            int width = 1920;
            int height = 1080;
            string size = Environment.GetEnvironmentVariable("SKYRELAY_PREVIEW_SIZE");
            if (!string.IsNullOrEmpty(size))
            {
                string[] parts = size.Split('x');
                if (parts.Length == 2)
                {
                    int.TryParse(parts[0], out width);
                    int.TryParse(parts[1], out height);
                }
            }
            int frames = 180;
            int.TryParse(Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_FRAMES"), out frames);
            if (frames <= 0) frames = 180;
            int fps = 12;
            int.TryParse(Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_FPS"), out fps);
            if (fps <= 0) fps = 12;
            Directory.CreateDirectory(outputDirectory);

            RenderTexture renderTexture = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            RenderTexture previous = RenderTexture.active;
            Texture2D image = new Texture2D(width, height, TextureFormat.RGB24, false);
            camera.targetTexture = renderTexture;
            RenderTexture.active = renderTexture;
            float step = 1f / fps;
            try
            {
                for (int frame = 0; frame < frames; frame++)
                {
                    stepDemo.Invoke(game, new object[] { step });
                    match = (MatchModel)matchField.GetValue(game);
                    match.Tick(step);
                    refresh.Invoke(game, new object[] { step });
                    foreach (var label in UnityEngine.Object.FindObjectsByType<BillboardText>()) Invoke(label, "LateUpdate");
                    camera.Render();
                    image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                    image.Apply();
                    File.WriteAllBytes(Path.Combine(outputDirectory, "frame_" + frame.ToString("D4") + ".png"), image.EncodeToPNG());
                }
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = previous;
                renderTexture.Release();
                UnityEngine.Object.DestroyImmediate(renderTexture);
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(host);
                camera.transform.position = originalPosition;
                camera.transform.rotation = originalRotation;
                camera.transform.SetParent(originalParent, true);
            }
            Debug.Log("Captured sequence to " + outputDirectory);
        }

        [MenuItem("Skyrelay/Capture Preview")]
        public static void CaptureMenu()
        {
            Capture("/tmp/skyrelay-preview.png");
        }

        static void Capture(string output)
        {
            TacticalChecks.Run();
            Camera camera = Camera.main;
            if (camera == null)
            {
                GameObject cameraObject = new GameObject("Preview Camera");
                camera = cameraObject.AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            Transform originalParent = camera.transform.parent;
            Vector3 originalPosition = camera.transform.position;
            Quaternion originalRotation = camera.transform.rotation;
            float fieldOfView = camera.fieldOfView;
            camera.transform.SetParent(null, true);
            camera.transform.position = new Vector3(0f, 1.72f, 0.15f);
            camera.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.98f, 1.35f) - camera.transform.position, Vector3.up);
            camera.fieldOfView = 50f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.025f, 0.07f, 0.13f);

            GameObject host = new GameObject("Skyrelay Preview Host");
            SkyrelayGame game = host.AddComponent<SkyrelayGame>();
            Invoke(game, "Start");
            var load=typeof(SkyrelayGame).GetMethod("LoadMission",BindingFlags.NonPublic|BindingFlags.Instance);
            var refresh=typeof(SkyrelayGame).GetMethod("RefreshVisuals",BindingFlags.NonPublic|BindingFlags.Instance);
            var model=typeof(SkyrelayGame).GetField("match",BindingFlags.NonPublic|BindingFlags.Instance);
            int checkedTargets=0;
            var origins = new[] { camera.transform.position, new Vector3(-.17f,1.36f,.45f), new Vector3(.17f,1.36f,.45f) };
            var pick = typeof(SkyrelayGame).GetMethod("Pick", BindingFlags.NonPublic|BindingFlags.Instance);
            for(int level=0;level<MatchModel.MissionCount;level++)
            {
                load.Invoke(game,new object[]{level});
                var battle=(MatchModel)model.GetValue(game);
                refresh.Invoke(game,new object[]{0f});
                Physics.SyncTransforms();
                foreach(var item in UnityEngine.Object.FindObjectsByType<InteractiveTarget>())
                {
                    if(item.Kind!=InteractiveKind.Tower) continue;
                    var label=item.GetComponentInChildren<BillboardText>();
                    foreach (var origin in origins)
                    {
                        var ray = new Ray(origin, label.transform.position - origin);
                        object[] args = { ray, null, Vector3.zero };
                        pick.Invoke(game, args);
                        if ((InteractiveTarget)args[1] != item) throw new Exception($"Badge aim failed {level}:{item.Index} from {origin}");
                        checkedTargets++;
                    }
                }
                battle.Tick(1);
                if(battle.Time!=0) throw new Exception("Clock started before first order");
                bool sent=false;
                foreach(var source in battle.Towers)
                foreach(var target in battle.Towers)
                {
                    if(source.Owner!=1 || target.Owner==1 || sent) continue;
                    bool accepted=battle.Send(source.Index,target.Index,1);
                    if(accepted==battle.Path(source.Index,target.Index).blocked) throw new Exception("Route mismatch "+level);
                    sent=accepted;
                }
                if(!sent) throw new Exception("No opening "+level);
                battle.Tick(.1f);
                refresh.Invoke(game,new object[]{.1f});
                battle.Tick(7);
                refresh.Invoke(game,new object[]{.1f});
                if(level==1 && battle.State!=MatchState.Won) throw new Exception("Tutorial failed");
            }
            Debug.Log($"All opening orders and tutorial capture passed; {checkedTargets} camera and seated hand rays");
            VerifyBareHandAndGlyphs(game, camera);
            load.Invoke(game,new object[]{0});
            for (int i = 0; i < 3; i++) Invoke(game, "Update");

            int width = 1600;
            int height = 1000;
            string size = Environment.GetEnvironmentVariable("SKYRELAY_PREVIEW_SIZE");
            if (!string.IsNullOrEmpty(size))
            {
                string[] parts = size.Split('x');
                if (parts.Length == 2)
                {
                    int.TryParse(parts[0], out width);
                    int.TryParse(parts[1], out height);
                }
            }
            RenderTexture renderTexture = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = renderTexture;
            RenderTexture.active = renderTexture;
            Texture2D image = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGB24, false);

            void Snapshot(string name)
            {
                refresh.Invoke(game,new object[]{0f});
                foreach(var label in UnityEngine.Object.FindObjectsByType<BillboardText>()) Invoke(label,"LateUpdate");
                camera.Render();
                image.ReadPixels(new Rect(0,0,width,height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output), name), image.EncodeToPNG());
            }
            Snapshot(Path.GetFileName(output));
            var harbor = (MatchModel)model.GetValue(game);
            harbor.Send(0, 5, 1);
            harbor.Tick(5.8f);
            Snapshot("Approach.png");
            harbor.Tick(1.2f);
            Snapshot("Defence.png");
            const BindingFlags fields = BindingFlags.Instance | BindingFlags.NonPublic;
            var hand = typeof(SkyrelayGame).GetField("leftHand", fields).GetValue(game);
            var down = typeof(SkyrelayGame).GetMethod("TriggerDown", fields);
            var up = typeof(SkyrelayGame).GetMethod("TriggerUp", fields);
            var targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            InteractiveTarget Tower(int i) => Array.Find(targets,t=>t.Kind==InteractiveKind.Tower && t.Index==i);
            down.Invoke(game,new[]{hand,Tower(0)});
            hand.GetType().GetField("Hover").SetValue(hand,Tower(5));
            Snapshot("Relief.png");
            up.Invoke(game,new[]{hand,Tower(5)});
            if (harbor.Orders != 2) throw new Exception("Drag reinforcement failed");
            harbor.Tick(4.2f);
            if (harbor.Towers[5].Owner != 1) throw new Exception("Reinforcement failed to hold port");
            Snapshot("Held.png");
            foreach(int level in new[]{8,11,12,15,19,22})
            {
                load.Invoke(game,new object[]{level});
                Snapshot($"Chapter-{level}.png");
            }
            var click = typeof(SkyrelayGame).GetMethod("ClickButton", fields);
            click.Invoke(game, new object[]{"map"});
            Snapshot("Map.png");
            click.Invoke(game, new object[]{"map"});
            load.Invoke(game, new object[]{2});
            var twins = (MatchModel)model.GetValue(game);
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            click.Invoke(game, new object[]{"group"});
            down.Invoke(game, new[]{hand,Tower(0)});
            down.Invoke(game, new[]{hand,Tower(1)});
            hand.GetType().GetField("Hover").SetValue(hand,Tower(3));
            Snapshot("Joint.png");
            down.Invoke(game, new[]{hand,Tower(3)});
            if (twins.Orders != 2 || twins.Flights.Count != 2) throw new Exception("Two-source selection failed");
            twins.Tick(1);
            Snapshot("Squadrons.png");

            // Capture Giant Mode direct-hand previews (26-joint 3D fingers hovering on Blue Citadel & pinching/dragging curved route to Windport, ZERO long laser beam!).
            Transform boardT = (Transform)typeof(SkyrelayGame).GetField("boardRoot", fields).GetValue(game);
            Vector3 savedBoardPos = boardT.position;
            Quaternion savedBoardRot = boardT.rotation;
            Vector3 savedBoardScale = boardT.localScale;
            Vector3 savedCamPos = camera.transform.position;
            Quaternion savedCamRot = camera.transform.rotation;
            float savedCamFov = camera.fieldOfView;

            var enableGiant = typeof(SkyrelayGame).GetMethod("TestEnableGiantTabletop", fields);
            var applyHud = typeof(SkyrelayGame).GetMethod("ApplyHudLayout", fields);
            var setDirect = typeof(SkyrelayGame).GetMethod("TestSetOpticalHandDirect", fields);
            var clearTime = typeof(SkyrelayGame).GetMethod("TestClearTimeOverride", fields);

            Vector3 giantHead = new Vector3(0f, 1.56f, 0f);
            enableGiant.Invoke(game, new object[] { giantHead, 0f });
            load.Invoke(game, new object[] { 0 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();

            // Unified 0.2.8 Giant Eye overlook camera: true horizontal XZ tabletop comfortably below eye level (~35° gentle downward pitch!).
            camera.transform.position = giantHead + new Vector3(0f, 0.12f, -0.22f);
            camera.transform.rotation = Quaternion.LookRotation((boardT.position + new Vector3(0f, -0.01f, -0.01f)) - camera.transform.position, Vector3.up);
            camera.fieldOfView = 52f;
            float giantPitchDown = Mathf.Asin(-camera.transform.forward.y) * Mathf.Rad2Deg;
            if (giantPitchDown < 28f || giantPitchDown > 40f)
                throw new Exception($"Giant Eye downward pitch out of 28-40 deg range: {giantPitchDown:F1} deg");

            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            Vector3 blueTowerTop = Tower(0).transform.position + boardT.up * (1.28f * boardT.lossyScale.x);
            Vector3 portTowerTop = Tower(5).transform.position + boardT.up * (1.02f * boardT.lossyScale.x);
            Quaternion hoverHandRot = Quaternion.Euler(26f, -56f, -10f);
            Quaternion dragHandRot = Quaternion.Euler(26f, -34f, -12f);

            // Shot 1: 3D articulated hand hovering directly over Blue Citadel, zero beam, zero yellow dots, Giant Mode Chinese prompt.
            setDirect.Invoke(game, new object[] { true, true, blueTowerTop + Vector3.up * 0.018f, hoverHandRot, 0.08f, 20.00f });
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("GiantHand-Hover-LocalUnity.png");

            // Shot 2: 3D articulated hand pinching directly on Blue Citadel and dragging curved marching route to Windport harbor, zero beam!
            setDirect.Invoke(game, new object[] { true, true, blueTowerTop, hoverHandRot, 0.05f, 20.30f });
            setDirect.Invoke(game, new object[] { true, true, blueTowerTop, hoverHandRot, 0.95f, 20.32f });
            setDirect.Invoke(game, new object[] { true, true, blueTowerTop, hoverHandRot, 0.95f, 20.40f });
            setDirect.Invoke(game, new object[] { true, true, portTowerTop + Vector3.up * 0.015f, dragHandRot, 0.92f, 20.48f });
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("GiantHand-DragDispatch-LocalUnity.png");

            // Shot 3 (0.2.4 Monarch): One-stroke multi-tower rally on Twin Harbor (Mission 2) — pinch blue tower 0, sweep blue tower 1, drag simultaneous golden arcs to red tower 3 (ZERO laser beam!).
            setDirect.Invoke(game, new object[] { true, false, portTowerTop, dragHandRot, 0f, 20.70f });
            setDirect.Invoke(game, new object[] { true, false, portTowerTop, dragHandRot, 0f, 20.82f });
            load.Invoke(game, new object[] { 2 });
            var mRally = (MatchModel)model.GetValue(game);
            mRally.Towers[0].Units = 24;
            mRally.Towers[1].Units = 22;
            mRally.Towers[3].Units = 16;
            refresh.Invoke(game, new object[] { 0.02f });
            Physics.SyncTransforms();
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            Vector3 m2T0 = Tower(0).transform.position + boardT.up * (1.10f * boardT.lossyScale.x);
            Vector3 m2T1 = Tower(1).transform.position + boardT.up * (1.10f * boardT.lossyScale.x);
            Vector3 m2T3 = Tower(3).transform.position + boardT.up * (1.12f * boardT.lossyScale.x);
            Quaternion rallyHandRot = Quaternion.Euler(22f, -14f, -10f);
            setDirect.Invoke(game, new object[] { true, true, m2T0, hoverHandRot, 0.05f, 21.00f });
            setDirect.Invoke(game, new object[] { true, true, m2T0, hoverHandRot, 0.05f, 21.30f });
            setDirect.Invoke(game, new object[] { true, true, m2T0, hoverHandRot, 0.96f, 21.32f });
            setDirect.Invoke(game, new object[] { true, true, m2T0, hoverHandRot, 0.96f, 21.40f }); // selects tower 0
            setDirect.Invoke(game, new object[] { true, true, m2T1, hoverHandRot, 0.96f, 21.46f }); // one-stroke sweeps tower 1 into rally!
            setDirect.Invoke(game, new object[] { true, true, m2T3 + Vector3.up * 0.014f, rallyHandRot, 0.95f, 21.54f }); // drags BOTH towers to red tower 3
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("Monarch-MultiRally-LocalUnity.png");

            // Shot 4 (0.2.4 Monarch): Capture shockwave burst + surging legion + 3D floating Victory Next-Stage Medallion ("继续征战 · 下一城") in Giant Mode!
            setDirect.Invoke(game, new object[] { true, true, m2T3 + Vector3.up * 0.014f, rallyHandRot, 0.04f, 21.58f });
            setDirect.Invoke(game, new object[] { true, true, m2T3 + Vector3.up * 0.014f, rallyHandRot, 0.04f, 21.64f }); // release dispatches both!
            mRally.Tick(0.6f);
            refresh.Invoke(game, new object[] { 0.05f });
            // Trigger final capture on tower 3 & 2 so victory medallion + fresh capture shockwave appear together in frame.
            mRally.Towers[2].Owner = 1;
            mRally.Towers[2].Units = 26;
            mRally.Towers[2].InspireUntil = mRally.Time + MatchModel.InspireSeconds;
            mRally.Towers[3].Units = 4;
            mRally.Tick(5.8f);
            refresh.Invoke(game, new object[] { 0.16f });
            // Trigger a fresh celebratory capture shockwave at tower 3 and pose open hand approaching the 3D medallion cleanly.
            var fxField = typeof(SkyrelayGame).GetField("effects", fields).GetValue(game);
            var burstMethod = fxField.GetType().GetMethod("Burst");
            var t3State = mRally.Towers[3];
            burstMethod.Invoke(fxField, new object[] { new Vector3(t3State.Position.x, t3State.Height, t3State.Position.y), 1, ImpactKind.Capture });
            GameObject medObj = (GameObject)typeof(SkyrelayGame).GetField("medallionRoot", fields).GetValue(game);
            Vector3 medHover = medObj.transform.position + camera.transform.right * 0.155f - camera.transform.forward * 0.055f - camera.transform.up * 0.060f;
            setDirect.Invoke(game, new object[] { true, true, medHover, Quaternion.Euler(14f, -24f, -8f), 0.06f, 21.82f });
            refresh.Invoke(game, new object[] { 0.18f });
            Snapshot("Monarch-CaptureJuice-LocalUnity.png");

            // Shot 5 & 6 (0.2.8 Ergonomics Polish + Horizontal Giant Tabletop Showcase):
            setDirect.Invoke(game, new object[] { true, false, medHover, dragHandRot, 0f, 22.05f });
            setDirect.Invoke(game, new object[] { true, false, medHover, dragHandRot, 0f, 22.16f });
            load.Invoke(game, new object[] { 0 });
            var mHoriz = (MatchModel)model.GetValue(game);
            mHoriz.TestSetHands(
                new[] { CardKind.Skyfire, CardKind.Conscript, CardKind.IronWall },
                new[] { CardKind.FrostSeal, CardKind.Thunderstorm, CardKind.ForcedMarch },
                15f);
            mHoriz.Send(0, 3, 1);
            mHoriz.Send(6, 3, 2);
            mHoriz.Tick(1.45f);
            refresh.Invoke(game, new object[] { 0.02f });
            Physics.SyncTransforms();
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            Vector3 hBlueTop = Tower(0).transform.position + Vector3.up * (1.20f * boardT.lossyScale.x);
            Vector3 hPortTop = Tower(5).transform.position + Vector3.up * (1.02f * boardT.lossyScale.x);
            Quaternion giantHandRot = Quaternion.Euler(34f, -24f, -10f);
            setDirect.Invoke(game, new object[] { true, true, hBlueTop, giantHandRot, 0.04f, 22.20f });
            setDirect.Invoke(game, new object[] { true, true, hBlueTop, giantHandRot, 0.04f, 22.50f });
            setDirect.Invoke(game, new object[] { true, true, hBlueTop, giantHandRot, 0.96f, 22.52f });
            setDirect.Invoke(game, new object[] { true, true, hBlueTop, giantHandRot, 0.96f, 22.60f }); // selects Blue Citadel
            setDirect.Invoke(game, new object[] { true, true, hPortTop + Vector3.up * 0.015f, giantHandRot, 0.95f, 22.68f }); // drags curved arc over horizontal sea!
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("HorizontalGiant-Overview-LocalUnity.png");
            Snapshot("Giant-0.2.8-Polish-LocalUnity.png");

            // Shot 5b (Decree-HandTable-LocalUnity.png): Drag "天火" card onto Red Citadel over horizontal tabletop.
            setDirect.Invoke(game, new object[] { true, false, hPortTop, giantHandRot, 0f, 22.85f });
            setDirect.Invoke(game, new object[] { true, false, hPortTop, giantHandRot, 0f, 22.96f });
            load.Invoke(game, new object[] { 0 });
            var mCard = (MatchModel)model.GetValue(game);
            mCard.TestSetHands(
                new[] { CardKind.Skyfire, CardKind.Conscript, CardKind.IronWall },
                new[] { CardKind.FrostSeal, CardKind.Thunderstorm, CardKind.ForcedMarch },
                15f);
            refresh.Invoke(game, new object[] { 0.02f });
            Physics.SyncTransforms();
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            InteractiveTarget CardTarget(int slot) => Array.Find(targets, t => t.Kind == InteractiveKind.Card && t.Index == slot);
            Vector3 card0World = CardTarget(0).transform.position;
            Vector3 redTowerTop = Tower(6).transform.position + Vector3.up * (1.25f * boardT.lossyScale.x);
            Quaternion cardHandRot = Quaternion.Euler(34f, -20f, -10f);
            // Pinch card 0 ("天火") and drag it directly onto Red Citadel so target lock ring & tooltip glow!
            setDirect.Invoke(game, new object[] { true, true, card0World, giantHandRot, 0.04f, 23.15f });
            setDirect.Invoke(game, new object[] { true, true, card0World, giantHandRot, 0.04f, 23.45f });
            setDirect.Invoke(game, new object[] { true, true, card0World, giantHandRot, 0.96f, 23.47f });
            setDirect.Invoke(game, new object[] { true, true, card0World, giantHandRot, 0.96f, 23.55f }); // grabs card 0!
            setDirect.Invoke(game, new object[] { true, true, redTowerTop + Vector3.up * 0.014f, cardHandRot, 0.95f, 23.62f });
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("Decree-HandTable-LocalUnity.png");

            // Shot 6 (HorizontalGiant-CardDrop-LocalUnity.png & Decree-CastEffect-LocalUnity.png):
            // Release "天火" meteor plummeting from high sky onto horizontal Red Citadel + fiery shockwave + IronWall dome on Blue Citadel + Enemy Thunderstorm flip-reveal!
            setDirect.Invoke(game, new object[] { true, true, redTowerTop + Vector3.up * 0.014f, cardHandRot, 0.04f, 23.66f });
            setDirect.Invoke(game, new object[] { true, true, redTowerTop + Vector3.up * 0.014f, cardHandRot, 0.04f, 23.72f }); // releases -> casts Skyfire!
            mCard.CastCard(MatchModel.PlayerSide, 1, 0); // cast IronWall on Blue Citadel
            mCard.CastCard(2, 1, -1); // enemy casts Thunderstorm (remaining enemy cards: 3 -> 2!)
            Vector3 restHandPos = boardT.position + new Vector3(0.24f, 0.06f, -0.22f);
            setDirect.Invoke(game, new object[] { true, true, restHandPos, Quaternion.Euler(30f, -24f, -8f), 0.06f, 23.76f });
            refresh.Invoke(game, new object[] { 0.34f }); // Catch blazing meteor mid-impact + shockwave rings + enemy card flip-reveal!
            Snapshot("HorizontalGiant-CardDrop-LocalUnity.png");
            Snapshot("Decree-CastEffect-LocalUnity.png");

            // Clean up Giant preview state and restore desktop camera/board for remaining Seated checks.
            setDirect.Invoke(game, new object[] { true, false, restHandPos, dragHandRot, 0f, 24.10f });
            clearTime.Invoke(game, null);
            TrainingChecks.Play(game, boardT, Snapshot);
            clearTime.Invoke(game, null);
            boardT.position = savedBoardPos;
            boardT.rotation = savedBoardRot;
            boardT.localScale = savedBoardScale;
            typeof(SkyrelayGame).GetField("giantTabletop", fields).SetValue(game, false);
            applyHud.Invoke(game, new object[] { false });
            camera.transform.position = savedCamPos;
            camera.transform.rotation = savedCamRot;
            camera.fieldOfView = savedCamFov;

            // The red garrison behind the right factory used to disappear under its route callout.
            load.Invoke(game, new object[]{20});
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            click.Invoke(game, new object[]{"group"});
            down.Invoke(game, new[]{hand,Tower(0)});
            down.Invoke(game, new[]{hand,Tower(2)});
            hand.GetType().GetField("Hover").SetValue(hand,Tower(5));
            var pin = Tower(4).GetComponentInChildren<BillboardText>().transform;
            var signal = Tower(5).GetComponentInChildren<BillboardText>().transform.Find("Signal");
            camera.transform.rotation = Quaternion.Euler(22,0,0);
            camera.fieldOfView = 78;
            foreach (int side in new[]{-1,1})
            {
                camera.transform.position = new Vector3(side*.032f,1.55f,.2f);
                Snapshot(side < 0 ? "SeatedLeft.png" : "SeatedRight.png");
                if (!signal.gameObject.activeInHierarchy || ScreenBox(pin,.95f,.62f).Overlaps(ScreenBox(signal,1.94f,.5f)))
                    throw new Exception("Seated route callout missing or obscuring rear garrison");
            }
            Rect ScreenBox(Transform anchor, float w, float h)
            {
                Vector2 p = camera.WorldToViewportPoint(anchor.position);
                var diagonal = (camera.transform.right*w + camera.transform.up*h)*anchor.lossyScale.x;
                Vector2 size = (Vector2)camera.WorldToViewportPoint(anchor.position + diagonal) - p;
                return new Rect(p - size*.5f, size);
            }
            UnityEngine.Object.DestroyImmediate(image);
            camera.targetTexture = null;
            RenderTexture.active = previous;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(host);
            camera.fieldOfView = fieldOfView;
            camera.transform.position = originalPosition;
            camera.transform.rotation = originalRotation;
            camera.transform.SetParent(originalParent, true);
            Debug.Log("Captured preview to " + output);
        }

        static void VerifyBareHandAndGlyphs(SkyrelayGame game, Camera camera)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var load = typeof(SkyrelayGame).GetMethod("LoadMission", flags);
            var refresh = typeof(SkyrelayGame).GetMethod("RefreshVisuals", flags);
            var enableGiant = typeof(SkyrelayGame).GetMethod("TestEnableGiantTabletop", flags);
            var applyHud = typeof(SkyrelayGame).GetMethod("ApplyHudLayout", flags);
            var setDirect = typeof(SkyrelayGame).GetMethod("TestSetOpticalHandDirect", flags);
            var setController = typeof(SkyrelayGame).GetMethod("TestSetController", flags);
            var clearTime = typeof(SkyrelayGame).GetMethod("TestClearTimeOverride", flags);
            var modelField = typeof(SkyrelayGame).GetField("match", flags);
            var menuField = typeof(SkyrelayGame).GetField("menuOpen", flags);
            var pausedField = typeof(SkyrelayGame).GetField("paused", flags);
            var grabbingField = typeof(SkyrelayGame).GetField("grabbing", flags);
            var selectedField = typeof(SkyrelayGame).GetField("selected", flags);
            var noticeField = typeof(SkyrelayGame).GetField("notice", flags);
            var deckField = typeof(SkyrelayGame).GetField("deck", flags);
            var boardField = typeof(SkyrelayGame).GetField("boardRoot", flags);
            var leftHandField = typeof(SkyrelayGame).GetField("leftHand", flags);
            var rightHandField = typeof(SkyrelayGame).GetField("rightHand", flags);

            Transform board = (Transform)boardField.GetValue(game);
            Vector3 origBoardPos = board.position;
            Quaternion origBoardRot = board.rotation;
            Vector3 origBoardScale = board.localScale;

            // 1. Verify Deck.bytes glyph coverage for ALL Giant-Mode bare-hand and HUD Chinese prompts.
            var deck = deckField.GetValue(game);
            var glyphsField = deck.GetType().GetField("glyphs", flags);
            var glyphsDict = glyphsField.GetValue(deck);
            var containsKey = glyphsDict.GetType().GetMethod("ContainsKey");
            string[] mustRender = {
                "巨人裸手  ·  捏住蓝塔划过友塔合围，拖到目标松开派兵",
                "捏住蓝塔划过友塔合围，拖到目标松开  ·  双手空捏移缩放",
                "连携 2 塔 24 人  ·  继续划过蓝塔或拖向目标松开",
                "合围 36 · 2.4s",
                "合援 36 · 2.4s",
                "2 塔共 36  ·  预计 2.4 秒",
                "破城鼓舞",
                "危城",
                "危城告急  ·  敌军 18 人扑向薄弱据点，速援！",
                "继续征战 · 下一城",
                "凯旋归港 · 风汐港",
                "重整旗鼓 · 再战一局",
                "捏合立即开战",
                "捏合再战一局",
                "休闲", "标准", "激战",
                "捏合选关  ·  左切规则，右选难度，选关开战",
                "捏合开战",
                "已切换手柄  ·  扳机派兵，双手握持调沙盘",
                "手部跟踪丢失  ·  已取消本次操作",
                "自动对局演示  ·  进度已隔离",
                "征兵", "急行", "铁壁", "天火", "冰封", "雷暴",
                "紧急增兵", "全军加速", "固守减伤", "重创敌城", "冻塔停产", "敌军减速",
                "敌牌 3", "敌牌 2", "敌牌 1", "敌牌 0",
                "施放 烈焰天火  ·  剩余手牌 2 张",
                "敌王出牌  ·  凛冬冰封（敌牌剩 2）",
                "敌王出牌  ·  云海雷暴（敌牌剩 1）",
                "松开释放 天火  ·  重创敌城",
                "松开全局释放 急行  ·  全军加速",
                "拖进沙盘中央松开释放  ·  拖回取消",
                "拖至合法哨塔松开释放  ·  空处松开取消",
                "冰封 6s", "铁壁 8s",
                "冰封中  ·  3.0 秒后解冻",
                "国策 · 拖至己方蓝塔松开，立刻征召精锐增兵",
                "国策 · 拖进战场松开，己方全军行军大幅加速",
                "国策 · 拖至己方蓝塔松开，城防光罩减伤并提速产兵",
                "天象 · 拖至敌方或中立塔松开，陨石轰塔并焚毁周边敌军",
                "天象 · 拖至敌方塔松开，冰封城池停产并禁止出兵",
                "天象 · 拖进战场松开，雷云令敌军减速并承受雷击减员"
            };
            foreach (string phrase in mustRender)
            {
                if (phrase.Contains("轻戳"))
                    throw new Exception($"Obsolete '轻戳' wording found in required phrase: {phrase}");
                foreach (char c in phrase)
                {
                    if (!(bool)containsKey.Invoke(glyphsDict, new object[] { c }))
                        throw new Exception($"Deck.bytes missing required Chinese glyph: '{c}' in \"{phrase}\"");
                }
            }
            // Verify zero residual '轻戳' wording in runtime scripts.
            string scriptsDir = Path.Combine(Application.dataPath, "Skyrelay", "Scripts");
            foreach (string csFile in Directory.GetFiles(scriptsDir, "*.cs"))
            {
                if (File.ReadAllText(csFile).Contains("轻戳"))
                    throw new Exception($"Residual '轻戳' wording found in runtime script: {Path.GetFileName(csFile)}");
            }

            // 1b. 0.2.8 Initial Height & Delayed XR Alignment Verification (Seated 1.18m, Standing 1.65m, Device Origin 0m, and Delayed (0,0,0)->(0,1.60,0) + CameraOffset drop!).
            var resetXr = typeof(SkyrelayGame).GetMethod("TestResetXrAlignmentState", flags);
            var stepXr = typeof(SkyrelayGame).GetMethod("TestStepXrAlignment", flags);
            var originUpdatedXr = typeof(SkyrelayGame).GetMethod("TestSimulateTrackingOriginUpdated", flags);
            var titleTextField = typeof(SkyrelayGame).GetField("titleText", flags);
            var scoreTextField = typeof(SkyrelayGame).GetField("scoreText", flags);
            var goalTextField = typeof(SkyrelayGame).GetField("goalText", flags);
            var enemyCardsField = typeof(SkyrelayGame).GetField("enemyCardsRoot", flags);

            void AssertErgonomicVerticalFraming(Vector3 expectedHead, string label)
            {
                if (Vector3.Dot(board.up, Vector3.up) < 0.999f)
                    throw new Exception($"[{label}] Tabletop must be strictly horizontal (board.up={board.up})");
                float drop = expectedHead.y - board.position.y;
                float fwd = Vector3.Distance(new Vector3(board.position.x, 0f, board.position.z), new Vector3(expectedHead.x, 0f, expectedHead.z));
                if (drop < 0.36f || drop > 0.42f)
                    throw new Exception($"[{label}] Tabletop drop {drop:F3}m outside [0.36, 0.42]m");
                if (fwd < 0.50f || fwd > 0.56f)
                    throw new Exception($"[{label}] Tabletop forward {fwd:F3}m outside [0.50, 0.56]m");
                float scale = board.lossyScale.x;
                var titleT = ((BillboardText)titleTextField.GetValue(game)).transform;
                var scoreT = ((BillboardText)scoreTextField.GetValue(game)).transform;
                var goalT = ((BillboardText)goalTextField.GetValue(game)).transform;
                var enemyT = (Transform)enemyCardsField.GetValue(game);
                float maxUiTopY = Mathf.Max(
                    Mathf.Max(titleT.position.y + 0.64f * scale, scoreT.position.y + 0.46f * scale),
                    Mathf.Max(goalT.position.y + 0.36f * scale, enemyT.position.y + 0.55f * scale));
                if (maxUiTopY > expectedHead.y)
                    throw new Exception($"[{label}] Highest UI edge ({maxUiTopY:F3}m) exceeds eye level ({expectedHead.y:F3}m)!");
                foreach (var item in UnityEngine.Object.FindObjectsByType<InteractiveTarget>())
                {
                    if (item.Kind != InteractiveKind.Tower) continue;
                    if (item.transform.position.y >= expectedHead.y - 0.20f)
                        throw new Exception($"[{label}] Tower {item.Index} too high ({item.transform.position.y:F3}m vs eye {expectedHead.y:F3}m)");
                }
            }

            // (a) Seated 1.18m, Standing 1.65m, Device Origin 0m:
            foreach (var posture in new[] { ("Seated-1.18m", new Vector3(0f, 1.18f, 0f)), ("Standing-1.65m", new Vector3(0f, 1.65f, 0f)), ("DeviceOrigin-0m", Vector3.zero) })
            {
                resetXr.Invoke(game, null);
                load.Invoke(game, new object[] { 0 });
                for (int f = 0; f < 8; f++)
                    stepXr.Invoke(game, new object[] { 0.03f, true, posture.Item2, 0f, 0f });
                refresh.Invoke(game, new object[] { 0f });
                AssertErgonomicVerticalFraming(posture.Item2, posture.Item1);
            }
            // (b) Delayed initialization: starts with stale CameraOffset=1.1176 & untracked (0,1.1176,0), then transitions to (0,0,0), then jumps to standing (0,1.60,0)!
            resetXr.Invoke(game, null);
            load.Invoke(game, new object[] { 0 });
            for (int f = 0; f < 4; f++)
                stepXr.Invoke(game, new object[] { 0.02f, false, new Vector3(0f, 1.1176f, 0f), 0f, 1.1176f });
            for (int f = 0; f < 3; f++)
                stepXr.Invoke(game, new object[] { 0.02f, true, Vector3.zero, 0f, 0f });
            for (int f = 0; f < 8; f++)
                stepXr.Invoke(game, new object[] { 0.03f, true, new Vector3(0f, 1.60f, 0f), 15f, 0f });
            refresh.Invoke(game, new object[] { 0f });
            AssertErgonomicVerticalFraming(new Vector3(0f, 1.60f, 0f), "DelayedInit-1.60m");
            // (c) TrackingOriginUpdated re-aligns cleanly to a new seated height (1.15m):
            originUpdatedXr.Invoke(game, null);
            for (int f = 0; f < 8; f++)
                stepXr.Invoke(game, new object[] { 0.03f, true, new Vector3(0f, 1.15f, 0f), 0f, 0f });
            refresh.Invoke(game, new object[] { 0f });
            AssertErgonomicVerticalFraming(new Vector3(0f, 1.15f, 0f), "OriginReset-1.15m");
            Debug.Log("Initial height calibration checks (Seated 1.18m, Standing 1.65m, DeviceOrigin 0m, DelayedInit 0->1.60m, OriginReset 1.15m) PASSED.");

            // 2. Giant Mode TRUE Horizontal XZ Tabletop geometry & reachability check across ALL 23 missions (0..22) and HUD buttons.
            Vector3 head = new Vector3(0f, 1.56f, 0f);
            Vector3 leftShoulder = head + new Vector3(-0.16f, -0.17f, 0f);
            Vector3 rightShoulder = head + new Vector3(0.16f, -0.17f, 0f);
            enableGiant.Invoke(game, new object[] { head, 0f });
            if (Vector3.Dot(board.up, Vector3.up) < 0.999f)
                throw new Exception($"Giant tabletop must lie strictly horizontal (board.up={board.up})");
            float maxTowerReach = 0f;
            float windportMinZ = float.PositiveInfinity, windportMaxZ = float.NegativeInfinity;
            for (int lv = 0; lv < MatchModel.MissionCount; lv++)
            {
                load.Invoke(game, new object[] { lv });
                refresh.Invoke(game, new object[] { 0f });
                foreach (var item in UnityEngine.Object.FindObjectsByType<InteractiveTarget>())
                {
                    if (item.Kind != InteractiveKind.Tower) continue;
                    if (Vector3.Dot(item.transform.up, Vector3.up) < 0.999f)
                        throw new Exception($"Tower {lv}:{item.Index} is not standing vertically upright (up={item.transform.up})");
                    Vector3 p = item.transform.position;
                    if (p.y >= head.y - 0.18f)
                        throw new Exception($"Tower {lv}:{item.Index} is not below giant eye level (y={p.y:F2}m vs head={head.y:F2}m)");
                    if (lv == 0)
                    {
                        if (p.z < windportMinZ) windportMinZ = p.z;
                        if (p.z > windportMaxZ) windportMaxZ = p.z;
                    }
                    float d = Mathf.Min(Vector3.Distance(p, leftShoulder), Vector3.Distance(p, rightShoulder));
                    if (d > maxTowerReach) maxTowerReach = d;
                    if (d > 0.74f) throw new Exception($"Giant tabletop tower {lv}:{item.Index} out of comfortable reach: {d:F2}m");
                }
            }
            float windportDepth = windportMaxZ - windportMinZ;
            if (windportDepth < 0.35f)
                throw new Exception($"Windport horizontal Z depth span too flat: {windportDepth:F2}m");
            foreach (var item in UnityEngine.Object.FindObjectsByType<InteractiveTarget>())
            {
                if (item.Kind != InteractiveKind.Button) continue;
                float d = Mathf.Min(Vector3.Distance(item.transform.position, leftShoulder), Vector3.Distance(item.transform.position, rightShoulder));
                if (d > 0.58f) throw new Exception($"Giant tabletop HUD button {item.Action} out of reach: {d:F2}m");
            }

            InteractiveTarget FindTower(int idx) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Tower && t.Index == idx);
            InteractiveTarget FindButton(string action) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Button && t.Action == action);
            InteractiveTarget FindMissionCard(int idx) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Mission && t.Index == idx);
            Vector3 TowerTouch(int idx) => FindTower(idx).transform.position + board.up * (0.95f * board.lossyScale.x);

            object leftHandObj = leftHandField.GetValue(game);
            object rightHandObj = rightHandField.GetValue(game);
            FieldInfo beamField = leftHandObj.GetType().GetField("Beam");
            FieldInfo tipField = leftHandObj.GetType().GetField("Tip");
            FieldInfo rigField = leftHandObj.GetType().GetField("Rig");
            FieldInfo dragArcField = leftHandObj.GetType().GetField("DragArc");

            void AssertZeroBareHandBeam(object handObj)
            {
                var beam = (LineRenderer)beamField.GetValue(handObj);
                var tip = (GameObject)tipField.GetValue(handObj);
                if (beam.gameObject.activeSelf) throw new Exception("Bare-hand mode must NOT display pointer beam!");
                if (tip.activeSelf) throw new Exception("Bare-hand mode must NOT display laser tip!");
            }

            void DirectStep(bool right, Vector3 pinchPos, float strength, float t)
            {
                setDirect.Invoke(game, new object[] { right, true, pinchPos, Quaternion.identity, strength, t });
                refresh.Invoke(game, new object[] { 0.02f });
                AssertZeroBareHandBeam(right ? rightHandObj : leftHandObj);
            }

            // 3. Direct on-building pinch -> air drag (curved arc, zero beam) -> release dispatch + 26-joint hand visible.
            load.Invoke(game, new object[] { 1 });
            refresh.Invoke(game, new object[] { 0f });
            var m1 = (MatchModel)modelField.GetValue(game);
            Vector3 t0 = TowerTouch(0);
            Vector3 t1 = TowerTouch(1);
            DirectStep(true, t0, 0f, 1.00f); // enters optical mode, switch guard until 1.25s
            var rightRig = rigField.GetValue(rightHandObj);
            if (!(bool)rightRig.GetType().GetProperty("Visible").GetValue(rightRig))
                throw new Exception("26-joint 3D hand rig must be visible in bare-hand mode");
            DirectStep(true, t0, 0.95f, 1.10f); // suppressed during 250ms switch guard
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Mode-switch guard failed to suppress early pinch");
            DirectStep(true, t0, 0f, 1.30f);
            DirectStep(true, t0, 0.78f, 1.31f); // 0.78 < 0.84 raised threshold -> must NOT select (anti-false-trigger!)
            DirectStep(true, t0, 0.78f, 1.40f);
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Loose relaxed pinch (0.78) wrongly triggered selection");
            DirectStep(true, t0, 0f, 1.42f);
            DirectStep(true, t0, 0.92f, 1.44f);
            DirectStep(true, t0, 0.92f, 1.48f); // 40ms < 65ms debounce -> must NOT select yet
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Pinch debounce failed: triggered before 65ms");
            DirectStep(true, t0, 0.92f, 1.52f); // >= 65ms -> selects tower 0 directly!
            if ((int)selectedField.GetValue(game) != 1) throw new Exception("Direct on-building pinch failed to select tower 0");
            // Drag midway through empty air -> DragArc must activate (zero straight laser beam!).
            Vector3 midAir = Vector3.Lerp(t0, t1, 0.5f) + Vector3.up * 0.08f;
            DirectStep(true, midAir, 0.92f, 1.55f);
            var dragArc = (LineRenderer)dragArcField.GetValue(rightHandObj);
            if (!dragArc.gameObject.activeSelf) throw new Exception("Curved marching DragArc failed to appear during air drag");
            // Drag onto tower 1 and release -> dispatches immediately!
            DirectStep(true, t1, 0.92f, 1.59f);
            DirectStep(true, t1, 0.05f, 1.61f);
            DirectStep(true, t1, 0.05f, 1.66f);
            if (m1.Orders != 1 || m1.Flights.Count != 1) throw new Exception("Direct on-building drag-release dispatch failed");

            // 4. Verify authentic Courier soldier meshes in active flight.
            refresh.Invoke(game, new object[] { 0.05f });
            int soldierMeshes = 0;
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
                if (mf.sharedMesh != null && mf.sharedMesh.name.EndsWith("Courier")) soldierMeshes++;
            if (soldierMeshes == 0) throw new Exception("Expected authentic Courier soldier meshes in active flight");

            // 5. Release in empty air cancels drag cleanly (no misfired dispatch).
            load.Invoke(game, new object[] { 0 });
            refresh.Invoke(game, new object[] { 0f });
            var m0 = (MatchModel)modelField.GetValue(game);
            Vector3 h0 = TowerTouch(0);
            Vector3 emptyAir = board.position + Vector3.up * 0.24f;
            DirectStep(true, h0, 0f, 2.00f);
            DirectStep(true, h0, 0.95f, 2.02f);
            DirectStep(true, h0, 0.95f, 2.10f);
            if ((int)selectedField.GetValue(game) != 1) throw new Exception("Failed to select Windport tower 0");
            DirectStep(true, emptyAir, 0.95f, 2.14f);
            DirectStep(true, emptyAir, 0.05f, 2.16f);
            DirectStep(true, emptyAir, 0.05f, 2.22f);
            if (m0.Orders != 0 || (int)selectedField.GetValue(game) != 0)
                throw new Exception("Releasing pinch in empty air did not cleanly cancel drag");

            // 6. Left-hand tracking-loss mid-drag hides 3D hand rig IMMEDIATELY and cancels cleanly without misfiring dispatch.
            Vector3 h5 = TowerTouch(5);
            var leftRig = rigField.GetValue(leftHandObj);
            var pinchOrbField = leftHandObj.GetType().GetField("PinchOrb");
            DirectStep(false, h0, 0f, 2.50f);
            DirectStep(false, h0, 0f, 2.80f);
            if (!(bool)leftRig.GetType().GetProperty("ActiveInHierarchy").GetValue(leftRig))
                throw new Exception("Left 3D hand rig must be active when tracked");
            DirectStep(false, h0, 0.95f, 2.82f);
            DirectStep(false, h0, 0.95f, 2.90f);
            if ((int)selectedField.GetValue(game) != 1) throw new Exception("Left-hand direct pinch failed to select Windport tower 0");
            DirectStep(false, h5, 0.95f, 2.94f);
            setDirect.Invoke(game, new object[] { false, false, h5, Quaternion.identity, 0f, 2.96f });
            // Immediate frame-0 hide assertion when hand leaves tracking!
            if ((bool)leftRig.GetType().GetProperty("ActiveInHierarchy").GetValue(leftRig))
                throw new Exception("3D hand rig must hide IMMEDIATELY (activeInHierarchy==false) on tracking loss!");
            if (((GameObject)pinchOrbField.GetValue(leftHandObj)).activeSelf)
                throw new Exception("PinchOrb must hide immediately on tracking loss");
            if (m0.Orders != 0) throw new Exception("Brief optical tracking dropout misfired dispatch");
            setDirect.Invoke(game, new object[] { false, false, h5, Quaternion.identity, 0f, 3.05f }); // 0.09s <= 0.10s cancels cleanly!
            if (m0.Orders != 0 || (int)selectedField.GetValue(game) != 0)
                throw new Exception("Sustained optical tracking loss (<=0.10s) failed to cancel drag");
            string cancelNotice = (string)noticeField.GetValue(game);
            if (string.IsNullOrEmpty(cancelNotice) || !cancelNotice.Contains("跟踪丢失"))
                throw new Exception("Optical tracking loss did not show Chinese cancel notice");
            // Resume tracking -> 3D hand rig cleanly re-appears!
            DirectStep(false, h0, 0f, 3.15f);
            if (!(bool)leftRig.GetType().GetProperty("ActiveInHierarchy").GetValue(leftRig))
                throw new Exception("3D hand rig failed to re-appear when tracking resumed");
            setDirect.Invoke(game, new object[] { false, false, h0, Quaternion.identity, 0f, 3.20f });
            setDirect.Invoke(game, new object[] { false, false, h0, Quaternion.identity, 0f, 3.30f });

            // 7. 0.2.8 NO DIRECT POKE + PINCH-ONLY on HUD buttons, cards, mission cards & 3D Victory Medallion!
            float clk = 3.60f;
            void OpenFingerSweepMustNotTrigger(InteractiveTarget target, string label)
            {
                Vector3 away = board.position + Vector3.up * 0.25f;
                DirectStep(true, away, 0f, clk); clk += 0.05f;
                // Sweep extended index finger & loose open hand right through button/card/medallion center -> 0 triggers!
                Vector3 pokeCenter = target.transform.position - Vector3.up * 0.015f;
                DirectStep(true, pokeCenter, 0.00f, clk); clk += 0.05f;
                DirectStep(true, target.transform.position, 0.55f, clk); clk += 0.08f; // relaxed half-curled hand also 0 triggers!
                DirectStep(true, target.transform.position, 0.00f, clk); clk += 0.05f;
                // Verify hover highlight IS active while near target!
                var hovered = rightHandObj.GetType().GetField("Hover").GetValue(rightHandObj) as InteractiveTarget;
                if (hovered != target)
                    throw new Exception($"Hover highlight missing when open hand rests on {label}");
                DirectStep(true, away, 0f, clk); clk += 0.05f;
            }
            void PinchClick(InteractiveTarget target)
            {
                Vector3 away = board.position + Vector3.up * 0.25f;
                DirectStep(true, away, 0f, clk); clk += 0.16f;
                DirectStep(true, target.transform.position, 0f, clk); clk += 0.04f;
                DirectStep(true, target.transform.position, 0.95f, clk); clk += 0.08f;
                DirectStep(true, target.transform.position, 0.95f, clk); clk += 0.04f; // PinchDown triggers!
                DirectStep(true, target.transform.position, 0.04f, clk); clk += 0.05f;
                DirectStep(true, target.transform.position, 0.04f, clk); clk += 0.42f; // Release + button cooldown
            }
            // (a) Open finger sweeping/touching EVERY button & card MUST produce 0 triggers!
            OpenFingerSweepMustNotTrigger(FindButton("map"), "选关");
            if ((bool)menuField.GetValue(game)) throw new Exception("Direct poke must NOT open 选关 menu!");
            OpenFingerSweepMustNotTrigger(FindButton("pause"), "暂停");
            if ((bool)pausedField.GetValue(game)) throw new Exception("Direct poke must NOT trigger 暂停!");
            OpenFingerSweepMustNotTrigger(FindButton("next"), "下一关");
            if (((MatchModel)modelField.GetValue(game)).Mission != 0) throw new Exception("Direct poke must NOT trigger 下一关!");
            var card0Before = Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(), t => t.Kind == InteractiveKind.Card && t.Index == 0);
            OpenFingerSweepMustNotTrigger(card0Before, "Card 0");
            if ((bool)rightHandObj.GetType().GetField("CardDragging").GetValue(rightHandObj))
                throw new Exception("Direct poke must NOT grab tabletop card!");
            // (b) Explicit Pinch triggers all HUD buttons & mission cards cleanly!
            PinchClick(FindButton("map"));
            if (!(bool)menuField.GetValue(game)) throw new Exception("Pinch on 选关 failed to open menu");
            // Open finger sweep over mission card 2 MUST NOT load mission 2!
            OpenFingerSweepMustNotTrigger(FindMissionCard(2), "Mission 2 Card");
            if (!(bool)menuField.GetValue(game) || ((MatchModel)modelField.GetValue(game)).Mission != 0)
                throw new Exception("Direct poke on Mission 2 card must NOT load mission!");
            // Explicit Pinch on mission card 2 loads mission 2!
            PinchClick(FindMissionCard(2));
            if ((bool)menuField.GetValue(game)) throw new Exception("Pinch on mission 2 card failed to close menu");
            if (((MatchModel)modelField.GetValue(game)).Mission != 2) throw new Exception("Pinch loaded wrong mission");
            PinchClick(FindButton("pause"));
            if (!(bool)pausedField.GetValue(game)) throw new Exception("Pinch on 暂停 failed");
            PinchClick(FindButton("pause"));
            if ((bool)pausedField.GetValue(game)) throw new Exception("Pinch on 继续 failed");
            PinchClick(FindButton("reset"));
            if (((MatchModel)modelField.GetValue(game)).Time != 0f) throw new Exception("Pinch on 重开 failed");

            // 8. Two-hand empty-space pinch moves and scales the tabletop!
            Vector3 emptyL = board.position + new Vector3(-0.18f, 0.24f, -0.05f);
            Vector3 emptyR = board.position + new Vector3(0.18f, 0.24f, -0.05f);
            Vector3 preGrabPos = board.position;
            float preGrabScale = board.localScale.x;
            DirectStep(false, emptyL, 0f, clk); DirectStep(true, emptyR, 0f, clk); clk += 0.30f;
            DirectStep(false, emptyL, 0.95f, clk); DirectStep(true, emptyR, 0.95f, clk); clk += 0.08f;
            DirectStep(false, emptyL, 0.95f, clk); DirectStep(true, emptyR, 0.95f, clk); clk += 0.04f;
            if (!(bool)grabbingField.GetValue(game)) throw new Exception("Two-hand empty-space pinch failed to enter tabletop grab");
            DirectStep(false, emptyL + new Vector3(-0.08f, 0.07f, 0f), 0.95f, clk);
            DirectStep(true, emptyR + new Vector3(0.08f, 0.07f, 0f), 0.95f, clk); clk += 0.04f;
            if (Vector3.Distance(board.position, preGrabPos) < 0.04f || board.localScale.x <= preGrabScale * 1.15f)
                throw new Exception("Two-hand empty-space pinch failed to move/scale tabletop");
            Vector3 userMovedPos = board.position;
            // Verify auto-alignment NEVER overrides user's manually dragged tabletop!
            stepXr.Invoke(game, new object[] { 0.05f, true, new Vector3(0f, 1.80f, 0f), 45f, 0f });
            if (Vector3.Distance(board.position, userMovedPos) > 0.001f)
                throw new Exception("Auto-alignment wrongly overrode manually moved tabletop!");
            DirectStep(false, emptyL, 0f, clk); DirectStep(true, emptyR, 0f, clk); clk += 0.06f;
            DirectStep(false, emptyL, 0f, clk); DirectStep(true, emptyR, 0f, clk); clk += 0.18f;
            if ((bool)grabbingField.GetValue(game)) throw new Exception("Releasing two-hand empty pinch failed to exit grab");

            // 8b. Verify 0.2.4 Monarch features: One-Stroke Multi-Tower Rally, Friendly Self-Reinforce Rally, Empty-Air Multi Cancel,
            // Capture Inspire Buff, Swarm Size Scaling, Critical Danger Red Alert, Mid-Air Clash, Smart Window/Focus AI, and 3D Medallion Pinch-Only!
            load.Invoke(game, new object[] { 2 });
            refresh.Invoke(game, new object[] { 0f });
            var m2 = (MatchModel)modelField.GetValue(game);
            Vector3 m2t0 = TowerTouch(0);
            Vector3 m2t1 = TowerTouch(1);
            Vector3 m2t3 = TowerTouch(3);
            Vector3 emptyAir2 = board.position + Vector3.up * 0.24f;
            // Release left optical hand first
            setDirect.Invoke(game, new object[] { false, false, emptyL, Quaternion.identity, 0f, clk + 0.01f });
            setDirect.Invoke(game, new object[] { false, false, emptyL, Quaternion.identity, 0f, clk + 0.12f });
            clk += 0.30f;
            // (a) One-stroke rally: pinch tower 0 -> sweep tower 1 -> drag to enemy tower 3 -> release dispatches BOTH simultaneously!
            DirectStep(true, m2t0, 0f, clk); clk += 0.05f;
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.08f;
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.04f;
            if ((int)selectedField.GetValue(game) != (1 << 0)) throw new Exception("Monarch rally failed to select initial tower 0");
            DirectStep(true, m2t1, 0.95f, clk); clk += 0.04f;
            if ((int)selectedField.GetValue(game) != ((1 << 0) | (1 << 1))) throw new Exception("One-stroke sweep failed to rally tower 1");
            DirectStep(true, m2t3, 0.95f, clk); clk += 0.04f;
            DirectStep(true, m2t3, 0.04f, clk); clk += 0.06f;
            DirectStep(true, m2t3, 0.04f, clk); clk += 0.18f;
            if (m2.Orders != 2 || m2.Flights.Count != 2) throw new Exception("One-stroke multi-tower rally failed to dispatch both towers simultaneously");

            // (b) One-stroke multi-rally released on friendly tower reinforces it; released in empty air cancels cleanly!
            load.Invoke(game, new object[] { 2 });
            refresh.Invoke(game, new object[] { 0f });
            var m2b = (MatchModel)modelField.GetValue(game);
            DirectStep(true, m2t0, 0f, clk); clk += 0.04f;
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.08f;
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.04f;
            DirectStep(true, m2t1, 0.95f, clk); clk += 0.04f; // rallied {0, 1}
            DirectStep(true, emptyAir2, 0.95f, clk); clk += 0.04f;
            DirectStep(true, emptyAir2, 0.04f, clk); clk += 0.06f;
            DirectStep(true, emptyAir2, 0.04f, clk); clk += 0.18f;
            if (m2b.Orders != 0 || (int)selectedField.GetValue(game) != 0) throw new Exception("One-stroke multi-rally release in empty air did not cancel cleanly");
            // Now rally {0, 1} and release ON friendly tower 1 -> tower 0 reinforces tower 1!
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.08f;
            DirectStep(true, m2t0, 0.95f, clk); clk += 0.04f;
            DirectStep(true, m2t1, 0.95f, clk); clk += 0.04f;
            DirectStep(true, m2t1, 0.04f, clk); clk += 0.06f;
            DirectStep(true, m2t1, 0.04f, clk); clk += 0.18f;
            if (m2b.Orders != 1 || m2b.Flights.Count != 1 || m2b.Flights[0].From != 0 || m2b.Flights[0].To != 1)
                throw new Exception("One-stroke multi-rally release on friendly tower failed to reinforce it");

            // (c) Verify SquadSize swarm density scaling (3 / 5 / 7 / 9 soldiers) & capture InspireUntil buff.
            var squadSizeMethod = typeof(SkyrelayGame).GetMethod("SquadSize", BindingFlags.Static | BindingFlags.NonPublic);
            if ((int)squadSizeMethod.Invoke(null, new object[] { 3 }) != 3 ||
                (int)squadSizeMethod.Invoke(null, new object[] { 8 }) != 5 ||
                (int)squadSizeMethod.Invoke(null, new object[] { 18 }) != 7 ||
                (int)squadSizeMethod.Invoke(null, new object[] { 26 }) != 9)
                throw new Exception("Troop swarm formation scaling (3/5/7/9) mismatch");

            // Capture InspireUntil morale boost check + 3D Victory Medallion NO-POKE & PINCH-ONLY -> advances to next stage!
            load.Invoke(game, new object[] { 1 });
            refresh.Invoke(game, new object[] { 0f });
            var mInsp = (MatchModel)modelField.GetValue(game);
            mInsp.Send(0, 1, 1);
            mInsp.Tick(6.5f);
            if (mInsp.State != MatchState.Won || mInsp.Towers[1].InspireUntil <= mInsp.Time - 4.1f)
                throw new Exception("Tutorial capture failed to grant victory or InspireUntil morale buff");
            refresh.Invoke(game, new object[] { 0.4f });
            var medRoot = (GameObject)typeof(SkyrelayGame).GetField("medallionRoot", flags).GetValue(game);
            if (medRoot == null || !medRoot.activeInHierarchy) throw new Exception("3D Victory Medallion failed to appear on win");
            OpenFingerSweepMustNotTrigger(medRoot.GetComponent<InteractiveTarget>(), "3D Victory Medallion");
            if (((MatchModel)modelField.GetValue(game)).Mission != 1)
                throw new Exception("Direct poke on 3D Victory Medallion must NOT advance mission!");
            PinchClick(medRoot.GetComponent<InteractiveTarget>());
            if (((MatchModel)modelField.GetValue(game)).Mission != 2) throw new Exception("Pinch on 3D Victory Medallion failed to enter next mission");

            // (d) Mid-air head-on troop clash on same lane + Critical Danger red alert check!
            load.Invoke(game, new object[] { 2 });
            refresh.Invoke(game, new object[] { 0f });
            var mClash = (MatchModel)modelField.GetValue(game);
            mClash.Towers[0].Units = 20;
            mClash.Towers[3].Units = 12;
            mClash.Send(0, 3, 1);
            mClash.Send(3, 0, 2);
            bool sawClash = false;
            for (int step = 0; step < 30; step++)
            {
                mClash.Tick(0.1f);
                if (mClash.Flights.Exists(f => f.Clash != null)) { sawClash = true; break; }
            }
            if (!sawClash) throw new Exception("Head-on flights on same lane failed to engage mid-air clash");
            mClash.Tick(1.2f);
            if (mClash.Flights.Count != 1 || mClash.Flights[0].Side != 1 || mClash.Flights[0].Units != 4)
                throw new Exception("Mid-air clash survivor math mismatch");

            // Critical danger alert when heavy red wave rushes weak blue tower:
            var mCrit = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mCrit.Towers[0].Units = 4;
            mCrit.Towers[3].Units = 24;
            mCrit.Send(3, 0, 2);
            modelField.SetValue(game, mCrit);
            refresh.Invoke(game, new object[] { 0.05f });
            var viewsList = (System.Collections.IList)typeof(SkyrelayGame).GetField("towerViews", flags).GetValue(game);
            bool critFlag = (bool)viewsList[0].GetType().GetField("CriticalDanger").GetValue(viewsList[0]);
            if (!critFlag) throw new Exception("CriticalDanger red alert failed to trigger on threatened weak player tower");

            // (e) Smart AI checks: Captain punishes recently emptied player tower & coordinates two-tower focus fire!
            var aiWin = new MatchModel(3, Difficulty.Captain) { State = MatchState.Playing };
            aiWin.Towers[0].Owner = 1; aiWin.Towers[0].Units = 16; // player tower 0
            aiWin.Towers[1].Owner = 1; aiWin.Towers[1].Units = 30; // strong player tower 1
            aiWin.Towers[2].Owner = 2; aiWin.Towers[2].Units = 20;
            aiWin.Towers[3].Owner = 2; aiWin.Towers[3].Units = 20;
            aiWin.Send(0, 1, 1); // player empties tower 0 (now 8 units, just dispatched!)
            aiWin.Tick(1.1f);
            if (!aiWin.Flights.Exists(f => f.Side == 2 && f.To == 0))
                throw new Exception("Captain AI failed to punish player's recently emptied frontline tower");
            // Two-tower focus fire on Captain when single tower is insufficient (defenders=18, each red sends 11 -> 22 > 18):
            var aiFocus = new MatchModel(3, Difficulty.Captain) { State = MatchState.Playing };
            aiFocus.Towers[0].Owner = 1; aiFocus.Towers[0].Units = 16; aiFocus.Towers[0].Dispatches = 0;
            aiFocus.Towers[1].Owner = 1; aiFocus.Towers[1].Units = 44;
            aiFocus.Towers[2].Owner = 2; aiFocus.Towers[2].Units = 24;
            aiFocus.Towers[3].Owner = 2; aiFocus.Towers[3].Units = 24;
            aiFocus.Tick(1.1f);
            if (aiFocus.Flights.FindAll(f => f.Side == 2 && f.To == 0).Count < 2)
                throw new Exception("Captain AI failed to trigger two-tower coordinated focus fire");

            // 8c. Verify 0.2.5 Decree & Celestial Cards:
            // (1) Unique 3-card opening draw for both sides (and 0 enemy cards in Tutorial Mission 1).
            var mDraw0 = new MatchModel(0, Difficulty.Captain);
            if (mDraw0.PlayerHand.Count != 3 || new System.Collections.Generic.HashSet<CardKind>(mDraw0.PlayerHand).Count != 3)
                throw new Exception("Player did not draw 3 unique cards on Windport");
            if (mDraw0.EnemyHand.Count != 3 || new System.Collections.Generic.HashSet<CardKind>(mDraw0.EnemyHand).Count != 3)
                throw new Exception("Enemy did not draw 3 unique cards on Windport");
            var mDraw1 = new MatchModel(1, Difficulty.Captain);
            if (mDraw1.PlayerHand.Count != 3 || mDraw1.EnemyHand.Count != 0)
                throw new Exception("Tutorial Mission 1 must give Player 3 cards and Enemy 0 cards");

            // (2) Verify all 6 card numerical & state effects!
            var cfg = SkyrelayBalance.Current;
            var mFx = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mFx.Towers[0].Units = 12; mFx.Towers[1].Units = 14; mFx.Towers[3].Units = 20;
            mFx.TestSetHands(new[] { CardKind.Conscript, CardKind.ForcedMarch, CardKind.IronWall }, new CardKind[0], 99f);
            // Conscript (+8 units)
            if (!mFx.CastCard(1, 0, 0) || mFx.Towers[0].Units != 12 + cfg.ConscriptUnits)
                throw new Exception("Conscript card did not add expected ConscriptUnits");
            // ForcedMarch (+70% speed)
            if (!mFx.CastCard(1, 0, -1) || !mFx.IsForcedMarchActive(1))
                throw new Exception("ForcedMarch card did not activate global speed buff");
            mFx.Send(1, 3, 1);
            float baseDur = mFx.Flights[0].Duration;
            mFx.Tick(0.5f);
            if (mFx.Flights[0].Progress <= (0.5f / baseDur) * 1.45f)
                throw new Exception("ForcedMarch did not accelerate friendly flight speed");
            // IronWall (50% siege damage reduction & growth boost)
            if (!mFx.CastCard(1, 0, 0) || mFx.Towers[0].IronWallUntil <= mFx.Time)
                throw new Exception("IronWall card did not activate shield buff");
            if (mFx.PlayerHand.Count != 0) throw new Exception("Player hand did not exhaust to 0 after 3 cards");
            // Verify IronWall reduces incoming siege attack power by 50%:
            var mWall = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mWall.Towers[0].Units = 14; mWall.Towers[3].Units = 20;
            mWall.TestSetHands(new[] { CardKind.IronWall }, new CardKind[0], 99f);
            mWall.CastCard(1, 0, 0);
            mWall.Send(3, 0, 2); // 10 enemy units -> under 50% IronWall reduction, attack power = 5!
            mWall.Tick(4f);
            if (mWall.ReadFront(0).Attack != 5)
                throw new Exception($"IronWall failed to halve siege damage (got attack={mWall.ReadFront(0).Attack})");

            // Celestial 3 cards: Skyfire, FrostSeal, Thunderstorm
            var mCel = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mCel.Towers[0].Units = 20; mCel.Towers[3].Units = 20;
            mCel.TestSetHands(new[] { CardKind.Skyfire, CardKind.FrostSeal, CardKind.Thunderstorm }, new CardKind[0], 99f);
            mCel.Send(3, 0, 2); // enemy sends 10 -> towers[3] now has 10, enemy flight near tower 3!
            mCel.Tick(0.25f);
            int beforeT3 = mCel.Towers[3].Units;
            int beforeFl = mCel.Flights[0].Units;
            if (!mCel.CastCard(1, 0, 3) || mCel.Towers[3].Units > beforeT3 - cfg.SkyfireMinDamage)
                throw new Exception("Skyfire failed to damage target tower");
            if (mCel.Flights.Count > 0 && mCel.Flights[0].Units >= beforeFl)
                throw new Exception("Skyfire failed to scorch nearby airborne enemy flight");
            // FrostSeal stops growth and blocks dispatch
            if (!mCel.CastCard(1, 0, 3) || mCel.Towers[3].FrozenUntil <= mCel.Time || mCel.CanDispatch(3, 2))
                throw new Exception("FrostSeal failed to freeze enemy tower dispatch");
            int frozenUnits = mCel.Towers[3].Units;
            mCel.Tick(2.0f);
            if (mCel.Towers[3].Units != frozenUnits)
                throw new Exception("FrostSeal failed to halt enemy tower growth");
            // Thunderstorm slows enemy flights and applies lightning tick damage
            var mStorm = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mStorm.Towers[3].Units = 20;
            mStorm.TestSetHands(new[] { CardKind.Thunderstorm }, new CardKind[0], 99f);
            mStorm.Send(3, 0, 2);
            float eDur = mStorm.Flights[0].Duration;
            mStorm.CastCard(1, 0, -1);
            mStorm.Tick(1.6f);
            if (mStorm.Flights.Count == 0 || mStorm.Flights[0].Progress >= (1.6f / eDur) * 0.72f)
                throw new Exception("Thunderstorm failed to slow enemy flight");
            if (mStorm.Flights[0].Units >= 10)
                throw new Exception("Thunderstorm failed to deal lightning attrition damage");

            // (3) Bare-hand physical card drag-and-drop: empty-air release cancels without consuming; valid release casts 3->2->1->0!
            load.Invoke(game, new object[] { 2 });
            var mDragCard = (MatchModel)modelField.GetValue(game);
            mDragCard.TestSetHands(
                new[] { CardKind.Skyfire, CardKind.ForcedMarch, CardKind.Conscript },
                new[] { CardKind.IronWall, CardKind.Skyfire, CardKind.FrostSeal },
                0.5f);
            refresh.Invoke(game, new object[] { 0.02f });
            InteractiveTarget FindCard(int slot) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Card && t.Index == slot);
            Vector3 c0Pos = FindCard(0).transform.position;
            Vector3 t3Touch = TowerTouch(3);
            Vector3 t0Touch = TowerTouch(0);
            Vector3 globalDrop = board.position + board.up * 0.04f;
            // Drag Skyfire into empty air -> release MUST cancel without consuming!
            DirectStep(true, c0Pos, 0f, clk); clk += 0.16f;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.08f;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.04f; // grabbed card 0
            DirectStep(true, emptyAir2, 0.95f, clk); clk += 0.04f;
            DirectStep(true, emptyAir2, 0.04f, clk); clk += 0.06f;
            DirectStep(true, emptyAir2, 0.04f, clk); clk += 0.18f;
            if (mDragCard.PlayerHand.Count != 3) throw new Exception("Dropping targeted card in empty air wrongly consumed card");
            // Drag Skyfire onto enemy tower 3 -> casts! (3 -> 2)
            c0Pos = FindCard(0).transform.position;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.08f;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.04f;
            DirectStep(true, t3Touch, 0.95f, clk); clk += 0.04f;
            DirectStep(true, t3Touch, 0.04f, clk); clk += 0.06f;
            DirectStep(true, t3Touch, 0.04f, clk); clk += 0.18f;
            if (mDragCard.PlayerHand.Count != 2) throw new Exception("Bare-hand Skyfire drag-cast failed (expected 2 cards left)");
            // Drag ForcedMarch (now slot 0) into battlefield center -> casts globally! (2 -> 1)
            c0Pos = FindCard(0).transform.position;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.08f;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.04f;
            DirectStep(true, globalDrop, 0.95f, clk); clk += 0.04f;
            DirectStep(true, globalDrop, 0.04f, clk); clk += 0.06f;
            DirectStep(true, globalDrop, 0.04f, clk); clk += 0.18f;
            if (mDragCard.PlayerHand.Count != 1 || !mDragCard.IsForcedMarchActive(1))
                throw new Exception("Bare-hand ForcedMarch global drag-cast failed (expected 1 card left)");
            // Drag Conscript (now slot 0) onto friendly blue tower 0 -> casts! (1 -> 0)
            c0Pos = FindCard(0).transform.position;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.08f;
            DirectStep(true, c0Pos, 0.95f, clk); clk += 0.04f;
            DirectStep(true, t0Touch, 0.95f, clk); clk += 0.04f;
            DirectStep(true, t0Touch, 0.04f, clk); clk += 0.06f;
            DirectStep(true, t0Touch, 0.04f, clk); clk += 0.18f;
            if (mDragCard.PlayerHand.Count != 0) throw new Exception("Bare-hand Conscript drag-cast failed (expected 0 cards left)");

            // (4) Enemy Monarch AI casts a card and EnemyCardsRemaining decrements 3 -> 2!
            mDragCard.Towers[0].Units = 24;
            mDragCard.Tick(0.75f);
            refresh.Invoke(game, new object[] { 0.05f });
            if (mDragCard.EnemyCardsRemaining != 2)
                throw new Exception($"Enemy Monarch AI failed to cast card (remaining={mDragCard.EnemyCardsRemaining})");

            // 8d. Verify 0.2.6 Card Boundary, State-Machine Safety, Mission Reset Cleanup & Multi-Mission Balance Stress!
            VerifyGameplayStressAndBoundaries(game, load, refresh, setDirect, setController, modelField, flags, ref clk);

            // 9. Restore desktop layout and verify Optical -> Controller switch hides 3D hand rig, prevents phantom click, and preserves controller gameplay.
            setDirect.Invoke(game, new object[] { false, false, emptyL, Quaternion.identity, 0f, clk + 0.01f });
            setDirect.Invoke(game, new object[] { false, false, emptyL, Quaternion.identity, 0f, clk + 0.30f });
            board.position = origBoardPos;
            board.rotation = origBoardRot;
            board.localScale = origBoardScale;
            typeof(SkyrelayGame).GetField("giantTabletop", flags).SetValue(game, false);
            applyHud.Invoke(game, new object[] { false });
            clk += 0.35f;
            load.Invoke(game, new object[] { 1 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();
            var mc = (MatchModel)modelField.GetValue(game);
            Vector3 rightOrigin = new Vector3(0.22f, 1.38f, 0.48f);
            Vector3 leftOrigin = new Vector3(-0.22f, 1.38f, 0.48f);
            Vector3 AimPos(InteractiveTarget target)
            {
                var label = target.GetComponentInChildren<BillboardText>();
                return label ? label.transform.position : target.transform.position;
            }
            Vector3 c0 = AimPos(FindTower(0));
            Vector3 c1 = AimPos(FindTower(1));
            Quaternion rot0 = Quaternion.LookRotation((c0 - rightOrigin).normalized, Vector3.up);
            Quaternion rot1 = Quaternion.LookRotation((c1 - rightOrigin).normalized, Vector3.up);
            // Switch from active optical right hand straight to controller with trigger held -> hides 3D hand rig & suppresses phantom click!
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, true, false, false, clk }); clk += 0.05f;
            if ((bool)rightRig.GetType().GetProperty("Visible").GetValue(rightRig))
                throw new Exception("3D hand rig must hide when switching back to controller");
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Hand->Controller switch failed to prevent phantom trigger");
            // After guard expires, normal controller trigger drag + two-hand grip work identically.
            clk += 0.30f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, false, false, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, true, false, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot1, false, false, false, clk }); clk += 0.02f;
            if (mc.Orders != 1) throw new Exception("Controller drag-dispatch regression detected");
            Vector3 beforeBoardPos = board.position;
            setController.Invoke(game, new object[] { false, true, leftOrigin, Quaternion.identity, false, true, false, clk });
            setController.Invoke(game, new object[] { true, true, rightOrigin, Quaternion.identity, false, true, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { false, true, leftOrigin + Vector3.up * 0.1f, Quaternion.identity, false, true, false, clk });
            setController.Invoke(game, new object[] { true, true, rightOrigin + Vector3.up * 0.1f, Quaternion.identity, false, true, false, clk }); clk += 0.02f;
            if (Vector3.Distance(board.position, beforeBoardPos) < 0.05f) throw new Exception("Controller two-hand grip board grab regression");
            setController.Invoke(game, new object[] { false, false, leftOrigin, Quaternion.identity, false, false, false, clk });
            setController.Invoke(game, new object[] { true, false, rightOrigin, Quaternion.identity, false, false, false, clk });
            board.position = origBoardPos;
            board.rotation = origBoardRot;
            board.localScale = origBoardScale;
            clearTime.Invoke(game, null);
            Debug.Log($"All Giant-Mode 0.2.8 ergonomics (height calibration, max reach {maxTowerReach:F2}m), 26-joint 3D hand, immediate tracking-loss hide, zero-beam, pinch-only (zero direct poke), anti-false-trigger, one-stroke rally, card drag-cast, two-hand pinch grab, controller-switch, soldier-mesh, and Chinese glyph checks PASSED.");
        }

        static void VerifyGameplayStressAndBoundaries(
            SkyrelayGame game,
            MethodInfo load,
            MethodInfo refresh,
            MethodInfo setDirect,
            MethodInfo setController,
            FieldInfo modelField,
            BindingFlags flags,
            ref float clk)
        {
            var cfg = SkyrelayBalance.Current;

            // (a) Skyfire on 1-unit tower never produces negative units.
            var mZero = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mZero.Towers[3].Units = 1;
            mZero.TestSetHands(new[] { CardKind.Skyfire }, new CardKind[0], 99f);
            if (!mZero.CastCard(1, 0, 3) || mZero.Towers[3].Units != 0)
                throw new Exception($"Skyfire boundary failed on 1-unit tower (units={mZero.Towers[3].Units})");

            // (b) FrostSeal expires cleanly & restores growth/dispatch; capturing frozen/ironwall tower clears buffs immediately!
            var mFreeze = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mFreeze.Towers[0].Units = 30;
            mFreeze.Towers[3].Units = 10;
            mFreeze.TestSetHands(new[] { CardKind.FrostSeal }, new[] { CardKind.IronWall }, 99f);
            mFreeze.CastCard(1, 0, 3);
            mFreeze.CastCard(2, 0, 3);
            if (mFreeze.Towers[3].FrozenUntil <= mFreeze.Time || mFreeze.Towers[3].IronWallUntil <= mFreeze.Time)
                throw new Exception("FrostSeal/IronWall setup failed");
            // Wait past expiry on a clone check first
            var mExpire = new MatchModel(2, Difficulty.Captain) { State = MatchState.Playing };
            mExpire.Towers[3].Units = 12;
            mExpire.TestSetHands(new[] { CardKind.FrostSeal }, new CardKind[0], 99f);
            mExpire.CastCard(1, 0, 3);
            mExpire.Tick(cfg.FrostSealDuration + 0.35f);
            if (mExpire.Towers[3].FrozenUntil > mExpire.Time || !mExpire.CanDispatch(3, 2))
                throw new Exception("FrostSeal failed to restore dispatch after expiry");
            int afterUnfreeze = mExpire.Towers[3].Units;
            mExpire.Tick(2.5f);
            if (mExpire.Towers[3].Units <= afterUnfreeze)
                throw new Exception("FrostSeal failed to restore tower growth after expiry");
            // Capturing frozen+ironwall tower clears both effects!
            mFreeze.Towers[0].Units = 40;
            mFreeze.Towers[2].Units = 0;
            mFreeze.Towers[3].Units = 4;
            mFreeze.Send(0, 3, 1); // 20 blue units (10 effective under IronWall) capture 4-unit red tower
            for (int step = 0; step < 80 && mFreeze.Towers[3].Owner != 1; step++) mFreeze.Tick(0.1f);
            if (mFreeze.Towers[3].Owner != 1)
                throw new Exception($"Expected player capture of frozen tower (owner={mFreeze.Towers[3].Owner}, units={mFreeze.Towers[3].Units}, flights={mFreeze.Flights.Count})");
            if (mFreeze.Towers[3].FrozenUntil > 0f || mFreeze.Towers[3].IronWallUntil > 0f)
                throw new Exception("Capturing frozen/IronWall tower leaked defender status onto new owner");

            // (c) Mid-card-drag tracking loss immediately hides 3D hand rig & safely cancels within <=0.10s without consuming card!
            load.Invoke(game, new object[] { 2 });
            var mSafe = (MatchModel)modelField.GetValue(game);
            mSafe.TestSetHands(new[] { CardKind.Skyfire, CardKind.IronWall }, new[] { CardKind.Thunderstorm }, 99f);
            refresh.Invoke(game, new object[] { 0.02f });
            InteractiveTarget Card0() => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Card && t.Index == 0);
            var rightHandObj2 = typeof(SkyrelayGame).GetField("rightHand", flags).GetValue(game);
            var rightRig2 = rightHandObj2.GetType().GetField("Rig").GetValue(rightHandObj2);
            Vector3 cPos = Card0().transform.position;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0f, clk }); clk += 0.30f;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0.96f, clk }); clk += 0.08f;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0.96f, clk }); clk += 0.04f;
            if (!(bool)rightHandObj2.GetType().GetField("CardDragging").GetValue(rightHandObj2))
                throw new Exception("Failed to grab card before tracking-loss test");
            // Frame 0 of tracking loss: 3D hand model MUST disappear immediately!
            setDirect.Invoke(game, new object[] { true, false, cPos, Quaternion.identity, 0f, clk });
            if ((bool)rightRig2.GetType().GetProperty("ActiveInHierarchy").GetValue(rightRig2))
                throw new Exception("3D hand rig stayed visible on frame 0 of tracking loss while holding card!");
            // After 0.09s (<= 0.10s): held card safely snaps back without consuming!
            clk += 0.09f;
            setDirect.Invoke(game, new object[] { true, false, cPos, Quaternion.identity, 0f, clk }); clk += 0.04f;
            refresh.Invoke(game, new object[] { 0.02f });
            if ((bool)rightHandObj2.GetType().GetField("CardDragging").GetValue(rightHandObj2))
                throw new Exception("Held card did not snap back within 0.10s of tracking loss");
            if (mSafe.PlayerHand.Count != 2) throw new Exception("Tracking loss during card drag wrongly consumed card");
            // Re-grab card then switch immediately to controller -> cancels cleanly, still 2 cards!
            cPos = Card0().transform.position;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0f, clk }); clk += 0.30f;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0.96f, clk }); clk += 0.08f;
            setDirect.Invoke(game, new object[] { true, true, cPos, Quaternion.identity, 0.96f, clk }); clk += 0.04f;
            setController.Invoke(game, new object[] { true, true, new Vector3(0.2f, 1.4f, 0.4f), Quaternion.identity, false, false, false, clk }); clk += 0.04f;
            refresh.Invoke(game, new object[] { 0.02f });
            if (mSafe.PlayerHand.Count != 2) throw new Exception("Controller switch during card drag wrongly consumed card");
            setController.Invoke(game, new object[] { true, false, Vector3.zero, Quaternion.identity, false, false, false, clk }); clk += 0.30f;
            // Re-enter optical mode cleanly so subsequent Optical -> Controller switch test starts from active optical hand.
            setDirect.Invoke(game, new object[] { true, true, cPos + Vector3.up * 0.12f, Quaternion.identity, 0f, clk }); clk += 0.30f;

            // (d) Mission switch/reload cleans 100% of card FX, flip reveals, target/global rings, and tower shake!
            mSafe.CastCard(2, 0, -1); // Trigger enemy flip reveal
            refresh.Invoke(game, new object[] { 0.05f });
            load.Invoke(game, new object[] { 0 });
            refresh.Invoke(game, new object[] { 0.02f });
            bool revealActive = (bool)typeof(SkyrelayGame).GetField("enemyRevealActive", flags).GetValue(game);
            var targetRing = (LineRenderer)typeof(SkyrelayGame).GetField("cardTargetRing", flags).GetValue(game);
            var globalRing = (LineRenderer)typeof(SkyrelayGame).GetField("cardGlobalRing", flags).GetValue(game);
            if (revealActive || (targetRing != null && targetRing.gameObject.activeSelf) || (globalRing != null && globalRing.gameObject.activeSelf))
                throw new Exception("LoadMission failed to clear residual card reveal or rings");

            // (e) Multi-mission / multi-difficulty full-match stress & balance simulation!
            int[] testMissions = { 0, 1, 2, 6, 11, 15, 19, 22 };
            Difficulty[] testDiffs = { Difficulty.Scout, Difficulty.Captain, Difficulty.Admiral };
            int totalMatches = 0, wins = 0, losses = 0, stalemates = 0;
            float maxDuration = 0f;
            string summary = "";

            foreach (int lv in testMissions)
            {
                foreach (Difficulty diff in testDiffs)
                {
                    var m = new MatchModel(lv, diff, tactical: true);
                    float nextAction = 0.25f;
                    float nextCard = 4.0f;
                    const float step = 0.25f;
                    const float maxTime = 150f;
                    while (m.Time < maxTime && (m.State == MatchState.Ready || m.State == MatchState.Playing))
                    {
                        if (m.Time >= nextAction || m.State == MatchState.Ready)
                        {
                            // Smart player bot: reinforce threatened owned towers or rally against best target.
                            int bestTarget = -1, bestMask = 0;
                            float bestScore = float.NegativeInfinity;
                            for (int ti = 0; ti < m.Towers.Count; ti++)
                            {
                                var t = m.Towers[ti];
                                var front = m.ReadFront(ti);
                                bool own = t.Owner == 1;
                                bool reliefSite = m.Goal.Type == Objective.Relief && ti == m.Goal.Site;
                                if (own && front.Incoming == 0 && t.SiegeUntil <= 0f && !reliefSite) continue;
                                int mask = 0, cnt = 0;
                                for (int fi = 0; fi < m.Towers.Count; fi++)
                                {
                                    if (fi == ti || !m.CanDispatch(fi, 1) || m.Path(fi, ti).blocked) continue;
                                    if (m.Towers[fi].Units < (m.State == MatchState.Ready ? 2 : 6)) continue;
                                    mask |= 1 << fi;
                                    if (++cnt >= 3) break;
                                }
                                if (mask == 0) continue;
                                var plan = m.PreviewGroup(mask, ti, 1, front.Deadline);
                                if (plan.Routes == 0 || plan.Arriving <= 0) continue;
                                float score = own
                                    ? 110f + front.Incoming * 4f - plan.Duration * 4f
                                    : (plan.Power - t.Units) * 3.5f + (ti == m.Goal.Site ? 28f : 0f) + (t.Owner == 0 ? 10f : 6f) - plan.Duration * 2.2f;
                                if (score > bestScore) { bestScore = score; bestTarget = ti; bestMask = mask; }
                            }
                            if (bestTarget >= 0 && (bestScore > -6f || m.State == MatchState.Ready))
                                m.SendGroup(bestMask, bestTarget, 1);
                            nextAction = m.Time + 1.35f;
                        }
                        if (m.State == MatchState.Playing && m.Time >= nextCard && m.PlayerHand.Count > 0)
                        {
                            CardKind k = m.PlayerHand[0];
                            int tgt = -1;
                            if (k == CardKind.Conscript || k == CardKind.IronWall)
                                tgt = m.Towers.FindIndex(t => t.Owner == 1);
                            else if (k == CardKind.Skyfire || k == CardKind.FrostSeal)
                                tgt = m.Towers.FindIndex(t => t.Owner > 1);
                            if (m.CastCard(1, 0, tgt))
                            {
                                nextCard = m.Time + 9.0f;
                            }
                        }
                        m.Tick(step);
                        foreach (var tw in m.Towers)
                            if (tw.Units < 0) throw new Exception($"Negative units on M{lv} {diff} T{tw.Index}");
                        foreach (var fl in m.Flights)
                            if (fl.Units <= 0 || float.IsNaN(fl.Progress)) throw new Exception($"Corrupt flight on M{lv} {diff}");
                    }
                    totalMatches++;
                    if (m.Time > maxDuration) maxDuration = m.Time;
                    if (m.State == MatchState.Won) wins++;
                    else if (m.State == MatchState.Lost)
                    {
                        losses++;
                        if (m.Time < 4.0f) throw new Exception($"Instant blowout loss ({m.Time:F1}s) on M{lv} {diff}");
                    }
                    else stalemates++;
                    if (lv == 1 && m.State != MatchState.Won)
                        throw new Exception($"Tutorial Mission 1 failed on {diff} (state={m.State}, t={m.Time:F1}s)");
                    summary += $"M{lv}/{diff}:{m.State}({m.Time:F0}s) ";
                }
            }
            Debug.Log($"Gameplay stress ({totalMatches} matches): wins={wins}, losses={losses}, stalemates={stalemates}, maxDur={maxDuration:F1}s | {summary}");
            if (stalemates > 0)
                throw new Exception($"Gameplay stress detected {stalemates} stalemate(s) >150s: {summary}");
        }

        static void Invoke(object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info != null) info.Invoke(target, null);
        }
    }
}
