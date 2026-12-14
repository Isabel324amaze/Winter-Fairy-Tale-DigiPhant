using UnityEngine;
using WinterFairyTale;
namespace DigiPhant
{
    internal sealed class CoalBoardingWalk
    {
        readonly BossActor actor;
        readonly Transform seat;
        readonly Vector3 start;
        readonly PalaceStationWalk path;
        readonly float total;
        readonly CompanionStride walker;
        const float WalkSpeed = .84f;
        // WFT: Little Ember walks 0.9 tall (was 0.65: about 0.8 m, too small next to the elephant). Same number in
        // WFT_CutsceneRef's walker export (the boarding cutscene) and the fight's friend pop (BossBattle.TransformFrame).
        internal const float WalkScale = .9f;
        const float EaseTime = .8f;
        internal float WalkTime => total / WalkSpeed + EaseTime;
        internal Vector3 Position => walker.Anchor.gameObject.activeSelf?walker.Anchor.position:start;
        internal CoalBoardingWalk(BossActor boss,Transform chair,Vector3 threshold)
        {
            actor=boss;seat=chair;start=boss.transform.position;
            var door = new Vector3(threshold.x, start.y, PalaceStation.Threshold);
            path = new PalaceStationWalk(start, door, threshold);
            total = path.Length;
            walker=new CompanionStride("coal",WalkScale,null);
        }
        internal void Pose(float t)
        {
            actor.cuteForm.gameObject.SetActive(false);
            float u=Mathf.Clamp(t-.76f,0,WalkTime),remaining=WalkTime-u;
            float acceleration = WalkSpeed / EaseTime;
            float s = u < EaseTime ? .5f * acceleration * u * u
                : remaining < EaseTime ? total - .5f * acceleration * remaining * remaining
                : WalkSpeed * (u - .5f * EaseTime);
            walker.Place(path.At(s),path.Direction(s),s,s<.001f||s>=total-.001f);
        }
        internal void Remove()=>walker.Remove();
        internal void SeatAfterFade()
        {
            Remove();
            SeatPassenger(actor, seat);
        }

        internal static void SeatPassenger(BossActor actor, Transform seat)
        {
            var form = actor.cuteForm;
            form.gameObject.SetActive(true);
            actor.CompleteBoarding(seat);
            var model = form.Find(FriendRemodel.ModelName);
            if (!model)
            {
                form.localScale = FriendRemodel.SeatScale(form, Vector3.one * .58f);
                return;
            }
            // Preserve the walking rig's world dimensions across the reparent.
            float size = WalkScale * FriendRemodel.For("coal").walkScale;
            Vector3 basis = Vector3.Scale(seat.lossyScale, model.localScale);
            form.localScale = new Vector3(size / basis.x, size / basis.y, size / basis.z);
            var anim = model.GetComponent<Animation>();
            if (anim && anim.GetClip("Sit"))
            {
                anim.Play("Sit");
                anim["Sit"].time = 0f;
                anim.Sample();
            }
        }
    }
}
