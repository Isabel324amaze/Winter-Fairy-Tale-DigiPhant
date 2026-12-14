using System;
using RoyalRiderModeling;
using UnityEngine;

namespace DigiPhant
{
    internal sealed class GestureGuide : MonoBehaviour
    {
        internal enum Chapter { Start, Ride, Shop }
        readonly struct Page
        {
            internal readonly string art, caption, title, action, meaning;
            internal Page(string art,string caption,string title,string action,string meaning)
            { this.art=art; this.caption=caption; this.title=title; this.action=action; this.meaning=meaning; }
        }
        static readonly Page[] StartPages = {
            new("OK","OK","Start the story","Touch the tips of your thumb and index finger to make a circle. Open the other three fingers.","Show OK with either hand. The story starts when all three players are confirmed.")
        };
        static readonly Page[] RidePages = {
            new("Beat lane","P1 · Elephant","Match the top bar","Watch the pictures moving along the bar at the top. As each picture reaches the ring, raise that arm, or both arms.","Left and right are your own left and right. For the same move twice, lower your arm and raise it again. You can match the next beat early."),
            new("Diamond","P2 & P3 · Giraffes","Reach for diamonds","Stand side by side. The middle player drives. The players on the right and left of the mirrored view guide the giraffes on those sides.","When a diamond approaches your giraffe, lean your shoulders toward its side. Stand straight again once you have it. Diamonds you collect can buy water at the next stop.")
        };
        static readonly Page[] ShopPages = {
            new("Shelves","Water shop","Choose a shelf","Choose together: at least two of you make the same move. Left arm for shelf 1, right arm for 2, both arms for 3. For shelf 4, lower your arms and lean right.","Each shelf shows its diamond price and litres. Hold the move together for 1 second. To buy the same shelf again, stand straight with your arms down first.")
        };
        static readonly Color Ink = new(.22f,.105f,.18f), Muted = new(.42f,.24f,.28f);
        static GestureGuide current;
        internal static bool Active => current;
        /// <summary>TDF: the title screen, where players lock their seats and need to see all three of themselves.</summary>
        internal static bool OnTitle => current && current.chapter == Chapter.Start;
        Chapter chapter;
        Page[] pages;
        int index;
        Action complete;
        Texture book, art, okIcon;
        Texture[] examples;
        DigiPhantController tracker;
        readonly PlayerGestureConfirmation[] confirmations = new PlayerGestureConfirmation[3];
        readonly bool[] pageVotes = new bool[3];
        readonly bool[] needsRelease = new bool[3];
        readonly float[] releasedAt = { -1, -1, -1 };
        float changed;
        const float DemoSeconds = 10;   // the ride and shop pages show the moves, then go on by themselves
        float standingSince = -1;       // title screen: when all three players were last seen to be in place together
        const float StandSeconds = 1.5f;
        internal float StandProgress => standingSince < 0 ? 0 : Mathf.Clamp01((Time.realtimeSinceStartup - standingSince) / StandSeconds);
        int expected = 7;        // TDF: players whose OK is needed (bound and in view), as bits
        int knownBound;          // players already locked to a seat; a newly locked player must lower their arms first
        float Hold => chapter == Chapter.Start ? .34f : .19f;

        bool HasConfirmed(int player, float now) =>
            chapter == Chapter.Start ? confirmations[player].Confirmed(now) != 0 : pageVotes[player];

        int ReadyCount(float now)
        {
            int count = 0;
            for (int player = 0; player < 3; player++)
                if ((expected & (1 << player)) != 0 && HasConfirmed(player, now)) count++;
            return count;
        }
        int Needed => (expected & 1) + ((expected >> 1) & 1) + ((expected >> 2) & 1);
        internal static bool Confirmed(int player, float now) => current && current.HasConfirmed(player, now);
        internal static void ResetPlayer(int player)
        {
            if (!current) return;
            current.confirmations[player] = default;
            current.pageVotes[player] = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession() => current=null;

        internal static void Open(MonoBehaviour owner, Chapter chapter, Action complete=null)
        {
            if(current)return;
            current=owner.gameObject.AddComponent<GestureGuide>();
            var g=current;
            g.chapter=chapter; g.complete=complete;
            g.pages=chapter==Chapter.Start ? StartPages : chapter==Chapter.Ride ? RidePages : ShopPages;
            var controls=owner.GetComponent<DigiPhantController>() ?? owner.GetComponentInChildren<DigiPhantController>();
            if(controls && controls.inputMode!=InputMode.Camera) controls.SetInputMode(InputMode.Camera);
            g.tracker=controls;
            g.book=Resources.Load<Texture2D>("GestureBook/Book");
            g.okIcon=Resources.Load<Texture2D>("DigiPhantRhythm/Hands/ArmBoth");
            g.LoadPage();
        }

        void LoadPage()
        {
            string key=pages[index].art;
            examples=null;
            if(key=="Beat lane" || key=="Shelves"){
                string[] paths=key=="Beat lane"
                    ? new[]{"DigiPhantRhythm/Hands/ArmLeft","DigiPhantRhythm/Hands/ArmRight","DigiPhantRhythm/Hands/ArmBoth"}
                    : new[]{"DigiPhantRhythm/Hands/ArmLeft","DigiPhantRhythm/Hands/ArmRight","DigiPhantRhythm/Hands/ArmBoth","DigiPhantRhythm/Hands/LeanRight"};
                examples=Array.ConvertAll(paths,path=>(Texture)Resources.Load<Texture2D>(path));
                art=null;
            }else{
                bool custom=key=="OK" || key=="Thumb" || key.StartsWith("Digit",StringComparison.Ordinal);
                art=Resources.Load<Texture2D>((custom?"GestureBook/":"DigiPhantRhythm/Hands/")+key);
            }
            changed=Time.unscaledTime;
            Array.Clear(confirmations, 0, confirmations.Length);
            Array.Clear(pageVotes, 0, pageVotes.Length);
        }
        internal static void Observe(int mask, float now, int visible, int present)
        {
            var g = current;
            if (!g) return;
            g.expected = present;
            for (int player = 0; player < 3; player++)
            {
                int bit = 1 << player;
                bool ok = (mask & bit) != 0;
                if (g.needsRelease[player])
                {
                    if (ok || (visible & bit) == 0) g.releasedAt[player] = -1;
                    else
                    {
                        if (g.releasedAt[player] < 0) g.releasedAt[player] = now;
                        if (now - g.releasedAt[player] >= .18f) g.needsRelease[player] = false;
                    }
                    continue;
                }
                if (g.pageVotes[player]) continue;
                g.confirmations[player].Observe(ok ? 1 : 0, now, g.Hold);
                if (g.chapter != Chapter.Start && g.confirmations[player].Confirmed(now) != 0)
                    g.pageVotes[player] = true;
            }
            if (g.chapter == Chapter.Start && g.tracker)
            {
                // A player who just locked their seat by holding both arms up must lower them before a raise counts.
                int bound = g.tracker.BoundRoles, fresh = bound & ~g.knownBound;
                for (int player = 0; player < 3; player++)
                    if ((fresh & (1 << player)) != 0) { g.needsRelease[player] = true; g.releasedAt[player] = -1; g.confirmations[player] = default; }
                g.knownBound = bound;
            }
            if (g.chapter == Chapter.Start)
            {
                // Standing start: the story begins once all three players have held their places for a moment.
                if (present != 7) g.standingSince = -1;
                else if (g.standingSince < 0) g.standingSince = now;
                else if (now - g.standingSince >= StandSeconds) { g.Next(); return; }
            }
            // Fewer players: everyone locked raises an arm again, once nobody else in view is still to lock a seat.
            bool waiting = g.chapter == Chapter.Start && g.tracker && g.tracker.UnclaimedInView;
            if (!waiting && g.Needed > 0 && g.ReadyCount(now) == g.Needed) g.Next();
        }
        void Update()
        {
            if (current == this && chapter != Chapter.Start && Time.unscaledTime - changed >= DemoSeconds) Next();
        }
        void Next()
        {
            if(current!=this)return;
            if (index + 1 < pages.Length)
            {
                for (int player = 0; player < 3; player++)
                {
                    needsRelease[player] = true;
                    releasedAt[player] = -1;
                }
                index++;
                LoadPage();
                return;
            }
            var callback=complete;
            current=null;enabled=false;Destroy(this);
            callback?.Invoke();
        }
        void OnDestroy(){if(current==this)current=null;}

        static void Label(Rect r,string text,int size,Color ink,bool bold=false,bool center=false)
        {
            var style=GameFonts.BodyStyle(GUI.skin.label,size,bold);
            style.normal.textColor=ink;style.wordWrap=true;style.padding=new RectOffset();
            style.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
            GUI.Label(r,text,style);
        }
        static void Box(Rect rect,Color tint,float radius=0)
        {
            GUI.DrawTexture(rect,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,tint,0,radius);
        }
        void OnGUI()
        {
            if(current!=this)return;
            if(chapter==Chapter.Start){
                // TDF title screen: same OK-sign logic, drawn by StartScreen.
                var e=Event.current;
                if(e.type==EventType.KeyDown && (e.keyCode==KeyCode.Space || e.keyCode==KeyCode.Return)){e.Use();Next();return;}
                int startDepth=GUI.depth;GUI.depth=-31000;
                var cameraFeed=tracker?tracker.GetComponent<DigiPhantCameraPreview>():null;
                bool online=cameraFeed && cameraFeed.HasLiveFrame;
                // Players are bound by seat; everyone bound and in view shows OK to start.
                StartScreen.Draw(ReadyCount(Time.realtimeSinceStartup),Needed,tracker?tracker.BoundRoles:0,StandProgress,
                    tracker?new[]{tracker.SeatProgress(1),tracker.SeatProgress(2),tracker.SeatProgress(3)}:null,
                    cameraFeed?cameraFeed.Status:"Webcam unavailable",online,out bool go,out bool retryCamera,out bool rebind);
                GUI.depth=startDepth;
                if(retryCamera && cameraFeed)cameraFeed.BeginPreview();
                else if(rebind && tracker){tracker.BeginSeatBinding();Array.Clear(confirmations,0,confirmations.Length);}
                else if(go)Next();
                return;
            }
            var oldMatrix=GUI.matrix;
            int oldDepth=GUI.depth;GUI.depth=-31000;
            Box(new Rect(0,0,Screen.width,Screen.height),chapter==Chapter.Start?new Color(.16f,.115f,.19f):new Color(.13f,.08f,.16f,.72f));
            float sidebar = tracker ? tracker.SidebarWidth : 0;
            float scale=Mathf.Min((Screen.width-sidebar)/1195f,Screen.height/704f);
            GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width+sidebar-1160*scale)/2,(Screen.height-680*scale)/2),Quaternion.identity,Vector3.one*scale);
            if(book)GUI.DrawTexture(new Rect(0,0,1160,680),book);
            string heading=chapter==Chapter.Start?"DigiPhant":chapter==Chapter.Ride?"The coaster":"The water shop";
            Label(new Rect(90,45,415,46),heading,25,Muted,true,true);
            Label(new Rect(640,70,385,36),"GESTURE FIELD GUIDE",16,Muted,true);
            var page=pages[index];
            float slide=(1-Mathf.SmoothStep(0,1,(Time.unscaledTime-changed)/.22f))*16;
            int enrolling=chapter==Chapter.Start && tracker ? tracker.RegistrationRole : 0;
            if(enrolling!=0){
                string rider=enrolling==1?"Elephant":enrolling==2?"Right giraffe":"Left giraffe";
                page=new Page("",$"Player {enrolling} · {rider}","Bind your players",
                    $"Player {enrolling}: move one hand to the side and back. Keep your hand and shoulders visible. Everyone else, keep your hands still.",
                    "Stay side by side. Centre: P1 elephant. Mirror right: P2 giraffe. Mirror left: P3 giraffe. After binding, all three show OK.");
            }else if(page.art=="Beat lane"){
                Box(new Rect(104,272,387,77),Muted,32);
                Box(new Rect(123,263,91,94),new Color(1,.83f,.49f),45);
                Box(new Rect(129,269,79,82),new Color(.91f,.78f,.82f),40);
                for(int i=0;i<examples.Length;i++)GUI.DrawTexture(new Rect(137+i*114,277,64,64),examples[i],ScaleMode.ScaleToFit);
                Label(new Rect(105,355,128,40),"Match here",17,Ink,true,true);
            }else if(page.art=="Shelves"){
                for(int i=0;i<4;i++){
                    float x=171+(i%2)*135,y=172+(i/2)*133;
                    Box(new Rect(x,y,117,121),new Color(.99f,.93f,.84f),15);
                    GUI.DrawTexture(new Rect(x+24,y+4,70,75),examples[i],ScaleMode.ScaleToFit);
                    Label(new Rect(x,y+76,117,39),"Shelf "+(i+1),19,Ink,true,true);
                }
            }else if(art)GUI.DrawTexture(new Rect(179+slide,186,240,241),art,ScaleMode.ScaleToFit);
            Label(new Rect(90,enrolling!=0 ? 290 : 506,419,64),page.caption,35,Ink,true,true);
            Label(new Rect(635+slide,119,430,91),page.title,41,Ink,true);
            Label(new Rect(635+slide,216,431,129),page.action,24,Ink);
            Label(new Rect(635+slide,366,437,125),page.meaning,21,Muted);
            var button=new Rect(638,507,432,61);
            Box(button,new Color(.43f,.20f,.31f),24);
            int ready = ReadyCount(Time.realtimeSinceStartup);
            if (enrolling == 0 && ready > 0)
                Box(new Rect(button.x+12,button.yMax-7,(button.width-24)*ready/Mathf.Max(1,Needed),3),new Color(1,.80f,.44f),2);
            if(chapter!=Chapter.Start && okIcon)GUI.DrawTexture(new Rect(651,514,42,44),okIcon,ScaleMode.ScaleToFit);
            if (chapter != Chapter.Start)
                Label(new Rect(638,568,330,45),"Or go now: everyone in view raises an arm.",15,Muted);
            Label(button,enrolling!=0 ? $"Bound  {enrolling-1}/3" : (chapter==Chapter.Start ? $"Arms up  {ready}/{Mathf.Max(1,Needed)}   ·   Start" : $"Continue in {Mathf.CeilToInt(Mathf.Max(0,DemoSeconds-(Time.unscaledTime-changed)))} s"),24,Color.white,true,true);
            if(chapter==Chapter.Start){
                if(tracker && GUI.Button(new Rect(160,573,250,38),"Bind players again")){
                    tracker.BeginRegistration();
                    Array.Clear(confirmations, 0, confirmations.Length);
                }
            }else{
                Label(new Rect(967,571,104,41),$"{index+1} / {pages.Length}",18,Muted,true,true);
            }
            GUI.matrix=oldMatrix;GUI.depth=oldDepth;
        }
    }
}
