using UnityEngine;

namespace Skyrelay
{
    // One low sheet in tabletop coordinates. The distance field only changes when
    // a lookout or flare changes. The shader eases between fields on the GPU.
    sealed class Soundings
    {
        const int Width=81, Height=57;
        readonly Mesh mesh=new Mesh { name="Sea fog" };
        readonly Material veil=new Material(Resources.Load<Shader>("SeaFog"));
        readonly Vector2[] centers;
        readonly Vector3[] display=new Vector3[Width*Height];
        readonly Vector3[] points=new Vector3[Width*Height];
        readonly Color[] field=new Color[Width*Height];
        readonly float[] reach;
        readonly int[] nearest=new int[Width*Height];
        readonly Vector2[] relief=new Vector2[Width*Height];
        readonly Vector2[] obscured=new Vector2[Width*Height];
        static readonly int Tide=Shader.PropertyToID("_Tide");
        float began;
        bool initialized;

        public Soundings(Transform parent,MatchModel match)
        {
            var layout=new TableLayout(match);
            reach=new float[match.Towers.Count];
            centers=new Vector2[reach.Length];
            foreach(var tower in match.Towers)
            {
                var p=layout.Project(new Vector3(tower.Position.x,0,tower.Position.y));
                centers[tower.Index]=new Vector2(p.x,p.z);
            }
            var triangles=new int[(Width-1)*(Height-1)*6];
            int k=0;
            for(int j=0;j<Height;j++)
            for(int i=0;i<Width;i++)
            {
                int n=j*Width+i;
                float x=(i-40)*.226f, z=(j-28)*.249f;
                float ripple=Mathf.Sin(x*1.57f+z*.71f)+.55f*Mathf.Cos(z*2.28f-x*1.14f);
                points[n]=new Vector3(x,.17f+.096f*ripple,z);
                display[n]=layout.Project(points[n]);
                float edge=1-Mathf.SmoothStep(0,1,(Mathf.Sqrt(x*x*.0119f+z*z*.019f)-.73f+.035f*ripple)*4.1f);
                field[n]=new Color(0,0,edge,.53f+.27f*ripple);
                // Cache the silhouettes of the surveyed chart, independent of ownership,
                // site type and tower height. They displace the fog itself, never a proxy tower.
                for(int t=0;t<reach.Length;t++)
                {
                    var delta=new Vector2(display[n].x,display[n].z)-centers[t];
                    float shape=Mathf.Cos(2.41f*t);
                    delta.x*=.91f+.17f*shape;
                    delta.y+=.23f*shape*delta.x;
                    float d=delta.magnitude+.107f*Mathf.Sin(6*x+2*z)+.073f*Mathf.Sin(7*z);
                    float mass=1-Mathf.SmoothStep(0,1,(d-.43f)/.74f);
                    if(mass<=relief[n].x) continue;
                    nearest[n]=1<<t;
                    relief[n]=new Vector2(mass,.25f*shape+delta.y*.5f-delta.x*.49f);
                }
                if(i==0 || j==0) continue;
                triangles[k++]=n-Width-1; triangles[k++]=n-1; triangles[k++]=n;
                triangles[k++]=n; triangles[k++]=n-Width; triangles[k++]=n-Width-1;
            }
            mesh.MarkDynamic();
            mesh.vertices=display;
            mesh.uv=relief;
            mesh.triangles=triangles;
            mesh.bounds=new Bounds(Vector3.zero,new Vector3(27,3,18));
            Visuals.MeshObject("Sea fog",mesh,parent,Vector3.zero,Vector3.one,veil);
        }

        public void Draw(MatchModel match,float now,float night)
        {
            bool dirty=!initialized;
            for(int i=0;i<reach.Length;i++)
            {
                float radius=match.Towers[i].Owner==MatchModel.PlayerSide ? match.SightRadius(i) : 0;
                if(match.ScoutUntil(MatchModel.PlayerSide,i)>match.Time)
                    radius=Mathf.Max(radius,MatchModel.ScoutRadius);
                if(reach[i]==radius) continue;
                dirty=true;
                reach[i]=radius;
            }
            float ease=Mathf.SmoothStep(0,1,(now-began)*2.6f);
            if(dirty)
            {
                int uncharted=0, remembered=0;
                for(int i=0;i<reach.Length;i++)
                {
                    if(!match.KnownTo(MatchModel.PlayerSide,i)) uncharted|=1<<i;
                    else if(!match.VisibleTo(MatchModel.PlayerSide,i)) remembered|=1<<i;
                }
                for(int n=0;n<points.Length;n++)
                {
                    Vector2 at=new(points[n].x,points[n].z);
                    Vector2 shown=new(display[n].x,display[n].z);
                    float distance=2, limit=1;
                    // Clear the entire visible silhouette immediately, even when the
                    // pause clock is stopped. Only the surrounding bank interpolates.
                    // This does not grant sight to any enemy flight or adjacent keep.
                    for(int i=0;i<reach.Length;i++)
                    {
                        if(((uncharted|remembered)&(1<<i))!=0) continue;
                        var tower=match.Towers[i];
                        // Sight uses original distances. The undistorted islands need a
                        // clearance mask measured on the actual tabletop.
                        if(reach[i]>0) distance=Mathf.Min(distance,(at-tower.Position).magnitude-reach[i]);
                        Vector2 delta=shown-centers[i];
                        delta.y+=.21f;
                        float radius=tower.Radius*1.24f+.26f;
                        float margin=(delta.sqrMagnitude-radius*radius)/(1.55f*radius+.58f);
                        limit=Mathf.Min(limit,Mathf.Clamp01(margin));
                    }
                    float target=Mathf.Clamp01(.48f+distance*.48f);
                    field[n].r=Mathf.Min(limit,initialized ? Mathf.Lerp(field[n].r,field[n].g,ease) : target);
                    field[n].g=Mathf.Min(limit,target);
                    int state=(uncharted&nearest[n])!=0 ? 1 : (remembered&nearest[n])!=0 ? -1 : 0;
                    obscured[n].x=!initialized || state==0 ? state :
                        Mathf.Lerp(obscured[n].x,obscured[n].y,ease);
                    obscured[n].y=state;
                }
                mesh.colors=field;
                mesh.uv2=obscured;
                initialized=true;
                began=now;
                ease=0;
            }
            float eclipse=match.SkyEvent==4 && match.EventActive ? Mathf.Clamp01(match.EventRemaining) : 0;
            veil.SetVector(Tide,new Vector4(now,night,ease,eclipse));
        }

        public void Dispose()
        {
            Deck.Release(mesh);
            Deck.Release(veil);
        }
    }
}
