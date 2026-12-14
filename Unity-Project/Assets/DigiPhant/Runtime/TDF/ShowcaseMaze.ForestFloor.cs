using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMaze
    {
        // Cluster stones on the shoulders of the trail. Folded leaves carry small snow caps.
        // All clumps share one mesh and have no colliders or frame updates.
        void BuildForestFloorDetails(Material surfaceMaterial)
        {
            var rng = new System.Random(7193);
            float Range(float lo, float hi) => Mathf.Lerp(lo,hi,(float)rng.NextDouble());
            var points = new List<Vector3>();
            var colours = new List<Color32>();
            var faces = new List<int>();
            int Vertex(Vector3 p, Color c)
            {
                int i=points.Count;
                points.Add(p); colours.Add(c);
                return i;
            }
            void Tri(int a,int b,int c) { faces.Add(a); faces.Add(b); faces.Add(c); }
            void Pebble(Vector3 p,float size)
            {
                int sides=rng.Next(5,8), start=points.Count;
                float phase=Range(0,6.28f), height=size*Range(.38f,.81f);
                Color stone=Color.Lerp(new Color(.23f,.24f,.27f),new Color(.45f,.38f,.32f),Range(0,1));
                Color cap=Color.Lerp(stone,new Color(.77f,.81f,.83f),Range(.28f,.93f));
                for(int i=0;i<sides;i++)
                {
                    float a=phase+i*2f*Mathf.PI/sides;
                    var r=new Vector3(Mathf.Cos(a)*size,0,Mathf.Sin(a)*size*.70f)*Range(.83f,1.17f);
                    Vertex(p+r-Vector3.up*.018f,stone);
                    Vertex(p+.74f*r+Vector3.up*(height*Range(.51f,.78f)),Color.Lerp(stone,cap,.34f));
                }
                int top=Vertex(p+Vector3.up*height+Vector3.right*size*.10f,cap);
                for(int i=0;i<sides;i++)
                {
                    int a=start+2*i,b=start+2*((i+1)%sides);
                    Tri(a,a+1,b+1); Tri(a,b+1,b); Tri(a+1,top,b+1);
                }
            }
            void Rosette(Vector3 p)
            {
                int leaves=rng.Next(5,9);
                float angle=Range(0,6.28f), size=Range(.69f,1.28f);
                Color green=Color.Lerp(new Color(.10f,.18f,.15f),new Color(.22f,.28f,.15f),Range(0,1));
                for(int i=0;i<leaves;i++)
                {
                    angle+=2.4f+Range(-.20f,.20f);
                    var dir=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                    var side=Vector3.Cross(Vector3.up,dir);
                    float reach=Range(.14f,.32f)*size, height=Range(.13f,.29f)*size;
                    var root=p+dir*.015f;
                    var mid=root+dir*reach*.54f+Vector3.up*height;
                    int b=Vertex(root,green*.8f);
                    int l=Vertex(mid-side*reach*.21f,green);
                    int ridge=Vertex(mid+Vector3.up*.028f,Color.Lerp(green,new Color(.76f,.82f,.84f),Range(.48f,.94f)));
                    int r=Vertex(mid+side*reach*.21f,green);
                    int t=Vertex(root+dir*reach+Vector3.up*height*.58f,green);
                    Tri(b,l,ridge); Tri(b,ridge,r); Tri(l,t,ridge); Tri(ridge,t,r);
                }
            }
            float halfX=(rows[0].Length-1)*cell*.5f, halfZ=(rows.Length-1)*cell*.5f;
            for(int j=0;j<rows.Length*rows[0].Length*4;j++)
            {
                var centre=new Vector3(Range(-halfX,halfX),0,Range(-halfZ,halfZ));
                float d=TrailDistance(XZ(centre));
                if(d<.53f || d>3.25f || ForestEdge(centre)<.50f) continue;
                bool foliage=d>1.08f && rng.NextDouble()<.50;
                int count=rng.Next(2,6);
                for(int k=0;k<count;k++)
                {
                    var p=centre+new Vector3(Range(-.45f,.45f),0,Range(-.37f,.37f));
                    p.y=WorldGround(p)+.016f;
                    if(foliage) Rosette(p);
                    else Pebble(p,Range(.045f,d<1f?.105f:.235f));
                }
            }
            var mesh=host.Own(new Mesh { name="Snow-covered understory and scree", indexFormat=IndexFormat.UInt32 });
            mesh.SetVertices(points); mesh.SetColors(colours); mesh.SetTriangles(faces,0);
            mesh.RecalculateNormals(); mesh.UploadMeshData(true);
            var go=new GameObject("Winter trail verges",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(stage,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            // Draw above the soft edge of the packed-snow mesh.
            var material=vergeSurface=host.Own(new Material(surfaceMaterial) { renderQueue=surfaceMaterial.renderQueue+1 });
            renderer.sharedMaterial=material; renderer.shadowCastingMode=ShadowCastingMode.Off;
        }
    }
}
}
