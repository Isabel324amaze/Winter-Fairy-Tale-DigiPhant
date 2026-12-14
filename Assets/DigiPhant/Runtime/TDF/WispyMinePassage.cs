using System.Collections.Generic;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    // The portal surface extends the view through the ride's solid cave wall.
    // Its rim and crystal clusters are actual meshes in the station.
    internal sealed class WispyMinePassage : MonoBehaviour
    {
        Mesh rock;
        Material surface;
        Mesh clearTimber;
        MeshRenderer timber, cutaway;
        bool previousHide, sightlineOpen;

        // One timber bent sits directly between the story camera and Wispy.
        // Use a cinematic cutaway for the whole frame while leaving all adjoining
        // bents, the moving train and the station geometry in place.
        internal void OpenSightline(Transform boss)
        {
            if (sightlineOpen) return;
            var frame = GameObject.Find("L3_MineTimber");
            if (!frame || frame.scene != gameObject.scene) return;
            if (!cutaway)
            {
                timber=frame.GetComponent<MeshRenderer>();
                var original=frame.GetComponent<MeshFilter>()?.sharedMesh;
                if (!timber || !original || !original.isReadable) return;
                var post=boss.position-boss.right*2.95f+boss.forward*.40f;
                var span=Vector3.ProjectOnPlane(boss.forward*3.88f+boss.right*.48f,Vector3.up);
                Vector3[] vertices=original.vertices;
                clearTimber=Instantiate(original);
                clearTimber.name="Mine framing, meeting cutaway";
                for (int sub=0;sub<original.subMeshCount;sub++)
                {
                    int[] tris=original.GetTriangles(sub);
                    var keep=new List<int>(tris.Length);
                    for (int i=0;i<tris.Length;i+=3)
                    {
                        Vector3 center=frame.transform.TransformPoint((vertices[tris[i]]+vertices[tris[i+1]]+vertices[tris[i+2]])/3f);
                        Vector3 offset=Vector3.ProjectOnPlane(center-post,Vector3.up);
                        float u=Mathf.Clamp01(Vector3.Dot(offset,span)/span.sqrMagnitude);
                        if ((offset-span*u).sqrMagnitude < .94f*.94f) continue;
                        keep.Add(tris[i]); keep.Add(tris[i+1]); keep.Add(tris[i+2]);
                    }
                    clearTimber.SetTriangles(keep,sub,false);
                }
                var copy=new GameObject("Station timber (camera cutaway)");
                copy.transform.SetParent(frame.transform,false);
                copy.layer=frame.layer;
                copy.AddComponent<MeshFilter>().sharedMesh=clearTimber;
                cutaway=copy.AddComponent<MeshRenderer>();
                cutaway.sharedMaterials=timber.sharedMaterials;
                cutaway.shadowCastingMode=timber.shadowCastingMode;
                cutaway.receiveShadows=timber.receiveShadows;
            }
            sightlineOpen=true;
            previousHide=timber.forceRenderingOff;
            cutaway.enabled=!previousHide;
            timber.forceRenderingOff=true;
        }

        internal void CloseSightline()
        {
            if (!sightlineOpen) return;
            sightlineOpen=false;
            if (timber) timber.forceRenderingOff=previousHide;
            if (cutaway) cutaway.enabled=false;
        }
        internal static WispyMinePassage At(BossActor boss)
        {
            var passage = boss.GetComponentInChildren<WispyMinePassage>(true);
            if (passage) return passage;
            var t = new GameObject("Wispy's amethyst passage").transform;
            var inward = (-boss.transform.forward - boss.transform.right * .18f).normalized;
            t.SetPositionAndRotation(boss.transform.position - boss.transform.forward * 5.70f -
                boss.transform.right * 3.92f + Vector3.up * 1.85f, Quaternion.LookRotation(inward, Vector3.up));
            t.SetParent(boss.transform, true);
            passage = t.gameObject.AddComponent<WispyMinePassage>();
            passage.Build();
            return passage;
        }

        void Build()
        {
            var positions = new List<Vector3>();
            var colors = new List<Color>();
            var indices = new List<int>();
            var rng = new System.Random(718);
            float Rand() => (float)rng.NextDouble();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Color col)
            {
                int start = positions.Count;
                positions.Add(a); positions.Add(b); positions.Add(c);
                for (int k = 0; k < 3; k++) { indices.Add(start + k); colors.Add(col); }
            }

            const int count = 24;
            var edges = new Vector3[3,count];
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count;
                var v = new Vector3(1.98f * Mathf.Cos(angle), 1.68f * Mathf.Sin(angle), 0);
                v.y = Mathf.Max(-1.47f, v.y);
                edges[0,i] = v * (.96f + .055f * Rand());
                edges[1,i] = v * (1.08f + .09f * Rand()) + Vector3.back * (.13f + .20f * Rand());
                edges[2,i] = v * (1.19f + .14f * Rand()) + Vector3.forward * (.24f + .13f * Rand());
            }
            for (int i = 0; i < count; i++)
            {
                int n = (i+1) % count;
                Tri(Vector3.zero, edges[0,i], edges[0,n], Color.clear);
                for (int row = 0; row < 2; row++)
                {
                    Color c = Color.Lerp(new Color(.15f,.105f,.22f), new Color(.36f,.27f,.41f), Rand());
                    Tri(edges[row,i], edges[row+1,i], edges[row,n], c);
                    Tri(edges[row,n], edges[row+1,i], edges[row+1,n], Color.Lerp(c, new Color(.15f,.13f,.25f),.32f));
                }
            }
            // Broken pit props give the branch a scale and a threshold of its own.
            void Timber(Vector3 a, Vector3 b, float width, float thickness, Color tint)
            {
                var side = new Vector3(-(b-a).y,(b-a).x,0).normalized * width * .5f;
                var depth = Vector3.forward * thickness * .5f;
                var corners = new[] { -side-depth,side-depth,side+depth,-side+depth };
                for (int j=0;j<4;j++)
                {
                    var v=corners[j]; var w=corners[(j+1)%4];
                    Color face=Color.Lerp(tint,new Color(.19f,.13f,.19f), j*.13f);
                    Tri(a+v,b+v,b+w,face); Tri(a+v,b+w,a+w,face);
                }
                Tri(b+corners[0],b+corners[1],b+corners[2],tint);
                Tri(b+corners[0],b+corners[2],b+corners[3],tint);
            }
            var wood = new Color(.37f,.245f,.22f);
            foreach (float side in new[] { -1f,1f })
            {
                var foot = new Vector3(side*1.67f,-1.53f,-.19f);
                var lintel = new Vector3(side*1.58f,.90f,-.19f);
                Timber(foot,lintel,.19f,.18f,wood);
                Timber(lintel+Vector3.down*.35f,lintel+new Vector3(-side*.53f,.45f,0),.13f,.16f,wood);
                Timber(lintel,new Vector3(side*.78f,1.43f,-.19f),.22f,.23f,wood);
            }
            Timber(new Vector3(-.86f,1.45f,-.19f),new Vector3(.86f,1.43f,-.19f),.19f,.22f,wood);
            // The sill meets the sloping rock floor. Worn runners lead into the aperture.
            Vector3 Bed(float x,float z) => new Vector3(x,-1.46f+.51f*z,z);
            var ballast = new Color(.32f,.25f,.34f);
            for (int i=0;i<8;i++)
            {
                float z=-i*.42f, next=z-.42f;
                Timber(Bed(-.75f,z)+Vector3.up*.06f,Bed(.75f,z)+Vector3.up*.06f,.075f,.15f,wood);
                var a=Bed(-.86f,z); var b=Bed(.86f,z);
                var c=Bed(.86f,next); var d=Bed(-.86f,next);
                Tri(a,b,c,ballast); Tri(a,c,d,ballast);
                foreach (float side in new[]{-1f,1f})
                {
                    var left=Bed(side*.86f,z); var right=Bed(side*.86f,next);
                    var outer=Bed(side*(1.62f+.12f*Mathf.Sin(i)),z)-Vector3.up*1.05f;
                    var nextOuter=Bed(side*(1.62f+.12f*Mathf.Sin(i+1)),next)-Vector3.up*1.05f;
                    Tri(left,outer,right,ballast); Tri(outer,nextOuter,right,ballast);
                    float x=side*.52f;
                    var railA=Bed(x-.026f,z)+Vector3.up*.105f; var railB=Bed(x+.026f,z)+Vector3.up*.105f;
                    var railC=Bed(x+.026f,next)+Vector3.up*.105f; var railD=Bed(x-.026f,next)+Vector3.up*.105f;
                    var steel=new Color(.51f,.43f,.54f);
                    Tri(railA,railB,railC,steel); Tri(railA,railC,railD,steel);
                }
            }
            for (int i=0;i<14;i++)
            {
                float side = i<7 ? -1f : 1f;
                float a = Rand()*.75f;
                var foot = new Vector3(side * (1.42f + .56f*a), -1.32f + a*.9f, -.16f-Rand()*.18f);
                var tip = foot + new Vector3(-side*(.04f+Rand()*.18f),.22f+Rand()*.51f,-.05f);
                float rad = .042f + Rand()*.068f;
                for (int j=0;j<5;j++)
                {
                    float p=j*Mathf.PI*2/5, q=(j+1)*Mathf.PI*2/5;
                    var v = foot + new Vector3(Mathf.Cos(p),0,Mathf.Sin(p))*rad;
                    var w = foot + new Vector3(Mathf.Cos(q),0,Mathf.Sin(q))*rad;
                    Tri(v,w,tip,Color.Lerp(new Color(.34f,.17f,.62f),new Color(.71f,.60f,.95f),Rand()));
                }
            }
            rock = new Mesh { name = "Fractured amethyst mouth" };
            rock.SetVertices(positions); rock.SetColors(colors); rock.SetTriangles(indices,0); rock.RecalculateBounds();
            gameObject.AddComponent<MeshFilter>().sharedMesh = rock;
            surface = new Material(Resources.Load<Shader>("BossBattle/WispyPassage"));
            var renderer = gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = surface;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void OnDestroy()
        {
            CloseSightline();
            if (cutaway) Destroy(cutaway.gameObject);
            if (clearTimber) Destroy(clearTimber);
            if (rock) Destroy(rock);
            if (surface) Destroy(surface);
        }
    }
}
