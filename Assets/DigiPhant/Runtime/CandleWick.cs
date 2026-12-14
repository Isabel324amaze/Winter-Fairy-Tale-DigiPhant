using System;
using System.Collections.Generic;
using UnityEngine;

// Closed ring-swept meshes for the ghost's dress, sleeves, braided wick and sculpted details.
public static class CandleWick
{
    static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
    public static Transform Mount(Transform p,string n,Vector3 pos){
        var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=pos;return t;
    }
    public static Material Satin(string name,string hex,float shine=.48f){
        ColorUtility.TryParseHtmlString("#"+hex,out var c);
        var m=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=c};
        m.SetFloat("_Smoothness",shine);return m;
    }
    static Transform Skin(Transform p,string n,Material m,int rings,int sides,Func<float,float,Vector3> surface){
        var verts=new List<Vector3>(); var tris=new List<int>();
        for(int j=0;j<=rings;j++)for(int k=0;k<sides;k++)verts.Add(surface(j/(float)rings,2*Mathf.PI*k/sides));
        for(int j=0;j<rings;j++)for(int k=0;k<sides;k++){
            int a=j*sides+k,b=j*sides+(k+1)%sides,c=a+sides,d=b+sides;
            tris.AddRange(new[]{a,c,b,b,c,d});
        }
        for(int k=1;k<sides-1;k++){int top=rings*sides;tris.AddRange(new[]{0,k,k+1,top,top+k+1,top+k});}
        var mesh=new Mesh{name=n};mesh.SetVertices(verts);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
        var t=Mount(p,n,Vector3.zero);t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=m;return t;
    }
    static void Blob(Transform p,string n,Material m,Vector3 c,Vector3 radii){
        var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);UnityEngine.Object.Destroy(g.GetComponent<Collider>());
        g.name=n;g.transform.SetParent(p,false);g.transform.localPosition=c;g.transform.localScale=2*radii;g.GetComponent<Renderer>().sharedMaterial=m;
    }
    public static void Cord(Transform p,string n,Material m,Func<float,Vector3> path,Func<float,float> rad,int rings=24){
        Skin(p,n,m,rings,12,(u,a)=>{
            var d=(path(Mathf.Min(1,u+.001f))-path(Mathf.Max(0,u-.001f))).normalized;
            var x=Vector3.Cross(d,Mathf.Abs(d.z)>.91f?Vector3.right:Vector3.forward).normalized;
            var z=Vector3.Cross(x,d);
            return path(u)+(x*Mathf.Cos(a)+z*Mathf.Sin(a))*rad(u);
        });
    }
    public static void Wick(Transform core){
        var p=Mount(core,"Braided extinguished wick",V(0,.745f,.015f));
        var soot=Satin("Charred cotton","352D39",.18f);var twist=Satin("Brown cotton twist","71504A",.16f);
        var ember=Satin("Cooling ember","BD6746",.22f);
        Vector3 Curve(float u)=>V(-.035f*u+.14f*u*u,.37f*u-.11f*u*u,.026f*Mathf.Sin(u*Mathf.PI));
        Cord(p,"Burnt wick core",soot,Curve,u=>.046f-.012f*u);
        for(int i=0;i<3;i++){int s=i;Cord(p,"Twisted cotton "+i,twist,u=>Curve(u)+V(.033f*Mathf.Cos(15*u+s*2.094f),0,.033f*Mathf.Sin(15*u+s*2.094f)),u=>.010f);}
        Blob(p,"Ash tip",ember,Curve(1),V(.038f,.032f,.033f));
    }

}
