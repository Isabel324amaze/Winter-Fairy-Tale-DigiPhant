using UnityEngine;

namespace DigiPhant
{
    public sealed class LakeRailEncounter : MonoBehaviour
    {
        DigiPhantLocomotion train;
        Transform fish, tail;
        Vector3 source, shore;
        Quaternion heading;
        float crossing, lastDistance, elapsed, launchDistance, landingDistance, speed;
        const float Flight = 1.65f;
        const float FishScale = .60f;
        Material fishMaterial;
        Transform splash;
        readonly Transform[] drops = new Transform[13];
        readonly Vector3[] dropVelocities = new Vector3[13];
        bool played;
        readonly System.Collections.Generic.Dictionary<Color, Material> paints = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            foreach (var rider in FindObjectsByType<DigiPhantLocomotion>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rider.railTrack && rider.railTrack.sections.Exists(s => s.label == "Station_ForestPickup")
                    && rider.gameObject.scene.name == "WinterFairyTale_RoyalRider_Modeling"
                    && !rider.GetComponent<LakeRailEncounter>())
                    rider.gameObject.AddComponent<LakeRailEncounter>();
        }

        Transform scenery;
        Transform Shape(Transform parent, string label, PrimitiveType type, Vector3 at, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(type);
            obj.name = label;
            Destroy(obj.GetComponent<Collider>());
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = at;
            obj.transform.localScale = scale;
            if (!paints.TryGetValue(color, out var paint))
            {
                paint = new Material(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard"));
                paint.color = color;
                paints.Add(color, paint);
            }
            obj.GetComponent<Renderer>().sharedMaterial = paint;
            return obj.transform;
        }

        Transform Group(string label, Transform parent)
        {
            var root = new GameObject(label).transform;
            root.SetParent(parent, false);
            return root;
        }

        void BuildGoldfish()
        {
            fish=Group("Apricot fantail goldfish",scenery);
            var model=Instantiate(Resources.Load<GameObject>("Fantail/ApricotFantail"),fish,false);
            var tailMesh=model.transform.Find("FishTail");
            Vector3 noseDirection=Vector3.ProjectOnPlane(model.transform.position-tailMesh.position,Vector3.up);
            model.transform.rotation=Quaternion.FromToRotation(noseDirection.normalized,Vector3.forward);
            tail=Group("Tail pivot",fish);
            tail.position=tailMesh.position;
            tailMesh.SetParent(tail,true);
            fishMaterial=new Material(UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline
                ? Shader.Find("Universal Render Pipeline/Lit") : Shader.Find("Standard"));
            fishMaterial.mainTexture=Resources.Load<Texture2D>("Fantail/Pigment");
            foreach(var part in fish.GetComponentsInChildren<MeshRenderer>())
                part.sharedMaterial=fishMaterial;
            fish.localScale=Vector3.one*FishScale;
        }

        void BuildSplash()
        {
            splash=Group("Ice opening splash",scenery);
            splash.position=source;
            for(int i=0;i<drops.Length;i++)
            {
                float angle=i*2.39996f;
                var outward=new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
                float lift=3.8f+2.1f*Mathf.Repeat(i*.618f,1f);
                dropVelocities[i]=outward*(1.5f+.8f*Mathf.Repeat(i*.41f,1f))+Vector3.up*lift;
                var tint=i%3==0 ? new Color(.86f,.96f,1f) : new Color(.48f,.80f,.92f);
                drops[i]=Shape(splash,"Droplet",PrimitiveType.Sphere,Vector3.zero,Vector3.one,tint);
                drops[i].GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            splash.gameObject.SetActive(false);
        }

        void UpdateSplash(float age)
        {
            if(!splash.gameObject.activeSelf) return;
            if(age>1.30f){splash.gameObject.SetActive(false);return;}
            for(int i=0;i<drops.Length;i++)
            {
                float t=age-.035f*(i%3);
                Vector3 v=dropVelocities[i];
                Vector3 offset=v*t+Vector3.down*(4.905f*t*t);
                float size=(.12f+.032f*(i%3))*Mathf.Clamp01(t*28)*Mathf.Clamp01(offset.y*7);
                var drop=drops[i];
                drop.localPosition=Vector3.ProjectOnPlane(v,Vector3.up).normalized*.17f+offset;
                drop.localRotation=Quaternion.FromToRotation(Vector3.up,v+Vector3.down*(9.81f*t));
                drop.localScale=new Vector3(size,size*(1.2f+.15f*Mathf.Abs(v.y-9.81f*t)),size);
            }
        }

        void PlantShoreApproach(float exit)
        {
            var ground=GameObject.Find("Ground_SnowTerrain").GetComponent<MeshCollider>();
            var woods=GameObject.Find("SnowRidge_Trees");
            var pines=new System.Collections.Generic.List<LODGroup>();
            foreach(var lod in woods.GetComponentsInChildren<LODGroup>())
                if(lod.name.IndexOf("fir",System.StringComparison.OrdinalIgnoreCase)>=0 && lod.size>1)
                    pines.Add(lod);
            if(pines.Count==0) return;
            var grove=Group("Snow firs along lake approach", scenery);
            // Reserve the walking trail when planting the railway scenery, before anyone enters the forest.
            var trail = new System.Collections.Generic.List<Vector2>();
            foreach (var layout in FindObjectsByType<ShowcaseStageLayout>(FindObjectsSortMode.None))
            {
                if (layout.stationNumber != 2 || !layout.playOrigin || layout.mazeRows == null) continue;
                var rows = layout.mazeRows;
                for (int z = 0; z < rows.Length; z++)
                for (int x = 0; x < rows[z].Length; x++)
                {
                    if ("#LCR".IndexOf(rows[z][x]) >= 0) continue;
                    var local = new Vector3(x - (rows[z].Length-1)*.5f, 0, z - (rows.Length-1)*.5f);
                    var world = layout.playOrigin.TransformPoint(local * layout.mazeCellSize);
                    trail.Add(new Vector2(world.x, world.z));
                }
            }
            var random=new System.Random(42871);
            float Range(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
            var planted=new System.Collections.Generic.List<Vector3>();
            foreach(var side in new[]{-1,1})
                for(int row=0;row<2;row++)
                    for(float along=Range(1,5)+row*3;along<106;)
                    {
                        float thinning=Mathf.SmoothStep(0,1,along/106f);
                        float at=exit+along;
                        along+=Range(3.8f,5.5f)+thinning*(row==0?10:18);
                        train.railTrack.Evaluate(at,out var centre,out var frame);
                        var right=Vector3.ProjectOnPlane(frame*Vector3.right,Vector3.up).normalized;
                        var point=centre+side*right*(Range(6.5f,8.5f)+row*6+thinning*4);
                        if(!ground.Raycast(new Ray(point+Vector3.up*120,Vector3.down),out var hit,240) || hit.point.y<.7f) continue;
                        point=hit.point-Vector3.up*.12f;
                        if(planted.Exists(v=>(v-point).sqrMagnitude<12)) continue;
                        var sourceTree=pines[random.Next(pines.Count)];
                        var mesh=sourceTree.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
                        float height=Mathf.Lerp(Range(16,22),Range(6,10),thinning);
                        float width=height/mesh.size.y*Range(.70f,.87f);
                        float clear=width*Mathf.Max(mesh.extents.x,mesh.extents.z)+2.8f;
                        bool safe=true;
                        foreach(var sample in train.railTrack.points)
                            if(new Vector2(sample.x-point.x,sample.z-point.z).sqrMagnitude<clear*clear){safe=false;break;}
                        if (!safe || trail.Exists(p => (p - new Vector2(point.x, point.z)).sqrMagnitude < clear * clear)) continue;
                        var tree=Instantiate(sourceTree.gameObject,point,Quaternion.Euler(0,Range(0,360),0),grove);
                        tree.transform.localScale=new Vector3(width,height/mesh.size.y,width);
                        planted.Add(point);
                    }
            Debug.Log("Lake approach snow firs planted: "+planted.Count);
        }

        void Start()
        {
            train = GetComponent<DigiPhantLocomotion>();
            var forest = train.railTrack.sections.Find(s => s.label == "Station_ForestPickup");
            crossing = forest.end + 110;
            scenery = Group("Frostlake railway scenery", null);
            train.railTrack.Evaluate(crossing, out var point, out var rotation);
            PlantShoreApproach(forest.end);
            heading = Quaternion.LookRotation(Vector3.ProjectOnPlane(rotation * Vector3.forward, Vector3.up).normalized);
            var right = heading * Vector3.right;
            source = point - right * 5.6f;
            shore = point + right * 5.9f;
            source.y = shore.y = 0.08f;
            var lake = GameObject.Find("Lake_Water").GetComponent<Renderer>();
            var properties = new MaterialPropertyBlock();
            lake.GetPropertyBlock(properties);
            properties.SetVector("_FishOpening",new Vector4(source.x,source.z,1.7f,1.25f));
            lake.SetPropertyBlock(properties);
            BuildGoldfish();
            BuildSplash();
            fish.gameObject.SetActive(false);
            // North bank, beyond the last lake bend towards the mine.
            train.railTrack.Evaluate(forest.end+204,out point,out rotation);
            var station=Group("Frostlake crossing halt",scenery);
            // Register the two platform edges to the existing running rails.
            // The rail chord also carries the grade of this stretch of shoreline.
            train.railTrack.Evaluate(forest.end+199,out var approach,out _);
            train.railTrack.Evaluate(forest.end+209,out var departure,out _);
            station.rotation=Quaternion.LookRotation(departure-approach,Vector3.up);
            station.position=(approach+departure)*.5f;
            var original=GameObject.Find("Coaster_Station_ForestPickup");
            if(original)
            {
                var mesh=original.GetComponent<MeshFilter>().sharedMesh;
                var model=Group("Forest-line platform",station);
                train.railTrack.Evaluate(forest.start,out var from,out _);
                train.railTrack.Evaluate(forest.end,out var to,out _);
                model.localRotation=Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(to-from,Vector3.up)));
                var bounds=mesh.bounds;
                model.localPosition=-(model.localRotation*new Vector3(bounds.center.x,(from.y+to.y)*.5f,bounds.center.z));
                model.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
                model.gameObject.AddComponent<MeshRenderer>().sharedMaterials=original.GetComponent<MeshRenderer>().sharedMaterials;
            }
            var wood=new Color(.34f,.18f,.17f);
            Shape(station,"Signposts",PrimitiveType.Cube,new Vector3(-4,1.35f,-6.1f),new Vector3(.23f,2.8f,.23f),wood);
            Shape(station,"Arrival board",PrimitiveType.Cube,new Vector3(-4,2.5f,-6.1f),new Vector3(4.4f,1.25f,.2f),wood);
            var board=Group("Lake railway board",station).gameObject.AddComponent<TextMesh>();
            board.transform.localPosition=new Vector3(-4,2.5f,-6.22f);
            board.anchor=TextAnchor.MiddleCenter; board.alignment=TextAlignment.Center;
            board.fontSize=64; board.characterSize=.043f; board.color=new Color(.99f,.88f,.64f);
            board.text="FROSTLAKE LINE\nFOREST  -  AMETHYST MINE";
            lastDistance=train.RailDistance;
        }

        void LateUpdate()
        {
            float distance=train.RailDistance;
            if(distance < crossing-13 && played)
            {
                played=false;
                splash.gameObject.SetActive(false);
                fish.gameObject.SetActive(false);
            }
            float dt = Time.deltaTime;
            float step = distance-lastDistance;
            if(dt>0 && step>=0 && step<3)
                speed=Mathf.Lerp(speed,step/dt,1-Mathf.Exp(-12*dt));
            // Start while the hole is ahead. Follow the bend so the fish crosses the
            // moving front row halfway through flight and lands ahead of the train.
            float trigger=crossing-Mathf.Clamp(speed*.34f,2,6);
            if(!played && distance>=trigger && lastDistance<distance && distance<=crossing+1)
            {
                played=true; elapsed=0; fish.gameObject.SetActive(true);
                splash.gameObject.SetActive(true);
                launchDistance=crossing;
                landingDistance=distance+Mathf.Clamp(speed,3,20)*Flight+8;
                train.railTrack.Evaluate(landingDistance,out var ice,out var landingFrame);
                var side=Vector3.ProjectOnPlane(landingFrame*Vector3.right,Vector3.up).normalized;
                shore=ice+side*4.4f;
                
                shore.y=.025f;
            }
            lastDistance=distance;
            if(!played) return;
            elapsed+=dt;
            UpdateSplash(elapsed);
            float t=Mathf.Clamp01(elapsed/Flight);
            float flop=Mathf.Max(0,elapsed-Flight);
            float bounce=Mathf.Abs(Mathf.Sin(flop*8))*Mathf.Exp(-flop*.55f);
            Vector3 previous=fish.position;
            train.railTrack.Evaluate(Mathf.Lerp(launchDistance,landingDistance,t),out var rail,out var frame);
            var right=Vector3.ProjectOnPlane(frame*Vector3.right,Vector3.up).normalized;
            Vector3 flightPoint=rail+right*Mathf.Lerp(-5.6f,4.4f,t);
            flightPoint.y=Mathf.Lerp(source.y,shore.y,t)+FishScale*(.425f+bounce*.6875f)+22*t*(1-t);
            fish.position=flightPoint;
            Vector3 velocity=t<1 && elapsed>dt && (flightPoint-previous).sqrMagnitude>.000001f
                ? flightPoint-previous : heading*new Vector3(1,-1,1);
            fish.rotation=Quaternion.Slerp(Quaternion.LookRotation(velocity),heading*Quaternion.Euler(0,90,78-50*bounce),Mathf.Clamp01(flop*5));
            tail.localRotation=Quaternion.Euler(0,Mathf.Sin(elapsed*17)*28*Mathf.Exp(-flop*.45f),0);
        }

        void OnDestroy()
        {
            if(scenery) Destroy(scenery.gameObject);
            if(fishMaterial) Destroy(fishMaterial);
            foreach(var paint in paints.Values) Destroy(paint);
        }
    }
}
