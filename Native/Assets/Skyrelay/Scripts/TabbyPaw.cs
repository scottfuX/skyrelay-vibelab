using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // One continuous forepaw, with a short opposing dewclaw. Sculpt in mm,
    // with +Z towards the toes and +Y towards the back of the paw.
    sealed class TabbyPaw
    {
        const int Palm=0, Crown=1, Thumb=2, Web=3;
        const float ToeX=-22, ToeZ=23, Lift=2.45f;
        readonly Mesh mesh = new() { name = "Apricot glove" };
        readonly Material material = new(Resources.Load<Shader>("Paw"));
        readonly Transform[] bones = new Transform[4];
        readonly SkinnedMeshRenderer renderer;
        static readonly Color Ivory = new Color(1,.968f,.914f,0).linear;
        static readonly Color Cream = new Color(1,.877f,.738f,0).linear;
        static readonly Color Rose = new Color(1,.767f,.772f,1).linear;
        static readonly Color Blush = new Color(.942f,.554f,.595f,.35f).linear;

        public TabbyPaw(Transform parent)
        {
            var root = new GameObject("Apricot paw");
            root.transform.SetParent(parent,false);
            renderer = root.AddComponent<SkinnedMeshRenderer>();
            var bind = new Matrix4x4[bones.Length];
            for (int i=0;i<bones.Length;i++)
            {
                bones[i]=new GameObject(i==Palm?"Palm":i==Crown?"Toes":i==Thumb?"Dewclaw":"Web").transform;
                bones[i].SetParent(root.transform,false);
                bind[i]=Matrix4x4.identity;
            }
            Build();
            mesh.bindposes=bind;
            renderer.bones=bones;
            renderer.sharedMesh=mesh;
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
        }

        static float Sq(float x) => x*x;

        // Smooth union of squared half-heights. This gives a single silhouette
        // and lets every pad sample the actual coat, even across a toe valley.
        static float Join(float a,float b) => Mathf.Max(a,b)+44*Sq(Mathf.Max(0,1-Mathf.Abs(a-b)/176));
        static float Coat(float x,float z)
        {
            float heel=484*(1-Sq(x/37.5f)-Sq((z+3)/40));
            float inner=289*(1-Sq((x+23)/15)-Sq((z-21)/19));
            float middle=324*(1-Sq(x/15)-Sq((z-26)/20));
            float outer=289*(1-Sq((x-23)/15)-Sq((z-19)/19));
            return Join(heel,Join(middle,Join(inner,outer)));
        }
        static float Height(float x,float z) => Mathf.Sqrt(Mathf.Max(0,Coat(x,z)));
        static float ThumbHeight(float x,float z) =>
            13*Mathf.Sqrt(Mathf.Max(0,1-Sq(x/14)-Sq(z/(z<0?24:15))));

        void Build()
        {
            var vertices=new List<Vector3>();
            var colors=new List<Color>();
            var weights=new List<BoneWeight>();
            var triangles=new List<int>();
            var coatUV=new List<Vector3>();

            // Revolve from pole to pole, welding both ends and the seam.
            // The pads use only the first hemisphere and sink under the coat.
            void Surface(int count,int rows,bool closed,bool thumb,bool pad,
                System.Func<int,float,float,Vector3> sample)
            {
                int prev=0;
                for(int i=0;i<=rows;i++)
                {
                    int start=vertices.Count;
                    bool pole=i==0 || (closed && i==rows);
                    float t=(closed?1:.5f)*Mathf.PI*i/rows;
                    float r=pole?0:Mathf.Sin(t), h=Mathf.Cos(t);
                    for(int j=0;j<(pole?1:count);j++)
                    {
                        Vector3 p=sample(j,r,h);
                        float w=Mathf.SmoothStep(0,1,thumb?(-p.z-1)/23:Mathf.InverseLerp(-9,19,p.z));
                        vertices.Add(.001f*p);
                        colors.Add(pad ? Color.Lerp(Blush,Rose,h) :
                            Color.Lerp(Cream,Ivory,Mathf.SmoothStep(.23f,1,(p.z+43)/53)));
                        coatUV.Add(thumb || pad ? Vector3.zero : new Vector3(p.x,p.z,p.y));
                        int a=thumb?Web:Crown, b=thumb?Thumb:Palm;
                        if(w<.5f) { (a,b)=(b,a); w=1-w; }
                        weights.Add(new BoneWeight { boneIndex0=a,weight0=w,boneIndex1=b,weight1=1-w });
                    }
                    if(i>0) for(int j=0;j<count;j++)
                    {
                        int k=(j+1)%count;
                        if(!pole)
                        {
                            triangles.Add(i==1?prev:prev+j); triangles.Add(start+j); triangles.Add(start+k);
                        }
                        if(i>1)
                        {
                            triangles.Add(prev+j); triangles.Add(pole?start:start+k); triangles.Add(prev+k);
                        }
                    }
                    prev=start;
                }
            }

            // Find the three scallops once at construction, never per frame.
            const int rays=112;
            var rim=new Vector2[rays];
            for(int j=0;j<rays;j++)
            {
                float a=j*(2*Mathf.PI/rays), x=Mathf.Cos(a), z=Mathf.Sin(a);
                float lo=0,hi=60;
                for(int k=0;k<18;k++)
                {
                    float d=(lo+hi)*.5f;
                    if(Coat(d*x,8+d*z)>0) lo=d; else hi=d;
                }
                rim[j]=new Vector2(lo*x,lo*z);
            }
            Surface(rays,36,true,false,false,(j,r,h)=>{
                float x=r*rim[j].x, z=8+r*rim[j].y;
                return new Vector3(x,r==1?0:(h<0?1:-1)*Height(x,z),z);
            });
            Surface(32,18,true,true,false,(j,r,h)=>{
                float a=j*(2*Mathf.PI/32), z=r*Mathf.Sin(a);
                return new Vector3(14*r*Mathf.Cos(a),-13*h,z*(z<0?24:15));
            });

            void Pad(float cx,float cz,float width,float length,float tilt,bool large=false,bool thumb=false)
            {
                int count=large?48:28;
                Surface(count,9,false,thumb,true,(j,r,h)=>{
                    float a=j*(2*Mathf.PI/count);
                    if(large) r*=1-.215f*Mathf.Sin(3*a)-.055f*Mathf.Cos(4*a);
                    float dz=length*r*Mathf.Sin(a)*(thumb?-1:1);
                    float x=cx+width*r*Mathf.Cos(a)+tilt*dz, z=cz+dz;
                    float lift=(Lift+.65f)*h-.65f;
                    float y=thumb?ThumbHeight(x,z)+lift:-Height(x,z)-lift;
                    return new Vector3(x,y,z);
                });
            }
            Pad(0,-8,19,15,0,true);
            Pad(ToeX,ToeZ,8.8f,10.5f,-.24f);
            Pad(0,29,9.4f,11,0);
            Pad(22,21,8.8f,10.5f,.24f);
            Pad(0,0,8,9,0,thumb:true);

            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,coatUV);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.boneWeights=weights.ToArray();
        }

        public void Show(bool active) => renderer.gameObject.SetActive(active);

        public void Profile(Vector3 center,Quaternion rotation,float pinch,bool[] valid,bool right)
        {
            renderer.enabled=valid[0] && valid[5] && valid[10];
            if(!renderer.enabled) return;
            float curl=Mathf.SmoothStep(0,1,pinch);
            var open=rotation*new Vector3(right?-.008f:.008f,.012f,-.022f);
            Fit(center+open*(1-curl),rotation,1,curl,right);
        }

        public void Pose(Vector3[] p,bool[] valid,bool right)
        {
            renderer.enabled=valid[0] && valid[5] && valid[7] && valid[10] && valid[12] && valid[22];
            if(!renderer.enabled) return;
            var forward=((p[7]+p[22])*.5f-p[0]).normalized;
            var back=Vector3.Cross(forward,p[22]-p[7]).normalized*(right?1:-1);
            if(back.sqrMagnitude<.5f) { renderer.enabled=false; return; }
            var rotation=Quaternion.LookRotation(forward,back);
            float scale=Mathf.Clamp(Vector3.Distance(p[7],p[22])/.057f,.85f,1.17f);
            float gap=Vector3.Distance(p[10],p[5]);
            float curl=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.065f,.016f,gap));
            float close=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.034f,.016f,gap));
            var open=p[10]+rotation*(scale*new Vector3(right?.005f:-.005f,0,-.013f));
            Fit(Vector3.Lerp(open,(p[10]+p[5])*.5f,close),rotation,scale,curl,right);
        }

        // Solve outwards from the pad apices, never moving the hit-test joints.
        // A common bend across the whole crown keeps the toe webs closed.
        void Fit(Vector3 contact,Quaternion rotation,float scale,float curl,bool right)
        {
            float sign=right?1:-1;
            scale*=.94f;
            var size=scale*new Vector3(sign,1-.16f*curl,1);
            var bend=rotation*Quaternion.Euler(6+27*curl,0,0);
            var pivot=new Vector3(0,0,.005f*scale);
            var toe=.001f*Vector3.Scale(size,new Vector3(ToeX,-Height(ToeX,ToeZ)-Lift,ToeZ));
            var origin=contact-bend*toe;
            var palm=origin+bend*pivot-rotation*pivot;
            void Place(int index,Vector3 pos,Quaternion rot)
            {
                var bone=bones[index];
                bone.localPosition=pos;
                bone.localRotation=rot;
                bone.localScale=size;
            }
            Place(Palm,palm,rotation);
            Place(Crown,origin,bend);
            var turn=bend*Quaternion.Euler(0,0,-sign*159*(1-curl));
            var rest=palm+rotation*(scale*new Vector3(-sign*.037f,-.009f,-.004f));
            var closed=contact-bend*new Vector3(0,.001f*size.y*(13+Lift),0);
            // Keep the root buried in the inner palm as the tip swings around.
            // Bend the web around the outside of the pad as it closes.
            var tip=Vector3.Lerp(rest,closed,curl);
            tip+=rotation*(scale*Mathf.Sin(Mathf.PI*curl)*new Vector3(-.005f*sign,-.005f,0));
            var seat=palm+rotation*(scale*new Vector3(-.028f*sign,-.004f,-.022f+.007f*curl));
            var web=bend*Quaternion.Euler(4*curl,0,-sign*159*(1-curl));
            Place(Thumb,tip,turn);
            Place(Web,seat+web*new Vector3(0,0,.024f*scale),web);
            renderer.localBounds=new Bounds(palm,Vector3.one*.24f);
        }

        public void Dispose()
        {
            Deck.Release(mesh);
            Deck.Release(material);
        }
    }
}
