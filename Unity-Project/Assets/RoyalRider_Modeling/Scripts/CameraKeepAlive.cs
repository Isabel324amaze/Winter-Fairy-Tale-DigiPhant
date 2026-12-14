using DigiPhant;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoyalRiderModeling
{
    // Keeps the camera preview in the left setup panel alive, for the Modeling copy of RoyalRider only.
    // It only reads the teammate's DigiPhantCameraPreview (HasLiveFrame / Status / BeginPreview), so the
    // files under Assets/DigiPhant stay unchanged and the original RoyalRider scene is unaffected.
    //
    // Why the preview went black: the box is drawn black whenever no frame arrived in the last 2 s.
    // That happens when Unity is in the background (the project has Run In Background off), and when
    // bridge.py quits on a single failed camera read ("Camera stopped delivering frames").
    // Here Run In Background is turned on at run time for this scene, and a stopped or interrupted
    // camera is restarted automatically, the same as pressing Retry.
    public class CameraKeepAlive : MonoBehaviour
    {
        public const string SceneName = "WinterFairyTale_RoyalRider_Modeling";

        [Tooltip("Press Retry automatically when the camera stops or the feed is interrupted.")]
        public bool autoRestart = true;
        [Tooltip("Seconds without a live frame before restarting the camera bridge.")]
        public float restartDelay = 1.5f;
        [Tooltip("Give up after this many restarts in a row without a live frame.")]
        public int maxRestartsInARow = 5;

        DigiPhantCameraPreview preview;
        float brokenSince = -1, lastRestart = -100;
        int restarts;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AttachInModelingScene()
        {
            if (SceneManager.GetActiveScene().name != SceneName) return;
            foreach (var p in FindObjectsByType<DigiPhantCameraPreview>(FindObjectsInactive.Include))
                if (p.GetComponent<CameraKeepAlive>() == null) p.gameObject.AddComponent<CameraKeepAlive>();
        }

        void Awake()
        {
            preview = GetComponent<DigiPhantCameraPreview>();
            Application.runInBackground = true;
        }

        void Update()
        {
            if (preview == null || !preview.enabled || !autoRestart) return;
            float now = Time.realtimeSinceStartup;
            if (preview.HasLiveFrame) { brokenSince = -1; restarts = 0; return; }
            string s = preview.Status ?? "";
            bool broken = s.StartsWith("Camera stopped") || s.StartsWith("Camera feed interrupted");
            if (!broken) { brokenSince = -1; return; }
            if (brokenSince < 0) brokenSince = now;
            if (restarts < maxRestartsInARow && now - brokenSince >= restartDelay && now - lastRestart >= 3f)
            {
                restarts++;
                lastRestart = now;
                brokenSince = -1;
                preview.BeginPreview();
            }
        }
    }
}
