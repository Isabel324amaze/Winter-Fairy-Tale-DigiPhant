using UnityEngine;
using System.Collections.Generic;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcasePuzzle
    {
        void SculptBirthdayCake(Transform holder,float height)
        {
            var root=new GameObject("Strawberry birthday gateau").transform;root.SetParent(holder,false);
            root.localScale=Vector3.one*(height/2.02f);
            var cream=Material(new Color(1f,.84f,.66f));
            var pink=Material(new Color(.87f,.34f,.40f));
            var sponge=Material(new Color(.88f,.59f,.31f));
            var jam=Material(new Color(.64f,.07f,.12f));
            var leaf=Material(new Color(.24f,.47f,.20f));
            var gold=Material(new Color(.98f,.68f,.26f));
            var navy=Material(new Color(.19f,.17f,.37f));
            var flame=Material(new Color(1f,.58f,.13f),true);
            void Oval(string n,Vector3 p,Vector3 s,Material m)
                =>Shape(n,PrimitiveType.Sphere,root,p,s,m);
            void Cylinder(string n,Vector3 p,float rad,float h,Material m) =>
                Shape(n,PrimitiveType.Cylinder,root,p,new Vector3(rad*2,h*.5f,rad*2),m);
            Cylinder("Blush porcelain plate",new(.08f,.05f,0),1.47f,.10f,pink);
            Cylinder("Gilt serving rim",new(.08f,.077f,0),1.48f,.023f,gold);
            // Separate the front-right slice, exposing vanilla sponge and red fruit layers on both cut faces.
            void Sector(float a,float b,Vector3 offset,float radius,float y,float h,Material fill,Material outside)
            {
                int n=Mathf.CeilToInt((b-a)/6);var vs=new List<Vector3>();var caps=new List<int>();var rim=new List<int>();
                void Tri(Vector3 u,Vector3 v,Vector3 z,List<int> target)
                {
                    int k=vs.Count;vs.Add(u);vs.Add(v);vs.Add(z);target.AddRange(new[]{k,k+1,k+2});
                }
                var bottom=offset+Vector3.up*y;var top=bottom+Vector3.up*h;
                for(int i=0;i<n;i++)
                {
                    Vector3 Ray(float f){float v=Mathf.Lerp(a,b,f)*Mathf.Deg2Rad;return new Vector3(Mathf.Sin(v),0,Mathf.Cos(v))*radius;}
                    var p=Ray(i/(float)n);var q=Ray((i+1f)/n);
                    Tri(top,top+p,top+q,caps);Tri(bottom,bottom+q,bottom+p,caps);
                    Tri(bottom+p,bottom+q,top+p,rim);Tri(bottom+q,top+q,top+p,rim);
                    if(i==0){Tri(bottom, bottom+p,top,caps);Tri(bottom+p,top+p,top,caps);}
                    if(i==n-1){Tri(bottom,top,bottom+q,caps);Tri(bottom+q,top,top+q,caps);}
                }
                var mesh=host.Own(new Mesh{name="Cut cake layer",subMeshCount=2});
                mesh.SetVertices(vs);mesh.SetTriangles(caps,0);mesh.SetTriangles(rim,1);mesh.RecalculateNormals();
                var obj=new GameObject("Cut sponge and frosting"){layer=30};obj.transform.SetParent(root,false);
                obj.AddComponent<MeshFilter>().sharedMesh=mesh;obj.AddComponent<MeshRenderer>().sharedMaterials=new[]{fill,outside};
            }
            for(int piece=0;piece<2;piece++)
            {
                bool slice=piece==1;float a=slice?103:159,b=slice?159:463;
                Vector3 o=slice?new(.28f,0,-.40f):Vector3.zero;
                float y=.098f;
                var levels=new[]{.20f,.045f,.12f,.14f,.045f,.21f,.077f};
                Material[] fillings={sponge,jam,cream,cream,jam,sponge,pink};
                for(int j=0;j<levels.Length;j++){Sector(a,b,o,1.09f,y,levels[j],fillings[j],pink);y+=levels[j];}
            }
            for(int i=0;i<19;i++)
            {
                float a=i*Mathf.PI*2/19;var side=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                bool slice=i*360f/19>=103 && i*360f/19<=159;
                var p=side*.96f+(slice?new Vector3(.28f,0,-.40f):Vector3.zero);
                Oval("Piped cream rosette",p+Vector3.up*.978f,new(.24f,.18f,.24f),cream);
                Oval("Buttercream peak",p+new Vector3(.021f,1.056f,.012f),new(.115f,.105f,.113f),cream);
                Oval("Sugar pearl",side*1.072f+(slice?new Vector3(.28f,0,-.40f):Vector3.zero)+Vector3.up*.77f,Vector3.one*.067f,gold);
            }
            var rosy=Material(new Color(.96f,.46f,.52f));var blush=Material(new Color(1f,.59f,.60f));
            for(int tier=0;tier<2;tier++){
                float radius=tier==0?.77f:.545f, bottom=tier==0?.935f:1.49f, heightOfTier=tier==0?.57f:.46f;
                Cylinder("Strawberry buttercream tier",Vector3.up*(bottom+heightOfTier*.5f),radius,heightOfTier,tier==0?rosy:blush);
                int count=tier==0?17:14;
                for(int j=0;j<count;j++){
                    float a=j*2*Mathf.PI/count;var side=new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
                    var p=side*(radius-.037f)+Vector3.up*(bottom+heightOfTier);
                    Oval("Piped ivory shell",p,new(.194f,.14f,.174f),cream);
                    Oval("Berry rosette",p+Vector3.up*.054f-side*.033f,new(.116f,.084f,.113f),pink);
                    Oval("Gold pearl",p+side*.048f-Vector3.up*.101f,new(.052f,.052f,.052f),gold);
                }
            }
            for(int i=0;i<3;i++)
            {
                Vector3 p=new(-.34f+i*.15f,2.076f,.02f+(i%2)*.16f);
                Oval("Strawberry",p,new(.32f,.35f,.305f),jam);
                for(int j=0;j<4;j++){float a=j*Mathf.PI*.5f;Oval("Strawberry leaf",p+new Vector3(.055f*Mathf.Cos(a),.154f,.055f*Mathf.Sin(a)),new(.13f,.025f,.09f),leaf);}
                for(int j=0;j<4;j++)Oval("Strawberry seed",p+new Vector3((j%2-.5f)*.095f,(j/2-.5f)*.11f,-.141f),new(.016f,.026f,.012f),gold);
            }
            for(int i=0;i<3;i++)
            {
                float h=i==1?.46f:i==0?.37f:.32f;
                Vector3 foot=new(.035f+i*.15f,1.97f,.15f-i*.09f);
                Cylinder("Striped party candle",foot+Vector3.up*h*.5f,.051f,h,cream);
                for(int j=1;j<5;j++)Cylinder("Berry stripe",foot+Vector3.up*h*j/5,.052f,.027f,pink);
                Oval("Flame",foot+Vector3.up*(h+.067f),new(.084f,.155f,.08f),flame);
            }
            void Pipe(string name,System.Func<float,Vector3> path,System.Func<float,float> radius,Material mat,int segments,int cross=7)
            {
                var vertices=new List<Vector3>();var faces=new List<int>();
                for(int j=0;j<=segments;j++){
                    float t=j/(float)segments;var p=path(t);
                    var tangent=(path(Mathf.Min(1,t+.001f))-path(Mathf.Max(0,t-.001f))).normalized;
                    var u=Vector3.Cross(tangent,Mathf.Abs(tangent.y)>.95f?Vector3.right:Vector3.up).normalized;
                    var v=Vector3.Cross(tangent,u).normalized;
                    for(int k=0;k<cross;k++){
                        float a=k*2*Mathf.PI/cross;
                        vertices.Add(p+radius(t)*(u*Mathf.Cos(a)+v*Mathf.Sin(a)));
                        if(j==segments)continue;
                        int h=j*cross+k,next=j*cross+(k+1)%cross;
                        faces.AddRange(new[]{h,next,h+cross,next,next+cross,h+cross});
                    }
                }
                var mesh=host.Own(new Mesh{name=name});mesh.SetVertices(vertices);mesh.SetTriangles(faces,0);mesh.RecalculateNormals();
                MeshObject(name,root,mesh,mat);
            }
            void Swag(float r,float y,int count,bool cut){
                for(int j=0;j<count;j++){
                    float mid=(j+.5f)*360/count;Vector3 offset=cut && mid>=103 && mid<159?new Vector3(.28f,0,-.40f):Vector3.zero;
                    Vector3 Curve(float t,float dip,float rise,float distance){
                        float theta=(j+t)*Mathf.PI*2/count;
                        return offset+new Vector3(Mathf.Sin(theta)*distance,y+rise-dip*Mathf.Sin(t*Mathf.PI),Mathf.Cos(theta)*distance);
                    }
                    Pipe("Ivory shell swag",t=>Curve(t,.088f,0,r),t=>.019f+.020f*Mathf.Sin(t*Mathf.PI),cream,12);
                    Pipe("Fine gold swag",t=>Curve(t,.14f,-.019f,r+.004f),t=>.0085f,gold,12,5);
                }
            }
            Swag(1.093f,.83f,14,true);Swag(1.093f,.33f,14,true);
            Swag(.772f,1.38f,13,false);Swag(.548f,1.84f,11,false);
            var plaque=new Vector3(-.15f,.53f,-1.083f);
            Oval("Gold chocolate border",plaque,new(.58f,.36f,.07f),gold);
            Oval("Blue chocolate plaque",plaque+Vector3.back*.025f,new(.53f,.318f,.07f),navy);
            Oval("Golden elephant head",plaque+new Vector3(0,.013f,-.062f),new(.148f,.135f,.033f),gold);
            foreach(int side in new[]{-1,1})
                Oval("Golden ear",plaque+new Vector3(side*.092f,.025f,-.058f),new(.10f,.101f,.028f),gold);
            foreach(int side in new[]{-1,1})Oval("Chocolate eye",plaque+new Vector3(side*.028f,.023f,-.086f),Vector3.one*.014f,navy);
            Oval("Golden trunk",plaque+new Vector3(.02f,-.059f,-.065f),new(.046f,.101f,.032f),gold);
        }
    }
}
}
