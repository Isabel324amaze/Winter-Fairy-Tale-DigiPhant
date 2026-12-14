using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;
using UnityEngine.UI;

namespace DigiPhant
{
    public sealed class ElephantOpening : MonoBehaviour
    {
        readonly List<GameObject> suspended = new List<GameObject>();
        VideoPlayer player;
        AudioListener openingListener;
        RawImage screen;
        float prepareDeadline;
        bool prepared;
        bool finished;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Subscribe()
        {
            SceneManager.sceneLoaded -= StartOpening;
            SceneManager.sceneLoaded += StartOpening;
            StartOpening(SceneManager.GetActiveScene(),LoadSceneMode.Single);
        }

        static void StartOpening(Scene scene, LoadSceneMode mode)
        {
            if (mode != LoadSceneMode.Single) return;
            if (scene.name != "DigiPhant" && scene.name != "WinterFairyTale_RoyalRider" &&
                scene.name != "WinterFairyTale_Environment" && scene.name != "WinterFairyTale_RoyalRider_Modeling") return;
#if UNITY_EDITOR
            if (UnityEditor.SessionState.GetBool("DigiPhant.SkipOpeningForSceneTest", false)) return;
#endif
            var roots = scene.GetRootGameObjects();
            foreach (var root in roots) if (root.GetComponent<ElephantOpening>()) return;
            ShowcaseLeaderboard.CancelSession();
            WinterFairyTale.DiamondCollection.ResetAll();
            var host = new GameObject("Elephant • Palace Morning");
            SceneManager.MoveGameObjectToScene(host, scene);
            host.AddComponent<ElephantOpening>().Play(roots);
        }

        GameObject menuTracker;
        bool waitingForStart;

        void Play(GameObject[] roots)
        {
            foreach (var root in roots)
            {
                if (!root.activeSelf || root.TryGetComponent<RideWaitingMusic>(out _)) continue;
                suspended.Add(root);
                root.SetActive(false);
            }
            var sceneControl=FindAnyObjectByType<DigiPhantController>(FindObjectsInactive.Include);
            menuTracker=new GameObject("Start menu webcam");
            menuTracker.transform.SetParent(transform,false);
            menuTracker.SetActive(false);
            var input=menuTracker.AddComponent<DigiPhantController>();
            input.upperBodyOnly=true;
            input.showControls=true;
            input.showCameraPreview=false;
            input.inputMode=InputMode.Camera;
            if (sceneControl)
            {
                input.port = sceneControl.port;
                input.mirrorPreview = sceneControl.mirrorPreview;
            }
            var preview=menuTracker.AddComponent<DigiPhantCameraPreview>();
            var oldCamera=sceneControl ? sceneControl.GetComponent<DigiPhantCameraPreview>() : null;
            if(oldCamera)preview.cameraIndex=oldCamera.cameraIndex;
            preview.showPreview=true;
            openingListener = gameObject.AddComponent<AudioListener>();
            RideWaitingMusic.ForScene(gameObject.scene);
            var camera = gameObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.cullingMask = 0;
            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.renderMode = VideoRenderMode.APIOnly;
            var canvas = new GameObject("Opening screen", typeof(RectTransform), typeof(Canvas));
            canvas.transform.SetParent(transform, false);
            canvas.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var picture = new GameObject("Film", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            picture.transform.SetParent(canvas.transform, false);
            screen = picture.GetComponent<RawImage>();
            screen.raycastTarget = false;
            screen.color = Color.black;
            var fit = picture.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;
            player.audioOutputMode = VideoAudioOutputMode.None;
            player.waitForFirstFrame = true;
            if (player.canSetSkipOnDrop) player.skipOnDrop = false;
            player.source = VideoSource.Url;
            player.url = Path.Combine(Application.streamingAssetsPath, "PalaceMorning.mp4");
            player.prepareCompleted += Begin;
            player.loopPointReached += Complete;
            player.errorReceived += Failed;
            if (gameObject.scene.name == "WinterFairyTale_RoyalRider_Modeling")
            {
                var entry = gameObject.AddComponent<BirthdayTeamEntry>();
                entry.Open(() => BeginBinding(input));
#if UNITY_STANDALONE_OSX && !UNITY_EDITOR
                // Warm the shared tracker while the team types. Binding still starts on Start ride.
                input.showControls = false;
                preview.showPreview = false;
                menuTracker.SetActive(true);
                entry.MonitorCamera(preview, input);
#endif
            }
            else BeginBinding(input);
        }

        void BeginBinding(DigiPhantController input)
        {
            input.showControls = true;
            menuTracker.GetComponent<DigiPhantCameraPreview>().showPreview = true;
            menuTracker.SetActive(true);
            input.BeginSeatBinding();      // TDF: seats, not waves, decide who is P1, P2 and P3
            waitingForStart=true;
            GestureGuide.Open(this, GestureGuide.Chapter.Start,
                () => ShowcaseLeaderboard.RegisterTeam(StartFilm));
        }

        void StartFilm()
        {
            waitingForStart=false;
            bool useKitchenOpening = KitchenStory &&
                FindAnyObjectByType<WinterFairyTale.StoryFlowGlue>(FindObjectsInactive.Include) != null &&
                Resources.Load<TextAsset>("Cutscenes/Cut1_Stairs") != null;
            if (!useKitchenOpening) player.Prepare();
            StoryCard.Show(this, () => {
                storyDone=true;
                if (useKitchenOpening)
                {
                    WinterFairyTale.WFT_CutsceneLeadIn.HoldBlack(3);
                    BossRideNotice.Prepare("coal");
                    Finish();
                    return;
                }
                prepareDeadline=Time.realtimeSinceStartup+15f;
                if (prepared) player.Play();
            });
        }

        bool storyDone;

        void Begin(VideoPlayer source)
        {
            prepared = true;
            BossRideNotice.Prepare("coal");
            if (storyDone) source.Play();
        }

        void Complete(VideoPlayer source) => Finish();
#if UNITY_EDITOR
        internal void SkipFilmForTest() { if (storyDone) Finish(); }
#endif

        void Failed(VideoPlayer source, string error)
        {
            Debug.LogWarning("Elephant opening playback: " + error);
            Finish();
        }

        void Update()
        {
            if (finished) return;
            if (prepared && storyDone && player.texture && screen.texture != player.texture)
            {
                screen.texture = player.texture;
                screen.color = Color.white;
            }
            if (!waitingForStart && storyDone && !prepared && Time.realtimeSinceStartup > prepareDeadline) Finish();
        }

        bool? kitchenStory;   // WFT
        // WFT: the kitchen story's KitchenFight lives under a root that is switched off while the film plays: include
        // inactive objects, or the answer is "no" and gets cached
        bool KitchenStory => kitchenStory ??= FindAnyObjectByType<WinterFairyTale.KitchenFight>(FindObjectsInactive.Include) is WinterFairyTale.KitchenFight kf && kf.hasLayout;

        void OnGUI()
        {
            if(!prepared || finished || !player || player.length<=0)return;
            // WFT: no coal warning card at the end of the film any more: the story first walks into the kitchen and the
            // party talks; the card shows when the coal imp jumps out (BossBattle.WorldGUI).
            if (KitchenStory) return;
            float age=(float)(player.time-player.length)+BossRideNotice.WarningSeconds+.4f;
            BossRideNotice.Draw("coal",false,age);
        }

        void Finish()
        {
            if (finished) return;
            finished = true;
            // WFT: in the kitchen story the warning card no longer covers the end of the film: hold its last frame and fade
            // it to black (0.4 s) before the ride takes over, so the stairs cutscene (Cut1, which starts from black) follows
            // without a hard cut from a bright frame
            if (KitchenStory && screen && screen.texture && isActiveAndEnabled) { StartCoroutine(FadeOutThenFinish()); return; }
            FinishNow();
        }

        System.Collections.IEnumerator FadeOutThenFinish()   // WFT
        {
            player.Pause();
            for (float t = 0f; t < .4f; t += Time.deltaTime)
            {
                screen.color = Color.Lerp(Color.white, Color.black, Mathf.SmoothStep(0f, 1f, t / .4f));
                yield return null;
            }
            screen.color = Color.black;
            WinterFairyTale.WFT_CutsceneLeadIn.HoldBlack(3);   // the stairs cutscene starts a frame later: no bare world frame between
            FinishNow();
        }

        void FinishNow()
        {
            player.prepareCompleted -= Begin;
            player.loopPointReached -= Complete;
            player.errorReceived -= Failed;
            player.Stop();
            openingListener.enabled = false;
            var menuCamera=menuTracker.GetComponent<DigiPhantCameraPreview>();
            var bridge=menuCamera.ReleaseBridge();
            menuTracker.SetActive(false);
            foreach (var root in suspended)
                if (root) root.SetActive(true);
            var ride=FindAnyObjectByType<DigiPhantLocomotion>();
            if(ride)ride.GetComponent<DigiPhantController>()?.AdoptRegistration(menuTracker.GetComponent<DigiPhantController>());
            var rideCamera=ride ? ride.GetComponent<DigiPhantCameraPreview>() : null;
            if(rideCamera && bridge!=null)rideCamera.AdoptBridge(bridge);
            else if(bridge!=null){bridge.StandardInput.Close();bridge.Dispose();}
            ElephantBoarding.BeginIn(gameObject.scene);
            Destroy(gameObject);
        }
    }
}
