using UnityEditor;
using UnityEngine;

namespace WinterFairyTale.EditorTools
{
    // Preserve the original seated mesh as its bind pose. Joint distances are measured in its local coordinates.
    internal static class CoalWalkSkin
    {
        internal static void Bind(Transform friendly)
        {
            foreach (string side in new[] {"L","R"})
            {
                BindLimb(friendly.Find("Foot"+side), "Hip", "Knee", "Ankle", 0,.16f,.33f);
                BindLimb(friendly.Find("Paw"+side), "Shoulder", "Elbow", "Wrist", -.19f,-.09f,0);
            }
        }

        static void BindLimb(Transform limb,string first,string second,string third,float a,float b,float c)
        {
            var filter=limb.GetComponent<MeshFilter>();
            if (!filter) return;
            var mesh=Object.Instantiate(filter.sharedMesh);
            var materials=limb.GetComponent<MeshRenderer>().sharedMaterials;
            var bones=new Transform[3];
            string[] names={first,second,third}; float[] starts={a,b,c};
            var bind=new Matrix4x4[3];
            for(int i=0;i<3;i++)
            {
                bones[i]=new GameObject(names[i]).transform;
                bones[i].SetParent(i==0?limb:bones[i-1],false);
                bones[i].localPosition=Vector3.forward*(i==0?a:starts[i]-starts[i-1]);
                bind[i]=bones[i].worldToLocalMatrix*limb.localToWorldMatrix;
            }
            var vertices=mesh.vertices; var weights=new BoneWeight[vertices.Length];
            for(int i=0;i<vertices.Length;i++)
            {
                float z=vertices[i].z;
                int j=z<(b+c)*.5f?0:1;
                float margin=(starts[j+1]-starts[j])*.26f;
                float k=Mathf.SmoothStep(0,1,Mathf.InverseLerp(starts[j+1]-margin,starts[j+1]+margin,z));
                weights[i]=new BoneWeight{boneIndex0=j,boneIndex1=j+1,weight0=1-k,weight1=k};
            }
            mesh.bindposes=bind;mesh.boneWeights=weights;mesh.name="Coal_"+limb.name+"_Skin";
            AssetDatabase.CreateAsset(mesh,"Assets/WinterFairyTale/Generated/Meshes/"+mesh.name+".asset");
            Object.DestroyImmediate(limb.GetComponent<MeshRenderer>());Object.DestroyImmediate(filter);
            var skin=limb.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh=mesh;skin.sharedMaterials=materials;skin.bones=bones;skin.rootBone=bones[0];
            skin.localBounds=new Bounds(Vector3.zero,Vector3.one*1.4f);
        }
    }
}
