using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

// Keep the figure, skeleton, face, fire and outer ribbons from the original ghost.
public sealed class GhostDefeat
{
    readonly Transform torso, head, hair, right, left, foreR, foreL, floating;
    readonly Transform[] heavyLocks;
    readonly Quaternion hairRest;
    public GhostDefeat(Transform enemy){
        floating=enemy.Find("Float");torso=floating.Find("Body/Torso");head=torso.Find("Head");
        hair=head.Find("HairRoot");hairRest=hair.localRotation;
        right=torso.Find("ArmR_Upper");left=torso.Find("ArmL_Upper");
        foreR=right.Find("ArmR_Fore");foreL=left.Find("ArmL_Fore");
        heavyLocks=hair.Cast<Transform>().Where(t=>t.name.StartsWith("Hair_Mass")).ToArray();
        var core=new Material(Shader.Find("Universal Render Pipeline/Lit")){name="Smoky plum undercurls"};
        ColorUtility.TryParseHtmlString("#573C57",out var color);core.color=color;core.SetFloat("_Smoothness",.32f);
        foreach(var t in heavyLocks)RoundLock(t,core);
        if(heavyLocks.Length==0)throw new InvalidOperationException("Missing original ghost curls");
    }
    // Sweep closed elliptical sections along the centre line of the original organza locks.
    // The translucent outer edge and fire-tipped curls remain separately visible.
    static void RoundLock(Transform lockRoot,Material mat){
        var sheet=lockRoot.GetComponent<MeshFilter>().sharedMesh;
        var p=sheet.vertices;var uv=new List<Vector4>();sheet.GetUVs(0,uv);
        var rows=new List<int>();
        for(int i=0;i+6<p.Length;i+=7){
            if(Mathf.Abs(uv[i].y)>.001f || Mathf.Abs(uv[i+6].y-1)>.001f)break;
            rows.Add(i);if(uv[i].x>.9999f)break;
        }
        if(rows.Count<3)throw new InvalidOperationException("Invalid curl section "+lockRoot.name);
        const int sides=16;var v=new List<Vector3>();var tri=new List<int>();
        for(int j=0;j<rows.Count;j++){
            int i=rows[j];var mid=p[i+3];var broad=(p[i+6]-p[i])*.5f;
            var tangent=p[rows[Math.Min(j+1,rows.Count-1)]+3]-p[rows[Math.Max(j-1,0)]+3];
            var normal=Vector3.Cross(tangent,broad).normalized;
            for(int k=0;k<sides;k++){
                float a=k*2*Mathf.PI/sides;
                float cap=Mathf.Clamp01(Mathf.Min(j+0.15f,rows.Count-j-.85f));
                v.Add(mid+cap*(broad*.69f*Mathf.Cos(a)+normal*(broad.magnitude*.44f*Mathf.Sin(a)))-Vector3.forward*broad.magnitude*.15f);
                if(j==0)continue;
                int b=(j-1)*sides+k,c=(j-1)*sides+(k+1)%sides;
                tri.AddRange(new[]{b,c,b+sides,c,c+sides,b+sides});
            }
        }
        for(int k=1;k<sides-1;k++){int e=(rows.Count-1)*sides;tri.AddRange(new[]{0,k+1,k,e,e+k,e+k+1});}
        var mesh=new Mesh{name=lockRoot.name+" volume"};mesh.SetVertices(v);mesh.SetTriangles(tri,0);
        mesh.RecalculateNormals();mesh.RecalculateBounds();
        // Consistent winding even if an imported sheet has reversed handedness.
        float vol=0;for(int k=0;k<tri.Count;k+=3)vol+=Vector3.Dot(v[tri[k]],Vector3.Cross(v[tri[k+1]],v[tri[k+2]]));
        if(vol<0){tri.Reverse();mesh.SetTriangles(tri,0);mesh.RecalculateNormals();}
        var g=new GameObject(mesh.name);g.transform.SetParent(lockRoot,false);
        g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=mat;
    }
    public void Pose(float t){
        float retreat=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.58f)/1.14f));
        float release=Mathf.SmoothStep(0,1,(t-1.28f)/1.68f);
        float sweep=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-1.15f)/2.02f));
        floating.localPosition+=Vector3.up*(.13f*retreat-.13f*release);
        torso.localRotation*=Quaternion.Euler(-13*retreat+8*release,20*sweep,-7*retreat);
        head.localRotation*=Quaternion.Euler(-10*retreat+14*release,-16*sweep,-4*retreat);
        right.localRotation*=Quaternion.Euler(-24*retreat,0,33*sweep);
        left.localRotation*=Quaternion.Euler(-16*retreat,0,-25*sweep);
        foreR.localRotation*=Quaternion.Euler(-28*release,0,12*sweep);
        foreL.localRotation*=Quaternion.Euler(-19*release,0,-15*sweep);
        hair.localRotation=hairRest*Quaternion.Euler(5*retreat,-12*sweep,-7*sweep);
    }
}
