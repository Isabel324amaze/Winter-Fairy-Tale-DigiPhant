using System.Linq;
using UnityEngine;

// The imported clips face local -Z. Strip only their forward translation so
// the same planted-foot cycle can follow a station lane or a curved path.
public sealed class CompanionStride
{
    readonly GameObject model;
    readonly AnimationClip clip;
    readonly Transform movingBone;
    readonly float initialZ, speed, cycle;
    readonly bool inPlace;   // TDF: the new friend models (DigiPhant.FriendRemodel) walk on the spot in a short Walk loop
    public Transform Anchor { get; }
    public CompanionStride(string id,float scale,Transform owner)
    {
        string path="CompanionWalks/"+id;
        var friend=DigiPhant.FriendRemodel.Prefab(id);
        var prefab=friend?friend:Resources.Load<GameObject>(path);
        Anchor=new GameObject(id+" walking path").transform;
        Anchor.SetParent(owner,true);
        Anchor.localScale=Vector3.one*scale;
        model=Object.Instantiate(prefab,Anchor,false);
        if(friend){
            inPlace=true;
            model.transform.localScale=Vector3.one*DigiPhant.FriendRemodel.For(id).walkScale;
            model.transform.localRotation=Quaternion.Euler(0,180,0);   // it faces +Z; the walk paths expect -Z
            clip=friend.GetComponent<Animation>().GetClip("Walk");
        }
        else clip=Resources.LoadAll<AnimationClip>(path).First(c=>!c.name.StartsWith("__preview"));
        if(model.TryGetComponent<Animation>(out var player))player.enabled=false;
        movingBone=model.GetComponentsInChildren<Transform>().First(t=>t.name==(inPlace?"Root":id.StartsWith("giraffe")?"Body":"Hips"));
        clip.SampleAnimation(model,0);
        initialZ=model.transform.InverseTransformPoint(movingBone.position).z;
        speed=id=="coal"?.62f:id=="candle"?.32f:id=="ghost"?.24f:id=="giant"?.38f:.55f;
        float cadence=id=="coal"?3f:id=="candle"?3.4f:id=="ghost"?2.9f:id=="giant"?2.6f:1.9f;
        cycle=2f/cadence;
        Anchor.gameObject.SetActive(false);
    }
    public void Place(Vector3 foot,Vector3 direction,float distance,bool still=false, float? sourceTime=null)
    {
        Anchor.gameObject.SetActive(true);
        Anchor.SetPositionAndRotation(foot,Quaternion.LookRotation(-direction,Vector3.up));
        if(inPlace){
            // one old two-step cycle = one Walk loop, so the steps keep the cadence the scenes were timed with
            model.transform.localPosition=Vector3.zero;
            clip.SampleAnimation(model,still?0:Mathf.Repeat(distance/(speed*Anchor.lossyScale.x)/cycle,1)*clip.length);
            return;
        }
        float time=sourceTime ?? (still?0:1.6f+Mathf.Repeat(distance/(speed*Anchor.lossyScale.x),cycle));
        model.transform.localPosition=Vector3.zero;
        clip.SampleAnimation(model,time);
        float rootZ=model.transform.InverseTransformPoint(movingBone.position).z-initialZ;
        model.transform.localPosition-=Vector3.forward*rootZ;
    }
    public void Remove(){if(Anchor)Object.Destroy(Anchor.gameObject);}
}
