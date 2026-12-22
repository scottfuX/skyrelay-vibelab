using System.Collections.Generic;
using UnityEngine;

namespace Skyrelay
{
    // One fixed mesh at 21–25 m under the tracking-space weather anchor.
    // Wing hinges and the meteor trail animate in the vertex shader only.
    sealed class Skyline
    {
        readonly Material material = new(Resources.Load<Shader>("Skyline"));
        readonly Mesh mesh = new();

        public Skyline(Transform parent)
        {
            var points = new List<Vector3>();
            var motion = new List<Vector4>();
            void Vertex(Vector3 p, float kind, float phase, float flex, float alpha)
            {
                points.Add(p);
                motion.Add(new Vector4(kind,phase,flex,alpha));
            }
            for (int i=0; i<9; i++)
            {
                int rank=(i+1)/2;
                var p=new Vector3(-rank*1.35f,-3.35f+(i%2==0?1:-1)*rank*.57f,22+Mathf.Sin(i)*1.2f);
                float scale=.82f+.23f*Mathf.Cos(i*3);
                for (int side=-1; side<=1; side+=2)
                {
                    void Wing(float x,float y,float offset)
                        => Vertex(p+new Vector3(x*side,y,-x*.28f)*scale,0,i*1.91f,offset*scale,1);
                    Wing(0,-.065f,0); Wing(.245f,.088f,.12f); Wing(.56f,.014f,.26f);
                    Wing(0,-.065f,0); Wing(.26f,-.025f,.12f); Wing(.56f,.014f,.26f);
                    Wing(0,-.065f,0); Wing(.245f,.088f,.12f); Wing(.26f,-.025f,.12f);
                }
            }
            for (int i=0; i<24; i++)
            {
                float x=(i/4-2.5f)*6.15f+i%4*.31f+1.6f*Mathf.Sin(i/4*2)+.14f*Mathf.Sin(i*5);
                var p=new Vector3(x,-4.6f+1.55f*Mathf.Sin(i/4*4)+.17f*Mathf.Sin(i),24);
                void Lamp(float dx,float dy) => Vertex(p+new Vector3(dx,dy,0),1,i,0,0);
                for (int j=0; j<4; j++)
                {
                    Vertex(p,1,i,0,1);
                    Lamp(Mathf.Cos(j*1.5708f)*.14f,Mathf.Sin(j*1.5708f)*.18f);
                    Lamp(Mathf.Cos((j+1)*1.5708f)*.14f,Mathf.Sin((j+1)*1.5708f)*.18f);
                }
            }
            Vertex(new Vector3(0,.07f,23),2,0,0,1);
            Vertex(new Vector3(0,-.07f,23),2,0,0,1);
            Vertex(new Vector3(4.8f,1.65f,23),2,0,0,0);
            int[] indices=new int[points.Count];
            for(int i=0;i<indices.Length;i++) indices[i]=i;
            mesh.SetVertices(points);
            mesh.SetUVs(0,motion);
            mesh.SetTriangles(indices,0);
            mesh.bounds=new Bounds(Vector3.forward*23,new Vector3(90,24,10));
            mesh.UploadMeshData(true);
            Visuals.MeshObject("Swifts and night watch",mesh,parent,Vector3.zero,Vector3.one,material);
        }

        public void Draw(float time,float day,float night)
            => material.SetVector("_Flight",new Vector4(time,day,night,0));

        public void Dispose()
        {
            Deck.Release(mesh);
            Deck.Release(material);
        }
    }
}
