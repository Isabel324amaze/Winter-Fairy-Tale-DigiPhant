// WFT: a showcase challenge whose ShowcaseStageLayout has playInWorld is played in the real scene with the scene's own
// main camera: no "Showcase camera", no RenderTexture and no full-screen picture over the game. The challenge still
// poses host.cam in its Step(); the pose (and FOV / clip planes) it leaves after each Tick is put back right before the
// frame renders, so whatever drives the main camera during the ride cannot fight it. Everything changed on the main
// camera is restored when the fight ends.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DigiPhant
{
internal sealed partial class BossBattle
{
    bool worldView;
    Vector3 worldPos;
    Quaternion worldRot;
    float worldFov, worldNear, worldFar;
    bool worldPosed;
    (Vector3 pos, Quaternion rot, float fov, float near, float far, Rect rect, bool depth, int mask) savedMain;
    readonly System.Collections.Generic.HashSet<Transform> mainChildren = new();

    /// <summary>The camera for a showcase challenge: the scene's main camera when the layout plays in the world.</summary>
    bool UseWorldCamera(ShowcaseStageLayout layout)
    {
        if (!layout || !layout.playInWorld) return false;
        var main = Camera.main;
        if (!main) return false;
        worldView = true;
        cam = main;
        var data = main.GetUniversalAdditionalCameraData();
        var t = main.transform;
        savedMain = (t.position, t.rotation, main.fieldOfView, main.nearClipPlane, main.farClipPlane, main.rect, data.requiresDepthTexture, main.cullingMask);
        main.cullingMask &= ~(1 << 30);   // the old full-screen stages draw on layer 30: never in the world picture
        mainChildren.Clear();
        foreach (Transform c in main.transform) mainChildren.Add(c);
        RenderPipelineManager.beginContextRendering += ApplyWorldPose;
        return true;
    }

    /// <summary>After the challenge's Tick: the pose it wants for this frame.</summary>
    void RecordWorldPose()
    {
        if (!worldView || !cam) return;
        var t = cam.transform;
        worldPos = t.position; worldRot = t.rotation;
        worldFov = cam.fieldOfView; worldNear = cam.nearClipPlane; worldFar = cam.farClipPlane;
        worldPosed = true;
        cam.rect = WorldRect();
    }

    void ApplyWorldPose(ScriptableRenderContext context, System.Collections.Generic.List<Camera> cameras)
    {
        if (!worldView || !worldPosed || !cam) return;
        cam.transform.SetPositionAndRotation(worldPos, worldRot);
        cam.fieldOfView = worldFov;
        cam.nearClipPlane = worldNear;
        cam.farClipPlane = worldFar;
    }

    /// <summary>The same fit OnGUI uses for the HUD (beside the player-tracking panel when it is open), as a viewport rect.</summary>
    Rect WorldRect()
    {
        float inset = DigiPhantController.VisibleSidebar;
        float scale = Mathf.Min((Screen.width - inset) / W, Screen.height / (float)H);
        float w = W * scale, h = H * scale;
        float x = inset + (Screen.width - inset - w) / 2, y = (Screen.height - h) / 2;
        return new Rect(x / Screen.width, y / Screen.height, w / Screen.width, h / Screen.height);
    }

    /// <summary>Black bars round the world picture (where the full-screen fight used to draw black).</summary>
    void DrawWorldBars()
    {
        var r = WorldRect();
        float x0 = r.x * Screen.width, x1 = (r.x + r.width) * Screen.width;
        float y0 = (1f - r.y - r.height) * Screen.height, y1 = (1f - r.y) * Screen.height;
        if (x0 > .5f) Fill(new Rect(0, 0, x0, Screen.height), Color.black);
        if (x1 < Screen.width - .5f) Fill(new Rect(x1, 0, Screen.width - x1, Screen.height), Color.black);
        if (y0 > .5f) Fill(new Rect(x0, 0, x1 - x0, y0), Color.black);
        if (y1 < Screen.height - .5f) Fill(new Rect(x0, y1, x1 - x0, Screen.height - y1), Color.black);
    }

    void EndWorldView()
    {
        if (!worldView) return;
        worldView = false;
        RenderPipelineManager.beginContextRendering -= ApplyWorldPose;
        if (!cam) return;
        // what the challenge hung on the camera (the maze's mist veil) goes with the fight: its material is gone
        var extra = new System.Collections.Generic.List<GameObject>();
        foreach (Transform c in cam.transform) if (!mainChildren.Contains(c)) extra.Add(c.gameObject);
        foreach (var g in extra) Destroy(g);
        cam.transform.SetPositionAndRotation(savedMain.pos, savedMain.rot);
        cam.fieldOfView = savedMain.fov;
        cam.nearClipPlane = savedMain.near;
        cam.farClipPlane = savedMain.far;
        cam.rect = savedMain.rect;
        cam.cullingMask = savedMain.mask;
        cam.GetUniversalAdditionalCameraData().requiresDepthTexture = savedMain.depth;
        cam = null;
    }
}
}
