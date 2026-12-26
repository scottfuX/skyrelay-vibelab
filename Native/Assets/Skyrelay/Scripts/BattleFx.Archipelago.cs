using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    sealed partial class BattleFx
    {
        enum Cue { Cargo, Wall, Launch }
        readonly List<(Vector3 at,Cue kind,float start)> signals=new(24);

        void Signal(TowerState tower,Cue kind)
        {
            if(signals.Count<24)
                signals.Add((new Vector3(tower.Position.x,tower.Height,tower.Position.y),kind,time));
        }

        public void CargoLift(TowerState tower) => Signal(tower,Cue.Cargo);
        public void Shatter(TowerState tower) => Signal(tower,Cue.Wall);
        public void Depart(TowerState tower) => Signal(tower,Cue.Launch);

        static bool WithinSight(MatchModel match, Vector3 p) =>
            match.PointVisibleTo(MatchModel.PlayerSide,new Vector2(p.x,p.z));

        public void SkyConditions(MatchModel match)
        {
            // The model can revoke sight while a burst is still animating. Discard
            // it permanently, including bolts in flight. Public weather is independent.
            if(match.HasWarFog)
            {
                for(int i=bursts.Count-1;i>=0;i--)
                    if(!WithinSight(match,bursts[i].at)) bursts.RemoveAt(i);
                for(int i=bolts.Count-1;i>=0;i--)
                    if(!WithinSight(match,bolts[i].at)) bolts.RemoveAt(i);
                for(int i=cardEffects.Count-1;i>=0;i--)
                {
                    var e=cardEffects[i];
                    if(e.card is CardKind.ForcedMarch or CardKind.Thunderstorm or CardKind.CloudBridge) continue;
                    if(!WithinSight(match,e.at)) cardEffects.RemoveAt(i);
                }
            }
            for(int i=signals.Count-1;i>=0;i--)
            {
                var e=signals[i];
                float t=(time-e.start)/.52f;
                if(t>=1 || !WithinSight(match,e.at)) { signals.RemoveAt(i); continue; }
                e.at=Layout.Project(e.at);
                Color color=e.kind==Cue.Wall ? Gold : Ice;
                color.a=.92f*(1-t);
                if(e.kind==Cue.Launch)
                {
                    for(int j=0;j<3;j++)
                    {
                        Vector3 tip=e.at-Vector3.forward*(.81f+.45f*t)+Vector3.up*(.24f+.31f*t+j*.13f);
                        Chevron(tip,right,up,color);
                    }
                }
                else for(int j=0;j<7;j++)
                {
                    var d=Radial(j*2.4f);
                    if(e.kind==Cue.Wall)
                    {
                        Vector3 p=e.at+d*(.89f+.61f*t)+Vector3.up*(.49f+.08f*(j%4)+t-1.99f*t*t);
                        Vector3 w=(right* Mathf.Cos(t*6+j)+up*Mathf.Sin(t*6+j))*.08f;
                        Quad(p-w,p+up*.177f,p+w,p-up*.071f,color);
                    }
                    else
                    {
                        Vector3 p=e.at+d*(.58f*(1-t)) + Vector3.up*(.38f+t*(1+j*.097f));
                        Star(p,.087f*(1-t),color);
                    }
                }
            }
            if(match.SkyEvent==0 || !match.EventActive && match.EventRemaining>6) return;
            Vector2 at=match.EventCenter;
            WeatherFront(new Vector3(at.x,.56f,at.y),match.SkyEvent,
                match.EventRadius,match.EventActive,match.EventRemaining);
        }

        void Chevron(Vector3 tip,Vector3 across,Vector3 along,Color tint)
        {
            for(int k=-1;k<=1;k+=2)
            {
                var tail=tip+across*(k*.16f)-along*.103f;
                Quad(tip,tail,tail-along*.054f,tip-along*.062f,tint);
            }
        }

        void Pennants(Vector3 at,bool aid,float t,Color color)
        {
            for(int i=-1;i<=1;i+=2)
            {
                var point=at+Vector3.up*(.35f+(aid?.3f:.81f)*t)+right*i*(aid ? 1.47f-.66f*t : .98f);
                if(aid) Chevron(point,up,-right*i,color);
                else Quad(point,point+up*.31f,point+up*.25f+right*i*.35f,point+up*.18f,color);
            }
        }

        void ChartCard(CardKind kind, Vector3 at, float t)
        {
            Color hue=kind==CardKind.ScoutFlare ? Frost : kind==CardKind.Rally ? Gold : Ice;
            hue.a=.89f*(1-t*t);
            if(kind==CardKind.ScoutFlare)
            {
                for(int i=0;i<6;i++)
                {
                    float a=i*1.0472f+t*.91f;
                    Vector3 p=at+Vector3.up*(.49f+t*.72f)+Radial(a)*(.69f+t*.74f);
                    Star(p,.163f*(1-t),hue);
                }
            }
            else if(kind==CardKind.CloudBridge)
            {
                for(int i=-5;i<=5;i++)
                {
                    float x=i*.39f, fold=Mathf.Clamp01(t*4-.23f*Mathf.Abs(i));
                    Vector3 p=at+right*(x*fold)+Vector3.up*(1.61f-.264f*x*x);
                    var w=right*(.149f*fold);
                    Quad(p-w-up*.074f,p-w,p+w,p+w-up*.074f,new Color(.07f,.21f,.35f,hue.a));
                    Quad(p-w,p-w+up*.25f,p+w+up*.25f,p+w,hue);
                }
            }
            else for(int i=-1;i<=1;i+=2)
            {
                Vector3 p=at+right*i*(1.41f-t*.65f)+Vector3.up*(.36f+.62f*t);
                Chevron(p,up,-i*right,hue);
                Chevron(p+i*right*.17f,up,-i*right,hue);
            }
        }

        void Eclipse(bool active,float remaining)
        {
            // Tabletop orrery above the far shore. The shadow crosses the disc in six
            // seconds. Only the fog rim takes its tint; the scene lighting stays intact.
            Vector3 center=new(6.89f,2.21f,6.16f);
            float cover=active ? 1 : Mathf.SmoothStep(0,1,1-remaining/6);
            float fade=active ? Mathf.Clamp01(remaining*1.6f) : Mathf.Clamp01(6-remaining);
            var pearl=new Color(.94f,.87f,.64f,.97f*fade);
            var umbra=new Color(.044f,.046f,.144f,.98f*fade);
            var corona=new Color(.54f,.44f,1,.41f*fade);
            Vector3 orbit=right*(.78f*(1-cover)+.062f)+up*.05f;
            Vector3 Arc(int i) => right*Mathf.Cos(i*Mathf.PI/16)+up*Mathf.Sin(i*Mathf.PI/16);
            for(int i=0;i<32;i++)
            {
                Vector3 l=Arc(i), r=Arc(i+1);
                Quad(center+l*.62f,center+r*.62f,center+r*.72f,center+l*.72f,corona);
                Quad(center,center+l*.62f,center+r*.62f,center,pearl);
            }
            center+=orbit;
            for(int i=0;i<32;i++)
                Quad(center,center+Arc(i)*.546f,center+Arc(i+1)*.546f,center,umbra);
        }

        void WeatherFront(Vector3 center,int kind,float radius,bool active,float remaining)
        {
            // Broken currents describe the footprint. A global tide uses a local
            // constellation over its source, never the full 20-unit rules radius.
            float strength=active ? .82f*Mathf.Clamp01(remaining*2) : .5f*Mathf.Clamp01(6-remaining);
            if(kind==4)
            {
                Eclipse(active,remaining);
                return;
            }
            if(kind==2)
            {
                for(int i=0;i<7;i++)
                {
                    var p=Layout.Project(center)+Radial(i*.898f+time*.29f)*(active ? 1.93f : 1.45f);
                    p.y+=.51f+.29f*Mathf.Sin(i*3.21f+time);
                    Color light=i%2==0 ? Gold : Frost;
                    light.a=strength;
                    Star(p,active?.243f:.187f,new Color(.18f,.13f,.36f,strength));
                    Star(p,active?.176f:.129f,light);
                    if(active)
                        Quad(p-up*.018f,p+up*.018f,p+right*.44f+up*.18f,p+right*.39f+up*.14f,light);
                }
                return;
            }
            Color hue=active ? kind==1 ? Storm : Ice : Gold;
            hue.a=strength;
            Color backing=new(.092f,.079f,.26f,.73f*strength);
            for(int j=0;j<9;j++)
            {
                float a=j*.69813f+time*(active?.34f:.116f);
                // Shorten the forward stream near the order strip while retaining the
                // true horizontal radius for the rest of the weather footprint.
                if(kind==3 && center.z+Mathf.Sin(a+.19f)*radius < -5.47f) continue;
                for(int i=0;i<5;i++)
                {
                    var p=Layout.Project(center+Radial(a+i*.077f)*radius);
                    var q=Layout.Project(center+Radial(a+(i+1)*.077f)*radius);
                    Vector3 w=Vector3.up*(.026f+.011f*i);
                    if(kind==1) Quad(p-w*1.75f,p+w*1.75f,q+w*1.75f,q-w*1.75f,backing);
                    Quad(p-w,p+w,q+w,q-w,hue);
                }
                if(!active) continue;
                Vector3 tip=Layout.Project(center+Radial(a+.38f)*radius);
                if(kind==3) Chevron(tip,Vector3.up,Radial(a+1.95f),hue);
                else for(int i=0;i<3;i++)
                {
                    float fall=Mathf.Repeat(time*1.17f+j*.382f+i*.31f,1);
                    Vector3 p=tip+Vector3.up*(.92f-1.12f*fall)-Radial(a)*(.21f+i*.17f);
                    Vector3 end=p+up*.21f-right*.092f;
                    Quad(p-right*.04f,p+right*.04f,end+right*.026f,end-right*.026f,backing);
                    Quad(p-right*.023f,p+right*.023f,end+right*.015f,end-right*.015f,Frost);
                }
            }
        }
    }
}
