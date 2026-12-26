using System;
using System.Reflection;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.Hands;
using UnityEngine.XR.Hands.Processing;
using UnityEngine.XR.Hands.ProviderImplementation;

namespace Skyrelay.EditorTools
{
    // Independent wrist-relative fixtures (mm), never derived from demo joints.
    // Exercise the XR Hands reader, including the native joint buffer and loss.
    sealed class PawTrackingChecks : IDisposable
    {
        static readonly Vector3[] Open={
            new(0,0,0),new(0,0,47),
            new(-17,-6,29),new(-38,-12,51),new(-53,-18,70),new(-60,-27,91),
            new(-13,0,30),new(-27,1,82),new(-31,0,119),new(-32,-6,140),new(-31,-15,156),
            new(-4,1,29),new(-8,3,88),new(-9,2,128),new(-8,-7,152),new(-7,-18,168),
            new(7,0,28),new(12,1,83),new(15,-1,120),new(16,-9,142),new(16,-21,156),
            new(15,-2,24),new(29,-4,73),new(35,-6,102),new(39,-14,118),new(40,-25,130)
        };
        static readonly Vector3[] Closed={
            new(0,0,0),new(0,0,47),
            new(-16,-9,29),new(-31,-31,55),new(-29,-48,84),new(-18,-49,111),
            new(-13,0,30),new(-27,1,82),new(-26,2,119),new(-21,-18,124),new(-18,-38,111),
            new(-4,1,29),new(-8,3,88),new(-7,-12,124),new(-6,-34,131),new(-5,-50,121),
            new(7,0,28),new(12,1,83),new(15,-20,112),new(17,-41,111),new(17,-52,98),
            new(15,-2,24),new(29,-4,73),new(34,-21,95),new(36,-37,94),new(37,-45,80)
        };
        readonly XRHand hand;
        readonly object rig;
        readonly MethodInfo update;
        readonly float sign,scale;
        readonly Transform origin;

        public PawTrackingChecks(object controller,bool right)
        {
            sign=right?1:-1;
            scale=right?.001f:.0009f;
            rig=controller.GetType().GetField("Rig").GetValue(controller);
            update=rig.GetType().GetMethod("UpdateFromXRHand");
            object boxed=XRHandProviderUtility.CreateHand(right?Handedness.Right:Handedness.Left,Allocator.Persistent);
            typeof(XRHand).GetProperty("isTracked").SetValue(boxed,true);
            hand=(XRHand)boxed;
            origin=new GameObject("Test tracking origin").transform;
            origin.SetPositionAndRotation(new Vector3(.1f,1.2f,-.05f),Quaternion.Euler(0,17,0));
        }

        bool Feed(XRHand h,float pinch) => (bool)update.Invoke(rig,new object[]{
            h,origin,1f,false,pinch>.84f,pinch,Color.white,Color.white,Color.white});

        public void Apply(Vector3 anchor,Quaternion pose,float pinch)
        {
            var joints=hand.GetRawJointArray();
            for(int i=0;i<joints.Length;i++)
            {
                var p=Vector3.Lerp(Open[i],Closed[i],pinch)-new Vector3(-18,-43.5f,111);
                p.x*=sign;
                var local=origin.InverseTransformPoint(anchor+pose*(scale*p));
                joints[i]=XRHandProviderUtility.CreateJoint(hand.handedness,XRHandJointTrackingState.Pose,
                    XRHandJointIDUtility.FromIndex(i),new Pose(local,Quaternion.Inverse(origin.rotation)*pose));
            }
            if (!Feed(hand,pinch)) throw new Exception("XR fixture rejected");
            if(pinch<.9999f) return;
            var hit=(Vector3)rig.GetType().GetProperty("PinchCenterWorld").GetValue(rig);
            if(Vector3.Distance(hit,anchor)>.0001f) throw new Exception("Pinch centre moved");
        }

        public static void Contact(object controller,Vector3 anchor,string label)
        {
            var rig=controller.GetType().GetField("Rig").GetValue(controller);
            var paw=rig.GetType().GetField("paw",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(rig);
            var renderer=(SkinnedMeshRenderer)paw.GetType().GetField("renderer",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(paw);
            var snapshot=new Mesh();
            try
            {
                renderer.BakeMesh(snapshot);
                var vertices=snapshot.vertices;
                var weights=renderer.sharedMesh.boneWeights;
                var colors=renderer.sharedMesh.colors;
                float thumb=1,index=1;
                for(int i=0;i<vertices.Length;i++)
                {
                    if (weights[i].weight0 < .999f || colors[i].a < .999f) continue;
                    float d=Vector3.Distance(renderer.transform.TransformPoint(vertices[i]),anchor);
                    if(weights[i].boneIndex0==2) thumb=Mathf.Min(thumb,d);
                    if(weights[i].boneIndex0==1) index=Mathf.Min(index,d);
                }
                Debug.Log($"Paw contact {label} thumb {thumb*1000:F2} mm index {index*1000:F2} mm, {vertices.Length} vertices");
                if(Mathf.Max(thumb,index)>.003f) throw new Exception("Missed visual contact");
            }
            finally { UnityEngine.Object.DestroyImmediate(snapshot); }
        }

        public void Loss()
        {
            var joints=hand.GetRawJointArray();
            joints[10]=default;
            bool Visible() => (bool)rig.GetType().GetProperty("Visible").GetValue(rig);
            if(Feed(hand,1) || Visible()) throw new Exception("Invalid index stayed visible");
            Apply(new Vector3(0,1,.5f),Quaternion.identity,0);
            if(Feed(default,0) || Visible()) throw new Exception("Tracking loss stayed visible");
            Debug.Log("PASS XRHand joint and tracking loss "+hand.handedness);
        }

        public void Dispose()
        {
            XRHandProviderUtility.DisposeHand(hand);
            UnityEngine.Object.DestroyImmediate(origin.gameObject);
        }
    }
}
