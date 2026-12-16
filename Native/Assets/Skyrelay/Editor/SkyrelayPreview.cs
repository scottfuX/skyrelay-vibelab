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
            FieldInfo matchField = typeof(SkyrelayGame).GetField("match", BindingFlags.Instance | BindingFlags.NonPublic);
            MethodInfo refresh = typeof(SkyrelayGame).GetMethod("RefreshVisuals", BindingFlags.Instance | BindingFlags.NonPublic);
            MatchModel match = matchField != null ? matchField.GetValue(game) as MatchModel : null;
            if (match == null || refresh == null) throw new Exception("Unable to access Skyrelay match for sequence capture");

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
                    if (frame == Mathf.RoundToInt(0.83f * fps)) match.Send(0, 1, MatchModel.PlayerSide);
                    if (frame == Mathf.RoundToInt(3.83f * fps)) match.Send(0, 3, MatchModel.PlayerSide);
                    if (frame == Mathf.RoundToInt(6.83f * fps)) match.Send(1, 4, MatchModel.PlayerSide);
                    if (frame == Mathf.RoundToInt(9.83f * fps)) match.Send(0, 2, MatchModel.PlayerSide);
                    match.Tick(step);
                    refresh.Invoke(game, new object[] { step });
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

        static void Invoke(object target, string method)
        {
            MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
            if (info != null) info.Invoke(target, null);
        }
    }
}
