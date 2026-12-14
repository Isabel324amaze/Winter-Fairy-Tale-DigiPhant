using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMaze
    {
        void PlantStumps(Material bark, Material grain, Material snow)
        {
            for (int z=2; z<rows.Length-1; z+=3)
                for (int x=1; x<rows[0].Length-1; x+=3)
                {
                    int seed=x*15+z*117;
                    Vector3 p=Surface(Cell(new Vector2Int(x,z))+new Vector3(1.12f,0,.74f));
                    float distance=TrailDistance(XZ(p));
                    if (InCrossing(p) || distance<1.62f || distance>3.45f || !CanWalk(p)) continue;
                    float h=.32f+.38f*SceneKit.Hash(seed);
                    float w=.41f+.18f*SceneKit.Hash(seed+31);
                    var stump=Shape("Weathered stump",PrimitiveType.Cylinder,stage,p+Vector3.up*(h*.5f),
                        new Vector3(w,h*.5f,w*.91f),bark);
                    var contact=stump.gameObject.AddComponent<CapsuleCollider>();
                    contact.radius=.56f;
                    contact.height=2f;
                    Shape("Cut rings",PrimitiveType.Cylinder,stage,p+Vector3.up*(h+.007f),
                        new Vector3(w*.93f,.009f,w*.84f),grain);
                    Shape("Snow on stump",PrimitiveType.Sphere,stage,p+new Vector3(w*.11f,h+.02f,-w*.07f),
                        new Vector3(w*.76f,.084f,w*.66f),snow);
                    for (int k=0;k<3;k++)
                    {
                        float a=seed*Mathf.Deg2Rad+2.094f*k;
                        Shape("Flared root",PrimitiveType.Sphere,stage,p+new Vector3(Mathf.Cos(a)*w*.31f,.05f,Mathf.Sin(a)*w*.31f),
                            new Vector3(w*.73f,.19f,w*.50f),bark);
                    }
                }
        }

        void BuildForestHalt(Vector3 gate, Material wood, Material snow, Material glow)
        {
            var station=new GameObject("Mistwood forest station").transform;
            station.SetParent(stage,false);
            station.localPosition=Surface(gate+Vector3.forward*3.35f);
            station.gameObject.layer=30;
            var paint=Material(new Color(.13f,.27f,.26f));
            var trim=Material(new Color(.47f,.34f,.21f));
            var roof=Material(new Color(.21f,.13f,.18f));
            var iron=Material(new Color(.17f,.20f,.24f));
            Transform Board(string name,Vector3 p,Vector3 size,Material m) =>
                Shape(name,PrimitiveType.Cube,station,p,size,m);
            Board("Stone platform",new Vector3(0,.12f,.95f),new Vector3(7.7f,.28f,3.7f),wood);
            Board("Snow on the platform",new Vector3(0,.277f,.95f),new Vector3(7.73f,.045f,3.72f),snow);
            Board("Waiting room",new Vector3(.48f,1.28f,1.67f),new Vector3(4.15f,2.0f,1.66f),paint);
            for (int i=-1;i<=1;i++)
            {
                float x=.48f+i*1.24f;
                Board("Timber window frame",new Vector3(x,1.43f,.827f),new Vector3(.87f,.89f,.09f),trim);
                Board("Lit window",new Vector3(x,1.43f,.768f),new Vector3(.75f,.77f,.02f),glow);
                Board("Window mullion",new Vector3(x,1.43f,.745f),new Vector3(.048f,.78f,.04f),wood);
                Board("Window transom",new Vector3(x,1.50f,.736f),new Vector3(.78f,.050f,.04f),wood);
            }
            for (int i=-1;i<=1;i++)
            {
                float x=i*2.78f;
                Board("Painted porch post",new Vector3(x,1.45f,-.52f),new Vector3(.14f,2.34f,.14f),paint);
                Board("Porch post base",new Vector3(x,.51f,-.52f),new Vector3(.24f,.42f,.24f),trim);
                if (i==0) continue;
                Board("Bracket",new Vector3(x-i*.27f,2.31f,-.52f),new Vector3(.10f,.79f,.13f),trim)
                    .localRotation=Quaternion.Euler(0,0,-i*43f);
            }
            Board("Station fascia",new Vector3(0,2.66f,-.51f),new Vector3(6.43f,.22f,.23f),trim);
            for (int side=-1;side<=1;side+=2)
            {
                var angle=Quaternion.Euler(side*23f,0,0);
                var centre=new Vector3(0,2.96f,.91f+side*.98f);
                Board("Shelter roof",centre,new Vector3(6.86f,.15f,2.19f),roof).localRotation=angle;
                Board("Fresh snow on the eaves",centre+Vector3.up*.089f,new Vector3(6.90f,.08f,2.2f),snow).localRotation=angle;
            }
            Board("Station nameboard",new Vector3(0,2.41f,-.72f),new Vector3(2.65f,.43f,.12f),trim);
            var enamel=Material(Color.white);
            enamel.mainTexture=Resources.Load<Texture2D>("BossBattle/MistwoodEnamel");
            Shape("Enamel station plate",PrimitiveType.Quad,station,new Vector3(0,2.41f,-.8f),
                new Vector3(2.56f,.38f,1),enamel);
            for (int i=-1;i<=1;i+=2)
                Board("Snow guard",new Vector3(i*2.4f,2.66f,-1.07f),new Vector3(1.65f,.065f,.12f),trim);
            Board("Bench seat",new Vector3(-1.64f,.69f,.17f),new Vector3(1.71f,.11f,.39f),trim);
            Board("Bench back",new Vector3(-1.64f,.95f,.39f),new Vector3(1.71f,.25f,.10f),trim);
            for (int side=-1;side<=1;side+=2)
            {
                Board("Bench feet",new Vector3(-1.64f+.62f*side,.49f,.17f),new Vector3(.10f,.38f,.31f),iron);
                Board("Track rail",new Vector3(0,.18f,3.68f+side*.46f),new Vector3(13f,.115f,.09f),iron);
            }
            for(int k=-9;k<=9;k++)
                Board("Snowy sleeper",new Vector3(k*.65f,.09f,3.68f),new Vector3(.21f,.10f,1.34f),wood);
        }
    }
}
}
