// Winter Fairy Tale - second half of DigiPhantTrackBridge's frame. Runs after DigiPhantController.LateUpdate (which moves
// the DigiPhant train with DigiPhantLocomotion.Evaluate), so a cue matched while the train waits at a boss is turned into
// the attack in the SAME frame: the teammates' rhythm ride never gets to un-pause the Christmas Rap for one frame (no
// music blips at the boss stops, also while the player keeps holding the gesture during the friend's transformation).
// Added by WFT_Builder_DigiPhant next to the bridge. LateUpdate only calls Tick, so the editor ride test can step it.
using UnityEngine;

namespace WinterFairyTale
{
    [DefaultExecutionOrder(50)]
    public class DigiPhantTrackBridgeLate : MonoBehaviour
    {
        public DigiPhantTrackBridge bridge;

        void LateUpdate() { Tick(Time.deltaTime); }

        public void Tick(float dt)
        {
            if (bridge == null) bridge = GetComponent<DigiPhantTrackBridge>();
            if (bridge != null) bridge.PostTick();
        }
    }
}
