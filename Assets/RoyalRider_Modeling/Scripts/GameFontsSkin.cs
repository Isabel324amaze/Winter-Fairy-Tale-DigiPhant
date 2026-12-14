using UnityEngine;

namespace RoyalRiderModeling
{
    // Puts Cormorant Garamond Bold on the default game GUI skin, so IMGUI text that does not pick a font itself
    // (control hints and buttons of the ride HUD, which lives in the teammates' DigiPhant files we keep unchanged)
    // uses the game's body font too. Styles that set their own font (the ending's title) are not affected.
    // Created automatically in every scene; the skin's original font is put back when Play mode ends.
    public class GameFontsSkin : MonoBehaviour
    {
        GUISkin skin;
        Font original;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (FindAnyObjectByType<GameFontsSkin>() != null || GameFonts.BodyBold == null) return;
            var go = new GameObject("RRM Game Fonts") { hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<GameFontsSkin>();
        }

        void OnGUI()
        {
            if (skin != null) return;
            skin = GUI.skin;
            original = skin.font;
            skin.font = GameFonts.BodyBold;
        }

        void OnDisable()
        {
            if (skin != null) skin.font = original;
            skin = null;
        }
    }
}
