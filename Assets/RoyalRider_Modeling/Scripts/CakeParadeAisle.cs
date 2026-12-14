using UnityEngine;

namespace RoyalRiderModeling
{
    // The decorative gifts share the props mesh with the furniture. Move just
    // the gifts on the cake plinth as the plinth is narrowed for the procession.
    public static class CakeParadeAisle
    {
        internal static readonly Vector3 Center=new Vector3(0,29.87f,183.4f);
        public static void Prepare(){
            foreach(var filter in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None)){
                bool cake=filter.name.StartsWith("Castle_BirthdayCake");
                if(!cake && !filter.name.StartsWith("Castle_PartyProps"))continue;
                if(!filter.sharedMesh || filter.sharedMesh.name.EndsWith(" (procession)"))continue;
                Mesh mesh=filter.mesh;var vertices=mesh.vertices;
                for(int i=0;i<vertices.Length;i++){
                    Vector3 p=filter.transform.TransformPoint(vertices[i])-Center;
                    if(!cake && (p.y>2.3f || p.x*p.x+p.z*p.z>3.91f*3.91f))continue;
                    p.x*=.80f;p.z*=.80f;
                    vertices[i]=filter.transform.InverseTransformPoint(Center+p);
                }
                mesh.vertices=vertices;mesh.RecalculateBounds();mesh.name+=" (procession)";
                if(filter.TryGetComponent<MeshCollider>(out var collider))collider.sharedMesh=mesh;
            }
        }
    }
}
