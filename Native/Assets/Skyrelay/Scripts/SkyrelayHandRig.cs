using System;
using UnityEngine;
using UnityEngine.XR.Hands;

namespace Skyrelay
{
    public sealed partial class SkyrelayGame
    {
        const string SkinKey = "Skyrelay.HandSkin.v1";
        static readonly string[] SkinNames = { "白瓷舰长", "碧海星使", "赤焰龙骑", "猫爪" };
        int skin;
        Transform samples;
        SkyrelayHandRig sampleLeft, sampleRight;

        void SetSkin(int index, bool persist)
        {
            skin = index >= 0 && index < SkinNames.Length ? index : 0;
            leftHand.Rig.ApplySkin(skin);
            rightHand.Rig.ApplySkin(skin);
            sampleLeft?.ApplySkin(skin);
            sampleRight?.ApplySkin(skin);
            if (!persist) return;
            PlayerPrefs.SetInt(SkinKey, skin);
            PlayerPrefs.Save();
        }

        void OpenSkins()
        {
            page = ChartPage.Skins;
            if (samples) return;
            // Inert board models, independent of the tracked hands and their hit testing.
            samples = new GameObject("Glove display").transform;
            SkyrelayHandRig Display(bool right)
            {
                var rig = new SkyrelayHandRig(samples, right ? "Right sample" : "Left sample", Mint, showPalm: !right);
                float sign = right ? 1 : -1;
                rig.ApplySkin(0);
                rig.UpdateFromSyntheticPose(right, new Vector3(sign * .049f, 0, .054f),
                    Quaternion.Euler(0, -sign * 14, 0), .08f, false, false, Mint, Mint, Honey);
                rig.ApplySkin(skin);
                return rig;
            }
            sampleLeft = Display(false);
            sampleRight = Display(true);
            samples.SetParent(menuRoot, false);
            samples.localPosition = new Vector3(0, .45f, -.15f);
            samples.localRotation = Quaternion.Euler(-42, 0, 0);
            samples.localScale = Vector3.one * 27;
        }
    }

    // Lightweight, Enamel-shaded 26-joint articulated 3D hand visual for Giant Mode.
    // Driven directly by XRHandSubsystem joints on PICO OpenXR with zero external texture dependencies.
    sealed class SkyrelayHandRig : IDisposable
    {
        public const int JointCount = 26;

        static readonly (int a, int b, float radius)[] Bones =
        {
            // Thumb
            (0, 2, .0080f), (2, 3, .0076f), (3, 4, .0065f), (4, 5, .0054f),
            // Index
            (0, 6, .0070f), (6, 7, .0068f), (7, 8, .0058f), (8, 9, .0050f), (9, 10, .0043f),
            // Middle
            (0, 11, .0070f), (11, 12, .0070f), (12, 13, .0060f), (13, 14, .0051f), (14, 15, .0044f),
            // Ring
            (0, 16, .0066f), (16, 17, .0065f), (17, 18, .0055f), (18, 19, .0048f), (19, 20, .0041f),
            // Little
            (0, 21, .0060f), (21, 22, .0058f), (22, 23, .0048f), (23, 24, .0042f), (24, 25, .0037f),
            // Knuckle arch across palm
            (7, 12, .0062f), (12, 17, .0060f), (17, 22, .0056f),
        };

        static readonly float[] JointRadii =
        {
            .013f, .015f,                                    // 0 Wrist, 1 Palm
            .0086f, .0078f, .0068f, .0058f,                  // 2..5 Thumb
            .0074f, .0074f, .0062f, .0054f, .0050f,          // 6..10 Index
            .0074f, .0076f, .0064f, .0056f, .0050f,          // 11..15 Middle
            .0070f, .0070f, .0058f, .0052f, .0046f,          // 16..20 Ring
            .0064f, .0064f, .0052f, .0046f, .0042f,          // 21..25 Little
        };

        static readonly int ThumbTipIdx = XRHandJointID.ThumbTip.ToIndex();
        static readonly int IndexTipIdx = XRHandJointID.IndexTip.ToIndex();
        static readonly int WristIdx = XRHandJointID.Wrist.ToIndex();
        static readonly int PalmIdx = XRHandJointID.Palm.ToIndex();
        static readonly int IndexProxIdx = XRHandJointID.IndexProximal.ToIndex();
        static readonly int MiddleProxIdx = XRHandJointID.MiddleProximal.ToIndex();
        static readonly int LittleProxIdx = XRHandJointID.LittleProximal.ToIndex();

        readonly GameObject root, classic;
        TabbyPaw paw;
        bool tabby, rightHand, synthetic;
        float syntheticPinch;
        Quaternion syntheticRotation;
        Vector3 syntheticCenter;
        readonly bool showPalm;
        readonly Transform[] jointNodes = new Transform[JointCount];
        readonly Transform[] boneNodes = new Transform[Bones.Length];
        readonly Transform palmPlate, wristCuff, thumbGlow, indexGlow, compass, wings;
        readonly Material enamelSkin, enamelCuff, tipGlowMat, pinchGlowMat;
        readonly Mesh jointMesh, boneMesh, palmMesh, cuffMesh;
        readonly Vector3[] worldJoints = new Vector3[JointCount];
        readonly bool[] jointValid = new bool[JointCount];

        public bool Visible => root != null && root.activeSelf;
        public bool ActiveInHierarchy => root != null && root.activeInHierarchy;
        public Vector3 IndexTipWorld => worldJoints[IndexTipIdx];
        public Vector3 ThumbTipWorld => worldJoints[ThumbTipIdx];
        public Vector3 PinchCenterWorld => (worldJoints[IndexTipIdx] + worldJoints[ThumbTipIdx]) * 0.5f;
        public Vector3 PalmWorld => worldJoints[PalmIdx];

        public SkyrelayHandRig(Transform parent, string name, Color accent, bool showPalm=false)
        {
            this.showPalm = showPalm;
            root = new GameObject(name);
            root.transform.SetParent(parent, false);

            var enamelShader = Resources.Load<Shader>("Enamel");
            enamelSkin = new Material(enamelShader);
            enamelSkin.SetVector("_Sun", new Vector4(.92f, .86f, .76f));
            enamelSkin.SetVector("_Fill", new Vector4(.48f, .60f, .76f));

            enamelCuff = new Material(enamelShader);
            enamelCuff.SetVector("_Sun", new Vector4(.90f, .82f, .68f));
            enamelCuff.SetVector("_Fill", new Vector4(.38f, .52f, .72f));

            tipGlowMat = Visuals.Unlit(accent);
            pinchGlowMat = Visuals.Unlit(accent);

            // Shared by all segments of one rig. Recolour only on outfit changes.
            jointMesh = ClonePrimitive(PrimitiveType.Sphere);
            boneMesh = ClonePrimitive(PrimitiveType.Cylinder);
            palmMesh = ClonePrimitive(PrimitiveType.Sphere);
            cuffMesh = ClonePrimitive(PrimitiveType.Sphere);

            classic = new GameObject("Glove");
            classic.transform.SetParent(root.transform,false);
            for (int i = 0; i < JointCount; i++)
            {
                var node = Visuals.MeshObject("J" + i, jointMesh, classic.transform, Vector3.zero, Vector3.one * (JointRadii[i] * 2f), enamelSkin);
                jointNodes[i] = node.transform;
            }
            for (int i = 0; i < Bones.Length; i++)
            {
                var node = Visuals.MeshObject("B" + i, boneMesh, classic.transform, Vector3.zero, Vector3.one, enamelSkin);
                boneNodes[i] = node.transform;
            }
            palmPlate = Visuals.MeshObject("PalmPlate", palmMesh, classic.transform, Vector3.zero, new Vector3(.068f, .016f, .068f), enamelSkin).transform;
            wristCuff = Visuals.MeshObject("WristCuff", cuffMesh, classic.transform, Vector3.zero, new Vector3(.052f, .012f, .036f), enamelCuff).transform;

            thumbGlow = Visuals.Primitive(PrimitiveType.Sphere, "ThumbGlow", classic.transform, Vector3.zero, Vector3.one * .0145f, tipGlowMat).transform;
            RemoveCollider(thumbGlow);
            thumbGlow.gameObject.SetActive(false);
            indexGlow = Visuals.Primitive(PrimitiveType.Sphere, "IndexGlow", classic.transform, Vector3.zero, Vector3.one * .0145f, tipGlowMat).transform;
            RemoveCollider(indexGlow);
            indexGlow.gameObject.SetActive(false);

            compass = new GameObject("Tide star").transform;
            wings = new GameObject("Dragon scales").transform;
            compass.SetParent(palmPlate, false);
            wings.SetParent(palmPlate, false);
            // Mirror the enamel inlay through the palm for either hand's joint winding.
            for (int i = 0; i < 4; i++)
            {
                var ray = Visuals.MeshObject("Point", cuffMesh, compass, Vector3.zero,
                    new Vector3(.14f, 2.08f, i % 2 == 0 ? .88f : .56f), enamelCuff);
                ray.transform.localRotation = Quaternion.Euler(0, i * 45, 0);
            }
            for (int i = -1; i <= 1; i++)
            {
                var fin = Visuals.MeshObject("Scale", cuffMesh, wings,
                    new Vector3(.19f * i, 0, -.04f * Mathf.Abs(i)),
                    new Vector3(.16f, 1.87f, i == 0 ? .86f : .59f), enamelCuff);
                fin.transform.localRotation = Quaternion.Euler(0, i * 24, 0);
            }
            root.SetActive(false);
        }

        static void RemoveCollider(Transform t)
        {
            var c = t.GetComponent<Collider>();
            if (c == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(c);
            else UnityEngine.Object.DestroyImmediate(c);
        }

        public void ApplySkin(int skin)
        {
            tabby = skin == 3;
            classic.SetActive(!tabby);
            if (tabby) paw ??= new TabbyPaw(root.transform);
            paw?.Show(tabby);
            // Both sides on the fitting stand. Live hands follow their joints.
            if (showPalm)
            {
                root.transform.localRotation = tabby ? Quaternion.Euler(0,0,180) : Quaternion.identity;
                root.transform.localPosition = tabby ? new Vector3(-.114f,.052f,0) : Vector3.zero;
            }
            if (tabby)
            {
                if (Visible) UpdatePaw();
                return;
            }
            Color baseColor = skin switch
            {
                1 => new Color(.06f, .54f, .64f),
                2 => new Color(.74f, .16f, .12f),
                _ => new Color(.96f, .90f, .80f)
            };
            Color trim = skin switch
            {
                1 => new Color(.63f, 1, .93f),
                2 => new Color(1, .70f, .14f),
                _ => new Color(.11f, .36f, .78f)
            };
            Tint(jointMesh, baseColor);
            Tint(boneMesh, baseColor);
            Tint(palmMesh, baseColor);
            Tint(cuffMesh, trim);
            compass.gameObject.SetActive(skin == 1);
            wings.gameObject.SetActive(skin == 2);
            foreach (int index in new[] { 7, 12, 17, 22 })
                jointNodes[index].GetComponent<MeshFilter>().sharedMesh = skin == 0 ? jointMesh : cuffMesh;
        }

        static Mesh ClonePrimitive(PrimitiveType type)
        {
            var tmp = GameObject.CreatePrimitive(type);
            var src = tmp.GetComponent<MeshFilter>().sharedMesh;
            var mesh = UnityEngine.Object.Instantiate(src);

            if (Application.isPlaying) UnityEngine.Object.Destroy(tmp);
            else UnityEngine.Object.DestroyImmediate(tmp);
            return mesh;
        }

        static void Tint(Mesh mesh, Color shade)
        {
            var colors = new Color[mesh.vertexCount];
            Array.Fill(colors, shade.linear);
            mesh.colors = colors;
        }

        public void SetVisible(bool visible)
        {
            if (root != null && root.activeSelf != visible) root.SetActive(visible);
            if (!visible) Array.Clear(jointValid, 0, jointValid.Length);
        }

        static bool IsFinite(Vector3 v) =>
            float.IsFinite(v.x) && float.IsFinite(v.y) && float.IsFinite(v.z);

        public bool UpdateFromXRHand(XRHand hand, Transform xrOrigin, float smoothFactor, bool hovering, bool pinching, float pinchStrength, Color baseAccent, Color activeMint, Color hoverGold)
        {
            if (!hand.isTracked)
            {
                SetVisible(false);
                return false;
            }
            synthetic = false;
            rightHand = hand.handedness == Handedness.Right;
            int validCount = 0;
            for (int i = 0; i < JointCount; i++)
            {
                XRHandJoint joint = hand.GetJoint(XRHandJointIDUtility.FromIndex(i));
                bool hasPoseFlag = (joint.trackingState & XRHandJointTrackingState.Pose) != 0;
                if (hasPoseFlag && joint.TryGetPose(out Pose pose) && IsFinite(pose.position))
                {
                    Vector3 wp = xrOrigin ? xrOrigin.TransformPoint(pose.position) : pose.position;
                    worldJoints[i] = jointValid[i] ? Vector3.Lerp(worldJoints[i], wp, smoothFactor) : wp;
                    jointValid[i] = true;
                    validCount++;
                }
                else
                {
                    jointValid[i] = false;
                }
            }
            if (validCount < 8 || !jointValid[IndexTipIdx] || !jointValid[ThumbTipIdx] || (!jointValid[WristIdx] && !jointValid[PalmIdx]))
            {
                SetVisible(false);
                return false;
            }
            if (tabby && (!jointValid[WristIdx] || !jointValid[IndexProxIdx] ||
                !jointValid[MiddleProxIdx] || !jointValid[LittleProxIdx] ||
                !jointValid[2] || !jointValid[3] || !jointValid[4] || !jointValid[8] || !jointValid[9]))
            {
                SetVisible(false);
                return false;
            }
            if (jointValid[WristIdx])
            {
                float span = Vector3.Distance(worldJoints[WristIdx], worldJoints[IndexTipIdx]);
                if (span < 0.045f || span > 0.35f)
                {
                    SetVisible(false);
                    return false;
                }
            }
            ApplyPoseToVisuals(hovering, pinching, pinchStrength, baseAccent, activeMint, hoverGold);
            return true;
        }

        public void UpdateFromSyntheticPose(bool isRight, Vector3 pinchCenterWorld, Quaternion handRotWorld, float pinchStrength, bool hovering, bool pinching, Color baseAccent, Color activeMint, Color hoverGold)
        {
            rightHand = isRight;
            BuildSyntheticJoints(isRight, pinchCenterWorld, handRotWorld, Mathf.Clamp01(pinchStrength), worldJoints);
            synthetic = true;
            syntheticPinch = Mathf.Clamp01(pinchStrength);
            syntheticRotation = handRotWorld;
            syntheticCenter = pinchCenterWorld;
            for (int i = 0; i < JointCount; i++) jointValid[i] = true;
            ApplyPoseToVisuals(hovering, pinching, pinchStrength, baseAccent, activeMint, hoverGold);
        }

        void UpdatePaw()
        {
            if (synthetic)
                paw.Profile(syntheticCenter,syntheticRotation,syntheticPinch,jointValid,rightHand);
            else
                paw.Pose(worldJoints,jointValid,rightHand);
        }

        // Generates anatomically natural 26-joint world positions with thumb & index meeting at pinchCenterWorld.
        public static void BuildSyntheticJoints(bool isRight, Vector3 pinchCenterWorld, Quaternion handRotWorld, float pinch, Vector3[] outWorld)
        {
            float s = isRight ? 1f : -1f; // +X = pinky side for right hand, -X = thumb side
            float spread = Mathf.Lerp(0.022f, 0.004f, pinch);

            // Local frame where (0,0,0) is midpoint between thumb & index tips; +Z points forward from wrist to fingertips, +Y is back of hand.
            Vector3 L(float x, float y, float z) => pinchCenterWorld + handRotWorld * new Vector3(x * s, y, z);

            // Wrist & Palm behind the pinch point
            outWorld[0] = L(0.014f, 0.036f, -0.132f);   // Wrist
            outWorld[1] = L(0.012f, 0.028f, -0.078f);   // Palm

            // Thumb (curls inward toward pinchCenter)
            outWorld[2] = L(-0.014f, 0.024f, -0.104f);  // ThumbMetacarpal
            outWorld[3] = L(-0.028f, 0.010f, -0.068f);  // ThumbProximal
            outWorld[4] = L(-0.020f, -0.004f, -0.030f); // ThumbDistal
            outWorld[5] = L(-0.003f, -spread, 0.000f);  // ThumbTip

            // Index finger (arches down to meet thumb tip)
            outWorld[6] = L(-0.006f, 0.032f, -0.095f);  // IndexMetacarpal
            outWorld[7] = L(-0.012f, 0.036f, -0.056f);  // IndexProximal
            outWorld[8] = L(-0.010f, 0.032f, -0.026f);  // IndexIntermediate
            outWorld[9] = L(-0.005f, 0.020f, -0.008f);  // IndexDistal
            outWorld[10] = L(-0.002f, spread, 0.002f);  // IndexTip

            // Middle finger (relaxed graceful arch)
            outWorld[11] = L(0.010f, 0.033f, -0.094f);
            outWorld[12] = L(0.012f, 0.038f, -0.054f);
            outWorld[13] = L(0.013f, 0.035f, -0.018f);
            outWorld[14] = L(0.014f, 0.022f, 0.006f);
            outWorld[15] = L(0.015f, 0.006f, 0.018f);

            // Ring finger
            outWorld[16] = L(0.025f, 0.030f, -0.096f);
            outWorld[17] = L(0.030f, 0.033f, -0.058f);
            outWorld[18] = L(0.032f, 0.026f, -0.026f);
            outWorld[19] = L(0.033f, 0.012f, -0.006f);
            outWorld[20] = L(0.034f, -0.002f, 0.004f);

            // Little finger
            outWorld[21] = L(0.038f, 0.024f, -0.100f);
            outWorld[22] = L(0.044f, 0.025f, -0.066f);
            outWorld[23] = L(0.047f, 0.018f, -0.040f);
            outWorld[24] = L(0.048f, 0.006f, -0.024f);
            outWorld[25] = L(0.048f, -0.006f, -0.016f);
        }

        void ApplyPoseToVisuals(bool hovering, bool pinching, float pinchStrength, Color baseAccent, Color activeMint, Color hoverGold)
        {
            SetVisible(true);
            if (tabby)
            {
                UpdatePaw();
                return;
            }
            for (int i = 0; i < JointCount; i++)
            {
                bool active = jointValid[i] && i != PalmIdx;
                jointNodes[i].gameObject.SetActive(active);
                if (active) jointNodes[i].position = worldJoints[i];
            }

            for (int i = 0; i < Bones.Length; i++)
            {
                var b = Bones[i];
                bool ok = jointValid[b.a] && jointValid[b.b];
                boneNodes[i].gameObject.SetActive(ok);
                if (!ok) continue;
                Vector3 pa = worldJoints[b.a];
                Vector3 pb = worldJoints[b.b];
                Vector3 delta = pb - pa;
                float len = delta.magnitude;
                if (len < 0.001f) { boneNodes[i].gameObject.SetActive(false); continue; }
                boneNodes[i].position = (pa + pb) * 0.5f;
                boneNodes[i].rotation = Quaternion.FromToRotation(Vector3.up, delta / len);
                boneNodes[i].localScale = new Vector3(b.radius * 2f, len * 0.5f, b.radius * 2f);
            }

            // Sculpted palm & royal commander wrist cuff
            if (jointValid[WristIdx] && jointValid[IndexProxIdx] && jointValid[MiddleProxIdx] && jointValid[LittleProxIdx])
            {
                Vector3 wrist = worldJoints[WristIdx];
                Vector3 midK = worldJoints[MiddleProxIdx];
                Vector3 idxK = worldJoints[IndexProxIdx];
                Vector3 litK = worldJoints[LittleProxIdx];
                Vector3 fwd = (midK - wrist).normalized;
                Vector3 across = (litK - idxK).normalized;
                Vector3 normal = Vector3.Cross(fwd, across);
                if (normal.sqrMagnitude < 0.0001f) normal = Vector3.up;
                else normal.Normalize();
                Quaternion palmRot = Quaternion.LookRotation(fwd, normal);
                Vector3 palmPos = jointValid[PalmIdx] ? worldJoints[PalmIdx] : (wrist + midK) * 0.5f;
                float palmLen = Vector3.Distance(wrist, midK) * 0.92f;
                float palmWid = Vector3.Distance(idxK, litK) * 1.18f;
                palmPlate.gameObject.SetActive(true);
                palmPlate.position = palmPos;
                palmPlate.rotation = palmRot;
                palmPlate.localScale = new Vector3(Mathf.Clamp(palmWid, .048f, .086f), .019f, Mathf.Clamp(palmLen, .052f, .092f));

                wristCuff.gameObject.SetActive(true);
                wristCuff.position = wrist - fwd * 0.008f;
                wristCuff.rotation = palmRot;
                wristCuff.localScale = new Vector3(.044f, .024f, .018f);
            }
            else
            {
                palmPlate.gameObject.SetActive(false);
                wristCuff.gameObject.SetActive(false);
            }

            // Keep fingertips clean & natural (no yellow/colored tip dots).
            if (thumbGlow.gameObject.activeSelf) thumbGlow.gameObject.SetActive(false);
            if (indexGlow.gameObject.activeSelf) indexGlow.gameObject.SetActive(false);
        }

        public void Dispose()
        {
            void Drop(UnityEngine.Object obj)
            {
                if (obj == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
                else UnityEngine.Object.DestroyImmediate(obj);
            }
            paw?.Dispose();
            Drop(enamelSkin);
            Drop(enamelCuff);
            Drop(tipGlowMat);
            Drop(pinchGlowMat);
            Drop(jointMesh);
            Drop(boneMesh);
            Drop(palmMesh);
            Drop(cuffMesh);
            Drop(root);
        }
    }
}
