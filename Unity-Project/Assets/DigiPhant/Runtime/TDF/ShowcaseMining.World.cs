using System.Collections.Generic;
using UnityEngine;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcaseMining
    {
        bool World => host.inWorld && layout && layout.playInWorld;
        readonly List<Transform> delivered = new();
        Transform passage;
        bool inGallery;
        (int mask, CameraClearFlags clear, Color background) rideView;
        readonly List<(Transform t, float until)> flashes = new();
        Material flashGlow;

        const float FlyStart = .55f, FlyGap = .8f, Fly = 1.5f;
        const float Approach = 3.4f, Reveal = .78f, GalleryFov = 39.6f;
        static readonly Vector3 GalleryEyeLocal = new(0,4.48f,-14.90f);
        static readonly Vector3 GalleryFocusLocal = new(-.12f,1.80f,-.25f);
        Vector3 GalleryEye => stage.TransformPoint(GalleryEyeLocal);
        Vector3 GalleryFocus => stage.TransformPoint(GalleryFocusLocal);
        static readonly float DealEnd = DialogueBox.Duration(Story.MineDeal) + .22f;
        static float CutAt => DealEnd + Approach;
        float HandLinesAt => FlyStart + Mathf.Max(0, Mathf.Max(delivered.Count, Goal) - 1) * FlyGap + Fly + .45f;

        protected override float IntroLength => World ? CutAt + Reveal : IntroTime;
        protected override float OutroDuration => World ? .65f + HandLinesAt + DialogueBox.Duration(Story.MineHandover) + .35f : 2f;

        void SetMineCamera(Vector3 eye, Vector3 focus, float fov)
        {
            host.cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus-eye,Vector3.up));
            host.cam.fieldOfView=fov;
        }

        void EnterGallery()
        {
            if (inGallery) return;
            var cam=host.cam;
            rideView=(cam.cullingMask,cam.clearFlags,cam.backgroundColor);
            cam.cullingMask=1<<30;
            cam.clearFlags=CameraClearFlags.SolidColor;
            cam.backgroundColor=new Color(.036f,.020f,.055f);
            stage.gameObject.SetActive(true);
            inGallery=true;
        }

        void RestoreRideView()
        {
            if (!inGallery) return;
            inGallery=false;
            if (!host.cam) return;
            host.cam.cullingMask=rideView.mask;
            host.cam.clearFlags=rideView.clear;
            host.cam.backgroundColor=rideView.background;
        }

        Vector3 GhostChest()
        {
            var boss=host.enemy;
            if (boss.bossForm)
            {
                bool any=false; Bounds b=default;
                foreach (var r in boss.bossForm.GetComponentsInChildren<Renderer>())
                {
                    if (!r.enabled || r.forceRenderingOff || r is ParticleSystemRenderer) continue;
                    if (!any) { b=r.bounds; any=true; } else b.Encapsulate(r.bounds);
                }
                if (any) return new Vector3(b.center.x, Mathf.Lerp(b.min.y,b.max.y,.55f), b.center.z);
            }
            return boss.transform.position+Vector3.up*1.6f;
        }

        void WorldStep(float dt)
        {
            bool inside = age >= CutAt && (!Completed || age < completeAt + .65f);
            if (inside)
            {
                EnterGallery();
                SetMineCamera(GalleryEye,GalleryFocus,GalleryFov);
                return;
            }
            Vector3 ghost=GhostChest();
            var train=host.WorldRide ? host.WorldRide.travelRoot : null;
            Vector3 front=train ? train.position : ghost-passage.forward*5f;
            Vector3 fwd=train ? Vector3.ProjectOnPlane(train.forward,Vector3.up).normalized : passage.forward;
            Vector3 right=Vector3.Cross(Vector3.up,fwd);
            Vector3 start=front-fwd*4.77f-right*3.45f+Vector3.up*1.70f;
            Vector3 opening=Vector3.Lerp(ghost,passage.position,.31f)-Vector3.up*.08f;
            // Frame the speaker first. The wider two-shot is the starting pose of the tunnel move.
            Vector3 dialogueEye = start - passage.forward * 1.25f;
            Vector3 dialogueAim = Vector3.Lerp(ghost, passage.position, .025f) - Vector3.up * .08f;
            float dialogueFov = Mathf.Max(61f, Camera.HorizontalToVerticalFieldOfView(98f, host.cam.aspect));
            if (Completed)
            {
                if (inGallery)
                {
                    RestoreRideView();
                    foreach (var gem in delivered)
                    {
                        gem.SetParent(host.transform,true);
                        SceneKit.SetLayer(gem.gameObject,0);
                    }
                    stage.gameObject.SetActive(false);
                }
                SetMineCamera(dialogueEye,dialogueAim,dialogueFov);
                Handover(ghost);
                return;
            }
            if (age < DealEnd)
            {
                // Pan towards the tunnel on the last words of Phanny's reply.
                float reveal = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(DealEnd-2.2f,DealEnd,age));
                SetMineCamera(Vector3.Lerp(dialogueEye,start,reveal), Vector3.Lerp(dialogueAim,opening,reveal),
                    Mathf.Lerp(dialogueFov,61f,reveal));
                return;
            }
            float travel=Mathf.SmoothStep(0,1,Mathf.InverseLerp(DealEnd,CutAt,age));
            Vector3 end=passage.position-passage.forward*.79f;
            // Swing past the shoulder on the entrance side, then line up with the tunnel.
            Vector3 shoulder=passage.position-passage.forward*3.1f;
            Vector3 eye=Vector3.Lerp(Vector3.Lerp(start,shoulder,travel),Vector3.Lerp(shoulder,end,travel),travel);
            Vector3 aim=Vector3.Lerp(opening,passage.position+passage.forward*2.7f,travel);
            SetMineCamera(eye,aim,Mathf.Lerp(61f,64f,travel));
        }

        // The amethysts the team delivered fly from the tunnel to Wispy, one after another; each lights her up.
        void Handover(Vector3 ghost)
        {
            float t=age-completeAt-.65f;
            Vector3 from=passage.position-passage.forward*.38f;
            for (int i=0;i<delivered.Count;i++)
            {
                var gem=delivered[i];
                if (!gem) continue;
                float u=(t-FlyStart-i*FlyGap)/Fly;
                if (u<0f) continue;
                if (u>=1f)
                {
                    if (gem.gameObject.activeSelf)
                    {
                        gem.gameObject.SetActive(false);
                        var f=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                        Object.Destroy(f.GetComponent<Collider>());
                        f.name="Amethyst taken";
                        f.transform.SetParent(host.transform,false);
                        f.transform.position=ghost;
                        f.GetComponent<Renderer>().sharedMaterial=flashGlow;
                        f.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                        flashes.Add((f.transform,age+.6f));
                    }
                    continue;
                }
                if (!gem.gameObject.activeSelf) gem.gameObject.SetActive(true);
                float e=Mathf.SmoothStep(0,1,u);
                Vector3 p=Vector3.Lerp(from,ghost,e)+Vector3.up*(1.4f*4f*e*(1-e));
                gem.position=p;
                gem.rotation=Quaternion.AngleAxis(t*260f,Vector3.up)*Quaternion.Euler(-20,0,0);
                gem.localScale=Vector3.one*Mathf.Lerp(1.15f,.55f,e*e);
            }
            for (int i=flashes.Count-1;i>=0;i--)
            {
                var (f,until)=flashes[i];
                if (!f) { flashes.RemoveAt(i); continue; }
                float left=until-age;
                if (left<=0f) { Object.Destroy(f.gameObject); flashes.RemoveAt(i); continue; }
                float k=1f-left/.6f;
                f.localScale=Vector3.one*(.25f+1.1f*Mathf.Sin(Mathf.PI*k));
            }
        }

        /// <summary>The ghost's lines over the scene; false while the bar should stay hidden (the opening, the hand-over).</summary>
        bool WorldDrawBar()
        {
            const float talkWidth = 810f;
            var talk=new Rect((W-talkWidth)*.5f,H-157,talkWidth,116);
            if (age<DealEnd) { DialogueBox.Draw(Story.MineDeal,age,talk); return false; }
            if (age<IntroLength)
            {
                Veil(age<CutAt ? Mathf.InverseLerp(CutAt-.54f,CutAt-.03f,age)
                               : 1f-Mathf.InverseLerp(CutAt+.03f,IntroLength,age));
                return false;
            }
            if (Completed)
            {
                float elapsed=age-completeAt;
                Veil(elapsed<.65f ? Mathf.InverseLerp(.10f,.62f,elapsed) : 1f-Mathf.InverseLerp(.68f,1.17f,elapsed));
                float lines=completeAt+.65f+HandLinesAt;
                if (age>=lines) DialogueBox.Draw(Story.MineHandover,age-lines,talk);
                return false;
            }
            return true;
        }

        static void Veil(float alpha)
        {
            if (alpha<=0f) return;
            var previous=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            Fill(new Rect(0,0,Screen.width,Screen.height),new Color(.045f,.026f,.082f,Mathf.SmoothStep(0,1,alpha)));
            GUI.matrix=previous;
        }
    }
}
}
