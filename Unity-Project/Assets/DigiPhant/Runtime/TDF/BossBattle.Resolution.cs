using UnityEngine;

namespace DigiPhant
{
// TDF: the fight camera renders at the size the fight is drawn on screen, not at the fixed 1152 x 648 layout size.
// The HUD still lays out in 1152 x 648 units (GUI.matrix scales it), only the camera picture gains pixels.
// The texture is rebuilt when the window or the tracking sidebar changes size, and uses MSAA like the main camera.
internal sealed partial class BossBattle
{
    const int MaxFightWidth = 3840;

    // Same fit as OnGUI: beside the player-tracking panel when it is open.
    void FitScreenToDisplay()
    {
        if (!cam || PlaysInWorld) return;                              // WFT: a challenge played in the real scene draws no picture of its own
        float inset = DigiPhantController.VisibleSidebar;
        float scale = Mathf.Min((Screen.width - inset) / W, Screen.height / (float)H);
        float s = Mathf.Clamp(scale, 1f, MaxFightWidth / (float)W);
        int w = Mathf.RoundToInt(W * s), h = Mathf.RoundToInt(H * s);
        int msaa = Mathf.Max(1, QualitySettings.antiAliasing);
        bool mine = challenge is ShowcaseMining;
        var format = mine && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf)
            ? RenderTextureFormat.ARGBHalf : RenderTextureFormat.ARGB32;
        var readWrite = mine && format == RenderTextureFormat.ARGB32 ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear;
        if (screen && screen.format == format && (!mine || format != RenderTextureFormat.ARGB32 || screen.sRGB || QualitySettings.activeColorSpace == ColorSpace.Gamma) && screen.width == w && screen.height == h && screen.antiAliasing == msaa) return;
        var old = screen;
        screen = Own(new RenderTexture(w, h, 24, format, readWrite)
                     { name = "Boss fight camera", antiAliasing = msaa });
        screen.Create();
        cam.targetTexture = screen;
        if (old)
        {
            owned.Remove(old);
            old.Release();
            Destroy(old);
        }
    }
}
}
