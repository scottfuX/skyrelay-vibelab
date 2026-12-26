using System;
using System.IO;
using System.Collections;
using UnityEditor;
using UnityEditor.SceneManagement;
using System.Reflection;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Skyrelay.EditorTools
{
    [InitializeOnLoad]
    public static class FlightChecks
    {
        const string Active="Skyrelay.FlightCapture";
        static IEnumerator frames;
        static int last;
        static FlightChecks()
        {
            if(SessionState.GetBool(Active,false)) EditorApplication.update+=Tick;
        }

        // Batch mode without -quit. Advance an actual player frame per sample
        // so Unity evaluates the hand's skinned mesh before the next readback.
        public static void Capture()
        {
            if(Environment.GetEnvironmentVariable("SKYRELAY_AUTO_DEMO")!="1" && Environment.GetEnvironmentVariable("ARCH_BOOT")!="1")
                throw new InvalidOperationException("Set SKYRELAY_AUTO_DEMO=1 to bypass first-run lessons");
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity");
            SessionState.SetBool(Active,true);
            EditorApplication.update-=Tick;
            EditorApplication.update+=Tick;
            EditorApplication.EnterPlaymode();
        }

        static void Tick()
        {
            if(!EditorApplication.isPlaying || Time.frameCount<4 || last==Time.frameCount) return;
            last=Time.frameCount;
            int status=0;
            try
            {
                frames??=Record();
                if(frames.MoveNext()) return;
            }
            catch(Exception e) { Debug.LogException(e); status=1; }
            SessionState.EraseBool(Active);
            EditorApplication.update-=Tick;
            EditorApplication.Exit(status);
        }

        static IEnumerator Record()
        {
            string dir=Environment.GetEnvironmentVariable("SKYRELAY_SEQUENCE_DIR");
            var cam=Camera.main;
            var game=Object.FindAnyObjectByType<SkyrelayGame>();
            game.enabled=false;
            const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
            void Call(string method,params object[] args) => typeof(SkyrelayGame).GetMethod(method,flags).Invoke(game,args);
            T Read<T>(string key) => (T)typeof(SkyrelayGame).GetField(key,flags).GetValue(game);
            Time.captureFramerate=24;
            var board=Read<Transform>("boardRoot");
            var head=new Vector3(0,1.56f,0);
            Call("TestEnableGiantTabletop",head,0f);
            cam.fieldOfView=72;
            Call("TestSetOpticalHandDirect",true,false,head,Quaternion.identity,0f,60f);
            Call("TestSetOpticalHandDirect",false,false,head,Quaternion.identity,0f,60f);
            var rt=new RenderTexture(1440,900,24){antiAliasing=4};
            var img=new Texture2D(rt.width,rt.height,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            cam.targetTexture=rt;
            const int fps=24;
            bool quick=Environment.GetEnvironmentVariable("FLIGHT_QUICK")=="1";
            void Snap(string name,int frame,float pitch,float dt)
            {
                cam.transform.SetPositionAndRotation(head,Quaternion.Euler(pitch,0,0));
                Call("RefreshVisuals",dt);
                if(quick && frame%12!=0 && frame!=62 && frame!=78) return;
                cam.Render();
                RenderTexture.active=rt;
                img.ReadPixels(new Rect(0,0,img.width,img.height),0,0,false);
                RenderTexture.active=old;
                File.WriteAllBytes(Path.Combine(dir,$"{name}{frame:D4}.jpg"),img.EncodeToJPG(94));
            }
            try
            {
                if(Environment.GetEnvironmentVariable("ARCH_BOOT")=="1")
                {
                    yield return null;
                    Snap("Startup",0,39,0);
                    Debug.Log($"Startup lesson {Read<int>("lesson")} demo {Read<bool>("autoDemoEnabled")}");
                    yield break;
                }
                MatchModel match;
                if(Environment.GetEnvironmentVariable("PAW_ONLY")!="1")
                {
                    Call("LoadMission",1);
                    match=Read<MatchModel>("match");
                    match.Send(0,1,1);
                    match.Tick(8);
                    if(match.State!=MatchState.Won) throw new Exception("No victory");
                    for(int i=0;i<4*fps;i++) { Snap("Win",i,32,1f/fps); yield return null; }
                    foreach(int level in new[]{0,20})
                    {
                        Call("LoadMission",level);
                        for(int i=0;i<22*fps;i++)
                        {
                            float t=i/(float)fps;
                            float pitch=32-16*(Mathf.SmoothStep(0,1,t/4)-Mathf.SmoothStep(0,1,(t-17)/4));
                            Snap(level==0?"Day":"Night",i,pitch,1f/fps);
                            if(!quick || i%12==0) yield return null;
                        }
                    }
                }
                Call("LoadMission",0);
                Call("SetSkin",3,false);
                Call("ClickButton","map");
                Call("ClickButton","skin");
                yield return null;
                Snap("Menu",0,35,0);
                Call("ClickButton","map");
                Call("ClickButton","map");
                match=Read<MatchModel>("match");
                Vector3 Tower(int i)
                {
                    return board.Find("Towers/Tower "+i).TransformPoint(Vector3.up*.95f);
                }
                var a=Tower(0);
                var b=Tower(5);
                var rest=head+new Vector3(.076f,-.072f,.345f);
                for(int i=0;i<10*fps;i++)
                {
                    float t=i/(float)fps;
                    float Ease(float start,float seconds) => Mathf.SmoothStep(0,1,(t-start)/seconds);
                    float turn=Ease(1,1.6f)-Ease(3.5f,1.6f);
                    float reach=Ease(5,1.3f), drag=Ease(7,1.2f);
                    float squeeze=Ease(6.45f,.4f)-Ease(8.35f,.35f);
                    float close=Ease(3.25f,.48f)-Ease(4.22f,.45f);
                    var pos=Vector3.Lerp(rest,Vector3.Lerp(a,b,drag)+Vector3.up*(.044f*Mathf.Sin(drag*Mathf.PI)),reach);
                    var left=rest+Vector3.left*.152f;
                    var rot=Quaternion.Euler(-65+85*reach,-33*reach,180*turn-48*reach);
                    rot=Quaternion.Slerp(rot,Quaternion.Euler(-58,0,100),Ease(2.6f,.57f)-Ease(4.7f,.5f));
                    Call("TestSetOpticalHandDirect",false,t<5.6f,left,Quaternion.Euler(-65,0,-180*turn),0f,t+100);
                    Call("TestSetOpticalHandDirect",true,true,pos,rot,squeeze+close,t+100);
                    Call("AdvanceBattle",1f/fps);
                    yield return null;
                    Snap("Paw",i,24+11*reach,1f/fps);
                    if(i==96 || i==180)
                        PawTrackingChecks.Contact(Read<object>("rightHand"),pos,"Profile "+i);
                }
                if(match.Orders!=1) throw new Exception("Pinch dispatch count "+match.Orders);
                Debug.Log("PASS paw dispatch "+match.Orders);
                if(Environment.GetEnvironmentVariable("PAW_ONLY")=="1")
                {
                    Call("TestSetOpticalHandDirect",true,false,head,Quaternion.identity,0f,140f);
                    Call("LoadMission",0);
                    using var l=new PawTrackingChecks(Read<object>("leftHand"),false);
                    using var r=new PawTrackingChecks(Read<object>("rightHand"),true);
                    for(int i=0;i<5*fps;i++)
                    {
                        float t=i/(float)fps;
                        float Ease(float start,float duration) => Mathf.SmoothStep(0,1,(t-start)/duration);
                        float turn=Ease(1,1.6f)-Ease(3.5f,1.6f);
                        float close=Ease(3.25f,.48f)-Ease(4.22f,.45f);
                        var rot=Quaternion.Slerp(Quaternion.Euler(-65,0,180*turn),Quaternion.Euler(-58,0,100),Ease(2.6f,.57f)-Ease(4.7f,.5f));
                        var left=rest+Vector3.left*.152f;
                        l.Apply(left,Quaternion.Euler(-65,0,-180*turn),close);
                        r.Apply(rest,rot,close);
                        yield return null;
                        Snap("XR",i,24,1f/fps);
                        if(i==96)
                        {
                            PawTrackingChecks.Contact(Read<object>("leftHand"),left,"XR left");
                            PawTrackingChecks.Contact(Read<object>("rightHand"),rest,"XR right");
                        }
                    }
                    l.Loss();
                    r.Loss();
                }
                if(Environment.GetEnvironmentVariable("ARCH_FILM")=="1")
                {
                    Call("LoadMission",23);
                    match=Read<MatchModel>("match");
                    var slot=board.TransformPoint(new Vector3(0,-.76f,-6.75f));
                    var gather=board.TransformPoint(new Vector3(-7.04f,-.42f,-5.65f));
                    for(int i=0;i<25*fps;i++)
                    {
                        float t=i/(float)fps;
                        float Ease(float start,float duration) => Mathf.SmoothStep(0,1,(t-start)/duration);
                        bool usingCard=t>=7 && t<10.8f;
                        bool batch=t>=13.5f && t<18.1f;
                        bool tracked=t<2.9f || usingCard || batch;
                        Vector3 pos=batch?Vector3.Lerp(gather,Tower(3),Ease(14.95f,1.1f)):
                            usingCard?Vector3.Lerp(slot,Tower(11),Ease(8.25f,1.28f)):
                            Vector3.Lerp(Tower(0),Tower(2),Ease(1,.86f));
                        float pinch=Ease(.56f,.26f)-Ease(2.1f,.22f)+Ease(7.7f,.32f)-Ease(9.83f,.26f)
                            +Ease(14.1f,.21f)-Ease(14.6f,.21f)+Ease(16.75f,.21f)-Ease(17.24f,.21f);
                        Call("TestSetOpticalHandDirect",true,tracked,pos,Quaternion.Euler(28,-20,-15),pinch,210+t);
                        Call("AdvanceBattle",1f/fps);
                        yield return null;
                        Snap("Bay",i,39,1f/fps);
                        if(i%fps==0)
                            Debug.Log($"Bay {t:F1} match {match.Time:F2} orders {match.Orders} cards {match.PlayerHand.Count} fog {match.VisibleTo(1,11)} gather {Read<bool>("gathering")} sources {Read<int>("selected")}");
                    }
                    if(match.Orders<3 || !match.RewardSpent(2) || match.PlayerHand.Count!=0 || !match.KnownTo(1,11))
                        throw new Exception("Incomplete bay playthrough");
                    foreach(int level in new[]{28,25,26})
                    {
                        Call("LoadMission",level);
                        match=Read<MatchModel>("match");
                        match.Send(0,level==25?3:1,1);
                        if(level!=28) for(int k=0;k<300;k++)
                        {
                            if(level==26 && k==60) match.Send(0,10,1);
                            if(level==26 && k==200) match.SendGroup(3,5,1);
                            if(level==26 && k==260) match.Send(10,5,1);
                            match.Tick(.05f);
                        }
                        if(level==26 && (match.PlayerHand.Count!=1 || match.PlayerHand[0]!=CardKind.IronWall))
                            throw new Exception("Moon did not earn IronWall");
                        bool claimed=false,lost=false;
                        int seen=0;
                        for(int i=0;i<(level==28?14:8)*fps;i++)
                        {
                            if(level==28 && i==180) match.Send(0,3,1);
                            if(level==26 && i==156)
                            {
                                if(match.Towers[5].Owner!=1 || !match.CastCard(1,0,5) || !match.Send(5,6,1))
                                    throw new Exception("Moon forge did not hold");
                                Debug.Log($"PASS Moon IronWall on 5 and direct 5 to 6 at {match.Time:F2}");
                            }
                            Call("AdvanceBattle",1f/fps);
                            yield return null;
                            Snap("Front"+level+"_",i,39,1f/fps);
                            if(level!=28) continue;
                            int visible=0;
                            foreach(var site in match.Towers)
                                if(match.VisibleTo(1,site.Index)) visible|=1<<site.Index;
                            if(match.Towers[1].Owner==1) claimed=true;
                            else if(claimed && !lost && (seen&~visible)!=0)
                            {
                                Debug.Log($"PASS lost island coverage t={match.Time:F2} refog mask={seen&~visible}");
                                lost=true;
                            }
                            seen=visible;
                        }
                        Debug.Log($"Front {level} t={match.Time:F2} active={match.EventActive} sky={match.SkyEvent}");
                        if(level==28?!lost:!match.EventActive) throw new Exception("Missing event "+level);
                    }
                }
                Debug.Log($"Flight capture {board.position:F4} scale {board.lossyScale.x}");
            }
            finally
            {
                RenderTexture.active=old;
                cam.targetTexture=null;
                Object.DestroyImmediate(img);
                Object.DestroyImmediate(rt);
                Time.captureFramerate=0;
            }
        }
    }
}
