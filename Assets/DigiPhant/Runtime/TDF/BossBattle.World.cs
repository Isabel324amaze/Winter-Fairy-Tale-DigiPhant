using UnityEngine;

namespace DigiPhant
{
// WFT: a showcase challenge played in the real scene (the mine's ore hall) instead of on its own stage. No stage camera,
// no render texture, no full-screen picture and no backdrop: the game's pieces stand at the layout's playOrigin (scaled
// by worldScale), the ride's own follow camera is taken over for the challenge (the locomotion stops steering it), the
// scene keeps its own lights and post effects, and only the HUD is drawn over it. The boss stays where it stands.
internal sealed partial class BossBattle
{
    bool inWorld;

    /// <summary>WFT: true while this battle is played in the real scene with the game's own camera (no stage camera,
    /// no render texture, no full-screen picture): L1's kitchen fight (World), the mine (inWorld) or the maze / puzzle on the main camera
    /// (worldView, BossBattle.WorldView.cs), or the castle's puzzle room on the ride's camera (OnGameCamera).
    /// Everything that asks "does the fight draw over the screen?" asks this.</summary>
    internal bool PlaysInWorld => World || inWorld || worldView || OnGameCamera;
    DigiPhantLocomotion worldRide;
    bool worldSavedFollow;
    float worldSavedFov, worldSavedNear;

    /// <summary>The ride's camera, the ride and the train (for the challenge's own shots).</summary>
    internal DigiPhantLocomotion WorldRide => worldRide;

    bool SetupWorldChallenge(ShowcaseStageLayout layout)
    {
        worldRide = FindAnyObjectByType<DigiPhantLocomotion>();
        var view = worldRide && worldRide.followCamera ? worldRide.followCamera : Camera.main;
        if (!view || !layout.playOrigin) return false;
        var stage = new GameObject("Showcase gameplay (in the scene)").transform;
        stage.SetParent(transform, false);
        var forward = Vector3.ProjectOnPlane(layout.playOrigin.forward, Vector3.up);
        stage.SetPositionAndRotation(layout.playOrigin.position + Vector3.up * .025f, Quaternion.LookRotation(forward));
        stage.localScale = Vector3.one * Mathf.Max(.05f, layout.worldScale);
        inWorld = true;
        cam = view;
        worldSavedFov = cam.fieldOfView;
        worldSavedNear = cam.nearClipPlane;
        cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, .08f);
        if (worldRide)
        {
            worldSavedFollow = worldRide.followElephant;
            worldRide.followElephant = false;   // the ride stops steering its camera until the challenge ends
        }
        title = "Amethyst Hunt";
        challenge = new ShowcaseMining(this, stage, layout);
        return true;
    }

    void EndWorldChallenge()
    {
        if (cam)
        {
            cam.fieldOfView = worldSavedFov;
            cam.nearClipPlane = worldSavedNear;
        }
        if (worldRide)
        {
            worldRide.followElephant = worldSavedFollow;
            if (worldSavedFollow) worldRide.UpdateRailCamera();
        }
        inWorld = false;
    }
}
}
