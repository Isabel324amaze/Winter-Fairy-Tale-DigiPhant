using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    sealed partial class ShowcasePuzzle : ShowcaseChallenge
    {
        const int Columns = 4, Rows = 3, Count = Columns * Rows;
        readonly Texture image;
        readonly Transform candle,cake;
        // WFT: in-world (Winter Fairy Tale L4 puzzle room): no shell, dais or cake, the real room's layer and the game camera
        readonly bool inWorld;
        readonly float guardianHeight=GuardianHeight;

        internal ShowcasePuzzle(BossBattle host, Transform stage, ShowcaseStageLayout layout):base(host,stage,layout)
        {
            inWorld=layout && layout.inWorld;   // WFT:
            FillTray(); selected=4;
            image=layout && layout.cakePicture?layout.cakePicture:Resources.Load<Texture2D>("BossBattle/BirthdayMedallion");
            controller=Object.FindAnyObjectByType<DigiPhantLocomotion>()?.GetComponent<DigiPhantController>();
            roleChannels=controller ? LiveSamples?.GetValue(controller) as float[,] : null;
            var actor=Object.FindObjectsByType<BossActor>().FirstOrDefault(b=>b.bossId=="candle" && b.gameObject.scene==stage.gameObject.scene);
            // WFT: in-world the guardian keeps the real candle's size (the copy stands where the candle stood)
            if(inWorld && actor && actor.bossForm)guardianHeight=host.Actual(actor.bossForm.gameObject).size.y;
            candle=Model(actor && actor.bossForm?actor.bossForm.gameObject:null,"Candle guardian",stage,Vector3.zero,guardianHeight);
            foreach(var renderer in candle.GetComponentsInChildren<Renderer>())renderer.forceRenderingOff=false;
            var limbs=candle.GetComponentsInChildren<Transform>(true);
            leftGlove=limbs.FirstOrDefault(v=>v.name=="HandL");rightGlove=limbs.FirstOrDefault(v=>v.name=="HandR");
            leftRest=leftGlove ? leftGlove.localPosition : Vector3.zero;rightRest=rightGlove ? rightGlove.localPosition : Vector3.zero;
            BuildWorld();
            if(!inWorld){BuildShell();BuildCakeDais();}   // WFT: in-world the real room and the real cake are there
            contact=MakeContact();
            if (inWorld) BuildParty();
            if(inWorld)cake=null;
            else if(layout && layout.cakePrefab)cake=Model(layout.cakePrefab,"Birthday cake",stage,CakePlace,3.05f);
            else{
                cake=HallGroup("Three-tier elephant birthday cake",stage,CakePlace);
                SculptBirthdayCake(cake,2.55f);
            }
            MoveGuardian(0);
            if(inWorld){
                // WFT: the room's own layer (the game camera sees the pieces with the room, no overlay)
                SceneKit.SetLayer(stage.gameObject,layout.gameObject.layer);
                PresentPieces();
                return;
            }
            // Match the colour space of the sampled artwork when the game camera is composited by IMGUI.
            var target=host.screen;target.Release();var desc=target.descriptor;
            desc.sRGB=QualitySettings.activeColorSpace==ColorSpace.Linear;target.descriptor=desc;target.Create();
            // The ride uses layer 30. Keep nearby rolling stock out of the chamber reveal.
            const int castleInteriorLayer=27;
            SceneKit.SetLayer(stage.gameObject,castleInteriorLayer);
            host.cam.cullingMask=1<<castleInteriorLayer;
            PresentPieces();
        }

        const float SnapTime = .46f;
        readonly List<int> tray = new(Count);
        readonly bool[] placed = new bool[Count];
        int held=-1, placedCount, snapped=-1, selected;
        const int TrayColumns=3;
        float pickedAt, snappedAt=-10, rejectedAt=-10;
        Vector2 cursor, snapFrom;
        void FillTray()
        {
            for (int i = 0; i < Count; i++) tray.Add(i);
            var random = new System.Random();
            for (int i = Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (tray[i], tray[j]) = (tray[j], tray[i]);
            }
        }

        protected override string Status => placedCount + " / " + Count;
        protected override string Instructions => Completed ? "The cake room is open!" : "Put the picture back together.";
        protected override void Act(int gesture) { } // Observe keeps each player's identity.

        enum Phase { Select, Loading, Move, Locked }
        enum Direction { Rest, Left, Right, Up, Down }
        const float LoadingTime = 1.10f, SelectionGrace = 1.1f, LockGrace = .65f;
        Phase phase;
        Direction lastStep = Direction.Down, candidate = Direction.Rest;
        float stableTime, loadingAt, received = -10;
        float selectionUntil = -1f, confirmUntil = -1f, lockUntil = -1f;
        bool centerArmed, centerRaised, moverCanLock, pickerCanDrop, pickerTracked, moverTracked;
        int pickerPose, moverPose;
        bool guiding;
        readonly DigiPhantController controller;
        readonly float[,] roleChannels;
        // Read the bound performers' existing shoulder-relative measurements. The public
        // calibrated controls serve the elephant and may have no neutral for the two giraffes.
        static readonly System.Reflection.FieldInfo LiveSamples = typeof(DigiPhantController)
            .GetField("values", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        internal override void Observe(int poses, int visible)
        {
            received = Time.unscaledTime;
            float now = Time.realtimeSinceStartup;
            bool Seen(int role) => controller && (visible & (1 << (role-1))) != 0 &&
                controller.IsMovementVisible(role, Movement.LeftHandHeight, now) &&
                controller.IsMovementVisible(role, Movement.RightHandHeight, now);
            pickerTracked = Seen(3);
            moverTracked = Seen(2);
            pickerPose = (poses >> 6) & 7;
            moverPose = (poses >> 3) & 7;
            bool middleSeen = Seen(1);
            int middle = poses & 7;
            centerRaised = middleSeen && (middle == Right || middle == Both);
            if (!middleSeen) centerArmed = false;
            else if (!centerRaised) centerArmed = true;
        }

        Direction PickDirection()
        {
            if (roleChannels == null) return Direction.Rest;
            bool leftDown=roleChannels[2,0]<-.28f, rightDown=roleChannels[2,1]<-.28f;
            if (pickerPose == Left && rightDown) return Direction.Left;
            if (pickerPose == Right && leftDown) return Direction.Right;
            if (pickerPose == Both) return Direction.Up;
            if (pickerPose != 0) return Direction.Rest;
            return leftDown && rightDown ? Direction.Down : Direction.Rest;
        }

        void StepRelay(float dt)
        {
            bool fresh = Time.unscaledTime-received <= .30f;
            guiding = false;
            if (!AcceptInput || age-snappedAt < SnapTime) return;
            if (phase == Phase.Loading)
            {
                if (age-loadingAt >= LoadingTime)
                {
                    phase=Phase.Move; pickedAt=age; moverCanLock=false; lockUntil=-1f;
                }
                return;
            }
            if (!fresh)
            {
                centerArmed=moverCanLock=pickerCanDrop=false;
                stableTime=0; return;
            }
            if (phase == Phase.Select)
            {
                if (centerArmed && centerRaised)
                {
                    confirmUntil = age + SelectionGrace;
                    centerArmed = false;
                }
                if (pickerTracked)
                {
                    var direction = PickDirection();
                    if (direction != candidate) { candidate = direction; stableTime = 0; }
                    stableTime += dt;
                    if (direction == Direction.Rest)
                    {
                        if (stableTime > .10f) lastStep = Direction.Rest;
                    }
                    else
                    {
                        if (stableTime < .12f) return;
                        if (lastStep != direction) { MoveFocus(direction); lastStep = direction; }
                        selectionUntil = age + SelectionGrace;
                    }
                }
                else
                {
                    stableTime = 0;
                }
                if (age > selectionUntil || age > confirmUntil) return;
                held=tray[selected];cursor=LoosePosition(held);loadingAt=age;
                phase=Phase.Loading; selectionUntil=confirmUntil=-1f; return;
            }
            if (phase == Phase.Locked)
            {
                if (!pickerTracked) { pickerCanDrop=false; return; }
                if (pickerPose!=Both) { pickerCanDrop=true; return; }
                if (!pickerCanDrop) return;
                snapped=held;snapFrom=cursor;snappedAt=age;placed[held]=true;
                tray.RemoveAt(selected);if(selected==tray.Count)selected=0;
                placedCount++;held=-1;phase=Phase.Select;
                lastStep=Direction.Down;candidate=Direction.Rest;stableTime=0;
                selectionUntil=confirmUntil=lockUntil=-1f;
                centerArmed=false;pickerCanDrop=false;
                if(placedCount==Count){
                    Complete();
                    if(inWorld)StoryEvents.Raise("puzzleSolved");   // WFT: the castle glue opens the real hall doors
                }
                return;
            }
            if (!moverTracked || roleChannels==null ||
                !controller.IsMovementVisible(2,Movement.Lean,Time.realtimeSinceStartup)) { moverCanLock=false; return; }
            var aim=new Vector2(Mathf.InverseLerp(.36f,-.36f,roleChannels[1,4]),
                Mathf.InverseLerp(.72f,-1.05f,roleChannels[1,1]));
            var goal=BoardAim(aim);
            cursor=Vector2.MoveTowards(cursor,Vector2.Lerp(cursor,goal,1-Mathf.Exp(-12f*dt)),820f*dt);
            guiding=true;
            bool leftUp=moverPose==Left || moverPose==Both;
            if (!leftUp) moverCanLock = true;
            else if (moverCanLock)
            {
                moverCanLock = false;
                lockUntil = age + LockGrace;
            }
            if (age > lockUntil)
            {
                if (lockUntil >= 0f) rejectedAt = age;
                lockUntil = -1f;
                return;
            }
            if (!NearHome(held)) return;
            cursor=Home(held);phase=Phase.Locked;pickerCanDrop=false;lockUntil=-1f;
        }

        void MoveFocus(Direction move)
        {
            int from = slotForPiece[tray[selected]], best = int.MaxValue, target = selected;
            bool horizontal = move == Direction.Left || move == Direction.Right;
            int sign = move == Direction.Up || move == Direction.Left ? -1 : 1;
            for (int i=0; i<tray.Count; i++)
            {
                int slot=slotForPiece[tray[i]];
                int dx=slot%TrayColumns-from%TrayColumns, dy=slot/TrayColumns-from/TrayColumns;
                int along=(horizontal?dx:dy)*sign, across=Mathf.Abs(horizontal?dy:dx);
                if (along<=0) continue;
                int cost=across*Count+along;
                if (cost<best) { best=cost; target=i; }
            }
            selected=target;
        }

        bool NearHome(int id)
        {
            var delta = cursor - Home(id);
            return new Vector2(delta.x / (Cell.x * .68f), delta.y / (Cell.y * .65f)).sqrMagnitude <= 1f;
        }

        protected override void Step(float dt)
        {
            if(kept)return;   // WFT: the finished picture belongs to the room now
            StepRelay(dt);PresentPieces();
            MoveParty(dt);
            MoveGuardian(dt);
            if(inWorld && Completed && age>=completeAt+OutroDuration-.05f)KeepPicture();
        }

        // WFT: in-world the finished cake picture stays on the room floor after the encounter (the encounter's root and the
        // assets it owns are destroyed with it): the board and pieces move under the layout, their meshes and materials
        // are no longer the encounter's, the guardian copy, its shadow and the cut lines go.
        bool kept;
        void KeepPicture(){
            if(kept || !layout)return;
            kept=true;
            host.owned.RemoveAll(o=>o is Material || o is Mesh);
            if (partyRoot) Object.Destroy(partyRoot.gameObject);
            if(candle)Object.Destroy(candle.gameObject);
            if(contact)Object.Destroy(contact.gameObject);
            foreach(var line in stage.GetComponentsInChildren<LineRenderer>(true))line.enabled=false;
            stage.SetParent(layout.transform,true);
            stage.name="Finished cake picture (Isabel's jigsaw)";
        }
        static readonly Rect Board=new(461,99,648,432);
        static readonly Vector2 Cell=new(162,144);
        static Vector2 BoardAim(Vector2 unit)=>new(Mathf.Lerp(542,1028,unit.x),Mathf.Lerp(171,459,unit.y));
        static Vector2 Home(int id)=>BoardAim(new Vector2(id%Columns/3f,id/Columns/2f));

        internal override void Draw(){
            var ink=Color.black;
            var parchment=new Color(1f,.93f,.78f,.97f);
            if(Completed && age-completeAt>1.25f)return;
            string prompt=Completed?"The cake room is open!":phase switch{
                Phase.Select=>"P3  Choose a piece     ·     P1  Right arm to confirm",
                Phase.Loading=>"Piece chosen     ·     P2, get ready",
                Phase.Locked=>"P3  Raise both arms to fit",
                _=>NearHome(held)?"P2  Raise left arm to lock":"P2  Lean to steer     ·     Move right hand for height"};
            if(age>=EntranceEnd){
            FeltUI.Box(new Rect(W*.5f-271,H-33,542,28),parchment,15);
            FeltUI.Text(new Rect(W*.5f-271,H-33,542,28),prompt,19,ink);
            FeltUI.Box(new Rect(25,22,115,33),parchment,15);
            FeltUI.Text(new Rect(25,22,115,33),placedCount+" / 12",22,ink);
            }
            float period=age%7.4f;
            if(!Completed && (period<3.65f || phase==Phase.Locked)){
                Vector3 pin=host.cam.WorldToViewportPoint(candle.position+Vector3.up*guardianHeight);
                string[] calls={"Almost there!","Ooh, that one fits!","A little closer!","You've got this!"};
                string words=age<EntranceEnd?"Find all twelve!":Completed?"Time to celebrate!":phase==Phase.Locked?"Pop it in!":calls[(int)(age/7.4f)%calls.Length];
                var box=new Rect(Mathf.Clamp(pin.x*W-77,160,W-171),14,158,31);
                FeltUI.Box(box,FeltUI.L(new Color(.99f,.90f,.72f)),14);
                FeltUI.Text(box,words,18,ink);
            }
        }
#if UNITY_EDITOR
        protected override int SolveNext() => 0;
        internal override void TestInput()
        {
            if(!AcceptInput || tray.Count==0 || age-snappedAt<SnapTime)return;
            if(phase==Phase.Select){held=tray[selected];cursor=LoosePosition(held);loadingAt=age;phase=Phase.Loading;}
            else if(phase==Phase.Move && age-pickedAt>.5f){cursor=Home(held);phase=Phase.Locked;pickerCanDrop=true;}
            else if(phase==Phase.Locked){received=Time.unscaledTime;pickerPose=Both;pickerTracked=true;StepRelay(0);}
        }
#endif
    }
}
}
