using UnityEngine;

namespace DigiPhant
{
    internal static class BossRideNotice
    {
        internal const float WarningSeconds = 2.8f;
        internal const float VictorySeconds = 3.5f;

        internal static void Draw(string bossId, bool victory, float age)
        {
            if (victory && bossId == "candle") return;
            if (Event.current.type != EventType.Repaint) return;
            // WFT: not over a story cutscene (the victory card of the giant used to show through Cut4's fade-in); the
            // cutscene starts from black, so the card goes while nothing is visible
            if (WinterFairyTale.WFT_CutscenePlayer.Current != null && WinterFairyTale.WFT_CutscenePlayer.Current.Playing) return;
            DrawArtwork(bossId,victory,age,victory ? VictorySeconds : WarningSeconds);
        }

        internal const float ForestCardSeconds = 2f;
        internal static void ForestFollowed(float age)
        {
            if (Event.current.type != EventType.Repaint) return;
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.identity;
            DrawArtwork("giant",true,age,ForestCardSeconds);
            GUI.matrix=matrix;
        }

        static void DrawArtwork(string bossId,bool victory,float age,float duration)
        {
            if (age < 0 || age >= duration) return;
            Prepare(bossId);
            var artwork = victory ? victoryArt : warningArt;
            if (!artwork) return;

            var safe = Screen.safeArea;
            float alpha = Mathf.SmoothStep(0,1,Mathf.Min(age/.28f,(duration-age)/.33f));
            float width = Mathf.Min(safe.width*(victory?.79f:.73f),safe.height*(victory?1.31f:1.68f));
            float height = width*artwork.height/artwork.width;
            float y = Screen.height-safe.yMax + (victory ? (safe.height-height)*.47f : safe.height*.91f-height);
            var box = new Rect(safe.center.x-width*.5f,y+(1-alpha)*16f,width,height);
            var prior = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -160; GUI.color = new Color(1,1,1,alpha);
            GUI.DrawTexture(box,artwork,ScaleMode.StretchToFill,true);
            GUI.color = prior; GUI.depth = depth;
        }

        static string loadedBoss;
        static Texture warningArt, victoryArt;
        static Material conversion;

        internal static void Prepare(string id)
        {
            if (loadedBoss==id) return;
            ReleaseImages();
            loadedBoss=id;
            warningArt=Load("Warning-"+id);victoryArt=Load("Victory-"+id);
        }

        static Texture Load(string name)
        {
            var source=Resources.Load<Texture2D>("BossNotices/"+name);
            if (!source || QualitySettings.activeColorSpace!=ColorSpace.Linear) return source;
            // IMGUI composites display values. Convert the authored sRGB fabric exactly as in the shop panel.
            if(!conversion)conversion=new Material(Resources.Load<Shader>("WaterShop/ShopColour")) {hideFlags=HideFlags.HideAndDontSave};
            var image=new RenderTexture(source.width,source.height,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear) {name=name,hideFlags=HideFlags.HideAndDontSave};
            var previous=RenderTexture.active;
            Graphics.Blit(source,image,conversion);
            RenderTexture.active=previous;
            return image;
        }

        static void ReleaseImages()
        {
            if(warningArt is RenderTexture w) Object.Destroy(w);
            if(victoryArt is RenderTexture v) Object.Destroy(v);
            warningArt=null;victoryArt=null;loadedBoss=null;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            ReleaseImages();
            if(conversion) Object.Destroy(conversion);
            conversion=null;
        }
    }
}
