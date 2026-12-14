using UnityEngine;
using WinterFairyTale;
using RoyalRiderModeling;
using UnityEngine.Rendering.Universal;

namespace DigiPhant
{
    // All atlas coordinates are in pixels from the top left of the supplied shop artwork.
    internal sealed class WaterShopPanel
    {
        readonly Texture art;
        readonly RenderTexture linearArt;

        public WaterShopPanel()
        {
            var source = Resources.Load<Texture2D>("WaterShop/Shopfront");
            art = source;
            if (QualitySettings.activeColorSpace != ColorSpace.Linear) return;

            // IMGUI displays authored sRGB colour values directly. Supply a linear copy on the linear Game view.
            linearArt = new RenderTexture(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            linearArt.name = "Water shop artwork";
            var previous = RenderTexture.active;
            var conversion = new Material(Resources.Load<Shader>("WaterShop/ShopColour"));
            Graphics.Blit(source, linearArt, conversion);
            Object.Destroy(conversion);
            RenderTexture.active = previous;
            art = linearArt;
        }

        public void Dispose()
        {
            if (linearArt) Object.Destroy(linearArt);
            if (previewRig) Object.Destroy(previewRig);
            if (bucketView) { bucketView.Release(); Object.Destroy(bucketView); }
        }
        static readonly Rect frame=new Rect(487,90,920,755);
        static readonly Rect[] goods={
            new Rect(586,213,356,261),new Rect(957,213,352,261),
            new Rect(586,487,356,316),new Rect(957,487,352,316)
        };
        static readonly Vector2[] tags={new Vector2(746,444),new Vector2(1132,444),new Vector2(746,777),new Vector2(1132,777)};
        static readonly Color ink=new Color(.29f,.10f,.28f);


        int soldShelf = -1, gained, waterBefore;
        readonly int[] prices = new int[4];
        GameObject previewRig;
        Transform buckets;
        RenderTexture bucketView;
        Camera bucketCamera;

        public void Open()
        {


            soldShelf = -1;
            gained = 0;
            if (bucketCamera) bucketCamera.enabled = false;
            waterBefore = DiamondCollection.StoredLitres;
            for (int i = 0; i < goods.Length; i++)
                prices[i] = DiamondCollection.ShelfPrice(i);
            if (!previewRig) PrepareBucketView();
        }

        void PrepareBucketView()
        {
            var model = Resources.Load<GameObject>("WaterShop/Buckets");
            if (!model) return;
            previewRig = new GameObject("Shop product view");
            previewRig.transform.position = new Vector3(0, -2500, 0);
            buckets = Object.Instantiate(model, previewRig.transform, false).transform;
            var eye = new GameObject("Product camera");
            eye.transform.SetParent(previewRig.transform, false);
            eye.transform.localPosition = new Vector3(0, .46f, 2.4f);
            eye.transform.LookAt(previewRig.transform);
            bucketCamera = eye.AddComponent<Camera>();
            bucketCamera.enabled = false;
            bucketCamera.clearFlags = CameraClearFlags.SolidColor;
            bucketCamera.backgroundColor = Color.clear;
            bucketCamera.orthographic = true;
            bucketCamera.orthographicSize = .70f;
            bucketCamera.nearClipPlane = .05f;
            bucketCamera.farClipPlane = 4;
            bucketCamera.allowHDR = false;
            bucketCamera.GetUniversalAdditionalCameraData().renderPostProcessing = false;
            bucketView = new RenderTexture(384,384,24,RenderTextureFormat.ARGB32);
            bucketCamera.targetTexture = bucketView;
        }

        public void Sold(int shelf, int litres)
        {
            soldShelf = shelf;
            gained = litres;
            if (!buckets) return;
            foreach (Transform child in buckets) child.gameObject.SetActive(child.name == "Shelf" + (shelf+1));
            bucketCamera.depth = -50;
            bucketCamera.enabled = true;
        }

        public void UpdateDelivery(float t, bool dispensing)
        {
            if (!bucketCamera) return;
            bucketCamera.enabled = dispensing;
            if (dispensing)
                buckets.localRotation = Quaternion.Euler(0,Mathf.Lerp(-42,22,Mathf.SmoothStep(0,1,t)),8*Mathf.Sin(t*Mathf.PI*2));
        }

        void Art(Rect dest,Rect source)
        {
            GUI.DrawTextureWithTexCoords(dest,art,new Rect(source.x/1672f,1-source.yMax/941f,
                source.width/1672f,source.height/941f));
        }

        void DrawBalance()
        {
            // Keep the illustrated word, gem, outline and stitched ends; replace the printed example balance.
            Art(new Rect(1248,135,51,35), new Rect(1294,135,4,35));
            Label(new Rect(1245,121,57,62), DiamondCollection.Available.ToString(), 32);
        }

        void DrawPrice(Vector2 center, int price)
        {
            // Covers the price printed in the shop art; the printed "4" reaches 45 px right of the centre.
            var paper = new Rect(center.x-44,center.y-17,96,34);
            Art(paper,new Rect(792,428,5,31));
            Art(new Rect(paper.x+5,center.y-13,32,26),new Rect(724,428,39,31));
            Label(new Rect(center.x-8,center.y-24,52,48),price.ToString(),32);
        }



        static void Label(Rect r,string text,int size)
        {
            var style=GameFonts.BodyStyle(GUI.skin.label,size,true);
            style.alignment=TextAnchor.MiddleCenter;style.padding=new RectOffset();style.normal.textColor=ink;
            GUI.Label(r,text,style);
        }

        public void Draw(RideWaterShop shop,float opacity,bool interactive)
        {
            var e=Event.current;
            if (interactive && e.type==EventType.KeyDown && e.keyCode==KeyCode.Escape){shop.LeaveShop();e.Use();return;}
            var old=GUI.matrix;int depth=GUI.depth;GUI.depth=-100;
            Color tint=GUI.color;
            GUI.color=new Color(tint.r,tint.g,tint.b,tint.a*opacity);
            // Fit beside the player-tracking panel when it is open (like the battle and the felt UI), so the tank
            // plate at the top left is not hidden under it.
            float inset=DigiPhantController.VisibleSidebar;
            float scale=Mathf.Min((Screen.width-inset)/1672f,Screen.height/941f);
            float x=inset+(Screen.width-inset-1672*scale)*.5f;
            float y=(Screen.height-941*scale)*.5f;
            float right=Screen.width-(x+1672*scale);
            if (x>.01f) GUI.DrawTexture(new Rect(0,0,x,Screen.height),Texture2D.blackTexture);
            if (right>.01f) GUI.DrawTexture(new Rect(Screen.width-right,0,right,Screen.height),Texture2D.blackTexture);
            if (y>.01f)
            {
                GUI.DrawTexture(new Rect(0,0,Screen.width,y),Texture2D.blackTexture);
                GUI.DrawTexture(new Rect(0,Screen.height-y,Screen.width,y),Texture2D.blackTexture);
            }
            GUI.matrix=Matrix4x4.TRS(new Vector3(x,y,0),Quaternion.identity,new Vector3(scale,scale,1));
            var picture=new Rect(0,0,1672,941);
            Art(picture,picture);
            DrawBalance();
            int held = shop.Candidate - 1;
            for(int i=0;i<goods.Length;i++)
            {
                Rect item = goods[i];
                bool paid = soldShelf == i;
                bool selected = paid || held == i;
                bool affordable = shop.Transferring || soldShelf >= 0 || DiamondCollection.Available >= prices[i];
                if (selected)
                    GUI.DrawTexture(item, Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,
                        affordable ? new Color(1,.87f,.52f) : new Color(.82f,.48f,.50f), paid ? 7 : 4,24);
                var tag = new Rect(item.x+16,item.y+6,150,37);
                Plate(tag, affordable ? new Color(.30f,.18f,.36f,.96f) : new Color(.39f,.35f,.42f,.93f));
                Caption(tag,$"#{i+1}   {DiamondCollection.BucketLitres(i)} L",24);
                DrawPrice(tags[i], prices[i]);
                if (!affordable)
                    CaptionOnPlate(new Rect(item.center.x-95,item.center.y+19,190,36),"More diamonds needed",19);
                if (held == i && interactive && affordable)
                {
                    var bar = new Rect(tag.x,tag.yMax+3,tag.width*shop.HoldProgress,5);
                    Plate(bar,new Color(.98f,.84f,.35f));
                }

            }
            if(interactive && GUI.Button(new Rect(1322,113,72,81),GUIContent.none,GUIStyle.none)) shop.LeaveShop();
            int shownWater = DiamondCollection.StoredLitres;
            if (soldShelf >= 0)
            {
                float t = shop.DispenseProgress;
                shownWater = waterBefore + Mathf.RoundToInt(gained * Mathf.SmoothStep(0,1,t));
                DrawDelivery(t);
            }
            var tank = new Rect(25,58,410,90);
            Plate(tank,new Color(.22f,.15f,.29f,.93f));
            Caption(new Rect(tank.x,tank.y,tank.width,51),$"Tank   {shownWater} L     /     Boss   {shop.RequiredLitres} L",24);
            var gauge = new Rect(tank.x+20,tank.y+59,tank.width-40,12);
            Plate(gauge,new Color(.42f,.34f,.48f));
            float scaleLitres = Mathf.Max(shop.RequiredLitres, waterBefore + Mathf.Max(gained, DiamondCollection.BucketLitres(3)));
            gauge.width *= Mathf.Clamp01(shownWater/scaleLitres);
            if (gauge.width > 0) Plate(gauge,new Color(.45f,.87f,.88f));
            string hint;
            if (soldShelf >= 0)
                hint = $"Shelf {soldShelf+1} dispensed   ·   +{gained} L";
            else if (held >= 0 && prices[held] > DiamondCollection.Available)
                hint = $"Detected {held+1}   ·   Choose a shelf within your diamond balance";
            else if (held >= 0)
                hint = $"Detected {held+1}   ·   Hold to buy shelf {held+1}";
            else if (shop.Transferring)
                hint = "Departing";
            else if (shop.WaitingForAnotherShelf)
                hint = "Leaving shortly  ·  Two or more together: choose a shelf to add a bucket";
            else
                hint = "Two or more, same move, hold 1 s:  left arm 1  ·  right arm 2  ·  both arms 3  ·  lean right 4";
            CaptionOnPlate(new Rect(frame.x,frame.yMax+8,frame.width,47),hint,24);
            GUI.color=tint;GUI.matrix=old;GUI.depth=depth;
        }

        static void Plate(Rect rect, Color color) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill,true,0,color,0,12);

        static void Caption(Rect rect, string value, int size)
        {
            var style = GameFonts.BodyStyle(GUI.skin.label,size,true);
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = Color.white;
            // One line only: a caption that is wider than its plate is shrunk to fit instead of wrapping onto a
            // second line that the plate cuts off.
            style.wordWrap = false;
            float room = rect.width - 24;
            float wide = style.CalcSize(new GUIContent(value)).x;
            if (wide > room) style.fontSize = Mathf.Max(12, Mathf.FloorToInt(size * room / wide));
            GUI.Label(rect,value,style);
        }

        static void CaptionOnPlate(Rect rect, string value, int size)
        {
            Plate(rect,new Color(.32f,.17f,.33f,.95f));
            Caption(rect,value,size);
        }

        void DrawDelivery(float t)
        {
            if (!bucketCamera) return;
            var source = goods[soldShelf].center;
            float lift = Mathf.SmoothStep(0,1,Mathf.Clamp01(t/.72f));
            Vector2 center = Vector2.Lerp(source,new Vector2(231,380),lift);
            center.y -= 76 * Mathf.Sin(lift*Mathf.PI);
            float side = Mathf.Lerp(110,295,lift);
            GUI.DrawTexture(new Rect(center.x-side/2,center.y-side/2,side,side),bucketView,ScaleMode.ScaleToFit,true);
        }

        public static void DrawInventory(int required)
        {
            if (WinterFairyTale.WFT_CutscenePlayer.ForestBoarding) return;
            var r=new Rect(Screen.width*.5f-152,12,304,36);
            CaptionOnPlate(r,$"Tank  {DiamondCollection.StoredLitres} L     ·     Boss  {required} L",16);
        }
    }
}
