using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DigiPhant;
using UnityEngine;
using static DigiPhant.BirthdayShowcase;

namespace RoyalRiderModeling
{
    [RequireComponent(typeof(CastleGiftShop), typeof(EndingSequence))]
    public sealed class CastleBirthdayParty : MonoBehaviour
    {
        [SerializeField] Transform machine, tray;
        [SerializeField] Texture2D[] portraits;
        static readonly string[] Products = {"Satin bow tie","Mini teddy","Snow globe","Circus tent","Instant camera","Foldable phone"};
        static readonly string[] Poses = {"Left arm","Right arm","Both arms","Arms down · lean right","Both arms · lean left","Both arms · lean right"};
        readonly Texture2D[] guideIcons = new Texture2D[6];
        CastleGiftShop shop;
        EndingSequence ending;
        int dispensedShelf;
        float resultAt;
        bool replaying;
        string wish;
        ShowcaseLeaderboard.RunResult result;
        IReadOnlyList<ShowcaseLeaderboard.Entry> board;
        Vector2 scroll;

        void Awake()
        {
            string[] signs={"ArmLeft","ArmRight","ArmBoth","LeanRight","ArmBoth","ArmBoth"};
            for(int i=0;i<signs.Length;i++) guideIcons[i]=Resources.Load<Texture2D>("DigiPhantRhythm/Hands/"+signs[i]);
            shop=GetComponent<CastleGiftShop>();
            ending=GetComponent<EndingSequence>();
        }
        void OnEnable()
        {
            shop.Opened+=Open;
            shop.Dispensed+=Dispense;
            shop.Closed+=Close;
            shop.PresentationRequested+=Present;
            ShowcaseLeaderboard.ResultsReady+=Scores;
        }
        void OnDisable()
        {
            shop.Opened-=Open;
            shop.Dispensed-=Dispense;
            shop.Closed-=Close;
            shop.PresentationRequested-=Present;
            ShowcaseLeaderboard.ResultsReady-=Scores;
            StopAllCoroutines();
            Close();
            ending.EndGiftShot();
            wish=null;
        }
        TextMesh[] shelfLabels;
        internal void UpdateMachinePrices()
        {
            if (!machine || machine.childCount == 0) return;
            if (shelfLabels == null)
            {
                var cabinet = machine.GetChild(0).Find("Cabinet");
                if (!cabinet) return;
                var enamel = cabinet.Find("Ivory trim") ?? cabinet.Find("Warm porcelain enamel");
                shelfLabels = new TextMesh[6];
                for (int i=0; i<shelfLabels.Length; i++)
                {
                    var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    plate.name = "Shelf price plate";
                    Destroy(plate.GetComponent<Collider>());
                    plate.transform.SetParent(cabinet,false);
                    plate.transform.localPosition = new Vector3(-.790f,1.373f-.107f*i,.339f);
                    plate.transform.localScale = new Vector3(.066f,.037f,.002f);
                    if (enamel) plate.GetComponent<Renderer>().sharedMaterial = enamel.GetComponent<Renderer>().sharedMaterial;
                    var text = new GameObject("Diamond price").AddComponent<TextMesh>();
                    text.transform.SetParent(cabinet,false);
                    text.transform.localPosition = plate.transform.localPosition + Vector3.forward*.0025f;
                    text.transform.localRotation = Quaternion.Euler(0,180,0);
                    text.anchor = TextAnchor.MiddleCenter;
                    text.fontSize = 64;
                    text.characterSize = .004f;
                    text.color = new Color(.16f,.084f,.13f);
                    shelfLabels[i] = text;
                }
            }
            for (int i=0; i<shelfLabels.Length; i++) shelfLabels[i].text = shop.Shelves[i].price.ToString();
        }
        void Open()
        {
            UpdateMachinePrices();
            dispensedShelf=0;
        }
        Transform Gift(int shelf, float size)
        {
            var sample=machine.GetChild(0).Find("Gift"+shelf);
            var item=Instantiate(sample);
            item.name=Products[shelf-1];
            item.rotation=Quaternion.identity;
            var parts=item.GetComponentsInChildren<Renderer>();
            var bounds=parts[0].bounds;
            foreach(var part in parts) bounds.Encapsulate(part.bounds);
            item.localScale*=size/Mathf.Max(.001f,bounds.size.x,bounds.size.y,bounds.size.z);
            return item;
        }
        void Dispense(CastleGiftShop.Purchase p)
        {
            dispensedShelf=p.Shelf;
        }
        void Close()
        {
            dispensedShelf=0;
        }
        void LateUpdate()
        {
            if(result!=null && Time.unscaledTime>=resultAt) ending.showBuiltInResults=false;
        }
        void Present(IReadOnlyList<CastleGiftShop.Purchase> gifts, Action done) =>
            StartCoroutine(Give(gifts,done));

        IEnumerator Give(IReadOnlyList<CastleGiftShop.Purchase> gifts, Action done)
        {
            ending.BeginGiftShot();
            try
            {
                foreach(int player in new[]{2,3})
                {
                    var shelves=new List<int>();
                    foreach(var p in gifts) if(p.Player==player) shelves.Add(p.Shelf);
                    if(shelves.Count==0) continue;
                    var hand=shop.Giver(player);
                    var elephant=shop.Recipient;
                    var joints=hand.GetComponentsInChildren<Transform>();
                    Transform Joint(string name)=>Array.Find(joints,b=>b.name==name);
                    var shoulders=new[]{Joint("L Shoulder"),Joint("R Shoulder")};
                    var hooves=new[]{Joint("L Fore hoof"),Joint("R Fore hoof")};
                    var paws=elephant.GetComponentsInChildren<Transform>().Where(b=>b.name=="l_Paw" || b.name=="r_Paw").ToArray();
                    var giverPose=new Pose(hand.position,hand.rotation);
                    var elephantPose=new Pose(elephant.position,elephant.rotation);
                    var props=new List<Transform>();
                    try
                    {
                        Vector3 from=hand.position;
                        Vector3 receive=new Vector3(elephant.position.x,from.y,elephant.position.z);
                        Vector3 toward=Vector3.ProjectOnPlane(receive-from,Vector3.up).normalized;
                        Vector3 stop=from;
                        Vector3 focus=(stop+receive)*.5f+Vector3.up*.93f;
                        // Frame across the handoff from inside the hall, clear of the threshold and door leaves.
                        Vector3 side=Vector3.Cross(Vector3.up,toward);
                        if (Vector3.Dot(side,machine.transform.right)<0) side=-side;
                        Vector3 lens=focus+side*3.35f+Vector3.up*.43f;
                        float elapsed=0, duration=5.2f;
                        foreach(int shelf in shelves) props.Add(Gift(shelf,props.Count==0?.32f:.22f));
                        while(elapsed<duration)
                        {
                            float turn=EndingTurn(elapsed,duration);
                            Quaternion giverFacing=Quaternion.Slerp(giverPose.rotation,Quaternion.LookRotation(-toward),turn);
                            Quaternion receiverFacing=Quaternion.Slerp(elephantPose.rotation,Quaternion.LookRotation(-toward),turn);
                            Vector3 foot=from;
                            ending.PoseGiftActors(player,foot,-(giverFacing*Vector3.forward),0,receive,elapsed,receiverFacing);
                            ending.GiftShot(lens,focus,39,turn);
                            float pass=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.65f,3.05f,elapsed));
                            float offer=Mathf.Sin(Mathf.PI*Mathf.InverseLerp(1f,3.7f,elapsed));
                            for(int i=0;i<2;i++)
                            {
                                if(!shoulders[i] || !hooves[i]) continue;
                                Vector3 arm=hooves[i].position-shoulders[i].position;
                                Quaternion lift=Quaternion.FromToRotation(arm,arm+offer*(toward*.10f+Vector3.up*.16f));
                                shoulders[i].rotation=lift*shoulders[i].rotation;
                            }
                            // Offer on the camera-facing side of the trunk. Both characters support the gift at its base.
                            Vector3 start=hooves[0] && hooves[1]?NearHand(hooves,side)+toward*.07f+Vector3.up*.12f:
                                foot+toward*.32f+Vector3.up*.72f;
                            Vector3 end=paws.Length==2?NearHand(paws,side)-toward*.05f+Vector3.up*.14f:
                                receive-toward*.30f+Vector3.up*.67f;
                            for(int i=0;i<props.Count;i++)
                            {
                                float offset=(i-(props.Count-1)*.5f)*.20f;
                                props[i].position=Vector3.Lerp(start,end,pass)+(Vector3.up*.08f+side*.18f)*Mathf.Sin(pass*Mathf.PI)+Vector3.Cross(toward,Vector3.up)*offset;
                                Vector3 facing=Vector3.ProjectOnPlane(lens-props[i].position,Vector3.up);
                                props[i].rotation=Quaternion.LookRotation(facing)*Quaternion.Euler(0,8f*Mathf.Sin(elapsed*2+i),0);
                            }
                            wish=elapsed<1.3f?null:elapsed<3.35f?
                                (player==2?"Happy birthday, Phanny! This is for you.":"May all your birthday wishes come true, Phanny!"):
                                "Phanny: Thank you for celebrating with me!";
                            yield return null;
                            elapsed+=Time.unscaledDeltaTime;
                        }
                    }
                    finally
                    {
                        if(hand)hand.SetPositionAndRotation(giverPose.position,giverPose.rotation);
                        if(elephant)elephant.SetPositionAndRotation(elephantPose.position,elephantPose.rotation);
                        foreach(var item in props)if(item)Destroy(item.gameObject);
                    }
                }
            }
            finally { wish=null; ending.EndGiftShot(); done(); }
        }

        static float EndingTurn(float time,float duration) =>
            Mathf.SmoothStep(0,1,Mathf.Clamp01(time/.7f)) *
            Mathf.SmoothStep(0,1,Mathf.Clamp01((duration-time)/.65f));

        static Vector3 NearHand(Transform[] pair,Vector3 side)
        {
            Vector3 a=pair[0].position,b=pair[1].position;
            return Vector3.Dot(a-b,side)>0 ? Vector3.Lerp(b,a,.85f) : Vector3.Lerp(a,b,.85f);
        }

        void Scores(ShowcaseLeaderboard.RunResult run)
        {
            result=run;
            board=ShowcaseLeaderboard.GetLeaderboard();
            resultAt=Time.unscaledTime+3.5f;
        }
        void OnGUI()
        {
            bool ranking=result!=null && Time.unscaledTime>=resultAt;
            if(!ranking && !shop.IsOpen && wish==null) return;
            GUI.depth=-110;
            var old=GUI.matrix;
            if (shop.IsOpen)
            {
                GUI.depth=-20000;
                GUI.matrix=Matrix4x4.identity;
                FeltUI.Box(new Rect(0,0,Screen.width,Screen.height),new Color(.32f,.23f,.36f));
            }
            GUI.matrix=Canvas();
            if(ranking) DrawBoard();
            else if(shop.IsOpen) DrawShop();
            else
            {
                var rect=new Rect(180,500,640,58);
                FeltUI.Panel(rect,Paper,19);
                Words(rect,wish,23,true);
            }
            GUI.matrix=old;
        }
        void DrawShop()
        {
            FeltUI.Panel(new Rect(17,66,244,447),Paper,20);
            Words(new Rect(27,79,224,42),"Choose a shelf",27,true);
            Words(new Rect(27,124,224,35),"P2 or P3 · Hold for 1 second",16);
            for (int i=0; i<Poses.Length; i++)
            {
                float y=169+i*54;
                bool active=shop.CandidateShelf==i+1;
                FeltUI.Panel(new Rect(28,y,222,47),active?Mint:new Color(.96f,.88f,.80f),10,false);
                Words(new Rect(33,y+3,33,40),(i+1).ToString(),23,true);
                if(guideIcons[i]) GUI.DrawTexture(new Rect(62,y+3,39,40),guideIcons[i],ScaleMode.ScaleToFit);
                Words(new Rect(105,y+1,140,45),Poses[i],17,true);
            }
            FeltUI.Panel(new Rect(278,23,702,535),Paper,21);
            Words(new Rect(300,35,443,48),"Phanny’s Gift Machine",34,true);
            FeltUI.Box(new Rect(737,42,223,34),Mint,14);
            Words(new Rect(740,42,217,34),shop.Balance+" diamonds",19,true);
            float drop=shop.DispenseProgress;
            bool dispensing=dispensedShelf>0 && drop>0;
            for(int i=0;i<Products.Length;i++)
            {
                int shelf=i+1;
                var r=new Rect(300+(i%2)*328,98+(i/2)*110,315,98);
                bool selected=shop.CandidateShelf==shelf;
                bool confirmed=dispensing && shelf==dispensedShelf;
                bool affordable=shop.CanAfford(shelf);
                float pulse=confirmed?Mathf.Sin(Mathf.PI*Mathf.Clamp01(drop*2)):0;
                var card=new Rect(r.x-pulse*3,r.y-pulse*3,r.width+pulse*6,r.height+pulse*6);
                FeltUI.Panel(card,(selected||confirmed)?Mint:affordable?new Color(.97f,.84f,.86f):new Color(.86f,.83f,.82f),13,false);
                Words(new Rect(r.x+6,r.y+4,67,20),"Shelf "+shelf,15,true);
                float size=55+(selected?8*shop.HoldProgress:0)+9*pulse;
                if(portraits!=null && i<portraits.Length && portraits[i])
                    GUI.DrawTexture(new Rect(r.x+43-size/2,r.y+56-size/2,size,size),portraits[i],ScaleMode.ScaleToFit,true);
                Words(new Rect(r.x+80,r.y+15,r.width-90,33),Products[i],21,true);
                Words(new Rect(r.x+80,r.y+50,r.width-90,25),shop.Shelves[i].price+" diamonds",16);
                if(selected) FeltUI.Box(new Rect(r.x+10,r.yMax-7,(r.width-20)*shop.HoldProgress,4),new Color(.24f,.49f,.44f),2);
                if(affordable && !dispensing && GUI.Button(r,GUIContent.none,GUIStyle.none)) shop.BuyFromDesktop(shelf);
            }
            string hint=dispensing?"Gift selected  ·  "+Products[dispensedShelf-1]:
                shop.Purchases.Count>0?"Your gift is ready.": "Hold the matching pose, or click a gift.";
            FeltUI.Panel(new Rect(303,441,650,50),dispensing?Mint:new Color(.95f,.88f,.83f),14,false);
            Words(new Rect(309,441,640,50),hint,21,true);
            if(!dispensing && shop.ReadyToLeave && Button(new Rect(508,503,242,41),
                shop.Purchases.Count>0?"Give gifts now":"Continue the party",Mint)) shop.CloseShop();
        }
        void DrawBoard()
        {
            FeltUI.Panel(new Rect(190,37,620,506),Paper,24);
            Words(new Rect(202,55,596,43),Round==BatchSize?"Final team standings":"Team leaderboard",32,true);
            string team=Literal(result.teamName);
            Words(new Rect(216,107,568,35),team+"   ·   "+result.Score+" points   ·   Grade "+result.Grade,24,true);
            Words(new Rect(216,149,568,27),"Diamonds  "+result.diamondPoints+" / 500       Boss time  "+result.timePoints+" / 500",19);
            Words(new Rect(223,196,554,26),"Rank                 Team personal best                 Score",18,true);
            scroll=GUI.BeginScrollView(new Rect(225,231,550,201),scroll,new Rect(0,0,524,Mathf.Max(200,board.Count*38)));
            for(int i=0;i<board.Count;i++)
            {
                var entry=board[i];var row=new Rect(0,i*38,523,35);
                FeltUI.Box(row,string.Equals(entry.TeamName,result.teamName,StringComparison.OrdinalIgnoreCase)?Mint:new Color(.96f,.86f,.83f),7);
                Words(new Rect(5,row.y,51,35),entry.Rank.ToString(),18,true);
                Words(new Rect(62,row.y,355,35),Literal(entry.TeamName),19);
                Words(new Rect(423,row.y,90,35),entry.Run.Score+" · "+entry.Run.Grade,20,true);
            }
            GUI.EndScrollView();
            Words(new Rect(216,443,568,27),Round==BatchSize?"Five teams complete  ·  Start a new set":"Team "+Round+" of 5 complete",19);
            if(Button(new Rect(340,482,320,44),"Play Again",Rose)) NextTeam();
        }
        void NextTeam()
        {
            if(replaying || result==null || Time.unscaledTime<resultAt) return;
            replaying=true;
            Advance();
            ending.PlayAgainNow();
        }
        static string Literal(string s)=>s.Replace("<","‹").Replace(">","›");
    }
}
