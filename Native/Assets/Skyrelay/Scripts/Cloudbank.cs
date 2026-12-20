using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // The mist is below the playing surface. Rain hangs outside the routes, behind the islands.
    sealed class Cloudbank
    {
        readonly Mesh mesh = new Mesh();
        readonly Material material;
        readonly GameObject root;
        readonly Texture2D cloud;

        // Bake one soft, lobed silhouette. Mipmaps keep distant puffs stable in both eyes.
        static Texture2D CloudMask()
        {
            const int w=128,h=64;
            var texture=new Texture2D(w,h,TextureFormat.R8,true,true) { wrapMode=TextureWrapMode.Clamp };
            var pixels=new byte[w*h];
            for(int y=0;y<h;y++)
            for(int x=0;x<w;x++)
            {
                float u=2f*x/(w-1)-1, v=2f*y/(h-1)-1;
                float edge=1-u*u-v*v;
                float billow=Mathf.PerlinNoise(4+u*4,3+v*2)+.33f*Mathf.PerlinNoise(11+u*10,6+v*5);
                float alpha=Mathf.SmoothStep(0,1,Mathf.Clamp01((edge+.69f*billow-.77f)*2.7f));
                pixels[y*w+x]=(byte)(255*alpha*Mathf.Clamp01(edge*3)*(.42f+.44f*billow));
            }
            texture.SetPixelData(pixels,0);
            texture.Apply(true,true);
            return texture;
        }
        public Cloudbank(Transform parent, bool rain, bool high=false)
        {
            material=new Material(Resources.Load<Shader>(rain?"Rain":"Cloudbank"));
            var positions = new List<Vector3>();
            var uv = new List<Vector2>();
            var motion = new List<Vector4>();
            var triangles = new List<int>();
            void Patch(Vector3 p, Vector3 width, Vector3 height, Vector4 drift)
            {
                int i = positions.Count;
                positions.Add(p-width-height);
                positions.Add(p-width+height);
                positions.Add(p+width+height);
                positions.Add(p+width-height);
                uv.Add(new Vector2(-1,-1));
                uv.Add(new Vector2(-1,1));
                uv.Add(new Vector2(1,1));
                uv.Add(new Vector2(1,-1));
                for (int j=0;j<4;j++) motion.Add(drift);
                triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
                triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
            }
            if (rain)
            {
                for(int i=0;i<360;i++)
                {
                    float a=i*2.4f;
                    var p=new Vector3(9*Mathf.Sin(a),5,9*Mathf.Cos(a));
                    Patch(p, new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a))*.034f, new Vector3(-.043f,.27f,0),
                        new Vector4(Mathf.Repeat(i*.41421f,1),.27f+.025f*(i%4),0,0));
                }
            }
            else
            {
                cloud=CloudMask();
                material.SetTexture("_Mask",cloud);
                if(high)
                {
                    for(int i=0;i<32;i++)
                    {
                        float a=i*2.4f;
                        var p=new Vector3(13*Mathf.Sin(a),-1.49f+1.26f*Mathf.Sin(7*i),13*Mathf.Cos(a));
                        var tangent=new Vector3(Mathf.Cos(a),0,-Mathf.Sin(a));
                        Patch(p,tangent*(3.2f+i%3),Vector3.up*(1.47f+.39f*(i%4)),
                            new Vector4(a,.155f,2.3f,.76f));
                    }
                }
                else for(int i=0;i<19;i++)
                {
                    bool low=i<9;
                    var p=new Vector3(i%3*5-5,low?-2.45f:-.86f,(i*7%19-9)*.73f);
                    var drift=new Vector4(i*2.4f,low?.149f:.32f,low?2.5f:1.9f,low?.75f:.88f);
                    float s=low?1.65f:1;
                    for(int j=-1;j<=1;j++)
                    {
                        var center=p+new Vector3(j*1.36f,-.14f*j*j,.24f*Mathf.Sin(j+i))*s;
                        Patch(center,Vector3.right*(s*(2.14f-.48f*j*j)),
                            new Vector3(0,.69f,1.17f)*(s*(1-.36f*j*j)),drift);
                    }
                }
            }
            mesh.SetVertices(positions);
            mesh.SetUVs(0,uv);
            mesh.SetUVs(1,motion);
            mesh.SetTriangles(triangles,0);
            mesh.bounds=new Bounds(Vector3.zero,Vector3.one*40);
            mesh.UploadMeshData(true);
            root=Visuals.MeshObject(rain?"Distant rain":high?"High cumulus":"Drifting banks",mesh,parent,Vector3.zero,Vector3.one,material);
        }
        public void Enable(bool visible) => root.SetActive(visible);
        public void Draw(float time,Color mist)
        {
            material.SetFloat("_Clock",time);
            material.SetVector("_Mist",mist);
        }
        public void Dispose()
        {
            if(cloud) Deck.Release(cloud);
            Deck.Release(material);
            Deck.Release(mesh);
        }
    }
}
