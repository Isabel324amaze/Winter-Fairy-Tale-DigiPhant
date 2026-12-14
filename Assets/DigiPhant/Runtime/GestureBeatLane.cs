using UnityEngine;
using RoyalRiderModeling;

namespace DigiPhant
{
    // Transparent line drawings share the ink and mint cuffs of the reference gestures.
    internal sealed class GestureBeatLane
    {
        // Large-movement version: the Up cue is both arms, Left and Right are the player's own left and right arm.
        static readonly string[] Names={"","Both arms","","Left arm","Right arm","Fist","Open"};
        static readonly string[] Pictures={"","ArmBoth","","ArmLeft","ArmRight","Fist","Open"};
        static readonly Color Ink=new(.16f,.09f,.23f), Ivory=new(1f,.95f,.85f), Gold=new(1f,.80f,.34f);
        readonly Texture[] hands=new Texture[Names.Length];
        readonly Texture2D wash, strikeRing;
        readonly Texture2D[] badges = new Texture2D[Names.Length];
        static readonly Color[] Fabrics = { default, new(.79f,.88f,.96f), default,
            new(.74f,.88f,.79f), new(.97f,.80f,.75f), new(.97f,.84f,.69f), new(.88f,.80f,.92f) };
        int lastInputMask = -1;
        string detection;
        GUIStyle type;
        float left,top,width,unit,height,hit,baseline,scale;
        internal GestureBeatLane()
        {
            var conversion=QualitySettings.activeColorSpace==ColorSpace.Linear ? new Material(Resources.Load<Shader>("WaterShop/ShopColour")) : null;
            for(int i=1;i<Names.Length;i++)
            {
                if(Names[i].Length==0)continue;
                badges[i] = MakeCircle(Fabrics[i], false);
                var portrait=Resources.Load<Texture2D>("DigiPhantRhythm/Hands/"+Pictures[i]);
                hands[i]=portrait;
                if(!conversion || !portrait)continue;
                var rt=new RenderTexture(portrait.width,portrait.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear);
                var previous=RenderTexture.active;Graphics.Blit(portrait,rt,conversion);RenderTexture.active=previous;
                hands[i]=rt;
            }
            if(conversion) Object.Destroy(conversion);
            strikeRing = MakeCircle(Gold, true);
            const int w=768,h=96;
            wash=new Texture2D(w,h,TextureFormat.RGBA32,false){wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            var pixels=new Color32[w*h];
            for(int y=0;y<h;y++)for(int x=0;x<w;x++)
            {
                float u=x/(float)(w-1);
                float wave=1.3f*Mathf.Sin(8*u)+.65f*Mathf.Sin(19*u);
                float cap=Mathf.Max(0,12-Mathf.Min(x,w-1-x));
                float inset=3+cap*cap*.105f;
                float edge=Mathf.Min(y-inset-wave,h-1-y-inset+wave);
                float coverage=Mathf.Clamp01(edge+.5f);
                var colour=Color.Lerp(new Color(.235f,.145f,.235f,.52f),new Color(.135f,.106f,.205f,.57f),y/(float)h);
                if(edge<1.3f)colour=new Color(.91f,.72f,.65f,.72f);
                if(Mathf.Abs(edge-4.5f)<.65f && x%11<6)colour=new Color(1,.88f,.76f,.40f);
                colour.a*=coverage;pixels[y*w+x]=colour;
            }
            wash.SetPixels32(pixels);wash.Apply(false,true);
        }
        // Bake the fabric rim and its running stitch once, at twice display resolution.
        static Texture2D MakeCircle(Color fabric, bool ring)
        {
            const int size = 160;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
                { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + .5f - size / 2f, dy = y + .5f - size / 2f;
                float angle = Mathf.Atan2(dy, dx);
                float inset = 77f + .45f * Mathf.Sin(5 * angle) - Mathf.Sqrt(dx * dx + dy * dy);
                Color colour;
                if (ring) colour = inset < 2 ? Ivory : Gold;
                else if (inset < 1.6f) colour = Ink;
                else if (inset < 5f) colour = Ivory;
                else colour = Mathf.Abs(inset - 9f) < 1.25f && Mathf.Cos(angle * 32) > -.28f
                    ? Color.Lerp(fabric, Ink, .54f) : fabric;
                colour.a = Mathf.Clamp01(inset + .5f) * (ring ? Mathf.Clamp01(5.5f - inset) : .98f);
                pixels[y * size + x] = colour;
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            return texture;
        }

        string DetectedText(int mask)
        {
            if (mask == lastInputMask) return detection;
            lastInputMask = mask;
            string actions = "";
            for (int i = 1; i < Names.Length; i++)
                if (Names[i].Length > 0 && (mask & (1 << (i - 1))) != 0)
                    actions += (actions.Length == 0 ? "" : " + ") + Names[i];
            detection = "Detected: " + (actions.Length == 0 ? "—" : actions);
            return detection;
        }

        internal void Dispose()
        {
            foreach(var hand in hands)if(hand is RenderTexture rt)Object.Destroy(rt);
            foreach (var badge in badges) if (badge) Object.Destroy(badge);
            Object.Destroy(strikeRing);
            Object.Destroy(wash);
        }
        internal static float Height => Mathf.Clamp(Screen.height*.143f,67,130);
        internal void Begin(float inspectorWidth,float beat,float timeToCue,int inputMask,string turn)
        {
            var safe=Screen.safeArea;
            left=Mathf.Max(safe.x,inspectorWidth)+5;top=Screen.height-safe.yMax+5;
            width=Mathf.Max(64,safe.xMax-left-6);height=Height;
            unit=Mathf.Min(height/102,width/620);
            hit=Mathf.Clamp(width*.19f,191*unit,201*unit);baseline=height*.43f;
            float counterWidth=Mathf.Min(width*.19f,120*unit);
            GUI.BeginGroup(new Rect(left,top,width,height));
            GUI.DrawTexture(new Rect(0,0,width,height),wash);
            float divider=width-counterWidth-6*unit;
            RidePickupCounter.Draw(new Rect(divider+4*unit,0,counterWidth,height),turn);
            for(float y=height*.21f;y<height*.80f;y+=8*unit)
                Line(new Vector2(divider,y),new Vector2(divider,y+3*unit),1.2f*unit,WithAlpha(Ivory,.53f));
            width=divider-4*unit;
            GUI.BeginGroup(new Rect(0,0,width,height));
            scale=(width-hit-20*unit)/(beat*13);
            float end=width-9*unit;
            Line(new Vector2(hit-29*unit,baseline+1),new Vector2(end,baseline+1),1.5f,WithAlpha(Ink,.33f));
            Line(new Vector2(hit-29*unit,baseline),new Vector2(end,baseline),1.2f,WithAlpha(Ivory,.67f));
            float tick=beat*scale;
            for(float x=hit+Mathf.Repeat(timeToCue*scale,tick);x<end;x+=tick)
                Diamond(x,baseline,3.1f*unit,WithAlpha(Ivory,.65f));
            Text(new Rect(0,baseline-21*unit,hit-45*unit,23*unit),"Elephant",15*unit);
            Text(new Rect(0,baseline,hit-45*unit,26*unit),DetectedText(inputMask),17*unit);
            float targetSize = 81*unit;
            GUI.DrawTexture(new Rect(hit-targetSize/2,baseline-targetSize/2,targetSize,targetSize),strikeRing);
        }
        internal bool DrawNote(int action,float seconds,bool focused,bool waiting,bool buffered,bool keyboard)
        {
            float x=hit+seconds*scale;
            if(x>width+55*unit)return false;
            if(x<hit-41*unit || !hands[action])return true;
            float opacity=Mathf.Clamp01((x-hit+38*unit)/(35*unit))*Mathf.Clamp01((width+12*unit-x)/(36*unit));
            float pulse=waiting?1+.033f*Mathf.Sin(Time.unscaledTime*4.5f):1;
            float size=(focused?70:65)*unit*pulse;
            var prior=GUI.color;
            var badge=new Rect(x-size/2,baseline-size/2,size,size);
            GUI.color=new Color(1,1,1,opacity);
            GUI.DrawTexture(badge,badges[action]);
            float handSize=size*.87f;
            GUI.DrawTexture(new Rect(x-handSize/2,baseline-handSize/2,handSize,handSize),hands[action]);
            float labelY=baseline+31*unit;
            string name=keyboard && action>=5?(action==5?"Fist · 1":"Open · 2"):Names[action];
            Text(new Rect(x-45*unit,labelY,90*unit,22*unit),name,17*unit);
            if(buffered)Diamond(x+size*.39f,baseline-size*.35f,8*unit,Gold);
            GUI.color=prior;return true;
        }
        internal void End(float hitAge)
        {
            if(hitAge>=0 && hitAge<.48f){
                float t=hitAge/.48f;
                Vector2 check=new Vector2(hit+31*unit,baseline-(20+10*t)*unit);
                var glow=WithAlpha(Gold,1-t*t);
                Line(check+new Vector2(-6,0)*unit,check+new Vector2(-1,5)*unit,3.6f*unit,glow);
                Line(check+new Vector2(-1,5)*unit,check+new Vector2(9,-7)*unit,3.6f*unit,glow);
                for(int i=0;i<9;i++){
                    float angle=(i*40+13)*Mathf.Deg2Rad;
                    var ray=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                    var a=new Vector2(hit,baseline)+ray*((27+24*t)*unit);
                    Line(a,a+ray*((11-6*t)*unit),2.7f*unit,WithAlpha(Gold,1-t));
                    if(i%2==0)Diamond(a.x+ray.x*15*unit,a.y+ray.y*15*unit,(7-4*t)*unit,WithAlpha(Ivory,1-t));
                }
            }
            GUI.EndGroup();
            GUI.EndGroup();
        }
        static Color WithAlpha(Color c,float alpha){c.a=alpha;return c;}
        static void Diamond(float x,float y,float size,Color c)
        {
            var h=size*.5f;Line(new Vector2(x-h*.7f,y-h*.7f),new Vector2(x+h*.7f,y+h*.7f),size,c);
        }
        static void Line(Vector2 a,Vector2 b,float thickness,Color colour)
        {
            Vector2 v=b-a;var matrix=GUI.matrix;var prior=GUI.color;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(v.y,v.x)*Mathf.Rad2Deg,a);GUI.color=colour;
            GUI.DrawTexture(new Rect(a.x,a.y-thickness*.5f,v.magnitude,thickness),Texture2D.whiteTexture);
            GUI.color=prior;GUI.matrix=matrix;
        }
        void Text(Rect box,string value,float fontSize)
        {
            if(type==null)type=new GUIStyle(GUI.skin.label){font=GameFonts.BodyBold,alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),clipping=TextClipping.Overflow};
            type.fontSize=Mathf.Max(10,Mathf.RoundToInt(fontSize));
            box.y+=unit;type.normal.textColor=WithAlpha(Ink,.90f);GUI.Label(box,value,type);
            box.y-=unit;type.normal.textColor=Ivory;GUI.Label(box,value,type);
        }
    }
}
