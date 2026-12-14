using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcasePuzzle
    {
        const float TileX=.97f, TileZ=.86f, BoardX=1.58f, BoardZ=.01f;
        static readonly Vector2[] loose = {
            new(-3.24f,1.40f),new(-2.16f,1.36f),new(-1.10f,1.42f),
            new(-3.30f,.46f),new(-2.23f,.41f),new(-1.12f,.47f),
            new(-3.22f,-.50f),new(-2.18f,-.54f),new(-1.10f,-.47f),
            new(-3.30f,-1.44f),new(-2.20f,-1.49f),new(-1.10f,-1.45f)};
        static readonly float[] looseAngle={-9,6,-8,8,-7,10,-9,8,-7,8,-8,6};
        readonly Transform[] tile=new Transform[Count], shadow=new Transform[Count];
        readonly LineRenderer[] focusLine=new LineRenderer[Count], targetLine=new LineRenderer[Count];
        readonly int[] slotForPiece=new int[Count];
        Material goldInk, quietInk, fitInk;
        static Vector2 PaperToWorld(Vector2 p)=>new(BoardX+(p.x-785)/162f*TileX,BoardZ-(p.y-315)/144f*TileZ);
        Vector2 LoosePosition(int id){
            Vector2 p=loose[slotForPiece[id]];
            return new Vector2(785+(p.x-BoardX)*162/TileX,315-(p.y-BoardZ)*144/TileZ);
        }
        Material ColorMat(Color c){
            var m=host.Own(new Material(Shader.Find("Universal Render Pipeline/Unlit")));
            m.SetColor("_BaseColor",c);return m;
        }
        static Color Hex(string hex){ColorUtility.TryParseHtmlString("#"+hex,out var c);return c;}
        Material Solid(string hex)=>ColorMat(Hex(hex));
        Material Surface(string hex,float mode){
            var m=host.Own(new Material(Resources.Load<Shader>("BossBattle/PuzzlePartyPaper")));
            m.SetVector("_Tint",Hex(hex).linear);m.SetFloat("_Surface",mode);return m;
        }
        Material Print(float guide){
            var m=host.Own(new Material(Resources.Load<Shader>("BossBattle/PuzzlePartyPaper")));
            m.SetTexture("_MainTex",image);m.SetFloat("_Guide",guide);return m;
        }
        Transform MeshObject(string name,Transform parent,Mesh mesh,params Material[] materials){
            var obj=new GameObject(name){layer=30};obj.transform.SetParent(parent,false);
            obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterials=materials;
            return obj.transform;
        }
        // Rounded solid plinth, with a separate top and edge colour.
        void Slab(string name,Vector3 pos,float width,float depth,float radius,float h,Material top,Material edge){
            var vs=new List<Vector3>();var ti=new List<int>();var si=new List<int>();
            vs.Add(Vector3.up*h);int k=0;
            for(int c=0;c<4;c++){
                float x=(c==0||c==3?1:-1)*(width/2-radius);
                float z=(c<=1?1:-1)*(depth/2-radius);
                for(int j=0;j<=8;j++){float a=(c*90f+j*90f/8)*Mathf.Deg2Rad;
                    vs.Add(new Vector3(x+radius*Mathf.Cos(a),h,z+radius*Mathf.Sin(a)));k++;}
            }
            for(int i=0;i<k;i++){int a=i+1,b=(i+1)%k+1;ti.AddRange(new[]{0,b,a});
                int p=vs.Count;vs.AddRange(new[]{vs[a],vs[b],vs[b]-Vector3.up*h,vs[a]-Vector3.up*h});
                si.AddRange(new[]{p,p+1,p+2,p,p+2,p+3});}
            var mesh=host.Own(new Mesh{name=name,subMeshCount=2});mesh.SetVertices(vs);mesh.SetTriangles(ti,0);mesh.SetTriangles(si,1);mesh.RecalculateNormals();
            MeshObject(name,stage,mesh,top,edge).localPosition=pos;
        }
        LineRenderer Stroke(Transform parent,List<Vector2> outline,float y,float width,Material mat,float shrink=1){
            var obj=new GameObject("Cut line"){layer=30};obj.transform.SetParent(parent,false);
            var line=obj.AddComponent<LineRenderer>();line.useWorldSpace=false;line.loop=true;line.numCornerVertices=2;
            line.alignment=LineAlignment.TransformZ;obj.transform.localRotation=Quaternion.Euler(90,0,0);
            line.positionCount=outline.Count;line.widthMultiplier=width;line.sharedMaterial=mat;
            for(int i=0;i<outline.Count;i++){var p=outline[i];line.SetPosition(i,new Vector3(p.x*TileX*shrink,p.y*TileZ*shrink,-y));}
            return line;
        }
        void BuildWorld(){
            var print=Print(0);var guide=Print(1);var chip=Solid("A16740");var ply=Solid("E6BB82");
            var floor=Surface("AF8D86",3);var walnut=Solid("653E31");var mat=Surface("608782",1);var seam=Solid("CAAD8D");
            goldInk=Solid("FFCC51");quietInk=Solid("835D4B");fitInk=Solid("5DCDC4");
            // One low parquet and felt play surface. All game geometry stays on this ground plane.
            if(!inWorld)Slab("Palace inlaid floor",new Vector3(0,-.29f,0),58,58,.08f,.23f,floor,walnut);   // WFT: in-world, the room's floor
            Slab("Carpet shadow",new Vector3(.035f,-.047f,-.065f),8.68f,4.8f,.26f,.025f,Solid("654D48"),walnut);
            Slab("Carpet bound edge",new Vector3(0,-.035f,0),8.64f,4.8f,.27f,.030f,seam,walnut);
            Slab("Quiet wool rug",new Vector3(0,-.005f,0),8.56f,4.72f,.23f,.026f,mat,mat);
            Slab("Board contact shadow",new Vector3(BoardX+.045f,.024f,BoardZ-.052f),4.31f,3.03f,.145f,.012f,Solid("3A5653"),walnut);
            Slab("Walnut board",new Vector3(BoardX,.039f,BoardZ),4.30f,3.02f,.15f,.105f,Solid("9C6C4A"),walnut);
            Slab("Maple inlay",new Vector3(BoardX,.144f,BoardZ),4.14f,2.87f,.085f,.024f,ply,chip);
            Slab("Recess lining",new Vector3(BoardX,.168f,BoardZ),3.945f,2.645f,.04f,.012f,quietInk,quietInk);
            var shadowInk=Solid("354D49");var shadowMesh=new Material[]{shadowInk,shadowInk};
            for(int slot=0;slot<Count;slot++)slotForPiece[tray[slot]]=slot;
            for(int id=0;id<Count;id++){
                var outline=Cut(id);var mesh=CutMesh(id,outline);
                var socket=MeshObject("Socket "+(id+1),stage,mesh,guide,chip);
                Vector2 home=PaperToWorld(Home(id));socket.localPosition=new(home.x,.182f,home.y);
                socket.localScale=new Vector3(.993f,.15f,.993f);
                targetLine[id]=Stroke(socket,outline,.064f,.015f,quietInk);
                tile[id]=MeshObject("Cake piece "+(id+1),stage,mesh,print,chip);
                shadow[id]=MeshObject("Piece contact shadow",stage,mesh,shadowMesh);
                focusLine[id]=Stroke(tile[id],outline,.064f,.031f,goldInk);
            }
        }
        List<Vector2> Cut(int id){
            int x=id%Columns,y=id/Columns;var outline=new List<Vector2>{new(-.5f,-.5f)};
            int Sign(int col,int row,bool vertical)=>((col*7+row*3+(vertical?1:0))%3==0)?1:-1;
            void Edge(Vector2 end,int tab){
                Vector2 start=outline[outline.Count-1],along=end-start,normal=new(along.y,-along.x);
                if(tab!=0){
                    Vector2[] curve={new(.34f,0), new(.402f,.009f),new(.43f,.038f),new(.417f,.074f),new(.396f,.11f),
                        new(.400f,.153f),new(.433f,.184f),new(.467f,.20f),new(.5f,.206f),new(.533f,.20f),new(.567f,.184f),
                        new(.600f,.153f),new(.604f,.11f),new(.583f,.074f),new(.57f,.038f),new(.598f,.009f),new(.66f,0)};
                    foreach(var p in curve)outline.Add(start+along*p.x+normal*(p.y*tab));}
                outline.Add(end);
            }
            Edge(new(.5f,-.5f),y==Rows-1?0:Sign(x,y,false));
            Edge(new(.5f,.5f),x==Columns-1?0:Sign(x,y,true));
            Edge(new(-.5f,.5f),y==0?0:-Sign(x,y-1,false));
            Edge(new(-.5f,-.5f),x==0?0:-Sign(x-1,y,true));
            outline.RemoveAt(outline.Count-1);return outline;
        }
        Mesh CutMesh(int id,List<Vector2> outline){
            int n=outline.Count;
            var vertices=new List<Vector3>();var uv=new List<Vector2>();var top=new List<int>();var sides=new List<int>();
            foreach(var p in outline)
            {
                vertices.Add(new Vector3(p.x*TileX,.058f,p.y*TileZ));
                uv.Add(new Vector2((id%Columns+.5f+p.x)/Columns,(Rows-.5f-id/Columns+p.y)/Rows));
            }
            float Cross(Vector2 a,Vector2 b)=>a.x*b.y-a.y*b.x;
            var ring=new List<int>();for(int i=0;i<n;i++)ring.Add(i);
            while(ring.Count>2)
            {
                bool found=false;
                for(int j=0;j<ring.Count;j++)
                {
                    int a=ring[(j+ring.Count-1)%ring.Count],b=ring[j],c=ring[(j+1)%ring.Count];
                    var A=outline[a];var B=outline[b];var C=outline[c];
                    if(Cross(B-A,C-A)<.000001f)continue;
                    bool outside=true;
                    foreach(int k in ring)
                    {
                        if(k==a||k==b||k==c)continue;
                        var p=outline[k];
                        if(Cross(B-A,p-A)>=-.000001f&&Cross(C-B,p-B)>=-.000001f&&Cross(A-C,p-C)>=-.000001f){outside=false;break;}
                    }
                    if(!outside)continue;
                    top.AddRange(new[]{a,c,b});ring.RemoveAt(j);found=true;break;
                }
                if(!found)throw new System.InvalidOperationException("Invalid jigsaw silhouette.");
            }
            for(int i=0;i<n;i++)
            {
                var a=vertices[i];var b=vertices[(i+1)%n];int v=vertices.Count;
                vertices.AddRange(new[]{a,b,new Vector3(b.x,0,b.z),new Vector3(a.x,0,a.z)});
                uv.AddRange(new[]{Vector2.zero,Vector2.one,Vector2.one,Vector2.zero});
                sides.AddRange(new[]{v,v+1,v+2,v,v+2,v+3});
            }
            var mesh=host.Own(new Mesh{name="Die-cut cake piece",subMeshCount=2});
            mesh.SetVertices(vertices);mesh.SetUVs(0,uv);mesh.SetTriangles(top,0);mesh.SetTriangles(sides,1);
            mesh.RecalculateNormals();mesh.RecalculateBounds();return mesh;
        }

        void PresentPieces(){
            for(int id=0;id<Count;id++){
                int slot=slotForPiece[id];bool moving=held==id && (phase==Phase.Move||phase==Phase.Locked);
                bool fitted=placed[id];var point=loose[slot];float height=.041f, scale=.76f, angle=looseAngle[slot];
                if(moving){
                    point=PaperToWorld(cursor);
                    float lift=S(Mathf.Clamp01((age-pickedAt)/.28f));height=Mathf.Lerp(.041f,.38f,lift);
                    scale=Mathf.Lerp(.76f,.978f,lift);angle=Mathf.Lerp(angle,0,lift);
                }
                if(fitted){
                    point=PaperToWorld(Home(id));float t=id==snapped?S(Mathf.Clamp01((age-snappedAt)/.24f)):1;
                    height=Mathf.Lerp(.38f,.198f,t);scale=.988f;angle=0;
                }
                tile[id].localPosition=new(point.x,height,point.y);tile[id].localRotation=Quaternion.Euler(0,angle,0);
                tile[id].localScale=new Vector3(scale,1,scale);
                shadow[id].gameObject.SetActive(!fitted && !moving);
                shadow[id].localPosition=new(point.x+.024f,.024f,point.y-.037f);
                shadow[id].localRotation=tile[id].localRotation;shadow[id].localScale=new Vector3(scale,.055f,scale);
                bool focus=id==held || (held<0 && tray.Count>0 && tray[selected]==id && !Completed);
                focusLine[id].enabled=focus;
                focusLine[id].sharedMaterial=phase==Phase.Locked?fitInk:goldInk;
                targetLine[id].enabled=!fitted;targetLine[id].sharedMaterial=moving?goldInk:quietInk;
                targetLine[id].widthMultiplier=moving?.033f:.012f;
            }
        }
    }
}
}
