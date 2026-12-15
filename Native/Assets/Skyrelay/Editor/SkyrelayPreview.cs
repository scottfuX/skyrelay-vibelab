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

            RenderTexture renderTexture = new RenderTexture(width, height, 24);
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

            GameObject host = new GameObject("Skyrelay Preview Host");
            SkyrelayGame game = host.AddComponent<SkyrelayGame>();
            Invoke(game, "Start");
            var load=typeof(SkyrelayGame).GetMethod("LoadMission",BindingFlags.NonPublic|BindingFlags.Instance);
            var refresh=typeof(SkyrelayGame).GetMethod("RefreshVisuals",BindingFlags.NonPublic|BindingFlags.Instance);
            var model=typeof(SkyrelayGame).GetField("match",BindingFlags.NonPublic|BindingFlags.Instance);
            int checkedTargets=0;
            for(int level=0;level<MatchModel.MissionCount;level++)
            {
                load.Invoke(game,new object[]{level});
                var battle=(MatchModel)model.GetValue(game);
                refresh.Invoke(game,new object[]{0f});
                Physics.SyncTransforms();
                foreach(var item in UnityEngine.Object.FindObjectsByType<InteractiveTarget>(FindObjectsSortMode.None))
                {
                    if(item.Kind!=InteractiveKind.Tower) continue;
                    var label=item.GetComponentInChildren<TextMesh>();
                    var ray=new Ray(camera.transform.position,label.transform.position-camera.transform.position);
                    object[] args={ray,null,Vector3.zero};
                    typeof(SkyrelayGame).GetMethod("Pick",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(game,args);
                    if(args[1]!=item) throw new Exception($"Badge aim failed {level}:{item.Index}");
                    checkedTargets++;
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
            Debug.Log($"All opening orders and tutorial capture passed; {checkedTargets} camera rays");
            load.Invoke(game,new object[]{0});
            for (int i = 0; i < 3; i++) Invoke(game, "Update");
            foreach(var label in UnityEngine.Object.FindObjectsByType<BillboardText>(FindObjectsSortMode.None)) Invoke(label,"LateUpdate");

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
            RenderTexture renderTexture = new RenderTexture(width, height, 24);
            RenderTexture previous = RenderTexture.active;
            camera.targetTexture = renderTexture;
            RenderTexture.active = renderTexture;
            camera.Render();
            Texture2D image = new Texture2D(renderTexture.width, renderTexture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, renderTexture.width, renderTexture.height), 0, 0);
            image.Apply();
            File.WriteAllBytes(output, image.EncodeToPNG());
            foreach(int level in new[]{11,22})
            {
                load.Invoke(game,new object[]{level});
                refresh.Invoke(game,new object[]{0f});
                foreach(var label in UnityEngine.Object.FindObjectsByType<BillboardText>(FindObjectsSortMode.None)) Invoke(label,"LateUpdate");
                camera.Render();
                image.ReadPixels(new Rect(0,0,width,height),0,0);
                image.Apply();
                File.WriteAllBytes(Path.Combine(Path.GetDirectoryName(output),$"Chapter-{level}.png"),image.EncodeToPNG());
            }
            UnityEngine.Object.DestroyImmediate(image);
            camera.targetTexture = null;
            RenderTexture.active = previous;
            renderTexture.Release();
            UnityEngine.Object.DestroyImmediate(renderTexture);
            UnityEngine.Object.DestroyImmediate(host);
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
