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
            enableDemo.Invoke(game, new object[] { true });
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
            harbor.Tick(4.1f);
            Snapshot("Approach.png");
            harbor.Tick(2f);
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
            harbor.Tick(3.7f);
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

            // Capture a clearly separated local simulated-hand preview showing optical pinch orb, drag beam, route preview, and Chinese HUD prompt.
            load.Invoke(game, new object[] { 0 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();
            var setOptical = typeof(SkyrelayGame).GetMethod("TestSetOpticalHand", fields);
            var clearTime = typeof(SkyrelayGame).GetMethod("TestClearTimeOverride", fields);
            targets = UnityEngine.Object.FindObjectsByType<InteractiveTarget>();
            Vector3 simHandOrigin = new Vector3(0.24f, 1.38f, 0.52f);
            Vector3 fromPos = Tower(0).GetComponentInChildren<BillboardText>().transform.position;
            Vector3 toPos = Tower(5).GetComponentInChildren<BillboardText>().transform.position;
            Quaternion aimFrom = Quaternion.LookRotation((fromPos - simHandOrigin).normalized, Vector3.up);
            Quaternion aimTo = Quaternion.LookRotation((toPos - simHandOrigin).normalized, Vector3.up);
            setOptical.Invoke(game, new object[] { true, true, simHandOrigin, aimFrom, 0f, 10.0f });
            refresh.Invoke(game, new object[] { 0.02f });
            Snapshot("HandNotice.png");
            setOptical.Invoke(game, new object[] { true, true, simHandOrigin, aimFrom, 0f, 10.30f });
            setOptical.Invoke(game, new object[] { true, true, simHandOrigin, aimFrom, 0.92f, 10.32f });
            setOptical.Invoke(game, new object[] { true, true, simHandOrigin, aimFrom, 0.92f, 10.40f });
            setOptical.Invoke(game, new object[] { true, true, simHandOrigin, aimTo, 0.90f, 10.45f });
            Snapshot("HandPreview.png");
            setOptical.Invoke(game, new object[] { true, false, simHandOrigin, aimTo, 0f, 10.70f });
            clearTime.Invoke(game, null);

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
            var setOptical = typeof(SkyrelayGame).GetMethod("TestSetOpticalHand", flags);
            var setController = typeof(SkyrelayGame).GetMethod("TestSetController", flags);
            var clearTime = typeof(SkyrelayGame).GetMethod("TestClearTimeOverride", flags);
            var modelField = typeof(SkyrelayGame).GetField("match", flags);
            var menuField = typeof(SkyrelayGame).GetField("menuOpen", flags);
            var pausedField = typeof(SkyrelayGame).GetField("paused", flags);
            var selectedField = typeof(SkyrelayGame).GetField("selected", flags);
            var noticeField = typeof(SkyrelayGame).GetField("notice", flags);
            var deckField = typeof(SkyrelayGame).GetField("deck", flags);
            var boardField = typeof(SkyrelayGame).GetField("boardRoot", flags);
            var flightViewsField = typeof(SkyrelayGame).GetField("flightViews", flags);

            // 1. Verify Deck.bytes glyph coverage for all bare-hand and HUD Chinese prompts.
            var deck = deckField.GetValue(game);
            var glyphsField = deck.GetType().GetField("glyphs", flags);
            var glyphsDict = glyphsField.GetValue(deck);
            var containsKey = glyphsDict.GetType().GetMethod("ContainsKey");
            string[] mustRender = {
                "裸手操控  ·  捏合选塔，指向目标松开派兵",
                "已切换手柄  ·  扳机派兵，双手握持调沙盘",
                "手部跟踪丢失  ·  已取消本次操作",
                "捏合蓝塔拖动松开派兵  ·  可点左下「多选」",
                "左切规则  ·  右选难度  ·  捏合关卡开战",
                "拖动到目标松开派兵",
                "捏合开战",
                "自动对局演示  ·  进度已隔离"
            };
            foreach (string phrase in mustRender)
            {
                foreach (char c in phrase)
                {
                    if (!(bool)containsKey.Invoke(glyphsDict, new object[] { c }))
                        throw new Exception($"Deck.bytes missing required Chinese glyph: '{c}' in \"{phrase}\"");
                }
            }

            Vector3 AimPos(InteractiveTarget target)
            {
                var label = target.GetComponentInChildren<BillboardText>();
                return label ? label.transform.position : target.transform.position;
            }
            InteractiveTarget FindTower(int idx) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Tower && t.Index == idx);
            InteractiveTarget FindButton(string action) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Button && t.Action == action);
            InteractiveTarget FindMissionCard(int idx) => Array.Find(UnityEngine.Object.FindObjectsByType<InteractiveTarget>(),
                t => t.Kind == InteractiveKind.Mission && t.Index == idx);

            void OpticalStep(bool right, Vector3 origin, Vector3 aimTarget, float strength, float t)
            {
                Quaternion rot = Quaternion.LookRotation((aimTarget - origin).normalized, Vector3.up);
                setOptical.Invoke(game, new object[] { right, true, origin, rot, strength, t });
                refresh.Invoke(game, new object[] { 0.02f });
            }

            // 2. Right-hand bare-hand pointing + debounce + pinch-select + drag-release dispatch.
            load.Invoke(game, new object[] { 1 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();
            var m1 = (MatchModel)modelField.GetValue(game);
            Vector3 rightOrigin = new Vector3(0.22f, 1.38f, 0.48f);
            Vector3 t0 = AimPos(FindTower(0));
            Vector3 t1 = AimPos(FindTower(1));
            OpticalStep(true, rightOrigin, t0, 0f, 1.00f); // enters optical mode, switch guard active until 1.25s
            OpticalStep(true, rightOrigin, t0, 0.95f, 1.10f); // must be ignored during mode switch guard
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Mode-switch guard failed to suppress early pinch");
            OpticalStep(true, rightOrigin, t0, 0f, 1.30f);
            OpticalStep(true, rightOrigin, t0, 0.90f, 1.31f); // start pinch
            OpticalStep(true, rightOrigin, t0, 0.90f, 1.33f); // only 20ms < 45ms debounce -> must NOT select yet
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Pinch debounce failed: triggered before 45ms");
            OpticalStep(true, rightOrigin, t0, 0.90f, 1.37f); // >= 45ms -> selects tower 0
            if ((int)selectedField.GetValue(game) != 1) throw new Exception("Right-hand pinch failed to select tower 0");
            OpticalStep(true, rightOrigin, t1, 0.90f, 1.42f); // drag to tower 1 while holding pinch
            OpticalStep(true, rightOrigin, t1, 0.10f, 1.44f); // release start
            OpticalStep(true, rightOrigin, t1, 0.10f, 1.50f); // release confirmed -> dispatches!
            if (m1.Orders != 1 || m1.Flights.Count != 1) throw new Exception("Right-hand drag-release dispatch failed");

            // 3. Verify authentic Courier soldier meshes in FlightView (no crude cube fallback).
            refresh.Invoke(game, new object[] { 0.05f });
            var viewsObj = flightViewsField.GetValue(game);
            int soldierMeshes = 0;
            foreach (var mf in UnityEngine.Object.FindObjectsByType<MeshFilter>())
                if (mf.sharedMesh != null && mf.sharedMesh.name.EndsWith("Courier")) soldierMeshes++;
            if (soldierMeshes == 0) throw new Exception("Expected authentic Courier soldier meshes in active flight");

            // 4. Left-hand bare-hand pinch + tracking-loss cancellation (must NOT dispatch).
            load.Invoke(game, new object[] { 0 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();
            var m0 = (MatchModel)modelField.GetValue(game);
            Vector3 leftOrigin = new Vector3(-0.22f, 1.38f, 0.48f);
            Vector3 h0 = AimPos(FindTower(0));
            Vector3 h5 = AimPos(FindTower(5));
            OpticalStep(false, leftOrigin, h0, 0f, 2.00f);
            OpticalStep(false, leftOrigin, h0, 0f, 2.30f);
            OpticalStep(false, leftOrigin, h0, 0.95f, 2.31f);
            OpticalStep(false, leftOrigin, h0, 0.95f, 2.37f);
            if ((int)selectedField.GetValue(game) != 1) throw new Exception("Left-hand pinch failed to select Windport tower 0");
            OpticalStep(false, leftOrigin, h5, 0.95f, 2.40f);
            // Lose optical tracking while holding pinch over target tower 5!
            setOptical.Invoke(game, new object[] { false, false, leftOrigin, Quaternion.identity, 0f, 2.45f });
            if (m0.Orders != 0) throw new Exception("Brief optical tracking dropout misfired dispatch");
            setOptical.Invoke(game, new object[] { false, false, leftOrigin, Quaternion.identity, 0f, 2.70f });
            if (m0.Orders != 0) throw new Exception("Sustained optical tracking loss misfired dispatch");
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Optical tracking loss failed to cancel selection");
            string cancelNotice = (string)noticeField.GetValue(game);
            if (string.IsNullOrEmpty(cancelNotice) || !cancelNotice.Contains("跟踪丢失"))
                throw new Exception("Optical tracking loss did not show Chinese cancel notice");

            // 5. Controller-free full menu / level-select / pause / retry flow with bare hand.
            void OpticalClick(Vector3 origin, InteractiveTarget target, ref float t)
            {
                Vector3 pos = AimPos(target);
                OpticalStep(true, origin, pos, 0f, t); t += 0.03f;
                OpticalStep(true, origin, pos, 0.95f, t); t += 0.06f;
                OpticalStep(true, origin, pos, 0.95f, t); t += 0.04f;
                OpticalStep(true, origin, pos, 0.05f, t); t += 0.06f;
                OpticalStep(true, origin, pos, 0.05f, t); t += 0.25f;
            }
            float clk = 3.00f;
            OpticalStep(true, rightOrigin, AimPos(FindButton("map")), 0f, clk); clk += 0.30f;
            OpticalClick(rightOrigin, FindButton("map"), ref clk);
            if (!(bool)menuField.GetValue(game)) throw new Exception("Bare-hand click on 选关 failed to open menu");
            Physics.SyncTransforms();
            OpticalClick(rightOrigin, FindMissionCard(2), ref clk);
            if ((bool)menuField.GetValue(game)) throw new Exception("Bare-hand click on mission card failed to close menu");
            var m2 = (MatchModel)modelField.GetValue(game);
            if (m2.Mission != 2) throw new Exception("Bare-hand mission select loaded wrong mission: " + m2.Mission);
            Physics.SyncTransforms();
            OpticalClick(rightOrigin, FindButton("pause"), ref clk);
            if (!(bool)pausedField.GetValue(game)) throw new Exception("Bare-hand click on 暂停 failed");
            OpticalClick(rightOrigin, FindButton("pause"), ref clk);
            if ((bool)pausedField.GetValue(game)) throw new Exception("Bare-hand click on 继续 failed");
            OpticalClick(rightOrigin, FindButton("reset"), ref clk);
            if (((MatchModel)modelField.GetValue(game)).Time != 0f) throw new Exception("Bare-hand click on 重开 failed");

            // 6. Optical -> Controller switch guard & preserved controller gameplay (dispatch + two-hand grip grab).
            setOptical.Invoke(game, new object[] { true, false, rightOrigin, Quaternion.identity, 0f, clk + 0.01f });
            setOptical.Invoke(game, new object[] { true, false, rightOrigin, Quaternion.identity, 0f, clk + 0.30f });
            clk += 0.35f;
            load.Invoke(game, new object[] { 1 });
            refresh.Invoke(game, new object[] { 0f });
            Physics.SyncTransforms();
            var mc = (MatchModel)modelField.GetValue(game);
            Vector3 c0 = AimPos(FindTower(0));
            Vector3 c1 = AimPos(FindTower(1));
            Quaternion rot0 = Quaternion.LookRotation((c0 - rightOrigin).normalized, Vector3.up);
            Quaternion rot1 = Quaternion.LookRotation((c1 - rightOrigin).normalized, Vector3.up);
            // Switch from active optical hand straight to controller with trigger held -> must NOT phantom-click!
            OpticalStep(true, rightOrigin, c0, 0f, clk); clk += 0.05f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, true, false, false, clk }); clk += 0.05f;
            if ((int)selectedField.GetValue(game) != 0) throw new Exception("Hand->Controller switch failed to prevent phantom trigger");
            // After guard expires, normal controller trigger drag works identically.
            clk += 0.30f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, false, false, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot0, true, false, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { true, true, rightOrigin, rot1, false, false, false, clk }); clk += 0.02f;
            if (mc.Orders != 1) throw new Exception("Controller drag-dispatch regression detected");
            // Two-hand grip board move still works.
            Transform board = (Transform)boardField.GetValue(game);
            Vector3 beforeBoardPos = board.position;
            Quaternion beforeBoardRot = board.rotation;
            Vector3 beforeBoardScale = board.localScale;
            setController.Invoke(game, new object[] { false, true, leftOrigin, Quaternion.identity, false, true, false, clk });
            setController.Invoke(game, new object[] { true, true, rightOrigin, Quaternion.identity, false, true, false, clk }); clk += 0.02f;
            setController.Invoke(game, new object[] { false, true, leftOrigin + Vector3.up * 0.1f, Quaternion.identity, false, true, false, clk });
            setController.Invoke(game, new object[] { true, true, rightOrigin + Vector3.up * 0.1f, Quaternion.identity, false, true, false, clk }); clk += 0.02f;
            if (Vector3.Distance(board.position, beforeBoardPos) < 0.05f) throw new Exception("Controller two-hand grip board grab regression");
            // Release both hands cleanly and restore default board placement before preview snapshots.
            setController.Invoke(game, new object[] { false, false, leftOrigin, Quaternion.identity, false, false, false, clk });
            setController.Invoke(game, new object[] { true, false, rightOrigin, Quaternion.identity, false, false, false, clk });
            board.position = beforeBoardPos;
            board.rotation = beforeBoardRot;
            board.localScale = beforeBoardScale;
            clearTime.Invoke(game, null);
            Debug.Log("All bare-hand, debounce, tracking-loss, controller-switch, menu, soldier-mesh, and Chinese glyph checks PASSED.");
        }

        static void Invoke(object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info != null) info.Invoke(target, null);
        }
    }
}
