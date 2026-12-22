using System;
using System.IO;
using System.Reflection;
using Unity.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Skyrelay.EditorTools
{
    // Run in batch mode with SKYRELAY_AUTO_DEMO=1 to skip first-run training.
    // AudioRenderer captures the actual listener, including positional battle cues.
    [InitializeOnLoad]
    static class SoundCheck
    {
        const int Fps=15, Shot=6*Fps;
        static readonly bool Harbor=Environment.GetEnvironmentVariable("HARBOR_FILM")=="1";
        static readonly int Frames=Harbor?44*Fps:4*Shot;
        const string Key="Skyrelay.Music.v1", Active="Skyrelay.SoundCheck";
        const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
        static readonly string Dir=Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
        static readonly int[] Missions={0,2,3,21};
        static readonly Vector3 Head=new Vector3(0,1.56f,0);
        static int last,frame,target,previous;
        static bool looped;
        static SkyrelayGame game;
        static AudioSource music;
        static Camera cam;
        static Texture2D img;
        static RenderTexture rt;
        static BinaryWriter mix;
        static SoundCheck()
        {
            if(SessionState.GetBool(Active,false)) EditorApplication.update+=Tick;
        }
        public static void Run()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            SessionState.SetInt(Active+"Old",PlayerPrefs.GetInt(Key,-1));
            PlayerPrefs.DeleteKey(Key);
            SessionState.SetBool(Active,true);
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
            EditorApplication.EnterPlaymode();
        }
        static void Call(string method,params object[] args) => typeof(SkyrelayGame).GetMethod(method,Flags).Invoke(game,args);
        static T Read<T>(string key) => (T)typeof(SkyrelayGame).GetField(key,Flags).GetValue(game);
        static void Check(bool ok,string message)
        {
            if(!ok) throw new Exception(message);
        }
        static void Press(int index)
        {
            foreach(var button in Read<Transform>("towerRoot").GetComponentsInChildren<InteractiveTarget>())
                if(button.Kind==InteractiveKind.Tower && button.Index==index)
                {
                    Call("TriggerDown",Read<object>("mouseHand"),button);
                    return;
                }
            throw new Exception("Tower missing");
        }
        static void Select()
        {
            var m=Read<MatchModel>("match");
            foreach(var source in m.Towers)
            foreach(var dest in m.Towers)
                if(source.Owner==MatchModel.PlayerSide && dest.Owner!=source.Owner &&
                    m.PreviewGroup(1<<source.Index,dest.Index,source.Owner).Routes>0)
                {
                    Press(source.Index);
                    target=dest.Index;
                    Debug.Log($"Order {frame} from {source.Index} to {target}");
                    return;
                }
            throw new Exception("No route");
        }
        static void Start()
        {
            game=UnityEngine.Object.FindFirstObjectByType<SkyrelayGame>();
            typeof(SkyrelayGame).GetField("autoDemoEnabled",Flags).SetValue(game,false);
            music=game.transform.Find("Floating Harbor").GetComponent<AudioSource>();
            cam=Camera.main;
            cam.transform.SetPositionAndRotation(Head,Quaternion.Euler(34,0,0));
            cam.fieldOfView=78;
            Call("TestEnableGiantTabletop",Head,0f);
            rt=new RenderTexture(1440,900,24){antiAliasing=4};
            img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            cam.targetTexture=rt;
            Time.captureFramerate=Fps;
            music.timeSamples=0;
            music.volume=0;
            Debug.Log($"Listener {AudioSettings.speakerMode} rate {AudioSettings.outputSampleRate}, clip {music.clip.samples} at {music.clip.frequency} loop {music.loop} {music.clip.loadType}");
            Check(AudioRenderer.Start(),"No listener capture");
            mix=new BinaryWriter(File.Create(Path.Combine(Dir,"sound.raw")));
        }
        static void Pilot()
        {
            int t=frame-12*Fps;
            if(frame==0 || t==0)
            {
                Call("LoadMission",t<0?0:20);
                if (t==0) HarborTrials.Deal(Read<MatchModel>("match"),101);
                Call("RefreshVisuals",0f);
            }
            if(t<0) return;
            var m=Read<MatchModel>("match");
            Transform board=Read<Transform>("boardRoot");
            Vector3 Point(int i)
            {
                var a=m.Towers[i];
                return board.TransformPoint(new Vector3(a.Position.x,a.Height+.95f,a.Position.y));
            }
            if(t<=36)
            {
                float progress=Mathf.SmoothStep(0,1,(t-12)/15f);
                var p=Vector3.Lerp(Point(0),Point(1),progress)+Vector3.up*(.048f*Mathf.Sin(progress*Mathf.PI));
                Call("TestSetOpticalHandDirect",true,t<36,p,Quaternion.Euler(34,-20,-10),t>=9 && t<32?.97f:.02f,60f+t/(float)Fps);
                Call("RefreshVisuals",0f);
            }
            if(t==40) Check(m.Orders==1,"pinch dispatch");
            if(t==68) { Press(2); Press(1); }
            if(t==108) { Press(0); Press(3); }
            if(t==151) Call("ClickButton","pause");
            if(t==163) { Press(2); Press(3); }
            if(t==187) Call("ClickButton","pause");
            if(t>=225 && (t-225)%38==0 && m.State==MatchState.Playing)
                Debug.Log($"Pilot {t} command {HarborTrials.Command(m,1)}");
            if(t%15==0) Debug.Log($"Pilot {t} battle {m.Time:F2} orders {m.Orders} warning {m.WarningTarget} flags {m.State}");
        }
        static void Capture()
        {
            if(Harbor) Pilot();
            else
            {
                int t=frame%Shot, shot=frame/Shot;
                if(t==0) Call("LoadMission",Missions[shot]);
                if(t==24) Select();
                if(t==34) Press(target);
                if(t==40) Check(Read<MatchModel>("match").Time>0,"Order failed");
                float lean=shot==0 ? Mathf.Pow(Mathf.Sin(Mathf.PI*t/Shot),2):0;
                cam.transform.SetPositionAndRotation(Head+new Vector3(.085f,-.028f,.022f)*lean,Quaternion.Euler(34+4*lean,0,0));
                if(t==0) Call("RefreshVisuals",0f);
            }
            cam.Render();
            RenderTexture.active=rt;
            img.ReadPixels(new Rect(0,0,img.width,img.height),0,0);
            RenderTexture.active=null;
            File.WriteAllBytes(Path.Combine(Dir,$"frame{frame:D4}.jpg"),img.EncodeToJPG(96));
        }
        static void Probe(int t)
        {
            switch(t)
            {
                case 0: Call("ClickButton","map"); Call("ClickButton","music"); break;
                case 15:
                    Check(!music.isPlaying && PlayerPrefs.GetInt(Key)==0,"Music off");
                    Call("ClickButton","music"); Call("ClickButton","map"); break;
                case 34:
                    Check(music.isPlaying && PlayerPrefs.GetInt(Key)==1,"Music on");
                    Call("ClickButton","pause"); break;
                case 49: Check(!music.isPlaying,"Pause"); Call("ClickButton","pause"); break;
                case 65:
                    Check(music.isPlaying,"Resume");
                    Call("OnApplicationFocus",false); Call("OnApplicationPause",true);
                    Call("OnApplicationFocus",true); break;
                case 70: Check(!music.isPlaying,"Suspended"); Call("OnApplicationPause",false); break;
                case 80: case 85: Call("ClickButton","reset"); break;
                case 95:
                    int count=0;
                    foreach(var src in game.GetComponentsInChildren<AudioSource>())
                        if(src.clip==music.clip) count++;
                    Check(count==1 && music.isPlaying && music.time>20,"Transport after restart");
                    Debug.Log("PASS music, preference, pause, focus/suspend, restart, source count");
                    break;
            }
        }
        static void Tick()
        {
            if(!EditorApplication.isPlaying || Time.frameCount<3 || last==Time.frameCount) return;
            last=Time.frameCount;
            try
            {
                if(game==null) { Start(); return; }
                if(frame<Frames) Capture();
                else Probe(frame-Frames);
                int n=AudioRenderer.GetSampleCountForCaptureFrame();
                using(var data=new NativeArray<float>(n*2,Allocator.Temp))
                {
                    Check(n>0 && AudioRenderer.Render(data),"Render failed");
                    for(int i=0;i<data.Length;i++) mix.Write(data[i]);
                }
                if(frame%30==0 || frame>=Frames && frame<Frames+95 && frame%5==0)
                    Debug.Log($"Mix {frame} count {n} play {music.isPlaying} sample {music.timeSamples} volume {music.volume}");
                if(frame>Frames+95 && previous>music.clip.samples*.96f && music.timeSamples<music.clip.samples*.04f)
                {
                    Debug.Log($"PASS loop {previous} to {music.timeSamples}");
                    looped=true;
                }
                previous=music.timeSamples;
                if(frame++>Fps*106)
                {
                    Check(looped && music.isPlaying,"Loop failed");
                    Finish(0);
                }
            }
            catch(Exception ex) {Debug.LogException(ex); Finish(1);}
        }
        static void Finish(int status)
        {
            EditorApplication.update-=Tick;
            SessionState.EraseBool(Active);
            int old=SessionState.GetInt(Active+"Old",-1);
            if(old==-1) PlayerPrefs.DeleteKey(Key);
            else PlayerPrefs.SetInt(Key,old);
            PlayerPrefs.Save();
            mix?.Dispose();
            AudioRenderer.Stop();
            Time.captureFramerate=0;
            EditorApplication.Exit(status);
        }
    }
}
