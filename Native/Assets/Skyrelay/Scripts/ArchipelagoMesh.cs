using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // Coordinates in island radii. One flat-shaded mesh for cliffs, settlement floor
    // and vegetation, regardless of the number of terraces, trunks or stone courses.
    sealed class ArchipelagoMesh
    {
        readonly List<Vector3> points = new(3600);
        readonly List<Color> colors = new(3600);
        readonly List<int> indices = new(3600);
        readonly Vector3[] rim = new Vector3[16];
        readonly Vector3[] shelf = new Vector3[16];
        static readonly Vector3 Up = Vector3.up;
        static readonly Vector3 East = Vector3.right;
        static readonly Vector3 North = Vector3.forward;
        static readonly Color Timber = Pigment(0x704437), Chalk = Pigment(0xffe9c0),
            Brass = Pigment(0xe5a05b), Copper = Pigment(0x34777b), Ink = Pigment(0x343752),
            Glass = Pigment(0x69ebfb,.46f), Lamp = Pigment(0xffbd57,1);
        Color peat, grass, leaf, stone, basalt;
        int biome;

        // Enamel takes linear vertex colours. Negative alpha denotes wind-bent foliage.
        static Color Pigment(int rgb, float mask = 0)
        {
            float Channel(int shift) => Mathf.Pow(((rgb >> shift) & 255) / 255f, 2.2f);
            return new Color(Channel(16), Channel(8), Channel(0), mask);
        }

        static Vector3 Ray(float angle) => new(Mathf.Cos(angle),0,Mathf.Sin(angle));

        void Face(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            points.Add(a); points.Add(b); points.Add(c);
            colors.Add(color); colors.Add(color); colors.Add(color);
        }

        void Panel(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color)
        {
            Face(a,b,c,color);
            Face(c,d,a,color);
        }

        // A tapered cut with flat ends, usable for both poles and masonry.
        void Cut(Vector3 a, Vector3 b, float bottom, float top, Color color, int sides = 6)
        {
            Vector3 axis = (b-a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.z) < .9f ? North : East).normalized;
            Vector3 v = Vector3.Cross(u,axis);
            Vector3 prev = u;
            for(int i=1; i<=sides; i++)
            {
                float angle = i*(2*Mathf.PI/sides);
                Vector3 next = u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                Vector3 p=a+prev*bottom, q=a+next*bottom, r=b+next*top, s=b+prev*top;
                if(bottom>0) { Face(p,s,q,color); Face(a,p,q,color); }
                if(top>0) { Face(q,s,r,color); Face(b,r,s,color); }
                prev=next;
            }
        }

        void Block(Vector3 center, float x, float y, float z, Color color)
        {
            Vector3 w=East*(x*.5f), h=Up*(y*.5f), d=North*(z*.5f);
            Vector3 a=center-w-d, b=center+w-d, c=center+w+d, e=center-w+d;
            Panel(a-h,a+h,b+h,b-h,color);
            Panel(b-h,b+h,c+h,c-h,color);
            Panel(c-h,c+h,e+h,e-h,color);
            Panel(e-h,e+h,a+h,a-h,color);
            Panel(a+h,e+h,c+h,b+h,color);
            Panel(a-h,b-h,c-h,e-h,color);
        }

        void Palette(int climate)
        {
            biome=climate;
            // Juniper, chalk, ice, red sandstone, midnight heather and basalt gardens.
            (int sod,int crown,int rock,int shade) = climate switch
            {
                1 => (0xbabd76,0x638d59,0xc3a88b,0x645569),
                2 => (0xc3e5e2,0x408981,0x95abb9,0x434a6b),
                3 => (0xd59869,0xd45836,0xb77659,0x633f54),
                4 => (0x70b7aa,0x91b9d4,0x8f8bac,0x454471),
                5 => (0x97bd69,0xe0ad4b,0x727c84,0x393d55),
                _ => (0x91c979,0x3d9469,0x88969c,0x504f69)
            };
            grass=Pigment(sod); leaf=Pigment(crown); stone=Pigment(rock); basalt=Pigment(shade);
            peat=Color.Lerp(grass,basalt,.58f);
        }

        void Escarpment(int seed)
        {
            float turn=seed*2.39996f;
            Vector3 drift=Ray(turn)*.27f;
            float draft=.92f+.126f*(seed%4);
            for(int i=0;i<rim.Length;i++)
            {
                float a=i*(2*Mathf.PI/rim.Length);
                float radius=1.054f+.105f*Mathf.Cos(2*a+turn)+.074f*Mathf.Sin(5*a-turn)
                    +.16f*Mathf.Pow(Mathf.Max(0,Mathf.Cos(a-turn)),8);
                Vector3 dir=Ray(a);
                rim[i]=dir*radius+Up*.012f;
                shelf[i]=dir*(radius+.035f*Mathf.Cos(turn+i*4))
                    -Up*(.17f+.07f*Mathf.Sin(a*3+turn));
            }
            for(int i=0;i<rim.Length;i++)
            {
                int j=(i+1)%rim.Length;
                Vector3 a=rim[i], b=rim[j], c=shelf[i], d=shelf[j];
                float face=.85f+.13f*Mathf.Sin(i*3+turn);
                Vector3 Root(Vector3 v,float s,float depth) =>
                    v*s+drift*depth-Up*(depth*draft+.095f*Mathf.Sin(v.x*6+turn));
                Vector3 e=Root(c,.84f,.38f), f=Root(d,.84f,.38f);
                Vector3 g=Root(c,.65f,.58f), h=Root(d,.65f,.58f);
                Vector3 k=Root(c,.33f,.92f), l=Root(d,.33f,.92f);
                Face(Up*.012f,b,a,grass*(.96f+.04f*face));
                Vector3 lip=Vector3.Lerp(a,c,.26f)+a*.012f, tip=Vector3.Lerp(b,d,.26f)+b*.012f;
                Panel(a,b,tip,lip,grass*.85f);
                Panel(lip,tip,d,c,peat*face);
                Panel(c,d,f,e,stone*face);
                Panel(e,f,h,g,Color.Lerp(stone,basalt,.63f)*face);
                Face(g,h,l,basalt*face);
                Face(g,l,k,basalt*(.74f*face));
                Face(k,l,drift-Up*(1.27f*draft),basalt*.65f);
                if((i+seed)%5!=0) continue;
                Vector3 p=(c+d)*.49f;
                float length=draft*(.48f+.35f*Mathf.Cos(i+turn));
                Cut(p-Up*length+drift*.42f,p,.096f,.216f,Color.Lerp(stone,basalt,.47f),5);
                Cut(p,p+Up*.072f,.224f,.19f,stone,5);
            }
        }

        void Grove(Vector3 p, float height)
        {
            if(p.y==0)
                Cut(p+Up*.012f,p+Up*.019f,height*.35f,height*.24f,peat,5);
            Cut(p,p+Up*(height*.47f),height*.075f,height*.053f,Timber,4);
            Color tip=leaf;
            tip.a=-1;
            if(biome==1 || biome==3 || biome==5)
            {
                Vector3 head=p+Up*(height*.69f);
                Cut(p+Up*(height*.3f),head,height*.11f,height*.38f,Color.Lerp(leaf,peat,.45f),5);
                Cut(head,p+Up*height,height*.38f,height*.19f,tip,5);
            }
            else
            {
                Cut(p+Up*(height*.25f),p+Up*(height*.87f),height*.26f,0,Color.Lerp(leaf,peat,.56f),5);
                if(biome==2) tip=Pigment(0xe2f3ef,-1);
                Cut(p+Up*(height*.52f),p+Up*height,height*.20f,0,tip,5);
            }
        }

        internal static Vector3 Cottage(int seed, bool fort, int j)
        {
            float a=(j%2==0?1:-1)*(j<2?1.34f:2.27f);
            if(!fort) a=1.32f+.47f*Mathf.Sin(seed*4.12f);
            return new Vector3(Mathf.Sin(a),0,-Mathf.Cos(a))*.79f;
        }

        public void Island(int climate, int seed, bool fort, int site)
        {
            Palette(climate);
            Escarpment(seed);
            // Alternate projecting headlands, leaving the near quay clear for orders.
            float angle=fort ? 1.62f : site!=0 ? 1.22f+(seed%3)*.37f : .82f+(seed%5)*.43f;
            Vector3 axis=Ray(angle), across=Ray(angle+1.571f);
            Vector3 ledge=axis*.99f;
            float rise=biome==2 || biome==5 ? .51f : .22f+.068f*(seed%3);
            Cut(ledge*.81f-Up*.83f,ledge+Up*rise,.18f,.365f,stone,7);
            Cut(ledge+Up*rise,ledge+Up*(rise+.062f),.37f,.32f,grass,7);
            if(biome==2 || biome==5)
            {
                Vector3 shoulder=ledge+Up*(rise+.06f);
                Cut(shoulder,shoulder+axis*.084f+Up*.47f,.23f,.093f,stone,5);
                Cut(shoulder+axis*.084f+Up*.47f,shoulder+axis*.116f+Up*.58f,.10f,.056f,grass,5);
            }
            else Grove(ledge+Up*(rise+.062f),.44f+.07f*(seed%3));
            Grove(ledge+across*.20f+Up*(rise+.062f),.31f);
            Grove(ledge-across*.17f+Up*(rise+.062f),.23f);
            Vector3 spur=(site==0 && !fort ? new Vector3(-.83f,0,-.08f) : new Vector3(.13f,0,.83f));
            if(Vector3.Distance(ledge,spur)>.36f)
            {
                Grove(spur,.48f);
                Grove(spur+North*.16f+East*.1f,.33f);
                Grove(spur-North*.146f,.21f);
            }
            // Sun-baked paving and the darker mortar at the foot of the building.
            // A broken apron of local flagstone. Darker radial joins bed each wall into the turf.
            Color dust=Color.Lerp(grass,stone,.42f);
            Color shade=Color.Lerp(peat,basalt,.43f);
            float Foot(float a) => (fort?.61f:.51f)+.051f*Mathf.Cos(a*3+seed)+.033f*Mathf.Sin(a*5);
            for(int j=0;j<14;j++)
            {
                float a=j*(Mathf.PI/7), b=(j+1)*(Mathf.PI/7);
                Vector3 p=Ray(a)*Foot(a)+Up*.034f, q=Ray(b)*Foot(b)+Up*.034f;
                Face(Up*.034f,q,p,shade);
                float offset=.088f+.099f*Mathf.Sin(j*1.72f+seed);
                if(offset<.026f) continue;
                Vector3 l=p+Ray(a)*offset-Up*.014f, r=q+Ray(b)*offset-Up*.014f;
                Panel(p,q,r,l,Color.Lerp(dust,Chalk,.16f+.08f*(j%3)));
            }
            int steps=fort ? 4 : seed%5;
            for(int j=0;j<steps;j++)
                Block(new Vector3((seed%3-1)*j*.048f,.031f,-.54f-j*.104f),.29f-j*.015f,.013f,.094f,
                    Color.Lerp(Chalk,stone,j%2==0?.35f:.48f));
            for(int j=0;j<(fort?4:seed%3==0?0:1);j++)
            {
                Vector3 at=Cottage(seed,fort,j);
                Cut(at+Up*.012f,at+Up*.026f,.214f,.198f,shade,7);
            }
            for(int j=0;j<seed%4;j++)
            {
                Vector3 p=Ray((site==0 && seed%2==1 ? -2.29f : -.94f)+j*.129f)*.88f-Up*.04f;
                Cut(p,p+Up*(.13f+.049f*(j%2)),.10f,.066f,j==1 ? leaf : stone,5);
            }
            // Low tufts gather on one side of the worn path. No separate renderers.
            if(!fort && site==0)
            {
                float side=seed%3==1 ? -1 : 1;
                for(int j=0;j<3;j++)
                {
                    Vector3 p=new Vector3(-side*(.37f+.121f*j),.015f,-.776f+j*.057f);
                    Color moss=Color.Lerp(grass,peat,.39f+.19f*(j%2));
                    Cut(p,p+Up*.013f,.128f,.089f,moss,5);
                    for(int i=-1;i<=1;i++)
                    {
                        Vector3 a=p+East*(i*.041f)+Up*.011f;
                        Vector3 tip=a+Up*(.111f-j*.016f)+East*(i*.029f+.024f);
                        Face(a-East*.031f,tip,a+East*.031f,i==0 ? leaf : Color.Lerp(leaf,grass,.49f));
                    }
                }
                for(int j=0;j<2;j++)
                {
                    Vector3 pebble=new(.25f*side+j*.062f,.014f,-.74f-j*.062f);
                    Cut(pebble,pebble+Up*(.039f-j*.016f),.062f,.038f,Color.Lerp(Chalk,stone,.33f),5);
                }
            }
            if(!fort && seed%3==0)
            {
                Vector3 ledgeEdge=Ray(-.56f);
                Cut(ledgeEdge*.94f-Up*.41f,ledgeEdge*1.06f-Up*.075f,.12f,.235f,stone,5);
                Cut(ledgeEdge*1.06f-Up*.074f,ledgeEdge*1.06f-Up*.025f,.233f,.21f,peat,5);
                Grove(ledgeEdge*1.13f-Up*.025f,.234f);
            }
            if(site!=0) Landmark(site);
        }

        static readonly Vector3 Quay=new(-.84f,0,-.43f);

        void Landmark(int site)
        {
            Vector3 p=site==1 ? Quay-East*.091f : Quay;
            Cut(p*.8f-Up*.65f,p+Up*.035f,.13f,.31f,basalt,7);
            Cut(p+Up*.035f,p+Up*.12f,.32f,.27f,Chalk,7);
            if(site==1)
            {
                // A split bronze gimbal cradles a cut-glass sun mirror.
                Cut(p+Up*.12f,p+Up*.61f,.202f,.108f,Copper);
                Cut(p+Up*.61f,p+Up*.69f,.135f,.213f,Brass);
                Vector3 hub=p+Up*.99f;
                for(int i=0;i<8;i++)
                {
                    float a=(i-4)*.48f;
                    Vector3 Rim(float r) => hub+.331f*(East*Mathf.Sin(r)-Up*Mathf.Cos(r));
                    Cut(Rim(a),Rim(a+.48f),.039f,.039f,Brass,4);
                }
                Cut(hub-Up*.29f,hub,0,.175f,Glass,4);
                Cut(hub,hub+Up*.38f,.175f,0,Glass,4);
                Cut(hub-North*.154f,hub-North*.193f,.077f,.033f,Lamp,6);
            }
            else if(site==2)
            {
                // Bridge the gap to an independent mooring rock, with sagging cables.
                Vector3 pier=p+new Vector3(-.57f,0,.27f);
                Cut(pier-Up*.65f,pier+Up*.13f,.067f,.20f,stone,5);
                Cut(pier+Up*.13f,pier+Up*.19f,.184f,.166f,grass,5);
                for(int i=0;i<8;i++)
                    Block(Vector3.Lerp(pier,p+East*.27f,i/7f)+Up*.19f,.126f,.068f,.33f, i%2==0?Brass:Timber);
                Block(pier+Up*.216f,.185f,.05f,.47f,Timber);
                for(int i=-1;i<=1;i+=2)
                {
                    Vector3 a=pier+North*(i*.117f), b=p+East*.16f+North*(i*.13f);
                    Cut(a,a+Up*.79f,.049f,.04f,Copper,5);
                    Cut(b,b+Up*.59f,.047f,.04f,Copper,5);
                    Vector3 mid=(a+b)*.5f+Up*.36f;
                    Cut(a+Up*.15f,b+Up*.15f,.042f,.042f,Timber,4);
                    for(int k=0;k<4;k++)
                    {
                        Vector3 low=Vector3.Lerp(a,b,k*.25f)+Up*.147f;
                        Vector3 high=Vector3.Lerp(a,b,(k+1)*.25f)+Up*.147f;
                        Cut(low,(low+high)*.5f-Up*.156f,.023f,.023f,Copper,4);
                        Cut(high,(low+high)*.5f-Up*.156f,.023f,.023f,Copper,4);
                    }
                    Cut(a+Up*.7f,mid,.032f,.027f,Copper,4);
                    Cut(mid,b+Up*.51f,.027f,.032f,Copper,4);
                    Cut(mid,mid-Up*.17f,.018f,.018f,Timber,4);
                    Cut(a+Up*.79f,a+Up*.89f,.068f,.042f,Lamp,5);
                }
            }
            else if(site==3)
            {
                // A forged fluke on a teal shield. Its arms face into the wind.
                Cut(p+Up*.12f,p+Up*.94f,.123f,.06f,Copper,5);
                Vector3 boss=p+Up*.57f;
                Cut(boss+North*.065f,boss-North*.105f,.364f,.299f,Chalk,6);
                Cut(boss-North*.105f,boss-North*.155f,.265f,.214f,Copper,6);
                Vector3 fin=boss+Up*.51f;
                Cut(boss,fin,.034f,.021f,Timber,4);
                Face(fin,fin-Up*.196f,fin-East*.345f-Up*.069f,Pigment(0x73efd6,-2));
                Vector3 keel=boss-North*.195f-Up*.244f;
                Block(keel+Up*.33f,.075f,.68f,.08f,Brass);
                Block(keel+Up*.48f,.32f,.067f,.08f,Brass);
                Cut(keel+Up*.67f,keel+Up*.78f,.097f,.05f,Glass,6);
                for(int i=-1;i<=1;i+=2)
                {
                    Vector3 tip=keel+East*(i*.31f)+Up*.18f;
                    Cut(keel,tip,.062f,.047f,Lamp,4);
                    Cut(tip,tip+Up*.16f,.098f,0,Brass,4);
                }
            }
            else
            {
                Block(p+Up*.152f,.57f,.068f,.44f,Timber);
                for(int i=-1;i<=1;i+=2)
                    Block(p+East*(i*.206f)+Up*.264f,.057f,.18f,.41f,Timber);
            }
        }

        public void Cargo(bool depot)
        {
            Vector3 p=depot ? Quay+Up*.179f : new Vector3(.37f,.06f,-.73f);
            float s=depot ? 1 : .74f;
            Block(p+Up*(.166f*s),.426f*s,.33f*s,.35f*s,Brass);
            Block(p+Up*(.35f*s),.48f*s,.10f*s,.391f*s,Pigment(0xc34329));
            for(int i=-1;i<=1;i+=2)
                Block(p+new Vector3(i*.137f,.214f,0)*s,.046f*s,.417f*s,.399f*s,Chalk);
            Block(p+new Vector3(0,.289f,-.21f)*s,.09f*s,.103f*s,.046f*s,Lamp);
            Cut(p+Up*(.4f*s),p+Up*(.545f*s),.151f*s,.037f*s,Chalk,4);
        }

        public Mesh Finish(string name)
        {
            var mesh=new Mesh { name=name };
            for(int i=0;i<points.Count;i++) indices.Add(i);
            mesh.SetVertices(points);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            points.Clear();
            colors.Clear();
            indices.Clear();
            return mesh;
        }
    }
}
