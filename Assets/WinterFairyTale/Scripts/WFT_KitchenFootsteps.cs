using System;
using UnityEngine;

namespace WinterFairyTale
{
    // Authored only for the walk from the reunion to the stove.
    [Serializable]
    public class WFT_KitchenPass
    {
        public int start, end;
        public float[] sample, left, right;
        public bool Contains(float frame) => frame >= start && frame <= end;

        public float ClipTime(int a, int b, float mix)
        {
            const float loop = 2f / 1.9f;
            float from = sample[a], to = sample[b];
            if (from - to > loop * .5f)
                return 1.6f + Mathf.Repeat(Mathf.Lerp(from, to + loop, mix) - 1.6f, loop);
            return Mathf.Lerp(from, to, mix);
        }

    }

    sealed class WFT_KitchenFootsteps
    {
        readonly CompanionStride walker;
        readonly WFT_KitchenPass pass;

        public WFT_KitchenFootsteps(CompanionStride stride, WFT_CutscenePlayer.WalkerData track)
        {
            walker = stride;
            pass = track.kitchenPass;
        }

        public void Apply(float frame, Vector3 foot, float yaw)
        {
            int a = Mathf.Clamp(Mathf.FloorToInt(frame) - pass.start, 0, pass.sample.Length - 1);
            int b = Mathf.Min(a + 1, pass.sample.Length - 1);
            float time = pass.ClipTime(a, b, frame - Mathf.Floor(frame));
            var facing = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            walker.Place(foot, facing, 0f, false, time);
        }
    }
}
