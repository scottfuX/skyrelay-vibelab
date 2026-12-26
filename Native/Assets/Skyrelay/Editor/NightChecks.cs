using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    // Render through the runtime camera and clock, without modifying saves or scene assets.
    public static class NightChecks
    {
        public static void Capture()
        {
            var output = Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            Directory.CreateDirectory(output);
            int frames = int.TryParse(Environment.GetEnvironmentVariable("NIGHT_FRAMES"), out int count) ? count : 2;
            var camera = Camera.main;
            if (!camera)
            {
                camera = new GameObject("Night camera").AddComponent<Camera>();
                camera.tag = "MainCamera";
            }
            var game = new GameObject("Night check").AddComponent<SkyrelayGame>();
            const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var type = typeof(SkyrelayGame);
            void Call(string method, params object[] args) => type.GetMethod(method, flags).Invoke(game, args);
            T Field<T>(string name) => (T)type.GetField(name, flags).GetValue(game);
            void Set(string name, object value) => type.GetField(name, flags).SetValue(game, value);
            Call("Start");

            var board = Field<Transform>("boardRoot");
            var root = Field<Transform>("towerRoot");
            var voyage = Field<Voyage>("voyage");
            var rt = new RenderTexture(1440,900,24) {antiAliasing=4};
            var image = new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var previous = RenderTexture.active;
            camera.targetTexture = rt;
            RenderTexture.active = rt;
            void Snap(string name)
            {
                camera.Render();
                image.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0);
                File.WriteAllBytes(Path.Combine(output, name+".png"), image.EncodeToPNG());
            }
            void Load(int index)
            {
                Call("LoadMission", index);
                if(index==21)
                    Field<MatchModel>("match").TestSetHands(new[]{CardKind.Skyfire,CardKind.Conscript,CardKind.ForcedMarch},new[]{CardKind.FrostSeal,CardKind.Thunderstorm,CardKind.IronWall});
                Set("clock", 2f);
                Call("RefreshVisuals", 0f);
            }
            void Wide()
            {
                camera.transform.position = new Vector3(0,1.99f,.10f);
                camera.transform.LookAt(new Vector3(0,1.005f,1.35f));
                camera.fieldOfView = 58;
            }
            void Require(bool ok,string message)
            {
                if(!ok) throw new Exception("Night check failed "+message);
            }
            void Sequence(string name)
            {
                if(frames<=2) return;
                for(int i=0;i<frames;i++)
                {
                    Snap(name+i.ToString("D3"));
                    Call("RefreshVisuals",1f/15);
                }
            }
            try
            {
                Wide();
                Load(21);
                Snap("Night");
                Require(voyage.Night==1 && game.transform.Find("Far weather/Distant rain").gameObject.activeSelf,"chapter 4");
                Sequence("Storm");
                Set("clock",2f);
                voyage.Region(0,false);
                Call("RefreshVisuals",0f);
                Snap("DayControl");
                Load(7);
                Require(voyage.Night==0 && !game.transform.Find("Far weather/Distant rain").gameObject.activeSelf,"chapter 1");
                Snap("Mist");
                Sequence("Fog");
                Set("clock",2f);
                Call("RefreshVisuals",3f);
                Snap("MistLater");
                Load(15);
                Snap("Dusk");
                Load(0);
                Snap("HarborDay");
                var port=Field<MatchModel>("match");
                Require(port.Send(0,5,1),"harbor dispatch");
                for(int step=1;step<=330;step++)
                {
                    port.Tick(.1f);
                    Call("RefreshVisuals",.1f);
                    if(step==120) Snap("HarborDuskPlay");
                }
                Require(port.Time>=32.9f && voyage.Night==1,"harbor cycle");
                Debug.Log($"Harbor real dispatch at {port.Time:F2}s, night={voyage.Night}, state={port.State}");
                Snap("HarborNightPlay");
                Load(0);
                Field<MatchModel>("match").Time=33;
                Call("RefreshVisuals",0f);
                Snap("HarborNight");
                Field<MatchModel>("match").Time=64;
                Call("RefreshVisuals",0f);
                Require(voyage.Night==0,"dawn");
                Snap("HarborDawn");
                var previousFerry=root.Find("Tower 5/Windport/Ferry");
                Load(21);
                Require(!previousFerry && voyage.Night==1,"cleanup and restart");
                Snap("Restart");
                var kinds=new[]{"Steward","Sails","Ferry","Flywheel","Polaris","Rampart"};
                int index=0;
                foreach (var name in new[]{"Citadel","Mill","Windport","Foundry","Orrery","Bastion"})
                {
                    Load(name=="Windport"?0:21);
                    if (name=="Windport") Field<MatchModel>("match").Time=33;
                    Call("RefreshVisuals",0f);
                    Transform keep = null;
                    foreach (Transform child in root)
                    {
                        keep = child.Find(name);
                        if (keep) break;
                    }
                    if (!keep) throw new Exception("Missing "+name);
                    var inspected = Field<MatchModel>("match");
                    int tower = keep.parent.GetComponent<InteractiveTarget>().Index;
                    if (!inspected.VisibleTo(1,tower))
                    {
                        inspected.TestSetHands(new[]{CardKind.ScoutFlare},null);
                        Require(inspected.CastCard(1,0,tower),"open sight");
                        Call("RefreshVisuals",0f);
                    }
                    Transform part=keep.Find(kinds[index++]);
                    Require(part && !part.GetComponent<Collider>(),name+" attachment");
                    Vector3 start=part.localPosition;
                    Quaternion rotation=part.localRotation;
                    Set("paused",true);
                    Call("RefreshVisuals",1f);
                    Require(start==part.localPosition && rotation==part.localRotation,name+" pause");
                    Set("paused",false);
                    float zoom = name=="Windport" ? 2.55f : 1;
                    Vector3 target = keep.TransformPoint(new Vector3(0,(name=="Windport"?.52f:.84f)*zoom,0));
                    camera.transform.position = target + new Vector3(-1.2f,1.7f,-3.8f)*keep.lossyScale.x*zoom;
                    camera.transform.LookAt(target);
                    camera.fieldOfView = name=="Foundry" ? 41 : 38;
                    for(int i=0;i<frames;i++)
                    {
                        if(i>0) Call("RefreshVisuals",frames==2?.8f:1f/15);
                        Snap(name+i.ToString("D3"));
                    }
                    float moved=Vector3.Distance(start,part.localPosition);
                    float turned=Quaternion.Angle(rotation,part.localRotation);
                    Require(moved>.01f || turned>1,name+" movement");
                    var state=Field<MatchModel>("match").Towers[keep.parent.GetComponent<InteractiveTarget>().Index];
                    state.Owner=1;
                    Call("RefreshVisuals",0f);
                    var block=new MaterialPropertyBlock();
                    part.GetComponent<Renderer>().GetPropertyBlock(block);
                    Require(block.GetVector("_Dye")== (Vector4)Voyage.Factions[1].linear,name+" owner");
                    var scale=board.localScale;
                    var local=part.localPosition;
                    float size=part.lossyScale.x;
                    board.localScale=scale*.6f;
                    Call("RefreshVisuals",0f);
                    Require(part.localPosition==local && Mathf.Abs(part.lossyScale.x-.6f*size)<.0001f,name+" scale");
                    board.localScale=scale;
                    Debug.Log($"Motion PASS {name}/{part.name} local shift {moved:F3} rotation {turned:F2} deg, pause, owner, scale");

                }
                Debug.Log($"Night checks complete. {frames} frames per settlement.");
            }
            finally
            {
                camera.targetTexture=null;
                RenderTexture.active=previous;
                Object.DestroyImmediate(image);
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(game.gameObject);
                Object.DestroyImmediate(camera.gameObject);
            }
            EditorApplication.Exit(0);
        }
    }
}
