using RoyalRiderModeling;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    internal static class RidePickupCounter
    {
        static Texture2D diamond;
        static GUIStyle countStyle, labelStyle;
        static int previous = -1, previousTotal=-1;
        static string number;

        internal static void Draw(Rect box, string turn)
        {
            if (!diamond) diamond=Resources.Load<Texture2D>("DigiPhantRhythm/Hands/Diamond");
            if (countStyle==null)
            {
                countStyle=new GUIStyle(GUI.skin.label) { font=GameFonts.BodyBold, alignment=TextAnchor.MiddleLeft, padding=new RectOffset() };
                labelStyle=new GUIStyle(countStyle);
            }
            // The counter and the action labels share the same IMGUI group.
            // Draw a light wash before the notes and tint only their lettering.
            if (box.y == 0 && box.x > 0)
                GUI.DrawTexture(new Rect(0,0,box.x,box.height),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.94f,.89f,.62f),0,8);
            GUI.contentColor = Color.black;
            int collected=DiamondCollection.Collected;
            int total=DiamondCollection.RouteTotal;
            if (previous!=collected || previousTotal!=total) { previous=collected; previousTotal=total; number=collected+" / "+total; }
            float unit=Mathf.Min(box.width/130f,box.height/84f);
            float x=box.x+8*unit, y=box.center.y;
            bool hasWater = DiamondCollection.WaterBuckets > 0;
            float shift=turn==null && !hasWater ? 6*unit : -5*unit;
            GUI.DrawTexture(box,Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,new Color(1,.94f,.86f,.86f),0,10);
            GUI.DrawTexture(new Rect(x-1*unit,y-16*unit+shift,27*unit,27*unit),diamond,ScaleMode.ScaleToFit);   // a little larger
            countStyle.fontSize=Mathf.Max(13,Mathf.RoundToInt(26*unit));
            labelStyle.fontSize=Mathf.Max(10,Mathf.RoundToInt(15*unit));
            while (countStyle.fontSize>10 && countStyle.CalcSize(new GUIContent(number)).x>box.width-37*unit) countStyle.fontSize--;
            Label(new Rect(x+28*unit,y-31*unit+shift,box.width-37*unit,46*unit),number,countStyle);
            if (hasWater)
                Label(new Rect(x,box.yMax-21*unit,box.width,20*unit),$"Water  {DiamondCollection.StoredLitres} L",labelStyle);
            if(turn!=null) Label(new Rect(x+3*unit,y+(hasWater?3:12)*unit+shift,box.width-10*unit,18*unit),turn,labelStyle);
        }

        static void Label(Rect box,string text,GUIStyle style)
        {
            style.normal.textColor=Color.black;GUI.Label(box,text,style);
        }
    }
}
