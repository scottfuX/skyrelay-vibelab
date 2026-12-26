using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    // Batch-mode snapshots of runtime meshes. No scene or player preferences are saved.
    public static class ArchipelagoArtChecks
    {
        public static void Capture()
        {
            var folder=Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            if(string.IsNullOrEmpty(folder)) throw new ArgumentException("Set SKYRELAY_SEQUENCE_DIR");
            Directory.CreateDirectory(folder);
            var camera=Camera.main;
            bool ownCamera=!camera;
            if(ownCamera)
            {
                camera=new GameObject("Survey camera").AddComponent<Camera>();
                camera.tag="MainCamera";
            }
            Vector3 position=camera.transform.position;
            Quaternion rotation=camera.transform.rotation;
            float fov=camera.fieldOfView;
            var oldTarget=camera.targetTexture;
            var previous=RenderTexture.active;
            var rt=new RenderTexture(1440,900,24) { antiAliasing=4 };
            var frame=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var host=new GameObject("Coast survey");
            var game=host.AddComponent<SkyrelayGame>();
            const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
            var type=typeof(SkyrelayGame);
            void Run(string name,params object[] args) => type.GetMethod(name,Flags).Invoke(game,args);
            T Get<T>(string name) => (T)type.GetField(name,Flags).GetValue(game);
            void Require(bool ok,string reason)
            {
                if(!ok) throw new InvalidOperationException("Coast survey failed: "+reason);
            }
            MatchModel Load(int mission)
            {
                Run("LoadMission",mission);
                type.GetField("clock",Flags).SetValue(game,2f);
                Run("RefreshVisuals",0f);
                var model=Get<MatchModel>("match");
                var root=Get<Transform>("towerRoot");
                Require((bool)root.Find("Sea fog")==model.HasWarFog,"fog mount");
                return model;
            }
            void Snap(string name,float seconds=0)
            {
                Run("RefreshVisuals",seconds);
                camera.Render();
                RenderTexture.active=rt;
                frame.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                File.WriteAllBytes(Path.Combine(folder,name+".png"),frame.EncodeToPNG());
            }
            void Wide()
            {
                camera.transform.position=new Vector3(0,1.99f,.10f);
                camera.transform.LookAt(new Vector3(0,1.005f,1.35f));
                camera.fieldOfView=58;
            }
            try
            {
                Run("Start");
                camera.targetTexture=rt;
                Wide();
                foreach(string key in new[]{"Enamel","SeaFog","Horizon","Cloudbank"})
                {
                    var shader=Resources.Load<Shader>(key);
                    Require(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),key);
                }
                var harbor=Load(0);
                Snap("Day");
                harbor.Time=32;
                Snap("Night");
                var bay=Load(23);
                const int target=8;
                var shore=Get<Transform>("towerRoot").Find("Tower "+target);
                Require(!bay.VisibleTo(1,target) && !shore.gameObject.activeSelf,"unknown");
                Snap("Closed");
                bay.TestSetHands(new[]{CardKind.ScoutFlare},Array.Empty<CardKind>());
                Require(bay.CastCard(1,0,target),"flare");
                Run("RefreshVisuals",0f);
                void CheckClear(MatchModel model)
                {
                    var sheet=Get<Transform>("towerRoot").Find("Sea fog").GetComponent<MeshFilter>().sharedMesh;
                    var positions=sheet.vertices;
                    var field=sheet.colors;
                    var relief=sheet.uv2;
                    foreach(var t in model.Towers)
                    {
                        if(!model.VisibleTo(1,t.Index)) continue;
                        var site=Get<Transform>("towerRoot").Find("Tower "+t.Index).localPosition;
                        for(int n=0;n<positions.Length;n++)
                        {
                            Vector2 delta=new Vector2(positions[n].x,positions[n].z)-new Vector2(site.x,site.z);
                            if(delta.sqrMagnitude>t.Radius*t.Radius) continue;
                            Require(field[n].r==0 && field[n].g==0 && relief[n].x<=0,"mist across visible coast");
                        }
                    }
                }
                CheckClear(bay);
                Snap("FirstSight");
                Snap("Revealed",.55f);
                Require(shore.gameObject.activeSelf,"revealed");
                var fx=Get<object>("effects");
                int Pending(string name) => ((System.Collections.ICollection)fx.GetType().GetField(name,Flags).GetValue(fx)).Count;
                Run("ImpactVisible",shore.localPosition,2,ImpactKind.Contact);
                Require(Pending("bursts")>0,"visible contact");
                bay.Time+=12.1f;
                Run("RefreshVisuals",0f);
                Require(!shore.gameObject.activeSelf && bay.KnownTo(1,target),"immediate occlusion");
                Require(Pending("bursts")==0 && Pending("cardEffects")==0,"stale contact or card effect");
                Snap("Remembered",.53f);
                var fight=Load(24);
                fight.TestSetHands(new[]{ CardKind.Rally, CardKind.CloudBridge },Array.Empty<CardKind>());
                fight.Towers[0].IronWallUntil=.1f;
                Run("RefreshVisuals",0f);
                fight.Time=.15f;
                Require(fight.Send(0,3,1),"dispatch");
                Run("RefreshVisuals",0f);
                Require(Pending("signals")>=2,"shield expiry and dispatch");
                Snap("Launch",.18f);
                Require(fight.CastCard(1,0,0),"rally");
                Snap("Rally",.45f);
                Run("RefreshVisuals",.92f);
                Require(fight.CastCard(1,0),"bridge");
                Snap("Bridge",.37f);
                Run("RefreshVisuals",1.5f);
                Require(Pending("signals")==0 && Pending("cardEffects")==0,"effect timeout");
                foreach(int mission in new[]{24,25,26})
                {
                    var match=Load(mission);
                    match.Time=16;
                    Snap("Forecast-"+mission);
                    match.Time+=5;
                    Require(match.EventActive,"weather");
                    Run("RefreshVisuals",0f);
                    Snap("Active-"+mission,.74f);
                    if(mission==26)
                    {
                        Require(match.SkyEvent==4 && match.SightRadius(0)<4,"eclipse");
                        match.Time=32;
                        Run("RefreshVisuals",0f);
                        Snap("Restored",.51f);
                        Require(match.SightRadius(0)>4,"restoration");
                        match.Time=51;
                        Require(match.SkyEvent==3 && match.EventActive,"tailwind");
                        Snap("Tailwind",.51f);
                    }
                }
                // Fixed-camera detail study using chart 25. Occupy two lookouts for this shot.
                var table=Load(25);
                table.Towers[3].Owner=table.Towers[6].Owner=1;
                Run("RefreshVisuals",0f);
                var board=Get<Transform>("boardRoot");
                camera.transform.position=board.TransformPoint(new Vector3(-1.97f,5.68f,-8.17f));
                camera.transform.LookAt(board.TransformPoint(new Vector3(-1.97f,.38f,-1.26f)));
                camera.fieldOfView=43;
                Snap("Detail",.58f);
                var joint=Load(28);
                foreach(var t in joint.Towers) if(t.Index!=6 && t.Index!=12) t.Owner=1;
                Wide();
                Run("RefreshVisuals",0f);
                CheckClear(joint);
                Snap("JointSight");
                Load(28);
                // Use a bound delegate, avoiding reflection allocations in the measured loop.
                var tick=(Action)Delegate.CreateDelegate(typeof(Action),game,type.GetMethod("TickArchipelagoArt",Flags));
                for(int i=0;i<5;i++) tick();
                long start=GC.GetAllocatedBytesForCurrentThread();
                for(int i=0;i<64;i++) tick();
                long bytes=GC.GetAllocatedBytesForCurrentThread()-start;
                Debug.Log("Steady archipelago Tick, 64 calls, editor thread allocated bytes = "+bytes);
                var old=Get<Transform>("towerRoot").Find("Sea fog").GetComponent<MeshFilter>().sharedMesh;
                Load(0);
                Require(!old,"old mesh survived remount");
                Debug.Log("Archipelago art checks passed in "+folder);
            }
            finally
            {
                camera.targetTexture=oldTarget;
                RenderTexture.active=previous;
                camera.transform.SetPositionAndRotation(position,rotation);
                camera.fieldOfView=fov;
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(frame);
                rt.Release();
                Object.DestroyImmediate(rt);
                if(ownCamera) Object.DestroyImmediate(camera.gameObject);
            }
        }
    }
}
