using System;
using System.Linq;
using UnityEngine;
using WinterFairyTale;

// Preview performance. The caller owns the clock, camera and cut at the platform edge.
public sealed class StationBossApproach
{
    readonly BossActor actor;
    readonly Transform enemy, friend, frontPart, flames;
    readonly MeshCollider platform;
    readonly Vector3 origin, forward, side, enemyScale, wideAnchor;
    readonly Quaternion enemyTurn, frontRest;
    readonly Vector3 flameRest;
    readonly float walkDistance, walkingTime, enemyHeight;
    readonly int steps;
    readonly bool candle, ghost;
    readonly GameObject drops;
    readonly (Transform part,Vector3 position,Quaternion rotation,Vector3 scale,bool shown)[] enemyRest;
    readonly Transform[] friendlyParts;
    readonly Vector3[] restPositions, restScales;
    readonly Quaternion[] restRotations;
    readonly Transform giantArmL, giantArmR;
    readonly Quaternion giantArmLRest,giantArmRRest;
    readonly Transform[] beads = new Transform[15];
    readonly Bounds initialBounds;

    const float WalkStart = 5.80f;
    readonly GhostDefeat spirit;
    readonly Transform[] sparks;
    readonly Transform wickHandL, wickHandR, giantHead;
    readonly CompanionStride walker;
    public Vector3 GuestPosition => walker.Anchor.gameObject.activeSelf?walker.Anchor.position:friend.position;
    public float Approach(float t)=>Mathf.Clamp01((t-WalkStart)/walkingTime);
    public bool ShowWelcome(float t)=>Approach(t)>.39f && Approach(t)<.64f;
    public float Duration => WalkStart + walkingTime + 1.15f;
    public Vector3 EndPoint => Route(walkDistance);
    float size => candle ? 1.38f : ghost ? 1.40f : 1.52f;

    public StationBossApproach(BossActor boss, MeshCollider deck, Vector3 coachPosition, Material water)
    {
        actor=boss; platform=deck; enemy=boss.bossForm; friend=boss.cuteForm;
        candle=boss.bossId=="candle"; ghost=boss.bossId=="ghost";
        origin=boss.transform.position; forward=Vector3.ProjectOnPlane(boss.transform.forward, Vector3.up).normalized;
        var nominal=forward;
        // Pick a continuous walking lane wide enough for both feet through the stage steps.
        float best=float.PositiveInfinity;
        for(int degrees=-32; degrees<=32; degrees+=2){
            var dir=Quaternion.AngleAxis(degrees,Vector3.up)*nominal;
            var cross=Vector3.Cross(Vector3.up,dir);
            bool supported=true;
            for(float d=0;d<=9.1f && supported;d+=.07f)
                foreach(float lateral in new[]{-.27f,0,.27f})
                    if(!Support(origin+dir*d+cross*lateral,out _)){supported=false;break;}
            if(!supported)continue;
            var delta=origin+dir*8.8f-coachPosition;delta.y=0;
            float cost=delta.sqrMagnitude+.015f*degrees*degrees;
            if(cost<best){best=cost;forward=dir;}
        }
        if(float.IsPositiveInfinity(best))throw new InvalidOperationException("No continuous walking lane for "+boss.bossId);
        side=Vector3.Cross(Vector3.up,forward);
        enemyScale=enemy.localScale; enemyTurn=enemy.localRotation;

        if(ghost){
            if(actor.StageFire)actor.StageFire.gameObject.SetActive(false);
            spirit=boss.GhostPerformance;
        }

        sparks=enemy.Cast<Transform>().Where(x=>x.name.StartsWith("Spark")).ToArray();
        wickHandL=enemy.Find("HandL");wickHandR=enemy.Find("HandR");giantHead=enemy.Find("Rig/Upper/Head");
        if(ghost){
            initialBounds=enemy.Find("Float/Body/Torso").GetComponent<Renderer>().bounds;
            foreach(var r in enemy.Find("Float/Body").GetComponentsInChildren<MeshRenderer>())
                if(!r.name.StartsWith("Fire")&&!r.name.StartsWith("Wisp"))initialBounds.Encapsulate(r.bounds);
        }else initialBounds=BoundsOf(enemy);
        enemyHeight=initialBounds.size.y;
        // The station's circular stage links to the platform along its centreline.
        // Approach the waiting coach without crossing the inner platform edge.
        float radial=Mathf.Clamp(Vector3.Dot(coachPosition-origin,forward)-2.1f, 7.0f, 8.95f);

        walkDistance=radial;

        steps=Mathf.CeilToInt(walkDistance/(candle?.40f:ghost?.35f:.52f));

        walkingTime=walkDistance/(size*(candle?.46f:ghost?.38f:.53f));
        walker=new CompanionStride(candle?"candle":ghost?"ghost":"giant",size,null);
        var nodes=friend.GetComponentsInChildren<Transform>(true);
        friendlyParts=nodes;
        restPositions=nodes.Select(t=>t.localPosition).ToArray();
        restScales=nodes.Select(t=>t.localScale).ToArray();
        restRotations=nodes.Select(t=>t.localRotation).ToArray();
        Transform Part(string n)=>nodes.FirstOrDefault(t=>t.name==n);
        // New rigged friends use CompanionStride's floor anchor and may lack the original foot meshes.
        wideAnchor=Route(walkDistance);
        var leftFoot=Part("LegL");
        var rightFoot=Part("LegR");
        if(leftFoot && rightFoot
            && leftFoot.TryGetComponent<MeshFilter>(out var leftFilter)
            && rightFoot.TryGetComponent<MeshFilter>(out var rightFilter))
        {
            var leftMesh=leftFilter.sharedMesh;
            var rightMesh=rightFilter.sharedMesh;
            if(leftMesh && rightMesh && leftMesh.isReadable && rightMesh.isReadable
                && leftMesh.vertexCount>0 && rightMesh.vertexCount>0)
            {
                float ToeLength(Mesh mesh)
                {
                    var vertices=mesh.vertices;
                    float front=vertices.Max(vertex=>vertex.z);
                    var toes=vertices.Where(vertex=>vertex.z>front-.015f).ToArray();
                    return (toes.Aggregate(Vector3.zero,(sum,vertex)=>sum+vertex)/toes.Length).magnitude;
                }
                wideAnchor+=Vector3.up*size*((ToeLength(leftMesh)+ToeLength(rightMesh))*.5f-leftFoot.localPosition.y);
            }
        }
        frontPart=enemy.Find(candle?"Core":ghost?"Float":"Rig/Upper");
        flames=enemy.Find("Core/Flames");
        giantArmL=enemy.Find("Rig/Upper/ArmL");giantArmR=enemy.Find("Rig/Upper/ArmR");
        giantArmLRest=giantArmL?giantArmL.localRotation:Quaternion.identity;
        giantArmRRest=giantArmR?giantArmR.localRotation:Quaternion.identity;
        enemyRest=enemy.GetComponentsInChildren<Transform>(true).Select(p=>(p,p.localPosition,p.localRotation,p.localScale,p.gameObject.activeSelf)).ToArray();
        frontRest=frontPart?frontPart.localRotation:Quaternion.identity; flameRest=flames?flames.localScale:Vector3.one;
        drops=new GameObject("Water spray");
        for(int i=0;i<beads.Length;i++){
            var g=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            UnityEngine.Object.Destroy(g.GetComponent<Collider>());
            g.GetComponent<Renderer>().sharedMaterial=water;g.transform.SetParent(drops.transform,false);
            beads[i]=g.transform;
        }
    }

    static Bounds BoundsOf(Transform model){
        var renderers=model.GetComponentsInChildren<MeshRenderer>(false);
        Bounds b=renderers[0].bounds;foreach(var r in renderers)b.Encapsulate(r.bounds);return b;
    }
    bool Support(Vector3 point,out RaycastHit hit){
        var ray=new Ray(new Vector3(point.x,origin.y+2.8f,point.z),Vector3.down);
        bool floorHit=platform.Raycast(ray,out hit,9) && hit.normal.y>.75f;
        return floorHit;
    }
    public float Ground(Vector3 point){
        if(Support(point,out var hit))return hit.point.y;
        throw new InvalidOperationException("Missing platform contact at "+point+" for "+actor.bossId);
    }
    Vector3 Route(float d){
        var p=origin+forward*d;
        p.y=Ground(p);return p;
    }
    static float Smooth(float u)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(u));
    // Accelerate only during the first and last steps; keep the middle stride even.
    static float Travel(float t){
        const float e=.085f;t=Mathf.Clamp01(t);
        if(t<e)return .5f*t*t/e/(1-e);
        if(t>1-e)return 1-Travel(1-t);
        return (t-e*.5f)/(1-e);
    }
    public void Sample(float t,Camera cam)
    {
        foreach(var p in enemyRest)
            p.part.SetLocalPositionAndRotation(p.position,p.rotation);
        if(frontPart)frontPart.localRotation=frontRest;
        if(flames)flames.localScale=flameRest;
        float shrink=Smooth((t-3.39f)/1.22f);
        enemy.gameObject.SetActive(t<4.65f);
        friend.gameObject.SetActive(false);
        actor.ApplyMotions(t,1);
        float hit=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.64f)/.85f));
        float bow=Smooth((t-.86f)/.60f);
        enemy.localScale=Vector3.Scale(enemyScale,new Vector3(1+.07f*hit,1-.12f*hit,1+.05f*hit))*Mathf.Lerp(1,1.22f/enemyHeight,shrink);
        enemy.localRotation=enemyTurn*Quaternion.Euler((ghost?-12f:candle?-7f:6f)*hit,ghost?19*bow:0,candle?5*hit:0);
        if(giantArmL)giantArmL.localRotation=giantArmLRest*Quaternion.Euler(12*bow,0,-19*bow);
        if(giantArmR)giantArmR.localRotation=giantArmRRest*Quaternion.Euler(12*bow,0,19*bow);
        if(frontPart)frontPart.localRotation*=Quaternion.Euler((candle?14:ghost?9:24)*bow,0,ghost?9*hit:0);
        if(flames)flames.localScale*=Mathf.Max(.02f,1-Smooth((t-.78f)/.85f));
        float recoil=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.58f)/.94f));
        float surrender=Smooth((t-1.42f)/1.27f);
        if(candle){
            float tremble=Mathf.Sin((t-.68f)*11f)*Mathf.Exp(-Mathf.Max(0,t-.68f)*1.9f)*recoil;
            frontPart.localRotation*=Quaternion.Euler(-20*recoil+12*surrender,12*tremble,-13*tremble);
            wickHandL.localRotation*=Quaternion.Euler(-33*recoil,0,-15*tremble);
            wickHandR.localRotation*=Quaternion.Euler(-42*recoil,0,17*tremble);
            foreach(var spark in sparks)spark.gameObject.SetActive(t<1.26f);
        }else if(ghost){
            spirit.Pose(t);
        }else{
            float brace=Mathf.Sin(Mathf.PI*Mathf.Clamp01((t-.52f)/1.67f));
            frontPart.localRotation*=Quaternion.Euler(-21*brace+11*surrender,11*brace,-4*brace);
            giantArmL.localRotation*=Quaternion.Euler(-40*brace,8*brace,-23*brace);
            giantArmR.localRotation*=Quaternion.Euler(-58*brace,-19*brace,34*brace);
            giantHead.localRotation*=Quaternion.Euler(-16*brace+12*surrender,-18*brace,0);
        }
        if(t>=.8f && actor.StageFire && actor.StageFire.gameObject.activeSelf){
            foreach(var particles in actor.StageFire.GetComponentsInChildren<ParticleSystem>())particles.Stop(true,ParticleSystemStopBehavior.StopEmitting);
        }
        var impact=Vector3.Lerp(origin,initialBounds.center,.95f)+forward*initialBounds.extents.z*.28f;
        for(int i=0;i<beads.Length;i++){
            float u=(t-.28f-i*.023f)/.49f;var droplet=beads[i];droplet.gameObject.SetActive(u>0 && u<1);
            if(u<=0||u>=1)continue;
            var start=impact+forward*4+Vector3.up*.6f;
            droplet.position=Vector3.Lerp(start,impact,u)+Vector3.up*(.5f*Mathf.Sin(Mathf.PI*u)+.12f*Mathf.Sin(i*7f))+side*.23f*Mathf.Sin(i*2.1f);
            droplet.localScale=Vector3.one*(.085f+.08f*(i%3))*Mathf.Sin(Mathf.PI*u);
        }
        float gait=Travel((t-WalkStart)/walkingTime)*(steps+1);
        float distanceWalked=walkDistance*gait/(steps+1);
        Vector3 sole=Route(distanceWalked);
        if(t>=4.65f)walker.Place(sole,forward,distanceWalked,distanceWalked<.001f||distanceWalked>=walkDistance-.001f);
        // Three motivated framings: reaction, a closer travelling portrait, then a reveal of the coach.
        float focus=Smooth((t-3.44f)/1.43f);
        var cameraSide=(!ghost&&!candle)?-side:side;
        Vector3 eyeDir=(cameraSide*.54f+forward*.84f+Vector3.up*.18f).normalized;
        float height=candle?1.66f:ghost?1.71f:2.03f;
        var closeAim=sole+Vector3.up*height*.51f;
        Vector3 aim=Vector3.Lerp(initialBounds.center,closeAim,focus);
        float distance=Mathf.Lerp(Mathf.Max(4,enemyHeight*1.82f),height*1.91f,focus);
        if(ghost)eyeDir=(cameraSide*Mathf.Lerp(-.27f,.76f,Smooth((t-.5f)/2.6f))+forward*.86f+Vector3.up*.20f).normalized;
        if(candle){
            float inspect=Smooth((t-.80f)/.9f)*(1-Smooth((t-3.24f)/.9f));
            aim=Vector3.Lerp(aim,enemy.TransformPoint(new Vector3(0,1.46f,0)),inspect*.76f);
            distance*=1-.32f*inspect;
        }
        var closeDir=(cameraSide*.84f+forward*.53f+Vector3.up*.16f).normalized;
        var eye=aim+Vector3.Slerp(eyeDir,closeDir,focus)*distance;
        float reveal=Smooth((gait/(steps+1)-.56f)/.36f);
        var wideAim=wideAnchor+Vector3.up*.86f+forward*1.55f;
        var wideEye=wideAnchor+side*(candle?4.4f:ghost?4.0f:-4.7f)-forward*2.55f+Vector3.up*2.65f;
        cam.fieldOfView=38;cam.nearClipPlane=.04f;
        cam.transform.position=Vector3.Lerp(eye,wideEye,reveal);
        cam.transform.LookAt(Vector3.Lerp(aim,wideAim,reveal),Vector3.up);
    }
    public void End(){
        walker.Remove();
        if(drops)UnityEngine.Object.Destroy(drops);
        for(int i=0;i<friendlyParts.Length;i++){
            if(!friendlyParts[i])continue;
            friendlyParts[i].localPosition=restPositions[i];
            friendlyParts[i].localRotation=restRotations[i];
            friendlyParts[i].localScale=restScales[i];
        }
        foreach(var p in enemyRest)if(p.part){
            p.part.SetLocalPositionAndRotation(p.position,p.rotation);p.part.localScale=p.scale;
            if(p.part.gameObject.activeSelf!=p.shown)p.part.gameObject.SetActive(p.shown);
        }
    }
}
