using DigiPhant;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.Playables;

namespace RoyalRiderModeling
{
    // Hands the game camera from the ride to a cutscene (intro / ending) and back - without changing any DigiPhant file.
    //
    // During the ride the teammates' DigiPhantLocomotion moves its followCamera every frame (rear-coach follow cam).
    // Every one of those writes is gated by its public bool followElephant, so:
    //   Begin(): followElephant = false on every ride, a CinemachineBrain is switched on on that camera (added if missing),
    //            and the setup panel is hidden (DigiPhantController.showControls) so the cutscene is full screen.
    //            The webcam preview box (DigiPhantCameraPreview.showPreview) is hidden too; the camera keeps running.
    //            Cinemachine cameras in the Timeline now drive the picture.
    //   End():   the brain is switched off again (removed if we added it), lens and panel restored, followElephant
    //            restored and DigiPhantLocomotion.UpdateRailCamera() called, so the follow camera snaps straight back.
    // Put it on the GameObject with the cutscene's PlayableDirector: Begin/End follow the director's played / stopped
    // events automatically. Scripts can also call Begin() / End() directly.
    [DisallowMultipleComponent]
    public class CutsceneCameraHandoff : MonoBehaviour
    {
        [Tooltip("Timeline of the cutscene. Begin() when it starts playing, End() when it stops. Optional.")]
        public PlayableDirector director;
        [Tooltip("Hide the DigiPhant setup panel during the cutscene so the picture is full screen.")]
        public bool hideControls = true;
        [Tooltip("Hide the webcam preview box during the cutscene (the camera itself keeps running for gestures).")]
        public bool hideCameraPreview = true;
        [Tooltip("Give the camera back to the ride when the cutscene ends (off for an ending that stays on the final shot).")]
        public bool returnCameraOnEnd = true;

        public bool IsActive { get; private set; }
        public Camera GameCamera { get; private set; }

        DigiPhantLocomotion[] rides = new DigiPhantLocomotion[0];
        bool[] savedFollow = new bool[0];
        DigiPhantController[] controllers = new DigiPhantController[0];
        bool[] savedShow = new bool[0];
        DigiPhantCameraPreview[] previews = new DigiPhantCameraPreview[0];
        bool[] savedPreview = new bool[0];
        CinemachineBrain brain;
        bool addedBrain;
        Vector3 savedPosition;
        Quaternion savedRotation;
        float savedFov, savedNear;

        void Awake()
        {
            if (director == null) director = GetComponent<PlayableDirector>();
        }

        void OnEnable()
        {
            if (director == null) return;
            director.played += OnPlayed;
            director.stopped += OnStopped;
        }

        void OnDisable()
        {
            if (director != null)
            {
                director.played -= OnPlayed;
                director.stopped -= OnStopped;
            }
            if (IsActive) End();
        }

        void OnPlayed(PlayableDirector d) => Begin();
        void OnStopped(PlayableDirector d) => End();

        public void Begin()
        {
            if (IsActive) return;
            rides = FindObjectsByType<DigiPhantLocomotion>();
            savedFollow = new bool[rides.Length];
            GameCamera = null;
            for (int i = 0; i < rides.Length; i++)
            {
                savedFollow[i] = rides[i].followElephant;
                rides[i].followElephant = false;                 // the ride stops writing to its camera
                if (GameCamera == null && rides[i].followCamera != null) GameCamera = rides[i].followCamera;
            }
            if (GameCamera == null) GameCamera = Camera.main;
            if (GameCamera != null)
            {
                savedPosition = GameCamera.transform.position;
                savedRotation = GameCamera.transform.rotation;
                savedFov = GameCamera.fieldOfView;
                savedNear = GameCamera.nearClipPlane;
                brain = GameCamera.GetComponent<CinemachineBrain>();
                addedBrain = brain == null;
                if (addedBrain) brain = GameCamera.gameObject.AddComponent<CinemachineBrain>();
                brain.enabled = true;
            }
            controllers = FindObjectsByType<DigiPhantController>();
            savedShow = new bool[controllers.Length];
            for (int i = 0; i < controllers.Length; i++)
            {
                savedShow[i] = controllers[i].showControls;
                if (hideControls) controllers[i].showControls = false;   // its LateUpdate then gives the camera the full screen
            }
            previews = FindObjectsByType<DigiPhantCameraPreview>();
            savedPreview = new bool[previews.Length];
            for (int i = 0; i < previews.Length; i++)
            {
                savedPreview[i] = previews[i].showPreview;
                if (hideCameraPreview) previews[i].showPreview = false;   // only stops drawing the box
            }
            IsActive = true;
        }

        /// <summary>True while every webcam preview box is hidden (for tests).</summary>
        public bool CameraPreviewHidden
        {
            get
            {
                foreach (var p in FindObjectsByType<DigiPhantCameraPreview>()) if (p.showPreview) return false;
                return true;
            }
        }

        public void End()
        {
            if (!IsActive) return;
            IsActive = false;
            if (brain != null)
            {
                if (addedBrain) Destroy(brain); else brain.enabled = false;
                brain = null;
            }
            for (int i = 0; i < controllers.Length; i++)
                if (controllers[i] != null) controllers[i].showControls = savedShow[i];
            for (int i = 0; i < previews.Length; i++)
                if (previews[i] != null) previews[i].showPreview = savedPreview[i];
            if (!returnCameraOnEnd) return;
            if (GameCamera != null)
            {
                GameCamera.fieldOfView = savedFov;
                GameCamera.nearClipPlane = savedNear;
            }
            bool snapped = false;
            for (int i = 0; i < rides.Length; i++)
            {
                if (rides[i] == null) continue;
                rides[i].followElephant = savedFollow[i];
                if (savedFollow[i] && rides[i].followCamera != null) { rides[i].UpdateRailCamera(); snapped = true; }
            }
            if (!snapped && GameCamera != null) GameCamera.transform.SetPositionAndRotation(savedPosition, savedRotation);
        }
    }
}
