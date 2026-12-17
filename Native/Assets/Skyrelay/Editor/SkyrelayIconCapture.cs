using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    public static class SkyrelayIconCapture
    {
        struct Candidate
        {
            public string Id;
            public int TowerIndex;
            public float IslandYaw;
            public float PitchDeg;
            public float FovDeg;
            public float FillRatio;
            public float SkyYaw;
            public float SkyPitch;
            public float VerticalBias;
        }

        static readonly Candidate[] Candidates =
        {
            // 1. 蓝方主堡浮岛 (Windport Tower 0: Blue Citadel + Flag + Cottages + FruitStand)
            new Candidate { Id = "01_blue_citadel", TowerIndex = 0, IslandYaw = 14f, PitchDeg = 27f, FovDeg = 30f, FillRatio = 0.76f, SkyYaw = 12f, SkyPitch = 25f, VerticalBias = 0.01f },
            // 2. 中央水晶圣塔浮岛 (Windport Tower 3: Orrery + Polaris crystal + Cottage)
            new Candidate { Id = "02_crystal_orrery", TowerIndex = 3, IslandYaw = 18f, PitchDeg = 27f, FovDeg = 30f, FillRatio = 0.76f, SkyYaw = -8f, SkyPitch = 26f, VerticalBias = 0.01f },
            // 3. 港湾灯塔浮岛 (Windport Tower 5: Harbor Lighthouse + Waterfall + Dock + Ship)
            new Candidate { Id = "03_windport_harbor", TowerIndex = 5, IslandYaw = -12f, PitchDeg = 28f, FovDeg = 30f, FillRatio = 0.74f, SkyYaw = 20f, SkyPitch = 25f, VerticalBias = 0.01f },
            // 4. 风车哨塔浮岛 (Windport Tower 4: Classic Windmill + Sails + Cottage)
            new Candidate { Id = "04_windmill_tower", TowerIndex = 4, IslandYaw = 10f, PitchDeg = 27f, FovDeg = 30f, FillRatio = 0.75f, SkyYaw = 4f, SkyPitch = 26f, VerticalBias = 0.01f },
        };

        public static void CaptureCandidatesCommandLine()
        {
            string outDir = Environment.GetEnvironmentVariable("SKYRELAY_ICON_RAW_DIR");
            if (string.IsNullOrEmpty(outDir))
                outDir = "/tmp/skyrelay-icon-raw";
            Directory.CreateDirectory(outDir);
            CaptureAll(outDir);
            EditorApplication.Exit(0);
        }

        static void CaptureAll(string outDir)
        {
            const int Size = 2048;
            var host = new GameObject("Skyrelay Icon Capture Host");
            Voyage voyage = null;
            RenderTexture rtFg = null;
            RenderTexture rtBg = null;
            Texture2D texFg = null;
            Texture2D texBg = null;
            Camera cam = null;
            RenderTexture prevActive = RenderTexture.active;

            try
            {
                var camObj = new GameObject("Icon Capture Camera");
                camObj.transform.SetParent(host.transform, false);
                cam = camObj.AddComponent<Camera>();
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 120f;
                cam.allowHDR = false;
                cam.allowMSAA = false;

                voyage = new Voyage(host.transform);
                voyage.Region(0, false);

                // Access internal sky root so we can toggle skybox cleanly between BG and transparent FG passes.
                var skyField = typeof(Voyage).GetField("sky", BindingFlags.Instance | BindingFlags.NonPublic);
                Transform skyRoot = skyField?.GetValue(voyage) as Transform;
                if (skyRoot == null) throw new Exception("Unable to locate Voyage sky root");

                var match = new MatchModel(0, Difficulty.Captain, true);

                // MSAA=1 for FG avoids black premultiplied edge bleed against (0,0,0,0); 2x supersampling in post gives clean straight-alpha AA.
                rtFg = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 1 };
                rtBg = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
                texFg = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
                texBg = new Texture2D(Size, Size, TextureFormat.RGB24, false);

                foreach (var c in Candidates)
                {
                    TowerState tower = match.Towers[c.TowerIndex];
                    var islandHost = new GameObject("Candidate_" + c.Id);
                    islandHost.transform.SetParent(host.transform, false);
                    islandHost.transform.position = Vector3.zero;
                    islandHost.transform.rotation = Quaternion.Euler(0f, c.IslandYaw, 0f);

                    Transform keep = voyage.Settlement(islandHost.transform, tower);
                    voyage.Dye(keep, tower.Owner);

                    // Add faction flag on Blue Citadel, matching CreateTowerView exactly.
                    if (tower.Owner > 0)
                    {
                        Vector3 mast = tower.Port ? new Vector3(-1.36f, 3.78f, .28f) :
                            keep.name == "Citadel" ? new Vector3(.46f, 1.18f, -.16f) : new Vector3(.69f, .05f, -.3f);
                        Transform flag = voyage.Part("Standard", keep, mast, tower.Port ? 1.52f : keep.name == "Citadel" ? 1.05f : 1.29f);
                        voyage.Dye(flag, tower.Owner, true);
                    }

                    // Give rotor/crystal an attractive static pose matching real in-game look.
                    if (keep.childCount > 0)
                    {
                        Transform rotor = keep.GetChild(0);
                        if (tower.Kind == TowerKind.Beacon)
                        {
                            rotor.localRotation = Quaternion.Euler(0f, 32f, 0f);
                            rotor.localPosition = Vector3.up * 1.19f;
                        }
                        else if (keep.name == "Mill")
                        {
                            rotor.localRotation = Quaternion.Euler(0f, 0f, 42f);
                        }
                    }

                    // Frame the 3D mesh tightly and symmetrically inside the square canvas.
                    cam.fieldOfView = c.FovDeg;
                    FrameSubject(cam, islandHost.transform, c.PitchDeg, c.FillRatio, c.VerticalBias);

                    // Pass 1: Foreground only (transparent clear, no skybox)
                    skyRoot.gameObject.SetActive(false);
                    islandHost.SetActive(true);
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
                    cam.targetTexture = rtFg;
                    RenderTexture.active = rtFg;
                    // Update breeze time for gentle flag wave and enamel shader uniforms.
                    voyage.Draw(cam, 1.35f);
                    skyRoot.gameObject.SetActive(false);
                    cam.Render();
                    texFg.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    texFg.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, c.Id + "_fg_2048.png"), texFg.EncodeToPNG());

                    // Pass 2: Real in-game Windport sky/cloud/sun/mountain background only (no foreground island)
                    islandHost.SetActive(false);
                    skyRoot.gameObject.SetActive(true);
                    cam.transform.position = Vector3.zero;
                    cam.transform.rotation = Quaternion.Euler(c.SkyPitch, c.SkyYaw, 0f);
                    cam.fieldOfView = 56f;
                    voyage.Draw(cam, 1.35f);
                    skyRoot.position = Vector3.zero;
                    skyRoot.rotation = Quaternion.Euler(13f, 0f, 0f);
                    cam.clearFlags = CameraClearFlags.SolidColor;
                    cam.backgroundColor = new Color(0.24f, 0.56f, 0.90f, 1f);
                    cam.targetTexture = rtBg;
                    RenderTexture.active = rtBg;
                    cam.Render();
                    texBg.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    texBg.Apply();
                    File.WriteAllBytes(Path.Combine(outDir, c.Id + "_bg_2048.png"), texBg.EncodeToPNG());

                    UnityEngine.Object.DestroyImmediate(islandHost);
                    Debug.Log("Captured raw 2048x2048 icon layers for " + c.Id);
                }
            }
            finally
            {
                if (cam != null) cam.targetTexture = null;
                RenderTexture.active = prevActive;
                if (rtFg != null) { rtFg.Release(); UnityEngine.Object.DestroyImmediate(rtFg); }
                if (rtBg != null) { rtBg.Release(); UnityEngine.Object.DestroyImmediate(rtBg); }
                if (texFg != null) UnityEngine.Object.DestroyImmediate(texFg);
                if (texBg != null) UnityEngine.Object.DestroyImmediate(texBg);
                voyage?.Dispose();
                UnityEngine.Object.DestroyImmediate(host);
            }
        }

        static void FrameSubject(Camera cam, Transform subject, float pitchDeg, float fillRatio, float verticalBias)
        {
            var filters = subject.GetComponentsInChildren<MeshFilter>();
            if (filters.Length == 0) throw new Exception("No MeshFilters found on icon subject");

            // Compute initial world-space center of all mesh vertices.
            Vector3 minW = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 maxW = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            foreach (var mf in filters)
            {
                if (!mf.sharedMesh) continue;
                var verts = mf.sharedMesh.vertices;
                var l2w = mf.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 w = l2w.MultiplyPoint3x4(verts[i]);
                    minW = Vector3.Min(minW, w);
                    maxW = Vector3.Max(maxW, w);
                }
            }
            Vector3 target = (minW + maxW) * 0.5f;
            Quaternion camRot = Quaternion.Euler(pitchDeg, 0f, 0f);
            Vector3 forward = camRot * Vector3.forward;
            float dist = (maxW - minW).magnitude * 2.2f;

            // Iteratively solve exact camera target & distance so projected viewport bounds match fillRatio and dead-center.
            for (int iter = 0; iter < 6; iter++)
            {
                cam.transform.rotation = camRot;
                cam.transform.position = target - forward * dist;
                float minX = 1f, maxX = 0f, minY = 1f, maxY = 0f;
                foreach (var mf in filters)
                {
                    if (!mf.sharedMesh) continue;
                    var verts = mf.sharedMesh.vertices;
                    var l2w = mf.transform.localToWorldMatrix;
                    for (int i = 0; i < verts.Length; i++)
                    {
                        Vector3 vp = cam.WorldToViewportPoint(l2w.MultiplyPoint3x4(verts[i]));
                        if (vp.x < minX) minX = vp.x;
                        if (vp.x > maxX) maxX = vp.x;
                        if (vp.y < minY) minY = vp.y;
                        if (vp.y > maxY) maxY = vp.y;
                    }
                }
                float spanX = Mathf.Max(0.01f, maxX - minX);
                float spanY = Mathf.Max(0.01f, maxY - minY);
                float span = Mathf.Max(spanX, spanY);
                float cx = (minX + maxX) * 0.5f;
                float cy = (minY + maxY) * 0.5f;

                float halfHeightAtTarget = dist * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                Vector3 right = camRot * Vector3.right;
                Vector3 up = camRot * Vector3.up;
                target += right * ((cx - 0.5f) * 2f * halfHeightAtTarget);
                target += up * ((cy - (0.5f + verticalBias)) * 2f * halfHeightAtTarget);
                dist *= span / fillRatio;
            }
            cam.transform.rotation = camRot;
            cam.transform.position = target - forward * dist;
        }
    }
}
