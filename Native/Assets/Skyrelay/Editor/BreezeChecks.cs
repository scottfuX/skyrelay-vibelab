using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    public static class BreezeChecks
    {
        public static void Capture()
        {
            string dir=Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            Camera cam=Camera.main;
            if (!cam)
            {
                cam=new GameObject("Camera").AddComponent<Camera>();
                cam.tag="MainCamera";
            }
            var game=new GameObject("Depth checks").AddComponent<SkyrelayGame>();
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Call(string method,params object[] args) => typeof(SkyrelayGame).GetMethod(method,flags).Invoke(game,args);
            T Read<T>(string key) => (T)typeof(SkyrelayGame).GetField(key,flags).GetValue(game);
            Call("Start");
            var board=Read<Transform>("boardRoot");
            var head=new Vector3(0,1.56f,0);
            Call("TestEnableGiantTabletop",head,0f);
            cam.fieldOfView=78;
            var rt=new RenderTexture(1440,900,24){antiAliasing=4};
            var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            RenderTexture.active=cam.targetTexture=rt;
            void Snap(string name,float x=0,bool lean=false,float yaw=0)
            {
                Vector3 center=head+(lean?new Vector3(.16f,-.09f,.095f):Vector3.zero);
                cam.transform.SetPositionAndRotation(center,Quaternion.Euler(34,yaw,0));
                Call("RefreshVisuals",0f);
                cam.transform.position+=cam.transform.right*x;
                cam.Render();
                img.ReadPixels(new Rect(0,0,img.width,img.height),0,0);
                File.WriteAllBytes(Path.Combine(dir,name+".png"),img.EncodeToPNG());
                Debug.Log($"Pose {name} board {board.position:F4} scale {board.lossyScale.x} centre pixel {cam.WorldToScreenPoint(board.position):F3}");
            }
            try
            {
                foreach(int n in new[]{0,1,2,3,7,11,15,21})
                {
                    Call("LoadMission",n);
                    typeof(SkyrelayGame).GetField("clock",flags).SetValue(game,2f);
                    Snap("Map"+n);
                    if(n!=0) continue;
                    Snap("Left",-.032f);
                    Snap("Right",.032f);
                    Snap("Lean",0,true);
                    Snap("Turn",0,false,32);
                    Call("ClickButton","map");
                    Snap("Menu");
                    Call("ClickButton","map");
                    var sky=game.transform.Find("Cloud sea").GetChild(0).GetComponent<Renderer>().sharedMaterial;
                    Call("RefreshVisuals",11f);
                    var whale=game.transform.Find("Far weather/Whale");
                    float range=Vector3.Distance(whale.position,head);
                    if (range<5.3f || range>5.5f) throw new Exception("Whale pass "+range);
                    Snap("NearLeft",-.032f);
                    Snap("NearRight",.032f);
                    Debug.Log($"PASS near whale distance {range:F3}m");
                    Call("RefreshVisuals",1f);
                    Snap("Cloud");
                    Vector4 weight=sky.GetVector("_Weather");
                    if(weight.y<.99f) throw new Exception("cloud transition");
                    Call("ClickButton","pause");
                    Call("RefreshVisuals",15f);
                    if(sky.GetVector("_Weather")!=weight) throw new Exception("weather advanced during pause");
                    Call("ClickButton","pause");
                    Call("RefreshVisuals",13f);
                    Snap("Shower");
                    var curtain=game.transform.Find("Far weather/Distant rain").GetComponent<Renderer>();
                    var wet=img.GetPixels32();
                    var mat=curtain.sharedMaterial;
                    Debug.Log($"Rain enabled {curtain.gameObject.activeInHierarchy} {curtain.enabled} {curtain.isVisible} {curtain.bounds} {mat.GetVector("_Mist")} {mat.GetFloat("_Clock")}");
                    curtain.enabled=false;
                    Snap("NoDrops");
                    curtain.enabled=true;
                    var dry=img.GetPixels32();
                    int changed=0;
                    for(int p=0;p<wet.Length;p++)
                        if(Math.Abs(wet[p].r-dry[p].r)>3) changed++;
                    Debug.Log($"Rain changed {changed} pixels");
                    if(changed<1000) throw new Exception("Rain not rendering");
                    if(sky.GetVector("_Weather").z<.99f) throw new Exception("rain transition");
                    Call("RefreshVisuals",11f);
                    Snap("Clear");
                    if(sky.GetVector("_Weather").x<.99f || Read<MatchModel>("match").Time!=0)
                        throw new Exception("weather changed simulation");
                    Debug.Log("PASS harbor idle weather, pause, clear and clock");

                }
            }
            finally
            {
                RenderTexture.active=old;
                cam.targetTexture=null;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(img);
                Object.DestroyImmediate(game.gameObject);
            }
            EditorApplication.Exit(0);
        }
    }
}
