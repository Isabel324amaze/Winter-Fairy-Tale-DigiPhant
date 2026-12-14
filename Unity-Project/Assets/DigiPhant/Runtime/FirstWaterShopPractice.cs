#if UNITY_EDITOR
using System.Collections;
using UnityEditor;
using UnityEngine;
using WinterFairyTale;

namespace DigiPhant
{
    public sealed partial class RideWaterShop
    {
        [MenuItem("Tools/RoyalRider Modeling/Test first water shop with webcam")]
        static void StartPractice()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            SessionState.SetBool("DigiPhant.FirstShopPractice", true);
            SessionState.SetBool("DigiPhant.SkipOpeningForSceneTest", true);
            EditorApplication.isPlaying = true;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AttachPractice()
        {
            if (!SessionState.GetBool("DigiPhant.FirstShopPractice", false)) return;
            SessionState.EraseBool("DigiPhant.FirstShopPractice");
            var train = FindAnyObjectByType<DigiPhantLocomotion>();
            if (train) train.StartCoroutine(EnterPractice(train));
        }

        static IEnumerator EnterPractice(DigiPhantLocomotion train)
        {
            yield return null;
            if (!train.Initialise() || !train.Shop || train.Shop.stops.Count == 0)
            {
                Debug.LogError("First water shop practice needs the RoyalRider modeling scene and its vending machines.");
                yield break;
            }
            var control = train.GetComponent<DigiPhantController>();
            if (control.RolesActive) control.CloseRoleSetup();
            control.SetPerformerCount(1);
            control.SetUpperBodyOnly(true);
            control.SetInputMode(InputMode.Camera);
            var camera = control.GetComponent<DigiPhantCameraPreview>();
            if (!camera) camera = control.gameObject.AddComponent<DigiPhantCameraPreview>();
            if (!camera.autoStartBridge)
            {
                camera.autoStartBridge = true;
                camera.BeginPreview();
            }
            var shop = train.Shop;
            shop.ResetStops(0);
            float firstStop = shop.stops[0].shopS;
            train.ParkForShopPractice(firstStop);
            DiamondCollection.FundShopPractice();
            shop.Arrive(firstStop - .1f, firstStop);
            EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView")).Focus();
            for (int i = 0; i < 5; i++)
            {
                yield return new WaitForSecondsRealtime(3);
                Debug.Log($"First water shop practice: {shop.Current.machine.name}, ready={shop.AcceptsNumber}, camera={camera.Status}, live={camera.HasLiveFrame}, packets={control.ReceivedFrames}, input={control.Status}");
                if (shop.AcceptsNumber && camera.HasLiveFrame && control.ReceivedFrames > 0) yield break;
            }
        }
    }
}
#endif
