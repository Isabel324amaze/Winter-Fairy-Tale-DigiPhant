using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMining
    {
        Material walnut, cutOak, bronze, distantStone, carvedPrint;
        Texture2D galleryArt;
        Transform sheave;
        void PrepareGalleryFinishes()
        {
            galleryArt = Resources.Load<Texture2D>("BossBattle/GhostMineGallery");
            walnut = Finish(new Color(.29f,.15f,.105f),1);
            cutOak = Finish(new Color(.63f,.37f,.22f),1);
            bronze = Finish(new Color(.62f,.36f,.15f),0,.48f);
            distantStone = Finish(new Color(.135f,.105f,.20f));
            if(galleryArt)
            {
                carvedPrint=Finish(Color.white);
                carvedPrint.SetFloat("_Inlay",1);
                carvedPrint.SetTexture("_Gallery",galleryArt);
                foreach(var timber in new[]{oak,cutOak,walnut})
                    timber.SetTexture("_Gallery",galleryArt);
            }
        }

        static Vector2 WallUV(float x,float y)
        {
            // Only the central uninterrupted shale is exposed on the working face.
            float rockU=Mathf.Lerp(.145f,.86f,Mathf.Clamp01(x));
            float ceiling=Mathf.Lerp(.566f,.613f,Mathf.SmoothStep(0,1,Mathf.Abs(rockU-.51f)*18f));
            return new Vector2(rockU,Mathf.Clamp(y,.016f,ceiling));
        }

        static float RockHeight(Vector2 p) =>
            -.56f+.035f*Mathf.Sin(.75f*p.x+1.2f*p.y)+.025f*Mathf.PerlinNoise(p.x*1.1f+48,p.y*.9f);

        void BuildOreFace()
        {
            const int nx=48, ny=28;
            var vertices=new List<Vector3>((nx+1)*(ny+1));
            var uv=new List<Vector2>(vertices.Capacity);
            var faces=new List<int>(nx*ny*6);
            for(int iy=0;iy<=ny;iy++) for(int ix=0;ix<=nx;ix++)
            {
                var p=new Vector2(Mathf.Lerp(-11,11,ix/(float)nx),Mathf.Lerp(-1.2f,10,iy/(float)ny));
                vertices.Add(OnFace(p,RockHeight(p)));
                var view=host.cam.WorldToViewportPoint(stage.TransformPoint(vertices[vertices.Count-1]));
                uv.Add(WallUV(view.x,view.y));
                if(ix==0||iy==0) continue;
                int c=vertices.Count-1, a=c-nx-2;
                faces.AddRange(new[]{a,a+1,c,a,c,c-1});
            }
            oreBed=host.Own(new Material(slate));
            oreBed.SetFloat("_Bed",1);
            if(galleryArt) oreBed.SetTexture("_Gallery",galleryArt);
            UpdateContactShadows();
            var mesh=host.Own(new Mesh{name="Low-relief purple shale"});
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(faces,0);
            mesh.RecalculateBounds();mesh.RecalculateNormals();
            MeshPart("Exposed layers",stage,mesh,oreBed,Vector3.zero,Vector3.one);
        }

        // A rectangular section swept along a profile gives the soffit, fascia, back and both ends thickness.
        Mesh Moulding(string name,IList<Vector2> line,float width,float depth)
        {
            var v=new List<Vector3>();var t=new List<int>();
            var ring=new Vector3[line.Count,4];
            for(int i=0;i<line.Count;i++)
            {
                var tangent=(line[Mathf.Min(i+1,line.Count-1)]-line[Mathf.Max(i-1,0)]).normalized;
                var normal=new Vector2(-tangent.y,tangent.x)*width*.5f;
                for(int j=0;j<4;j++)
                {
                    var p=line[i]+(j<2?normal:-normal);
                    ring[i,j]=new Vector3(p.x,p.y,(j==1||j==2?1:-1)*depth*.5f);
                }
            }
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                int n=v.Count;v.Add(a);v.Add(b);v.Add(c);v.Add(d);
                t.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
            }
            for(int i=1;i<line.Count;i++) for(int j=0;j<4;j++)
            {
                int k=(j+1)%4;
                Quad(ring[i-1,j],ring[i-1,k],ring[i,k],ring[i,j]);
            }
            Quad(ring[0,3],ring[0,2],ring[0,1],ring[0,0]);
            int end=line.Count-1;Quad(ring[end,0],ring[end,1],ring[end,2],ring[end,3]);
            var mesh=host.Own(new Mesh{name=name});
            mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        Transform Arch(Transform parent, Vector3 p, float radius,float rise,float width,float depth, Material mat)
        {
            var line=new List<Vector2>(27);
            for(int i=0;i<=26;i++)
            {
                float a=Mathf.PI*i/26f;
                line.Add(new Vector2(Mathf.Cos(a)*radius,Mathf.Sin(a)*rise));
            }
            return MeshPart("Vault moulding",parent,Moulding("Elliptical carved rib",line,width,depth),mat,p,Vector3.one);
        }

        void GradeMine()
        {
            var data=host.cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing=true;
            data.volumeLayerMask=1<<30;
            var g=Group("Mine light adaptation",stage,stage.InverseTransformPoint(host.cam.transform.position));
            var bounds=g.gameObject.AddComponent<SphereCollider>();
            bounds.radius=.65f;
            bounds.isTrigger=true;
            var volume=g.gameObject.AddComponent<Volume>();
            volume.isGlobal=false;
            volume.priority=90;
            var profile=host.Own(ScriptableObject.CreateInstance<VolumeProfile>());
            volume.sharedProfile=profile;
            var grade=host.Own(profile.Add<ColorAdjustments>());
            grade.postExposure.Override(-.16f);
            grade.contrast.Override(8);
            grade.saturation.Override(13);
            var tone=host.Own(profile.Add<LiftGammaGain>());
            tone.gamma.Override(new Vector4(1f,1f,1f,-.28f));
            var bloom=host.Own(profile.Add<Bloom>());
            bloom.threshold.Override(.77f);
            bloom.intensity.Override(.14f);
            bloom.scatter.Override(.48f);
        }

        // These registration marks are on the front joinery. The deck, reveals and rear
        // bays have their own real depths. Only the timber detail and nameplates sample the artwork.
        Vector3 Mark(float x,float y,float z)
        {
            Ray ray=host.cam.ViewportPointToRay(new Vector3(x/1672f,1f-y/941f,0));
            Vector3 origin=stage.InverseTransformPoint(ray.origin);
            Vector3 direction=stage.InverseTransformDirection(ray.direction);
            return origin+direction*((z-origin.z)/direction.z);
        }

        void Panel(string name, Vector2[] profile, float z, float depth, bool mirror=false)
        {
            // Triangulate the outline so overhanging carved leaves and the open arch
            // cut-outs retain their silhouettes. A second mesh forms the solid oak edges.
            var front=new List<Vector3>();var uv=new List<Vector2>();var outline=new List<Vector2>();
            foreach(var p in profile)
            {
                var point=Mark(mirror?1672-p.x:p.x,p.y,z);
                front.Add(point);outline.Add(new Vector2(point.x,point.y));
                uv.Add(new Vector2(p.x/1672f,1-p.y/941f));
            }
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            var ring=new List<int>();
            float area=0;
            for(int i=0;i<front.Count;i++){ring.Add(i);area+=Cross(outline[i],outline[(i+1)%front.Count]);}
            if(area<0)ring.Reverse();
            var face=new List<int>();
            while(ring.Count>2)
            {
                bool clipped=false;
                for(int i=0;i<ring.Count;i++)
                {
                    int a=ring[(i+ring.Count-1)%ring.Count],b=ring[i],c=ring[(i+1)%ring.Count];
                    var pa=outline[a];var pb=outline[b];var pc=outline[c];
                    if(Cross(pb-pa,pc-pa)<.000001f)continue;
                    bool interior=ring.Exists(k=>k!=a&&k!=b&&k!=c&&
                        Cross(pb-pa,outline[k]-pa)>=0&&Cross(pc-pb,outline[k]-pb)>=0&&Cross(pa-pc,outline[k]-pc)>=0);
                    if(interior)continue;
                    face.AddRange(new[]{a,c,b});ring.RemoveAt(i);clipped=true;break;
                }
                if(!clipped)break;
            }
            var skin=host.Own(new Mesh{name=name});skin.SetVertices(front);skin.SetUVs(0,uv);skin.SetTriangles(face,0);
            skin.RecalculateNormals();skin.RecalculateBounds();MeshPart(name,stage,skin,carvedPrint,Vector3.zero,Vector3.one);
            var edge=new List<Vector3>();var tri=new List<int>();
            for(int i=0;i<front.Count;i++)
            {
                int j=(i+1)%front.Count;var a=front[i];var b=front[j];int n=edge.Count;
                edge.Add(a);edge.Add(b);edge.Add(b+Vector3.forward*depth);edge.Add(a+Vector3.forward*depth);
                if(area>0)tri.AddRange(new[]{n,n+1,n+2,n,n+2,n+3});else tri.AddRange(new[]{n,n+2,n+1,n,n+3,n+2});
            }
            var sides=host.Own(new Mesh{name=name+" edge"});sides.SetVertices(edge);sides.SetTriangles(tri,0);
            sides.RecalculateNormals();sides.RecalculateBounds();MeshPart(name+" reveal",stage,sides,oak,Vector3.zero,Vector3.one);
        }

        const float GalleryRailTop = 265f;

        void BuildArcade()
        {
            // Deck is visible through the side returns and between the three operator stools.
            Vector3 left=Mark(-26,320,.16f),right=Mark(1698,320,.16f);
            float span=right.x-left.x, mid=(left.x+right.x)*.5f;
            const float deck=2.62f;
            for(int i=0;i<38;i++)
                Box("Gallery floorboard",new Vector3(left.x+span*(i+.5f)/38,deck-.10f,2.52f),
                    new Vector3(span/38-.012f,.20f,4.85f),i%4==1?walnut:oak);
            var upper=Mark(836,GalleryRailTop,.12f);
            var carvedTop=Mark(836,280,.12f);
            var lower=Mark(836,361,.12f);
            Box("Gallery breastsummer",new Vector3(mid,(upper.y+lower.y)*.5f,.38f),
                new Vector3(span,upper.y-lower.y,.51f),walnut);
            // Register the shaft lining to the same strata as the playable rock face.
            var skirtVertices=new List<Vector3>();var skirtUV=new List<Vector2>();var cells=new List<int>();
            const int columns=40;
            for(int j=0;j<=8;j++)
            for(int i=0;i<=columns;i++)
            {
                float u=-.04f+1.08f*i/columns,v=Mathf.Lerp(357,451,j/8f);
                var point=Mark(1672f*u,v,.065f);
                skirtVertices.Add(point);skirtUV.Add(WallUV(u,1-v/941f));
                if(i==0||j==0)continue;
                int n=skirtVertices.Count-1;
                cells.AddRange(new[]{n-columns-2,n-columns-1,n,n-columns-2,n,n-1});
            }
            var wall=host.Own(new Mesh{name="Top of shaft wall"});
            wall.SetVertices(skirtVertices);wall.SetUVs(0,skirtUV);wall.SetTriangles(cells,0);
            wall.RecalculateNormals();wall.RecalculateBounds();
            MeshPart("Shaft lining",stage,wall,oreBed,Vector3.zero,Vector3.one);
            var inlay=InlayMesh();
            for(int i=0;i<8;i++)
            {
                var start=left.x+i*span/8;var cx=start+span/16;
                MeshPart("Carved oak frieze",stage,inlay,carvedPrint,new Vector3(cx,(carvedTop.y+lower.y)*.5f,.113f),
                    new Vector3(span/8/2.08f,(carvedTop.y-lower.y)*.88f/.414f,1));
                Box("Mortised divider",new Vector3(start,(upper.y+lower.y)*.5f,.09f),
                    new Vector3(.072f,upper.y-lower.y,.105f),cutOak);
            }
            Box("Carved panel bead",new Vector3(mid,carvedTop.y,.14f),new Vector3(span,.055f,.14f),oak);
            Box("Rolled coping",new Vector3(mid,upper.y,.31f),new Vector3(span,.095f,.53f),cutOak);
            Box("Lower oak bead",new Vector3(mid,lower.y,.26f),new Vector3(span,.095f,.42f),oak);
            // Outer piers are carved on their camera-facing surface and return into the deck.
            Vector2[] carved={new(131,0),new(176,0),new(157,47),new(153,77),new(174,120),new(190,89),
                new(206,57),new(235,19),new(258,0),new(334,0),new(307,21),new(289,27),new(298,32),
                new(263,49),new(274,51),new(240,77),new(216,107),new(208,131),new(225,139),new(219,154),
                new(208,160),new(205,291),new(161,291),new(157,161),new(145,155),new(142,140),new(159,131),
                new(144,103),new(125,80),new(117,62)};
            Vector2[] jamb={new(0,0),new(91,0),new(65,35),new(42,76),new(24,115),new(20,135),
                new(54,141),new(49,156),new(34,161),new(30,305),new(0,332)};
            for(int side=0;side<2;side++)
            {
                Panel("Carved springer",carved,.18f,.55f,side==1);
                Panel("Outer jamb",jamb,-.09f,.62f,side==1);
                float x=side==0?left.x+.26f:right.x-.26f;
                Beam("Diagonal corbel",new Vector3(x,lower.y-.65f,.45f),new Vector3(x+(side==0?1:-1)*.71f,lower.y,.45f),.19f,.30f,oak);
                var a=Mark(side==0?20:1652,205,.30f);
                var b=new Vector3(x+(side==0?1:-1)*.92f,upper.y+.70f,3.02f);
                Beam("Side handrail",a,b,.13f,.16f,cutOak);
                for(int j=0;j<7;j++)
                {
                    Vector3 top=Vector3.Lerp(a,b,j/6f);
                    Rod("Turned return baluster",stage,new Vector3(top.x,deck,top.z),top,.044f,oak);
                    Shape("Baluster turning",PrimitiveType.Sphere,stage,top-Vector3.up*.42f,new Vector3(.15f,.22f,.15f),cutOak);
                }
            }
            // The rail above the labels lies behind the carved pillars, clear of the hats.
            var beam=Mark(836,50,1.90f);
            Box("Lintel",new Vector3(mid,beam.y,1.95f),new Vector3(span,.24f,.52f),walnut);
            Box("Lintel moulding",new Vector3(mid,beam.y-.11f,1.70f),new Vector3(span,.062f,.16f),cutOak);
            Nameplate(362,528); Nameplate(757,914); Nameplate(1141,1306);
        }

        void Nameplate(float x0,float x1)
        {
            const float top=8,bottom=56,r=15;
            Vector2[] shape={new(x0+r,top),new(x1-r,top),new(x1-4,top+4),new(x1,top+r),new(x1,bottom-r),
                new(x1-5,bottom-4),new(x1-r,bottom),new(x0+r,bottom),new(x0+4,bottom-4),new(x0,bottom-r),
                new(x0,top+r),new(x0+5,top+4)};
            Panel("Enamelled operator plate",shape,1.52f,.14f);
        }

        void BuildDistantChamber()
        {
            float[] sets={3.8f,7.25f,12.1f};
            var lights=new Vector4[9];
            var posts=new[]{-10.10f,-6.75f,-2.22f,2.20f,6.55f,10.12f};
            int lamp=0;
            for(int row=0;row<sets.Length;row++)
            {
                float z=sets[row], spring=4.92f+.09f*row, rise=2.76f;
                for(int j=0;j<posts.Length;j++)
                {
                    float x=posts[j];
                    Box("Oak pier",new Vector3(x,(spring+2.4f)*.5f,z),new Vector3(.29f,spring-2.4f,.43f),row==0?oak:walnut);
                    Box("Stepped capital",new Vector3(x,spring-.03f,z),new Vector3(.44f,.16f,.50f),cutOak);
                    if(row+1<sets.Length) Beam("Longitudinal purlin",new Vector3(x,spring+.17f,z),
                        new Vector3(x,spring+.23f,sets[row+1]),.20f,.25f,walnut);
                    if(j==0)continue;
                    float width=(x-posts[j-1])*.5f;var p=new Vector3(x-width,spring,z);
                    Arch(stage,p,width,rise,.32f,.46f,row==0?oak:walnut);
                    Arch(stage,p+Vector3.back*.246f,width-.083f,rise-.070f,.058f,.044f,cutOak);
                }
                for(int j=0;j<3;j++)
                {
                    if((j+row)%2==1||(row==0&&j==2))continue;
                    float x=(j-1)*4.68f+(row%2==0?1.15f:-.65f);
                    var p=new Vector3(x,5.94f+.15f*row,z-.07f);
                    Lantern(p,row==0?.65f:.50f,row==0);
                    lights[lamp++]=new Vector4(p.x,p.y-.26f,p.z,1);
                }
            }
            Shader.SetGlobalVectorArray("_DigiPhantDriftLights",lights);
            // Bright foreground lamps hang to the sides of the heads, as in the reference.
            foreach(int px in new[]{120,607,1005,1350})
            {
                var p=Mark(px,112,.89f);
                float scale=px==120?1.08f:.72f;
                Rod("Lantern suspension",stage,p+Vector3.up*.14f,p+Vector3.up*.94f,.018f,bronze);
                Lantern(p,scale,false);
            }
            Box("Rear mine wall",new Vector3(0,5.7f,16.1f),new Vector3(30,13,.9f),distantStone);
            Box("Gallery roof",new Vector3(0,8.0f,7.8f),new Vector3(26,.7f,17),shale);
            Box("Haul floor",new Vector3(0,2.40f,9),new Vector3(25,.38f,15),slate);
            for(int side=-1;side<=1;side+=2)
                Box("Sidewall",new Vector3(side*10.7f,5.3f,8),new Vector3(.8f,7,17),shale);
            for(int j=0;j<24;j++)
            {
                float x=(j%12-5.5f)*1.25f,z=9.7f+3.9f*(j/12)+.38f*Mathf.Sin(j*3f);
                var r=MeshPart("Receding strata",stage,cobble,j%3==0?shale:distantStone,
                    new Vector3(x,3.0f+.24f*Mathf.Sin(j*2),z),new Vector3(1.35f,.96f,1.18f));
                r.localRotation=Quaternion.Euler(j*11,31*j,9);
                if(j%4!=1)continue;
                for(int k=-1;k<=1;k++)
                {
                    var c=MeshPart("Quartz in back gallery",stage,shard,k==0?purple:purpleLight,
                        new Vector3(x+k*.14f,3.51f,z-.22f),new Vector3(.13f,.48f+.21f*Mathf.Cos(k*2),.14f));
                    c.localRotation=Quaternion.Euler(9,j*11,-k*24);
                }
            }
        }

        void BuildSheave()
        {
            // Show the face of the grooved pulley; its rotation follows the cable paid out.
            sheave=Group("Brass pulley face",stage,Pivot+new Vector3(0,.005f,-.35f));
            foreach(float r in new[]{.29f,.236f})
            {
                Arch(sheave,Vector3.zero,r,r,.040f,.075f,brass);
                var half=Arch(sheave,Vector3.zero,r,r,.040f,.075f,brass);
                half.localRotation=Quaternion.Euler(0,0,180);
            }
            for(int i=0;i<6;i++)
            {
                var spoke=Quaternion.Euler(0,0,i*60)*Vector3.up;
                Rod("Sheave spoke",sheave,spoke*.055f,spoke*.235f,.027f,bronze);
            }
            Rod("Polished axle",sheave,Vector3.back*.083f,Vector3.forward*.14f,.079f,brass);
            Beam("Fixed pulley bracket",Pivot+new Vector3(0,.39f,-.29f),Pivot+new Vector3(0,.08f,-.29f),.116f,.094f,cutOak);
        }

        Mesh InlayMesh()
        {
            // A small sample of the concept's acanthus carving acts as wood inlay on the solid beam.
            var m=host.Own(new Mesh{name="Acanthus inlay face"});
            m.vertices=new[]{new Vector3(-1.04f,-.207f,0),new Vector3(-1.04f,.207f,0),new Vector3(1.04f,.207f,0),new Vector3(1.04f,-.207f,0)};
            m.uv=new[]{new Vector2(.125f,.628f),new Vector2(.125f,.683f),new Vector2(.344f,.683f),new Vector2(.344f,.628f)};
            m.triangles=new[]{0,1,2,0,2,3};m.RecalculateNormals();m.RecalculateBounds();return m;
        }

        void BatchScenery()
        {
            // Keep the crew, winding drum, levers and cable independent. The stationary carvings,
            // rail sleepers and lantern cages can share a draw call for each finish.
            var batches=new Dictionary<Material,List<CombineInstance>>();
            var bed=stage.worldToLocalMatrix;
            foreach(var f in stage.GetComponentsInChildren<MeshFilter>())
            {
                if(f.transform.IsChildOf(sheave)||f.transform.IsChildOf(spool)) continue;
                var r=f.GetComponent<MeshRenderer>();
                if(!r || !r.sharedMaterial || r.sharedMaterial==oreBed || !f.sharedMesh || !f.sharedMesh.isReadable || f.sharedMesh.subMeshCount!=1) continue;
                if(!batches.TryGetValue(r.sharedMaterial,out var list)) batches.Add(r.sharedMaterial,list=new());
                list.Add(new CombineInstance {mesh=f.sharedMesh,transform=bed*f.transform.localToWorldMatrix});
                r.enabled=false;
            }
            foreach(var entry in batches)
            {
                var combined=host.Own(new Mesh{name="Gallery "+entry.Key.name,indexFormat=IndexFormat.UInt32});
                combined.CombineMeshes(entry.Value.ToArray(),true,true);
                MeshPart("Gallery joinery",stage,combined,entry.Key,Vector3.zero,Vector3.one);
            }
        }
    }
}
}
