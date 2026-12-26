using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Skyrelay
{
    [Serializable] public class Atlas { public Chart[] maps; }
    [Serializable] public class Chart
    {
        public string title;
        public int region;
        public float scale;
        public Site[] towers;
        public Obstacle[] obstacles;
        public Route[] routes;
        [Serializable] public class Site
        {
            public string kind;
            public int owner, units, max, tier;
            public Vector3 point;
        }
        [Serializable] public class Obstacle
        {
            public string kind;
            public float x,z,angle,summit;
            public int hp;
        }
        [Serializable] public class Route
        {
            public bool blocked;
            public Contact[] hits;
        }
        [Serializable] public class Contact
        {
            public int index;
            public float at;
        }
    }

    public sealed class Voyage
    {
        readonly Dictionary<string,Mesh> meshes = new Dictionary<string,Mesh>();
        readonly Material enamel = new Material(Resources.Load<Shader>("Enamel"));
        readonly Material whaleSkin,water;
        readonly Material[] skies = new Material[6];
        readonly Transform sky, whale, board, packet, screw;
        readonly Cloudbank banks, rain, cumulus;
        readonly Skyline skyline;
        public float Rainfall { get; private set; }
        readonly Transform distant;
        int weather;
        float weatherStart;
        bool firstFrame;
        int chapter;
        bool cycling;
        float previousDusk = -1;
        public float Night { get; private set; }
        public static readonly Color[] Factions = {
            new Color(.19f,.46f,.5f), new Color(.09f,.45f,.82f), new Color(.83f,.24f,.2f),
            new Color(.88f,.48f,.09f), new Color(.035f,.56f,.43f)
        };
        readonly MaterialPropertyBlock dye = new MaterialPropertyBlock();

        void LoadPack(string pack)
        {
            using var reader = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>(pack).bytes));
            while (reader.BaseStream.Position < reader.BaseStream.Length)
            {
                string name = reader.ReadString();
                int count = reader.ReadInt32();
                var points = new Vector3[count];
                var colors = new Color[count];
                var indices = new int[count];
                for (int i=0; i<count; i++)
                {
                    points[i]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    colors[i]=new Color(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                    colors[i]=Tag(name,points[i],colors[i]);
                    // Z was reflected by the exporter, so reverse each triangle.
                    indices[i]=i+2-2*(i%3);
                }
                var mesh=new Mesh {name=name,vertices=points,colors=colors,triangles=indices};
                mesh.RecalculateNormals();
                if (name=="Whale") mesh.bounds=new Bounds(Vector3.left*.6f,new Vector3(11,6,7));
                mesh.UploadMeshData(true);
                meshes.Add(name,mesh);
            }
        }

        // Classify the authored panes once in linear RGB. Alpha is a lighting mask, never opacity.
        static Color Tag(string name,Vector3 p,Color c)
        {
            c.a=0;
            bool gold=c.r>.99f && c.r<1.1f;
            bool glass=Mathf.Abs(c.g-.63f)<.02f && c.b>.6f && c.r<.08f;
            switch(name)
            {
                case "Packet":
                    if(gold && c.b<.1f && p.y<-.8f) c.a=1;
                    break;
                case "Whale":
                    if(gold || c.g>.86f && c.b>.85f) c.a=.48f;
                    break;
                case "Steward":
                    if(c.b>.65f && c.r<.5f) c.r=2;
                    break;
                case "Citadel": if(glass) c.a=1; break;
                case "Mill": if(gold && Mathf.Abs(c.g-.521f)<.005f && p.y<1.1f) c.a=1; break;
                case "Cottage":
                case "Windport":
                    if(gold && (Mathf.Abs(c.g-.823f)<.005f || Mathf.Abs(c.g-.533f)<.005f) ||
                        c.b>.8f && c.r>.05f && c.r<.08f && c.g>.53f) c.a=1;
                    if(gold && Mathf.Abs(c.g-.591f)<.005f) c.a=1;
                    break;
                case "Foundry":
                    if(gold && Mathf.Abs(p.x)>.53f && p.y<.7f) c.a=.75f;
                    if(c.r<.02f && p.z<-.33f && p.y<1) c.a=.64f;
                    break;
                case "Flywheel":
                    if(gold) c.a=.22f;
                    if(glass) c.a=.52f;
                    break;
                case "Polaris":
                case "Rampart":
                case "Bastion":
                    if(glass || c.b>.86f && c.g>.95f) c.a=.4f;
                    break;
            }
            return c;
        }

        public Voyage(Transform parent, Transform table=null)
        {
            LoadPack("Isles");
            LoadPack("Regalia");
            board=table;
            if (board)
            {
                LoadPack("Airliner");
                banks=new Cloudbank(table,false);
                distant=new GameObject("Far weather").transform;
                distant.SetParent(parent,false);
                skyline=new Skyline(distant);
                packet=Part("Packet",distant,Vector3.zero,1.06f);
                screw=Part("Screw",packet,Vector3.left*2.26f,1);
                var air=new MaterialPropertyBlock();
                air.SetVector("_Depth",Vector4.zero);
                packet.GetComponent<Renderer>().SetPropertyBlock(air);
                screw.GetComponent<Renderer>().SetPropertyBlock(air);
                rain=new Cloudbank(distant,true);
                cumulus=new Cloudbank(distant,false,true);
            }
            var horizon=Resources.Load<Shader>("Horizon");
            sky=new GameObject("Cloud sea").transform;
            sky.SetParent(parent,false);
            for(int i=0;i<6;i++)
            {
                var face=GameObject.CreatePrimitive(PrimitiveType.Quad);
                face.GetComponent<Collider>().enabled=false;
                face.transform.SetParent(sky,false);
                face.transform.localRotation=i<4?Quaternion.Euler(0,90*i,0):Quaternion.Euler(i==4?-90:90,0,0);
                face.transform.localPosition=face.transform.forward*30;
                face.transform.localScale=Vector3.one*60.02f;
                skies[i]=new Material(horizon);
                face.GetComponent<Renderer>().sharedMaterial=skies[i];
            }
            whale=Part("Whale",distant ? distant : sky,Vector3.zero,.48f);
            whaleSkin=new Material(enamel);
            whale.GetComponent<Renderer>().sharedMaterial=whaleSkin;
            whaleSkin.SetFloat("_Swim",.85f);
            whaleSkin.SetVector("_Sun",new Vector4(.9f,.86f,.72f));
            whaleSkin.SetVector("_Fill",new Vector4(.56f,.69f,.85f));
            water=Visuals.Unlit(new Color(.32f,.85f,1));
        }
        public void Region(int region,bool harbor,int mission=0)
        {
            chapter=region;
            cycling=harbor;
            weather=region==1?1:(mission+2)%3;
            firstFrame=true;
            for(int i=0;i<6;i++)
            {
                Texture2D Face(int index)
                {
                    var tex=Resources.Load<Texture2D>($"Sky{index}_{i}");
                    tex.wrapMode=TextureWrapMode.Clamp;
                    return tex;
                }
                skies[i].mainTexture=Face(region);
                skies[i].SetTexture("_Midnight",harbor?Face(4):null);
            }
            whale.gameObject.SetActive(board || harbor);
            rain?.Enable(region==4);
            previousDusk=-1;
            Lighting(0);
        }

        static float Fade(float t,float start,float end) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        void Lighting(float matchTime)
        {
            float t=matchTime%64;
            float lastNight=Night;
            Night=cycling?Fade(t,16,29)-Fade(t,39,49):chapter==4?1:0;
            float dusk=cycling?Fade(t,5,16)-Fade(t,46,62):chapter==3?1:0;
            if(previousDusk==dusk && lastNight==Night) return;
            previousDusk=dusk;
            var sun=Vector3.Lerp(new Vector3(.88f,.76f,.62f),new Vector3(.85f,.54f,.35f),dusk);
            enamel.SetVector("_Sun",Vector3.Lerp(sun,new Vector3(.108f,.165f,.32f),Night));
            enamel.SetVector("_Fill",Vector3.Lerp(new Vector3(.38f,.48f,.59f),new Vector3(.048f,.085f,.18f),Night));
            enamel.SetFloat("_Night",Night);
            enamel.SetFloat("_Lamps",Mathf.Lerp(dusk*.58f,1,Night));
            whaleSkin.SetFloat("_Night",Night);
            whaleSkin.SetFloat("_Lamps",Night);
            water.color=Color.Lerp(new Color(.32f,.85f,1),new Color(.12f,.38f,.62f),Night);
            var skyTint=Vector3.Lerp(new Vector3(.75f,.83f,.955f),new Vector3(.125f,.193f,.345f),Night);
            if(cycling) skyTint=Vector3.Scale(skyTint,Vector3.Lerp(Vector3.one,new Vector3(1,.52f,.34f),dusk*(1-Night)));
            foreach(var face in skies)
            {
                face.SetVector("_Tint",skyTint);
                face.SetFloat("_Blend",cycling?Night:0);
            }
            var haze=chapter==1?new Color(.8f,.965f,.94f,.79f):new Color(.77f,.89f,1f,.46f);
            haze=Color.Lerp(haze,new Color(.9f,.48f,.34f,.38f),dusk);
            mist=Color.Lerp(haze,new Color(.055f,.136f,.305f,.45f),Night);
            enamel.SetVector("_Haze",mist);
        }

        // Anchor only when tracking is placed or reset. Leaning doesn't tow the clouds.
        public void AnchorWeather(Vector3 head, float yaw=0)
        {
            if(distant) distant.SetPositionAndRotation(head,Quaternion.Euler(0,yaw,0));
            anchored=true;
        }

        bool anchored;
        Color mist;

        // Sunny, passing cloud and sunshower. No simulation random state or wall clock.
        void Weather(float time)
        {
            if(firstFrame) { weatherStart=time; firstFrame=false; }
            float age=time-weatherStart;
            float day=chapter>=3?0:1-previousDusk;
            float cloud=weather==1?1:0, shower=weather==2?1:0;
            if(cycling)
            {
                float t=age%36;
                cloud=Fade(t,6,11)-Fade(t,18,23);
                shower=Fade(t,18,23)-Fade(t,30,36);
            }
            bool storm=chapter==4;
            cloud*=day;
            shower*=day;
            float sun=day-cloud-shower;
            var skyWeather=new Vector3(sun,cloud+.28f*shower,shower);
            foreach(var face in skies)
            {
                face.SetVector("_Weather",skyWeather);
                face.SetVector("_Centre",sky.position);
            }
            enamel.SetVector("_Weather",skyWeather);
            if (!board) return;
            enamel.SetMatrix("_Board",board.worldToLocalMatrix);
            var color=mist;
            if(chapter==1) color.a*=1+.14f*Mathf.Sin(time*.22f);
            color=Color.Lerp(color,new Color(.39f,.58f,.71f,.76f),cloud*.76f);
            color=Color.Lerp(color,new Color(.52f,.76f,.87f,.65f),shower);
            banks.Draw(time,color);
            float gust=.5f+.5f*Mathf.Sin(age*.39f);
            Rainfall=storm?.58f+.42f*gust:shower;
            skyline.Draw(age,day*(1-shower),Night);
            cumulus.Enable(day+Night>.001f);
            if(Night>.001f)
                cumulus.Draw(time,new Color(.105f,.24f,.46f,Night*(.21f+.12f*gust)));
            if(day>.001f)
                cumulus.Draw(time,Color.Lerp(new Color(1,.97f,.82f,.38f*day),
                    new Color(.22f,.31f,.46f,1f*day),cloud+.4f*shower));
            rain.Enable(storm || shower>.001f);
            if(storm || shower>.001f)
                rain.Draw(time,storm?new Color(.27f,.49f,.79f,.32f*Rainfall):new Color(.94f,1,1,.47f*shower));
        }

        public void Draw(Camera camera,float time,float matchTime=0)
        {
            Lighting(matchTime);
            if(board)
            {
                if(!anchored) AnchorWeather(camera.transform.position);
                // Keep depth falloff in tabletop units even when moving or scaling the board.
                float scale=board.lossyScale.x;
                float distance=Vector3.Distance(camera.transform.position,board.position);
                enamel.SetVector("_Depth",new Vector4(1/scale,distance/scale,chapter==1?.31f:.15f,0));
            }
            sky.position=camera.transform.position;
            Weather(time);
            enamel.SetFloat("_Breeze", time);
            whaleSkin.SetFloat("_Breeze", time);

            if (packet)
            {
                float age=time-weatherStart;
                float heading=.57f-.075f*age;
                packet.localPosition=new Vector3(18*Mathf.Sin(heading),-1.1f+.42f*Mathf.Sin(age*.98f),18*Mathf.Cos(heading));
                packet.localRotation=Quaternion.Euler(9,heading*Mathf.Rad2Deg+160,4*Mathf.Sin(age));
                screw.localRotation=Quaternion.Euler(age*283,0,0);
            }

            // A closed circuit around the tracking origin. Slow down through the
            // nearest arc and orient the nose along the analytic tangent.
            float phase=(time-weatherStart-11f)*(2*Mathf.PI/54f);
            float a=phase-.43f*Mathf.Sin(phase);
            float c=Mathf.Cos(a), sn=Mathf.Sin(a), k=1-c;
            float yaw=-Mathf.Atan2((6-14*k)*sn,17*c)*Mathf.Rad2Deg;
            whale.localPosition=new Vector3(17*sn,.025f+.21f*Mathf.Sin(time*.91f),5.4f+6*k-7*k*k);
            whale.localRotation=Quaternion.Euler(9*Mathf.Sin(time*.78f),yaw,6*Mathf.Cos(time*.91f));
        }
        public Transform Part(string name,Transform parent,Vector3 at,float size,float yaw=0)
        {
            var obj=new GameObject(name);
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition=at;
            obj.transform.localScale=Vector3.one*size;
            obj.transform.localRotation=Quaternion.Euler(0,yaw,0);
            obj.AddComponent<MeshFilter>().sharedMesh=meshes[name];
            obj.AddComponent<MeshRenderer>().sharedMaterial=enamel;
            return obj.transform;
        }
        public void Dye(Transform item, int owner, bool flutter = false)
        {
            dye.SetVector("_Dye", Factions[owner].linear);
            dye.SetFloat("_Flutter", flutter ? 1 : 0);
            dye.SetFloat("_Stride", 0);
            item.GetComponent<Renderer>().SetPropertyBlock(dye);
        }

        public void Stride(Transform item, float phase)
        {
            dye.SetFloat("_Flutter", 0);
            dye.SetFloat("_Stride", phase);
            item.GetComponent<Renderer>().SetPropertyBlock(dye);
        }

        public Transform Settlement(Transform root,TowerState t)
        {
            float r=t.Radius;
            if(t.Port) return Part("Windport",root,Vector3.zero,r/3.1f);
            bool large=r>=1.35f;
            Part(large?"Island":"Islet",root,Vector3.zero,r/(large?1.47f:1.1f));
            bool fort=t.Kind==TowerKind.Tower && t.Owner>0;
            string name=fort?"Citadel":t.Kind==TowerKind.Tower?"Mill":
                t.Kind==TowerKind.Beacon?"Orrery":t.Kind==TowerKind.Factory?"Foundry":"Bastion";
            var keep=Part(name,root,Vector3.up*.048f,r*(fort?.69f:.8f));
            for(int i=0;i<(fort?4:1);i++)
            {
                float angle=(i%2==0?1:-1)*(i<2?1.34f:2.27f);
                Vector3 pos=new Vector3(Mathf.Sin(angle),.04f,-Mathf.Cos(angle))*r*.79f;
                Part("Cottage",root,pos,.28f*r,-angle*30);
                Part("Tiles",root,pos,.28f*r,-angle*30);
            }
            if(fort) Part("FruitStand",root,new Vector3(.51f,.04f,-.62f)*r,.28f*r);
            if(t.Height>.7f)
            {
                float side=Mathf.Sign(t.Position.x);
                for(int i=-2;i<=2;i++)
                {
                    float length=1.75f-.14f*i*i;
                    var fall=Visuals.Primitive(PrimitiveType.Cube,"Cascade",root,
                        new Vector3(side*(.88f*r+.14f),-length*.5f,i*.063f-.31f),
                        new Vector3(.085f,length,.065f),water);
                    fall.transform.localRotation=Quaternion.Euler(0,0,side*9);
                    fall.GetComponent<Collider>().enabled=false;
                }
            }
            return keep;
        }
        public void Dispose()
        {
            skyline?.Dispose();
            rain?.Dispose();
            cumulus?.Dispose();
            banks?.Dispose();
            foreach(var mesh in meshes.Values) Deck.Release(mesh);
            foreach(var mat in skies) Deck.Release(mat);
            Deck.Release(enamel);
            Deck.Release(whaleSkin);
            Deck.Release(water);
        }
    }
}
