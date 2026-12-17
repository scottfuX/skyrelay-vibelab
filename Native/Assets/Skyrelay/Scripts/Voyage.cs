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
        readonly Transform sky, whale;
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
                    // Z was reflected by the exporter, so reverse each triangle.
                    indices[i]=i+2-2*(i%3);
                }
                var mesh=new Mesh {name=name,vertices=points,colors=colors,triangles=indices};
                mesh.RecalculateNormals();
                mesh.UploadMeshData(true);
                meshes.Add(name,mesh);
            }
        }

        public Voyage(Transform parent)
        {
            LoadPack("Isles");
            LoadPack("Regalia");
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
                skies[i]=Visuals.Unlit(Color.white);
                face.GetComponent<Renderer>().sharedMaterial=skies[i];
            }
            whale=Part("Whale",sky,Vector3.zero,.17f);
            whaleSkin=whale.GetComponent<Renderer>().material;
            whaleSkin.SetFloat("_Swim",.85f);
            whaleSkin.SetVector("_Sun",new Vector4(.9f,.86f,.72f));
            whaleSkin.SetVector("_Fill",new Vector4(.56f,.69f,.85f));
            water=Visuals.Unlit(new Color(.32f,.85f,1));
        }
        public void Region(int region,bool harbor)
        {
            for(int i=0;i<6;i++)
            {
                var tex=Resources.Load<Texture2D>($"Sky{region}_{i}");
                tex.wrapMode=TextureWrapMode.Clamp;
                skies[i].mainTexture=tex;
            }
            whale.gameObject.SetActive(harbor);
            enamel.SetVector("_Sun",region>=3?new Vector4(.85f,.54f,.35f):new Vector4(.88f,.76f,.62f));
            enamel.SetVector("_Fill",region==4?new Vector4(.26f,.42f,.7f):new Vector4(.38f,.48f,.59f));
            Color haze = region == 4 ? new Color(.84f,.87f,.94f) : new Color(.88f,.92f,.98f);
            foreach (var face in skies) face.color = haze;
        }
        public void Draw(Camera camera,float time)
        {
            sky.position=camera.transform.position;
            enamel.SetFloat("_Breeze", time);
            whaleSkin.SetFloat("_Breeze", time);
            sky.rotation=Quaternion.Euler((UnityEngine.XR.XRSettings.isDeviceActive && BillboardText.OverrideCamera == null)?0:16,0,0);
            float a=time*.063f-.21f;
            whale.localPosition=new Vector3(Mathf.Sin(a)*7,-1.65f+.13f*Mathf.Sin(2*a),Mathf.Cos(a)*7);
            whale.localRotation=Quaternion.Euler(0,a*Mathf.Rad2Deg,6*Mathf.Cos(4*a));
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
            if(name=="Mill") Part("Sails",keep,new Vector3(0,1.044f,-.525f),1);
            if(name=="Foundry") Part("Flywheel",keep,new Vector3(0,.605f,-.47f),1);
            if(name=="Orrery") Part("Polaris",keep,Vector3.up*1.17f,1);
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
            foreach(var mesh in meshes.Values) UnityEngine.Object.Destroy(mesh);
            foreach(var mat in skies) UnityEngine.Object.Destroy(mat);
            UnityEngine.Object.Destroy(enamel);
            UnityEngine.Object.Destroy(whaleSkin);
            UnityEngine.Object.Destroy(water);
        }
    }
}
